"""Crownfin • NAUTILUS 01. Run with Blender 4.3 --background --python build.py"""
import bpy as b, math
from math import sin,cos,pi,radians
from mathutils import Vector as V, Quaternion
from pathlib import Path
out=Path(__file__).resolve().parent
b.ops.wm.read_factory_settings(use_empty=True)
s=b.context.scene
s.unit_settings.system='METRIC'
Z=V((0,0,1)); X=V((1,0,0)); Y=V((0,1,0))
def group(name):
    global col
    col=b.data.collections.new(name)
    s.collection.children.link(col)
def material(name,h,metal=0,rough=.43):
    m=b.data.materials.new(name+'_'+h)
    c=tuple((k/255)**2.2 for k in bytes.fromhex(h))+(1,)
    m.diffuse_color=c;m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF')
    for key,v in [('Base Color',c),('Metallic',metal),('Roughness',rough)]: p.inputs[key].default_value=v
    if name=='Glow':
        p.inputs['Emission Color'].default_value=c;p.inputs['Emission Strength'].default_value=3
    return m
white=material('Pearl','F4F4E9'); seam=material('Seam','AEC4C7')
teal=material('Enamel','086475',.28); dark=material('Seal','122938')
gold=material('Brass','E59A39',.55); red=material('Rescue','ED5327')
glass=material('Glass','13566D',.56,.16); glow=material('Glow','FFE0A1')
floor=material('Grip','395365')
def finish(o,m,name,bevel=0):
    o.name=name
    if col not in list(o.users_collection):
        for c in list(o.users_collection): c.objects.unlink(o)
        col.objects.link(o)
    o.data.materials.append(m)
    if bevel:
        mod=o.modifiers.new('Soft edge','BEVEL');mod.width=bevel;mod.segments=2;mod.harden_normals=True
    return o
def box(p,size,m,r=0,angle=0,name='Panel'):
    b.ops.mesh.primitive_cube_add(size=1,location=p)
    o=b.context.object
    for v in o.data.vertices:
        for i in range(3):v.co[i]*=size[i]
    o.rotation_euler.z=angle
    return finish(o,m,name,r)
def cyl(a,c,r,m,n=20,name='Fitting',bev=0):
    a,c=V(a),V(c)
    b.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=(c-a).length,location=(a+c)/2)
    o=b.context.object;o.rotation_mode='QUATERNION';o.rotation_quaternion=(c-a).to_track_quat('Z','Y')
    for f in o.data.polygons:f.use_smooth=len(f.vertices)==4
    return finish(o,m,name,bev)
def ring(p,axis,r,w,m,n=32,name='Binding'):
    b.ops.mesh.primitive_torus_add(major_segments=n,minor_segments=6,major_radius=r,minor_radius=w,location=p)
    o=b.context.object;o.rotation_mode='QUATERNION';o.rotation_quaternion=axis.to_track_quat('Z','Y')
    for f in o.data.polygons:f.use_smooth=True
    return finish(o,m,name)
def lathe(profile,m,name,a=0,span=2*pi,n=64):
    full=span==2*pi
    verts=[(r*sin(a+i*span/n),-r*cos(a+i*span/n),z) for i in range(n+int(not full)) for r,z in profile]
    k=len(profile)
    faces=[]
    for i in range(n):
        for j in range(k):
            u=i*k;v=((i+1)%n)*k;h=(j+1)%k
            faces.append((u+j,v+j,v+h,u+h))
    if not full:faces.extend([tuple(range(k)),tuple(reversed(range(n*k,n*k+k)))])
    mesh=b.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    o=b.data.objects.new(name,mesh);col.objects.link(o)
    for f in mesh.polygons:f.use_smooth=True
    return finish(o,m,name)
def cut(o,tool):
    d=o.modifiers.new('Opening','BOOLEAN');d.operation='DIFFERENCE';d.object=tool
    b.context.view_layer.objects.active=o
    b.ops.object.modifier_apply(modifier=d.name)
    b.data.objects.remove(tool,do_unlink=True)
def polar(a):return V((sin(a),-cos(a),0))
group('01  |  Buoyant envelope')
shell=lathe([(2.22,-1.44),(2.47,-1.22),(2.54,-.99),(2.56,-.72),(2.56,.74),(2.51,.99),(2.4,1.15),(2.24,1.2),(2.29,.84),(2.29,-1.2)],white,'Shell')
cut(shell,box((0,-2.34,-.09),(1.94,1.6,1.98),dark,.12))
for i in range(1,6):
    a=i*pi/3;D=polar(a);T=Z.cross(D);p=2.48*D+.04*Z
    cut(shell,cyl(p-D*.65,p+D*.55,.71,dark,40))
    for dist,r,w,m in [(-.12,.725,.095,dark),(.01,.738,.116,teal),(.107,.68,.039,gold),(-.22,.694,.045,gold)]:
        ring(p+D*dist,D,r,w,m)
    cyl(p-D*.018,p+D*.018,.69,glass,40,'Porthole')
    for j in range(10):
        q=p+D*.1+.772*(T*sin(j*pi/5)+Z*cos(j*pi/5))
        cyl(q,q+D*.028,.027,seam,6)
# Soft radial crown panels with recessed fabric seams
lathe([(2.43,1.09),(2.23,1.35),(1.79,1.63),(1.17,1.85),(.42,1.95),(.39,1.78),(1.3,1.6),(2.29,1.02)],seam,'Liner')
for i in range(18):
    lathe([(2.39,1.075),(2.435,1.15),(2.28,1.35),(2.04,1.54),(1.69,1.72),(1.24,1.875),(.82,1.96),(.45,2),(.43,1.9),(1.65,1.6),(2.29,1.03)],white,'Padded gore',i*pi/9+.005,pi/9-.01,5)
for z,r,w,m in [(1.09,2.444,.085,teal),(1.18,2.407,.027,gold),(-1.19,2.46,.11,dark),(-1.32,2.37,.078,teal),(-1.4,2.28,.036,gold)]:
    ring(Z*z,Z,r,w,m,72)
for i in range(6):
    a=(i+.5)*pi/3;D=polar(a)
    box(D*2.542,(.165,.074,2.04),seam,.033,a)
    for k in [-1,1]:
        box(D*2.54+Z*k*.916,(.245,.135,.23),teal,.036,a)
        box(D*2.617+Z*k*.916,(.155,.025,.055),gold,.01,a)
    cyl(D*2.645-Z*.55,D*2.645+Z*.55,.038,gold,10)
    for h in [-.55,.55]:cyl(D*2.54+Z*h,D*2.645+Z*h,.05,dark)
group('02  |  Keel and lifting yoke')
for z,r,h,m in [(-1.51,2.25,.23,teal),(-1.64,1.98,.16,dark),(1.96,.59,.13,teal),(2.08,.41,.14,gold),(2.17,.25,.1,dark),(1.81,.87,.08,white)]:
    cyl(Z*(z-h/2),Z*(z+h/2),r,m,56,'Cap',.03)
ring(Z*2.35,Y,.19,.06,gold,24,'Lift eye')
for k in [-1,1]:
    for j in [-1,1]:
        p=V((k*1.23,j*1.06,-1.77))
        cyl(p+Z*.24,p-Z*.18,.103,gold,12)
    box((k*1.23,0,-1.96),(.32,2.85,.18),dark,.083)
    box((k*1.23,0,-1.894),(.29,2.48,.09),teal,.036)

group('03  |  Boarding collar')
# Rounded rectangular extrusion around a real opening
def frame(y,side,w,r,depth,m):
    v=[];f=[]
    for j in range(4):
        for k in range(6):
            a=(j+k/5)*pi/2
            for t,d in [(0,0),(0,depth),(w,depth),(w,0)]:
                v.append(((side-r)*(1 if j in [0,3] else -1)+(r-t)*cos(a),y+d,(side-r)*(1 if j<2 else -1)+(r-t)*sin(a)-.09))
    for i in range(24):
        for j in range(4):
            u=i*4;l=(i+1)%24*4;n=(j+1)%4
            f.append((u+j,u+n,l+n,l+j))
    mesh=b.data.meshes.new('Coaming');mesh.from_pydata(v,[],f);mesh.update()
    o=b.data.objects.new('Mount',mesh);col.objects.link(o);finish(o,m,'Coaming',.01)
frame(-2.62,1.082,.154,.25,.64,teal)
frame(-2.656,1.027,.048,.22,.055,gold)
frame(-2.65,.958,.04,.165,.64,dark)
box((0,-2.8,-1.18),(2.26,.92,.14),teal,.055)
for j in range(9):box((j*.222-.888,-2.889,-1.103),(.15,.595,.023),floor,.008)
box((0,-3.25,-1.154),(2.09,.03,.057),gold,.012)
for k in [-1,1]:
    box((k*1.04,-2.661,.0),(.058,.03,.46),glow,.012)
    p=V((k*1.25,-2.285,-.26))
    cyl(p+Y*.18,p-Y*.12,.117,teal)
    ring(p-Y*.18,X,.124,.033,gold,20,'Rescue clip')
    for z in [-.76,.58]:box((k*1.03,-2.657,z),(.09,.08,.23),red,.025)
box((0,-2.572,1.114),(1.09,.27,.155),dark,.048)
box((0,-2.713,1.1),(.88,.03,.07),glow,.014)
for z in [-.72,.54]:
    cyl((-.994,-2.735,z-.14),(-.994,-2.735,z+.14),.081,gold,16)
group('04  |  Hatch')
box((0,-2.634,-.09),(1.929,.18,1.929),seam,.085)
box((0,-2.711,-.09),(1.775,.153,1.775),white,.073)
box((0,-2.789,-.09),(1.35,.052,1.35),teal,.025)
for k in [-1,1]:
    box((k*.778,-2.79,-.09),(.064,.042,1.42),gold,.017)
    box((-.864,-2.781,-.09+.63*k),(.316,.086,.123),dark,.032)
    for i in range(3):box((i*.14-.14,-2.789,-.859),(.099,.031,.057),red,.007)
group('05  |  Wheel')
p=V((0,-2.967,-.09))
cyl(p+Y*.185,p,.23,dark)
ring(p,Y,.44,.046,red,36,'Handwheel')
for i in range(6):
    a=i*pi/3
    cyl(p,p+.435*(cos(a)*X+sin(a)*Z),.026,gold,10)
cyl(p+Y*.06,p-Y*.06,.134,gold,20,'Wheel hub',.012)
cyl(p-Y*.06,p-Y*.087,.087,dark,8)
group('06  |  Pressure room')
cyl(-1.44*Z,-1.075*Z,2.313,floor,64,'Deck')
ring(-1.07*Z,Z,1.902,.022,gold,64)
for i in range(6):
    a=i*pi/3;D=polar(a)
    box(1.81*D+1.257*Z,(.7,.205,.12),teal,.04,a)
    box(1.81*D+1.195*Z,(.556,.143,.04),glow,.017,a)
    if i:
        box(2.105*D-.898*Z,(1.17,.39,.35),teal,.06,a)
        box(2.098*D-.7*Z,(1.18,.427,.115),seam,.043,a)
ring(Z*1.753,Z,.7,.044,glow)
for i in range(12):
    a=i*pi/6
    box(polar(a)*1.78-Z*1.069,(.05,.15,.013),seam,.003,a)
# Save editable pieces first. Join by assembly for Unity; keep hinge pivots.
b.ops.object.select_all(action='DESELECT')
s.world=b.data.worlds.new('Studio');s.world.color=(.14,.19,.22)
for area in b.context.screen.areas:
    if area.type=='VIEW_3D':
        space=area.spaces.active;space.shading.color_type='MATERIAL';space.shading.show_cavity=True
        space.region_3d.view_distance=10;space.region_3d.view_rotation=V((-5,10,-3)).to_track_quat('-Z','Y')
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(out/'Nautilus.blend'))
for name,ids,pivot in [('Habitat',[0,1,2,5],(0,0,0)),('Hatch',[3],(-.994,-2.735,-.09)),('Wheel',[4],p)]:
    obs=[o for i in ids for o in s.collection.children[i].objects]
    for o in obs:o.select_set(True)
    b.context.view_layer.objects.active=obs[0]
    b.ops.object.convert(target='MESH')
    b.ops.object.join()
    o=b.context.object;o.name=name
    b.ops.object.transform_apply(location=True,rotation=True,scale=True)
    s.cursor.location=pivot;b.ops.object.origin_set(type='ORIGIN_CURSOR')
    b.ops.object.editmode_toggle();b.ops.mesh.select_all(action='SELECT');b.ops.mesh.normals_make_consistent(inside=False);b.ops.object.editmode_toggle()
    o.data.calc_loop_triangles();print(name,len(o.data.loop_triangles))
    b.ops.object.select_all(action='DESELECT')
b.ops.export_scene.fbx(filepath=str(out.parents[1]/'Assets/BelowTheSurface/Resources/DiveBell/Nautilus.fbx'),object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False)
s.render.engine='CYCLES';s.cycles.samples=5;s.cycles.use_denoising=True
s.render.resolution_x=780;s.render.resolution_y=660;s.render.resolution_percentage=100
b.ops.object.camera_add(location=(6,-12,4.15))
s.camera=b.context.object;s.camera.rotation_euler=(-s.camera.location).to_track_quat('-Z','Y').to_euler();s.camera.data.lens=62
for pos,power,size in [((-4,-5,7),1200,5),((6,-4,3),680,4),((1,5,6),1700,3)]:
    b.ops.object.light_add(type='AREA',location=pos)
    o=b.context.object;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(-o.location).to_track_quat('-Z','Y').to_euler()
s.render.filepath=str(out/'Preview.png');b.ops.render.render(write_still=True)

