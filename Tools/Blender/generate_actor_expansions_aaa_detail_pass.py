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

    if family in ("npc", "merchant"):
        art.add_action(rig, "Talk", [
            (1, {"Spine":(4,0,0),"RightUpperArm":(-20,0,-12),"RightLowerArm":(-14,0,0)}),
            (8, {"Spine":(-2,0,0),"RightUpperArm":(-36,0,-24),"RightLowerArm":(-32,0,6)}),
            (16, {"Spine":(4,0,0),"RightUpperArm":(-20,0,-12),"RightLowerArm":(-14,0,0)})], cyclic=True)
        art.add_action(rig, "Work", [
            (1, {"Spine":(18,0,0),"RightUpperArm":(-36,0,-18),"LeftUpperArm":(-25,0,18)}),
            (8, {"Spine":(9,0,0),"RightUpperArm":(-62,0,-6),"LeftUpperArm":(-42,0,12)}),
            (16, {"Spine":(18,0,0),"RightUpperArm":(-36,0,-18),"LeftUpperArm":(-25,0,18)})], cyclic=True)
        art.add_action(rig, "Interact", [
            (1, {"Spine":(8,0,0),"RightUpperArm":(-28,0,-30),"RightLowerArm":(-35,0,5)}),
            (8, {"Spine":(17,0,0),"RightUpperArm":(-48,0,-20),"RightLowerArm":(-20,0,8)}),
            (15, neutral)])
        art.add_action(rig, "HitReact", [
            (1, {"Spine":(-16,0,0), "Chest":(-12,0,0), "Head":(4,0,0),
                 "LeftUpperArm":(-12,0,-8), "RightUpperArm":(-12,0,8)}),
            (5, {"Spine":(-9,0,0), "Chest":(-7,0,0), "Head":(2,0,0)}),
            (12, neutral)])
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


def add_artisan_actor_detail_pass(
        name, family, archetype, style, height, chest_scale,
        parts, collection, body, armour, dark, energy, trim, cloth):
    """Add authored facial, garment and armour detail to all 33 original actor rigs."""
    eye_white = material(name + "_EyeWhite", (0.88, 0.93, 1.0, 1), .02, .24)
    pupil = material(name + "_EyePupil", (0.004, 0.008, 0.018, 1), .04, .15)
    eye_glint = material(name + "_EyeGlint", (1.0, 1.0, 1.0, 1), .0, .12,
                         (0.72, 0.88, 1.0, 1), .45)

    # The face is built as layered surfaces, not a pair of glowing dots:
    # socket, sclera, iris, pupil, glint, lids and cheek structure.
    for side, sign in (("L", -1), ("R", 1)):
        x = sign * .073
        z = 2.18 * height
        sphere(parts, collection, name + "_FaceSocket_" + side,
               (x, -.158, z), (.041, .018, .032), dark, "Head", 16, 10)
        sphere(parts, collection, name + "_FaceSclera_" + side,
               (x, -.174, z), (.028, .015, .021), eye_white, "Head", 16, 10)
        sphere(parts, collection, name + "_FaceIris_" + side,
               (x, -.187, z), (.014, .009, .016), energy, "Head", 14, 8)
        sphere(parts, collection, name + "_FacePupil_" + side,
               (x, -.194, z), (.006, .005, .009), pupil, "Head", 12, 8)
        sphere(parts, collection, name + "_FaceGlint_" + side,
               (x - .005, -.199, z + .006), (.004, .003, .005),
               eye_glint, "Head", 8, 6)
        sphere(parts, collection, name + "_UpperLid_" + side,
               (x, -.184, z + .025), (.035, .012, .009), body, "Head", 12, 8)
        sphere(parts, collection, name + "_LowerLid_" + side,
               (x, -.181, z - .024), (.033, .010, .007), trim, "Head", 12, 8)
        sphere(parts, collection, name + "_CheekBone_" + side,
               (sign * .112, -.145, 2.09 * height),
               (.043, .018, .025), armour, "Head", 14, 8)
        sphere(parts, collection, name + "_TempleStud_" + side,
               (sign * .155, -.116, 2.22 * height),
               (.012, .010, .016), trim, "Head", 10, 6)

    cylinder(parts, collection, name + "_NoseBridge",
             (0, -.151, 2.16 * height), (0, -.190, 2.085 * height),
             .014, body, "Head", .008, 8)
    sphere(parts, collection, name + "_NoseTip",
           (0, -.194, 2.078 * height), (.022, .017, .016), trim, "Head", 12, 8)
    cylinder(parts, collection, name + "_MouthLine",
             (-.036, -.176, 2.035 * height), (.036, -.176, 2.035 * height),
             .005, dark, "Head", .005, 8)
    sphere(parts, collection, name + "_LowerLip",
           (0, -.169, 2.020 * height), (.027, .009, .008), body, "Head", 12, 8)
    for sign in (-1, 1):
        sphere(parts, collection, name + "_JawHinge_" + str(sign),
               (sign * .142, -.106, 2.045 * height),
               (.018, .014, .020), dark, "Head", 10, 6)

    # Chest collar, engraved breastplate channels and rivets are shared across
    # combatants and citizens so every character has finished material transitions.
    torus(parts, collection, name + "_ArtisanCollar",
          (0, 0, 1.865 * height), .124 * chest_scale, .011, trim, "Chest")
    for sign in (-1, 1):
        cylinder(parts, collection, name + "_ChestEngraving_" + str(sign),
                 (sign * .16 * chest_scale, -.255, 1.78 * height),
                 (sign * .22 * chest_scale, -.232, 1.51 * height),
                 .012, trim, "Chest", .007, 8)
        for stud_index, z in enumerate((1.53, 1.76)):
            sphere(parts, collection, name + "_ChestRivet_" + str(sign) + "_" + str(stud_index),
                   (sign * .225 * chest_scale, -.260, z * height),
                   (.012, .008, .012), eye_glint, "Chest", 8, 6)

    # Articulated arm/leg hardware: layered bracer shells, shoulder rivets,
    # inset thigh strips, knee studs and boot-cap seams follow their own bones.
    if family in ("enemy", "boss"):
        for side, sign in (("Left", -1), ("Right", 1)):
            sphere(parts, collection, name + "_PauldronStud_" + side,
                   (sign * .43 * chest_scale, -.135, 1.80 * height),
                   (.018, .012, .018), trim, side + "Shoulder", 10, 6)
            cube(parts, collection, name + "_ForearmInset_" + side,
                 (sign * .595 * chest_scale, -.081, 1.34 * height),
                 (.11, .025, .16 * height), dark, side + "LowerArm", .012)
            cylinder(parts, collection, name + "_BracerRivet_" + side,
                     (sign * .54 * chest_scale, -.103, 1.43 * height),
                     (sign * .65 * chest_scale, -.103, 1.25 * height),
                     .010, trim, side + "LowerArm", .006, 8)
            cube(parts, collection, name + "_ThighInlay_" + side,
                 (sign * .15, -.147, .78 * height),
                 (.07, .014, .15 * height), trim, side + "UpperLeg", .009)
            sphere(parts, collection, name + "_KneeRivet_" + side,
                   (sign * .15, -.166, .58 * height),
                   (.014, .009, .014), energy, side + "LowerLeg", 8, 6)
            sphere(parts, collection, name + "_BootStud_" + side,
                   (sign * .15, -.292, .17 * height),
                   (.014, .008, .011), trim, side + "Foot", 8, 6)
    else:
        # Civilian and merchant craftsmanship: stitched panel seams, buttons,
        # cuff rings and small role badges replace heavy military armour.
        for button_index, z in enumerate((1.58, 1.48, 1.38)):
            sphere(parts, collection, name + "_CoatButton_" + str(button_index),
                   (0, -.245, z * height), (.011, .008, .011),
                   trim, "Chest", 8, 6)
        for side, sign in (("Left", -1), ("Right", 1)):
            torus(parts, collection, name + "_CuffRing_" + side,
                  (sign * .625 * chest_scale, -.005, 1.245 * height),
                  .071, .010, trim, side + "LowerArm")
            cube(parts, collection, name + "_GarmentSeam_" + side,
                 (sign * .20, -.183, 1.30 * height),
                 (.035, .012, .24 * height), dark, "Chest", .008)
        if style in ("keeper", "watcher", "scribe", "cartographer"):
            torus(parts, collection, name + "_InsigniaFrame",
                  (0, -.255, 1.67 * height), .085, .012, trim, "Chest",
                  (math.pi / 2, 0, 0))
            sphere(parts, collection, name + "_InsigniaCore",
                   (0, -.266, 1.67 * height), (.025, .012, .025),
                   energy, "Chest", 12, 8)
        elif style in ("herbalist", "weaver", "lantern", "potter"):
            for sign in (-1, 1):
                ico(parts, collection, name + "_CraftCharm_" + str(sign),
                    (sign * .24, -.185, 1.12 * height),
                    (.035, .018, .055), energy if style != "potter" else trim,
                    "Hips", 1)
        for side, sign in (("Left", -1), ("Right", 1)):
            sphere(parts, collection, name + "_WorkGloveStud_" + side,
                   (sign * .72 * chest_scale, -.091, 1.18 * height),
                   (.016, .009, .014), trim, side + "Hand", 8, 6)

    if family == "boss":
        # Boss epaulette seals and secondary runic plates distinguish the five
        # encounter silhouettes at medium and long camera distances.
        for sign in (-1, 1):
            ico(parts, collection, name + "_BossPauldronSeal_" + str(sign),
                (sign * .42 * chest_scale, -.18, 1.83 * height),
                (.055, .025, .075), energy, "LeftShoulder" if sign < 0 else "RightShoulder", 1)
        for rune_index in range(3):
            z = 1.43 + rune_index * .13
            sphere(parts, collection, name + "_BossChestRivet_" + str(rune_index),
                   ((-1 + rune_index) * .11, -.282, z),
                   (.018, .008, .018), trim, "Chest", 10, 6)


def create_actor_collection_actor(name, family, archetype, palette, style, seed):
    rng = random.Random(seed)
    collection = isolated_collection("EOTR_" + name)
    base, accent, metal = palette
    body, armour, dark, energy, trim, cloth = make_material_set(name, base, accent, metal)
    parts = []
    rig = art.create_armature("EOTR_" + name)
    move_to_collection(rig, collection)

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

    sphere(parts, collection, name+"_Pelvis", (0,0,.99), (.23*chest_scale,.17,.17), body, "Hips")
    sphere(parts, collection, name+"_Abdomen", (0,0,1.31*height), (.25*chest_scale,.18,.27*height), body, "Spine")
    sphere(parts, collection, name+"_Torso", (0,0,1.64*height), (.36*chest_scale,.22,.30*height), body, "Chest")
    cube(parts, collection, name+"_Breastplate", (0,-.20,1.64*height), (.50*chest_scale,.08,.32*height), armour, "Chest", .055)
    cube(parts, collection, name+"_Breastplate_Inset", (0,-.248,1.64*height), (.23,.035,.18*height), dark, "Chest", .022)
    sphere(parts, collection, name+"_HeartCore", (0,-.276,1.64*height), (.075,.035,.075), energy, "Chest", 16, 10)
    torus(parts, collection, name+"_HeartRing", (0,-.28,1.64*height), .115, .013, trim, "Chest", (math.pi/2,0,0))
    cylinder(parts, collection, name+"_Neck", (0,0,1.83*height), (0,0,2.04*height), .09, body, "Neck", .075, 10)
    sphere(parts, collection, name+"_Head", (0,0,2.17*height), (.19,.17,.23*height), body, "Head", 24, 16)
    sphere(parts, collection, name+"_Jaw", (0,-.07,2.05*height), (.16,.12,.075), armour, "Head")
    sphere(parts, collection, name+"_Eye_L", (-.073,-.156,2.18*height), (.032,.022,.021), energy, "Head", 12, 8)
    sphere(parts, collection, name+"_Eye_R", (.073,-.156,2.18*height), (.032,.022,.021), energy, "Head", 12, 8)
    cube(parts, collection, name+"_Brow", (0,-.166,2.23*height), (.29,.035,.043), dark, "Head", .012)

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
    add_artisan_actor_detail_pass(
        name, family, archetype, style, height, chest_scale,
        parts, collection, body, armour, dark, energy, trim, cloth)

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
    record={
        "id":actor_id,"name":name,"display":display,"family":family,
        "path":str(path.relative_to(output_dir)),
        "vertices":len(mesh.data.vertices),
        "triangles":sum(len(poly.vertices)-2 for poly in mesh.data.polygons),
        "bones":len(rig.data.bones),
        "deforming_bones":sum(1 for bone in rig.data.bones if bone.use_deform),
        "clips":clips,"style":style,"sha256":sha256(path)
    }
    if record["vertices"]<700 or record["triangles"]<1000 or record["bones"]<20:
        raise RuntimeError(f"Actor asset failed production geometry/rig minimums: {record}")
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
