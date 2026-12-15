"""Generate the five original Below The Surface boat models.

Run from a shell:
  blender --background --python Assets/BelowTheSurface/Blender/generate_boats.py

The script creates editable .blend files and Unity-oriented .fbx exports in
Assets/BelowTheSurface/Models/Boats. All dimensions are in metres.
"""

import bpy
import math
import sys
from mathutils import Vector
from pathlib import Path


SCRIPT_PATH = Path(__file__).resolve()
OUTPUT_DIR = SCRIPT_PATH.parent.parent / "Models" / "Boats"
OUTPUT_DIR.mkdir(parents=True, exist_ok=True)

PALETTE = {
    "Hull_Navy": (0.025, 0.09, 0.16, 1.0),
    "Hull_Teal": (0.025, 0.24, 0.29, 1.0),
    "Hull_Orange": (0.76, 0.19, 0.055, 1.0),
    "Hull_Red": (0.54, 0.045, 0.035, 1.0),
    "Hull_Yellow": (0.86, 0.48, 0.045, 1.0),
    "Deck_Cream": (0.74, 0.68, 0.52, 1.0),
    "Cabin_White": (0.78, 0.84, 0.82, 1.0),
    "Metal_Dark": (0.07, 0.085, 0.095, 1.0),
    "Metal_Light": (0.38, 0.46, 0.48, 1.0),
    "Window_Blue": (0.015, 0.22, 0.35, 1.0),
    "Safety_Orange": (1.0, 0.26, 0.035, 1.0),
    "Equipment_Yellow": (0.92, 0.62, 0.04, 1.0),
    "Tank_Green": (0.08, 0.38, 0.28, 1.0),
    "Rubber_Black": (0.012, 0.018, 0.022, 1.0),
    "Canvas_Red": (0.58, 0.025, 0.035, 1.0),
    "Interior_Warm": (0.66, 0.57, 0.42, 1.0),
    "Floor_Blue": (0.07, 0.18, 0.22, 1.0),
}


def reset_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.materials, bpy.data.cameras, bpy.data.lights):
        for block in list(datablocks):
            if block.users == 0:
                datablocks.remove(block)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0
    bpy.context.scene.render.engine = "BLENDER_EEVEE_NEXT"


def material(name):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = PALETTE[name]
    mat.roughness = 0.28 if name == "Window_Blue" else 0.62
    mat.metallic = 0.65 if name.startswith("Metal") else 0.0
    return mat


def assign(obj, mat_name):
    obj.data.materials.append(material(mat_name))
    return obj


def box(name, location, scale, mat_name, bevel=0.08, parent=None):
    bpy.ops.mesh.primitive_cube_add(location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = (scale[0] * 0.5, scale[1] * 0.5, scale[2] * 0.5)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0:
        mod = obj.modifiers.new("Soft bevel", "BEVEL")
        mod.width = min(bevel, min(scale) * 0.2)
        mod.segments = 1
    assign(obj, mat_name)
    obj.parent = parent
    return obj


def cylinder(name, location, radius, depth, mat_name, vertices=8, rotation=(0, 0, 0), parent=None):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=location, rotation=rotation)
    obj = bpy.context.object
    obj.name = name
    assign(obj, mat_name)
    obj.parent = parent
    return obj


def sphere(name, location, radius, mat_name, parent=None):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=radius, location=location)
    obj = bpy.context.object
    obj.name = name
    assign(obj, mat_name)
    obj.parent = parent
    return obj


def beam(name, start, end, radius, mat_name, parent=None, vertices=6):
    start = Vector(start)
    end = Vector(end)
    delta = end - start
    obj = cylinder(name, (start + end) * 0.5, radius, delta.length, mat_name, vertices=vertices, parent=parent)
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(delta.normalized())
    return obj


def create_hull(name, length, beam_width, depth, hull_mat, parent):
    # Seven transverse stations and a faceted V cross-section give a readable
    # stylized hull while keeping the mesh below 100 polygons.
    station_data = [
        (-0.50, 0.50, -0.05),
        (-0.43, 0.88, 0.00),
        (-0.24, 1.00, 0.02),
        (0.05, 1.00, 0.04),
        (0.28, 0.88, 0.10),
        (0.44, 0.55, 0.24),
        (0.50, 0.08, 0.56),
    ]
    verts = []
    ring_count = 7
    for along, width_factor, rise in station_data:
        y = along * length
        w = beam_width * 0.5 * width_factor
        deck_z = 0.42 + rise
        keel_z = -depth + rise * 0.35
        verts.extend([
            (-w, y, deck_z),
            (-w, y, 0.0 + rise * 0.4),
            (-w * 0.58, y, keel_z * 0.78),
            (0.0, y, keel_z),
            (w * 0.58, y, keel_z * 0.78),
            (w, y, 0.0 + rise * 0.4),
            (w, y, deck_z),
        ])

    faces = []
    for station in range(len(station_data) - 1):
        a = station * ring_count
        b = (station + 1) * ring_count
        for r in range(ring_count - 1):
            faces.append((a + r, b + r, b + r + 1, a + r + 1))
        # Close the walkable upper hull/deck between the gunwales.
        faces.append((a, a + 6, b + 6, b))
    faces.append(tuple(range(ring_count - 1, -1, -1)))
    final = (len(station_data) - 1) * ring_count
    faces.append(tuple(final + i for i in range(ring_count)))

    mesh = bpy.data.meshes.new(name + "_Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    assign(obj, hull_mat)
    obj.parent = parent
    bevel = obj.modifiers.new("Hull edge softness", "BEVEL")
    bevel.width = 0.06
    bevel.segments = 1
    return obj


def add_deck_and_rubrail(root, length, width):
    box("Walkable_Deck", (0, -0.04 * length, 0.48), (width * 0.79, length * 0.78, 0.16), "Deck_Cream", 0.05, root)
    for side in (-1, 1):
        beam("Rub_Rail", (side * width * 0.48, -length * 0.38, 0.27), (side * width * 0.18, length * 0.47, 0.76), 0.075, "Rubber_Black", root, 8)


def add_railings(root, length, width, y_min, y_max, height=0.72, openings=()):
    spacing = 1.35
    for side in (-1, 1):
        x = side * width * 0.42
        count = max(2, int((y_max - y_min) / spacing) + 1)
        usable = []
        for i in range(count):
            y = y_min + (y_max - y_min) * i / (count - 1)
            if any(abs(y - opening) < 0.55 for opening in openings):
                continue
            usable.append(y)
            beam("Railing_Post", (x, y, 0.58), (x, y, 0.58 + height), 0.025, "Metal_Light", root)
        for a, b in zip(usable, usable[1:]):
            if b - a < spacing * 1.6:
                beam("Railing_Top", (x, a, 0.58 + height), (x, b, 0.58 + height), 0.028, "Metal_Light", root)
    # Bow rail closes the U shape.
    beam("Bow_Railing", (-width * 0.40, y_max, 0.58 + height), (width * 0.40, y_max, 0.58 + height), 0.028, "Metal_Light", root)


def add_cabin(root, location_y, width, length, height, bridge=False):
    base_z = 0.64
    box("Cabin", (0, location_y, base_z + height * 0.5), (width, length, height), "Cabin_White", 0.12, root)
    window_z = base_z + height * 0.68
    box("Front_Windows", (0, location_y + length * 0.505, window_z), (width * 0.68, 0.035, height * 0.32), "Window_Blue", 0.015, root)
    for side in (-1, 1):
        box("Side_Window", (side * width * 0.505, location_y, window_z), (0.035, length * 0.48, height * 0.28), "Window_Blue", 0.012, root)
    if bridge:
        box("Bridge_Roof", (0, location_y, base_z + height + 0.10), (width * 1.08, length * 1.06, 0.18), "Metal_Dark", 0.08, root)


def add_lifebuoys(root, width, positions):
    for i, y in enumerate(positions):
        for side in (-1, 1):
            bpy.ops.mesh.primitive_torus_add(major_radius=0.23, minor_radius=0.06, major_segments=10, minor_segments=4,
                                             location=(side * width * 0.46, y, 1.18), rotation=(math.pi / 2, 0, 0))
            obj = bpy.context.object
            obj.name = "Lifebuoy"
            assign(obj, "Safety_Orange")
            obj.parent = root


def add_mast_and_radar(root, y, base_z, height, radar=True):
    beam("Mast", (0, y, base_z), (0, y, base_z + height), 0.055, "Metal_Dark", root, 8)
    beam("Mast_Crossbar", (-0.45, y, base_z + height * 0.72), (0.45, y, base_z + height * 0.72), 0.035, "Metal_Dark", root)
    if radar:
        cylinder("Radar_Base", (0, y, base_z + height + 0.09), 0.11, 0.18, "Metal_Dark", 8, parent=root)
        box("Radar_Array", (0, y, base_z + height + 0.22), (0.85, 0.12, 0.16), "Cabin_White", 0.06, root)


def add_crane(root, location, scale=1.0):
    x, y, z = location
    cylinder("Crane_Base", (x, y, z), 0.22 * scale, 0.32 * scale, "Equipment_Yellow", 8, parent=root)
    beam("Crane_Upright", (x, y, z + 0.12 * scale), (x, y, z + 1.4 * scale), 0.11 * scale, "Equipment_Yellow", root, 8)
    beam("Crane_Boom", (x, y, z + 1.3 * scale), (x, y + 1.55 * scale, z + 1.9 * scale), 0.10 * scale, "Equipment_Yellow", root, 8)
    beam("Crane_Cable", (x, y + 1.55 * scale, z + 1.9 * scale), (x, y + 1.55 * scale, z + 0.65 * scale), 0.018 * scale, "Metal_Dark", root, 6)


def create_root(name):
    root = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(root)
    root["BTS_ModelType"] = "Boat"
    root["BTS_PlayerCapacity"] = 4
    return root


def fishing_boat():
    root = create_root("Small_Fishing_Boat")
    length, width = 7.2, 2.65
    create_hull("Fishing_Hull", length, width, 0.95, "Hull_Teal", root)
    add_deck_and_rubrail(root, length, width)
    add_cabin(root, -0.72, 1.72, 1.55, 1.25, True)
    add_railings(root, length, width, -2.8, 3.0, openings=(-2.4,))
    add_mast_and_radar(root, -0.7, 2.0, 1.55, False)
    beam("Fishing_Boom", (0, -1.3, 1.95), (0, 1.45, 2.55), 0.045, "Metal_Dark", root)
    for x in (-0.72, 0.72):
        beam("Fishing_Rod", (x, -2.1, 0.85), (x * 1.32, -3.05, 2.35), 0.022, "Metal_Dark", root)
    box("Fish_Crate", (-0.48, 1.55, 0.74), (0.75, 0.9, 0.42), "Safety_Orange", 0.05, root)
    cylinder("Bow_Winch", (0, 2.35, 0.85), 0.24, 0.46, "Metal_Dark", 8, rotation=(0, math.pi / 2, 0), parent=root)
    add_lifebuoys(root, width, (-0.9,))
    return root


def diving_boat():
    root = create_root("Diving_Boat")
    length, width = 9.8, 3.25
    create_hull("Diving_Hull", length, width, 1.18, "Hull_Orange", root)
    add_deck_and_rubrail(root, length, width)
    add_cabin(root, 1.05, 2.15, 2.0, 1.45, True)
    add_railings(root, length, width, -3.75, 4.0, openings=(-3.1,))
    add_mast_and_radar(root, 1.0, 2.2, 1.75, True)
    # Open stern dive deck with tank banks and ladder.
    for side in (-1, 1):
        for row in range(3):
            cylinder("Dive_Tank", (side * 0.86, -2.3 - row * 0.52, 0.92), 0.15, 1.05, "Tank_Green", 8, rotation=(math.pi / 2, 0, 0), parent=root)
    for x in (-0.36, 0.36):
        beam("Dive_Ladder", (x, -4.15, 0.62), (x, -4.45, -0.75), 0.035, "Metal_Light", root)
    for z in (0.15, -0.2, -0.55):
        beam("Ladder_Rung", (-0.36, -4.38, z), (0.36, -4.38, z), 0.03, "Metal_Light", root)
    add_lifebuoys(root, width, (-0.8, 2.1))
    box("Dive_Flag", (0.68, 1.0, 3.75), (0.75, 0.04, 0.5), "Canvas_Red", 0, root)
    return root


def exploration_boat():
    root = create_root("Exploration_Boat")
    length, width = 14.5, 4.35
    create_hull("Exploration_Hull", length, width, 1.55, "Hull_Yellow", root)
    add_deck_and_rubrail(root, length, width)
    add_cabin(root, 1.15, 2.85, 3.2, 1.75, True)
    box("Upper_Observation", (0, 1.1, 2.72), (2.15, 2.25, 1.0), "Cabin_White", 0.1, root)
    box("Observation_Windows", (0, 2.24, 2.78), (1.55, 0.04, 0.45), "Window_Blue", 0.01, root)
    add_railings(root, length, width, -5.65, 5.9, openings=(-4.8,))
    add_mast_and_radar(root, 1.0, 3.25, 2.0, True)
    add_crane(root, (-1.2, -2.8, 0.78), 0.85)
    box("Survey_Console", (0.75, -2.45, 0.93), (1.15, 0.75, 0.68), "Metal_Dark", 0.06, root)
    sphere("Sonar_Dome", (0, 5.1, 0.87), 0.55, "Cabin_White", root)
    add_lifebuoys(root, width, (-1.0, 3.0))
    return root


def research_vessel():
    root = create_root("Research_Vessel")
    length, width = 18.5, 5.4
    create_hull("Research_Hull", length, width, 1.65, "Hull_Red", root)
    add_deck_and_rubrail(root, length, width)

    # Main-deck research house. It is assembled from individual walls so the
    # lab and dive-prep room are real, accessible spaces rather than a solid box.
    house_y, house_w, house_l = 2.0, 4.1, 5.4
    lower_z, lower_h, door_w = 0.62, 2.15, 1.05
    box("Walkable_MainDeck_Interior", (0, house_y, lower_z + 0.04), (house_w - 0.18, house_l - 0.18, 0.08), "Floor_Blue", 0.02, root)
    for side in (-1, 1):
        x = side * house_w * 0.5
        box("RoomWall_Lower_Side", (x, house_y, lower_z + lower_h * 0.5), (0.12, house_l, lower_h), "Cabin_White", 0.04, root)
        for y in (0.75, 2.0, 3.25):
            box("Room_Window", (x + side * 0.065, y, lower_z + 1.42), (0.035, 0.74, 0.48), "Window_Blue", 0.015, root)
    box("RoomWall_Lower_Front", (0, house_y + house_l * 0.5, lower_z + lower_h * 0.5), (house_w, 0.12, lower_h), "Cabin_White", 0.04, root)
    segment = (house_w - door_w) * 0.5
    for side in (-1, 1):
        x = side * (door_w * 0.5 + segment * 0.5)
        box("RoomWall_Lower_Aft", (x, house_y - house_l * 0.5, lower_z + lower_h * 0.5), (segment, 0.12, lower_h), "Cabin_White", 0.04, root)

    # Interior partition with a central doorway separates wet prep from the lab.
    partition_y = 2.05
    for side in (-1, 1):
        x = side * (door_w * 0.5 + segment * 0.5)
        box("RoomWall_Interior_Partition", (x, partition_y, lower_z + lower_h * 0.5), (segment, 0.1, lower_h), "Interior_Warm", 0.03, root)
    box("Lab_Bench_Port", (-1.48, 3.2, 0.92), (0.62, 1.9, 0.62), "Interior_Warm", 0.05, root)
    box("Lab_Bench_Starboard", (1.48, 3.2, 0.92), (0.62, 1.9, 0.62), "Interior_Warm", 0.05, root)
    box("Dive_Prep_Bench", (1.42, 0.55, 0.91), (0.72, 1.45, 0.58), "Floor_Blue", 0.05, root)
    for i in range(3):
        cylinder("Dive_Tank_Rack", (-1.45 + i * 0.34, 0.7, 1.18), 0.13, 1.05, "Tank_Green", 8,
                 rotation=(math.pi / 2, 0, 0), parent=root)

    # Second walkable deck and accessible wheelhouse.
    upper_floor_z = lower_z + lower_h + 0.14
    box("UpperDeck_Walkable_Floor", (0, house_y, upper_floor_z), (4.7, 5.9, 0.18), "Deck_Cream", 0.05, root)
    bridge_y, bridge_w, bridge_l = 2.65, 3.55, 3.25
    bridge_z, bridge_h = upper_floor_z + 0.1, 1.72
    for side in (-1, 1):
        x = side * bridge_w * 0.5
        box("RoomWall_Bridge_Side", (x, bridge_y, bridge_z + bridge_h * 0.5), (0.11, bridge_l, bridge_h), "Cabin_White", 0.04, root)
        box("Bridge_Side_Window", (x + side * 0.06, bridge_y + 0.2, bridge_z + 1.12), (0.03, 1.65, 0.5), "Window_Blue", 0.01, root)
    box("RoomWall_Bridge_Front", (0, bridge_y + bridge_l * 0.5, bridge_z + bridge_h * 0.5), (bridge_w, 0.11, bridge_h), "Cabin_White", 0.04, root)
    box("Bridge_Front_Window", (0, bridge_y + bridge_l * 0.5 + 0.06, bridge_z + 1.12), (2.45, 0.03, 0.52), "Window_Blue", 0.01, root)
    bridge_segment = (bridge_w - 0.9) * 0.5
    for side in (-1, 1):
        x = side * (0.45 + bridge_segment * 0.5)
        box("RoomWall_Bridge_Aft", (x, bridge_y - bridge_l * 0.5, bridge_z + bridge_h * 0.5), (bridge_segment, 0.11, bridge_h), "Cabin_White", 0.04, root)
    box("Bridge_Roof", (0, bridge_y, bridge_z + bridge_h + 0.1), (3.9, 3.58, 0.2), "Metal_Dark", 0.07, root)
    box("Bridge_Console", (0, bridge_y + 1.0, bridge_z + 0.52), (2.3, 0.52, 0.75), "Metal_Dark", 0.05, root)

    # Exterior stairs connect the main and upper decks.
    for i in range(9):
        step_y = -1.55 + i * 0.23
        step_z = 0.68 + i * 0.25
        box("Stair_UpperDeck_Step", (2.18, step_y, step_z), (0.82, 0.38, 0.18), "Metal_Light", 0.025, root)
    beam("Stair_Handrail", (2.58, -1.75, 1.25), (2.58, 0.25, 3.35), 0.035, "Metal_Light", root)

    add_railings(root, length, width, -7.5, 7.7, openings=(-7.1,))
    add_railings(root, 5.9, 4.7, -0.8, 4.85, height=0.7, openings=(-0.8,))

    # Low stern diving platform with an open center and water ladder.
    platform_y = -9.35
    box("DivePlatform_Walkable_Deck", (0, platform_y, 0.25), (4.25, 1.45, 0.18), "Floor_Blue", 0.06, root)
    for side in (-1, 1):
        beam("DivePlatform_Rail", (side * 1.95, -8.8, 0.4), (side * 1.95, -9.95, 1.05), 0.035, "Metal_Light", root)
        beam("DivePlatform_Ladder", (side * 0.32, -10.0, 0.32), (side * 0.32, -10.0, -1.05), 0.035, "Metal_Light", root)
    for z in (0.18, -0.18, -0.54, -0.9):
        beam("DivePlatform_Ladder_Rung", (-0.32, -10.0, z), (0.32, -10.0, z), 0.03, "Metal_Light", root)

    add_mast_and_radar(root, 2.7, bridge_z + bridge_h + 0.2, 2.0, True)
    add_crane(root, (-2.0, -4.1, 0.82), 1.0)
    sphere("Weather_Dome", (-1.15, 2.8, bridge_z + bridge_h + 0.52), 0.42, "Cabin_White", root)
    add_lifebuoys(root, width, (-4.2, 4.8))
    return root


def expedition_ship():
    root = create_root("Deep_Sea_Expedition_Ship")
    length, width = 34.0, 8.6
    create_hull("Expedition_Hull", length, width, 3.1, "Hull_Navy", root)
    add_deck_and_rubrail(root, length, width)
    # High forward bridge and stepped silhouette.
    add_cabin(root, 7.0, 6.25, 6.1, 2.4, True)
    add_cabin(root, 7.45, 5.25, 4.65, 1.65, True)
    box("Bridge_Wing", (0, 7.25, 4.72), (7.25, 2.1, 0.32), "Metal_Dark", 0.08, root)
    add_railings(root, length, width, -13.4, 14.1, openings=(-12.1,))
    add_mast_and_radar(root, 7.3, 5.1, 3.4, True)
    sphere("Satellite_Dome_L", (-1.65, 6.9, 6.0), 0.72, "Cabin_White", root)
    sphere("Satellite_Dome_R", (1.65, 6.9, 6.0), 0.72, "Cabin_White", root)
    # Aft helipad, submersible bay and heavy launch crane.
    cylinder("Helipad", (0, -9.6, 1.05), 3.15, 0.22, "Metal_Dark", 16, parent=root)
    cylinder("Helipad_Mark", (0, -9.6, 1.18), 1.25, 0.025, "Cabin_White", 16, parent=root)
    box("Submersible_Bay", (0, -3.6, 1.0), (3.25, 5.0, 0.55), "Safety_Orange", 0.16, root)
    sphere("Submersible", (0, -3.65, 1.62), 0.78, "Equipment_Yellow", root)
    box("Submersible_Window", (0, -4.34, 1.68), (0.75, 0.06, 0.38), "Window_Blue", 0.02, root)
    add_crane(root, (-3.0, -4.3, 1.0), 1.65)
    for x in (-2.45, 2.45):
        box("Equipment_Container", (x, 0.2, 1.25), (2.0, 4.25, 1.45), "Cabin_White", 0.08, root)
    add_lifebuoys(root, width, (-5.8, 2.8, 9.0))
    return root


BOATS = [
    ("SmallFishingBoat", fishing_boat),
    ("DivingBoat", diving_boat),
    ("ExplorationBoat", exploration_boat),
    ("ResearchVessel", research_vessel),
    ("DeepSeaExpeditionShip", expedition_ship),
]


def export_boat(file_name, factory):
    reset_scene()
    root = factory()
    bpy.context.view_layer.objects.active = root
    bpy.ops.object.select_all(action="SELECT")

    blend_path = OUTPUT_DIR / f"{file_name}.blend"
    fbx_path = OUTPUT_DIR / f"{file_name}.fbx"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path), check_existing=False)
    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        apply_scale_options="FBX_SCALE_UNITS",
        apply_unit_scale=True,
        use_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        object_types={"EMPTY", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="AUTO",
        embed_textures=False,
    )
    print(f"Generated {blend_path.name} and {fbx_path.name}")


if __name__ == "__main__":
    requested = None
    if "--" in sys.argv:
        custom_args = sys.argv[sys.argv.index("--") + 1:]
        if "--boat" in custom_args and custom_args.index("--boat") + 1 < len(custom_args):
            requested = custom_args[custom_args.index("--boat") + 1]
    for boat_name, boat_factory in BOATS:
        if requested and boat_name.lower() != requested.lower():
            continue
        export_boat(boat_name, boat_factory)
    print("Below The Surface boat generation complete.")
