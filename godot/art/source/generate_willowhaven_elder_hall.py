#!/usr/bin/env python3
"""Author Willowhaven's furnished walk-in elder hall as an additive Godot FBX.

The input is the region-expanded copy of the preserved Blender master. This script
does not alter or save that input file. It creates an isolated source collection,
exports one joined material-rich FBX and records a reproducible hash manifest.
"""
from __future__ import annotations

import hashlib
import json
import math
import sys
from pathlib import Path

import bpy

PINNED_BLENDER = (5, 2, 5)
EXPECTED_SOURCE = "EOTR_AAA_Region_Expansion_Source.blend"
OUTPUT_RELATIVE = Path("godot/art/verdant_reach/EOTR_VerdantReach_WillowhavenElderHall.fbx")
MANIFEST_RELATIVE = Path("godot/art/source/EOTR_WillowhavenElderHall_Manifest.json")


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def main() -> None:
    if tuple(bpy.app.version) != PINNED_BLENDER:
        raise RuntimeError("Expected Blender %s, got %s" % (PINNED_BLENDER, tuple(bpy.app.version)))

    root = Path.cwd().resolve()
    source_blend = Path(bpy.data.filepath).resolve()
    if not source_blend.is_file() or source_blend.name != EXPECTED_SOURCE:
        raise RuntimeError(
            "Open the additive region-expanded Blender source before authoring Willowhaven: "
            + str(source_blend)
        )

    sys.path.insert(0, str(root / "godot/art/source"))
    import generate_region_expansions as art

    source_hash_before = sha256(source_blend)
    centre_y = 8.0
    ground = (
        math.cos(centre_y * .27) * .18 +
        math.sin(centre_y * .18) * .11
    ) * .35

    collection_name = "EOTR_Willowhaven_ElderHall"
    if bpy.data.collections.get(collection_name) is not None:
        raise RuntimeError("Willowhaven source collection already exists; refusing duplicate geometry.")
    collection = art.make_collection(collection_name)
    objects = []

    wood = art.pbr_material("Willowhaven_Wood_Bark", (.24, .105, .047, 1), .025, .84)
    light_wood = art.pbr_material("Willowhaven_LightWood", (.46, .235, .095, 1), .015, .78)
    dark_wood = art.pbr_material("Willowhaven_DarkWood_Bark", (.105, .047, .027, 1), .025, .91)
    stone = art.pbr_material("Willowhaven_Stone_Terrain", (.22, .29, .24, 1), .08, .90)
    bronze = art.pbr_material("Willowhaven_Bronze_Metal", (.57, .36, .13, 1), .72, .31)
    leaf = art.pbr_material("Willowhaven_Leaf_Foliage", (.15, .36, .12, 1), .015, .94)
    leaf_light = art.pbr_material("Willowhaven_Leaf_Foliage_Light", (.28, .48, .16, 1), .01, .89)
    cloth = art.pbr_material("Willowhaven_Cloth", (.30, .20, .105, 1), .015, .96)
    warm_glow = art.pbr_material(
        "Willowhaven_Crystal_Ember", (1.0, .43, .12, 1), .0, .24,
        emission=(1.0, .28, .065, 1), emission_strength=1.5)
    glass = art.pbr_material("Willowhaven_Glass", (.20, .51, .53, .42), .12, .15)

    def box(name, x, dy, z, sx, sy, sz, material, bevel=.035, rotation=(0.0, 0.0, 0.0)):
        bpy.ops.mesh.primitive_cube_add(
            size=1.0, location=(x, centre_y + dy, ground + z))
        obj = art.move_to_collection(bpy.context.object, collection)
        obj.name = name
        obj.scale = (sx, sy, sz)
        obj.rotation_euler = rotation
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        if material:
            obj.data.materials.append(material)
        if bevel > 0.0:
            modifier = obj.modifiers.new("Hand-crafted timber and stone edge", "BEVEL")
            modifier.width = bevel
            modifier.segments = 2
            modifier.limit_method = "ANGLE"
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.modifier_apply(modifier=modifier.name)
        obj["eotr_authored_component"] = True
        objects.append(obj)
        return obj

    def cylinder(name, x, dy, z0, z1, radius, material, vertices=12, radius_top=None):
        obj = art.primitive_cylinder(
            name, (x, centre_y + dy, ground + z0), (x, centre_y + dy, ground + z1),
            radius, material, collection,
            radius_top=radius if radius_top is None else radius_top,
            vertices=vertices)
        obj["eotr_authored_component"] = True
        objects.append(obj)
        return obj

    def ico(name, x, dy, z, sx, sy, sz, material, subdivisions=2):
        obj = art.primitive_ico(
            name, (x, centre_y + dy, ground + z), (sx, sy, sz),
            material, collection, subdivisions=subdivisions)
        obj["eotr_authored_component"] = True
        objects.append(obj)
        return obj

    def torus(name, x, dy, z, major, minor, material, rotation=(0.0, 0.0, 0.0)):
        obj = art.primitive_torus(
            name, (x, centre_y + dy, ground + z), major, minor,
            material, collection, rotation=rotation)
        obj["eotr_authored_component"] = True
        objects.append(obj)
        return obj

    # Elevated stone plinth, timber floor and thirteen individually dressed boards.
    box("Willowhaven_StoneFoundation", 0, 0, .29, 9.7, 8.3, .58, stone, .09)
    box("Willowhaven_TimberFloor", 0, 0, .66, 8.95, 7.55, .16, light_wood, .025)
    for plank in range(13):
        x = -4.12 + plank * .687
        box("Willowhaven_FloorBoard_%02d" % plank, x, 0, .755,
            .62, 7.35, .045, wood if plank % 3 == 0 else light_wood, .012)

    # Carved corner supports and two living canopy trees frame the timber hall.
    for x in (-4.12, 4.12):
        for dy in (-3.32, 3.32):
            cylinder("Willowhaven_CornerPost_%s_%s" % (x, dy),
                     x, dy, .72, 4.62, .19, wood, vertices=10)
            box("Willowhaven_PostBase_%s_%s" % (x, dy),
                x, dy, .93, .58, .58, .34, stone, .05)
            box("Willowhaven_PostCapital_%s_%s" % (x, dy),
                x, dy, 4.52, .48, .48, .28, bronze, .035)
    for x in (-5.25, 5.25):
        cylinder("Willowhaven_LivingTreeTrunk_%s" % x,
                 x, .15, .1, 7.3, .43, dark_wood, vertices=10, radius_top=.24)
        ico("Willowhaven_LivingCanopy_%s_A" % x,
            x, .15, 7.55, 2.3, 2.0, 1.35, leaf, 2)
        ico("Willowhaven_LivingCanopy_%s_B" % x,
            x + (-.65 if x < 0 else .65), -1.0, 7.15,
            1.65, 1.7, 1.1, leaf_light, 2)

    # Rear wall with a true window opening, not a window texture on a solid wall.
    rear_y = 3.68
    box("Willowhaven_RearWall_Left", -2.55, rear_y, 2.4, 3.7, .18, 3.45, wood, .025)
    box("Willowhaven_RearWall_Right", 2.55, rear_y, 2.4, 3.7, .18, 3.45, wood, .025)
    box("Willowhaven_RearWindowSill", 0, rear_y, 1.48, 1.42, .20, .18, light_wood, .02)
    box("Willowhaven_RearWindowLintel", 0, rear_y, 3.48, 1.52, .20, .18, light_wood, .02)
    for x in (-.71, .71):
        box("Willowhaven_RearWindowJamb_%s" % x,
            x, rear_y, 2.48, .16, .20, 1.82, bronze, .015)
    box("Willowhaven_RearWindowGlass", 0, rear_y + .015, 2.48,
        1.24, .035, 1.72, glass, .005)

    # Side walls are split around two proper window voids on both sides.
    window_offsets = (-.9, 1.1)
    side_segments = ((-3.575, -1.375), (-.425, .625), (1.575, 3.575))
    for side in (-1, 1):
        x = side * 4.34
        for index, (start, end) in enumerate(side_segments):
            box("Willowhaven_SideWall_%s_%s" % (side, index),
                x, (start + end) * .5, 2.4,
                .18, end - start, 3.45, wood, .025)
        for window, dy in enumerate(window_offsets):
            box("Willowhaven_SideWindowLower_%s_%s" % (side, window),
                x, dy, 1.21, .18, .95, 1.07, wood, .015)
            box("Willowhaven_SideWindowUpper_%s_%s" % (side, window),
                x, dy, 3.65, .18, .95, .95, wood, .015)
            for sign in (-1, 1):
                box("Willowhaven_SideWindowJamb_%s_%s_%s" % (side, window, sign),
                    x, dy + sign * .475, 2.46, .22, .12, 1.42, bronze, .012)
            box("Willowhaven_SideWindowSill_%s_%s" % (side, window),
                x, dy, 1.75, .22, .95, .14, light_wood, .015)
            box("Willowhaven_SideWindowLintel_%s_%s" % (side, window),
                x, dy, 3.17, .22, .95, .14, light_wood, .015)
            box("Willowhaven_SideWindowGlass_%s_%s" % (side, window),
                x - side * .02, dy, 2.46, .035, .78, 1.15, glass, .004)

    # Front wall panels leave a clear 2.15 metre doorway and two open door leaves.
    front_y = -3.68
    box("Willowhaven_FrontWall_Left", -2.82, front_y, 2.4, 3.0, .18, 3.45, wood, .025)
    box("Willowhaven_FrontWall_Right", 2.82, front_y, 2.4, 3.0, .18, 3.45, wood, .025)
    box("Willowhaven_DoorHeader", 0, front_y, 4.04, 2.45, .24, .42, dark_wood, .025)
    for side in (-1, 1):
        box("Willowhaven_DoorFrame_%s" % side,
            side * 1.12, front_y - .06, 2.33, .18, .22, 3.30, bronze, .015)
        box("Willowhaven_OpenDoor_%s" % side,
            side * 1.04, front_y + .50, 2.25, .92, .11, 2.55,
            dark_wood, .025, (0.0, 0.0, side * .78))
    box("Willowhaven_DoorBronzePlaque", 0, front_y - .12, 3.18,
        .55, .035, .22, bronze, .012)
    torus("Willowhaven_DoorEmblemRing", 0, front_y - .15, 3.18,
          .16, .026, warm_glow, (math.pi / 2.0, 0.0, 0.0))
    ico("Willowhaven_DoorEmblemCore", 0, front_y - .18, 3.18,
        .065, .035, .085, warm_glow, 1)

    # Gabled canopy, ridge beam, bronze rafters and shingled roof courses.
    for side in (-1, 1):
        box("Willowhaven_RoofWing_%s" % side,
            side * 2.28, 0, 4.72, 4.95, 8.05, .30,
            dark_wood, .045, (0.0, -side * .235, 0.0))
        for row in range(3):
            x = side * (1.0 + row * 1.05)
            for tile in range(5):
                depth = -3.05 + tile * 1.5
                box("Willowhaven_RoofShingle_%s_%s_%s" % (side, row, tile),
                    x, -depth, 4.86 - row * .34, 1.03, 1.38, .075,
                    light_wood if (row + tile) % 3 == 0 else wood,
                    .015, (0.0, -side * .235, 0.0))
        for depth in (-2.6, 0.0, 2.6):
            box("Willowhaven_Rafter_%s_%s" % (side, depth),
                side * 2.15, -depth, 4.42, .16, .16, .18,
                bronze, .01, (0.0, -side * .235, 0.0))
    box("Willowhaven_RoofRidge", 0, 0, 5.27, .34, 8.2, .36, bronze, .04)
    for dy in (-3.5, 3.5):
        box("Willowhaven_EaveTrim_%s" % dy,
            0, dy, 4.1, 9.0, .18, .18, bronze, .02)

    # Elder's writing table, illuminated root map and engraved route lines.
    box("Willowhaven_ElderTable", 1.6, .4, 1.42, 2.25, 1.45, .17, dark_wood, .035)
    for x in (.8, 2.4):
        for depth in (-1.0, .2):
            box("Willowhaven_ElderTableLeg_%s_%s" % (x, depth),
                x, -depth, 1.02, .16, .16, .78, wood, .018)
    box("Willowhaven_RootMapBoard", 1.6, .4, 1.53, 1.75, 1.0, .025, cloth, .005)
    for route in range(6):
        x = .92 + route * .26
        dy = -(-.62 + math.sin(route * .7) * .22)
        box("Willowhaven_RootMapRoute_%s" % route,
            x, dy, 1.55, .035, .58, .012, bronze, .003)

    # Four archive levels with bronze shelf lips and individually bound volumes.
    box("Willowhaven_ArchiveCabinet", -3.35, 2.05, 2.05, .72, 1.35, 2.45, dark_wood, .035)
    for shelf in range(4):
        z = 1.2 + shelf * .52
        box("Willowhaven_ArchiveShelf_%s" % shelf,
            -2.94, 2.05, z, .09, 1.15, .06, bronze, .008)
        for book in range(4):
            dy = 2.45 - book * .26
            box("Willowhaven_ArchiveVolume_%s_%s" % (shelf, book),
                -2.86, dy, z + .16, .14, .20, .32,
                cloth if book % 2 == 0 else leaf, .015)

    # Hearth alcove: stone cheeks, dark mantle, emissive ember and stacked logs.
    box("Willowhaven_HearthStone", 0, 2.95, 1.12, 2.25, .60, .85, stone, .06)
    box("Willowhaven_HearthMantle", 0, 2.95, 2.40, 2.45, .72, .18, dark_wood, .035)
    box("Willowhaven_HearthFire", 0, 2.58, 1.65, .65, .12, .12, warm_glow, .025)
    for log in range(3):
        cylinder("Willowhaven_HearthLog_%s" % log,
                 -.34 + log * .24, 2.62, 1.37, 1.52, .065, dark_wood, vertices=8)

    # Sleeping alcove with carved frame, mattress, pillow, blanket and headboard.
    box("Willowhaven_BedBase", -2.5, -.2, 1.04, 2.4, 1.45, .35, dark_wood, .035)
    box("Willowhaven_BedMattress", -2.5, -.2, 1.29, 2.22, 1.30, .16, cloth, .025)
    box("Willowhaven_BedHeadboard", -2.5, .52, 1.57, 2.35, .14, .66, light_wood, .035)
    box("Willowhaven_BedCover", -2.5, -.32, 1.41, 2.1, .90, .10, leaf, .02)
    for pillow in (-.65, 0.0, .65):
        ico("Willowhaven_BedPillow_%s" % pillow,
            -2.5 + pillow, .18, 1.53, .38, .25, .11, cloth, 2)

    # Provision chest with fitted lid, forged clasp and two hinges.
    box("Willowhaven_ProvisionChest", 3.28, 2.55, 1.18, .92, .90, .76, dark_wood, .04)
    box("Willowhaven_ProvisionChestLid", 3.28, 2.55, 1.60, .98, .94, .13, light_wood, .035)
    box("Willowhaven_ProvisionChestClasp", 3.28, 2.99, 1.45, .17, .045, .28, bronze, .012)
    for side in (-1, 1):
        cylinder("Willowhaven_ChestHinge_%s" % side,
                 3.28 + side * .30, 3.0, 1.60, 1.73, .032, bronze, vertices=8)

    # Drying herb bundles hang from a ceiling rail.
    for herb in range(5):
        x = -1.7 + herb * .7
        cylinder("Willowhaven_HangingHerbStem_%s" % herb,
                 x, -2.4, 3.60, 4.20, .035, leaf, vertices=6, radius_top=.018)
        for leaf_index in range(3):
            ico("Willowhaven_HangingHerbLeaf_%s_%s" % (herb, leaf_index),
                x + (leaf_index - 1) * .11, -2.4, 3.68 + leaf_index * .10,
                .10, .07, .18, leaf_light if leaf_index % 2 == 0 else leaf, 1)

    # Woven entry rug and two carved benches.
    box("Willowhaven_EntryWovenRug", 0, -1.55, .80, 2.6, 1.55, .035, cloth, .02)
    for index, x in enumerate((-2.2, 2.2)):
        box("Willowhaven_BenchSeat_%s" % index,
            x, .1, 1.03, 1.65, .55, .16, light_wood, .025)
        for leg in (-.62, .62):
            box("Willowhaven_BenchLeg_%s_%s" % (index, leg),
                x + leg, -.1, .82, .13, .13, .45, dark_wood, .012)
        box("Willowhaven_BenchBack_%s" % index,
            x, .35, 1.43, 1.65, .12, .66, wood, .025)

    # Porch, bronze rails and four stone-and-timber approach steps.
    box("Willowhaven_FrontPorch", 0, -4.38, .50, 5.1, 2.35, .30, light_wood, .04)
    for step in range(4):
        depth = 5.45 + step * .56
        box("Willowhaven_PorchStep_%s" % step,
            0, -depth, .39 - step * .09, 3.8 - step * .22, .55, .18,
            stone if step % 2 == 0 else wood, .025)
    for x in (-2.4, 2.4):
        box("Willowhaven_PorchRailPost_%s" % x,
            x, -5.0, .98, .16, .16, .90, wood, .02)
        box("Willowhaven_PorchRail_%s" % x,
            x, -5.0, 1.30, .16, 1.9, .14, bronze, .02)

    # Herb planters, foliage clusters, rune pillars and a small timber-roofed well.
    for planter in range(3):
        x = -5.2 + planter * 1.0
        box("Willowhaven_HerbPlanter_%s" % planter,
            x, 3.2, .40, .75, 1.15, .36, dark_wood, .035)
        for leaf_index in range(4):
            ico("Willowhaven_HerbPlant_%s_%s" % (planter, leaf_index),
                x - .25 + leaf_index * .16, 3.0 + (leaf_index % 2) * .25, .83,
                .15, .13, .42, leaf_light if leaf_index % 2 == 0 else leaf, 1)

    for marker in range(3):
        x = 4.9 + marker * .42
        cylinder("Willowhaven_GardenRunePost_%s" % marker,
                 x, 2.0, .05, 2.45, .085, stone, vertices=8, radius_top=.065)
        torus("Willowhaven_GardenRuneRing_%s" % marker,
              x, 2.0, 1.75, .15, .04, bronze, (math.pi / 2.0, 0.0, 0.0))
        ico("Willowhaven_GardenRuneCore_%s" % marker,
            x, 1.95, 1.75, .055, .035, .07, warm_glow, 1)

    cylinder("Willowhaven_GardenWell_Base", 5.5, 1.0, .08, .72, .88, stone, vertices=16, radius_top=.78)
    torus("Willowhaven_GardenWell_Rim", 5.5, 1.0, .76, .72, .10, bronze)
    cylinder("Willowhaven_GardenWell_Post_L", 4.9, 1.0, .72, 2.75, .075, dark_wood, vertices=8)
    cylinder("Willowhaven_GardenWell_Post_R", 6.1, 1.0, .72, 2.75, .075, dark_wood, vertices=8)
    box("Willowhaven_GardenWell_Roof", 5.5, 1.0, 2.83, 1.65, 1.25, .14, dark_wood, .025)
    cylinder("Willowhaven_GardenWell_Rope", 5.5, 1.0, 1.3, 2.1, .025, cloth, vertices=6)

    # Hand-laid approach stones and carved village sign.
    for stone_index in range(9):
        depth = 6.75 + stone_index * .78
        x = math.sin(stone_index * .56) * .62
        ico("Willowhaven_ApproachStone_%s" % stone_index,
            x, -depth, .10, .55, .34, .09, stone, 1)
    cylinder("Willowhaven_SignPost", -5.8, -4.8, .15, 2.65, .09, dark_wood, vertices=8)
    box("Willowhaven_SignBoard", -5.8, -4.8, 2.25, 1.35, .16, .62, light_wood, .035)
    box("Willowhaven_SignInlay", -5.8, -4.91, 2.25, .95, .025, .26, bronze, .012)
    torus("Willowhaven_SignRune", -5.8, -5.0, 2.25, .16, .025,
          warm_glow, (math.pi / 2.0, 0.0, 0.0))

    # One imported source mesh; Godot derives a static trimesh without hiding it.
    bpy.context.view_layer.update()
    component_count = len(objects)
    combined = art.join_region_meshes(
        collection, objects, "EOTR_WillowhavenElderHall_Geometry")
    combined["eotr_asset_role"] = "Walk-in village hall with furnished interior, garden and open entrance"
    combined["eotr_region"] = "verdant_reach"
    combined["eotr_door_clear_width_m"] = 2.15
    combined["eotr_original_region_master_modified"] = False
    combined["eotr_collision_policy"] = "Godot derives one static trimesh from visible FBX geometry"
    combined["eotr_component_count_before_join"] = component_count

    output = root / OUTPUT_RELATIVE
    output.parent.mkdir(parents=True, exist_ok=True)
    if output.exists():
        output.unlink()
    art.export_fbx(output, combined)

    if sha256(source_blend) != source_hash_before:
        raise RuntimeError("The additive region-expanded Blender source changed during Willowhaven export.")

    vertices = len(combined.data.vertices)
    triangles = sum(len(poly.vertices) - 2 for poly in combined.data.polygons)
    materials = sorted({material.name for material in combined.data.materials if material})
    if component_count < 100 or vertices < 1800 or triangles < 1200 or len(materials) < 8:
        raise RuntimeError(
            "Willowhaven failed geometry/material minimums: components=%s vertices=%s triangles=%s materials=%s"
            % (component_count, vertices, triangles, len(materials))
        )
    if not output.is_file() or output.stat().st_size < 4096:
        raise RuntimeError("Willowhaven FBX is missing or unexpectedly small.")

    manifest = {
        "project": "ECHOES OF THE RIFT",
        "asset": "Willowhaven Elder Hall",
        "region": "verdant_reach",
        "path": OUTPUT_RELATIVE.as_posix(),
        "sha256": sha256(output),
        "bytes": output.stat().st_size,
        "blender_version": bpy.app.version_string,
        "source_blend": source_blend.relative_to(root).as_posix(),
        "source_blend_sha256": source_hash_before,
        "source_blend_modified": False,
        "component_count_before_join": component_count,
        "vertices": vertices,
        "triangles": triangles,
        "material_count": len(materials),
        "materials": materials,
        "door_clear_width_m": 2.15,
        "import_profile": "willowhaven_interior",
        "collision_policy": "visible FBX geometry retained; Godot derives one static trimesh collider"
    }
    manifest_path = root / MANIFEST_RELATIVE
    manifest_path.parent.mkdir(parents=True, exist_ok=True)
    manifest_path.write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8")

    print(
        "EOTR_WILLOWHAVEN_HALL_OK components=%s vertices=%s triangles=%s materials=%s bytes=%s"
        % (component_count, vertices, triangles, len(materials), output.stat().st_size)
    )


if __name__ == "__main__":
    main()
