"""Dress the production Tidefin for a powered departure. Keep the gameplay FBX untouched."""
import bpy as b
from mathutils import Vector
from pathlib import Path
b.ops.wm.read_factory_settings(use_empty=True)
b.ops.import_scene.fbx(filepath='Assets/BelowTheSurface/Models/Boats/Tidefin/Tidefin.fbx')
hull=b.data.objects['Tidefin_LOD0']
me=hull.data
# The oars are disconnected islands in a single UV atlas. Work in source model space.
links=[[] for v in me.vertices]
for e in me.edges:
 a,c=e.vertices
 links[a].append(c);links[c].append(a)
normals=[q.vector.copy() for q in me.corner_normals]
for side in (-1,1):
 ids={v.index for v in me.vertices if v.co.x*side>1.14 or (.365<v.co.x*side<.605 and .85<v.co.y<1.045 and .04<-v.co.z<.24)}
 todo=list(ids)
 while todo:
  for i in links[todo.pop()]:
   if i not in ids:ids.add(i);todo.append(i)
 assert len(ids)==117,(side,len(ids))
 points=[me.vertices[i].co.copy() for i in ids]
 handle=min(points,key=lambda p:p.x*side)
 tip=max(points,key=lambda p:p.x*side)
 axis=(tip-handle).normalized()
 # Level both looms and lay them parallel to the gunwales.
 rot=axis.rotation_difference(Vector((0,0,-1)))
 mid=sum(points,Vector())/len(points)
 mid+=axis*((tip+handle)*.5-mid).dot(axis)
 for i in ids:me.vertices[i].co=rot@(me.vertices[i].co-mid)+Vector((side*.913,.722,-.23))
 for l in me.loops:
  if l.vertex_index in ids:normals[l.index]=rot@normals[l.index]
me.update()
me.normals_split_custom_set(normals)
hull.name='Expedition'
b.ops.object.select_all(action='DESELECT')
hull.select_set(True)
b.data.objects['WaterSeal'].select_set(True)
b.ops.export_scene.fbx(filepath=str(Path('Assets/BelowTheSurface/Resources/LastSignal/Departure.fbx').resolve()),
 use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,add_leaf_bones=False)
