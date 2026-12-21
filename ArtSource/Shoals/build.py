"""Blender 4.5 background build. Meter scale, Z up. Rebuild from authored profiles and retain sculpt sources."""
import bpy, bmesh, random, math
from pathlib import Path
from math import sin,cos,pi,tau
from mathutils import Vector, Matrix
from mathutils.noise import noise
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets/BelowTheSurface/Resources/Shoals'
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=3
scene.render.bake.margin=4
scene.render.bake.use_clear=True
scene.render.bake.margin_type='EXTEND'
random.seed(6493)
U=random.uniform
V=Vector
up=V((0,0,1))
def radial(a,d,z):return V((cos(a)*d,sin(a)*d,z))
def rgb(s):
    return V(tuple((int(s[k:k+2],16)/255)**2.2 for k in (0,2,4)))
def tube(path,rs,base,end,n=8,flat=1,flute=0,glow=0,sway=0,tilt=0,rock=False,twist=0):
    # Parallel transported rings, folded profiles, ridged or fluted lips.
    pts=list(map(V,path))
    axis=(pts[-1]-pts[0]).normalized()
    if not axis.length:axis=up
    x=axis.cross(V((0,1,0)) if abs(axis.y)<.9 else up).normalized()
    origin=len(vertices)
    part=len(patches)
    patches.append((max(rs),len(rs)))
    phase=U(0,tau)
    for j,(p,r) in enumerate(zip(pts,rs)):
        t=j/(len(rs)-1)
        z=axis if rock or flute else (pts[min(len(pts)-1,j+1)]-pts[max(j-1,0)]).normalized()
        x=(x-z*x.dot(z)).normalized()
        y=z.cross(x)
        for i in range(n):
            a=tau*i/n+tilt+t*twist
            w=sin(3*a+phase)+.48*sin(5*a-1.1)
            radius=r*(1+(.105 if rock else .035)*w+(.052*sin(i*13+j*8) if rock else 0))
            v=p+(x*cos(a)+y*sin(a)*flat)*radius+z*(flute*r*w+.04*r*sin(2*a+phase) if rock or flute else 0)
            vertices.append(v)
            tint=rgb(base).lerp(rgb(end),t**1.45)*(.83+.16*t+.09*sin(i*4+phase))
            paint.append((*tint,(.35+.65*t*t) if glow else .12))
            if not j:continue
            k=(i+1)%n
            h=origin+(j-1)*n
            def uv(l,m):return (.04+.92*l/n,.035+.69*m/(len(rs)-1))
            face((h+i,h+k,h+n+k,h+n+i),part,[uv(i,j-1),uv(i+1,j-1),uv(i+1,j),uv(i,j)])
    for last in (0,1):
        ring=origin+last*(len(rs)-1)*n
        ids=list(range(n))[::1 if last else -1]
        face([ring+i for i in ids],part,[(.25+last*.5+.2*cos(i*tau/n),.86+.099*sin(i*tau/n)) for i in ids])
def face(ids,part,uv):
    faces.append(ids);coords.append((part,uv))


# The silhouettes are sized for the gaps between colonies. Keep feet below Z=0.
assets=[]
patches=[]
def finish(name):
    assets.append((name,vertices[:],faces[:],paint[:],coords[:]))
    vertices.clear();faces.clear();paint.clear();coords.clear()
vertices=[];faces=[];paint=[];coords=[]
def stack(p,h,rs,c,d,n=7,**kw):
    tube([V(p)+up*(h*j/(len(rs)-1)) for j in range(len(rs))],rs,c,d,n,**kw)
def pebble(p,r,c,d):
    stack(p,r*.94,[r*.87,r,r*.94,r*.56],c,d,7,flat=.74,rock=True,twist=.27)
def shingle(c,d):
    for j in range(7):
        r=.24-j*.028
        pebble(radial(j*2.4,.066*j,-r*.29),r,c,d)
for label,c,d in [('Pearl','79503d','f2d8a0'),('Jade','143648','54b29a'),('Ink','190f2d','674265'),('Cinder','301828','9b4335')]:
    shingle(c,d)
    finish(label+'Shingle')
for label,c,d in [('Eelgrass','0e5f53','bada67'),('Ochre','874023','ffc86a'),('Ribbon','105769','49e4bf'),('Shade','261333','bc4886')]:
    for j in range(11):
        a=j*2.4
        h=U(.34,.83)*(1-j*.036)
        p=radial(a,.024*j,-.089)
        tube([p+radial(a+.33*t,h*(.04*t+.45*t*t),h*t) for t in (0,.26,.55,.87,1)],
             [.022,.056,.059,.045,.004],c,d,4,.34,tilt=a,twist=1.5)
    finish(label+'Tuft')
def plate(p,r,c,d,lit=False):
    # Undercut fluted folds and a narrow pale overhanging lip.
    tube([p+up*(r*t) for t in (0,.19,.36,.48,.53,.49,.37)],
         [r*f for f in (.14,.28,.74,.97,1,.85,.25)],c,d,13,.78,.087,lit)
for label,c,d,e in [('Rose','991d42','ff694c','ffbc76'),('Mint','125968','0dbdb4','a6ffbf'),
                    ('Moon','341759','6b45d4','fc7ced'),('Sulfur','42132c','e5430e','ffac25')]:
    pebble(V((0,0,-.15)),.52,'1b2938',c)
    for j in range(5):
        a=j*2.4
        p=radial(a,.28-.046*j,.01+j*.122)
        plate(p,.43-.028*j,c,d if j<3 else e,label in ['Moon','Sulfur'] and j%2)
    finish(label+'Lips')
# Grooved starfish and small salt-white scallop shells.
for j in range(5):
    a=j*tau/5
    tube([radial(a+t*.17,t*.44,.09+.079*(1-t)) for t in (0,.23,.52,.83,1)],
         [.115,.115,.073,.045,.008],'c33f24','ffb155',6,.61,tilt=pi*.5)
    for i in range(3):
        stack(radial(a+i*.041,.105+.073*i,.217-i*.028),.034,[.026,.029,.009],'f79f51','ffe9aa',5)
pebble(V((0,0,-.09)),.23,'87533a','eb6047')
finish('CushionStar')
for j in range(3):
    o=radial(j*2.4,.072,-.064)
    for i in range(-4,5):
        a=j*2.4+i*.232
        d=.39-.014*abs(i)
        tube([o,o+radial(a,d*.51,.154),o+radial(a,d,.119)],
             [.046,.087,.051],'af623c','ffdf9d' if i%2 else 'faac73',5,.46)
finish('Cockles')
# Sea fans have alternating tapering branchlets and bright polyp tips.
for label,c,d in [('Ember','a02c25','ffbb50'),('Orchid','591957','ee63c5'),('Spook','261436','eb2547')]:
    for j in range(-2,3):
        p=V((0,0,-.12))
        v=V((.32*j,.085*sin(j*4),1.28-.17*abs(j)))
        tube([p,p+v*.27,p+v*.72,p+v],[.082,.059,.042,.019],c,d,6)
        for i in range(1,6):
            q=p+v*(.22+i*.123)
            z=q+V((.148*(-1)**i,.053,.158))
            tube([q,z,z+v*.17],[.034,.021,.009],c,d,5,glow=label!='Ember')
    pebble(V((0,0,-.102)),.32,'26303c',c)
    finish(label+'Fan')
for label,c,d in [('Indigo','24164f','8676f5'),('Coal','1f0d25','fa433d')]:
    pebble(V((0,0,-.08)),.32,'260e27',c)
    for j in range(26):
        a=j*2.4
        z=j/26
        v=radial(a,math.sqrt(1-z*z),z)*U(.36,.52)
        p=up*.087
        tube([p,p+v*.61,p+v],[.061,.038,.005],c,d,5,glow=j%5==0)
    finish(label+'Urchin')
# Barrel staves follow the bulge, hoops have brass rims. Match the Crownfin trim.
for j in range(14):
    a=tau*j/14
    tube([radial(a,r,z) for r,z in [(.32,-.18),(.37,.09),(.39,.34),(.37,.57),(.32,.85)]],
         [.083,.094,.099,.094,.083],'713c2b','df9245' if j%2 else 'c77b3d',5,.53,tilt=a+pi*.5)
for z,r in [(.03,.415),(.65,.41)]:
    stack((0,0,z),.088,[r,r+.018,r+.018,r],'132638','284052',14)
    stack((0,0,z+.064),.026,[r+.02,r+.015],'ad6529','ffdc87',14)
stack((0,0,.762),.05,[.34,.319],'613224','b27043',14)
for i in range(3):
    path=[radial(j*tau/20,.42,.29+.057*i+.046*sin(j*tau/20)) for j in range(21)]
    tube(path,[.032]*21,'a65b2f','f7bf75',6)
finish('Salvage')
for j in range(3):
    p=radial(j*2.4,.31*j,-.18)
    h=1.17-j*.23
    stack(p,h,[.26,.31,.24,.22,.21],'07515b','58af95',6)
    for z in (.25,.76):
        stack(p+up*h*z,.086,[.29,.32,.29],'7e4827','ffcf65',6)
    stack(p+up*h*.96,.19,[.18,.19,.04],'157471','a9fff8',6,glow=1)
finish('SunSeals')
for j in range(8):
    p=radial(j*2.4,.072*j,-.137)
    v=radial(j*2.4,.34,U(.46,1.03))
    tube([p,p+v*.38,p+v*.76,p+v],[.113,.126,.12,.004],'311d75','50e5ff',5,glow=j%2==0)
finish('ShardBed')
N=math.ceil(math.sqrt(len(patches)))
print('PATCHES',len(patches),N,flush=True)
mat=bpy.data.materials.new('Enamel')
mat.use_nodes=True
nodes=mat.node_tree.nodes; link=mat.node_tree.links.new
tex=nodes.new('ShaderNodeTexImage')
nodes.active=tex
highs=[];lows=[]
for index,(name,vertices,faces,paint,coords) in enumerate(assets):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces)
    assert not mesh.validate(),name
    bm=bmesh.new();bm.from_mesh(mesh)
    assert all(e.is_manifold for e in bm.edges)
    bm.free()
    uv=mesh.uv_layers.new()
    for poly,(idx,values) in zip(mesh.polygons,coords):
        for l,(u,v) in zip(poly.loop_indices,values):
            uv.data[l].uv=((idx%N+u)/N,(idx//N+v)/N)
    col=mesh.color_attributes.new(name='Pigment',type='FLOAT_COLOR',domain='POINT')
    for v,c in zip(col.data,paint):v.color=c
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    mesh.materials.append(mat)
    obj.location=((index%6)*14,(index//6)*9,0)
    high=obj.copy();high.data=mesh.copy();high.name='Sculpt_'+name
    bpy.context.collection.objects.link(high)
    bpy.context.view_layer.objects.active=high
    mod=high.modifiers.new('Carve','SUBSURF');mod.subdivision_type='SIMPLE';mod.levels=3
    bpy.ops.object.modifier_apply(modifier=mod.name)
    # Sculpt bedding planes, crumpled leaf veins, wind-carved grooves and pitting on dense geometry.
    rock='Crag' in name or 'Spire' in name
    amp=.006 if 'Shingle' in name else .0034
    normals=[v.normal.copy() for v in high.data.vertices]
    for v,n in zip(high.data.vertices,normals):
        p=v.co; x,y,z=p
        grit=noise(p*44)
        fold=noise(p*3.2)
        line=abs(sin(z*19+3*fold+grit*.4))**14 if rock else sin(37*(x+y)+3*fold+z*9)
        v.co+=n*(amp*(.58*fold+.23*grit-.38*line))
    for poly in high.data.polygons:poly.use_smooth=True
    high.data.update()
    highs.append(high);lows.append(obj)
    print(name,len(mesh.polygons),len(high.data.polygons),flush=True)
def select(o):
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
def join(objs):
    copies=[]
    for o in objs:
        c=o.copy();c.data=o.data.copy();bpy.context.collection.objects.link(c);copies.append(c)
    select(copies[0])
    for c in copies:c.select_set(True)
    bpy.ops.object.join()
    return copies[0]
# Export a second shared mesh library for distant clusters.
lowset=[]
for obj in lows:
    far=obj.copy();far.data=obj.data.copy();far.name=obj.name+'_Far'
    bpy.context.collection.objects.link(far)
    far.location=(0,0,0)
    select(far)
    mod=far.modifiers.new('Distant silhouette','DECIMATE')
    mod.ratio=.42
    bpy.ops.object.modifier_apply(modifier=mod.name)
    lowset.append(far)
select(lowset[0])
for o in lowset:o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(out/'Outer.fbx'),use_selection=True,bake_anim=False,
    apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_triangles=True,colors_type='LINEAR')
for o in lowset:bpy.data.objects.remove(o,do_unlink=True)
for high in highs:high.hide_set(True);high.hide_render=True
for o in lows:
    pos=o.location.copy();o.location=(0,0,0)
    select(o)
    bpy.ops.export_scene.fbx(filepath=str(out/(o.name+'.fbx')),use_selection=True,bake_anim=False,
        apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_triangles=True,colors_type='LINEAR',mesh_smooth_type='OFF')
    o.location=pos
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Shoals.blend'),compress=True)
for o in highs:o.hide_set(False);o.hide_render=False
hi=join(highs);lo=join(lows)
for o in highs+lows:o.hide_render=True
select(lo);hi.select_set(True)
sculpt=bpy.data.materials.new('Eroded pigment');sculpt.use_nodes=True
hi.data.materials.clear();hi.data.materials.append(sculpt)
nodes=sculpt.node_tree.nodes;link=sculpt.node_tree.links.new
ao=nodes.new('ShaderNodeAmbientOcclusion');ao.samples=6;ao.inputs['Distance'].default_value=.32
attr=nodes.new('ShaderNodeVertexColor');attr.layer_name='Pigment'
mul=nodes.new('ShaderNodeMixRGB');mul.blend_type='MULTIPLY';mul.inputs[0].default_value=.82
link(attr.outputs[0],mul.inputs[1]);link(ao.outputs[0],mul.inputs[2])
geom=nodes.new('ShaderNodeNewGeometry')
ramp=nodes.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].position=.37;ramp.color_ramp.elements[0].color=(.36,.26,.21,1);ramp.color_ramp.elements[1].position=.52
link(geom.outputs['Pointiness'],ramp.inputs[0])
edge=nodes.new('ShaderNodeMixRGB');edge.blend_type='MULTIPLY';edge.inputs[0].default_value=.59
link(mul.outputs[0],edge.inputs[1]);link(ramp.outputs[0],edge.inputs[2])
emit=nodes.new('ShaderNodeEmission');link(edge.outputs[0],emit.inputs[0])
link(emit.outputs[0],nodes.get('Material Output').inputs[0])
for label,mode in [('Pigment','EMIT'),('Relief','NORMAL')]:
    image=bpy.data.images.new(label,2048,2048,alpha=False)
    if mode=='NORMAL':image.colorspace_settings.name='Non-Color'
    tex.image=image
    bpy.ops.object.bake(type=mode,use_selected_to_active=True,cage_extrusion=.009,max_ray_distance=.021,margin=4)
    image.filepath_raw=str(out/(label+'.png'));image.file_format='PNG';image.save()
    print('BAKED',label,flush=True)
