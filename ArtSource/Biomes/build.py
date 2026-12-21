"""Blender 4.5 background build. Meter scale, Z up. Rebuild from authored profiles and retain sculpt sources."""
import bpy, bmesh, random, math
from pathlib import Path
from math import sin,cos,pi,tau
from mathutils import Vector, Matrix
from mathutils.noise import noise
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets/BelowTheSurface/Resources/Seafloor'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=3
scene.render.bake.margin=4
scene.render.bake.use_clear=True
scene.render.bake.margin_type='EXTEND'
random.seed(1792)
U=random.uniform
V=Vector
up=V((0,0,1))
def radial(a,d,z):return V((cos(a)*d,sin(a)*d,z))
def rgb(s):
    return V(tuple((int(s[k:k+2],16)/255)**2.2 for k in (0,2,4)))
stone=['62839b','365969','342956']
light=['e3cfa2','8ca875','7367ae']
grass=['078a53','16755d','53107c']
tip=['8ade56','d9cd50','ff298b']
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
def boulder(p,r,h,kind,tilt=0):
    shape=[[.74,1,.89,.69,.41],[.9,1,.69,.82,.49],[.62,.88,1,.77,.31]][kind]
    tube([V(p)+V((tilt*h*t,.09*r*sin(3*t),t*h)) for t in (-.21,.13,.51,.84,1)], [r*f for f in shape],stone[kind],light[kind],8-kind,.79,.032,rock=True,twist=.34)
def blade(p,a,h,w,b,hang=1):
    path=[V(p)+radial(a+.65*t,h*(t*.29+.12*sin(4*t)),h*t*hang) for t in (0,.2,.52,.78,1)]
    tube(path,[w*.29,w*.9,w,w*.63,w*.045],grass[b],tip[b],6,.16,glow=1 if b==2 else 0,sway=1,tilt=a,twist=1)
def bloom(p,r,b):
    tube([V(p)+up*r*t for t in (0,.25,.45,.61,.66,.5,.41)],[r*f for f in (.16,.38,.77,1,.91,.68,.15)],
      ['b62358','b64224','6b14ba'][b],['ff8757','fcd56e','ff398b'][b],15, .87,.13,1 if b==2 else 0)
def crystal(p,a,h,r,b):
    tube([V(p)+radial(a,h*.24*t,h*t) for t in (0,.16,.81,.92,1)], [r*f for f in (.7,1,.92,.64,.06)],
         ['163097','194641','3526bc'][b],['2feaff','f1cc4f','00ffff'][b],6,glow=1 if b==2 else 0)
def stem(p,a,h,b):
    # Hollow sponges and luminous pitchers with rolled edges.
    path=[V(p)+radial(a,h*t*.33,h*t) for t in (0,.33,.74,.94,1,.98,.86,.66)]
    tube(path,[h*f for f in (.12,.145,.11,.21,.195,.16,.119,.055)],['aa2455','733813','23104d'][b],['ffcb58','ffb239','ff238e'][b],10,.95,.075,1 if b==2 else 0)
def fan(p,h,b):
    for i in range(-2,3):
        d=V((i*.23,.12*sin(2*i),.86-abs(i)*.09))*h
        q=V(p)+d
        tube([p,V(p)+d*.31,V(p)+d*.68+up*.1*h,q,q+up*.13*h],[.088*h,.067*h,.057*h,.049*h,.018*h],['ad2655','994421','69139d'][b],['ff8551','ffe980','ff70ee'][b],6,glow=1 if b==2 else 0)
        for k in (-1,1):
            s=V(p)+d*.59
            v=q+V((.126*k,.05*k,.025))*h
            tube([s,v,v+up*.16*h],[.046*h,.036*h,.012*h],'c32b63',tip[b],5,glow=1 if b==2 else 0)
def arch(b,variant):
    # Irregular stone vault, broad enough for a diver. A second arch forms a tunnel.
    for layer in range(1+variant):
        for i in range(13):
            a=i*pi/12
            h=[3.6,4.8,4.4][b]
            p=V((2.6*cos(a),layer*1.24,h*sin(a)-.07))
            r=1.02+.13*sin(a*4)
            boulder(p-up*.72,r,1.68,b,.11*cos(a))
            if i in (1,3,9,11):
                for j in range(3):
                    q=p+V((.35*sin(j*2),-.55,.3*j))
                    if b==0:bloom(q,.58-.08*j,b)
                    if b==1:blade(q,j*2,U(.9,1.9),.1,b,-1)
                    if b==2:crystal(q,j*2,1.24,.22,b)
        if b==2:
            for j in range(9):
                p=V((U(-1.3,1.3),layer*1.24-.6,h-.18))
                tube([p,p-up*.33,p-up*U(.51,1.14)],[.057,.049,.012],'491349','ff5be3',6,glow=1)
        if b==1:
            for j in range(8):blade((U(-1.65,1.65),layer*1.6-.36,h-.3),j,U(.6,1.8),.09,b,-1)
def hull(k):
    for j in range(7):
        x=(j-3)*.55
        for sign in (-1,1):
            h=U(.7,1.85)*(1+.48*k)
            tube([(x,0,-.13),(x,sign*.77,.13),(x,sign*1.14,h*.7),(x+.07,sign*1.15,h)], [.105,.112,.095,.059],'442735','be8954',5,.72)
    for i in range(5):
        y=(i-2)*.32
        tube([(-2,y,0),(0,y,.09),(U(.8,2),y,.04)],[.184,.177,.163],'573729','a48152',4,.2,tilt=.75)
    tube([(-1,-1,.25),(0,-1.04,.45),(2,-1.08,.56)],[.23,.19,.16],'643125','c5965e',5,.42,tilt=1.6)
    for i in range(8):blade((U(-1.6,1.6),-1,.5),i,U(.65,1.45),.13,1,-1)
    if k:tube([(0,0,0),(1,.46,3),(1.25,.64,4.2)],[.16,.13,.08],'432326','b88750',8)
def model(b,f,k):
    if f==0:
        for i in range(3+2*k):
            a=i*2.4
            r=1.04/(1+.28*i)
            boulder(radial(a,.65*min(1,i),0),r,r*[.74,1.97,2.47][b],b,.23*sin(a))
    if f==1:
        if k:
            fan((0,0,0),1.15+.28*b,b)
            for j in range(5):
                p=radial(j*2.4,.33,-.05)
                if b==0:crystal(p,j*.53,U(.29,.73),.082,b)
                elif b==1:blade(p,j*.53,1.35,.064,b)
                else:stem(p,j*.53,U(.28,.62),b)
        else:
            for j in range(7):
                p=radial(j*2.4,.18*math.sqrt(j),0)
                if b==0:bloom(p+up*(.07*(6-j)),.27+.056*(6-j),b)
                else:stem(p,j*2.4,U(.6,1.6),b)
            if b==0:boulder((0,0,-.03),.39,.57,b)
    if f==2:
        for i in range(16 if b!=2 else 10):
            a=i*2.4
            h=U(.29,.86)*(1+k*.58)*[1,2.55,1.65][b]
            p=radial(a,U(0,.26),-.035)
            if b==2 and k:
                q=p+radial(a,.4,h)
                tube([p,p+up*h*.67,q],[.032,.021,.026],'2f1266','a26afa',5,sway=1)
                bloom(q,.21,b)
            else:blade(p,a,h,U(.017,.052)*(1+k*.6),b)
    if f==3:
        if b==0:
            for j in range(11):
                a=(j-5)*.195
                p=V((sin(a),cos(a),.38+.19*cos(a*3)+k*.43))*(.44+.13*k)
                tube([(0,0,0),p*.62,p],[.019,.036,.043],'be6a58','ffe0a2' if j%2 else 'ffb780',5,.64)
        elif b==1:
            for j in range(6):stem(radial(j*2.4,.18,-.04),j,U(.28,.58)*(1+k*.3),b)
        else:
            for j in range(28):
                p=radial(j*2.4,.2,U(.06,.22))*(1+k*.34)
                tube([(0,0,0),p,p*1.48],[.042,.021,.007],'391348','ff478e',4,glow=1)
    if f==4:arch(b,k)
    if f==5:
        if b==1:hull(k)
        else:
            for i in range(8):
                a=i*2.4
                crystal(radial(a,i*.105,-.12),a,(2.9-i*.29)*(1+k*.55),.36-i*.023,b)
            for j in range(6):bloom(radial(2*j,.68,U(.03,.29)),.46,b)

# Pack procedural unwraps into a common 4k atlas.
assets=[]
patches=[]
for b,band in enumerate(['Reef','Canopy','Dusk']):
    for f,form in enumerate(['Crag','Coral','Frond','Relic','Vault','Crown']):
        for k in range(2):
            vertices=[];faces=[];paint=[];coords=[]
            model(b,f,k)
            assets.append((band+form+str(k),vertices,faces,paint,coords))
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
    obj.location=((index%6)*10,(index//6)*9,0)
    high=obj.copy();high.data=mesh.copy();high.name='Sculpt_'+name
    bpy.context.collection.objects.link(high)
    bpy.context.view_layer.objects.active=high
    mod=high.modifiers.new('Carve','SUBSURF');mod.subdivision_type='SIMPLE';mod.levels=3
    bpy.ops.object.modifier_apply(modifier=mod.name)
    # Sculpt bedding planes, crumpled leaf veins, wind-carved grooves and pitting on dense geometry.
    rock='Crag' in name or 'Vault' in name
    amp=.034 if rock else .008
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
    mod.ratio=.39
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
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Pelagic.blend'),compress=True)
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
    image=bpy.data.images.new(label,4096,4096,alpha=False)
    if mode=='NORMAL':image.colorspace_settings.name='Non-Color'
    tex.image=image
    bpy.ops.object.bake(type=mode,use_selected_to_active=True,cage_extrusion=.039,max_ray_distance=.08,margin=4)
    image.filepath_raw=str(out/(label+'.png'));image.file_format='PNG';image.save()
    print('BAKED',label,flush=True)
