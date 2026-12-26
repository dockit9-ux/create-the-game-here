#!/usr/bin/env python3
"""Build original ECHOES OF THE RIFT hero/forms and a Verdant Reach art kit.

Pinned authoring tool: Blender 5.2.5 LTS.
This script uses only Blender's bundled Python API and original procedural geometry.
Run:
  blender --background --factory-startup --python Tools/Blender/generate_eotr_assets.py -- \
    --output-dir godot/art --source-dir godot/art/source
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
import bmesh
from mathutils import Vector


PINNED_BLENDER = (5, 2, 5)
# These are the four unlockable transformations. The base protagonist is a
# separate production asset and is deliberately not part of this gameplay catalogue.
FORM_SPECS = (
    ("RiftAwakening", "EOTR_Hero_RiftAwakening", (0.035, 0.10, 0.16, 1.0),
     (0.03, 0.88, 0.78, 1.0), (0.10, 0.48, 0.55, 1.0), "TEAL"),
    ("WildheartAscension", "EOTR_Hero_WildheartAscension", (0.10, 0.16, 0.09, 1.0),
     (0.31, 0.62, 0.18, 1.0), (0.68, 0.36, 0.12, 1.0), "ROOT"),
    ("AstralAscendant", "EOTR_Hero_AstralAscendant", (0.10, 0.13, 0.25, 1.0),
     (0.42, 0.67, 1.0, 1.0), (0.80, 0.90, 1.0, 1.0), "ASTRAL"),
    ("RiftSovereign", "EOTR_Hero_RiftSovereign", (0.045, 0.025, 0.085, 1.0),
     (0.72, 0.11, 0.94, 1.0), (0.92, 0.58, 1.0, 1.0), "VOID"),
)
BASE_HERO_SPEC = (
    "Base", "EOTR_Hero_Base",
    (0.095, 0.115, 0.145, 1.0),
    (0.16, 0.31, 0.46, 1.0),
    (0.58, 0.62, 0.68, 1.0),
    "WARDEN",
)


def parse_args():
    raw = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", default="godot/art")
    parser.add_argument("--source-dir", default="godot/art/source")
    parser.add_argument("--seed", type=int, default=260611)
    return parser.parse_args(raw)


def activate(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    return obj


def apply_transform(obj):
    activate(obj)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)


def make_material(name, color, metallic=0.0, roughness=0.55, emission=None, emission_strength=0.0):
    existing = bpy.data.materials.get(name)
    material = existing if existing else bpy.data.materials.new(name)
    material.diffuse_color = color
    material.use_nodes = True
    shader = material.node_tree.nodes.get("Principled BSDF")
    if shader:
        shader.inputs["Base Color"].default_value = color
        shader.inputs["Metallic"].default_value = metallic
        shader.inputs["Roughness"].default_value = roughness
        emission_socket = shader.inputs.get("Emission Color") or shader.inputs.get("Emission")
        strength_socket = shader.inputs.get("Emission Strength")
        if emission is not None and emission_socket is not None:
            emission_socket.default_value = emission
        if strength_socket is not None:
            strength_socket.default_value = max(0.0, emission_strength)
    return material


def assign_material(obj, material):
    if obj.data.materials:
        obj.data.materials.clear()
    obj.data.materials.append(material)
    return obj


def weight_to_bone(obj, bone_name):
    group = obj.vertex_groups.new(name=bone_name)
    if len(obj.data.vertices):
        group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    return obj


def add_sphere(name, location, scale, material, bone=None, segments=24, rings=16):
    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=segments, ring_count=rings, radius=1.0, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    apply_transform(obj)
    assign_material(obj, material)
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    if bone:
        weight_to_bone(obj, bone)
    return obj


def add_ico(name, location, scale, material, subdivisions=2, bone=None):
    bpy.ops.mesh.primitive_ico_sphere_add(
        subdivisions=subdivisions, radius=1.0, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    apply_transform(obj)
    assign_material(obj, material)
    if bone:
        weight_to_bone(obj, bone)
    return obj


def add_cube(name, location, scale, material, bevel=0.035, bone=None):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    apply_transform(obj)
    if bevel > 0:
        modifier = obj.modifiers.new("Crafted edge bevel", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
        modifier.limit_method = "ANGLE"
        activate(obj)
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    assign_material(obj, material)
    if bone:
        weight_to_bone(obj, bone)
    return obj


def add_cylinder(name, start, end, radius, material, radius_top=None, bone=None, vertices=12):
    a, b = Vector(start), Vector(end)
    direction = b - a
    if direction.length < 0.0001:
        raise ValueError("Zero-length cylinder: " + name)
    top = radius if radius_top is None else radius_top
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices, radius1=radius, radius2=top,
        depth=direction.length, location=(a + b) * 0.5)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = direction.to_track_quat("Z", "Y")
    apply_transform(obj)
    assign_material(obj, material)
    for polygon in obj.data.polygons:
        if len(polygon.vertices) > 4:
            polygon.use_smooth = True
    if bone:
        weight_to_bone(obj, bone)
    return obj


def add_torus(name, location, major_radius, minor_radius, material, bone=None, rotation=None):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=40, minor_segments=10,
        location=location, major_radius=major_radius, minor_radius=minor_radius)
    obj = bpy.context.object
    obj.name = name
    if rotation:
        obj.rotation_euler = rotation
    apply_transform(obj)
    assign_material(obj, material)
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    if bone:
        weight_to_bone(obj, bone)
    return obj



def add_shield_panel(
    name, center, width, height, depth, material, bone=None,
    taper=0.58, crown=0.028, rows=7, columns=7
):
    """Create a closed, curved, tapered armour plate with UVs and one rig-bone weight."""
    if rows < 3 or columns < 3 or min(width, height, depth) <= 0:
        raise ValueError("Invalid sculpted armour panel dimensions: " + name)

    center = Vector(center)
    vertices = []
    point_count = rows * columns

    for side in (-1, 1):
        for row in range(rows):
            v = row / (rows - 1)
            vertical_profile = taper + (1.0 - taper) * (math.sin(math.pi * v) ** 0.72)
            z = center.z + (v - 0.5) * height
            for column in range(columns):
                u = (column / (columns - 1)) * 2.0 - 1.0
                width_profile = vertical_profile * (1.0 - 0.085 * (u * u))
                x = center.x + u * width * 0.5 * width_profile
                dome = crown * (max(0.0, 1.0 - u * u) ** 1.2) * (
                    max(0.0, math.sin(math.pi * v)) ** 0.72
                )
                y = center.y + side * depth * 0.5 - dome * (1.0 if side < 0 else 0.18)
                vertices.append((x, y, z))

    faces = []
    for row in range(rows - 1):
        for column in range(columns - 1):
            a = row * columns + column
            b = a + 1
            d = (row + 1) * columns + column
            c = d + 1
            faces.append((a, b, c, d))
            faces.append((
                point_count + a,
                point_count + d,
                point_count + c,
                point_count + b,
            ))

    boundary = list(range(columns))
    boundary.extend(row * columns + (columns - 1) for row in range(1, rows))
    boundary.extend((rows - 1) * columns + column
                    for column in range(columns - 2, -1, -1))
    boundary.extend(row * columns for row in range(rows - 2, 0, -1))
    for index, first in enumerate(boundary):
        second = boundary[(index + 1) % len(boundary)]
        faces.append((first, second, point_count + second, point_count + first))

    mesh_data = bpy.data.meshes.new(name + "_Mesh")
    mesh_data.from_pydata(vertices, [], faces)
    mesh_data.validate(verbose=False)

    bm = bmesh.new()
    bm.from_mesh(mesh_data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh_data)
    bm.free()
    mesh_data.update(calc_edges=True)

    if material:
        mesh_data.materials.append(material)

    uv_layer = mesh_data.uv_layers.new(name="ArmourDetailUV")
    for loop in mesh_data.loops:
        grid_index = loop.vertex_index % point_count
        row = grid_index // columns
        column = grid_index % columns
        uv_layer.data[loop.index].uv = (
            column / (columns - 1),
            row / (rows - 1),
        )

    for polygon in mesh_data.polygons:
        polygon.use_smooth = True

    obj = bpy.data.objects.new(name, mesh_data)
    bpy.context.collection.objects.link(obj)
    if bone:
        weight_to_bone(obj, bone)
    obj["eotr_hero_detail_role"] = "curved_tapered_sculpted_armour_panel"
    obj["eotr_detail_rows"] = rows
    obj["eotr_detail_columns"] = columns
    return obj


def create_armature(name):
    data = bpy.data.armatures.new(name + "_Skeleton")
    rig = bpy.data.objects.new(name + "_Rig", data)
    bpy.context.collection.objects.link(rig)
    rig.show_in_front = True
    activate(rig)
    bpy.ops.object.mode_set(mode="EDIT")

    bones = {
        "Root": ((0, 0, 0.0), (0, 0, 0.18), None),
        "Hips": ((0, 0, 0.88), (0, 0, 1.12), "Root"),
        "Spine": ((0, 0, 1.12), (0, 0, 1.53), "Hips"),
        "Chest": ((0, 0, 1.53), (0, 0, 1.83), "Spine"),
        "Neck": ((0, 0, 1.83), (0, 0, 2.03), "Chest"),
        "Head": ((0, 0, 2.03), (0, 0, 2.35), "Neck"),
        # Dedicated facial controls keep the eyes, jaw, brows and lids independently
        # addressable after FBX import; they remain children of the original head rig.
        "Jaw": ((0, -0.025, 2.115), (0, -0.055, 2.035), "Head"),
        "Eye_L": ((-0.078, -0.145, 2.18), (-0.078, -0.225, 2.18), "Head"),
        "Eye_R": ((0.078, -0.145, 2.18), (0.078, -0.225, 2.18), "Head"),
        "Brow_L": ((-0.078, -0.125, 2.235), (-0.078, -0.205, 2.235), "Head"),
        "Brow_R": ((0.078, -0.125, 2.235), (0.078, -0.205, 2.235), "Head"),
        "Eyelid_L": ((-0.078, -0.185, 2.205), (-0.078, -0.195, 2.165), "Head"),
        "Eyelid_R": ((0.078, -0.185, 2.205), (0.078, -0.195, 2.165), "Head"),
        # Two three-joint nape chains are driven by Godot 4.8 SpringBoneSimulator3D.
        # Their transforms are keyed by the normal clip exporter, then simulated after
        # the AnimationTree to provide inertial hair follow-through on the same rig.
        "Hair_Back_L_01": ((-0.078, 0.105, 2.17), (-0.090, 0.190, 2.04), "Head"),
        "Hair_Back_L_02": ((-0.090, 0.190, 2.04), (-0.125, 0.275, 1.90), "Hair_Back_L_01"),
        "Hair_Back_L_03": ((-0.125, 0.275, 1.90), (-0.150, 0.335, 1.77), "Hair_Back_L_02"),
        "Hair_Back_R_01": ((0.078, 0.105, 2.17), (0.090, 0.190, 2.04), "Head"),
        "Hair_Back_R_02": ((0.090, 0.190, 2.04), (0.125, 0.275, 1.90), "Hair_Back_R_01"),
        "Hair_Back_R_03": ((0.125, 0.275, 1.90), (0.150, 0.335, 1.77), "Hair_Back_R_02"),
        "LeftShoulder": ((0, 0, 1.78), (-0.34, 0, 1.76), "Chest"),
        "LeftUpperArm": ((-0.34, 0, 1.76), (-0.51, 0, 1.48), "LeftShoulder"),
        "LeftLowerArm": ((-0.51, 0, 1.48), (-0.63, 0, 1.20), "LeftUpperArm"),
        "LeftHand": ((-0.63, 0, 1.20), (-0.75, -0.02, 1.18), "LeftLowerArm"),
        "RightShoulder": ((0, 0, 1.78), (0.34, 0, 1.76), "Chest"),
        "RightUpperArm": ((0.34, 0, 1.76), (0.51, 0, 1.48), "RightShoulder"),
        "RightLowerArm": ((0.51, 0, 1.48), (0.63, 0, 1.20), "RightUpperArm"),
        "RightHand": ((0.63, 0, 1.20), (0.75, -0.02, 1.18), "RightLowerArm"),
        "LeftUpperLeg": ((-0.14, 0, 0.98), (-0.15, 0, 0.56), "Hips"),
        "LeftLowerLeg": ((-0.15, 0, 0.56), (-0.15, 0, 0.18), "LeftUpperLeg"),
        "LeftFoot": ((-0.15, 0, 0.18), (-0.15, -0.24, 0.08), "LeftLowerLeg"),
        "RightUpperLeg": ((0.14, 0, 0.98), (0.15, 0, 0.56), "Hips"),
        "RightLowerLeg": ((0.15, 0, 0.56), (0.15, 0, 0.18), "RightUpperLeg"),
        "RightFoot": ((0.15, 0, 0.18), (0.15, -0.24, 0.08), "RightLowerLeg"),
    }
    edit_bones = {}
    for bone_name, (head, tail, parent_name) in bones.items():
        bone = data.edit_bones.new(bone_name)
        bone.head = head
        bone.tail = tail
        edit_bones[bone_name] = bone
        if parent_name:
            bone.parent = edit_bones[parent_name]
    edit_bones["Root"].use_deform = False
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def join_skinned_parts(parts, rig, mesh_name):
    if not parts:
        raise RuntimeError("No hero mesh parts were generated.")
    activate(parts[0])
    for obj in parts:
        obj.select_set(True)
    bpy.ops.object.join()
    mesh = bpy.context.object
    mesh.name = mesh_name
    mesh.parent = rig
    mesh.matrix_parent_inverse = rig.matrix_world.inverted()
    modifier = mesh.modifiers.new("Production skin", "ARMATURE")
    modifier.object = rig
    modifier.use_deform_preserve_volume = True
    mesh.data.name = mesh_name + "_Mesh"
    return mesh


def add_socket(rig, name, bone_name):
    socket = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(socket)
    socket.empty_display_type = "ARROWS"
    socket.empty_display_size = 0.12
    socket.parent = rig
    socket.parent_type = "BONE"
    socket.parent_bone = bone_name
    socket.location = (0.0, 0.0, 0.0)
    return socket


def set_pose(rig, pose):
    for bone in rig.pose.bones:
        bone.rotation_mode = "XYZ"
        bone.rotation_euler = (0.0, 0.0, 0.0)
    for bone_name, angles in pose.items():
        target = rig.pose.bones.get(bone_name)
        if target:
            target.rotation_euler = tuple(math.radians(value) for value in angles)


def apply_secondary_upper_body_motion(pose, action_name, frame):
    """Add subtle authored head/neck and wrist follow-through to each clip."""
    normalized = action_name.lower()
    if normalized == "idle":
        intensity = 0.42
    elif normalized in {"walk", "run"}:
        intensity = 0.68
    elif normalized in {"block", "parry", "hitreact"}:
        intensity = 0.82
    elif normalized in {"attack_light", "attack_heavy", "cast", "interact"} or \
            normalized.startswith(("technique_", "ultimate_", "finisher_")):
        intensity = 1.0
    elif normalized.startswith("transform"):
        intensity = 1.08
    else:
        intensity = 0.74

    # Stable clip-specific phase. FBX removes a channel only if its values never
    # change; these offsets author subtle living motion in the neck, head and wrists.
    phase_seed = sum((index + 1) * ord(character)
                     for index, character in enumerate(action_name)) % 360
    phase = math.radians(phase_seed) + float(frame) * 0.31
    breath = math.sin(phase)
    counter = math.cos(phase)
    result = dict(pose)

    def add_rotation(bone_name, offset):
        base = result.get(bone_name, (0.0, 0.0, 0.0))
        result[bone_name] = tuple(
            float(base[axis]) + float(offset[axis]) for axis in range(3)
        )

    add_rotation("Neck", (
        breath * 1.15 * intensity,
        counter * .62 * intensity,
        math.sin(phase * .5) * .48 * intensity,
    ))
    add_rotation("Head", (
        -breath * 1.75 * intensity,
        -counter * .95 * intensity,
        -math.sin(phase * .5) * .72 * intensity,
    ))
    add_rotation("LeftHand", (
        math.sin(phase + .7) * 1.55 * intensity,
        math.cos(phase + .4) * 2.3 * intensity,
        math.sin(phase + 1.1) * 3.0 * intensity,
    ))
    add_rotation("RightHand", (
        math.sin(phase + 1.4) * 1.55 * intensity,
        math.cos(phase + 1.0) * 2.3 * intensity,
        math.sin(phase + .3) * 3.0 * intensity,
    ))
    return result


def action_curves_for_slot(action, action_slot):
    """Return the actual F-Curves stored in a Blender 5.x Action slot."""
    curves = []
    for layer in getattr(action, "layers", []):
        for action_strip in getattr(layer, "strips", []):
            if not callable(getattr(action_strip, "channelbag", None)):
                continue
            channelbag = action_strip.channelbag(action_slot)
            if channelbag is not None:
                curves.extend(list(channelbag.fcurves))
    return curves


def add_action(rig, name, keyframes, cyclic=False):
    animation_data = rig.animation_data_create()
    action = bpy.data.actions.new(name)
    animation_data.action = action

    # Blender 4.4+ layered Actions require a concrete slot both on AnimData and
    # on each NLA strip. Without the strip slot, the FBX exporter can see the
    # named NLA stacks but evaluate only a tiny subset of the pose channels.
    if not hasattr(action, "slots") or not hasattr(animation_data, "action_slot"):
        raise RuntimeError(
            "The pinned Blender 5.2.5 Action-slot API is unavailable; refusing "
            "to export a character with ambiguous animation ownership."
        )
    action_slot = action.slots.new(id_type="OBJECT", name=rig.name)
    animation_data.action_slot = action_slot
    if animation_data.action_slot != action_slot:
        raise RuntimeError(f"{name}: Action slot was not bound to the hero armature.")

    expected_bone_paths = {
        pose_bone.path_from_id("rotation_euler"): pose_bone.name
        for pose_bone in rig.pose.bones
    }
    inserted_bone_keyframes = 0

    for frame, pose in keyframes:
        # Evaluate the destination frame first. frame_set() evaluates the active
        # scene/NLA stack and can overwrite pose-bone transforms. Applying the
        # authored pose afterwards ensures the values inserted below are the
        # authored values for this keyframe, not a previously evaluated NLA pose.
        bpy.context.scene.frame_set(frame)
        animated_pose = apply_secondary_upper_body_motion(pose, name, frame)
        set_pose(rig, animated_pose)
        for pose_bone in rig.pose.bones:
            inserted = pose_bone.keyframe_insert(
                data_path="rotation_euler", frame=frame, group=pose_bone.name)
            if not inserted:
                raise RuntimeError(
                    f"{name}: failed to key {pose_bone.name}.rotation_euler at frame {frame}."
                )
            inserted_bone_keyframes += 1

    expected_insertions = len(keyframes) * len(rig.pose.bones)
    if inserted_bone_keyframes != expected_insertions:
        raise RuntimeError(
            f"{name}: keyed {inserted_bone_keyframes} bone poses; expected {expected_insertions}."
        )

    curves = action_curves_for_slot(action, action_slot)
    if not curves:
        raise RuntimeError(f"{name}: Blender created no F-Curves for slot {action_slot.identifier!r}.")

    curves_by_path = {}
    for curve in curves:
        curves_by_path.setdefault(curve.data_path, []).append(curve)

    missing_bones = sorted(
        bone_name for path, bone_name in expected_bone_paths.items()
        if path not in curves_by_path
    )
    incomplete_channels = sorted(
        bone_name for path, bone_name in expected_bone_paths.items()
        if len(curves_by_path.get(path, [])) != 3
    )
    if missing_bones or incomplete_channels:
        raise RuntimeError(
            f"{name}: incomplete humanoid rotation channels; "
            f"missing bones={missing_bones}; incomplete XYZ channels={incomplete_channels}; "
            f"curves={len(curves)}."
        )

    minimum_keys = len(keyframes)
    short_curves = [
        curve.data_path + "[" + str(curve.array_index) + "]"
        for curve in curves
        if len(curve.keyframe_points) < minimum_keys
    ]
    if short_curves:
        raise RuntimeError(
            f"{name}: one or more bone channels have fewer than {minimum_keys} authored keys: "
            + ", ".join(short_curves)
        )

    for curve in curves:
        if cyclic:
            curve.modifiers.new("CYCLES")
        for point in curve.keyframe_points:
            point.interpolation = "BEZIER"

    bone_tracks = sorted(expected_bone_paths.values())
    action["eotr_curve_count"] = len(curves)
    action["eotr_bone_track_count"] = len(bone_tracks)
    action["eotr_bone_tracks_json"] = json.dumps(bone_tracks, separators=(",", ":"))
    action["eotr_keyframe_count_per_bone"] = minimum_keys

    # Retain each clip as a named NLA strip and bind the same Action Slot to it.
    track = animation_data.nla_tracks.new()
    track.name = name
    strip = track.strips.new(name, 1, action)
    strip.action_slot = action_slot
    if strip.action_slot != action_slot:
        raise RuntimeError(f"{name}: NLA strip did not retain its Action Slot.")
    strip.blend_type = "REPLACE"
    strip.extrapolation = "NOTHING"

    # Removing the active Action also clears AnimData.action_slot. Do not set
    # action_slot=None explicitly: Blender 5.2 rejects setting a slot without
    # an assigned Action. The NLA strip owns and retains its own slot reference.
    animation_data.action = None
    if strip.action_slot != action_slot:
        raise RuntimeError(f"{name}: clearing the active Action changed the NLA strip slot.")

    return action


def create_hero_actions(rig, form_name):
    neutral = {}
    add_action(rig, "Idle", [
        (1, neutral),
        (13, {"Spine": (1.5, 0, 0), "Chest": (-1.5, 0, 0),
              "LeftUpperArm": (0, 0, -2), "RightUpperArm": (0, 0, 2)}),
        (25, neutral)], cyclic=True)
    add_action(rig, "Walk", [
        (1, {"LeftUpperArm": (0, 0, -22), "RightUpperArm": (0, 0, 22),
             "LeftUpperLeg": (0, 0, 24), "RightUpperLeg": (0, 0, -24)}),
        (7, {"LeftUpperArm": (0, 0, 0), "RightUpperArm": (0, 0, 0),
             "LeftUpperLeg": (0, 0, 0), "RightUpperLeg": (0, 0, 0)}),
        (13, {"LeftUpperArm": (0, 0, 22), "RightUpperArm": (0, 0, -22),
              "LeftUpperLeg": (0, 0, -24), "RightUpperLeg": (0, 0, 24)}),
        (19, {"LeftUpperArm": (0, 0, 0), "RightUpperArm": (0, 0, 0),
              "LeftUpperLeg": (0, 0, 0), "RightUpperLeg": (0, 0, 0)}),
        (25, {"LeftUpperArm": (0, 0, -22), "RightUpperArm": (0, 0, 22),
              "LeftUpperLeg": (0, 0, 24), "RightUpperLeg": (0, 0, -24)})], cyclic=True)
    add_action(rig, "Run", [
        (1, {"LeftUpperArm": (0, 0, -38), "RightUpperArm": (0, 0, 38),
             "LeftUpperLeg": (0, 0, 42), "RightUpperLeg": (0, 0, -42),
             "Spine": (7, 0, 0)}),
        (7, {"LeftUpperArm": (0, 0, 28), "RightUpperArm": (0, 0, -28),
             "LeftUpperLeg": (0, 0, -34), "RightUpperLeg": (0, 0, 34),
             "Spine": (7, 0, 0)}),
        (13, {"LeftUpperArm": (0, 0, 38), "RightUpperArm": (0, 0, -38),
              "LeftUpperLeg": (0, 0, -42), "RightUpperLeg": (0, 0, 42),
              "Spine": (7, 0, 0)}),
        (19, {"LeftUpperArm": (0, 0, -28), "RightUpperArm": (0, 0, 28),
              "LeftUpperLeg": (0, 0, 34), "RightUpperLeg": (0, 0, -34),
              "Spine": (7, 0, 0)}),
        (25, {"LeftUpperArm": (0, 0, -38), "RightUpperArm": (0, 0, 38),
              "LeftUpperLeg": (0, 0, 42), "RightUpperLeg": (0, 0, -42),
              "Spine": (7, 0, 0)})], cyclic=True)
    add_action(rig, "Attack_Light", [
        (1, {"Chest": (0, -10, 0), "RightUpperArm": (8, -15, 18),
             "RightLowerArm": (-6, 0, 12)}),
        (6, {"Chest": (0, 16, 0), "RightUpperArm": (-18, 10, -62),
             "RightLowerArm": (-20, 0, -24)}),
        (12, {"Chest": (0, -6, 0), "RightUpperArm": (0, 0, 0),
              "RightLowerArm": (0, 0, 0)})])
    add_action(rig, "Attack_Heavy", [
        (1, {"Chest": (-8, -14, 0), "RightUpperArm": (25, -12, 48),
             "RightLowerArm": (-20, 0, 20), "LeftUpperArm": (12, 0, -18)}),
        (8, {"Chest": (15, 20, 0), "RightUpperArm": (-32, 15, -78),
             "RightLowerArm": (-12, 0, -16), "LeftUpperArm": (-12, 0, 18)}),
        (16, {"Chest": (0, 0, 0), "RightUpperArm": (0, 0, 0),
              "RightLowerArm": (0, 0, 0), "LeftUpperArm": (0, 0, 0)})])

    # Weapon-category performances are separate authored clips. Combat still owns
    # its original wind-up/active/recovery timing; these clips provide the matching
    # anticipation, contact silhouette and follow-through on the same production rig.
    add_action(rig, "Attack_Sword_Light_1", [
        (1, {"Chest": (0, -12, 0), "RightUpperArm": (8, -12, 30),
             "RightLowerArm": (-8, 0, 20), "LeftUpperArm": (5, 0, -18)}),
        (5, {"Chest": (0, 10, 0), "RightUpperArm": (-18, 8, -62),
             "RightLowerArm": (-22, 0, -26), "LeftUpperArm": (-8, 0, -12)}),
        (10, {"Chest": (0, -5, 0), "RightUpperArm": (4, 0, 12),
              "RightLowerArm": (-6, 0, 6), "LeftUpperArm": (0, 0, 0)}),
        (15, neutral)])
    add_action(rig, "Attack_Sword_Light_2", [
        (1, {"Chest": (0, 14, 0), "RightUpperArm": (6, 0, -42),
             "RightLowerArm": (-18, 0, -14), "LeftUpperArm": (7, 0, -22)}),
        (5, {"Chest": (0, -18, 0), "RightUpperArm": (-22, 0, 56),
             "RightLowerArm": (-14, 0, 20), "LeftUpperArm": (-7, 0, -8)}),
        (10, {"Chest": (0, 5, 0), "RightUpperArm": (-4, 0, -8),
              "RightLowerArm": (-4, 0, 0)}),
        (15, neutral)])
    add_action(rig, "Attack_Sword_Light_3", [
        (1, {"Chest": (-12, -8, 0), "RightUpperArm": (36, -12, 64),
             "RightLowerArm": (-38, 0, 10), "LeftUpperArm": (18, 0, -32)}),
        (6, {"Chest": (18, 14, 0), "RightUpperArm": (-48, 12, -70),
             "RightLowerArm": (-8, 0, -32), "LeftUpperArm": (-12, 0, 16)}),
        (11, {"Chest": (4, 0, 0), "RightUpperArm": (-4, 0, -12),
              "RightLowerArm": (-5, 0, 0), "LeftUpperArm": (0, 0, 0)}),
        (17, neutral)])
    add_action(rig, "Attack_Sword_Heavy", [
        (1, {"Hips": (-4, 0, 0), "Chest": (-18, -8, 0),
             "RightUpperArm": (56, -10, 56), "RightLowerArm": (-64, 0, 12),
             "LeftUpperArm": (18, 0, -34)}),
        (8, {"Hips": (7, 0, 0), "Chest": (24, 8, 0),
             "RightUpperArm": (-64, 8, -74), "RightLowerArm": (-16, 0, -24),
             "LeftUpperArm": (-20, 0, 24)}),
        (15, {"Hips": (2, 0, 0), "Chest": (7, 0, 0),
              "RightUpperArm": (-18, 0, -14), "RightLowerArm": (-8, 0, 0)}),
        (22, neutral)])

    add_action(rig, "Attack_Dual_Light_1", [
        (1, {"Chest": (-5, -12, 0), "RightUpperArm": (8, 0, 48),
             "RightLowerArm": (-10, 0, -22), "LeftUpperArm": (12, 0, -46),
             "LeftLowerArm": (-16, 0, 18)}),
        (5, {"Chest": (6, 14, 0), "RightUpperArm": (-24, 0, -66),
             "RightLowerArm": (-14, 0, 24), "LeftUpperArm": (-18, 0, 62),
             "LeftLowerArm": (-12, 0, -28)}),
        (9, {"Chest": (-3, -12, 0), "RightUpperArm": (16, 0, 56),
             "RightLowerArm": (-18, 0, -20), "LeftUpperArm": (-14, 0, -54),
             "LeftLowerArm": (-18, 0, 20)}),
        (14, neutral)])
    add_action(rig, "Attack_Dual_Light_2", [
        (1, {"Chest": (0, 16, 0), "RightUpperArm": (18, 0, -42),
             "RightLowerArm": (-24, 0, 12), "LeftUpperArm": (18, 0, 42),
             "LeftLowerArm": (-24, 0, -12)}),
        (6, {"Chest": (0, -18, 0), "RightUpperArm": (-26, 0, 62),
             "RightLowerArm": (-10, 0, -24), "LeftUpperArm": (-26, 0, -62),
             "LeftLowerArm": (-10, 0, 24)}),
        (11, {"Chest": (0, 5, 0), "RightUpperArm": (-4, 0, -10),
              "LeftUpperArm": (-4, 0, 10)}),
        (16, neutral)])
    add_action(rig, "Attack_Dual_Light_3", [
        (1, {"Chest": (-12, -8, 0), "RightUpperArm": (26, 0, 54),
             "RightLowerArm": (-34, 0, -14), "LeftUpperArm": (20, 0, -54),
             "LeftLowerArm": (-30, 0, 14)}),
        (6, {"Chest": (18, 8, 0), "RightUpperArm": (-50, 0, -76),
             "RightLowerArm": (-12, 0, 26), "LeftUpperArm": (-44, 0, 70),
             "LeftLowerArm": (-10, 0, -24)}),
        (12, {"Chest": (5, 0, 0), "RightUpperArm": (-12, 0, -16),
              "LeftUpperArm": (-10, 0, 14)}),
        (18, neutral)])
    add_action(rig, "Attack_Dual_Heavy", [
        (1, {"Hips": (-6, 0, 0), "Chest": (-18, 0, 0),
             "RightUpperArm": (42, 0, 58), "RightLowerArm": (-48, 0, 12),
             "LeftUpperArm": (42, 0, -58), "LeftLowerArm": (-48, 0, -12)}),
        (8, {"Hips": (8, 0, 0), "Chest": (22, 0, 0),
             "RightUpperArm": (-54, 0, -78), "RightLowerArm": (-12, 0, -28),
             "LeftUpperArm": (-54, 0, 78), "LeftLowerArm": (-12, 0, 28)}),
        (16, {"Chest": (8, 0, 0), "RightUpperArm": (-12, 0, -18),
              "LeftUpperArm": (-12, 0, 18)}),
        (23, neutral)])

    add_action(rig, "Attack_Greatsword_Light", [
        (1, {"Hips": (-6, -10, 0), "Chest": (-14, -12, 0),
             "RightUpperArm": (22, -8, 46), "RightLowerArm": (-28, 0, 20),
             "LeftUpperArm": (26, 0, -44), "LeftLowerArm": (-24, 0, -16)}),
        (7, {"Hips": (5, 8, 0), "Chest": (14, 15, 0),
             "RightUpperArm": (-34, 8, -66), "RightLowerArm": (-14, 0, -18),
             "LeftUpperArm": (-36, 0, 62), "LeftLowerArm": (-12, 0, 14)}),
        (13, {"Chest": (5, 0, 0), "RightUpperArm": (-12, 0, -10),
              "LeftUpperArm": (-12, 0, 10)}),
        (19, neutral)])
    add_action(rig, "Attack_Greatsword_Heavy", [
        (1, {"Hips": (-12, 0, 0), "Spine": (-16, 0, 0), "Chest": (-18, 0, 0),
             "RightUpperArm": (64, 0, 52), "RightLowerArm": (-68, 0, 16),
             "LeftUpperArm": (64, 0, -52), "LeftLowerArm": (-68, 0, -16)}),
        (9, {"Hips": (12, 0, 0), "Spine": (20, 0, 0), "Chest": (24, 0, 0),
             "RightUpperArm": (-68, 0, -64), "RightLowerArm": (-20, 0, -20),
             "LeftUpperArm": (-68, 0, 64), "LeftLowerArm": (-20, 0, 20)}),
        (17, {"Hips": (4, 0, 0), "Chest": (9, 0, 0),
              "RightUpperArm": (-22, 0, -16), "LeftUpperArm": (-22, 0, 16)}),
        (25, neutral)])

    add_action(rig, "Attack_Spear_Light", [
        (1, {"Chest": (-9, 0, 0), "RightUpperArm": (14, 0, 50),
             "RightLowerArm": (-32, 0, -12), "LeftUpperArm": (-24, 0, -30),
             "LeftLowerArm": (-40, 0, 10)}),
        (6, {"Chest": (8, 0, 0), "RightUpperArm": (-22, 0, -34),
             "RightLowerArm": (-12, 0, -8), "LeftUpperArm": (-44, 0, 16),
             "LeftLowerArm": (-18, 0, -8)}),
        (12, {"Chest": (3, 0, 0), "RightUpperArm": (-8, 0, -12),
              "LeftUpperArm": (-18, 0, 6)}),
        (18, neutral)])
    add_action(rig, "Attack_Spear_Heavy", [
        (1, {"Hips": (-10, 0, 0), "Chest": (-18, 0, 0),
             "RightUpperArm": (34, 0, 64), "RightLowerArm": (-48, 0, -18),
             "LeftUpperArm": (-38, 0, -38), "LeftLowerArm": (-50, 0, 10)}),
        (8, {"Hips": (8, 0, 0), "Chest": (18, 0, 0),
             "RightUpperArm": (-42, 0, -50), "RightLowerArm": (-12, 0, -10),
             "LeftUpperArm": (-56, 0, 18), "LeftLowerArm": (-18, 0, -8)}),
        (16, {"Chest": (7, 0, 0), "RightUpperArm": (-12, 0, -16),
              "LeftUpperArm": (-18, 0, 6)}),
        (24, neutral)])

    add_action(rig, "Attack_Bow_Light", [
        (1, {"Chest": (-4, 0, 0), "LeftUpperArm": (-34, 0, -18),
             "LeftLowerArm": (-22, 0, -8), "RightUpperArm": (12, 0, 42),
             "RightLowerArm": (-34, 0, 14)}),
        (7, {"Chest": (2, 0, 0), "LeftUpperArm": (-58, 0, -8),
             "LeftLowerArm": (-8, 0, -4), "RightUpperArm": (8, 0, 62),
             "RightLowerArm": (-58, 0, 10)}),
        (12, {"Chest": (5, 0, 0), "LeftUpperArm": (-54, 0, -8),
              "RightUpperArm": (-18, 0, 54), "RightLowerArm": (-20, 0, 8)}),
        (18, neutral)])
    add_action(rig, "Attack_Bow_Heavy", [
        (1, {"Hips": (-5, 0, 0), "Chest": (-12, 0, 0),
             "LeftUpperArm": (-30, 0, -18), "LeftLowerArm": (-24, 0, -10),
             "RightUpperArm": (24, 0, 54), "RightLowerArm": (-54, 0, 18)}),
        (9, {"Hips": (3, 0, 0), "Chest": (7, 0, 0),
             "LeftUpperArm": (-68, 0, -8), "LeftLowerArm": (-10, 0, -6),
             "RightUpperArm": (18, 0, 70), "RightLowerArm": (-68, 0, 12)}),
        (16, {"Chest": (4, 0, 0), "LeftUpperArm": (-58, 0, -6),
              "RightUpperArm": (-12, 0, 62), "RightLowerArm": (-28, 0, 8)}),
        (24, neutral)])

    add_action(rig, "Attack_Energy_Light", [
        (1, {"Chest": (-8, 0, 0), "RightUpperArm": (16, 0, 44),
             "RightLowerArm": (-30, 0, 16), "LeftUpperArm": (-18, 0, -34)}),
        (6, {"Chest": (9, 0, 0), "RightUpperArm": (-34, 0, -36),
             "RightLowerArm": (-12, 0, -6), "LeftUpperArm": (-34, 0, -10)}),
        (12, {"Chest": (3, 0, 0), "RightUpperArm": (-12, 0, -10),
              "LeftUpperArm": (-12, 0, -8)}),
        (18, neutral)])
    add_action(rig, "Attack_Energy_Heavy", [
        (1, {"Hips": (-6, 0, 0), "Chest": (-18, 0, 0),
             "RightUpperArm": (42, 0, 48), "RightLowerArm": (-46, 0, 20),
             "LeftUpperArm": (42, 0, -48), "LeftLowerArm": (-46, 0, -20)}),
        (9, {"Hips": (5, 0, 0), "Chest": (10, 0, 0),
             "RightUpperArm": (-54, 0, -42), "RightLowerArm": (-14, 0, -12),
             "LeftUpperArm": (-54, 0, 42), "LeftLowerArm": (-14, 0, 12)}),
        (17, {"Chest": (4, 0, 0), "RightUpperArm": (-14, 0, -8),
              "LeftUpperArm": (-14, 0, 8)}),
        (24, neutral)])

    add_action(rig, "Dodge", [
        (1, {"Spine": (18, 0, 0), "Hips": (-12, 0, 0),
             "LeftUpperArm": (22, 0, -24), "RightUpperArm": (22, 0, 24)}),
        (6, {"Spine": (28, 0, 0), "Hips": (-18, 0, 0),
             "LeftUpperLeg": (35, 0, 12), "RightUpperLeg": (35, 0, -12)}),
        (13, neutral)])
    transform_keys = [
        (1, {"Hips": (0, 0, 0), "Spine": (-8, 0, 0),
             "LeftUpperArm": (0, 0, -20), "RightUpperArm": (0, 0, 20)}),
        (8, {"Hips": (-8, 0, 0), "Spine": (20, 0, 0),
             "LeftUpperArm": (-30, 0, -76), "RightUpperArm": (-30, 0, 76),
             "LeftLowerArm": (-22, 0, -10), "RightLowerArm": (-22, 0, 10)}),
        (16, {"Hips": (0, 0, 0), "Spine": (-12, 0, 0),
              "LeftUpperArm": (-4, 0, -40), "RightUpperArm": (-4, 0, 40)}),
        (24, neutral)]
    add_action(rig, "Transform", transform_keys)
    add_action(rig, "Transform_End", [
        (1, {"Hips": (-3, 0, 0), "Spine": (14, 0, 0),
             "LeftUpperArm": (-18, 0, -36), "RightUpperArm": (-18, 0, 36)}),
        (7, {"Hips": (2, 0, 0), "Spine": (-5, 0, 0),
             "LeftUpperArm": (8, 0, -15), "RightUpperArm": (8, 0, 15)}),
        (14, neutral)])

    # A bespoke full-body opening performance: the hero gathers himself,
    # rises into the Rift light, then turns his attention toward the disturbance.
    # It is exported in every form so the shared presentation driver can rely on
    # a stable clip contract instead of playing raw AnimationPlayer clips.
    add_action(rig, "Cinematic_RiftAwakening", [
        (1, {"Hips": (16, 0, 0), "Spine": (18, 0, 0),
             "Chest": (11, 0, 0), "Head": (-16, 0, 0),
             "LeftUpperArm": (-20, 0, -34), "RightUpperArm": (-20, 0, 34),
             "LeftLowerArm": (-34, 0, -12), "RightLowerArm": (-34, 0, 12)}),
        (12, {"Hips": (5, 0, 0), "Spine": (-8, 0, 0),
              "Chest": (-3, 0, 0), "Head": (8, -4, 0),
              "LeftUpperArm": (-38, 0, -58), "RightUpperArm": (-38, 0, 58),
              "LeftLowerArm": (-18, 0, -8), "RightLowerArm": (-18, 0, 8)}),
        (26, {"Hips": (0, 0, 0), "Spine": (3, -5, 0),
              "Chest": (6, 8, 0), "Head": (-3, -16, 0),
              "LeftUpperArm": (-12, 0, -26), "RightUpperArm": (-12, 0, 26),
              "LeftLowerArm": (-8, 0, -5), "RightLowerArm": (-8, 0, 5)}),
        (40, neutral)])

    # Four form-specific transformation performances are real full-body actions.
    # They are all exported on every form rig, so the current hero can stage the
    # destination form's unique reveal before its visual mesh is swapped.
    transformation_cinematics = {
        "Cinematic_Transform_RiftAwakening": [
            (1, {"Hips": (-12, 0, 0), "Spine": (-14, 0, 0), "Chest": (-9, 0, 0),
                 "Head": (12, 0, 0), "LeftUpperArm": (34, 0, -38),
                 "RightUpperArm": (34, 0, 38), "LeftLowerArm": (-42, 0, -8),
                 "RightLowerArm": (-42, 0, 8)}),
            (9, {"Hips": (-5, 0, 0), "Spine": (2, 0, 0), "Chest": (8, 0, 0),
                 "Head": (-4, -5, 0), "LeftUpperArm": (-28, 0, -64),
                 "RightUpperArm": (-28, 0, 64), "LeftLowerArm": (-20, 0, -10),
                 "RightLowerArm": (-20, 0, 10)}),
            (20, {"Hips": (0, 0, 0), "Spine": (12, 0, 0), "Chest": (16, 0, 0),
                  "Head": (-10, -14, 0), "LeftUpperArm": (-88, 0, -34),
                  "RightUpperArm": (-88, 0, 34), "LeftLowerArm": (-28, 0, -16),
                  "RightLowerArm": (-28, 0, 16)}),
            (32, {"Hips": (0, 0, 0), "Spine": (7, 0, 0), "Chest": (11, 0, 0),
                  "Head": (-4, 12, 0), "LeftUpperArm": (-72, 0, -84),
                  "RightUpperArm": (-72, 0, 84), "LeftLowerArm": (-12, 0, -12),
                  "RightLowerArm": (-12, 0, 12)}),
            (44, neutral)],
        "Cinematic_Transform_WildheartAscension": [
            (1, {"Hips": (-10, 0, 0), "Spine": (-12, 0, 0), "Chest": (-12, 0, 0),
                 "Head": (8, 0, 0), "LeftUpperLeg": (12, 0, -5),
                 "RightUpperLeg": (12, 0, 5), "LeftUpperArm": (-24, 0, -32),
                 "RightUpperArm": (-24, 0, 32)}),
            (10, {"Hips": (9, 0, 0), "Spine": (13, 0, 0), "Chest": (8, 0, 0),
                  "Head": (-6, -8, 0), "LeftUpperLeg": (-11, 0, -8),
                  "RightUpperLeg": (-11, 0, 8), "LeftUpperArm": (-48, 0, -58),
                  "RightUpperArm": (-48, 0, 58), "LeftLowerArm": (-22, 0, -12),
                  "RightLowerArm": (-22, 0, 12)}),
            (21, {"Hips": (2, 0, 0), "Spine": (-5, 0, 0), "Chest": (18, 0, 0),
                  "Head": (-12, 12, 0), "LeftUpperLeg": (5, 0, -3),
                  "RightUpperLeg": (5, 0, 3), "LeftUpperArm": (-92, 0, -76),
                  "RightUpperArm": (-92, 0, 76), "LeftLowerArm": (-14, 0, -8),
                  "RightLowerArm": (-14, 0, 8)}),
            (34, {"Hips": (0, 0, 0), "Spine": (8, 0, 0), "Chest": (12, 0, 0),
                  "Head": (0, -10, 0), "LeftUpperArm": (-70, 0, -104),
                  "RightUpperArm": (-70, 0, 104), "LeftLowerArm": (-9, 0, -8),
                  "RightLowerArm": (-9, 0, 8)}),
            (46, neutral)],
        "Cinematic_Transform_AstralAscendant": [
            (1, {"Hips": (-14, 0, 0), "Spine": (-16, 0, 0), "Chest": (-8, 0, 0),
                 "Head": (18, 0, 0), "LeftUpperLeg": (20, 0, -6),
                 "RightUpperLeg": (20, 0, 6), "LeftLowerLeg": (-28, 0, 0),
                 "RightLowerLeg": (-28, 0, 0), "LeftUpperArm": (-38, 0, -28),
                 "RightUpperArm": (-38, 0, 28)}),
            (10, {"Hips": (-6, 0, 0), "Spine": (7, 0, 0), "Chest": (6, 0, 0),
                  "Head": (-5, -12, 0), "LeftUpperLeg": (12, 0, -3),
                  "RightUpperLeg": (12, 0, 3), "LeftUpperArm": (-92, 0, -32),
                  "RightUpperArm": (-92, 0, 32), "LeftLowerArm": (-24, 0, -8),
                  "RightLowerArm": (-24, 0, 8)}),
            (22, {"Hips": (0, 0, 0), "Spine": (6, 0, 0), "Chest": (16, 0, 0),
                  "Head": (-18, -18, 0), "LeftUpperLeg": (-12, 0, -4),
                  "RightUpperLeg": (-12, 0, 4), "LeftLowerLeg": (18, 0, 0),
                  "RightLowerLeg": (18, 0, 0), "LeftUpperArm": (-116, 0, -22),
                  "RightUpperArm": (-116, 0, 22)}),
            (35, {"Hips": (0, 0, 0), "Spine": (8, 0, 0), "Chest": (10, 0, 0),
                  "Head": (-6, 14, 0), "LeftUpperLeg": (5, 0, -4),
                  "RightUpperLeg": (5, 0, 4), "LeftUpperArm": (-82, 0, -92),
                  "RightUpperArm": (-82, 0, 92), "LeftLowerArm": (-8, 0, -6),
                  "RightLowerArm": (-8, 0, 6)}),
            (48, neutral)],
        "Cinematic_Transform_RiftSovereign": [
            (1, {"Hips": (-18, 0, 0), "Spine": (-20, 0, 0), "Chest": (-16, 0, 0),
                 "Head": (18, 0, 0), "LeftUpperLeg": (18, 0, -8),
                 "RightUpperLeg": (18, 0, 8), "LeftUpperArm": (38, 0, -54),
                 "RightUpperArm": (38, 0, 54), "LeftLowerArm": (-44, 0, -18),
                 "RightLowerArm": (-44, 0, 18)}),
            (9, {"Hips": (12, 0, 0), "Spine": (18, 0, 0), "Chest": (12, 0, 0),
                 "Head": (-8, -20, 0), "LeftUpperArm": (-16, 0, -92),
                 "RightUpperArm": (-16, 0, 92), "LeftLowerArm": (-28, 0, -22),
                 "RightLowerArm": (-28, 0, 22)}),
            (20, {"Hips": (2, 0, 0), "Spine": (18, 0, 0), "Chest": (22, 0, 0),
                  "Head": (-16, 18, 0), "LeftUpperArm": (-108, 0, -82),
                  "RightUpperArm": (-108, 0, 82), "LeftLowerArm": (-12, 0, -16),
                  "RightLowerArm": (-12, 0, 16)}),
            (34, {"Hips": (0, 0, 0), "Spine": (4, 0, 0), "Chest": (14, 0, 0),
                  "Head": (-4, -10, 0), "LeftUpperArm": (-84, 0, -112),
                  "RightUpperArm": (-84, 0, 112), "LeftLowerArm": (-6, 0, -12),
                  "RightLowerArm": (-6, 0, 12)}),
            (48, neutral)],
    }
    for cinematic_name, cinematic_keys in transformation_cinematics.items():
        add_action(rig, cinematic_name, cinematic_keys)

    block_pose = {
        "Hips": (-7, 0, 0), "Spine": (-8, 0, 0),
        "LeftUpperArm": (-42, 0, -38), "LeftLowerArm": (-58, 0, -15),
        "RightUpperArm": (-42, 0, 38), "RightLowerArm": (-58, 0, 15),
    }
    add_action(rig, "Block", [(1, block_pose), (16, block_pose)], cyclic=True)
    add_action(rig, "Parry", [
        (1, {"Spine": (-7, -8, 0), "RightUpperArm": (-42, -18, -30),
             "RightLowerArm": (-48, 0, -10), "LeftUpperArm": (-20, 0, -24)}),
        (5, {"Spine": (5, 20, 0), "RightUpperArm": (-10, 18, -76),
             "RightLowerArm": (-25, 0, -32), "LeftUpperArm": (-28, 0, -12)}),
        (11, neutral)])
    add_action(rig, "HitReact", [
        (1, {"Hips": (4, 0, 0), "Spine": (-20, 0, 0),
             "Chest": (-12, 0, 0), "LeftUpperArm": (12, 0, -55),
             "RightUpperArm": (12, 0, 55)}),
        (6, {"Hips": (0, 0, 0), "Spine": (-10, 0, 0),
             "Chest": (-6, 0, 0), "LeftUpperArm": (5, 0, -28),
             "RightUpperArm": (5, 0, 28)}),
        (12, neutral)])
    add_action(rig, "Jump", [
        (1, {"Spine": (-4, 0, 0), "LeftUpperArm": (-18, 0, -24),
             "RightUpperArm": (-18, 0, 24)}),
        (5, {"Hips": (-14, 0, 0), "Spine": (8, 0, 0),
             "LeftUpperArm": (-55, 0, -40), "RightUpperArm": (-55, 0, 40),
             "LeftUpperLeg": (28, 0, -6), "RightUpperLeg": (28, 0, 6),
             "LeftLowerLeg": (-38, 0, 0), "RightLowerLeg": (-38, 0, 0)}),
        (12, {"Hips": (-8, 0, 0), "Spine": (4, 0, 0),
              "LeftUpperArm": (-32, 0, -32), "RightUpperArm": (-32, 0, 32),
              "LeftUpperLeg": (16, 0, -4), "RightUpperLeg": (16, 0, 4)})])
    add_action(rig, "Fall", [
        (1, {"Spine": (18, 0, 0), "LeftUpperArm": (-22, 0, -48),
             "RightUpperArm": (-22, 0, 48), "LeftUpperLeg": (10, 0, -10),
             "RightUpperLeg": (10, 0, 10)}),
        (8, {"Spine": (22, 0, 0), "LeftUpperArm": (-30, 0, -54),
             "RightUpperArm": (-30, 0, 54), "LeftUpperLeg": (16, 0, -12),
             "RightUpperLeg": (16, 0, 12)})], cyclic=True)
    add_action(rig, "Land", [
        (1, {"Hips": (-22, 0, 0), "Spine": (16, 0, 0),
             "LeftUpperArm": (-22, 0, -28), "RightUpperArm": (-22, 0, 28),
             "LeftUpperLeg": (32, 0, -6), "RightUpperLeg": (32, 0, 6),
             "LeftLowerLeg": (-52, 0, 0), "RightLowerLeg": (-52, 0, 0)}),
        (7, {"Hips": (-8, 0, 0), "Spine": (5, 0, 0)}),
        (13, neutral)])
    add_action(rig, "Interact", [
        (1, {"Spine": (8, 0, 0), "RightUpperArm": (-28, 0, -30),
             "RightLowerArm": (-35, 0, 5)}),
        (7, {"Spine": (20, 0, 0), "RightUpperArm": (-52, 0, -22),
             "RightLowerArm": (-22, 0, 8)}),
        (15, neutral)])
    add_action(rig, "Cast", [
        (1, {"Spine": (-7, 0, 0), "LeftUpperArm": (-34, 0, -46),
             "RightUpperArm": (-34, 0, 46)}),
        (7, {"Spine": (4, 0, 0), "LeftUpperArm": (-72, 0, -24),
             "RightUpperArm": (-72, 0, 24), "LeftLowerArm": (-24, 0, -10),
             "RightLowerArm": (-24, 0, 10)}),
        (15, neutral)])
    add_action(rig, "Victory", [
        (1, {"Spine": (-5, 0, 0), "LeftUpperArm": (-28, 0, -52),
             "RightUpperArm": (-28, 0, 52)}),
        (7, {"Spine": (-12, 0, 0), "LeftUpperArm": (-82, 0, -22),
             "RightUpperArm": (-82, 0, 22)}),
        (20, {"Spine": (-8, 0, 0), "LeftUpperArm": (-75, 0, -20),
              "RightUpperArm": (-75, 0, 20)})])
    add_action(rig, "Defeat", [
        (1, {"Hips": (-8, 0, 0), "Spine": (12, 0, 0),
             "LeftUpperArm": (18, 0, -16), "RightUpperArm": (18, 0, 16)}),
        (9, {"Hips": (38, 0, 0), "Spine": (30, 0, 0),
             "LeftUpperArm": (44, 0, -18), "RightUpperArm": (44, 0, 18),
             "LeftUpperLeg": (58, 0, -12), "RightUpperLeg": (58, 0, 12)}),
        (18, {"Hips": (62, 0, 0), "Spine": (40, 0, 0),
              "LeftUpperArm": (66, 0, -18), "RightUpperArm": (66, 0, 18)})])

    finisher_name = {
        "Base": "Technique_BaseCounter",
        "WildheartAscension": "Finisher_Wildheart",
        "AstralAscendant": "Technique_CelestialSpear",
        "RiftSovereign": "Ultimate_VoidImpact",
        "RiftAwakening": "Technique_RiftBlast",
    }[form_name]
    if form_name == "Base":
        add_action(rig, finisher_name, [
            (1, {"Hips": (-5, 0, 0), "Chest": (-9, -12, 0),
                 "RightUpperArm": (18, -8, 44), "RightLowerArm": (-25, 0, 16),
                 "LeftUpperArm": (12, 0, -20)}),
            (7, {"Hips": (7, 0, 0), "Chest": (13, 18, 0),
                 "RightUpperArm": (-30, 12, -72), "RightLowerArm": (-18, 0, -22),
                 "LeftUpperArm": (-18, 0, 26)}),
            (13, {"Chest": (3, 0, 0), "RightUpperArm": (-5, 0, -12),
                  "RightLowerArm": (-4, 0, 0), "LeftUpperArm": (0, 0, 0)}),
            (20, neutral)])
    else:
        add_action(rig, finisher_name, [
            (1, {"Chest": (-12, 0, 0), "RightUpperArm": (28, 0, 54),
                 "LeftUpperArm": (28, 0, -54)}),
            (9, {"Chest": (18, 0, 0), "RightUpperArm": (-35, 0, -35),
                 "LeftUpperArm": (-35, 0, 35)}),
            (18, neutral)])

    # Facial performances are authored as real bone animation clips, not UI-only
    # expressions. They are imported into the same AnimationPlayer as locomotion.
    add_action(rig, "Dialogue_Talk", [
        (1, {"Jaw": (0, 0, 0), "Head": (0, 0, 0),
             "Brow_L": (0, 0, -1), "Brow_R": (0, 0, 1)}),
        (5, {"Jaw": (11, 0, 0), "Head": (1.5, 0, 0),
             "Brow_L": (-1.5, 0, -1), "Brow_R": (-1.5, 0, 1)}),
        (9, {"Jaw": (3, 0, 0), "Head": (0, 0, 0)}),
        (13, {"Jaw": (9, 0, 0), "Head": (-1.0, 0, 0),
              "Brow_L": (1, 0, -1), "Brow_R": (1, 0, 1)}),
        (17, {"Jaw": (0, 0, 0), "Head": (0, 0, 0)})], cyclic=True)
    add_action(rig, "Facial_Blink", [
        (1, {"Eyelid_L": (0, 0, 0), "Eyelid_R": (0, 0, 0)}),
        (3, {"Eyelid_L": (26, 0, 0), "Eyelid_R": (26, 0, 0)}),
        (5, {"Eyelid_L": (0, 0, 0), "Eyelid_R": (0, 0, 0)})])
    add_action(rig, "Facial_Anger", [
        (1, {"Brow_L": (0, 0, 0), "Brow_R": (0, 0, 0)}),
        (6, {"Brow_L": (0, 0, 13), "Brow_R": (0, 0, -13)}),
        (12, {"Brow_L": (0, 0, 0), "Brow_R": (0, 0, 0)})])
    add_action(rig, "Facial_Surprise", [
        (1, {"Jaw": (0, 0, 0), "Brow_L": (0, 0, 0), "Brow_R": (0, 0, 0)}),
        (6, {"Jaw": (18, 0, 0), "Brow_L": (0, 0, -9), "Brow_R": (0, 0, 9)}),
        (12, {"Jaw": (0, 0, 0), "Brow_L": (0, 0, 0), "Brow_R": (0, 0, 0)})])

    bpy.context.scene.frame_set(1)


def build_hero_variant(form_name, object_name, base_color, aura_color, metal_color, aura_style):
    body_mat = make_material(object_name + "_Body", base_color, 0.18, 0.48)
    armour_mat = make_material(object_name + "_Armour", metal_color, 0.78, 0.28)
    dark_mat = make_material(object_name + "_DarkMetal", (0.025, 0.035, 0.055, 1), 0.83, 0.3)
    # The base protagonist uses restrained metal/enamel accents, never the
    # emissive transformation aura shared by the four unlocked forms.
    aura_strength = 0.04 if form_name == "Base" else 3.2
    aura_mat = make_material(object_name + "_Energy", aura_color, 0.42, 0.2,
                             aura_color, aura_strength)
    trim_mat = make_material(object_name + "_Trim", (0.82, 0.66, 0.34, 1), 0.78, 0.25)
    cloth_color = (
        base_color[0] * .58 + metal_color[0] * .16,
        base_color[1] * .58 + metal_color[1] * .16,
        base_color[2] * .58 + metal_color[2] * .16,
        1.0,
    )
    cloth_mat = make_material(object_name + "_Cloth_Mantle", cloth_color, .025, .91)
    leather_mat = make_material(object_name + "_Leather", (.035, .026, .021, 1), .08, .86)
    enamel_mat = make_material(
        object_name + "_Armour_Enamel", metal_color, .52, .24,
        aura_color, .025 if form_name == "Base" else .32)
    eye_white_mat = make_material(object_name + "_EyeSclera", (0.88, 0.94, 1.0, 1), 0.02, 0.22)
    iris_mat = make_material(
        object_name + "_EyeIris", aura_color, 0.36, 0.24,
        aura_color, .08 if form_name == "Base" else .7)
    pupil_mat = make_material(object_name + "_EyePupil", (0.006, 0.012, 0.022, 1), 0.08, 0.16)
    glint_mat = make_material(object_name + "_EyeGlint", (1.0, 1.0, 1.0, 1), 0.0, 0.12,
                              (0.8, 0.92, 1.0, 1), 0.8)
    hair_palettes = {
        "Base": ((0.018, 0.022, 0.030, 1), (0.34, 0.42, 0.52, 1)),
        "RiftAwakening": ((0.008, 0.032, 0.043, 1), (0.035, 0.42, 0.43, 1)),
        "WildheartAscension": ((0.034, 0.026, 0.014, 1), (0.27, 0.52, 0.12, 1)),
        "AstralAscendant": ((0.014, 0.028, 0.075, 1), (0.38, 0.62, 0.96, 1)),
        "RiftSovereign": ((0.025, 0.010, 0.042, 1), (0.58, 0.18, 0.82, 1)),
    }
    hair_color, hair_accent = hair_palettes[form_name]
    hair_mat = make_material(
        object_name + "_Hair", hair_color, 0.12, 0.34)
    hair_accent_mat = make_material(
        object_name + "_HairAccent", hair_accent, 0.38, 0.26,
        hair_accent, 0.22)
    parts = []
    hair_piece_names = []
    rig = create_armature(object_name)

    def sphere(name, loc, scale, mat, bone, **kwargs):
        parts.append(add_sphere(object_name + "_" + name, loc, scale, mat, bone, **kwargs))
    def ico(name, loc, scale, mat, bone, subdivisions=2):
        parts.append(add_ico(object_name + "_" + name, loc, scale, mat, subdivisions, bone))
    def cube(name, loc, scale, mat, bone, bevel=0.035):
        parts.append(add_cube(object_name + "_" + name, loc, scale, mat, bevel, bone))
    def cyl(name, a, b, radius, mat, bone, top=None, vertices=12):
        parts.append(add_cylinder(object_name + "_" + name, a, b, radius, mat, top, bone, vertices))
    def torus(name, loc, major, minor, mat, bone, rotation=None):
        parts.append(add_torus(object_name + "_" + name, loc, major, minor, mat, bone, rotation))
    def hair_piece(name, loc, scale, material, *, faceted=False, tilt=0.0, bone="Head"):
        full_name = object_name + "_" + name
        part = add_ico(full_name, loc, scale, material, 2, bone) if faceted else \
            add_sphere(full_name, loc, scale, material, bone, segments=28, rings=18)
        if abs(tilt) > 0.0001:
            part.rotation_euler[1] = tilt
            apply_transform(part)
        parts.append(part)
        hair_piece_names.append(name)
        return part

    def hair_strand(name, start, end, radius, tip_radius, bone):
        # A separate tapered segment follows one joint of the spring chain.
        cyl(name, start, end, radius, hair_mat, bone, tip_radius, 12)
        hair_piece_names.append(name)

    armor_detail_names = []
    cloth_detail_names = []

    def plate(name, center, width, height, depth, material, bone,
              taper=.58, crown=.028):
        part = add_shield_panel(
            object_name + "_" + name, center, width, height, depth,
            material, bone=bone, taper=taper, crown=crown)
        parts.append(part)
        armor_detail_names.append(name)
        return part

    def cloth_panel(name, center, width, height, depth, bone):
        part = add_shield_panel(
            object_name + "_" + name, center, width, height, depth,
            cloth_mat, bone=bone, taper=.68, crown=.014, rows=9, columns=7)
        parts.append(part)
        cloth_detail_names.append(name)
        return part

    # Fully modelled humanoid base: connected anatomical volumes and articulated armour.
    sphere("Pelvis", (0, 0, 0.99), (0.23, 0.17, 0.17), body_mat, "Hips")
    sphere("Abdomen", (0, 0, 1.31), (0.25, 0.18, 0.27), body_mat, "Spine")
    sphere("Chest", (0, 0, 1.64), (0.36, 0.22, 0.30), body_mat, "Chest")
    cyl("Neck", (0, 0, 1.82), (0, 0, 2.04), 0.095, body_mat, "Neck", 0.08)
    sphere("Head", (0, 0, 2.16), (0.19, 0.17, 0.23), body_mat, "Head", segments=32, rings=20)
    sphere("JawGuard", (0, -0.07, 2.06), (0.16, 0.12, 0.075), armour_mat, "Jaw")
    sphere("LeftEar", (-0.183, 0.005, 2.16), (0.035, 0.075, 0.08), dark_mat, "Head")
    sphere("RightEar", (0.183, 0.005, 2.16), (0.035, 0.075, 0.08), dark_mat, "Head")
    plate("Chestplate_Sculpted_Cuirass",
          (0, -0.205, 1.66), .54, .37, .065, armour_mat, "Chest",
          taper=.76, crown=.026)
    cube("ChestInset", (0, -0.249, 1.65), (0.25, 0.035, 0.19), dark_mat, "Chest", 0.025)
    sphere("RiftCore", (0, -0.278, 1.65), (0.083, 0.035, 0.083), aura_mat, "Chest")
    torus("CoreRing", (0, -0.282, 1.65), 0.12, 0.014, trim_mat, "Chest", (math.pi / 2, 0, 0))
    for side, sign in (("L", -1), ("R", 1)):
        plate("Gorget_Collar_" + side,
              (sign * .105, -.112, 1.895), .17, .15, .052,
              trim_mat, "Chest", taper=.50, crown=.018)
        for segment, z in enumerate((1.73, 1.60)):
            plate("Chest_Rib_" + side + "_" + str(segment),
                  (sign * .205, -.168, z), .108, .19, .042,
                  enamel_mat if segment == 0 else armour_mat,
                  "Chest", taper=.54, crown=.017)
    for segment, z in enumerate((1.40, 1.29, 1.19)):
        plate("Abdominal_Segment_" + str(segment),
              (0, -.166, z), .285 - segment * .012, .092, .039,
              dark_mat if segment == 1 else leather_mat,
              "Spine" if segment < 2 else "Hips", taper=.84, crown=.014)
    cube("Belt", (0, -0.015, 1.07), (0.48, 0.30, 0.095), dark_mat, "Hips", 0.035)
    cube("Buckle", (0, -0.177, 1.08), (0.12, 0.035, 0.11), trim_mat, "Hips", 0.018)
    for side, sign in (("L", -1), ("R", 1)):
        plate("Hip_Tasset_Outer_" + side,
              (sign * .215, -.168, .895), .155, .285, .045,
              armour_mat, "Hips", taper=.46, crown=.016)
    for sign in (-1, 1):
        cube("HipTasset_" + ("L" if sign < 0 else "R"),
             (sign * 0.205, -0.135, 0.91), (0.15, 0.055, 0.27),
             armour_mat, "Hips", 0.035)
        cube("HipTassetInlay_" + ("L" if sign < 0 else "R"),
             (sign * 0.205, -0.169, 0.91), (0.045, 0.018, 0.19),
             trim_mat, "Hips", 0.012)
    for pouch in (-1, 1):
        cube("UtilityPouch_" + ("L" if pouch < 0 else "R"),
             (pouch * 0.30, -0.12, 1.045), (0.105, 0.11, 0.115),
             dark_mat, "Hips", 0.022)
        cube("PouchLatch_" + ("L" if pouch < 0 else "R"),
             (pouch * 0.30, -0.181, 1.055), (0.045, 0.018, 0.034),
             trim_mat, "Hips", 0.01)

    # Layered, articulated face: inset sockets, sclera, iris, pupil and catchlights.
    # Eye and lid components are weighted to independent face bones for gaze and blink.
    for side, sign in (("L", -1), ("R", 1)):
        x = sign * 0.078
        sphere("EyeSocket_" + side, (x, -0.153, 2.18), (0.064, 0.028, 0.048),
               dark_mat, "Head", segments=24, rings=16)
        sphere("EyeSclera_" + side, (x, -0.174, 2.18), (0.044, 0.025, 0.031),
               eye_white_mat, "Eye_" + side, segments=24, rings=16)
        sphere("EyeIris_" + side, (x, -0.195, 2.18), (0.022, 0.012, 0.023),
               iris_mat, "Eye_" + side, segments=20, rings=12)
        sphere("EyePupil_" + side, (x, -0.205, 2.18), (0.010, 0.007, 0.014),
               pupil_mat, "Eye_" + side, segments=16, rings=10)
        sphere("EyeGlint_" + side, (x - 0.006, -0.211, 2.19), (0.005, 0.004, 0.006),
               glint_mat, "Eye_" + side, segments=12, rings=8)
        sphere("UpperEyelid_" + side, (x, -0.188, 2.207), (0.050, 0.016, 0.012),
               body_mat, "Eyelid_" + side, segments=20, rings=10)
        sphere("LowerEyelid_" + side, (x, -0.185, 2.151), (0.047, 0.012, 0.009),
               armour_mat, "Head", segments=20, rings=10)
        cyl("BrowRidge_" + side,
            (x - sign * 0.05, -0.164, 2.229),
            (x + sign * 0.05, -0.164, 2.238),
            0.018, dark_mat, "Brow_" + side, 0.010, 10)
    # A compact bridge and nose tip preserve the stylized heroic face silhouette.
    cyl("NoseBridge", (0, -0.155, 2.205), (0, -0.205, 2.135),
        0.023, body_mat, "Head", 0.012, 10)
    sphere("NoseTip", (0, -0.207, 2.13), (0.025, 0.022, 0.019),
           trim_mat, "Head", segments=16, rings=10)
    cyl("MouthLine", (-0.042, -0.171, 2.075), (0.042, -0.171, 2.075),
        0.006, pupil_mat, "Jaw", 0.006, 10)
    sphere("LowerLip", (0, -0.163, 2.065), (0.032, 0.012, 0.008),
           trim_mat, "Jaw", segments=16, rings=8)
    cube("BrowCenter", (0, -0.165, 2.235), (0.19, 0.025, 0.025),
         dark_mat, "Head", 0.01)
    cyl("Crest", (0, 0.0, 2.28), (0, 0.0, 2.52), 0.065, armour_mat, "Head", 0.012, 8)

    # Production hair silhouette: a sculpted scalp cap, three swept fringe locks,
    # tapered temple locks and layered nape strands. Every piece is weighted to
    # the preserved Head bone, so it follows gaze, dialogue, combat and cutscenes.
    hair_piece("Hair_ScalpCap", (0, 0.018, 2.302),
               (0.194, 0.174, 0.135), hair_mat)
    hair_piece("Hair_CrownSweep", (0.035, -0.105, 2.365),
               (0.105, 0.060, 0.084), hair_mat, faceted=True, tilt=0.18)
    hair_piece("Hair_Fringe_Left", (-0.092, -0.151, 2.305),
               (0.071, 0.043, 0.082), hair_mat, faceted=True, tilt=-0.34)
    hair_piece("Hair_Fringe_Center", (0.005, -0.174, 2.326),
               (0.083, 0.042, 0.074), hair_mat, faceted=True, tilt=0.10)
    hair_piece("Hair_Fringe_Right", (0.096, -0.151, 2.305),
               (0.070, 0.043, 0.080), hair_mat, faceted=True, tilt=0.38)
    hair_piece("Hair_SideLock_L", (-0.169, -0.006, 2.132),
               (0.039, 0.083, 0.158), hair_mat, tilt=-0.12)
    hair_piece("Hair_SideLock_R", (0.169, -0.006, 2.132),
               (0.039, 0.083, 0.158), hair_mat, tilt=0.12)
    hair_piece("Hair_BackLock_L", (-0.078, 0.132, 2.101),
               (0.060, 0.065, 0.122), hair_mat, tilt=-0.10, bone="Hair_Back_L_01")
    hair_strand("Hair_BackLock_L_Mid",
                (-0.090, 0.190, 2.04), (-0.125, 0.275, 1.90),
                0.050, 0.034, "Hair_Back_L_02")
    hair_strand("Hair_BackLock_L_Tip",
                (-0.125, 0.275, 1.90), (-0.150, 0.335, 1.77),
                0.034, 0.010, "Hair_Back_L_03")
    hair_piece("Hair_BackLock_R", (0.078, 0.132, 2.101),
               (0.060, 0.065, 0.122), hair_mat, tilt=0.10, bone="Hair_Back_R_01")
    hair_strand("Hair_BackLock_R_Mid",
                (0.090, 0.190, 2.04), (0.125, 0.275, 1.90),
                0.050, 0.034, "Hair_Back_R_02")
    hair_strand("Hair_BackLock_R_Tip",
                (0.125, 0.275, 1.90), (0.150, 0.335, 1.77),
                0.034, 0.010, "Hair_Back_R_03")
    hair_piece("Hair_TempleClip_L", (-0.176, -0.080, 2.236),
               (0.021, 0.019, 0.056), hair_accent_mat, faceted=True)
    hair_piece("Hair_TempleClip_R", (0.176, -0.080, 2.236),
               (0.021, 0.019, 0.056), hair_accent_mat, faceted=True)

    # The base protagonist keeps a restrained swept cut and steel clasp.
    # Transformation variants add their own crown geometry after this shared rig.
    if form_name == "Base":
        hair_piece("Hair_BaseWardenPin", (0.115, -0.092, 2.264),
                   (0.036, 0.021, 0.052), hair_accent_mat, faceted=True, tilt=-0.16)
        plate("Base_HairlineSteelGuard", (0, -0.151, 2.274),
              .18, .045, .022, trim_mat, "Head", taper=.88, crown=.008)
    elif form_name == "WildheartAscension":
        for sign in (-1, 1):
            hair_piece("Hair_LeafCrown_" + ("L" if sign < 0 else "R"),
                       (sign * 0.105, -0.040, 2.395),
                       (0.043, 0.036, 0.088), hair_accent_mat,
                       faceted=True, tilt=sign * 0.28)
    elif form_name == "AstralAscendant":
        for sign in (-1, 1):
            hair_piece("Hair_StarShard_" + ("L" if sign < 0 else "R"),
                       (sign * 0.118, -0.020, 2.382),
                       (0.032, 0.030, 0.068), hair_accent_mat,
                       faceted=True, tilt=sign * 0.22)
    elif form_name == "RiftSovereign":
        for sign in (-1, 1):
            plate("Sovereign_VoidWingPlate_" + ("L" if sign < 0 else "R"),
                  (sign * .47, .12, 1.94), .22, .40, .055,
                  dark_mat, "Chest", taper=.31, crown=.018)
        for sign in (-1, 1):
            hair_piece("Hair_VoidSpire_" + ("L" if sign < 0 else "R"),
                       (sign * 0.091, 0.028, 2.402),
                       (0.038, 0.044, 0.108), hair_accent_mat,
                       faceted=True, tilt=-sign * 0.34)
    else:
        hair_piece("Hair_RiftSigil", (0, -0.204, 2.288),
                   (0.021, 0.014, 0.044), hair_accent_mat, faceted=True)

    # Arms are separate weighted upper-arm, forearm and hand segments.
    for side, sign in (("Left", -1), ("Right", 1)):
        shoulder = (sign * 0.34, 0, 1.76)
        elbow = (sign * 0.51, 0, 1.48)
        wrist = (sign * 0.63, 0, 1.20)
        hand = (sign * 0.72, -0.02, 1.18)
        sphere(side + "ShoulderJoint", shoulder, (0.12, 0.12, 0.13), body_mat, side + "Shoulder")
        cyl(side + "UpperArm", shoulder, elbow, 0.09, body_mat, side + "UpperArm", 0.075)
        cyl(side + "Forearm", elbow, wrist, 0.073, body_mat, side + "LowerArm", 0.058)
        sphere(side + "Elbow", elbow, (0.078, 0.078, 0.078), dark_mat, side + "LowerArm")
        sphere(side + "Hand", hand, (0.085, 0.065, 0.09), body_mat, side + "Hand")
        cyl(side + "ShoulderPlate", (sign * 0.28, 0, 1.83),
            (sign * 0.49, 0, 1.76), 0.16, armour_mat, side + "Shoulder", 0.075)
        # Layered pauldron cap and a raised forearm shell add readable armor planes.
        ico(side + "OuterPauldron", (sign * 0.405, -0.065, 1.815),
            (0.19, 0.13, 0.15), armour_mat, side + "Shoulder", 2)
        cyl(side + "PauldronRim", (sign * 0.30, -0.005, 1.86),
            (sign * 0.47, -0.005, 1.80), 0.095, trim_mat, side + "Shoulder", 0.055, 10)
        plate(side + "_Pauldron_CrownShell",
              (sign * .405, -.142, 1.84), .285, .205, .065,
              enamel_mat, side + "Shoulder", taper=.44, crown=.023)
        plate(side + "_Pauldron_OuterWing",
              (sign * .505, -.105, 1.80), .17, .245, .052,
              armour_mat, side + "Shoulder", taper=.34, crown=.018)
        cyl(side + "ForearmBracer", (sign * 0.53, -0.005, 1.45),
            (sign * 0.66, -0.005, 1.22), 0.105, armour_mat, side + "LowerArm", 0.065)
        cube(side + "ForearmShell", (sign * 0.595, -0.083, 1.335),
            (0.145, 0.045, 0.235), dark_mat, side + "LowerArm", 0.028)
        cube(side + "BracerInlay", (sign * 0.595, -0.112, 1.34),
            (0.052, 0.018, 0.16), trim_mat, side + "LowerArm", 0.012)
        cyl(side + "WristTrim", (sign * 0.61, -0.005, 1.25),
            (sign * 0.67, -0.005, 1.21), 0.11, trim_mat, side + "LowerArm", 0.09)
        plate(side + "_Forearm_SculptedShell",
              (sign * .595, -.098, 1.335), .145, .225, .055,
              enamel_mat, side + "LowerArm", taper=.62, crown=.018)
        plate(side + "_Gauntlet_BackPlate",
              (sign * .715, -.115, 1.185), .135, .105, .044,
              armour_mat, side + "Hand", taper=.52, crown=.014)
        sphere(side + "GauntletBack", (sign * 0.715, -0.095, 1.185),
               (0.078, 0.028, 0.064), armour_mat, side + "Hand", segments=18, rings=10)
        for finger in range(3):
            sphere(side + "Finger" + str(finger),
                   (sign * (0.69 + finger * 0.025), -0.065, 1.13),
                   (0.025, 0.045, 0.055), dark_mat, side + "Hand", segments=12, rings=8)
        for knuckle in range(3):
            sphere(side + "KnuckleGuard" + str(knuckle),
                   (sign * (0.686 + knuckle * 0.032), -0.121, 1.195),
                   (0.018, 0.014, 0.018), trim_mat, side + "Hand", segments=12, rings=8)

    # Legs are articulated from hips to boot soles; each segment has its own skin weight.
    for side, sign in (("Left", -1), ("Right", 1)):
        hip = (sign * 0.14, 0, 0.98)
        knee = (sign * 0.15, 0, 0.56)
        ankle = (sign * 0.15, 0, 0.18)
        toe = (sign * 0.15, -0.25, 0.09)
        sphere(side + "Hip", hip, (0.14, 0.14, 0.15), body_mat, "Hips")
        cyl(side + "Thigh", hip, knee, 0.12, body_mat, side + "UpperLeg", 0.09)
        cyl(side + "Shin", knee, ankle, 0.085, body_mat, side + "LowerLeg", 0.065)
        sphere(side + "KneeJoint", knee, (0.10, 0.10, 0.095), dark_mat, side + "LowerLeg")
        cube(side + "ThighPlate", (sign * 0.15, -0.105, 0.785),
             (0.215, 0.07, 0.23), armour_mat, side + "UpperLeg", 0.042)
        cube(side + "ThighInset", (sign * 0.15, -0.147, 0.79),
             (0.09, 0.018, 0.13), dark_mat, side + "UpperLeg", 0.014)
        plate(side + "_Thigh_SculptedShell",
              (sign * .15, -.129, .785), .215, .275, .052,
              armour_mat, side + "UpperLeg", taper=.60, crown=.020)
        plate(side + "_Knee_CrownPlate",
              (sign * .15, -.171, .57), .19, .165, .052,
              enamel_mat, side + "LowerLeg", taper=.43, crown=.019)
        cube(side + "KneeGuard", (sign * 0.15, -0.09, 0.57),
             (0.19, 0.15, 0.15), armour_mat, side + "LowerLeg", 0.035)
        sphere(side + "KneeSigil", (sign * 0.15, -0.171, 0.58),
               (0.035, 0.012, 0.035), aura_mat, side + "LowerLeg", segments=12, rings=8)
        cyl(side + "Greave", (sign * 0.15, -0.015, 0.48),
            (sign * 0.15, -0.015, 0.22), 0.105, armour_mat, side + "LowerLeg", 0.067)
        cube(side + "ShinRidge", (sign * 0.15, -0.104, 0.35),
             (0.052, 0.024, 0.19), trim_mat, side + "LowerLeg", 0.014)
        plate(side + "_Greave_SculptedShell",
              (sign * .15, -.095, .355), .155, .28, .05,
              dark_mat, side + "LowerLeg", taper=.70, crown=.016)
        plate(side + "_Boot_ToeGuard",
              (sign * .15, -.272, .16), .185, .12, .048,
              armour_mat, side + "Foot", taper=.38, crown=.015)
        sphere(side + "AnkleRing", (sign * 0.15, -0.015, 0.205),
               (0.11, 0.095, 0.045), dark_mat, side + "Foot", segments=16, rings=10)
        sphere(side + "Boot", (sign * 0.15, -0.095, 0.13),
               (0.13, 0.23, 0.12), dark_mat, side + "Foot")
        cube(side + "BootPlate", (sign * 0.15, -0.22, 0.17),
             (0.20, 0.15, 0.075), armour_mat, side + "Foot", 0.025)

    # Authored cloth drapes sit behind the shoulder line and outer hips.
    cloth_panel("Shoulder_Drape_L", (-.34, .13, 1.57), .17, .43, .028, "LeftShoulder")
    cloth_panel("Shoulder_Drape_R", (.34, .13, 1.57), .17, .43, .028, "RightShoulder")
    cloth_panel("Split_Tabard_L", (-.23, .12, .85), .15, .38, .026, "Hips")
    cloth_panel("Split_Tabard_R", (.23, .12, .85), .15, .38, .026, "Hips")

    if form_name == "Base":
        # A physical backplate/clasp replaces all transformation aura hardware.
        plate("Base_WardenBackplate", (0, .205, 1.64), .30, .32, .055,
              dark_mat, "Chest", taper=.50, crown=.018)
        sphere("Base_BackClasp", (0, .242, 1.62), (.075, .035, .085),
               trim_mat, "Chest", segments=20, rings=12)
        plate("Base_WardenChestMedallion", (0, -.235, 1.72), .12, .17, .035,
              trim_mat, "Chest", taper=.45, crown=.014)
        for sign in (-1, 1):
            plate("Base_TravellerPauldron_" + ("L" if sign < 0 else "R"),
                  (sign * .425, -.095, 1.84), .17, .20, .046,
                  armour_mat, "LeftShoulder" if sign < 0 else "RightShoulder",
                  taper=.55, crown=.015)
        cloth_panel("Base_TravellerMantle", (0, .175, 1.19), .42, .72, .026, "Hips")
    elif form_name == "RiftAwakening":
        for sign in (-1, 1):
            plate("Awakening_RiftChannel_" + ("L" if sign < 0 else "R"),
                  (sign * .105, -.255, 1.49), .052, .205, .028,
                  aura_mat, "Chest", taper=.76, crown=.010)
        for sign in (-1, 1):
            cyl("AwakeningEnergySpine", (sign * 0.28, 0.05, 1.82),
                (sign * 0.40, 0.05, 2.08), 0.055, aura_mat, "Chest", 0.012, 8)
        torus("AwakeningHalo", (0, 0.04, 2.42), 0.19, 0.022, aura_mat, "Head")
        for sign in (-1, 1):
            plate("Awakening_RiftChannel_" + ("L" if sign < 0 else "R"),
                  (sign * .105, -.255, 1.49), .052, .205, .028,
                  aura_mat, "Chest", taper=.76, crown=.010)
        for sign in (-1, 1):
            cyl("AwakeningEnergySpine", (sign * 0.28, 0.05, 1.82),
                (sign * 0.40, 0.05, 2.08), 0.055, aura_mat, "Chest", 0.012, 8)
        torus("AwakeningHalo", (0, 0.04, 2.42), 0.19, 0.022, aura_mat, "Head")
    elif form_name == "WildheartAscension":
        # Root/leaf silhouette and antler crown are geometry, not a colour-only recolour.
        for sign in (-1, 1):
            plate("Wildheart_LeafPauldron_" + ("L" if sign < 0 else "R"),
                  (sign * .43, -.12, 1.89), .17, .23, .048,
                  aura_mat, "LeftShoulder" if sign < 0 else "RightShoulder",
                  taper=.28, crown=.016)
        for sign in (-1, 1):
            cyl("WildheartAntler", (sign * 0.09, 0, 2.29),
                (sign * 0.30, 0.02, 2.62), 0.065, trim_mat, "Head", 0.012, 7)
            cyl("WildheartBranch", (sign * 0.22, 0.02, 2.50),
                (sign * 0.39, 0.02, 2.56), 0.032, aura_mat, "Head", 0.008, 7)
            ico("WildheartShoulderLeaf", (sign * 0.43, -0.03, 1.84),
                (0.20, 0.11, 0.12), aura_mat, side_bone(sign), 2)
            for ring in range(3):
                torus("RootWrap", (sign * 0.15, 0, 0.34 + ring * 0.09),
                      0.095, 0.018, trim_mat, "LeftLowerLeg" if sign < 0 else "RightLowerLeg")
    elif form_name == "AstralAscendant":
        plate("Astral_StarChestPlate",
              (0, -.233, 1.90), .23, .19, .045,
              trim_mat, "Chest", taper=.30, crown=.014)
        torus("AstralHalo", (0, 0.16, 2.18), 0.37, 0.025, aura_mat, "Head", (math.pi / 2, 0, 0))
        torus("AstralChestOrbit", (0, 0.0, 1.65), 0.36, 0.018, trim_mat, "Chest", (0, math.pi / 2, 0))
        for sign in (-1, 1):
            ico("AstralShoulderStar", (sign * 0.42, -0.10, 1.82),
                (0.13, 0.13, 0.19), aura_mat, "LeftShoulder" if sign < 0 else "RightShoulder", 2)
            sphere("AstralOrbitNode", (sign * 0.50, 0.05, 2.05),
                   (0.055, 0.055, 0.055), trim_mat, "Chest", segments=12, rings=8)
    elif form_name == "RiftSovereign":
        for sign in (-1, 1):
            cyl("SovereignCrownHorn", (sign * 0.08, 0, 2.28),
                (sign * 0.36, 0.02, 2.70), 0.075, trim_mat, "Head", 0.006, 8)
            cyl("SovereignBackSpine", (sign * 0.20, 0.19, 1.62),
                (sign * 0.48, 0.34, 2.16), 0.085, aura_mat, "Chest", 0.012, 8)
            cyl("SovereignWingShard", (sign * 0.35, 0.18, 1.82),
                (sign * 0.72, 0.20, 2.18), 0.12, dark_mat, "Chest", 0.008, 6)
        torus("SovereignRiftHalo", (0, 0.24, 2.20), 0.48, 0.032, aura_mat, "Chest", (math.pi / 2, 0, 0))
        for index in range(5):
            z = 1.25 + index * 0.14
            sphere("SovereignEnergyNode", (0, -0.25, z),
                   (0.028, 0.025, 0.028), aura_mat, "Chest", segments=12, rings=8)

    # The character body and every equipable weapon are separate skinned meshes.
    # All variants share the same imported Skeleton3D and are toggled at runtime.
    mesh = join_skinned_parts(parts, rig, object_name + "_SkinnedMesh")
    weapon_meshes = []
    weapon_specs = []

    # Single sword: forged blade, fuller, guard and wrapped grip.
    parts = []
    hand = (0.72, -0.02, 1.18)
    cyl("SingleSword_Handle", hand, (0.75, -0.02, 1.38), 0.034, dark_mat, "RightHand", 0.034)
    torus("SingleSword_GripRing", (0.735, -0.02, 1.30), 0.050, 0.012, trim_mat, "RightHand")
    cyl("SingleSword_Guard", (0.61, -0.02, 1.38), (0.89, -0.02, 1.38),
        0.035, trim_mat, "RightHand", 0.035, 10)
    cyl("SingleSword_Blade", (0.75, -0.02, 1.39),
        (0.88, -0.03, 1.92 if form_name != "RiftSovereign" else 2.0),
        0.082, armour_mat, "RightHand", 0.006, 10)
    cyl("SingleSword_EnergyFuller", (0.78, -0.075, 1.47),
        (0.87, -0.075, 1.84 if form_name != "RiftSovereign" else 1.92),
        0.012, aura_mat, "RightHand", 0.002, 6)
    weapon_mesh = join_skinned_parts(parts, rig, object_name + "_WeaponVisual_single_sword")
    weapon_mesh["eotr_weapon_style"] = "single_sword"
    weapon_meshes.append(weapon_mesh)
    weapon_specs.append({"style": "single_sword", "name": weapon_mesh.name,
                         "hand_bones": ["RightHand"],
                         "vertices": len(weapon_mesh.data.vertices)})

    # Dual blades: matched left/right short swords, independently weighted to each hand.
    parts = []
    for side, sign, hand_bone in (("L", -1, "LeftHand"), ("R", 1, "RightHand")):
        x = sign * 0.72
        cyl("Dual_" + side + "_Grip", (x, -0.02, 1.13), (x, -0.02, 1.30),
            0.026, dark_mat, hand_bone, 0.026, 10)
        cyl("Dual_" + side + "_Guard", (x - sign * 0.12, -0.02, 1.29),
            (x + sign * 0.12, -0.02, 1.29), 0.022, trim_mat, hand_bone, 0.022, 8)
        cyl("Dual_" + side + "_Blade", (x, -0.02, 1.30),
            (x + sign * 0.035, -0.035, 1.79), 0.061, armour_mat, hand_bone, 0.004, 8)
        cyl("Dual_" + side + "_EnergyEdge", (x - sign * 0.025, -0.073, 1.36),
            (x + sign * 0.015, -0.073, 1.72), 0.010, aura_mat, hand_bone, 0.001, 6)
    weapon_mesh = join_skinned_parts(parts, rig, object_name + "_WeaponVisual_dual_blades")
    weapon_mesh["eotr_weapon_style"] = "dual_blades"
    weapon_meshes.append(weapon_mesh)
    weapon_specs.append({"style": "dual_blades", "name": weapon_mesh.name,
                         "hand_bones": ["LeftHand", "RightHand"],
                         "vertices": len(weapon_mesh.data.vertices)})

    # Greatsword: oversized blade and a true two-hand cross grip.
    parts = []
    cyl("Greatsword_Grip_L", (-0.59, -0.035, 1.19), (-0.24, -0.035, 1.19),
        0.052, dark_mat, "LeftHand", 0.052, 10)
    cyl("Greatsword_Grip_R", (-0.24, -0.035, 1.19), (0.53, -0.035, 1.19),
        0.055, dark_mat, "RightHand", 0.055, 10)
    cyl("Greatsword_Pommel", (-0.64, -0.035, 1.19), (-0.58, -0.035, 1.19),
        0.105, trim_mat, "LeftHand", 0.035, 10)
    cyl("Greatsword_Quillon_L", (-0.44, -0.035, 1.30), (-0.44, -0.035, 1.08),
        0.045, trim_mat, "LeftHand", 0.045, 10)
    cyl("Greatsword_Quillon_R", (0.34, -0.035, 1.30), (0.34, -0.035, 1.08),
        0.045, trim_mat, "RightHand", 0.045, 10)
    cube("Greatsword_BladeCore", (-0.055, -0.035, 1.72), (0.31, 0.075, 0.88),
         armour_mat, "RightHand", 0.045)
    ico("Greatsword_BladeTip", (-0.055, -0.035, 2.18), (0.16, 0.075, 0.22),
        trim_mat, "RightHand", 2)
    cube("Greatsword_Fuller", (-0.055, -0.078, 1.76), (0.065, 0.018, 0.66),
         aura_mat, "RightHand", 0.018)
    weapon_mesh = join_skinned_parts(parts, rig, object_name + "_WeaponVisual_greatsword")
    weapon_mesh["eotr_weapon_style"] = "greatsword"
    weapon_meshes.append(weapon_mesh)
    weapon_specs.append({"style": "greatsword", "name": weapon_mesh.name,
                         "hand_bones": ["LeftHand", "RightHand"],
                         "vertices": len(weapon_mesh.data.vertices)})

    # Spear: long shaft, reinforced socket and faceted rift-metal spearhead.
    parts = []
    cyl("Spear_Shaft", (0.72, 0.015, 0.40), (0.72, 0.015, 2.55),
        0.042, dark_mat, "RightHand", 0.036, 12)
    torus("Spear_LowerFerrule", (0.72, 0.015, 0.50), 0.050, 0.012,
          trim_mat, "RightHand")
    cyl("Spear_HeadSocket", (0.72, 0.015, 2.28), (0.72, 0.015, 2.52),
        0.075, trim_mat, "RightHand", 0.045, 8)
    ico("Spear_Head", (0.72, -0.015, 2.70), (0.105, 0.065, 0.32),
        armour_mat, "RightHand", 2)
    ico("Spear_RiftInlay", (0.72, -0.082, 2.70), (0.042, 0.018, 0.20),
        aura_mat, "RightHand", 2)
    for sign in (-1, 1):
        cyl("Spear_Barb_" + str(sign), (0.72, 0.015, 2.38),
            (0.72 + sign * 0.15, 0.015, 2.53), 0.035,
            trim_mat, "RightHand", 0.004, 7)
    weapon_mesh = join_skinned_parts(parts, rig, object_name + "_WeaponVisual_spear")
    weapon_mesh["eotr_weapon_style"] = "spear"
    weapon_meshes.append(weapon_mesh)
    weapon_specs.append({"style": "spear", "name": weapon_mesh.name,
                         "hand_bones": ["RightHand"],
                         "vertices": len(weapon_mesh.data.vertices)})

    # Bow: recurved limbs on the left grip with a visible taut string on the draw side.
    parts = []
    cyl("Bow_Grip", (-0.72, -0.025, 1.10), (-0.72, -0.025, 1.38),
        0.060, dark_mat, "LeftHand", 0.060, 10)
    bow_points = [
        (-0.72, -0.025, 1.12), (-0.88, -0.025, 1.40),
        (-0.91, -0.025, 1.72), (-0.77, -0.025, 2.04),
        (-0.72, -0.025, 2.10)
    ]
    for i in range(len(bow_points) - 1):
        cyl("Bow_Limb_" + str(i), bow_points[i], bow_points[i + 1],
            0.052 - i * 0.004, armour_mat, "LeftHand", 0.018, 8)
    for i in range(len(bow_points) - 1):
        a = bow_points[-1 - i]
        b = bow_points[-2 - i]
        if i == 0:
            continue
        cyl("Bow_Limb_Return_" + str(i), a, b, 0.043 - i * 0.004,
            trim_mat, "LeftHand", 0.014, 8)
    cyl("Bow_String_Upper", (-0.72, -0.015, 2.10), (0.42, -0.015, 1.58),
        0.009, glint_mat, "RightHand", 0.009, 6)
    cyl("Bow_String_Lower", (0.42, -0.015, 1.58), (-0.72, -0.015, 1.12),
        0.009, glint_mat, "RightHand", 0.009, 6)
    cyl("Bow_Arrow", (0.38, -0.065, 1.58), (0.92, -0.065, 1.58),
        0.014, trim_mat, "RightHand", 0.003, 6)
    ico("Bow_ArrowHead", (0.98, -0.065, 1.58), (0.08, 0.035, 0.035),
        armour_mat, "RightHand", 2)
    weapon_mesh = join_skinned_parts(parts, rig, object_name + "_WeaponVisual_bow")
    weapon_mesh["eotr_weapon_style"] = "bow"
    weapon_meshes.append(weapon_mesh)
    weapon_specs.append({"style": "bow", "name": weapon_mesh.name,
                         "hand_bones": ["LeftHand", "RightHand"],
                         "vertices": len(weapon_mesh.data.vertices)})

    # Energy weapon: paired emitter gauntlets and a focused rift blade/orb.
    parts = []
    for side, sign, hand_bone in (("L", -1, "LeftHand"), ("R", 1, "RightHand")):
        x = sign * 0.72
        cyl("Energy_" + side + "_Emitter", (x, -0.045, 1.12), (x, -0.045, 1.34),
            0.105, armour_mat, hand_bone, 0.075, 10)
        torus("Energy_" + side + "_Ring", (x, -0.045, 1.32), 0.115, 0.018,
              trim_mat, hand_bone)
        sphere("Energy_" + side + "_Core", (x, -0.115, 1.34),
            (0.070, 0.035, 0.070), aura_mat, hand_bone, segments=16, rings=10)
        cyl("Energy_" + side + "_Blade", (x, -0.045, 1.34),
            (x + sign * 0.06, -0.045, 1.93), 0.040,
            aura_mat, hand_bone, 0.003, 8)
    weapon_mesh = join_skinned_parts(parts, rig, object_name + "_WeaponVisual_energy_weapon")
    weapon_mesh["eotr_weapon_style"] = "energy_weapon"
    weapon_meshes.append(weapon_mesh)
    weapon_specs.append({"style": "energy_weapon", "name": weapon_mesh.name,
                         "hand_bones": ["LeftHand", "RightHand"],
                         "vertices": len(weapon_mesh.data.vertices)})

    add_socket(rig, "WeaponSocket_R", "RightHand")
    add_socket(rig, "WeaponSocket_L", "LeftHand")
    add_socket(rig, "BackSocket", "Chest")
    create_hero_actions(rig, form_name)
    rig["eotr_asset_role"] = (
        "Original base protagonist" if form_name == "Base"
        else "Original rigged protagonist transformation")
    rig["eotr_form"] = form_name
    mesh["eotr_skinning"] = "Rigid per-bone weights with full humanoid hierarchy"
    mesh["eotr_vertex_count"] = len(mesh.data.vertices)
    mesh["eotr_hero_armor_detail_count"] = len(armor_detail_names)
    mesh["eotr_hero_armor_detail_parts"] = json.dumps(
        armor_detail_names, separators=(",", ":"))
    mesh["eotr_hero_cloth_detail_count"] = len(cloth_detail_names)
    mesh["eotr_hero_cloth_detail_parts"] = json.dumps(
        cloth_detail_names, separators=(",", ":"))
    rig["eotr_hero_armor_detail_count"] = len(armor_detail_names)
    rig["eotr_hero_cloth_detail_count"] = len(cloth_detail_names)
    rig["eotr_weapon_variant_count"] = len(weapon_meshes)
    rig["eotr_weapon_styles"] = json.dumps(
        [item["style"] for item in weapon_specs], separators=(",", ":"))
    hair_style = {
        "Base": "base_woven_warden_sweep",
        "RiftAwakening": "rift_swept",
        "WildheartAscension": "wildheart_leaf_crown",
        "AstralAscendant": "astral_star_crown",
        "RiftSovereign": "sovereign_void_spires",
    }[form_name]
    rig["eotr_hair_style"] = hair_style
    rig["eotr_hair_detail_count"] = len(hair_piece_names)
    rig["eotr_hair_detail_parts"] = json.dumps(
        hair_piece_names, separators=(",", ":"))
    hair_spring_bones = [
        "Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03",
        "Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03",
    ]
    rig["eotr_hair_spring_bones"] = json.dumps(
        hair_spring_bones, separators=(",", ":"))
    return rig, mesh, weapon_meshes, weapon_specs


def side_bone(sign):
    return "LeftShoulder" if sign < 0 else "RightShoulder"


def make_terrain(material):
    vertices, faces = [], []
    resolution = 44
    extent = 36.0
    for y in range(resolution + 1):
        for x in range(resolution + 1):
            px = (x / resolution - 0.5) * extent
            py = (y / resolution - 0.5) * extent
            height = (math.sin(px * 0.31) * 0.22 +
                      math.cos(py * 0.27) * 0.18 +
                      math.sin((px + py) * 0.18) * 0.11)
            # Keep the main exploration corridor readable and relatively flat.
            corridor = max(0.0, 1.0 - abs(px) / 3.6) * 0.65
            height *= 1.0 - corridor
            vertices.append((px, py, height))
    row = resolution + 1
    for y in range(resolution):
        for x in range(resolution):
            a = y * row + x
            faces.append((a, a + 1, a + row + 1, a + row))
    mesh_data = bpy.data.meshes.new("VerdantReach_Terrain_Mesh")
    mesh_data.from_pydata(vertices, [], faces)
    mesh_data.update()
    obj = bpy.data.objects.new("VerdantReach_Terrain", mesh_data)
    bpy.context.collection.objects.link(obj)
    assign_material(obj, material)
    for polygon in mesh_data.polygons:
        polygon.use_smooth = True
    obj["eotr_role"] = "Hand-shaped procedural terrain source for authored region art pass"
    return obj


def make_water(material):
    vertices, faces = [], []
    segments = 54
    for index in range(segments + 1):
        t = index / segments
        y = -10.5 + t * 21.0
        x = -4.6 + math.sin(t * math.pi * 2.2) * 1.7
        width = 1.55 + math.sin(t * math.pi) * 0.18
        z = 0.18 + math.sin(t * math.pi * 6.0) * 0.035
        vertices.extend(((x - width, y, z), (x + width, y, z)))
    for index in range(segments):
        base = index * 2
        faces.append((base, base + 1, base + 3, base + 2))
    data = bpy.data.meshes.new("VerdantReach_River_Mesh")
    data.from_pydata(vertices, [], faces)
    data.update()
    obj = bpy.data.objects.new("VerdantReach_River_Surface", data)
    bpy.context.collection.objects.link(obj)
    assign_material(obj, material)
    for polygon in data.polygons:
        polygon.use_smooth = True
    return obj


def build_forest_kit(seed):
    rng = random.Random(seed)
    terrain = make_material("EOTR_Verdant_Terrain", (0.12, 0.25, 0.09, 1), 0.0, 0.92)
    bark = make_material("EOTR_Ancient_Bark", (0.18, 0.075, 0.035, 1), 0.0, 0.9)
    leaf_dark = make_material("EOTR_Deep_Foliage", (0.055, 0.22, 0.10, 1), 0.0, 0.88)
    leaf_light = make_material("EOTR_Forest_Canopy", (0.20, 0.39, 0.12, 1), 0.0, 0.78)
    stone = make_material("EOTR_Mossy_Stone", (0.28, 0.33, 0.29, 1), 0.12, 0.82)
    stone_dark = make_material("EOTR_Ruin_Shadow_Stone", (0.10, 0.15, 0.15, 1), 0.2, 0.7)
    gold = make_material("EOTR_Ancient_Bronze", (0.58, 0.37, 0.12, 1), 0.78, 0.32)
    water = make_material("EOTR_River_Enamel", (0.025, 0.25, 0.34, 1), 0.64, 0.18,
                          (0.015, 0.10, 0.16, 1), 0.35)
    rift = make_material("EOTR_Rift_Crystal", (0.24, 0.06, 0.52, 1), 0.36, 0.18,
                         (0.58, 0.12, 0.92, 1), 2.6)
    grass = make_material("EOTR_Fern_Green", (0.17, 0.37, 0.12, 1), 0.0, 0.88)
    mushroom = make_material("EOTR_Mooncap", (0.73, 0.66, 0.49, 1), 0.0, 0.72)

    terrain_source = make_terrain(terrain)
    terrain_collision = terrain_source.copy()
    terrain_collision.data = terrain_source.data.copy()
    bpy.context.collection.objects.link(terrain_collision)
    terrain_collision.name = "EOTR_VerdantReach_TerrainCollision"
    terrain_collision.data.name = "EOTR_VerdantReach_TerrainCollision_Mesh"
    terrain_collision.data.materials.clear()
    terrain_collision["eotr_asset_role"] = "Walkable terrain-only MeshCollider source; no render materials"
    objects = [terrain_source, make_water(water)]

    # A hand-composed riverbank route with landmark clusters, not a random empty plane.
    trees = [
        (-8.2, -7.0, 1.0), (-8.8, -1.8, 1.25), (-8.0, 5.8, 0.92),
        (-6.4, 9.1, 1.15), (8.5, -8.3, 1.22), (8.8, -3.0, 0.92),
        (8.0, 4.9, 1.18), (7.3, 9.0, 0.95), (-10.0, 2.7, 0.78),
        (10.2, 1.2, 0.84), (-4.9, -9.6, 0.78), (4.9, 9.5, 0.82),
        (-13.0, -13.8, 0.88), (13.3, -14.2, 0.94),
        (-13.4, 13.0, 0.96), (13.0, 13.8, 0.92),
        (-5.0, 16.0, 0.80), (5.0, 16.2, 0.84),
    ]
    for tree_index, (x, y, scale) in enumerate(trees):
        height = rng.uniform(4.1, 5.8) * scale
        base = (x, y, 0.12)
        top = (x + rng.uniform(-0.15, 0.15), y, height)
        objects.append(add_cylinder("TreeTrunk_%02d" % tree_index,
                                    base, top, 0.24 * scale, bark, 0.12 * scale, vertices=10))
        for branch in range(3):
            angle = branch * (math.tau / 3.0) + rng.uniform(-0.2, 0.2)
            start = (x, y, height * rng.uniform(0.54, 0.70))
            end = (x + math.cos(angle) * 0.95 * scale,
                   y + math.sin(angle) * 0.75 * scale,
                   height * rng.uniform(0.74, 0.86))
            objects.append(add_cylinder("TreeBranch_%02d_%02d" % (tree_index, branch),
                                        start, end, 0.10 * scale, bark, 0.035 * scale, vertices=8))
        for canopy in range(5):
            angle = canopy * math.tau / 5.0
            loc = (x + math.cos(angle) * 0.74 * scale,
                   y + math.sin(angle) * 0.60 * scale,
                   height * rng.uniform(0.76, 0.97))
            radius = rng.uniform(0.70, 1.02) * scale
            objects.append(add_ico("Canopy_%02d_%02d" % (tree_index, canopy),
                                   loc, (radius, radius * 0.88, radius * 0.82),
                                   leaf_light if canopy % 2 else leaf_dark, 2))
        objects.append(add_ico("RootFlare_%02d" % tree_index,
                               (x, y, 0.24), (0.56 * scale, 0.44 * scale, 0.32),
                               bark, 1))

    # Modular natural stone language: clustered moss boulders and stepping stones.
    for rock_index in range(28):
        angle = rng.uniform(0, math.tau)
        radius = rng.uniform(4.2, 11.5)
        x = math.cos(angle) * radius
        y = math.sin(angle) * radius
        if abs(x) < 3.4:
            x += 4.2 if x >= 0 else -4.2
        size = rng.uniform(0.28, 0.95)
        rock = add_ico("MossBoulder_%02d" % rock_index, (x, y, size * 0.50),
                       (size, size * rng.uniform(0.75, 1.2), size * rng.uniform(0.65, 1.25)),
                       stone, 2)
        objects.append(rock)

    # Ancient gate ruins at the north path, deliberately composed as a recognizable landmark.
    for x in (-3.6, 3.6):
        objects.append(add_cube("AncientGate_Pillar", (x, 6.6, 2.05),
                                (0.88, 0.72, 4.1), stone_dark, 0.08))
        objects.append(add_cube("AncientGate_Cap", (x, 6.6, 4.12),
                                (1.15, 0.95, 0.32), stone, 0.06))
        objects.append(add_cube("AncientGate_BronzeInset", (x, 6.18, 2.7),
                                (0.43, 0.08, 0.92), gold, 0.035))
    objects.append(add_cube("AncientGate_Lintel", (0, 6.6, 4.15),
                             (7.8, 0.74, 0.70), stone_dark, 0.08))
    objects.append(add_torus("AncientGate_RuneRing", (0, 6.17, 3.25),
                             0.82, 0.07, gold, rotation=(math.pi / 2, 0, 0)))

    # Shrine, stepped plinth and rift crystal anchor a quest/boss discovery moment.
    objects.append(add_cube("RiftShrine_Base", (0, 1.9, 0.42), (3.8, 2.6, 0.55), stone_dark, 0.09))
    objects.append(add_cube("RiftShrine_UpperStep", (0, 1.9, 0.77), (2.8, 1.95, 0.25), stone, 0.055))
    objects.append(add_cube("RiftShrine_Altar", (0, 2.2, 1.20), (1.25, 0.78, 0.75), stone_dark, 0.045))
    objects.append(add_ico("RiftShrine_Heart", (0, 2.12, 2.10),
                            (0.30, 0.22, 0.64), rift, 2))
    objects.append(add_cylinder("RiftShrine_Spire", (0, 2.18, 1.2), (0, 2.18, 3.15),
                                0.095, gold, 0.015, vertices=8))
    for sign in (-1, 1):
        objects.append(add_cylinder("Shrine_SideCrystal",
            (sign * 0.82, 2.0, 1.1), (sign * 0.93, 2.0, 2.05),
            0.14, rift, 0.012, vertices=6))
    for index in range(8):
        angle = index * math.tau / 8
        objects.append(add_cube("Shrine_RunePaver",
            (math.cos(angle) * 2.25, 1.9 + math.sin(angle) * 1.75, 0.20),
            (0.56, 0.42, 0.16), gold if index % 2 == 0 else stone, 0.035))

    # Ancient bridge over the river narrows; rails and supports are individual geometry.
    for index in range(9):
        y = -4.8 + index * 0.62
        x = -4.6 + math.sin((y + 4.8) * 0.25) * 1.7
        objects.append(add_cube("BridgeDeck_%02d" % index, (x, y, 0.48),
                                (3.9, 0.72, 0.22), stone, 0.045))
    for sign in (-1, 1):
        for index in range(5):
            y = -4.0 + index * 1.05
            x = -4.6 + math.sin((y + 4.8) * 0.25) * 1.7 + sign * 1.75
            objects.append(add_cube("BridgePost", (x, y, 0.92),
                                    (0.16, 0.18, 0.95), stone_dark, 0.025))
        objects.append(add_cube("BridgeRail", (-4.6 + sign * 1.75, -1.9, 1.32),
                                (0.18, 6.4, 0.18), gold, 0.03))

    # Ferns, fallen logs and mooncap mushrooms build close-range visual density.
    for index in range(48):
        x = rng.uniform(-10.5, 10.5)
        y = rng.uniform(-10.5, 10.5)
        if abs(x) < 3.6 and -6.0 < y < 7.0:
            continue
        height = rng.uniform(0.28, 0.72)
        direction = rng.uniform(-0.55, 0.55)
        start = (x, y, 0.12)
        end = (x + direction, y + 0.08, height)
        objects.append(add_cylinder("FernBlade_%02d" % index,
                                    start, end, 0.055, grass, 0.006, vertices=6))
    for index in range(14):
        x = rng.uniform(-10, 10)
        y = rng.uniform(-10, 10)
        stem_height = rng.uniform(0.18, 0.32)
        objects.append(add_cylinder("MooncapStem", (x, y, 0.1),
                                    (x, y, 0.1 + stem_height), 0.045, mushroom, 0.035, vertices=8))
        objects.append(add_ico("MooncapHead", (x, y, 0.1 + stem_height),
                               (0.15, 0.15, 0.08), rift if index % 3 == 0 else mushroom, 2))

    for index in range(7):
        x = -9.5 + index * 3.0
        objects.append(add_cylinder("FallenLog", (x, -8.6, 0.5),
                                    (x + 1.8, -7.8, 0.6), 0.22, bark, 0.20, vertices=10))

    # Join the source pack for draw-call-conscious static batching; materials remain separate.
    mesh_objects = [obj for obj in objects if obj and obj.type == "MESH"]
    activate(mesh_objects[0])
    for obj in mesh_objects:
        obj.select_set(True)
    bpy.ops.object.join()
    combined = bpy.context.object
    combined.name = "EOTR_VerdantReach_Environment_LOD0"
    combined.data.name = "EOTR_VerdantReach_Environment_Mesh_LOD0"
    combined["eotr_asset_role"] = "Original composed Verdant Reach forest shrine kit"
    combined["eotr_geometry_policy"] = "Combined static meshes and retained material slots"

    outputs = []
    lod_specs = (
        ("LOD0", 1.0),
        ("LOD1", 0.58),
        ("LOD2", 0.28),
    )
    for lod_name, ratio in lod_specs:
        if lod_name == "LOD0":
            lod_obj = combined
        else:
            lod_obj = combined.copy()
            lod_obj.data = combined.data.copy()
            bpy.context.collection.objects.link(lod_obj)
            lod_obj.name = "EOTR_VerdantReach_Environment_" + lod_name
            if ratio < 1.0:
                decimate = lod_obj.modifiers.new("Mobile LOD reduction", "DECIMATE")
                decimate.ratio = ratio
                activate(lod_obj)
                bpy.ops.object.modifier_apply(modifier=decimate.name)
        outputs.append((lod_name, lod_obj))
    return outputs, terrain_collision


def export_fbx(filepath, selected, include_animation):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in selected:
        if obj and obj.name in bpy.context.scene.objects:
            obj.select_set(True)
    if not selected:
        raise RuntimeError("Refusing to export an empty selection: " + str(filepath))
    bpy.context.view_layer.objects.active = selected[0]
    args = dict(
        filepath=str(filepath),
        use_selection=True,
        object_types={"MESH", "ARMATURE", "EMPTY"},
        apply_scale_options="FBX_SCALE_ALL",
        global_scale=1.0,
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_custom_props=True,
        add_leaf_bones=False,
        path_mode="COPY",
        embed_textures=True,
        bake_anim=include_animation,
    )
    if include_animation:
        args.update(
            bake_anim_use_nla_strips=True,
            bake_anim_use_all_actions=False,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0,
            bake_anim_simplify_factor=0.0,
        )
    bpy.ops.export_scene.fbx(**args)
    if not filepath.exists() or filepath.stat().st_size < 4096:
        raise RuntimeError("FBX export is missing or unexpectedly small: " + str(filepath))


def sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def append_hero_asset(manifest, output, hero_dir, spec, asset_type):
    """Build/export one rigged hero and record the complete, inspectable asset contract."""
    form_name, object_name, base_color, aura_color, metal_color, style = spec
    rig, mesh, weapon_meshes, weapon_specs = build_hero_variant(
        form_name, object_name, base_color, aura_color, metal_color, style)
    filepath = hero_dir / (object_name + ".fbx")
    export_fbx(
        filepath,
        [rig, mesh] + weapon_meshes +
        [obj for obj in bpy.context.scene.objects
         if obj.type == "EMPTY" and obj.parent == rig],
        include_animation=True)

    clip_strips = [
        strip
        for track in rig.animation_data.nla_tracks
        for strip in track.strips
    ]
    actions = sorted({strip.name for strip in clip_strips})
    animation_curve_counts = {
        strip.name: int(strip.action.get("eotr_curve_count", 0))
        for strip in clip_strips
    }
    animation_bone_tracks = {
        strip.name: json.loads(strip.action.get("eotr_bone_tracks_json", "[]"))
        for strip in clip_strips
    }

    record = {
        "name": object_name,
        "path": str(filepath.relative_to(output)),
        "type": asset_type,
        "vertices": len(mesh.data.vertices),
        "triangles": sum(len(poly.vertices) - 2 for poly in mesh.data.polygons),
        "bones": len(rig.data.bones),
        "deforming_bones": sum(1 for bone in rig.data.bones if bone.use_deform),
        "rig_bones": sorted(bone.name for bone in rig.data.bones),
        "animation_clips": actions,
        "animation_curve_counts": animation_curve_counts,
        "animation_bone_tracks": animation_bone_tracks,
        "upper_body_animation_bones": [
            "Spine", "Chest", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand"
        ],
        "weapon_visuals": weapon_specs,
        "armor_detail_count": int(mesh.get("eotr_hero_armor_detail_count", 0)),
        "armor_detail_parts": json.loads(
            mesh.get("eotr_hero_armor_detail_parts", "[]")),
        "cloth_detail_count": int(mesh.get("eotr_hero_cloth_detail_count", 0)),
        "cloth_detail_parts": json.loads(
            mesh.get("eotr_hero_cloth_detail_parts", "[]")),
        "hair_style": str(rig.get("eotr_hair_style", "")),
        "hair_detail_count": int(rig.get("eotr_hair_detail_count", 0)),
        "hair_detail_parts": json.loads(
            rig.get("eotr_hair_detail_parts", "[]")),
        "hair_spring_bones": json.loads(
            rig.get("eotr_hair_spring_bones", "[]")),
        "sha256": sha256(filepath),
    }
    if asset_type == "skinned-character":
        record["form"] = form_name
    elif asset_type == "base-character":
        record["role"] = "base_protagonist"
    else:
        raise ValueError("Unsupported hero asset type: " + asset_type)
    manifest["assets"].append(record)
    return filepath


def main():
    args = parse_args()
    if tuple(bpy.app.version) != PINNED_BLENDER:
        raise RuntimeError(
            "Blender version mismatch. Expected %s, got %s" %
            (PINNED_BLENDER, tuple(bpy.app.version)))
    random.seed(args.seed)
    output = Path(args.output_dir).resolve()
    hero_dir = output / "characters"
    environment_dir = output / "verdant_reach"
    source_dir = (Path.cwd() / args.source_dir).resolve()
    collision_dir = environment_dir
    for folder in (hero_dir, environment_dir, collision_dir, source_dir):
        folder.mkdir(parents=True, exist_ok=True)

    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.armatures, bpy.data.actions):
        for block in list(datablocks):
            if block.users == 0:
                datablocks.remove(block)

    manifest = {
        "project": "ECHOES OF THE RIFT",
        "pipeline": "Blender -> FBX -> Godot 4.8 FBX importer -> source-derived scenes",
        "blender_version": bpy.app.version_string,
        "license": "Original procedural geometry authored for this repository; no external art assets used.",
        "units": "1 Blender unit = 1 metre; Z-up source, FBX exported Y-up for Godot",
        "assets": [],
    }

    # The base hero is generated independently and is not an unlockable form.
    base_hero_path = append_hero_asset(
        manifest, output, hero_dir, BASE_HERO_SPEC, "base-character")

    # The four transformation forms remain a separate, unchanged gameplay catalogue.
    for spec in FORM_SPECS:
        append_hero_asset(manifest, output, hero_dir, spec, "skinned-character")

    # Create a dense, authored first-region environment with three mobile geometry LODs.
    forest_lods, terrain_collision = build_forest_kit(args.seed)
    for lod_name, lod_obj in forest_lods:
        filename = "EOTR_VerdantReach_Environment_" + lod_name + ".fbx"
        filepath = environment_dir / filename
        export_fbx(filepath, [lod_obj], include_animation=False)
        manifest["assets"].append({
            "name": "EOTR_VerdantReach_Environment_" + lod_name,
            "path": str(filepath.relative_to(output)),
            "type": "static-environment",
            "lod": lod_name,
            "vertices": len(lod_obj.data.vertices),
            "triangles": sum(len(poly.vertices) - 2 for poly in lod_obj.data.polygons),
            "materials": sorted({material.name for material in lod_obj.data.materials if material}),
            "sha256": sha256(filepath),
        })

    collision_path = collision_dir / "EOTR_VerdantReach_TerrainCollision.fbx"
    export_fbx(collision_path, [terrain_collision], include_animation=False)
    manifest["assets"].append({
        "name": "EOTR_VerdantReach_TerrainCollision",
        "path": str(collision_path.relative_to(output)),
        "type": "terrain-collider",
        "vertices": len(terrain_collision.data.vertices),
        "triangles": sum(len(poly.vertices) - 2 for poly in terrain_collision.data.polygons),
        "sha256": sha256(collision_path),
    })

    # Avoid retaining Blender's editor backup next to the authoritative source scene.
    if hasattr(bpy.context.preferences.filepaths, "save_version"):
        bpy.context.preferences.filepaths.save_version = 0
    blend_path = source_dir / "EOTR_Art_Godot_Derived_Source.blend"
    backup_blend_path = source_dir / "EOTR_Art_Godot_Derived_Source.blend1"
    if backup_blend_path.exists():
        backup_blend_path.unlink()

    # Save an editable master scene; it is the source of all exported game-ready meshes.
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    manifest["source_blend"] = {
        "path": str(blend_path.relative_to(Path.cwd().resolve())),
        "size_bytes": blend_path.stat().st_size,
        "sha256": sha256(blend_path),
    }

    manifest_path = output / "EOTR_Godot_Art_Manifest.json"
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    required = [base_hero_path]
    required += [hero_dir / (item[1] + ".fbx") for item in FORM_SPECS]
    required += [environment_dir / ("EOTR_VerdantReach_Environment_" + lod + ".fbx")
                 for lod in ("LOD0", "LOD1", "LOD2")]
    required += [collision_path]
    required += [blend_path, manifest_path]
    missing = [str(path) for path in required if not path.is_file() or path.stat().st_size < 4096]
    if missing:
        raise RuntimeError("Generated art output validation failed: " + ", ".join(missing))
    if len(manifest["assets"]) != 9:
        raise RuntimeError(
            "Expected one independent rigged base protagonist, four transformation forms, "
            "three environment LODs and one terrain collider.")

    print("EOTR_BLENDER_ASSET_PIPELINE_OK")
    print("Blender:", bpy.app.version_string)
    print("Output:", output)
    for item in manifest["assets"]:
        print("%s | vertices=%s | triangles=%s | %s" % (
            item["name"], item["vertices"], item["triangles"], item["path"]))
    print("Source blend:", blend_path)
    print("Manifest:", manifest_path)


if __name__ == "__main__":
    main()
