#!/usr/bin/env python3
"""Author seven walk-in, furnished regional interiors for ECHOES OF THE RIFT.

The additive AAA region Blender copy is the only input. The protected master
scene and previously committed hero/region/actor FBXs are never rewritten.
Each output is a separate visible FBX with a single joined mesh; Godot's
post-import profile derives a static trimesh collider without hiding geometry.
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
    ("ember_scar", "EmberScar", "AshwatchInterior", 38.0, 34.0, 0.73, 7.0, 5.9, 4.55, "ashwatch"),
    ("ember_scar", "EmberScar", "ObsidianMineInterior", -40.0, 34.0, 0.68, 7.0, 5.2, 3.65, "mine"),
    ("frostveil", "Frostveil", "WindwardMonasteryInterior", -39.0, 36.0, 0.595, 8.7, 7.0, 5.25, "monastery"),
    ("frostveil", "Frostveil", "ObservatoryShelterInterior", 27.2, -36.0, 0.64, 7.2, 5.2, 3.8, "observatory"),
    ("hollow_citadel", "HollowCitadel", "OuterOssuaryInterior", 39.0, 36.0, 0.575, 10.8, 8.5, 4.5, "ossuary"),
    ("hollow_citadel", "HollowCitadel", "OuterWatchInterior", -40.0, -36.0, 0.725, 5.7, 4.8, 4.0, "watch"),
    ("hollow_citadel", "HollowCitadel", "HollowKeepThroneHall", 0.0, 7.0, 1.555, 11.6, 8.8, 6.25, "throne"),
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
        ground = region_art.terrain_height(region_id, x, source_y, 260611)
        floor = ground + floor_offset
        objects = []

        if region_id == "ember_scar":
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
        "license": "Original procedural interior geometry authored in this repository; no external art assets used.",
        "assets": records,
    }
    manifest_path = root / args.source_dir / "EOTR_Regional_Interior_Manifest.json"
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    if len(records) != 7:
        raise RuntimeError(f"Expected seven regional interiors, got {len(records)}.")
    for item in records:
        path = output / item["path"]
        if not path.is_file() or sha256(path) != item["sha256"]:
            raise RuntimeError("Interior hash validation failed: " + str(path))
    if sha256(opened_source) != source_hash:
        raise RuntimeError("The additive region source was modified during interior generation.")

    print("EOTR_REGIONAL_INTERIORS_OK=7")
    print("EOTR_REGIONAL_INTERIOR_COMPONENTS=" + str(sum(x["component_count_before_join"] for x in records)))
    print("EOTR_REGIONAL_INTERIOR_VERTICES=" + str(sum(x["vertices"] for x in records)))
    print("EOTR_REGIONAL_INTERIOR_SOURCE=" + str(source_copy))
    print("EOTR_REGIONAL_INTERIOR_MANIFEST=" + str(manifest_path))


if __name__ == "__main__":
    main()
