"""Build the four meter-scale landing nets. Run atlas.py first, then Blender -b -t 8 -P build.py.
Optional -- <directory> saves a studio comparison outside the Unity project.
"""
import math
from math import pi, tau, sin, cos
from pathlib import Path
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
scene.render.engine = 'CYCLES'
scene.cycles.samples = 10
scene.cycles.use_denoising = True
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.resolution_percentage = 100
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'

oak, walnut, gold, bronze, navy, teal, hemp, hide, jade, blue, silk, gilt, frost, amethyst, ink, steel = range(16)
mat = bpy.data.materials.new('NetInlay')
mat.use_nodes = True
graph = mat.node_tree
bs = graph.nodes.get('Principled BSDF')
bs.inputs['Metallic'].default_value = .23
bs.inputs['Roughness'].default_value = .4
bs.inputs['Emission Strength'].default_value = 1.8
for i, (file, port) in enumerate([('NetInlay', 'Base Color'), ('NetGlow', 'Emission Color')]):
    node = graph.nodes.new('ShaderNodeTexImage')
    node.image = bpy.data.images.load(str(gear / (file+'.png')))
    node.image.pack()
    node.location = (-540, 310-i*450)
    graph.links.new(node.outputs[0], bs.inputs[port])

X, Y, Z = V((1,0,0)), V((0,1,0)), V((0,0,1))
verts, faces, uv = [], [], []


def face(loop, tile, coords):
    faces.append(loop)
    uv.extend([((tile%4+.07+.86*u)/4, 1-(tile//4+.07+.86*v)/4) for u,v in coords])


def pipe(path, radii, tile, sides=8, guide=Z, loop=False, flat=1):
    """Sweep a polygon along a spine. Share rim vertices, cut the UV seam per corner."""
    n, start = len(path), len(verts)
    length = [(p-path[i-1]).length for i,p in enumerate(path)]
    length[0] = 0
    total = sum(length) + ((path[0]-path[-1]).length if loop else 0)
    def index(i,j):
        return start + (i%n)*sides + j%sides
    for i, p in enumerate(path):
        prev = path[i-1] if i or loop else p
        nxt = path[(i+1)%n] if i+1<n or loop else p
        t = (nxt-prev).normalized()
        b = t.cross(guide).normalized()
        a = b.cross(t).normalized()
        assert b.length > .99
        if not loop:
            guide = a
        r = radii[i] if isinstance(radii,list) else radii
        for j in range(sides):
            angle = tau*(j+.5)/sides
            verts.append(p + r*(a*cos(angle)*flat + b*sin(angle)))
    for i in range(n if loop else n-1):
        u = sum(length[:i+1])/total
        end = sum(length[:i+2])/total if i<n-1 else 1
        for j in range(sides):
            v, w = j/sides, (j+1)/sides
            face((index(i,j),index(i+1,j),index(i+1,j+1),index(i,j+1)),tile,
                 [(u,v),(end,v),(end,w),(u,w)])
    if not loop:
        for i in (0,n-1):
            face([index(i,j) for j in range(sides)], tile,
                 [(.5+.38*cos(tau*j/sides),.5+.38*sin(tau*j/sides)) for j in range(sides)])


def ferrule(p, axis, r, length, tile, sides=10):
    bevel = min(r*.23,length*.25)
    pipe([p+axis*s for s in (-length/2,-length/2+bevel,length/2-bevel,length/2)],
         [r*.83,r,r,r*.83],tile,sides,X if abs(axis.x)<.8 else Z)


def jewel(p, side, up, w, h, thick, tile, corners=4, hollow=.85):
    # A raised star-cut inset with a ridge down the long axis.
    base = len(verts)
    normal = side.cross(up).normalized()
    verts.extend([p+normal*thick, p-normal*thick*.7])
    for j in range(corners):
        a = tau*j/corners
        verts.append(p+(side*(sin(a)*w)+up*(cos(a)*h))*(hollow if j%2 else 1))
    for j in range(corners):
        for k in range(2):
            face((base+k,base+2+j,base+2+(j+1)%corners),tile,[(.5,.5),(.02,0),(.98,1)])


def build(tier):
    verts.clear()
    faces.clear()
    uv.clear()
    # Local Y is the shaft. The hand stays centered on the leather wrapping.
    length = [.322,.361,.399,.439][tier]
    radius = [.178,.216,.253,.294][tier]
    reach = [.202,.238,.273,.316][tier]
    depth = [.228,.281,.34,.396][tier]
    gauge = .013 + tier*.0017
    knots = 12 + 2*tier
    trim = [bronze,gold,gold,gilt][tier]
    wood = [oak,walnut,navy,ink][tier]
    wrap = [teal,teal,blue,silk][tier]
    line = [hemp,jade,blue,silk][tier]
    gem = [teal,jade,frost,amethyst][tier]
    angle = math.radians([27,26,24,22][tier])
    F = Y*cos(angle)+Z*sin(angle)
    U = Z*cos(angle)-Y*sin(angle)
    root = Y*length
    center = root + reach*F
    pipe([Y*s for s in (-.157,-.12,.08,.148,length-.066,length+.026)],
         [.017,.019,.018,.015,.018,.021],wood,12)
    ferrule(-.01*Y,Y,.020,.228,hide,12)
    for s in [-.145, .114,length-.078,length-.054]:
        ferrule(s*Y,Y,.024,.024 if s<.12 else .013,trim)
    for s in [-.126,.097,length-.094]:
        ferrule(s*Y,Y,.022,.009,hemp if not tier else gem)
    # Continuous helical grip and recessed metal pommel.
    pipe([.020*(X*cos(a)+Z*sin(a))+Y*(-.12+.21*i/96)
          for i in range(97) for a in [tau*i/8]],.004,wrap,5,X)
    ferrule(-.163*Y,Y,.021,.019,wood)
    ferrule(-.174*Y,Y,.016,.009,trim)
    if tier:
        for sign in (-1,1):
            pipe([X*(sign*.013)+Y*s+Z*.008 for s in [.124,.144,length-.105,length-.085]],
                 [.001,.003,.003,.001],trim,5)
        jewel(Y*((.142+length-.094)/2)+Z*.015,X,Y,.009,.038,.005,gem)
    for i in range(5):
        ferrule((length-.045+i*.009)*Y,Y,.023,.009,wrap,10)

    def edge(a):
        # Pear, flared bow, chamfered shield, and scalloped crown.
        c,s = cos(a),sin(a)
        x = s*(1-[.12,.26,.17,.14][tier]*c)
        y = -c
        if tier == 1:
            y *= 1+.18*s*s
        if tier >= 2:
            x *= 1+.14*c*c
            y *= 1+.19*s*s
        if tier == 3:
            x *= 1+.058*cos(6*a)
            y *= 1+.045*cos(6*a)
        return X*(radius*x)+F*(reach*y)
    def rim(a):
        return center+edge(a)
    count = knots*3
    points = [rim(tau*i/count) for i in range(count)]
    pipe(points, gauge, [oak,bronze,navy,ink][tier],10,U,True,1.13)
    pipe([p+U*gauge for p in points],.0034+tier*.00045,
         [walnut,gold,frost,amethyst][tier],6,U,True)
    if tier > 0:
        pipe([p+(p-center).normalized()*(gauge*.93)+U*.004 for p in points],
             .0046,trim,5,U,True)
    # Bronze throat and curved braces that carry the scoop into the shaft.
    for sign in (-1,1):
        arc = [root-Y*.067,root-.024*Y+X*(sign*radius*.20),
               root+X*(sign*radius*.38),rim(sign*.67),rim(sign*.96)]
        pipe(arc,[.016,.016,.014,.013,.011],trim,8,U)
        if tier >= 1:
            pipe([p+U*.012 for p in arc], [.002,.004,.005,.004,.002],wood,6,U)
        if tier > 1:
            pipe([root-.095*Y,root-.062*Y+X*(sign*.05),rim(sign*.82)-.028*F,
                  rim(sign*1.4)], [.009,.011,.008,.004],trim,6,U)
    ferrule(root+.014*U,U,.036+tier*.005,.019,trim,12)
    ferrule(root+.024*U,U,.028+tier*.005,.009,wood,12)
    jewel(root+.030*U,X,F,.024+tier*.005,.031+tier*.006,.009,gold,8,.50)
    jewel(root+.039*U,X,F,.011+tier*.002,.018+tier*.002,.007,gem)
    for i in range(knots):
        a = tau*i/knots
        t = (rim(a+.005)-rim(a-.005)).normalized()
        ferrule(rim(a),t,gauge+.0055,.021+(i%2)*.007,wrap if i%2 else trim,8)
        if i%2 == 1:
            ferrule(rim(a),t,gauge+.0065,.008,hemp if tier<2 else gold,8)
        elif tier>=2:
            jewel(rim(a)+U*(gauge+.005),t,U.cross(t),.009,.009,.004,gem)
    if tier > 0:
        # Swept wing tips with a second blade on the final tier.
        for sign in (-1,1):
            for j in range(1 if tier<3 else 2):
                a = sign*(1.69+j*.47)
                l = (.033+tier*.016)*(1-.32*j)
                fin = [rim(a-sign*.37),rim(a-sign*.08)+sign*X*.022,
                       rim(a)+sign*X*(.034+.009*tier)+F*l*.4,
                       rim(a)+sign*X*(.03+.008*tier)+F*l*1.32]
                pipe(fin,[.011,.022,.015,.0012],trim,6,U,False,.67)
                pipe([p+U*.009 for p in fin],[.003,.012,.006,.0008],gem,5,U,False,.68)
        jewel(rim(pi),X,F,.034,.039+.009*tier,.021,trim,8,.58)
        jewel(rim(pi)+U*.019,X,F,.015,.031,.009,gem)
        if tier==3:
            for sign in (-1,1):
                jewel(rim(pi+sign*.34),X,F,.018,.039,.017,gold)
    # Two interlaced rope families. Alternating rows meet at each half-step.
    rows = 6+tier
    def knot(a,j):
        f = j/rows
        width = .16+.84*cos(f*pi*.5)**.73
        return center+edge(a)*width-U*(.010+depth*f)+F*(.12*depth*f*f)
    for i in range(knots):
        a = tau*i/knots
        for direction in (-1,1):
            path = [knot(a+direction*pi*j/knots,j) for j in range(rows+1)]
            pipe(path,.0033+tier*.00024,line if direction==1 or tier<2 else jade if tier==2 else silk,5,X)
        for j in range(1,rows,2):
            p = knot(a+pi*j/knots,j)
            jewel(p,X,F,.0057,.0057,.0066,wrap if tier<2 else gem)
    base = [knot(tau*(i+rows*.5)/knots,rows) for i in range(knots)]
    pipe(base,.006,wrap,6,U,True)
    end = center-U*(depth+.032)+F*(depth*.12)
    for p in base:
        pipe([p,end],.0032,line,4,X)
    ferrule(end,U,.014,.025,trim,8)
    jewel(end-U*.016,X,U,.011,.018,.01,gem)
    name = 'FishingNet'+(str(tier+1) if tier else '')
    if '--salvage' in sys.argv:
        # A separately equippable sleeve follows each of the four rim profiles.
        verts.clear();faces.clear();uv.clear()
        name='MarineBraid'+str(tier)
        for j in (-1,1):
            pipe([rim(tau*k/64)+U*.018*j for k in range(64)],.0056,gold,7,U,True)
            pipe([Y*(length-.031),rim(.38*j)-U*.019,rim(.79*j)-U*.019],.008,steel,8)
            pipe([Y*(.14+.115*k/46)+.024*(X*sin(k*.64+j*pi/2)+Z*cos(k*.64+j*pi/2)) for k in range(47)],.004,hemp,5)
        for j in range(0,knots,2):
            a=tau*j/knots
            pipe([rim(a)+U*.021,knot(a,1),knot(a,3),knot(a,rows),end],.0045,jade,6,X)
            jewel(rim(a)+U*.018,X,F,.011,.013,.006,gilt,6)
        ferrule(Y*.141,Y,.027,.017,bronze,12)
        ferrule(Y*.255,Y,.028,.014,gold,12)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    assert len(mesh.loops)==len(uv)
    channel = mesh.uv_layers.new(name='Trim')
    for i, coord in enumerate(uv):
        channel.data[i].uv = coord
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj = bpy.data.objects.new('GEO-'+name,mesh)
    scene.collection.objects.link(obj)
    return obj

# Export one rigid mesh per tier, with local -Y along the shaft and +Z through the mouth in Unity.
def export(obj):
    for other in bpy.context.selected_objects:
        other.select_set(False)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    basis = Matrix(((-1,0,0),(0,0,-1),(0,-1,0))).to_4x4()
    obj.data.transform(basis)
    obj.data.update()
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(gear/(obj.data.name+'.fbx')),use_selection=True,
        global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        use_space_transform=True, bake_space_transform=True, object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
        mesh_smooth_type='OFF',path_mode='STRIP',use_triangles=True)
    obj.data.transform(basis.inverted())
    obj.data.update()


def look(obj, pos, target, roll=0):
    obj.location = pos
    obj.rotation_euler = ((V(target)-V(pos)).to_track_quat('-Z','Y').to_matrix()
                          @ Matrix.Rotation(roll,3,'Z')).to_euler()


def light(pos, power, size, color):
    data = bpy.data.lights.new('Softbox','AREA')
    data.energy, data.size, data.color = power,size,color
    obj = bpy.data.objects.new('Softbox',data)
    scene.collection.objects.link(obj)
    look(obj,pos,(0,.35,0))


if '--salvage' in sys.argv:
    gear=assets/'Resources/Haven'
    for i in range(4):export(build(i))
    sys.exit(0)
nets = [build(i) for i in range(4)]
for net in nets:
    export(net)
    net.hide_render = True
    print(net.name, len(net.data.vertices), len(net.data.loop_triangles))
scene.world = bpy.data.worlds.new('Deep blue')
scene.world.color = (.011,.033,.065)
cam = bpy.data.objects.new('Preview',bpy.data.cameras.new('Ortho'))
scene.collection.objects.link(cam)
scene.camera = cam
cam.data.type = 'ORTHO'
light((-1.4,-1,2),120,1.6,(1,.84,.61))
light((1.4,1.6,.85),105,1,(.38,.73,1))
light((.1,-.35,-1),38,1,(.7,.87,1))
light((0,.8,2.2),52,2,(1,.97,.94))
scene.render.film_transparent = True
scene.render.resolution_x = scene.render.resolution_y = 256
for net in nets:
    net.hide_render = False
    look(cam,(.32,-.45,2.5),(0,.35,0),.72)
    # Fit to the projected silhouette, keeping a small transparent margin.
    rot = cam.rotation_euler.to_matrix()
    coords = [rot.transposed() @ v.co for v in net.data.vertices]
    low = V([min(c[i] for c in coords) for i in range(3)])
    high = V([max(c[i] for c in coords) for i in range(3)])
    cam.location = rot @ ((low+high)*.5+Z*3)
    cam.data.ortho_scale = max((high-low)[:2])*1.08
    scene.render.filepath = str(assets / ('UI/Inv/'+net.data.name+'.png'))
    bpy.ops.render.render(write_still=True)
    net.hide_render = True

# Keep the source scene editable in an evenly spaced lineup.
for net,x in zip(nets,(-.91,-.40,.20,.92)):
    net.location.x = x
    net.hide_render = False
look(cam,(.76,-2.2,4.6),(.075,.405,0))
cam.data.ortho_scale = 2.70
scene.render.film_transparent = False
scene.render.resolution_x,scene.render.resolution_y = 1900,1060
scene.cycles.samples = 16
scene.render.filepath = '//Lineup.png'
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(here/'LandingNets.blend'))
if '--' in sys.argv:
    scene.render.filepath = str(Path(sys.argv[sys.argv.index('--')+1])/'Lineup.png')
    bpy.ops.render.render(write_still=True)

