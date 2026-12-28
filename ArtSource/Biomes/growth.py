"""Close reef detail. Use Blender 5.3 background mode with BTS_STAGE pointing at a scratch folder.

The three project source libraries contain the editable untriangulated profiles
and UV seams. Keep the distance library, collisions and world bounds unchanged.
"""
import os
from math import sin, cos, tau, isfinite
from pathlib import Path
import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree

base=Path(__file__).resolve().parents[1]
stage=Path(os.environ['BTS_STAGE']).resolve()
up=Vector((0,0,1))

def family(name):
    if name.startswith('Sculpt_') or any(key in name for key in
            ('Crag','Vault','Spire','CanopyCrown','GalleonRelic','Salvage')):return None
    if name.endswith('Tuft') or 'Frond' in name and not name.startswith(('Prism','Maw')):return 'blade'
    if name.endswith('Shingle') or name.startswith(('Caldera','TempleRelic','MawRelic')):return 'pebble'
    if name.endswith('Lips') or name in ('ReefCoral0','Cockles','CushionStar','ReefRelic0','ReefRelic1'):return 'plate'
    if name.startswith(('Prism','Maw','ReefCrown','DuskCrown')) or name=='ShardBed':return 'crystal'
    if name.endswith(('Fan','Urchin')) or name in ('DuskCoral1','CanopyCoral1','ReefCoral1'):return 'branch'
    return 'flute'

def bounds(mesh):
    return [Vector(op(v.co[i] for v in mesh.vertices) for i in range(3)) for op in (min,max)]

def relief(obj,kind):
    mesh=obj.data
    lo,hi=bounds(mesh)
    span=hi-lo
    size=min(1.9,max(span))
    # Two evaluations share vertex ordering and leave every UV island in its own cell.
    # Keep broad facets on crystalline structures, soften the edges of living tissue.
    sub=obj.modifiers.new('Growth','SUBSURF')
    sub.levels=1
    sub.uv_smooth='NONE'
    sub.subdivision_type='SIMPLE'
    deps=bpy.context.evaluated_depsgraph_get()
    plane=[v.co.copy() for v in obj.evaluated_get(deps).data.vertices]
    sub.subdivision_type='CATMULL_CLARK'
    bpy.context.view_layer.objects.active=obj
    bpy.ops.object.modifier_apply(modifier=sub.name)
    mesh=obj.data
    assert len(mesh.vertices)==len(plane)
    softness=dict(blade=.76,pebble=.78,plate=.69,crystal=.32,branch=.65,flute=.74)[kind]
    phase=sum(map(ord,obj.name))*.387
    for v,p in zip(mesh.vertices,plane):
        assert (v.co-p).length<size*.42
        x,y,z=p/size
        t=(p.z-lo.z)/span.z
        a=phase+2.9*x+3.5*y
        q=p.lerp(v.co,softness)
        n=v.normal
        if kind=='blade':
            # Each rooted blade bows towards the current. A slight alternating
            # twist breaks the repeated straight silhouette in profile.
            q.x+=size*t*t*(.041*sin(5.2*t+a)+.018*sin(8*y-3*x))
            q.y+=size*t*(.026*cos(6.1*t+phase+4*x)-.013*sin(5*y))
        elif kind=='plate':
            q.z+=size*(.015*sin(a+7*x-4*y)+.008*sin(19*x+14*y+phase))
            q+=n*(size*.0045*sin(26*x-9*y+phase))
        elif kind=='flute':
            q+=n*(size*(.006*sin(24*z+2.6*x-4*y)+.004*sin(15*x-17*y+phase)))
            q.x+=size*t*t*.025*sin(a+4*z)
        elif kind=='pebble':
            q+=n*(size*(.012*sin(10*x+9*z-4*y+phase)+.006*cos(11*y+18*z)))
        elif kind=='branch':
            q.y+=size*.011*t*sin(9*x+2.1*z+phase)
            q.x+=size*.009*t*cos(7.4*z-5.1*y+phase)
        else:
            q.x+=size*.012*t*t*sin(5*z+a)
        v.co=q
    mesh.update()
    low,high=bounds(mesh)
    for v in mesh.vertices:
        for j in range(3):
            v.co[j]=lo[j]+span[j]*(v.co[j]-low[j])/(high[j]-low[j])
    for f in mesh.polygons:f.use_smooth=True
    mesh.update()
    # Bake local occlusion into the pigment stream consumed by Tidal Garden.
    # Alpha encodes the original luminous and current behaviour, never AO.
    paint=mesh.color_attributes['Pigment']
    assert paint.domain=='POINT'
    tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[p.vertices[:] for p in mesh.polygons])
    for v in mesh.vertices:
        n=v.normal
        axis=n.orthogonal().normalized()
        across=n.cross(axis)
        ambient=0
        for k in range(9):
            z=(k+.5)/9
            s=(1-z*z)**.5
            a=k*tau*.381966+phase
            ray=n*z+(axis*cos(a)+across*sin(a))*s
            hit=tree.ray_cast(v.co+n*(size*.001),ray,size*.23)[3]
            if hit is not None:ambient+=1-hit/(size*.23)
        t=(v.co.z-lo.z)/span.z
        color=paint.data[v.index].color
        amount=1-.54*ambient/9
        color[:3]=[min(1,max(0,c*amount*(.86+.17*t+.07*max(n.z,0)))) for c in color[:3]]
    mesh.update()
    assert all((a-b).length<.00001 for a,b in zip(bounds(mesh),(lo,hi)))
    assert not mesh.validate() and all(f.area>0 for f in mesh.polygons),obj.name
    assert len(mesh.uv_layers)==1 and all(isfinite(x) for v in mesh.uv_layers[0].data for x in v.uv)
    bm=bmesh.new()
    bm.from_mesh(mesh)
    assert all(e.is_manifold for e in bm.edges)
    bm.free()
    mesh.calc_loop_triangles()
    assert len(mesh.loop_triangles)<11000

def export(kit,path):
    folder=stage/kit
    folder.mkdir(parents=True,exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(str(base/path),link=False) as (src,dst):
        dst.objects=sorted(key for key in src.objects if family(key))
    for obj in dst.objects:
        bpy.context.collection.objects.link(obj)
        obj.hide_render=False
        obj.hide_set(False)
        key=obj.name
        assert (base.parent/'Assets/BelowTheSurface/Resources'/kit/(key+'.fbx')).is_file(),key
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        relief(obj,family(key))
        bpy.ops.export_scene.fbx(filepath=str(folder/(key+'.fbx')),use_selection=True,bake_anim=False,
             apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
             use_triangles=True,colors_type='LINEAR',mesh_smooth_type='OFF')
        print('GARDEN',kit,key,family(key),len(obj.data.loop_triangles),flush=True)
        # Derive the middle silhouette from the final bent blade, including the
        # same occlusion and sway. Each disconnected stem must remain closed.
        src_count=len(obj.data.loop_triangles)
        obj.location=(0,0,0)
        obj.name=key+'_Mid'
        lo,hi=bounds(obj.data)
        for keep in (.18,.205,.235,.27,.32,.38,.45):
            temp=obj.copy()
            temp.data=obj.data.copy()
            bpy.context.collection.objects.link(temp)
            bpy.context.view_layer.objects.active=temp
            mod=temp.modifiers.new('Silhouette','DECIMATE')
            mod.ratio=keep
            mod.use_collapse_triangulate=True
            bpy.ops.object.modifier_apply(modifier=mod.name)
            mesh=temp.data
            mesh.calc_loop_triangles()
            bm=bmesh.new()
            bm.from_mesh(mesh)
            ok=all(e.is_manifold for e in bm.edges) and all(p.area>0 for p in mesh.polygons)
            bm.free()
            if ok:
                # Limit the jump when a tall frond enters its middle range.
                mn,mx=bounds(mesh)
                if all(abs(mn[i]-lo[i])+abs(hi[i]-mx[i])<.115*(hi[i]-lo[i]) for i in range(3)):
                    obj.data=mesh
                    bpy.data.objects.remove(temp,do_unlink=True)
                    break
            bpy.data.objects.remove(temp,do_unlink=True)
        else:raise RuntimeError(key)
        assert obj.data.uv_layers and 'Pigment' in obj.data.color_attributes
        print('MIDDLE',kit,key,keep,src_count,len(obj.data.loop_triangles),flush=True)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in dst.objects:obj.select_set(True)
    bpy.context.view_layer.objects.active=dst.objects[0]
    bpy.ops.export_scene.fbx(filepath=str(folder/'Midwater.fbx'),use_selection=True,bake_anim=False,
           apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
           use_triangles=True,colors_type='LINEAR',mesh_smooth_type='OFF')

for kit,path in (('Seafloor','Biomes/Pelagic.blend'),('Shoals','Shoals/Shoals.blend'),('Abyss','Abyss/Below.blend')):
    export(kit,path)
