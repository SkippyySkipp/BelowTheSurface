"""Bake seamless relief and pigment masks from a four-dimensional torus in Cycles."""
import bpy
import math
from pathlib import Path

root=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
sc=bpy.context.scene
sc.render.engine="CYCLES"
sc.cycles.samples=1
sc.cycles.use_denoising=False
sc.render.bake.margin=0
sc.render.bake.use_clear=True
bpy.ops.mesh.primitive_plane_add()
ob=bpy.context.object
ob.name='GEO-Relief swatch'
m=bpy.data.materials.new('Strata | pigment • fracture • tooth')
m.use_nodes=True
ob.data.materials.append(m)
nodes=m.node_tree.nodes
nodes.clear()
connect=m.node_tree.links.new
def node(typ,x,y):
    n=nodes.new('ShaderNode'+typ)
    n.location=(x,y)
    return n
uv=node('TexCoord',-1220,80)
xy=node('SeparateXYZ',-1020,80)
connect(uv.outputs['UV'],xy.inputs[0])
xyz=node('CombineXYZ',-393,120)
for j in range(2):
    freq=node('Math',-830,301-j*384)
    freq.operation='MULTIPLY'
    freq.inputs[1].default_value=math.tau
    connect(xy.outputs[j],freq.inputs[0])
    for k in range(2):
        wave=node('Math',-625,362-209*(2*j+k))
        wave.operation=('COSINE','SINE')[k]
        connect(freq.outputs[0],wave.inputs[0])
        if 2*j+k<3: connect(wave.outputs[0],xyz.inputs[2*j+k])
pack=node('CombineColor',93,130)
for i in range(3):
    n=node('TexVoronoi' if i==1 else 'TexNoise',-140,548-477*i)
    if i==1:
        n.voronoi_dimensions='4D'
        n.feature='DISTANCE_TO_EDGE'
    else:
        n.noise_dimensions='4D'
        n.inputs['Detail'].default_value=(5 if i==0 else 3)
        n.inputs['Roughness'].default_value=.71
    n.inputs['Scale'].default_value=(2.24,1.32,26.5)[i]
    connect(xyz.outputs[0],n.inputs['Vector'])
    connect(wave.outputs[0],n.inputs['W'])
    connect(n.outputs[0],pack.inputs[i])
em=node('Emission',295,150)
connect(pack.outputs[0],em.inputs[0])
out=node('OutputMaterial',514,150)
connect(em.outputs[0],out.inputs['Surface'])
img=bpy.data.images.new('Estuary | three seamless fields',1024,1024,alpha=False,float_buffer=False,is_data=True)
img.colorspace_settings.name='Non-Color'
tex=node('TexImage',308,-175)
tex.image=img
nodes.active=tex
bpy.ops.object.bake(type='EMIT')
img.filepath_raw=str(root.parents[1]/'Assets/BelowTheSurface/Resources/Haven/Soundings/Estuary.png')
img.file_format='PNG'
img.save()
img.pack()
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Soundings/Estuary.blend'),compress=True)
