"""Chasing die for the Petrel hatch. Blender 5.3 background. Bake in metres, tangent +Y."""
import math
from pathlib import Path
import sys

import bpy
import numpy as np

dest=Path(sys.argv[sys.argv.index("--")+1]) if "--" in sys.argv else Path(__file__).resolve().parents[2]/"Assets/BelowTheSurface/Resources/Haven"
dest.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine="CYCLES"
scene.cycles.samples=12
scene.cycles.device="CPU"
scene.world=bpy.data.worlds.new("Open sky")
scene.world.color=(1,1,1)
scene.render.bake.margin=3
scene.render.bake.use_selected_to_active=True
scene.render.bake.cage_extrusion=.009
scene.render.bake.max_ray_distance=.018
scene.render.bake.normal_space="TANGENT"
scene.render.bake.normal_g="POS_Y"
N=1024
width=.96
axis=np.linspace(-.5*width,.5*width,N+1,dtype=np.float32)
x,y=np.meshgrid(axis,axis)
r=np.hypot(x,y)
a=np.arctan2(y,x)

def band(v,w):
    return np.exp(-np.square(v/w))

def smooth(t):
    f=np.clip(t,0,1)
    return f*f*(3-2*f)

# The raised cardinal points are geometry on the door. The lower die fits
# the eight scalloped voids between them. One petal spans 45 degrees.
u=(a%(math.pi/4))-math.pi/8
long=r*np.cos(u)
across=r*np.sin(u)
end=(long-.302)/.086
side=across/(.054+.133*(long-.302))
outer=np.hypot(end,side)
m=smooth((1-outer)*6)
z=.00162*m
z+=.0027*band(outer-.966,.084)-.00154*band(outer-1.109,.052)
z+=.0014*band(outer-.754,.046)
# Chased ribs of a cockle, widening away from the narrow foot.
ray=np.arctan2(across,long-.198)
ridge=.5+.5*np.cos(37*ray)
z+=.00203*ridge*ridge*smooth((.752-outer)*10)
z+=.0018*band(outer-.31,.081)
z-=.0019*band(outer-.151,.091)
for radius in (.136,.163,.193,.402,.443):
    z+=.00133*band(r-radius,.0021)-.001*band(r-radius+.004,.0019)
for handed in (-1,1):
    z+=.00117*band(r-.184+.006*np.cos(48*a+handed*1.04),.0017)
for radius,count in ((.152,64),(.393,112),(.425,144)):
    bead=a*count/(2*math.pi)
    z+=.0026*band(r-radius,.004)*band(bead-np.rint(bead),.157)
# The chasing tool leaves a slight unevenness at the cut. No colour in the normal bake.
z+=.000115*np.sin(413*r+np.sin(31*a)*.21)*smooth((r-.095)*63)*smooth((.451-r)*104)
z=z.astype(np.float32)
assert np.max(abs(z))<.0088

def piece(name,v,tri):
    mesh=bpy.data.meshes.new(name)
    mesh.vertices.add(len(v))
    mesh.vertices.foreach_set("co",np.ascontiguousarray(v,np.float32).ravel())
    mesh.loops.add(tri.size)
    mesh.loops.foreach_set("vertex_index",np.ascontiguousarray(tri,np.int32).ravel())
    mesh.polygons.add(len(tri))
    mesh.polygons.foreach_set("loop_start",np.arange(len(tri),dtype=np.int32)*tri.shape[1])
    mesh.polygons.foreach_set("use_smooth",np.ones(len(tri),dtype=bool))
    mesh.update(calc_edges=True)
    obj=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(obj)
    obj.select_set(True)
    return obj

s=N+1
indices=(np.arange(N)[:,None]*s+np.arange(N)).ravel()
high=piece("Petrel • Eight shells • chasing die",np.stack([x,y,z],axis=-1).reshape(-1,3),
           np.stack((indices,indices+1,indices+1+s,indices+s),axis=1))
low=piece("Petrel • hatch projection",np.array([(-1,-1,0),(1,-1,0),(1,1,0),(-1,1,0)])*(width*.5),np.array([[0,1,2],[0,2,3]]))
uv=low.data.uv_layers.new(name="Engraving")
for i,loop in enumerate(low.data.loops):
    uv.data[i].uv=np.array(low.data.vertices[loop.vertex_index].co.xy)/width+.5
mat=bpy.data.materials.new("Hatch chasing")
mat.use_nodes=True
low.data.materials.append(mat)
bpy.context.view_layer.objects.active=low
node=mat.node_tree.nodes.new("ShaderNodeTexImage")
mat.node_tree.nodes.active=node
def bake(kind):
    img=bpy.data.images.new("Die "+kind,width=N,height=N,alpha=False,float_buffer=True)
    img.colorspace_settings.name="Non-Color"
    node.image=img
    assert bpy.ops.object.bake(type=kind)=={"FINISHED"}
    pixels=np.empty(N*N*4,np.float32)
    img.pixels.foreach_get(pixels)
    return pixels.reshape(N,N,4)

normal=bake("NORMAL")
occ=bake("AO")[:,:,0]
height=.25*(z[1:,1:]+z[:-1,1:]+z[1:,:-1]+z[:-1,:-1])
field=np.ones_like(normal)
field[:,:,0]=np.clip(occ,0,1)
field[:,:,1]=np.clip(.581-88*height+.09*(1-occ),.225,.82)
field[:,:,2]=np.clip(.12+187*height,0,1)
assert np.isfinite(field).all() and np.isfinite(normal).all()
assert normal[:,:,0].std()>.039 and normal[:,:,2].min()>.55 and .74<occ.mean()<1
for name,pixels in (("PetrelRose",normal),("PetrelRoseWear",field)):
    image=bpy.data.images.new(name,width=N,height=N,alpha=False)
    image.colorspace_settings.name="Non-Color"
    image.pixels.foreach_set(pixels.ravel())
    image.update()
    image.filepath_raw=str(dest/(name+".png"))
    image.file_format="PNG"
    image.save()
    print("CHASE",name,"faces",len(high.data.polygons),"mean",pixels.mean(axis=(0,1)),"range",pixels.min(axis=(0,1)),pixels.max(axis=(0,1)))
