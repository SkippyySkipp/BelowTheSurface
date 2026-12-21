"""Run in Blender background mode. Profiles run from buried root to crown."""
import bpy
import bmesh
import math
import random
from pathlib import Path
from math import sin, cos, tau
from mathutils import Vector, Euler

source = Path(__file__).resolve().parent
dest = source.parents[1] / 'Assets/BelowTheSurface/Resources/Seafloor'
dest.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
# Each strip encodes root occlusion, growth bands, rim highlights and emission.
palette = [
    ((26,55,70), (105,155,151), (190,205,163)),
    ((118,31,64), (245,86,59), (255,214,117)),
    ((49,25,106), (167,70,202), (79,255,220)),
    ((22,36,79), (32,127,173), (115,255,238))]
size = 512
atlas = bpy.data.images.new('Tidal glaze', width=size, height=size, alpha=True)
pixels = []
for y in range(size):
    v = y / (size - 1)
    for x in range(size):
        band = x // 128
        u = (x % 128) / 128 * tau
        base, mid, rim = palette[band]
        vein = sin(17*u + sin(9*v)) * .035 + .04*cos(7*u)
        rings = .05 * sin(52*v + 2*sin(3*u)) + .025*cos(117*v + sin(12*u))
        edge = min(1,max(0,(v-.68+vein)*4))
        for a,b,c in zip(base,mid,rim):
            color = a+(b-a)*min(1,v*1.65)
            color += (c-color)*edge
            pixels.append(min(1,(color/255 * (1+vein+rings))**2.2))
        pixels.append(edge**3 if band >= 2 else 0)
atlas.pixels.foreach_set(pixels)
atlas.alpha_mode = 'CHANNEL_PACKED'
atlas.filepath_raw = str(dest/'Glaze.png')
atlas.file_format = 'PNG'
atlas.save()
material = bpy.data.materials.new('Tidal glaze')
material.use_nodes = True
tex = material.node_tree.nodes.new('ShaderNodeTexImage')
tex.image = atlas
material.node_tree.links.new(tex.outputs[0],material.node_tree.nodes.get('Principled BSDF').inputs[0])

profiles = [
    [(-.4,.64),(.05,1),(.38,.95),(.46,.79),(.51,.85),(.83,.72),(.96,.53),(1,.32)],
    [(-.24,.17),(.36,.15),(.62,.25),(.8,.64),(.95,1),(1,.99),(.96,.79),(.88,.42),(.84,.12)],
    [(-.22,.65),(.24,.92),(.69,.81),(.93,1),(1,.94),(.98,.68),(.85,.56),(.48,.36)],
    [(-.15,.48),(.24,.31),(.61,.23),(.7,.65),(.82,1),(.96,.69),(1,.24)]]
for kind,name in enumerate(['Strata','Rose','Flute','Beacon']):
    for lod in range(2):
        rng = random.Random(910+kind)
        vertices, faces, coords = [], [], []
        count = [1,6,5,8][kind]
        sides = [11,18,10,8][kind] if not lod else [7,9,6,5][kind]
        for part in range(count):
            angle = part*2.4
            spread = 0 if not part else [.0,.28,.34,.39][kind]
            height = 1 if not part else rng.uniform(.42,.93)
            radius = [.95,.42,.19,.088][kind]*height
            tilt = Euler((0,0 if not part else rng.uniform(.12,.5),angle)).to_matrix()
            profile = profiles[kind]
            start = len(vertices)
            for j,(z,r) in enumerate(profile):
                for i in range(sides):
                    a = tau*i/sides
                    scallop = sin(5*a+part)
                    width = radius*r*(1+.105*sin(3*a+part)+.06*scallop)
                    lift = .045*r*scallop if kind == 1 else .022*sin(a*3+j)
                    p = Vector((width*cos(a)+.09*z*z, width*sin(a),height*(z+lift)))
                    vertices.append(tilt @ p + Vector((spread*cos(angle),spread*sin(angle),0)))
                    if not j: continue
                    lo = start+(j-1)*sides
                    k = (i+1)%sides
                    faces.append((lo+i,lo+k,lo+k+sides,lo+i+sides))
                    def uv(col,row):
                        t = row/(len(profile)-1)
                        if kind in (1,2) and row >= 4:
                            t = 1-(row-4)*.27
                        return ((kind+.045+.91*col/sides)/4,.025+.95*t)
                    coords.append([uv(i,j-1),uv(i+1,j-1),uv(i+1,j),uv(i,j)])
            for end in (0,1):
                ring = start+end*(len(profile)-1)*sides
                order = list(range(sides))[::1 if end else -1]
                faces.append(tuple(ring+i for i in order))
                v = .91 if end and kind in (0,3) else .08
                coords.append([((kind+.5+.36*cos(tau*i/sides))/4,v+.05*sin(tau*i/sides)) for i in order])
        mesh = bpy.data.meshes.new(name+str(lod))
        mesh.from_pydata(vertices,[],faces)
        assert not mesh.validate()
        layer = mesh.uv_layers.new()
        for face,uvs in zip(mesh.polygons,coords):
            for loop,uv in zip(face.loop_indices,uvs):
                layer.data[loop].uv = uv
        bm = bmesh.new()
        bm.from_mesh(mesh)
        assert all(e.is_manifold for e in bm.edges)
        bm.free()
        obj = bpy.data.objects.new('GEO-'+mesh.name,mesh)
        bpy.context.collection.objects.link(obj)
        obj.data.materials.append(material)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.export_scene.fbx(filepath=str(dest/(mesh.name+'.fbx')),use_selection=True,
            bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
            bake_space_transform=True,axis_forward='-Z',axis_up='Y',use_triangles=True)
        obj.location = (kind*2.5,lod*2.5,0)
bpy.ops.wm.save_as_mainfile(filepath=str(source/'Garden.blend'))
