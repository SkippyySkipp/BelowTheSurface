"""Run from the Unity root with Blender 4.5 --background --factory-startup -P."""
import bpy as b, numpy as np, struct, sys
from math import *
from mathutils import Vector
from pathlib import Path
out=Path("Assets/BelowTheSurface/Resources/GuardianLoot")
out.mkdir(exist_ok=True)
src=Path('ArtSource/Legends')
names=['FossilTooth','InkPearl','OathRing','WorldScale','DrownedBell','EmberPlate','DreamShard']
# Amber, bronze, oxidised copper, luminous sea glass, enamel, fossil root, nacre,
# oil, sapphire, jade, malachite, lava, basalt, quartz, star and silver.
palette=[
('f2bd63',.29,.85,0),('9f5b39',.45,.72,0),('277376',.48,.46,0),('50ffeb',.2,.2,1),
('ffebbc',.34,.07,0),('84513b',.75,.09,0),('b1baff',.19,.52,0),('3a285d',.2,.54,.17),
('2269bf',.23,.44,.18),('26af94',.34,.41,.07),('125659',.43,.27,0),('ff6421',.26,.24,1),
('462937',.58,.36,0),('9e64fc',.24,.4,.42),('ffbcf3',.18,.21,1),('b5d1de',.34,.8,0)]
def grid(mat,nu,nv,fn,loop=False,flat=False):
    rows=[[Vector(fn(tau*i/nu,j/nv)) for i in range(nu)] for j in range(nv+1)]
    parts.append((mat,rows,loop,flat))
def oval(m,p,r,n=18):
    grid(m,n,max(8,n//2),lambda a,t:(p[0]+r[0]*cos(a)*sin(.001+t*(pi-.002)),p[1]+r[1]*sin(a)*sin(.001+t*(pi-.002)),p[2]-r[2]*cos(.001+t*(pi-.002))))
def ring(m,p,r,t,face=False,wave=0,k=8,n=64):
    def f(a,v):
        R=r+t*cos(tau*v)+wave*cos(k*a)
        x,y,z=R*cos(a),R*sin(a),t*sin(tau*v)
        return Vector(p)+Vector((x,-z,y) if face else (x,y,z))
    grid(m,n,12,f,True)
def cord(m,ps,rs,n=12):
    pts=list(map(Vector,ps))
    def f(a,t):
        i=round(t*(len(ps)-1))
        z=(pts[min(len(ps)-1,i+1)]-pts[max(0,i-1)]).normalized()
        x=z.cross(Vector((0,1,0))).normalized()
        y=z.cross(x)
        return pts[i]+(x*cos(a)+y*sin(a))*max(.0005,rs[i])
    grid(m,n,len(pts)-1,f)
def lathe(m,levels,flute=0,k=10,n=64):
    def f(a,t):
        z,r=levels[round(t*(len(levels)-1))]
        return (r*cos(a)*(1+flute*cos(k*a)),r*sin(a)*(1+flute*cos(k*a)),z)
    grid(m,n,len(levels)-1,f)
def gem(x,y,z,m,r):
    oval(0,(x,y,z),(r*1.35,r*.64,r*1.35))
    oval(m,(x,y-r*.32,z),(r,r*.68,r))
def build(i):
    if i==0:
        # Flattened Carcharocles crown with a bourlette, forked root and saw edge
        def enamel(a,t):
            w=.001+.331*t**1.25
            rib=1+.22*abs(sin(a))**8+.016*sin(42*a+2*t)
            return (.144*(1-t)**3+w*cos(a),(.001+.117*t**.71)*sin(a)*rib,-.517+.743*t+.049*t**4*cos(2*a))
        grid(4,96,56,enamel)
        for s in [-1,1]:
            for j in range(21):
                t=.22+j*.035
                x,y,z=enamel(0 if s>0 else pi,t)
                cord(4,[(x-s*.011,0,z+.017),(x,0,z),(x+s*.009,0,z-.008)],[.012,.011,0],8)
        for m,Z,R in [(1,.192,.045),(5,.296,.113)]:
            def root(a,t):
                x=t*2-1
                v=.95+.04*sin(9*a+3*t)+.04*sin(33*t)+.045*cos(7*a)
                h=max(.003,1-x**8)**.45
                return (.398*x,-sin(a)*h*v*(.127 if m==1 else .155),Z+.085*x*x-.015*cos(8*x)+R*cos(a)*h*v)
            grid(m,40,68,root)
        for s in [-1,1]:
            for j in range(3):
                cord(5,[(.18*s,-.103,.26),(.14*s,-.125,.185),((.13-j*.025)*s,-.115,.132-j*.032)],[.004,.003,0],7)
    elif i==1:
        # Dark iridescent orb breaking free from five curling, sucker-lined arms
        oval(7,(0,0,.06),(.329,.329,.329),72)
        for j in range(5):
            a0=tau*j/5
            path=[]
            for q in range(27):
                t=q/26; a=a0+t*1.43
                r=.057+.294*sin(t*2.07)+.029*t*t
                path.append((r*cos(a),r*sin(a),-.388+.52*t+.067*sin(6*t)))
            cord(2,path,[.074*(1-q/27)**.7 for q in range(27)],18)
            for q in range(4,24,4):
                x,y,z=path[q]; r=.029*(1-q/32)
                oval(6,(x*1.12,y*1.12,z),(r,r,r),12)
                oval(3,(x*1.15,y*1.15,z),(r*.54,)*3,10)
        ring(0,(0,0,-.326),.117,.021)
        oval(6,(0,0,-.36),(.12,.12,.084))
        for j in range(18):
            a=j*2.4; z=.29*sin(j*1.7); r=sqrt(.33**2-z*z)
            oval(3,(r*cos(a),r*sin(a),z+.06),(.009,)*3,10)
    elif i==2:
        # Interwoven vows, bezel and twin crests
        ring(1,(0,0,0),.33,.076,True)
        for s in [-1,1]:
            def braid(a,t):
                d=8*a+s*pi*.5
                r=.33+.05*cos(d)+.031*cos(t*tau)
                return (r*cos(a),-.046-.021*sin(d)-.031*sin(t*tau),r*sin(a))
            grid(0 if s>0 else 15,144,12,braid,True)
            ring(0,(0,0,0),.33+s*.071,.014,True)
            gem(.339*s,-.073,0,3,.039)
        for j in range(12):
            a=tau*j/12
            if j%3:gem(.329*cos(a),-.08,.329*sin(a),8,.026)
        for s in [-1,1]:
            oval(0,(0,-.043,s*.34),(.134,.085,.124))
            oval(8,(0,-.105,s*.34),(.093,.059,.102))
            gem(0,-.156,s*.34,3,.038)
    elif i in (3,5):
        fire=i==5
        # Nested scutes with horned shoulders and a raised median keel
        def plate(a,t):
            w=.008+.372*sin(pi*t)**.74*(.61+.67*t)
            ridge=abs(sin(a))**9
            return (cos(a)*w*(1+.042*sin(t*33) if fire else 1),sin(a)*(.005+(.065+.087*ridge)*sin(pi*t)**.5),t-.5+.098*sin(pi*t)*cos(a)**2)
        grid(12 if fire else 10,80,52,plate)
        for j in range(5):
            t0=.12+.149*j
            for s in [-1,1]:
                pts=[]; lit=[]
                for q in range(21):
                    u=q/20; t=t0+.20*u**.9
                    x,y,z=plate(-pi/2+s*(.04+1.48*u),t)
                    pts.append((x,y-.006,z));lit.append((x,y-.026,z-.029))
                cord((1 if j%2 else 12) if fire else (9 if j%2 else 2),pts,[.01+.049*sin(pi*q/20)**.55 for q in range(21)],16)
                cord(11 if fire else (0 if j%2 else 3),lit,[.002+.013*sin(pi*q/20)**.6 for q in range(21)])
                if fire:
                    x,y,z=pts[17]
                    cord(12,[(x,y,z),(x+.044*s,y,z+.055),(x+.076*s,y,z+.147)],[.055,.038,0],10)
        cord(1 if fire else 0,[(0,plate(-pi/2,j/32)[1]-.019,j/32-.5) for j in range(33)],[.034*sin(pi*j/32)**.5 for j in range(33)],16)
        for j in range(5):
            t=.16+j*.15
            gem(0,plate(-pi/2,t)[1]-.05,t-.5,11 if fire else 3,.021+j*.004)
    elif i==4:
        lathe(1,[(-.325,.37),(-.308,.39),(-.272,.38),(-.23,.318),(-.105,.253),(.135,.2),(.216,.174),(.262,.125),(.278,.02)],.014,16,96)
        lathe(2,[ (.264,.001),(.202,.153),(.113,.17),(-.105,.225),(-.241,.291),(-.325,.348),(-.325,.372)])
        for z,r,d in [(-.305,.38,.018),(-.24,.34,.016),(-.142,.272,.012),(.125,.21,.018),(.174,.198,.011),(.255,.123,.018)]:
            ring(0,(0,0,z),r,d)
        ring(2,(0,0,-.21),.313,.018,False,.012,16)
        for j in range(16):
            a=tau*j/16
            oval(2,(.229*cos(a),.229*sin(a),-.013),(.024,.024,.106),14)
            oval(0,(.239*cos(a),.239*sin(a),-.024),(.02,.02,.055),14)
        ring(0,(0,0,.344),.102,.031,True)
        ring(2,(0,0,.342),.103,.017,True,.012)
        lathe(1,[(-.387,.025),(.17,.028)],n=16)
        oval(0,(0,0,-.37),(.077,.077,.079))
        gem(0,-.245,-.015,3,.06)
    else:
        for j,(x,z,r,h,bend) in enumerate([(0,-.06,.202,.94,.082),(-.185,-.16,.098,.61,-.162),(.176,-.19,.124,.51,.167)]):
            def shard(a,t):
                w=r*(.002+min(1,t*5,(1-t)*4))*(.93+.07*t)
                return (x+w*cos(a)+bend*t*t,w*sin(a)+j*.026,z+h*(t-.423))
            grid(13,7,24,shard,flat=True)
            for k in range(4,7):
                pts=[shard(tau*k/7,q/24) for q in range(25)]
                cord(14,pts,[.006*sin(q*pi/24)**.5 for q in range(25)],7)
        for s in [-1,1]:
            cord(15,[(0,-.065,-.45),(.14*s,-.13,-.364),(.27*s,-.15,-.29),(.312*s,-.12,-.156),(.298*s,-.12,-.071)],[.008,.048,.043,.023,0],14)
        gem(0,-.166,-.316,14,.072)

N=1024
def layout():
    sizes=[]
    for m,rows,loop,flat in parts:
        w=max(sum((p-r[j-1]).length for j,p in enumerate(r)) for r in rows)
        h=max(sum((r[j]-q[j]).length for r,q in zip(rows[1:],rows)) for j in range(len(rows[0])))
        sizes.append((max(.055,w**.77),max(.055,h**.77)))
    # Allocate by surface, retaining a minimum border for mips
    for scale in range(640,20,-4):
        boxes=[None]*len(parts)
        x=y=height=0
        for i in sorted(range(len(parts)),key=lambda i:-sizes[i][1]):
            w,h=[max(22,int(d*scale)+12) for d in sizes[i]]
            if x+w>N:y+=height;x=height=0
            if w>N or y+h>N:break
            boxes[i]=(x,y,w,h); x+=w; height=max(height,h)
        else:return boxes
    raise Exception("atlas full")
def maps(m,w,h,rng):
    bcol,rough,metal,glow=palette[m]
    v,u=np.mgrid[:h,:w]
    u=np.clip((u-5.5)/(w-12),0,1)*tau;v=np.clip((v-5.5)/(h-12),0,1)
    grain=rng.normal(size=u.shape)
    field=np.zeros_like(u)
    for i in range(18):
        f=2**(i//4)
        field+=sin(i+2)*np.sin(u*(i%4+1)*f+v*14*f*cos(i+1)+np.sin(u*2+v*5)*.91)/sqrt(f)
    cut=np.abs(np.sin(21*u+v*37+.72*field))
    chip=np.exp(-cut*24)*np.clip(field-1,0,1)
    wave=np.sin(v*55+2*np.sin(u*3)+field*.61)
    relief=.32*field+.19*wave-.98*chip+.066*grain
    if m==4:relief+=.21*np.sin(53*u+v*3)+.12*np.sin(102*u+v)
    if m==5:relief+=.48*np.sin(v*91+field)+.22*grain
    if m in (7,13):relief*=.23
    dy,dx=np.gradient(relief)
    norm=np.stack((-dx,-dy,np.ones_like(dx)*2.7),axis=-1)
    norm/=np.linalg.norm(norm,axis=-1,keepdims=True)
    rgb=np.array([int(bcol[j:j+2],16)/255 for j in (0,2,4)])
    col=rgb*(1+.06*field+.033*wave+.023*grain-.18*chip)[...,None]
    if m==4:col*=1-(v**5)[...,None]*np.array([.19,.31,.44])
    if m in (6,7,13):col+=np.maximum(0,field+.35*wave)[...,None]*np.array([.017,.126,.13])
    if m in (0,1,2):col+=np.clip(-field-1.89,0,1)[...,None]*np.array([-.23,.085,.08])
    spec=np.stack([metal+0*u,rough+.043*field+.108*chip,np.ones_like(u),glow+0*u],axis=-1)
    return np.clip(col,0,1),norm*.5+.5,np.clip(spec,0,1)
def png(path,A):
    import zlib
    def num(i):return struct.pack(">I",i)
    def block(k,d):return num(len(d))+k+d+num(zlib.crc32(k+d))
    a=np.uint8(np.clip(A,0,1)*255+.5)[::-1]
    raw=b''.join(b'\0'+r.tobytes() for r in a)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+block(b'IHDR',num(N)*2+bytes([8,6 if a.shape[2]==4 else 2,0,0,0]))+block(b'IDAT',zlib.compress(raw,6))+block(b'IEND',b''))
def make(i,name):
    global parts
    parts=[]
    build(i)
    rng=np.random.default_rng(905+i)
    mapsAll=[np.zeros((N,N,c),np.float32) for c in (3,3,4)]
    mapsAll[1][:]=(.5,.5,1)
    verts=[];faces=[];uv=[];smooth=[]
    for (m,rows,loop,flat),(x,y,w,h) in zip(parts,layout()):
        for dest,img in zip(mapsAll,maps(m,w,h,rng)):dest[y:y+h,x:x+w]=img
        nu,nv=len(rows[0]),len(rows)-1
        start=len(verts)
        for row in rows[:nv if loop else nv+1]:verts.extend(row)
        for j in range(nv):
            for k in range(nu):
                f=[]
                for a,d in [(k,j),(k+1,j),(k+1,j+1),(k,j+1)]:
                    f.append(start+(d%nv if loop else d)*nu+a%nu)
                    uv.extend(((x+6+a*(w-12)/nu)/N,(y+6+d*(h-12)/nv)/N))
                faces.append(f);smooth.append(not flat)
    mesh=b.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    layer=mesh.uv_layers.new()
    layer.data.foreach_set('uv',uv)
    mesh.polygons.foreach_set('use_smooth',smooth)
    ob=b.data.objects.new('GEO-'+name,mesh);sc.collection.objects.link(ob)
    b.context.view_layer.objects.active=ob;ob.select_set(True)
    mat=b.data.materials.new(name);mat.use_nodes=True;mesh.materials.append(mat)
    nodes=mat.node_tree.nodes; link=mat.node_tree.links.new
    bake=nodes.new("ShaderNodeTexImage");bake.image=b.data.images.new('Contact '+name,N,N,float_buffer=True)
    bake.image.colorspace_settings.name='Non-Color'
    nodes.active=bake
    sc.cycles.samples=8
    b.ops.object.bake(type='AO',margin=5)
    ao=np.empty(N*N*4,np.float32);bake.image.pixels.foreach_get(ao)
    ao=ao.reshape((N,N,4))[:,:,0]
    mapsAll[2][:,:,2]=np.clip(.12+.88*ao,0,1)
    b.data.images.remove(bake.image);nodes.remove(bake)
    print(name,len(faces)*2,'AO',ao.mean(),ao.max(),flush=True)
    assert ao.max()>.5
    bs=nodes.get('Principled BSDF')
    def tex(j,tag):
        path=out/(name+tag+'.png')
        png(path,mapsAll[j])
        n=nodes.new('ShaderNodeTexImage');n.location=(-950,360-j*385)
        n.image=b.data.images.load(str(path.resolve()))
        if j:n.image.colorspace_settings.name='Non-Color'
        n.image.pack()
        return n
    tint=tex(0,'Color');norm=tex(1,'Normal');rma=tex(2,'Finish')
    sep=nodes.new('ShaderNodeSeparateColor');sep.location=(-550,-365)
    link(rma.outputs[0],sep.inputs[0]);link(sep.outputs[0],bs.inputs['Metallic']);link(sep.outputs[1],bs.inputs['Roughness'])
    bump=nodes.new('ShaderNodeNormalMap');bump.location=(-470,-80);link(norm.outputs[0],bump.inputs[1]);link(bump.outputs[0],bs.inputs['Normal'])
    link(tint.outputs[0],bs.inputs['Base Color']);link(tint.outputs[0],bs.inputs['Emission Color']);link(rma.outputs[1],bs.inputs['Emission Strength'])
    mesh.calc_loop_triangles()
    # Unity +Z faces viewer, +Y up. Blender front -Y.
    data={};idx=[]
    for tri in mesh.loop_triangles:
        for k in tri.loops:
            l=mesh.loops[k]
            x,y,z=mesh.vertices[l.vertex_index].co
            a,d,c=l.normal
            key=(x,z,-y,a,c,-d,*layer.data[k].uv)
            idx.append(data.setdefault(key,len(data)))
    with open(out/(name+'.bytes'),'wb') as file:
        file.write(struct.pack('<ii',len(data),len(idx)))
        file.write(np.array(list(data),dtype='<f4').tobytes())
        file.write(np.array(idx,dtype='<i4').tobytes())
    ob.rotation_euler[2]=.22 if i not in (0,3,5) else -.12
    sc.cycles.samples=16
    sc.render.filepath=str((out/(name+'Icon.png')).resolve())
    b.ops.render.render(write_still=True)
    ob.rotation_euler[2]=0
    ob.select_set(False);ob.hide_render=True;ob.location.x=(i-3)*1.28
b.ops.wm.read_factory_settings(use_empty=True)
sc=b.context.scene
sc.render.engine='CYCLES';sc.render.film_transparent=True
sc.render.resolution_x=sc.render.resolution_y=384; sc.render.resolution_percentage=100
sc.render.image_settings.color_mode='RGBA';sc.render.image_settings.file_format='PNG'
sc.world=b.data.worlds.new('Lagoon');sc.world.color=(.23,.29,.38)
sc.view_settings.look='AgX - Medium High Contrast'
b.ops.object.camera_add(location=(0,-4,.74))
cam=sc.camera=b.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=1.22
cam.rotation_euler=(-cam.location).to_track_quat('-Z','Y').to_euler()
for xyz,col,energy in [((-2,-2,3),(1,.84,.63),235),((2,-2,.3),(.5,.7,1),92),((1,2,1),(.39,.87,1),305)]:
    b.ops.object.light_add(type='AREA',location=xyz)
    l=b.context.object;l.data.energy=energy;l.data.color=col;l.data.size=2
    l.rotation_euler=(-l.location).to_track_quat('-Z','Y').to_euler()
b.ops.object.select_all(action='DESELECT')
for i,name in enumerate(names):make(i,name)
for ob in sc.objects:ob.hide_render=False
cam.data.ortho_scale=9.45;sc.render.resolution_x=1780;sc.render.resolution_y=292
sc.render.filepath=str((src/'Relics.png').resolve())
b.ops.render.render(write_still=True)
sc.render.filepath='//Relics.png'
b.ops.wm.save_as_mainfile(filepath=str((src/'GuardianLoot.blend').resolve()))

