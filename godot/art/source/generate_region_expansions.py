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
    parser.add_argument("--output-dir", default="godot/art/regions")
    parser.add_argument("--source-dir", default="godot/art/source")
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


def build_terrain(region_id, collection, material, resolution=76, extent=52.0):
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


def build_ember_scar(collection, materials, rng):
    stone, dark, lava, metal, accent, ground = materials
    terrain = build_terrain("ember_scar", collection, ground)
    props = []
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

    # Ashen Forge cutaway hall: an open-front working interior with a real
    # floor, side/rear walls, overhead rafters, hot furnace and fitted benches.
    # The open entrance keeps the interior readable from the player approach.
    forge_floor = terrain_height("ember_scar", 0, 8, 0) + .18
    props.append(primitive_cube(
        "AshenForge_Interior_Floor", (0, 8.2, forge_floor),
        (10.0, 7.8, .28), dark, collection, .10))
    props.append(primitive_cube(
        "AshenForge_Interior_RearWall", (0, 11.95, forge_floor + 2.75),
        (10.0, .42, 5.3), stone, collection, .08))
    for sign in (-1, 1):
        props.append(primitive_cube(
            f"AshenForge_Interior_SideWall_{sign}",
            (sign * 4.82, 8.2, forge_floor + 2.55),
            (.38, 7.4, 4.9), dark, collection, .07))
        props.append(primitive_cube(
            f"AshenForge_Interior_Rafter_{sign}",
            (sign * 2.45, 8.4, forge_floor + 5.0),
            (.24, 7.0, .28), metal, collection, .035))
        props.append(primitive_cylinder(
            f"AshenForge_Interior_Pillar_{sign}",
            (sign * 3.95, 6.5, forge_floor + .12),
            (sign * 3.95, 6.5, forge_floor + 4.6),
            .24, stone, collection, .18, 10))

    # Hearth and ember-fed smelter at the back of the hall.
    props.append(primitive_cube(
        "AshenForge_Interior_FurnaceBase", (0, 10.7, forge_floor + .68),
        (2.55, 1.75, 1.25), dark, collection, .12))
    props.append(primitive_cube(
        "AshenForge_Interior_FurnaceMouth", (0, 9.78, forge_floor + .88),
        (1.35, .10, .78), lava, collection, .045))
    props.append(primitive_torus(
        "AshenForge_Interior_FurnaceRim", (0, 9.68, forge_floor + .92),
        .66, .10, accent, collection, (math.pi / 2, 0, 0)))
    props.append(primitive_cylinder(
        "AshenForge_Interior_Flue", (0, 11.0, forge_floor + 1.25),
        (0, 11.0, forge_floor + 4.75), .48, metal, collection, .28, 10))
    props.append(primitive_ico(
        "AshenForge_Interior_HeatCore", (0, 9.70, forge_floor + .92),
        (.38, .10, .30), lava, collection, 2))

    # Fitted smithing benches, tool racks, quench trough and ingot storage.
    for index, x in enumerate((-3.0, 3.0)):
        props.append(primitive_cube(
            f"AshenForge_Interior_WorkbenchTop_{index}",
            (x, 7.1, forge_floor + 1.05), (2.35, 1.05, .18), metal, collection, .06))
        for leg in range(4):
            lx = x + (-.95 if leg % 2 == 0 else .95)
            ly = 7.1 + (-.36 if leg < 2 else .36)
            props.append(primitive_cube(
                f"AshenForge_Interior_WorkbenchLeg_{index}_{leg}",
                (lx, ly, forge_floor + .53), (.16, .16, 1.0), dark, collection, .025))
        props.append(primitive_cube(
            f"AshenForge_Interior_ToolRack_{index}",
            (x, 11.55, forge_floor + 2.4), (2.5, .24, .22), metal, collection, .035))
        for tool in range(3):
            tx = x - .72 + tool * .72
            props.append(primitive_cylinder(
                f"AshenForge_Interior_HangingTool_{index}_{tool}",
                (tx, 11.38, forge_floor + 1.65),
                (tx, 11.38, forge_floor + 2.37), .055, accent, collection, .035, 8))
            props.append(primitive_cube(
                f"AshenForge_Interior_ToolHandle_{index}_{tool}",
                (tx, 11.38, forge_floor + 1.52), (.12, .12, .28), metal, collection, .02))
    props.append(primitive_cube(
        "AshenForge_Interior_QuenchTrough", (-2.7, 9.4, forge_floor + .48),
        (1.55, .72, .62), metal, collection, .07))
    props.append(primitive_cube(
        "AshenForge_Interior_QuenchWater", (-2.7, 9.4, forge_floor + .81),
        (1.28, .48, .035), lava, collection, .01))
    for index in range(4):
        x = 2.15 + (index % 2) * .52
        y = 10.0 + (index // 2) * .52
        props.append(primitive_cube(
            f"AshenForge_Interior_Ingot_{index}", (x, y, forge_floor + .24 + index * .07),
            (.42, .30, .16), metal, collection, .025))
    # Wall-mounted rune plates and low-storage crates complete the work hall.
    for sign in (-1, 1):
        props.append(primitive_torus(
            f"AshenForge_Interior_WallRune_{sign}",
            (sign * 4.56, 9.95, forge_floor + 3.0), .72, .085, accent, collection,
            (0, math.pi / 2, 0)))
        props.append(primitive_cube(
            f"AshenForge_Interior_StorageCrate_{sign}",
            (sign * 3.65, 5.4, forge_floor + .48), (.9, .8, .78), dark, collection, .07))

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
    return terrain, props, spawn


def build_frostveil(collection, materials, rng):
    snow, ice, deep_ice, crystal, metal, ground = materials
    terrain = build_terrain("frostveil", collection, ground, resolution=84, extent=56.0)
    props = []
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
                (x,y,tier_z+.95*tier_scale), .86*tier_scale, snow if tier%2 else deep_ice,
                collection, .015, 7))
    # Shattered crown altar and a ring of blue crystals.
    sanctuary_floor = terrain_height("frostveil", 0, 12, 0) + .16
    props.append(primitive_cube(
        "Frostveil_Altar_Base", (0, 12, sanctuary_floor + .34),
        (5.8, 3.4, .65), deep_ice, collection))
    props.append(primitive_cube(
        "Frostveil_Altar_Top", (0, 12, sanctuary_floor + .84),
        (3.8, 2.5, .35), snow, collection))
    props.append(primitive_torus(
        "Frostveil_Crown_Ring", (0, 11.8, sanctuary_floor + 3.28),
        1.6, .12, crystal, collection, (math.pi/2,0,0)))
    for index in range(12):
        angle = index * math.tau / 12
        x, y = math.cos(angle)*3.7, 12+math.sin(angle)*3.1
        z = terrain_height("frostveil",x,y,index)
        props.append(primitive_ico(
            f"Crown_Crystal_{index}", (x,y,z+1.2),
            (.35,.35,1.5), crystal, collection, 1))

    # Windward sanctuary interior: a cutaway ice hall that can be read from
    # the approach, with layered seating, scripture shelves, crystal windows
    # and a raised lectern around the crown altar.
    props.append(primitive_cube(
        "Frostveil_Sanctuary_Floor", (0, 12.4, sanctuary_floor),
        (14.8, 11.2, .30), deep_ice, collection, .12))
    props.append(primitive_cube(
        "Frostveil_Sanctuary_RearWall", (0, 17.8, sanctuary_floor + 2.75),
        (14.8, .44, 5.3), ice, collection, .08))
    for sign in (-1, 1):
        props.append(primitive_cube(
            f"Frostveil_Sanctuary_SideWall_{sign}",
            (sign * 7.15, 12.4, sanctuary_floor + 2.5),
            (.42, 10.5, 4.8), deep_ice, collection, .08))
        props.append(primitive_cylinder(
            f"Frostveil_Sanctuary_Column_{sign}",
            (sign * 5.8, 10.5, sanctuary_floor + .15),
            (sign * 5.8, 10.5, sanctuary_floor + 4.8),
            .30, snow, collection, .25, 10))
        props.append(primitive_torus(
            f"Frostveil_Sanctuary_ColumnBand_{sign}",
            (sign * 5.8, 10.5, sanctuary_floor + 3.65),
            .38, .075, crystal, collection))
    # Exposed rafters and an open front keep the shrine visible without a
    # roof occluding the third-person camera.
    for index, x in enumerate((-5.0, -2.5, 0.0, 2.5, 5.0)):
        props.append(primitive_cube(
            f"Frostveil_Sanctuary_Rafter_{index}",
            (x, 12.7, sanctuary_floor + 5.0),
            (.18, 9.8, .22), snow, collection, .025))
    for side in (-1, 1):
        for row in range(2):
            y = 9.4 + row * 1.35
            props.append(primitive_cube(
                f"Frostveil_Sanctuary_Bench_{side}_{row}",
                (side * 3.9, y, sanctuary_floor + .62),
                (3.2, .62, .18), snow, collection, .06))
            for leg in (-1, 1):
                props.append(primitive_cube(
                    f"Frostveil_Sanctuary_BenchLeg_{side}_{row}_{leg}",
                    (side * 3.9 + leg * 1.25, y, sanctuary_floor + .31),
                    (.16, .48, .58), deep_ice, collection, .025))
    props.append(primitive_cube(
        "Frostveil_Sanctuary_Lectern", (0, 7.6, sanctuary_floor + .95),
        (1.15, .85, 1.85), deep_ice, collection, .08))
    props.append(primitive_ico(
        "Frostveil_Sanctuary_LecternCrystal",
        (0, 7.45, sanctuary_floor + 2.05), (.34, .24, .48), crystal, collection, 2))
    for index, x in enumerate((-4.2, 4.2)):
        props.append(primitive_cube(
            f"Frostveil_Sanctuary_ScriptureShelf_{index}",
            (x, 16.9, sanctuary_floor + 1.5), (2.1, .52, 2.7), deep_ice, collection, .07))
        for shelf in range(3):
            props.append(primitive_cube(
                f"Frostveil_Sanctuary_ShelfBoard_{index}_{shelf}",
                (x, 16.52, sanctuary_floor + .62 + shelf * .72),
                (2.0, .65, .12), snow, collection, .025))
            for book in range(3):
                props.append(primitive_cube(
                    f"Frostveil_Sanctuary_ArchiveVolume_{index}_{shelf}_{book}",
                    (x - .62 + book * .58, 16.42, sanctuary_floor + .85 + shelf * .72),
                    (.32, .28, .36), crystal if book == 1 else ice, collection, .025))
    for index in range(6):
        x = -5.4 + index * 2.15
        props.append(primitive_ico(
            f"Frostveil_Sanctuary_WindowShard_{index}",
            (x, 17.53, sanctuary_floor + 3.55),
            (.48, .12, 1.05), crystal, collection, 2))
    spawn=(-18.0,-17.0,.7)
    add_path(collection, snow, [(-18,-17,1),(-12,-12,1.4),(-7,-5,1.0),(0,2,.7)], 2.1, "Frostveil_Path")
    return terrain, props, spawn


def build_drowned_mire(collection, materials, rng):
    peat, wood, water, moss, amber, ground = materials
    terrain = build_terrain("drowned_mire", collection, ground, resolution=80, extent=56.0)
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
    hut_sites = (
        (-10, 9), (-5, 13), (5, 13), (10, 8), (-9, 17), (9, 18),
        (33.2, -29), (39, -27), (45, -29.5), (36, -43),
    )
    for index, (x, y) in enumerate(hut_sites):
        z = terrain_height("drowned_mire", x, y, index) + .65
        props.append(primitive_cube(
            f"MireHut_Platform_{index}", (x,y,z), (4.1,3.5,.35), wood, collection, .06))
        for post in range(4):
            sx=x+(-1.55 if post%2==0 else 1.55)
            sy=y+(-1.2 if post<2 else 1.2)
            props.append(primitive_cylinder(
                f"MireHut_Stilt_{index}_{post}", (sx,sy,z-2.4), (sx,sy,z),
                .12, wood, collection, .10, 8))
        props.append(primitive_cube(
            f"MireHut_Wall_{index}", (x,y,z+1.1), (3.2,2.6,2.2), peat, collection, .08))
        props.append(primitive_cylinder(
            f"MireHut_Roof_{index}", (x,y,z+2.1), (x,y,z+3.25),
            1.9, wood, collection, 0, 6))
        props.append(primitive_cube(
            f"MireHut_Door_{index}", (x,y-1.32,z+.65), (.8,.08,1.3), amber, collection, .025))

        # Furnished hut interiors: sleeping platform, woven table, stools,
        # storage chest, wall shelves, utensils and a warm hanging lantern.
        props.append(primitive_cube(
            f"MireHut_Interior_Rug_{index}", (x,y+.05,z+.205),
            (2.15,1.65,.035), moss, collection, .015))
        props.append(primitive_cube(
            f"MireHut_Interior_BedBase_{index}", (x-1.0,y+.55,z+.47),
            (1.1,1.45,.42), peat, collection, .045))
        props.append(primitive_cube(
            f"MireHut_Interior_BedMat_{index}", (x-1.0,y+.48,z+.70),
            (1.02,1.28,.10), moss, collection, .035))
        props.append(primitive_cube(
            f"MireHut_Interior_Pillow_{index}", (x-1.0,y+1.05,z+.79),
            (.72,.32,.12), amber, collection, .035))
        props.append(primitive_cube(
            f"MireHut_Interior_TableTop_{index}", (x+.82,y+.32,z+.78),
            (.95,.82,.15), wood, collection, .045))
        for leg in range(4):
            lx=x+.82+(-.36 if leg%2==0 else .36)
            ly=y+.32+(-.28 if leg<2 else .28)
            props.append(primitive_cylinder(
                f"MireHut_Interior_TableLeg_{index}_{leg}",
                (lx,ly,z+.22),(lx,ly,z+.73),.055,wood,collection,.045,7))
        props.append(primitive_cube(
            f"MireHut_Interior_Stool_{index}", (x+.72,y-.52,z+.43),
            (.52,.48,.16), peat, collection, .05))
        props.append(primitive_cube(
            f"MireHut_Interior_StorageChest_{index}", (x-.15,y-.88,z+.48),
            (.78,.58,.50), wood, collection, .06))
        props.append(primitive_torus(
            f"MireHut_Interior_ChestHandle_{index}", (x-.15,y-1.19,z+.52),
            .11,.035,amber,collection,(math.pi/2,0,0)))
        props.append(primitive_cube(
            f"MireHut_Interior_WallShelf_{index}", (x+.95,y+1.08,z+1.32),
            (.78,.30,.12), wood, collection, .025))
        for jar in range(3):
            props.append(primitive_cylinder(
                f"MireHut_Interior_Jar_{index}_{jar}",
                (x+.68+jar*.25,y+1.04,z+1.42),
                (x+.68+jar*.25,y+1.04,z+1.68),.085,amber,collection,.075,8))
        props.append(primitive_cylinder(
            f"MireHut_Interior_LanternBody_{index}",
            (x+.98,y-.92,z+1.45),(x+.98,y-.92,z+1.80),
            .16,amber,collection,.11,10))
        props.append(primitive_torus(
            f"MireHut_Interior_LanternHalo_{index}",
            (x+.98,y-.92,z+1.73),.24,.045,amber,collection))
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
    return terrain,props,spawn


def build_hollow_citadel(collection, materials, rng):
    basalt, stone, shadow, rune, metal, ground=materials
    terrain=build_terrain("hollow_citadel",collection,ground,resolution=76,extent=54.0)
    props=[]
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

    # Replace the former solid keep block with a true hollow cutaway shell.
    # The open front and exposed ceiling rafters make the throne hall visible
    # during third-person exploration while retaining readable interior walls.
    keep_floor = 2.48
    keep_center_z = keep_floor + 3.95
    props.append(primitive_cube(
        "HollowKeep_Interior_Floor", (0,7,keep_floor),
        (12.4,9.5,.20), stone, collection, .08))
    props.append(primitive_cube(
        "HollowKeep_Interior_WestWall", (-6.2,7,keep_center_z),
        (.78,10,7.9), basalt, collection, .09))
    props.append(primitive_cube(
        "HollowKeep_Interior_EastWall", (6.2,7,keep_center_z),
        (.78,10,7.9), basalt, collection, .09))
    props.append(primitive_cube(
        "HollowKeep_Interior_RearWall", (0,11.8,keep_center_z),
        (13,.78,7.9), basalt, collection, .09))
    for sign in (-1,1):
        props.append(primitive_cube(
            f"HollowKeep_Interior_EntranceWing_{sign}",
            (sign*4.65,2.0,keep_center_z), (3.1,.78,7.9),
            basalt, collection, .08))
    props.append(primitive_cube(
        "HollowKeep_Interior_GateLintel", (0,2.0,keep_floor+7.45),
        (6.3,.82,.82), shadow, collection, .06))
    for index, x in enumerate((-4.4,-1.5,1.5,4.4)):
        props.append(primitive_cube(
            f"HollowKeep_Interior_CeilingRafter_{index}",
            (x,7.1,keep_floor+7.85), (.24,9.2,.32), stone, collection, .035))
        props.append(primitive_cube(
            f"HollowKeep_Interior_Column_{index}",
            (x,10.3,keep_floor+3.7), (.72,.72,7.2), shadow, collection, .05))
        props.append(primitive_torus(
            f"HollowKeep_Interior_ColumnBand_{index}",
            (x,10.3,keep_floor+5.75),.52,.09,rune,collection))
    props.append(primitive_cube(
        "HollowKeep_Gate",(0,1.85,4.6),(3.4,.25,5.8),metal,collection,.05))

    # Throne dais, broken regalia, archive alcoves and ritual furniture.
    props.append(primitive_cube(
        "HollowKeep_Interior_ThroneDais",(0,8.9,keep_floor+.34),
        (5.2,3.25,.48),shadow,collection,.10))
    props.append(primitive_cube(
        "HollowKeep_Interior_ThroneSeat",(0,9.35,keep_floor+1.05),
        (2.5,1.4,.42),metal,collection,.08))
    props.append(primitive_cube(
        "HollowKeep_Interior_ThroneBack",(0,10.05,keep_floor+2.2),
        (2.5,.32,2.55),basalt,collection,.09))
    for sign in (-1,1):
        props.append(primitive_cylinder(
            f"HollowKeep_Interior_ThroneArm_{sign}",
            (sign*1.35,9.25,keep_floor+.70),
            (sign*1.35,9.25,keep_floor+1.45),.22,rune,collection,.16,10))
    props.append(primitive_torus(
        "HollowKeep_Interior_ThroneCrown",(0,9.9,keep_floor+3.65),
        1.28,.11,rune,collection,(math.pi/2,0,0)))
    props.append(primitive_cube(
        "HollowKeep_Interior_RitualTable",(0,5.3,keep_floor+.78),
        (3.0,1.55,.18),stone,collection,.06))
    for leg in (-1,1):
        props.append(primitive_cube(
            f"HollowKeep_Interior_RitualTableLeg_{leg}",
            (leg*1.18,5.3,keep_floor+.38),(.22,1.2,.75),metal,collection,.035))
    props.append(primitive_torus(
        "HollowKeep_Interior_FloorSigil",(0,5.3,keep_floor+.115),
        1.0,.075,rune,collection))
    for side in (-1,1):
        props.append(primitive_cube(
            f"HollowKeep_Interior_ArchiveShelf_{side}",
            (side*4.95,7.7,keep_floor+1.9),(.42,3.25,3.3),shadow,collection,.06))
        for shelf in range(4):
            props.append(primitive_cube(
                f"HollowKeep_Interior_ArchiveBoard_{side}_{shelf}",
                (side*4.68,7.7,keep_floor+.72+shelf*.72),
                (.70,3.15,.12),stone,collection,.025))
            for volume in range(3):
                props.append(primitive_cube(
                    f"HollowKeep_Interior_ArchiveVolume_{side}_{shelf}_{volume}",
                    (side*4.48,6.55+volume*.78,keep_floor+.93+shelf*.72),
                    (.28,.58,.34),rune if volume==1 else metal,collection,.025))
    for index, x in enumerate((-5.0,5.0)):
        props.append(primitive_cylinder(
            f"HollowKeep_Interior_Sconce_{index}",
            (x,3.05,keep_floor+3.3),(x,3.05,keep_floor+4.2),
            .12,metal,collection,.09,8))
        props.append(primitive_ico(
            f"HollowKeep_Interior_SconceCrystal_{index}",
            (x,3.05,keep_floor+4.3),(.22,.22,.38),rune,collection,2))
    for sign in (-1,1):
        props.append(primitive_cylinder("HollowKeep_Tower",(sign*6,7,8),(sign*6,7,15),1.55,stone,collection,1.15,12))
        props.append(primitive_cylinder("HollowKeep_Spire",(sign*6,7,14.5),(sign*6,7,18),1.25,shadow,collection,.015,9))
        for level in range(4):
            props.append(primitive_cube("HollowKeep_Buttress",(sign*6.6,4+level*2,2.5+level*2.2),(.8,1.0,2.3),stone,collection,.05))
    # Central abyss seal and broken monoliths.
    props.append(primitive_torus("Citadel_AbyssSeal",(0,-3,1.0),4.2,.22,rune,(collection), (math.pi/2,0,0)))
    for index in range(11):
        angle=index*math.tau/11
        x,y=math.cos(angle)*5.2,-3+math.sin(angle)*4.1
        z=terrain_height("hollow_citadel",x,y,index)
        props.append(primitive_ico(f"Citadel_Monolith_{index}",(x,y,z+2.0),(.6,.7,2.8),shadow if index%2 else stone,collection,1))
        props.append(primitive_cube(f"Citadel_Monolith_Rune_{index}",(x,y-.55,z+2.2),(.18,.08,1.2),rune,collection,.02))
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
        # A separate terrain-only copy becomes the non-rendering collision source.
        collision=terrain.copy()
        collision.data=terrain.data.copy()
        collection.objects.link(collision)
        collision.name=f"EOTR_{short_name}_TerrainCollision"
        collision.data.name=collision.name+"_Mesh"
        collision.data.materials.clear()
        collision["eotr_asset_role"]="Terrain-only collision mesh; no render materials"
        objects=[terrain]+props
        combined=join_region_meshes(collection,objects,f"EOTR_{short_name}_Environment_LOD0")
        region_dir=output/region_id
        region_dir.mkdir(parents=True,exist_ok=True)
        lod_ratios=(("LOD0",1.0),("LOD1",.54),("LOD2",.26))
        for lod_name,ratio in lod_ratios:
            if lod_name=="LOD0":
                lod_obj=combined
            else:
                lod_obj=combined.copy()
                lod_obj.data=combined.data.copy()
                collection.objects.link(lod_obj)
                lod_obj.name=f"EOTR_{short_name}_Environment_{lod_name}"
                modifier=lod_obj.modifiers.new("Mobile LOD reduction","DECIMATE")
                modifier.ratio=ratio
                bpy.ops.object.select_all(action="DESELECT")
                lod_obj.select_set(True)
                bpy.context.view_layer.objects.active=lod_obj
                bpy.ops.object.modifier_apply(modifier=modifier.name)
            filename=f"EOTR_{short_name}_Environment_{lod_name}.fbx"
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
        collision_path=region_dir/f"EOTR_{short_name}_TerrainCollision.fbx"
        export_fbx(collision_path,collision)
        records.append({
            "name":collision_path.stem,"path":f"{region_id}/{collision_path.name}",
            "type":"terrain-collider","region":region_id,
            "vertices":len(collision.data.vertices),
            "triangles":sum(len(poly.vertices)-2 for poly in collision.data.polygons),
            "sha256":sha256(collision_path)
        })
        source_assets.append({
            "region_id":region_id,"display_name":display_name,
            "collection":collection.name,
            "spawn_position":list(actual_spawn)
        })
        print(f"EOTR_REGION_BUILT {region_id}: LOD0/1/2 + terrain collision")

    expansion_blend=source_dir/"EOTR_Region_Expansion_Godot_Source.blend"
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
        "source_master":"godot/art/source/EOTR_Art_Source.blend",
        "source_master_was_modified":False,
        "license":"Original procedural region geometry appended in this repository; no external art assets used.",
        "regions":source_assets,
        "assets":records,
        "source_blend":{
            "path":"godot/art/source/EOTR_Region_Expansion_Godot_Source.blend",
            "size_bytes":expansion_blend.stat().st_size,
            "sha256":sha256(expansion_blend)
        }
    }
    manifest_path=source_dir/"EOTR_Godot_Region_Expansion_Manifest.json"
    manifest_path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    if len(records)!=16:
        raise RuntimeError(f"Expected 16 new region FBX files (four per region); got {len(records)}.")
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
