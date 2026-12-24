# Prepare a self-contained look-development scene after the Unity export.
import bpy as b
from pathlib import Path
out=Path('Assets/BelowTheSurface/Resources/LastSignal')
tiles=['Portrait','Chart','Letter','Dial','Hull']
for o in list(b.data.objects):
 if o.type!='MESH':continue
 me=o.data
 m=me.materials[0].name
 uv=me.uv_layers.new()
 dims=o.dimensions.copy() if m in tiles else None
 for face in me.polygons:
  axis=max(range(3),key=lambda j:abs(face.normal[j]))
  for i in face.loop_indices:
   a=me.vertices[me.loops[i].vertex_index].co
   x=a.x if axis!=0 else a.y;y=a.z if axis!=2 else a.y
   if m in tiles:x=x/dims.x+.5;y=y/dims[1 if axis==2 else 2]+.5
   else:x*=1.3;y*=1.3
   uv.data[i].uv=(x,y)
for m in b.data.materials:
 name=m.name
 tile=name if name in tiles else 'Oak' if name in ['Oak','Teak'] else 'Canvas' if name in ['Suit','Ink','Scarf','Leather'] else 'Paper' if name in ['Skin','Rose','Hair','Grey','Wax','Cloud','Grass','Pine','Spruce','Brick','Lime','Sand'] else 'Alloy'
 m.use_nodes=True
 nodes=m.node_tree.nodes;wire=m.node_tree.links.new;bs=nodes.get('Principled BSDF')
 def tex(kind,y):
  node=nodes.new('ShaderNodeTexImage');node.location=(-1100,y)
  node.image=b.data.images.load(str((out/(tile+kind+'.png')).resolve()),check_existing=True)
  if kind=='Detail':
   node.image.colorspace_settings.name='Non-Color';node.image.alpha_mode='CHANNEL_PACKED'
  if not node.image.packed_file:node.image.pack()
  return node
 base=tex('Color',400);detail=tex('Detail',0)
 mix=nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.location=(-690,400);mix.inputs[0].default_value=1;mix.inputs[2].default_value=m.diffuse_color
 wire(base.outputs[0],mix.inputs[1])
 ao=nodes.new('ShaderNodeSeparateColor');ao.location=(-820,-120);wire(detail.outputs[0],ao.inputs[0])
 mult=nodes.new('ShaderNodeMixRGB');mult.location=(-470,400);mult.blend_type='MULTIPLY';mult.inputs[0].default_value=1
 wire(mix.outputs[0],mult.inputs[1]);wire(ao.outputs[2],mult.inputs[2]);wire(mult.outputs[0],bs.inputs['Base Color'])
 wire(detail.outputs[1],bs.inputs['Roughness'])
 normal=nodes.new('ShaderNodeNormalMap');normal.location=(-465,-205);normal.inputs['Strength'].default_value=.06 if name=='Skin' else .24
 wire(detail.outputs[0],normal.inputs['Color']);wire(normal.outputs[0],bs.inputs['Normal'])
 bs.inputs['Metallic'].default_value=.82 if name=='Gold' else .24 if tile=='Alloy' else 0
 if name in ('Lamp','Ice','Cloud','Dial'):
  wire(mix.outputs[0],bs.inputs['Emission Color']);bs.inputs['Emission Strength'].default_value=1.4
arm=b.data.objects['Sleeve'];dad=b.data.objects['Father']
arm.parent=dad;arm.location=(.291,0,1.422);arm.rotation_euler.y=-.14
other=arm.copy();b.context.collection.objects.link(other);other.location.x=-.291;other.rotation_euler.y=.14
for o in b.data.objects:
 if o.parent is None:
  o.hide_viewport=False;o.hide_set(False)
  o.hide_render=o.name!='Father'
  o.hide_viewport=o.hide_render
for area in b.context.screen.areas:
 if area.type=='VIEW_3D':
  area.spaces.active.region_3d.view_location=(0,0,1.08);area.spaces.active.region_3d.view_distance=3.7
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(Path('ArtSource/LastSignal/Meridian.blend').resolve()),compress=True)


