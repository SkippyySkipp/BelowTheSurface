"""Distant assemblies for 65, 66, 67 and 40. Blender 5.3.

Each assembly retains the source colour, finish, lantern bake and UV seams.
Only visible beyond 72 m. The full kit owns every interaction and collider.
"""
import math
import os
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
OUT = Path(os.environ.get('BTS_VAULT_OUT', HERE.parents[1] / 'Assets/BelowTheSurface/Resources/Haven'))


def reduce_piece(mesh, trim, key):
    # Discard tiny *whole* fittings, never clip through curved surfaces.
    # Keep fine rigging that contributes to the skyline.
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.verts.index_update()
    small = []
    highlights = set()
    for start in bm.verts:
        if start.tag:
            continue
        start.tag = True
        group = [start]
        for point in group:
            for edge in point.link_edges:
                other = edge.other_vert(point)
                if not other.tag:
                    other.tag = True
                    group.append(other)
        extent = sorted(max(a) - min(a) for a in zip(*(v.co[:] for v in group)))
        # The Fresnel beacon, lights on the corner piles and four platform
        # lamps still read at this distance even though their cages are small.
        x, y, z = map(abs, start.co)
        bulb = 1.06 < z < 1.72 and (
            (key == 'StillwaterPontoon' and x > 2.31 and y > 2.31)
            or (key == 'StillwaterSail' and 1.25 < x < 1.688 and .64 < y < 1.12)
            or (key == 'KestrelDeck' and x > 6.52 and y > 6.52))
        if (bulb and .17 < extent[-1] < .46) or key == 'KestrelGauge' or (
                key == 'KestrelMast' and start.co.z > 14.45 and extent[-1] < .46):
            highlights.update(v.index for v in group)
            small.extend(group)
            continue
        if extent[-1] < (.46 if trim else .18) or (extent[-1] < 1.9 and extent[-2] < .067):
            small.extend(group)
    insert = None
    if highlights:
        # Keep the lamp components away from the edge collapse pass. Merge
        # them again afterwards so they do not add draw calls.
        insert = mesh.copy()
        other = bm.copy()
        other.verts.index_update()
        bmesh.ops.delete(other, geom=[v for v in other.verts if v.index not in highlights], context='VERTS')
        other.to_mesh(insert)
        other.free()
        insert.update()
        print('HIGHLIGHTS', key, len(insert.polygons), flush=True)
        assert len(insert.vertices) == len(highlights)
    if small:
        bmesh.ops.delete(bm, geom=small, context='VERTS')
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    return mesh, insert


def build_horizon():
    OUT.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    sources = {}
    for kit in ('Stillwater', 'Chartroom', 'Kestrel', 'Foxglove'):
        with bpy.data.libraries.load(str(HERE / (kit + '.blend'))) as (data, load):
            load.objects = [n for n in data.objects if n.endswith(('Solid', 'Trim'))]
        for ob in load.objects:
            sources[ob.name[6:]] = ob.data
    material = bpy.data.materials['Harbor']
    cache = {}
    layers = [[], []]
    inserts = [[], []]
    count = 0

    def place(key, p=(0, 0, 0), yaw=0, slope=0, height=1):
        nonlocal count
        transform = (Matrix.Translation(p) @ Matrix.Rotation(math.radians(-yaw), 4, 'Z')
                     @ Matrix.Rotation(math.radians(slope), 4, 'X') @ Matrix.Diagonal((1, 1, height, 1)))
        for i, suffix in enumerate(('Solid', 'Trim')):
            name = key + suffix
            original = sources[name]
            count += len(original.polygons)
            if name not in cache:
                cache[name] = reduce_piece(original.copy(), i == 1, key)
            for reduced, destination in zip(cache[name], (layers[i], inserts[i])):
                if reduced is None or not reduced.polygons:
                    continue
                obj = bpy.data.objects.new(name, reduced.copy())
                scene.collection.objects.link(obj)
                obj.data.materials.clear()
                obj.data.materials.append(material)
                for face in obj.data.polygons:
                    face.material_index = 0
                obj.data.transform(transform)
                destination.append(obj)

    def export(tag, offset):
        nonlocal count
        key = 'MarineHorizon' + tag
        groups = []
        for i, parts in enumerate(layers):
            bpy.ops.object.select_all(action='DESELECT')
            for part in parts:
                part.select_set(True)
            ob = parts[0]
            bpy.context.view_layer.objects.active = ob
            if len(parts) > 1:
                bpy.ops.object.join()
            ob.name = ob.data.name = key + ('Trim' if i else 'Solid')
            total = len(ob.data.polygons)
            if total > 1800:
                # Preserve planar borders and the curvature of the larger forms.
                modifier = ob.modifiers.new('Horizon relief', 'DECIMATE')
                modifier.ratio = max(1800 / total, .21 if i else .47)
                modifier.use_collapse_triangulate = True
                bpy.ops.object.modifier_apply(modifier=modifier.name)
            if inserts[i]:
                for extra in inserts[i]:
                    extra.select_set(True)
                bpy.ops.object.join()
                inserts[i].clear()
            mesh = ob.data
            assert len(mesh.uv_layers) == 3 and mesh.color_attributes.get('Cove')
            assert not mesh.validate(verbose=True)
            assert all(p.area > 0 and math.isfinite(p.area) for p in mesh.polygons)
            assert all(.98 < v.normal.length < 1.02 for v in mesh.vertices)
            groups.append(ob)
            parts.clear()
        bpy.ops.object.select_all(action='DESELECT')
        for ob in groups:
            ob.select_set(True)
        bpy.context.view_layer.objects.active = groups[0]
        bpy.ops.export_scene.fbx(filepath=str(OUT / (key + '.fbx')), use_selection=True,
            bake_anim=False, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
            axis_forward='-Z', axis_up='Y', use_triangles=True, mesh_smooth_type='OFF', path_mode='STRIP')
        print('HORIZON', tag, count, 'to', sum(len(g.data.polygons) for g in groups), flush=True)
        count = 0
        for ob in groups:
            ob.location = offset

    # Local axes in Blender are east, north, up. Match QuayView and Charter.Hall.
    for x, y in ((0, 0), (0, 9), (-9, 0), (9, 0)):
        place('StillwaterPontoon', (x, y, 0))
    for side in (-1, 1):
        x = 9 * side
        place('StillwaterSpan', (.5*x, 0, 0), yaw=90)
        place('StillwaterSail', (x, .26, 0))
        place('StillwaterKeeper', (x, .317, 0))
        place('StillwaterHelmet', (x, .317, 1.47))
    for y in (4.5, 13.5):
        place('StillwaterSpan', (0, y, 0))
    for d in (1.49, 4.49):
        p = Vector((0, -3, 0)) + Matrix.Rotation(math.radians(26), 3, 'X') @ Vector((0, -d, 0))
        place('StillwaterSpan', p, slope=26)
    place('StillwaterTower', (0, 9, 0))
    for shell in ('Deck', 'Rotunda'):
        place('Chartroom' + shell, (0, 19.48, 0))
    export('Quay', (0, 0, 0))

    place('FoxgloveHull')
    place('FoxgloveHatch', (.638, .356, 1.452))
    export('Visitor', (13.67, 0, -.70))

    # Upper sections below the waterline hide the change to seabed-adjusted legs.
    place('KestrelDeck')
    for side in (-1, 1):
        for end in (-1, 1):
            place('KestrelLeg', (5*side, 5*end, 0), height=2.6)
        place('KestrelLadder', (3.6*side, -7.25, 0))
        place('KestrelPump', (4*side, -3.6, -9))
        place('KestrelTruss', (5*side, 0, -.52), yaw=90)
        place('KestrelTruss', (0, 5*side, -.52))
    place('KestrelMast', (3.6, -2.38, 0))
    place('KestrelCab', (0, 3.6, 0))
    place('KestrelGauge', (2, 4.6, 5.19))
    export('Rig', (34, 0, 5))
    for ob in scene.objects:
        ob.select_set(True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
        if image.source == 'FILE' and image.filepath:
            image.filepath = '//' + os.path.relpath(bpy.path.abspath(image.filepath), HERE).replace('\\', '/')
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE / 'Horizon.blend'), compress=True, relative_remap=False)


if __name__ == '__main__':
    build_horizon()
