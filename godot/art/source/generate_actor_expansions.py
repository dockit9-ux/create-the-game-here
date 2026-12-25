#!/usr/bin/env python3
"""Append original rigged enemy, boss and NPC character kits to the EOTR Blender source.

Input: godot/art/source/EOTR_Region_Expansion_Source.blend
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
import bmesh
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
    parser.add_argument("--output-dir", default="godot/art")
    parser.add_argument("--source-dir", default="godot/art/source")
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
    # Longer three-second idle cycle gives the face time to breathe and blink
    # naturally without an exaggerated one-second repeated eye closure.
    art.add_action(rig, "Idle", [
        (1, {"Spine": (1,0,0), "Chest": (-1,0,0),
             "LeftUpperArm": (0,0,-2), "RightUpperArm": (0,0,2),
             "Jaw": (0,0,0), "Eyelid_L": (0,0,0), "Eyelid_R": (0,0,0)}),
        (24, {"Spine": (-1,0,0), "Chest": (1,0,0),
              "LeftUpperArm": (0,0,2), "RightUpperArm": (0,0,-2)}),
        (35, {"Spine": (1,0,0), "Chest": (-1,0,0),
              "LeftUpperArm": (0,0,-2), "RightUpperArm": (0,0,2),
              "Eyelid_L": (0,0,0), "Eyelid_R": (0,0,0)}),
        (37, {"Eyelid_L": (25,0,0), "Eyelid_R": (25,0,0)}),
        (39, {"Eyelid_L": (0,0,0), "Eyelid_R": (0,0,0)}),
        (48, {"Spine": (-1,0,0), "Chest": (1,0,0),
              "LeftUpperArm": (0,0,2), "RightUpperArm": (0,0,-2)}),
        (70, {"Spine": (1,0,0), "Chest": (-1,0,0),
              "LeftUpperArm": (0,0,-2), "RightUpperArm": (0,0,2)}),
        (72, {"Spine": (1,0,0), "Chest": (-1,0,0),
              "LeftUpperArm": (0,0,-2), "RightUpperArm": (0,0,2),
              "Eyelid_L": (0,0,0), "Eyelid_R": (0,0,0)})], cyclic=True)


def add_facial_expression_actions(rig):
    # Shared face-control actions are exported with each NPC, merchant, enemy and
    # boss. Dialogue uses Talk directly; the other clips are available to story
    # moments, boss phases and emotional dialogue beats.
    art.add_action(rig, "Facial_Blink", [
        (1, {"Eyelid_L": (0,0,0), "Eyelid_R": (0,0,0)}),
        (3, {"Eyelid_L": (25,0,0), "Eyelid_R": (25,0,0)}),
        (5, {"Eyelid_L": (0,0,0), "Eyelid_R": (0,0,0)})])
    art.add_action(rig, "Facial_Anger", [
        (1, {"Brow_L": (0,0,0), "Brow_R": (0,0,0), "Jaw": (0,0,0)}),
        (6, {"Brow_L": (0,0,13), "Brow_R": (0,0,-13), "Jaw": (4,0,0)}),
        (12, {"Brow_L": (0,0,0), "Brow_R": (0,0,0), "Jaw": (0,0,0)})])
    art.add_action(rig, "Facial_Concerned", [
        (1, {"Brow_L": (0,0,0), "Brow_R": (0,0,0), "Jaw": (0,0,0)}),
        (7, {"Brow_L": (0,0,-8), "Brow_R": (0,0,8), "Head": (2,0,0)}),
        (14, {"Brow_L": (0,0,0), "Brow_R": (0,0,0), "Head": (0,0,0)})])
    art.add_action(rig, "Facial_Surprise", [
        (1, {"Jaw": (0,0,0), "Brow_L": (0,0,0), "Brow_R": (0,0,0)}),
        (6, {"Jaw": (18,0,0), "Brow_L": (0,0,-9), "Brow_R": (0,0,9)}),
        (12, {"Jaw": (0,0,0), "Brow_L": (0,0,0), "Brow_R": (0,0,0)})])


def create_actor_actions(rig, family, flying=False):
    neutral = {}
    pose_idle(rig)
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

    add_facial_expression_actions(rig)

    if family in ("npc", "merchant"):
        art.add_action(rig, "Talk", [
            (1, {"Spine":(4,0,0),"RightUpperArm":(-20,0,-12),"RightLowerArm":(-14,0,0),
                 "Jaw":(0,0,0),"Brow_L":(0,0,-1),"Brow_R":(0,0,1)}),
            (5, {"Spine":(-2,0,0),"RightUpperArm":(-36,0,-24),"RightLowerArm":(-32,0,6),
                 "Jaw":(12,0,0),"Head":(1.5,0,0),
                 "Brow_L":(-1.5,0,-2),"Brow_R":(-1.5,0,2)}),
            (9, {"Spine":(1,0,0),"RightUpperArm":(-26,0,-18),"RightLowerArm":(-22,0,4),
                 "Jaw":(3,0,0),"Head":(0,0,0)}),
            (13, {"Spine":(4,0,0),"RightUpperArm":(-20,0,-12),"RightLowerArm":(-14,0,0),
                  "Jaw":(9,0,0),"Brow_L":(1,0,-1),"Brow_R":(1,0,1)}),
            (17, {"Spine":(4,0,0),"RightUpperArm":(-20,0,-12),"RightLowerArm":(-14,0,0),
                  "Jaw":(0,0,0),"Brow_L":(0,0,-1),"Brow_R":(0,0,1)})], cyclic=True)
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
        # Phase-transition performance combines the full-body attack with a readable
        # angry facial beat so the boss face is animated during the actual gameplay event.
        art.add_action(rig, "Boss_Shockwave", [
            (1, {"Hips":(-14,0,0),"Chest":(-20,0,0),
                 "LeftUpperArm":(-42,0,-35),"RightUpperArm":(-42,0,35),
                 "Jaw":(0,0,0),"Brow_L":(0,0,0),"Brow_R":(0,0,0)}),
            (10, {"Hips":(20,0,0),"Chest":(28,0,0),
                  "LeftUpperArm":(26,0,-72),"RightUpperArm":(26,0,72),
                  "Jaw":(15,0,0),"Brow_L":(0,0,16),"Brow_R":(0,0,-16)}),
            (18, neutral)])
        art.add_action(rig, "Boss_RiftProjectile", [
            (1, {"Chest":(-12,0,0),"LeftUpperArm":(-30,0,-45),
                 "RightUpperArm":(-30,0,45),
                 "Jaw":(0,0,0),"Brow_L":(0,0,0),"Brow_R":(0,0,0)}),
            (10, {"Chest":(8,0,0),"LeftUpperArm":(-65,0,-15),
                  "RightUpperArm":(-65,0,15),
                  "Jaw":(12,0,0),"Brow_L":(0,0,12),"Brow_R":(0,0,-12)}),
            (18, neutral)])
        art.add_action(rig, "Boss_Enrage", [
            (1, {"Chest":(-5,0,0),"Jaw":(0,0,0),"Brow_L":(0,0,0),"Brow_R":(0,0,0)}),
            (8, {"Chest":(12,0,0),"Jaw":(15,0,0),"Brow_L":(0,0,16),"Brow_R":(0,0,-16)}),
            (16, {"Chest":(0,0,0),"Jaw":(0,0,0),"Brow_L":(0,0,0),"Brow_R":(0,0,0)})])


def add_actor_surface_detail_layer(
    parts, collection, name, family, style, height, chest_scale,
    armour, dark, energy, trim, cloth
):
    """Append mobile-bounded, bone-weighted finish details to every rigged actor."""
    start_count = len(parts)

    # Shared production finish: inset breastplate edging, rivets, articulated
    # arm cuffs, knee/greave marks, belt fastenings and boot guards. Every piece
    # is parented to an existing deform bone by the Blender source helpers.
    cube(parts, collection, name+"_Finish_ChestLowerRim",
         (0, -.258, 1.475*height), (.39*chest_scale, .026, .038*height),
         trim, "Chest", .012)
    cube(parts, collection, name+"_Finish_ChestSpineInlay",
         (0, -.263, 1.66*height), (.045, .024, .235*height),
         dark, "Chest", .012)
    for side, sign in (("L", -1), ("R", 1)):
        ico(parts, collection, name+"_Finish_ChestRivet_"+side,
            (sign*.205*chest_scale, -.265, 1.77*height),
            (.034, .022, .034), trim, "Chest", 1)
        ico(parts, collection, name+"_Finish_ChestLowerRivet_"+side,
            (sign*.16*chest_scale, -.263, 1.49*height),
            (.024, .018, .024), energy, "Chest", 1)
        cube(parts, collection, name+"_Finish_ShoulderEdge_"+side,
             (sign*.405*chest_scale, -.115, 1.86*height),
             (.16, .026, .045), trim,
             "LeftShoulder" if sign < 0 else "RightShoulder", .012)
        ico(parts, collection, name+"_Finish_ShoulderBolt_"+side,
            (sign*.425*chest_scale, -.14, 1.84*height),
            (.035, .025, .035), energy,
            "LeftShoulder" if sign < 0 else "RightShoulder", 1)
        cylinder(parts, collection, name+"_Finish_ForearmCuff_"+side,
                 (sign*.615*chest_scale, -.01, 1.275*height),
                 (sign*.645*chest_scale, -.01, 1.235*height),
                 .086, trim, side+"LowerArm", .078, 10)
        cube(parts, collection, name+"_Finish_ForearmStripe_"+side,
             (sign*.584*chest_scale, -.069, 1.395*height),
             (.062, .024, .11), dark, side+"LowerArm", .012)
        ico(parts, collection, name+"_Finish_KneeRivet_"+side,
            (sign*.15, -.169, .57*height),
            (.032, .018, .032), trim, side+"LowerLeg", 1)
        cube(parts, collection, name+"_Finish_GreaveSpine_"+side,
             (sign*.15, -.091, .34*height),
             (.035, .024, .16*height), energy, side+"LowerLeg", .01)
        cube(parts, collection, name+"_Finish_BootToeStripe_"+side,
             (sign*.15, -.222, .165*height),
             (.16, .028, .035), trim, side+"Foot", .01)
        # Two separate belt pouches give NPCs and combat actors a readable
        # utility silhouette; their fasteners use the Hips bone.
        cube(parts, collection, name+"_Finish_BeltPouch_"+side,
             (sign*.255, -.155, 1.075*height),
             (.12, .065, .15), dark, "Hips", .018)
        cube(parts, collection, name+"_Finish_BeltPouchFlap_"+side,
             (sign*.255, -.194, 1.105*height),
             (.115, .018, .055), trim, "Hips", .01)

    torus(parts, collection, name+"_Finish_BeltSeal",
          (0, -.184, 1.075*height), .082, .012, energy,
          "Hips", (math.pi/2, 0, 0))
    ico(parts, collection, name+"_Finish_BeltSealCore",
        (0, -.198, 1.075*height), (.035, .018, .035), trim, "Hips", 1)

    # A compact collar fastener gives the head/torso transition a deliberate
    # silhouette without changing the existing skeleton or facial controls.
    torus(parts, collection, name+"_Finish_CollarRing",
          (0, -.012, 1.91*height), .105, .014, trim, "Neck",
          (math.pi/2, 0, 0))
    ico(parts, collection, name+"_Finish_ThroatGem",
        (0, -.105, 1.90*height), (.034, .022, .05), energy, "Neck", 1)

    if family == "boss":
        # Boss finish is visibly ceremonial and larger, not another generic
        # plate: segmented rune studs, collar seal and reinforced shoulder rims.
        torus(parts, collection, name+"_Finish_BossCollarSeal",
              (0, -.025, 1.80), .205, .024, energy, "Chest",
              (math.pi/2, 0, 0))
        for index in range(7):
            angle = math.tau * index / 7
            x = math.cos(angle) * .26
            z = 1.64 + math.sin(angle) * .23
            ico(parts, collection, name+f"_Finish_BossRune_{index}",
                (x, -.286, z), (.036, .02, .036),
                energy if index % 2 else trim, "Chest", 1)
        for side, sign in (("L", -1), ("R", 1)):
            cylinder(parts, collection, name+"_Finish_BossShoulderRidge_"+side,
                     (sign*.30, -.04, 1.88), (sign*.49, -.04, 1.78),
                     .055, energy,
                     "LeftShoulder" if sign < 0 else "RightShoulder",
                     .012, 8)

    elif family == "enemy":
        # Combat archetypes receive serrated forearm and shin details while
        # preserving their individually modelled horns, wings, claws and weapons.
        for side, sign in (("L", -1), ("R", 1)):
            cylinder(parts, collection, name+"_Finish_CombatBracer_"+side,
                     (sign*.52, -.018, 1.47), (sign*.66, -.018, 1.22),
                     .116, armour, side+"LowerArm", .062, 8)
            if style in ("predator", "corrupted", "heavy", "armoured"):
                ico(parts, collection, name+"_Finish_ElbowSpur_"+side,
                    (sign*.54, .015, 1.48), (.09, .11, .11),
                    energy if style == "corrupted" else trim,
                    side+"LowerArm", 1)
        if style in ("predator", "burrow", "winged", "spectral"):
            for index in range(3):
                cylinder(parts, collection, name+f"_Finish_BackSpine_{index}",
                         (-.18+index*.18, .18, 1.68+index*.09),
                         (-.27+index*.27, .31, 1.96+index*.12),
                         .052, energy, "Chest", .006, 7)

    else:
        # Civilian and merchant role props are readable at conversational
        # camera distance and differ by profession, rather than a palette-only
        # change. Props are attached to Hips/Chest/Hand deform bones.
        if style in ("cartographer", "scholar", "scribe"):
            cube(parts, collection, name+"_Finish_FieldJournal",
                 (-.28, -.205, 1.22*height), (.17, .065, .22),
                 dark, "Hips", .018)
            cube(parts, collection, name+"_Finish_JournalSpine",
                 (-.285, -.244, 1.22*height), (.18, .012, .024),
                 trim, "Hips", .006)
            for index in range(3):
                cube(parts, collection, name+f"_Finish_MapPage_{index}",
                     (-.28, -.252, (1.17+index*.045)*height),
                     (.13, .008, .008), energy if index == 0 else trim,
                     "Hips", .003)
        elif style in ("herbalist", "lantern", "weaver"):
            for index in range(3):
                x = -.28 + index*.09
                cylinder(parts, collection, name+f"_Finish_TradeVial_{index}",
                         (x, -.205, 1.08*height), (x, -.205, 1.22*height),
                         .026, energy if index == 1 else trim,
                         "Hips", .018, 8)
                ico(parts, collection, name+f"_Finish_TradeVialStopper_{index}",
                    (x, -.205, 1.225*height), (.032, .024, .025),
                    dark, "Hips", 1)
        elif style in ("blacksmith", "potter", "trader"):
            cube(parts, collection, name+"_Finish_TradeToolPouch",
                 (.28, -.18, 1.12*height), (.15, .075, .18),
                 dark, "Hips", .018)
            cylinder(parts, collection, name+"_Finish_TradeToolHandle",
                     (.28, -.22, 1.17*height), (.28, -.22, 1.42*height),
                     .024, trim, "Hips", .018, 8)
            cube(parts, collection, name+"_Finish_TradeToolHead",
                 (.28, -.22, 1.43*height), (.13, .055, .07),
                 armour, "Hips", .012)
        elif style in ("hunter", "ferryman", "watcher"):
            torus(parts, collection, name+"_Finish_RopeOrUtilityCoil",
                  (-.29, .11, 1.28*height), .12, .025,
                  trim, "Hips", (math.pi/2, 0, 0))
            cube(parts, collection, name+"_Finish_UtilityCase",
                 (-.29, -.13, 1.09*height), (.16, .08, .18),
                 dark, "Hips", .018)
        else:
            # Keepers, herbalists and other story residents share one small
            # pendant, but their colour and material palette is character-specific.
            torus(parts, collection, name+"_Finish_StoryPendant",
                  (0, -.267, 1.62*height), .082, .018,
                  energy, "Chest", (math.pi/2, 0, 0))
            ico(parts, collection, name+"_Finish_StoryPendantCore",
                (0, -.284, 1.62*height), (.035, .018, .045),
                trim, "Chest", 1)

    return len(parts) - start_count



def add_actor_sculpted_panel(
    parts, collection, name, center, width, height, depth, material, bone,
    taper=0.58, crown=0.024, rows=7, columns=7
):
    """Create a closed, curved, UV-mapped Blender plate weighted to an existing bone."""
    if rows < 3 or columns < 3 or min(width, height, depth) <= 0:
        raise ValueError("Invalid actor armour panel dimensions: " + name)
    center = Vector(center)
    vertices = []
    point_count = rows * columns
    for side in (-1, 1):
        for row in range(rows):
            v = row / (rows - 1)
            vertical = taper + (1.0 - taper) * (math.sin(math.pi * v) ** 0.72)
            z = center.z + (v - 0.5) * height
            for column in range(columns):
                u = (column / (columns - 1)) * 2.0 - 1.0
                lateral = vertical * (1.0 - 0.08 * u * u)
                x = center.x + u * width * 0.5 * lateral
                dome = crown * (max(0.0, 1.0 - u * u) ** 1.2) * (
                    max(0.0, math.sin(math.pi * v)) ** 0.72
                )
                y = center.y + side * depth * 0.5 - dome * (1.0 if side < 0 else 0.16)
                vertices.append((x, y, z))
    faces = []
    for row in range(rows - 1):
        for column in range(columns - 1):
            a = row * columns + column
            b = a + 1
            d = (row + 1) * columns + column
            c = d + 1
            faces.append((a, b, c, d))
            faces.append((point_count + a, point_count + d,
                          point_count + c, point_count + b))
    boundary = list(range(columns))
    boundary.extend(row * columns + columns - 1 for row in range(1, rows))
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
    uv_layer = mesh_data.uv_layers.new(name="ActorArmourUV")
    for loop in mesh_data.loops:
        index = loop.vertex_index % point_count
        row = index // columns
        column = index % columns
        uv_layer.data[loop.index].uv = (column / (columns - 1), row / (rows - 1))
    for polygon in mesh_data.polygons:
        polygon.use_smooth = True

    obj = bpy.data.objects.new(name, mesh_data)
    collection.objects.link(obj)
    group = obj.vertex_groups.new(name=bone)
    if len(mesh_data.vertices):
        group.add(list(range(len(mesh_data.vertices))), 1.0, "REPLACE")
    obj["eotr_actor_sculpted_panel"] = True
    obj["eotr_actor_panel_bone"] = bone
    parts.append(obj)
    return obj


def create_actor_collection_actor(name, family, archetype, palette, style, seed):
    rng = random.Random(seed)
    collection = isolated_collection("EOTR_" + name)
    base, accent, metal = palette
    body, armour, dark, energy, trim, cloth = make_material_set(name, base, accent, metal)
    parts = []
    rig = art.create_armature("EOTR_" + name)
    move_to_collection(rig, collection)
    armour_panel_names = []
    cloth_panel_names = []

    def plate(label, center, width, panel_height, depth, material, bone,
              taper=.58, crown=.024):
        add_actor_sculpted_panel(parts, collection, name + "_" + label,
            center, width, panel_height, depth, material, bone,
            taper=taper, crown=crown)
        armour_panel_names.append(label)

    def cloth_panel(label, center, width, panel_height, depth, bone):
        add_actor_sculpted_panel(parts, collection, name + "_" + label,
            center, width, panel_height, depth, cloth, bone,
            taper=.62, crown=.014, rows=9, columns=7)
        cloth_panel_names.append(label)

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
        # Keep the mesh in the imported 20-bone rig's canonical proportions.
        # Archetypes retain their own silhouette through chest width, horns,
        # claws and mantle geometry rather than unscaled vertex-height offsets.
        height = 1.0
        chest_scale = .86

    sphere(parts, collection, name+"_Pelvis", (0,0,.99), (.23*chest_scale,.17,.17), body, "Hips")
    sphere(parts, collection, name+"_Abdomen", (0,0,1.31*height), (.25*chest_scale,.18,.27*height), body, "Spine")
    sphere(parts, collection, name+"_Torso", (0,0,1.64*height), (.36*chest_scale,.22,.30*height), body, "Chest")
    cube(parts, collection, name+"_Breastplate", (0,-.20,1.64*height), (.50*chest_scale,.08,.32*height), armour, "Chest", .055)
    cube(parts, collection, name+"_Breastplate_Inset", (0,-.248,1.64*height), (.23,.035,.18*height), dark, "Chest", .022)
    sphere(parts, collection, name+"_HeartCore", (0,-.276,1.64*height), (.075,.035,.075), energy, "Chest", 16, 10)
    torus(parts, collection, name+"_HeartRing", (0,-.28,1.64*height), .115, .013, trim, "Chest", (math.pi/2,0,0))
    cylinder(parts, collection, name+"_Neck", (0,0,1.83*height), (0,0,2.04*height), .09, body, "Neck", .075, 10)
    sphere(parts, collection, name+"_Head", (0,0,2.17), (.19,.17,.23), body, "Head", 28, 18)
    # Face pieces are separately skinned to real facial control bones. A Talk,
    # blink or emotion clip therefore moves the corresponding visible feature;
    # the geometry is not merely parented to the head as a static decoration.
    sphere(parts, collection, name+"_Jaw", (0,-.075,2.055), (.155,.115,.078), armour, "Jaw", 24, 14)
    cylinder(parts, collection, name+"_NoseBridge", (0,-.155,2.205), (0,-.205,2.135),
             .021, body, "Head", .011, 10)
    sphere(parts, collection, name+"_NoseTip", (0,-.207,2.13), (.024,.019,.018), trim, "Head", 16, 10)
    cylinder(parts, collection, name+"_MouthLine", (-.042,-.171,2.075), (.042,-.171,2.075),
             .005, dark, "Jaw", .005, 10)
    sphere(parts, collection, name+"_LowerLip", (0,-.164,2.062), (.031,.011,.008), trim, "Jaw", 16, 8)
    for side, sign in (("L",-1),("R",1)):
        x = sign * .078
        eye_bone = "Eye_" + side
        lid_bone = "Eyelid_" + side
        brow_bone = "Brow_" + side
        sphere(parts, collection, name+"_EyeSocket_"+side, (x,-.154,2.18),
               (.062,.028,.044), dark, "Head", 20, 12)
        sphere(parts, collection, name+"_EyeSclera_"+side, (x,-.176,2.18),
               (.041,.020,.029), body, eye_bone, 22, 14)
        sphere(parts, collection, name+"_EyeIris_"+side, (x,-.193,2.18),
               (.020,.011,.022), energy, eye_bone, 18, 12)
        sphere(parts, collection, name+"_EyePupil_"+side, (x,-.202,2.18),
               (.009,.006,.013), dark, eye_bone, 14, 10)
        sphere(parts, collection, name+"_EyeGlint_"+side, (x-.005,-.208,2.188),
               (.004,.003,.005), trim, eye_bone, 10, 8)
        sphere(parts, collection, name+"_UpperEyelid_"+side, (x,-.184,2.205),
               (.047,.015,.012), body, lid_bone, 18, 10)
        sphere(parts, collection, name+"_LowerEyelid_"+side, (x,-.181,2.152),
               (.044,.012,.009), armour, "Head", 18, 10)
        cylinder(parts, collection, name+"_BrowRidge_"+side,
                 (x-sign*.047,-.164,2.234), (x+sign*.047,-.164,2.239),
                 .014, dark, brow_bone, .009, 10)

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
    if family in ("enemy", "boss"):
        # Fourteen layered armour plates are fitted to the existing humanoid rig.
        for side, sign in (("L", -1), ("R", 1)):
            shoulder_bone = "LeftShoulder" if sign < 0 else "RightShoulder"
            plate("ChestRibShell_" + side,
                  (sign*.205*chest_scale, -.252, 1.65*height),
                  .125*chest_scale, .255*height, .048, armour,
                  "Chest", taper=.54, crown=.018)
            plate("PauldronCrown_" + side,
                  (sign*.405*chest_scale, -.176, 1.835*height),
                  .30*chest_scale, .205*height, .058,
                  trim if family == "boss" else armour,
                  shoulder_bone, taper=.44, crown=.024)
            plate("ForearmShell_" + side,
                  (sign*.595*chest_scale, -.132, 1.345*height),
                  .155*chest_scale, .235*height, .052, armour,
                  side+"LowerArm", taper=.62, crown=.018)
            plate("HipTasset_" + side,
                  (sign*.215, -.165, .895*height), .155, .285*height, .046,
                  dark if family == "boss" else armour, "Hips",
                  taper=.46, crown=.016)
            plate("ThighCrown_" + side,
                  (sign*.15, -.135, .785*height), .185, .235*height, .05,
                  armour, side+"UpperLeg", taper=.60, crown=.018)
            plate("KneeShell_" + side,
                  (sign*.15, -.175, .565*height), .18, .165*height, .05,
                  trim, side+"LowerLeg", taper=.42, crown=.018)
            plate("GreaveShell_" + side,
                  (sign*.15, -.125, .355*height), .15, .275*height, .05,
                  dark if family == "boss" else armour, side+"LowerLeg",
                  taper=.68, crown=.015)

        if family == "enemy":
            # Small but visible archetype-specific armour, not a palette-only variant.
            enemy_labels = {
                "slender": ("RiftSpine", "RiftCrest"),
                "predator": ("FangPauldron", "HunterRidge"),
                "heavy": ("SiegeShoulder", "SiegeGreave"),
                "ranged": ("RangerBracer", "QuiverGuard"),
                "spectral": ("WraithShard", "WraithRib"),
                "caster": ("ArcanistSigil", "FocusGuard"),
                "winged": ("SkyrakeScale", "WingRootPlate"),
                "burrow": ("LurkerCarapace", "BurrowKnee"),
                "armoured": ("GuardCrest", "GuardRib"),
                "corrupted": ("CorruptShard", "RiftClawPlate"),
            }
            labels = enemy_labels[style]
            for side, sign in (("L", -1), ("R", 1)):
                plate(labels[0] + "_" + side,
                      (sign*.31, -.17, 1.94*height),
                      .13, .25*height, .044, energy,
                      "Chest", taper=.30, crown=.016)
                plate(labels[1] + "_" + side,
                      (sign*.18, -.27, 1.52*height),
                      .105, .22*height, .038, trim,
                      "Chest", taper=.52, crown=.014)
            if style in ("spectral", "winged"):
                for side, sign in (("L", -1), ("R", 1)):
                    cloth_panel("CreatureMembrane_" + side,
                                (sign*.52, .20, 1.88), .30, .45, .024, "Chest")

        else:
            # Each boss receives five signature armour panels on each side and two
            # original cloth drapes. The names and material treatment are region-specific.
            boss_specs = {
                "colossus": {
                    "prefix": "Verdant",
                    "panels": [
                        ("LeafPauldron", (.44,-.19,1.90), .245,.31,.062,"energy","shoulder",.28),
                        ("BarkRib", (.18,-.27,1.62), .125,.22,.044,"trim","Chest",.46),
                        ("RootGreave", (.15,-.15,.35), .13,.30,.048,"dark","lower_leg",.70),
                        ("CrownLeaf", (.13,-.035,2.46), .12,.28,.04,"energy","Head",.24),
                        ("BackSpine", (.25,.245,1.91), .13,.34,.045,"trim","Chest",.31),
                    ],
                    "drape": ("RootDrape", .27,.19,.66,"Chest"),
                },
                "infernal": {
                    "prefix": "Infernal",
                    "panels": [
                        ("FlamePauldron", (.43,-.18,1.88), .27,.30,.062,"trim","shoulder",.25),
                        ("MoltenRib", (.19,-.275,1.63), .13,.25,.046,"energy","Chest",.42),
                        ("Gauntlet", (.61,-.14,1.34), .15,.28,.054,"dark","lower_arm",.48),
                        ("ThighLava", (.15,-.15,.78), .19,.28,.05,"trim","upper_leg",.56),
                        ("CrownHorn", (.16,-.035,2.51), .12,.30,.044,"energy","Head",.20),
                    ],
                    "drape": ("AshTabard", .22,.17,.58,"Hips"),
                },
                "glacial": {
                    "prefix": "Glacial",
                    "panels": [
                        ("IcePauldron", (.43,-.18,1.89), .26,.30,.06,"energy","shoulder",.25),
                        ("CrystalRib", (.18,-.274,1.65), .12,.23,.045,"trim","Chest",.38),
                        ("ShardGreave", (.15,-.15,.34), .15,.31,.05,"armour","lower_leg",.40),
                        ("FrostTasset", (.22,-.17,.90), .15,.28,.044,"dark","Hips",.31),
                        ("CrownShard", (.14,-.035,2.47), .12,.30,.042,"trim","Head",.20),
                    ],
                    "drape": ("MantlePanel", .31,.22,.65,"Chest"),
                },
                "oracle": {
                    "prefix": "Mire",
                    "panels": [
                        ("CarapacePauldron", (.43,-.17,1.87), .27,.29,.064,"dark","shoulder",.34),
                        ("OracleRibScale", (.18,-.274,1.63), .13,.23,.046,"energy","Chest",.44),
                        ("OracleForefin", (.60,-.145,1.38), .15,.29,.05,"trim","lower_arm",.26),
                        ("OracleHipFin", (.25,.12,.92), .20,.42,.036,"energy","Hips",.22),
                        ("SporeCrown", (.13,-.02,2.46), .13,.28,.045,"trim","Head",.20),
                    ],
                    "drape": ("OracleVeil", .31,.22,.72,"Chest"),
                },
                "sovereign": {
                    "prefix": "Sovereign",
                    "panels": [
                        ("VoidPauldron", (.45,-.18,1.90), .29,.34,.065,"energy","shoulder",.22),
                        ("VoidRib", (.18,-.278,1.65), .14,.26,.048,"trim","Chest",.40),
                        ("WingBlade", (.65,.22,1.98), .32,.64,.052,"dark","Chest",.16),
                        ("ForearmBlade", (.62,-.15,1.36), .17,.34,.05,"energy","lower_arm",.18),
                        ("ThighShard", (.16,-.155,.79), .20,.32,.052,"dark","upper_leg",.18),
                    ],
                    "drape": ("VoidSash", .30,.20,.70,"Chest"),
                },
            }
            spec = boss_specs[style]
            prefix = spec["prefix"]
            for side, sign in (("L", -1), ("R", 1)):
                for label, point, width, panel_height, depth, mat_key, bone_key, taper in spec["panels"]:
                    x, y, z = point
                    if bone_key == "shoulder":
                        bone = "LeftShoulder" if sign < 0 else "RightShoulder"
                    elif bone_key == "lower_leg":
                        bone = side + "LowerLeg"
                    elif bone_key == "upper_leg":
                        bone = side + "UpperLeg"
                    elif bone_key == "lower_arm":
                        bone = side + "LowerArm"
                    else:
                        bone = bone_key
                    material = {
                        "armour": armour, "dark": dark, "energy": energy, "trim": trim
                    }[mat_key]
                    plate(prefix + label + "_" + side,
                          (sign*x, y, z), width, panel_height, depth,
                          material, bone, taper=taper, crown=.018)
                drape, dx, dw, dh, dbone = spec["drape"]
                cloth_panel(prefix + drape + "_" + side,
                            (sign*dx, .18, 1.26 if style != "infernal" else 1.06),
                            dw, dh, .025, dbone)

    surface_detail_pieces = add_actor_surface_detail_layer(
        parts, collection, name, family, style, height, chest_scale,
        armour, dark, energy, trim, cloth)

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

    mesh=art.join_skinned_parts(parts,rig,"EOTR_"+name+"_SkinnedMesh")
    art.add_socket(rig,"WeaponSocket_R","RightHand")
    art.add_socket(rig,"BackSocket","Chest")
    create_actor_actions(rig,family)
    rig["eotr_asset_role"]=family
    rig["eotr_actor_id"]=archetype
    rig["eotr_unique_style"]=style
    mesh["eotr_weighted_skin"]=True
    rig["eotr_surface_detail_piece_count"] = surface_detail_pieces
    mesh["eotr_surface_detail_piece_count"] = surface_detail_pieces
    mesh["eotr_actor_sculpted_armour_panel_count"] = len(armour_panel_names)
    mesh["eotr_actor_sculpted_armour_panel_names"] = json.dumps(armour_panel_names, separators=(",", ":"))
    mesh["eotr_actor_sculpted_cloth_panel_count"] = len(cloth_panel_names)
    mesh["eotr_actor_sculpted_cloth_panel_names"] = json.dumps(cloth_panel_names, separators=(",", ":"))
    rig["eotr_actor_sculpted_armour_panel_count"] = len(armour_panel_names)
    rig["eotr_actor_sculpted_cloth_panel_count"] = len(cloth_panel_names)
    return rig,mesh,collection


FACIAL_BONE_NAMES = {
    "Jaw", "Eye_L", "Eye_R", "Brow_L", "Brow_R", "Eyelid_L", "Eyelid_R"
}


def validate_facial_weighting(rig, mesh, actor_id):
    rig_bones = {bone.name for bone in rig.data.bones}
    missing_bones = FACIAL_BONE_NAMES - rig_bones
    if missing_bones:
        raise RuntimeError(
            f"{actor_id}: rig is missing facial control bones {sorted(missing_bones)}")

    groups_by_name = {group.name: group.index for group in mesh.vertex_groups}
    missing_groups = FACIAL_BONE_NAMES - set(groups_by_name)
    if missing_groups:
        raise RuntimeError(
            f"{actor_id}: face geometry is not weighted to {sorted(missing_groups)}")

    weighted_group_indices = {
        assignment.group
        for vertex in mesh.data.vertices
        for assignment in vertex.groups
        if assignment.weight > 0.0001
    }
    unweighted_bones = {
        name for name in FACIAL_BONE_NAMES
        if groups_by_name[name] not in weighted_group_indices
    }
    if unweighted_bones:
        raise RuntimeError(
            f"{actor_id}: facial control groups have no weighted vertices "
            f"{sorted(unweighted_bones)}")

    return sorted(FACIAL_BONE_NAMES)


def export_actor(actor_id, display, family, palette, style, output_dir, seed, records):
    filename_id=actor_id.replace(".","_")
    name=f"EOTR_{family.title()}_{filename_id}"
    rig,mesh,collection=create_actor_collection_actor(name,family,actor_id,palette,style,seed)
    weighted_facial_bones = validate_facial_weighting(rig,mesh,actor_id)
    folder=output_dir / {"enemy":"enemies","boss":"bosses","npc":"npcs","merchant":"merchants"}[family]
    folder.mkdir(parents=True,exist_ok=True)
    path=folder/(name+".fbx")
    selected=[rig,mesh]+[obj for obj in bpy.context.scene.objects if obj.type=="EMPTY" and obj.parent==rig]
    art.export_fbx(path,selected,include_animation=True)
    clips=sorted({strip.name for track in rig.animation_data.nla_tracks for strip in track.strips})
    record={
        "id":actor_id,"name":name,"display":display,"family":family,
        "path":str(path.relative_to(output_dir)),
        "vertices":len(mesh.data.vertices),
        "triangles":sum(len(poly.vertices)-2 for poly in mesh.data.polygons),
        "bones":len(rig.data.bones),
        "deforming_bones":sum(1 for bone in rig.data.bones if bone.use_deform),
        "facial_bones":weighted_facial_bones,
        "weighted_facial_bones":weighted_facial_bones,
        "facial_animation_channels": {
            "Facial_Blink": ["Eyelid_L", "Eyelid_R"],
            "Facial_Anger": ["Jaw", "Brow_L", "Brow_R"],
            "Facial_Concerned": ["Brow_L", "Brow_R"],
            "Facial_Surprise": ["Jaw", "Brow_L", "Brow_R"],
            **({"Talk": ["Jaw", "Brow_L", "Brow_R"]} if family in ("npc", "merchant") else {}),
            **({
                "Boss_Shockwave": ["Jaw", "Brow_L", "Brow_R"],
                "Boss_RiftProjectile": ["Jaw", "Brow_L", "Brow_R"],
                "Boss_Enrage": ["Jaw", "Brow_L", "Brow_R"]
            } if family == "boss" else {})
        },
        "clips":clips,"style":style,
        "surface_detail_pieces":int(rig.get("eotr_surface_detail_piece_count", 0)),
        "sculpted_armour_panel_count":int(mesh.get("eotr_actor_sculpted_armour_panel_count", 0)),
        "sculpted_armour_panel_names":json.loads(mesh.get("eotr_actor_sculpted_armour_panel_names", "[]")),
        "sculpted_cloth_panel_count":int(mesh.get("eotr_actor_sculpted_cloth_panel_count", 0)),
        "sculpted_cloth_panel_names":json.loads(mesh.get("eotr_actor_sculpted_cloth_panel_names", "[]")),
        "sha256":sha256(path)
    }
    if record["vertices"]<700 or record["triangles"]<1000 or record["bones"]<20:
        raise RuntimeError(f"Actor asset failed production geometry/rig minimums: {record}")
    if family == "enemy" and (
        record["sculpted_armour_panel_count"] < 16 or
        record["vertices"] < 11000 or record["triangles"] < 22000
    ):
        raise RuntimeError(f"Enemy visual expansion failed its sculpted armour threshold: {record}")
    if family == "boss" and (
        record["sculpted_armour_panel_count"] < 24 or
        record["sculpted_cloth_panel_count"] < 2 or
        record["vertices"] < 13000 or record["triangles"] < 26000
    ):
        raise RuntimeError(f"Boss visual expansion failed its signature armour threshold: {record}")
    records.append(record)
    print(f"EOTR_ACTOR_BUILT {family}:{actor_id} vertices={record['vertices']} clips={len(clips)}")
    return rig,mesh,collection


def main():
    args=parse_args()
    if tuple(bpy.app.version)!=PINNED_BLENDER:
        raise RuntimeError(f"Expected Blender {PINNED_BLENDER}, got {tuple(bpy.app.version)}")
    root=Path.cwd().resolve()
    current=Path(bpy.data.filepath).resolve()
    accepted_region_sources = {
        "EOTR_Region_Expansion_Source.blend",
        "EOTR_Region_Expansion_Godot_Source.blend",
    }
    if current.name not in accepted_region_sources or not current.is_file():
        raise RuntimeError(
            "Run this expansion from the preserved region-expanded Blender source "
            "(EOTR_Region_Expansion_Source.blend), never an empty scene.")
    sys.path.insert(0,str((root/"godot/art/source").resolve()))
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

    source_blend=source_dir/"EOTR_Actor_Expansion_Godot_Source.blend"
    if hasattr(bpy.context.preferences.filepaths,"save_version"):
        bpy.context.preferences.filepaths.save_version=0
    backup=Path(str(source_blend)+".blend1")
    if backup.exists(): backup.unlink()
    bpy.ops.wm.save_as_mainfile(filepath=str(source_blend))

    manifest={
        "project":"ECHOES OF THE RIFT",
        "pipeline":"Existing Blender region source -> rigged actors -> FBX -> Godot 4.8",
        "blender_version":bpy.app.version_string,
        "source_region_master":"godot/art/source/EOTR_Region_Expansion_Source.blend",
        "source_region_master_modified":False,
        "source_generator":{
            "path":"godot/art/source/generate_actor_expansions.py",
            "sha256":sha256(Path(__file__).resolve())
        },
        "license":"Original procedural rigged character geometry authored for this repository.",
        "counts":{"enemies":len(ENEMIES),"bosses":len(BOSSES),"npcs":len(NPCS),"merchants":len(MERCHANTS)},
        "actors":records,
        "source_blend":{
            "path":"godot/art/source/EOTR_Actor_Expansion_Godot_Source.blend",
            "size_bytes":source_blend.stat().st_size,
            "sha256":sha256(source_blend)
        }
    }
    manifest_path=source_dir/"EOTR_Godot_Actor_Expansion_Manifest.json"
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
