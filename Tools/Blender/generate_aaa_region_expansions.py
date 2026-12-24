#!/usr/bin/env python3
"""Append four new, source-authored region kits to the existing EOTR Blender master.

This script opens the already-committed EOTR_Art_Source.blend and adds only the
four missing region collections. It does not delete, regenerate or overwrite the
four hero forms or Verdant Reach source art. The original .blend and eight original
FBX exports remain byte-for-byte unchanged.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector

PINNED_BLENDER = (5, 2, 5)
ARCHITECTURAL_DETAIL_MINIMUMS = {
    "ember_scar": 70,
    "frostveil": 70,
    "drowned_mire": 140,
    "hollow_citadel": 110,
}
REGIONS = (
    ("ember_scar", "EmberScar", "The Ashen Crucible",
     (0.18, 0.035, 0.012, 1), (0.95, 0.18, 0.025, 1),
     (0.11, 0.035, 0.028, 1), (0.98, 0.34, 0.035, 1),
     (0.38, 0.22, 0.12, 1), (-18.0, -18.0, 0.7)),
    ("frostveil", "Frostveil", "The Shattered Crown",
     (0.28, 0.48, 0.62, 1), (0.42, 0.82, 1.0, 1),
     (0.12, 0.27, 0.39, 1), (0.72, 0.92, 1.0, 1),
     (0.62, 0.78, 0.91, 1), (-18.0, -17.0, 0.7)),
    ("drowned_mire", "DrownedMire", "The Drowned Choir",
     (0.045, 0.15, 0.095, 1), (0.20, 0.82, 0.48, 1),
     (0.025, 0.085, 0.075, 1), (0.38, 0.72, 0.44, 1),
     (0.25, 0.34, 0.20, 1), (-18.0, -17.0, 0.55)),
    ("hollow_citadel", "HollowCitadel", "The Hollow Crown",
     (0.13, 0.14, 0.20, 1), (0.63, 0.16, 0.88, 1),
     (0.045, 0.055, 0.095, 1), (0.82, 0.24, 1.0, 1),
     (0.30, 0.31, 0.38, 1), (-18.0, -18.0, 0.8)),
)


def parse_args():
    raw = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", default="Assets/EchoesOfTheRift/Art/Generated/RegionsAAA")
    parser.add_argument("--source-dir", default="Tools/Blender/Generated/Source")
    parser.add_argument("--seed", type=int, default=261216)
    return parser.parse_args(raw)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def pbr_material(name, color, metallic=0.0, roughness=0.65, emission=None, emission_strength=0.0):
    material = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    material.diffuse_color = color
    material.use_nodes = True
    shader = material.node_tree.nodes.get("Principled BSDF")
    if shader:
        shader.inputs["Base Color"].default_value = color
        shader.inputs["Metallic"].default_value = metallic
        shader.inputs["Roughness"].default_value = roughness
        if emission is not None:
            emission_socket = shader.inputs.get("Emission Color") or shader.inputs.get("Emission")
            strength_socket = shader.inputs.get("Emission Strength")
            if emission_socket is not None:
                emission_socket.default_value = emission
            if strength_socket is not None:
                strength_socket.default_value = emission_strength
    return material


def move_to_collection(obj, collection):
    for owner in list(obj.users_collection):
        owner.objects.unlink(obj)
    collection.objects.link(obj)
    return obj


def make_collection(name):
    collection = bpy.data.collections.get(name)
    if collection is None:
        collection = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(collection)
    return collection


def mesh_from_pydata(name, vertices, faces, collection, material, smooth=False):
    data = bpy.data.meshes.new(name + "_Mesh")
    data.from_pydata(vertices, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    if material:
        data.materials.append(material)
    if smooth:
        for polygon in data.polygons:
            polygon.use_smooth = True
    return obj


def primitive_cube(name, location, scale, material, collection, bevel=0.04, rotation=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.scale = scale
    obj.rotation_euler[2] = rotation
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if material:
        obj.data.materials.append(material)
    if bevel > 0:
        modifier = obj.modifiers.new("Crafted bevel", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
        modifier.limit_method = "ANGLE"
    return obj


def primitive_ico(name, location, scale, material, collection, subdivisions=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, radius=1.0, location=location)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if material:
        obj.data.materials.append(material)
    return obj


def primitive_cylinder(name, start, end, radius, material, collection, radius_top=None, vertices=12):
    a, b = Vector(start), Vector(end)
    direction = b - a
    if direction.length < 0.0001:
        raise ValueError("Zero-length cylinder: " + name)
    top = radius if radius_top is None else radius_top
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices, radius1=radius, radius2=top,
        depth=direction.length, location=(a + b) * 0.5)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = direction.to_track_quat("Z", "Y")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if material:
        obj.data.materials.append(material)
    return obj


def primitive_torus(name, location, major, minor, material, collection, rotation=None):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=32, minor_segments=10,
        location=location, major_radius=major, minor_radius=minor)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    if rotation:
        obj.rotation_euler = rotation
    if material:
        obj.data.materials.append(material)
    return obj


def terrain_height(region_id, x, y, rng_seed):
    if region_id == "ember_scar":
        ridges = 0.7 * math.sin(x * .22) + 0.42 * math.cos(y * .19)
        volcanic = 2.5 * math.exp(-((x - 11) ** 2 + (y - 5) ** 2) / 105)
        volcanic += 1.9 * math.exp(-((x + 13) ** 2 + (y + 8) ** 2) / 125)
        fissure = 0.85 * math.exp(-(x * x) / 8.5) * (0.75 + 0.25 * math.sin(y * .28))
        return ridges + volcanic - fissure
    if region_id == "frostveil":
        ridge = 3.0 * math.exp(-((x - 14) ** 2) / 72) + 3.6 * math.exp(-((x + 13) ** 2) / 88)
        peaks = 1.1 * math.sin(y * .13 + x * .07) + .55 * math.cos(x * .22)
        bowl = -0.65 * math.exp(-(x * x + y * y) / 160)
        return ridge + peaks + bowl
    if region_id == "drowned_mire":
        wetland = .22 * math.sin(x * .33) + .18 * math.cos(y * .28)
        islands = .75 * math.exp(-((x - 10) ** 2 + (y + 5) ** 2) / 75)
        islands += .65 * math.exp(-((x + 12) ** 2 + (y - 8) ** 2) / 92)
        channels = -.42 * math.exp(-(x * x) / 28) - .30 * math.exp(-((x - 10) ** 2) / 18)
        return wetland + islands + channels
    fortress = .18 * math.sin(x * .19) + .16 * math.cos(y * .18)
    plateau = 1.1 * math.exp(-(x * x + y * y) / 410)
    moat = -.42 * math.exp(-((abs(x) - 15) ** 2) / 9)
    return fortress + plateau + moat


def build_terrain(region_id, collection, material, resolution=160, extent=112.0):
    vertices, faces = [], []
    for row in range(resolution + 1):
        y = (row / resolution - .5) * extent
        for column in range(resolution + 1):
            x = (column / resolution - .5) * extent
            z = terrain_height(region_id, x, y, row * (resolution + 1) + column)
            vertices.append((x, y, z))
    stride = resolution + 1
    for row in range(resolution):
        for column in range(resolution):
            a = row * stride + column
            faces.append((a, a + 1, a + stride + 1, a + stride))
    return mesh_from_pydata(
        "EOTR_" + region_id + "_Terrain",
        vertices, faces, collection, material, smooth=True)


def add_path(collection, material, points, width, prefix, height_offset=.18):
    created = []
    for index in range(len(points) - 1):
        a = Vector(points[index])
        b = Vector(points[index + 1])
        direction = b - a
        midpoint = (a + b) * .5
        plank = primitive_cube(
            f"{prefix}_{index:02d}",
            (midpoint.x, midpoint.y, midpoint.z + height_offset),
            (width, direction.length + .12, .22),
            material, collection, bevel=.045,
            rotation=math.atan2(direction.x, direction.y))
        created.append(plank)
    return created



def add_architectural_detail_pass(region_id, collection, materials, rng, props):
    """Append authored facade, trim, structural and doorway details per biome.

    The meshes join the existing Blender environment before LOD/chunk export.
    They are intentionally visual-only: the static collision allowlists below
    continue to describe only the walkable architecture and terrain.
    """
    stone, shadow, energy, metal, accent, _ground = materials
    if region_id == "frostveil":
        snow, _ice, deep_ice, crystal, true_metal, _ground = materials
        stone, shadow, metal, accent = snow, deep_ice, true_metal, crystal
    elif region_id == "drowned_mire":
        peat, wood, water, _moss, amber, _ground = materials
        stone, shadow, energy, metal, accent = peat, wood, water, wood, amber
    elif region_id == "hollow_citadel":
        _basalt, citadel_stone, deep_shadow, rune, true_metal, _ground = materials
        stone, shadow, metal, accent = citadel_stone, deep_shadow, true_metal, rune
    prefix = "EOTR_VisualDetail_" + region_id + "_"
    initial_count = len(props)

    def box(label, location, scale, material=stone, bevel=.035, rotation=0.0):
        obj = primitive_cube(
            prefix + label, location, scale, material, collection,
            bevel=bevel, rotation=rotation)
        props.append(obj)
        return obj

    def rod(label, start, end, radius, material=metal, top=None, vertices=8):
        obj = primitive_cylinder(
            prefix + label, start, end, radius, material, collection,
            radius_top=top, vertices=vertices)
        props.append(obj)
        return obj

    def ring(label, location, major, minor, material=accent, rotation=None):
        obj = primitive_torus(
            prefix + label, location, major, minor, material,
            collection, rotation=rotation)
        props.append(obj)
        return obj

    def course(label, x, y, z, width, depth, thickness, material=stone):
        box(label + "_Front", (x, y - depth * .5, z),
            (width, thickness, thickness), material, .025)
        box(label + "_Rear", (x, y + depth * .5, z),
            (width, thickness, thickness), material, .025)
        box(label + "_Left", (x - width * .5, y, z),
            (thickness, depth, thickness), material, .025)
        box(label + "_Right", (x + width * .5, y, z),
            (thickness, depth, thickness), material, .025)

    if region_id == "ember_scar":
        watch_x, watch_y = 38.0, 34.0
        watch_z = terrain_height(region_id, watch_x, watch_y, 701)
        # Four Ashwatch pillars: stepped plinths, machined collars and fluting.
        for column, (sx, sy) in enumerate(
            ((-4.1, -3.1), (-4.1, 3.1), (4.1, -3.1), (4.1, 3.1))
        ):
            x, y = watch_x + sx, watch_y + sy
            box(f"Ashwatch_ColumnBase_{column}", (x, y, watch_z + .92),
                (1.18, 1.18, .42), metal, .055)
            box(f"Ashwatch_ColumnCapital_{column}", (x, y, watch_z + 5.68),
                (1.22, 1.22, .34), accent, .045)
            for band, z_offset in enumerate((1.65, 3.4, 5.2)):
                ring(f"Ashwatch_ColumnBand_{column}_{band}",
                    (x, y, watch_z + z_offset), .43, .065,
                    accent if band == 2 else metal)
            for flute in range(4):
                angle = flute * math.tau / 4
                fx, fy = x + math.cos(angle) * .29, y + math.sin(angle) * .29
                rod(f"Ashwatch_ColumnFlute_{column}_{flute}",
                    (fx, fy, watch_z + 1.35), (fx, fy, watch_z + 5.48),
                    .035, shadow, .025, 6)
        course("Ashwatch_RoofCornice", watch_x, watch_y, watch_z + 6.38,
               12.15, 9.95, .24, metal)
        course("Ashwatch_RoofUndercut", watch_x, watch_y, watch_z + 5.84,
               11.35, 9.25, .18, accent)
        for side in (-1, 1):
            for index in range(6):
                x = watch_x - 4.8 + index * 1.92
                box(f"Ashwatch_RoofCrenel_{side}_{index}",
                    (x, watch_y + side * 4.35, watch_z + 6.82),
                    (1.08, .62, .72), shadow if index % 2 else stone, .045)
            for index in range(5):
                y = watch_y - 3.8 + index * 1.9
                box(f"Ashwatch_SideCrenel_{side}_{index}",
                    (watch_x + side * 5.35, y, watch_z + 6.82),
                    (.62, 1.05, .72), stone, .04)
        ring("Ashwatch_BeaconLowerCollar", (watch_x, watch_y, watch_z + 6.92),
             1.62, .13, metal)
        ring("Ashwatch_BeaconUpperCollar", (watch_x, watch_y, watch_z + 7.38),
             1.42, .075, accent)
        for index in range(8):
            angle = index * math.tau / 8
            x, y = watch_x + math.cos(angle) * 1.47, watch_y + math.sin(angle) * 1.47
            rod(f"Ashwatch_BeaconBrace_{index}",
                (x, y, watch_z + 6.55),
                (watch_x + math.cos(angle) * 1.18,
                 watch_y + math.sin(angle) * 1.18, watch_z + 7.5),
                .06, metal, .025, 7)

        # Obsidian Mine: framed portal, segmented warning plates and mine rails.
        mine_x, mine_y = -40.0, 34.0
        mine_z = terrain_height(region_id, mine_x, mine_y, 702)
        for side in (-1, 1):
            x = mine_x + side * 2.58
            box(f"Mine_EntranceJamb_{side}", (x, mine_y - .56, mine_z + 2.55),
                (.34, .24, 4.6), metal, .045)
            box(f"Mine_JambFoot_{side}", (x, mine_y - .56, mine_z + .42),
                (.82, .68, .48), shadow, .055)
            for band in range(3):
                ring(f"Mine_JambRing_{side}_{band}",
                     (x, mine_y - .56, mine_z + .9 + band * 1.1),
                     .27, .055, accent)
        box("Mine_LintelCap", (mine_x, mine_y - .58, mine_z + 4.98),
            (8.2, 1.2, .34), metal, .055)
        box("Mine_LintelKeystone", (mine_x, mine_y - .72, mine_z + 5.18),
            (1.15, .18, .62), accent, .04)
        for index in range(5):
            x = mine_x - 1.9 + index * .95
            box(f"Mine_DoorRunePlate_{index}",
                (x, mine_y - .205, mine_z + 2.35),
                (.48, .055, 1.5), shadow, .025)
        for side in (-1, 1):
            rod(f"Mine_Rail_{side}",
                (mine_x + side * .55, mine_y - 1.0, mine_z + .18),
                (mine_x + side * .55, mine_y + 4.0, mine_z + .18),
                .055, metal, .055, 8)
            for sleeper in range(5):
                box(f"Mine_RailSleeper_{side}_{sleeper}",
                    (mine_x + side * .55, mine_y - .65 + sleeper * 1.05, mine_z + .13),
                    (.22, .42, .12), shadow, .018)
        for index in range(4):
            box(f"AshenForge_AnvilFoot_{index}",
                (-.9 + index * .6, 3.8, 1.74),
                (.34, 1.0, .12), metal, .025)

    elif region_id == "frostveil":
        mon_x, mon_y = -39.0, 36.0
        mon_z = terrain_height(region_id, mon_x, mon_y, 811)
        course("Monastery_CourtBorder", mon_x, mon_y, mon_z + .68,
               15.2, 12.2, .24, metal)
        course("Monastery_RoofCornice", mon_x, mon_y, mon_z + 6.64,
               13.3, 10.3, .26, shadow)
        course("Monastery_RoofRidge", mon_x, mon_y, mon_z + 6.98,
               12.5, .34, .22, accent)
        for side in (-1, 1):
            for depth in (-1, 1):
                x, y = mon_x + side * 5.0, mon_y + depth * 3.6
                box(f"Monastery_ButtressFoot_{side}_{depth}",
                    (x, y, mon_z + .83), (1.45, 1.25, .44), shadow, .06)
                rod(f"Monastery_ButtressShaft_{side}_{depth}",
                    (x, y, mon_z + .98), (x, y, mon_z + 5.75),
                    .42, metal, .22, 9)
                rod(f"Monastery_ButtressBrace_{side}_{depth}",
                    (x, y, mon_z + 3.8),
                    (mon_x + side * 3.55, mon_y + depth * 2.55, mon_z + 6.0),
                    .24, shadow, .09, 8)
                ring(f"Monastery_ButtressBand_{side}_{depth}",
                     (x, y, mon_z + 4.95), .46, .08, accent)
                box(f"Monastery_ButtressCapital_{side}_{depth}",
                    (x, y, mon_z + 5.88), (1.0, 1.0, .32), metal, .04)
        for elevation, y in (("Front", mon_y - 5.91), ("Rear", mon_y + 5.91)):
            for index, x in enumerate((mon_x - 3.3, mon_x, mon_x + 3.3)):
                box(f"Monastery_{elevation}WindowFrame_{index}",
                    (x, y, mon_z + 3.5), (1.12, .18, 2.35), shadow, .035)
                box(f"Monastery_{elevation}WindowGlass_{index}",
                    (x, y - .10 if elevation == "Front" else y + .10, mon_z + 3.5),
                    (.72, .055, 1.95), accent, .018)
                box(f"Monastery_{elevation}WindowSill_{index}",
                    (x, y, mon_z + 2.32), (1.42, .42, .20), metal, .035)
                box(f"Monastery_{elevation}WindowLintel_{index}",
                    (x, y, mon_z + 4.68), (1.42, .42, .20), stone, .035)
        for step in range(7):
            y = mon_y - 8.8 + step * .42
            z = terrain_height(region_id, mon_x, y, 850 + step) + .22
            box(f"Monastery_ApproachStep_{step}", (mon_x, y, z),
                (4.25, .48, .20), shadow, .035)
        for side in (-1, 1):
            x = mon_x + side * 8.1
            rod(f"Monastery_ApproachObelisk_{side}",
                (x, mon_y - 6.3, mon_z + .5), (x, mon_y - 6.3, mon_z + 3.5),
                .26, metal, .015, 8)
            ring(f"Monastery_ObeliskRune_{side}",
                 (x, mon_y - 6.3, mon_z + 2.6), .42, .07, accent)

        obs_x, obs_y = 39.0, -36.0
        obs_z = terrain_height(region_id, obs_x, obs_y, 830)
        course("Observatory_DeckCornice", obs_x, obs_y, obs_z + 3.68,
               9.4, 7.6, .2, metal)
        for index in range(12):
            angle = index * math.tau / 12
            x, y = obs_x + math.cos(angle) * 3.4, obs_y + math.sin(angle) * 3.4
            rod(f"Observatory_RingPylon_{index}",
                (x, y, obs_z + 4.2), (x, y, obs_z + 7.7),
                .10, accent if index % 3 == 0 else metal, .035, 7)
            rod(f"Observatory_RadialBrace_{index}",
                (obs_x + math.cos(angle) * 1.0, obs_y + math.sin(angle) * 1.0, obs_z + 3.75),
                (x, y, obs_z + 7.35), .075, shadow, .025, 7)
        for index in range(8):
            angle = index * math.tau / 8
            x, y = obs_x + math.cos(angle) * 4.0, obs_y + math.sin(angle) * 3.2
            rod(f"Observatory_DeckRailPost_{index}",
                (x, y, obs_z + 3.62), (x, y, obs_z + 4.55),
                .065, metal, .045, 7)

    elif region_id == "drowned_mire":
        peat, wood, _water, _moss, amber, _ground = materials
        hut_sites = [
            (-10.0, 9.0, 0, False), (-5.0, 13.0, 1, False),
            (5.0, 13.0, 2, False), (10.0, 8.0, 3, False),
            (-9.0, 17.0, 4, False), (9.0, 18.0, 5, False),
            (33.2, -29.0, 6, True), (39.0, -27.0, 7, True),
            (45.0, -29.5, 8, True), (36.0, -43.0, 9, True),
        ]
        for x, y, index, outer in hut_sites:
            z = terrain_height(region_id, x, y, 902 + index) + (1.0 if outer else .65)
            floor = z + (.19 if outer else .175)
            width, depth, height = (3.7, 3.0, 2.41) if outer else (3.2, 2.6, 1.925)
            front_y, rear_y = y - depth * .5, y + depth * .5
            for wall, face_y in (("Front", front_y - .08), ("Rear", rear_y + .08)):
                for plank in range(7):
                    plank_x = x - width * .43 + plank * (width * .143)
                    box(f"MireHut_{index}_{wall}Cladding_{plank}",
                        (plank_x, face_y, floor + height * .48),
                        (.075, .08, height * .82),
                        wood if plank % 3 else peat, .012)
                for side in (-1, 1):
                    jamb_x = x + side * (min(1.02, width * .30) * .5 + .05)
                    box(f"MireHut_{index}_{wall}DoorJamb_{side}",
                        (jamb_x, face_y, floor + .78),
                        (.13, .12, 1.62), amber, .02)
                box(f"MireHut_{index}_{wall}Sill",
                    (x, face_y, floor + height * .46),
                    (width * .72, .18, .12), peat, .02)
                box(f"MireHut_{index}_{wall}Lintel",
                    (x, face_y, floor + height * .92),
                    (width * .72, .20, .14), amber, .02)
            for side in (-1, 1):
                face_x = x + side * (width * .5 + .08)
                for plank in range(5):
                    plank_y = y - depth * .38 + plank * (depth * .19)
                    box(f"MireHut_{index}_SideCladding_{side}_{plank}",
                        (face_x, plank_y, floor + height * .48),
                        (.08, .065, height * .82), wood, .012)
                box(f"MireHut_{index}_CornerPost_{side}",
                    (face_x, y, floor + height * .48),
                    (.17, .17, height * .95), peat, .025)
            roof_top = z + (4.1 if outer else 3.25)
            ring(f"MireHut_{index}_RoofEave",
                 (x, y, z + (2.60 if outer else 2.10)),
                 2.02 if outer else 1.75, .075, peat)
            for rafter in range(8):
                angle = rafter * math.tau / 8
                rod(f"MireHut_{index}_RoofRafter_{rafter}",
                    (x + math.cos(angle) * (1.65 if outer else 1.42),
                     y + math.sin(angle) * (1.35 if outer else 1.18),
                     z + (2.45 if outer else 2.02)),
                    (x + math.cos(angle) * .08,
                     y + math.sin(angle) * .08, roof_top - .12),
                    .055, wood, .025, 6)
            balcony_y = front_y - .72
            box(f"MireHut_{index}_BalconyDeck",
                (x, balcony_y, floor + .05), (width * .6, 1.0, .15), wood, .03)
            for side in (-1, 1):
                for post in range(3):
                    post_x = x + side * (width * .29)
                    post_y = balcony_y - .4 + post * .4
                    rod(f"MireHut_{index}_BalconyPost_{side}_{post}",
                        (post_x, post_y, floor + .12), (post_x, post_y, floor + .88),
                        .045, peat, .028, 6)
                rod(f"MireHut_{index}_BalconyRail_{side}",
                    (x + side * width * .29, balcony_y - .4, floor + .84),
                    (x + side * width * .29, balcony_y + .4, floor + .84),
                    .03, amber, .03, 6)
                rod(f"MireHut_{index}_LanternArm_{side}",
                    (x + side * width * .5, front_y - .18, floor + 1.65),
                    (x + side * width * .5, front_y - .48, floor + 1.65),
                    .035, metal, .035, 6)
                ring(f"MireHut_{index}_LanternHoop_{side}",
                     (x + side * width * .5, front_y - .50, floor + 1.38),
                     .19, .035, amber)

        landing_x, landing_y = 39.0, -36.0
        landing_z = terrain_height(region_id, landing_x, landing_y, 901)
        for side in (-1, 1):
            rail_y = landing_y + side * 2.25
            rod(f"ReedwaterDock_Handrail_{side}",
                (landing_x - 8.1, rail_y, landing_z + .93),
                (landing_x + 8.1, rail_y, landing_z + .93),
                .07, wood, .07, 8)
            for post in range(9):
                x = landing_x - 7.8 + post * 1.95
                rod(f"ReedwaterDock_RailPost_{side}_{post}",
                    (x, rail_y, landing_z + .68), (x, rail_y, landing_z + 1.02),
                    .085, peat, .045, 7)
            for cleat in range(4):
                x = landing_x - 6.0 + cleat * 4.0
                box(f"ReedwaterDock_MooringCleat_{side}_{cleat}",
                    (x, landing_y + side * 1.2, landing_z + .98),
                    (.46, .22, .20), metal, .035)
                ring(f"ReedwaterDock_MooringRing_{side}_{cleat}",
                     (x, landing_y + side * 1.2, landing_z + 1.14),
                     .17, .035, amber)
        ferry_x, ferry_y = -40.0, 36.0
        ferry_z = terrain_height(region_id, ferry_x, ferry_y, 920)
        for rib in range(7):
            x = ferry_x - 4.6 + rib * 1.53
            box(f"SunkenFerry_HullRib_{rib}",
                (x, ferry_y - .02, ferry_z + .88),
                (.19, 3.05, .42), wood, .05, rotation=-.12)
        for side in (-1, 1):
            rod(f"SunkenFerry_DeckRail_{side}",
                (ferry_x - 5.3, ferry_y + side * 1.28, ferry_z + 1.72),
                (ferry_x + 5.3, ferry_y + side * 1.28, ferry_z + 1.72),
                .065, wood, .045, 7)
            for post in range(6):
                x = ferry_x - 4.8 + post * 1.9
                rod(f"SunkenFerry_RailPost_{side}_{post}",
                    (x, ferry_y + side * 1.28, ferry_z + .98),
                    (x, ferry_y + side * 1.28, ferry_z + 1.78),
                    .052, peat, .032, 6)

    elif region_id == "hollow_citadel":
        wall_z = 3.6
        for wall in ("West", "East", "South", "North"):
            for section in range(4):
                center = -17.0 + section * 11.3
                if wall in ("West", "East"):
                    x, y = (-18.0 if wall == "West" else 18.0), center
                    course(f"Citadel_{wall}WallCourse_{section}",
                           x, y, wall_z + 3.52, 2.0, 12.0, .23, shadow)
                    for crenel in range(5):
                        cy = center - 4.6 + crenel * 2.3
                        box(f"Citadel_{wall}Crenel_{section}_{crenel}",
                            (x, cy, wall_z + 4.1), (2.15, 1.08, 1.0),
                            stone if crenel % 2 else shadow, .055)
                        box(f"Citadel_{wall}Machicolation_{section}_{crenel}",
                            (x + (-.95 if wall == "West" else .95), cy, wall_z + 2.85),
                            (.42, .45, .42), metal, .035)
                else:
                    x, y = center, (-18.0 if wall == "South" else 18.0)
                    course(f"Citadel_{wall}WallCourse_{section}",
                           x, y, wall_z + 3.52, 12.0, 2.0, .23, shadow)
                    for crenel in range(5):
                        cx = center - 4.6 + crenel * 2.3
                        box(f"Citadel_{wall}Crenel_{section}_{crenel}",
                            (cx, y, wall_z + 4.1), (1.08, 2.15, 1.0),
                            stone if crenel % 2 else shadow, .055)
                        box(f"Citadel_{wall}Machicolation_{section}_{crenel}",
                            (cx, y + (-.95 if wall == "South" else .95), wall_z + 2.85),
                            (.45, .42, .42), metal, .035)
        for x in (-18, 18):
            for y in (-18, 18):
                ring(f"Citadel_TowerFootBand_{x}_{y}", (x, y, 1.15), 2.1, .14, metal)
                for band, z in enumerate((3.2, 6.0, 8.5, 10.8)):
                    ring(f"Citadel_TowerBelt_{x}_{y}_{band}",
                         (x, y, z), 2.02 - band * .11, .095,
                         accent if band == 3 else shadow)
                for fin in range(8):
                    angle = fin * math.tau / 8
                    fx, fy = x + math.cos(angle) * 1.86, y + math.sin(angle) * 1.86
                    rod(f"Citadel_TowerCrownRib_{x}_{y}_{fin}",
                        (fx, fy, 9.5),
                        (x + math.cos(angle) * 1.6,
                         y + math.sin(angle) * 1.6, 12.72),
                        .07, metal, .025, 7)
        for side in (-1, 1):
            x = side * 6.0
            for floor in range(3):
                z = 4.0 + floor * 3.0
                box(f"HollowKeep_FrontWindowFrame_{side}_{floor}",
                    (x, 1.82, z), (1.18, .23, 1.72), shadow, .04)
                box(f"HollowKeep_FrontWindowGlass_{side}_{floor}",
                    (x, 1.66, z), (.74, .06, 1.28), metal, .025)
                box(f"HollowKeep_FrontWindowSill_{side}_{floor}",
                    (x, 1.52, z - .88), (1.42, .42, .18), metal, .035)
                box(f"HollowKeep_ButtressPlate_{side}_{floor}",
                    (side * 6.72, 4.5 + floor * 2.0, 2.8 + floor * 2.1),
                    (.20, 1.1, .30), accent, .025)
        box("HollowKeep_GateArchivolt", (0.0, 1.63, 7.25),
            (4.6, .28, .26), metal, .055)
        for side in (-1, 1):
            box(f"HollowKeep_GateJamb_{side}",
                (side * 2.05, 1.65, 4.7), (.32, .28, 5.1), shadow, .045)
        ring("HollowKeep_GateSeal", (0.0, 1.50, 5.7), 1.38, .105, accent,
             rotation=(math.pi / 2, 0, 0))

        oss_x, oss_y = 39.0, 36.0
        oss_z = terrain_height(region_id, oss_x, oss_y, 1001)
        for side in (-1, 1):
            for index in range(4):
                x, y = oss_x + side * 6.2, oss_y - 4.5 + index * 3.0
                box(f"Ossuary_ColumnBase_{side}_{index}",
                    (x, y, oss_z + .72), (1.1, .92, .52), shadow, .05)
                box(f"Ossuary_ColumnCapital_{side}_{index}",
                    (x, y, oss_z + 5.55), (.98, .92, .32), metal, .045)
                for band in range(3):
                    ring(f"Ossuary_ColumnBand_{side}_{index}_{band}",
                         (x, y, oss_z + 1.2 + band * 1.28),
                         .47, .06, accent if band == 2 else shadow)
        course("Ossuary_LintelCornice", oss_x, oss_y - 4.5,
               oss_z + 5.86, 14.4, .55, .26, stone)
        for index in range(12):
            x = oss_x - 5.5 + (index % 6) * 2.2
            y = oss_y + 1.2 + (index // 6) * 4.0
            z = terrain_height(region_id, x, y, 1002 + index)
            box(f"Ossuary_GraveFrame_{index}",
                (x, y, z + .23), (.98, .50, .12), shadow, .02)
            box(f"Ossuary_GraveNamePlate_{index}",
                (x, y - .18, z + .96), (.48, .035, .38), accent, .012)

        watch_x, watch_y = -40.0, -36.0
        watch_z = terrain_height(region_id, watch_x, watch_y, 1030)
        for side in (-1, 1):
            x = watch_x + side * 3.0
            ring(f"OuterWatch_PillarFootBand_{side}",
                 (x, watch_y, watch_z + .9), .68, .09, metal)
            for band in range(4):
                ring(f"OuterWatch_PillarBand_{side}_{band}",
                     (x + side * band * .12, watch_y + band * .06,
                      watch_z + 2.0 + band * 1.62),
                     .61 - band * .06, .055, accent if band == 3 else shadow)

    added = len(props) - initial_count
    if added < 60:
        raise RuntimeError(
            f"{region_id} architectural art-detail pass produced too few meshes: {added}.")
    for obj in props[initial_count:]:
        obj["eotr_art_role"] = "Authored architectural trim and facade detail"
        obj["eotr_art_region"] = region_id
    return added

def build_ember_scar(collection, materials, rng):
    stone, dark, lava, metal, accent, ground = materials
    terrain = build_terrain("ember_scar", collection, ground)
    props = []
    ash_foliage = pbr_material(
        "EOTR_EmberScar_Foliage", (0.19, 0.105, 0.045, 1),
        metallic=.02, roughness=.96)
    # Sparse scorched grass and ash reeds catch the volcanic gusts.
    for index in range(44):
        x, y = rng.uniform(-25, 25), rng.uniform(-25, 25)
        z = terrain_height("ember_scar", x, y, index)
        h = rng.uniform(.38, .92)
        lean = rng.uniform(-.18, .18)
        props.append(primitive_cylinder(
            f"Ember_AshGrass_{index:02d}", (x, y, z),
            (x + lean, y - lean * .6, z + h), rng.uniform(.035, .075),
            ash_foliage, collection, radius_top=.006, vertices=5))
    # Basalt ribs frame a broken volcanic basin around the central rift.
    for index in range(30):
        angle = index * math.tau / 30
        radius = rng.uniform(12, 23)
        x, y = math.cos(angle) * radius, math.sin(angle) * radius
        height = rng.uniform(2.2, 6.8)
        props.append(primitive_ico(
            f"Basalt_Rib_{index:02d}", (x, y, terrain_height("ember_scar", x, y, index) + height * .36),
            (rng.uniform(.7, 1.45), rng.uniform(.6, 1.25), height),
            dark if index % 3 else stone, collection, 1 if index % 4 == 0 else 2))
    # Obsidian spires and glowing mineral seams create strong silhouette landmarks.
    for index in range(17):
        x, y = rng.uniform(-18, 18), rng.uniform(-18, 18)
        if abs(x) < 4 and -9 < y < 10:
            x += 6 if x >= 0 else -6
        base = terrain_height("ember_scar", x, y, index)
        height = rng.uniform(1.3, 4.8)
        props.append(primitive_cylinder(
            f"Obsidian_Spire_{index:02d}", (x, y, base), (x + rng.uniform(-.7, .7), y, base + height),
            rng.uniform(.35, .7), dark, collection, radius_top=.015, vertices=7))
        props.append(primitive_ico(
            f"Ember_Crystal_{index:02d}", (x, y, base + height * .72),
            (.26, .26, .58), accent, collection, 1))
    # Lava rift: a segmented, glowing channel with mineral banks.
    for index in range(24):
        y = -18 + index * 1.55
        x = math.sin(index * .21) * 2.2
        z = terrain_height("ember_scar", x, y, index) + .12
        props.append(primitive_cube(
            f"Lava_Channel_{index:02d}", (x, y, z),
            (rng.uniform(1.0, 1.5), 1.8, .12), lava, collection,
            bevel=.05, rotation=math.sin(index * .21) * .15))
    # Ancient forge remains: twin pillars, lintel, anvil and broken ring.
    for sign in (-1, 1):
        props.append(primitive_cube("AshenForge_Pillar", (sign * 4.2, 8, 2.4), (.9, 1.1, 4.8), stone, collection))
        props.append(primitive_cube("AshenForge_RunePanel", (sign * 4.2, 7.42, 2.7), (.36, .08, 1.7), metal, collection))
    props.append(primitive_cube("AshenForge_Lintel", (0, 8, 4.7), (8.7, 1.0, .65), dark, collection))
    props.append(primitive_torus("AshenForge_BrokenRiftRing", (0, 7.35, 3.1), 1.35, .11, accent, collection, (math.pi / 2, 0, 0)))
    props.append(primitive_cube("AshenForge_Anvil", (0, 3.8, 1.2), (2.2, 1.4, 1.2), metal, collection))
    # Rock clusters give readable foreground framing at multiple scales.
    for index in range(70):
        x, y = rng.uniform(-25, 25), rng.uniform(-25, 25)
        z = terrain_height("ember_scar", x, y, index)
        size = rng.uniform(.25, 1.15)
        props.append(primitive_ico(
            f"Scoria_Rock_{index:02d}", (x, y, z + size * .3),
            (size, size * rng.uniform(.6, 1.1), size * rng.uniform(.5, 1.2)),
            stone if index % 4 else dark, collection, 1))
    spawn = (-18.0, -18.0, .7)
    add_path(collection, metal, [(-18,-18,1),(-13,-13,1.1),(-8,-7,1.2),(-3,0,1.1)], 1.9, "EmberApproach")

    # The new outer Ashwatch outpost makes the region a traversable landscape,
    # not a single central arena. The elevated platform, smelter, ore stacks and
    # beacon are separately authored meshes with the same source PBR materials.
    watch_x, watch_y = 38.0, 34.0
    watch_z = terrain_height("ember_scar", watch_x, watch_y, 701)
    props.append(primitive_cube(
        "Ember_Ashwatch_Platform", (watch_x, watch_y, watch_z + .42),
        (10.5, 8.5, .62), dark, collection, .12))
    for sx in (-4.1, 4.1):
        for sy in (-3.1, 3.1):
            props.append(primitive_cube(
                "Ember_Ashwatch_Pillar", (watch_x + sx, watch_y + sy, watch_z + 3.0),
                (.72, .72, 5.5), stone, collection, .06))
    props.append(primitive_cube(
        "Ember_Ashwatch_Roof", (watch_x, watch_y, watch_z + 6.0),
        (11.6, 9.4, .62), metal, collection, .10))
    props.append(primitive_torus(
        "Ember_Ashwatch_RiftBeacon", (watch_x, watch_y, watch_z + 7.15),
        1.25, .13, accent, collection))
    props.append(primitive_cylinder(
        "Ember_Ashwatch_BeaconSpire",
        (watch_x, watch_y, watch_z + 6.0),
        (watch_x, watch_y, watch_z + 9.3),
        .34, accent, collection, .02, 8))
    for index, (ox, oy) in enumerate(((-3.0, -1.5), (2.8, -1.2), (0.0, 2.4))):
        props.append(primitive_ico(
            f"Ember_Ashwatch_OreStack_{index}",
            (watch_x + ox, watch_y + oy, watch_z + .95),
            (1.1, .85, .75), accent if index == 1 else stone, collection, 2))
    mine_x, mine_y = -40.0, 34.0
    mine_z = terrain_height("ember_scar", mine_x, mine_y, 702)
    props.append(primitive_cube(
        "Ember_ObsidianMine_Foundation", (mine_x, mine_y, mine_z + .38),
        (9.0, 6.5, .6), dark, collection, .08))
    for sign in (-1, 1):
        props.append(primitive_cylinder(
            "Ember_ObsidianMine_ArchPillar",
            (mine_x + sign * 3.1, mine_y, mine_z + .55),
            (mine_x + sign * 3.1, mine_y, mine_z + 4.8),
            .34, metal, collection, .22, 9))
    props.append(primitive_cube(
        "Ember_ObsidianMine_Lintel", (mine_x, mine_y, mine_z + 4.65),
        (7.0, .9, .62), stone, collection, .06))
    props.append(primitive_cube(
        "Ember_ObsidianMine_DarkEntrance", (mine_x, mine_y - .10, mine_z + 2.35),
        (4.7, .16, 4.1), dark, collection, .04))
    ember_outer_route = [
        (-3.0, 0.0, terrain_height("ember_scar", -3.0, 0.0, 703) + .18),
        (10.0, 12.0, terrain_height("ember_scar", 10.0, 12.0, 704) + .18),
        (24.0, 23.0, terrain_height("ember_scar", 24.0, 23.0, 705) + .18),
        (38.0, 34.0, watch_z + .18),
    ]
    add_path(collection, metal, ember_outer_route, 2.1, "Ember_Ashwatch_Route")
    ember_mine_route = [
        (-3.0, 0.0, terrain_height("ember_scar", -3.0, 0.0, 706) + .18),
        (-17.0, 12.0, terrain_height("ember_scar", -17.0, 12.0, 707) + .18),
        (-29.0, 25.0, terrain_height("ember_scar", -29.0, 25.0, 708) + .18),
        (mine_x, mine_y, mine_z + .18),
    ]
    add_path(collection, metal, ember_mine_route, 1.9, "Ember_ObsidianMine_Route")
    add_architectural_detail_pass("ember_scar", collection, materials, rng, props)
    return terrain, props, spawn


def build_frostveil(collection, materials, rng):
    snow, ice, deep_ice, crystal, metal, ground = materials
    terrain = build_terrain("frostveil", collection, ground, resolution=168, extent=112.0)
    props = []
    frost_foliage = pbr_material(
        "EOTR_Frostveil_Foliage", (0.055, 0.19, 0.20, 1),
        metallic=.02, roughness=.92)
    # Alpine peaks and hanging glacial fins ring the central frozen basin.
    for index in range(24):
        angle = index * math.tau / 24
        radius = rng.uniform(17, 25)
        x, y = math.cos(angle) * radius, math.sin(angle) * radius
        h = rng.uniform(4.5, 10.0)
        z = terrain_height("frostveil", x, y, index)
        props.append(primitive_ico(
            f"Glacier_Peak_{index:02d}", (x, y, z + h * .35),
            (rng.uniform(1.3, 2.6), rng.uniform(1.2, 2.5), h),
            snow if index % 3 else deep_ice, collection, 2))
        props.append(primitive_cylinder(
            f"Ice_Shard_{index:02d}", (x, y, z), (x - .3, y + .2, z + h * .85),
            rng.uniform(.22, .48), crystal, collection, radius_top=.01, vertices=6))
    # Frozen lake is made from overlapping broad plates with subtle height steps.
    for index in range(9):
        x = rng.uniform(-5.5, 5.5)
        y = rng.uniform(-7.0, 7.0)
        props.append(primitive_cube(
            f"Frozen_Lake_Plate_{index:02d}", (x, y, .32 + index * .012),
            (rng.uniform(3.2, 5.4), rng.uniform(2.1, 3.6), .10),
            ice if index % 2 else deep_ice, collection, bevel=.13, rotation=rng.uniform(-.16,.16)))
    # Ice arches mark the sanctuary route.
    for index, x in enumerate((-8.5, -2.8, 2.8, 8.5)):
        props.append(primitive_cylinder(f"Ice_Arch_Left_{index}", (x-1.9, 10, .5), (x-2.4, 10, 4.8), .34, deep_ice, collection, .14, 9))
        props.append(primitive_cylinder(f"Ice_Arch_Right_{index}", (x+1.9, 10, .5), (x+2.4, 10, 4.8), .34, deep_ice, collection, .14, 9))
        props.append(primitive_cube(f"Ice_Arch_Cap_{index}", (x, 10, 4.8), (4.9, .68, .52), snow, collection, bevel=.08))
    # Frost pines: layered tapered boughs and dark trunks.
    for index in range(32):
        x, y = rng.choice((-1,1)) * rng.uniform(10,24), rng.uniform(-22,22)
        z = terrain_height("frostveil", x, y, index)
        h = rng.uniform(3.5, 6.5)
        props.append(primitive_cylinder(f"FrostPine_Trunk_{index}", (x,y,z), (x,y,z+h), .20, metal, collection, .08, 8))
        for tier in range(4):
            tier_z = z + h * (.35 + tier * .15)
            tier_scale = 1.1 - tier * .17
            props.append(primitive_cylinder(
                f"FrostPine_Bough_{index}_{tier}", (x,y,tier_z-.8*tier_scale),
                (x,y,tier_z+.95*tier_scale), .86*tier_scale,
                snow if tier == 3 else frost_foliage,
                collection, .015, 7))
    # Shattered crown altar and a ring of blue crystals.
    props.append(primitive_cube("Frostveil_Altar_Base", (0, 12, .65), (5.8, 3.4, .65), deep_ice, collection))
    props.append(primitive_cube("Frostveil_Altar_Top", (0, 12, 1.15), (3.8, 2.5, .35), snow, collection))
    props.append(primitive_torus("Frostveil_Crown_Ring", (0, 11.8, 3.6), 1.6, .12, crystal, collection, (math.pi/2,0,0)))
    for index in range(12):
        angle = index * math.tau / 12
        x, y = math.cos(angle)*3.7, 12+math.sin(angle)*3.1
        z = terrain_height("frostveil",x,y,index)
        props.append(primitive_ico(f"Crown_Crystal_{index}", (x,y,z+1.2), (.35,.35,1.5), crystal, collection, 1))
    spawn=(-18.0,-17.0,.7)
    add_path(collection, snow, [(-18,-17,1),(-12,-12,1.4),(-7,-5,1.0),(0,2,.7)], 2.1, "Frostveil_Path")

    # Outer Windward Monastery: an elevated destination beyond the central ice
    # basin, built from stone/ice arches, buttresses, roof plates and blue crystals.
    mon_x, mon_y = -39.0, 36.0
    mon_z = terrain_height("frostveil", mon_x, mon_y, 811)
    props.append(primitive_cube(
        "Frostveil_WindwardMonastery_Court", (mon_x, mon_y, mon_z + .32),
        (14.5, 11.5, .55), deep_ice, collection, .12))
    for sx in (-5.0, 5.0):
        for sy in (-3.6, 3.6):
            props.append(primitive_cylinder(
                "Frostveil_WindwardMonastery_Tower",
                (mon_x + sx, mon_y + sy, mon_z + .6),
                (mon_x + sx, mon_y + sy, mon_z + 7.2),
                .78, ice, collection, .38, 10))
            props.append(primitive_torus(
                "Frostveil_WindwardMonastery_Rune",
                (mon_x + sx, mon_y + sy, mon_z + 5.3),
                .92, .10, crystal, collection))
    props.append(primitive_cube(
        "Frostveil_WindwardMonastery_Roof", (mon_x, mon_y, mon_z + 6.3),
        (12.2, 9.2, .55), snow, collection, .08))
    props.append(primitive_cube(
        "Frostveil_WindwardMonastery_Door", (mon_x, mon_y - 5.82, mon_z + 2.3),
        (3.2, .16, 4.4), metal, collection, .04))
    for index in range(9):
        x = mon_x - 5.4 + index * 1.35
        z = terrain_height("frostveil", x, mon_y - 7.5, 812 + index)
        props.append(primitive_ico(
            f"Frostveil_WindwardMonastery_Crystal_{index:02d}",
            (x, mon_y - 7.5, z + 1.1),
            (.28, .28, rng.uniform(.7, 1.6)), crystal, collection, 2))
    # A separate ridge observatory creates a second skyline target.
    obs_x, obs_y = 39.0, -36.0
    obs_z = terrain_height("frostveil", obs_x, obs_y, 830)
    props.append(primitive_cylinder(
        "Frostveil_WindwardObservatory_Base",
        (obs_x, obs_y, obs_z), (obs_x, obs_y, obs_z + 7.8),
        2.2, deep_ice, collection, 1.35, 12))
    props.append(primitive_torus(
        "Frostveil_WindwardObservatory_AuroraRing",
        (obs_x, obs_y, obs_z + 7.9), 3.4, .16, crystal, collection))
    props.append(primitive_cube(
        "Frostveil_WindwardObservatory_Deck",
        (obs_x, obs_y, obs_z + 3.4), (8.8, 7.0, .42), metal, collection, .06))
    frost_monastery_route = [
        (0.0, 2.0, terrain_height("frostveil", 0.0, 2.0, 831) + .18),
        (-16.0, 15.0, terrain_height("frostveil", -16.0, 15.0, 832) + .18),
        (-27.0, 26.0, terrain_height("frostveil", -27.0, 26.0, 833) + .18),
        (mon_x, mon_y, mon_z + .18),
    ]
    add_path(collection, snow, frost_monastery_route, 2.2, "Frostveil_Monastery_Route")
    frost_observatory_route = [
        (0.0, 2.0, terrain_height("frostveil", 0.0, 2.0, 834) + .18),
        (16.0, -12.0, terrain_height("frostveil", 16.0, -12.0, 835) + .18),
        (28.0, -26.0, terrain_height("frostveil", 28.0, -26.0, 836) + .18),
        (obs_x, obs_y, obs_z + .18),
    ]
    add_path(collection, snow, frost_observatory_route, 1.9, "Frostveil_Observatory_Route")
    add_architectural_detail_pass("frostveil", collection, materials, rng, props)
    return terrain, props, spawn


def add_stilt_hut_interior(
    props, prefix, x, y, floor_z, width, depth, height,
    wall_material, wood_material, trim_material, accent_material,
    collection, variant=0
):
    """Build a dressed stilt hut with a real doorway gap and an open rear window."""
    thickness = 0.14
    door_width = min(1.02, width * 0.30)
    door_height = min(1.72, height * 0.74)
    front_y = y - depth * 0.5
    back_y = y + depth * 0.5
    wall_center_z = floor_z + height * 0.5

    # The front wall is split around the doorway rather than sealing the hut
    # with the previous single solid cube.
    front_segment_width = (width - door_width) * 0.5
    for side in (-1, 1):
        props.append(primitive_cube(
            f"{prefix}_FrontWall_{side}",
            (x + side * (door_width * 0.5 + front_segment_width * 0.5),
             front_y + thickness * 0.5, wall_center_z),
            (front_segment_width, thickness, height),
            wall_material, collection, .035))
        props.append(primitive_cube(
            f"{prefix}_SideWall_{side}",
            (x + side * (width * 0.5 - thickness * 0.5), y, wall_center_z),
            (thickness, depth, height),
            wall_material, collection, .035))

    header_height = max(.22, height - door_height)
    props.append(primitive_cube(
        f"{prefix}_DoorHeader",
        (x, front_y + thickness * 0.5,
         floor_z + door_height + header_height * 0.5),
        (door_width + thickness, thickness, header_height),
        wood_material, collection, .025))

    # A rear opening admits daylight and makes the room readable from the village path.
    window_width = min(.82, width * .25)
    window_sill = min(1.02, height * .48)
    window_height = min(.62, max(.42, height - window_sill - .30))
    rear_segment_width = (width - window_width) * 0.5
    for side in (-1, 1):
        props.append(primitive_cube(
            f"{prefix}_RearWall_{side}",
            (x + side * (window_width * 0.5 + rear_segment_width * 0.5),
             back_y - thickness * 0.5, wall_center_z),
            (rear_segment_width, thickness, height),
            wall_material, collection, .035))
    props.append(primitive_cube(
        f"{prefix}_RearWindowSill",
        (x, back_y - thickness * 0.5, floor_z + window_sill * 0.5),
        (window_width, thickness, window_sill),
        wall_material, collection, .025))
    top_height = max(.18, height - window_sill - window_height)
    props.append(primitive_cube(
        f"{prefix}_RearWindowLintel",
        (x, back_y - thickness * 0.5,
         floor_z + window_sill + window_height + top_height * 0.5),
        (window_width, thickness, top_height),
        wall_material, collection, .025))

    # Timber posts and window/door trim articulate the shell.
    for side in (-1, 1):
        post_x = x + side * (door_width * 0.5 + .055)
        props.append(primitive_cylinder(
            f"{prefix}_DoorJamb_{side}",
            (post_x, front_y - .025, floor_z),
            (post_x, front_y - .025, floor_z + door_height + .03),
            .075, wood_material, collection, .065, 8))
        frame_x = x + side * (window_width * 0.5)
        props.append(primitive_cube(
            f"{prefix}_WindowFrame_{side}",
            (frame_x, back_y - thickness - .025,
             floor_z + window_sill + window_height * .5),
            (.075, .075, window_height + .12),
            wood_material, collection, .018))
    props.append(primitive_cube(
        f"{prefix}_WindowFrameTop",
        (x, back_y - thickness - .025,
         floor_z + window_sill + window_height),
        (window_width + .12, .075, .075),
        wood_material, collection, .018))
    props.append(primitive_cube(
        f"{prefix}_WindowFrameBottom",
        (x, back_y - thickness - .025, floor_z + window_sill),
        (window_width + .12, .075, .075),
        wood_material, collection, .018))

    # The door is left ajar, attached at one jamb rather than shown as a flat decal.
    angle = .72 if variant % 2 == 0 else -.72
    hinge_x = x - door_width * .5
    hinge_y = front_y - .055
    door_center_x = hinge_x + math.cos(angle) * door_width * .5
    door_center_y = hinge_y + math.sin(angle) * door_width * .5
    props.append(primitive_cube(
        f"{prefix}_OpenDoorLeaf",
        (door_center_x, door_center_y, floor_z + door_height * .5),
        (door_width, .10, door_height),
        wood_material, collection, .025, rotation=angle))
    props.append(primitive_ico(
        f"{prefix}_DoorHandle",
        (door_center_x + .23, door_center_y - .075,
         floor_z + door_height * .52),
        (.065, .045, .065), trim_material, collection, 1))

    # Interior work table and hand-built legs.
    props.append(primitive_cube(
        f"{prefix}_WovenFloorMat",
        (x, y - .12, floor_z + .205),
        (1.25, .82, .055), trim_material, collection, .035))
    table_x = x + (.47 if variant % 2 == 0 else -.47)
    table_y = y + .16
    table_top_z = floor_z + .78
    props.append(primitive_cube(
        f"{prefix}_WorkTableTop",
        (table_x, table_y, table_top_z),
        (1.02, .68, .13), wood_material, collection, .035))
    for leg_x in (-.40, .40):
        for leg_y in (-.25, .25):
            props.append(primitive_cylinder(
                f"{prefix}_WorkTableLeg_{leg_x}_{leg_y}",
                (table_x + leg_x, table_y + leg_y, floor_z + .20),
                (table_x + leg_x, table_y + leg_y, table_top_z - .055),
                .055, wood_material, collection, .045, 7))

    # Bench, rear shelf, chest and storage fittings fill the small interior.
    bench_x = x - (.90 if variant % 2 == 0 else -.90)
    props.append(primitive_cube(
        f"{prefix}_BenchSeat",
        (bench_x, y + .05, floor_z + .49),
        (.58, 1.12, .13), wood_material, collection, .035))
    for bench_y in (-.42, .42):
        props.append(primitive_cylinder(
            f"{prefix}_BenchLeg_{bench_y}",
            (bench_x, y + .05 + bench_y, floor_z + .19),
            (bench_x, y + .05 + bench_y, floor_z + .44),
            .055, wood_material, collection, .045, 7))
    props.append(primitive_cube(
        f"{prefix}_RearShelf",
        (x, back_y - .29, floor_z + 1.36),
        (1.05, .24, .12), wood_material, collection, .025))
    chest_x = x + (.90 if variant % 2 == 0 else -.90)
    props.append(primitive_cube(
        f"{prefix}_SupplyChest",
        (chest_x, y + .77, floor_z + .43),
        (.62, .55, .48), wall_material, collection, .04))
    props.append(primitive_cube(
        f"{prefix}_SupplyChestLid",
        (chest_x, y + .77, floor_z + .69),
        (.68, .59, .09), trim_material, collection, .025))

    # Warm hanging lantern and ceramic vessels provide clear interior silhouettes.
    props.append(primitive_cylinder(
        f"{prefix}_LanternCord",
        (x, y + .08, floor_z + height - .08),
        (x, y + .08, floor_z + height - .60),
        .025, wood_material, collection, .018, 6))
    props.append(primitive_ico(
        f"{prefix}_HangingLantern",
        (x, y + .08, floor_z + height - .73),
        (.19, .19, .24), accent_material, collection, 2))
    for side in (-1, 1):
        vessel_x = x + side * .99
        vessel_y = y - .50
        props.append(primitive_cylinder(
            f"{prefix}_CeramicVessel_{side}",
            (vessel_x, vessel_y, floor_z + .20),
            (vessel_x, vessel_y, floor_z + .57),
            .19, trim_material, collection, .24, 10))
        props.append(primitive_torus(
            f"{prefix}_VesselRim_{side}",
            (vessel_x, vessel_y, floor_z + .56),
            .205, .035, wood_material, collection))
    for bundle in range(3):
        bundle_x = x - .35 + bundle * .35
        props.append(primitive_cylinder(
            f"{prefix}_DryingHerb_{bundle}",
            (bundle_x, back_y - .43, floor_z + 1.65),
            (bundle_x + .06, back_y - .43, floor_z + 1.95),
            .045, accent_material, collection, .012, 6))


def build_drowned_mire(collection, materials, rng):
    peat, wood, _water, _moss, amber, ground = materials
    water = pbr_material(
        "EOTR_DrownedMire_Water", (0.018, 0.105, 0.12, 1),
        metallic=.48, roughness=.17)
    moss = pbr_material(
        "EOTR_DrownedMire_Foliage", (0.055, 0.22, 0.105, 1),
        metallic=.015, roughness=.94)
    terrain = build_terrain("drowned_mire", collection, ground, resolution=160, extent=112.0)
    props=[]
    # Water basins break the low wetland into islands and narrow causeways.
    for index in range(22):
        x,y=rng.uniform(-21,21),rng.uniform(-21,21)
        if abs(x)<4 and -6<y<8:
            x += 7 if x>=0 else -7
        z=terrain_height("drowned_mire",x,y,index)+.02
        props.append(primitive_cylinder(
            f"Mire_Pool_{index:02d}",(x,y,z),(x,y,z+.025),rng.uniform(1.6,3.6),
            water,collection,radius_top=rng.uniform(1.4,3.3),vertices=24))
    # Mangrove trees with splayed roots and layered crowns.
    for index in range(22):
        x,y=rng.choice((-1,1))*rng.uniform(8,23),rng.uniform(-22,22)
        z=terrain_height("drowned_mire",x,y,index)
        h=rng.uniform(3.8,6.8)
        props.append(primitive_cylinder(f"Mangrove_Trunk_{index}",(x,y,z),(x,y,z+h),.28,wood,collection,.16,10))
        for root in range(4):
            angle=root*math.tau/4
            props.append(primitive_cylinder(
                f"Mangrove_Root_{index}_{root}",
                (x+math.cos(angle)*1.1,y+math.sin(angle)*1.1,z+.1),
                (x,y,z+h*.55),.14,wood,collection,.07,8))
        for crown in range(4):
            angle=crown*math.tau/4
            props.append(primitive_ico(
                f"Mire_Canopy_{index}_{crown}",
                (x+math.cos(angle)*.8,y+math.sin(angle)*.8,z+h*.82),
                (1.2,1.0,.8),moss,collection,2))
    # Stilt village: clustered huts, stilts, raised platforms and walkways.
    for index,(x,y) in enumerate(((-10,9),(-5,13),(5,13),(10,8),(-9,17),(9,18))):
        z=terrain_height("drowned_mire",x,y,index)+.65
        props.append(primitive_cube(f"MireHut_Platform_{index}",(x,y,z),(4.1,3.5,.35),wood,collection,.06))
        for post in range(4):
            sx=x+(-1.55 if post%2==0 else 1.55)
            sy=y+(-1.2 if post<2 else 1.2)
            props.append(primitive_cylinder(f"MireHut_Stilt_{index}_{post}",(sx,sy,z-2.4),(sx,sy,z),.12,wood,collection,.10,8))
        add_stilt_hut_interior(
            props, f"MireHut_{index}", x, y, z + .175,
            3.2, 2.6, 1.925, peat, wood, amber, moss,
            collection, variant=index)
        props.append(primitive_cylinder(f"MireHut_Roof_{index}",(x,y,z+2.1),(x,y,z+3.25),1.9,wood,collection,0,6))
    # Reed fields and bioluminescent fungi.
    for index in range(75):
        x,y=rng.uniform(-24,24),rng.uniform(-24,24)
        z=terrain_height("drowned_mire",x,y,index)
        h=rng.uniform(.65,1.65)
        props.append(primitive_cylinder(f"Mire_Reed_{index}",(x,y,z),(x+rng.uniform(-.2,.2),y,z+h),.045,moss,collection,.008,6))
    for index in range(25):
        x,y=rng.uniform(-22,22),rng.uniform(-22,22)
        z=terrain_height("drowned_mire",x,y,index)
        props.append(primitive_cylinder(f"Mire_Mushroom_Stem_{index}",(x,y,z),(x,y,z+.55),.07,peat,collection,.06,8))
        props.append(primitive_ico(f"Mire_Mushroom_Cap_{index}",(x,y,z+.62),(.38,.38,.16),amber,collection,2))
    spawn=(-18.0,-17.0,.55)
    add_path(collection,wood,[(-18,-17,.8),(-12,-12,1),(-7,-5,.8),(0,2,.6)],2.1,"Mire_Boardwalk")

    # Outer Reedwater Landing expands the wetland into a real traversal space.
    landing_x, landing_y = 39.0, -36.0
    landing_z = terrain_height("drowned_mire", landing_x, landing_y, 901)
    props.append(primitive_cube(
        "Mire_ReedwaterLanding_MainDock", (landing_x, landing_y, landing_z + .72),
        (17.0, 5.2, .38), wood, collection, .06))
    for side in (-1, 1):
        for index in range(6):
            x = landing_x - 7.0 + index * 2.8
            props.append(primitive_cylinder(
                "Mire_ReedwaterLanding_DockPost",
                (x, landing_y + side * 1.9, landing_z - 1.7),
                (x, landing_y + side * 1.9, landing_z + .72),
                .15, peat, collection, .12, 8))
    for index, (ox, oy) in enumerate(((-5.8, 7.0), (0.0, 9.0), (6.0, 6.5), (-3.0, -7.0))):
        x, y = landing_x + ox, landing_y + oy
        z = terrain_height("drowned_mire", x, y, 902 + index) + 1.0
        props.append(primitive_cube(
            f"Mire_ReedwaterLanding_HutPlatform_{index}",
            (x, y, z), (5.2, 4.4, .38), wood, collection, .06))
        for post in range(4):
            px = x + (-2.0 if post % 2 == 0 else 2.0)
            py = y + (-1.5 if post < 2 else 1.5)
            props.append(primitive_cylinder(
                f"Mire_ReedwaterLanding_Stilt_{index}_{post}",
                (px, py, z - 3.0), (px, py, z),
                .13, peat, collection, .10, 8))
        add_stilt_hut_interior(
            props, f"Mire_ReedwaterLanding_Hut_{index}", x, y, z + .19,
            3.7, 3.0, 2.41, wood, peat, amber, moss,
            collection, variant=index + 6)
        props.append(primitive_cylinder(
            f"Mire_ReedwaterLanding_Roof_{index}",
            (x, y, z + 2.6), (x, y, z + 4.1),
            2.2, peat, collection, .03, 6))
    # An abandoned ferry and broken mast mark the western marsh edge.
    ferry_x, ferry_y = -40.0, 36.0
    ferry_z = terrain_height("drowned_mire", ferry_x, ferry_y, 920)
    props.append(primitive_cube(
        "Mire_SunkenFerry_Hull", (ferry_x, ferry_y, ferry_z + .72),
        (11.0, 3.2, .75), peat, collection, .18, rotation=-.12))
    props.append(primitive_cylinder(
        "Mire_SunkenFerry_Mast",
        (ferry_x, ferry_y, ferry_z + .8),
        (ferry_x - .6, ferry_y + .2, ferry_z + 9.0),
        .22, wood, collection, .08, 10))
    props.append(primitive_cube(
        "Mire_SunkenFerry_TornSail",
        (ferry_x - .4, ferry_y + .1, ferry_z + 6.0),
        (3.2, .18, 4.8), amber, collection, .03, rotation=.12))
    mire_landing_route = [
        (0.0, 2.0, terrain_height("drowned_mire", 0.0, 2.0, 921) + .28),
        (16.0, -12.0, terrain_height("drowned_mire", 16.0, -12.0, 922) + .28),
        (27.0, -26.0, terrain_height("drowned_mire", 27.0, -26.0, 923) + .28),
        (landing_x, landing_y, landing_z + .28),
    ]
    add_path(collection, wood, mire_landing_route, 2.0, "Mire_ReedwaterLanding_Boardwalk")
    mire_ferry_route = [
        (0.0, 2.0, terrain_height("drowned_mire", 0.0, 2.0, 924) + .25),
        (-16.0, 16.0, terrain_height("drowned_mire", -16.0, 16.0, 925) + .25),
        (-28.0, 27.0, terrain_height("drowned_mire", -28.0, 27.0, 926) + .25),
        (ferry_x, ferry_y, ferry_z + .25),
    ]
    add_path(collection, wood, mire_ferry_route, 1.8, "Mire_SunkenFerry_Boardwalk")
    add_architectural_detail_pass("drowned_mire", collection, materials, rng, props)
    return terrain,props,spawn


def build_hollow_citadel(collection, materials, rng):
    basalt, stone, shadow, rune, metal, ground=materials
    terrain=build_terrain("hollow_citadel",collection,ground,resolution=160,extent=112.0)
    props=[]
    rift_foliage = pbr_material(
        "EOTR_HollowCitadel_Foliage", (0.105, 0.095, 0.15, 1),
        metallic=.04, roughness=.9)
    # Dark root-vines reclaim broken stone and respond subtly to Rift wind.
    for index in range(34):
        x = rng.choice((-1, 1)) * rng.uniform(10, 21)
        y = rng.uniform(-17, 17)
        z = terrain_height("hollow_citadel", x, y, index)
        height = rng.uniform(.55, 1.8)
        bend = rng.uniform(-.35, .35)
        props.append(primitive_cylinder(
            f"Citadel_RiftRoot_{index:02d}", (x, y, z),
            (x + bend, y + bend * .35, z + height),
            rng.uniform(.055, .12), rift_foliage, collection, .012, 6))
    # Outer curtain walls, crenellations and four gate towers.
    wall_z=3.6
    for index in range(4):
        y=-17+index*11.3
        props.append(primitive_cube(f"Citadel_WestWall_{index}",(-18,y,wall_z),(1.7,11.6,7.2),stone,collection,.08))
        props.append(primitive_cube(f"Citadel_EastWall_{index}",(18,y,wall_z),(1.7,11.6,7.2),stone,collection,.08))
        x=-17+index*11.3
        props.append(primitive_cube(f"Citadel_SouthWall_{index}",(x,-18,wall_z),(11.6,1.7,7.2),stone,collection,.08))
        props.append(primitive_cube(f"Citadel_NorthWall_{index}",(x,18,wall_z),(11.6,1.7,7.2),stone,collection,.08))
    for x in (-18,18):
        for y in (-18,18):
            props.append(primitive_cylinder("Citadel_CornerTower",(x,y,0),(x,y,10.5),2.0,basalt,collection,1.65,12))
            props.append(primitive_cylinder("Citadel_TowerCap",(x,y,10.3),(x,y,12.8),2.2,shadow,collection,0,8))
            props.append(primitive_torus("Citadel_Tower_Rune",(x,y,7.8),1.5,.10,rune,collection))
    # Inner keep with stepped plinth, towers, gate and buttresses.
    props.append(primitive_cube("HollowKeep_Base",(0,7,1.2),(19,14,2.4),shadow,collection,.12))
    props.append(primitive_cube("HollowKeep_Main",(0,7,6.2),(13,10,8.2),basalt,collection,.12))
    props.append(primitive_cube("HollowKeep_Gate",(0,1.85,4.6),(3.4,.25,5.8),metal,collection,.05))
    for sign in (-1,1):
        props.append(primitive_cylinder("HollowKeep_Tower",(sign*6,7,8),(sign*6,7,15),1.55,stone,collection,1.15,12))
        props.append(primitive_cylinder("HollowKeep_Spire",(sign*6,7,14.5),(sign*6,7,18),1.25,shadow,collection,.015,9))
        for level in range(4):
            props.append(primitive_cube("HollowKeep_Buttress",(sign*6.6,4+level*2,2.5+level*2.2),(.8,1.0,2.3),stone,collection,.05))
    # Central Abyss Seal and the monumental Rift Gate.
    # The ground seal anchors the scene; the broken vertical ring becomes the
    # dominant skyline landmark visible from the approach and region overview.
    props.append(primitive_torus(
        "Citadel_AbyssSeal", (0, -3, .42), 5.4, .28, rune,
        collection, (math.pi / 2, 0, 0)))
    portal_centre = Vector((0.0, -3.2, 9.0))
    portal_plane_y = -3.45

    # Animated portal membrane sits behind the basalt/rune rings. Its material is
    # replaced by a small, sampler-free mobile vortex shader during Godot import.
    portal_material = pbr_material(
        "EOTR_HollowCitadel_RiftPortal", (0.19, 0.035, 0.62, 1),
        metallic=.04, roughness=.22,
        emission=(0.31, 0.055, 1.0, 1), emission_strength=2.2)
    bpy.ops.mesh.primitive_plane_add(
        size=15.05,
        location=(0, portal_plane_y + .20, portal_centre.z),
        rotation=(math.pi / 2, 0, 0))
    portal_surface = move_to_collection(bpy.context.object, collection)
    portal_surface.name = "Citadel_RiftGate_PortalSurface"
    portal_surface.data.name = "Citadel_RiftGate_PortalSurface_Mesh"
    portal_surface.data.materials.append(portal_material)
    props.append(portal_surface)

    # Broken basalt outer ring: deliberate missing arcs keep the silhouette
    # irregular instead of reading as a perfect low-poly torus.
    for index in range(28):
        angle_a = index * math.tau / 28 + .018
        angle_b = (index + 1) * math.tau / 28 - .018
        if index in {3, 4, 11, 18, 19, 25}:
            continue
        radius = 8.6
        start = (
            math.cos(angle_a) * radius,
            portal_plane_y,
            portal_centre.z + math.sin(angle_a) * radius,
        )
        end = (
            math.cos(angle_b) * radius,
            portal_plane_y,
            portal_centre.z + math.sin(angle_b) * radius,
        )
        props.append(primitive_cylinder(
            f"Citadel_RiftGate_BasaltArc_{index:02d}",
            start, end, .36 if index % 3 else .48,
            basalt if index % 2 else stone, collection,
            radius_top=.30, vertices=10))

    # A finer inner rune circuit, split at four intentional breaks.
    for index in range(32):
        angle_a = index * math.tau / 32 + .014
        angle_b = (index + 1) * math.tau / 32 - .014
        if index in {7, 8, 23, 24}:
            continue
        radius = 7.55
        start = (
            math.cos(angle_a) * radius,
            portal_plane_y - .14,
            portal_centre.z + math.sin(angle_a) * radius,
        )
        end = (
            math.cos(angle_b) * radius,
            portal_plane_y - .14,
            portal_centre.z + math.sin(angle_b) * radius,
        )
        props.append(primitive_cylinder(
            f"Citadel_RiftGate_RuneArc_{index:02d}",
            start, end, .095, rune, collection,
            radius_top=.095, vertices=7))

    # Four monumental anchors tie the floating ring back into the ruined plaza.
    for sign in (-1, 1):
        for depth in (0, 1):
            x = sign * (8.8 + depth * .7)
            props.append(primitive_cylinder(
                f"Citadel_RiftGate_Anchor_{sign}_{depth}",
                (x, portal_plane_y + .5, .35),
                (x * .84, portal_plane_y + .5, 8.4 + depth * .8),
                .42 if depth == 0 else .22,
                shadow if depth == 0 else metal, collection,
                radius_top=.18, vertices=9))
        props.append(primitive_cube(
            f"Citadel_RiftGate_Foundation_{sign}",
            (sign * 8.7, portal_plane_y + .35, .75),
            (2.4, 2.1, 1.45), basalt, collection, .12))

    # Three layered energy rings and a suspended Rift heart form the portal core.
    for index, (radius, thickness, y_offset) in enumerate((
        (2.45, .16, -.22), (1.68, .105, -.38), (.94, .07, -.52)
    )):
        props.append(primitive_torus(
            f"Citadel_RiftGate_EnergyLoop_{index}",
            (0, portal_plane_y + y_offset, 9.0),
            radius, thickness, rune, collection, (math.pi / 2, 0, 0)))
    props.append(primitive_ico(
        "Citadel_RiftGate_Heart",
        (0, portal_plane_y - .72, 9.0),
        (1.25, .34, 2.45), rune, collection, 3))
    props.append(primitive_ico(
        "Citadel_RiftGate_HeartCore",
        (0, portal_plane_y - .94, 9.0),
        (.46, .20, 1.15), metal, collection, 2))

    # Floating fractured debris follows an offset spiral around the energy core.
    for index in range(26):
        angle = index * math.tau / 26
        radius = rng.uniform(3.2, 7.0)
        x = math.cos(angle * 1.35) * radius
        z = portal_centre.z + math.sin(angle * 1.35) * radius
        y = portal_plane_y - rng.uniform(.65, 2.0)
        size = rng.uniform(.16, .62)
        shard = primitive_ico(
            f"Citadel_RiftGate_FloatingDebris_{index:02d}",
            (x, y, z),
            (size, size * rng.uniform(.35, .7), size * rng.uniform(.7, 1.6)),
            shadow if index % 3 else metal, collection, 1)
        shard.rotation_euler[1] = rng.uniform(-.8, .8)
        shard.rotation_euler[2] = rng.uniform(-.9, .9)

    # Rune-bearing monoliths and braziers frame the approach without obscuring the gate.
    for index in range(8):
        angle = index * math.tau / 8
        x, y = math.cos(angle) * 12.0, -3 + math.sin(angle) * 9.2
        z = terrain_height("hollow_citadel", x, y, index)
        height = rng.uniform(2.8, 5.0)
        props.append(primitive_ico(
            f"Citadel_RiftMonolith_{index:02d}",
            (x, y, z + height * .35),
            (.72, .62, height), shadow if index % 2 else stone, collection, 2))
        props.append(primitive_cube(
            f"Citadel_RiftMonolith_Rune_{index:02d}",
            (x, y - .48, z + height * .42),
            (.20, .09, 1.15), rune, collection, .025))
    for index, x in enumerate((-13.0, 13.0)):
        z = terrain_height("hollow_citadel", x, -12, index)
        props.append(primitive_cylinder(
            f"Citadel_RiftBrazier_{index}",
            (x, -12, z), (x, -12, z + 2.2), .48, metal,
            collection, radius_top=.32, vertices=10))
        props.append(primitive_ico(
            f"Citadel_RiftBrazier_Flame_{index}",
            (x, -12, z + 2.55), (.24, .24, .62), rune, collection, 2))
    # Stairs and broken statuary lead to the main gate.
    for index in range(15):
        y=-17+index*.85
        z=terrain_height("hollow_citadel",0,y,index)+.22+index*.16
        props.append(primitive_cube(f"Citadel_Stair_{index}",(0,y,z),(5.4,1.05,.42),stone,collection,.05))
    for index in range(8):
        x=-12+index*3.4
        props.append(primitive_ico(f"Citadel_Courtyard_Rubble_{index}",(x, -10+math.sin(index)*1.4,1.0),(.8,1.1,1.6),basalt,collection,1))
    spawn=(-18.0,-18.0,.8)
    add_path(collection,stone,[(-18,-18,1),(-12,-14,1.4),(-6,-9,1.8),(0,-4,2)],2.2,"Citadel_Approach")

    # Outer Ossuary of the Last Vigil provides a large second discovery landmark
    # outside the original curtain wall, with a courtyard, crypt arches and graves.
    oss_x, oss_y = 39.0, 36.0
    oss_z = terrain_height("hollow_citadel", oss_x, oss_y, 1001)
    props.append(primitive_cube(
        "Citadel_OuterOssuary_Court", (oss_x, oss_y, oss_z + .30),
        (16.0, 13.0, .55), shadow, collection, .10))
    for side in (-1, 1):
        for index in range(4):
            x = oss_x + side * 6.2
            y = oss_y - 4.5 + index * 3.0
            props.append(primitive_cylinder(
                f"Citadel_OuterOssuary_Column_{side}_{index}",
                (x, y, oss_z + .45), (x, y, oss_z + 5.4),
                .42, stone, collection, .31, 10))
    props.append(primitive_cube(
        "Citadel_OuterOssuary_Lintel", (oss_x, oss_y - 4.5, oss_z + 5.4),
        (13.5, 1.0, .75), basalt, collection, .06))
    props.append(primitive_cube(
        "Citadel_OuterOssuary_SealDoor", (oss_x, oss_y - 5.1, oss_z + 2.5),
        (4.4, .20, 4.6), rune, collection, .06))
    for index in range(12):
        x = oss_x - 5.5 + (index % 6) * 2.2
        y = oss_y + 1.2 + (index // 6) * 4.0
        z = terrain_height("hollow_citadel", x, y, 1002 + index)
        props.append(primitive_cube(
            f"Citadel_OuterOssuary_Grave_{index:02d}",
            (x, y, z + .55), (.72, .30, 1.2), stone, collection, .06,
            rotation=(index % 3 - 1) * .08))
        props.append(primitive_ico(
            f"Citadel_OuterOssuary_GraveRune_{index:02d}",
            (x, y - .18, z + .95), (.16, .08, .42), rune, collection, 1))
    for index, x in enumerate((oss_x - 9.0, oss_x + 9.0)):
        z = terrain_height("hollow_citadel", x, oss_y + 9.0, 1020 + index)
        props.append(primitive_cylinder(
            "Citadel_OuterOssuary_Brazier",
            (x, oss_y + 9.0, z), (x, oss_y + 9.0, z + 3.2),
            .42, metal, collection, .30, 10))
        props.append(primitive_ico(
            "Citadel_OuterOssuary_RiftFlame",
            (x, oss_y + 9.0, z + 3.5), (.22, .22, .65), rune, collection, 2))
    # A broken watch-post guards the opposite edge of the ruined territory.
    watch_x, watch_y = -40.0, -36.0
    watch_z = terrain_height("hollow_citadel", watch_x, watch_y, 1030)
    props.append(primitive_cube(
        "Citadel_OuterWatch_Foundation", (watch_x, watch_y, watch_z + .4),
        (9.0, 7.5, .65), basalt, collection, .08))
    for sign in (-1, 1):
        props.append(primitive_cylinder(
            "Citadel_OuterWatch_BrokenPillar",
            (watch_x + sign * 3.2, watch_y, watch_z + .5),
            (watch_x + sign * 2.8, watch_y + .2, watch_z + 8.5),
            .62, stone, collection, .18, 10))
    props.append(primitive_cube(
        "Citadel_OuterWatch_RuneBanner",
        (watch_x, watch_y - 3.8, watch_z + 5.6),
        (3.0, .12, 4.6), rune, collection, .03))
    citadel_ossuary_route = [
        (0.0, -4.0, terrain_height("hollow_citadel", 0.0, -4.0, 1031) + .18),
        (15.0, 10.0, terrain_height("hollow_citadel", 15.0, 10.0, 1032) + .18),
        (27.0, 24.0, terrain_height("hollow_citadel", 27.0, 24.0, 1033) + .18),
        (oss_x, oss_y, oss_z + .18),
    ]
    add_path(collection, stone, citadel_ossuary_route, 2.2, "Citadel_OuterOssuary_Route")
    citadel_watch_route = [
        (0.0, -4.0, terrain_height("hollow_citadel", 0.0, -4.0, 1034) + .18),
        (-15.0, -16.0, terrain_height("hollow_citadel", -15.0, -16.0, 1035) + .18),
        (-28.0, -27.0, terrain_height("hollow_citadel", -28.0, -27.0, 1036) + .18),
        (watch_x, watch_y, watch_z + .18),
    ]
    add_path(collection, stone, citadel_watch_route, 1.9, "Citadel_OuterWatch_Route")
    add_architectural_detail_pass("hollow_citadel", collection, materials, rng, props)
    return terrain,props,spawn


def join_region_meshes(collection, meshes, name):
    visible_meshes=[obj for obj in meshes if obj and obj.type=="MESH" and obj.name in bpy.context.view_layer.objects]
    if not visible_meshes:
        raise RuntimeError("No meshes were authored for "+name)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in visible_meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=visible_meshes[0]
    bpy.ops.object.join()
    combined=bpy.context.object
    combined.name=name
    combined.data.name=name+"_Mesh"
    combined["eotr_asset_role"]="Original region environment source; unique authoring collection"
    return combined


def build_spatial_chunk_mesh(source_object, collection, asset_prefix, cell_x, cell_y):
    """Partition a joined LOD0 mesh into one deterministic 28m spatial cell."""
    cell_size = 28.0
    half_extent = 56.0
    minimum_x = -half_extent + cell_x * cell_size
    maximum_x = minimum_x + cell_size
    minimum_y = -half_extent + cell_y * cell_size
    maximum_y = minimum_y + cell_size
    # Put the object pivot at the cell centre. Godot's visibility-range/HLOD
    # distance is evaluated from the imported node origin, not from each vertex.
    # Keeping world-space vertices under a zero-origin pivot made every cell
    # appear to be at the region origin and defeated spatial LOD streaming.
    cell_center_x = (minimum_x + maximum_x) * 0.5
    cell_center_y = (minimum_y + maximum_y) * 0.5

    source_mesh = source_object.data
    source_to_world = source_object.matrix_world
    vertex_map = {}
    vertices = []
    faces = []
    material_indices = []
    smooth_flags = []

    for polygon in source_mesh.polygons:
        center = source_to_world @ polygon.center
        if not (
            minimum_x - 1e-5 <= center.x <= maximum_x + 1e-5 and
            minimum_y - 1e-5 <= center.y <= maximum_y + 1e-5
        ):
            continue

        face = []
        for old_index in polygon.vertices:
            new_index = vertex_map.get(old_index)
            if new_index is None:
                new_index = len(vertices)
                vertex_map[old_index] = new_index
                world_position = source_to_world @ source_mesh.vertices[old_index].co
                vertices.append((
                    world_position.x - cell_center_x,
                    world_position.y - cell_center_y,
                    world_position.z
                ))
            face.append(new_index)

        if len(face) >= 3:
            faces.append(tuple(face))
            material_indices.append(polygon.material_index)
            smooth_flags.append(polygon.use_smooth)

    if not faces or len(vertices) < 100:
        raise RuntimeError(
            f"{asset_prefix} cell ({cell_x},{cell_y}) has insufficient geometry: "
            f"{len(vertices)} vertices / {len(faces)} faces."
        )

    mesh_name = f"{asset_prefix}_Chunk_X{cell_x}_Y{cell_y}_Mesh"
    data = bpy.data.meshes.new(mesh_name)
    data.from_pydata(vertices, [], faces)
    data.update()

    for material in source_mesh.materials:
        data.materials.append(material)

    for index, polygon in enumerate(data.polygons):
        polygon.material_index = material_indices[index]
        polygon.use_smooth = smooth_flags[index]

    chunk = bpy.data.objects.new(
        f"{asset_prefix}_Chunk_X{cell_x}_Y{cell_y}", data)
    collection.objects.link(chunk)
    chunk.location = (cell_center_x, cell_center_y, 0.0)
    chunk["eotr_asset_role"] = "Streaming LOD0 terrain/environment spatial cell"
    chunk["eotr_cell_x"] = cell_x
    chunk["eotr_cell_y"] = cell_y
    chunk["eotr_cell_size_m"] = cell_size
    return chunk


def export_region_spatial_chunks(source_object, collection, region_dir, asset_prefix, region_id):
    """Export a complete 4x4 spatial grid for near-field streamed LOD0."""
    records = []
    for cell_y in range(4):
        for cell_x in range(4):
            chunk = build_spatial_chunk_mesh(
                source_object, collection, asset_prefix, cell_x, cell_y)
            chunk_mesh = chunk.data
            try:
                filename = f"{asset_prefix}_Chunk_X{cell_x}_Y{cell_y}.fbx"
                filepath = region_dir / filename
                export_fbx(filepath, chunk)
                records.append({
                    "name": filepath.stem,
                    "path": f"{region_id}/{filename}",
                    "type": "spatial-chunk",
                    "region": region_id,
                    "cell_x": cell_x,
                    "cell_y": cell_y,
                    "cell_size_m": 28.0,
                    "vertices": len(chunk.data.vertices),
                    "triangles": sum(len(poly.vertices) - 2 for poly in chunk.data.polygons),
                    "materials": sorted({mat.name for mat in chunk.data.materials if mat}),
                    "sha256": sha256(filepath)
                })
            finally:
                bpy.data.objects.remove(chunk, do_unlink=True)
                if chunk_mesh.users == 0:
                    bpy.data.meshes.remove(chunk_mesh)

    if len(records) != 16:
        raise RuntimeError(
            f"{asset_prefix}: expected 16 spatial chunk exports; got {len(records)}.")
    return records


def export_fbx(filepath: Path, obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
    bpy.ops.export_scene.fbx(
        filepath=str(filepath), use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL", global_scale=1.0,
        axis_forward="-Z", axis_up="Y", use_mesh_modifiers=True,
        mesh_smooth_type="FACE", use_custom_props=True,
        path_mode="COPY", embed_textures=True, bake_anim=False)
    if not filepath.is_file() or filepath.stat().st_size < 4096:
        raise RuntimeError("FBX export is missing or unexpectedly small: "+str(filepath))


def region_materials(short_name, base, accent, shadow, glow, metal):
    return (
        pbr_material(f"EOTR_{short_name}_Stone",base, metallic=.16, roughness=.84),
        pbr_material(f"EOTR_{short_name}_ShadowStone",shadow, metallic=.24, roughness=.72),
        pbr_material(f"EOTR_{short_name}_Energy",glow, metallic=.52, roughness=.26, emission=glow, emission_strength=1.8),
        pbr_material(f"EOTR_{short_name}_Metal",metal, metallic=.82, roughness=.32),
        pbr_material(f"EOTR_{short_name}_Accent",accent, metallic=.38, roughness=.28, emission=accent, emission_strength=.6),
        pbr_material(f"EOTR_{short_name}_Terrain",base, metallic=.03, roughness=.95),
    )


def main():
    args=parse_args()
    if tuple(bpy.app.version)!=PINNED_BLENDER:
        raise RuntimeError(f"Expected Blender {PINNED_BLENDER}, got {tuple(bpy.app.version)}")
    current=Path(bpy.data.filepath).resolve()
    if not current.is_file() or current.name!="EOTR_Art_Source.blend":
        raise RuntimeError("Run this expansion from the existing EOTR_Art_Source.blend; do not start from an empty scene.")
    random.seed(args.seed)
    rng=random.Random(args.seed)
    root=Path.cwd().resolve()
    output=(root/args.output_dir).resolve()
    source_dir=(root/args.source_dir).resolve()
    output.mkdir(parents=True,exist_ok=True)
    source_dir.mkdir(parents=True,exist_ok=True)

    # Never remove or rebuild existing collections. Each new region is an isolated append.
    build_functions={
        "ember_scar":build_ember_scar,
        "frostveil":build_frostveil,
        "drowned_mire":build_drowned_mire,
        "hollow_citadel":build_hollow_citadel,
    }
    records=[]
    source_assets=[]
    for region_id,short_name,display_name,base,accent,shadow,glow,metal,spawn in REGIONS:
        collection=make_collection("EOTR_NewRegion_"+short_name)
        materials=region_materials(short_name,base,accent,shadow,glow,metal)
        terrain,props,actual_spawn=build_functions[region_id](collection,materials,rng)
        # Count authored detail objects before join_region_meshes consumes their
        # individual Blender object names into the final region environment mesh.
        architectural_detail_count = sum(
            1 for obj in props
            if obj.name.startswith("EOTR_VisualDetail_" + region_id + "_"))
        detail_minimum = ARCHITECTURAL_DETAIL_MINIMUMS[region_id]
        if architectural_detail_count < detail_minimum:
            raise RuntimeError(
                f"{region_id} authored architectural detail is incomplete: "
                f"{architectural_detail_count}/{detail_minimum} meshes.")
        asset_prefix=f"EOTR_{short_name}_AAA"
        # Collision FBX remains one additive asset per region. Drowned Mire's
        # collider also carries simplified static hut, dock and boardwalk geometry.
        # Open doors/windows remain genuine gaps: only their frames and ajar leaves collide.
        collision=terrain.copy()
        collision.data=terrain.data.copy()
        collision.name=f"{asset_prefix}_TerrainCollision"
        collision.data.name=collision.name+"_Mesh"
        collection.objects.link(collision)
        collision.data.materials.clear()

        # One manifest-listed collider per region contains the terrain plus only
        # static structures. Plants, small decoration, emissive effects, water and
        # loose clutter stay visual-only so mobile physics remains bounded.
        collision_name_tokens_by_region = {
            "ember_scar": (
                "Basalt_Rib_", "Obsidian_Spire_", "Scoria_Rock_",
                "AshenForge_Pillar", "AshenForge_Lintel", "AshenForge_Anvil",
                "EmberApproach_",
                "Ember_Ashwatch_Platform", "Ember_Ashwatch_Pillar",
                "Ember_Ashwatch_Roof", "Ember_Ashwatch_Route_",
                "Ember_ObsidianMine_Foundation", "Ember_ObsidianMine_ArchPillar",
                "Ember_ObsidianMine_Lintel", "Ember_ObsidianMine_DarkEntrance",
                "Ember_ObsidianMine_Route_",
            ),
            "frostveil": (
                "Glacier_Peak_", "Ice_Shard_", "Frozen_Lake_Plate_",
                "Ice_Arch_Left_", "Ice_Arch_Right_", "Ice_Arch_Cap_",
                "FrostPine_Trunk_", "Frostveil_Altar_Base", "Frostveil_Altar_Top",
                "Frostveil_Path_",
                "Frostveil_WindwardMonastery_Court",
                "Frostveil_WindwardMonastery_Tower",
                "Frostveil_WindwardMonastery_Roof",
                "Frostveil_WindwardMonastery_Door",
                "Frostveil_Monastery_Route_",
                "Frostveil_WindwardObservatory_Base",
                "Frostveil_WindwardObservatory_Deck",
                "Frostveil_Observatory_Route_",
            ),
            "drowned_mire": (
                "_FrontWall_", "_SideWall_", "_RearWall_", "_DoorHeader",
                "_RearWindowSill", "_RearWindowLintel", "_DoorJamb_",
                "_OpenDoorLeaf", "_WindowFrame",
                "MireHut_Platform_", "MireHut_Stilt_", "MireHut_Roof_",
                "Mire_ReedwaterLanding_MainDock",
                "Mire_ReedwaterLanding_DockPost",
                "Mire_ReedwaterLanding_HutPlatform_",
                "Mire_ReedwaterLanding_Stilt_",
                "Mire_ReedwaterLanding_Roof_",
                "Mire_Boardwalk_",
                "Mire_ReedwaterLanding_Boardwalk_",
                "Mire_SunkenFerry_Boardwalk_",
                "Mire_SunkenFerry_Hull",
            ),
            "hollow_citadel": (
                "Citadel_WestWall_", "Citadel_EastWall_",
                "Citadel_SouthWall_", "Citadel_NorthWall_",
                "Citadel_CornerTower", "Citadel_TowerCap",
                "HollowKeep_Base", "HollowKeep_Main", "HollowKeep_Gate",
                "HollowKeep_Tower", "HollowKeep_Spire", "HollowKeep_Buttress",
                "Citadel_RiftGate_BasaltArc_", "Citadel_RiftGate_Anchor_",
                "Citadel_RiftGate_Foundation_", "Citadel_Stair_",
                "Citadel_Approach_", "Citadel_Courtyard_Rubble_",
                "Citadel_OuterOssuary_Court", "Citadel_OuterOssuary_Column_",
                "Citadel_OuterOssuary_Lintel", "Citadel_OuterOssuary_SealDoor",
                "Citadel_OuterOssuary_Grave_", "Citadel_OuterOssuary_Route_",
                "Citadel_OuterWatch_Foundation", "Citadel_OuterWatch_BrokenPillar",
                "Citadel_OuterWatch_Route_",
            ),
        }
        minimum_architecture_collision_by_region = {
            "ember_scar": 50,
            "frostveil": 70,
            "drowned_mire": 100,
            "hollow_citadel": 80,
        }
        collision_scope_by_region = {
            "ember_scar": "terrain, basalt ribs, obsidian spires, scoria rocks, Ashen Forge, Ashwatch, Obsidian Mine and approach paths",
            "frostveil": "terrain, glacier peaks, ice arches, pine trunks, altar, Windward Monastery, observatory and paths",
            "drowned_mire": "terrain, six village huts, four landing huts, dock, ferry and boardwalks",
            "hollow_citadel": "terrain, curtain walls, towers, keep, gate, stairs, Rift Gate anchors, Ossuary, watch-post and paths",
        }
        collision_exclude_tokens = (
            "Rune", "Crystal", "Energy", "Flame", "PortalSurface",
            "FloatingDebris", "Heart", "Lantern", "Vessel", "Herb",
            "Mushroom", "Canopy", "Reed", "AshGrass", "Foliage",
            "Bough", "RunePanel", "OreStack",
        )

        collision_name_tokens = collision_name_tokens_by_region[region_id]
        architecture_collision_components = 0
        collision_sources = [collision]
        for source_object in list(collection.objects):
            if source_object == terrain or source_object == collision:
                continue
            if source_object.type != "MESH":
                continue
            if any(token in source_object.name for token in collision_exclude_tokens):
                continue
            if not any(token in source_object.name for token in collision_name_tokens):
                continue

            collision_object = source_object.copy()
            collision_object.data = source_object.data.copy()
            collision_object.name = f"EOTR_{short_name}_Collision_{source_object.name}"
            collision_object.data.name = collision_object.name + "_Mesh"
            collection.objects.link(collision_object)
            collision_object.data.materials.clear()
            collision_sources.append(collision_object)
            architecture_collision_components += 1

        minimum_components = minimum_architecture_collision_by_region[region_id]
        if architecture_collision_components < minimum_components:
            raise RuntimeError(
                f"{region_id} static architecture collision batch is incomplete: "
                f"{architecture_collision_components} pieces; expected at least {minimum_components}."
            )

        # Blender's view-layer membership lookup is name-based in join_region_meshes().
        bpy.context.view_layer.update()
        missing_collision_objects = [
            obj.name for obj in collision_sources
            if obj.name not in bpy.context.view_layer.objects
        ]
        if missing_collision_objects:
            raise RuntimeError(
                f"{region_id} collision pieces are not registered in the active view layer: "
                + ", ".join(missing_collision_objects[:12])
            )

        collision = join_region_meshes(
            collection, collision_sources, f"{asset_prefix}_TerrainCollision")
        collision.data.materials.clear()
        collision["eotr_asset_role"] = (
            "Terrain plus filtered static architectural collision; "
            "visual door/window openings remain open and foliage/decor is excluded"
        )
        collision["eotr_region_architecture_collision_component_count"] = architecture_collision_components
        collision["eotr_region_architecture_collision_minimum"] = minimum_components
        collision["eotr_collision_scope"] = collision_scope_by_region[region_id]
        # FBX importers vary in preserving custom properties; encode both values
        # in the imported node name as a deterministic second channel.
        collision.name = (
            f"{asset_prefix}_TerrainCollision_ARCH{architecture_collision_components}"
            f"_MIN{minimum_components}"
        )
        collision["eotr_mire_hut_collision_component_count"] = (
            architecture_collision_components if region_id == "drowned_mire" else 0)
        collision.data.name=collision.name+"_Mesh"
        objects=[terrain]+props
        combined=join_region_meshes(collection,objects,f"{asset_prefix}_Environment_LOD0")
        region_dir=output/region_id
        region_dir.mkdir(parents=True,exist_ok=True)
        # Export spatial near-field cells while keeping the complete LOD0
        # source FBX available for preservation and fallback inspection.
        records.extend(export_region_spatial_chunks(
            combined, collection, region_dir, asset_prefix, region_id))
        lod_ratios=(("LOD0",1.0),("LOD1",.54),("LOD2",.26))
        for lod_name,ratio in lod_ratios:
            if lod_name=="LOD0":
                lod_obj=combined
            else:
                lod_obj=combined.copy()
                lod_obj.data=combined.data.copy()
                collection.objects.link(lod_obj)
                lod_obj.name=f"{asset_prefix}_Environment_{lod_name}"
                modifier=lod_obj.modifiers.new("Mobile LOD reduction","DECIMATE")
                modifier.ratio=ratio
                bpy.ops.object.select_all(action="DESELECT")
                lod_obj.select_set(True)
                bpy.context.view_layer.objects.active=lod_obj
                bpy.ops.object.modifier_apply(modifier=modifier.name)
            filename=f"{asset_prefix}_Environment_{lod_name}.fbx"
            filepath=region_dir/filename
            export_fbx(filepath,lod_obj)
            records.append({
                "name":filepath.stem,"path":f"{region_id}/{filename}",
                "type":"static-environment","region":region_id,"display_name":display_name,
                "lod":lod_name,"vertices":len(lod_obj.data.vertices),
                "triangles":sum(len(poly.vertices)-2 for poly in lod_obj.data.polygons),
                "materials":sorted({mat.name for mat in lod_obj.data.materials if mat}),
                "sha256":sha256(filepath)
            })
        collision_path=region_dir/f"{asset_prefix}_TerrainCollision.fbx"
        export_fbx(collision_path,collision)
        records.append({
            "name":collision_path.stem,"path":f"{region_id}/{collision_path.name}",
            "type":"terrain-collider","region":region_id,
            "vertices":len(collision.data.vertices),
            "triangles":sum(len(poly.vertices)-2 for poly in collision.data.polygons),
            "architectural_collision_components":architecture_collision_components,
            "minimum_architectural_collision_components":minimum_architecture_collision_by_region[region_id],
            "collision_scope":collision_scope_by_region[region_id],
            "sha256":sha256(collision_path)
        })
        source_assets.append({
            "region_id":region_id,"display_name":display_name,
            "collection":collection.name,
            "spawn_position":list(actual_spawn),
            "architectural_detail_components":architectural_detail_count,
            "architectural_detail_minimum":detail_minimum
        })
        print(
            f"EOTR_REGION_BUILT {region_id}: LOD0/1/2 + terrain collision "
            f"+ {architecture_collision_components}/{minimum_architecture_collision_by_region[region_id]} "
            "static architecture parts"
        )

    expansion_blend=source_dir/"EOTR_AAA_Region_Expansion_Source.blend"
    if hasattr(bpy.context.preferences.filepaths,"save_version"):
        bpy.context.preferences.filepaths.save_version=0
    backup=Path(str(expansion_blend)+".blend1")
    if backup.exists():
        backup.unlink()
    bpy.ops.wm.save_as_mainfile(filepath=str(expansion_blend))

    manifest={
        "project":"ECHOES OF THE RIFT",
        "pipeline":"Existing Blender master -> appended region collections -> FBX -> Godot 4.8",
        "blender_version":bpy.app.version_string,
        "source_master":"Tools/Blender/Generated/Source/EOTR_Art_Source.blend",
        "source_master_was_modified":False,
        "license":"Original procedural region geometry appended in this repository; no external art assets used.",
        "regions":source_assets,
        "assets":records,
        "source_blend":{
            "path":"Tools/Blender/Generated/Source/EOTR_AAA_Region_Expansion_Source.blend",
            "size_bytes":expansion_blend.stat().st_size,
            "sha256":sha256(expansion_blend)
        }
    }
    manifest_path=output/"EOTR_Region_Expansion_Manifest.json"
    manifest_path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    spatial_chunks = [item for item in records if item["type"] == "spatial-chunk"]
    if len(spatial_chunks) != 64:
        raise RuntimeError(f"Expected 64 spatial chunk FBX files (16 per region); got {len(spatial_chunks)}.")
    if len(records) != 80:
        raise RuntimeError(f"Expected 80 new region FBX files (20 per region); got {len(records)}.")
    for item in records:
        path=output/item["path"]
        if not path.is_file() or path.stat().st_size<4096 or sha256(path)!=item["sha256"]:
            raise RuntimeError("Region asset failed integrity validation: "+str(path))
    print("EOTR_REGION_EXPANSION_OK")
    print("New region FBX count:",len(records))
    print("Expansion source:",expansion_blend)
    print("Manifest:",manifest_path)


if __name__=="__main__":
    main()
