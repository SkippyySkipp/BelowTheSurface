"""Tidefin — meter-scale prop, +Z up and -Y towards bow. Blender 5.3.
Run bake.py once before building. Temp work goes to the Unity Library.
"""
from pathlib import Path
import bpy,bmesh,math,random,sys
from math import sin,cos,pi,sqrt,atan2
from mathutils import Vector as V
from collections import defaultdict

# Sister ships may reuse this loft, trim layout and LOD exporter with a separate atlas.
here=Path(globals().get('ship_source',__file__)).resolve().parent
ship=here.name
tmp=here.parents[1]/'Library'/ship
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
bpy.context.preferences.filepaths.save_version=0
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
def atlas(section,u,v):
    # Reserved coordinates on the emissive submesh. Cabin windows and
    # navigation lamps keep their regular colour chips to the right.
    if section=='wick':return (.125+.25*u,.83+.12*v)
    if isinstance(section,int):
        i=section
        return ((1044+256*(i%4)+216*u)/2048,(1364+176*(i//4)+136*v)/2048)
    if section=='flag': return ((15+994*u)/2048,(1359+674*v)/2048)
    if section in ['rope','thread']:
        return ((8+2032*u)/2048,(1162+96*(section=='thread')+76*v)/2048)
    return ((18+2012*u)/2048,(12+192*woods.index(section)+168*v)/2048)
woods=['oak','cedar','honey','dark','blue','deck']
iron,steel,bronze,gold,cream,red,aqua,ink,glow,bark,amber,edge,tin,sea,night,orange=range(16)
end_color=dict(zip(woods,[bark,amber,edge,ink,night,amber]))
end_color.update(rope=edge,thread=edge,flag=cream)
def mat(name):
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    return m,m.node_tree.nodes.get('Principled BSDF'),m.node_tree
body,bs,tree=mat(ship)
bs.inputs['Roughness'].default_value=.76
for label in ['Color','Normal']:
    im=bpy.data.images.load(str(tmp/f'{ship}_{label}.png'))
    im.pack()
    node=tree.nodes.new('ShaderNodeTexImage')
    node.image=im
    node.location=(-720,280 if label=='Color' else -120)
    if label=='Color':
        tree.links.new(node.outputs[0],bs.inputs[0])
        tree.nodes.active=node
    else:
        im.colorspace_settings.name='Non-Color'
        nm=tree.nodes.new('ShaderNodeNormalMap')
        nm.inputs['Strength'].default_value=.77
        nm.location=(-320,-130)
        tree.links.new(node.outputs[0],nm.inputs['Color'])
        tree.links.new(nm.outputs[0],bs.inputs['Normal'])
lamp,glass,_=mat('Tidefin_Lantern')
glass.inputs['Base Color'].default_value=(1,.51,.05,1)
glass.inputs['Emission Color'].default_value=(1,.44,.065,1)
glass.inputs['Emission Strength'].default_value=4.1
mask,_,_=mat('HullMask')
def collection(name):
    c=bpy.data.collections.new(name)
    scene.collection.children.link(c)
    return c
craft=collection('01 • Tidefin | editable parts')
low=collection('02 • Distance models')
studio=collection('03 • Lighting and sea | preview only')
receivers=collection('04 • Ocean depth mask')
def group(key):
    global part
    part=key
class Batch:
    def __init__(self):
        self.v,self.faces,self.tex=[],[],[]
    def verts(self,points):
        i=len(self.v)
        self.v.extend(tuple(p) for p in points)
        return list(range(i,len(self.v)))
    def face(self,indices,section,uv):
        self.faces.append(indices)
        self.tex.extend(atlas(section,u,v) for u,v in uv)
    def finish(self,name,col,material=None):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.v,[],self.faces)
        mesh.update()
        uv=mesh.uv_layers.new(name='Trim')
        uv.data.foreach_set('uv',[a for t in self.tex for a in t])
        assert not mesh.validate(verbose=True),name
        bm=bmesh.new()
        bm.from_mesh(mesh)
        if material!=mask:
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
            assert all(e.is_manifold for e in bm.edges),name
        bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4],ngon_method='BEAUTY')
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        mesh.materials.append(material or body)
        ob=bpy.data.objects.new(name,mesh)
        col.objects.link(ob)
        return ob

def sweep(rings,material,span=1,offset=None,wrap=False,side=None,cap=None):
    # Extrusions share the same longitudinal trim orientation as the timber grain.
    b=parts[part]
    ids=[b.verts(r) for r in rings]
    n=len(rings[0])
    if offset is None: offset=random.random()*(1-span)
    for k in range(len(ids)-1):
        a,c=ids[k:k+2]
        u=offset+k*span/(len(ids)-1)
        t=offset+(k+1)*span/(len(ids)-1)
        for j in range(n):
            l=(j+1)%n
            s=side[j] if side else material
            v,w=(j/n,(j+1)/n) if wrap else (0,1)
            if s!=material and s in [edge,bronze,gold]: v,w=.24,.76
            b.face([a[j],a[l],c[l],c[j]],s,[(u,v),(u,w),(t,w),(t,v)])
    for idx in [0,-1]:
        b.face(ids[idx],cap if cap!=None else end_color.get(material,material),
               [(.5+.43*cos(2*pi*j/n),.5+.43*sin(2*pi*j/n)) for j in range(n)])

def border(w,h,d):
    a,b=w/2,h/2
    if not d:return [(-a,-b),(a,-b),(a,b),(-a,b)]
    d=min(d,min(a,b)*.78)
    return [(-a+d,-b),(a-d,-b),(a,-b+d),(a,b-d),(a-d,b),(-a+d,b),(-a,b-d),(-a,-b+d)]
def coords(v,normal):
    d=V(v).normalized()
    n=V(normal)
    if abs(n.dot(d))>.985:n=X if abs(d.x)<.9 else Y
    right=n.cross(d).normalized()
    return right,d.cross(right).normalized()
def beam(a,b,w,h,wood='cedar',ch=.012,up=Z,wear=True):
    a,b=V(a),V(b)
    x,z=coords(b-a,up)
    cut=ch if lod<2 else 0
    rings=[[p+x*i+z*j for i,j in border(w,h,cut)] for p in [a,b]]
    sides=None
    if cut and wood in woods and wear:
        r=edge if wood in ['cedar','deck','honey'] else amber if wood=='oak' else bark if wood=='dark' else aqua
        sides=[wood,wood,wood,r,wood,r,wood,wood]
    sweep(rings,wood,min(1,(b-a).length/3.2),side=sides)
def tube(points,r,shade,n=8,up=Z,turn=0):
    pts=list(map(V,points))
    circ=[]
    ref=up
    length=0
    for k,p in enumerate(pts):
        direction=pts[min(len(pts)-1,k+1)]-pts[max(0,k-1)]
        x,z=coords(direction,ref)
        ref=z
        radius=r[k] if isinstance(r,list) else r
        circ.append([p+radius*(cos(turn+2*pi*j/n)*x+sin(turn+2*pi*j/n)*z) for j in range(n)])
        if k:length+=(p-pts[k-1]).length
    repeat=length/(max(.0001,r if not isinstance(r,list) else r[0])*84) if shade in ['thread','rope'] else length/3
    sweep(circ,shade,min(1,repeat),wrap=True)
def rod(a,b,r,c,n=8,**kwargs): tube([a,b],r,c,n,**kwargs)
def lathe(p,profile,c,n=10,angle=0):
    x,y,z=p
    rings=[[V((x+r*cos(angle+j*2*pi/n),y+r*sin(angle+j*2*pi/n),z+t)) for j in range(n)] for t,r in profile]
    sweep(rings,c,.35,wrap=True)
def cord(pts,r=.024,shade='rope'):
    tube(pts,r,shade,6 if lod==0 else 4)
def collar(p,axis,r,c,w,n=8):
    a=V(axis).normalized()*w/2
    rod(V(p)-a,V(p)+a,r,c,n)
def studs(p,d,r=.018,c=steel):
    if lod:return
    p,d=V(p),V(d).normalized()
    tube([p-d*.003,p+d*r*.56],[r,r*.69],c,6)
def loop(p,x,y,r,c,n=10):
    p,x,y=map(V,[p,x,y])
    cord([p+x*cos(k*2*pi/n)+y*sin(k*2*pi/n) for k in range(n+1)],r,c)
# The sheer, breadth and rake are independently faired at each station.
# Positive station runs from the narrow stem to the square transom.
breadth=1.
stations=[(-2.84,.045,.946),(-2.65,.257,.874),(-2.35,.482,.779),(-1.97,.657,.691),
          (-1.52,.784,.626),(-1.04,.867,.59),(-.5,.909,.574),(.06,.923,.57),
          (.59,.92,.586),(1.14,.904,.61),(1.66,.864,.654),(2.1,.821,.71),(2.47,.78,.78),(2.71,.744,.836)]
def hull(t):
    if t<0:return stations[0][1:]
    if t>=len(stations)-1:return stations[-1][1:]
    i=int(t)
    return tuple(stations[i][k]+(stations[i+1][k]-stations[i][k])*(t-i) for k in (1,2))
def at(y):
    for i in range(1,len(stations)):
        if y<=stations[i][0]:
            lo=stations[i-1][0]
            return hull(i-1+(y-lo)/(stations[i][0]-lo))
    return stations[-1][1:]
def line(y,t,s=1):
    w,h=at(y)
    rake=max(0,(-y-1.9)/.94)**2*.347-max(0,(y-1.8)/.91)**2*.186
    rocker=.16*(abs(y)/2.84)**3
    a=[.22,.64,.84,.946,1,1][t]
    z=[-.437+rocker,-.305+rocker,-.089+.34*(h-.57),.124+.55*(h-.57),h-.344,h-.124][t]
    if t==4:z=.5*(h-.124+.124+.55*(h-.57))
    return V((s*(.04+(w-.04)*a),y+rake*(1-t/5),z))
def strake(s,k,wood):
    rings=[]
    for j,(y,width,height) in enumerate(stations):
        lo,hi=line(y,k,s),line(y,k+1,s)
        shift=V((s*.009*sin(j*3+k*4),0,.005*sin(j*2.4+k)))
        lo+=shift
        hi+=V((shift.x,0,.005*sin(j*2.4+k+1)))
        d=(hi-lo).normalized()
        inside=V((-s*d.z,0,abs(d.x)))
        thick=.062 if k>=2 else .042
        if j==0: inside*=.53
        # Clinker step and a planed bevel along the bottom arris
        a=lo-inside*.016-d*.009
        b=hi+d*.006
        if lod<2:
            rings.append([a+d*.014,a+inside*.015,a+inside*thick,b+inside*thick,b+inside*.009,b-d*.01])
        else:rings.append([a,a+inside*thick,b+inside*thick,b])
    light={'oak':amber,'blue':aqua,'dark':bark,'cedar':edge}.get(wood,amber)
    sweep(rings,wood,.99,side=[light,'dark',wood,light,wood,wood] if lod<2 else None)
def rail(s):
    rings=[]
    for i,(y,w,h) in enumerate(stations):
        rings.append([V((s*(w-.027+x),y,h-.059+z+.006*sin(i*2+s))) for x,z in border(.155,.156,.024 if lod<2 else 0)])
    sweep(rings,'cedar',side=['dark','oak','cedar',edge,'honey',edge,'cedar','oak'] if lod<2 else None)
def build_hull():
    group('01 • Clinker planking')
    for s in [-1,1]:
        for k,c in enumerate(['dark','blue','blue','oak','cedar']):strake(s,k,c)
        rail(s)
        if lod<2:
            # A scarfed-in repair above the waterline. Follow hull curvature.
            rings=[]
            for y in [-2.55,-2.35,-1.97,-1.76]:
                lo,hi=line(y,3,s),line(y,4,s)
                d=hi-lo
                f=V((s*.024,0,0))
                yaw=.03 if y==-1.76 else 0
                rings.append([lo+.10*d+f-Y*yaw,lo+.10*d+f*.15-Y*yaw,lo+.916*d+f*.15+Y*yaw,lo+.916*d+f+Y*yaw])
            sweep(rings,'deck',.36)
            for y in (-2.295,-1.897):
                p=line(y,3,s).lerp(line(y,4,s),.5)
                studs(p+X*s*.025,X*s,.022,steel)
        # Brass waterline inlay just below the oak
        if lod<2:
            points=[line(y,3,s)+V((.009*s,0,-.036)) for y,w,h in stations]
            tube(points,.012,edge,4,turn=pi/4)
    for k,c in enumerate(['dark','blue','blue','oak','cedar']):
        a,b=line(2.71,k),line(2.71,k+1)
        rings=[]
        for s in [-1,1]:
            rings.append([V((s*(a.x-.009),a.y-.049,a.z-.007)),V((s*a.x,a.y+.024,a.z-.007)),
                          V((s*b.x,b.y+.024,b.z+.005)),V((s*(b.x-.009),b.y-.049,b.z+.005))])
        sweep(rings,c,.52)
    beam((-.767*breadth,2.71,.78),(.767*breadth,2.71,.78),.156,.154,'cedar',.022)
    # Lower keel and closing garboards
    rings=[]
    for y,w,height in stations:
        x,l,z=line(y,0)
        rings.append([V((s*x,l,z+dz)) for s,dz in [(-1,-.026),(1,-.026),(1,.037),(-1,.037)]])
    sweep(rings,'dark')
    rings=[[V((x,p.y,p.z+z)) for x,z in border(.125,.14,.022)] for p in [line(y,0) for y,w,h in stations]]
    sweep(rings,'dark')
    # Raked stem with a deeper toe and forward-leaning head
    points=[(line(-2.84,k).y,line(-2.84,k).z) for k in range(6)]+[(-2.907,1.02)]
    rings=[[V((x,y+d,z)) for x,d in border(.184,.187,.026)] for y,z in points]
    sweep(rings,'oak',.48,side=['cedar',amber,'oak',bark,'dark',bark,'oak',amber])
    group('02 • Ribs, sole and thwart')
    if lod<2:
        for s in [-1,1]:
            for y in [-2.32,-1.89,-1.38,-.88,-.29,.35,.98,1.56,2.15,2.51]:
                l=line(y,2,s)-X*s*.105
                a=line(y,3,s)-X*s*.09
                b=line(y,5,s)-X*s*.081
                beam(l,a,.081,.058,'oak',.008,Y)
                beam(a,b,.081,.058,'oak',.008,Y)
                w,h=at(y)
                studs((s*(w+.049),y,h-.06),s*X)
                studs(line(y,4,s)+V((s*.012,0,.034)),s*X,.014,iron)
    # Shaped longitudinal deck. Endpoints follow the inside of the hull.
    def sole_ends(x):
        x/=breadth
        contour=[(-2.49,.075),(-2.25,.308),(-1.91,.495),(-1.49,.618),(-1.0,.715),
                 (-.51,.762),(.58,.773),(1.13,.748),(1.64,.70),(2.0,.647),(2.54,.572)]
        left,right=contour[0][0],contour[-1][0]
        for (u,a),(v,b) in zip(contour,contour[1:]):
            if a<=abs(x)<=b:left=u+(v-u)*(abs(x)-a)/(b-a)
            if b<=abs(x)<=a:right=u+(v-u)*(abs(x)-a)/(b-a)
        return left,right
    count=9 if breadth>1 else 5
    for i in range(-count,count+1):
        w=1.474*breadth/(count*2+1)
        x=i*w
        rings=[[V((x+dx,sole_ends(x+dx)[k],.012+z)) for dx,z in border(w,.064,.006 if lod<2 else 0)] for k in (0,1)]
        sweep(rings,['deck','cedar','deck','oak','deck'][i%5],.88)
        if not lod and abs(i)<count:
            for y in [-1.14,.97]:studs((x,y,.044),Z,.01,iron)
    sweep([[V((x,y,z)) for x,z in border(w*2*breadth,.035,0)] for y,w in
           [(-2.43,.09),(-2.05,.37),(-1.48,.584),(-.92,.69),(-.2,.736),(.7,.74),(1.8,.655),(2.48,.559)]],'dark')
    for y,z,w in [(2.10,.14,1.32),(2.39,.14,1.19),(-1.69,.17,1.195),(-1.91,.17,1.045),(-2.11,.17,.858)]:
        beam((-w*breadth/2,y,z-.041),(w*breadth/2,y,z-.041),.291 if y>0 else .219,.082,'deck')
    beam((-.624*breadth,-1.56,.092),(.624*breadth,-1.56,.092),.061,.148,'oak')
    beam((-.64*breadth,1.95,.092),(.64*breadth,1.95,.092),.057,.148,'oak')
    for y,w in [(-2.19,.824),(-2.38,.577),(-2.55,.32),(-2.69,.137)]:
        beam((-w*breadth/2,y,.36),(w*breadth/2,y,.36),.187,.094,'honey' if y==-2.19 else 'cedar',.014)
    beam((-.422,-2.13,.263),(.422,-2.13,.263),.065,.236,'oak')
    if not lod:
        for s in [-1,1]:
            for y,w in [(-2.19,.345),(-2.38,.21)]:studs((s*w,y,.408),Z,.019,steel)

 
def staging():
    scene.render.engine='CYCLES'
    prefs=bpy.context.preferences.addons['cycles'].preferences
    if any(d.type=='OPTIX' for d in prefs.get_devices_for_type('OPTIX')):
        prefs.compute_device_type='OPTIX'
        for dev in prefs.devices:dev.use=dev.type=='OPTIX'
        scene.cycles.device='GPU'
    scene.cycles.samples=28 if 'deliver' in sys.argv else 6
    scene.cycles.use_denoising=True
    scene.cycles.max_bounces=6
    scene.render.resolution_x=1760 if 'deliver' in sys.argv else 1088
    scene.render.resolution_y=int(scene.render.resolution_x*.61)
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    world=scene.world=bpy.data.worlds.new('Dusk • sky bounce')
    world.use_nodes=True
    world.node_tree.nodes.get('Background').inputs[0].default_value=(.34,.55,.83,1)
    world.node_tree.nodes.get('Background').inputs[1].default_value=.59
    def add(name,data,loc,aim=None):
        ob=bpy.data.objects.new(name,data)
        studio.objects.link(ob)
        ob.location=loc
        if aim is not None:ob.rotation_euler=(V(aim)-V(loc)).to_track_quat('-Z','Y').to_euler()
        return ob
    c=bpy.data.cameras.new('60 mm')
    c.lens=61
    scene.camera=add('Tidefin • hero',c,(7.35,-7.77,3.86),(.03,-.53,.824))
    for name,loc,rgb,e,size in [('Afternoon',(4,-4,7),(1,.745,.46),760,4),('Salt air',(-5,-.4,4.8),(.47,.73,1),920,5),('Rim',(.3,5,4.4),(1,.77,.54),650,3.2)]:
        d=bpy.data.lights.new(name,'AREA')
        d.energy=e
        d.shape='DISK'
        d.size=size
        d.color=rgb
        add(name,d,loc,(0,0,.4))
    d=bpy.data.lights.new('Lantern bounce','POINT')
    d.energy=18
    d.shadow_soft_size=.24
    d.color=(1,.39,.06)
    add('Lantern bounce',d,(-.273,-3.158,1.32))
    # A low faceted swell for reviewing the waterline. Excluded from the FBX.
    sea_mat,o,t=mat('Review only • jade sea')
    o.inputs[0].default_value=(.009,.105,.141,1)
    o.inputs['Roughness'].default_value=.265
    o.inputs['Metallic'].default_value=.32
    a=Batch()
    k=157
    rng=random.Random(381)
    for i in range(k):
        for j in range(k):
            x=(i-78+rng.uniform(-.31,.31))*.58
            y=(j-78+rng.uniform(-.36,.36))*.64
            r=sin(x*5.7+sin(y*3))*.014+.017*sin(6*y+2*x)+.031*sin(x*2.89-y)
            a.verts([(x,y,r+.005)])
            if i and j:
                n=i*k+j
                a.face([n-k-1,n-1,n,n-k],0,[(0,0),(1,0),(1,1),(0,1)])
    water=a.finish('Swell • preview',studio,mask)
    water.data.materials[0]=sea_mat
    return water

def picture(name):
    scene.render.filepath=str(tmp/(name+'.png'))
    bpy.ops.render.render(write_still=True)
def assemble(level):
    global lod,parts
    lod=level
    random.seed(49)
    parts=defaultdict(Batch)
    build_hull()
    rig()
    obs=[]
    for key,b in parts.items():
        m=lamp if key=='Lantern glass' else body
        ob=b.finish(key if not level else f'Far {level} • {key}',craft if not level else low,m)
        obs.append(ob)
    print('Detail level',level,'triangles:',sum(len(ob.data.loop_triangles) for ob in obs),flush=True)
    return obs


def deck_lamp(p,size,draws):
    # Keep the same mounting points, packed trim and separate emissive submesh
    # at all three viewing distances. Reserve the original random samples so
    # fitting a new cage never re-rolls the grain on the rest of a ship.
    folder=str(here.parent/'Haven')
    if folder not in sys.path:sys.path.insert(0,folder)
    from saltglass_lamp import saltglass
    state=random.getstate()
    def turn(o,rows,c):
        old=part
        if c==glow:
            group('Lantern glass')
            rings=[[o+Z*h+r*(X*cos(j*pi/4)+Y*sin(j*pi/4)) for j in range(8)] for h,r in rows]
            sweep(rings,'wick',offset=0,wrap=True)
        else:lathe(o,rows,c,8)
        group(old)
    saltglass(V(p),size,X,Y,Z,turn,rod,loop,iron,gold,glow)
    random.setstate(state)
    for _ in range(draws):random.random()

def lantern():
    group('03 • Lamp tree | blackened iron and brass')
    beam((0,-2.723,.84),(0,-2.771,1.936),.151,.167,'oak',.024,Y)
    group('03b • Swing bracket')
    beam((0,-3.36,1.734),(0,-2.612,1.834),.125,.132,'cedar',.018)
    beam((0,-2.77,1.48),(0,-3.015,1.746),.086,.065,'oak')
    group('03 • Lamp tree | blackened iron and brass')
    beam((0,-2.726,.895),(0,-2.733,.998),.198,.207,'cedar',.017,Y)
    for s in [-1,1]:
        studs((s*.082,-2.764,1.82),X*s,.024,bronze)
        studs((s*.093,-2.78,.68),X*s,.026,steel)
    if lod<2:
        for k in range(3):
            loop((0,-2.754,1.57+.044*k),.107*X,.11*Y,.026,'rope',9)
        group('03b • Swing bracket')
        loop((0,-3.242,1.737),.084*X,.095*Z,.017,iron,9)
        loop((0,-3.242,1.594),.056*Y,.060*Z,.014,bronze,9)
    else:
        group('03b • Swing bracket')
        rod((0,-3.24,1.51),(0,-3.24,1.72),.018,iron,5)
    deck_lamp((0,-3.242,1.278),.95,12 if lod else 19)
    # Cant the jib to starboard so the post doesn't hide the light from the helm.
    for key in ['03b • Swing bracket','Lantern glass']:
        batch=parts[key]
        a=-.606
        batch.v=[(x*cos(a)-(y+2.764)*sin(a),-2.764+x*sin(a)+(y+2.764)*cos(a),z) for x,y,z in batch.v]

def canopy():
    group('04 • Stern frame and lashings')
    for s in [-1,1]:
        beam((s*.642,2.257,.141),(s*.842,2.49,2.066),.137,.144,'oak',.019,Y)
        beam((s*.67,2.31,.61),(s*.708,2.353,.861),.176,.167,'dark',.013,Y)
        if lod<2:
            studs((s*.804,2.444,1.9),-Y,.021,bronze)
            for j in range(2):
                loop((s*.82,2.453,1.791+j*.045),.115*X,.119*Y,.025,'rope',9)
            cord([(s*.805,2.46,1.85),(s*.738,2.73,1.39),(s*.68,2.764,.764)],.018)
            # Rig the valance over the open deck from the standing knees.
            beam((s*.715,2.35,1.21),(s*.789,1.515,1.574),.055,.061,'cedar')
            end=at(1.09)[0]-.053
            cord([(s*.764,1.51,1.60),(s*(.797+(end-.85)*.43),1.344,1.15),(s*end,1.09,.59)],.014)
    beam((-1.019,2.453,1.898),(1.019,2.453,1.898),.104,.108,'cedar',.016)
    beam((-.803,1.595,1.538),(.803,1.595,1.538),.057,.062,'oak',.011)
    group('05 • Salt-stained mullet awning')
    # Rectangular corners and shaped tears are cut through both sides.
    nx,ny=[(32,12),(16,7),(10,4)][lod]
    def point(i,j):
        f=i/nx
        u=f*2-1
        v=j/ny
        droop=(1-u*u)
        g=.016*sin(21*u+2.7*v)+.012*sin(10*u-1.2*v)
        tatters={1:.072,3:.026,6:.105,7:.043,13:.042,17:.072,18:.026,24:.108,26:.041,30:.053}
        tear=tatters.get(round(32*f),0) if not j else 0
        if j==0 and i not in (0,nx):tear+=.019*sin(26*u)
        # Bow the front lip down beyond its timber batten.
        x=u*(.804-.071*v+.01*cos(v*8+u*5))
        y=1.312+v*1.138+.092*tear+.064*droop+.035*sin(5*u+1)*((1-v)**3)
        z=1.624+.356*v-.057*droop-.038*sin(v*3.14)+g+tear
        z-=.055*(1-v)**7
        z+=.027*cos(u*27+v*5)*u*u
        return V((x,y,z))
    b=parts[part]
    for rear in [False,True]:
        start=len(b.v)
        def idx(i,j,back=False):return start+(ny+1)*(nx+1)*int(back)+(nx+1)*j+i
        for back in [False,True]:
            for j in range(ny+1):
                for i in range(nx+1):
                    p=point(i,j)
                    if rear:
                        u,v=i/nx*2-1,j/ny
                        p.y=2.47+.21*(1-v)+.018*sin(16*u+v)
                        p.z=1.04+.94*v-.069*(1-u*u)+.012*sin(u*13)+.04*sin(u*8)*(1-v)**6
                        if j==0:p.z+=.034*cos(45*u)
                        p.x*=.966
                        if back:p.y-=.012
                    elif back:p.z-=.013
                    b.verts([p])
            for j in range(ny):
                for i in range(nx):
                    corners=[(i,j),(i+1,j),(i+1,j+1),(i,j+1)]
                    b.face([idx(a,c,back) for a,c in corners],'flag',[(a/nx,c/ny) if not rear or not back else (.073+.09*a/nx,.09+.82*c/ny) for a,c in corners])
        edges=[(i,0) for i in range(nx)]+[(nx,j) for j in range(ny)]+[(i,ny) for i in reversed(range(1,nx+1))]+[(0,j) for j in reversed(range(1,ny+1))]
        for (i,j),(k,l) in zip(edges,edges[1:]+edges[:1]):
            b.face([idx(i,j),idx(k,l),idx(k,l,True),idx(i,j,True)],edge,[(0,0),(1,0),(1,1),(0,1)])
    if not lod:
        for i in [1,4,28,31]:
            p=point(i,ny)
            loop(p-V((0,0,.05)),Y*.092,Z*.08,.014,'rope',8)
        for s in [-1,1]:
            for j in range(3):
                y=1.598+j*.048
                loop((s*.757,y,1.582+j*.008),.063*X,.085*Z,.013,'thread',7)

def oars():
    group('06 • Sweeps and thole pins')
    for s in [-1,1]:
        p=V((s*.917,.286,.668))
        v=V((s*.88,.335 if s==1 else .226,-.558)).normalized()
        h=V((-.23*s,-.415,1)).normalized()
        w,n=coords(v,h)
        beam(p-V((0,.123,.079)),p+V((0,.123,.079)),.205,.067,steel,.009)
        for k in [-1,1]:
            a=p+k*.076*Y
            rod(a-.076*Z,a+.052*Z,.021,iron,6)
            studs(a+.055*Z,Z,.026,bronze)
        collar(p,v,.071,iron,.136,8)
        rod(p-v*.533,p+v*.863,.038,'cedar',7)
        tube([p-v*t for t in [.428,.589,.628]],[.043,.064,.053],'oak',7)
        if lod<2:
            for t in [.146,.185,.224]:collar(p-v*t,v,.048,'rope',.039)
            collar(p+v*.112,v,.043,bronze,.05)
        rings=[]
        for t,r,depth in [(.742,.06,.084),(.868,.122,.079),(1.04,.256,.062),(1.575,.271,.046),(1.643,.223,.039)]:
            rings.append([p+v*t+w*i+n*j for i,j in border(r,depth,.019 if lod==0 else 0)])
        sweep(rings,'cedar',.338,side=['oak','oak','cedar',edge,'cedar',edge,'cedar','oak'] if lod==0 else None)
        if lod<2:
            for t,r,shade in [(1.384,.046,'blue'),(1.458,.011,cream)]:
                beam(p+v*(t-r),p+v*(t+r),.277,.058,shade,.007,h)
            rod(p+v*.801+n*.022,p+v*1.324+n*.025,[.034,.012],'honey',5)
def rig():
    lantern()
    canopy()
    oars()
    gear()


def cask(p):
    group('07 • Staved bait barrel')
    p=V(p)
    profile=[(0,.222),(.105,.256),(.39,.287),(.688,.252),(.787,.22)]
    n=14 if not lod else 10
    if not lod:
        for i in range(n):
            t=i*2*pi/n
            a,b=t+.009,t+2*pi/n-.009
            rings=[]
            for z,r in profile:
                rings.append([p+V((w*cos(d),w*sin(d),z)) for w,d in [(r,a),(r,b),(r-.036,b),(r-.036,a)]])
            sweep(rings,['cedar','oak','cedar','deck','oak'][i%5],.276)
        lathe(p,[(t,r-.013) for t,r in profile[:-1]]+[(.758,.22)],'dark',n)
    else:lathe(p,profile,'oak',n)
    for z,r in [(.132,.266),(.395,.295),(.64,.265)]:
        lathe(p,[(z-.043,r-.006),(z-.031,r+.005),(z+.031,r+.005),(z+.043,r-.006)],steel,n)
        if not lod:
            for i in range(0,n,2):
                d=V((cos((i+.5)*2*pi/n),sin((i+.5)*2*pi/n),0))
                studs(p+d*(r-.003)+Z*z,d,.017,bronze)
    if lod<2:
        for i in range(-2,3):
            w=sqrt(.205**2-(.079*i)**2)
            beam(p+X*(i*.079)-Y*w+Z*.755,p+X*(i*.079)+Y*w+Z*.755,.078,.032,'deck',.005)
        lathe(p+X*.097,[(.77,.041),(.794,.036)],bark,7)
def crate(p,w,d,h,market=False):
    group('08 • Catch box | market' if market else '09 • Stores')
    p=V(p)
    a,b=w*.5,d*.5
    for s in [-1,1]:
        for i in range(3 if lod<2 else 1):
            n=3 if lod<2 else 1
            x=-a+(i+.5)*w/n
            y=-b+(i+.5)*d/n
            c=['cedar','oak','cedar'][i]
            beam(p+V((x,b*s,0)),p+V((x,b*s,h)),w/n,.032,c,.006,Y)
            beam(p+V((a*s,y,0)),p+V((a*s,y,h)),d/n,.033,c,.006,X)
        for z in [.045,h-.04]:
            c='blue' if market else 'honey'
            beam(p+V((-a-.043,s*b,z)),p+V((a+.043,s*b,z)),.084,.082,c,.01)
            beam(p+V((s*a,-b,z)),p+V((s*a,b,z)),.081,.082,c,.01)
            for t in [-1,1]:studs(p+V((t*(a-.014),s*(b+.042),z)),s*Y,.016,bronze)
        if lod<2:
            beam(p+V((-a+.021,s*(b+.013),.077)),p+V((a-.021,s*(b+.013),h-.078)),.067,.039,'deck',.005,Y)
            beam(p+V((s*(a+.014),-b+.016,.078)),p+V((s*(a+.014),b-.016,h-.084)),.061,.033,'deck',.005,X)
    for i in range(3):
        t=(i-1)*d/3
        z=h-.01 if not market else h-.075
        beam(p+V((-a,t,z)),p+V((a,t,z)),d/3,.041,'deck' if not market else 'dark',.007)
    if market:
        # Hand-shaped silver fish sit just inside the trading crate.
        for i in range(3):
            q=p+V(((i-1)*.094,.018*(-1)**i,h-.024))
            f=(Y*(1 if i!=1 else -1)+X*(.21-.17*i)).normalized()
            x=f.cross(Z)
            rings=[]
            for l,r,z in [(-.222,.058,.012),(-.138,.018,.013),(-.045,.06,.042),(.072,.069,.045),(.131,.056,.042),(.194,.013,.012)]:
                rings.append([q+f*l+x*(cos(t*pi/3)*r)+Z*(sin(t*pi/3)*z) for t in range(6)])
            sweep(rings,sea,side=[aqua if i!=1 else red,sea,tin,tin,sea,sea])
            if not lod:
                collar(q+f*.124+Z*.039,Z,.012,iron,.009,7)
                collar(q+f*.124+Z*.045,Z,.005,cream,.004,5)
        beam(p+V((a+.044,-.09,h-.046)),p+V((a+.044,.09,h-.046)),.024,.075,bronze,.008)
        studs(p+V((a+.057,0,h-.046)),X,.017,gold)

def rigging():
    group('10 • Hemp swags and reef knots')
    for s in [-1,1]:
        spans=[(-2.33,-1.10,.261),(-1.10,-.764,.071),(.481,1.365,.208),(1.365,2.32,.183),(2.32,2.6,.092)]
        if s==-1:spans[1:2]=[(-1.10,-.032,.182),(-.032,.481,.085)]
        for a,b,drop in spans:
            if lod==2 and b-a<.4:continue
            steps=(9 if lod==0 else 5) if b-a>.7 else 4
            pts=[]
            for k in range(steps+1):
                v=k/steps
                y=a+(b-a)*v
                w,h=at(y)
                pts.append((s*(w+.074+.024*sin(pi*v)),y,h-.061-drop*4*v*(1-v)))
            if lod==2:
                pts=[V(pts[0])-X*s*.047]+pts+[V(pts[-1])-X*s*.047]
            cord(pts,.028)
        if lod<2:
            for y in sorted(set(k for a,b,d in spans for k in (a,b))):
                w,h=at(y)
                grad=(at(y+.03)[0]-at(y-.03)[0])/.06
                tang=V((s*grad,1,0)).normalized()
                ax=V((s,-grad,0)).normalized()
                p=V((s*(w-.027),y,h-.06))
                for k in [-1,1] if not lod else [0]:
                    path=[p+tang*(k*.026+.018*i/8)+ax*r+Z*z for i,(r,z) in enumerate(
                        [(.107,-.035),(.091,.074),(.055,.107),(-.058,.107),(-.103,.063),(-.103,-.068),(-.04,-.102),(.056,-.117),(.106,-.05)])]
                    cord(path,.027)
                if not lod:cord([p+ax*.092-tang*.046+Z*.049,p+ax*.127-Z*.045,p+ax*.098+tang*.05-Z*.093],.024,'thread')
        # Short spliced line to the stern posts.
        if lod==0:
            cord([(s*.711,2.501,.765),(s*.829,2.615,.647),(s*.762,2.773,.543),(s*.547,2.813,.68),(s*.503,2.746,.814)],.022)
    if lod==2:return
    group('11 • Hand-knotted seine and cork floats')
    def net(u,v):
        y=-.824+.832*u+.046*v*sin(4*u+v)
        w,h=at(y)
        center=1-4*(u-.5)**2
        if v<0:
            return V((w+.073+v*.86,y,h+.041+.017*v))
        return V((w+.075+.038*sin(5*v+u)-.031*v,y,h+.033-v*(.303+center*.356)-.05*sin(pi*min(v*4,1))))
    cols,rows=(7,7) if not lod else (5,5)
    for direction in [1,-1]:
        for k in range(-rows if direction==1 else 0,cols+1 if direction==1 else cols+rows+1):
            pts=[net((k+direction*j*.5)/cols,j/rows) for j in range(rows+1) if 0<=k+direction*j*.5<=cols]
            if len(pts)>1: tube(pts,.008 if not lod else .01,'thread',4)
    for i in range(cols+1):
        u=i/cols
        cord([net(u,-.238)-Z*.15,net(u,-.218),net(u,-.131)+Z*.01,net(u,0),net(u,.13)],.011)
        if not lod and i%2==0:
            p=net(u,.122)
            tube([p+Z*z for z in [-.061,-.042,.042,.061]],[.021,.036,.036,.021],red if i%4==0 else orange,7)
            collar(p,Z,.037,cream,.031,7)
    for u in [0,1]:cord([net(u,j/rows) for j in range(rows+1)],.013)
    for v in [0,1]:cord([net(i/(cols*2),v) for i in range(2*cols+1)],.013)
    if not lod:
        for i in range(1,cols*2,2):
            p=net(i/(cols*2),1)
            cord([p,p+V((.011,.012,-.045)),p+V((.024,-.009,-.07))],.009)
            collar(p-Z*.023,Z,.016,bronze,.029,5)
def gear():
    # Keep the middle clear between the awning braces on the six-person stern.
    cask((.983 if breadth>1 else .338,2.252,.142))
    crate((-.962 if breadth>1 else -.314,2.239,.143),.468,.454,.566)
    if breadth>1:
        group('21 • Stern kneeling boards and outer chocks')
        for s in (-1,1):
            for y in (1.982,2.507):
                beam((s*.715,y,.204),(s*1.205,y,.204),.058,.089,'dark',.009)
                for x in (.749,1.17):studs((s*x,y,.248),Z,.013,bronze)
            # Braced risers catch the canopy's forward stays on the wider hull.
            beam((s*.851,1.06,.043),(s*.851,1.06,.618),.067,.075,'oak',.007)
            beam((s*.851,1.06,.26),(s*1.433,1.06,.523),.069,.054,'cedar',.009)
            for z in (.084,.553,.615):collar((s*.851,1.06,z),Z,.057,gold,.028,10)
    crate((-.564-.91*(breadth-1),.762,.049),.344,.56,.468,True)
    if not lod:
        group('12 • Coil on the foredeck')
        pts=[]
        for j in range(46):
            t=j*pi/6
            r=.056+.00252*j
            pts.append((r*cos(t),-2.307+.71*r*sin(t),.432+.002*cos(t)))
        cord(pts,.017)
        cord([pts[-1],(-.19,-2.21,.44),(-.24,-2.09,.43),(-.225,-2.036,.231),(-.285,-1.989,.188)],.017)
    rigging()


def water_seal():
    b=Batch()
    for i,(y,w,h) in enumerate(stations):
        b.verts([(-w,y,h-.11),(w,y,h-.11)])
        if i:
            n=i*2
            b.face([n-2,n-1,n+1,n],0,[(0,0),(1,0),(1,1),(0,1)])
    ob=b.finish('DryInterior',receivers,mask)
    ob.hide_render=True
    ob.hide_set(True)
    return ob

def export(levels,seal):
    # Only the export copies are merged. Preserve the named parts for editing.
    bpy.ops.object.select_all(action='DESELECT')
    out=[]
    for i,objects in enumerate(levels+[[seal]]):
        objects=sorted(objects,key=lambda ob:ob.data.materials[0]==lamp)
        for ob in objects:
            clone=ob.copy()
            clone.data=ob.data.copy()
            scene.collection.objects.link(clone)
            clone.hide_set(False)
            clone.hide_render=False
            clone.select_set(True)
        active=bpy.context.selected_objects[0]
        bpy.context.view_layer.objects.active=active
        if len(objects)>1:bpy.ops.object.join()
        active.name=ship+'_LOD'+str(i) if i<3 else 'WaterSeal'
        active.data.name=active.name
        bm=bmesh.new()
        bm.from_mesh(active.data)
        bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY')
        bm.to_mesh(active.data)
        bm.free()
        m=active.data
        m.update()
        assert min(f.area for f in m.polygons)>1e-10,active.name
        assert len(m.materials)==(1 if i==3 else 2)
        assert all(sum(abs(v) for v in uv.uv)>0 for uv in m.uv_layers[0].data)
        print('Export',active.name,len(m.polygons),list(active.dimensions),[x.name for x in m.materials],flush=True)
        out.append(active)
        active.select_set(False)
    for ob in out:ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(tmp/f'{ship}.fbx'),use_selection=True,
        global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',
        use_space_transform=True,bake_space_transform=True,axis_forward='-Z',axis_up='Y',
        object_types={'MESH'},mesh_smooth_type='OFF',use_triangles=True,
        use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode='STRIP',embed_textures=False)
    for ob in out:
        m=ob.data
        bpy.data.objects.remove(ob,do_unlink=True)
        bpy.data.meshes.remove(m)
def deliver():
    levels=[assemble(i) for i in range(3)]
    seal=water_seal()
    export(levels,seal)
    low.hide_render=True
    low.hide_viewport=True
    receivers.hide_render=True
    receivers.hide_viewport=True
    water=staging()
    # Keep the actual relief used for selected-to-active baking offstage.
    master=collection('05 • Sculpt source | relief sheet')
    with bpy.data.libraries.load(str(tmp/'Relief.blend'),link=False) as (library,append):
        append.objects=[n for n in library.objects if n.startswith('Carved cedar')]
    assert len(append.objects)==1
    master.objects.link(append.objects[0])
    master.hide_render=True
    master.hide_viewport=True
    studio.hide_viewport=True
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active
                space.region_3d.view_distance=7.35
                space.region_3d.view_location=(0,-.32,.82)
                space.region_3d.view_rotation=scene.camera.rotation_euler.to_quaternion()
                space.shading.type='SOLID'
                space.shading.color_type='TEXTURE'
                space.overlay.show_overlays=False
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=levels[0][0]
    bpy.ops.file.pack_all()
    scene.render.filepath=f'//{ship}.png'
    bpy.ops.wm.save_as_mainfile(filepath=str(here/f'{ship}.blend'),compress=True)
    picture(ship)
    if 'review' in sys.argv:
        for level in [1,2]:
            craft.hide_render=True
            low.hide_render=False
            for ob in low.objects:ob.hide_render=ob not in levels[level]
            scene.render.resolution_percentage=40 if level==1 else 24
            picture('Far'+str(level))

if __name__=='__main__':deliver()

