"""Tidal finds. Run in Blender 4.5 from the game root."""
import bpy, bmesh, random
from math import sin, cos, pi, tau, atan2
from mathutils import Vector as V, Euler
from mathutils.bvhtree import BVHTree
from pathlib import Path

here=Path(__file__).resolve().parent
res=here.parents[1]/'Assets/BelowTheSurface/Resources'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.fps=30
bpy.context.preferences.filepaths.save_version=0
white=(1,1,1)
Z=V((0,0,1))
X=V((1,0,0))
Y=V((0,1,0))
rnd=random.uniform

def angles(n):
    return [i*tau/n for i in range(n)]

def mix(a,b,t):
    return tuple(x+(y-x)*t for x,y in zip(a,b))

def face(ids,k,uv,tint,glow):
    F.append(ids)
    for i,(u,v) in zip(ids,uv):
        UV.append(((k%4+.024+u*.952)/4,(k//4+.024+v*.952)/4))
        c=tint(P[i]) if callable(tint) else tint
        g=glow(P[i]) if callable(glow) else glow
        C.append((*c,g))

def loft(rows,k,tint=white,glow=0,wrap=1,cap=True,project=None,vertical=False):
    n=len(rows[0])
    base=len(P)
    for row in rows:
        P.extend(map(V,row))
    for j in range(len(rows)-1):
        for i in range(n):
            a=base+j*n+i
            b=base+j*n+(i+1)%n
            ids=[a,b,b+n,a+n]
            u=(i*wrap/n)%1
            v=j/(len(rows)-1)
            w=v+1/(len(rows)-1)
            uv=[(u,v),(u+wrap/n,v),(u+wrap/n,w),(u,w)]
            if vertical: uv=[(y,x) for x,y in uv]
            if project: uv=project([P[h] for h in ids])
            face(ids,k,uv,tint,glow)
    if cap:
        for start in [base,base+(len(rows)-1)*n]:
            ids=list(range(start,start+n))
            uv=project([P[h] for h in ids]) if project else [(.5+.49*cos(a),.5+.49*sin(a)) for a in angles(n)]
            face(ids,k,uv,tint,glow)

def box(pos,size,k,r=.012,rot=(0,0,0),tint=white,g=0):
    h=V(size)*.5
    r=min(r,min(h)*.82)
    m=Euler(rot).to_matrix()
    origin=V(pos)
    rows=[]
    for z,d in [(-h.z,r*.66),(-h.z+r*.66,0),(h.z-r*.66,0),(h.z,r*.66)]:
        if far and d: continue
        pts=[]
        for a in angles(4):
            x=(h.x-r)*(1 if cos(a+.5)>0 else -1)
            y=(h.y-r)*(1 if sin(a+.5)>0 else -1)
            for t in ([.5] if far else [0,.5,1]):
                b=a+t*pi/2
                pts.append(origin+m@V((x+(r-d)*cos(b),y+(r-d)*sin(b),z)))
        rows.append(pts)
    def planar(ps):
        local=[m.transposed()@(p-origin) for p in ps]
        normal=(local[1]-local[0]).cross(local[2]-local[0])
        axis=max(range(3),key=lambda i:abs(normal[i]))
        a,b=sorted([i for i in range(3) if i!=axis],key=lambda i:-h[i])
        return [(.5+.5*p[a]/h[a],.5+.5*p[b]/h[b]) for p in local]
    loft(rows,k,tint,g,project=planar)

def frame(axis):
    t=V(axis).normalized()
    u=t.cross(Z if abs(t.z)<.85 else Y).normalized()
    return u,t.cross(u)

def lathe(p,profile,k,n=20,axis=Z,tint=white,g=0):
    t=V(axis).normalized()
    u,v=frame(t)
    ring=[u*cos(a)+v*sin(a) for a in angles(max(5,n//2) if far else n)]
    loft([[V(p)+t*h+r*w for w in ring] for h,r in profile],k,tint,g)

def disc(p,r,h,k,axis=Z,n=16,tint=white,g=0):
    b=min(h*.24,r*.15)
    prof=[(-h/2,r-b),(-h/2+b,r),(h/2-b,r),(h/2,r-b)]
    lathe(p,[(-h/2,r),(h/2,r)] if far or n<9 else prof,k,n,axis,tint,g)

def tube(path,r,k,n=7,tint=white,g=0):
    path=list(map(V,path))
    rows=[]
    u=None
    for i,p in enumerate(path):
        d=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
        u=frame(d)[0] if u is None else (u-u.dot(d)*d).normalized()
        v=d.cross(u)
        rad=r if isinstance(r,(float,int)) else r[i]
        rows.append([p+rad*(u*cos(a)+v*sin(a)) for a in angles(max(3,n//2) if far else n)])
    loft(rows,k,tint,g,vertical=True)

def arc(pos,r,a,b,thick,k,axis=Z,n=28,**kw):
    u,v=frame(axis)
    count=max(5,n//2) if far else n
    tube([V(pos)+r*(u*cos(a+(b-a)*i/count)+v*sin(a+(b-a)*i/count)) for i in range(count+1)],thick,k,**kw)

def lens(p,r,axis=-Y):
    p=V(p)
    for off,w,h,k in [(0,1,.24,8),(.13,.94,.16,7),(.22,.75,.07,11)]:
        disc(p+axis*r*off,w*r,h*r,k,axis,32)
    lathe(p,[(r*a,r*b) for a,b in [(.24,.61),(.33,.55),(.41,.38),(.45,.16)]],14,24,axis,g=.52)
    if far:return
    arc(p+axis*r*.24,r*.635,0,tau,.048*r,9,axis)
    u,v=frame(axis)
    for a in angles(12):
        disc(p+r*(axis*.21+.843*(u*cos(a)+v*sin(a))),.047*r,.052*r,8,axis,6)
    for j,a in enumerate(angles(8)):
        t=u*cos(a)+v*sin(a)
        tube([p+axis*r*.28+t*r*.62,p+axis*r*.31+t*r*.52,p+axis*r*.417+t*r*(.28 if j%2 else .16)],[r*.025,r*.075,r*.009],7,5)
    disc(p+axis*r*.45,r*.125,r*.065,7,axis,12)

def freight():
    for x in [-.55,.55]:
        box((x,0,.068),(.25,1.01,.13),8,.04)
    box((0,0,.374),(1.55,.926,.64),11,.078)
    for z,k,h in [(.135,9,.082),(.197,7,.032),(.565,7,.042),(.615,8,.052)]:
        box((0,0,z),(1.61,.98,h),k,.029)
    # Barrel vault and forged straps, curved across the beam.
    def lid(x,w,s,k):
        rows=[]
        count=10 if far else 22
        for dx,d in [(-w/2,-.012),(-w/2+.01,0),(w/2-.01,0),(w/2,-.012)]:
            rows.append([(x+dx,(.47+s+d)*cos(i*pi/count),.632+(.31+s+d)*sin(i*pi/count)) for i in range(count+1)])
        def project(ps):
            if abs(ps[0].x-ps[-1].x)<.00001:
                return [(.5+p.y/1.05,(p.z-.632)/.36) for p in ps]
            return [(.5+(p.x-x)/w,atan2(max(0,p.z-.632)/.31,p.y/.47)/pi) for p in ps]
        loft(rows,k,project=project)
    lid(0,1.55,0,2)
    for x in [-.723,-.416,.416,.723]:
        lid(x,.112,.023,8)
        lid(x,.07,.03,7)
        for s in [-1,1]:
            box((x,s*.471,.387),(.121,.068,.44),8,.02)
            box((x,s*.503,.39),(.073,.024,.426),7)
            if abs(x)<.5:
                box((x,s*.514,.565),(.158,.046,.204),9)
                box((x,s*.544,.56),(.107,.036,.144),11)
                disc((x,s*.561,.61),.025,.155,7,X)
                box((x,s*.567,.535),(.058,.024,.073),7)
            if not far:
                for z in [.255,.405,.515]:
                    disc((x,s*.518,z),.018,.018,8,Y,6)
    for s in [-1,1]:
        for x,w in [(0,.702),(-.572,.157),(.572,.157)]:
            box((x,s*.469,.38),(w,.035,.321),2)
        lens((0,s*.51,.41),.202,Y*s)
        if not far:
            for t in [-1,1]:
                for j in range(3):
                    box((t*(.265-j*.011),s*.493,.444-j*.058),(.165-j*.022,.018,.027),7,.007,(0,t*-.26,0))
            for j in range(1,6):
                a=pi*j/6
                disc((s*.782,.37*cos(a),.633+.23*sin(a)),.018,.024,7,X,8)
        box((s*.772,0,.393),(.046,.66,.308),2)
        for t in [-1,1]:
            disc((s*.807,t*.205,.438),.071,.06,7,X)
        tube([(s*.81,-.205,.44),(s*.874,-.205,.43),(s*.89,-.185,.325),(s*.89,-.146,.307),(s*.89,.146,.307),(s*.89,.185,.325),(s*.874,.205,.43),(s*.81,.205,.44)],.026,9,10)
    if not far:
        for j in range(1,10):
            a=j*pi/10
            tube([(-.663,.47*cos(a),.632+.31*sin(a)),(.663,.47*cos(a),.632+.31*sin(a))],.006,11,5)
        lens((0,0,.935),.146,Z)

def cask():
    def width(z): return .321+.081*sin(pi*z/.94)
    n=16
    for j,a in enumerate(angles(n)):
        rows=[]
        for i in range(5 if far else 11):
            z=i*.092*(2.5 if far else 1)+.008
            w=width(z)
            rows.append([(r*cos(a+b*pi/n),r*sin(a+b*pi/n),z) for r,b in
                        [(w-.038,-.976),(w-.008,-.976),(w,-.915),(w,0),(w,.915),(w-.008,.976),(w-.038,.976)]])
        loft(rows,[0,0,1,0,3,0,1,0][j%8],mix((.59,.52,.43),white,rnd(.25,1)),vertical=True)
    for z,h in [(.064,.083),(.253,.069),(.678,.069),(.869,.083)]:
        w=width(z)
        def band(low,high,offset,k):
            # Hollow hoop so its cap never cuts through the wooden lid.
            profile=[(low,-.008),(low,offset),(high,offset),(high,-.008),(low,-.008)]
            loft([[(cos(a)*(width(y)+d),sin(a)*(width(y)+d),y) for a in angles(20 if far else 40)]
                  for y,d in profile],k,cap=False)
        band(z-h*.5,z+h*.5,.012,8)
        for y in [z-h*.5,z+h*.5]:
            band(y-.007,y+.007,.016,7)
        if not far:
            for a in angles(16):
                d=V((cos(a),sin(a),0))
                disc(Z*z+d*(w+.014),.015,.014,7,d,7)
    disc((0,0,.879),.3,.039,0,Z,32)
    for i in range(-3,4):
        x=i*.08
        box((0,x,.903),(2*(.299**2-(abs(x)+.018)**2)**.5,.079,.018),1 if i%2 else 0,.004)
    disc((.137,.085,.915),.054,.026,8)
    disc((.137,.085,.93),.039,.022,1)
    # Twisted hawser with a slack bight across the front.
    for side in [-1,1]:
        for sign in [-1,1]:
            disc((sign*.265,side*.299,.589),.055,.055,7,V((sign*.68,side*.74,0)))
        for j in range(1 if far else 3):
            path=[]
            count=12 if far else 72
            for i in range(count+1):
                t=i/count
                a=(2*t-1)*.735
                twist=t*9*tau+j*tau/3
                w=.425+.012*cos(twist)
                path.append((w*sin(a),side*w*cos(a),.588-.234*sin(pi*t)+.012*sin(twist)))
            tube(path,.021 if far else .012,12,5,tint=mix((.51,.35,.19),white,j*.36+.15))
        lens((0,side*.402,.519),.098,Y*side)
    if not far:
        for a in angles(8):
            disc((.314*cos(a),.314*sin(a),.93),.009,.008,8,Z,6)

def wreckage():
    box((0,0,.071),(1,.805,.133),3,.022)
    for s in [-1,1]:
        for i in range(4):
            box((s*.471,0,.195+i*.138),(.064,.809,.135),0 if i%2 else 1,.011)
        for t in [-1,1]:
            box((s*.455,t*.394,.38),(.115,.117,.729),2,.014)
            for z in [.126,.65]:
                box((s*.453,t*.395,z),(.158,.16,.108),8)
                if not far:
                    for dx,dy in [(s*.083,0),(0,t*.084)]:
                        disc((s*.453+dx,t*.395+dy,z),.023,.013,7,X if dx else Y,8)
            box((s*.458,t*.394,.744),(.136,.136,.028),7)
        box((s*.507,0,.41),(.048,.875,.102),2,.013,(.54,0,0))
        box((0,s*.411,.112),(1.042,.073,.075),8)
    for i in range(4):
        box((0,.398,.196+.14*i),(.877,.06,.132),1 if i%2 else 0)
    box((0,-.4,.204),(.877,.06,.142),0)
    # Torn front boards, with alternating sharp and receded fibres.
    for side in [-1,1]:
        for j in range(3):
            x=side*.442
            end=side*(.019+j*.143)+(.09 if side<0 else .06)
            z=.278+j*.14
            path=[(x,z)]+[(end+rnd(-.035,.024)+side*(i%2)*.068,z+.133*i/8) for i in range(9)]+[(x,z+.133)]
            loft([[(a,y,b) for a,b in path] for y in [-.43,-.37]],1 if j==2 else 0,
                 project=lambda ps:[(p.x+.5,(p.z-z)/.133) for p in ps])
    box((0,0,.32),(.846,.724,.283),3)
    for i in range(3):
        box((0,.295-i*.016,.806+i*.147),(.918,.118,.144),[2,0,1][i],.012,(.11,0,0))
    for s in [-1,1]:
        box((s*.335,.209,.925),(.079,.043,.464),8,.011,(.11,0,0))
        box((s*.335,.421,.623),(.086,.05,.208),8)
        disc((s*.335,.383,.725),.054,.161,7,X)
        disc((s*.335,.383,.725),.036,.184,8,X)
        box((s*.335,.354,.817),(.078,.036,.209),9,.007,(.18,0,0))
        if not far:
            for z in [.824,1.05]:
                disc((s*.335,.188-(z-.925)*.11,z),.016,.023,7,Y,7)
    random.seed(46)
    for i in range(42):
        x,y=rnd(-.348,.348),rnd(-.289,.185)
        base=.464+.033*(y+.29)+.017*cos(x*7)
        d=V((rnd(-.45,.45),rnd(-.45,.45),1)).normalized()
        if i<9:
            d=Z
            base=.461+i*.0014
        count=random.randint(4,11) if i<9 else 1
        for j in ([count-1] if far else range(count)):
            disc((x,y,base+(j*.019 if not far else j*.0095)),.067,.0188 if not far else count*.019,7 if i%6 else 9,d,14)
            if j==count-1 and not far and i<9:
                disc((x,y,base+j*.019+.01),.049,.004,9,Z,14)
                box((x,y,base+j*.019+.013),(.054,.054,.008),7,.002,(0,0,.785))
    for x,y,k in [(-.214,-.065,13),(.2,-.178,14),(.03,.056,15)]:
        lathe((x,y,.578),[(-.12,.025),(.014,.101),(.037,.099),(.088,.05)],k,8,V((x*1.8,.13,1)),g=.31)
    if far:return
    path=[]
    for i in range(35):
        t=i/34
        a=t*pi
        p=(-.35+.668*t,-.375-.122*sin(a)**.46,.668-.455*sin(a))
        path.append(p)
        lathe(p,[(-.02,.009),(-.013,.019),(0,.022),(.013,.019),(.02,.009)],10 if i%5 else 7,9)
    tube(path,.006,7,5)
    for end in [path[0],path[-1]]:
        disc(end,.031,.142,7,Y,9)
    for x in [-.361,.364]:
        box((x,-.438,.418),(.052,.035,.52),2)
        for z in [.216,.551]:
            disc((x,-.46,z),.014,.014,7,Y,7)


def stone(p,r,k=4):
    n=7 if far else 12
    ring=[(cos(a)*rnd(.83,1.12),sin(a)*rnd(.85,1.1),rnd(-.08,.08)) for a in angles(n)]
    rows=[]
    for z,s in [(-.72,.54),(-.25,1),(.34,.91),(.8,.65),(1,.24)]:
        rows.append([V(p)+V((x*s*r[0],y*s*r[1],(z+d)*r[2])) for x,y,d in ring])
    loft(rows,k,lambda q:mix((.061,.072,.135),(.43,.61,.62),max(0,min(1,(q.z-p[2])/r[2]))))

def bed(w):
    stone((0,0,w*.1),(w*.91,w*.91,w*.29))
    for a in angles(10):
        r=rnd(.214,.34)*w
        stone((cos(a)*.725*w,sin(a)*.723*w,.086*w),(r*1.16,r,r*rnd(.7,1.04)),random.choice([4,4,5]))
    if not far:
        bed_tree=BVHTree.FromPolygons(P,F)
        for a in angles(19):
            p=V((cos(a),sin(a),0))*w*rnd(.71,.94)+Z*w*.183
            for j in range(3):
                r=w*rnd(.017,.052)
                hit=bed_tree.ray_cast(p+V((rnd(-r,r)*2,rnd(-r,r)*2,1)),-Z)[0]
                if hit is None:continue
                lathe(hit-Z*(r*.73),[(0,r),(.08*w,r*.78),(.104*w,r*.89),(.105*w,r*.51),(.081*w,.31*r)],12,7,V((rnd(-.45,.45),rnd(-.45,.45),1)))

def fronds(origin,a,size):
    for j in range(4 if far else 7):
        b=a+j*2.4
        h=size*rnd(.41,1)
        d=V((cos(b),sin(b),0))
        t=Z.cross(d)
        rows=[]
        spine=[]
        for i in range(9):
            f=i/8
            w=(.012+.137*sin(pi*f)**.67)*h
            p=origin+h*(Z*(f-.14*f**4)+d*(.55*f*f+.061*sin(f*tau))+t*(.07*sin(f*5)))
            spine.append(p)
            rows.append([p+t*w,p+d*w*.25,p-t*w,p-d*w*.25])
        loft(rows,13,lambda p:mix((.046,.14,.23),(.49,.94,.41),min(1,(p.z-origin.z)/h)))
        if not far:tube(spine,.006*h,14,4,g=.22)

def geode():
    bed(.727)
    def crystal(base,h,r,d):
        direction=V(d).normalized()
        u,v=frame(direction)
        facets=[(cos(a)*u+sin(a)*v)*rnd(.92,1.08) for a in angles(6)]
        rows=[]
        for t,w in [(0,.74),(.31,1),(.73,.94),(.79,.871),(.987,.116),(1,.021)]:
            rows.append([base+direction*(t*h+rnd(-.056,.056)*h*(.29<t<.88))+f*r*w+u*t*t*.19*r for f in facets])
        def progress(p):return max(0,min(1,(p-base).dot(direction)/h))
        def tint(p):
            t=progress(p)
            return mix((.12,.049,.35),(.19,.53,1),t*1.62) if t<.617 else mix((.19,.53,1),(.94,1,.97),(t-.617)*2.61)
        loft(rows,14,tint,lambda p:.07+.37*progress(p)**3)
        if far or h<.28:return
        for i in range(6):
            points=[row[i] for row in rows]
            tube(points,[.0008,r*.022,r*.011,.002,.001,.0003],14,4,g=.51)
            if i%2==0:
                a=points[1].lerp(points[2],.19)
                b=points[1].lerp(points[2],.63)
                c=rows[2][(i+1)%6].lerp(points[2],.65)
                tube([a,b,c],[.0005,r*.029,.0006],10,4,g=.48)
    random.seed(18)
    crystal(V((-.062,.072,.16)),1.45,.191,(-.16,.12,1))
    crystal(V((.201,.037,.159)),1.111,.153,(.411,.072,1))
    for j,a in enumerate(angles(10)):
        d=V((cos(a),sin(a),0))
        crystal(d*.283+Z*.132,rnd(.366,.83),rnd(.083,.137),Z+d*rnd(.34,.78))
        if not far:
            crystal(d*.4+Z*.139,.295+.115*sin(a),.066,Z+d*1.09)
    for a in [0,1.87,3.43,4.89]:
        fronds(V((cos(a)*.447,sin(a)*.447,.141)),a,.39)

def colony():
    bed(.414)
    random.seed(347)
    for a in [0,1.78,3.35,4.81]:
        fronds(V((cos(a)*.213,sin(a)*.213,.089)),a,.38)
    # Planar sea fans with thicker, irregular basal branches.
    def fan(p,angle,h,r,depth):
        d=V((sin(angle),rnd(-.29,.29),cos(angle)))
        mid=p+(d+V((rnd(-.27,.27),0,0)))*h*.47
        end=p+d*h
        tube([p,mid,end],[r,r*.85,r*.672],12,8,
             tint=lambda q:mix((.67,.045,.094),(1,.56,.28),min(1,q.z)),g=.133)
        if depth==0:
            disc(end,r*.891,1.66*r,15,d,8,g=.53)
            return
        fan(end,.644*angle+rnd(-.25,.25),h*.713,r*.698,depth-1)
        fan(mid,angle+random.choice([-1,1])*rnd(.57,1.07),h*.865,r*.632,depth-1)
    for i in [-1,0,1]:
        random.seed(516+i)
        fan(V((.072*i,.08,.086)),i*.539,.256-abs(i)*.043,.032,3 if far else 5)
    random.seed(118)
    for i,a in enumerate(angles(12)):
        t=V((cos(a),sin(a),0))
        h=rnd(.153,.39)
        base=t*.15+Z*.083
        d=(Z+t*rnd(.28,.799)).normalized()
        r=rnd(.039,.072)
        u,v=frame(d)
        def colour(q):
            f=min(1,max(0,(q-base).dot(d)/h))
            return mix((.21,.064,.355),(.87,.31,.65),f) if f<.81 else mix((.79,.26,.57),(1,.88,.36),(f-.81)/.19)
        rows=[]
        for f,w in [(0,.68),(.37,.489),(.73,.66),(.89,1),(.968,1.161),(1,1.08),(.97,.81),(.87,.67),(.68,.26)]:
            p=base+d*h*f+t*.033*sin(pi*f)
            rows.append([p+(u*cos(b)+v*sin(b))*r*w+d*f**3*.006*sin(b*5+a) for b in angles(10 if far else 20)])
        loft(rows,12,colour,lambda q:.09+.49*max(0,(q-base).dot(d)/h)**5)
        disc(base+d*h*.836+t*.014,r*.46,r*.61,14,d,10,g=.71)

def build(name,generate):
    global P,F,UV,C
    P,F,UV,C=[],[],[],[]
    random.seed(198)
    generate()
    me=bpy.data.meshes.new(name)
    me.from_pydata(P,[],F)
    uv=me.uv_layers.new(name='Atlas')
    uv.data.foreach_set('uv',[x for pair in UV for x in pair])
    colors=me.color_attributes.new(name='Patina',type='BYTE_COLOR',domain='CORNER')
    for j,c in enumerate(C): colors.data[j].color=c
    bm=bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    for f in bm.faces:f.smooth=True
    for e in bm.edges:e.smooth=e.calc_face_angle(pi)<(.74 if name.startswith('Geode') else 1.02)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(me)
    bm.free()
    me.update()
    tree=BVHTree.FromPolygons([v.co for v in me.vertices],[p.vertices[:] for p in me.polygons],all_triangles=True)
    paint=me.color_attributes['Patina'].data
    cache={}
    for i,l in enumerate(me.loops):
        n=l.normal
        key=(l.vertex_index,*[round(c,2) for c in n])
        if key not in cache:
            pt=me.vertices[l.vertex_index].co+n*.001
            u,v=frame(n)
            occ=0
            for a in angles(7):
                distance=tree.ray_cast(pt,(n*.78+u*cos(a)+v*sin(a)).normalized(),.195)[3]
                if distance is not None:occ+=1-distance/.195
            cache[key]=1-occ*.101
        dye=paint[i].color
        paint[i].color=(*[c*cache[key] for c in dye[:3]],dye[3])
    ob=bpy.data.objects.new(name,me)
    scene.collection.objects.link(ob)
    print(name,len(me.polygons),flush=True)
    return ob

objects=[]
for far in [False,True]:
    for fn in [freight,cask,wreckage,geode,colony]:
        objects.append(build(fn.__name__.capitalize()+('Far' if far else ''),fn))
bpy.ops.export_scene.fbx(filepath=str(res/'Tides/Relics.fbx'),object_types={'MESH'},
    apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',
    bake_space_transform=True,bake_anim=False,path_mode='STRIP',colors_type='LINEAR')
mat=bpy.data.materials.new('Drowned enamel | wreck atlas')
mat.use_nodes=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
bs=nodes.get('Principled BSDF')
bs.inputs['Roughness'].default_value=.38
attr=nodes.new('ShaderNodeVertexColor')
attr.layer_name='Patina'
attr.location=(-700,420)
mul=nodes.new('ShaderNodeMixRGB')
mul.location=(-295,403)
mul.blend_type='MULTIPLY'
mul.inputs[0].default_value=1
link(attr.outputs['Color'],mul.inputs[2])
for j,name in enumerate(['Pigment','Relief']):
    tex=nodes.new('ShaderNodeTexImage')
    tex.location=(-804,151-j*338)
    tex.image=bpy.data.images.load(str(res/('Discoveries/'+name+'.png')))
    if j:
        tex.image.colorspace_settings.name='Non-Color'
        normal=nodes.new('ShaderNodeNormalMap')
        normal.location=(-292,-170)
        normal.inputs['Strength'].default_value=.46
        link(tex.outputs[0],normal.inputs['Color'])
        link(normal.outputs[0],bs.inputs['Normal'])
    else:link(tex.outputs[0],mul.inputs[1])
    tex.image.pack()
link(mul.outputs[0],bs.inputs['Base Color'])
link(mul.outputs[0],bs.inputs['Emission Color'])
link(attr.outputs['Alpha'],bs.inputs['Emission Strength'])
for i,ob in enumerate(objects):
    ob.data.materials.append(mat)
    ob.hide_render=ob.hide_viewport=i>=5
    ob.location=[(-1.104,.932,0),(-1.484,-.969,0),(-.084,-.994,0),(1.081,.867,0),(1.24,-.998,0)][i%5]
    ob.rotation_euler.z=[-.21,.234,-.12,.1,.315][i%5]
bpy.ops.mesh.primitive_plane_add(size=200)
floor=bpy.context.object
floor.name='Studio | exclude from export'
floor.location.z=-.009
base=bpy.data.materials.new('Deep blue')
base.use_nodes=True
base.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.009,.038,.059,1)
floor.data.materials.append(base)
scene.world=bpy.data.worlds.new('Lagoon')
scene.world.color=(.112,.193,.265)
def look(ob,p):ob.rotation_euler=(V(p)-ob.location).to_track_quat('-Z','Y').to_euler()
for xyz,c,power,size in [((-3,-4,6),(1,.848,.653),665,4),((4,-2,3),(.489,.776,1),316,3),((0,4,4),(.31,.817,1),800,3)]:
    bpy.ops.object.light_add(type='AREA',location=xyz)
    l=bpy.context.object
    look(l,(0,0,.4))
    l.data.energy=power
    l.data.color=c
    l.data.shape='DISK'
    l.data.size=size
bpy.ops.object.camera_add(location=(1.22,-9,6.38))
cam=scene.camera=bpy.context.object
look(cam,(0,0,.474))
cam.data.type='ORTHO'
cam.data.ortho_scale=4.86
scene.render.engine='CYCLES'
scene.cycles.samples=14
scene.cycles.max_bounces=3
scene.cycles.use_denoising=True
scene.view_settings.look='AgX - Medium High Contrast'
scene.render.resolution_x=1540
scene.render.resolution_y=1100
scene.render.filepath=str(here/'Finds.png')
bpy.ops.wm.save_as_mainfile(filepath=str(here/'Relics.blend'),compress=True)
bpy.ops.render.render(write_still=True)
