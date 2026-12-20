"""Build, sculpt, bake, render and export the Coastal Shelf kelp kit in Blender.
Run from the project root with Blender 5.3 in background mode.
"""
import bpy
import bmesh
import math
import random
import numpy as np
from pathlib import Path
from mathutils import Vector
from math import pi, sin, cos, sqrt, exp

ROOT = Path(__file__).resolve().parents[2]
WORK = ROOT / 'Library/KelpReview'
SOURCE = ROOT / 'ArtSource/Kelp'
WORK.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.render.engine = 'CYCLES'
scene.cycles.samples = 4
scene.cycles.use_denoising = False
S = 1024
rng = np.random.default_rng(605)
colors = np.zeros((S, S, 3), np.float32)
height = np.zeros((S, S), np.float32)

def rgb(hex_string):
    return np.array(list(bytes.fromhex(hex_string)), dtype=np.float32)

def noise(x, y, w, h):
    ax, ay = x / w, y / h
    i, j = ax.astype(int), ay.astype(int)
    fx, fy = ax - i, ay - j
    fx = fx * fx * (3 - 2 * fx)
    fy = fy * fy * (3 - 2 * fy)
    v = rng.uniform(-1, 1, (j.max() + 2, i.max() + 2))
    return ((1-fx)*v[j,i]+fx*v[j,i+1])*(1-fy)+((1-fx)*v[j+1,i]+fx*v[j+1,i+1])*fy

# Three pigments receive their own carved midrib, parallel fine veins, scars
# and weathered margins. Atlas tiles deliberately share the same UV convention.
for tile, palette in enumerate([
    ('57401D','938334','C4A34D'),
    ('284F2C','50843E','A4BA5E'),
    ('26503B','367E60','8AC77B')
]):
    Y, X = np.mgrid[0:512, 0:512].astype('f')
    u = X / 511
    v = Y / 511
    mid = .5 + .017*np.sin(v*8+tile)
    q = np.abs(u-mid)
    broad = noise(X,Y,58,125)*.62 + noise(X,Y,23,41)*.28
    grain = noise(X,Y,4,36)*.42 + np.sin(X*.23 + np.sin(Y*.023)*1.1)*.18
    fade = np.clip(v*.88+.12*np.sin(v*5.2+tile)+.10*broad,0,1)
    base = rgb(palette[0])+(rgb(palette[1])-rgb(palette[0]))*fade[...,None]
    edge = np.clip((q-.21)*2.5,0,.75)
    base = base*(1-edge[...,None])+rgb(palette[2])*edge[...,None]
    t = v - .36*q - .016*np.sin(q*32+v*11)
    vein = np.exp(-((np.sin(t*77.7+tile)*.67)/.12)**2)
    vein *= (.53+.47*np.exp(-((q-.19)*5)**2)) * np.maximum(0,np.sin(pi*np.clip(v,0,1)))**.45
    rib = np.exp(-((u-mid)/(.018+.011*(1-v)))**2)
    ridge = np.exp(-((q-.36-.012*np.sin(v*16))/.022)**2)
    specks = np.clip((noise(X,Y,12,19)+noise(X,Y,5,8)*.32-.83)*2.5,0,1)
    scratches = np.exp(-(np.sin((u+v*.19+noise(X,Y,120,50)*.007)*155)/.14)**2)*np.maximum(0,noise(X,Y,17,27)-.44)
    brush = broad*23 + grain*6 + vein*12 + rib*32 + ridge*10 + specks*21 - scratches*17
    base += brush[...,None]*[.90,1,.61]
    sl=(slice((tile//2)*512,(tile//2+1)*512),slice((tile%2)*512,(tile%2+1)*512))
    colors[sl]=base
    height[sl]=1.0*rib+0.25*vein+.65*ridge+(broad*.32+grain*.1)-scratches*.31
# Stipes and pneumatocysts. Subtle longitudinal channels and mottled highlights.
Y,X=np.mgrid[0:512,0:512].astype('f')
u=X/511; v=Y/511
stem=rgb('6B673B')+((noise(X,Y,19,87)*9+7*np.sin(u*2*pi*13)))[...,None]*[1,.94,.63]
floaty=rgb('B79A4D')+((noise(X,Y,42,66)*13 + 17*np.sin(v*pi)-13*np.cos(u*2*pi)))[...,None]*[1,.87,.49]
colors[512:,512:]=np.where((u<.49)[...,None],stem,floaty)
height[512:,512:]=.12*np.sin(u*2*pi*13)+noise(X,Y,15,54)*.17

def image(name, data, noncolor=False):
    im = bpy.data.images.new(name, S, S, alpha=False, float_buffer=False)
    if noncolor: im.colorspace_settings.name = 'Non-Color'
    values=np.ones((S,S,4),np.float32)
    values[:,:,:3]=np.clip(data,0,1)
    im.pixels.foreach_set(values.ravel())
    im.update()
    im.pack()
    return im

pigment=image('Painted kelp pigment',colors/255)
relief=bpy.data.collections.new('02 Ã¢â‚¬Â¢ Sculpted relief')
scene.collection.children.link(relief)

def grid(name, subdivisions):
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=subdivisions,y_subdivisions=subdivisions,size=2)
    ob=bpy.context.object
    ob.name=name
    for old in list(ob.users_collection): old.objects.unlink(ob)
    relief.objects.link(ob)
    m=bpy.data.materials.new(name+' material')
    m.use_nodes=True
    ob.data.materials.append(m)
    return ob,m.node_tree

high, high_nodes=grid('Sculpt Ã¢â‚¬Â¢ midribs, veins and scars',768)
coords=np.empty(len(high.data.vertices)*3,dtype=np.float32)
high.data.vertices.foreach_get('co',coords)
coords=coords.reshape(-1,3)
i,j=np.rint((coords[:,:2]+1)*(S-1)*.5).astype(int).T
coords[:,2]=height[j,i]*(2/S)*2.6
high.data.vertices.foreach_set('co',coords.ravel())
high.data.polygons.foreach_set('use_smooth',np.ones(len(high.data.polygons),np.bool_))
high.data.update()
nodes=high_nodes.nodes
pic=nodes.new('ShaderNodeTexImage'); pic.image=pigment
ao=nodes.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value=.008
high_nodes.links.new(pic.outputs['Color'],ao.inputs['Color'])
em=nodes.new('ShaderNodeEmission')
high_nodes.links.new(ao.outputs[0],em.inputs[0])
high_nodes.links.new(em.outputs[0],nodes.get('Material Output').inputs[0])
low, low_nodes=grid('Bake target Ã¢â‚¬Â¢ UV sheet',1)
if not low.data.uv_layers: raise RuntimeError('No bake UVs')
target=low_nodes.nodes.new('ShaderNodeTexImage')
low_nodes.nodes.active=target
high.select_set(True)
bpy.context.view_layer.objects.active=low
baked={}
for kind, label in [('NORMAL','Normal'),('EMIT','Color')]:
    im=bpy.data.images.new('Kelp_'+label,S,S,alpha=False)
    if kind=='NORMAL':im.colorspace_settings.name='Non-Color'
    target.image=im
    print('Projecting',label,flush=True)
    assert bpy.ops.object.bake(type=kind,use_selected_to_active=True,cage_extrusion=.008,max_ray_distance=.018,
                              margin=0,normal_space='TANGENT') == {'FINISHED'}
    im.filepath_raw=str(WORK/(im.name+'.png'))
    im.file_format='PNG'
    im.save()
    values=np.empty(S*S*4,np.float32)
    im.pixels.foreach_get(values)
    data=values.reshape(S,S,4)[6:-6,6:-6,:3]
    print(label,data.mean(axis=(0,1)),data.std(axis=(0,1)),flush=True)
    assert data.std(axis=(0,1))[0]>.009
    im.pack()
    baked[label]=im
relief.hide_render=True
relief.hide_viewport=True

kit=bpy.data.collections.new('01 Ã¢â‚¬Â¢ Game meshes')
scene.collection.children.link(kit)
mat=bpy.data.materials.new('KelpAtlas')
mat.use_nodes=True
nt=mat.node_tree
bs=nt.nodes.get('Principled BSDF')
bs.inputs['Roughness'].default_value=.74
bs.inputs['Subsurface Weight'].default_value=.065
for label in ['Color','Normal']:
    node=nt.nodes.new('ShaderNodeTexImage')
    node.image=baked[label]
    node.location=(-650,200 if label=='Color' else -100)
    if label=='Color':nt.links.new(node.outputs[0],bs.inputs['Base Color'])
    else:
        n=nt.nodes.new('ShaderNodeNormalMap')
        n.inputs['Strength'].default_value=.88
        nt.links.new(node.outputs[0],n.inputs['Color'])
        nt.links.new(n.outputs[0],bs.inputs['Normal'])

def atlas(tile,u,v):
    if tile<3:
        return ((tile%2*512+14+484*u)/S,(tile//2*512+14+484*v)/S)
    if tile==3:return ((529+218*u)/S,(526+484*v)/S)
    return ((785+222*u)/S,(526+484*v)/S)

class Mesh:
    def __init__(self):
        self.verts=[];self.faces=[];self.uv=[];self.smooth=[]
    def vert(self,v):
        self.verts.append(tuple(v))
        return len(self.verts)-1
    def face(self,ids,tile,uv,smooth=False):
        self.faces.append(ids)
        self.uv.extend(atlas(tile,*p) for p in uv)
        self.smooth.append(smooth)
    def mesh(self,name):
        m=bpy.data.meshes.new(name)
        m.from_pydata(self.verts,[],self.faces)
        assert not m.validate(verbose=True)
        uv=m.uv_layers.new(name='Kelp Atlas')
        uv.data.foreach_set('uv',[x for p in self.uv for x in p])
        for face,smooth in zip(m.polygons,self.smooth): face.use_smooth=smooth
        bm=bmesh.new()
        bm.from_mesh(m)
        bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY')
        bm.to_mesh(m);bm.free();m.update()
        ob=bpy.data.objects.new(name,m);kit.objects.link(ob);m.materials.append(mat)
        assert min(f.area for f in m.polygons)>1e-8
        print(name,len(m.vertices),len(m.polygons),flush=True)
        return ob

def tube(batch, points, widths, tile, sides, caps=True):
    rings=[]
    for k,p in enumerate(points):
        d=(points[min(k+1,len(points)-1)]-points[max(k-1,0)]).normalized()
        axis=Vector((1,0,0)) if abs(d.x)<.85 else Vector((0,1,0))
        x=axis.cross(d).normalized(); y=d.cross(x)
        rings.append([batch.vert(p+widths[k]*(x*cos(j*2*pi/sides)+y*sin(j*2*pi/sides))) for j in range(sides)])
    if caps:
        for ring in (list(reversed(rings[0])), rings[-1]):
            batch.face(ring, tile, [(.5+.4*cos(j*2*pi/sides), .5+.4*sin(j*2*pi/sides)) for j in range(sides)])
    for k in range(len(points)-1):
        for j in range(sides):
            nxt=(j+1)%sides
            batch.face([rings[k][j],rings[k][nxt],rings[k+1][nxt],rings[k+1][j]],tile,[(j/sides,k/(len(points)-1)),((j+1)/sides,k/(len(points)-1)),((j+1)/sides,(k+1)/(len(points)-1)),(j/sides,(k+1)/(len(points)-1))],True)

def plant(variant, lod):
    rnd=random.Random(8142+variant*193)
    m=Mesh()
    cap=variant==2
    def stem(z):
        t=z/8
        return Vector((.32*sin(t*pi)*sin(t*5.6+variant),.24*sin(t*pi)*cos(t*4.2+variant*1.9),z))
    steps=14 if lod==0 else 7
    heights=[8*k/steps for k in range(steps+1)]
    tube(m,[stem(z) for z in heights],[.057 if not cap else .057*(1-.80*(z/8)**5) for z in heights],3,6 if lod==0 else 4,caps=cap)
    leaves=17 if cap else 14
    for k in range(leaves):
        # Keep the same layout in both LODs. The small stem branches, floats
        # and ruffles give the stalk a readable sculpted outline.
        z=.25+k*(7.53/(leaves-1))+rnd.uniform(-.06,.06)
        azimuth=variant*.49+k*2.39996+rnd.uniform(-.25,.25)
        direction=Vector((cos(azimuth),sin(azimuth),0))
        across=Vector((-direction.y,direction.x,0))
        root=stem(z)
        length=rnd.uniform(1.2,2.08)*(1.13 if cap and k>6 else 1)
        span=rnd.uniform(.37,.64)*(1.24 if variant==1 else 1.0)
        if cap and k == leaves-1:
            length *= .58
            span *= .68
        bend=rnd.uniform(.28,.92)
        twist=rnd.uniform(-1.30,1.13)
        tilt=rnd.uniform(.15,.98)
        tile=rnd.choices([0,1,2],[.29,.52,.19])[0]
        if cap and k>7:tile=0 if k%3==0 else 1
        tip_height=min(rnd.uniform(.72,1.48),7.87-z) if cap else rnd.uniform(.76,1.5)
        if lod==1 and (k%4==1 and k!=leaves-1):continue
        neck=root+direction*.14+Vector((0,0,.07))
        bulb=neck+direction*.10+Vector((0,0,.035))
        if lod==0:
            tube(m,[root,neck,bulb+direction*.12],[.034,.031,.02],3,5)
            tube(m,[neck,bulb-direction*.06,bulb+direction*.04,bulb+direction*.12],
                 [.027,.07,.072,.028],4,6)
        else:
            tube(m,[root,bulb+direction*.12],[.035,.056],3,4)
        start=bulb+direction*.08
        nu,nv=(5,10) if lod==0 else (3,5)
        rows=[]
        for i in range(nv+1):
            t=i/nv
            center=start+direction*(length*(.86*t+.14*sin(t*pi/2)))+Vector((0,0,tip_height*(.28*t+.72*t*t)-.20*sin(pi*t)))
            center+=across*(bend*sin(t*pi)*.66+twist*.37*t*t)
            shaped=max(.029,(sin(pi*t)**.68)*(.88+.12*sin(t*6+k)))
            width=span*shaped
            side=across*cos(tilt+twist*t)+Vector((0,0,1))*sin(tilt+twist*t)
            top=direction.cross(side).normalized()
            row=[]
            for j in range(nu):
                u=j/(nu-1)
                edge=(2*u-1)
                ripples=(.16*sin(t*28+edge*2.2+k*.5)+.085*sin(t*51-k))*(abs(edge)**1.7)*sin(pi*t)
                p=center+side*(edge*width*(.5+.12*sin(t*21+k+edge)*abs(edge)))
                p+=top*(.075*(1-edge*edge)*sin(pi*t)+ripples*width)
                row.append(m.vert(p))
            rows.append(row)
        for i in range(nv):
            for j in range(nu-1):
                m.face([rows[i][j],rows[i+1][j],rows[i+1][j+1],rows[i][j+1]],tile,
                       [(j/(nu-1),i/nv),(j/(nu-1),(i+1)/nv),((j+1)/(nu-1),(i+1)/nv),((j+1)/(nu-1),i/nv)])
    return m.mesh(f'Kelp_{"Crown" if cap else ["Ribbon","Broad"][variant]}_LOD{lod}')

models=[plant(v,lod) for v in range(3) for lod in range(2)]
bpy.ops.object.select_all(action='DESELECT')
for ob in models:ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(WORK/'Kelp.fbx'),use_selection=True,global_scale=1,apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL',use_space_transform=True,bake_space_transform=True,
                         axis_forward='-Z',axis_up='Y',object_types={'MESH'},mesh_smooth_type='OFF',
                         use_triangles=True,bake_anim=False,embed_textures=False,path_mode='STRIP')
# Source scene doubles as a studio review: all models share a tile sheet.
for i,ob in enumerate(models):
    ob.location=(i//2*4.2-4.2,0,0)
    ob.hide_render=i%2==1
    ob.hide_set(i%2==1)
studio=bpy.data.collections.new('03 Ã¢â‚¬Â¢ Review lighting')
scene.collection.children.link(studio)
def obj(data,name,loc,aim=None):
    o=bpy.data.objects.new(name,data)
    studio.objects.link(o);o.location=loc
    if aim is not None:o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler()
    return o
world=scene.world=bpy.data.worlds.new('Ocean teal')
world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.025,.16,.19,1)
world.node_tree.nodes.get('Background').inputs[1].default_value=.75
for name,location,col,power,size in [('Key',(2,-5,13),(.8,1,.91),2500,7),('Rim',(-6,3,6),(.55,.88,1),1900,5),('Warm',(6,5,9),(1,.81,.45),1300,5)]:
    a=bpy.data.lights.new(name,'AREA')
    a.energy=power;a.color=col;a.shape='DISK';a.size=size
    obj(a,name,location,(0,0,4))
camera=bpy.data.cameras.new('Kelp studio')
camera.type='ORTHO';camera.ortho_scale=16
scene.camera=obj(camera,'Kelp studio',(10,-18,10),(0,0,4))
scene.render.resolution_x=1500;scene.render.resolution_y=1040;scene.render.resolution_percentage=100
scene.cycles.samples=32;scene.cycles.use_denoising=True
try:
    preferences=bpy.context.preferences.addons['cycles'].preferences
    if any(d.type=='OPTIX' for d in preferences.get_devices_for_type('OPTIX')):
        preferences.compute_device_type='OPTIX'
        for d in preferences.devices:d.use=d.type=='OPTIX'
        scene.cycles.device='GPU'
except RuntimeError:pass
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_location=(0,0,4)
            area.spaces.active.region_3d.view_distance=16
            area.spaces.active.region_3d.view_rotation=scene.camera.rotation_euler.to_quaternion()
            area.spaces.active.shading.color_type='TEXTURE'
            area.spaces.active.overlay.show_overlays=False
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'CoastalKelp.blend'),compress=True)
scene.render.filepath=str(WORK/'KelpStudio.png')
bpy.ops.render.render(write_still=True)
camera.ortho_scale=4.8
scene.camera.location=(4.2,-9,6.8)
scene.camera.rotation_euler=(Vector((4.2,0,5.9))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
scene.render.resolution_x=1200;scene.render.resolution_y=900
scene.render.filepath=str(WORK/'KelpDetail.png')
bpy.ops.render.render(write_still=True)

