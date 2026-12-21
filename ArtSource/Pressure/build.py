"""Build rigid overlays for Brassfin's articulated pieces, in meters."""
import bpy, bmesh
from math import sin,cos,tau
from pathlib import Path
from mathutils import Vector
src=Path(__file__).resolve().parent
root=src.parents[1]/'Assets/BelowTheSurface'
out=root/'Resources/Pressure'
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=6
scene.render.bake.margin=5
scene.render.bake.use_clear=True
bpy.ops.import_scene.fbx(filepath=str(root/'Models/Player/Brassfin/Brassfin.fbx'))
bones={o.name:o for o in bpy.context.selected_objects}
for o in bones.values():
    o.hide_render=True
    o.hide_set(True)
for tier,name in enumerate(['Skiff','Breakwater','Hadal']):
    palette=[(0.016,.028,.043),(.085,.134,.17),(.34,.47,.49),
             [(.96,.53,.08),(.95,.19,.028),(.04,.72,.84)][tier],
             (.015,.13,.22),(.69,.79,.74)]
    groups={}
    def shell(bone,center,radii,color,axis=1,n=12,profile=None,power=.74):
        # Coordinates follow the source FBX mesh axes (X, up, forward).
        verts,faces,inks=groups.setdefault(bone,([],[],[]))
        start=len(verts)
        rings=profile or [(-1,.74),(-.83,.94),(-.64,1),(.62,1),(.84,.94),(1,.74)]
        def curve(x): return abs(x)**power*(1 if x>=0 else -1)
        for j,(h,r) in enumerate(rings):
            for i in range(n):
                a=tau*i/n
                xyz=[0,0,0]
                xyz[axis]=h
                xyz[(axis+1)%3]=curve(cos(a))*r
                xyz[(axis+2)%3]=curve(sin(a))*r
                p=[center[k]+radii[k]*xyz[k] for k in range(3)]
                verts.append((p[0],-p[2],p[1]))
                if j:
                    b=start+(j-1)*n
                    k=(i+1)%n
                    faces.append((b+i,b+k,b+k+n,b+i+n))
                    inks.append((color,1.18 if j in (1,len(rings)-1) else 1))
        faces.extend([tuple(start+i for i in reversed(range(n))),tuple(len(verts)-n+i for i in range(n))])
        inks.extend([(color,.94),(color,1.05)])
    for side,s in [('Left',1),('Right',-1)]:
        # Tension straps, double stitched cuffs and ankle seals.
        shell('Harness',(s*.126,.32,.141),(.036,.198,.039),1)
        shell('Harness',(s*.126,.33,.18),(.03,.04,.01),3)
        for bone,y,r in [('Forearm',-.213,.081),('Shin',-.30,.085)]:
            for off in (0,.032):
                shell(side+bone,(0,y+off,0),(r,.011,r+.009),3 if off else 0)
        if tier:
            wide=.115+.015*tier
            shell(side+'Sleeve',(s*.019,-.035,0),(wide,.128,wide),1)
            shell(side+'Sleeve',(s*.026,-.097,0),(wide,.021,wide+.002),3)
            shell(side+'Sleeve',(s*wide,-.02,0),(.031,.071,.085),2,0)
            shell(side+'Boot',(0,-.075,.054),(.088,.037,.162),0)
            shell(side+'Boot',(0,-.021,.149),(.086,.058,.07),2)
            shell(side+'Shin',(0,-.024,.092),(.087,.092,.038),1,2)
            shell(side+'Forearm',(0,-.105,.016),(.084,.083,.091),1)
            shell('Harness',(s*.103,.295,.169),(.101,.141,.042),1,2)
            for i in range(3):
                shell('Harness',(s*.106,.236+i*.032,.21),(.066,.006,.005),3 if i==2 else 2)
            shell('Harness',(s*.105,.277,-.262),(.105,.294,.102),2,1,14,
                  [(-1,.46),(-.91,.87),(-.8,1),(.72,1),(.85,.92),(.93,.5),(1,.4)],1)
            for y in (.131,.395):
                shell('Harness',(s*.105,y,-.262),(.111,.026,.108),0,power=1)
            if tier==2:
                for joint,h in [('Forearm',-.012),('Shin',0)]:
                    shell(side+joint,(s*.073,h,0),(.03,.078,.078),0,0,power=1)
                    shell(side+joint,(s*.098,h,0),(.012,.053,.053),3,0,power=1)
                shell(side+'Thigh',(s*.076,-.18,.02),(.056,.136,.106),1)
                shell('Hood',(s*.241,.125,0),(.045,.105,.103),1,0)
                shell('Hood',(s*.278,.125,0),(.014,.071,.071),3,0,power=1)
    if tier:
        shell('Harness',(0,.485,0),(.224,.044,.203),0)
        shell('Harness',(0,.516,0),(.222,.012,.201),3)
    if tier==2:
        shell('Hood',(0,.13,-.012),(.251,.238,.252),2,1,18,
            [(-1,.61),(-.8,.87),(-.42,1),(.38,1),(.76,.9),(.96,.66),(1,.48)])
        shell('Hood',(0,.134,.171),(.228,.172,.108),0,2,20)
        shell('Hood',(0,.143,.216),(.205,.138,.083),4,2,20,
            [(-1,.85),(-.64,1),(.25,.98),(.76,.83),(1,.58)])
        shell('Hood',(0,.207,.291),(.105,.009,.006),3)
        shell('Hood',(0,-.002,.239),(.091,.046,.042),1)
        for i in range(-2,3):
            shell('Hood',(i*.026,0,.279),(.006,.028,.006),0)
        shell('Harness',(0,.364,.213),(.075,.082,.032),0,2)
        shell('Harness',(0,.364,.245),(.046,.046,.011),3,2,power=1)
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    attr=nodes.new('ShaderNodeVertexColor')
    attr.layer_name='Enamel'
    ao=nodes.new('ShaderNodeAmbientOcclusion')
    ao.inputs['Distance'].default_value=.105
    ao.samples=8
    link(attr.outputs[0],ao.inputs[0])
    emit=nodes.new('ShaderNodeEmission')
    link(ao.outputs[0],emit.inputs[0])
    link(emit.outputs[0],nodes.get('Material Output').inputs[0])
    tex=nodes.new('ShaderNodeTexImage')
    tex.image=bpy.data.images.new(name,1024,1024)
    nodes.active=tex
    bpy.ops.object.select_all(action='DESELECT')
    parts=[]
    for bone,(verts,faces,inks) in groups.items():
        mesh=bpy.data.meshes.new(name+bone)
        mesh.from_pydata(verts,[],faces)
        assert not mesh.validate()
        bm=bmesh.new()
        bm.from_mesh(mesh)
        assert all(e.is_manifold for e in bm.edges)
        bm.free()
        color=mesh.color_attributes.new(name='Enamel',type='FLOAT_COLOR',domain='CORNER')
        for f,(ink,gain) in zip(mesh.polygons,inks):
            for loop in f.loop_indices:
                color.data[loop].color=(*[c*gain for c in palette[ink]],1)
        obj=bpy.data.objects.new('GEO-'+name+'-'+bone,mesh)
        scene.collection.objects.link(obj)
        obj.location=bones[bone].location
        mesh.materials.append(mat)
        obj.select_set(True)
        bpy.context.view_layer.objects.active=obj
        parts.append(obj)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.006,margin_method='FRACTION')
    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.bake(type='EMIT')
    tex.image.filepath_raw=str(out/(name+'.png'))
    tex.image.file_format='PNG'
    tex.image.save()
    link(tex.outputs[0],nodes.get('Principled BSDF').inputs[0])
    link(nodes.get('Principled BSDF').outputs[0],nodes.get('Material Output').inputs[0])
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,bake_anim=False,
        apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_triangles=True)
    for obj in parts:
        obj.location.x+=tier*1.2
        obj.hide_render=True
bpy.ops.wm.save_as_mainfile(filepath=str(src/'Pressure.blend'))
