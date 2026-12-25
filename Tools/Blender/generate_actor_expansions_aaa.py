#!/usr/bin/env python3
"""Append original rigged enemy, boss and NPC character kits to the EOTR Blender source.

Input: Tools/Blender/Generated/Source/EOTR_Region_Expansion_Source.blend
Output: 33 separately rigged enemy, boss, NPC and merchant FBX actors plus a new editable Blender source copy.
This script imports the original hero rig/mesh/action helpers and never rewrites the
original hero master or the already-exported region assets.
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
# Populated by main() after the derived Blender tools path is added to sys.path.
# Module-level helper functions resolve this shared source helper namespace.
art = None

ENEMIES = [
    ("riftling", "Riftling", (0.055, 0.08, 0.11, 1), (0.08, 0.88, 0.78, 1), (0.18, 0.36, 0.39, 1), "slender"),
    ("stalker", "Stalker", (0.10, 0.075, 0.08, 1), (0.86, 0.19, 0.11, 1), (0.31, 0.13, 0.10, 1), "predator"),
    ("brute", "Brute", (0.18, 0.12, 0.08, 1), (0.94, 0.38, 0.08, 1), (0.35, 0.28, 0.18, 1), "heavy"),
    ("ranger", "Ranger", (0.08, 0.14, 0.10, 1), (0.42, 0.78, 0.29, 1), (0.40, 0.27, 0.13, 1), "ranged"),
    ("wraith", "Wraith", (0.07, 0.065, 0.14, 1), (0.48, 0.25, 0.92, 1), (0.30, 0.33, 0.48, 1), "spectral"),
    ("arcanist", "Arcanist", (0.10, 0.10, 0.22, 1), (0.24, 0.62, 1.0, 1), (0.69, 0.78, 0.93, 1), "caster"),
    ("skyrake", "Skyrake", (0.17, 0.12, 0.08, 1), (1.0, 0.52, 0.12, 1), (0.60, 0.34, 0.17, 1), "winged"),
    ("lurker", "Lurker", (0.07, 0.12, 0.075, 1), (0.33, 0.83, 0.32, 1), (0.22, 0.31, 0.19, 1), "burrow"),
    ("elite_guard", "EliteGuard", (0.11, 0.15, 0.21, 1), (0.86, 0.23, 0.12, 1), (0.72, 0.64, 0.42, 1), "armoured"),
    ("rift_hunter", "RiftHunter", (0.09, 0.08, 0.13, 1), (0.82, 0.13, 0.66, 1), (0.48, 0.38, 0.64, 1), "corrupted"),
]

BOSSES = [
    ("boss.verdant_guardian", "VerdantGuardian", (0.16, 0.22, 0.11, 1), (0.36, 0.88, 0.28, 1), (0.55, 0.34, 0.15, 1), "colossus"),
    ("boss.ember_tyrant", "EmberTyrant", (0.22, 0.065, 0.025, 1), (1.0, 0.19, 0.025, 1), (0.72, 0.25, 0.065, 1), "infernal"),
    ("boss.frost_warden", "FrostWarden", (0.14, 0.25, 0.38, 1), (0.45, 0.83, 1.0, 1), (0.73, 0.89, 1.0, 1), "glacial"),
    ("boss.mire_oracle", "MireOracle", (0.055, 0.14, 0.105, 1), (0.31, 0.90, 0.52, 1), (0.53, 0.68, 0.32, 1), "oracle"),
    ("boss.rift_sovereign", "RiftSovereignBoss", (0.075, 0.045, 0.14, 1), (0.88, 0.14, 1.0, 1), (0.84, 0.68, 1.0, 1), "sovereign"),
]

MERCHANTS = [
    ("merchant.verdant.lina", "Lina", (0.13, 0.20, 0.105, 1), (0.38, 0.72, 0.23, 1), (0.52, 0.38, 0.18, 1), "herbalist"),
    ("merchant.ember.tarek", "Tarek", (0.23, 0.095, 0.045, 1), (0.96, 0.27, 0.045, 1), (0.61, 0.34, 0.18, 1), "blacksmith"),
    ("merchant.frost.edda", "Edda", (0.23, 0.31, 0.40, 1), (0.66, 0.88, 1.0, 1), (0.77, 0.83, 0.89, 1), "trader"),
    ("merchant.mire.nour", "Nour", (0.08, 0.19, 0.14, 1), (0.37, 0.90, 0.52, 1), (0.72, 0.57, 0.27, 1), "herbalist"),
    ("merchant.citadel.khal", "Khal", (0.12, 0.13, 0.20, 1), (0.52, 0.62, 0.88, 1), (0.73, 0.68, 0.50, 1), "blacksmith"),
]

NPCS = [
    ("npc.mira", "Mira", (0.12, 0.21, 0.30, 1), (0.35, 0.78, 0.91, 1), (0.72, 0.62, 0.38, 1), "keeper"),
    ("npc.rami", "Rami", (0.21, 0.15, 0.09, 1), (0.45, 0.65, 0.24, 1), (0.62, 0.43, 0.22, 1), "hunter"),
    ("npc.sahar", "Sahar", (0.20, 0.12, 0.24, 1), (0.65, 0.42, 0.86, 1), (0.84, 0.72, 0.46, 1), "scholar"),
    ("npc.nabil", "Nabil", (0.13, 0.18, 0.22, 1), (0.27, 0.66, 0.80, 1), (0.58, 0.43, 0.23, 1), "cartographer"),
    ("npc.ember.marek", "Marek", (0.23, 0.095, 0.045, 1), (0.96, 0.27, 0.045, 1), (0.61, 0.34, 0.18, 1), "blacksmith"),
    ("npc.frost.eira", "Eira", (0.16, 0.25, 0.38, 1), (0.50, 0.85, 1.0, 1), (0.77, 0.85, 0.94, 1), "watcher"),
    ("npc.mire.salim", "Salim", (0.075, 0.15, 0.12, 1), (0.35, 0.72, 0.43, 1), (0.49, 0.36, 0.20, 1), "ferryman"),
    ("npc.citadel.veyra", "Veyra", (0.12, 0.09, 0.20, 1), (0.75, 0.38, 0.95, 1), (0.82, 0.72, 0.50, 1), "keeper"),
    ("npc.verdant.alen", "Alen", (0.13, 0.20, 0.105, 1), (0.38, 0.72, 0.23, 1), (0.52, 0.38, 0.18, 1), "herbalist"),
    ("npc.ember.baran", "Baran", (0.26, 0.13, 0.07, 1), (0.90, 0.41, 0.14, 1), (0.58, 0.34, 0.20, 1), "potter"),
    ("npc.frost.helia", "Helia", (0.23, 0.31, 0.40, 1), (0.66, 0.88, 1.0, 1), (0.77, 0.83, 0.89, 1), "weaver"),
    ("npc.mire.sada", "Sada", (0.08, 0.19, 0.14, 1), (0.37, 0.90, 0.52, 1), (0.72, 0.57, 0.27, 1), "lantern"),
    ("npc.citadel.orin", "Orin", (0.12, 0.13, 0.20, 1), (0.52, 0.62, 0.88, 1), (0.73, 0.68, 0.50, 1), "scribe"),
]


def parse_args():
    raw = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", default="Assets/EchoesOfTheRift/Art/Generated/Actors")
    parser.add_argument("--source-dir", default="Tools/Blender/Generated/Source")
    parser.add_argument("--seed", type=int, default=261216)
    return parser.parse_args(raw)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def isolated_collection(name):
    collection = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(collection)
    return collection


def move_to_collection(obj, collection):
    for owner in list(obj.users_collection):
        owner.objects.unlink(obj)
    collection.objects.link(obj)
    return obj


def material(name, color, metallic=0.0, roughness=0.62, emission=None, strength=0.0):
    return art.make_material(name, color, metallic, roughness, emission, strength)


def sphere(parts, collection, name, location, scale, mat, bone, segments=20, rings=12):
    obj = art.add_sphere(name, location, scale, mat, bone, segments, rings)
    move_to_collection(obj, collection)
    parts.append(obj)
    return obj


def ico(parts, collection, name, location, scale, mat, bone, subdivisions=2):
    obj = art.add_ico(name, location, scale, mat, subdivisions, bone)
    move_to_collection(obj, collection)
    parts.append(obj)
    return obj


def cube(parts, collection, name, location, scale, mat, bone, bevel=0.035):
    obj = art.add_cube(name, location, scale, mat, bevel, bone)
    move_to_collection(obj, collection)
    parts.append(obj)
    return obj


def cylinder(parts, collection, name, start, end, radius, mat, bone, top=None, vertices=12):
    obj = art.add_cylinder(name, start, end, radius, mat, top, bone, vertices)
    move_to_collection(obj, collection)
    parts.append(obj)
    return obj


def torus(parts, collection, name, location, major, minor, mat, bone, rotation=None):
    obj = art.add_torus(name, location, major, minor, mat, bone, rotation)
    move_to_collection(obj, collection)
    parts.append(obj)
    return obj


def create_membrane(parts, collection, name, vertices, faces, mat, bone):
    mesh_data = bpy.data.meshes.new(name + "_Mesh")
    mesh_data.from_pydata(vertices, [], faces)
    mesh_data.update()
    obj = bpy.data.objects.new(name, mesh_data)
    collection.objects.link(obj)
    obj.data.materials.append(mat)
    art.weight_to_bone(obj, bone)
    parts.append(obj)
    return obj


def make_material_set(prefix, base, accent, metal):
    body = material(prefix + "_Skin", base, .08, .70)
    armour = material(prefix + "_Armour", metal, .70, .34)
    dark = material(prefix + "_Dark", (max(.015, base[0]*.32), max(.015, base[1]*.32), max(.015, base[2]*.32), 1), .44, .52)
    energy = material(prefix + "_Energy", accent, .38, .23, accent, 1.55)
    trim = material(prefix + "_Trim", (min(1, metal[0]*1.13), min(1, metal[1]*1.13), min(1, metal[2]*1.13), 1), .82, .28)
    cloth = material(prefix + "_Cloth", (min(1, base[0]*1.45), min(1, base[1]*1.42), min(1, base[2]*1.38), 1), .02, .88)
    return body, armour, dark, energy, trim, cloth


def pose_idle(rig):
    art.add_action(rig, "Idle", [
        (1, {"Spine": (1,0,0), "Chest": (-1,0,0), "LeftUpperArm": (0,0,-2), "RightUpperArm": (0,0,2)}),
        (13, {"Spine": (-1,0,0), "Chest": (1,0,0), "LeftUpperArm": (0,0,2), "RightUpperArm": (0,0,-2)}),
        (25, {"Spine": (1,0,0), "Chest": (-1,0,0), "LeftUpperArm": (0,0,-2), "RightUpperArm": (0,0,2)})], cyclic=True)



def add_actor_facial_rig(rig, height):
    """Add independently animated face controls to every generated actor rig."""
    art.activate(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    bones = rig.data.edit_bones
    head = bones.get("Head")
    if head is None:
        bpy.ops.object.mode_set(mode="OBJECT")
        raise RuntimeError("Actor rig is missing its Head bone.")

    face_bones = {
        "Jaw": ((0, -.095, 2.025 * height), (0, -.16, 2.105 * height)),
        "Eye_L": ((-.073, -.145, 2.17 * height), (-.073, -.19, 2.18 * height)),
        "Eye_R": ((.073, -.145, 2.17 * height), (.073, -.19, 2.18 * height)),
        "Brow_L": ((-.105, -.13, 2.22 * height), (-.105, -.18, 2.25 * height)),
        "Brow_R": ((.105, -.13, 2.22 * height), (.105, -.18, 2.25 * height)),
        "Eyelid_L": ((-.073, -.14, 2.19 * height), (-.073, -.185, 2.205 * height)),
        "Eyelid_R": ((.073, -.14, 2.19 * height), (.073, -.185, 2.205 * height)),
    }
    for name, (head_point, tail_point) in face_bones.items():
        existing = bones.get(name)
        if existing is not None:
            bones.remove(existing)
        bone = bones.new(name)
        bone.head = head_point
        bone.tail = tail_point
        bone.parent = head
        bone.use_deform = True
        bone.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")


def create_actor_facial_actions(rig):
    """Export real facial bone tracks rather than clip-name-only placeholders."""
    art.add_action(rig, "Facial_Blink", [
        (1, {"Eyelid_L": (0, 0, 0), "Eyelid_R": (0, 0, 0)}),
        (2, {"Eyelid_L": (0, 0, -72), "Eyelid_R": (0, 0, 72)}),
        (4, {"Eyelid_L": (0, 0, 0), "Eyelid_R": (0, 0, 0)})
    ])
    art.add_action(rig, "Facial_Anger", [
        (1, {"Brow_L": (0, 0, 0), "Brow_R": (0, 0, 0)}),
        (5, {"Brow_L": (0, 0, -18), "Brow_R": (0, 0, 18),
             "Jaw": (0, 0, 3)}),
        (10, {"Brow_L": (0, 0, 0), "Brow_R": (0, 0, 0),
              "Jaw": (0, 0, 0)})
    ])
    art.add_action(rig, "Facial_Surprise", [
        (1, {"Brow_L": (0, 0, 0), "Brow_R": (0, 0, 0),
             "Jaw": (0, 0, 0)}),
        (5, {"Brow_L": (0, 0, 16), "Brow_R": (0, 0, -16),
             "Jaw": (0, 0, -22),
             "Eyelid_L": (0, 0, 8), "Eyelid_R": (0, 0, -8)}),
        (11, {"Brow_L": (0, 0, 0), "Brow_R": (0, 0, 0),
              "Jaw": (0, 0, 0),
              "Eyelid_L": (0, 0, 0), "Eyelid_R": (0, 0, 0)})
    ])


def create_actor_actions(rig, family, flying=False):
    neutral = {}
    pose_idle(rig)
    create_actor_facial_actions(rig)
    art.add_action(rig, "Walk", [
        (1, {"LeftUpperArm":(0,0,-20),"RightUpperArm":(0,0,20),"LeftUpperLeg":(0,0,23),"RightUpperLeg":(0,0,-23)}),
        (7, neutral),
        (13, {"LeftUpperArm":(0,0,20),"RightUpperArm":(0,0,-20),"LeftUpperLeg":(0,0,-23),"RightUpperLeg":(0,0,23)}),
        (19, neutral),
        (25, {"LeftUpperArm":(0,0,-20),"RightUpperArm":(0,0,20),"LeftUpperLeg":(0,0,23),"RightUpperLeg":(0,0,-23)})], cyclic=True)
    art.add_action(rig, "Run", [
        (1, {"Spine":(7,0,0),"LeftUpperArm":(0,0,-38),"RightUpperArm":(0,0,38),"LeftUpperLeg":(0,0,42),"RightUpperLeg":(0,0,-42)}),
        (7, {"Spine":(7,0,0),"LeftUpperArm":(0,0,28),"RightUpperArm":(0,0,-28),"LeftUpperLeg":(0,0,-34),"RightUpperLeg":(0,0,34)}),
        (13, {"Spine":(7,0,0),"LeftUpperArm":(0,0,38),"RightUpperArm":(0,0,-38),"LeftUpperLeg":(0,0,-42),"RightUpperLeg":(0,0,42)}),
        (19, {"Spine":(7,0,0),"LeftUpperArm":(0,0,-28),"RightUpperArm":(0,0,28),"LeftUpperLeg":(0,0,34),"RightUpperLeg":(0,0,-34)}),
        (25, {"Spine":(7,0,0),"LeftUpperArm":(0,0,-38),"RightUpperArm":(0,0,38),"LeftUpperLeg":(0,0,42),"RightUpperLeg":(0,0,-42)})], cyclic=True)

    if family in ("npc", "merchant"):
        art.add_action(rig, "Talk", [
            (1, {"Spine":(4,0,0),"RightUpperArm":(-20,0,-12),"RightLowerArm":(-14,0,0),"Jaw":(0,0,0)}),
            (8, {"Spine":(-2,0,0),"RightUpperArm":(-36,0,-24),"RightLowerArm":(-32,0,6),"Jaw":(0,0,-9)}),
            (16, {"Spine":(4,0,0),"RightUpperArm":(-20,0,-12),"RightLowerArm":(-14,0,0),"Jaw":(0,0,0)})], cyclic=True)
        art.add_action(rig, "Work", [
            (1, {"Spine":(18,0,0),"RightUpperArm":(-36,0,-18),"LeftUpperArm":(-25,0,18)}),
            (8, {"Spine":(9,0,0),"RightUpperArm":(-62,0,-6),"LeftUpperArm":(-42,0,12)}),
            (16, {"Spine":(18,0,0),"RightUpperArm":(-36,0,-18),"LeftUpperArm":(-25,0,18)})], cyclic=True)
        art.add_action(rig, "Interact", [
            (1, {"Spine":(8,0,0),"RightUpperArm":(-28,0,-30),"RightLowerArm":(-35,0,5)}),
            (8, {"Spine":(17,0,0),"RightUpperArm":(-48,0,-20),"RightLowerArm":(-20,0,8)}),
            (15, neutral)])
        art.add_action(rig, "Victory", [(1, {"RightUpperArm":(-24,0,35)}),(9,{"RightUpperArm":(-78,0,22)}),(18,neutral)])
        art.add_action(rig, "Defeat", [(1,neutral),(10,{"Hips":(36,0,0),"Spine":(24,0,0)}),(18,{"Hips":(52,0,0),"Spine":(36,0,0)})])
        if family == "merchant":
            art.add_action(rig, "Trade", [
                (1, {"Spine":(4,0,0),"RightUpperArm":(-24,0,-25),"RightLowerArm":(-25,0,6)}),
                (8, {"Spine":(7,0,0),"RightUpperArm":(-43,0,-12),"RightLowerArm":(-38,0,10)}),
                (16, {"Spine":(4,0,0),"RightUpperArm":(-24,0,-25),"RightLowerArm":(-25,0,6)})], cyclic=True)
            art.add_action(rig, "Present_Goods", [
                (1, {"Spine":(5,0,0),"LeftUpperArm":(-18,0,25)}),
                (8, {"Spine":(-4,0,0),"LeftUpperArm":(-70,0,12),"LeftLowerArm":(-34,0,8)}),
                (16, {"Spine":(5,0,0),"LeftUpperArm":(-18,0,25)})])
            art.add_action(rig, "Restock", [
                (1, {"Spine":(15,0,0),"RightUpperArm":(-32,0,-18),"LeftUpperArm":(-22,0,18)}),
                (9, {"Spine":(8,0,0),"RightUpperArm":(-56,0,-8),"LeftUpperArm":(-46,0,8)}),
                (17, {"Spine":(15,0,0),"RightUpperArm":(-32,0,-18),"LeftUpperArm":(-22,0,18)})], cyclic=True)
        return

    art.add_action(rig, "Attack_Light", [
        (1, {"Chest":(0,-10,0),"RightUpperArm":(8,-15,18),"RightLowerArm":(-6,0,12)}),
        (6, {"Chest":(0,16,0),"RightUpperArm":(-18,10,-62),"RightLowerArm":(-20,0,-24)}),
        (12, neutral)])
    art.add_action(rig, "Attack_Heavy", [
        (1, {"Chest":(-8,-14,0),"RightUpperArm":(25,-12,48),"RightLowerArm":(-20,0,20)}),
        (8, {"Chest":(15,20,0),"RightUpperArm":(-32,15,-78),"RightLowerArm":(-12,0,-16)}),
        (16, neutral)])
    art.add_action(rig, "Dodge", [(1,{"Spine":(18,0,0),"Hips":(-12,0,0)}),(6,{"Spine":(28,0,0),"Hips":(-18,0,0)}),(13,neutral)])
    art.add_action(rig, "Block", [(1,{"Hips":(-7,0,0),"Spine":(-8,0,0),"LeftUpperArm":(-42,0,-38),"RightUpperArm":(-42,0,38)}),(16,{"Hips":(-7,0,0),"Spine":(-8,0,0),"LeftUpperArm":(-42,0,-38),"RightUpperArm":(-42,0,38)})],cyclic=True)
    art.add_action(rig, "Parry", [(1,{"Spine":(-7,-8,0),"RightUpperArm":(-42,-18,-30)}),(5,{"Spine":(5,20,0),"RightUpperArm":(-10,18,-76)}),(11,neutral)])
    art.add_action(rig, "HitReact", [(1,{"Spine":(-20,0,0),"Chest":(-12,0,0)}),(6,{"Spine":(-10,0,0),"Chest":(-6,0,0)}),(12,neutral)])
    art.add_action(rig, "Jump", [(1,{"Spine":(-4,0,0)}),(5,{"Hips":(-14,0,0),"Spine":(8,0,0),"LeftUpperLeg":(28,0,-6),"RightUpperLeg":(28,0,6)}),(12,{"Hips":(-8,0,0),"Spine":(4,0,0)})])
    art.add_action(rig, "Fall", [(1,{"Spine":(18,0,0)}),(8,{"Spine":(24,0,0),"LeftUpperArm":(-30,0,-54),"RightUpperArm":(-30,0,54)})],cyclic=True)
    art.add_action(rig, "Land", [(1,{"Hips":(-22,0,0),"Spine":(16,0,0)}),(7,{"Hips":(-8,0,0),"Spine":(5,0,0)}),(13,neutral)])
    art.add_action(rig, "Interact", [(1,{"Spine":(8,0,0),"RightUpperArm":(-28,0,-30)}),(7,{"Spine":(20,0,0),"RightUpperArm":(-52,0,-22)}),(15,neutral)])
    art.add_action(rig, "Cast", [(1,{"Spine":(-7,0,0),"LeftUpperArm":(-34,0,-46),"RightUpperArm":(-34,0,46)}),(7,{"Spine":(4,0,0),"LeftUpperArm":(-72,0,-24),"RightUpperArm":(-72,0,24)}),(15,neutral)])
    art.add_action(rig, "Victory", [(1,{"Spine":(-5,0,0)}),(7,{"LeftUpperArm":(-82,0,-22),"RightUpperArm":(-82,0,22)}),(20,neutral)])
    art.add_action(rig, "Defeat", [(1,{"Hips":(-8,0,0),"Spine":(12,0,0)}),(9,{"Hips":(38,0,0),"Spine":(30,0,0)}),(18,{"Hips":(62,0,0),"Spine":(40,0,0)})])

    if family == "boss":
        art.add_action(rig, "Boss_Sweep", [(1,{"Chest":(-18,-20,0),"RightUpperArm":(24,0,48)}),(10,{"Chest":(22,26,0),"RightUpperArm":(-35,0,-88),"LeftUpperArm":(-24,0,36)}),(18,neutral)])
        art.add_action(rig, "Boss_Shockwave", [(1,{"Hips":(-14,0,0),"Chest":(-20,0,0),"LeftUpperArm":(-42,0,-35),"RightUpperArm":(-42,0,35)}),(10,{"Hips":(20,0,0),"Chest":(28,0,0),"LeftUpperArm":(26,0,-72),"RightUpperArm":(26,0,72)}),(18,neutral)])
        art.add_action(rig, "Boss_RiftProjectile", [(1,{"Chest":(-12,0,0),"LeftUpperArm":(-30,0,-45),"RightUpperArm":(-30,0,45)}),(10,{"Chest":(8,0,0),"LeftUpperArm":(-65,0,-15),"RightUpperArm":(-65,0,15)}),(18,neutral)])


def add_actor_artistic_finish(
    parts, collection, name, family, archetype, style, height, chest_scale,
    armour, dark, energy, trim, cloth
):
    """Add a second hand-authored finish pass to clothes, armour and signature silhouettes."""
    start = len(parts)

    # Shared couture pass: raised collar, crossing leather harness, layered belt,
    # engraved bracer rails and boot piping. Each piece is skinned to the body
    # region that actually carries it rather than left as a static decoration.
    torus(parts, collection, name + "_RaisedCollar", (0, -.015, 1.93 * height),
          .125, .018, trim, "Chest")
    cylinder(parts, collection, name + "_HarnessStrap_L",
             (-.245 * chest_scale, -.225, 1.86 * height),
             (.245 * chest_scale, -.225, 1.19 * height),
             .026, dark, "Chest", .018, 10)
    cylinder(parts, collection, name + "_HarnessEdge_L",
             (-.245 * chest_scale, -.249, 1.86 * height),
             (.245 * chest_scale, -.249, 1.19 * height),
             .008, trim, "Chest", .006, 8)
    cube(parts, collection, name + "_LayeredBelt_Upper",
         (0, -.185, 1.075 * height), (.49, .045, .095), dark, "Hips", .024)
    cube(parts, collection, name + "_LayeredBelt_Lower",
         (0, -.204, 1.015 * height), (.43, .035, .052), trim, "Hips", .016)
    for side, sign in (("L", -1), ("R", 1)):
        sphere(parts, collection, name + "_BeltRivet_" + side,
               (sign * .19, -.232, 1.075 * height), (.021, .012, .021),
               energy, "Hips", 10, 8)
        cube(parts, collection, name + "_HipPouch_" + side,
             (sign * .285, -.11, 1.04 * height), (.115, .13, .14),
             dark, "Hips", .028)
        cube(parts, collection, name + "_PouchFlap_" + side,
             (sign * .285, -.183, 1.09 * height), (.12, .025, .055),
             cloth, "Hips", .014)
        cylinder(parts, collection, name + "_WristCuff_" + side,
                 (sign * .625 * chest_scale, -.01, 1.29 * height),
                 (sign * .655 * chest_scale, -.01, 1.22 * height),
                 .092, trim, "LeftLowerArm" if sign < 0 else "RightLowerArm",
                 .061, 12)
        cylinder(parts, collection, name + "_BootTopRail_" + side,
                 (sign * .15, -.02, .27 * height),
                 (sign * .15, -.02, .34 * height),
                 .096, trim, "LeftLowerLeg" if sign < 0 else "RightLowerLeg",
                 .064, 12)

    # Combat rigs receive layered lamellar ribs and articulated fastening rows.
    if family in ("enemy", "boss"):
        for side, sign in (("L", -1), ("R", 1)):
            for index in range(3):
                z = (1.55 + index * .105) * height
                cube(parts, collection, name + "_LamellarRib_" + side + "_" + str(index),
                     (sign * (.205 + index * .012), -.257, z),
                     (.095, .026, .047), armour,
                     "Chest", .014)
                sphere(parts, collection, name + "_LamellarPin_" + side + "_" + str(index),
                       (sign * (.205 + index * .012), -.275, z),
                       (.012, .009, .012), trim, "Chest", 8, 6)
        # A split skirt guards the thighs without hiding the legs or their joints.
        for side, sign in (("L", -1), ("R", 1)):
            create_membrane(
                parts, collection, name + "_CombatTasset_" + side,
                [
                    (sign * .08, -.17, 1.01 * height),
                    (sign * .29, -.16, 1.02 * height),
                    (sign * .34, -.18, .68 * height),
                    (sign * .13, -.19, .62 * height),
                ],
                [(0, 1, 2), (0, 2, 3)], cloth, "Hips"
            )

        # Add a second fitted-metal pass so every combat rig carries more than
        # a palette-only base shell: bevel rails, elbow caps, articulated shin
        # guards, boot toe plates and lower breastplate fasteners.
        for side, sign in (("L", -1), ("R", 1)):
            arm_bone = "LeftLowerArm" if sign < 0 else "RightLowerArm"
            leg_bone = "LeftLowerLeg" if sign < 0 else "RightLowerLeg"
            shoulder_bone = "LeftShoulder" if sign < 0 else "RightShoulder"
            cube(parts, collection, name + "_BracerRib_" + side,
                 (sign * .58, -.118, 1.34 * height), (.10, .022, .035),
                 trim, arm_bone, .012)
            sphere(parts, collection, name + "_ElbowCap_" + side,
                   (sign * .51, -.095, 1.48 * height), (.075, .024, .07),
                   armour, arm_bone, 12, 8)
            sphere(parts, collection, name + "_KneeEdgeRivet_" + side,
                   (sign * .15, -.18, .64 * height), (.022, .012, .022),
                   trim, leg_bone, 10, 8)
            cylinder(parts, collection, name + "_ShinRail_" + side,
                     (sign * .15, -.13, .39 * height),
                     (sign * .15, -.13, .25 * height),
                     .014, trim, leg_bone, .009, 8)
            cube(parts, collection, name + "_BootToeGuard_" + side,
                 (sign * .15, -.245, .12 * height), (.19, .035, .075),
                 armour, "LeftFoot" if sign < 0 else "RightFoot", .018)
            cylinder(parts, collection, name + "_ShoulderEdgeTrim_" + side,
                     (sign * .29, -.16, 1.84 * height),
                     (sign * .46, -.13, 1.77 * height),
                     .017, trim, shoulder_bone, .010, 8)
            sphere(parts, collection, name + "_LowerBreastplatePin_" + side,
                   (sign * .16, -.275, 1.49 * height), (.018, .012, .018),
                   energy, "Chest", 10, 8)
            cube(parts, collection, name + "_BackSpinePlate_" + side,
                 (sign * .08, .205, 1.63 * height), (.06, .025, .15),
                 armour, "Chest", .016)

    # Civilian and merchant silhouettes use a tailored split coat, visible seam
    # piping, a stitched hem and individual tools/pouches rather than armour-only
    # colour swaps. The panels follow the torso bone and remain mobile-friendly.
    if family in ("npc", "merchant"):
        create_membrane(
            parts, collection, name + "_Tailcoat_Left",
            [
                (-.18, .16, 1.82 * height), (-.015, .19, 1.78 * height),
                (-.16, .25, .48 * height), (-.42, .27, .60 * height),
            ],
            [(0, 1, 2), (0, 2, 3)], cloth, "Chest"
        )
        create_membrane(
            parts, collection, name + "_Tailcoat_Right",
            [
                (.015, .19, 1.78 * height), (.18, .16, 1.82 * height),
                (.42, .27, .60 * height), (.16, .25, .48 * height),
            ],
            [(0, 1, 2), (0, 2, 3)], cloth, "Chest"
        )
        for side, sign in (("L", -1), ("R", 1)):
            cylinder(parts, collection, name + "_CoatSeam_" + side,
                     (sign * .18, .115, 1.76 * height),
                     (sign * .29, .245, .58 * height),
                     .009, trim, "Chest", .006, 8)
            sphere(parts, collection, name + "_CoatButton_" + side,
                   (sign * .075, -.244, (1.52 - (0 if side == "L" else .16)) * height),
                   (.022, .012, .022), trim, "Chest", 10, 8)
        cube(parts, collection, name + "_TailoredShoulderMantle",
             (0, .04, 1.84 * height), (.62, .25, .105), dark, "Chest", .035)
        torus(parts, collection, name + "_ProfessionMedallion",
              (0, -.265, 1.69 * height), .075, .012, energy, "Chest",
              (math.pi / 2, 0, 0))

        # The civilian coat receives a full tailored finish on both sides:
        # hem piping, cuff fasteners, pocket flaps, shoulder cords and boot buckles.
        for side, sign in (("L", -1), ("R", 1)):
            arm_bone = "LeftLowerArm" if sign < 0 else "RightLowerArm"
            foot_bone = "LeftFoot" if sign < 0 else "RightFoot"
            shoulder_bone = "LeftShoulder" if sign < 0 else "RightShoulder"
            cylinder(parts, collection, name + "_CoatHemPiping_" + side,
                     (sign * .15, .266, .56 * height),
                     (sign * .39, .27, .59 * height),
                     .009, trim, "Chest", .006, 8)
            sphere(parts, collection, name + "_CuffRivet_" + side,
                   (sign * .64, -.145, 1.24 * height), (.018, .012, .018),
                   energy, arm_bone, 10, 8)
            cube(parts, collection, name + "_BootBuckle_" + side,
                 (sign * .15, -.233, .19 * height), (.075, .022, .045),
                 trim, foot_bone, .012)
            cube(parts, collection, name + "_PocketFlap_" + side,
                 (sign * .285, -.205, 1.075 * height), (.13, .024, .055),
                 cloth, "Hips", .012)
            cylinder(parts, collection, name + "_ShoulderCord_" + side,
                     (sign * .24, .115, 1.88 * height),
                     (sign * .38, .13, 1.74 * height),
                     .012, trim, shoulder_bone, .008, 8)

        # Profession-specific props reinforce silhouettes and communicate role
        # at distance: herb bundles, scroll cases, a smith's hammer, a weaver's
        # spindle, a ferryman's rope or a lantern keeper's lamp.
        role = style.lower()
        if role == "herbalist":
            for index in range(5):
                x = -.28 + index * .07
                sphere(parts, collection, name + "_HerbBundle_" + str(index),
                       (x, .205, 1.12 * height + (index % 2) * .06),
                       (.035, .035, .09), energy if index % 2 == 0 else cloth,
                       "Hips", 10, 8)
        elif role in ("scribe", "cartographer", "scholar"):
            cube(parts, collection, name + "_ArchiveSatchel",
                 (0, .245, 1.42 * height), (.28, .16, .37),
                 dark, "Chest", .035)
            for index in range(3):
                cube(parts, collection, name + "_ScrollCase_" + str(index),
                     (-.07 + index * .07, .335, 1.45 * height),
                     (.035, .035, .30), trim, "Chest", .012)
        elif role in ("blacksmith", "potter"):
            cylinder(parts, collection, name + "_CraftHammerHandle",
                     (.29, -.08, 1.14 * height), (.29, -.08, 1.43 * height),
                     .025, dark, "RightHand", .018, 8)
            cube(parts, collection, name + "_CraftHammerHead",
                 (.29, -.08, 1.45 * height), (.16, .10, .075),
                 trim, "RightHand", .025)
        elif role == "weaver":
            cylinder(parts, collection, name + "_WeaverSpindle",
                     (.31, .10, .95 * height), (.31, .10, 1.37 * height),
                     .027, trim, "RightHand", .018, 8)
            for index in range(4):
                torus(parts, collection, name + "_SpindleThread_" + str(index),
                      (.31, .10, .98 * height + index * .085),
                      .045, .009, energy, "RightHand")
        elif role == "ferryman":
            torus(parts, collection, name + "_RopeCoil",
                  (-.31, .19, 1.16 * height), .12, .018, trim, "Hips")
            torus(parts, collection, name + "_RopeCoilInner",
                  (-.31, .19, 1.16 * height), .075, .012, dark, "Hips")
        elif role == "lantern":
            cube(parts, collection, name + "_LanternHousing",
                 (.29, -.11, 1.51 * height), (.13, .12, .18),
                 dark, "RightHand", .025)
            sphere(parts, collection, name + "_LanternCore",
                   (.29, -.18, 1.51 * height), (.055, .018, .075),
                   energy, "RightHand", 12, 8)
            torus(parts, collection, name + "_LanternCage",
                  (.29, -.11, 1.51 * height), .105, .012, trim,
                  "RightHand", (math.pi / 2, 0, 0))
        elif role == "hunter":
            cube(parts, collection, name + "_HunterQuiver",
                 (0, .255, 1.52 * height), (.17, .12, .38),
                 dark, "Chest", .025)
            for index in range(4):
                cylinder(parts, collection, name + "_HunterArrow_" + str(index),
                         (-.09 + index * .06, .27, 1.62 * height),
                         (-.09 + index * .06, .27, 2.02 * height),
                         .009, trim, "Chest", .006, 6)
        elif role == "watcher":
            cylinder(parts, collection, name + "_WatcherSpyglass",
                     (.27, -.07, 1.46 * height), (.27, -.07, 1.70 * height),
                     .035, trim, "RightHand", .026, 10)
            torus(parts, collection, name + "_WatcherLensRim",
                  (.27, -.07, 1.70 * height), .045, .009, energy, "RightHand")
            cube(parts, collection, name + "_WatcherBadge",
                 (0, -.255, 1.69 * height), (.13, .025, .16),
                 trim, "Chest", .018)
        elif role == "keeper":
            torus(parts, collection, name + "_KeeperKeyRing",
                  (-.22, -.13, 1.10 * height), .075, .012, trim, "Hips")
            for index in range(3):
                cylinder(parts, collection, name + "_KeeperKey_" + str(index),
                         (-.22 + index * .03, -.14, 1.06 * height),
                         (-.22 + index * .03, -.14, .96 * height),
                         .009, energy, "Hips", .006, 6)
        elif role == "trader":
            cylinder(parts, collection, name + "_TradeScalePost",
                     (-.28, -.06, 1.12 * height), (-.28, -.06, 1.52 * height),
                     .018, trim, "RightHand", .012, 8)
            cylinder(parts, collection, name + "_TradeScaleBeam",
                     (-.43, -.06, 1.48 * height), (-.13, -.06, 1.48 * height),
                     .016, energy, "RightHand", .010, 8)
            for side, sign in (("L", -1), ("R", 1)):
                torus(parts, collection, name + "_TradeScalePan_" + side,
                      (-.28 + sign * .20, -.06, 1.36 * height),
                      .055, .009, trim, "RightHand")
            cube(parts, collection, name + "_TradeLedger",
                 (-.24, .22, 1.35 * height), (.23, .06, .30),
                 dark, "Chest", .025)

    # Every boss gets a distinct ornamental silhouette, not the same generic
    # halo with a different palette.
    if family == "boss":
        key = archetype.lower()
        if "verdant_guardian" in key:
            for sign in (-1, 1):
                cylinder(parts, collection, name + "_VerdantAntlerBase_" + str(sign),
                         (sign * .10, .02, 2.27), (sign * .17, .06, 2.63),
                         .075, trim, "Head", .008, 9)
                cylinder(parts, collection, name + "_VerdantAntlerBranch_" + str(sign),
                         (sign * .17, .06, 2.52), (sign * .33, .08, 2.74),
                         .042, energy, "Head", .006, 8)
                for index in range(3):
                    ico(parts, collection, name + "_VerdantShoulderLeaf_" + str(sign) + "_" + str(index),
                        (sign * (.40 + index * .07), .04, 1.86 + index * .075),
                        (.095, .035, .13), energy, "LeftShoulder" if sign < 0 else "RightShoulder", 1)
            torus(parts, collection, name + "_VerdantRootCrown",
                  (0, .03, 2.31), .28, .024, trim, "Head")
        elif "ember_tyrant" in key:
            for index in range(5):
                z = 1.43 + index * .105
                cylinder(parts, collection, name + "_FurnaceVent_" + str(index),
                         (-.23, -.28, z), (.23, -.28, z),
                         .018, energy, "Chest", .012, 8)
            for sign in (-1, 1):
                for index in range(3):
                    cylinder(parts, collection, name + "_MagmaSpine_" + str(sign) + "_" + str(index),
                             (sign * (.30 + index * .04), .13, 1.79 + index * .10),
                             (sign * (.48 + index * .07), .17, 2.05 + index * .12),
                             .052 - index * .008, trim if index == 0 else energy, "Chest", .006, 8)
            torus(parts, collection, name + "_InfernalChestRim",
                  (0, -.285, 1.64), .32, .025, energy, "Chest", (math.pi / 2, 0, 0))
        elif "frost_warden" in key:
            for sign in (-1, 1):
                for index in range(4):
                    ico(parts, collection, name + "_GlacierCrownShard_" + str(sign) + "_" + str(index),
                        (sign * (.12 + index * .065), .02, 2.33 + index * .075),
                        (.055, .05, .16), energy if index % 2 == 0 else trim, "Head", 2)
                    ico(parts, collection, name + "_GlacierShoulderShard_" + str(sign) + "_" + str(index),
                        (sign * (.39 + index * .065), .10, 1.82 + index * .07),
                        (.07, .06, .14), energy, "LeftShoulder" if sign < 0 else "RightShoulder", 2)
            torus(parts, collection, name + "_GlacialNeckCirclet",
                  (0, .02, 1.96), .19, .022, trim, "Chest")
        elif "mire_oracle" in key:
            for sign in (-1, 1):
                cylinder(parts, collection, name + "_OracleMaskHorn_" + str(sign),
                         (sign * .14, -.18, 2.17), (sign * .30, -.19, 2.47),
                         .055, trim, "Head", .008, 8)
                for index in range(4):
                    sphere(parts, collection, name + "_OracleMaskScale_" + str(sign) + "_" + str(index),
                           (sign * (.13 + index * .035), -.208, 2.13 - index * .045),
                           (.045, .018, .035), armour, "Head", 10, 8)
            for index in range(3):
                torus(parts, collection, name + "_MireTalisman_" + str(index),
                      (0, .22, 1.38 + index * .15), .19 - index * .025,
                      .012, energy, "Chest", (math.pi / 2, 0, 0))
        elif "rift_sovereign" in key:
            for sign in (-1, 1):
                for index in range(4):
                    cylinder(parts, collection, name + "_VoidCrownSpire_" + str(sign) + "_" + str(index),
                             (sign * (.08 + index * .07), .02, 2.28),
                             (sign * (.15 + index * .12), .04, 2.65 + index * .04),
                             .043, energy if index % 2 == 0 else trim, "Head", .004, 8)
                create_membrane(
                    parts, collection, name + "_VoidMantleWing_" + str(sign),
                    [
                        (sign * .28, .20, 1.78), (sign * .92, .23, 2.36),
                        (sign * 1.38, .27, 1.92), (sign * .72, .25, 1.48),
                    ],
                    [(0, 1, 2), (0, 2, 3)], cloth, "Chest"
                )
            torus(parts, collection, name + "_SovereignHaloOuter",
                  (0, .25, 2.20), .68, .025, energy, "Chest", (math.pi / 2, 0, 0))
            torus(parts, collection, name + "_SovereignHaloInner",
                  (0, .25, 2.20), .51, .016, trim, "Chest", (math.pi / 2, 0, 0))

    return len(parts) - start


def create_actor_collection_actor(name, family, archetype, palette, style, seed):
    rng = random.Random(seed)
    collection = isolated_collection("EOTR_" + name)
    base, accent, metal = palette
    body, armour, dark, energy, trim, cloth = make_material_set(name, base, accent, metal)
    # Anatomical silhouette shares the original 20-bone rig but uses unique sculptural proportions.
    width = 0.24
    height = 1.0
    chest_scale = 1.0
    if style in ("heavy", "armoured", "colossus", "infernal", "glacial", "sovereign"):
        width = 0.35
        chest_scale = 1.28
    if style in ("slender", "spectral", "caster", "oracle"):
        width = 0.20
        chest_scale = .88
    if style in ("burrow", "predator"):
        height = .82
        chest_scale = .86

    parts = []
    rig = art.create_armature("EOTR_" + name)
    add_actor_facial_rig(rig, height)
    move_to_collection(rig, collection)

    sphere(parts, collection, name+"_Pelvis", (0,0,.99), (.23*chest_scale,.17,.17), body, "Hips")
    sphere(parts, collection, name+"_Abdomen", (0,0,1.31*height), (.25*chest_scale,.18,.27*height), body, "Spine")
    sphere(parts, collection, name+"_Torso", (0,0,1.64*height), (.36*chest_scale,.22,.30*height), body, "Chest")
    cube(parts, collection, name+"_Breastplate", (0,-.20,1.64*height), (.50*chest_scale,.08,.32*height), armour, "Chest", .055)
    cube(parts, collection, name+"_Breastplate_Inset", (0,-.248,1.64*height), (.23,.035,.18*height), dark, "Chest", .022)
    sphere(parts, collection, name+"_HeartCore", (0,-.276,1.64*height), (.075,.035,.075), energy, "Chest", 16, 10)
    torus(parts, collection, name+"_HeartRing", (0,-.28,1.64*height), .115, .013, trim, "Chest", (math.pi/2,0,0))
    cylinder(parts, collection, name+"_Neck", (0,0,1.83*height), (0,0,2.04*height), .09, body, "Neck", .075, 10)
    sphere(parts, collection, name+"_Head", (0,0,2.17*height), (.19,.17,.23*height), body, "Head", 24, 16)
    sphere(parts, collection, name+"_JawGuard", (0,-.07,2.05*height), (.16,.12,.075), armour, "Jaw")

    # Production face: articulated sclera/iris/pupil layers, brow plates, nose,
    # mouth and cheek structure. The face follows dedicated bones for gaze,
    # blink, expression and dialogue gestures after Godot FBX import.
    eye_ivory = material(name + "_EyeIvory", (.78, .84, .78, 1), .02, .24)
    eye_glint = material(name + "_EyeGlint", (.98, .98, .92, 1), .08, .16,
                         (.62, .78, .92, 1), .22)
    mouth_dark = material(name + "_MouthCavity", (.018, .012, .019, 1), .02, .72)
    lip_trim = material(name + "_LipTrim",
                        (min(1, base[0] * 1.24 + .08),
                         min(1, base[1] * 1.18 + .06),
                         min(1, base[2] * 1.16 + .05), 1), .04, .58)
    sphere(parts, collection, name+"_Jaw", (0,-.075,2.055*height),
           (.145,.105,.075), body, "Jaw", 20, 12)
    ico(parts, collection, name+"_NoseBridge", (0,-.165,2.125*height),
        (.035,.035,.075), body, "Head", 1)
    sphere(parts, collection, name+"_NoseTip", (0,-.195,2.105*height),
           (.047,.031,.034), trim, "Head", 16, 10)
    sphere(parts, collection, name+"_MouthCavity", (0,-.166,2.055*height),
           (.061,.018,.022), mouth_dark, "Jaw", 16, 8)
    sphere(parts, collection, name+"_UpperLip", (0,-.181,2.066*height),
           (.061,.012,.010), lip_trim, "Head", 16, 8)
    sphere(parts, collection, name+"_LowerLip", (0,-.181,2.039*height),
           (.057,.012,.009), lip_trim, "Jaw", 16, 8)
    for side, sign in (("L",-1),("R",1)):
        eye_x = sign * .073
        sphere(parts, collection, name+"_EyeSocket_"+side,
               (eye_x,-.164,2.18*height), (.054,.026,.044),
               dark, "Head", 16, 10)
        sphere(parts, collection, name+"_EyeSclera_"+side,
               (eye_x,-.179,2.18*height), (.041,.022,.031),
               eye_ivory, "Eye_"+side, 18, 12)
        sphere(parts, collection, name+"_EyeIris_"+side,
               (eye_x,-.198,2.18*height), (.021,.011,.022),
               energy, "Eye_"+side, 16, 10)
        sphere(parts, collection, name+"_EyePupil_"+side,
               (eye_x,-.207,2.18*height), (.009,.006,.014),
               dark, "Eye_"+side, 12, 8)
        sphere(parts, collection, name+"_EyeCatchlight_"+side,
               (eye_x-.006,-.213,2.19*height), (.005,.003,.006),
               eye_glint, "Eye_"+side, 8, 6)
        sphere(parts, collection, name+"_UpperEyelid_"+side,
               (eye_x,-.184,2.207*height), (.049,.015,.013),
               body, "Eyelid_"+side, 16, 8)
        cylinder(parts, collection, name+"_BrowRidge_"+side,
                 (eye_x-sign*.052,-.168,2.235*height),
                 (eye_x+sign*.052,-.168,2.245*height),
                 .023, trim, "Brow_"+side, .014, 8)
        ico(parts, collection, name+"_CheekPlate_"+side,
            (sign*.132,-.151,2.095*height), (.054,.025,.057),
            armour, "Head", 1)
        sphere(parts, collection, name+"_TempleInlay_"+side,
               (sign*.158,-.115,2.205*height), (.018,.018,.045),
               energy, "Head", 12, 8)

    # Fine armour construction: bevelled chest seams, fasteners, layered
    # shoulder shells and bracer/knee rivets. Every part is weighted to its
    # controlling bone and uses the actor's own metal/trim palette.
    for side, sign in (("L",-1),("R",1)):
        sphere(parts, collection, name+"_ChestRivet_"+side,
               (sign*.205,-.258,1.79*height), (.024,.014,.024),
               trim, "Chest", 12, 8)
        cube(parts, collection, name+"_ChestSeam_"+side,
             (sign*.255,-.252,1.64*height), (.018,.016,.245*height),
             trim, "Chest", .008)
        sphere(parts, collection, name+"_ShoulderFastener_"+side,
               (sign*.405,-.145,1.82*height), (.035,.022,.035),
               energy, "LeftShoulder" if sign<0 else "RightShoulder", 12, 8)
        sphere(parts, collection, name+"_BracerRivet_"+side,
               (sign*.625,-.105,1.36*height), (.022,.016,.022),
               trim, "LeftLowerArm" if sign<0 else "RightLowerArm", 12, 8)
        sphere(parts, collection, name+"_KneeFastener_"+side,
               (sign*.15,-.174,.585*height), (.027,.017,.027),
               trim, "LeftLowerLeg" if sign<0 else "RightLowerLeg", 12, 8)
        cube(parts, collection, name+"_GreaveInlay_"+side,
             (sign*.15,-.112,.355*height), (.018,.018,.16*height),
             energy, "LeftLowerLeg" if sign<0 else "RightLowerLeg", .008)

    cube(parts, collection, name+"_BeltBuckle",
         (0,-.174,1.075*height), (.13,.035,.105),
         trim, "Hips", .018)
    ico(parts, collection, name+"_BuckleCore",
        (0,-.198,1.075*height), (.035,.012,.035),
        energy, "Hips", 1)

    # Style-specific hair/crest treatment gives residents readable silhouettes.
    if family in ("npc", "merchant"):
        if style in ("scholar","scribe","keeper","watcher"):
            for side, sign in (("L",-1),("R",1)):
                sphere(parts, collection, name+"_SideLock_"+side,
                       (sign*.16,.005,2.20*height), (.075,.125,.20*height),
                       dark, "Head", 16, 10)
            torus(parts, collection, name+"_Circlet",
                  (0,-.005,2.30*height), .18, .012, trim, "Head")
        elif style in ("hunter","ferryman","blacksmith","potter"):
            for braid in (-1,1):
                cylinder(parts, collection, name+"_BraidedLock_"+str(braid),
                         (braid*.13,.06,2.29*height),
                         (braid*.18,.12,1.88*height),
                         .038, dark, "Head", .023, 8)
        else:
            ico(parts, collection, name+"_HairCrest",
                (0,-.055,2.35*height), (.19,.13,.085),
                trim, "Head", 2)


    # Layered shoulder/arm segments, forearm guards and hand/claw silhouettes.
    for side, sign in (("Left",-1),("Right",1)):
        shoulder=(sign*.34*chest_scale,0,1.76*height)
        elbow=(sign*.51*chest_scale,0,1.48*height)
        wrist=(sign*.63*chest_scale,0,1.20*height)
        hand=(sign*.72*chest_scale,-.02,1.18*height)
        sphere(parts,collection,name+"_ShoulderJoint_"+side,shoulder,(.12,.12,.13),body,side+"Shoulder")
        cylinder(parts,collection,name+"_UpperArm_"+side,shoulder,elbow,.09,body,side+"UpperArm",.072)
        cylinder(parts,collection,name+"_Forearm_"+side,elbow,wrist,.074,body,side+"LowerArm",.056)
        sphere(parts,collection,name+"_Elbow_"+side,elbow,(.077,.077,.077),dark,side+"LowerArm")
        sphere(parts,collection,name+"_Hand_"+side,hand,(.086,.068,.09),body,side+"Hand")
        cylinder(parts,collection,name+"_ShoulderPlate_"+side,
                 (sign*.27*chest_scale,0,1.84*height),(sign*.49*chest_scale,0,1.76*height),
                 .16 if style in ("heavy","armoured","colossus") else .12,armour,side+"Shoulder",.065)
        cylinder(parts,collection,name+"_ForearmGuard_"+side,
                 (sign*.53*chest_scale,-.01,1.45*height),(sign*.66*chest_scale,-.01,1.22*height),
                 .108,armour,side+"LowerArm",.061)
        for finger in range(3):
            sphere(parts,collection,name+"_Claw_"+side+str(finger),
                   (sign*(.70+finger*.024)*chest_scale,-.072,1.12*height),
                   (.026,.045,.062),dark,side+"Hand",12,8)

    # Articulated legs, kneecaps, greaves and feet.
    for side,sign in (("Left",-1),("Right",1)):
        hip=(sign*.14,0,.98*height)
        knee=(sign*.15,0,.56*height)
        ankle=(sign*.15,0,.18*height)
        sphere(parts,collection,name+"_Hip_"+side,hip,(.14,.14,.15),body,"Hips")
        cylinder(parts,collection,name+"_Thigh_"+side,hip,knee,.12,body,side+"UpperLeg",.09)
        cylinder(parts,collection,name+"_Shin_"+side,knee,ankle,.085,body,side+"LowerLeg",.064)
        sphere(parts,collection,name+"_Knee_"+side,knee,(.10,.10,.095),dark,side+"LowerLeg")
        cube(parts,collection,name+"_KneeGuard_"+side,(sign*.15,-.09,.57*height),(.19,.15,.15),armour,side+"LowerLeg",.03)
        cylinder(parts,collection,name+"_Greave_"+side,(sign*.15,-.02,.47*height),(sign*.15,-.02,.22*height),
                 .105,armour,side+"LowerLeg",.067)
        sphere(parts,collection,name+"_Boot_"+side,(sign*.15,-.10,.13*height),(.13,.22,.12),dark,side+"Foot")

    # Signature additions create different silhouettes instead of palette-only variants.
    if style in ("predator","slender","corrupted","colossus","infernal","sovereign"):
        for sign in (-1,1):
            horn_height=2.55 if family!="boss" else 2.82
            cylinder(parts,collection,name+"_Horn_"+str(sign),
                     (sign*.09,0,2.29*height),(sign*.30,0,horn_height),
                     .075 if family=="boss" else .05,trim,"Head",.006,8)
    if style in ("heavy","armoured","colossus","infernal","glacial"):
        for sign in (-1,1):
            cube(parts,collection,name+"_ShoulderShell_"+str(sign),
                 (sign*.39,-.01,1.80*height),(.34,.30,.23),armour,
                 "LeftShoulder" if sign<0 else "RightShoulder",.055)
    if style in ("ranged","hunter","cartographer"):
        # Visible quiver on the back and articulated weapon/bow prop.
        cube(parts,collection,name+"_Quiver",(0,.22,1.56*height),(.19,.20,.46),dark,"Chest",.04)
        for idx in range(3):
            cylinder(parts,collection,name+"_Arrow_"+str(idx),
                     (-.06+idx*.06,.24,1.66*height),(-.06+idx*.06,.24,2.10*height),
                     .012,trim,"Chest",.008,6)
    if style in ("caster","oracle","scholar","scribe"):
        cylinder(parts,collection,name+"_Staff",( -.58,-.02,.12),(-.58,-.02,2.35),.035,trim,
                 "LeftHand",.025,10)
        ico(parts,collection,name+"_StaffCrystal",(-.58,-.02,2.34),(.13,.13,.18),energy,"LeftHand",2)
        torus(parts,collection,name+"_SpellOrbit",(-.58,-.02,2.30),.19,.015,energy,"LeftHand",(math.pi/2,0,0))
    if style in ("winged","spectral","sovereign"):
        # Multi-segment feathers/membranes attach to the chest and read clearly in silhouette.
        for sign in (-1,1):
            cylinder(parts,collection,name+"_WingBone_"+str(sign),
                     (sign*.28,.12,1.75),(sign*.95,.22,2.25),.085,armour,"Chest",.018,8)
            cylinder(parts,collection,name+"_WingTip_"+str(sign),
                     (sign*.95,.22,2.25),(sign*1.55,.26,2.02),.038,trim,"Chest",.008,7)
            create_membrane(parts,collection,name+"_WingMembrane_"+str(sign),
                [(sign*.32,.13,1.72),(sign*.96,.22,2.26),(sign*1.56,.26,2.02),(sign*.80,.24,1.55)],
                [(0,1,2,3)],cloth,"Chest")
    if style in ("burrow","predator","oracle","ferryman"):
        # Layered trailing mantle/fin, independent from the leg animation.
        for index in range(3):
            cube(parts,collection,name+"_MantleLayer_"+str(index),
                 (0,.20+.045*index,1.16*height-index*.19),
                 (.46-.07*index,.075,.46-.06*index),cloth,"Chest",.05)
    if style in ("blacksmith","potter"):
        cube(parts,collection,name+"_Apron",(0,-.22,1.16*height),(.40,.045,.43),cloth,"Hips",.025)
        for idx in range(3):
            sphere(parts,collection,name+"_Tool_"+str(idx),
                   (-.13+idx*.13,-.27,1.20*height),(.035,.025,.07),trim,"Hips",12,8)
    if family=="boss":
        # Boss-only crown, shoulder spikes and aura rings; no primitive capsule stand-in.
        for sign in (-1,1):
            cylinder(parts,collection,name+"_BossSpine_"+str(sign),
                     (sign*.28,.16,1.76),(sign*.58,.30,2.48),
                     .09,energy,"Chest",.008,8)
        torus(parts,collection,name+"_BossHalo",(0,.18,2.18),.49,.032,energy,"Chest",(math.pi/2,0,0))
        torus(parts,collection,name+"_BossWaistSeal",(0,.05,1.10),.34,.024,trim,"Hips")
        for idx in range(5):
            z=1.30+idx*.15
            ico(parts,collection,name+"_BossRune_"+str(idx),
                (0,-.29,z),(.045,.025,.045),energy,"Chest",1)
    if family in ("npc", "merchant"):
        sphere(parts,collection,name+"_Hair",(0,.015,2.34*height),(.20,.18,.105),dark,"Head")
        cube(parts,collection,name+"_Belt",(0,-.02,1.06*height),(.45,.28,.07),trim,"Hips",.02)
        if style in ("keeper","watcher","scribe"):
            torus(parts,collection,name+"_Insignia",(0,-.255,1.66*height),.13,.016,energy,"Chest",(math.pi/2,0,0))
        if style in ("herbalist","weaver","lantern"):
            torus(parts,collection,name+"_SatchelStrap",(0,-.025,1.35*height),.17,.022,trim,"Chest",(0,math.pi/2,0))
        if style in ("blacksmith","potter"):
            cube(parts,collection,name+"_WorkApron",(0,-.22,1.16*height),(.43,.045,.42),cloth,"Hips",.025)
    # Combat actors receive visible weapons; civilians carry tools, satchels or lanterns.
    if family not in ("npc", "merchant"):
        cylinder(parts,collection,name+"_WeaponGrip",(.72,-.02,1.18),(.75,-.02,1.38),.032,dark,"RightHand",.03,8)
        cylinder(parts,collection,name+"_WeaponGuard",(.65,-.02,1.38),(.85,-.02,1.38),.025,trim,"RightHand",.025,8)
        if style in ("ranged","hunter"):
            cylinder(parts,collection,name+"_BowUpper",(.76,-.03,1.38),(.92,-.03,1.78),.032,trim,"RightHand",.008,8)
            cylinder(parts,collection,name+"_BowLower",(.76,-.03,1.38),(.58,-.03,1.03),.032,trim,"RightHand",.008,8)
        else:
            cylinder(parts,collection,name+"_Blade",(.75,-.02,1.38),(.79,-.02,1.94),.068,armour,"RightHand",.008,8)
            cylinder(parts,collection,name+"_BladeEnergy",(.785,-.08,1.43),(.81,-.08,1.88),.011,energy,"RightHand",.002,6)
    elif style in ("scholar","scribe","watcher","ferryman"):
        cylinder(parts,collection,name+"_WalkingStaff",(.72,-.02,.24),(.72,-.02,1.78),.038,trim,"RightHand",.025,8)
        ico(parts,collection,name+"_StaffCharm",(.72,-.02,1.84),(.09,.09,.12),energy,"RightHand",2)
    elif style in ("lantern",):
        cylinder(parts,collection,name+"_LanternHandle",(.72,-.02,1.10),(.72,-.02,1.48),.025,trim,"RightHand",.025,8)
        ico(parts,collection,name+"_Lantern",(.72,-.02,1.58),(.12,.12,.17),energy,"RightHand",2)
    else:
        cube(parts,collection,name+"_HandTool",(.72,-.04,1.38),(.12,.08,.34),trim,"RightHand",.025)

    artisan_detail_count = add_actor_artistic_finish(
        parts, collection, name, family, archetype, style, height, chest_scale,
        armour, dark, energy, trim, cloth
    )
    mesh=art.join_skinned_parts(parts,rig,"EOTR_"+name+"_SkinnedMesh")
    mesh["eotr_artistic_detail_count"] = artisan_detail_count
    art.add_socket(rig,"WeaponSocket_R","RightHand")
    art.add_socket(rig,"BackSocket","Chest")
    create_actor_actions(rig,family)
    rig["eotr_asset_role"]=family
    rig["eotr_actor_id"]=archetype
    rig["eotr_unique_style"]=style
    mesh["eotr_weighted_skin"]=True
    mesh["eotr_artistic_finish_version"]=2
    return rig,mesh,collection


def export_actor(actor_id, display, family, palette, style, output_dir, seed, records):
    filename_id=actor_id.replace(".","_")
    name=f"EOTR_{family.title()}_{filename_id}"
    rig,mesh,collection=create_actor_collection_actor(name,family,actor_id,palette,style,seed)
    folder=output_dir / {"enemy":"Enemies","boss":"Bosses","npc":"NPCs","merchant":"Merchants"}[family]
    folder.mkdir(parents=True,exist_ok=True)
    path=folder/(name+".fbx")
    selected=[rig,mesh]+[obj for obj in bpy.context.scene.objects if obj.type=="EMPTY" and obj.parent==rig]
    art.export_fbx(path,selected,include_animation=True)
    clips=sorted({strip.name for track in rig.animation_data.nla_tracks for strip in track.strips})
    required_face_bones={"Jaw","Eye_L","Eye_R","Brow_L","Brow_R","Eyelid_L","Eyelid_R"}
    actual_face_bones=set(rig.data.bones.keys())
    required_face_clips={"Facial_Blink","Facial_Anger","Facial_Surprise"}
    if not required_face_bones.issubset(actual_face_bones):
        raise RuntimeError(f"Actor facial rig is incomplete: {actor_id}: {sorted(required_face_bones-actual_face_bones)}")
    if not required_face_clips.issubset(set(clips)):
        raise RuntimeError(f"Actor facial animation set is incomplete: {actor_id}: {sorted(required_face_clips-set(clips))}")
    if family in ("npc","merchant") and "Talk" not in clips:
        raise RuntimeError(f"Actor dialogue animation is missing: {actor_id}")
    record={
        "id":actor_id,"name":name,"display":display,"family":family,
        "path":str(path.relative_to(output_dir)),
        "vertices":len(mesh.data.vertices),
        "triangles":sum(len(poly.vertices)-2 for poly in mesh.data.polygons),
        "artistic_detail_count":int(mesh.get("eotr_artistic_detail_count",0)),
        "artistic_finish_version":int(mesh.get("eotr_artistic_finish_version",0)),
        "bones":len(rig.data.bones),
        "deforming_bones":sum(1 for bone in rig.data.bones if bone.use_deform),
        "clips":clips,"facial_bones":sorted(required_face_bones),
        "facial_clips":sorted(required_face_clips),
        "style":style,"sha256":sha256(path)
    }
    minimum_details = {"enemy": 35, "boss": 48, "npc": 30, "merchant": 30}[family]
    rig["eotr_artistic_detail_count"] = record["artistic_detail_count"]
    rig["eotr_artistic_finish_version"] = record["artistic_finish_version"]
    if (record["vertices"] < 900 or record["triangles"] < 1400 or
            record["bones"] < 27 or record["artistic_finish_version"] < 2 or
            record["artistic_detail_count"] < minimum_details):
        raise RuntimeError(
            f"Actor asset failed final artistic geometry/rig/detail minimums: "
            f"minimumDetails={minimum_details}; {record}")
    records.append(record)
    print(f"EOTR_ACTOR_BUILT {family}:{actor_id} vertices={record['vertices']} clips={len(clips)}")
    return rig,mesh,collection


def main():
    args=parse_args()
    if tuple(bpy.app.version)!=PINNED_BLENDER:
        raise RuntimeError(f"Expected Blender {PINNED_BLENDER}, got {tuple(bpy.app.version)}")
    root=Path.cwd().resolve()
    current=Path(bpy.data.filepath).resolve()
    if current.name!="EOTR_Region_Expansion_Source.blend" or not current.is_file():
        raise RuntimeError("Run this expansion from the region-expanded Blender source, never an empty scene.")
    sys.path.insert(0,str((root/"Tools/Blender").resolve()))
    global art
    import generate_eotr_assets as art

    rng=random.Random(args.seed)
    output=(root/args.output_dir).resolve()
    source_dir=(root/args.source_dir).resolve()
    output.mkdir(parents=True,exist_ok=True)
    source_dir.mkdir(parents=True,exist_ok=True)
    records=[]

    for index,(actor_id,display,base,accent,metal,style) in enumerate(ENEMIES):
        export_actor(actor_id,display,"enemy",(base,accent,metal),style,output,args.seed+index,records)
    for index,(actor_id,display,base,accent,metal,style) in enumerate(BOSSES):
        export_actor(actor_id,display,"boss",(base,accent,metal),style,output,args.seed+100+index,records)
    for index,(actor_id,display,base,accent,metal,style) in enumerate(NPCS):
        export_actor(actor_id,display,"npc",(base,accent,metal),style,output,args.seed+200+index,records)
    for index,(actor_id,display,base,accent,metal,style) in enumerate(MERCHANTS):
        export_actor(actor_id,display,"merchant",(base,accent,metal),style,output,args.seed+300+index,records)

    source_blend=source_dir/"EOTR_Actor_Expansion_Source.blend"
    if hasattr(bpy.context.preferences.filepaths,"save_version"):
        bpy.context.preferences.filepaths.save_version=0
    backup=Path(str(source_blend)+".blend1")
    if backup.exists(): backup.unlink()
    bpy.ops.wm.save_as_mainfile(filepath=str(source_blend))

    manifest={
        "project":"ECHOES OF THE RIFT",
        "pipeline":"Existing Blender region source -> rigged actors -> FBX -> Godot 4.8",
        "blender_version":bpy.app.version_string,
        "source_region_master":"Tools/Blender/Generated/Source/EOTR_Region_Expansion_Source.blend",
        "source_region_master_modified":False,
        "license":"Original procedural rigged character geometry authored for this repository.",
        "counts":{"enemies":len(ENEMIES),"bosses":len(BOSSES),"npcs":len(NPCS),"merchants":len(MERCHANTS)},
        "actors":records,
        "source_blend":{
            "path":"Tools/Blender/Generated/Source/EOTR_Actor_Expansion_Source.blend",
            "size_bytes":source_blend.stat().st_size,
            "sha256":sha256(source_blend)
        }
    }
    manifest_path=output/"EOTR_Actor_Expansion_Manifest.json"
    manifest_path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")

    expected=len(ENEMIES)+len(BOSSES)+len(NPCS)+len(MERCHANTS)
    if len(records)!=expected:
        raise RuntimeError(f"Expected {expected} original actor exports, got {len(records)}.")
    for item in records:
        path=output/item["path"]
        if not path.is_file() or path.stat().st_size<4096 or sha256(path)!=item["sha256"]:
            raise RuntimeError("Actor FBX failed integrity validation: "+str(path))
    if source_blend.stat().st_size<4096:
        raise RuntimeError("Actor expansion Blender source failed size verification.")
    print("EOTR_ACTOR_EXPANSION_OK")
    print("Enemy models:",len(ENEMIES))
    print("Boss models:",len(BOSSES))
    print("NPC models:",len(NPCS))
    print("Merchant models:",len(MERCHANTS))
    print("Total rigged actor FBX:",len(records))
    print("Actor Blender source:",source_blend)
    print("Manifest:",manifest_path)


if __name__=="__main__":
    main()
