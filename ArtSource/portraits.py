"""Blender background job. Pass -- <scratch Unity project> [field|gear|stores].
Run Equipment/export_portraits.py <scratch Unity project> then Unity -executeMethod
PortraitCheck.Run there first to extract the live Forge meshes and finish maps.
"""
import bpy as b, sys, math
from mathutils import Vector as V, Matrix
from pathlib import Path
args=sys.argv[sys.argv.index('--')+1:]
scratch=Path(args[0])
art=Path(__file__).resolve().parent
base=art.parent/'Assets/BelowTheSurface'
dest=base/'Resources/Abyss'

def reset(source=None):
    if source:b.ops.wm.open_mainfile(filepath=str(art/(source+'.blend')),load_ui=False)
    else:b.ops.wm.read_factory_settings(use_empty=True)

def save(name):
    scene=b.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.samples=14
    scene.cycles.use_denoising=True
    scene.render.resolution_percentage=100
    scene.render.resolution_x=scene.render.resolution_y=256
    scene.render.film_transparent=True
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGBA'
    scene.render.filepath=str(dest/(name+'.png'))
    b.ops.render.render(write_still=True)

def studio(name,eye,roll=0,parts=None):
    s=b.context.scene
    for o in list(s.objects):
        if o.type=='LIGHT':o.hide_render=True
        if o.type=='MESH' and parts is not None:o.hide_render=o.name not in parts
    b.context.view_layer.update()
    rot=(-V(eye)).to_track_quat('-Z','Y').to_matrix() @ Matrix.Rotation(roll,3,'Z')
    points=[rot.transposed() @ o.matrix_world.to_3x3() @ v.co + rot.transposed() @ o.matrix_world.translation
            for o in s.objects if o.type=='MESH' and not o.hide_render for v in o.data.vertices]
    lo,hi=[V([fn(a) for a in zip(*points)]) for fn in (min,max)]
    c=rot@((lo+hi)/2)
    scale=max((hi-lo)[:2])*1.11
    b.ops.object.camera_add(location=c+V(eye).normalized()*scale*4)
    cam=s.camera=b.context.object
    cam.data.type='ORTHO'
    cam.data.ortho_scale=scale
    cam.data.clip_start=.001
    cam.rotation_euler=rot.to_euler()
    s.world=b.data.worlds.new('Soft ambient')
    s.world.color=(.48,.56,.68)
    for pos,power,size,col in [((-1,1.4,1.6),105,1.25,(1,.82,.62)),((1,0,1),48,1,(.56,.81,1)),((.2,1,-1),145,.7,(.55,.88,1)),((-.5,-1,.8),20,.65,(1,.65,.4))]:
        b.ops.object.light_add(type='AREA',location=c+rot@V(pos)*scale)
        obj=b.context.object
        obj.rotation_euler=(c-obj.location).to_track_quat('-Z','Y').to_euler()
        obj.data.energy=power*scale**2
        obj.data.size=size*scale
        obj.data.color=col
    save(name)

def material(hexcode,metal=.32,rough=.32,tex=None):
    m=b.data.materials.new(hexcode)
    m.use_nodes=True
    nodes=m.node_tree.nodes
    p=nodes.get('Principled BSDF')
    color=[(v/255)**2.2 for v in bytes.fromhex(hexcode)]+[1]
    p.inputs['Base Color'].default_value=color
    p.inputs['Metallic'].default_value=metal
    p.inputs['Roughness'].default_value=rough
    if tex:
        image=nodes.new('ShaderNodeTexImage')
        image.image=b.data.images.load(str(tex))
        mix=nodes.new('ShaderNodeMixRGB')
        mix.blend_type='MULTIPLY'
        mix.inputs[0].default_value=1
        mix.inputs[1].default_value=color
        m.node_tree.links.new(image.outputs[0],mix.inputs[2])
        m.node_tree.links.new(mix.outputs[0],p.inputs[0])
    return m

def field():
    reset('FirstAid/FirstAid')
    cam=b.context.scene.camera
    cam.location=(.18,-1,.28)
    cam.rotation_euler=((V((0,0,.097))-cam.location).to_track_quat('-Z','Y').to_matrix()@Matrix.Rotation(-.14,3,'Z')).to_euler()
    cam.data.ortho_scale=.345
    images=[(node,'Glow' if 'Glow' in node.image.name else 'Case') for node in b.data.materials['RescueCase'].node_tree.nodes if node.type=='TEX_IMAGE']
    for i in range(4):
        if i:
            for node,key in images:node.image=b.data.images.load(str(dest/f'Kit{i}{key}.png'))
        save(f'Kit{i}')
    reset()
    folder=base/'Models/FieldGear'
    b.ops.import_scene.fbx(filepath=str(folder/'AirReserve.fbx'))
    b.data.objects['AirReserve'].data.materials[0]=material('ffffff',tex=folder/'FieldGear.png')
    studio(str(base/'UI/Inv/OxygenTank'),(.46,-1,.22),.48)
    for i in range(2):
        reset()
        b.ops.wm.obj_import(filepath=str(scratch/f'weapon{i}.obj'),forward_axis='Y',up_axis='Z')
        obj=b.context.object
        for slot in obj.material_slots:
            j=int(slot.name[-1])
            slot.material=material(['21414e','dd8f34','b5dee9','25b5ac'][j],.32 if j==2 else .14,.29, scratch/f'tone{j}.png')
        studio('Kit'+str(4+i),(.12,-1,.24+i*.52),.77)
        if i:
            studio('Kit6',(.22,-1,2.8),.83)
            studio('Kit7',(-.18,-1,2.3),-1.03)

def gear():
    reset('Fleet/Propeller')
    for slot in b.data.objects['Rotor'].material_slots:
        slot.material=material(slot.name.split('_')[-1][:6],.63,.26)
    studio('GearPropeller',(.38,1,.27),.1,['Rotor'])
    reset()
    folder=base/'Models/Boats/Tidefin/Anchor'
    b.ops.import_scene.fbx(filepath=str(folder/'TidefinRig.fbx'))
    mat=material('ffffff',tex=folder/'RigColor.png')
    for o in b.context.scene.objects:
        if o.type=='MESH':o.data.materials[0]=mat
    studio('GearAnchor',(.12,-.24,1),.48,['Kedge'])
    studio('GearWindlass',(.48,-.55,1),.12,['Windlass'])
    reset('DiveBell/Nautilus')
    studio('GearBell',(-1,-.58,.34))
    reset('Equipment/Expedition')
    studio('GearLamp',(.45,-1,.46),.32,['GEO-Lamp3'])

if 'field' in args or len(args)==1:field()
if 'gear' in args or len(args)==1:gear()

# Shop supplies and upgrade assemblies without standalone inventory meshes.
def stores():
    reset()
    gold=material('ef9b3b',.61)
    navy=material('193349')
    jade=material('158b8f')
    ivory=material('ffefd2')
    steel=material('9bc8d3',.67)
    rubber=material('202433',.05,.54)
    glass=material('26c7ee',.53,.15)
    coral=material('e85022')
    def finish(mat,bevel=.025):
        o=b.context.object
        o.data.materials.append(mat)
        if bevel:
            mod=o.modifiers.new('Radiused trim','BEVEL')
            mod.width=bevel
            mod.segments=3
            o.modifiers.new('Face normals','WEIGHTED_NORMAL')
        return o
    def box(loc,size,mat,bevel=.03):
        b.ops.mesh.primitive_cube_add(size=1,location=loc)
        o=b.context.object
        o.dimensions=size
        b.ops.object.transform_apply(location=False,rotation=False,scale=True)
        return finish(mat,bevel)
    def cyl(z,r,h,m,x=0,y=0,n=48):
        b.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=h,location=(x,y,z))
        return finish(m,min(h*.18,.032))
    def ring(z,r,w,h,m,x=0,y=0):
        verts=[]
        faces=[]
        for i in range(64):
            a=i*math.tau/64
            for rad,offset in [(r,-h/2),(r,h/2),(r-w,h/2),(r-w,-h/2)]:
                verts.append((x+rad*math.cos(a),y+rad*math.sin(a),z+offset))
            for j in range(4):
                k=i*4+j
                l=i*4+(j+1)%4
                faces.append((k,(k+4)%256,(l+4)%256,l))
        mesh=b.data.meshes.new('Turned rim')
        mesh.from_pydata(verts,[],faces)
        obj=b.data.objects.new('Turned rim',mesh)
        b.context.collection.objects.link(obj)
        b.context.view_layer.objects.active=obj
        finish(m,min(.014,w*.3))
    def take(key,eye=(.62,-1,.61),roll=.16):
        studio('Gear'+key,eye,roll)
        for o in list(b.context.scene.objects):b.data.objects.remove(o,do_unlink=True)
    ring(0,.97,.44,.72,jade)
    ring(0,.54,.095,.74,ivory)
    for i in range(6):ring(.361,.95-i*.07,.01,.007,navy)
    for z in (-.26,.26):ring(z,.976,.02,.045,gold)
    box((.68,-.966,0),(1.36,.04,.72),jade)
    for z in (-.26,.26):box((.68,-.99,z),(1.36,.015,.045),gold)
    box((1.31,-.99,0),(.12,.03,.72),ivory)
    take('Tape',(-.72,-1,.99),-.26)
    cyl(0,.44,1.68,ivory)
    cyl(.04,.448,1.04,coral)
    for z in (-.8,.8):cyl(z,.48,.14,steel)
    for z in (-.44,.52):cyl(z,.46,.084,navy)
    cyl(.96,.26,.22,navy, n=12)
    b.ops.mesh.primitive_cone_add(radius1=.21,radius2=.046,depth=.78,location=(0,0,1.43))
    finish(ivory)
    cyl(1.8,.078,.19,coral)
    for z in (-.14,.03,.2):
        for side in (-1,1):box((side*.092,-.442,z),(.222,.04,.074),ivory,.012).rotation_euler.y=side*.55
    take('Sealant',(.18,-1,.32),.56)
    ring(0,1,.24,.32,navy)
    ring(.16,.98,.2,.07,gold)
    ring(.19,.79,.065,.08,steel)
    cyl(.08,.76,.14,glass)
    for i in range(10):
        a=i*math.tau/10
        cyl(.21,.058,.055,navy,.885*math.cos(a),.885*math.sin(a),6)
    take('Window',(.35,-.62,1),.38)
    for x,y,r,n,m in [(-.38,.15,.61,14,gold),(.58,-.37,.39,10,steel)]:
        ring(0,r,.13,.21,m,x,y)
        ring(0,r*.45,.098,.35,m,x,y)
        for i in range(n):
            a=i*math.tau/n
            box((x+r*math.cos(a),y+r*math.sin(a),0),(.19,.125,.20),m,.018).rotation_euler.z=a
            if i%2==0:box((x+r*.56*math.cos(a),y+r*.56*math.sin(a),0),(r*.66,.104,.12),m).rotation_euler.z=a
    take('Mechanism',(.14,-.6,1),-.14)
    box((0,0,0),(2.2,1.4,1.22),jade,.16)
    box((0,0,.54),(2.24,1.44,.14),navy)
    box((0,0,.71),(2.35,1.55,.26),ivory,.095)
    for x in (-.76,.76):
        box((x,-.763,.48),(.22,.135,.48),navy)
        box((x,-.849,.49),(.13,.06,.28),gold)
        box((x,0,-.57),(.39,1.47,.17),rubber)
    for j in range(3):box((0,-.73,0),(.09,.08,.81),ivory).rotation_euler.y=j*math.pi/3
    for i in range(6):box((1.1,0,i*.111-.34),(.06,.87,.067),navy)
    take('Cooler')
    for key,paint in [('Lower',jade),('Raise',coral)]:
        cyl(0,.59,1.41,paint)
        for z in [-.71,.71]:
            cyl(z,.68,.19,navy)
            cyl(z,.699,.056,gold)
        if key=='Lower':
            for i in range(14):
                a=i*math.tau/14
                box((.59*math.cos(a),.59*math.sin(a),0),(.095,.07,1.14),steel).rotation_euler.z=a
        else:
            for i in range(10):cyl(-.55+i*.12,.618,.065,gold)
        cyl(.87,.47,.16,steel)
        cyl(1,.37,.14,navy)
        cyl(1.21,.19,.37,gold,n=10)
        ring(1.39,.18,.06,.09,steel)
        for i in range(8):
            a=i*math.tau/8
            cyl(.82,.047,.09,ivory,.558*math.cos(a),.558*math.sin(a),6)
        box((0,.59,0),(1.3,.23,1.75),navy)
        take(key,(.37,-1,.69),.86 if key=='Lower' else -.86)

if 'stores' in args or len(args)==1:stores()
