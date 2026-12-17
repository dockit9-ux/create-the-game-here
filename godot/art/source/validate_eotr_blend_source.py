#!/usr/bin/env python3
"""Read-only structural verification for the preserved EOTR Blender source scene.

This script is executed by Blender itself:
  blender --background EOTR_Art_Source.blend --python validate_eotr_blend_source.py

It deliberately does not create, export, save, rename, or mutate any Blender data.
The separate generator remains untouched and is never invoked by this validator.
"""
from __future__ import annotations

import sys

import bpy


EXPECTED_BLENDER = (5, 2, 5)
FORMS = {
    "RiftAwakening": {
        "object": "EOTR_Hero_RiftAwakening",
        "signature": "Technique_RiftBlast",
    },
    "WildheartAscension": {
        "object": "EOTR_Hero_WildheartAscension",
        "signature": "Finisher_Wildheart",
    },
    "AstralAscendant": {
        "object": "EOTR_Hero_AstralAscendant",
        "signature": "Technique_CelestialSpear",
    },
    "RiftSovereign": {
        "object": "EOTR_Hero_RiftSovereign",
        "signature": "Ultimate_VoidImpact",
    },
}
REQUIRED_BONES = {
    "Root", "Hips", "Spine", "Chest", "Neck", "Head",
    "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
    "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
    "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
    "RightUpperLeg", "RightLowerLeg", "RightFoot",
}
REQUIRED_CLIPS = {
    "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy", "Dodge",
    "Transform", "Transform_End", "Block", "Parry", "HitReact",
    "Jump", "Fall", "Land", "Interact", "Cast", "Victory", "Defeat",
}


def require(condition: bool, message: str) -> None:
    if not condition:
        raise RuntimeError("FAIL: " + message)
    print("PASS: " + message)


def main() -> None:
    require(tuple(bpy.app.version) == EXPECTED_BLENDER,
            f"pinned Blender version {EXPECTED_BLENDER}, actual {tuple(bpy.app.version)}")
    require(bool(bpy.data.filepath), "an existing .blend source file is open")

    source_path = bpy.data.filepath.replace("\\", "/")
    require((source_path.endswith("/Tools/Blender/Generated/Source/EOTR_Art_Source.blend") or
             source_path.endswith("/godot/art/source/EOTR_Art_Source.blend")),
            "opened the preserved canonical Blender source scene")

    scene = bpy.context.scene
    require(scene is not None and len(scene.objects) > 0,
            "source scene is non-empty")

    used_meshes = set()
    for form_name, spec in FORMS.items():
        object_name = spec["object"]
        rig = bpy.data.objects.get(object_name + "_Rig")
        mesh = bpy.data.objects.get(object_name + "_SkinnedMesh")

        require(rig is not None and rig.type == "ARMATURE",
                f"{form_name}: original armature object exists")
        require(mesh is not None and mesh.type == "MESH",
                f"{form_name}: original skinned mesh exists")
        require(rig.get("eotr_form") == form_name,
                f"{form_name}: source form identity metadata is preserved")

        bone_names = {bone.name for bone in rig.data.bones}
        require(REQUIRED_BONES.issubset(bone_names),
                f"{form_name}: all {len(REQUIRED_BONES)} humanoid bones exist")
        require(len(rig.data.bones) >= len(REQUIRED_BONES),
                f"{form_name}: skeleton has at least {len(REQUIRED_BONES)} bones")

        require(mesh.parent == rig and mesh.find_armature() == rig,
                f"{form_name}: mesh is attached to the correct armature")
        armature_modifiers = [
            modifier for modifier in mesh.modifiers
            if modifier.type == "ARMATURE" and modifier.object == rig
        ]
        require(bool(armature_modifiers),
                f"{form_name}: armature skin modifier references the correct rig")
        require(len(mesh.data.vertices) >= 500 and len(mesh.data.polygons) >= 500,
                f"{form_name}: skinned geometry is substantial, not an empty rig")
        require(len(mesh.data.materials) >= 3,
                f"{form_name}: distinct body/armour/energy material slots exist")

        vertex_group_names = {group.name for group in mesh.vertex_groups}
        require(len(vertex_group_names.intersection(bone_names)) >= 17,
                f"{form_name}: vertex groups are assigned to the humanoid skeleton")

        tracks = rig.animation_data.nla_tracks if rig.animation_data else []
        clips = {
            strip.name
            for track in tracks
            for strip in track.strips
        }
        require(REQUIRED_CLIPS.issubset(clips),
                f"{form_name}: locomotion, combat, hit, cast and transformation clips exist")
        require(spec["signature"] in clips,
                f"{form_name}: unique signature clip {spec['signature']} exists")
        require(len(clips) >= 19,
                f"{form_name}: at least 19 named NLA clips exist")

        sockets = [
            child for child in rig.children
            if child.type == "EMPTY" and child.parent_type == "BONE"
        ]
        socket_bones = {socket.parent_bone for socket in sockets}
        require({"RightHand", "LeftHand", "Chest"}.issubset(socket_bones),
                f"{form_name}: both weapon sockets and back socket are bone-attached")

        used_meshes.add(mesh.data)

    require(len(used_meshes) == 4,
            "four transformation forms use four distinct mesh datablocks")

    for lod in ("LOD0", "LOD1", "LOD2"):
        name = "EOTR_VerdantReach_Environment_" + lod
        obj = bpy.data.objects.get(name)
        require(obj is not None and obj.type == "MESH",
                f"Verdant Reach {lod}: original environment mesh exists")
        require(len(obj.data.vertices) >= 1000 and len(obj.data.polygons) >= 500,
                f"Verdant Reach {lod}: environment geometry is populated")
        require(len(obj.data.materials) >= 4,
                f"Verdant Reach {lod}: original multi-material surfaces exist")

    collision = bpy.data.objects.get("EOTR_VerdantReach_TerrainCollision")
    require(collision is not None and collision.type == "MESH",
            "Verdant Reach original terrain-only collision mesh exists")
    require(len(collision.data.vertices) >= 1500 and len(collision.data.polygons) >= 1500,
            "Verdant Reach collision mesh has a usable terrain surface")
    require(len(collision.data.materials) == 0,
            "terrain collision source has no rendering material slots")

    scene_names = {obj.name for obj in scene.objects}
    required_scene_objects = {
        "EOTR_VerdantReach_Environment_LOD0",
        "EOTR_VerdantReach_Environment_LOD1",
        "EOTR_VerdantReach_Environment_LOD2",
        "EOTR_VerdantReach_TerrainCollision",
    }
    require(required_scene_objects.issubset(scene_names),
            "all original environment and collision sources are present in the saved source scene")

    print("EOTR_BLENDER_SOURCE_VALIDATION=PASSED")
    print(f"Blender: {bpy.app.version_string}")
    print(f"Scene: {bpy.data.filepath}")
    print(f"Objects: {len(scene.objects)}; hero forms: {len(FORMS)}; environment LODs: 3")
    print("READ_ONLY: no .blend, FBX or manifest file was saved or modified.")


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(str(exc), file=sys.stderr)
        raise
