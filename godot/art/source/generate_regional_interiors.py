#!/usr/bin/env python3
"""Author fifteen walk-in, furnished regional interiors, caves and story dungeons for ECHOES OF THE RIFT.

The additive AAA region Blender copy is the only input. The protected master
scene and previously committed hero/region/actor FBXs are never rewritten.
Each output is a separate visible FBX with a single joined mesh; Godot's
post-import profile derives a static trimesh collider without hiding geometry.
The same additive source also authors the Hollow Citadel's static PBR portal
frame and separately hinged Void Vault seal leaf as production FBX props.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import sys
from pathlib import Path

import bpy

PINNED_BLENDER = (5, 2, 5)
PROFILES = (
    # Existing village/service buildings and the final citadel throne room.
    ("ember_scar", "EmberScar", "AshwatchInterior", 38.0, 34.0, 0.73, 7.0, 5.9, 4.55, "ashwatch"),
    ("ember_scar", "EmberScar", "ObsidianMineInterior", -40.0, 34.0, 0.68, 7.0, 5.2, 3.65, "mine"),
    ("frostveil", "Frostveil", "WindwardMonasteryInterior", -39.0, 36.0, 0.595, 8.7, 7.0, 5.25, "monastery"),
    ("frostveil", "Frostveil", "ObservatoryShelterInterior", 27.2, -36.0, 0.64, 7.2, 5.2, 3.8, "observatory"),
    ("hollow_citadel", "HollowCitadel", "OuterOssuaryInterior", 39.0, 36.0, 0.575, 10.8, 8.5, 4.5, "ossuary"),
    ("hollow_citadel", "HollowCitadel", "OuterWatchInterior", -40.0, -36.0, 0.725, 5.7, 4.8, 4.0, "watch"),
    ("hollow_citadel", "HollowCitadel", "HollowKeepThroneHall", 0.0, 7.0, 1.555, 11.6, 8.8, 6.25, "throne"),
    # Story caves, dungeons and secrets; sourceY is Blender Y, Godot Z is -sourceY.
    ("verdant_reach", "VerdantReach", "RootboundCavernInterior", -8.0, -16.0, 0.34, 9.2, 7.2, 5.2, "root_cavern"),
    ("verdant_reach", "VerdantReach", "FallenWatchtowerInterior", 8.0, -16.0, 0.18, 6.5, 6.5, 6.0, "watchtower"),
    ("ember_scar", "EmberScar", "AshenForgeInterior", 6.0, -3.0, 0.62, 8.4, 7.2, 4.8, "forge"),
    ("frostveil", "Frostveil", "BlueglassCavernInterior", -8.0, -15.0, 0.50, 9.5, 7.6, 4.2, "blueglass"),
    ("drowned_mire", "DrownedMire", "SunkenFerryInterior", -40.0, -36.0, 1.10, 9.6, 6.2, 4.0, "ferry"),
    ("drowned_mire", "DrownedMire", "DrownedChapelInterior", 8.0, -16.0, 0.42, 10.0, 8.0, 4.5, "chapel"),
    ("hollow_citadel", "HollowCitadel", "AshenArchiveInterior", -7.0, -14.0, 0.46, 8.4, 7.2, 4.6, "archive"),
    ("hollow_citadel", "HollowCitadel", "VoidVaultInterior", 7.0, -14.0, 0.46, 8.4, 7.4, 4.8, "vault"),
)


def parse_args():
    raw = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", default="Assets/EchoesOfTheRift/Art/Generated/RegionsAAA/Interiors")
    parser.add_argument("--source-dir", default="Tools/Blender/Generated/Source")
    return parser.parse_args(raw)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def build_void_vault_gate_art(region_art, root: Path, region_output_root: Path):
    """Export an authored PBR portal frame and a separately hinged Void Vault door leaf."""
    collection = region_art.make_collection("EOTR_StoryGate_VoidVault_Asset")

    voidstone = region_art.pbr_material(
        "EOTR_VoidVaultGate_Obsidian", (.055, .038, .092, 1), .42, .78)
    dark_metal = region_art.pbr_material(
        "EOTR_VoidVaultGate_BlackenedIron", (.085, .072, .12, 1), .88, .30)
    silver = region_art.pbr_material(
        "EOTR_VoidVaultGate_AgedSilver", (.48, .43, .60, 1), .91, .24)
    pale_trim = region_art.pbr_material(
        "EOTR_VoidVaultGate_PaleBoneTrim", (.34, .29, .44, 1), .34, .55)
    violet = region_art.pbr_material(
        "EOTR_VoidVaultGate_RiftEnamel", (.27, .055, .46, 1), .52, .22,
        emission=(.46, .08, .94, 1), emission_strength=1.25)
    glow = region_art.pbr_material(
        "EOTR_VoidVaultGate_SealEmission", (.62, .18, 1, 1), .12, .16,
        emission=(.58, .12, 1, 1), emission_strength=3.0)

    frame_parts, leaf_parts = [], []

    def box(parts, name, location, scale, material, bevel=.025, rotation_y=0.0):
        obj = region_art.primitive_cube(
            name, location, scale, material, collection, bevel=0.0)
        obj.rotation_euler = (0.0, rotation_y, 0.0)
        if bevel > 0:
            bpy.ops.object.select_all(action="DESELECT")
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
            modifier = obj.modifiers.new("Hand-finished bevel", "BEVEL")
            modifier.width = min(bevel, min(scale) * .22)
            modifier.segments = 3
            modifier.limit_method = "ANGLE"
            bpy.ops.object.modifier_apply(modifier=modifier.name)
        obj["eotr_authored_component"] = True
        parts.append(obj)
        return obj

    def ico(parts, name, location, scale, material, subdivisions=2):
        obj = region_art.primitive_ico(
            name, location, scale, material, collection, subdivisions=subdivisions)
        obj["eotr_authored_component"] = True
        parts.append(obj)
        return obj

    def cylinder(parts, name, start, end, radius, material, vertices=12, radius_top=None):
        obj = region_art.primitive_cylinder(
            name, start, end, radius, material, collection,
            radius_top=radius_top, vertices=vertices)
        obj["eotr_authored_component"] = True
        parts.append(obj)
        return obj

    def ring(parts, name, location, major, minor, material):
        obj = region_art.primitive_torus(
            name, location, major, minor, material, collection,
            rotation=(math.pi * .5, 0.0, 0.0))
        obj["eotr_authored_component"] = True
        parts.append(obj)
        return obj

    def prism(parts, name, vertices, faces, material):
        obj = region_art.mesh_from_pydata(
            name, vertices, faces, collection, material, smooth=False)
        obj["eotr_authored_component"] = True
        parts.append(obj)
        return obj

    # Fixed carved portal surround. Origin: centre of the threshold.
    for side in (-1, 1):
        x = side * 1.17
        box(frame_parts, f"VoidGateFrame_Jamb_{side}",
            (x, 0, 1.52), (.34, .52, 3.04), voidstone, .065)
        box(frame_parts, f"VoidGateFrame_JambFoot_{side}",
            (x, 0, .16), (.58, .72, .31), dark_metal, .045)
        box(frame_parts, f"VoidGateFrame_JambCapital_{side}",
            (x, 0, 2.93), (.56, .68, .24), silver, .035)
        for offset in (-.105, .105):
            box(frame_parts, f"VoidGateFrame_Flute_{side}_{offset}",
                (x + offset, -.276, 1.60), (.038, .045, 2.24), silver, .012)
            box(frame_parts, f"VoidGateFrame_FluteBack_{side}_{offset}",
                (x + offset, .276, 1.60), (.038, .045, 2.24), silver, .012)
        for z in (.42, 1.50, 2.58):
            ring(frame_parts, f"VoidGateFrame_SideSeal_{side}_{z}",
                 (x, -.285, z), .17, .035, violet)
            ico(frame_parts, f"VoidGateFrame_SideGem_{side}_{z}",
                (x, -.294, z), (.075, .045, .11), glow, 2)
        for z in (.30, 2.72):
            for face in (-1, 1):
                ico(frame_parts, f"VoidGateFrame_Rivet_{side}_{z}_{face}",
                    (x + face * .19, -.295, z), (.055, .035, .055), pale_trim, 1)

    box(frame_parts, "VoidGateFrame_Lintel",
        (0, 0, 3.10), (2.80, .62, .34), dark_metal, .055)
    box(frame_parts, "VoidGateFrame_LintelInlay",
        (0, -.328, 3.10), (2.46, .055, .12), silver, .018)
    box(frame_parts, "VoidGateFrame_Threshold",
        (0, 0, .055), (2.64, .82, .13), silver, .025)

    # Solid pointed gothic crown, not a flat decorative card.
    prism(
        frame_parts,
        "VoidGateFrame_GothicCrown",
        [
            (-1.40, -.27, 3.24), (0, -.27, 3.82), (1.40, -.27, 3.24),
            (-1.40, .27, 3.24), (0, .27, 3.82), (1.40, .27, 3.24)
        ],
        [
            (0, 1, 2), (5, 4, 3),
            (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)
        ],
        voidstone
    )
    for side in (-1, 1):
        cylinder(frame_parts, f"VoidGateFrame_CrownSpire_{side}",
            (side * 1.31, 0, 3.18), (side * 1.47, 0, 3.62),
            .095, silver, vertices=10, radius_top=.015)
        ring(frame_parts, f"VoidGateFrame_CrownRing_{side}",
            (side * .86, -.31, 3.30), .12, .028, glow)
    ico(frame_parts, "VoidGateFrame_CrownKeystone",
        (0, -.34, 3.48), (.20, .09, .29), violet, 2)
    ico(frame_parts, "VoidGateFrame_CrownEye",
        (0, -.405, 3.49), (.085, .035, .12), glow, 2)
    ring(frame_parts, "VoidGateFrame_CrownHalo",
        (0, -.35, 3.48), .24, .035, silver)

    for side in (-1, 1):
        box(frame_parts, f"VoidGateFrame_InnerJambLine_{side}",
            (side * 1.035, -.30, 1.48), (.045, .055, 2.72), violet, .014)
        for z in (.42, 1.42, 2.42):
            cylinder(frame_parts, f"VoidGateFrame_HingeStud_{side}_{z}",
                (side * 1.17, -.34, z), (side * 1.17, .34, z),
                .075, dark_metal, vertices=12)
            ring(frame_parts, f"VoidGateFrame_HingeCollar_{side}_{z}",
                (side * 1.17, -.365, z), .095, .025, silver)

    # Moving leaf origin is at its left hinge; the mesh spans X=0..2.04, Z=0..2.88.
    width, height = 2.04, 2.88
    box(leaf_parts, "VoidGateLeaf_ObsidianCore",
        (width * .5, 0, height * .5), (width, .22, height), voidstone, .075)
    for face in (-1, 1):
        y = face * .125
        box(leaf_parts, f"VoidGateLeaf_RailLeft_{face}",
            (.105, y, height * .5), (.15, .075, height - .20), dark_metal, .026)
        box(leaf_parts, f"VoidGateLeaf_RailRight_{face}",
            (width - .105, y, height * .5), (.15, .075, height - .20), dark_metal, .026)
        box(leaf_parts, f"VoidGateLeaf_RailTop_{face}",
            (width * .5, y, height - .105), (width - .20, .075, .15), dark_metal, .026)
        box(leaf_parts, f"VoidGateLeaf_RailBottom_{face}",
            (width * .5, y, .105), (width - .20, .075, .15), dark_metal, .026)
        for x in (.105, width - .105):
            box(leaf_parts, f"VoidGateLeaf_RailInlay_{face}_{x}",
                (x, face * .190, height * .5), (.032, .035, height - .34), silver, .010)
        for z in (.105, height - .105):
            box(leaf_parts, f"VoidGateLeaf_RailInlayH_{face}_{z}",
                (width * .5, face * .190, z), (width - .34, .035, .032), silver, .010)

        # Upper and lower recessed panels with double raised borders.
        for panel_index, zc in enumerate((.64, 2.28)):
            box(leaf_parts, f"VoidGateLeaf_Recess_{face}_{panel_index}",
                (width * .5, face * .135, zc), (.98, .035, .78), dark_metal, .035)
            box(leaf_parts, f"VoidGateLeaf_Inset_{face}_{panel_index}",
                (width * .5, face * .162, zc), (.78, .022, .59), violet, .025)
            for x in (.53, 1.51):
                box(leaf_parts, f"VoidGateLeaf_PanelBead_{face}_{panel_index}_{x}",
                    (x, face * .184, zc), (.035, .035, .82), silver, .012)
            for z in (zc - .39, zc + .39):
                box(leaf_parts, f"VoidGateLeaf_PanelBeadH_{face}_{panel_index}_{z}",
                    (width * .5, face * .184, z), (1.00, .035, .035), silver, .012)
            ico(leaf_parts, f"VoidGateLeaf_PanelGem_{face}_{panel_index}",
                (width * .5, face * .205, zc), (.095, .050, .14), glow, 2)

        center_x, center_z = width * .5, height * .5 + .03
        for ring_index, (major, minor, material) in enumerate((
            (.48, .055, silver), (.39, .035, violet), (.29, .027, glow)
        )):
            ring(leaf_parts, f"VoidGateLeaf_SealRing_{face}_{ring_index}",
                (center_x, face * .205, center_z), major, minor, material)
        ico(leaf_parts, f"VoidGateLeaf_SealHeart_{face}",
            (center_x, face * .238, center_z), (.22, .075, .32), glow, 3)
        ico(leaf_parts, f"VoidGateLeaf_SealCore_{face}",
            (center_x, face * .300, center_z), (.10, .045, .16), pale_trim, 2)
        box(leaf_parts, f"VoidGateLeaf_SealSpine_{face}",
            (center_x, face * .20, center_z), (.075, .07, 1.30), silver, .018)

        for rune_index in range(12):
            angle = math.tau * rune_index / 12
            x = center_x + math.cos(angle) * .59
            z = center_z + math.sin(angle) * .59
            ico(leaf_parts, f"VoidGateLeaf_Rune_{face}_{rune_index}",
                (x, face * .22, z), (.055, .032, .10), glow if rune_index % 3 == 0 else pale_trim, 1)
        for rivet_index in range(8):
            x = .27 + (rivet_index % 2) * (width - .54)
            z = .30 + (rivet_index // 2) * .76
            ico(leaf_parts, f"VoidGateLeaf_Rivet_{face}_{rivet_index}",
                (x, face * .214, z), (.045, .03, .045), silver, 1)

    for z in (.48, 1.44, 2.40):
        cylinder(leaf_parts, f"VoidGateLeaf_HingeBarrel_{z}",
            (.09, -.22, z), (.09, .22, z), .085, dark_metal, vertices=14)
        ring(leaf_parts, f"VoidGateLeaf_HingeBand_{z}",
            (.09, -.235, z), .10, .024, silver)

    def finish_asset(parts, name, role):
        combined = region_art.join_region_meshes(collection, parts, name)
        bpy.context.scene.cursor.location = (0.0, 0.0, 0.0)
        bpy.context.view_layer.objects.active = combined
        combined.select_set(True)
        bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
        bpy.context.view_layer.update()
        combined["eotr_asset_role"] = role
        combined["eotr_original_region_master_modified"] = False
        combined["eotr_story_gate_original_geometry"] = True
        return combined

    frame = finish_asset(
        frame_parts, "EOTR_HollowCitadel_VoidVaultGateFrame",
        "Authored static PBR gothic portal surround for the Hollow Citadel Void Vault")
    leaf = finish_asset(
        leaf_parts, "EOTR_HollowCitadel_VoidVaultGateLeaf",
        "Authored hinged PBR obsidian and silver Void Vault door leaf")

    gate_output = region_output_root / "Props"
    gate_output.mkdir(parents=True, exist_ok=True)
    records = []
    for asset_id, obj, role, components in (
        ("VoidVaultGateFrame", frame, "static_portal_frame", len(frame_parts)),
        ("VoidVaultGateLeaf", leaf, "hinged_door_leaf", len(leaf_parts)),
    ):
        file_name = f"EOTR_HollowCitadel_AAA_{asset_id}.fbx"
        filepath = gate_output / file_name
        region_art.export_fbx(filepath, obj)
        vertices = len(obj.data.vertices)
        triangles = sum(len(poly.vertices) - 2 for poly in obj.data.polygons)
        materials = sorted({mat.name for mat in obj.data.materials if mat})
        if vertices < 800 or triangles < 1200 or len(materials) < 4 or filepath.stat().st_size < 4096:
            raise RuntimeError(
                f"{asset_id} failed art minimums: vertices={vertices}, "
                f"triangles={triangles}, materials={len(materials)}")
        records.append({
            "asset_id": asset_id,
            "role": role,
            "path": filepath.relative_to(region_output_root).as_posix(),
            "sha256": sha256(filepath),
            "bytes": filepath.stat().st_size,
            "component_count_before_join": components,
            "vertices": vertices,
            "triangles": triangles,
            "material_count": len(materials),
            "materials": materials,
            "origin": "left_hinge" if role == "hinged_door_leaf" else "portal_threshold_center",
        })
    return records


def main():
    if tuple(bpy.app.version) != PINNED_BLENDER:
        raise RuntimeError(f"Expected Blender {PINNED_BLENDER}, got {tuple(bpy.app.version)}")

    args = parse_args()
    root = Path.cwd().resolve()
    opened_source = Path(bpy.data.filepath).resolve()
    expected_source = root / args.source_dir / "EOTR_AAA_Region_Expansion_Source.blend"
    if opened_source != expected_source or not opened_source.is_file():
        raise RuntimeError("Open the additive EOTR_AAA_Region_Expansion_Source.blend before generating interiors.")
    source_hash = sha256(opened_source)

    sys.path.insert(0, str(root / "Tools/Blender"))
    import generate_aaa_region_expansions as region_art

    output = root / args.output_dir
    output.mkdir(parents=True, exist_ok=True)
    records = []

    for region_id, short_name, interior_id, x, source_y, floor_offset, width, depth, height, style in PROFILES:
        collection_name = "EOTR_Interior_" + interior_id
        if bpy.data.collections.get(collection_name) is not None:
            raise RuntimeError("Refusing duplicate Blender collection: " + collection_name)
        collection = region_art.make_collection(collection_name)
        if region_id == "verdant_reach":
            # Matches the original Verdant Reach Blender terrain mesh generator.
            ground = (
                math.sin(x * .31) * .22 +
                math.cos(source_y * .27) * .18 +
                math.sin((x + source_y) * .18) * .11
            )
            corridor = max(0.0, 1.0 - abs(x) / 3.6) * .65
            ground *= 1.0 - corridor
        else:
            ground = region_art.terrain_height(region_id, x, source_y, 260611)
        floor = ground + floor_offset
        objects = []

        if region_id == "verdant_reach":
            stone = region_art.pbr_material(interior_id + "_RootStone", (.18, .25, .17, 1), .10, .91)
            trim = region_art.pbr_material(interior_id + "_OldBronze", (.46, .31, .14, 1), .68, .34)
            wood = region_art.pbr_material(interior_id + "_LivingRootWood", (.16, .085, .04, 1), .02, .94)
            cloth = region_art.pbr_material(interior_id + "_MossCloth", (.15, .25, .12, 1), .01, .96)
            glow = region_art.pbr_material(interior_id + "_RootMemoryGlow", (.16, .86, .54, 1), 0, .20,
                emission=(.06, .62, .28, 1), emission_strength=2.0)
            accent = region_art.pbr_material(interior_id + "_LeafBronze", (.31, .50, .18, 1), .32, .42)
            glass = region_art.pbr_material(interior_id + "_Dewglass", (.28, .65, .54, .44), .10, .14)
            inlay = region_art.pbr_material(interior_id + "_MossStoneInlay", (.10, .18, .11, 1), .04, .92)
            rune = glow
        elif region_id == "drowned_mire":
            stone = region_art.pbr_material(interior_id + "_SiltStone", (.12, .22, .20, 1), .14, .94)
            trim = region_art.pbr_material(interior_id + "_SaltedIron", (.29, .42, .39, 1), .72, .38)
            wood = region_art.pbr_material(interior_id + "_WaterloggedTimber", (.085, .12, .10, 1), .015, .98)
            cloth = region_art.pbr_material(interior_id + "_MireCanvas", (.18, .27, .20, 1), .0, .98)
            glow = region_art.pbr_material(interior_id + "_MarshLantern", (.20, .95, .70, 1), 0, .18,
                emission=(.05, .65, .43, 1), emission_strength=2.25)
            accent = region_art.pbr_material(interior_id + "_PatinaBronze", (.34, .49, .37, 1), .57, .39)
            glass = region_art.pbr_material(interior_id + "_Fogglass", (.17, .46, .43, .42), .12, .13)
            inlay = region_art.pbr_material(interior_id + "_ReedInlay", (.20, .31, .18, 1), .02, .94)
            rune = glow
        elif region_id == "ember_scar":
            stone = region_art.pbr_material(interior_id + "_Basalt", (.095, .075, .071, 1), .18, .88)
            trim = region_art.pbr_material(interior_id + "_ForgedIron", (.19, .22, .25, 1), .82, .29)
            wood = region_art.pbr_material(interior_id + "_CharredOak", (.105, .052, .028, 1), .025, .9)
            cloth = region_art.pbr_material(interior_id + "_SootCloth", (.22, .12, .075, 1), .01, .94)
            glow = region_art.pbr_material(interior_id + "_MoltenEmber", (1, .21, .035, 1), 0, .2,
                emission=(1, .12, .015, 1), emission_strength=2.2)
            accent = region_art.pbr_material(interior_id + "_Copper", (.56, .24, .085, 1), .74, .32)
            glass = region_art.pbr_material(interior_id + "_SmokedGlass", (.16, .24, .26, .55), .18, .18)
            inlay = region_art.pbr_material(interior_id + "_OxidizedCopper", (.27, .115, .052, 1), .48, .42)
            rune = glow
        elif region_id == "frostveil":
            stone = region_art.pbr_material(interior_id + "_BlueIceStone", (.28, .42, .53, 1), .12, .76)
            trim = region_art.pbr_material(interior_id + "_SilverSteel", (.54, .68, .78, 1), .86, .24)
            wood = region_art.pbr_material(interior_id + "_FrostPine", (.19, .27, .32, 1), .025, .84)
            cloth = region_art.pbr_material(interior_id + "_WovenIndigo", (.12, .19, .36, 1), .04, .92)
            glow = region_art.pbr_material(interior_id + "_GlacialLight", (.35, .82, 1, 1), 0, .18,
                emission=(.16, .62, 1, 1), emission_strength=2.0)
            accent = region_art.pbr_material(interior_id + "_PaleSilver", (.72, .79, .87, 1), .7, .25)
            glass = region_art.pbr_material(interior_id + "_IceGlass", (.42, .75, .94, .46), .22, .12)
            inlay = region_art.pbr_material(interior_id + "_GlacialBasalt", (.105, .18, .25, 1), .32, .68)
            rune = glow
        else:
            stone = region_art.pbr_material(interior_id + "_VoidStone", (.12, .105, .18, 1), .28, .78)
            trim = region_art.pbr_material(interior_id + "_AgedSilver", (.42, .39, .54, 1), .8, .27)
            wood = region_art.pbr_material(interior_id + "_BlackTimber", (.075, .055, .095, 1), .08, .86)
            cloth = region_art.pbr_material(interior_id + "_RoyalVelvet", (.22, .065, .24, 1), .09, .88)
            glow = region_art.pbr_material(interior_id + "_RiftViolet", (.65, .12, .95, 1), 0, .2,
                emission=(.42, .06, .92, 1), emission_strength=2.4)
            accent = region_art.pbr_material(interior_id + "_VioletBronze", (.48, .29, .58, 1), .76, .3)
            glass = region_art.pbr_material(interior_id + "_RiftGlass", (.31, .16, .48, .48), .24, .14)
            inlay = region_art.pbr_material(interior_id + "_PaleBoneInlay", (.36, .31, .45, 1), .14, .72)
            rune = glow

        def box(name, lx, ly, z, sx, sy, sz, material, bevel=.025, rotation=(0, 0, 0)):
            bpy.ops.mesh.primitive_cube_add(size=1, location=(x + lx, source_y + ly, floor + z))
            obj = region_art.move_to_collection(bpy.context.object, collection)
            obj.name = name
            obj.scale = (sx, sy, sz)
            obj.rotation_euler = rotation
            bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
            if material:
                obj.data.materials.append(material)
            if bevel > 0:
                mod = obj.modifiers.new("Hand-finished stone and timber edges", "BEVEL")
                mod.width = min(bevel, min(sx, sy, sz) * .22)
                mod.segments = 2
                mod.limit_method = "ANGLE"
                bpy.context.view_layer.objects.active = obj
                bpy.ops.object.modifier_apply(modifier=mod.name)
            obj["eotr_authored_component"] = True
            objects.append(obj)
            return obj

        def cylinder(name, lx, ly, z0, z1, radius, material, vertices=12, radius_top=None):
            obj = region_art.primitive_cylinder(name,
                (x + lx, source_y + ly, floor + z0),
                (x + lx, source_y + ly, floor + z1),
                radius, material, collection,
                radius_top=radius if radius_top is None else radius_top,
                vertices=vertices)
            obj["eotr_authored_component"] = True
            objects.append(obj)
            return obj

        def ico(name, lx, ly, z, sx, sy, sz, material, subdivisions=2):
            obj = region_art.primitive_ico(name,
                (x + lx, source_y + ly, floor + z),
                (sx, sy, sz), material, collection, subdivisions=subdivisions)
            obj["eotr_authored_component"] = True
            objects.append(obj)
            return obj

        def torus(name, lx, ly, z, major, minor, material):
            obj = region_art.primitive_torus(name,
                (x + lx, source_y + ly, floor + z), major, minor, material, collection)
            obj["eotr_authored_component"] = True
            objects.append(obj)
            return obj

        # Walk-in shell: solid floor, split side/front walls, real doorway and windows.
        box(interior_id + "_StoneFoundation", 0, 0, -.16, width + .7, depth + .7, .32, stone, .08)
        box(interior_id + "_WalkableFloor", 0, 0, .035, width, depth, .12, wood, .015)
        for board in range(12):
            px = -width * .43 + board * width * .078
            box(interior_id + f"_FloorInlay_{board:02d}", px, 0, .105,
                width * .058, depth * .91, .024,
            accent if board % 4 == 0 else (inlay if board % 4 == 1 else stone), .006)

        wall_h = height * .70
        wall_z = wall_h * .5
        post_x = width * .46
        post_y = depth * .43
        for px in (-post_x, post_x):
            for py in (-post_y, post_y):
                cylinder(interior_id + f"_StructuralPillar_{px}_{py}", px, py, .10, wall_h + .38,
                         .16 if width > 8 else .12, trim, 10)
                box(interior_id + f"_PillarFoot_{px}_{py}", px, py, .24, .48, .48, .22, accent, .035)
                box(interior_id + f"_PillarCapital_{px}_{py}", px, py, wall_h, .44, .44, .20, accent, .025)

        # Rear wall, separated around one tall glazed aperture.
        rear = depth * .45
        box(interior_id + "_RearWall_Left", -width * .31, rear, wall_z,
            width * .36, .20, wall_h, wood, .025)
        box(interior_id + "_RearWall_Right", width * .31, rear, wall_z,
            width * .36, .20, wall_h, wood, .025)
        box(interior_id + "_RearWindowSill", 0, rear, wall_h * .30,
            width * .29, .28, .16, accent, .02)
        box(interior_id + "_RearWindowHeader", 0, rear, wall_h * .84,
            width * .30, .28, .16, accent, .02)
        for side in (-1, 1):
            box(interior_id + f"_RearWindowJamb_{side}", side * width * .145, rear,
                wall_h * .57, .16, .28, wall_h * .52, trim, .015)
        box(interior_id + "_RearGlazing", 0, rear + .025, wall_h * .57,
            width * .255, .035, wall_h * .46, glass, .004)

        # Side walls have two true openings apiece; the central wall panels remain solid.
        for side in (-1, 1):
            side_x = side * width * .48
            window_centers = (-post_y * .34, post_y * .34)
            window_half = .47
            wall_segments = (
                (-post_y, window_centers[0] - window_half),
                (window_centers[0] + window_half, window_centers[1] - window_half),
                (window_centers[1] + window_half, post_y),
            )
            for segment, (start, end) in enumerate(wall_segments):
                if end - start > .18:
                    box(interior_id + f"_SideWall_{side}_{segment}", side_x,
                        (start + end) * .5, wall_z, .20, end - start, wall_h, wood, .025)
            for window, py in enumerate(window_centers):
                box(interior_id + f"_SideWindowSill_{side}_{window}", side_x, py,
                    wall_h * .30, .27, .86, .14, accent, .018)
                box(interior_id + f"_SideWindowHeader_{side}_{window}", side_x, py,
                    wall_h * .82, .27, .86, .14, accent, .018)
                for edge in (-1, 1):
                    box(interior_id + f"_SideWindowJamb_{side}_{window}_{edge}",
                        side_x, py + edge * .42, wall_h * .56, .25, .12,
                        wall_h * .52, trim, .012)
                box(interior_id + f"_SideGlazing_{side}_{window}", side_x - side * .025, py,
                    wall_h * .56, .035, .70, wall_h * .44, glass, .004)

        # The front wall leaves a 2.0m+ walkable doorway; door leaves are folded open.
        front = -depth * .45
        door_half = max(1.05, min(1.45, width * .14))
        segment_width = (width - 2 * door_half) * .5
        for side in (-1, 1):
            box(interior_id + f"_FrontWall_{side}", side * (door_half + segment_width * .5),
                front, wall_z, segment_width, .20, wall_h, wood, .025)
            box(interior_id + f"_OpenDoorLeaf_{side}", side * (door_half - .12),
                front + .38, wall_h * .43, .92, .12, wall_h * .72,
                cloth if side < 0 else wood, .025, (0, 0, side * .66))
            box(interior_id + f"_DoorFrame_{side}", side * door_half, front - .04,
                wall_h * .49, .18, .25, wall_h * .95, trim, .018)
        box(interior_id + "_DoorHeader", 0, front, wall_h * .96,
            door_half * 2.35, .28, .24, accent, .025)
        torus(interior_id + "_DoorWardEmblem", 0, front - .17, wall_h * .57,
              .22, .035, rune)

        # Open rafters and a ridge canopy preserve third-person camera visibility.
        for side in (-1, 1):
            for beam in range(4):
                px = side * (width * .10 + beam * width * .105)
                box(interior_id + f"_RoofRafter_{side}_{beam}", px, 0,
                    height * .88 - beam * .095, .15, depth * .98, .16, trim, .018,
                    (0, -side * .20, 0))
        box(interior_id + "_RoofRidgeBeam", 0, 0, height * .94,
            .26, depth * .99, .25, accent, .025)

        # Furnished functional silhouette: service counter, archive, storage, lamps and seating.
        box(interior_id + "_CentralServiceTable", width * .13, depth * .05, .78,
            width * .34, depth * .22, .17, wood, .035)
        for side in (-1, 1):
            for end in (-1, 1):
                box(interior_id + f"_TableLeg_{side}_{end}",
                    width * .13 + side * width * .13,
                    depth * .05 + end * depth * .07, .16, .13, .13, .62, trim, .012)
        box(interior_id + "_ArchiveCabinet", -width * .34, depth * .27, wall_h * .42,
            .78, .58, wall_h * .64, wood, .035)
        for shelf in range(3):
            z = .45 + shelf * .48
            box(interior_id + f"_ArchiveShelf_{shelf}", -width * .34,
                depth * .27, z, .85, .62, .055, accent, .01)
            for book in range(4):
                box(interior_id + f"_ArchiveBook_{shelf}_{book}",
                    -width * .34 - .30 + book * .19, depth * .27, z + .17,
                    .12, .22, .30, cloth if book % 2 else trim, .008)
        for bench in (-1, 1):
            bx = bench * width * .28
            box(interior_id + f"_BenchSeat_{bench}", bx, -depth * .04, .56,
                1.65, .45, .14, wood, .025)
            box(interior_id + f"_BenchBack_{bench}", bx, depth * .16, .93,
                1.65, .12, .70, cloth, .025)
            for leg in (-.62, .62):
                box(interior_id + f"_BenchLeg_{bench}_{leg}", bx + leg,
                    -depth * .04, .28, .13, .13, .55, trim, .012)

        # Biome-specific centerpiece and prop language; the seven interiors are not clones.
        if style == "ashwatch":
            box(interior_id + "_ForgeMasonry", -width * .30, depth * .23, 1.10,
                1.95, 1.30, 1.55, stone, .055)
            box(interior_id + "_FurnaceMouth", -width * .30, depth * .23 - .67, 1.30,
                .92, .08, .68, glow, .025)
            for bar in range(5):
                cylinder(interior_id + f"_ForgeGrate_{bar}", -width * .30 - .35 + bar * .17,
                         depth * .23 - .73, .98, 1.02, .028, trim, 8)
            box(interior_id + "_AnvilBlock", width * .30, depth * .22, .82,
                1.15, .72, .25, trim, .05)
            ico(interior_id + "_AnvilHorn", width * .30 + .55, depth * .22, .96,
                .45, .18, .20, accent, 2)
            for ore in range(8):
                ico(interior_id + f"_OreChunk_{ore}", -width * .38 + (ore % 4) * .22,
                    -depth * .26 + (ore // 4) * .34, .36, .18, .16, .13,
                    glow if ore % 3 == 0 else accent, 1)
        elif style == "mine":
            for support in (-1, 1):
                box(interior_id + f"_MineSupport_{support}", support * width * .34,
                    0, wall_h * .48, .22, depth * .92, wall_h, wood, .04)
                box(interior_id + f"_MineCrossbeam_{support}", 0, support * depth * .35,
                    wall_h * .82, width * .88, .24, .22, trim, .025)
            for crystal in range(9):
                angle = crystal * math.tau / 9
                ico(interior_id + f"_MineCrystal_{crystal}", math.cos(angle) * 1.65,
                    math.sin(angle) * 1.35, .72 + (crystal % 3) * .18,
                    .24, .20, .55, glow if crystal % 2 == 0 else accent, 2)
            box(interior_id + "_OreCartBed", 0, -depth * .28, .48,
                1.65, .82, .18, wood, .025)
            for wheel in (-1, 1):
                cylinder(interior_id + f"_OreCartWheel_{wheel}", wheel * .68,
                    -depth * .28, .22, .64, .24, trim, 12)
        elif style == "monastery":
            box(interior_id + "_PrayerAltar", 0, depth * .30, .92,
                width * .36, .78, .36, stone, .045)
            for pillar in range(4):
                px = -width * .35 + pillar * width * .23
                cylinder(interior_id + f"_PrayerPillar_{pillar}", px, depth * .28,
                    .18, wall_h + .15, .13, trim, 10)
                torus(interior_id + f"_PrayerHalo_{pillar}", px, depth * .28,
                    wall_h * .63, .22, .035, glow)
            for banner in (-1, 1):
                box(interior_id + f"_MonasteryBanner_{banner}", banner * width * .39,
                    depth * .40, wall_h * .60, .06, .92, 1.55, cloth, .008)
                ico(interior_id + f"_BannerRune_{banner}", banner * width * .39,
                    depth * .40 - .06, wall_h * .60, .12, .06, .32, glow, 1)
        elif style == "observatory":
            box(interior_id + "_StarChartDesk", 0, depth * .20, .96,
                2.6, 1.55, .16, trim, .025)
            for orbit in range(3):
                torus(interior_id + f"_ArmillaryRing_{orbit}", 0, depth * .20,
                    1.88 + orbit * .22, 1.05 + orbit * .18, .035, glow if orbit == 1 else accent)
            cylinder(interior_id + "_TelescopeTripod", width * .30, -depth * .22,
                .25, 2.1, .07, trim, 10)
            cylinder(interior_id + "_TelescopeBarrel", width * .30, -depth * .22,
                1.75, 2.65, .14, accent, 12)
            ico(interior_id + "_ObservatoryLens", width * .30, -depth * .22,
                2.69, .20, .20, .12, glow, 2)
            for star in range(7):
                ico(interior_id + f"_StarCrystal_{star}", -width * .35 + star * .22,
                    depth * .30, 1.25 + (star % 3) * .16, .12, .12, .22, glow, 1)
        elif style == "ossuary":
            for tomb in (-1, 1):
                box(interior_id + f"_StoneSarcophagus_{tomb}", tomb * width * .30,
                    0, .68, 2.1, 1.1, .42, stone, .06)
                box(interior_id + f"_SarcophagusLid_{tomb}", tomb * width * .30,
                    0, .94, 2.18, 1.15, .16, accent, .045)
                torus(interior_id + f"_OssuaryRune_{tomb}", tomb * width * .30,
                    0, 1.04, .34, .04, glow)
            for niche in range(6):
                px = -width * .40 + niche * width * .16
                box(interior_id + f"_ReliquaryNiche_{niche}", px, depth * .40,
                    wall_h * .55, .62, .16, 1.42, wood, .025)
                ico(interior_id + f"_ReliquarySkull_{niche}", px, depth * .30,
                    wall_h * .57, .23, .17, .22, accent, 2)
        elif style == "watch":
            box(interior_id + "_GuardMapBoard", 0, depth * .42, wall_h * .52,
                width * .55, .12, 1.15, wood, .025)
            for marker in range(8):
                px = -width * .22 + marker * width * .063
                ico(interior_id + f"_MapMarker_{marker}", px, depth * .34,
                    wall_h * .54, .07, .045, .07, glow, 1)
            for weapon in range(4):
                box(interior_id + f"_WeaponRack_{weapon}", -width * .40,
                    -depth * .20 + weapon * .24, 1.45, .12, .12, 1.45, trim, .012)
                box(interior_id + f"_RackBlade_{weapon}", -width * .40 + .20,
                    -depth * .20 + weapon * .24, 1.75, .07, .07, 1.2, accent, .008)
        elif style == "root_cavern":
            # Ancient living roots form a vaulted cave around the memory spring.
            for root_index in range(7):
                px = -width * .43 + root_index * width * .14
                bend = math.sin(root_index * .8) * .75
                cylinder(interior_id + f"_LivingRootPillar_{root_index}",
                    px, bend, .16, wall_h + .55, .20, wood, 10, .075)
                ico(interior_id + f"_RootKnot_{root_index}", px, bend, wall_h * .75,
                    .40, .34, .42, accent, 2)
            for crystal in range(11):
                angle = crystal * math.tau / 11
                ico(interior_id + f"_RootMemoryCrystal_{crystal}",
                    math.cos(angle) * 2.15, math.sin(angle) * 1.65,
                    .60 + (crystal % 4) * .21, .18, .16, .44,
                    glow if crystal % 2 == 0 else accent, 2)
            cylinder(interior_id + "_MemorySpringStone", 0, depth * .17,
                .10, .45, 1.15, stone, 20, .92)
            torus(interior_id + "_MemorySpringRune", 0, depth * .17, .48,
                .88, .075, rune)
            for mushroom in range(8):
                px = -width * .39 + (mushroom % 4) * width * .25
                py = -depth * .28 + (mushroom // 4) * depth * .45
                cylinder(interior_id + f"_CaveMushroomStem_{mushroom}",
                    px, py, .10, .34, .07, cloth, 8)
                ico(interior_id + f"_CaveMushroomCap_{mushroom}",
                    px, py, .40, .25, .21, .12, glow, 2)
        elif style == "watchtower":
            # The watch tower has a raised lookout deck and visible climbable stair run.
            box(interior_id + "_LowerWatchDesk", 0, depth * .25, .78,
                width * .42, .82, .18, wood, .03)
            for step in range(9):
                box(interior_id + f"_TowerStair_{step}",
                    -width * .34 + step * .34,
                    -depth * .25 + step * .28,
                    .18 + step * .22,
                    .86, .52, .14, stone if step % 2 else accent, .02)
            box(interior_id + "_UpperLookoutDeck", width * .23, depth * .20,
                2.35, width * .43, depth * .40, .22, wood, .04)
            for slit in range(4):
                px = -width * .32 + slit * width * .21
                box(interior_id + f"_ArrowSlit_{slit}", px, depth * .45,
                    wall_h * .70, .18, .12, 1.25, glass, .01)
            cylinder(interior_id + "_SignalBrazier", -width * .28, -depth * .27,
                .25, 1.55, .20, trim, 10, .08)
            ico(interior_id + "_SignalFlame", -width * .28, -depth * .27,
                1.68, .24, .24, .36, glow, 2)
        elif style == "forge":
            box(interior_id + "_AshenForgeFurnace", -width * .30, depth * .23, 1.20,
                2.1, 1.45, 1.9, stone, .07)
            box(interior_id + "_ForgeFireMouth", -width * .30, depth * .23 - .75, 1.48,
                1.0, .08, .86, glow, .025)
            for bar in range(7):
                cylinder(interior_id + f"_ForgeGrate_{bar}",
                    -width * .30 - .40 + bar * .13, depth * .23 - .81,
                    1.06, 1.68, .028, trim, 8)
            box(interior_id + "_ForgeAnvil", width * .29, depth * .20, .86,
                1.35, .90, .30, trim, .06)
            ico(interior_id + "_ForgeAnvilHorn", width * .29 + .60, depth * .20,
                1.05, .46, .20, .22, accent, 2)
            for ore in range(12):
                ico(interior_id + f"_ForgeOreStack_{ore}",
                    -width * .40 + (ore % 4) * .28,
                    -depth * .30 + (ore // 4) * .46, .28,
                    .18, .16, .14, glow if ore % 3 == 0 else accent, 1)
            box(interior_id + "_MoltenRunoffChannel", 0, -depth * .13, .20,
                .42, depth * .72, .09, glow, .018)
        elif style == "blueglass":
            for spike in range(14):
                angle = spike * math.tau / 14
                px = math.cos(angle) * (width * .39)
                py = math.sin(angle) * (depth * .37)
                cylinder(interior_id + f"_IceStalactite_{spike}",
                    px, py, wall_h * .55, wall_h + .42, .18, glow, 8, .015)
                ico(interior_id + f"_IceStalagmite_{spike}",
                    px * .82, py * .82, .40, .22, .22, .68, accent, 2)
            box(interior_id + "_FrozenWatcherMemorial", 0, depth * .24, 1.0,
                1.9, .72, 1.7, stone, .05)
            ico(interior_id + "_BlueglassHeart", 0, depth * .24,
                2.05, .34, .28, .58, glow, 2)
            for crystal in range(5):
                px = -width * .30 + crystal * width * .15
                ico(interior_id + f"_BlueglassCrystalCluster_{crystal}",
                    px, -depth * .26, .65, .25, .18, .82, glow, 2)
        elif style == "ferry":
            # A timber ferry cabin with keel ribs, wheel, cargo and mooring gear.
            box(interior_id + "_FerryDeck", 0, 0, .16, width * .88, depth * .78, .18, wood, .04)
            for rib in range(7):
                px = -width * .40 + rib * width * .13
                box(interior_id + f"_FerryHullRib_{rib}", px, 0, .56,
                    .13, depth * .74, .80, trim, .025)
            box(interior_id + "_FerryCaptainConsole", 0, depth * .28, 1.05,
                width * .38, .55, .18, accent, .03)
            cylinder(interior_id + "_FerryWheelPost", 0, depth * .28,
                1.08, 2.05, .09, wood, 10)
            torus(interior_id + "_FerryHelmWheel", 0, depth * .28, 2.05,
                .52, .045, trim)
            for barrel in range(5):
                px = -width * .34 + barrel * width * .17
                cylinder(interior_id + f"_FerryCargoBarrel_{barrel}",
                    px, -depth * .24, .18, .78, .26, cloth, 10, .20)
                torus(interior_id + f"_FerryBarrelHoop_{barrel}",
                    px, -depth * .24, .45, .24, .028, accent)
            for rope in (-1, 1):
                cylinder(interior_id + f"_FerryMooringPost_{rope}",
                    rope * width * .40, -depth * .33, .15, 1.75, .08, wood, 8)
        elif style == "chapel":
            box(interior_id + "_DrownedChapelAltar", 0, depth * .25, .88,
                width * .42, 1.1, .44, stone, .05)
            for column in (-1, 1):
                px = column * width * .34
                cylinder(interior_id + f"_ChapelPillar_{column}", px, depth * .25,
                    .15, wall_h + .25, .22, trim, 12)
                torus(interior_id + f"_ChapelPillarHalo_{column}", px, depth * .25,
                    wall_h * .62, .34, .05, glow)
            box(interior_id + "_ChapelWaterBasin", 0, -depth * .20, .24,
                width * .55, 1.15, .12, glass, .02)
            torus(interior_id + "_ChapelWaterRune", 0, -depth * .20, .32,
                1.65, .07, rune)
            for candle in range(8):
                px = -width * .38 + candle * width * .108
                cylinder(interior_id + f"_ChapelCandle_{candle}",
                    px, depth * .12, .15, .62, .035, accent, 8)
                ico(interior_id + f"_ChapelCandleGlow_{candle}",
                    px, depth * .12, .76, .06, .06, .12, glow, 1)
        elif style == "archive":
            for shelf in range(5):
                px = -width * .40 + shelf * width * .20
                box(interior_id + f"_ArchiveBookcase_{shelf}", px, depth * .34,
                    wall_h * .47, .86, .48, wall_h * .78, wood, .025)
                for level in range(4):
                    for book in range(4):
                        by = depth * .34 - .255 + level * .0
                        bz = .48 + level * .50
                        box(interior_id + f"_ArchiveVolume_{shelf}_{level}_{book}",
                            px - .30 + book * .20, by, bz,
                            .13, .18, .36, cloth if (shelf + book) % 2 else accent, .008)
            box(interior_id + "_ArchiveResearchDesk", 0, -depth * .18, .88,
                width * .38, 1.0, .16, stone, .025)
            for scroll in range(6):
                cylinder(interior_id + f"_ArchiveScroll_{scroll}",
                    -width * .15 + scroll * width * .06, -depth * .18,
                    1.0, 1.18, .055, cloth, 8)
        elif style == "vault":
            box(interior_id + "_VoidVaultDais", 0, 0, .25,
                width * .52, depth * .52, .34, stone, .06)
            cylinder(interior_id + "_VoidRelicPedestal", 0, 0, .42, 1.48,
                .55, accent, 16, .38)
            ico(interior_id + "_VoidRelic", 0, 0, 2.05,
                .48, .38, .78, glow, 2)
            for ring in range(3):
                torus(interior_id + f"_VaultConcentricRune_{ring}", 0, 0,
                    .48 + ring * .08, 1.55 + ring * .38, .045, rune)
            for obelisk in range(4):
                angle = obelisk * math.pi * .5
                px = math.cos(angle) * width * .38
                py = math.sin(angle) * depth * .34
                cylinder(interior_id + f"_VaultObelisk_{obelisk}",
                    px, py, .15, wall_h + .50, .23, trim, 10, .09)
                ico(interior_id + f"_VaultObeliskGem_{obelisk}",
                    px, py, wall_h * .64, .18, .18, .32, glow, 2)
        elif style == "throne":
            box(interior_id + "_ThroneDais_Lower", 0, depth * .30, .22,
                width * .52, depth * .27, .30, stone, .06)
            box(interior_id + "_ThroneDais_Upper", 0, depth * .30, .52,
                width * .39, depth * .20, .30, accent, .045)
            box(interior_id + "_VoidThroneSeat", 0, depth * .36, 1.45,
                2.25, .95, 1.65, wood, .045)
            box(interior_id + "_ThroneBack", 0, depth * .42, 2.65,
                1.75, .20, 1.25, cloth, .035)
            for spike in (-1, 0, 1):
                ico(interior_id + f"_ThroneSpine_{spike}", spike * .62,
                    depth * .42, 3.37, .20, .19, .75, trim, 2)
            for column in (-1, 1):
                cylinder(interior_id + f"_ThroneColumn_{column}", column * width * .39,
                    depth * .25, .2, height * .92, .34, trim, 12)
                torus(interior_id + f"_ThroneColumnRune_{column}", column * width * .39,
                    depth * .25, height * .65, .48, .06, glow)
            for rune_index in range(8):
                angle = rune_index * math.tau / 8
                ico(interior_id + f"_ThroneFloorRune_{rune_index}", math.cos(angle) * 2.15,
                    math.sin(angle) * 1.45, .19, .18, .18, .06, glow, 1)

        # Repeated small storytelling props: lanterns, chests, urns, ledgers and wall runes.
        for lantern in (-1, 1):
            cylinder(interior_id + f"_LanternStem_{lantern}", lantern * width * .39,
                -depth * .14, 1.9, wall_h * .87, .045, trim, 8)
            ico(interior_id + f"_LanternFlame_{lantern}", lantern * width * .39,
                -depth * .14, wall_h * .78, .12, .12, .24, glow, 2)
            box(interior_id + f"_WallRunePlate_{lantern}", lantern * width * .39,
                depth * .39, wall_h * .50, .48, .12, .88, accent, .025)
        for jar in range(5):
            lx = -width * .36 + jar * width * .18
            cylinder(interior_id + f"_StorageUrn_{jar}", lx, -depth * .32,
                .12, .78 + (jar % 2) * .13, .22, cloth if jar % 2 else stone, 10, .17)
            torus(interior_id + f"_UrnLip_{jar}", lx, -depth * .32,
                .77 + (jar % 2) * .13, .18, .035, accent)
        for banner in range(3):
            lx = -width * .28 + banner * width * .28
            box(interior_id + f"_HallPennant_{banner}", lx, depth * .43,
                wall_h * .70, .58, .05, 1.1, cloth, .012)
            ico(interior_id + f"_PennantSigil_{banner}", lx, depth * .39,
                wall_h * .71, .14, .055, .24, rune, 1)

        bpy.context.view_layer.update()
        component_count = len(objects)
        combined = region_art.join_region_meshes(
            collection, objects, interior_id + "_Interior_Geometry")
        combined["eotr_asset_role"] = "Walk-in furnished regional interior with real doorway and window openings"
        combined["eotr_region"] = region_id
        combined["eotr_interior_id"] = interior_id
        combined["eotr_component_count_before_join"] = component_count
        combined["eotr_original_region_master_modified"] = False

        file_name = f"EOTR_{short_name}_AAA_{interior_id}.fbx"
        filepath = output / file_name
        region_art.export_fbx(filepath, combined)

        vertices = len(combined.data.vertices)
        triangles = sum(len(poly.vertices) - 2 for poly in combined.data.polygons)
        materials = sorted({material.name for material in combined.data.materials if material})
        if component_count < 75 or vertices < 1500 or triangles < 1200 or len(materials) < 8:
            raise RuntimeError(
                f"{interior_id} failed art minimums: components={component_count}, "
                f"vertices={vertices}, triangles={triangles}, materials={len(materials)}")
        if not filepath.is_file() or filepath.stat().st_size < 4096:
            raise RuntimeError("Missing or undersized interior FBX: " + str(filepath))

        records.append({
            "region_id": region_id,
            "short_name": short_name,
            "interior_id": interior_id,
            "style": style,
            "path": file_name,
            "sha256": sha256(filepath),
            "bytes": filepath.stat().st_size,
            "component_count_before_join": component_count,
            "vertices": vertices,
            "triangles": triangles,
            "material_count": len(materials),
            "materials": materials,
            "world_origin_blender": [x, source_y, ground],
            "walkable_door_width_m": round(door_half * 2, 3),
        })

    gate_records = build_void_vault_gate_art(region_art, root, output.parent)

    source_copy = root / args.source_dir / "EOTR_AAA_Regional_Interior_Source.blend"
    source_copy.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(source_copy))
    manifest = {
        "project": "ECHOES OF THE RIFT",
        "pipeline": "Additive AAA region Blender source -> furnished regional interiors -> FBX -> Godot Mobile",
        "blender_version": bpy.app.version_string,
        "source_region_master": opened_source.relative_to(root).as_posix(),
        "source_region_master_modified": False,
        "source_region_master_sha256": source_hash,
        "source_blend": {
            "path": source_copy.relative_to(root).as_posix(),
            "sha256": sha256(source_copy),
            "bytes": source_copy.stat().st_size,
        },
        "license": "Original procedural interior and story-gate geometry authored in this repository; no external art assets used.",
        "assets": records,
        "story_gate_assets": gate_records,
    }
    manifest_path = root / args.source_dir / "EOTR_Regional_Interior_Manifest.json"
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    if len(records) != 15:
        raise RuntimeError(f"Expected fifteen regional interiors and story dungeons, got {len(records)}.")
    if len(gate_records) != 2:
        raise RuntimeError(f"Expected two authored Void Vault gate assets, got {len(gate_records)}.")
    for item in records:
        path = output / item["path"]
        if not path.is_file() or sha256(path) != item["sha256"]:
            raise RuntimeError("Interior hash validation failed: " + str(path))
    if sha256(opened_source) != source_hash:
        raise RuntimeError("The additive region source was modified during interior generation.")

    print("EOTR_REGIONAL_INTERIORS_OK=15")
    print("EOTR_VOID_VAULT_GATE_ASSETS_OK=2")
    print("EOTR_REGIONAL_INTERIOR_COMPONENTS=" + str(sum(x["component_count_before_join"] for x in records)))
    print("EOTR_REGIONAL_INTERIOR_VERTICES=" + str(sum(x["vertices"] for x in records)))
    print("EOTR_REGIONAL_INTERIOR_SOURCE=" + str(source_copy))
    print("EOTR_REGIONAL_INTERIOR_MANIFEST=" + str(manifest_path))


if __name__ == "__main__":
    main()
