#!/usr/bin/env python3
"""Append four new, source-authored region kits to the existing EOTR Blender master.

This script opens the already-committed EOTR_Art_Source.blend and adds only the
four missing region collections. It does not delete, regenerate or overwrite the
four hero forms or Verdant Reach source art. The original .blend and eight original
FBX exports remain byte-for-byte unchanged.
"""
from __future__ import annotations

import argparse
from array import array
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
    parser.add_argument("--output-dir", default="Assets/EchoesOfTheRift/Art/Generated/Regions")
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


# Runtime material library shared by all five biomes. Images are generated as
# deterministic tileable maps, saved as ordinary PNGs, and also referenced by
# the appended Blender source. Godot's mobile triplanar shader consumes the
# explicit ORM contract R=AO, G=roughness, B=metallic.
MATERIAL_LIBRARY = {
    "verdant_reach": {
        "terrain": ((.145, .245, .085), .94, .02, 5),
        "stone": ((.285, .325, .265), .86, .12, 8),
        "wood": ((.185, .078, .038), .88, .01, 4),
        "foliage": ((.105, .285, .065), .91, .00, 9),
        "metal": ((.48, .285, .095), .36, .78, 12),
        "crystal": ((.22, .055, .43), .24, .34, 11),
    },
    "ember_scar": {
        "terrain": ((.19, .052, .018), .96, .025, 5),
        "stone": ((.17, .105, .075), .88, .11, 8),
        "wood": ((.16, .062, .032), .9, .01, 4),
        "foliage": ((.22, .13, .055), .93, .00, 9),
        "metal": ((.44, .205, .065), .34, .82, 12),
        "crystal": ((.68, .085, .012), .22, .22, 11),
    },
    "frostveil": {
        "terrain": ((.46, .62, .73), .96, .015, 5),
        "stone": ((.32, .49, .61), .74, .14, 8),
        "wood": ((.13, .205, .255), .83, .01, 4),
        "foliage": ((.18, .32, .39), .88, .00, 9),
        "metal": ((.55, .69, .82), .27, .76, 12),
        "crystal": ((.31, .67, .94), .16, .24, 11),
    },
    "drowned_mire": {
        "terrain": ((.075, .135, .072), .98, .015, 5),
        "stone": ((.19, .235, .15), .91, .08, 8),
        "wood": ((.135, .082, .046), .92, .01, 4),
        "foliage": ((.09, .255, .125), .92, .00, 9),
        "metal": ((.32, .235, .105), .43, .66, 12),
        "crystal": ((.12, .46, .235), .21, .18, 11),
    },
    "hollow_citadel": {
        "terrain": ((.115, .125, .18), .97, .025, 5),
        "stone": ((.165, .18, .25), .84, .16, 8),
        "wood": ((.135, .095, .072), .88, .01, 4),
        "foliage": ((.15, .185, .23), .92, .00, 9),
        "metal": ((.235, .275, .39), .31, .83, 12),
        "crystal": ((.42, .105, .69), .19, .32, 11),
    },
}


def _periodic_height(u, v, seed, category):
    phase = (seed % 997) * .0017
    frequencies = {
        "terrain": (3, 5, 11, 19),
        "stone": (5, 7, 13, 23),
        "wood": (2, 9, 17, 31),
        "foliage": (6, 8, 15, 27),
        "metal": (4, 10, 18, 29),
        "crystal": (5, 9, 17, 33),
    }
    a, b, c, d = frequencies[category]
    macro = math.sin(math.tau * (a * u + phase)) * math.cos(math.tau * (b * v - phase))
    middle = math.sin(math.tau * (c * u + (b + 2) * v + phase * 1.7))
    fine = math.cos(math.tau * (d * u - (c + 3) * v - phase * .7))
    grain = 0.0
    if category == "wood":
        grain = .65 * math.sin(math.tau * (3 * u + 31 * v + phase)) * math.cos(math.tau * (5 * u + phase))
    elif category in ("stone", "terrain"):
        grain = .45 * math.sin(math.tau * (21 * u + 17 * v + phase))
    elif category == "foliage":
        grain = .5 * math.cos(math.tau * (13 * u + 7 * v + phase))
    # A second, higher-frequency periodic layer supplies real tangent-space
    # detail without introducing tile seams at the UV boundary.
    micro = math.sin(math.tau * ((d + 17) * u + (a + 29) * v + phase * 2.1)) * \
        math.cos(math.tau * ((c + 13) * u - (b + 23) * v - phase * 1.3))
    return .5 + .19 * macro + .105 * middle + .045 * fine + .025 * grain + .014 * micro


def _save_float_image(name, filepath, resolution, pixels, non_color=False):
    image = bpy.data.images.get(name)
    if image is not None:
        bpy.data.images.remove(image)
    image = bpy.data.images.new(name, width=resolution, height=resolution, alpha=False, float_buffer=False)
    # Set the color-space before writing pixels. Changing to Non-Color after
    # buffer assignment can invalidate generated map data in some Blender builds.
    if non_color:
        try:
            image.colorspace_settings.name = "Non-Color"
        except TypeError:
            pass
    source_channels = [pixels[channel::4] for channel in range(3)]
    source_ranges = [(min(values), max(values)) for values in source_channels]
    if any(high - low < 0.01 for low, high in source_ranges[:2]) and non_color:
        raise RuntimeError(f"Source normal/ORM pixel buffer is unexpectedly flat for {name}: {source_ranges}")
    image.pixels.foreach_set(array("f", pixels))
    image.update()
    image.filepath_raw = str(filepath.resolve())
    image.file_format = "PNG"
    memory_pixels = image.pixels[:]
    memory_ranges = []
    for channel in range(3):
        values = memory_pixels[channel::4]
        memory_ranges.append((min(values), max(values)))
    print(f"EOTR_TEXTURE_MEMORY {name} ranges={memory_ranges}")
    if non_color and any(high - low < 0.01 for low, high in memory_ranges[:2]):
        raise RuntimeError(f"Blender image buffer lost normal/ORM data for {name}: {memory_ranges}")
    image.save()
    # Keep the appended .blend self-contained while retaining the standalone PNG
    # files used by Godot's runtime mobile material factory.
    image.pack()
    return image




def png_channel_statistics(filepath, non_color=False):
    """Read the saved PNG back and report RGB min/max/stddev after disk encoding."""
    resolved_path = Path(filepath).resolve()
    check_image = bpy.data.images.load(str(resolved_path), check_existing=False)
    try:
        if non_color:
            try:
                check_image.colorspace_settings.name = "Non-Color"
            except TypeError:
                pass
        pixels = check_image.pixels[:]
        pixel_count = check_image.size[0] * check_image.size[1]
        result = []
        for channel in range(3):
            values = pixels[channel::4]
            low = min(values)
            high = max(values)
            mean = sum(values) / pixel_count
            variance = sum((value - mean) ** 2 for value in values) / pixel_count
            result.append({
                "min": round(float(low), 6),
                "max": round(float(high), 6),
                "stddev": round(math.sqrt(max(0.0, variance)), 6),
            })
        return result
    finally:
        bpy.data.images.remove(check_image)


def validate_texture_statistics(map_name, channel_statistics, filepath):
    """Reject flat normal/ORM maps even when the PNG file is technically present."""
    if len(channel_statistics) != 3:
        raise RuntimeError(f"Texture RGB statistics are missing: {filepath}")
    red, green, blue = channel_statistics
    if map_name in ("normal", "detail_normal"):
        for channel_name, channel in (("R", red), ("G", green)):
            if channel["stddev"] < 0.035 or channel["max"] - channel["min"] < 0.16:
                raise RuntimeError(
                    f"{map_name} map is too flat in {channel_name}: {filepath} {channel}")
    elif map_name == "orm":
        for channel_name, channel in (("AO", red), ("roughness", green)):
            if channel["stddev"] < 0.004 or channel["max"] - channel["min"] < 0.015:
                raise RuntimeError(
                    f"ORM map is too flat in {channel_name}: {filepath} {channel}")
    else:
        maximum_range = max(
            channel["max"] - channel["min"] for channel in (red, green, blue))
        maximum_stddev = max(channel["stddev"] for channel in (red, green, blue))
        if maximum_range < 0.015 or maximum_stddev < 0.003:
            raise RuntimeError(
                f"Albedo map has no meaningful RGB variation: {filepath} "
                f"range={maximum_range:.4f}, stddev={maximum_stddev:.4f}")


def generate_pbr_texture_set(region_id, category, output_root, seed):
    base_color, base_roughness, metallic, frequency = MATERIAL_LIBRARY[region_id][category]
    resolution = 384 if category == "terrain" else 256
    folder = output_root / region_id
    folder.mkdir(parents=True, exist_ok=True)
    albedo_pixels = []
    normal_pixels = []
    detail_pixels = []
    orm_pixels = []
    height_field = [[_periodic_height(x / resolution, y / resolution, seed, category)
                     for x in range(resolution)] for y in range(resolution)]

    for y in range(resolution):
        for x in range(resolution):
            value = height_field[y][x]
            right = height_field[y][(x + 1) % resolution]
            left = height_field[y][(x - 1) % resolution]
            down = height_field[(y + 1) % resolution][x]
            up = height_field[(y - 1) % resolution][x]
            dx = (right - left) * 11.5
            dy = (down - up) * 11.5
            length = math.sqrt(dx * dx + dy * dy + 1.0)
            nx, ny, nz = -dx / length, -dy / length, 1.0 / length

            detail_dx = dx * 3.8
            detail_dy = dy * 3.8
            detail_length = math.sqrt(detail_dx * detail_dx + detail_dy * detail_dy + 1.0)
            dnx, dny, dnz = -detail_dx / detail_length, -detail_dy / detail_length, 1.0 / detail_length

            grain = .78 + value * .44
            if category == "foliage":
                grain = .72 + value * .50
            elif category == "metal":
                grain = .90 + value * .20
            for channel in base_color:
                albedo_pixels.append(max(0.0, min(1.0, channel * grain)))
            albedo_pixels.append(1.0)

            normal_pixels.extend((nx * .5 + .5, ny * .5 + .5, nz * .5 + .5, 1.0))
            detail_pixels.extend((dnx * .5 + .5, dny * .5 + .5, dnz * .5 + .5, 1.0))

            occlusion = max(.68, min(1.0, .96 - max(0.0, .5 - value) * .48))
            rough = max(.055, min(1.0, base_roughness + (value - .5) * .30))
            orm_pixels.extend((occlusion, rough, metallic, 1.0))

    prefix = category
    images = {
        "albedo": _save_float_image(
            f"EOTR_{region_id}_{prefix}_Albedo", folder / f"{prefix}_albedo.png",
            resolution, albedo_pixels),
        "normal": _save_float_image(
            f"EOTR_{region_id}_{prefix}_Normal", folder / f"{prefix}_normal.png",
            resolution, normal_pixels, non_color=True),
        "detail_normal": _save_float_image(
            f"EOTR_{region_id}_{prefix}_DetailNormal", folder / f"{prefix}_detail_normal.png",
            resolution, detail_pixels, non_color=True),
        "orm": _save_float_image(
            f"EOTR_{region_id}_{prefix}_ORM", folder / f"{prefix}_orm.png",
            resolution, orm_pixels, non_color=True),
    }

    records = []
    for map_name in ("albedo", "normal", "detail_normal", "orm"):
        path = folder / f"{prefix}_{map_name}.png"
        channel_statistics = png_channel_statistics(
            path, non_color=(map_name != "albedo"))
        validate_texture_statistics(map_name, channel_statistics, path)
        records.append({
            "name": f"{region_id}_{prefix}_{map_name}",
            "region": region_id,
            "category": category,
            "map": map_name,
            "path": f"Materials/{region_id}/{path.name}",
            "width": resolution,
            "height": resolution,
            "size_bytes": path.stat().st_size,
            "sha256": sha256(path),
            "channel_statistics": channel_statistics,
        })
    return images, records


def attach_blender_material_maps(material, images, region_id, category):
    material["eotr_region"] = region_id
    material["eotr_material_category"] = category
    material["eotr_albedo_map"] = images["albedo"].filepath
    material["eotr_normal_map"] = images["normal"].filepath
    material["eotr_detail_normal_map"] = images["detail_normal"].filepath
    material["eotr_orm_map"] = images["orm"].filepath
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    shader = nodes.get("Principled BSDF")
    if shader is None:
        return
    base = nodes.new("ShaderNodeTexImage")
    base.name = f"EOTR_{region_id}_{category}_Albedo"
    base.label = "EOTR authored tileable albedo"
    base.image = images["albedo"]
    base.interpolation = "Linear"
    links.new(base.outputs["Color"], shader.inputs["Base Color"])

    # Store the ORM/normal maps in the Blender source and the manifest. Godot's
    # triplanar shader samples them in world space, so no generated UV projection
    # is fabricated for the unwrapped terrain meshes.


def generate_mobile_material_library(output_root, seed):
    texture_records = []
    texture_lookup = {}
    # Existing Verdant Reach is included in the new mobile texture library;
    # its original FBX geometry and original master .blend are not regenerated.
    for region_index, region_id in enumerate(MATERIAL_LIBRARY):
        for category_index, category in enumerate(MATERIAL_LIBRARY[region_id]):
            images, records = generate_pbr_texture_set(
                region_id, category, output_root, seed + region_index * 127 + category_index * 19)
            texture_lookup[(region_id, category)] = images
            texture_records.extend(records)
    return texture_lookup, texture_records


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
        micro = .075 * math.sin(x * .91 + math.sin(y * .43)) * math.cos(y * .83) + .028 * math.sin((x - y) * 1.57)
        return ridges + volcanic - fissure + micro
    if region_id == "frostveil":
        ridge = 3.0 * math.exp(-((x - 14) ** 2) / 72) + 3.6 * math.exp(-((x + 13) ** 2) / 88)
        peaks = 1.1 * math.sin(y * .13 + x * .07) + .55 * math.cos(x * .22)
        bowl = -0.65 * math.exp(-(x * x + y * y) / 160)
        micro = .055 * math.sin(x * .82 + y * .31) * math.cos(y * .91) + .025 * math.sin((x + y) * 1.42)
        return ridge + peaks + bowl + micro
    if region_id == "drowned_mire":
        wetland = .22 * math.sin(x * .33) + .18 * math.cos(y * .28)
        islands = .75 * math.exp(-((x - 10) ** 2 + (y + 5) ** 2) / 75)
        islands += .65 * math.exp(-((x + 12) ** 2 + (y - 8) ** 2) / 92)
        channels = -.42 * math.exp(-(x * x) / 28) - .30 * math.exp(-((x - 10) ** 2) / 18)
        micro = .035 * math.sin(x * 1.08) * math.cos(y * .94) + .018 * math.sin((x - y) * 1.7)
        return wetland + islands + channels + micro
    fortress = .18 * math.sin(x * .19) + .16 * math.cos(y * .18)
    plateau = 1.1 * math.exp(-(x * x + y * y) / 410)
    moat = -.42 * math.exp(-((abs(x) - 15) ** 2) / 9)
    micro = .045 * math.sin(x * .95 + y * .27) * math.cos(y * .88) + .022 * math.sin((x + y) * 1.43)
    return fortress + plateau + moat + micro


def build_terrain(region_id, collection, material, resolution=112, extent=52.0):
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


def foliage_card_mesh(name, origin, material, collection, cards):
    """Build one UV-mapped mesh from many low-poly, double-sided leaf cards.

    Cards are merged per plant rather than exported as one object per leaf. Their
    UVs sample the region foliage PBR maps and the final mesh remains inexpensive
    for the Android Mobile renderer.
    """
    vertices, faces, vertex_uvs = [], [], []
    for center, axis, length, width in cards:
        axis = Vector(axis).normalized()
        side = Vector((-axis.y * .28, axis.x * .28, .96))
        side = (side - axis * side.dot(axis)).normalized()
        center = Vector(center)
        base = center - axis * (length * .5)
        tip = center + axis * (length * .5)
        shoulder = center + axis * (length * .06)
        first = len(vertices)
        vertices.extend((
            tuple(base),
            tuple(shoulder - side * (width * .5)),
            tuple(tip),
            tuple(shoulder + side * (width * .5)),
        ))
        vertex_uvs.extend(((.5, 0.0), (0.0, .52), (.5, 1.0), (1.0, .52)))
        faces.append((first, first + 1, first + 2, first + 3))

    if not faces:
        raise RuntimeError("A foliage card mesh cannot be empty: " + name)

    obj = mesh_from_pydata(name, vertices, faces, collection, material, smooth=False)
    obj.location = origin
    uv_layer = obj.data.uv_layers.new(name="UVMap")
    for loop in obj.data.loops:
        uv_layer.data[loop.index].uv = vertex_uvs[loop.vertex_index]
    obj["eotr_asset_role"] = "UV-mapped mobile foliage cards; region foliage PBR and wind shader"
    obj["eotr_leaf_card_count"] = len(faces)
    return obj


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
    stone, dark, lava, metal, accent, ground, foliage, wood = materials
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
    # Rock clusters give readable foreground framing at multiple scales.
    for index in range(70):
        x, y = rng.uniform(-25, 25), rng.uniform(-25, 25)
        z = terrain_height("ember_scar", x, y, index)
        size = rng.uniform(.25, 1.15)
        props.append(primitive_ico(
            f"Scoria_Rock_{index:02d}", (x, y, z + size * .3),
            (size, size * rng.uniform(.6, 1.1), size * rng.uniform(.5, 1.2)),
            stone if index % 4 else dark, collection, 1))
    # Charred thorn scrub adds a readable low silhouette around the volcanic basin.
    # Each clump is one UV-mapped mesh with six wind-reactive cards, not six nodes.
    for index in range(18):
        x = rng.choice((-1, 1)) * rng.uniform(8.5, 23.0)
        y = rng.uniform(-21.0, 21.0)
        if x < 0 and -19.0 < y < 2.0:
            x = -x
        z = terrain_height("ember_scar", x, y, index) + .10
        thorn_cards = []
        for frond in range(6):
            angle = frond * math.tau / 6 + index * .17
            radial = (.72 + .06 * (frond % 2))
            thorn_cards.append((
                (math.cos(angle) * .12, math.sin(angle) * .12, .24 + .055 * frond),
                (math.cos(angle) * radial, math.sin(angle) * radial, .48 + .06 * (frond % 3)),
                rng.uniform(.62, .98),
                rng.uniform(.18, .29),
            ))
        props.append(foliage_card_mesh(
            f"Ember_ThornFronds_{index:02d}", (x, y, z), foliage, collection, thorn_cards))
    spawn = (-18.0, -18.0, .7)
    add_path(collection, metal, [(-18,-18,1),(-13,-13,1.1),(-8,-7,1.2),(-3,0,1.1)], 1.9, "EmberApproach")
    return terrain, props, spawn


def build_frostveil(collection, materials, rng):
    snow, ice, deep_ice, crystal, metal, ground, foliage, wood = materials
    terrain = build_terrain("frostveil", collection, ground, resolution=120, extent=56.0)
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
        props.append(primitive_cylinder(f"FrostPine_Trunk_{index}", (x,y,z), (x,y,z+h), .20, wood, collection, .08, 8))
        # Four staggered needle tiers use a single UV-mapped card mesh per tree.
        # The branch axes and leaf planes are crossed around the trunk for a full
        # silhouette from gameplay camera angles without hundreds of separate objects.
        needle_cards = []
        for tier in range(4):
            tier_z = h * (.34 + tier * .155)
            tier_scale = 1.12 - tier * .17
            for needle in range(10):
                angle = needle * math.tau / 10 + tier * .23
                radial_x, radial_y = math.cos(angle), math.sin(angle)
                center = (
                    radial_x * tier_scale * .42,
                    radial_y * tier_scale * .42,
                    tier_z,
                )
                axis = (radial_x * .94, radial_y * .94, .22)
                needle_cards.append((
                    center, axis,
                    1.72 * tier_scale,
                    .54 * tier_scale,
                ))
        props.append(foliage_card_mesh(
            f"FrostPine_NeedleCluster_{index:02d}",
            (x, y, z), foliage, collection, needle_cards))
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
    return terrain, props, spawn


def build_drowned_mire(collection, materials, rng):
    peat, _shadow_stone, _energy, moss, amber, ground, foliage, wood = materials
    water = pbr_material("EOTR_DrownedMire_Water", (.018, .105, .095, 1), metallic=.04, roughness=.16)
    terrain = build_terrain("drowned_mire", collection, ground, resolution=112, extent=56.0)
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
        # Mangrove crowns are built from broad, UV-mapped leaf cards. Each tree
        # is one merged foliage mesh so the shader can sway the crown as a group.
        canopy_cards = []
        for crown in range(5):
            crown_angle = crown * math.tau / 5 + index * .17
            crown_x = math.cos(crown_angle) * .78
            crown_y = math.sin(crown_angle) * .78
            crown_z = h * (.78 + .035 * math.sin(crown_angle * 2.0))
            for leaf in range(7):
                angle = crown_angle + (leaf - 3) * .31
                radius = .24 + .075 * (leaf % 3)
                leaf_center = (
                    crown_x + math.cos(angle) * radius,
                    crown_y + math.sin(angle) * radius,
                    crown_z + rng.uniform(-.16, .22),
                )
                canopy_cards.append((
                    leaf_center,
                    (math.cos(angle) * .83, math.sin(angle) * .83, rng.uniform(-.12, .24)),
                    rng.uniform(.82, 1.22),
                    rng.uniform(.28, .42),
                ))
        props.append(foliage_card_mesh(
            f"Mire_Canopy_Leaves_{index:02d}",
            (x, y, z), foliage, collection, canopy_cards))
    # Stilt village: clustered huts, stilts, raised platforms and walkways.
    for index,(x,y) in enumerate(((-10,9),(-5,13),(5,13),(10,8),(-9,17),(9,18))):
        z=terrain_height("drowned_mire",x,y,index)+.65
        props.append(primitive_cube(f"MireHut_Platform_{index}",(x,y,z),(4.1,3.5,.35),wood,collection,.06))
        for post in range(4):
            sx=x+(-1.55 if post%2==0 else 1.55)
            sy=y+(-1.2 if post<2 else 1.2)
            props.append(primitive_cylinder(f"MireHut_Stilt_{index}_{post}",(sx,sy,z-2.4),(sx,sy,z),.12,wood,collection,.10,8))
        props.append(primitive_cube(f"MireHut_Wall_{index}",(x,y,z+1.1),(3.2,2.6,2.2),peat,collection,.08))
        props.append(primitive_cylinder(f"MireHut_Roof_{index}",(x,y,z+2.1),(x,y,z+3.25),1.9,wood,collection,0,6))
        props.append(primitive_cube(f"MireHut_Door_{index}",(x,y-1.32,z+.65),(.8,.08,1.3),amber,collection,.025))
    # Reed fields and bioluminescent fungi.
    for index in range(75):
        x,y=rng.uniform(-24,24),rng.uniform(-24,24)
        z=terrain_height("drowned_mire",x,y,index)
        h=rng.uniform(.65,1.65)
        props.append(primitive_cylinder(f"Mire_Reed_{index}",(x,y,z),(x+rng.uniform(-.2,.2),y,z+h),.045,foliage,collection,.008,6))
    for index in range(25):
        x,y=rng.uniform(-22,22),rng.uniform(-22,22)
        z=terrain_height("drowned_mire",x,y,index)
        props.append(primitive_cylinder(f"Mire_Mushroom_Stem_{index}",(x,y,z),(x,y,z+.55),.07,peat,collection,.06,8))
        props.append(primitive_ico(f"Mire_Mushroom_Cap_{index}",(x,y,z+.62),(.38,.38,.16),amber,collection,2))
    spawn=(-18.0,-17.0,.55)
    add_path(collection,wood,[(-18,-17,.8),(-12,-12,1),(-7,-5,.8),(0,2,.6)],2.1,"Mire_Boardwalk")
    return terrain,props,spawn


def build_hollow_citadel(collection, materials, rng):
    basalt, stone, shadow, rune, metal, ground, foliage, wood=materials
    terrain=build_terrain("hollow_citadel",collection,ground,resolution=112,extent=54.0)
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
    props.append(primitive_cube("HollowKeep_Main",(0,7,6.2),(13,10,8.2),basalt,collection,.12))
    props.append(primitive_cube("HollowKeep_Gate",(0,1.85,4.6),(3.4,.25,5.8),metal,collection,.05))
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
    # Biome-tinted lichen breaks the stone silhouettes without obscuring the walls.
    for index in range(38):
        x = rng.choice((-1, 1)) * rng.uniform(6.8, 17.5)
        y = rng.uniform(-16.5, 16.5)
        z = terrain_height("hollow_citadel", x, y, index) + .18
        props.append(primitive_ico(
            f"Citadel_RuneLichen_{index:02d}", (x, y, z),
            (rng.uniform(.22, .62), rng.uniform(.18, .48), rng.uniform(.10, .24)),
            foliage, collection, 1))
    # Sparse wall-climbing ivy cards soften the basalt silhouette without
    # hiding gates, runes or walkable edges. One mesh per cluster is wind-reactive.
    for index in range(16):
        side = index % 4
        along = rng.uniform(-13.2, 13.2)
        height = rng.uniform(.8, 3.5)
        if side == 0:
            x, y = -18.90, along
        elif side == 1:
            x, y = 18.90, along
        elif side == 2:
            x, y = along, -18.90
        else:
            x, y = along, 18.90
        z = height + .1 * math.sin(index * .8)
        vine_cards = []
        for leaf in range(6):
            angle = leaf * math.tau / 6 + index * .11
            vine_cards.append((
                (math.cos(angle) * .10, math.sin(angle) * .10, .14 * leaf),
                (.24 + .08 * math.cos(angle), .18 * math.sin(angle), .91),
                rng.uniform(.55, .86),
                rng.uniform(.16, .25),
            ))
        props.append(foliage_card_mesh(
            f"Citadel_WallIvy_{index:02d}", (x, y, z), foliage, collection, vine_cards))
    spawn=(-18.0,-18.0,.8)
    add_path(collection,stone,[(-18,-18,1),(-12,-14,1.4),(-6,-9,1.8),(0,-4,2)],2.2,"Citadel_Approach")
    return terrain,props,spawn


def add_biome_microdetail(region_id, collection, materials, rng, count=108):
    """Adds lightweight, non-interactive close-range scatter while preserving authored landmarks."""
    stone, shadow, energy, metal, accent, ground, foliage, wood = materials
    created = []
    for index in range(count):
        x = rng.uniform(-25.0, 25.0)
        y = rng.uniform(-25.0, 25.0)
        # Preserve readable starts, approach lanes and principal landmarks.
        if abs(x + 18.0) < 3.4 and abs(y + 18.0) < 4.2:
            continue
        if abs(x) < 3.0 and -6.0 < y < 9.0:
            continue
        z = terrain_height(region_id, x, y, index) + .015
        scale = rng.uniform(.12, .43)
        if region_id == "ember_scar":
            material = energy if index % 13 == 0 else (shadow if index % 3 else stone)
            if index % 5 == 0:
                created.append(primitive_cylinder(
                    f"Ember_SlagShard_{index:03d}", (x, y, z),
                    (x + rng.uniform(-.18, .18), y + rng.uniform(-.16, .16), z + scale * 2.8),
                    scale * .5, material, collection, radius_top=.008, vertices=6))
            else:
                created.append(primitive_ico(
                    f"Ember_ScoriaDetail_{index:03d}", (x, y, z + scale * .28),
                    (scale * 1.35, scale, scale * .72), material, collection, 1))
        elif region_id == "frostveil":
            material = energy if index % 9 == 0 else (shadow if index % 2 else stone)
            if index % 4 == 0:
                created.append(primitive_cylinder(
                    f"Frost_GroundShard_{index:03d}", (x, y, z),
                    (x + rng.uniform(-.16, .16), y, z + scale * 2.3),
                    scale * .35, material, collection, radius_top=.006, vertices=6))
            else:
                created.append(primitive_ico(
                    f"Frost_SnowDrift_{index:03d}", (x, y, z + scale * .22),
                    (scale * 1.7, scale * 1.35, scale * .55), stone if index % 3 else shadow,
                    collection, 1))
        elif region_id == "drowned_mire":
            if index % 3 == 0:
                created.append(primitive_cylinder(
                    f"Mire_ReedCluster_{index:03d}", (x, y, z),
                    (x + rng.uniform(-.18, .18), y + rng.uniform(-.18, .18), z + scale * 3.0),
                    scale * .13, foliage, collection, radius_top=.012, vertices=5))
            else:
                created.append(primitive_ico(
                    f"Mire_RootKnuckle_{index:03d}", (x, y, z + scale * .22),
                    (scale * 1.7, scale * .9, scale * .65), shadow, collection, 1))
        else:
            material = energy if index % 11 == 0 else (shadow if index % 2 else stone)
            if index % 6 == 0:
                created.append(primitive_cylinder(
                    f"Citadel_RuneShard_{index:03d}", (x, y, z),
                    (x + rng.uniform(-.12, .12), y, z + scale * 2.2),
                    scale * .35, material, collection, radius_top=.006, vertices=5))
            else:
                created.append(primitive_ico(
                    f"Citadel_MasonryFragment_{index:03d}", (x, y, z + scale * .28),
                    (scale * 1.5, scale * .95, scale), material, collection, 1))
    return created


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


def region_materials(region_id, short_name, base, accent, shadow, glow, metal, texture_lookup):
    definitions = (
        ("Stone", base, .16, .84, "stone"),
        ("ShadowStone", shadow, .24, .72, "stone"),
        ("Energy", glow, .52, .26, "crystal"),
        ("Metal", metal, .82, .32, "metal"),
        ("Accent", accent, .38, .28, "crystal"),
        ("Terrain", base, .03, .95, "terrain"),
        ("Foliage", (*MATERIAL_LIBRARY[region_id]["foliage"][0], 1.0), .0, .92, "foliage"),
        ("Wood", (*MATERIAL_LIBRARY[region_id]["wood"][0], 1.0), .01, .88, "wood"),
    )
    result = []
    for suffix, color, metallic, roughness, category in definitions:
        material = pbr_material(
            f"EOTR_{short_name}_{suffix}", color, metallic=metallic, roughness=roughness,
            emission=glow if suffix in ("Energy", "Accent") else None,
            emission_strength=1.8 if suffix == "Energy" else .6)
        attach_blender_material_maps(
            material, texture_lookup[(region_id, category)], region_id, category)
        result.append(material)
    return tuple(result)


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
    texture_lookup, texture_records = generate_mobile_material_library(output / "Materials", args.seed)
    records=[]
    source_assets=[]
    for region_id,short_name,display_name,base,accent,shadow,glow,metal,spawn in REGIONS:
        collection=make_collection("EOTR_NewRegion_"+short_name)
        materials=region_materials(
            region_id, short_name, base, accent, shadow, glow, metal, texture_lookup)
        terrain,props,actual_spawn=build_functions[region_id](collection,materials,rng)
        props.extend(add_biome_microdetail(region_id, collection, materials, rng))
        # Capture card counts before join_region_meshes() removes the source objects.
        foliage_card_meshes = [
            obj for obj in props
            if obj.type == "MESH" and "eotr_leaf_card_count" in obj
        ]
        foliage_card_mesh_count = len(foliage_card_meshes)
        foliage_card_count = sum(
            int(obj["eotr_leaf_card_count"]) for obj in foliage_card_meshes)
        terrain_layout = {
            "ember_scar": (52.0, 56),
            "frostveil": (56.0, 60),
            "drowned_mire": (56.0, 56),
            "hollow_citadel": (54.0, 56),
        }
        collision_extent, collision_resolution = terrain_layout[region_id]
        collision = build_terrain(
            region_id, collection, None, resolution=collision_resolution, extent=collision_extent)
        collision.name=f"EOTR_{short_name}_TerrainCollision"
        collision.data.name=collision.name+"_Mesh"
        collision.data.materials.clear()
        collision["eotr_asset_role"]="Independent lower-density walkable terrain; no render materials"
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
            "spawn_position":list(actual_spawn),
            "foliage_card_mesh_count": foliage_card_mesh_count,
            "foliage_card_count": foliage_card_count
        })
        print(f"EOTR_REGION_BUILT {region_id}: LOD0/1/2 + terrain collision")

    expansion_blend=source_dir/"EOTR_Region_Expansion_Source.blend"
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
        "textures":texture_records,
        "source_blend":{
            "path":"Tools/Blender/Generated/Source/EOTR_Region_Expansion_Source.blend",
            "size_bytes":expansion_blend.stat().st_size,
            "sha256":sha256(expansion_blend)
        }
    }
    manifest_path=output/"EOTR_Region_Expansion_Manifest.json"
    manifest_path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    if len(records)!=16:
        raise RuntimeError(f"Expected 16 new region FBX files (four per region); got {len(records)}.")
    for item in records:
        path=output/item["path"]
        if not path.is_file() or path.stat().st_size<4096 or sha256(path)!=item["sha256"]:
            raise RuntimeError("Region asset failed integrity validation: "+str(path))
    if len(texture_records) != 120:
        raise RuntimeError(f"Expected 120 authored PBR texture maps (5 biomes x 6 categories x 4 maps); got {len(texture_records)}.")
    for item in texture_records:
        path = output / item["path"]
        if not path.is_file() or path.stat().st_size < 1024 or sha256(path) != item["sha256"]:
            raise RuntimeError("PBR texture failed integrity validation: " + str(path))
    print("EOTR_REGION_EXPANSION_OK")
    print("New region FBX count:",len(records))
    print("Mobile PBR texture map count:",len(texture_records))
    print("Expansion source:",expansion_blend)
    print("Manifest:",manifest_path)


if __name__=="__main__":
    main()
