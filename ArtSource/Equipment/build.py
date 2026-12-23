"""Expedition equipment in millimetres. Bake atlas.py first."""
from pathlib import Path
from math import cos, sin, pi, tau, radians
import sys
import bpy
import bmesh
from mathutils import Vector as V, Matrix

here = Path(__file__).resolve().parent
assets = here.parents[1] / 'Assets/BelowTheSurface'
prefix = 'Tackle' if '--tackle' in sys.argv else 'Dive'
gear = assets / ('Models/Tackle' if prefix == 'Tackle' else 'Models/Expedition')
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
X,Y,Z = V((1,0,0)),V((0,1,0)),V((0,0,1))
red, coral, oxblood, seal, navy, petrol, bronze, brass, hide, cord, cotton, gold, ivory, mint, silver, ocean = range(16)

mat = bpy.data.materials.new(prefix+'Tools')
mat.use_nodes = True
tree = mat.node_tree
bs = tree.nodes.get('Principled BSDF')
bs.inputs['Metallic'].default_value = .21
bs.inputs['Roughness'].default_value = .43
bs.inputs['Emission Strength'].default_value = 1.13
for i,(name,port) in enumerate([(prefix+'Tools','Base Color'),(prefix+'Glow','Emission Color')]):
    node = tree.nodes.new('ShaderNodeTexImage')
    node.image = bpy.data.images.load(str(gear/(name+'.png')))
    node.image.pack()
    node.location = (-530,350-i*460)
    tree.links.new(node.outputs[0],bs.inputs[port])

relief = tree.nodes.new('ShaderNodeTexImage')
relief.image = bpy.data.images.load(str(gear/(prefix+'Normal.png')))
relief.image.colorspace_settings.name = 'Non-Color'
relief.image.pack()
relief.location = (-720,-520)
normal = tree.nodes.new('ShaderNodeNormalMap')
normal.inputs['Strength'].default_value = .54
normal.location = (-390,-490)
tree.links.new(relief.outputs[0],normal.inputs['Color'])
tree.links.new(normal.outputs[0],bs.inputs['Normal'])

pts, faces, uv = [], [], []


def face(indices,tile,texcoords):
    faces.append(indices)
    uv.extend([((tile%4+.05+.9*u)/4,1-(tile//4+.05+.9*v)/4) for u,v in texcoords])


def bridge(a,b,n,tile,*,rolled=False):
    for j in range(n):
        k = (j+1)%n
        if rolled:
            mapping = [(j/n,0),((j+1)/n,0),((j+1)/n,1),(j/n,1)]
        else:
            # Short bevels sample only a narrow band. Preserve the full length
            # of the grain on a side wall instead of stretching a sliver of it.
            across = min(.48,(pts[a+j]-pts[b+j]).length/90)
            along = min(.48,(pts[a+j]-pts[a+k]).length/124)
            u,v = .5-across,.5-along
            mapping = [(u,v),(u,1-v),(1-u,1-v),(1-u,v)]
        face((a+j,a+k,b+k,b+j),tile,mapping)


def caps(base,top,n,tile,coords):
    face(list(range(base,base+n)),tile,coords)
    face(list(range(top,top+n)),tile,coords)


def panel(pos, dims, tile, radius=3, bevel=1.4, h=X, v=Z, steps=3, lip=None):
    # Rounded silhouette with separate bevel strips and planar face UVs.
    w,b,d = (n/2 for n in dims)
    radius = min(w-.01,b-.01,radius)
    bevel = min(radius*.87,bevel,d*.77)
    n = 4*(steps+1)
    base = len(pts)
    for i,(s,shrink) in enumerate([(-d,bevel),(-d+bevel,0),(d-bevel,0),(d,bevel)]):
        coords = []
        for j,(dx,dy) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
            for k in range(steps+1):
                a = (j+k/steps)*pi/2
                x = dx*(w-radius)+(radius-shrink)*cos(a)
                y = dy*(b-radius)+(radius-shrink)*sin(a)
                pts.append(V(pos)+h*x+v*y+h.cross(v)*s)
                coords.append((.5+x/(2*w),.5-y/(2*b)))
        if i:
            bridge(base+n*(i-1),base+n*i,n,lip if lip is not None and i==3 else tile)
    caps(base,base+3*n,n,tile,coords)


def disc(p,axis,r,length,tile,n=12,bevel=1):
    a = X if abs(axis.x)<.9 else Y
    b = axis.cross(a)
    base = len(pts)
    bevel = min(bevel,length*.35,r*.4)
    end = length*.5
    for i,(s,radius) in enumerate([(-end,r-bevel),(-end+bevel,r),(end-bevel,r),(end,r-bevel)]):
        coords = []
        for j in range(n):
            t = tau*j/n
            pts.append(V(p)+axis*s+radius*(a*cos(t)+b*sin(t)))
            coords.append((.5+.5*cos(t),.5+.5*sin(t)))
        if i:
            bridge(base+n*(i-1),base+n*i,n,tile)
    caps(base,base+3*n,n,tile,coords)


def tube(path,guide,r,tile,n=8,closed=False):
    base = len(pts)
    path = list(map(V,path))
    size = len(path)
    for i,p in enumerate(path):
        tangent = ((path[(i+1)%size] if i+1<size or closed else p)
                   -(path[i-1] if i or closed else p)).normalized()
        b = tangent.cross(guide).normalized()
        a = b.cross(tangent)
        assert b.length>.99
        for j in range(n):
            angle = tau*(j+.5)/n
            pts.append(p+r*(a*cos(angle)+b*sin(angle)))
    for i in range(size if closed else size-1):
        bridge(base+n*i,base+n*((i+1)%size),n,tile)
    if not closed:
        caps(base,base+n*(size-1),n,tile,
             [(.5+.4*cos(tau*j/n),.5+.4*sin(tau*j/n)) for j in range(n)])


def ring(p,r,t,tile,count=32):
    tube([V(p)+r*(X*cos(tau*j/count)+Z*sin(tau*j/count)) for j in range(count)],Y,t,tile,6,True)


def finish(name):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([p*.001 for p in pts],[],faces)
    mesh.materials.append(mat)
    layer = mesh.uv_layers.new(name='Trim')
    assert len(uv)==len(mesh.loops)
    for i,value in enumerate(uv):
        layer.data[i].uv = value
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='BEAUTY')
    assert all(f.calc_area()>1e-11 for f in bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj = bpy.data.objects.new('GEO-'+name,mesh)
    scene.collection.objects.link(obj)
    print(obj.name,len(mesh.vertices),'vertices',len(mesh.polygons),'triangles')
    pts.clear()
    faces.clear()
    uv.clear()
    return obj



def gauge(p,r):
    disc(p,Y,r,11,trim,20)
    disc(p-Y*6,Y,r*.84,3,seal,20)
    for j in range(9):
        a = j*pi*1.4/8-.62
        disc(p-Y*8+(X*cos(a)+Z*sin(a))*r*.68,Y,r*.07,2,red if j==0 else mint,6)
    tube([p-Y*9,p-Y*9+(X*.34+Z*.47)*r],Y,r*.073,ivory,6)
    disc(p-Y*10,Y,r*.16,4,gold)

def marks(p,span=12):
    for j in range(t):
        panel(p+X*span*(j-(t-1)*.5),(span*.58,span,3),glow,1,steps=1)

def Tank():
    for i in range(1+(t>=2)+(t==5)):
        x=(i-((t>=2)+(t==5))*.5)*124
        h=230+t*20
        disc((x,0,0),Z,58,h,paint,16,15)
        for s in (-1,1):
            disc((x,0,s*(h/2-16)),Z,61,24,trim,16,4)
            disc((x,0,s*h*.25),Z,60,22,hide,16)
            panel((x,-60,s*h*.25),(28,26,8),trim,5)
            panel((x,-65,s*h*.25),(15,12,3),seal)
        if t>=3:
            for u in (-1,1):
                panel((x+u*37,-45,0),(9,h*.36,8),glow)
        disc((x,0,h*.5+12),Z,21,32,bronze)
        disc((x,0,h*.5+35),Z,11,23,trim)
        disc((x,0,h*.5+48),Z,28,9,red,10)
        tube([(x,0,h*.5+24),(x+42,0,h*.5+24),(x+66,6,h*.5),(x+72,20,15),(x+51,22,-32)],Y,10,seal)
        gauge(V((x,-58,0)),28)
        if t>=4:
            disc((x,0,-h/2),Z,45,14,navy)
            disc((x,0,-h/2-8),Z,36,6,glow)

def Lamp():
    # Emitter on -Y, pivot at the grip.
    r=30+4*t
    disc((0,0,0),Y,22,155,paint,14,4)
    for i in range(7):
        disc((0,9*i-12,0),Y,24,6,seal)
    for a,rad,l,c in [(70,26,16,trim),(-50,27,15,trim),(-66,r*.84,26,seal),(-89,r,34,paint),(-109,r+2,12,trim),(-115,r-5,6,seal),(-119,r-9,4,glow)]:
        disc((0,a,0),Y,rad,l,c,20,3)
    panel((0,-35,24),(18,26,8),red,h=X,v=Y)
    for i in range(t+2):
        a=tau*i/(t+2)
        d=X*cos(a)+Z*sin(a)
        tube([d*(r-2)-Y*82,d*(r+3)-Y*100,d*(r+3)-Y*120],Y.cross(d),4,trim)
    if t>=3:
        tube([(0,-64,22),(0,-42,68),(0,37,68),(0,63,22)],X,8,trim)
        disc((0,0,68),Y,11,65,seal)
    if t>=4:
        for s in (-1,1):
            disc((s*r,-79,0),Y,15,38,navy)
            disc((s*r,-99,0),Y,11,6,glow)

def Sonar():
    panel((0,0,0),(134,146,48),paint,22,7,lip=trim)
    disc((0,-27,8),Y,58,14,trim,24)
    disc((0,-35,8),Y,53,6,seal,24)
    for r in [16,32,47]:
        ring((0,-39,8),r,1,mint)
    tube([(-42,-40,-11),(0,-40,8),(42,-40,27)],Y,1,petrol)
    tube([(0,-41,8),(21,-41,50)],Y,2,glow)
    for i in range(t+1):
        disc((35*cos(i*4),-41,8+25*sin(i*9)),Y,3,4,ivory)
    marks(-Y*25-Z*58)
    for s in (-1,1):
        disc((s*48,-27,-54),Y,11,16,trim)
        if s==1 or t>=3:
            disc((s*39,0,90),Z,9,45,trim)
            disc((s*39,0,112+5*t),Z,5,28+10*t,seal)
            disc((s*39,0,126+10*t),Z,6,9,glow)
        for j in range(t//2):
            disc((s*68,0,34*j),X,14,18,trim,10)

def Drive():
    for x in ([0] if t<4 else [-109,109]):
        p=x*X
        for y,c in [(-26,trim),(25,trim),(0,paint)]:
            ring(p+y*Y,93,12 if y else 20,c)
        disc(p,Y,30,106,seal,16,9)
        disc(p-Y*53,Y,23,13,trim)
        disc(p-Y*60,Y,15,5,glow)
        for j in range(t+3):
            a=tau*j/(t+3)
            d=X*cos(a)+Z*sin(a)
            k=Y.cross(d)
            panel(p+d*51,(72,33,9),silver,15,3,h=d,v=(k+Y*.56).normalized())
            tube([p+d*25-Y*32,p+d*57-Y*39+k*14,p+d*95-Y*21+k*18],Y,4,paint)
        for a in (-1,1):
            panel(p+Z*a*99,(65,21,92),paint,9,4,lip=trim)
            marks(p+Z*a*99-Y*47)
    for s in (-1,1):
        x=109 if t>=4 else 0
        tube([(s*(x+76),0,-55),(s*(x+145),0,-70),(s*(x+171),0,-46),(s*(x+171),0,46),(s*(x+145),0,70),(s*(x+76),0,55)],Y,11,trim)
        disc((s*(x+171),0,0),Z,16,85,seal)
        disc((s*(x+171),0,44),Z,17,9,red)
    if t>=3:
        panel((0,0,115),(94,55,53),navy,10,4,lip=trim)
        gauge(Z*115-Y*28,23)

def luggage(hold):
    h,w,d=(230+t*24,410+t*44,310) if hold else (178+t*15,210+t*14,100)
    panel((0,0,0),(w,h,d),paint,26,12,lip=trim)
    panel((0,0,h*.35),(w+8,h*.33,d+12),navy,14,7,lip=trim)
    panel((0,0,h*.17),(w+10,13,d+14),trim,6)
    for s in (-1,1):
        x=s*w*.317
        panel((x,0,0),(w*.11,h+12,d+20),hide,7,4)
        panel((x,-d*.5-11,h*.16),(w*.14,43,11),trim,6)
        panel((x,-d*.5-18,h*.16),(w*.08,26,5),seal,3)
        disc((x,-d*.5-22,h*.16),Y,6,4,gold)
        for j in (-1,1):
            if hold or t>=3:
                panel((s*(w*.5-15),0,j*(h*.5-16)),(38,43,d+9),trim,9,3)
        if t>=2:
            panel((s*w*.5,0,-h*.1),(48,h*.57,d*.93),navy,15,5,lip=trim)
    tube([(-44,0,h*.5-3),(-39,0,h*.5+29),(39,0,h*.5+29),(44,0,h*.5-3)],Y,8,bronze)
    f=-Y*(d*.5+8)
    if t>=3:
        panel(f-Z*h*.18,(w*.44,h*.44,31),hide,12,4,lip=trim)
        f-=Y*16
    marks(f-Z*h*.31,14)
    gauge(f-Z*h*.1,25 if not hold else 40)
    if t>=4:
        for s in (-1,1):
            panel((s*w*.157,-d*.5-7,h*.34),(12,h*.25,6),glow)

def Recovery():
    disc((0,0,0),X,53,104,navy)
    for i in range(11):
        tube([(X*(i-5)*9)+53*(Y*cos(j*tau/18)+Z*sin(j*tau/18)) for j in range(18)],X,5,cord,5,True)
    for s in (-1,1):
        disc((s*56,0,0),X,73,17,paint,16,4)
        disc((s*66,0,0),X,46,9,trim)
        disc((s*73,0,0),X,27,8,glow)
    tube([(-55,0,58),(-55,0,101),(55,0,101),(55,0,58)],Y,9,trim)
    disc((0,0,101),X,13,83,seal)
    tube([(0,-53,0),(0,-45,-51),(0,0,-100)],X,7,cord)
    disc((0,0,-99),Z,24,46,trim,10,6)
    disc((0,0,-101),Z,25,9,glow)
    for i in range(t+1):
        d=X*cos(i*tau/(t+1))+Y*sin(i*tau/(t+1))
        tube([-Z*112,d*47-Z*137,d*56-Z*178,d*40-Z*203,d*14-Z*213],d.cross(Z),9,trim,6)
        disc(d*47-Z*137,d.cross(Z),12,22,paint)

def Fins():
    panel((0,35,0),(141,270,29),seal,38,9,h=X,v=Y)
    panel((0,98,29),(146,129,66),paint,36,17,h=X,v=Y,lip=trim)
    for i in (-1,1):
        tube([(i*59,92,26),(i*71,-65,57),(i*56,-102,67),(0,-116,69)],Z,10,hide)
        panel((i*64,31,42),(26,46,35),trim,7,4)
    length=250+32*t
    # Loft the blade along the foot, split the tips into swept vanes.
    for s in (-1,1):
        def blade(f,u):
            w=66+(27+t*8)*sin(f*1.92)
            return X*s*(4+u*w+f**3*(t-1)*6)+Y*(110+length*f-(1-u)**2*f**3*(13+t*18))+Z*(9-24*f**2+u**3*f*24)
        for i in range(6):
            for j in range(4):
                base=len(pts)
                for z in [-10,0]:
                    for k,l in [(0,0),(1,0),(1,1),(0,1)]:
                        pts.append(blade((i+k)/6,(j+l)/4)+Z*z)
                bridge(base,base+4,4,paint)
                caps(base,base+4,4,paint if j!=3 else navy,[(0,0),(1,0),(1,1),(0,1)])
        for u in ([.05,.99] if t<3 else [.05,.55,.99]):
            tube([blade(i/6,u) for i in range(7)],Z,6 if u>.6 else 4,trim if u>.6 else glow)
        for j in range(t):
            tube([blade(.34+j*.1,.18),blade(.42+j*.1,.78)],Z,3,glow)
    for j in (-1,0,1):
        panel((j*26,94,63),(11,60,6),trim if j else glow,h=X,v=Y)

def Net(reach=0, widening=0):
    length=365+t*26+reach
    r=220+28*t+widening
    F=Z*.94-Y*.341
    U=-Y*.94-Z*.341
    disc(Z*((length-160)/2),Z,19,length+160,paint,12)
    disc(-14*Z,Z,21,222,hide)
    for i in range(12):
        disc(Z*(i*19-120),Z,23,7,seal)
    for j in [-143,113,141,length-67,length-45]:
        disc(Z*j,Z,25,14,trim)
    root=length*Z
    center=root+F*r
    def edge(a):
        return (X*sin(a)*(1-.14*cos(a))-F*cos(a))*r*(1+.04*sin(4*a)**2*(t-3))
    def rim(a):
        return center+edge(a)
    for d,c,m in [(0,trim,18),(17,glow,6),(-17,paint,11)]:
        tube([rim(i*tau/64)+d*U for i in range(64)],U,m,c,8,True)
    for s in (-1,1):
        tube([root-Z*85,rim(s*.34)-F*41,rim(s*.79)],U,18,trim)
        for j in range(t-2):
            a=s*(1.6+j*.48)
            tube([rim(a-.21*s),rim(a)+s*X*49,rim(a+.36*s)+s*X*35],U,13,trim)
            tube([rim(a)+s*X*46,rim(a+.25*s)+s*X*41],U,17,glow)
    gauge(root+U*22,46)
    n=20
    def knot(a,f):
        return center+edge(a)*(.09+.91*cos(f*pi/2)**.68)-U*r*f*1.22+F*f*f*55
    for i in range(n):
        a=tau*i/n
        disc(rim(a),U,23,52,trim,8)
        disc(rim(a)+U*27,U,14,9,glow,8)
        for s in (-1,1):
            path=[knot(a+s*pi*j/n,j/10) for j in range(11)]
            tube(path,X,4.2,coral if s==1 else petrol,5)
        tube([knot(a,1),center-U*(r*1.22+22)+F*55],X,4,trim,4)

def export(obj):
    # The landing nets are authored with the shaft on +Z and the mouth on -Y.
    # Match the starter nets in Unity (-Y shaft, +Z mouth) about the grip origin.
    rotate=Matrix.Rotation(pi,4,'Y' if obj.data.name.startswith('Net') else 'Z')
    obj.select_set(True)
    obj.data.transform(rotate)
    obj.data.update()
    bpy.context.view_layer.objects.active=obj
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(gear/(obj.data.name+'.fbx')),use_selection=True,
        global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        use_space_transform=True, bake_space_transform=True, object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
        mesh_smooth_type='OFF',path_mode='STRIP',use_triangles=True)
    obj.select_set(False)
    obj.data.transform(rotate.inverted())
    obj.data.update()
    obj.hide_render=True


def aim(obj,position,roll=0):
    obj.location = position
    look = (V((0,0,.097))-V(position)).to_track_quat('-Z','Y').to_matrix()
    obj.rotation_euler = (look @ Matrix.Rotation(roll,3,'Z')).to_euler()


def light(position,power,size,color):
    data = bpy.data.lights.new('Softbox','AREA')
    data.energy, data.size, data.color = power,size,color
    obj = bpy.data.objects.new('Softbox',data)
    scene.collection.objects.link(obj)
    aim(obj,position)


cam = bpy.data.objects.new('Showcase',bpy.data.cameras.new('Case'))
scene.collection.objects.link(cam)
scene.camera = cam
cam.data.type = 'ORTHO'
scene.render.engine = 'CYCLES'
scene.cycles.samples = 6
scene.cycles.use_denoising = True
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.resolution_percentage = 100
scene.world = bpy.data.worlds.new('Sea')
scene.world.use_nodes = True
world = scene.world.node_tree
background = world.nodes.get('Background')
tex = world.nodes.new('ShaderNodeTexCoord')
split = world.nodes.new('ShaderNodeSeparateXYZ')
tone = world.nodes.new('ShaderNodeValToRGB')
tone.color_ramp.elements[0].color = (.004,.012,.023,1)
tone.color_ramp.elements[1].color = (.026,.093,.128,1)
world.links.new(tex.outputs['Window'],split.inputs[0])
world.links.new(split.outputs['Y'],tone.inputs[0])
world.links.new(tone.outputs[0],background.inputs[0])
light((-.29,-.38,.53),4.6,.34,(1,.77,.48))
light((.42,-.24,.25),2.5,.35,(.61,.81,1))
light((.26,.28,.43),7.5,.23,(.43,.78,1))
light((-.12,-.31,.03),.85,.28,(1,.85,.74))


scene.render.film_transparent=True
scene.render.resolution_x=scene.render.resolution_y=256

def render_icon(obj,view,roll):
    obj.hide_render=False
    aim(cam,view,roll)
    rot=cam.rotation_euler.to_matrix()
    coords=[rot.transposed() @ v.co for v in obj.data.vertices]
    low=V([min(c[i] for c in coords) for i in range(3)])
    high=V([max(c[i] for c in coords) for i in range(3)])
    scale=.26/max((high-low)[:2])
    obj.scale=(scale,)*3
    obj.rotation_euler=(Matrix.Rotation(pi/2,3,'X') @ rot.transposed()).to_euler()
    obj.location=V((0,0,.097))-obj.rotation_euler.to_matrix() @ (rot @ ((low+high)*.5))*scale
    aim(cam,(0,-1,.097))
    cam.data.ortho_scale=.286
    scene.render.filepath=str(gear/(obj.data.name+'.png'))
    bpy.ops.render.render(write_still=True)
    obj.hide_render=True


def studio():
    for light_obj in scene.objects:
        if light_obj.type=='LIGHT':
            light_obj.location*=8
            light_obj.data.energy*=64
            light_obj.data.shape='DISK'
            light_obj.data.size*=8
    cam.location.y=-5


if __name__=='__main__':
    objects=[]
    for row,fn in enumerate([Tank,Lamp,Fins,Sonar,Drive,Recovery,'Pack','Hold',Net]):
        for t in range(4 if fn==Net else 0 if fn==Lamp else 1,6):
            paint,trim,glow=[(petrol,bronze,mint),(red,brass,ivory),(coral,silver,mint),
                              (navy,gold,mint),(ocean,gold,oxblood)][t-1]
            if t==0:
                paint,trim,glow=hide,bronze,ivory
            if callable(fn):
                fn()
                name=fn.__name__
            else:
                luggage(fn=='Hold')
                name=fn
            obj=finish(name+str(t))
            export(obj)
            objects.append((obj,row if t else 8,t if t else 1,name))
    for obj,row,t,name in objects:
        view,roll={'Lamp':((.88,-.69,.47),-.45),'Fins':((.36,-.38,1.2),.74),
                   'Net':((.46,-1,.47),.6),'Recovery':((.74,-1,.38),.15)}.get(name,((.42,-1,.43),-.12))
        render_icon(obj,view,roll)
        obj.location+=V(((t-3)*.32,0,(4-row)*.32))
    for obj,*_ in objects:
        obj.hide_render=False
    studio()
    cam.data.ortho_scale=2.92
    scene.render.film_transparent=False
    scene.render.resolution_x,scene.render.resolution_y=1120,1990
    scene.cycles.samples=10
    scene.render.filepath='//Lineup.png'
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(here/'Expedition.blend'),compress=True)
    if '--' in sys.argv:
        scene.render.filepath=str(Path(sys.argv[sys.argv.index('--')+1])/'Lineup.png')
        bpy.ops.render.render(write_still=True)
