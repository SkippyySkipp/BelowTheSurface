"""Cyclic relief coupons. Cast brass by default, upholstery with --twill."""
from pathlib import Path
import sys, math
import bpy
import numpy as np

base=Path(__file__).resolve().parent
out=base.parents[1]/"Assets/BelowTheSurface/Resources/Haven"
if '--' in sys.argv:
    out=Path(sys.argv[sys.argv.index('--')+1])
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=8
scene.cycles.device='CPU'
scene.render.bake.margin=12
scene.render.bake.use_selected_to_active=True
scene.render.bake.cage_extrusion=.0016
scene.render.bake.max_ray_distance=.0032
scene.render.bake.normal_space='TANGENT'
scene.render.bake.normal_g='POS_Y'
scene.render.bake.use_clear=True
rng=np.random.default_rng(7147)
cloth="--twill" in sys.argv
size=.127 if cloth else .22
N=512
pad=18
u,v=np.meshgrid(np.arange(-pad,N+pad+1)/N,np.arange(-pad,N+pad+1)/N)
def rough(seed):
    # Band-limited toroidal value field. Each frequency divides the tile.
    a=rng.random((seed,seed))-.5
    x=u*seed
    y=v*seed
    i,j=np.floor(x).astype(int),np.floor(y).astype(int)
    dx,dy=x-i,y-j
    dx*=dx*(3-2*dx)
    dy*=dy*(3-2*dy)
    def get(k,l):return a[(j+l)%seed,(i+k)%seed]
    return (1-dy)*((1-dx)*get(0,0)+dx*get(1,0))+dy*((1-dx)*get(0,1)+dx*get(1,1))
if cloth:
    # A two-over-two twill. Reverse the diagonal at each herringbone
    # stripe. Taper intersecting yarns into the crossing, preserving the
    # periodic boundary and a gradual change of tangent at the selvage.
    x=32*u+.049*np.sin(6*math.pi*v)+.077*rough(6)
    y=32*v+.074*np.sin(4*math.pi*u)+.059*rough(9)
    cross=(x+4)%8-4
    fold=np.arccos(np.clip(.973*np.cos(.25*math.pi*cross),-1,1))*4/math.pi
    warp=.5+.5*np.tanh(2.6*np.cos(.5*math.pi*(fold-y)+.23))
    a=.5+.5*np.cos(2*math.pi*x)
    b=.5+.5*np.cos(2*math.pi*y)
    # Broad crests, fine spun ridges. A second scale breaks up the dye.
    twist=np.sin(2*math.pi*(x*2+y))*warp+np.sin(2*math.pi*(y*2-x))*(1-warp)
    z=.00047*(warp*a+(1-warp)*b-.5)+.000063*twist+.000081*rough(117)+.00014*rough(8)
else:
    z=rough(9)*.00076+rough(27)*.00031+rough(68)*.000143+rough(162)*.000044
    # Broken engraving strokes and crescent dents with rolled compression rims.
    for k in range(175):
        x,y=rng.random(2)
        a=rng.uniform(-math.pi,math.pi)
        width=rng.uniform(.0016,.0054)
        length=rng.uniform(.009,.132) if k<55 else width*rng.uniform(1,2.1)
        dx=(u-x+.5)%1-.5
        dy=(v-y+.5)%1-.5
        along=(dx*math.cos(a)+dy*math.sin(a))/length
        across=(dy*math.cos(a)-dx*math.sin(a))/width
        r=np.hypot(along,across+np.clip(along,-1,1)**2*.46)
        z+=rng.uniform(.000061,.000234)*(.31*np.exp(-((r-1)/.32)**2)-np.exp(-r*r*2.1))
assert np.abs(z).max()<scene.render.bake.cage_extrusion
def place(name,points,faces):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(points,[],faces)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(obj)
    obj.select_set(True)
    return obj
s=len(u)
i=(np.arange(s-1)[:,None]*s+np.arange(s-1)).ravel()
hi=place("Herringbone - high" if cloth else "Pour and chasing - high",np.column_stack((u.ravel()*size,v.ravel()*size,z.ravel())).tolist(),np.column_stack((i,i+1,i+1+s,i+s)).tolist())
hi.data.polygons.foreach_set("use_smooth",np.ones(len(i),dtype=bool))
lo=place("Projection coupon - low",[(0,0,0),(size,0,0),(size,size,0),(0,size,0)],[(0,1,2),(2,3,0)])
layer=lo.data.uv_layers.new(name="Tile")
for li,loop in enumerate(lo.data.loops):
    layer.data[li].uv=lo.data.vertices[loop.vertex_index].co.xy/size
mat=bpy.data.materials.new('Velour' if cloth else 'Tumbled brass')
mat.use_nodes=True
lo.data.materials.append(mat)
bpy.context.view_layer.objects.active=lo
tex=mat.node_tree.nodes.new('ShaderNodeTexImage')
mat.node_tree.nodes.active=tex
scene.world=bpy.data.worlds.new("Workshop")
scene.world.color=(1,1,1)
res=512
def bake(kind):
    img=bpy.data.images.new('Foundry_'+kind,width=res,height=res,float_buffer=True,alpha=False)
    img.colorspace_settings.name='Non-Color'
    tex.image=img
    result=bpy.ops.object.bake(type=kind)
    assert result=={'FINISHED'}
    pixels=np.empty(res*res*4,np.float32)
    img.pixels.foreach_get(pixels)
    return pixels.reshape(res,res,4)
normal=bake('NORMAL')
ao=bake('AO')[:,:,0]
assert np.isfinite(normal).all() and np.min(normal[:,:,2])>.71
assert np.std(normal[:,:,0])>.004 and np.isfinite(ao).all() and np.mean(ao)>.72
# Store microsurface AO alone. The existing vertex colors carry large-scale contact.
# Use linear data throughout. Pack occlusion, roughness and bare-metal coverage.
sample=z[pad:pad+N,pad:pad+N]
slope=np.hypot(normal[:,:,0]-.5,normal[:,:,1]-.5)
wear=np.clip(.27+sample*1230+slope*1.9,0,1)
packed=np.ones_like(normal)
packed[:,:,0]=ao
packed[:,:,1]=np.clip(.29+.46*(1-wear)+slope*.65,0,1)
packed[:,:,2]=np.clip(.27+.78*wear,0,1)
if cloth:
    # Fibre direction replaces metal coverage. Never sample it as metallic.
    packed[:,:,1]=np.clip(.87-.23*wear+.17*slope,.59,.99)
    packed[:,:,2]=warp[pad:pad+N,pad:pad+N]
    assert np.std(packed[:,:,2])>.25 and np.std(normal[:,:,1])>.024
    assert np.mean(abs(normal[:,0]-normal[:,-1]))<.061
def save(name,data):
    image=bpy.data.images.new(name,width=res,height=res,alpha=False,float_buffer=False)
    image.colorspace_settings.name='Non-Color'
    image.pixels.foreach_set(data.astype(np.float32).ravel())
    image.update()
    image.filepath_raw=str(out/(name+'.png'))
    image.file_format='PNG'
    image.save()
    print('FOUNDRY',name,'min',data.min(axis=(0,1)),'max',data.max(axis=(0,1)),'mean',data.mean(axis=(0,1)),'seam',np.mean(abs(data[:,0]-data[:,-1])))
save('PetrelTwill' if cloth else 'PetrelRelief',normal)
save('PetrelYarn' if cloth else 'PetrelSurface',packed)
# The two meshes and all settings are reproduced here, no duplicate high mesh in Assets.
