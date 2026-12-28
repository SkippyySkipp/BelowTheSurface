"""Reshape the near rock shells in the two Blender source libraries.

Run with Blender 5.3, factory startup and BTS_STONE_OUT set to a staging
directory. Source files, atlas cells and the original far library stay intact.
"""
import os
from pathlib import Path
from math import sin, cos, isfinite
import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree

root=Path(__file__).resolve().parent
stage=Path(os.environ['BTS_STONE_OUT']).resolve()
stage.mkdir(parents=True,exist_ok=True)

def bounds(mesh):
    return [Vector(fn(v.co[i] for v in mesh.vertices) for i in range(3))
            for fn in (min,max)]

def split_stone(obj):
    # The original boulder tool used five rings and two end caps. Select
    # whole connected shells so the arch's attached gardens keep their own
    # UVs, emissive channels and geometry.
    if 'Crag' in obj.name:
        return None
    bm=bmesh.new()
    bm.from_mesh(obj.data)
    sides={'Reef':8,'Canopy':7,'Dusk':6}[obj.name.split('Vault')[0]]
    shells=[]
    visited=set()
    for vertex in bm.verts:
        if vertex in visited:continue
        group=set()
        stack=[vertex]
        while stack:
            v=stack.pop()
            if v in group:continue
            group.add(v)
            stack.extend(edge.other_vert(v) for edge in v.link_edges)
        visited.update(group)
        if len(group)==sides*5 and max(v.co.z for v in group)-min(v.co.z for v in group)>1.7:
            shells.append(group)
    assert len(shells)==13*(1+int(obj.name[-1])),(obj.name,len(shells))
    stone=set.union(*shells)
    other=obj.copy()
    other.data=obj.data.copy()
    bpy.context.collection.objects.link(other)
    for v in bm.verts:v.select=v in stone
    keep=bm.copy()
    bmesh.ops.delete(keep,geom=[v for v in keep.verts if v.select],context='VERTS')
    keep.to_mesh(other.data)
    keep.free()
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.select],context='VERTS')
    bm.to_mesh(obj.data)
    bm.free()
    return other

def edge_flow(obj):
    # One split. Blend the original cut with a rounded limit surface to
    # retain the silhouette of the harder planes under a grazed light.
    active=bpy.context.view_layer.objects
    mod=obj.modifiers.new('Worn shelves','SUBSURF')
    mod.levels=1
    mod.uv_smooth='NONE'
    mod.subdivision_type='SIMPLE'
    deps=bpy.context.evaluated_depsgraph_get()
    flat=[v.co.copy() for v in obj.evaluated_get(deps).data.vertices]
    mod.subdivision_type='CATMULL_CLARK'
    active.active=obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    mesh=obj.data
    assert len(mesh.vertices)==len(flat)
    # Build the grooves in object space, continuously through overlapping
    # rocks. Keep their wavelength wide enough for the exported surface.
    arch='Vault' in obj.name
    for v,start in zip(mesh.vertices,flat):
        assert (v.co-start).length<.72,(obj.name,v.index,v.co,start)
        x,y,z=start
        phase=z*7.2+x*1.3-.8*y+.3*sin(y*3.7+x*2.8)
        d=.036*sin(phase)+.021*cos(x*4.6+y*3.1-z*4)
        d+=.023*sin(x*7.4-y*5+z*3.2)
        p=start.lerp(v.co,.78 if arch else .83)
        if arch and abs(x)<1.8:d*=.4
        p+=v.normal*d
        if not arch and z<0:p.z*=1.12
        v.co=p
    mesh.update()
    for f in mesh.polygons:f.use_smooth=True

def cavities(mesh):
    # The pigment sheet is shared. Supply an additional UV for the mineral
    # mask and a small local occlusion bake. Never repack the painted UV.
    mask=mesh.uv_layers.new(name='Bedding',do_init=False)
    tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[p.vertices[:] for p in mesh.polygons])
    values=[]
    for v in mesh.vertices:
        n=v.normal
        tangent=n.orthogonal().normalized()
        bitangent=n.cross(tangent)
        free=0
        for k in range(13):
            z=(k+.5)/13
            r=(1-z*z)**.5
            a=k*2.39996323
            ray=n*z+(tangent*cos(a)+bitangent*sin(a))*r
            dist=tree.ray_cast(v.co+.007*n,ray,.63)[3]
            free+=1 if dist is None else min(1,dist/.63)**.55
        values.append(free/13)
    for loop in mesh.loops:
        mask.data[loop.index].uv=(2,values[loop.vertex_index])
    mesh.uv_layers.active_index=0

def dress_crag(obj):
    # Break up the silt line with embedded chips and small colonies that
    # actually meet this mesh. Use the rock surface, never a ring of
    # arbitrary offsets around the export origin.
    import random
    mesh=obj.data
    lo,hi=bounds(mesh)
    tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[p.vertices[:] for p in mesh.polygons])
    up=Vector((0,0,1))
    seed=random.Random(obj.name)
    choose=seed.uniform
    bm=bmesh.new()
    bm.from_mesh(mesh)
    paint=bm.verts.layers.float_color['Pigment']
    atlas=bm.loops.layers.uv[mesh.uv_layers[0].name]
    mask=bm.loops.layers.uv['Bedding']
    def shape(rings,role,color):
        if any(any(v[k]<lo[k] or v[k]>hi[k] for k in range(3)) for ring in rings for v in ring):
            return False
        facets=[]
        n=len(rings[0])
        def make(verts,uv):
            face=bm.faces.new(verts)
            face.smooth=True
            for loop,p in zip(face.loops,uv):
                loop[atlas].uv=p
                loop[mask].uv=(role,.72)
        tone=choose(.84,1.12)
        for j,ring in enumerate(rings):
            row=[]
            f=j/(len(rings)-1)
            for pt in ring:
                v=bm.verts.new(pt)
                v[paint]=(*(value*tone*(.54+.65*f) for value in color),.12)
                row.append(v)
            if j:
                q=(j-1)/(len(rings)-1)
                last=facets[-1]
                for k in range(n):
                    m=(k+1)%n
                    a,b=k/n,(k+1)/n
                    make([last[k],last[m],row[m],row[k]],[(a,q),(b,q),(b,f),(a,f)])
            facets.append(row)
        for j in (0,-1):
            order=list(range(n))[::1 if j else -1]
            make([facets[j][k] for k in order],[(.5+.46*cos(k*6.283/n),.5+.46*sin(k*6.283/n)) for k in order])
        return True

    # Select sites in the lee of an eroded ledge. Give deeper vents a
    # different encrusting sponge from the ochre cups on the sunlit reef.
    coral={'Reef':(.65,.235,.068),'Canopy':(.46,.139,.068),'Dusk':(.37,.103,.4),
           'Galleon':(.22,.28,.186),'Prism':(.12,.41,.5),'Caldera':(.56,.104,.023),
           'Temple':(.19,.48,.31),'Maw':(.47,.067,.132)}[obj.name.split('Crag')[0]]
    chips=colonies=0
    for j in range(25):
        if chips>=9 and colonies>=6:break
        a=2.4*j+choose(-.37,.37)
        outward=Vector((cos(a),sin(a),0))
        along=up.cross(outward)
        origin=outward*4+along*choose(-.56,.56)+up*choose(.103,.22)
        hit,normal,_,_=tree.ray_cast(origin,-outward,4.3)
        if hit is None:continue
        for i in range(3):
            if chips>=9:break
            size=choose(.123,.28)*(.81**i)
            middle=hit+outward*size*.34+along*(i-1)*size*.63
            h=choose(.105,.203)
            rings=[]
            for z,w in ((max(-.19,lo.z+.006),.79),(.044,1),(.84*h,.87),(h,.54)):
                points=[]
                for k in range(9):
                    theta=6.283*k/9
                    drift=1+.105*cos(theta*3+a)+.068*sin(theta*5+.8*z)
                    d=(outward*cos(theta)*.71+along*sin(theta))*size*w*drift
                    points.append(Vector((middle.x,middle.y,z))+d+up*(.052*d.x+.039*d.y))
                rings.append(points)
            chips+=int(shape(rings,3,(.233,.263,.215)))
        if colonies>=6:continue
        for i in range(3):
            if colonies>=6:break
            anchor=origin+up*choose(.023,min(.42,hi.z*.51))+along*choose(-.134,.134)
            spot,n,_,_=tree.ray_cast(anchor,-outward,4.1)
            if spot is None or n.z<-.41:continue
            axis=(n*.72+up*.77).normalized()
            u=axis.cross(outward+along*.38).normalized()
            v=axis.cross(u)
            r=choose(.035,.079)
            rings=[]
            for t,w in ((-.64,.45),(.51,.87),(.89,1.12),(1.06,.85),(.93,.54),(.55,.28)):
                points=[]
                for k in range(9):
                    th=k*6.283/9
                    radial=(u*cos(th)+v*sin(th))*(r*w*(1+.091*cos(th*3+a)))
                    points.append(spot+axis*r*(t+.089*cos(th*4+a))+radial)
                rings.append(points)
            colonies+=int(shape(rings,4,coral))
    assert chips>=3 and colonies>=2,(obj.name,chips,colonies)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    print('SKIRT',obj.name,chips,colonies,flush=True)

def export(obj,out):
    context=bpy.context
    mesh=obj.data
    name=obj.name
    obj.location=(0,0,0)
    original=bounds(mesh)
    other=split_stone(obj)
    edges=bounds(mesh)
    edge_flow(obj)
    mesh=obj.data
    low,high=bounds(mesh)
    # World generation inspects the maximum Y in Unity. Preserve the
    # original six extremes for every seed and camera visibility test.
    for v in mesh.vertices:
        for i in range(3):
            t=(v.co[i]-low[i])/(high[i]-low[i])
            v.co[i]=edges[0][i]+(edges[1][i]-edges[0][i])*t
    mesh.update()
    cavities(mesh)
    if 'Crag' in name:dress_crag(obj)
    bpy.ops.object.select_all(action='DESELECT')
    context.view_layer.objects.active=obj
    obj.select_set(True)
    if other:
        other.select_set(True)
        other.data.uv_layers.new(name='Bedding',do_init=False)
        bpy.ops.object.join()
        mesh=obj.data
    assert all((a-b).length<.00001 for a,b in zip(bounds(mesh),original)),name
    assert not mesh.validate(),name
    assert mesh.color_attributes.get('Pigment') and len(mesh.uv_layers)==2
    assert all(f.area>0 for f in mesh.polygons)
    assert all(isfinite(x) for layer in mesh.uv_layers for v in layer.data for x in v.uv)
    bm=bmesh.new()
    bm.from_mesh(mesh)
    assert all(e.is_manifold for e in bm.edges)
    bm.free()
    mesh.uv_layers.active_index=0
    mesh.uv_layers[0].active_render=True
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,bake_anim=False,
        apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',
        use_triangles=True,colors_type='LINEAR',mesh_smooth_type='OFF')
    print('STONE',name,len(mesh.vertices),len(mesh.loop_triangles),flush=True)

for kit,path,expected in [('Seafloor',root/'Pelagic.blend',12),('Abyss',root.parent/'Abyss'/'Below.blend',5)]:
    out=stage/kit
    out.mkdir(exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(str(path),link=False) as (src,dst):
        dst.objects=sorted(n for n in src.objects if not n.startswith('Sculpt_') and ('Crag' in n or 'Vault' in n))
    assert len(dst.objects)==expected,[obj.name for obj in dst.objects]
    for obj in dst.objects:
        bpy.context.collection.objects.link(obj)
        export(obj,out)
