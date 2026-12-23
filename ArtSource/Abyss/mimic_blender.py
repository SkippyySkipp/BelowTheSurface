"""Blender 4.5, background. Export the game mesh and bake occlusion or save both meshes."""
import bpy as b
import numpy as np
from pathlib import Path
import sys

out=Path('Assets/BelowTheSurface/Resources/Abyss').resolve()
work=Path('Library/MimicBake')
b.ops.wm.read_factory_settings(use_empty=True)
scene=b.context.scene
scene.unit_settings.system='METRIC'


def add(kind):
    low=kind=='low'
    label='Belljaw' if low else 'Sculpt_Belljaw'
    data=np.load(work/(kind+'.npz'))
    xyz=data['p'][:,[0,2,1]].copy()
    xyz[:,1]*=-1
    faces=data['f']
    nv=len(xyz)
    size=faces.size
    mesh=b.data.meshes.new(label)
    mesh.vertices.add(nv)
    mesh.vertices.foreach_set('co',xyz.ravel())
    mesh.loops.add(size)
    mesh.loops.foreach_set('vertex_index',faces.ravel())
    mesh.polygons.add(len(faces))
    mesh.polygons.foreach_set('loop_start',np.arange(0,size,faces.shape[1],dtype='i'))
    mesh.polygons.foreach_set('use_smooth',np.ones(len(faces),dtype=bool))
    mesh.update(calc_edges=True)
    if mesh.validate(verbose=True):
        raise RuntimeError('Invalid topology')
    obj=b.data.objects.new(label,mesh)
    scene.collection.objects.link(obj)
    maps=[('Atlas','uv')]
    if low:maps.append(('HingeCurrent','flex'))
    for name,key in maps:
        attr=mesh.uv_layers.new(name=name)
        attr.data.foreach_set('uv',data[key][faces].ravel())
    mesh.uv_layers.active_index=0
    if low:
        normal=data['n'][:,[0,2,1]].copy()
        normal[:,1]*=-1
        mesh.normals_split_custom_set_from_vertices(normal.tolist())
        mesh.calc_tangents()
    print(label,nv,len(mesh.polygons),flush=True)
    return obj


lo=add('low')
lo.select_set(True)
b.context.view_layer.objects.active=lo
mat=b.data.materials.new('Belljaw')
mat.use_nodes=True
nodes=mat.node_tree.nodes
links=mat.node_tree.links
shader=nodes.get('Principled BSDF')
lo.data.materials.append(mat)
if 'source' not in sys.argv:
    b.ops.export_scene.fbx(filepath=str(out/'Mimic.fbx'),object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_tspace=True,bake_anim=False,path_mode='STRIP')
    scene.render.engine='CYCLES'
    scene.cycles.samples=32
    prefs=b.context.preferences.addons['cycles'].preferences
    try:
        prefs.compute_device_type='OPTIX'
        prefs.refresh_devices()
        for d in prefs.devices:
            d.use=d.type=='OPTIX'
        if any(d.use for d in prefs.devices):scene.cycles.device='GPU'
    except Exception as err:
        print(err)
    print('Bake device',scene.cycles.device,flush=True)
    target=nodes.new('ShaderNodeTexImage')
    image=b.data.images.new('Shell occlusion',2048,2048,alpha=False)
    image.colorspace_settings.name='Non-Color'
    target.image=image
    nodes.active=target
    b.ops.object.bake(type='AO',margin=5,margin_type='EXTEND',use_clear=True)
    image.filepath_raw=str((work/'ao.png').resolve())
    image.file_format='PNG'
    image.save()
else:
    hi=add('high')
    hi.hide_render=True
    hi.hide_set(True)
    def tex(name,y):
        node=nodes.new('ShaderNodeTexImage')
        node.image=b.data.images.load(str(out/('Mimic'+name+'.png')))
        if name!='Paint':node.image.colorspace_settings.name='Non-Color'
        node.location=(-850,y)
        return node.outputs[0]
    paint=tex('Paint',400)
    relief=tex('Normal',0)
    control=tex('Surface',-410)
    normal=nodes.new('ShaderNodeNormalMap')
    normal.location=(-460,30)
    links.new(relief,normal.inputs['Color'])
    links.new(normal.outputs[0],shader.inputs['Normal'])
    channels=nodes.new('ShaderNodeSeparateColor')
    channels.location=(-480,-410)
    links.new(control,channels.inputs[0])
    links.new(channels.outputs[1],shader.inputs['Roughness'])
    links.new(channels.outputs[2],shader.inputs['Emission Strength'])
    links.new(paint,shader.inputs['Emission Color'])
    ao=nodes.new('ShaderNodeMixRGB')
    ao.location=(-420,385)
    ao.blend_type='MULTIPLY'
    ao.inputs[0].default_value=.8
    links.new(paint,ao.inputs[1])
    links.new(channels.outputs[0],ao.inputs[2])
    links.new(ao.outputs[0],shader.inputs['Base Color'])
    hi.data.materials.append(mat)
    b.context.preferences.filepaths.save_version=0
    b.ops.wm.save_as_mainfile(filepath=str(Path('ArtSource/Abyss/Mimic.blend').resolve()),compress=True,relative_remap=True)
