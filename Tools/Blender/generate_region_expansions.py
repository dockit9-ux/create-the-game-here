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
    if region_id == "verdant_reach":
        height = (math.sin(x * .31) * .22 + math.cos(y * .27) * .18 + math.sin((x + y) * .18) * .11)
        corridor = max(0.0, 1.0 - abs(x) / 3.6) * .65
        return height * (1.0 - corridor)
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
    shore_sand = pbr_material("EOTR_DrownedMire_ShoreSand", (.56, .43, .29, 1), metallic=.0, roughness=.84)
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
    # The Last Shore: an authored sandy shelf at the north-east edge of the Mire.
    # Its render vertices follow the same height function as the separate walkable
    # terrain collider, so the coast does not float above the physical ground.
    shore_vertices = []
    shore_faces = []
    shore_rows, shore_columns = 11, 19
    for row in range(shore_rows):
        source_y = -18.0 - row * 2.25
        for column in range(shore_columns):
            source_x = 13.0 + column * 1.45
            variation = (math.sin(source_x * .34 + row * .42) * .045 +
                         math.cos(source_y * .28 - column * .21) * .035)
            height = terrain_height("drowned_mire", source_x, source_y,
                                    row * shore_columns + column) + .035 + variation
            shore_vertices.append((source_x, source_y, height))
    for row in range(shore_rows - 1):
        for column in range(shore_columns - 1):
            a = row * shore_columns + column
            shore_faces.append((a, a + shore_columns, a + shore_columns + 1, a + 1))
    shore_mesh = bpy.data.meshes.new("EOTR_DrownedMire_LastShore_SandMesh")
    shore_mesh.from_pydata(shore_vertices, [], shore_faces)
    shore_mesh.materials.append(shore_sand)
    shore_mesh.update()
    shore_object = bpy.data.objects.new("EOTR_DrownedMire_LastShore_Sand", shore_mesh)
    collection.objects.link(shore_object)
    shore_object["eotr_asset_role"] = "Authored walkable shoreline sand surface"
    props.append(shore_object)

    # A shallow tidal surface extends beyond the dry sand edge.
    tide_vertices = []
    tide_faces = []
    tide_rows, tide_columns = 6, 15
    for row in range(tide_rows):
        source_y = -42.0 - row * 1.9
        for column in range(tide_columns):
            source_x = 15.0 + column * 1.7
            height = terrain_height("drowned_mire", source_x, source_y,
                                    400 + row * tide_columns + column) + .055
            tide_vertices.append((source_x, source_y, height))
    for row in range(tide_rows - 1):
        for column in range(tide_columns - 1):
            a = row * tide_columns + column
            tide_faces.append((a, a + tide_columns, a + tide_columns + 1, a + 1))
    tide_mesh = bpy.data.meshes.new("EOTR_DrownedMire_LastShore_TidalWaterMesh")
    tide_mesh.from_pydata(tide_vertices, [], tide_faces)
    tide_mesh.materials.append(water)
    tide_mesh.update()
    tide_object = bpy.data.objects.new("EOTR_DrownedMire_LastShore_TidalWater", tide_mesh)
    collection.objects.link(tide_object)
    tide_object["eotr_asset_role"] = "Shallow tidal water beyond the walkable shore"
    props.append(tide_object)

    # Three visible tide beacons are authored at the same anchors as Godot interactions.
    beacon_layout = ((18.0, -25.0), (27.0, -34.0), (36.0, -25.0))
    for index, (beacon_x, beacon_y) in enumerate(beacon_layout):
        beacon_z = terrain_height("drowned_mire", beacon_x, beacon_y, 700 + index) + .08
        props.append(primitive_cylinder(
            f"Mire_TideBeacon_Base_{index + 1:02d}",
            (beacon_x, beacon_y, beacon_z), (beacon_x, beacon_y, beacon_z + .38),
            .92, _shadow_stone, collection, .72, 12))
        props.append(primitive_cylinder(
            f"Mire_TideBeacon_Pillar_{index + 1:02d}",
            (beacon_x, beacon_y, beacon_z + .28), (beacon_x, beacon_y, beacon_z + 2.45),
            .24, wood, collection, .16, 9))
        props.append(primitive_torus(
            f"Mire_TideBeacon_RuneRing_{index + 1:02d}",
            (beacon_x, beacon_y, beacon_z + 1.78), .66, .11, _energy, collection))
        props.append(primitive_ico(
            f"Mire_TideBeacon_Crystal_{index + 1:02d}",
            (beacon_x, beacon_y, beacon_z + 2.78), (.38, .38, .72), _energy, collection, 2))

    lighthouse_x, lighthouse_y = 39.0, -34.5
    lighthouse_z = terrain_height("drowned_mire", lighthouse_x, lighthouse_y, 811) + .05
    props.append(primitive_cylinder(
        "Mire_LastShore_LanternTower",
        (lighthouse_x, lighthouse_y, lighthouse_z),
        (lighthouse_x, lighthouse_y, lighthouse_z + 5.8),
        .72, peat, collection, .42, 12))
    props.append(primitive_cylinder(
        "Mire_LastShore_LanternCrown",
        (lighthouse_x, lighthouse_y, lighthouse_z + 5.55),
        (lighthouse_x, lighthouse_y, lighthouse_z + 6.65),
        .92, _shadow_stone, collection, .56, 10))
    props.append(primitive_torus(
        "Mire_LastShore_LanternHalo",
        (lighthouse_x, lighthouse_y, lighthouse_z + 5.9), 1.18, .12, amber, collection))
    for index in range(9):
        x, y = 15.0 + index * 2.8, -39.0 - math.sin(index * .65) * 1.5
        z = terrain_height("drowned_mire", x, y, 900 + index) + .28
        props.append(primitive_ico(
            f"Mire_LastShore_SaltRock_{index:02d}", (x, y, z),
            (.8, .55, .38), _shadow_stone, collection, 1))
    for index in range(5):
        x, y = 16.0 + index * 4.2, -21.0 - index * 2.8
        z = terrain_height("drowned_mire", x, y, 950 + index) + .24
        props.append(primitive_cylinder(
            f"Mire_LastShore_Driftwood_{index:02d}",
            (x, y, z), (x + 1.8, y - .65, z + .08),
            .12, wood, collection, .075, 7))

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



# The following POI inventory mirrors GameCatalog.MapLocations. Each location is
# exported as its own named mesh object so Godot can preserve identity and add
# visible static trimesh collision without replacing the original region art.
LANDMARK_LOCATIONS = (
    ("verdant_reach", "loc.verdant.shrine", -2.4, 1.0, "shrine"),
    ("verdant_reach", "loc.verdant.bridge", 0.0, 9.0, "bridge"),
    ("verdant_reach", "loc.verdant.mira", -1.65, 1.75, "camp"),
    ("verdant_reach", "loc.verdant.boss", 7.0, 7.0, "arena"),
    ("verdant_reach", "loc.verdant.gate", 0.0, 13.5, "gate"),
    ("verdant_reach", "loc.verdant.rootbound_cavern", -8.0, 16.0, "cave"),
    ("verdant_reach", "loc.verdant.watchtower", 8.0, 16.0, "tower"),
    ("verdant_reach", "loc.verdant.willowhaven", -3.0, -0.5, "village"),
    ("ember_scar", "loc.ember.shrine", -5.0, 1.0, "shrine"),
    ("ember_scar", "loc.ember.crater", -5.0, 10.0, "crater"),
    ("ember_scar", "loc.ember.boss", 7.0, 7.0, "arena"),
    ("ember_scar", "loc.ember.gate", 0.0, 13.5, "gate"),
    ("ember_scar", "loc.ember.obsidian_mine", -8.0, 3.0, "mine"),
    ("ember_scar", "loc.ember.ashen_forge", 6.0, 3.0, "forge"),
    ("ember_scar", "loc.ember.ashfall_camp", -3.0, -0.5, "village"),
    ("frostveil", "loc.frost.shrine", -5.0, 1.0, "shrine"),
    ("frostveil", "loc.frost.lake", 0.0, 6.0, "lake"),
    ("frostveil", "loc.frost.boss", 7.0, 7.0, "arena"),
    ("frostveil", "loc.frost.gate", 0.0, 13.5, "gate"),
    ("frostveil", "loc.frost.blueglass_cavern", -8.0, 15.0, "cave"),
    ("frostveil", "loc.frost.windward_observatory", 8.0, 4.0, "observatory"),
    ("frostveil", "loc.frost.frostholm_refuge", -3.0, -0.5, "village"),
    ("drowned_mire", "loc.mire.shrine", -5.0, 1.0, "shrine"),
    ("drowned_mire", "loc.mire.pool", -4.5, 6.0, "pool"),
    ("drowned_mire", "loc.mire.boss", 7.0, 7.0, "arena"),
    ("drowned_mire", "loc.mire.gate", 0.0, 13.5, "gate"),
    ("drowned_mire", "loc.mire.sunken_ferry", -8.0, 14.0, "ferry"),
    ("drowned_mire", "loc.mire.drowned_chapel", 8.0, 16.0, "chapel"),
    ("drowned_mire", "loc.mire.reedwater_landing", -3.0, -0.5, "village"),
    ("drowned_mire", "loc.mire.last_shore", 27.0, 34.0, "shore"),
    ("hollow_citadel", "loc.citadel.shrine", 0.0, 3.0, "shrine"),
    ("hollow_citadel", "loc.citadel.core", 0.0, 12.0, "core"),
    ("hollow_citadel", "loc.citadel.boss", 7.0, 7.0, "arena"),
    ("hollow_citadel", "loc.citadel.final", 0.0, 18.0, "vault"),
    ("hollow_citadel", "loc.citadel.last_vigil", -3.0, -0.5, "village"),
    ("hollow_citadel", "loc.citadel.ashen_archive", -7.0, 14.0, "archive"),
    ("hollow_citadel", "loc.citadel.void_vault", 7.0, 14.0, "vault"),
)


def poi_surface(region_id, godot_x, godot_z, seed):
    """Convert Godot X/Z anchors to Blender X/Y and sample the authored terrain."""
    x, y = float(godot_x), -float(godot_z)
    if region_id == "verdant_reach":
        height = (math.sin(x * .31) * .22 + math.cos(y * .27) * .18 +
                  math.sin((x + y) * .18) * .11)
        corridor = max(0.0, 1.0 - abs(x) / 3.6) * .65
        height *= 1.0 - corridor
    else:
        height = terrain_height(region_id, x, y, seed)
    return x, y, height


def _join_landmark_poi(objects, location_id, kind):
    meshes = [obj for obj in objects if obj and obj.type == "MESH"]
    if not meshes:
        raise RuntimeError("Landmark POI produced no visible mesh: " + location_id)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    combined = bpy.context.object
    combined.name = "EOTR_POI_" + location_id.replace(".", "_")
    combined.data.name = combined.name + "_Mesh"
    combined["eotr_asset_role"] = "Original authored regional point-of-interest landmark"
    combined["eotr_poi_location_id"] = location_id
    combined["eotr_poi_kind"] = kind
    combined["eotr_poi_component_count"] = len(meshes)
    combined["eotr_collision_policy"] = "Visible landmark mesh receives static trimesh collision in Godot"
    return combined


def build_poi_structure(region_id, location_id, kind, anchor, materials, collection, rng):
    """Create a distinct landmark exterior; every POI remains a separate named mesh."""
    stone, shadow, energy, metal, accent, ground, foliage, wood = materials
    x, y, z = anchor
    objects = []

    def box(name, location, size, material, bevel=.045, rotation=0.0):
        obj = primitive_cube(name, location, size, material, collection, bevel, rotation)
        objects.append(obj)
        return obj

    def ico(name, location, size, material, subdivisions=2):
        obj = primitive_ico(name, location, size, material, collection, subdivisions)
        objects.append(obj)
        return obj

    def post(name, start, end, radius, material, top=None, sides=10):
        obj = primitive_cylinder(name, start, end, radius, material, collection,
                                  radius_top=top, vertices=sides)
        objects.append(obj)
        return obj

    def ring(name, location, major, minor, material, rotation=None):
        obj = primitive_torus(name, location, major, minor, material, collection, rotation)
        objects.append(obj)
        return obj

    if kind == "village":
        # Four roofed homes, market canopy, water well, notice board and shared fire.
        for index, (ox, oy) in enumerate(((-5.0, -4.5), (4.6, -4.4), (-5.0, 4.4), (4.8, 4.6))):
            hx, hy, hz = poi_surface(region_id, x + ox, -(y + oy), 300 + index)
            width, depth, wall_h = 3.35, 2.9, 2.2
            box(f"Village_House_{index}_Foundation", (hx, hy, hz + .16),
                (width + .3, depth + .3, .32), shadow)
            box(f"Village_House_{index}_Walls", (hx, hy, hz + 1.25),
                (width, depth, wall_h), stone)
            post(f"Village_House_{index}_Roof", (hx, hy, hz + 2.2),
                 (hx, hy, hz + 3.45), width * .72, wood, 0.0, 6)
            box(f"Village_House_{index}_Door", (hx, hy - depth * .505, hz + .76),
                (.72, .10, 1.5), shadow, .025)
            for side in (-1, 1):
                box(f"Village_House_{index}_Window_{side}",
                    (hx + side * width * .31, hy - depth * .515, hz + 1.5),
                    (.42, .075, .48), accent, .02)
            post(f"Village_House_{index}_Chimney",
                 (hx + width * .28, hy + depth * .18, hz + 2.35),
                 (hx + width * .28, hy + depth * .18, hz + 3.2),
                 .19, stone, .13, 8)
        box("Village_Well_Base", (x, y, z + .35), (1.8, 1.8, .7), stone, .12)
        post("Village_Well_Rim", (x, y, z + .75), (x, y, z + 1.1), .86, shadow, .86, 12)
        box("Village_Well_Cap", (x, y, z + 1.22), (1.95, 1.95, .18), metal, .04)
        for dx in (-1.35, 1.35):
            for dy in (-1.05, 1.05):
                post("Village_Market_Post", (x + dx, y + dy, z),
                     (x + dx, y + dy, z + 2.45), .09, wood, .07, 8)
        box("Village_Market_Canopy", (x, y, z + 2.3), (3.2, 2.65, .22), accent, .06)
        box("Village_Notice_Board", (x - 2.2, y - 1.3, z + 1.1), (1.2, .16, 1.8), wood, .025)
        ring("Village_Campfire_Ring", (x + 2.4, y + 1.8, z + .16), .72, .12, stone)

    elif kind == "camp":
        for index, (ox, oy) in enumerate(((-2.8, 0.0), (2.8, .2), (0.0, 3.2))):
            tx, ty, tz = poi_surface(region_id, x + ox, -(y + oy), 410 + index)
            box(f"Quest_Camp_Tent_{index}", (tx, ty, tz + 1.05), (2.7, 2.1, 1.95), wood, .06)
            post(f"Quest_Camp_Ridge_{index}", (tx, ty, tz + .8), (tx, ty, tz + 2.3),
                 .12, accent, .015, 6)
        for ox in (-1.3, 1.3):
            box("Quest_Camp_Supply_Crate", (x + ox, y - 2.7, z + .42), (1.0, 1.0, .84), wood, .06)
        box("Quest_Camp_Weapon_Rack", (x, y + 4.5, z + 1.25), (2.4, .2, 2.5), shadow, .04)
        ring("Quest_Campfire_Ring", (x, y + 1.6, z + .16), .8, .15, stone)
        ico("Quest_Campfire_Rift_Shard", (x, y + 1.6, z + .88), (.22, .22, .52), energy, 2)

    elif kind == "shrine":
        box("Shrine_Foundation", (x, y, z + .18), (5.8, 4.4, .36), shadow, .08)
        for step in range(3):
            box(f"Shrine_Step_{step}", (x, y - 1.25 + step * .44, z + .34 + step * .22),
                (4.2 - step * .48, 2.25 - step * .28, .24), stone, .035)
        box("Shrine_Altar", (x, y + .25, z + 1.5), (1.9, 1.3, 1.75), metal, .07)
        ring("Shrine_Rift_Ring", (x, y + .2, z + 2.55), 1.25, .12, accent, (math.pi / 2, 0, 0))
        ico("Shrine_Heart", (x, y + .18, z + 2.55), (.46, .46, .92), energy, 2)
        for side in (-1, 1):
            post("Shrine_Side_Crystal", (x + side * 1.8, y + .2, z + .45),
                 (x + side * 2.15, y + .2, z + 2.3), .28, energy, .012, 6)

    elif kind == "bridge":
        for index in range(12):
            by = y - 5.5 + index
            bx = x + math.sin(index * .26) * .65
            box(f"Landmark_Bridge_Deck_{index:02d}", (bx, by, z + .52), (4.0, 1.05, .28), stone, .05)
            if index % 2 == 0:
                for side in (-1, 1):
                    post("Landmark_Bridge_Rail_Post", (bx + side * 1.72, by, z + .56),
                         (bx + side * 1.72, by, z + 1.42), .095, shadow, .075, 8)
        for side in (-1, 1):
            box("Landmark_Bridge_Rail", (x + side * 1.72, y, z + 1.42), (.18, 11.4, .2), metal, .03)
            post("Landmark_Bridge_Support", (x + side * 1.45, y, z - 1.5),
                 (x + side * 1.45, y, z + .45), .22, shadow, .16, 8)

    elif kind in ("cave", "mine"):
        width = 5.2 if kind == "cave" else 4.2
        box("Cave_Mouth_Darkness", (x, y - .08, z + 1.65), (width, .22, 3.3), shadow, .08)
        for side in (-1, 1):
            box("Cave_Entrance_Pillar", (x + side * width * .48, y, z + 1.9), (.72, 1.0, 3.8), stone, .06)
            post("Cave_Rune_Crystal", (x + side * width * .7, y - .25, z + .45),
                 (x + side * width * .7, y - .25, z + 1.75), .18, energy, .01, 6)
        box("Cave_Entrance_Lintel", (x, y, z + 3.8), (width + .85, 1.0, .7), stone, .08)
        ring("Cave_Entrance_Rune", (x, y - .58, z + 2.15), 1.12, .11, accent, (math.pi / 2, 0, 0))
        for index in range(7):
            angle = math.pi + index * math.pi / 6
            ico("Cave_Entrance_Rubble",
                (x + math.cos(angle) * 3.3, y + math.sin(angle) * 1.1, z + .38),
                (.55, .7, .45), shadow if index % 2 else stone, 1)
        if kind == "mine":
            for side in (-1, 1):
                post("Mine_Timber_Brace", (x + side * 1.8, y - .25, z + .1),
                     (x, y - .25, z + 4.0), .18, wood, .09, 8)
            box("Mine_Timber_Header", (x, y - .28, z + 3.55), (4.8, .26, .25), wood)
            for index in range(5):
                box("Mine_Rail_Sleeper", (x, y + 1.8 + index * 1.1, z + .16),
                    (1.8, .28, .16), wood, .025)

    elif kind == "tower":
        for dx in (-1.5, 1.5):
            for dy in (-1.5, 1.5):
                post("Watchtower_Leg", (x + dx, y + dy, z),
                     (x + dx * 1.12, y + dy * 1.12, z + 5.7), .18, wood, .13, 8)
        box("Watchtower_Platform", (x, y, z + 4.2), (4.0, 4.0, .42), wood, .08)
        box("Watchtower_Railing", (x, y, z + 5.05), (4.0, .18, 1.45), stone, .04)
        box("Watchtower_Railing_Front", (x, y - 1.92, z + 5.05), (4.0, .18, 1.45), stone, .04)
        post("Watchtower_Roof", (x, y, z + 5.85), (x, y, z + 7.4), 2.35, wood, .02, 6)
        for side in (-1, 1):
            post("Watchtower_Ladder", (x + side * .8, y - 2.0, z),
                 (x + side * .8, y - 2.0, z + 4.2), .08, metal, .08, 6)

    elif kind == "arena":
        ring("Boss_Arena_Outer_Ring", (x, y, z + .18), 6.2, .32, metal)
        ring("Boss_Arena_Rift_Seal", (x, y, z + .28), 3.7, .15, accent)
        for index in range(8):
            angle = index * math.tau / 8
            px, py = x + math.cos(angle) * 6.0, y + math.sin(angle) * 6.0
            post("Boss_Arena_Pillar", (px, py, z), (px, py, z + 4.2), .38, stone, .12, 8)
            ico("Boss_Arena_Crystal", (px, py, z + 3.5), (.36, .36, .9), energy, 1)
        ico("Boss_Arena_Obelisk", (x, y, z + 1.45), (.7, .7, 2.5), shadow, 1)

    elif kind in ("gate", "vault"):
        height, width = (8.0, 8.0) if kind == "vault" else (6.8, 7.0)
        for side in (-1, 1):
            box("Rift_Gate_Pillar", (x + side * width * .42, y, z + height * .45),
                (1.0, 1.35, height * .9), stone, .08)
            for level in range(3):
                box("Rift_Gate_Inset", (x + side * width * .42, y - .72, z + 1.0 + level * 1.65),
                    (.56, .12, .75), metal, .02)
        box("Rift_Gate_Lintel", (x, y, z + height * .94), (width + 1.7, 1.5, .82), shadow, .09)
        ring("Rift_Gate_Portal_Ring", (x, y - .9, z + height * .48),
             2.15 if kind == "vault" else 1.8, .18, accent, (math.pi / 2, 0, 0))
        box("Rift_Gate_Threshold", (x, y - .9, z + .22), (width + 1.0, 2.2, .42), metal, .05)
        for side in (-1, 1):
            ico("Rift_Gate_Sigil", (x + side * 2.55, y - .85, z + height * .48),
                (.32, .32, .78), energy, 1)

    elif kind == "crater":
        for index in range(18):
            angle = index * math.tau / 18
            radius = 5.2 + .45 * math.sin(index * 1.7)
            px, py = x + math.cos(angle) * radius, y + math.sin(angle) * radius
            size = rng.uniform(.75, 1.45)
            ico("Crater_Rim_Basalt", (px, py, z + rng.uniform(.6, 1.2)),
                (size, size, size * 1.65), shadow if index % 3 else stone, 1)
        ico("Crater_Ember_Core", (x, y, z + .7), (1.4, 1.4, .72), energy, 2)
        ring("Crater_Heat_Ring", (x, y, z + .55), 3.0, .24, accent)

    elif kind == "forge":
        box("Forge_Foundation", (x, y, z + .2), (7.0, 6.0, .4), shadow, .08)
        box("Forge_Hearth", (x, y, z + 1.85), (5.2, 4.2, 3.3), stone, .08)
        box("Forge_Furnace_Mouth", (x, y - 2.16, z + 1.3), (2.0, .18, 1.8), shadow, .03)
        ico("Forge_Glowing_Core", (x, y - 2.3, z + 1.4), (.72, .22, .66), energy, 2)
        for side in (-1, 1):
            post("Forge_Chimney", (x + side * 2.0, y + 1.15, z + 2.6),
                 (x + side * 2.0, y + 1.15, z + 6.1), .52, metal, .38, 8)
        box("Forge_Sign", (x, y - 3.2, z + 3.0), (2.6, .16, .8), wood, .03)
        box("Forge_Anvil", (x + 2.4, y - 2.3, z + .82), (1.45, .82, .8), metal, .08)

    elif kind == "observatory":
        post("Observatory_Foundation", (x, y, z), (x, y, z + .85), 3.3, shadow, 3.3, 16)
        for index in range(6):
            angle = index * math.tau / 6
            px, py = x + math.cos(angle) * 2.65, y + math.sin(angle) * 2.65
            post("Observatory_Pillar", (px, py, z + .8), (px, py, z + 4.4), .22, stone, .14, 8)
        ring("Observatory_Astral_Ring", (x, y, z + 4.1), 2.6, .13, accent)
        post("Observatory_Telescope", (x - 1.2, y, z + 1.2), (x + 1.2, y - 1.5, z + 4.9),
             .22, metal, .10, 10)
        ico("Observatory_Lens", (x + 1.2, y - 1.5, z + 4.9), (.42, .42, .42), energy, 2)

    elif kind == "lake":
        for index in range(8):
            box("Frozen_Lake_Pier_Plate", (x, y - 4.0 + index * 1.1, z + .16),
                (3.0, 1.16, .28), accent if index % 3 == 0 else stone, .05)
        for side in (-1, 1):
            for index in range(4):
                px, py = x + side * 1.35, y - 3.2 + index * 2.0
                post("Lake_Pier_Crystal", (px, py, z + .2), (px, py, z + 1.65),
                     .22, energy, .01, 6)

    elif kind == "pool":
        for index in range(9):
            box("Mire_Pool_Boardwalk", (x, y - 4.0 + index, z + .38),
                (3.2, 1.05, .2), wood, .035)
        for side in (-1, 1):
            for index in range(4):
                px, py = x + side * 1.8, y - 3.0 + index * 2.0
                post("Mire_Lantern_Post", (px, py, z), (px, py, z + 2.4), .11, wood, .08, 8)
                ico("Mire_Lantern", (px, py, z + 2.1), (.2, .2, .28), energy, 1)
        for index in range(12):
            angle = index * math.tau / 12
            px, py = x + math.cos(angle) * 4.2, y + math.sin(angle) * 3.2
            post("Mire_Reed_Cluster", (px, py, z), (px, py, z + rng.uniform(1.0, 2.0)),
                 .07, foliage, .01, 6)

    elif kind == "ferry":
        ico("Sunken_Ferry_Hull", (x, y, z + .52), (3.5, 1.45, .66), wood, 2)
        box("Sunken_Ferry_Deck", (x, y, z + 1.0), (5.6, 2.4, .22), shadow, .05)
        box("Sunken_Ferry_Cabin", (x, y + .35, z + 1.9), (2.2, 1.75, 1.75), wood, .05)
        post("Sunken_Ferry_Mast", (x, y, z + 1.0), (x, y, z + 6.0), .14, metal, .08, 8)
        box("Sunken_Ferry_Sail", (x, y - .12, z + 4.0), (2.8, .12, 2.7), accent, .035)
        for side in (-1, 1):
            post("Sunken_Ferry_Mooring", (x + side * 3.6, y + .5, z),
                 (x + side * 3.6, y + .5, z + 1.6), .11, wood, .08, 8)

    elif kind == "shore":
        box("LastShore_StoneLanding", (x, y, z + .22), (8.5, 5.0, .44), shadow, .08)
        for index in range(7):
            px, py = x - 3.4 + index * 1.12, y - 4.3
            post("LastShore_PierPost", (px, py, z + .15), (px, py, z + 1.55), .13, wood, .08, 8)
        for index in range(6):
            box("LastShore_PierBoard", (x - 3.0 + index * 1.0, y - 4.3, z + 1.2),
                (.96, 4.8, .16), wood, .025)
        post("LastShore_LanternRemnant", (x + 2.7, y + .5, z + .35),
             (x + 2.7, y + .5, z + 5.2), .42, stone, .26, 10)
        ring("LastShore_LanternRing", (x + 2.7, y + .5, z + 4.2), 1.08, .12, energy)
        ico("LastShore_TideglassHeart", (x + 2.7, y + .5, z + 5.65),
            (.48, .48, .82), accent, 2)
        ico("LastShore_WreckedHull", (x - 2.5, y + 4.2, z + .42),
            (2.9, 1.05, .52), wood, 2)
        for index in range(4):
            angle = index * math.tau / 4
            px, py = x - 2.5 + math.cos(angle) * 2.4, y + 4.2 + math.sin(angle) * .8
            post("LastShore_WreckedRib", (px, py, z + .25),
                 (px + math.cos(angle) * .9, py + math.sin(angle) * .5, z + 1.5),
                 .12, shadow, .07, 7)

    elif kind == "chapel":
        box("Drowned_Chapel_Foundation", (x, y, z + .22), (7.0, 9.0, .44), shadow, .08)
        box("Drowned_Chapel_Walls", (x, y, z + 2.0), (5.8, 7.6, 3.6), stone, .06)
        post("Drowned_Chapel_Roof", (x, y, z + 3.7), (x, y, z + 6.0), 3.65, wood, .03, 6)
        box("Chapel_Door", (x, y - 3.85, z + 1.35), (1.4, .12, 2.7), shadow, .025)
        for side in (-1, 1):
            box("Chapel_Glass_Window", (x + side * 1.95, y - 3.88, z + 2.3),
                (.8, .1, 1.35), energy, .02)
        post("Chapel_Bell_Tower", (x + 2.1, y + 2.3, z + 4.1),
             (x + 2.1, y + 2.3, z + 7.4), .52, metal, .28, 8)
        ring("Chapel_Bell", (x + 2.1, y + 2.3, z + 6.35), .42, .07, accent)

    elif kind == "archive":
        box("Ashen_Archive_Foundation", (x, y, z + .2), (8.0, 7.0, .4), shadow, .08)
        box("Ashen_Archive_Hall", (x, y, z + 2.0), (6.8, 5.8, 3.6), stone, .07)
        for side in (-1, 1):
            post("Archive_Pillar", (x + side * 3.0, y - 2.7, z + .35),
                 (x + side * 3.0, y - 2.7, z + 4.5), .32, metal, .2, 10)
            for shelf in range(3):
                box("Archive_Shelf", (x + side * 2.0, y + .2, z + .8 + shelf * .8),
                    (1.25, 2.7, .14), wood, .025)
        box("Archive_Entry", (x, y - 2.97, z + 1.25), (1.35, .12, 2.5), shadow, .025)
        post("Archive_Rune_Spire", (x, y + 2.5, z + 3.5),
             (x, y + 2.5, z + 7.0), .34, energy, .02, 6)

    elif kind == "core":
        ring("Rift_Core_Outer", (x, y, z + .25), 5.0, .26, metal)
        ring("Rift_Core_Inner", (x, y, z + .38), 2.6, .16, accent)
        for index in range(9):
            angle = index * math.tau / 9
            px, py = x + math.cos(angle) * 4.3, y + math.sin(angle) * 4.3
            post("Rift_Core_Monolith", (px, py, z), (px, py, z + rng.uniform(3.0, 5.2)),
                 .42, shadow, .03, 7)
        ico("Rift_Core_Heart", (x, y, z + 1.8), (1.0, 1.0, 1.8), energy, 2)

    else:
        raise ValueError(f"Unknown regional POI kind '{kind}' for {location_id}")

    return _join_landmark_poi(objects, location_id, kind)


def build_region_landmark_kit(region_id, short_name, collection, materials, seed):
    """Build all visible POIs that already exist in GameCatalog.MapLocations."""
    definitions = [item for item in LANDMARK_LOCATIONS if item[0] == region_id]
    if not definitions:
        raise RuntimeError("No landmark locations are catalogued for " + region_id)
    created = []
    for index, (_region, location_id, godot_x, godot_z, kind) in enumerate(definitions):
        anchor = poi_surface(region_id, godot_x, godot_z, seed + index * 37)
        created.append(build_poi_structure(
            region_id, location_id, kind, anchor, materials, collection,
            random.Random(seed + index * 1009)))
    return created


# Six regional service buildings are deliberately placed away from every
# named shrine, dungeon entrance, boss arena, bridge and player start. Coordinates
# are authored in Godot X/Z, then converted to Blender X/Y at export time.
SETTLEMENT_LAYOUTS = {
    "verdant_reach": (
        (-14.0, -2.0, "home", -.12),
        (-8.0, -7.5, "herbalist", .18),
        (-15.5, -8.5, "workshop", -.22),
        (-2.5, -12.5, "inn", .08),
        (6.0, -9.5, "stall", .14),
        (11.5, -2.5, "watchpost", -.18),
    ),
    "ember_scar": (
        (-16.0, -3.0, "home", .10),
        (-11.0, -10.0, "smithy", -.18),
        (-4.0, -14.0, "supply", .12),
        (4.0, -14.0, "inn", -.10),
        (13.0, -10.0, "stall", .18),
        (15.0, -3.0, "watchpost", -.12),
    ),
    "frostveil": (
        (-16.0, -5.0, "home", -.12),
        (-12.0, -12.0, "warmhouse", .16),
        (-2.0, -16.0, "fishery", -.08),
        (8.0, -15.0, "inn", .12),
        (16.0, -7.0, "stall", -.18),
        (16.0, -1.0, "watchpost", .10),
    ),
    "drowned_mire": (
        (-17.0, -4.0, "stilt_home", -.10),
        (-17.0, 3.5, "reed_market", .12),
        (-16.0, 10.5, "netmaker", -.16),
        (15.0, -4.0, "stilt_home", .16),
        (16.0, 2.5, "apothecary", -.10),
        (15.0, 10.0, "lantern_post", .12),
    ),
    "hollow_citadel": (
        (-13.0, -9.0, "ruined_home", -.10),
        (-13.0, -2.0, "blacksmith", .12),
        (-13.0, 5.0, "guardhouse", -.14),
        (13.0, -9.0, "market", .10),
        (13.0, -2.0, "apothecary", -.12),
        (13.0, 5.0, "ruined_home", .16),
    ),
}


def settlement_surface(region_id, godot_x, godot_z, seed):
    """Sample the exact authored height function at a Godot X/Z settlement anchor."""
    x, y = float(godot_x), -float(godot_z)
    if region_id == "verdant_reach":
        height = (
            math.sin(x * .31) * .22 +
            math.cos(y * .27) * .18 +
            math.sin((x + y) * .18) * .11
        )
        corridor = max(0.0, 1.0 - abs(x) / 3.6) * .65
        height *= 1.0 - corridor
    else:
        height = terrain_height(region_id, x, y, seed)
    return x, y, height


def _join_settlement_building(objects, region_id, short_name, index, kind):
    meshes = [obj for obj in objects if obj and obj.type == "MESH"]
    if not meshes:
        raise RuntimeError("Settlement building produced no meshes: " + kind)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    combined = bpy.context.object
    combined.name = f"EOTR_SETTLEMENT_{short_name}_{index:02d}_{kind}"
    combined.data.name = combined.name + "_Mesh"
    combined["eotr_asset_role"] = "Original regional settlement service building"
    combined["eotr_settlement_region"] = region_id
    combined["eotr_settlement_kind"] = kind
    combined["eotr_collision_policy"] = "Visible service-building mesh receives a static trimesh collider in Godot"
    return combined


def build_settlement_building(region_id, short_name, index, kind, anchor,
                              materials, collection, yaw):
    """Author a complete regional service exterior from original Blender geometry."""
    stone, shadow, energy, metal, accent, ground, foliage, wood = materials
    x, y, z = anchor
    objects = []

    def box(name, location, size, material, bevel=.045, rotation=0.0):
        obj = primitive_cube(name, location, size, material, collection, bevel, rotation)
        objects.append(obj)
        return obj

    def sloped_box(name, location, size, material, rotation_x, rotation_z=0.0):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=location)
        obj = move_to_collection(bpy.context.object, collection)
        obj.name = name
        obj.scale = size
        obj.rotation_euler = (rotation_x, 0.0, rotation_z)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        if material:
            obj.data.materials.append(material)
        bevel = obj.modifiers.new("Weathered roof bevel", "BEVEL")
        bevel.width = .055
        bevel.segments = 2
        bevel.limit_method = "ANGLE"
        objects.append(obj)
        return obj

    def post(name, start, end, radius, material, top=None, sides=8):
        obj = primitive_cylinder(name, start, end, radius, material, collection,
                                 radius_top=top, vertices=sides)
        objects.append(obj)
        return obj

    # Each footprint is approximately 5.0 x 4.6 m. Foundations, walls and
    # the pitched roof use different material slots to read as real buildings
    # from the third-person camera rather than as single coloured blocks.
    stilted = kind in ("stilt_home", "netmaker", "lantern_post")
    compact = kind in ("stall", "reed_market", "market", "lantern_post")
    width = 3.2 if compact else 4.65
    depth = 3.0 if compact else 4.15
    wall_height = 2.35 if compact else 2.72
    foundation_z = z + (1.1 if stilted else .18)
    floor_top = foundation_z + .22
    wall_base = floor_top + .18
    wall_center = wall_base + wall_height * .5
    roof_eave = wall_base + wall_height + .25
    front_y = y - depth * .5 + .10
    rear_y = y + depth * .5 - .10

    if stilted:
        platform_z = z + 1.02
        for corner_x in (-width * .39, width * .39):
            for corner_y in (-depth * .36, depth * .36):
                post(f"Settle_{index}_Stilt",
                     (x + corner_x, y + corner_y, z + .02),
                     (x + corner_x, y + corner_y, platform_z),
                     .13, wood, .10, 8)
        box(f"Settle_{index}_RaisedPlatform",
            (x, y, platform_z + .08), (width + .34, depth + .32, .30), wood, .06)
    else:
        box(f"Settle_{index}_Foundation",
            (x, y, foundation_z), (width + .38, depth + .32, .34), shadow, .07)

    # The rear and side walls are continuous. The front wall is split to leave
    # a clear doorway and a visible wood door with a small stone threshold.
    box(f"Settle_{index}_RearWall",
        (x, rear_y, wall_center), (width, .24, wall_height), stone, .045)
    for side in (-1, 1):
        box(f"Settle_{index}_SideWall",
            (x + side * width * .5, y, wall_center), (.24, depth, wall_height), stone, .045)
        post(f"Settle_{index}_CornerBeam",
             (x + side * (width * .5 - .16), y - depth * .5 + .12, floor_top),
             (x + side * (width * .5 - .16), y - depth * .5 + .12,
              wall_base + wall_height + .05), .105, wood, .085, 6)

    if compact:
        front_segments = (-.93, .93)
        segment_width = 1.12
    else:
        front_segments = (-1.56, 1.56)
        segment_width = 1.42
    for side in front_segments:
        box(f"Settle_{index}_FrontWing",
            (x + side, front_y, wall_center),
            (segment_width, .24, wall_height), stone, .045)

    door_width = .88 if compact else 1.05
    box(f"Settle_{index}_DoorLintel",
        (x, front_y, wall_base + wall_height - .20),
        (door_width + .48, .30, .32), wood, .035)
    box(f"Settle_{index}_Door",
        (x, front_y - .025, wall_base + .93),
        (door_width, .15, 1.86), shadow if kind == "ruined_home" else wood, .035)
    box(f"Settle_{index}_Threshold",
        (x, front_y - .12, floor_top + .13),
        (door_width + .45, .58, .20), metal, .035)

    # Window shutters and tinted glass are placed symmetrically on the front
    # facade. They are not transparent planes that can create overdraw.
    for side in (-1, 1):
        wx = x + side * (1.55 if not compact else .90)
        box(f"Settle_{index}_WindowFrame",
            (wx, front_y - .04, wall_base + 1.50),
            (.74, .18, .70), wood, .035)
        box(f"Settle_{index}_WindowGlass",
            (wx, front_y - .145, wall_base + 1.50),
            (.52, .035, .48), accent, .018)
        box(f"Settle_{index}_WindowSill",
            (wx, front_y - .20, wall_base + 1.12),
            (.90, .32, .12), metal, .02)

    # Two separate roof planes create a readable ridge silhouette. The panel
    # normals are baked by Blender, so the imported meshes keep consistent PBR.
    roof_material = metal if region_id == "hollow_citadel" else wood
    sloped_box(f"Settle_{index}_RoofLeft",
        (x, y - .68, roof_eave + .73),
        (width + .72, 2.03, .22), roof_material, math.radians(35), yaw)
    sloped_box(f"Settle_{index}_RoofRight",
        (x, y + .68, roof_eave + .73),
        (width + .72, 2.03, .22), roof_material, math.radians(-35), yaw)
    post(f"Settle_{index}_RoofRidge",
         (x - width * .58, y, roof_eave + 1.48),
         (x + width * .58, y, roof_eave + 1.48),
         .105, accent if region_id == "hollow_citadel" else shadow,
         .105, 8)

    # Visible service props make each building communicate its gameplay role.
    if kind in ("shop", "smithy", "blacksmith", "herbalist", "apothecary",
                "reed_market", "market", "fishery", "netmaker", "supply"):
        counter_width = 2.6 if compact else 3.25
        box(f"Settle_{index}_ServiceCounter",
            (x, front_y - .90, floor_top + .84),
            (counter_width, .72, 1.18), wood, .05)
        box(f"Settle_{index}_CounterTop",
            (x, front_y - .90, floor_top + 1.47),
            (counter_width + .16, .88, .15), metal, .025)
        # An extended awning with two supports gives markets a distinct silhouette.
        awning_y = front_y - 1.40
        for side in (-1, 1):
            post(f"Settle_{index}_AwningSupport",
                 (x + side * (counter_width * .43), awning_y, floor_top + .18),
                 (x + side * (counter_width * .43), awning_y, wall_base + wall_height + .52),
                 .075, metal, .055, 6)
        sloped_box(f"Settle_{index}_Awning",
            (x, awning_y, wall_base + wall_height + .43),
            (counter_width + .55, 1.40, .16), accent, math.radians(8), yaw)

    if kind in ("smithy", "blacksmith", "workshop"):
        # A forge chimney, anvil and tool rack are unique to craft workshops.
        post(f"Settle_{index}_Chimney",
             (x + width * .32, y + depth * .26, roof_eave + .08),
             (x + width * .32, y + depth * .26, roof_eave + 2.10),
             .32, shadow, .23, 8)
        box(f"Settle_{index}_Anvil",
            (x - width * .38, front_y - .94, floor_top + .70),
            (.95, .62, .74), metal, .08)
        for level in range(3):
            box(f"Settle_{index}_ToolRack",
                (x + width * .37, y + depth * .12, floor_top + .95 + level * .36),
                (.82, .20, .10), wood, .018)

    if kind in ("inn", "warmhouse"):
        # A chimney and hanging lantern identify shelters from the approach.
        post(f"Settle_{index}_InnChimney",
             (x - width * .32, y + depth * .26, roof_eave + .06),
             (x - width * .32, y + depth * .26, roof_eave + 1.75),
             .26, stone, .20, 8)
        post(f"Settle_{index}_LanternHook",
             (x + width * .52, front_y - .28, floor_top + 1.85),
             (x + width * .52, front_y - .28, floor_top + 2.55),
             .045, metal, .035, 6)
        objects.append(primitive_ico(
            f"Settle_{index}_Lantern",
            (x + width * .52, front_y - .32, floor_top + 1.86),
            (.17, .17, .22), energy, collection, 1))

    if kind in ("watchpost", "guardhouse", "lantern_post"):
        # A raised signal lantern makes guards' posts visible above nearby roofs.
        post(f"Settle_{index}_SignalPole",
             (x + width * .52, y + depth * .35, floor_top),
             (x + width * .52, y + depth * .35, roof_eave + 1.45),
             .095, metal, .065, 8)
        objects.append(primitive_ico(
            f"Settle_{index}_SignalCrystal",
            (x + width * .52, y + depth * .35, roof_eave + 1.52),
            (.30, .30, .42), energy, collection, 1))

    # Distinct regional ornamentation: carved timber, volcanic vents, ice fins,
    # reeds/rope and citadel runes. They remain merged into one collider per house.
    if region_id == "verdant_reach":
        for side in (-1, 1):
            post(f"Settle_{index}_CarvedPost",
                 (x + side * (width * .55), front_y - .05, floor_top + .10),
                 (x + side * (width * .55), front_y - .05, roof_eave + .10),
                 .055, accent, .045, 6)
    elif region_id == "ember_scar":
        for vent in (-1, 1):
            post(f"Settle_{index}_HeatVent",
                 (x + vent * width * .25, y + depth * .38, roof_eave),
                 (x + vent * width * .25, y + depth * .38, roof_eave + .62),
                 .12, energy, .025, 6)
    elif region_id == "frostveil":
        for fin in (-1, 1):
            post(f"Settle_{index}_IceFin",
                 (x + fin * width * .52, y + depth * .42, floor_top + .08),
                 (x + fin * width * .52, y + depth * .42, roof_eave + .48),
                 .18, energy, .015, 6)
    elif region_id == "drowned_mire":
        for rope_side in (-1, 1):
            post(f"Settle_{index}_RopePost",
                 (x + rope_side * width * .55, front_y - .65, floor_top + .12),
                 (x + rope_side * width * .55, front_y - .65, roof_eave),
                 .055, wood, .04, 6)
    else:
        for rune_side in (-1, 1):
            box(f"Settle_{index}_CitadelRune",
                (x + rune_side * width * .50, front_y - .19, wall_base + 1.65),
                (.20, .06, .88), energy, .015)

    return _join_settlement_building(objects, region_id, short_name, index, kind)


def build_region_settlement_kit(region_id, short_name, collection, materials, seed):
    """Build six unique, collision-ready service buildings in each region."""
    definitions = SETTLEMENT_LAYOUTS.get(region_id)
    if definitions is None or len(definitions) != 6:
        raise RuntimeError(f"Region '{region_id}' must define six settlement service buildings.")

    created = []
    for index, (godot_x, godot_z, kind, yaw) in enumerate(definitions, start=1):
        anchor = settlement_surface(region_id, godot_x, godot_z, seed + index * 43)
        created.append(build_settlement_building(
            region_id, short_name, index, kind, anchor, materials,
            collection, yaw))
    if len(created) != 6 or len({obj.name for obj in created}) != 6:
        raise RuntimeError(f"Settlement kit '{region_id}' has incomplete or duplicate buildings.")
    return created


def export_fbx_collection(filepath: Path, objects):
    meshes = [obj for obj in objects if obj and obj.type == "MESH"]
    if not meshes:
        raise RuntimeError("Landmark FBX export has no visible meshes: " + str(filepath))

    # Settlement service buildings remain fully visible and collision-backed,
    # but their multi-part joined exteriors use real-time GI on Android. Bake
    # only the authored POI landmark meshes whose UV charts are dedicated to
    # the regional static-lighting atlas.
    lightmap_meshes = [
        obj for obj in meshes
        if not obj.name.startswith("EOTR_SETTLEMENT_")
    ]
    if not lightmap_meshes:
        raise RuntimeError("Landmark FBX has no eligible static POI meshes for LightmapUV: " + str(filepath))
    ensure_lightmap_uv2(lightmap_meshes)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(
        filepath=str(filepath), use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL", global_scale=1.0,
        axis_forward="-Z", axis_up="Y", use_mesh_modifiers=True,
        mesh_smooth_type="FACE", use_custom_props=True,
        path_mode="COPY", embed_textures=True, bake_anim=False)
    if not filepath.is_file() or filepath.stat().st_size < 4096:
        raise RuntimeError("Landmark FBX export is missing or unexpectedly small: " + str(filepath))




# Each room is authored as a separate, addressable Blender mesh and placed at the
# same far-world coordinates used by WorldInteriorCatalog.cs in Godot. The rooms
# are part of their region scene, but outside the outdoor play-space; portals
# move the player into these spaces without loading a second scene or losing state.
INTERIOR_LOCATIONS = (
    ("verdant_reach", "loc.verdant.mira", "camp", 220.0, 220.0),
    ("verdant_reach", "loc.verdant.rootbound_cavern", "cavern", 280.0, 220.0),
    ("verdant_reach", "loc.verdant.watchtower", "watchtower", 220.0, 280.0),
    ("verdant_reach", "loc.verdant.willowhaven", "village", 280.0, 280.0),

    ("ember_scar", "loc.ember.obsidian_mine", "mine", 360.0, 220.0),
    ("ember_scar", "loc.ember.ashen_forge", "forge", 420.0, 220.0),
    ("ember_scar", "loc.ember.ashfall_camp", "camp", 360.0, 280.0),

    ("frostveil", "loc.frost.blueglass_cavern", "cavern", 500.0, 220.0),
    ("frostveil", "loc.frost.windward_observatory", "observatory", 560.0, 220.0),
    ("frostveil", "loc.frost.frostholm_refuge", "refuge", 500.0, 280.0),

    ("drowned_mire", "loc.mire.sunken_ferry", "ferry", 640.0, 220.0),
    ("drowned_mire", "loc.mire.drowned_chapel", "chapel", 700.0, 220.0),
    ("drowned_mire", "loc.mire.reedwater_landing", "village", 640.0, 280.0),

    ("hollow_citadel", "loc.citadel.ashen_archive", "archive", 780.0, 220.0),
    ("hollow_citadel", "loc.citadel.void_vault", "vault", 840.0, 220.0),
    ("hollow_citadel", "loc.citadel.last_vigil", "refuge", 780.0, 280.0),
)


def unwrap_interior_lightmap_uv(obj):
    """Author a non-overlapping secondary UV channel for baked indoor lighting.

    The original UVMap remains untouched for albedo/normal/ORM textures.
    LightmapUV is exported as the FBX secondary UV channel (Godot UV2).
    """
    if obj is None or obj.type != "MESH" or not obj.data.polygons:
        raise RuntimeError("Lightmap UV generation requires a non-empty interior mesh.")

    data = obj.data
    existing = data.uv_layers.get("LightmapUV")
    if existing is not None:
        data.uv_layers.remove(existing)

    lightmap_layer = data.uv_layers.new(name="LightmapUV")
    data.uv_layers.active_index = len(data.uv_layers) - 1

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    try:
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(
            angle_limit=math.radians(66.0),
            island_margin=0.018,
            area_weight=0.0,
            correct_aspect=True,
            scale_to_bounds=True)
    finally:
        bpy.ops.object.mode_set(mode="OBJECT")

    layer = data.uv_layers.get("LightmapUV")
    if layer is None or len(layer.data) != len(data.loops):
        raise RuntimeError("Interior lightmap UV channel was not fully generated: " + obj.name)

    coordinates = [tuple(item.uv) for item in layer.data]
    if not coordinates:
        raise RuntimeError("Interior lightmap UV channel is empty: " + obj.name)

    minimum = [min(value[axis] for value in coordinates) for axis in range(2)]
    maximum = [max(value[axis] for value in coordinates) for axis in range(2)]
    if any(not math.isfinite(value) for uv in coordinates for value in uv):
        raise RuntimeError("Interior lightmap UV channel contains non-finite coordinates: " + obj.name)
    if min(minimum) < -0.001 or max(maximum) > 1.001:
        raise RuntimeError(
            f"Interior LightmapUV must fit inside the 0..1 atlas: {obj.name} {minimum}..{maximum}")
    if any(maximum[axis] - minimum[axis] < 0.01 for axis in range(2)):
        raise RuntimeError("Interior LightmapUV has a degenerate atlas extent: " + obj.name)

    obj["eotr_lightmap_uv_layer"] = "LightmapUV"
    obj["eotr_lightmap_uv_loop_count"] = len(layer.data)
    obj["eotr_lightmap_uv_bounds"] = [minimum[0], minimum[1], maximum[0], maximum[1]]
    obj["eotr_lightmap_uv_overlap_policy"] = "smart_project_non_overlapping_islands"
    return {
        "uv2_layer": "LightmapUV",
        "uv2_loop_count": len(layer.data),
        "uv2_bounds": [round(value, 6) for value in (*minimum, *maximum)]
    }


def build_interior_structure(region_id, location_id, kind, center, materials, collection):
    """Build one furnished, walkable room with an open portal doorway."""
    stone, shadow, energy, metal, accent, ground, foliage, wood = materials
    x, godot_z = float(center[0]), float(center[1])
    y = -godot_z
    objects = []

    def box(name, location, size, material, bevel=.045, rotation=0.0):
        obj = primitive_cube(name, location, size, material, collection, bevel, rotation)
        objects.append(obj)
        return obj

    def ico(name, location, size, material, subdivisions=2):
        obj = primitive_ico(name, location, size, material, collection, subdivisions)
        objects.append(obj)
        return obj

    def post(name, start, end, radius, material, top=None, sides=10):
        obj = primitive_cylinder(name, start, end, radius, material, collection,
                                 radius_top=top, vertices=sides)
        objects.append(obj)
        return obj

    def ring(name, location, major, minor, material, rotation=None):
        obj = primitive_torus(name, location, major, minor, material, collection, rotation)
        objects.append(obj)
        return obj

    # Three vertical levels are reserved for the forge, chapel and archive.
    # Their collision remains part of one original imported FBX per room.
    is_multifloor_dungeon = kind in ("forge", "chapel", "archive")
    wall_height = 13.2 if is_multifloor_dungeon else 5.1
    wall_center = wall_height * .5

    # A complete 18 x 16 metre interior shell. The front wall is deliberately
    # split into two wings, leaving a four-metre wide, walkable entry opening.
    box("Interior_Floor", (x, y, .10), (18.0, 16.0, .32), ground, .09)
    box("Interior_Back_Wall", (x, y + 7.85, wall_center), (18.0, .34, wall_height), shadow, .07)
    for side in (-1, 1):
        box("Interior_Side_Wall", (x + side * 8.85, y, wall_center), (.32, 16.0, wall_height), shadow, .07)
        post("Interior_Stone_Pillar", (x + side * 7.7, y - 6.8, .25),
             (x + side * 7.7, y - 6.8, wall_height - .25), .34, stone, .24, 8)
        post("Interior_Stone_Pillar", (x + side * 7.7, y + 6.7, .25),
             (x + side * 7.7, y + 6.7, 5.0), .34, stone, .24, 8)
        box("Interior_Front_Wing", (x + side * 6.35, y - 7.82, 2.25), (5.3, .34, 4.5), stone, .06)
        box("Interior_Door_Arch", (x + side * 2.0, y - 7.78, 4.35), (1.0, .46, 1.25), accent, .04)
    box("Interior_Door_Lintel", (x, y - 7.82, 4.55), (4.2, .42, .55), stone, .05)

    # Ceiling beams and hanging lamps make the interior read as a complete room.
    roof_beam_z = wall_height - .35
    box("Interior_Ceiling_Beam_Back", (x, y + 6.8, roof_beam_z), (17.0, .34, .45), wood, .06)
    box("Interior_Ceiling_Beam_Front", (x, y - 6.8, roof_beam_z), (17.0, .34, .45), wood, .06)
    for beam_x in (-6.0, -2.0, 2.0, 6.0):
        box("Interior_Ceiling_Rafter", (x + beam_x, y, roof_beam_z - .03), (.24, 13.6, .38), wood, .035)
    for lamp_x in (-5.5, 0.0, 5.5):
        post("Interior_Lantern_Hanger", (x + lamp_x, y, 4.55),
             (x + lamp_x, y, 3.9), .055, metal, .055, 8)
        ico("Interior_Energy_Lantern", (x + lamp_x, y, 3.72), (.24, .24, .32), energy, 2)

    # Framing the entrance from the inside makes the portal visually legible.
    ring("Interior_Rift_Threshold", (x, y - 7.58, 1.95), 1.62, .10, accent, (math.pi / 2, 0, 0))
    for side in (-1, 1):
        post("Interior_Threshold_Crystal", (x + side * 2.2, y - 7.5, .3),
             (x + side * 2.2, y - 7.5, 2.9), .17, energy, .02, 6)

    if is_multifloor_dungeon:
        # First and second galleries leave a central stairwell open. The two
        # switchback flights are continuous, visible meshes with real trimesh
        # collision; a player can climb them without a scripted floor warp.
        first_deck = 4.45
        second_deck = 8.85
        for side in (-1, 1):
            box("Dungeon_Floor_02_Gallery", (x + side * 5.55, y, first_deck),
                (5.7, 14.5, .34), ground, .055)
            box("Dungeon_Floor_03_Gallery", (x + side * 5.55, y, second_deck),
                (5.7, 14.5, .34), ground, .055)

        # A rear landing connects the first flight to floor two.
        box("Dungeon_Floor_02_Rear_Landing", (x, y + 6.9, first_deck),
            (5.7, 2.1, .34), ground, .055)
        # A front landing connects the second flight to the upper sanctum.
        box("Dungeon_Floor_03_Front_Landing", (x, y - 6.9, second_deck),
            (5.7, 2.1, .34), ground, .055)

        for index in range(12):
            step_y = y - 6.0 + index * 1.05
            step_height = .38 + index * .36
            box(f"Dungeon_Stair_Floor_01_Step_{index + 1:02d}",
                (x - 1.35, step_y, step_height), (2.65, .98, .26), metal, .035)

            upper_step_y = y + 6.0 - index * 1.05
            upper_step_height = 4.78 + index * .36
            box(f"Dungeon_Stair_Floor_02_Step_{index + 1:02d}",
                (x + 1.35, upper_step_y, upper_step_height), (2.65, .98, .26), metal, .035)

        post("Dungeon_Stair_Floor_01_Left_Rail",
             (x - 2.82, y - 6.0, .55), (x - 2.82, y + 5.5, 4.75),
             .085, accent, .075, 8)
        post("Dungeon_Stair_Floor_02_Right_Rail",
             (x + 2.82, y + 6.0, 4.95), (x + 2.82, y - 5.5, 9.15),
             .085, accent, .075, 8)

        for deck_z in (first_deck, second_deck):
            for lamp_x in (-6.0, 6.0):
                post("Dungeon_Gallery_Lantern_Hanger",
                     (x + lamp_x, y, deck_z + 3.2),
                     (x + lamp_x, y, deck_z + 2.5), .045, metal, .045, 8)
                ico("Dungeon_Gallery_Energy_Lantern",
                    (x + lamp_x, y, deck_z + 2.25), (.20, .20, .29), energy, 2)

        if kind == "forge":
            for deck_z in (first_deck, second_deck):
                box("Forge_Upper_Weapon_Rack", (x - 6.3, y + 1.2, deck_z + .72),
                    (.55, 3.4, 1.45), wood, .045)
                box("Forge_Upper_Anvil", (x + 5.4, y - 1.5, deck_z + .72),
                    (1.6, 1.15, 1.0), metal, .055)
        elif kind == "chapel":
            for deck_z in (first_deck, second_deck):
                post("Chapel_Upper_Relic_Pillar", (x - 6.2, y + 4.2, deck_z + .2),
                     (x - 6.2, y + 4.2, deck_z + 2.6), .20, accent, .08, 8)
                ring("Chapel_Upper_Rift_Seal", (x + 6.0, y - 3.3, deck_z + .75),
                     .82, .09, energy, (math.pi / 2, 0, 0))
        elif kind == "archive":
            for deck_z in (first_deck, second_deck):
                for side in (-1, 1):
                    box("Archive_Upper_Bookcase", (x + side * 7.0, y + 1.0, deck_z + 1.3),
                        (.4, 3.2, 2.7), wood, .035)
                    for shelf in range(3):
                        box("Archive_Upper_Shelf",
                            (x + side * 7.0, y + 1.0, deck_z + .45 + shelf * .8),
                            (.52, 3.25, .13), metal, .02)

    if kind in ("camp", "refuge"):
        # A lived-in shelter: bunks, blankets, supply chests, cookfire and a map table.
        for bed_x in (-5.8, 5.8):
            box("Shelter_Bed_Frame", (x + bed_x, y + 2.2, .55), (3.8, 2.1, .48), wood, .06)
            box("Shelter_Bed_Mattress", (x + bed_x, y + 2.2, .86), (3.55, 1.9, .22), accent, .05)
            box("Shelter_Pillow", (x + bed_x, y + 2.95, 1.03), (1.0, .72, .18), ground, .04)
            box("Shelter_Bedside_Chest", (x + bed_x, y + .45, .68), (1.05, .9, 1.1), shadow, .05)
        box("Shelter_Map_Table", (x, y + 1.4, 1.0), (4.0, 2.1, .24), wood, .05)
        for dx in (-1.6, 1.6):
            for dy in (.65, 2.15):
                post("Shelter_Table_Leg", (x + dx, y + dy, .15), (x + dx, y + dy, .92), .11, wood, .09, 8)
        ring("Shelter_Cookfire_Ring", (x, y - 3.2, .32), 1.15, .18, stone)
        ico("Shelter_Cookfire_Core", (x, y - 3.2, .72), (.48, .48, .55), energy, 2)
        for side in (-1, 1):
            box("Shelter_Supply_Stack", (x + side * 3.5, y - 3.8, .62), (1.7, 1.4, 1.1), wood, .05)

    elif kind == "village":
        # An inn/common hall interior with a bar, tables, stools, fireplace and shelving.
        box("Inn_Service_Counter", (x, y + 5.7, 1.1), (8.0, 1.0, 1.7), wood, .07)
        box("Inn_Counter_Top", (x, y + 5.7, 2.0), (8.25, 1.15, .18), metal, .035)
        for table_x in (-4.5, 4.5):
            box("Inn_Common_Table", (x + table_x, y + .4, .95), (3.2, 2.0, .22), wood, .05)
            for dx in (-1.15, 1.15):
                for dy in (-.65, .65):
                    post("Inn_Table_Leg", (x + table_x + dx, y + .4 + dy, .15),
                         (x + table_x + dx, y + .4 + dy, .86), .09, shadow, .08, 8)
            for stool_x in (-1.2, 1.2):
                box("Inn_Stool", (x + table_x + stool_x, y - 1.2, .55), (.72, .72, .85), wood, .06)
        box("Inn_Fireplace_Back", (x, y + 7.35, 2.0), (3.8, .42, 3.6), stone, .06)
        box("Inn_Fireplace_Mouth", (x, y + 7.08, 1.15), (1.7, .15, 1.8), shadow, .03)
        ico("Inn_Fireplace_Glow", (x, y + 6.92, 1.0), (.48, .18, .58), energy, 2)
        for shelf_y in (3.5, 5.0):
            box("Inn_Back_Shelf", (x - 6.9, y + shelf_y, 2.1), (.35, 2.2, 3.4), wood, .035)
        box("Inn_Notice_Board", (x + 6.9, y + 3.8, 2.0), (.18, 2.0, 2.6), metal, .035)

    elif kind in ("cavern", "mine"):
        # Distinct cave and mine dressing; mining chambers include supports and rails.
        for index in range(9):
            angle = index * math.tau / 9
            px, py = x + math.cos(angle) * 6.5, y + math.sin(angle) * 5.3
            height = 2.4 + (index % 4) * .62
            post("Cavern_Stalactite", (px, py, 4.7), (px + .22, py - .18, 4.7 - height),
                 .48, shadow if index % 2 else stone, .035, 7)
            ico("Cavern_Crystal_Cluster", (px * .98, py * .98, 1.3 + (index % 3) * .25),
                (.38, .42, 1.05 + (index % 2) * .3), energy, 1)
        for side in (-1, 1):
            post("Cavern_Rune_Pillar", (x + side * 4.8, y + 1.0, .2),
                 (x + side * 4.8, y + 1.0, 3.6), .28, accent, .02, 6)
        if kind == "mine":
            for side in (-1, 1):
                post("Mine_Timber_Support", (x + side * 3.2, y + 2.5, .2),
                     (x + side * 3.2, y + 2.5, 4.1), .22, wood, .16, 8)
            box("Mine_Crossbeam", (x, y + 2.5, 4.0), (7.0, .32, .32), wood, .04)
            for rail_x in (-.55, .55):
                box("Mine_Rail", (x + rail_x, y - .1, .28), (.14, 11.0, .22), metal, .025)
            box("Mine_Cart_Body", (x + 2.2, y - 1.2, .75), (1.6, 1.5, .9), metal, .08)
            for wheel_x in (1.5, 2.9):
                for wheel_y in (-1.9, -.5):
                    post("Mine_Cart_Wheel", (x + wheel_x, y + wheel_y, .35),
                         (x + wheel_x, y + wheel_y, .72), .32, shadow, .32, 10)
        else:
            ring("Cavern_Resonance_Ring", (x, y + .2, .32), 3.6, .16, accent)

    elif kind == "watchtower":
        box("Tower_Upper_Platform", (x, y + 2.0, 2.8), (10.0, 6.0, .42), wood, .08)
        for side in (-1, 1):
            post("Tower_Support", (x + side * 4.5, y + 2.0, .2),
                 (x + side * 4.5, y + 2.0, 4.7), .25, wood, .18, 8)
        for step in range(9):
            box("Tower_Stair_Step", (x - 5.5 + step * .58, y - 4.6 + step * .76,
                                     .38 + step * .29), (2.0, .85, .25), wood, .035)
        box("Tower_Observation_Table", (x + 2.8, y + 2.2, 3.35), (3.0, 1.6, .2), metal, .04)
        box("Tower_Slit_Window", (x, y + 7.62, 3.0), (5.2, .16, 1.7), shadow, .025)

    elif kind == "forge":
        box("Forge_Interior_Furnace", (x, y + 6.2, 2.3), (5.3, 2.1, 4.0), stone, .08)
        box("Forge_Interior_Mouth", (x, y + 5.08, 1.55), (2.15, .16, 2.1), shadow, .03)
        ico("Forge_Interior_Heart", (x, y + 4.9, 1.5), (.6, .2, .75), energy, 2)
        box("Forge_Anvil_Block", (x - 3.3, y + .4, 1.0), (2.0, 1.25, .9), metal, .06)
        box("Forge_Anvil_Horn", (x - 3.3, y - .5, 1.35), (1.1, .35, .35), metal, .05)
        box("Forge_Workbench", (x + 4.2, y + .8, 1.05), (3.8, 1.4, .2), wood, .05)
        for rack_x in (-6.1, 6.1):
            post("Forge_Tool_Rack", (x + rack_x, y + 2.5, .3),
                 (x + rack_x, y + 2.5, 3.6), .12, metal, .12, 8)
            for level in range(3):
                box("Forge_Weapon_Rack", (x + rack_x, y + 2.5, 1.2 + level * .78),
                    (1.2, .2, .12), wood, .02)

    elif kind == "observatory":
        post("Observatory_Interior_Column", (x, y + 1.2, .2),
             (x, y + 1.2, 4.4), .42, stone, .28, 12)
        ring("Observatory_Armillary_Ring_A", (x, y + 1.2, 2.9), 2.0, .12, accent, (math.pi / 2, .2, 0))
        ring("Observatory_Armillary_Ring_B", (x, y + 1.2, 2.9), 1.45, .10, metal, (.4, math.pi / 2, 0))
        post("Observatory_Telescope", (x - 5.7, y + 1.3, .8),
             (x - 3.6, y - 1.2, 3.9), .26, metal, .12, 10)
        ico("Observatory_Lens", (x - 3.6, y - 1.2, 3.9), (.5, .5, .5), energy, 2)
        box("Observatory_Chart_Table", (x + 4.8, y + 2.7, 1.1), (3.6, 2.4, .22), wood, .05)
        for side in (-1, 1):
            post("Observatory_Stair_Rail", (x + side * 6.0, y - 5.2, .2),
                 (x + side * 6.0, y + 1.2, 2.4), .12, metal, .08, 8)

    elif kind == "ferry":
        box("Ferry_Cabin_Floor", (x, y + 1.4, .42), (10.0, 7.8, .28), wood, .05)
        box("Ferry_Cabin_Console", (x, y + 5.0, 1.2), (4.5, 1.0, 1.5), shadow, .05)
        ring("Ferry_Steering_Wheel", (x, y + 4.35, 2.2), .9, .10, metal, (math.pi / 2, 0, 0))
        for bx in (-6.2, 6.2):
            for by in (-2.0, 2.0, 5.2):
                post("Ferry_Cargo_Barrel", (x + bx, y + by, .25),
                     (x + bx, y + by, 1.7), .52, wood, .42, 10)
        box("Ferry_Bunk", (x - 4.5, y - 4.2, .82), (3.2, 1.4, .3), accent, .04)

    elif kind == "chapel":
        box("Chapel_Altar", (x, y + 5.1, 1.5), (4.4, 1.5, 2.6), stone, .06)
        ring("Chapel_Rift_Sigil", (x, y + 4.25, 3.0), 1.45, .12, accent, (math.pi / 2, 0, 0))
        for row in range(3):
            for side in (-1, 1):
                bx = x + side * 3.7
                by = y - 3.5 + row * 2.3
                box("Chapel_Pew_Seat", (bx, by, .72), (3.6, .7, .22), wood, .035)
                box("Chapel_Pew_Back", (bx, by + .34, 1.28), (3.6, .16, 1.0), wood, .035)
        for side in (-1, 1):
            post("Chapel_Candle", (x + side * 1.8, y + 4.8, 2.8),
                 (x + side * 1.8, y + 4.8, 3.5), .12, metal, .04, 8)
            ico("Chapel_Candle_Flame", (x + side * 1.8, y + 4.8, 3.7), (.14, .14, .24), energy, 2)

    elif kind == "archive":
        for side in (-1, 1):
            for shelf_y in (-4.6, -1.4, 1.8, 5.0):
                box("Archive_Bookcase_Frame", (x + side * 6.8, y + shelf_y, 2.3),
                    (.5, 2.5, 4.2), wood, .035)
                for level in range(5):
                    box("Archive_Shelf", (x + side * 6.8, y + shelf_y, .55 + level * .8),
                        (.62, 2.55, .14), metal, .02)
                    for book in range(4):
                        box("Archive_Book", (x + side * 6.8, y + shelf_y - .85 + book * .55,
                                             .72 + level * .8), (.48, .38, .48),
                            accent if (book + level) % 3 == 0 else shadow, .018)
        box("Archive_Research_Table", (x, y + 1.3, 1.05), (5.8, 2.6, .22), wood, .045)
        ico("Archive_Rift_Lens", (x, y + 1.3, 1.55), (.8, .8, .65), energy, 2)
        box("Archive_Reading_Lectern", (x, y - 3.8, 1.2), (1.2, 1.2, 2.2), metal, .04)

    elif kind == "vault":
        for index in range(8):
            angle = index * math.tau / 8
            px, py = x + math.cos(angle) * 6.0, y + math.sin(angle) * 5.0
            post("Vault_Obsidian_Monolith", (px, py, .2),
                 (px, py, 3.9 + (index % 3) * .45), .38, shadow, .025, 7)
            ring("Vault_Rune_Halo", (px, py, 3.15), .72, .09, accent)
        ring("Vault_Central_Sigil", (x, y + .4, .32), 4.2, .18, metal)
        ico("Vault_Heart", (x, y + .4, 1.6), (1.1, 1.1, 1.8), energy, 2)
        box("Vault_Relic_Altar", (x, y + 4.0, 1.05), (3.7, 2.2, 1.8), stone, .06)

    else:
        raise ValueError(f"Unknown room kind '{kind}' for {location_id}")

    # Room-specific identity is preserved in Blender custom properties and as
    # an exported node name; Godot binds portal and save state by the same ID.
    meshes = [obj for obj in objects if obj and obj.type == "MESH"]
    if not meshes:
        raise RuntimeError("Interior room produced no visible meshes: " + location_id)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    room = bpy.context.object
    room.name = "EOTR_INTERIOR_" + location_id.replace(".", "_")
    room.data.name = room.name + "_Mesh"
    room["eotr_asset_role"] = "Original walkable regional interior room"
    room["eotr_interior_id"] = location_id
    room["eotr_interior_kind"] = kind
    room["eotr_interior_width"] = 18.0
    room["eotr_interior_depth"] = 16.0
    room["eotr_floor_count"] = 3 if is_multifloor_dungeon else 1
    room["eotr_floor_heights"] = [0.0, 4.45, 8.85] if is_multifloor_dungeon else [0.0]
    room["eotr_collision_policy"] = "Godot generates static trimesh collision from this visible room mesh"
    unwrap_interior_lightmap_uv(room)
    return room


def build_region_interior_kit(region_id, short_name, collection, materials):
    """Create every walkable room assigned to one region."""
    created = []
    definitions = [item for item in INTERIOR_LOCATIONS if item[0] == region_id]
    if len(definitions) < 3:
        raise RuntimeError(f"Region '{region_id}' has fewer than three interiors.")
    for _region, location_id, kind, center_x, center_z in definitions:
        created.append(build_interior_structure(
            region_id, location_id, kind, (center_x, center_z), materials, collection))
    return created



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


def ensure_lightmap_uv2(objects, island_margin=0.02):
    """Create a unique LightmapUV layer and fit its non-overlapping islands into 0..1."""
    prepared = 0
    for obj in objects:
        if not obj or obj.type != "MESH" or not obj.data.polygons:
            continue
        if obj.data.users > 1:
            obj.data = obj.data.copy()
        mesh = obj.data
        layer = mesh.uv_layers.get("LightmapUV")
        if layer is None:
            layer = mesh.uv_layers.new(name="LightmapUV")
        mesh.uv_layers.active = layer
        mesh.uv_layers.active_index = list(mesh.uv_layers).index(layer)

        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        if obj.mode != "OBJECT":
            bpy.ops.object.mode_set(mode="OBJECT")
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(
            angle_limit=66.0,
            island_margin=island_margin,
            area_weight=0.0,
            correct_aspect=True,
            scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")

        # Smart Project separates the UV islands. Pack Islands has produced a
        # zero-area UV layer for some joined mobile environment LOD meshes in
        # Blender 5.2, and scale_to_bounds can leave large meshes outside 0..1.
        # A single uniform scale+translation keeps every island's topology,
        # aspect ratio, relative spacing and non-overlap while fitting the whole
        # generated layout into the lightmap atlas.
        uv_values = [tuple(item.uv) for item in layer.data]
        if len(uv_values) != len(mesh.loops) or not uv_values:
            raise RuntimeError("LightmapUV generation returned incomplete loop data: " + obj.name)

        min_u = min(value[0] for value in uv_values)
        max_u = max(value[0] for value in uv_values)
        min_v = min(value[1] for value in uv_values)
        max_v = max(value[1] for value in uv_values)
        span_u = max_u - min_u
        span_v = max_v - min_v
        atlas_extent = max(span_u, span_v)
        if atlas_extent < 0.0001:
            raise RuntimeError(
                "LightmapUV generation produced a degenerate UV atlas: "
                + obj.name + f" (u={min_u:.6f}..{max_u:.6f}, v={min_v:.6f}..{max_v:.6f})")

        atlas_padding = min(.025, max(.006, island_margin))
        usable_extent = 1.0 - atlas_padding * 2.0
        normalization_scale = usable_extent / atlas_extent
        center_u = (min_u + max_u) * .5
        center_v = (min_v + max_v) * .5
        for item in layer.data:
            item.uv.x = (item.uv.x - center_u) * normalization_scale + .5
            item.uv.y = (item.uv.y - center_v) * normalization_scale + .5

        fitted = [tuple(item.uv) for item in layer.data]
        min_u = min(value[0] for value in fitted)
        max_u = max(value[0] for value in fitted)
        min_v = min(value[1] for value in fitted)
        max_v = max(value[1] for value in fitted)
        if min_u < atlas_padding - .001 or min_v < atlas_padding - .001 or \
                max_u > 1.0 - atlas_padding + .001 or max_v > 1.0 - atlas_padding + .001:
            raise RuntimeError("LightmapUV coordinates escaped the 0..1 atlas: " + obj.name)
        if (max_u - min_u) < 0.0001 or (max_v - min_v) < 0.0001:
            raise RuntimeError("LightmapUV generation produced a degenerate UV island: " + obj.name)

        obj["eotr_has_lightmap_uv2"] = True
        obj["eotr_lightmap_uv2_layer"] = "LightmapUV"
        obj["eotr_lightmap_uv2_padding"] = atlas_padding
        obj["eotr_lightmap_uv2_uniform_scale"] = normalization_scale
        prepared += 1

    if prepared == 0:
        raise RuntimeError("No static meshes were available for LightmapUV generation.")
    return prepared


def export_fbx(filepath: Path, obj):
    # Only the close-range LOD0 is baked into outdoor LightmapGI.
    # LOD1/LOD2 are runtime-dynamic replacements; UV2 generation on their
    # decimated meshes wastes atlas memory and can create degenerate charts.
    if filepath.stem.endswith("_Environment_LOD0"):
        ensure_lightmap_uv2([obj])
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
                "lightmap_uv2":True,"lightmap_uv2_layer":"LightmapUV",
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

    # Build additive, named POI architecture for all five mapped regions.
    landmark_kits = []
    for landmark_index, region_id in enumerate(MATERIAL_LIBRARY):
        short_name = {
            "verdant_reach": "VerdantReach",
            "ember_scar": "EmberScar",
            "frostveil": "Frostveil",
            "drowned_mire": "DrownedMire",
            "hollow_citadel": "HollowCitadel",
        }[region_id]
        stone_color = (*MATERIAL_LIBRARY[region_id]["stone"][0], 1.0)
        crystal_color = (*MATERIAL_LIBRARY[region_id]["crystal"][0], 1.0)
        metal_color = (*MATERIAL_LIBRARY[region_id]["metal"][0], 1.0)
        shadow_color = tuple(channel * .46 for channel in stone_color[:3]) + (1.0,)
        poi_materials = region_materials(
            region_id, short_name, stone_color, crystal_color, shadow_color,
            crystal_color, metal_color, texture_lookup)
        landmark_collection = make_collection("EOTR_RegionalLandmarks_" + short_name)
        poi_objects = build_region_landmark_kit(
            region_id, short_name, landmark_collection, poi_materials,
            args.seed + 7000 + landmark_index * 313)
        settlement_objects = build_region_settlement_kit(
            region_id, short_name, landmark_collection, poi_materials,
            args.seed + 11000 + landmark_index * 571)
        export_objects = poi_objects + settlement_objects
        region_dir = output / region_id
        region_dir.mkdir(parents=True, exist_ok=True)
        landmark_path = region_dir / f"EOTR_{short_name}_Landmarks.fbx"
        export_fbx_collection(landmark_path, export_objects)
        poi_ids = [item[1] for item in LANDMARK_LOCATIONS if item[0] == region_id]
        settlement_ids = [obj.name for obj in settlement_objects]
        vertices = sum(len(obj.data.vertices) for obj in export_objects)
        triangles = sum(
            sum(len(poly.vertices) - 2 for poly in obj.data.polygons)
            for obj in export_objects)
        asset = {
            "name": landmark_path.stem,
            "path": f"{region_id}/{landmark_path.name}",
            "type": "landmark-kit",
            "region": region_id,
            "vertices": vertices,
            "triangles": triangles,
            "poi_count": len(poi_objects),
            "poi_ids": poi_ids,
            "settlement_building_count": len(settlement_objects),
            "settlement_ids": settlement_ids,
            "lightmap_uv2": True,
            "lightmap_uv2_layer": "LightmapUV",
            "sha256": sha256(landmark_path),
        }
        records.append(asset)
        landmark_kits.append({
            "region_id": region_id,
            "path": asset["path"],
            "poi_count": len(poi_ids),
            "poi_ids": poi_ids,
            "settlement_building_count": len(settlement_objects),
            "settlement_ids": settlement_ids,
            "vertices": vertices,
            "triangles": triangles,
        })
        if len(poi_objects) != len(poi_ids):
            raise RuntimeError(f"Landmark POI count mismatch for {region_id}.")
        print(
            f"EOTR_LANDMARK_KIT_BUILT {region_id}: "
            f"{len(poi_ids)} POIs + {len(settlement_objects)} settlement buildings")

    # Build five additive interior libraries (16 walkable rooms) and keep each
    # room addressable by the same MapLocation ID used by the runtime portals.
    interior_kits = []
    interior_short_names = {
        "verdant_reach": "VerdantReach",
        "ember_scar": "EmberScar",
        "frostveil": "Frostveil",
        "drowned_mire": "DrownedMire",
        "hollow_citadel": "HollowCitadel",
    }
    for interior_index, region_id in enumerate(MATERIAL_LIBRARY):
        short_name = interior_short_names[region_id]
        stone_color = (*MATERIAL_LIBRARY[region_id]["stone"][0], 1.0)
        crystal_color = (*MATERIAL_LIBRARY[region_id]["crystal"][0], 1.0)
        metal_color = (*MATERIAL_LIBRARY[region_id]["metal"][0], 1.0)
        shadow_color = tuple(channel * .46 for channel in stone_color[:3]) + (1.0,)
        room_materials = region_materials(
            region_id, short_name, stone_color, crystal_color, shadow_color,
            crystal_color, metal_color, texture_lookup)
        room_collection = make_collection("EOTR_RegionalInteriors_" + short_name)
        room_objects = build_region_interior_kit(
            region_id, short_name, room_collection, room_materials)
        region_dir = output / region_id
        region_dir.mkdir(parents=True, exist_ok=True)
        interior_path = region_dir / f"EOTR_{short_name}_Interiors.fbx"
        export_fbx_collection(interior_path, room_objects)
        interior_ids = [item[1] for item in INTERIOR_LOCATIONS if item[0] == region_id]
        vertices = sum(len(obj.data.vertices) for obj in room_objects)
        triangles = sum(
            sum(len(poly.vertices) - 2 for poly in obj.data.polygons)
            for obj in room_objects
        )
        asset = {
            "name": interior_path.stem,
            "path": f"{region_id}/{interior_path.name}",
            "type": "interior-kit",
            "region": region_id,
            "interior_count": len(room_objects),
            "interior_ids": interior_ids,
            "vertices": vertices,
            "triangles": triangles,
            "lightmap_uv2": True,
            "lightmap_uv2_layer": "LightmapUV",
            "sha256": sha256(interior_path),
        }
        records.append(asset)
        interior_kits.append({
            "region_id": region_id,
            "path": asset["path"],
            "interior_count": len(interior_ids),
            "interior_ids": interior_ids,
            "vertices": vertices,
            "triangles": triangles,
        })
        if len(room_objects) != len(interior_ids):
            raise RuntimeError(f"Interior room count mismatch for {region_id}.")
        print(f"EOTR_INTERIOR_KIT_BUILT {region_id}: {len(interior_ids)} walkable interiors")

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
        "landmark_kits":landmark_kits,
        "interior_kits":interior_kits,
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
    if len(records)!=26:
        raise RuntimeError(f"Expected 26 regional FBX files (16 environment/collision + 5 landmark kits + 5 interior kits); got {len(records)}.")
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
    print("Regional FBX count (environment, collision, landmarks and interiors):",len(records))
    print("Mobile PBR texture map count:",len(texture_records))
    print("Expansion source:",expansion_blend)
    print("Manifest:",manifest_path)


if __name__=="__main__":
    main()
