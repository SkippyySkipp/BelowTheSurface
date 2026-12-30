"""Blender 5.2 background. Sculpt repeating stone and sand relief in metres.
Bake high-to-low in Cycles. The two flat receivers define the tangent frame
for the tiled projections used by both Unity coast and dive materials.
"""
import sys, math, uuid
from pathlib import Path
import bpy
import numpy as np

here=Path(__file__).resolve().parent
out=here.parents[1]/'Assets/BelowTheSurface/Resources/Haven/Soundings'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.render.engine='CYCLES'
scene.cycles.samples=4
scene.cycles.device='CPU'
scene.cycles.use_denoising=False
scene.render.threads_mode='FIXED'
scene.render.threads=5
scene.render.bake.use_selected_to_active=True
scene.render.bake.margin=0
scene.render.bake.cage_extrusion=.23
scene.render.bake.max_ray_distance=.5
scene.cycles.bake_type='NORMAL'

def sculpt(stone,u,v):
    # Integer frequencies, including in the warp, keep both axes periodic.
    rng=np.random.default_rng(7102 if stone else 7103)
    def ridges(x,y,major,minor,count=7):
        total=0
        for j in range(count):
            a=rng.integers(major//3,major+1)*rng.choice((-1,1))
            b=rng.integers(minor//3,minor+1)*rng.choice((-1,1))
            total+=np.cos(a*x+b*y+rng.uniform(-math.pi,math.pi))
        return total/count
    broad=ridges(u,v,4,3)
    fold=ridges(u,v,7,5)
    chip=ridges(u,v,27,32)
    grit=ridges(u,v,121,107,15)
    if stone:
        # A family of cleaved bedding planes crossed by finer faults.
        bedding=3*u+8*v+3.6*broad+1.5*fold+.51*chip
        slip=5*u-2*v+3*fold+2*chip+.27*grit
        vein=np.exp(-32*np.sin(bedding*.5)**2)
        joint=np.exp(-51*np.sin(slip*.5)**2)
        plate=np.tanh(2.1*np.sin(bedding))
        layer=.019*plate-.023*vein-.012*joint
        return .067*broad+.034*fold+layer+.011*chip+.0032*grit+.005*ridges(u,v,53,76)
    wave=5*u+11*v+1.86*broad+2.1*fold
    ripple=np.sin(wave)+.24*np.sin(2*wave-.65)+.14*np.cos(3*wave+.42)
    fragments=np.maximum(ridges(u,v,102,144,11)-.37,0)
    return .006*ripple*(1+fold)+.004*broad+.002*chip+.0018*grit+.008*fragments

def surface(label,p,tri):
    geo=bpy.data.meshes.new(label)
    geo.from_pydata(p,[],tri)
    geo.update()
    ob=bpy.data.objects.new(label,geo)
    scene.collection.objects.link(ob)
    return ob

def bake(name,stone,width):
    n=720
    # One extra row on all four sides for matching smooth edge normals.
    r=np.arange(-1,n+2)/n
    x,y=np.meshgrid(r,r)
    z=sculpt(stone,math.tau*x,math.tau*y)
    assert np.max(np.abs(z))<.19
    points=np.dstack(((x-.5)*width,(y-.5)*width,z)).reshape(-1,3)
    w=len(r)
    idx=np.arange(w*w).reshape(w,w)[:-1,:-1].reshape(-1)
    faces=np.column_stack((idx,idx+1,idx+w+1,idx+w))
    high=surface(name+' | carved source',points.tolist(),faces.tolist())
    high.data.polygons.foreach_set('use_smooth',np.ones(len(faces),dtype=bool))
    uv=[(0,0),(1,0),(1,1),(0,1)]
    low=surface(name+' | tangent receiver',[(width*(a-.5),width*(b-.5),0) for a,b in uv],[(0,1,2),(0,2,3)])
    layer=low.data.uv_layers.new(name='Surface')
    for loop in low.data.loops:layer.data[loop.index].uv=uv[loop.vertex_index]
    image=bpy.data.images.new(name,2048,2048,alpha=False)
    image.colorspace_settings.name='Non-Color'
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    nt=mat.node_tree
    tex=nt.nodes.new('ShaderNodeTexImage')
    tex.image=image
    tex.location=(-600,140)
    nt.nodes.active=tex
    low.data.materials.append(mat)
    for ob in scene.objects:ob.select_set(False)
    high.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active=low
    bpy.ops.object.bake(type='NORMAL',normal_space='TANGENT',use_selected_to_active=True,
                        use_clear=True,cage_extrusion=.23,max_ray_distance=.5,margin=0)
    px=np.empty(2048*2048*4,dtype=np.float32)
    image.pixels.foreach_get(px)
    arr=px.reshape(2048,2048,4)
    assert np.min(arr[:,:,2])>.48 and np.std(arr[:,:,0])>.006
    print(name,'pixels',len(px)//4,'min blue',np.min(arr[:,:,2]),'axis spread',np.std(arr[:,:,0]),flush=True)
    image.file_format='PNG'
    image.filepath_raw=str(out/(name+'.png'))
    image.save()
    image.pack()
    path=out/(name+'.png.meta')
    if not path.exists():
        meta=(out/'Estuary.png.meta').read_text().splitlines()
        meta[1]='guid: '+uuid.uuid5(uuid.NAMESPACE_URL,'BelowTheSurface/Relief/'+name).hex
        path.write_text(chr(10).join(meta)+chr(10))
    bump=nt.nodes.new('ShaderNodeNormalMap')
    bump.location=(-280,100)
    nt.links.new(tex.outputs[0],bump.inputs['Color'])
    nt.links.new(bump.outputs[0],nt.nodes.get('Principled BSDF').inputs['Normal'])
    for ob in [high,low]:ob.location.x=-3.0 if stone else 3.0
    high.hide_set(True)
    high.hide_render=True

bake('FoldedSlate',True,5.2)
bake('LittoralSand',False,2.4)
bpy.ops.wm.save_as_mainfile(filepath=str(here/'Soundings'/'PassageRelief.blend'),compress=True)
