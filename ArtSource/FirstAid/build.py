"""Marine rescue kit. Bake atlas.py first, then run in Blender with -b -P build.py.
The origin is the bottom of the case. All design dimensions below are in mm.
"""
from pathlib import Path
from math import cos, sin, pi, tau, radians
import sys
import bpy
import bmesh
from mathutils import Vector as V, Matrix

here = Path(__file__).resolve().parent
assets = here.parents[1] / 'Assets/BelowTheSurface'
gear = assets / 'Models/FieldGear'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
X,Y,Z = V((1,0,0)),V((0,1,0)),V((0,0,1))
red, coral, oxblood, seal, navy, petrol, bronze, brass, hide, cord, cotton, gold, ivory, mint, silver, ocean = range(16)

mat = bpy.data.materials.new('RescueCase')
mat.use_nodes = True
tree = mat.node_tree
bs = tree.nodes.get('Principled BSDF')
bs.inputs['Metallic'].default_value = .21
bs.inputs['Roughness'].default_value = .43
bs.inputs['Emission Strength'].default_value = 1.13
for i,(name,port) in enumerate([('RescueCase','Base Color'),('RescueGlow','Emission Color')]):
    node = tree.nodes.new('ShaderNodeTexImage')
    node.image = bpy.data.images.load(str(gear/(name+'.png')))
    node.image.pack()
    node.location = (-530,350-i*460)
    tree.links.new(node.outputs[0],bs.inputs[port])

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


def sign(p,span,thickness,height,tile):
    # One continuous plus outline with clipped corners and a polished chamfer.
    a,b = span/2,thickness/2
    path = []
    for i in range(4):
        for x,y in [(a,b-2),(a-2,b),(b+1,b),(b,b+1),(b,a-2),(b-2,a)]:
            u = x*cos(i*pi/2)-y*sin(i*pi/2)
            v = y*cos(i*pi/2)+x*sin(i*pi/2)
            path.append((u,v))
    base = len(pts)
    n = len(path)
    for i,(s,width) in enumerate([(0,1),(height*.64,1),(height,.94)]):
        for u,v in path:
            pts.append(V(p)+(X*u+Z*v)*width-Y*s)
        if i:
            bridge(base+n*(i-1),base+n*i,n,tile)
    caps(base,base+2*n,n,tile,[(.5+u/span,.5-v/span) for u,v in path])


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


# Twin pressure shells, dark perimeter seal and stepped enamel face.
panel((0,0,78),(266,148,31),navy,28,5,steps=5)
panel((0,0,78),(268,150,10),bronze,28,3,steps=5)
panel((0,0,78),(269,151,5),navy,28,1.4,steps=5)
for side in (-1,1):
    panel((0,side*31,78),(261,144,46),red,25,10,steps=5,lip=coral)
    panel((0,side*54,78),(239,121,6),oxblood,20,2.2,steps=4)
    panel((0,side*56,78),(234,116,5),coral,18,1.6,steps=4)
    # Ribbed protectors and wraparound brass corner shoes.
    for direction in (-1,1):
        for i in (-1,0,1):
            panel((direction*128,side*29,76+i*16),(36,7,11),oxblood,3,1.3,Y,Z,2)
        for z in (19,136):
            panel((direction*111,side*27,z),(39,34,55),navy,12,6,steps=3)
            panel((direction*111,side*53,z),(32,27,8),bronze,9,2,steps=3,lip=brass)
            disc((direction*111,side*58,z),Y,5,3,brass,8)
            panel((direction*111,side*60,z),(6,1.6,1),seal,.6,.35,steps=1)
for side in (-1,1):
    panel((side*86,0,6),(47,13,91),navy,6,3,steps=2)
    panel((side*86,0,9),(48,5,91),bronze,2,1,steps=2)
    # Double-riveted leather tabs and D-shaped handle mounts.
    panel((side*79,0,150),(40,70,9),hide,8,2,X,Y)
    panel((side*79,0,155),(32,41,12),brass,6,2,X,Y,2)
    disc((side*79,0,165),Y,13,30,bronze)
    disc((side*79,-16,165),Y,8,4,brass,10)
    disc((side*79,-19,165),Y,4.5,3,navy,8)
    for y in (-27,27):
        disc((side*79,y,155),Z,3.6,3,gold,8)
    # Stitched retention straps on the back with buckles.
    panel((side*68,60,78),(31,119,7),hide,5,2,steps=2)
    panel((side*68,65,81),(37,41,6),brass,5,2,steps=2)
    panel((side*68,68,81),(28,32,4),seal,3,1,steps=2)
    panel((side*68,71,87),(22,48,5),hide,4,1.2,steps=2)
    disc((side*68,74,70),Y,3.8,2,gold,8)

# Bail centre lies exactly at the player's existing 195 mm carry socket.
tube([(-79,0,165),(-79,0,181),(-75,0,190),(-66,0,195),(66,0,195),
      (75,0,190),(79,0,181),(79,0,165)],Y,9,brass,10)
disc((0,0,195),X,14,125,navy,12,2.5)
for s in (-1,1):
    disc((63*s,0,195),X,15,9,bronze)
    disc((59*s,0,195),X,15.7,4,gold)
tube([(i*1.05-54,13.4*cos(tau*i/8),195+13.4*sin(tau*i/8)) for i in range(105)],X,2.4,cord,5)

# Seal plate with an ivory rescue cross, turquoise night markers and brass studs.
disc((0,-59,78),-Y,55,6,oxblood,36,2)
disc((0,-62,78),-Y,52,6,bronze,36,2)
disc((0,-65,78),-Y,49,5,navy,36)
ring((0,-67,78),49.6,2.6,brass,36)
disc((0,-67.2,78),-Y,42,3.3,red,32)
ring((0,-69,78),41,1.15,gold)
for i in range(8):
    a = tau*i/8
    disc((45*cos(a),-68,78+45*sin(a)),-Y,2.7,2.1,mint if i%2==0 else brass,8)
sign((0,-68,78),73,27,4,oxblood)
sign((0,-71,78),69,23,4.5,ivory)

# The removable bandage nests between two projecting brass clips on the left.
panel((-83,-60,81),(48,101,10),navy,12,3)
panel((-83,-65,81),(38,91,6),petrol,10,2)
for z in (41,121):
    panel((-83,-76,z),(46,8,36),brass,4,1.8,steps=2)
    disc((-83,-79,z),Z,13,10,bronze,12)
    panel((-83,-95,z),(29,9,7),gold,3,1,steps=2)
# Asymmetric cam latch with a glowing lock indicator.
panel((82,-59,78),(43,104,9),oxblood,12,2.2)
panel((82,-64,78),(34,100,8),hide,7,2)
panel((82,-68,89),(36,61,10),navy,8,2.5)
panel((82,-73,94),(29,49,7),brass,6,2)
panel((82,-78,92),(21,26,8),bronze,4,1.6)
panel((82,-82,92),(14,16,4),ocean,3,1)
panel((82,-84,92),(10,7,3),mint,2,1)
disc((82,-78,115),X,5,34,gold,8)
disc((82,-71,47),Y,6,7,brass,10)
# Two rear hinge barrels and a dark rubber valve in each end.
for s in (-1,1):
    disc((s*69,0,5),X,6,55,bronze,10)
    for x in (51,87):
        disc((s*x,0,5),X,7,10,brass,8)
    disc((s*133,0,78),X,19,8,navy,14)
    disc((s*138,0,78),X,15,5,brass,14)
    disc((s*141,0,78),X,10,4,ocean,12)
    for z in (73,78,83):
        panel((s*143,0,z),(12,2,2),silver,.8,.5,Y,Z,1)
case = finish('FirstAid')

# Removable dressing. Model its curled hem, hollow core and concentric rolled ends.
n = 24
section = [(6,-34),(6,34),(9,34.6),(10,33.9),(13,34.4),(14,33.8),
           (17,34.4),(19,33),(19,-33),(17,-34.4),(14,-33.8),(13,-34.4),(10,-33.9),(9,-34.6)]
for radius,z in section:
    for i in range(n):
        angle=tau*i/n
        pts.append(V((radius*cos(angle),radius*sin(angle),z)))
for j in range(len(section)):
    bridge(j*n,((j+1)%len(section))*n,n,hide if not j else cotton,rolled=True)
disc((0,0,0),Z,19.9,14,petrol,24)
disc((0,-20,0),Y,8,3,brass,12)
sign((0,-21,0),11,4.4,2,ivory)
dressing = finish('Dressing')
dressing.location = (-.083,-.080,.081)

# Blender -Y is the face of the case. Convert handedness so the dressing is on
# the diver's left, with both exported objects in metres and a centred roll pivot.
rotate = Matrix.Rotation(pi,4,'Z')
for obj in (case,dressing):
    obj.select_set(True)
    obj.data.transform(rotate)
    obj.location = rotate @ obj.location
    obj.data.update()
bpy.context.view_layer.objects.active = case
bpy.context.view_layer.update()
bpy.ops.export_scene.fbx(filepath=str(gear/'FirstAid.fbx'),use_selection=True,
    global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    use_space_transform=True, bake_space_transform=True, object_types={'MESH'},
    axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
    mesh_smooth_type='OFF',path_mode='STRIP',use_triangles=True)
for obj in (case,dressing):
    obj.data.transform(rotate.inverted())
    obj.location = rotate.inverted() @ obj.location
    obj.data.update()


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
scene.cycles.samples = 14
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

aim(cam,(.18,-1,.28),-.14)
cam.data.ortho_scale = .345
scene.render.film_transparent = True
scene.render.resolution_x = scene.render.resolution_y = 256
scene.render.filepath = str(assets/'UI/Inv/FirstAidKit.png')
bpy.ops.render.render(write_still=True)

aim(cam,(.48,-1,.49),-.10)
cam.data.ortho_scale = .404
scene.render.film_transparent = False
scene.render.resolution_x,scene.render.resolution_y = 1240,928
scene.cycles.samples = 24
scene.render.filepath = '//RescueCase.png'
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(here/'FirstAid.blend'))
if '--' in sys.argv:
    scene.render.filepath = str(Path(sys.argv[sys.argv.index('--')+1])/'RescueCase.png')
    bpy.ops.render.render(write_still=True)

