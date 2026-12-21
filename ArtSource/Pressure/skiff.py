"""Rebuild the Skiff suit with Blender 5.3. The 14 pivots come from Brassfin."""
import bpy, bmesh, math, os
from pathlib import Path
from math import pi, tau, sin, cos, sqrt, exp
from mathutils import Vector as V, noise
import numpy as np
src=Path(__file__).resolve().parent
tier=int(os.environ.get("REGALIA_PATTERN","1"))
if tier>1:
    import sys,json
    sys.path.insert(0,str(src))
    sys.dont_write_bytecode=True
    import regalia
    suit=regalia.names[tier]
else:
    suit="Skiff"
assets=src.parents[1]/'Assets/BelowTheSurface'
out=Path(os.environ['SKIFF_OUT'])
out.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=1
scene.render.bake.margin=4
scene.render.bake.margin_type='EXTEND'
scene.cycles.use_denoising=False
bpy.ops.import_scene.fbx(filepath=str(assets/'Models/Player/Brassfin/Brassfin.fbx'))
origins={o.name:o.location.copy() for o in bpy.context.selected_objects}
for o in list(bpy.context.selected_objects):bpy.data.objects.remove(o,do_unlink=True)
# Construction space X, forward, height in metres. The rig has rigid joints.
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
iron,steel,brass,bright,canvas,leather,dark,seal,glove,glass,rope,red,teal,thread,patina=range(15)
parts=[]; charts=[]
class Chart:
 def __init__(self,w,h):
    self.w=max(.009,w);self.h=max(.009,h)
    charts.append(self)
 def uv(self,u,v):
    if self.rotate:u,v=v,1-u
    return ((self.x+u*self.dx)/2048,(self.y+v*self.dy)/2048)
def pack():
 # Individual unrolled walls and planar lids. Keep each patch four pixels
 # away from the next patch even on the smallest rivets.
 def attempt(scale):
    for c in charts:
        c.rotate=c.h>c.w
        c.dx=math.ceil(max(c.w,c.h)*scale);c.dy=math.ceil(min(c.w,c.h)*scale)
    rows=[]
    for c in sorted(charts,key=lambda c:(-c.dy,-c.dx)):
        w,h=c.dx+10,c.dy+10
        if w>2048:return False
        row=next((row for row in rows if row[0]+w<=2048),None)
        if not row:
            y=sum(row[2] for row in rows)
            if y+h>2048:return False
            row=[0,y,h];rows.append(row)
        c.x=row[0]+5;c.y=row[1]+5;row[0]+=w
    return True
 scale=850
 while not attempt(scale):scale-=5
 print('SKIFF',len(charts),'islands',scale,'pixels/metre',flush=True)
def unit(t,p):return math.copysign(abs(t)**p,t)
def sweep(rings,ink,high=False,closed=False,edges=None):
    vs=[(v.x,-v.y,v.z) for ring in rings for v in ring]
    n=len(rings[0]);m=len(rings);fs=[];uv=[];tints=[]
    assert n>=3 and m>=2
    def perimeter(r):return sum((v-r[i-1]).length for i,v in enumerate(r))
    sample=max(rings,key=perimeter)
    u=[0];v=[0]
    for j in range(n):u.append(u[-1]+(sample[j]-sample[(j+1)%n]).length)
    for i in range(m-1+int(closed)):
        v.append(v[-1]+sum((a-b).length for a,b in zip(rings[i],rings[(i+1)%m]))/n)
    side=Chart(u[-1],v[-1])
    for i in range(len(v)-1):
        for j in range(n):
            a=i*n+j;b=i*n+(j+1)%n
            fs.append((a,b,(b+n)%(n*m),(a+n)%(n*m)))
            uv.extend((side,u[k]/u[-1],v[l]/v[-1]) for k,l in ((j,i),(j+1,i),(j+1,i+1),(j,i+1)))
            g=edges[i] if edges else .45
            tints.append((ink,g))
    if not closed:
        for i in [0,m-1]:
            ring=rings[i]
            # Project the cross section onto its own tangent plane.
            a=(ring[0]-ring[n//2]).normalized()
            b=(ring[n//4]-ring[n*3//4]);b=(b-a*a.dot(b)).normalized()
            x=[p.dot(a) for p in ring];y=[p.dot(b) for p in ring]
            w=max(x)-min(x);h=max(y)-min(y)
            assert w*h>0
            cap=Chart(w,h)
            fs.append(tuple(i*n+j for j in range(n)))
            uv.extend((cap,(x[j]-min(x))/w,(y[j]-min(y))/h) for j in range(n))
            tints.append((ink,.53))
    parts.append((joint,vs,fs,uv,tints,high))
def lathe(c,rx,ry,profile,col,n=12,p=1,axis=Z,high=False,fold=0,tilt=0,phase=0,edges=None):
    a,b=(X,Y) if axis==Z else (X,Z) if axis==Y else (Y,Z)
    rings=[]
    for j,r in enumerate(profile):
        h,s=r[:2]; shift=V(r[2]) if len(r)>2 else V((0,0,0))
        ring=[]
        for i in range(n):
            t=tau*i/n+phase
            amp=fold*sin(pi*j/(len(profile)-1))
            z=h+tilt*cos(t)+amp*(.75*sin(2*t+j*.87)+.34*cos(3*t-j*.4))
            q=s*(1+amp*4*(sin(t*3+j*.7)+.45*cos(5*t+j)))
            ring.append(V(c)+shift+a*(rx*unit(cos(t),p)*q)+b*(ry*unit(sin(t),p)*q)+axis*z)
        rings.append(ring)
    sweep(rings,col,high,edges=edges)
def cyl(c,r,h,col,axis=Z,n=12,p=1,r2=None,bev=.12):
    lathe(c,r,r if r2==None else r2,[(-h/2,1-bev),(-.34*h,1),(.34*h,1),(h/2,1-bev)],col,n,p,axis,edges=[.61,.42,.84])
def box(c,size,col,axis=Z):
    w,d,h=size
    r,s,l=(w,d,h) if axis==Z else (w,h,d) if axis==Y else (d,h,w)
    cyl(c,r/2,l,col,axis,n=8,p=.21,r2=s/2,bev=.067)
def basis(d,up):
    if abs(d.dot(up))>.96:up=X if abs(d.dot(X))<.8 else Y
    a=d.cross(up).normalized()
    return a,a.cross(d).normalized()
def tube(path,r,col,n=7,loop=False):
    path=list(map(V,path));ref=Z;rings=[]
    for i,v in enumerate(path):
        d=(path[(i+1)%len(path) if loop else min(len(path)-1,i+1)]-path[i-1 if loop else max(0,i-1)]).normalized()
        a,ref=basis(d,ref)
        q=r[i] if type(r)==list else r
        rings.append([v+q*(a*cos(tau*j/n)+ref*sin(tau*j/n)) for j in range(n)])
    sweep(rings,col,closed=loop)
def tor(c,r,t,col,axis=Z,n=20,m=6,ratio=1):
    a,b=(X,Y) if axis==Z else (X,Z) if axis==Y else (Y,Z)
    # A fixed radial frame avoids twisting at the seam of vertical rings.
    rings=[]
    for i in range(n):
        x,y=cos(tau*i/n),sin(tau*i/n)
        rings.append([V(c)+(r+t*cos(tau*j/m))*(a*x+b*y*ratio)+axis*(t*sin(tau*j/m)) for j in range(m)])
    sweep(rings,col,closed=True)
def strap(path,w,h,col,front=Y):
    path=list(map(V,path));rings=[]
    for i,c in enumerate(path):
        d=(path[min(len(path)-1,i+1)]-path[max(i-1,0)]).normalized()
        u,v=basis(d,front)
        rings.append([c+u*(w*.5*unit(cos(tau*j/8),.2))+v*(h*.5*unit(sin(tau*j/8),.2)) for j in range(8)])
    sweep(rings,col)
def stud(c,axis=Y,r=.006,col=bright):
    cyl(c,r,r*.86,col,axis,6,bev=.22)
def buckle(x,y,z,w,h,bar=.009):
    for s in (-1,1):
        box((x+s*w/2,y,z),(bar,.013,h),brass)
        box((x,y,z+s*h/2),(w+bar,.013,bar),brass)
    box((x-w*.18,y+.006,z),(w*.6,.007,bar*.6),bright)
def bolt_circle(c,r,n,bolt,axis=Y):
    for i in range(n):
        a=tau*(i+.5)/n
        f=X if axis==Y else Y
        stud(V(c)+f*(cos(a)*r)+Z*(sin(a)*r),axis,bolt)
# Riveted copper diving bell and recessed oil lens
joint='Hood'
lathe((0,0,1.604),.174,.172,[(-.148,.58),(-.126,.78),(-.09,.91),(-.04,1),(.031,1.012),(.083,.94),(.127,.77),(.153,.47),(.157,.32)],iron,20,.93,high=True)
for z,r,h,c in [(1.466,.142,.033,brass),(1.485,.145,.01,dark),(1.757,.078,.018,brass),(1.772,.055,.022,steel),(1.786,.058,.01,bright)]:
    cyl((0,0,z),r,h,c,n=16)
for i in range(8):
    t=tau*i/8
    stud((.065*cos(t),.065*sin(t),1.769),Z,.004)
# Brass picture frame with a raised lip, eight dogs and a crossing grille
for y,r,h,c in [(.144,.123,.038,steel),(.165,.12,.033,brass),(.182,.097,.013,dark),(.191,.089,.009,glass)]:
    cyl((0,y,1.609),r,h,c,Y,20,bev=.055)
tor((0,.192,1.609),.092,.0055,bright,Y,24)
bolt_circle((0,.182,1.609),.108,8,.007)
for s in (-1,1):
    for u in [-.034,.034]:
        half=sqrt(.091**2-u**2)
        if s==1:box((u,.202,1.609),(.009,.012,2*half),dark)
        else:box((0,.202,1.609+u),(2*half,.012,.009),dark)
    box((s*.118,.16,1.609),(.027,.034,.06),brass)
    for dz in [-.017,.017]:stud((s*.119,.178,1.609+dz),Y,.0045)
    for x,r,l,c in [(.168,.076,.036,steel),(.19,.067,.028,brass),(.204,.049,.013,dark)]:
        cyl((x*s,0,1.606),r,l,c,X,12,bev=.08)
    tor((s*.211,0,1.606),.049,.005,bright,X,12)
    if tier>1:
        cyl((s*.212,0,1.606),.042,.011,glass,X,14)
        for bar in (0,1):box((s*.221,0,1.606),(.008,.008 if bar else .081,.081 if bar else .008),brass)
    else:
        for k in (-1,0,1):box((s*.212,.019*k,1.606),(.007,.007,.078-abs(k)*.01),steel)
    strap([(s*.117,.101,1.689),(s*.112,.075,1.728),(s*.098,.009,1.746),(s*.099,-.041,1.738)],.028,.012,brass,Z)
    stud((s*.112,.071,1.736),Z,.005)
tube([(-.056,-.084,1.735),(-.055,-.097,1.768),(-.038,-.101,1.779),(.038,-.101,1.779),(.055,-.097,1.768),(.056,-.084,1.735)],.01,brass)
# Folded collar and hose, all on the hood pivot to keep the first person lens clear.
for i,(z,r,c) in enumerate([(1.42,.173,steel),(1.44,.179,seal),(1.459,.171,steel)]):
    tor((0,0,z),r,.026,c,Z,24,7,.98)
for s in [-1,1]:
    cyl((s*.086,.152,1.463),.029,.022,brass,X,10)
# Supple leather cuirass, diver's harness and tank rack
joint='Harness'
lathe((0,0,1.18),.195,.134,[(-.22,.86),(-.206,.98),(-.168,.91),(-.135,.8),(-.112,.87),(-.055,.88),(-.034,.835),(.03,.96),(.107,1.04),(.187,1),(.225,.75),(.253,.51)],steel,16,.77,high=True,fold=.005)
lathe((0,0,.94),.176,.114,[(-.093,.57),(-.062,.83),(.005,1),(.065,.94)],canvas,14,.78,high=True)
lathe((0,0,1.048),.181,.129,[(-.041,.966),(-.035,1),(.032,1),(.041,.96)],leather,16,.73,edges=[.22,.46,.82])
box((0,.134,1.046),(.084,.016,.067),dark)
if tier==1:buckle(0,.151,1.046,.079,.066,.012)
for i in (1,2,3):
    stud((.038+.022*i,.131-i*.002,1.046),Y,.0035,dark)
for s in (-1,1):
    strap([(s*.087,.117,1.058),(s*.105,.124,1.156),(s*.121,.139,1.26),(s*.139,.127,1.352),(s*.141,.071,1.404),(s*.135,-.016,1.427),(s*.124,-.131,1.36),(s*.096,-.149,1.078)],.043,.017,leather)
    for y,z,x in [(.135,1.136,.1),(.148,1.238,.118),(.139,1.333,.134)]:
        stud((s*x,y,z),Y,.004)
    buckle(s*.109,.147,1.183,.046,.047,.007)
    box((s*.121,.147,1.258),(.05,.013,.032),brass)
    stud((s*.121,.157,1.257),Y,.0045,dark)
    strap([(s*.155,.072,1.407),(s*.137,.149,1.389),(s*.078,.194,1.365),(0,.198,1.35)],.036,.014,leather,Y)
    stud((s*.092,.196,1.372),Y,.005)
    # Cutaway coat tails, staggered brass snaps
    strap([(s*.097,.106,1.023),(s*.117,.131,.954),(s*.141,.14,.886),(s*.193,.113,.86)],.067,.018,steel)
    for k in range(3):stud((s*(.113+k*.027),.145,.974-.047*k),Y,.004)
    if tier>1: continue
    # Tanks, retaining hoops, valve wheel
    x=.087*s; y=-.204; base=1.072 if s==1 else 1.104
    lathe((x,y,base),.077,.074,[(-.023,.48),(-.015,.82),(.006,1),(.226,1),(.248,.96),(.27,.7),(.278,.35)],iron if s==1 else leather,14,high=True)
    for z,h,c in [(base+.033,.037,brass),(base+.234,.044,brass),(base+.25,.009,bright),(base+.286,.024,brass),(base+.308,.029,seal)]:
        cyl((x,y,z),.082 if z<base+.27 else .033,h,c,n=14,r2=.08 if z<base+.27 else .032)
    for z in (.033,.234):stud((x,y-.081,base+z),Y,.006)
    if s==-1:
        cyl((x,y,base+.326),.041,.014,red,n=12)
        stud((x,y,base+.335),Z,.009)
    else:
        # Bend the corrugated air hose around the back where the canister meets the bell.
        path=[(x,y,base+.31),(.102,-.211,1.425),(.125,-.226,1.469),(.132,-.248,1.515),(.127,-.251,1.557),(.111,-.231,1.586),(.077,-.186,1.605),(.054,-.151,1.61)]
        tube(path,.023,seal,10)
        for a,b in zip(path,path[1:]):
            a,b=V(a),V(b)
            for j in [.2,.7]:
                q=a.lerp(b,j);v=(a-b).normalized()*.002
                tube([q-v,q+v],.024,steel,9)
        tube([(.086,-.196,1.6),(.052,-.146,1.613)],.036,brass,10)
    # Lower rack spacer.
    tube([(x,-.1,base+.055),(x,-.193,base+.055)],.032,dark)
# Chest clasp, loose diagonal strap and doubled belt pouch
for y,r,c in [(.194,.032,dark),(.207,.027,brass),(.217,.016,bright)]:
    cyl((-.03,y,1.354),r,.015,c,Y,14)
stud((-.03,.229,1.354),Y,.006,dark)
tube([(-.032,.194,1.34),(-.024,.174,1.295),(-.011,.166,1.27)],.007,bright)
strap([(-.009,.169,1.269),(-.073,.156,1.216),(-.14,.121,1.158),(-.177,.076,1.12)],.034,.016,leather)
for j in range(4):stud((-.02-.026*j,.177-.012*j,1.259-.022*j),Y,.0038)
box((-.168,.071,.95),(.102,.098,.141),leather)
box((-.169,.122,.975),(.099,.019,.072),dark)
box((-.17,.135,.95),(.027,.012,.061),leather)
stud((-.17,.143,.937),Y,.008)
for i in range(2):tor((.161+.009*i,-.08,.953),.078+.016*i,.011,rope,X,18,6,1.21)
strap([(.16,-.009,1.061),(.19,-.014,1.018),(.19,-.023,.956)],.021,.015,leather,X)
# Sleeves, gauntlets, articulated trousers and heavy walking boots
for side,s in [('Left',1),('Right',-1)]:
    joint=side+'Sleeve'
    x=s*.253
    lathe((x,0,1.24),.082,.09,[(-.205,.7),(-.178,.96),(-.143,1.13),(-.105,.87),(-.083,1.08),(-.041,1.16),(-.019,.98),(.067,1.056),(.134,.9),(.162,.68),(.173,.36)],canvas,12,.88,fold=.012,high=True)
    lathe((x,0,1.384),.106,.116,[(-.078,.98),(-.064,1.02),(-.041,1.01),(.016,.92),(.055,.66),(.073,.32)],steel,12,.78,tilt=-s*.017,edges=[.7,.28,.53,.62,.6])
    lathe((x,0,1.384),.108,.119,[(-.079,.98),(-.074,1.017),(-.062,1.02),(-.058,1.00)],brass if tier>1 else iron,12,.78,tilt=-s*.017,edges=[.39,.65,.88])
    for k in (-1,0,1):stud((s*.359,k*.036,1.305),X,.004)
    joint=side+'Forearm'
    x=.272*s
    lathe((x,0,.95),.075,.078,[(-.049,.66),(.015,.86),(.07,1.069),(.1,.84),(.128,.92),(.167,.58)],canvas,12,fold=.008,high=True)
    lathe((x,0,.899),.077,.083,[(-.108,.77),(-.094,.86),(-.056,.82),(.022,.94),(.069,1.04),(.084,.99)],steel,12,.84,high=True)
    for z,r,h,c in [(.814,.069,.027,brass if tier>1 else leather),(.831,.071,.009,brass),(.967,.082,.019,brass if tier>1 else iron),(.98,.08,.008,brass)]:
        cyl((x,0,z),r,h,c,r2=r+.005,p=.83,bev=.064)
    for j in (-1,1):stud((x+s*.061,j*.026,.815),X,.004)
    # Recessed wrist gauge with a luminous dial and painted needle
    if s==1 and tier==1:
        cyl((x+.07,0,.894),.042,.021,brass,X,12)
        cyl((x+.082,0,.894),.033,.005,teal,X,14)
        box((x+.087,0,.904),(.004,.005,.024),bright)
        stud((x+.089,0,.894),X,.005,dark)
    joint=side+'Glove'
    x=.283*s
    lathe((x,0,.753),.055,.042,[(-.057,.83),(-.039,1),(.002,1.05),(.045,.87),(.07,.78)],glove,12,.67,high=True)
    box((x+s*.048,0,.749),(.02,.069,.061),steel)
    for k in range(4):
        y=(k-1.5)*.0225;end=.621+abs(1.7-k)*.014
        tube([(x+s*.013,y,.72),(x+s*.02,y,.69),(x+s*.012,y,end+.023),(x-s*.004,y,end+.004),(x-s*.015,y,end+.003)],[.017,.016,.014,.013,.009],glove,7)
        box((x+s*.032,y,.696),(.009,.018,.025),iron)
    tube([(x-s*.025,.018,.766),(x-s*.047,.037,.73),(x-s*.061,.038,.7),(x-s*.058,.033,.682)],[.021,.021,.016,.012],glove,8)
    joint=side+'Thigh'
    x=.106*s
    lathe((x,0,.715),.097,.114,[(-.26,.665),(-.221,.92),(-.182,1.07),(-.147,.86),(-.073,.98),(.026,.996),(.105,1.054),(.199,1.09),(.225,.92),(.25,.71)],canvas,12,.83,fold=.013,high=True)
    lathe((x,0,.749),.103,.121,[(-.023,.975),(-.018,1),(.017,1),(.023,.98)],dark,12,.82,tilt=s*.028,edges=[.73,.44,.65])
    buckle(x,.126,.75,.04,.041,.006)
    strap([(x+s*.069,.09,.863),(x+s*.077,.082,.806),(x+s*.081,.075,.753)],.028,.015,leather)
    stud((x+s*.077,.092,.81),Y,.005)
    joint=side+'Shin'
    lathe((x,.008,.405),.091,.099,[(-.162,.61),(-.119,.835),(-.088,1.064),(-.041,.916),(-.023,.846),(.022,1.074),(.054,.992),(.076,.852),(.119,.91),(.152,.62)],canvas,12,.79,high=True,fold=.012)
    lathe((x,0,.198),.077,.084,[(-.109,.84),(-.056,.98),(.03,.91),(.092,1.06),(.117,1.047)],glove,12,.81,high=True)
    cyl((x,0,.286),.085,.03,brass if tier>1 else leather,r2=.092,p=.8)
    cyl((x,0,.304),.085,.008,iron,r2=.093,p=.8)
    buckle(x+s*.038,.084,.286,.031,.027,.005)
    joint=side+'Boot'
    lathe((x,.049,.075),.089,.152,[(-.044,.951),(-.032,.997),(.015,1),(.046,.946,(0,-.009,0)),(.065,.78,(0,-.031,0)),(.103,.57,(0,-.052,0))],glove,12,.54,high=True)
    for z,h,r,c in [(.031,.037,1,seal),(.049,.011,1.015,brass if tier>1 else iron)]:
        cyl((x,.05,z),r*.091,h,c,n=12,r2=r*.155,p=.54,bev=.045)
    for j in range(6):
        box((x,-.07+.047*j,.014),(.15 if j in (0,5) else .174,.033,.025),seal)
    lathe((x,.152,.087),.084,.053,[(-.034,.944),(-.023,1),(.012,1),(.038,.777,(0,-.015,0))],steel,12,.52)
    strap([(x-s*.083,.065,.058),(x-s*.074,.072,.124),(x,.08,.164),(x+s*.074,.072,.124),(x+s*.083,.065,.058)],.049,.022,brass if tier>1 else leather,Y)
    box((x+s*.082,.071,.107),(.015,.052,.035),brass)
    stud((x+s*.092,.071,.107),X,.009,dark)
if tier>1:
    for joint in sorted(origins):
        regalia.armor(joint,tier,lathe,cyl,box,tube,strap,stud,tor,sweep,charts)
pack()
if tier>1:
    regalia.write_layout(out)
mat=bpy.data.materials.new(suit)
mat.use_nodes=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
def assemble(name,items,pivot=V((0,0,0)),explode=False):
    verts=[];faces=[];paint=[];coords=[]
    for i,(_,vs,fs,uv,tints,_) in enumerate(items):
        start=len(verts)
        ofs=V((i%5,i//5,0)) if explode else V((0,0,0))
        verts.extend(V(v)-pivot+ofs for v in vs)
        faces.extend(tuple(k+start for k in f) for f in fs)
        coords.extend(c.uv(u,v) for c,u,v in uv)
        paint.extend(tints)
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces);mesh.update()
    assert not mesh.validate(),name
    mesh.uv_layers.new(name='Oilskin').data.foreach_set('uv',np.array(coords,dtype='f').ravel())
    attr=mesh.color_attributes.new(name='Ink',type='FLOAT_COLOR',domain='CORNER')
    for f,(c,g) in zip(mesh.polygons,paint):
        for j in f.loop_indices:
            v=verts[mesh.loops[j].vertex_index]+pivot
            attr.data[j].color=((c+.5)/16,g,v.z/2,1)
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),name
    assert all(f.calc_area()>1e-12 for f in bm.faces),name
    bm.to_mesh(mesh);bm.free();mesh.update()
    mesh.materials.append(mat)
    o=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(o)
    o.location=pivot
    return o
def select(obj):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True);bpy.context.view_layer.objects.active=obj
def remove(obj):
    data=obj.data
    bpy.data.objects.remove(obj,do_unlink=True);bpy.data.meshes.remove(data)
def output(name):
    n=nodes.new('ShaderNodeTexImage')
    n.image=bpy.data.images.new(name,2048,2048,alpha=False,float_buffer=True)
    n.image.colorspace_settings.name='Non-Color'
    nodes.active=n
    return n
def saveimg(n,key):
    data=np.empty(2048**2*4,'f')
    n.image.pixels.foreach_get(data)
    np.save(str(out/(key+'.npy')),data.reshape(2048,2048,4)[::-1,:,:3])
    im=n.image;nodes.remove(n);bpy.data.images.remove(im)
    print("SKIFF",key,'saved',flush=True)
def sculpt(o):
    # Subdivide while retaining the planar silhouette. Hammer dimples into the
    # helmet, pinch seams into the hide and sculpt bunching along fabric folds.
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=9,use_grid_fill=True)
    bm.normal_update()
    ns=[v.normal.copy() for v in bm.verts]
    for v,n in zip(bm.verts,ns):
        p=v.co;x,y,z=p
        k=round(x)+round(y)*5
        color=source[k][4][0][0]
        w=noise.noise(p*27,noise_basis='PERLIN_NEW')
        grit=noise.noise(p*113,noise_basis='PERLIN_NEW')
        crease=z+.013*sin(x*26+y*8)+.004*w
        if color==canvas:
            h=.0024*sin(crease*96+w*.7)+.00175*w+.00042*grit
            h-=.0020*exp(-((sin(crease*64+.4*w))/.17)**2)
        elif color in (steel,glove,leather):
            h=.00056*grit+.00087*w+.00054*sin(crease*117+2*w)
            h-=.00115*exp(-(sin(z*35)/.14)**2)
        else:
            h=.00046*grit+.0008*w-.0012*max(0,w-.32)*2
        v.co+=n*h
    for f in bm.faces:f.smooth=True
    print('SKIFF sculpt',len(bm.faces),'triangles',flush=True)
    bm.to_mesh(o.data);bm.free();o.data.update()
source=[p for p in parts if p[-1]]
if 'SKIFF_FINISH' not in os.environ:
    body=assemble('Assembly',parts)
    print("SKIFF",len(parts),"components",len(body.data.polygons),"triangles",flush=True)
    select(body)
    vc=nodes.new("ShaderNodeVertexColor");vc.layer_name='Ink'
    ao=nodes.new("ShaderNodeAmbientOcclusion");ao.samples=16;ao.inputs['Distance'].default_value=.105
    split=nodes.new("ShaderNodeSeparateXYZ");combine=nodes.new("ShaderNodeCombineXYZ")
    link(vc.outputs[0],split.inputs[0])
    link(split.outputs[0],combine.inputs[0]);link(split.outputs[1],combine.inputs[1]);link(ao.outputs['AO'],combine.inputs[2])
    emit=nodes.new("ShaderNodeEmission");link(combine.outputs[0],emit.inputs[0])
    link(emit.outputs[0],nodes.get("Material Output").inputs[0])
    tex=output('Palette, wear, ambient occlusion')
    bpy.ops.object.bake(type='EMIT',margin=4,margin_type='EXTEND')
    saveimg(tex,'Ink')
    remove(body)
    # Spread the pairs apart so rays never hit a strap or adjacent armor.
    low=assemble("Projection",source,explode=True)
    high=assemble("Sculpt",source,explode=True);sculpt(high)
    high.data.materials.clear()
    select(low);high.select_set(True)
    tex=output('Sculpted tangent normals')
    bpy.ops.object.bake(type='NORMAL',normal_space='TANGENT',use_selected_to_active=True,
        cage_extrusion=.006,max_ray_distance=.014,margin=4,margin_type='EXTEND')
    saveimg(tex,'Relief')
    remove(low)
    # Return the isolated pieces to the original positions in the source.
    for v in high.data.vertices:
        v.co.x-=round(v.co.x);v.co.y-=round(v.co.y)
    high.data.update()
    high.name="Sculpt | folded sailcloth and hammered steel"
    high.hide_render=True;high.hide_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'SkiffSculpt.blend'),compress=True)
else:
    shader=nodes.get('Principled BSDF')
    def tex(key,linear=False):
        t=nodes.new('ShaderNodeTexImage')
        t.image=bpy.data.images.load(str(out/(suit+key+'.png')))
        if linear:t.image.colorspace_settings.name='Non-Color'
        return t
    pigment=tex('')
    link(pigment.outputs[0],shader.inputs['Base Color'])
    m=tex('Surface',True)
    split=nodes.new("ShaderNodeSeparateXYZ");link(m.outputs[0],split.inputs[0])
    link(split.outputs[0],shader.inputs['Metallic'])
    inv=nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1
    link(m.outputs['Alpha'],inv.inputs[1]);link(inv.outputs[0],shader.inputs['Roughness'])
    bump=nodes.new('ShaderNodeNormalMap');bump.inputs['Strength'].default_value=.64
    link(tex('Normal',True).outputs[0],bump.inputs['Color'])
    link(bump.outputs[0],shader.inputs['Normal'])
    link(tex('Light').outputs[0],shader.inputs['Emission Color'])
    shader.inputs['Emission Strength'].default_value=5.5 if tier>1 else 3.0
    bpy.ops.object.select_all(action='DESELECT')
    low=[]
    for j in sorted(origins):
        o=assemble('GEO-'+suit+'-'+j,[p for p in parts if p[0]==j],origins[j])
        low.append(o);o.select_set(True);bpy.context.view_layer.objects.active=o
        o.data.color_attributes.remove(o.data.color_attributes['Ink'])
    bpy.ops.export_scene.fbx(filepath=str(out/(suit+'.fbx')),use_selection=True,bake_anim=False,
        apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
        use_triangles=True,path_mode='STRIP',object_types={'MESH'})
    with bpy.data.libraries.load(str(out/'SkiffSculpt.blend')) as (a,b):
        b.objects=[k for k in a.objects if k.startswith('Sculpt')]
    for high in b.objects:
        scene.collection.objects.link(high)
        high.hide_render=True;high.hide_set(True)
    def aim(o,target):o.rotation_euler=(V(target)-o.location).to_track_quat('-Z','Y').to_euler()
    def light(pos,color,energy,size):
        bpy.ops.object.light_add(type='AREA',location=pos)
        l=bpy.context.object;l.data.energy=energy;l.data.color=color;l.data.shape='DISK';l.data.size=size
        aim(l,(0,0,1))
    light((-2,-3.2,3.6),(1,.81,.63),230,2.45)
    light((2,-2,2.2),(.46,.76,1),100,2.3)
    light((-.84,1.7,2.3),(.29,.64,1),230,1.6)
    light((1,1.4,3.1),(1,.58,.31),190,1.4)
    scene.world=bpy.data.worlds.new('Dusk');scene.world.color=(.14,.17,.21)
    bpy.ops.object.camera_add();cam=scene.camera=bpy.context.object
    cam.data.type='ORTHO';cam.data.ortho_scale=2.01
    scene.render.resolution_percentage=100
    scene.render.resolution_x=600;scene.render.resolution_y=1080
    scene.render.film_transparent=True
    scene.cycles.samples=8
    scene.cycles.use_denoising=True
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    def render(name,where,target):
        cam.location=where;aim(cam,target)
        scene.render.filepath=str(out/(name+'.png'))
        bpy.ops.render.render(write_still=True)
    cam.location=(1.65,-4.7,1.49);aim(cam,(0,0,.91))
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=str(out/(suit+'.blend')),compress=True)
    if tier>1:cam.data.ortho_scale=2.06
    render('front',(0,-5,1.16),(0,0,.91))
    if tier==1:render('quarter',(2.75,-4.7,1.55),(0,0,.91))
    render('back',(-2.8,4.4,1.54),(0,0,.91))
    scene.render.resolution_x=scene.render.resolution_y=512
    cam.data.ortho_scale=.95 if tier>1 else .89
    render(suit+'Icon',(1.97,-4,2.06),(0,0,1.405))
