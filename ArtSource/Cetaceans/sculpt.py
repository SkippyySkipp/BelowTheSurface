"""Blender 5.2. Sculpted cetaceans with articulated lower jaws.
blender -b -t 6 -P ArtSource/Cetaceans/sculpt.py
The Unity mesh stores the same per-vertex lower jaw and pectoral influences."""
import bpy,bmesh,struct,random
from math import *
from pathlib import Path
from mathutils import Vector
here=Path(__file__).resolve().parent
out=here.parents[1]/'Assets/BelowTheSurface/Resources/Cetaceans'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
bpy.context.preferences.filepaths.save_version=0
def curve(knots,t):
    i=0
    while i<len(knots)-2 and knots[i+1][0]<t:i+=1
    a,b=knots[i:i+2]; l=knots[max(0,i-1)];r=knots[min(i+2,len(knots)-1)]
    d=b[0]-a[0];q=min(1,max(0,(t-a[0])/d))
    return [(1-q)**2*((1+2*q)*x+q*d*(y-j)/(b[0]-l[0]))+q*q*((3-2*q)*y-(1-q)*d*(k-x)/(r[0]-a[0])) for j,x,y,k in zip(l[1:],a[1:],b[1:],r[1:])]
def patch(n,m,fn):
    if distant:
        n=max(2,round(n*.44))
        m=max(3,round(m*.44))
    start=len(V)
    for i in range(n+1):
        for j in range(m+1):
            p,uv,jaw,fin=fn(i/n,j/m)
            V.append(tuple(x*L for x in p));D.append((*uv,jaw,fin))
            if i and j:
                a=start+(i-1)*(m+1)+j-1
                F.append((a,a+m+1,a+m+2,a+1))
def ink(i):return ((i+.5)/12,.95)
def bead(p,r,color,jaw=0,n=12):
    def fn(t,v):
        a=t*2*pi;b=(v-.5)*pi*.999
        return (p[0]+r[0]*cos(a)*cos(b),p[1]+r[1]*sin(a)*cos(b),p[2]+r[2]*sin(b)),ink(color) if isinstance(color,int) else color,jaw,0
    patch(n,n//2,fn)
def make(name,whale,length,far=False):
    global L,V,D,F,distant
    distant=far
    L=length; V=[];D=[];F=[]
    rng=random.Random(382)
    # nose fraction, half beam, dorsal rise, ventral fall, jaw-line height
    stations=[(0,.001,.001,.001,.014),(.005,.023,.011,.012,.014),(.028,.054,.023,.028,.010),
        (.086,.079,.042,.053,.000),(.163,.088,.062,.079,-.012),(.217,.093,.083,.086,-.016),
        (.26,.096,.096,.095,-.011),(.34,.099,.106,.106,-.006),(.43,.094,.101,.097,0),
        (.56,.073,.080,.079,.002),(.68,.05,.065,.051,.004),(.79,.028,.045,.036,.002),
        (.887,.016,.029,.022,0),(.957,.014,.011,.01,0),(.979,.002,.002,.002,0)] if whale else [
        (0,.001,.001,.001,.006),(.006,.016,.011,.012,.005),(.036,.023,.016,.018,.003),
        (.066,.029,.018,.026,.002),(.076,.035,.025,.031,.002),(.088,.043,.059,.039,.004),
        (.115,.056,.078,.054,.009),(.141,.063,.081,.07,.013),(.185,.072,.093,.079,.004),
        (.247,.083,.105,.09,-.001),(.33,.086,.106,.089,0),(.41,.079,.094,.081,.003),
        (.5,.066,.082,.067,.006),(.65,.041,.06,.048,.006),(.79,.023,.042,.029,.001),
        (.9,.013,.023,.017,0),(.953,.012,.009,.008,0),(.98,.001,.001,.001,0)]
    end=stations[-1][0];hinge=.242 if whale else .128
    def jaw(x):return max(0,1-x/hinge)
    def at(x,a,lower=False):
        w,h,b,z=curve(stations,x)
        if lower and whale and x<.58:
            b*=1+.012*cos(2*(37+4*sin(5*x))*a)*sin(min(pi,x/.58*pi))
        return x,w*sin(a)*(1+(.036 if whale else .013)*jaw(x)*lower),z+cos(a)*(-b if lower else h)
    for lo in [False,True]:
        def surface(t,v):
            x=end*(.5-.5*cos(pi*t))
            a=pi*(v-.5)
            X,Y,Z=at(x,a,lo)
            weight=jaw(x) if lo else 0
            if x<hinge:Z+=(-1 if lo else 1)*jaw(x)*.00089*abs(sin(a))**5
            coord=((-pi if half==0 else pi)-a) if lo else a
            return (X,Y,Z),(.01+.98*x,.36+.34*coord/pi),weight,0
        # split underside at the ventral seam
        for half in range(2):patch(158 if whale else 120,36 if whale else 24,lambda t,v:surface(t,(v+half)*.5))
        def palate(t,v):
            x=hinge*t;w,h,b,z=curve(stations,x)
            return (x,w*(v*2-1),z+(.001 if not lo else -.001)*jaw(x)),ink(7 if lo else 0),jaw(x) if lo else 0,0
        patch(40,4,palate)
    for side in [-1,1]:
        for lo in [False,True]:
            def lip(t,v):
                x=t*hinge;w,h,b,z=curve(stations,x)
                a=v*tau; r=.00068+.0014*sin(pi*t)
                return (x,side*(w*(1+.024*jaw(x)*lo)+r*cos(a)),z+r*sin(a)+(-1 if lo else 1)*.0008*jaw(x)),ink(1),jaw(x)*lo,0
            patch(40,8,lip)
        for k in range(0 if distant else (63 if whale else 20)):
            x=hinge*(.09+.80*k/(63 if whale else 20))
            w,h,b,z=curve(stations,x)
            def tooth(t,v):
                r=(.0021 if whale else .00145)*(1-t*.86)
                return (x+r*cos(v*tau),side*(w*.91+r*sin(v*tau)),z-t*jaw(x)*(.018 if whale else .004)),ink(4 if whale else 3),0,0
            patch(2,6,tooth)
        # Recessed eye socket, folded lids and a warm iris beneath a dark dome.
        x=.258 if whale else .153
        w,h,b,z=curve(stations,x)
        r=.0105 if whale else .015
        z+=r*.81
        def eyeplane(dx,dz):
            W,H,B,Z=curve(stations,x+dx*r)
            return W*sqrt(max(0,1-((z+dz*r-Z)/H)**2))
        for upper in [False,True]:
            def lid(t,v):
                a=pi*t
                dx=1.52*cos(a)
                dz=(1.1 if upper else -.91)*sin(a)+.08*dx
                bulk=(.089+(.246 if upper else .107)*sin(a))
                dx+=bulk*cos(v*tau)*cos(a)
                dz+=bulk*cos(v*tau)*sin(a)
                return (x+r*dx,side*(eyeplane(dx,dz)+r*(.02+bulk*sin(v*tau))),z+r*dz),ink(8 if upper or whale else 9),0,0
            patch(32,10,lid)
        for dx,dz,offset,rx,ry,rz,col in [(0,0,.03,1.41,.52,1.08,1),(-.09,.0,.33,1.045,.48,.98,10),
                (-.11,-.055,.42,.972,.49,.9,6),(-.2,.015,.59,.698,.46,.77,2),
                (-.49,.37,.97,.194,.08,.186,3),(.084,-.25,1.0,.074,.048,.074,3)]:
            bead((x+r*dx,side*(eyeplane(0,0)+r*(offset-.14)),z+r*dz),(rx*r,ry*r,rz*r),col,n=24 if rx>.3 else 12)
    # Recessed paired nares for the baleen whale, single crescent for dolphin.
    vent=.234 if whale else .205
    for side in ([-1,1] if whale else [0]):
        def rim(t,v):
            a=t*tau; q=v*tau
            x=vent+(.009+.0012*cos(q))*sin(a)
            y=side*(.008+.003*sin(a))+((.0038 if whale else .012)+.002*cos(q))*cos(a)
            w,h,b,z=curve(stations,x)
            return (x,y,z+h*sqrt(1-(y/w)**2)+.0005+.0012*sin(q)),ink(1),0,0
        patch(26,8,rim)
        ww,hh,bb,zz=curve(stations,vent)
        bead((vent,side*.008,zz+hh),(.008,.004 if whale else .011,.0008),2)
    if whale:
        for j in [-2,-1,0,1,2]:
            for i in range(8 if j else 10):
                x=.024+.019*i+rng.uniform(-.003,.003);a=j*.54+.095*sin(i*1.1+j)
                c=at(x,a);r=rng.uniform(.0031,.0069)*(1-.28*i/10)
                bead(c,(r*1.59,r,r*.86),8 if j else 9,n=16)
                if rng.random()<.26:bead((x,c[1]+sin(a)*r*.85,c[2]+cos(a)*r*.85),(r*.39,)*3,5,n=8)
        for side in [-1,1]:
            for j in range(15):
                x=rng.uniform(.023,.124)
                c=at(x,side*rng.uniform(.62,1.38),True)
                bead(c,(rng.uniform(.0013,.0033),)*3,5 if j%3 else 4,jaw(x),8)
    # Cross sections along a hydrofoil: span, leading edge, trailing edge, lift, thickness.
    def foil(knots,side,role):
        def section(t,v):
            a=tau*v;lead,trail,lift,depth=curve(knots,t)
            scallop=.006*sin(15*pi*t)*sin(pi*t) if whale and role==1 else 0
            chord=(1-cos(a))*.5
            x=lead+(trail-lead)*chord+scallop*(1-chord)
            if role==2 and whale:x+=.002*sin(42*pi*t)*chord
            height=depth*sin(a)*(1.2-.45*chord) + (0 if role==0 else .008*sin(pi*chord)*sin(pi*t))
            if role==0:p=(x,height,lift)
            else:p=(x,side*(t*span+root),lift+height)
            uv=(.018+.464*t+(.5 if v>.5 and role else 0),.722+.064*role+.052*chord)
            return p,uv,0,t if role==1 else 0
        # Separate islands at both edges so the pale underside never bleeds across a face.
        for half in range(2):
            def skin(t,v):
                return section(t,(half+min(.999999,max(.000001,v)))*.5)
            patch(52 if whale else 36,14,skin)
    root=0;span=0
    foil([(0,.535,.71,.061,.016),(.3,.567,.685,.086,.012),(.62,.6,.645,.103,.009),(.9,.631,.653,.122,.004),(1,.660,.661,.125,.0002)] if whale else
         [(0,.411,.594,.067,.021),(.28,.443,.575,.114,.016),(.65,.484,.534,.165,.008),(.93,.537,.557,.188,.004),(1,.57,.571,.19,.0002)],0,0)
    for side in [-1,1]:
        root=.067 if whale else .043;span=.285 if whale else .145
        foil([(0,.299,.398,-.024,.017),(.21,.319,.425,-.059,.017),(.55,.366,.461,-.094,.012),(.82,.421,.48,-.116,.006),(.96,.465,.494,-.112,.003),(1,.498,.499,-.105,.0003)] if whale else
            [(0,.235,.32,-.026,.016),(.35,.254,.34,-.055,.013),(.7,.296,.35,-.077,.008),(.91,.342,.366,-.082,.004),(1,.383,.384,-.076,.0003)],side,1)
        root=0;span=.183 if whale else .138
        foil([(0,.913,.971,0,.011),(.13,.917,.996,-.002,.012),(.47,.933,.991,-.006,.009),(.8,.969,1.006,-.001,.005),(1,1.025,1.026,.012,.0002)],side,2)
    return finish(name,V,F,D,whale)
def finish(name,V,F,D,whale):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(V,[],F);mesh.update()
    uv=mesh.uv_layers.new(name='Skin')
    wt=mesh.uv_layers.new(name='Jaw and pectoral')
    for loop in mesh.loops:
        d=D[loop.vertex_index]
        uv.data[loop.index].uv=d[:2]
        wt.data[loop.index].uv=d[2:]
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00001*L)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    # Dorsal roots terminate inside the body. Open shells can be classified
    # inside-out by recalc, so check their broad faces against the centreline.
    bm.normal_update()
    uv_layer=bm.loops.layers.uv[0]
    dorsal=[f for f in bm.faces if .716 < f.loops[0][uv_layer].uv.y < .78]
    if sum(f.normal.y*f.calc_center_median().y*f.calc_area() for f in dorsal)<0:
        bmesh.ops.reverse_faces(bm,faces=dorsal)
        bm.normal_update()
    bm.to_mesh(mesh);bm.free()
    for p in mesh.polygons:p.use_smooth=True
    mesh.update()
    obj=bpy.data.objects.new(name,mesh);scene.collection.objects.link(obj)
    mesh.calc_loop_triangles()
    index={};tri=[]
    for t in mesh.loop_triangles:
        for n in (t.loops[0],t.loops[2],t.loops[1]):
            v=mesh.vertices[mesh.loops[n].vertex_index]
            x,y,z=v.co;nx,ny,nz=v.normal
            packed=struct.pack('<10f',y,z,L*.5-x,ny,nz,-nx,*mesh.uv_layers[0].data[n].uv,*mesh.uv_layers[1].data[n].uv)
            tri.append(index.setdefault(packed,len(index)))
    with open(out/(name+'.bytes'),'wb') as file:
        file.write(struct.pack('<II',len(index),len(tri)))
        file.write(b''.join(index))
        file.write(struct.pack('<%dI'%len(tri),*tri))
    print(name,'vertices',len(index),'triangles',len(tri)//3)
    if distant:
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(mesh)
        return
    mat=bpy.data.materials.new(name+' wet skin');mat.use_nodes=True
    nodes=mat.node_tree.nodes;link=mat.node_tree.links.new
    bs=nodes.get('Principled BSDF')
    def tex(role,y):
        t=nodes.new('ShaderNodeTexImage')
        t.location=(-900,y)
        t.image=bpy.data.images.load(str(out/(name+role+'.png')))
        if role!='Skin':t.image.colorspace_settings.name='Non-Color'
        t.image.pack()
        return t.outputs[0]
    n=nodes.new('ShaderNodeNormalMap');n.location=(-370,-400)
    link(tex('Normal',-480),n.inputs['Color']);link(n.outputs[0],bs.inputs['Normal'])
    sep=nodes.new('ShaderNodeSeparateColor');sep.location=(-530,0)
    link(tex('Finish',-90),sep.inputs[0]);link(sep.outputs[1],bs.inputs['Roughness'])
    mix=nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.location=(-330,300)
    link(tex('Skin',340),mix.inputs[1]);link(sep.outputs[2],mix.inputs[2])
    pigment=mix.outputs[0]
    if not whale:
        rake=nodes.new('ShaderNodeMixRGB');rake.location=(-125,330)
        link(sep.outputs[0],rake.inputs[0]);link(pigment,rake.inputs[1]);rake.inputs[2].default_value=(.61,.69,.69,1)
        pigment=rake.outputs[0]
    link(pigment,bs.inputs['Base Color']);mesh.materials.append(mat)
    obj.shape_key_add(name='Rest')
    key=obj.shape_key_add(name='Gape')
    for loop in mesh.loops:
        key.data[loop.vertex_index].co.z=mesh.vertices[loop.vertex_index].co.z-L*.043*mesh.uv_layers[1].data[loop.index].uv.x
    return obj
make('HumpbackFar',True,14,True)
make('BottlenoseFar',False,2.85,True)
whale=make('Humpback',True,14)
dolphin=make('Bottlenose',False,2.85)
scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.11,.18,.24)
def aim(o,target):o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(-2,-20,6))
cam=scene.camera=bpy.context.object;cam.data.type='ORTHO'
for loc,powr in [((3,-7,10),2400),((4,5,5),3100),((-3,-7,-2),800)]:
    bpy.ops.object.light_add(type='AREA',location=loc)
    sun=bpy.context.object;sun.data.energy=powr;sun.data.shape='DISK';sun.data.size=7;aim(sun,(5,0,0))
scene.render.engine='CYCLES';scene.cycles.samples=16;scene.render.resolution_percentage=100
scene.render.resolution_x=1260;scene.render.resolution_y=550
scene.cycles.use_denoising=True
cam.data.ortho_scale=16
dolphin.location=(4,0,-3.5)
aim(cam,(6,0,-1))
bpy.ops.wm.save_as_mainfile(filepath=str(here/'OpenWater.blend'))
for obj,scale in [(whale,1),(dolphin,4.5)]:
    whale.hide_render=obj!=whale;dolphin.hide_render=obj!=dolphin
    obj.scale=(scale,)*3;obj.location=(0,0,0)
    obj.data.shape_keys.key_blocks['Gape'].value=.12
    cam.location=(-5,-21,7);aim(cam,(7 if obj==whale else 6.45,0,0))
    cam.data.ortho_scale=16.1 if obj==whale else 14.6
    scene.render.filepath=str(here/(obj.name+'.png'))
    bpy.ops.render.render(write_still=True)
