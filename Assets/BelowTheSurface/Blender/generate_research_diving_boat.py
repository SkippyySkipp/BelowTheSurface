"""Generate the BelowTheSurface stylized research and diving boat.

Run inside Blender 4.3+ from the Scripting workspace, or with:
  blender --python generate_research_diving_boat.py

The script creates only one editable model and exports:
  Assets/BelowTheSurface/Models/Boats/ResearchDivingBoat.blend
  Assets/BelowTheSurface/Models/Boats/ResearchDivingBoat.fbx

Dimensions are metres. Blender's Z-up scene is exported using Unity-friendly
FBX axes (-Z forward, Y up).
"""

from pathlib import Path
import math

import bpy
from mathutils import Vector


SCRIPT_PATH = Path(__file__).resolve()
OUTPUT_DIR = SCRIPT_PATH.parent.parent / "Models" / "Boats"
OUTPUT_DIR.mkdir(parents=True, exist_ok=True)

BLEND_PATH = OUTPUT_DIR / "ResearchDivingBoat.blend"
FBX_PATH = OUTPUT_DIR / "ResearchDivingBoat.fbx"

PALETTE = {
    "Hull_DeepTeal": ((0.012, 0.065, 0.16, 1.0), 0.32, 0.12),
    "Hull_Coral": ((0.015, 0.58, 0.68, 1.0), 0.36, 0.0),
    "Deck_Sand": ((0.70, 0.76, 0.72, 1.0), 0.70, 0.0),
    "Cabin_Ivory": ((0.84, 0.90, 0.88, 1.0), 0.48, 0.0),
    "Interior_Warm": ((0.48, 0.39, 0.27, 1.0), 0.66, 0.0),
    "Floor_Seafoam": ((0.035, 0.26, 0.29, 1.0), 0.58, 0.0),
    "Window_Ocean": ((0.008, 0.11, 0.22, 1.0), 0.14, 0.18),
    "Metal_Dark": ((0.035, 0.055, 0.064, 1.0), 0.34, 0.72),
    "Metal_Light": ((0.35, 0.43, 0.44, 1.0), 0.31, 0.68),
    "Safety_Orange": ((1.0, 0.20, 0.025, 1.0), 0.48, 0.0),
    "Equipment_Yellow": ((0.96, 0.34, 0.035, 1.0), 0.45, 0.0),
    "Tank_Green": ((0.045, 0.31, 0.22, 1.0), 0.42, 0.2),
    "Fabric_Navy": ((0.025, 0.065, 0.11, 1.0), 0.86, 0.0),
    "Wood": ((0.31, 0.16, 0.07, 1.0), 0.74, 0.0),
    "Light_Warm": ((1.0, 0.56, 0.18, 1.0), 0.32, 0.0),
    "Nav_Red": ((0.8, 0.01, 0.01, 1.0), 0.25, 0.0),
    "Nav_Green": ((0.01, 0.75, 0.18, 1.0), 0.25, 0.0),
}


def prepare_scene():
    """Use the current scene, removing only the factory-startup objects."""
    scene = bpy.context.scene
    scene.name = "ResearchDivingBoat_Scene"
    for obj in list(scene.objects):
        bpy.data.objects.remove(obj, do_unlink=True)

    generated_collection_prefixes = (
        "BTS_Research_Diving_Boat",
        "01_Hull",
        "02_Decks",
        "03_Main_Deck_Rooms",
        "04_Captain_Cabin",
        "05_Railings_And_Stairs",
        "06_Diving_Platform_And_Gear",
        "07_Furniture_And_Equipment",
        "08_Navigation_And_Mast",
        "09_Lights",
        "10_Player_Space_Guides",
    )
    for collection in list(bpy.data.collections):
        if collection.name.startswith(generated_collection_prefixes):
            bpy.data.collections.remove(collection, do_unlink=True)

    # Rerunning the generator should not retain hidden orphan meshes or suffix
    # clean names with .001. Materials are intentionally reused by name.
    for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.lights, bpy.data.texts):
        for block in list(datablocks):
            if block.users == 0:
                datablocks.remove(block)

    scene.unit_settings.system = "METRIC"
    scene.unit_settings.length_unit = "METERS"
    scene.unit_settings.scale_length = 1.0
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.world.color = (0.035, 0.055, 0.07)
    return scene


def make_collection(name, parent):
    collection = bpy.data.collections.new(name)
    parent.children.link(collection)
    return collection


def move_to_collection(obj, collection):
    for owner in list(obj.users_collection):
        owner.objects.unlink(obj)
    collection.objects.link(obj)
    return obj


def make_material(name, emission_strength=0.0):
    existing = bpy.data.materials.get(name)
    if existing:
        color, roughness, metallic = PALETTE[name]
        existing.diffuse_color = color
        if emission_strength > 0.0 and existing.use_nodes:
            bsdf = existing.node_tree.nodes.get("Principled BSDF")
            emission_input = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
            if emission_input:
                emission_input.default_value = color
            strength_input = bsdf.inputs.get("Emission Strength")
            if strength_input:
                strength_input.default_value = emission_strength
        if existing.use_nodes:
            bsdf = existing.node_tree.nodes.get("Principled BSDF")
            bsdf.inputs["Base Color"].default_value = color
            bsdf.inputs["Roughness"].default_value = roughness
            bsdf.inputs["Metallic"].default_value = metallic
        return existing

    color, roughness, metallic = PALETTE[name]
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = color
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission_strength > 0.0:
        emission_input = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
        if emission_input:
            emission_input.default_value = color
        strength_input = bsdf.inputs.get("Emission Strength")
        if strength_input:
            strength_input.default_value = emission_strength
    return mat


def assign(obj, material_name, emission_strength=0.0):
    obj.data.materials.append(make_material(material_name, emission_strength))
    return obj


def box(name, location, dimensions, material_name, collection, bevel=0.05, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(location=location, rotation=rotation)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.dimensions = dimensions
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0:
        modifier = obj.modifiers.new("Edge_Softness", "BEVEL")
        modifier.width = min(bevel, min(dimensions) * 0.22)
        modifier.segments = 2
    return assign(obj, material_name)


def cylinder(name, location, radius, depth, material_name, collection, vertices=12, rotation=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=location, rotation=rotation)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    if bevel > 0:
        modifier = obj.modifiers.new("Edge_Softness", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
    return assign(obj, material_name)


def sphere(name, location, radius, material_name, collection, scale=(1, 1, 1), subdivisions=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, radius=radius, location=location)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    return assign(obj, material_name)


def beam(name, start, end, radius, material_name, collection, vertices=8):
    start = Vector(start)
    end = Vector(end)
    delta = end - start
    obj = cylinder(name, (start + end) * 0.5, radius, delta.length, material_name, collection, vertices)
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(delta.normalized())
    return obj


def mesh_object(name, vertices, faces, material_name, collection, bevel=0.0, smooth=False):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    assign(obj, material_name)
    if smooth:
        for polygon in mesh.polygons:
            polygon.use_smooth = True
    if bevel > 0:
        modifier = obj.modifiers.new("Edge_Softness", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
    return obj


def create_curved_hull(collection):
    # A faceted, rounded V-hull. The extra forward stations create a true
    # pointed bow instead of a tapered rectangular box.
    stations = [
        (-7.10, 2.10, 0.62),
        (-6.35, 2.28, 0.64),
        (-5.00, 2.42, 0.67),
        (-3.20, 2.49, 0.70),
        (-1.20, 2.50, 0.73),
        (0.80, 2.46, 0.77),
        (2.70, 2.32, 0.84),
        (4.35, 2.05, 0.95),
        (5.65, 1.62, 1.10),
        (6.60, 1.05, 1.28),
        (7.20, 0.48, 1.46),
        (7.40, 0.09, 1.57),
    ]
    ring_factors = [
        (-1.00, 0.00),
        (-0.98, -0.48),
        (-0.82, -1.10),
        (-0.50, -1.58),
        (0.00, -1.82),
        (0.50, -1.58),
        (0.82, -1.10),
        (0.98, -0.48),
        (1.00, 0.00),
    ]
    vertices = []
    for y, half_width, sheer in stations:
        depth_scale = 0.82 + 0.18 * min(1.0, half_width / 2.1)
        for width_factor, depth in ring_factors:
            vertices.append((width_factor * half_width, y, sheer + depth * depth_scale))

    ring_size = len(ring_factors)
    faces = []
    for station in range(len(stations) - 1):
        a = station * ring_size
        b = (station + 1) * ring_size
        for index in range(ring_size - 1):
            faces.append((a + index, b + index, b + index + 1, a + index + 1))
    faces.append(tuple(range(ring_size - 1, -1, -1)))
    final = (len(stations) - 1) * ring_size
    faces.append(tuple(final + index for index in range(ring_size)))

    hull = mesh_object("Hull_Curved_Pointed", vertices, faces, "Hull_DeepTeal", collection, 0.045, True)
    hull["BTS_Part"] = "Hull"

    # Coral chine stripe follows the hull's readable silhouette.
    port = [(2.10, -7.05, 0.18), (2.42, -4.9, 0.22), (2.49, -1.1, 0.27), (2.30, 2.7, 0.38), (1.58, 5.65, 0.74), (0.11, 7.35, 1.43)]
    starboard = [(-x, y, z) for x, y, z in port]
    for side_name, points in (("Starboard", port), ("Port", starboard)):
        for index, (a, b) in enumerate(zip(points, points[1:])):
            beam(f"Hull_Coral_Stripe_{side_name}_{index:02d}", a, b, 0.075, "Hull_Coral", collection, 8)
    return hull


def create_deck(collection):
    outline = [
        (-2.02, -6.92), (-2.30, -5.4), (-2.38, -3.0), (-2.38, 0.0),
        (-2.25, 2.8), (-1.92, 4.8), (-1.42, 6.0), (-0.72, 6.85),
        (0.0, 7.18), (0.72, 6.85), (1.42, 6.0), (1.92, 4.8),
        (2.25, 2.8), (2.38, 0.0), (2.38, -3.0), (2.30, -5.4), (2.02, -6.92),
    ]
    bottom_z, top_z = 0.62, 0.76
    vertices = [(x, y, bottom_z) for x, y in outline] + [(x, y, top_z) for x, y in outline]
    count = len(outline)
    faces = [tuple(range(count - 1, -1, -1)), tuple(count + i for i in range(count))]
    for i in range(count):
        nxt = (i + 1) % count
        faces.append((i, nxt, count + nxt, count + i))
    return mesh_object("Main_Deck_Walkable", vertices, faces, "Deck_Sand", collection, 0.035)


def add_side_windows(side, y_values, base_z, wall_x, collection):
    for index, y in enumerate(y_values):
        pane = box(
            f"Lower_Window_{'Starboard' if side > 0 else 'Port'}_{index + 1}",
            (side * (wall_x + 0.008), y, base_z + 1.38),
            (0.028, 0.72, 0.62),
            "Window_Ocean",
            collection,
            0.018,
        )
        pane["BTS_Window"] = True


def create_lower_rooms(collection, props_collection, lights_collection):
    # The main house is deliberately forward-set and narrower than the hull.
    # This creates a wide, uninterrupted working deck and 0.68 m side passages.
    wall_x = 1.70
    aft_y, front_y = 0.85, 5.55
    floor_z, ceiling_z = 0.78, 2.72
    height = ceiling_z - floor_z

    box("Lower_Rooms_Floor", (0, 3.20, floor_z + 0.035), (3.25, 4.55, 0.07), "Floor_Seafoam", collection, 0.02)
    # Roof panels surround the interior stairwell instead of sealing it off.
    box("Lower_Rooms_Roof_Port", (-1.22, 3.20, ceiling_z), (1.28, 5.05, 0.16), "Cabin_Ivory", collection, 0.10)
    box("Lower_Rooms_Roof_Starboard", (1.22, 3.20, ceiling_z), (1.28, 5.05, 0.16), "Cabin_Ivory", collection, 0.10)
    box("Lower_Rooms_Roof_Aft", (0, 1.47, ceiling_z), (1.16, 1.60, 0.16), "Cabin_Ivory", collection, 0.08)
    box("Lower_Rooms_Roof_Forward", (0, 4.38, ceiling_z), (1.16, 2.70, 0.16), "Cabin_Ivory", collection, 0.08)

    # Side walls are built from sills, lintels and posts, leaving true window openings.
    for side in (-1, 1):
        x = side * wall_x
        box(f"Lower_Side_Sill_{side}", (x, 3.20, 1.08), (0.12, 4.70, 0.60), "Cabin_Ivory", collection, 0.040)
        box(f"Lower_Side_Lintel_{side}", (x, 3.20, 2.58), (0.12, 4.70, 0.28), "Cabin_Ivory", collection, 0.035)
        for index, y in enumerate((aft_y, 1.78, 2.72, 3.66, 4.60, front_y)):
            box(f"Lower_Side_Post_{side}_{index}", (x, y, 1.83), (0.12, 0.18, 1.22), "Cabin_Ivory", collection, 0.028)
        add_side_windows(side, (1.32, 2.25, 3.19, 4.13, 5.07), floor_z, wall_x, collection)

    # The aft entrance opens directly onto the work deck.
    door_width = 1.10
    segment = (wall_x * 2 - door_width) * 0.5
    for side in (-1, 1):
        x = side * (door_width * 0.5 + segment * 0.5)
        box(f"Lower_Aft_Wall_{side}", (x, aft_y, floor_z + height * 0.5), (segment, 0.12, height), "Cabin_Ivory", collection, 0.035)
    box("Lower_Aft_Door_Header", (0, aft_y, 2.64), (door_width, 0.12, 0.16), "Cabin_Ivory", collection, 0.025)
    box("Lower_Aft_Door_Frame_Port", (-0.59, aft_y - 0.02, 1.70), (0.08, 0.12, 1.76), "Metal_Dark", collection, 0.018)
    box("Lower_Aft_Door_Frame_Starboard", (0.59, aft_y - 0.02, 1.70), (0.08, 0.12, 1.76), "Metal_Dark", collection, 0.018)

    # Sloped forward glazing makes the profile read as a modern vessel rather
    # than two boxes stacked on the hull.
    front_segments = [(-1.43, 0.48), (-0.72, 0.16), (0.0, 0.16), (0.72, 0.16), (1.43, 0.48)]
    box("Lower_Front_Sill", (0, front_y, 1.08), (3.40, 0.12, 0.60), "Cabin_Ivory", collection, 0.035)
    box("Lower_Front_Lintel", (0, front_y - 0.06, 2.58), (3.40, 0.12, 0.28), "Cabin_Ivory", collection, 0.035)
    for index, (x, width) in enumerate(front_segments):
        box(f"Lower_Front_Post_{index}", (x, front_y - 0.02, 1.83), (width, 0.12, 1.22), "Cabin_Ivory", collection, 0.025, (math.radians(-7), 0, 0))
    for index, x in enumerate((-1.04, 0.0, 1.04)):
        box(f"Lower_Front_Window_{index}", (x, front_y + 0.030, 2.05), (0.74, 0.028, 0.70), "Window_Ocean", collection, 0.018, (math.radians(-7), 0, 0))

    # Equipment room aft, sleeping quarters forward, joined by a real doorway.
    partition_y = 3.05
    doorway_x = 0.56
    box("Interior_Partition_Port", (-0.92, partition_y, 1.75), (1.56, 0.10, 1.94), "Interior_Warm", collection, 0.025)
    box("Interior_Partition_Starboard", (1.37, partition_y, 1.75), (0.66, 0.10, 1.94), "Interior_Warm", collection, 0.025)
    box("Interior_Partition_Header", (doorway_x, partition_y, 2.60), (0.96, 0.10, 0.24), "Interior_Warm", collection, 0.02)

    # Equipment room furniture and diving equipment.
    box("Equipment_Workbench", (-1.20, 1.86, 1.12), (0.62, 1.45, 0.68), "Wood", props_collection, 0.05)
    box("Equipment_Wall_Cabinet", (-1.54, 1.86, 2.06), (0.22, 1.35, 0.56), "Equipment_Yellow", props_collection, 0.04)
    box("Equipment_Center_Crate", (-0.52, 2.48, 1.05), (0.66, 0.58, 0.48), "Equipment_Yellow", props_collection, 0.05)
    for index in range(4):
        cylinder(f"Equipment_Dive_Tank_{index + 1}", (1.24, 1.25 + index * 0.37, 1.38), 0.13, 1.08, "Tank_Green", props_collection, 10, (math.pi / 2, 0, 0), 0.025)
    beam("Tank_Rack_Lower", (1.02, 1.05, 1.00), (1.02, 2.55, 1.00), 0.035, "Metal_Dark", props_collection)
    beam("Tank_Rack_Upper", (1.02, 1.05, 1.72), (1.02, 2.55, 1.72), 0.035, "Metal_Dark", props_collection)

    # Sleeping quarters: four berths, personal lockers and a small table.
    for side in (-1, 1):
        x = side * 1.18
        for level, z in enumerate((1.08, 1.82)):
            box(f"Bunk_Frame_{side}_{level}", (x, 4.02, z), (0.66, 1.55, 0.12), "Metal_Dark", props_collection, 0.025)
            box(f"Bunk_Mattress_{side}_{level}", (x, 4.02, z + 0.09), (0.58, 1.43, 0.12), "Fabric_Navy", props_collection, 0.04)
    box("Sleeping_Lockers", (0, 5.34, 1.42), (0.86, 0.26, 1.20), "Equipment_Yellow", props_collection, 0.045)
    box("Sleeping_Table", (0, 4.12, 1.02), (0.64, 0.50, 0.10), "Wood", props_collection, 0.035)
    cylinder("Sleeping_Table_Pedestal", (0, 4.12, 0.91), 0.05, 0.32, "Metal_Dark", props_collection, 8)

    for index, y in enumerate((1.85, 4.15)):
        lamp = cylinder(f"Interior_Ceiling_Light_{index}", (0, y, 2.60), 0.20, 0.06, "Light_Warm", lights_collection, 16)
        lamp.data.materials.clear()
        assign(lamp, "Light_Warm", 3.0)


def create_upper_captain_cabin(collection, props_collection, lights_collection):
    # Low modern pilothouse: large glass area, short overhangs and no tall box stack.
    floor_z, ceiling_z = 2.82, 4.58
    half_width = 1.42
    aft_y, front_y = 2.95, 5.30
    # Three floor pieces leave a genuine 1.1 x 0.8 m stairwell opening.
    box("Upper_Deck_Walkable_Port", (-1.22, 3.88, floor_z), (1.34, 3.18, 0.16), "Deck_Sand", collection, 0.065)
    box("Upper_Deck_Walkable_Starboard", (1.22, 3.88, floor_z), (1.34, 3.18, 0.16), "Deck_Sand", collection, 0.065)
    box("Upper_Deck_Walkable_Forward", (0, 4.26, floor_z), (1.10, 2.42, 0.16), "Deck_Sand", collection, 0.055)
    box("Captain_Cabin_Floor", (0, 4.12, floor_z + 0.09), (2.72, 2.18, 0.08), "Floor_Seafoam", collection, 0.02)
    box("Captain_Cabin_Roof", (0, 4.12, ceiling_z), (3.25, 2.78, 0.18), "Cabin_Ivory", collection, 0.13)

    # Side walls are mostly glass, framed by structural posts.
    for side in (-1, 1):
        x = side * half_width
        box(f"Captain_Side_Sill_{side}", (x, 4.12, 3.14), (0.11, 2.35, 0.54), "Cabin_Ivory", collection, 0.03)
        box(f"Captain_Side_Lintel_{side}", (x, 4.12, 4.40), (0.11, 2.35, 0.30), "Cabin_Ivory", collection, 0.03)
        for index, y in enumerate((aft_y, 3.73, 4.51, front_y)):
            box(f"Captain_Side_Post_{side}_{index}", (x, y, 3.79), (0.11, 0.15, 1.00), "Cabin_Ivory", collection, 0.022, (math.radians(-3), 0, 0))
        for index, y in enumerate((3.34, 4.12, 4.90)):
            box(f"Captain_Side_Window_{side}_{index}", (side * (half_width + 0.006), y, 3.82), (0.026, 0.62, 0.80), "Window_Ocean", collection, 0.018, (math.radians(-3), 0, 0))

    # Angled forward windshield gives the bridge a purposeful silhouette.
    box("Captain_Front_Sill", (0, front_y, 3.14), (2.84, 0.11, 0.54), "Cabin_Ivory", collection, 0.03)
    box("Captain_Front_Lintel", (0, front_y - 0.10, 4.40), (2.84, 0.11, 0.30), "Cabin_Ivory", collection, 0.03)
    for x in (-1.36, -0.46, 0.46, 1.36):
        box("Captain_Front_Post", (x, front_y - 0.06, 3.80), (0.11, 0.12, 1.02), "Cabin_Ivory", collection, 0.02, (math.radians(-12), 0, 0))
    for index, x in enumerate((-0.91, 0.0, 0.91)):
        box(f"Captain_Windshield_{index}", (x, front_y - 0.005, 3.83), (0.72, 0.028, 0.82), "Window_Ocean", collection, 0.018, (math.radians(-12), 0, 0))

    # Aft wall keeps the doorway fully open.
    door_width = 0.92
    segment = (half_width * 2 - door_width) * 0.5
    for side in (-1, 1):
        x = side * (door_width * 0.5 + segment * 0.5)
        box(f"Captain_Aft_Wall_{side}", (x, aft_y, 3.70), (segment, 0.11, ceiling_z - floor_z), "Cabin_Ivory", collection, 0.03)
    box("Captain_Aft_Door_Header", (0, aft_y, 4.48), (door_width, 0.11, 0.20), "Cabin_Ivory", collection, 0.02)

    # Navigation equipment and captain's furniture.
    box("Helm_Console", (0, 4.83, 3.35), (2.15, 0.48, 0.70), "Metal_Dark", props_collection, 0.07, (math.radians(-8), 0, 0))
    for index, x in enumerate((-0.72, 0.0, 0.72)):
        box(f"Navigation_Display_{index}", (x, 4.57, 3.70), (0.45, 0.04, 0.28), "Window_Ocean", props_collection, 0.025, (math.radians(12), 0, 0))
    cylinder("Helm_Wheel", (0, 4.55, 3.54), 0.26, 0.055, "Metal_Light", props_collection, 12, (math.pi / 2, 0, 0))
    cylinder("Captain_Chair_Base", (0, 3.85, 3.10), 0.23, 0.10, "Metal_Dark", props_collection, 10)
    cylinder("Captain_Chair_Stem", (0, 3.85, 3.31), 0.055, 0.38, "Metal_Dark", props_collection, 8)
    box("Captain_Chair_Seat", (0, 3.85, 3.50), (0.55, 0.52, 0.15), "Fabric_Navy", props_collection, 0.07)
    box("Captain_Chair_Back", (0, 4.10, 3.83), (0.55, 0.14, 0.66), "Fabric_Navy", props_collection, 0.08, (math.radians(-8), 0, 0))
    box("Chart_Table", (-0.98, 3.35, 3.28), (0.66, 0.55, 0.10), "Wood", props_collection, 0.04)
    cylinder("Chart_Table_Leg", (-0.98, 3.35, 3.08), 0.05, 0.40, "Metal_Dark", props_collection, 8)
    lamp = cylinder("Captain_Cabin_Light", (0, 4.12, 4.46), 0.22, 0.06, "Light_Warm", lights_collection, 16)
    lamp.data.materials.clear()
    assign(lamp, "Light_Warm", 3.0)


def create_stairs(collection):
    # The stairs now rise through the center of the aft entrance and an open
    # stairwell in the upper deck. They are fully inside the cabin footprint,
    # protected from the sea and usable by a player without clipping railings.
    step_count = 10
    for index in range(step_count):
        t = index / (step_count - 1)
        y = 0.92 + t * 1.66
        z = 0.86 + t * 1.86
        box(f"Upper_Deck_Stair_{index + 1:02d}", (0, y, z), (0.82, 0.32, 0.15), "Metal_Light", collection, 0.025)
    box("Upper_Deck_Stair_Landing", (0, 2.78, 2.76), (1.05, 0.48, 0.15), "Metal_Light", collection, 0.035)
    beam("Stair_Port_Stringer", (-0.43, 0.80, 1.02), (-0.43, 2.66, 2.91), 0.045, "Metal_Dark", collection)
    beam("Stair_Starboard_Stringer", (0.43, 0.80, 1.02), (0.43, 2.66, 2.91), 0.045, "Metal_Dark", collection)
    beam("Stair_Port_Handrail", (-0.48, 0.84, 1.50), (-0.48, 2.62, 3.38), 0.035, "Metal_Light", collection)
    beam("Stair_Starboard_Handrail", (0.48, 0.84, 1.50), (0.48, 2.62, 3.38), 0.035, "Metal_Light", collection)
    for index in range(6):
        t = index / 5
        y = 0.86 + t * 1.78
        z = 1.04 + t * 1.86
        for side in (-1, 1):
            beam(f"Stair_Rail_Post_{side}_{index}", (side * 0.48, y, z), (side * 0.48, y, z + 0.58), 0.026, "Metal_Light", collection)


def railing_run(prefix, start, end, base_z, collection, post_spacing=1.15, height=0.78):
    start = Vector(start)
    end = Vector(end)
    distance = (end - start).length
    count = max(2, int(distance / post_spacing) + 1)
    points = []
    for index in range(count):
        t = index / (count - 1)
        point = start.lerp(end, t)
        points.append((point.x, point.y, base_z + height))
        beam(f"{prefix}_Post_{index:02d}", (point.x, point.y, base_z), (point.x, point.y, base_z + height), 0.028, "Metal_Light", collection)
    for index, (a, b) in enumerate(zip(points, points[1:])):
        beam(f"{prefix}_Top_{index:02d}", a, b, 0.032, "Metal_Light", collection)
        mid_a = (a[0], a[1], base_z + height * 0.48)
        mid_b = (b[0], b[1], base_z + height * 0.48)
        beam(f"{prefix}_Mid_{index:02d}", mid_a, mid_b, 0.022, "Metal_Light", collection)


def create_railings(collection):
    # Side rails preserve clear walkways and leave the stern platform opening unobstructed.
    railing_run("Main_Port_Aft", (-2.18, -6.55), (-2.34, -0.2), 0.78, collection)
    railing_run("Main_Starboard_Aft", (2.18, -6.55), (2.34, -0.2), 0.78, collection)
    railing_run("Main_Port_Bow", (-2.34, 0.0), (-1.38, 5.95), 0.84, collection)
    # Starboard rail begins beyond the upper-deck stair landing, so the stairs
    # and handrail never collide with the gunwale.
    railing_run("Main_Starboard_Bow", (2.12, 2.55), (1.38, 5.95), 0.84, collection)
    railing_run("Bow_Rail_Port", (-1.38, 5.95), (0, 7.02), 1.06, collection, 0.8)
    railing_run("Bow_Rail_Starboard", (0, 7.02), (1.38, 5.95), 1.06, collection, 0.8)
    railing_run("Upper_Port", (-1.82, 2.35), (-1.82, 5.12), 2.91, collection, 0.90)
    railing_run("Upper_Starboard", (1.82, 2.35), (1.82, 5.12), 2.91, collection, 0.90)
    railing_run("Upper_Aft_Port", (-1.82, 2.35), (-0.60, 2.35), 2.91, collection, 0.70)
    railing_run("Upper_Aft_Starboard", (0.60, 2.35), (1.82, 2.35), 2.91, collection, 0.70)


def create_diving_platform(collection):
    box("Rear_Diving_Platform", (0, -7.52, 0.46), (3.45, 1.02, 0.18), "Floor_Seafoam", collection, 0.08)
    for side in (-1, 1):
        beam(f"Platform_Support_{side}", (side * 1.35, -6.98, 0.25), (side * 1.35, -7.88, 0.25), 0.075, "Metal_Dark", collection)
        beam(f"Platform_Rail_{side}", (side * 1.62, -7.05, 0.56), (side * 1.62, -7.88, 1.22), 0.035, "Metal_Light", collection)
    # Central boarding ladder extends below the waterline.
    for side in (-1, 1):
        beam(f"Dive_Ladder_Rail_{side}", (side * 0.30, -8.05, 0.55), (side * 0.30, -8.05, -1.18), 0.038, "Metal_Light", collection)
    for index, z in enumerate((0.42, 0.08, -0.26, -0.60, -0.94)):
        beam(f"Dive_Ladder_Rung_{index + 1}", (-0.30, -8.05, z), (0.30, -8.05, z), 0.030, "Metal_Light", collection)


def create_deck_equipment(collection):
    # Storage stays against the sides, leaving a wide four-player work area.
    for index, (x, y, size) in enumerate(((-1.58, -4.75, (0.92, 1.05, 0.72)), (1.58, -4.65, (0.92, 1.35, 0.72)), (1.62, -2.80, (0.82, 0.92, 0.58)))):
        crate = box(f"Deck_Storage_{index + 1}", (x, y, 0.78 + size[2] * 0.5), size, "Equipment_Yellow", collection, 0.075)
        for offset in (-0.24, 0.24):
            beam(f"Storage_Band_{index}_{offset}", (x + offset, y - size[1] * 0.48, 1.08), (x + offset, y + size[1] * 0.48, 1.08), 0.022, "Metal_Dark", collection)

    # Compact articulated sampling crane on the port quarter.
    cylinder("Crane_Base", (-1.65, -2.60, 0.98), 0.24, 0.38, "Equipment_Yellow", collection, 12, bevel=0.035)
    beam("Crane_Upright", (-1.65, -2.60, 1.00), (-1.65, -2.60, 2.48), 0.11, "Equipment_Yellow", collection, 10)
    beam("Crane_Boom", (-1.65, -2.60, 2.35), (-1.10, -4.05, 2.86), 0.10, "Equipment_Yellow", collection, 10)
    beam("Crane_Brace", (-1.65, -2.60, 1.58), (-1.10, -4.05, 2.86), 0.055, "Metal_Dark", collection)
    beam("Crane_Cable", (-1.10, -4.05, 2.86), (-1.10, -4.05, 1.10), 0.014, "Metal_Dark", collection, 6)
    cylinder("Crane_Hook", (-1.10, -4.05, 1.02), 0.075, 0.05, "Safety_Orange", collection, 10, (math.pi / 2, 0, 0))

    # Deck wash station and spare cylinders support the diving role.
    box("Dive_Gear_Bench", (1.52, -1.42, 1.06), (0.72, 1.35, 0.58), "Floor_Seafoam", collection, 0.06)
    for index in range(4):
        cylinder(f"Deck_Dive_Tank_{index + 1}", (1.62, -1.88 + index * 0.32, 1.52), 0.13, 0.92, "Tank_Green", collection, 10, bevel=0.025)

    # Mooring hardware and safety rings.
    for x in (-1.65, 1.65):
        for y in (-6.25, 5.72):
            cylinder("Mooring_Bollard", (x, y, 0.95), 0.11, 0.38, "Metal_Dark", collection, 10)
            beam("Mooring_Crossbar", (x - 0.18, y, 1.08), (x + 0.18, y, 1.08), 0.055, "Metal_Dark", collection)
    for side in (-1, 1):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.25, minor_radius=0.065, major_segments=12, minor_segments=5, location=(side * 2.15, -1.0, 1.55), rotation=(math.pi / 2, 0, 0))
        ring = move_to_collection(bpy.context.object, collection)
        ring.name = f"Safety_Ring_{'Starboard' if side > 0 else 'Port'}"
        assign(ring, "Safety_Orange")


def create_mast_navigation(collection, lights_collection):
    beam("Radar_Mast", (0, 3.90, 4.68), (0, 3.90, 6.42), 0.060, "Metal_Dark", collection, 10)
    beam("Radar_Crossbar", (-0.55, 3.90, 5.72), (0.55, 3.90, 5.72), 0.042, "Metal_Dark", collection, 8)
    cylinder("Radar_Pedestal", (0, 3.90, 6.03), 0.12, 0.30, "Metal_Dark", collection, 10)
    box("Radar_Array", (0, 3.90, 6.20), (1.12, 0.13, 0.16), "Cabin_Ivory", collection, 0.07)
    sphere("GPS_Dome", (-0.68, 3.86, 4.93), 0.25, "Cabin_Ivory", collection, (1, 1, 0.72), 2)
    beam("Radio_Antenna", (0.58, 3.90, 4.84), (0.72, 3.90, 6.36), 0.016, "Metal_Dark", collection, 6)

    for name, location, material in (
        ("Navigation_Light_Port", (-0.57, 3.90, 5.78), "Nav_Red"),
        ("Navigation_Light_Starboard", (0.57, 3.90, 5.78), "Nav_Green"),
        ("Navigation_Light_White", (0, 3.90, 6.46), "Light_Warm"),
    ):
        lamp = sphere(name, location, 0.09, material, lights_collection, subdivisions=2)
        lamp.data.materials.clear()
        assign(lamp, material, 4.0)

    # Practical deck lamps mounted under the upper overhang.
    for side in (-1, 1):
        lamp = cylinder(f"Rear_Deck_Light_{side}", (side * 1.10, 0.98, 2.58), 0.14, 0.07, "Light_Warm", lights_collection, 12)
        lamp.data.materials.clear()
        assign(lamp, "Light_Warm", 3.0)


def add_player_scale_guides(collection):
    # Non-rendering empties help verify four-player circulation without adding geometry.
    positions = [(-0.8, -5.2, 0.80), (0.8, -5.2, 0.80), (-0.8, -3.7, 0.80), (0.8, -3.7, 0.80)]
    for index, position in enumerate(positions, 1):
        empty = bpy.data.objects.new(f"Player_Space_{index}", None)
        collection.objects.link(empty)
        empty.location = position
        empty.empty_display_type = "CIRCLE"
        empty.empty_display_size = 0.32
        empty.hide_render = True
        empty["BTS_PlayerSpace"] = True


def build_boat():
    scene = prepare_scene()
    root_collection = make_collection("BTS_Research_Diving_Boat", scene.collection)
    hull_collection = make_collection("01_Hull", root_collection)
    decks_collection = make_collection("02_Decks", root_collection)
    rooms_collection = make_collection("03_Main_Deck_Rooms", root_collection)
    captain_collection = make_collection("04_Captain_Cabin", root_collection)
    railings_collection = make_collection("05_Railings_And_Stairs", root_collection)
    diving_collection = make_collection("06_Diving_Platform_And_Gear", root_collection)
    props_collection = make_collection("07_Furniture_And_Equipment", root_collection)
    nav_collection = make_collection("08_Navigation_And_Mast", root_collection)
    lights_collection = make_collection("09_Lights", root_collection)
    markers_collection = make_collection("10_Player_Space_Guides", root_collection)

    root = bpy.data.objects.new("ResearchDivingBoat_Root", None)
    root_collection.objects.link(root)
    root["BTS_ModelType"] = "ResearchDivingBoat"
    root["BTS_LengthMeters"] = 15.4
    root["BTS_BeamMeters"] = 5.0
    root["BTS_PlayerCapacity"] = 4
    root["BTS_Rooms"] = "Captain Cabin; Equipment Room; Sleeping Quarters"

    create_curved_hull(hull_collection)
    create_deck(decks_collection)
    create_lower_rooms(rooms_collection, props_collection, lights_collection)
    create_upper_captain_cabin(captain_collection, props_collection, lights_collection)
    create_stairs(railings_collection)
    create_railings(railings_collection)
    create_diving_platform(diving_collection)
    create_deck_equipment(diving_collection)
    create_mast_navigation(nav_collection, lights_collection)
    add_player_scale_guides(markers_collection)

    # Parent model objects to a single clean Unity import root without changing collections.
    for collection in root_collection.children_recursive:
        for obj in collection.objects:
            if obj is not root and obj.parent is None:
                obj.parent = root

    # Store a concise model readme inside the .blend file.
    readme = bpy.data.texts.new("README_ResearchDivingBoat")
    readme.write(
        "BelowTheSurface Research & Diving Boat\n"
        "Approx. dimensions: 15.4 m long x 5.0 m beam.\n"
        "Rooms: aft equipment room, forward sleeping quarters, upper captain cabin.\n"
        "All gameplay openings are modeled as clear geometry gaps.\n"
        "Player_Space empties are scale/circulation guides and do not render.\n"
    )

    # Select only this boat for FBX export.
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for collection in root_collection.children_recursive:
        for obj in collection.objects:
            if obj.type in {"MESH", "EMPTY"}:
                obj.select_set(True)
    bpy.context.view_layer.objects.active = root

    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND_PATH), check_existing=False)
    bpy.ops.export_scene.fbx(
        filepath=str(FBX_PATH),
        use_selection=True,
        object_types={"EMPTY", "MESH"},
        apply_scale_options="FBX_SCALE_UNITS",
        apply_unit_scale=True,
        use_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="AUTO",
        embed_textures=False,
    )

    mesh_objects = [obj for obj in scene.objects if obj.type == "MESH"]
    polygon_count = sum(len(obj.data.polygons) for obj in mesh_objects)
    print(
        f"BTS_RESEARCH_BOAT_COMPLETE blend={BLEND_PATH} fbx={FBX_PATH} "
        f"meshes={len(mesh_objects)} base_polygons={polygon_count}"
    )
    return root


if __name__ == "__main__":
    build_boat()
