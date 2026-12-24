#!/usr/bin/env python3
"""Append five original, furnished regional settlements to the preserved EOTR Blender master.

The source master is read-only. This additive pass creates its own editable
settlement source copy and exports Godot-only FBX LOD/collision derivatives.
Blender 5.2.5 is pinned to match the main AAA region pipeline.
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
SETTLEMENTS = {
    "verdant_reach": {
        "short": "VerdantReach", "base": (.30,.42,.22,1), "stone": (.48,.55,.37,1),
        "shadow": (.12,.20,.12,1), "wood": (.24,.105,.045,1), "roof": (.16,.30,.12,1),
        "metal": (.50,.37,.16,1), "accent": (.28,.78,.38,1), "glow": (.24,.9,.5,1),
        "glass": (.25,.62,.49,1), "plaza": (.38,.42,.29,1),
        "buildings": [
            ("WillowHearth", -12,-9,"hall"), ("HerbalistHouse", 0,-14,"shop"),
            ("Woodwright", 12,-9,"workshop"), ("ElderHome", -12,9,"home"),
            ("CanopyShrine", 12,9,"shrine")
        ],
        "landmark": "Rootwell",
    },
    "ember_scar": {
        "short": "EmberScar", "base": (.23,.075,.035,1), "stone": (.34,.16,.095,1),
        "shadow": (.075,.027,.018,1), "wood": (.18,.065,.028,1), "roof": (.095,.035,.023,1),
        "metal": (.49,.23,.08,1), "accent": (.94,.28,.045,1), "glow": (1,.20,.025,1),
        "glass": (.55,.16,.035,1), "plaza": (.25,.105,.065,1),
        "buildings": [
            ("AshenHall", -12,-9,"hall"), ("CinderMarket", 0,-14,"shop"),
            ("ForgeWorkshop", 12,-9,"workshop"), ("AshfallInn", -12,9,"home"),
            ("EmberShrine", 12,9,"shrine")
        ],
        "landmark": "AshfallBeacon",
    },
    "frostveil": {
        "short": "Frostveil", "base": (.53,.68,.78,1), "stone": (.34,.52,.67,1),
        "shadow": (.12,.25,.38,1), "wood": (.16,.26,.34,1), "roof": (.70,.83,.91,1),
        "metal": (.55,.70,.82,1), "accent": (.39,.83,1,1), "glow": (.28,.78,1,1),
        "glass": (.45,.79,.95,1), "plaza": (.40,.59,.70,1),
        "buildings": [
            ("FrostholmHall", -12,-9,"hall"), ("ProvisionerLodge", 0,-14,"shop"),
            ("IcewrightWorkshop", 12,-9,"workshop"), ("SnowboundHome", -12,9,"home"),
            ("WindwardShrine", 12,9,"shrine")
        ],
        "landmark": "FrostholmBeacon",
    },
    "drowned_mire": {
        "short": "DrownedMire", "base": (.12,.22,.15,1), "stone": (.19,.28,.19,1),
        "shadow": (.035,.09,.072,1), "wood": (.25,.13,.065,1), "roof": (.17,.12,.07,1),
        "metal": (.37,.31,.17,1), "accent": (.65,.72,.25,1), "glow": (.35,.82,.37,1),
        "glass": (.20,.51,.36,1), "plaza": (.16,.29,.22,1),
        "buildings": [
            ("ReedwaterMarket", 18,-4,"shop"), ("FerryWardens", 24,-4,"hall"),
            ("NetmakerHouse", 18,4,"workshop"), ("MireHerbalist", 24,4,"home"),
            ("TideShrine", 21,10,"shrine")
        ],
        "landmark": "ReedwaterLantern",
    },
    "hollow_citadel": {
        "short": "HollowCitadel", "base": (.20,.21,.29,1), "stone": (.28,.30,.40,1),
        "shadow": (.06,.07,.12,1), "wood": (.12,.075,.07,1), "roof": (.11,.12,.19,1),
        "metal": (.48,.43,.57,1), "accent": (.63,.24,.88,1), "glow": (.78,.24,1,1),
        "glass": (.37,.20,.61,1), "plaza": (.17,.18,.25,1),
        "buildings": [
            ("LastVigilHall", -12,-11,"hall"), ("Quartermaster", 12,-11,"shop"),
            ("ArmourerRefuge", -13,-2,"workshop"), ("CaretakerHome", 13,-2,"home"),
            ("QuietChapel", 0,-25,"shrine")
        ],
        "landmark": "LastVigilOathstone",
    },
}


def parse_args():
    raw = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", default="godot/art/regions_aaa")
    parser.add_argument("--source-dir", default="Tools/Blender/Generated/Source")
    parser.add_argument("--seed", type=int, default=261224)
    return parser.parse_args(raw)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def git_blob_sha1(path: Path) -> str:
    data = path.read_bytes()
    digest = hashlib.sha1()
    digest.update(f"blob {len(data)}\0".encode("ascii"))
    digest.update(data)
    return digest.hexdigest()


def make_material(name, color, metallic=0.0, roughness=.65, emission=None, strength=0.0):
    material = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    material.diffuse_color = color
    material.use_nodes = True
    shader = material.node_tree.nodes.get("Principled BSDF")
    if shader:
        shader.inputs["Base Color"].default_value = color
        shader.inputs["Metallic"].default_value = metallic
        shader.inputs["Roughness"].default_value = roughness
        if emission is not None:
            socket = shader.inputs.get("Emission Color") or shader.inputs.get("Emission")
            if socket is not None:
                socket.default_value = emission
            if shader.inputs.get("Emission Strength") is not None:
                shader.inputs["Emission Strength"].default_value = strength
    return material


def move_to_collection(obj, collection):
    for owner in list(obj.users_collection):
        owner.objects.unlink(obj)
    collection.objects.link(obj)
    return obj


def cube(name, location, scale, material, collection, bevel=.035, rotation=(0,0,0), collision=True):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.scale = scale
    obj.rotation_euler = rotation
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if material:
        obj.data.materials.append(material)
    if bevel > 0:
        modifier = obj.modifiers.new("Hand-worn edge bevel", "BEVEL")
        modifier.width = min(bevel, min(scale) * .22)
        modifier.segments = 2
        modifier.limit_method = "ANGLE"
    obj["eotr_settlement_collision"] = bool(collision)
    return obj


def ico(name, location, scale, material, collection, subdivisions=2, collision=False):
    bpy.ops.mesh.primitive_ico_sphere_add(
        subdivisions=subdivisions, radius=1.0, location=location)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if material:
        obj.data.materials.append(material)
    obj["eotr_settlement_collision"] = bool(collision)
    return obj


def rod(name, start, end, radius, material, collection, top=None, vertices=10, collision=True):
    a, b = Vector(start), Vector(end)
    direction = b - a
    if direction.length < .0001:
        raise ValueError("Zero-length settlement beam: " + name)
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices, radius1=radius,
        radius2=radius if top is None else top,
        depth=direction.length, location=(a+b)*.5)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = direction.to_track_quat("Z", "Y")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if material:
        obj.data.materials.append(material)
    obj["eotr_settlement_collision"] = bool(collision)
    return obj


def torus(name, location, major, minor, material, collection, rotation=(0,0,0), collision=False):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=24, minor_segments=8,
        location=location, major_radius=major, minor_radius=minor)
    obj = move_to_collection(bpy.context.object, collection)
    obj.name = name
    obj.rotation_euler = rotation
    if material:
        obj.data.materials.append(material)
    obj["eotr_settlement_collision"] = bool(collision)
    return obj


def mesh_object(name, vertices, faces, material, collection, collision=False):
    data = bpy.data.meshes.new(name + "_Mesh")
    data.from_pydata(vertices, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    if material:
        data.materials.append(material)
    obj["eotr_settlement_collision"] = bool(collision)
    return obj


def terrain_height(region_id, x, y):
    if region_id == "verdant_reach":
        height = (math.sin(x * .31) * .22 +
                  math.cos(y * .27) * .18 +
                  math.sin((x + y) * .18) * .11)
        corridor = max(0.0, 1.0 - abs(x) / 3.6) * .65
        return height * (1.0 - corridor)
    if region_id == "ember_scar":
        ridges = .7 * math.sin(x * .22) + .42 * math.cos(y * .19)
        volcanic = 2.5 * math.exp(-((x-11)**2 + (y-5)**2) / 105)
        volcanic += 1.9 * math.exp(-((x+13)**2 + (y+8)**2) / 125)
        fissure = .85 * math.exp(-(x*x) / 8.5) * (.75 + .25 * math.sin(y*.28))
        return ridges + volcanic - fissure
    if region_id == "frostveil":
        ridge = 3.0 * math.exp(-((x-14)**2) / 72) + 3.6 * math.exp(-((x+13)**2) / 88)
        peaks = 1.1 * math.sin(y*.13 + x*.07) + .55 * math.cos(x*.22)
        bowl = -.65 * math.exp(-(x*x + y*y) / 160)
        return ridge + peaks + bowl
    if region_id == "drowned_mire":
        wetland = .22 * math.sin(x*.33) + .18 * math.cos(y*.28)
        islands = .75 * math.exp(-((x-10)**2 + (y+5)**2) / 75)
        islands += .65 * math.exp(-((x+12)**2 + (y-8)**2) / 92)
        channels = -.42 * math.exp(-(x*x) / 28) - .30 * math.exp(-((x-10)**2) / 18)
        return wetland + islands + channels
    fortress = .18 * math.sin(x*.19) + .16 * math.cos(y*.18)
    plateau = 1.1 * math.exp(-(x*x + y*y) / 410)
    moat = -.42 * math.exp(-((abs(x)-15)**2) / 9)
    return fortress + plateau + moat


def materials_for(region_id, cfg):
    prefix = "EOTR_" + cfg["short"] + "_Settlement_"
    return {
        "wall": make_material(prefix+"Wall", cfg["base"], .08, .82),
        "stone": make_material(prefix+"CutStone", cfg["stone"], .24, .73),
        "shadow": make_material(prefix+"ShadowStone", cfg["shadow"], .20, .78),
        "wood": make_material(prefix+"Timber", cfg["wood"], .12, .55),
        "roof": make_material(prefix+"Roof", cfg["roof"], .18, .48),
        "metal": make_material(prefix+"ForgedMetal", cfg["metal"], .78, .30),
        "accent": make_material(prefix+"Inlay", cfg["accent"], .45, .30),
        "glow": make_material(prefix+"LanternGlass", cfg["glow"], .20, .22, cfg["glow"], 1.7),
        "glass": make_material(prefix+"WindowGlass", cfg["glass"], .24, .16, cfg["glass"], .24),
        "floor": make_material(prefix+"Paving", cfg["plaza"], .05, .92),
    }


def local_point(cx, cy, yaw, lx, ly, z):
    c, s = math.cos(yaw), math.sin(yaw)
    return (cx + c*lx - s*ly, cy + s*lx + c*ly, z)


def local_box(props, collection, name, cx, cy, yaw, lx, ly, z, sx, sy, sz,
              material, bevel=.035, rotation=(0,0,0), collision=True):
    world = local_point(cx, cy, yaw, lx, ly, z)
    obj = cube(name, world, (sx,sy,sz), material, collection, bevel,
               (rotation[0], rotation[1], rotation[2] + yaw), collision)
    props.append(obj)
    return obj


def local_rod(props, collection, name, cx, cy, yaw, a, b, radius,
              material, top=None, vertices=8, collision=True):
    wa = local_point(cx, cy, yaw, a[0], a[1], a[2])
    wb = local_point(cx, cy, yaw, b[0], b[1], b[2])
    obj = rod(name, wa, wb, radius, material, collection, top, vertices, collision)
    props.append(obj)
    return obj


def make_gable_roof(name, cx, cy, yaw, ground, width, depth, wall_height,
                    peak_height, materials, collection, props):
    eave_z = ground + wall_height
    ridge_z = eave_z + peak_height
    half_w = width * .5 + .45
    half_d = depth * .5 + .48
    pitch = math.atan2(peak_height, half_w)
    slope_length = math.sqrt(half_w*half_w + peak_height*peak_height)
    for sign in (-1,1):
        lx = sign * half_w * .5
        mid_z = eave_z + peak_height * .5
        theta = -pitch if sign < 0 else pitch
        center = local_point(cx, cy, yaw, lx, 0, mid_z)
        props.append(cube(
            name + "_RoofPlane_" + str(sign), center,
            (slope_length, depth + .96, .22), materials["roof"], collection,
            .035, (0, theta, yaw), True))
        for edge_y in (-half_d, half_d):
            p1 = local_point(cx, cy, yaw, sign*half_w, edge_y, eave_z)
            p2 = local_point(cx, cy, yaw, 0, edge_y, ridge_z)
            local_rod(props, collection, name+"_Rafter_"+str(sign)+"_"+str(edge_y),
                      cx, cy, yaw, (sign*half_w,edge_y,eave_z), (0,edge_y,ridge_z),
                      .065, materials["wood"], .045, 7, True)
    local_rod(props, collection, name+"_RidgeBeam", cx, cy, yaw,
              (0,-half_d,ridge_z), (0,half_d,ridge_z),
              .095, materials["accent"], .07, 8, True)
    for side in (-1,1):
        local_rod(props, collection, name+"_EaveBeam_"+str(side), cx, cy, yaw,
                  (side*half_w,-half_d,eave_z-.04),
                  (side*half_w,half_d,eave_z-.04),
                  .10, materials["wood"], .075, 8, True)
    # Gable infill creates a crafted silhouette while leaving the front doorway open.
    front_y = -depth*.5 - .13
    for side in (-1,1):
        p = [
            local_point(cx,cy,yaw,0,front_y,eave_z),
            local_point(cx,cy,yaw,side*half_w,front_y,eave_z),
            local_point(cx,cy,yaw,0,front_y,ridge_z)
        ]
        obj = mesh_object(
            name+"_FrontGable_"+str(side), p, [(0,1,2)],
            materials["wall"], collection, True)
        props.append(obj)
        rear_y = depth*.5 + .13
        p2 = [
            local_point(cx,cy,yaw,0,rear_y,eave_z),
            local_point(cx,cy,yaw,side*half_w,rear_y,eave_z),
            local_point(cx,cy,yaw,0,rear_y,ridge_z)
        ]
        props.append(mesh_object(
            name+"_RearGable_"+str(side), p2, [(0,1,2)],
            materials["wall"], collection, True))




def add_regional_architecture(region_id, cfg, mats, collection, props,
                              collision_sources, name, cx, cy, yaw,
                              ground, width, depth, wall_h, kind, seed):
    """Build a recognisable biome-specific architectural silhouette."""
    rng = random.Random(seed)
    front_y = -depth * .5 - .16
    rear_y = depth * .5 + .16
    roof_z = ground + .18 + wall_h
    corner_x = width * .5 + .16
    corner_y = depth * .5 + .16

    if region_id == "verdant_reach":
        # Ancient root buttresses wrap the walls and rise into a living canopy.
        for sx in (-1, 1):
            for sy in (-1, 1):
                collision_sources.append(local_rod(
                    props, collection, name+f"_LivingRootButtress_{sx}_{sy}",
                    cx, cy, yaw,
                    (sx*corner_x, sy*corner_y, ground-.05),
                    (sx*(corner_x-.50), sy*(corner_y-.28), roof_z+1.08),
                    .20, mats["wood"], .075, 9, True))
                local_rod(
                    props, collection, name+f"_RootBranch_{sx}_{sy}",
                    cx, cy, yaw,
                    (sx*(corner_x-.50), sy*(corner_y-.28), roof_z+.72),
                    (sx*.12, sy*(depth*.34), roof_z+1.52),
                    .105, mats["accent"], .035, 8, False)
                leaf = ico(
                    name+f"_CanopyLeaf_{sx}_{sy}",
                    local_point(cx,cy,yaw,sx*(corner_x-.52),sy*(corner_y-.20),roof_z+1.12),
                    (.56,.22,.72), mats["glow"], collection, 2, False)
                leaf.rotation_euler = (.24*sx, .42*sy, yaw + sx*.30)
            # Interwoven green arches form a sheltered, organic porch silhouette.
            local_rod(
                props, collection, name+f"_RootArch_{sx}_Lower",
                cx, cy, yaw,
                (sx*1.42,front_y,roof_z+.40),
                (sx*.78,front_y-.12,roof_z+1.32),
                .095,mats["wood"],.045,8,False)
            local_rod(
                props, collection, name+f"_RootArch_{sx}_Upper",
                cx, cy, yaw,
                (sx*.78,front_y-.12,roof_z+1.32),
                (sx*.10,front_y,roof_z+1.72),
                .09,mats["accent"],.035,8,False)
        for leaf_index in range(5):
            lx = -1.25 + leaf_index*.62
            leaf = ico(
                name+f"_FrontCanopyLeaf_{leaf_index}",
                local_point(cx,cy,yaw,lx,front_y-.24,roof_z+1.56+rng.uniform(-.12,.12)),
                (.34,.14,.60),mats["glow"],collection,2,False)
            leaf.rotation_euler = (.16,0,yaw + (leaf_index-2)*.18)
        local_box(props,collection,name+"_CarvedRootSign",cx,cy,yaw,
                  0,front_y-.36,roof_z+2.05,1.72,.12,.34,
                  mats["wood"],.055,(0,0,.03),False)

    elif region_id == "ember_scar":
        # Paired basalt chimneys, iron ties and heat vents distinguish the forge towns.
        for side in (-1,1):
            chimney_x = side*(width*.34)
            chimney_y = rear_y-.18
            chimney_height = 2.9 + (.55 if kind in {"hall","workshop"} else 0)
            collision_sources.append(local_box(
                props,collection,name+f"_BasaltChimney_{side}",
                cx,cy,yaw,chimney_x,chimney_y,roof_z+chimney_height*.44,
                .76,.82,chimney_height,mats["shadow"],.055,
                (0,0,side*.045),True))
            local_box(props,collection,name+f"_ChimneyCap_{side}",
                      cx,cy,yaw,chimney_x,chimney_y,roof_z+chimney_height+.08,
                      1.02,1.08,.24,mats["metal"],.035,collision=True)
            for band in range(3):
                local_box(props,collection,name+f"_ChimneyIronBand_{side}_{band}",
                          cx,cy,yaw,chimney_x,chimney_y,
                          roof_z+.72+band*.78,.84,.90,.10,
                          mats["accent"],.018,collision=False)
            for vent in (-1,1):
                local_box(props,collection,name+f"_ChimneyVent_{side}_{vent}",
                          cx,cy,yaw,chimney_x+vent*.18,chimney_y-.426,
                          roof_z+chimney_height-.62,.12,.045,.46,
                          mats["glow"],.012,collision=False)
        # Diagonal hammered-metal ties run across the facade like forge braces.
        for side in (-1,1):
            local_rod(props,collection,name+f"_ForgedFacadeBrace_{side}",
                      cx,cy,yaw,
                      (side*(width*.42),front_y-.22,ground+1.0),
                      (side*(width*.12),front_y-.22,roof_z-.25),
                      .075,mats["metal"],.045,8,False)
            local_box(props,collection,name+f"_HotIronKeystone_{side}",
                      cx,cy,yaw,side*.24,front_y-.28,ground+2.47,
                      .32,.12,.32,mats["glow"],.025,collision=False)
        for vent in range(4):
            local_box(props,collection,name+f"_ForgeVentGrille_{vent}",
                      cx,cy,yaw,-.72+vent*.48,front_y-.235,roof_z-.62,
                      .16,.07,.34,mats["metal"],.018,
                      (0,0,(vent-1.5)*.035),False)

    elif region_id == "frostveil":
        # Ice buttresses and narrow spires turn the steep roofline into a frozen crown.
        for sx in (-1,1):
            for sy in (-1,1):
                collision_sources.append(local_rod(
                    props,collection,name+f"_FrostPinnacle_{sx}_{sy}",
                    cx,cy,yaw,
                    (sx*corner_x,sy*corner_y,roof_z-.1),
                    (sx*(corner_x+.12),sy*(corner_y+.10),roof_z+2.5),
                    .16,mats["stone"],.012,7,True))
                for ring_index in range(3):
                    torus(name+f"_FrostPinnacleRing_{sx}_{sy}_{ring_index}",
                          local_point(cx,cy,yaw,sx*(corner_x+.12),sy*(corner_y+.10),
                                      roof_z+.64+ring_index*.52),
                          .22-ring_index*.025,.035,mats["metal"],collection,
                          (math.pi*.5,0,yaw),False)
        # Layered snow cornices sit just under the roof eaves.
        for side in (-1,1):
            local_box(props,collection,name+f"_SnowCornice_{side}",
                      cx,cy,yaw,side*(width*.28),0,roof_z+.04,
                      .42,depth+1.08,.24,mats["glass"],.06,
                      (0,0,side*.015),False)
            for icicle in range(5):
                lx = side*(width*.5+.1)
                ly = -depth*.40 + icicle*(depth*.20)
                local_rod(props,collection,name+f"_Icicle_{side}_{icicle}",
                          cx,cy,yaw,
                          (lx,ly,roof_z-.10),
                          (lx+side*.04,ly,roof_z-.48-rng.uniform(0,.28)),
                          .075,mats["glass"],.006,6,False)
        for index in range(3):
            local_rod(props,collection,name+f"_FrostWindowMullion_{index}",
                      cx,cy,yaw,
                      (-.30+index*.30,front_y-.30,ground+1.7),
                      (0,front_y-.30,ground+2.7),
                      .035,mats["accent"],.018,6,False)

    elif region_id == "drowned_mire":
        # Raised timber piles, elevated walks and reed awnings create a wetland stilt town.
        waterline = ground - 1.12
        for sx in (-1,1):
            for sy in (-1,1):
                collision_sources.append(local_rod(
                    props,collection,name+f"_MireStilt_{sx}_{sy}",
                    cx,cy,yaw,
                    (sx*(width*.36),sy*(depth*.34),waterline),
                    (sx*(width*.36),sy*(depth*.34),ground+.18),
                    .16,mats["wood"],.10,8,True))
        for side in (-1,1):
            local_rod(props,collection,name+f"_UnderfloorPier_{side}",
                      cx,cy,yaw,
                      (side*(width*.44),-depth*.42,ground-.42),
                      (side*(width*.44),depth*.42,ground-.42),
                      .11,mats["metal"],.07,8,True)
        # A short side dock gives the merchant homes a distinct raised approach.
        dock_x = width*.5+1.18
        collision_sources.append(local_box(
            props,collection,name+"_ReedwaterDockDeck",cx,cy,yaw,
            dock_x,0,ground+.16,2.65,2.05,.18,mats["wood"],.045,
            (0,0,.025),True))
        for deck_side in (-1,1):
            for pile in range(3):
                ly = -1.0+pile*1.0
                collision_sources.append(local_rod(
                    props,collection,name+f"_DockPile_{deck_side}_{pile}",
                    cx,cy,yaw,
                    (dock_x+deck_side*1.05,ly,waterline-.12),
                    (dock_x+deck_side*1.05,ly,ground+.18),
                    .10,mats["wood"],.07,7,True))
        # Reed bundles and woven thatch bands replace a generic plain eave.
        for side in (-1,1):
            local_box(props,collection,name+f"_ThatchEave_{side}",
                      cx,cy,yaw,side*(width*.28),0,roof_z+.02,
                      .68,depth+1.02,.24,mats["wood"],.07,
                      (0,0,side*.05),False)
            for reed in range(7):
                lx = side*(width*.5+.20)
                ly = -depth*.44 + reed*(depth*.145)
                height = 1.05+rng.uniform(-.16,.24)
                local_rod(props,collection,name+f"_ReedBundle_{side}_{reed}",
                          cx,cy,yaw,
                          (lx,ly,ground+.12),
                          (lx+side*.18,ly+rng.uniform(-.10,.10),ground+height),
                          .055,mats["accent"],.008,6,False)
        local_box(props,collection,name+"_TideMarkBoard",cx,cy,yaw,
                  0,front_y-.27,ground+2.65,1.85,.12,.36,
                  mats["wood"],.035,(0,0,0),False)
        torus(name+"_TideMarkRing",local_point(cx,cy,yaw,0,front_y-.36,ground+2.68),
              .35,.06,mats["glow"],collection,(math.pi*.5,0,yaw),False)

    elif region_id == "hollow_citadel":
        # Gothic buttresses, pointed arches and metal tracery produce a citadel profile.
        for sx in (-1,1):
            for sy in (-1,1):
                collision_sources.append(local_box(
                    props,collection,name+f"_GothicButtressBase_{sx}_{sy}",
                    cx,cy,yaw,sx*(width*.5+.16),sy*(depth*.5+.12),ground+.88,
                    .72,.70,1.76,mats["shadow"],.055,
                    (0,0,sx*sy*.035),True))
                collision_sources.append(local_rod(
                    props,collection,name+f"_GothicButtressSpire_{sx}_{sy}",
                    cx,cy,yaw,
                    (sx*(width*.5+.16),sy*(depth*.5+.12),ground+1.45),
                    (sx*(width*.5+.30),sy*(depth*.5+.26),roof_z+2.2),
                    .18,mats["stone"],.012,7,True))
        # Two-piece pointed doorway archivolt and a carved keystone.
        local_rod(props,collection,name+"_PointedArch_Left",
                  cx,cy,yaw,(-.78,front_y-.28,ground+2.0),
                  (0,front_y-.34,ground+3.28),.11,mats["accent"],.045,9,False)
        local_rod(props,collection,name+"_PointedArch_Right",
                  cx,cy,yaw,(0,front_y-.34,ground+3.28),
                  (.78,front_y-.28,ground+2.0),.11,mats["accent"],.045,9,False)
        ico(name+"_ArchKeystone",
            local_point(cx,cy,yaw,0,front_y-.38,ground+3.25),
            (.20,.11,.25),mats["glow"],collection,2,False)
        # Narrow iron tracery and high shield-like facade ribs.
        for side in (-1,1):
            local_rod(props,collection,name+f"_GothicFacadeRib_{side}",
                      cx,cy,yaw,
                      (side*(width*.31),front_y-.20,ground+.65),
                      (side*(width*.31),front_y-.20,roof_z+1.18),
                      .065,mats["metal"],.024,8,False)
            local_box(props,collection,name+f"_CitadelShield_{side}",
                      cx,cy,yaw,side*(width*.31),front_y-.29,ground+2.78,
                      .48,.10,.68,mats["accent"],.035,
                      (0,0,side*.08),False)
        for finial in (-1,0,1):
            top_x = finial*(width*.30)
            local_rod(props,collection,name+f"_RoofFinial_{finial}",
                      cx,cy,yaw,
                      (top_x,0,roof_z+1.28),
                      (top_x,0,roof_z+2.22),
                      .09,mats["metal"],.008,7,False)
            ico(name+f"_FinialGem_{finial}",
                local_point(cx,cy,yaw,top_x,0,roof_z+2.28),
                (.13,.13,.20),mats["glow"],collection,2,False)

    # All merchant buildings receive a large, role-readable hanging sign.
    if kind in {"shop","workshop"}:
        sign_y = front_y - .72
        sign_z = ground + wall_h + .52
        local_rod(props,collection,name+"_ShopSignArm_Left",
                  cx,cy,yaw,(-1.15,front_y-.06,sign_z+.38),
                  (-1.15,sign_y,sign_z+.08),.045,mats["metal"],.028,7,False)
        local_rod(props,collection,name+"_ShopSignArm_Right",
                  cx,cy,yaw,(1.15,front_y-.06,sign_z+.38),
                  (1.15,sign_y,sign_z+.08),.045,mats["metal"],.028,7,False)
        local_box(props,collection,name+"_MerchantSign",
                  cx,cy,yaw,0,sign_y,sign_z,2.05,.18,.92,
                  mats["wood"],.055,(0,0,.02),False)
        for emblem in (-1,1):
            torus(name+f"_MerchantSignEmblem_{emblem}",
                  local_point(cx,cy,yaw,emblem*.56,sign_y-.11,sign_z),
                  .19,.035,mats["accent"],collection,(math.pi*.5,0,yaw),False)


def mark_settlement_life_detail(obj, role):
    obj["eotr_settlement_life_detail"] = True
    obj["eotr_settlement_life_role"] = role
    return obj


def add_interior_life_details(region_id, mats, collection, props, name,
                              cx, cy, yaw, ground, width, depth, kind, floor_z):
    """Append small, readable profession/home details without changing collision."""
    def detail_box(label, lx, ly, z, sx, sy, sz, material, role, bevel=.018):
        obj = local_box(
            props, collection, name + label, cx, cy, yaw,
            lx, ly, z, sx, sy, sz, material, bevel, (0, 0, 0), False)
        return mark_settlement_life_detail(obj, role)

    def detail_rod(label, a, b, radius, material, role, top=None, vertices=7):
        obj = local_rod(
            props, collection, name + label, cx, cy, yaw,
            a, b, radius, material, top, vertices, False)
        return mark_settlement_life_detail(obj, role)

    # Two planters and paired stems frame every doorway without blocking the path.
    for side in (-1, 1):
        planter_x = side * (width * .5 + .46)
        planter_y = -depth * .5 - .76
        detail_box(
            f"_LifePlanter_{side}", planter_x, planter_y, ground + .30,
            .62, .54, .48, mats["stone"], "frontage_planter", .045)
        if region_id == "frostveil":
            stem_material = mats["glass"]
        elif region_id == "ember_scar":
            stem_material = mats["glow"]
        else:
            stem_material = mats["accent"]
        detail_rod(
            f"_LifeStem_{side}_A",
            (planter_x - .12, planter_y, ground + .50),
            (planter_x - .18, planter_y + .02, ground + 1.05),
            .075, stem_material, "frontage_flora", .012, 6)
        detail_rod(
            f"_LifeStem_{side}_B",
            (planter_x + .10, planter_y, ground + .50),
            (planter_x + .18, planter_y - .03, ground + .88),
            .060, stem_material, "frontage_flora", .010, 6)

    if kind == "shop":
        # Individually placed stock makes the counter readable at player height.
        counter_y = -depth * .16
        stock_materials = (mats["accent"], mats["glow"], mats["wood"])
        for index in range(3):
            detail_box(
                f"_LifeStockCrate_{index}", -.78 + index * .78, counter_y,
                floor_z + 1.25, .38, .30, .16,
                stock_materials[index], "shop_stock", .025)
        for index, lx in enumerate((-.48, .48)):
            detail_rod(
                f"_LifeStockBottle_{index}",
                (lx, counter_y + .08, floor_z + 1.30),
                (lx, counter_y + .08, floor_z + 1.62),
                .085, mats["glass"], "shop_stock", .045, 8)

    elif kind == "workshop":
        # Hammer, tongs and ore blanks are placed on the existing work bench.
        work_y = -depth * .1
        for index, lx in enumerate((-.75, 0.0, .72)):
            detail_rod(
                f"_LifeToolHandle_{index}",
                (lx, work_y, floor_z + 1.18),
                (lx + .12, work_y + .10, floor_z + 1.52),
                .045, mats["wood"], "workshop_tools", .018, 6)
            detail_box(
                f"_LifeToolHead_{index}", lx + .12, work_y + .10,
                floor_z + 1.53, .20, .12, .11,
                mats["metal"], "workshop_tools", .015)
        for index, lx in enumerate((-.55, .55)):
            detail_box(
                f"_LifeOreBlank_{index}", lx, depth * .16, floor_z + .18,
                .34, .25, .13, mats["accent"], "workshop_tools", .025)

    elif kind == "home":
        # A lived-in bedside keepsake, folded cloth and a simple candle.
        detail_box(
            "_LifeBedPillow", -1.35, depth * .23, floor_z + .78,
            .58, .52, .14, mats["glass"], "home_lived_in", .055)
        detail_box(
            "_LifeKeepsakeBox", 1.28, -.15, floor_z + .62,
            .46, .38, .28, mats["accent"], "home_lived_in", .035)
        detail_rod(
            "_LifeBedsideCandle",
            (1.28, -.15, floor_z + .78),
            (1.28, -.15, floor_z + 1.02),
            .075, mats["glow"], "home_lived_in", .055, 8)

    elif kind == "shrine":
        # Votive candles and offerings sit on the already-authored altar.
        for index, lx in enumerate((-.58, 0.0, .58)):
            detail_rod(
                f"_LifeVotive_{index}",
                (lx, depth * .23, floor_z + 1.02),
                (lx, depth * .23, floor_z + 1.34 + (index % 2) * .08),
                .055, mats["glow"], "shrine_offerings", .035, 8)
        for index, lx in enumerate((-.78, .78)):
            detail_box(
                f"_LifeOffering_{index}", lx, depth * .23,
                floor_z + .99, .30, .28, .16,
                mats["accent"], "shrine_offerings", .04)

    else:
        # Scrolls and closed books make the hall's council table feel used.
        table_y = .24
        for index, lx in enumerate((-.72, 0.0, .72)):
            detail_box(
                f"_LifeArchiveBook_{index}", lx, table_y,
                floor_z + .83 + index * .025, .42, .30, .12,
                mats["accent"] if index == 1 else mats["wood"],
                "hall_archives", .018)
        for index, lx in enumerate((-.48, .48)):
            detail_rod(
                f"_LifeArchiveScroll_{index}",
                (lx, table_y + .24, floor_z + .82),
                (lx, table_y + .24, floor_z + 1.05),
                .055, mats["glass"], "hall_archives", .045, 7)


def add_plaza_life_details(region_id, cfg, mats, collection, props, seed):
    """Give both market stalls region-authored stock instead of empty counters."""
    rng = random.Random(seed)
    stock_role = {
        "verdant_reach": "foraged_produce",
        "ember_scar": "ore_supply",
        "frostveil": "ice_crystal_stock",
        "drowned_mire": "fish_and_reeds",
        "hollow_citadel": "archive_supplies",
    }[region_id]
    for stall in range(2):
        sx, sy = -8.2 + stall * 16.4, -1.5
        ground = terrain_height(region_id, sx, sy)
        # Three visible bundles sit above the existing timber counter.
        for item in range(3):
            px = sx - .68 + item * .68
            obj = cube(
                f"EOTR_{cfg['short']}_MarketStock_{stall}_{item}",
                (px, sy - .10, ground + 1.48),
                (.42, .34, .20), mats["accent"] if item == 1 else mats["wood"],
                collection, .025, (0, 0, rng.uniform(-.08, .08)), False)
            props.append(mark_settlement_life_detail(obj, stock_role))
        # Low-poly goods add a clear silhouette without a heavy mesh budget.
        for item in range(3):
            px = sx - .62 + item * .62
            obj = ico(
                f"EOTR_{cfg['short']}_MarketGoods_{stall}_{item}",
                (px, sy - .34, ground + 1.66 + (item % 2) * .08),
                (.18, .16, .14), mats["glow"] if item == 1 else mats["accent"],
                collection, 1, False)
            props.append(mark_settlement_life_detail(obj, stock_role))


def build_building(region_id, cfg, mats, collection, props, collision_sources,
                  name, cx, cy, kind, yaw, seed):
    rng = random.Random(seed)
    width, depth = (5.8,5.3)
    if kind == "hall":
        width, depth = 7.2, 6.3
    elif kind == "workshop":
        width, depth = 6.3, 5.8
    wall_h = 3.35 if kind != "hall" else 3.8
    ground = terrain_height(region_id, cx, cy)
    zbase = ground + .18
    door_w = 1.26
    door_h = 2.25
    floor_z = zbase + .14
    wall_center = zbase + wall_h*.5

    def structural(obj):
        props.append(obj)
        collision_sources.append(obj)
        return obj

    # Raised stone plinth, damp course and a finished accessible interior floor.
    structural(cube(name+"_Foundation", (cx,cy,zbase), (width+.55,depth+.55,.42),
                    mats["stone"],collection,.08))
    structural(cube(name+"_InteriorFloor", (cx,cy,floor_z),
                    (width-.10,depth-.10,.16), mats["floor"],collection,.025))
    local_box(props,collection,name+"_FrontSill",cx,cy,yaw,0,-depth*.5-.08,zbase+.45,
              width+.18,.30,.16,mats["accent"],.025)
    local_box(props,collection,name+"_RearSill",cx,cy,yaw,0,depth*.5+.08,zbase+.45,
              width+.18,.30,.16,mats["accent"],.025)

    # Exterior wall panels. The front is split around a real open doorway.
    front_y = -depth*.5
    segment_w = (width-door_w)*.5
    structural(cube(name+"_FrontWall_L",local_point(cx,cy,yaw,-(door_w+segment_w)*.5,front_y,wall_center),
                    (segment_w,.28,wall_h),mats["wall"],collection,.025,(0,0,yaw)))
    structural(cube(name+"_FrontWall_R",local_point(cx,cy,yaw,(door_w+segment_w)*.5,front_y,wall_center),
                    (segment_w,.28,wall_h),mats["wall"],collection,.025,(0,0,yaw)))
    structural(cube(name+"_DoorLintel",local_point(cx,cy,yaw,0,front_y,zbase+wall_h-.12),
                    (door_w+.35,.34,.32),mats["stone"],collection,.04,(0,0,yaw)))
    structural(cube(name+"_RearWall",local_point(cx,cy,yaw,0,depth*.5,wall_center),
                    (width,.28,wall_h),mats["wall"],collection,.035,(0,0,yaw)))

    # Side walls use two separated panels for genuine daylight openings.
    for side in (-1,1):
        side_x = side*width*.5
        panel_len = (depth-1.12)*.5
        for part,local_y in enumerate((-(1.12+panel_len)*.5,(1.12+panel_len)*.5)):
            structural(cube(
                name+f"_SideWall_{side}_{part}",
                local_point(cx,cy,yaw,side_x,local_y,wall_center),
                (.28,panel_len,wall_h),mats["wall"],collection,.03,(0,0,yaw)))
        # Window sill and lintel sit between the wall panels, leaving a true aperture.
        local_box(props,collection,name+f"_WindowSill_{side}",cx,cy,yaw,side_x,0,zbase+2.15,
                  .40,1.23,.15,mats["stone"],.025)
        local_box(props,collection,name+f"_WindowLintel_{side}",cx,cy,yaw,side_x,0,zbase+3.02,
                  .40,1.23,.15,mats["stone"],.025)
        for edge in (-1,1):
            local_box(props,collection,name+f"_WindowJamb_{side}_{edge}",cx,cy,yaw,
                      side_x,edge*.51,zbase+2.58,.30,.14,.92,mats["accent"],.02)
        # Coloured glazing is inset behind a dark stone mullion.
        local_box(props,collection,name+f"_WindowPane_{side}",cx,cy,yaw,
                  side_x-side*.08,0,zbase+2.58,.045,.82,.72,mats["glass"],.008,collision=False)
        local_box(props,collection,name+f"_WindowMullion_{side}",cx,cy,yaw,
                  side_x-side*.11,0,zbase+2.58,.08,.08,.82,mats["metal"],.01,collision=False)

    # Corner posts, horizontal courses and carved bands break the wall planes.
    for sx in (-1,1):
        for sy in (-1,1):
            local_box(props,collection,name+f"_CornerPost_{sx}_{sy}",cx,cy,yaw,
                      sx*(width*.5-.12),sy*(depth*.5-.12),wall_center,
                      .23,.23,wall_h+.12,mats["wood"],.025)
            local_box(props,collection,name+f"_CornerCapital_{sx}_{sy}",cx,cy,yaw,
                      sx*(width*.5-.12),sy*(depth*.5-.12),zbase+wall_h-.12,
                      .37,.37,.22,mats["accent"],.035)
    for course_index, z in enumerate((zbase+.72,zbase+1.75,zbase+wall_h-.33)):
        for side in (-1,1):
            local_box(props,collection,name+f"_FrontCourse_{course_index}_{side}",cx,cy,yaw,
                      side*(width*.25+door_w*.20),front_y-.17,z,
                      width*.5-door_w*.12,.09,.09,mats["stone"],.018)
    # Open, hinged door leaf is deliberately ajar; the doorway remains traversable.
    door_center = local_point(cx,cy,yaw,-door_w*.42,front_y-.20,zbase+door_h*.5)
    door = cube(name+"_OpenDoor",door_center,(door_w*.78,.12,door_h),
                mats["wood"],collection,.035,(0,0,yaw-math.radians(24)),False)
    props.append(door)
    for side in (-1,1):
        local_box(props,collection,name+f"_DoorJamb_{side}",cx,cy,yaw,
                  side*(door_w*.5+.08),front_y-.12,zbase+door_h*.5,
                  .18,.22,door_h+.2,mats["stone"],.025)
        torus(name+f"_DoorStud_{side}",local_point(cx,cy,yaw,side*.42,front_y-.30,zbase+1.24),
              .065,.018,mats["metal"],collection,(math.pi*.5,0,yaw),False)

    # A detailed pitched roof with exposed rafters, eaves and regional roof palette.
    roof_peak_by_region = {
        "verdant_reach": 1.48,
        "ember_scar": 1.62,
        "frostveil": 2.30,
        "drowned_mire": 1.16,
        "hollow_citadel": 1.92,
    }
    roof_peak = roof_peak_by_region[region_id] * (1.08 if kind=="hall" else 1.0)
    make_gable_roof(name,cx,cy,yaw,zbase,width,depth,wall_h,
                    roof_peak,mats,collection,props)
    add_regional_architecture(
        region_id,cfg,mats,collection,props,collision_sources,
        name,cx,cy,yaw,ground,width,depth,wall_h,kind,seed+911)

    # Porch and steps align the front door with the central village paths.
    collision_sources.append(local_box(
        props,collection,name+"_PorchDeck",cx,cy,yaw,0,-depth*.5-.72,zbase+.14,
        2.5,1.35,.20,mats["wood"],.035,collision=True))
    for step in range(3):
        collision_sources.append(local_box(
            props,collection,name+f"_PorchStep_{step}",cx,cy,yaw,0,
            -depth*.5-1.48+step*.30,zbase-.12+step*.14,
            2.15,.54,.22,mats["stone"],.025,collision=True))
    for side in (-1,1):
        local_rod(props,collection,name+f"_PorchPost_{side}",cx,cy,yaw,
                  (side*1.10,-depth*.5-.66,zbase+.22),
                  (side*1.10,-depth*.5-.66,zbase+2.72),
                  .075,mats["wood"],.055,8,True)
        local_box(props,collection,name+f"_PorchBracket_{side}",cx,cy,yaw,
                  side*.88,-depth*.5-.56,zbase+2.38,.34,.38,.20,mats["accent"],.025)

    # Furnished interior: each building receives a role-specific lived-in layout.
    local_box(props,collection,name+"_InteriorRug",cx,cy,yaw,0,.20,floor_z+.10,
              2.15,1.75,.035,mats["accent"],.012,collision=False)
    if kind == "shop":
        local_box(props,collection,name+"_ShopCounter",cx,cy,yaw,0,-depth*.16,floor_z+.62,
                  width*.66,.68,1.05,mats["wood"],.045,collision=False)
        for shelf in range(3):
            local_box(props,collection,name+f"_ShopShelf_{shelf}",cx,cy,yaw,
                      -width*.29,depth*.24,floor_z+1.05+shelf*.58,
                      .28,1.42,.13,mats["wood"],.025,collision=False)
        for barrel in (-1,1):
            pos=local_point(cx,cy,yaw,barrel*1.34,depth*.20,floor_z+.58)
            props.append(rod(name+f"_ShopBarrel_{barrel}",(pos[0],pos[1],floor_z+.10),
                (pos[0],pos[1],floor_z+1.02),.34,mats["wood"],collection,.30,12,False))
    elif kind == "workshop":
        local_box(props,collection,name+"_WorkBench",cx,cy,yaw,0,-depth*.1,floor_z+.72,
                  width*.58,.92,.22,mats["wood"],.035,collision=False)
        for leg_x in (-1,1):
            local_box(props,collection,name+f"_WorkBenchLeg_{leg_x}",cx,cy,yaw,
                      leg_x*1.50,-depth*.1,floor_z+.35,.16,.18,.72,mats["metal"],.02,collision=False)
        local_rod(props,collection,name+"_AnvilHorn",cx,cy,yaw,
                  (-.46,depth*.18,floor_z+1.20),(.60,depth*.18,floor_z+1.20),
                  .25,mats["metal"],.10,8,False)
        local_box(props,collection,name+"_Hearth",cx,cy,yaw,1.3,depth*.26,floor_z+.25,
                  1.0,.9,.42,mats["stone"],.05,collision=False)
        ico(name+"_ForgeGlow",local_point(cx,cy,yaw,1.3,depth*.26,floor_z+.68),
            (.26,.26,.34),mats["glow"],collection,2,False)
    elif kind == "home":
        local_box(props,collection,name+"_BedFrame",cx,cy,yaw,-1.35,depth*.23,floor_z+.38,
                  1.55,2.25,.30,mats["wood"],.035,collision=False)
        local_box(props,collection,name+"_BedCover",cx,cy,yaw,-1.35,depth*.23,floor_z+.58,
                  1.43,1.75,.11,mats["accent"],.025,collision=False)
        local_box(props,collection,name+"_Table",cx,cy,yaw,1.28,-.15,floor_z+.46,
                  1.1,.8,.14,mats["wood"],.025,collision=False)
        for side in (-1,1):
            local_box(props,collection,name+f"_Chair_{side}",cx,cy,yaw,
                      1.28+side*.72,-.15,floor_z+.36,.52,.48,.72,mats["wood"],.025,collision=False)
    elif kind == "shrine":
        local_box(props,collection,name+"_Altar",cx,cy,yaw,0,depth*.23,floor_z+.55,
                  1.85,.85,.85,mats["stone"],.055,collision=False)
        torus(name+"_RelicHalo",local_point(cx,cy,yaw,0,depth*.23,floor_z+1.48),
              .64,.06,mats["accent"],collection,(math.pi*.5,0,yaw),False)
        ico(name+"_RelicCore",local_point(cx,cy,yaw,0,depth*.23,floor_z+1.68),
            (.25,.25,.47),mats["glow"],collection,2,False)
    else:
        local_box(props,collection,name+"_CouncilTable",cx,cy,yaw,0,.24,floor_z+.65,
                  2.45,1.25,.18,mats["wood"],.04,collision=False)
        for side in (-1,1):
            for seat in range(3):
                local_box(props,collection,name+f"_CouncilBench_{side}_{seat}",cx,cy,yaw,
                          side*1.65,-.65+seat*.66,floor_z+.38,.5,.48,.70,
                          mats["wood"],.025,collision=False)

    # Ceiling beams, wall shelves, hanging lantern and hanging cloth banner.
    for beam_x in (-width*.28,width*.28):
        local_rod(props,collection,name+f"_CeilingBeam_{beam_x}",cx,cy,yaw,
                  (beam_x,-depth*.43,zbase+wall_h-.28),
                  (beam_x,depth*.43,zbase+wall_h-.28),
                  .075,mats["wood"],.06,7,False)
    local_rod(props,collection,name+"_LanternHook",cx,cy,yaw,
              (0,0,zbase+wall_h-.2),(0,0,zbase+wall_h-.78),
              .035,mats["metal"],.02,7,False)
    ico(name+"_InteriorLantern",local_point(cx,cy,yaw,0,0,zbase+wall_h-.95),
        (.16,.16,.21),mats["glow"],collection,2,False)
    # Exterior wall sconce and shield plate gives each facade a readable focal detail.
    for side in (-1,1):
        sconce = local_point(cx,cy,yaw,side*(width*.5+.25),front_y-.08,zbase+2.42)
        props.append(rod(name+f"_SconceArm_{side}",
            (sconce[0],sconce[1],sconce[2]),(sconce[0],sconce[1]-.32,sconce[2]),
            .045,mats["metal"],collection,.035,7,False))
        ico(name+f"_SconceGlass_{side}",
            (sconce[0],sconce[1]-.34,sconce[2]-.22),
            (.13,.13,.20),mats["glow"],collection,2,False)
    for shield in range(3):
        local_box(props,collection,name+f"_FacadeTile_{shield}",cx,cy,yaw,
                  -width*.18+shield*width*.18,front_y-.19,zbase+2.75,
                  .34,.07,.46,mats["accent"],.025,collision=False)

    add_interior_life_details(
        region_id, mats, collection, props, name,
        cx, cy, yaw, ground, width, depth, kind, floor_z)

    return ground, (width,depth,wall_h)


def add_plaza(region_id, cfg, mats, collection, props, seed):
    rng = random.Random(seed)
    # The common NPC/merchant square remains open at the exact authored spawn anchors.
    plaza_x, plaza_y = 0.0, 0.0
    z = terrain_height(region_id,plaza_x,plaza_y)
    for row in range(7):
        for column in range(7):
            if abs(row-3)<=1 and abs(column-3)<=1:
                continue
            x = -4.8 + column*1.6
            y = -4.8 + row*1.6
            tile_z = terrain_height(region_id,x,y)+.16
            cube(f"EOTR_{cfg['short']}_VillagePaving_{row}_{column}",
                 (x,y,tile_z), (1.48,1.48,.12), mats["floor"],collection,.025,(0,0,rng.uniform(-.03,.03)),False)
            if (row+column)%3==0:
                torus(f"EOTR_{cfg['short']}_PavingInlay_{row}_{column}",
                      (x,y,tile_z+.08),.18,.024,mats["accent"],collection,(0,0,0),False)

    # A crafted communal well/fountain marks the settlement center.
    base_z = z + .20
    cube(f"EOTR_{cfg['short']}_VillageWell_Base",(0,0,base_z),(2.5,2.5,.48),mats["stone"],collection,.08)
    for level in range(3):
        torus(f"EOTR_{cfg['short']}_VillageWell_Ring_{level}",
              (0,0,base_z+.35+level*.34),1.05+level*.04,.075,mats["metal"],collection)
    rod(f"EOTR_{cfg['short']}_VillageWell_Pillar",
        (0,0,base_z+.45),(0,0,base_z+2.5),.14,mats["stone"],collection,.12,10)
    ico(f"EOTR_{cfg['short']}_VillageWell_Lantern",
        (0,0,base_z+2.75),(.27,.27,.38),mats["glow"],collection,2)
    for side in (-1,1):
        cube(f"EOTR_{cfg['short']}_VillageBench_{side}",
             (side*3.6,0,terrain_height(region_id,side*3.6,0)+.44),
             (2.05,.66,.18),mats["wood"],collection,.035,(0,0,side*.12),False)
        for foot in (-1,1):
            cube(f"EOTR_{cfg['short']}_VillageBenchLeg_{side}_{foot}",
                 (side*3.6+foot*.74,0,terrain_height(region_id,side*3.6,0)+.22),
                 (.14,.52,.48),mats["metal"],collection,.018,(0,0,0),False)

    # Five lantern standards mark exits from the plaza without shadow-casting lights.
    for index, (x,y) in enumerate(((-6,0),(6,0),(0,-6),(0,6),(-6,-6))):
        ground = terrain_height(region_id,x,y)
        rod(f"EOTR_{cfg['short']}_StreetLampPole_{index}",
            (x,y,ground+.12),(x,y,ground+3.6),.09,mats["metal"],collection,.065,8,True)
        torus(f"EOTR_{cfg['short']}_StreetLampRing_{index}",
              (x,y,ground+3.35),.31,.045,mats["accent"],collection)
        ico(f"EOTR_{cfg['short']}_StreetLampGlass_{index}",
            (x,y,ground+3.76),(.20,.20,.28),mats["glow"],collection,2)
        for brace in (-1,1):
            rod(f"EOTR_{cfg['short']}_StreetLampBrace_{index}_{brace}",
                (x,y,ground+2.75),(x+brace*.34,y,ground+3.35),
                .04,mats["metal"],collection,.025,6,False)

    # Covered produce stall and a public notice board add activity silhouettes.
    for stall in range(2):
        sx = -8.2 + stall*16.4
        sy = -1.5
        ground = terrain_height(region_id,sx,sy)
        cube(f"EOTR_{cfg['short']}_MarketCounter_{stall}",(sx,sy,ground+.72),
             (2.9,.72,1.28),mats["wood"],collection,.045)
        for px in (-1.15,1.15):
            rod(f"EOTR_{cfg['short']}_MarketPost_{stall}_{px}",
                (sx+px,sy,ground+1.3),(sx+px,sy,ground+3.15),
                .065,mats["wood"],collection,.05,8,True)
        cube(f"EOTR_{cfg['short']}_MarketCanopy_{stall}",(sx,sy,ground+3.18),
             (3.3,2.0,.20),mats["roof"],collection,.055,(0,0,.06*stall),False)
        for crate in range(3):
            cube(f"EOTR_{cfg['short']}_MarketCrate_{stall}_{crate}",
                 (sx-0.7+crate*.65,sy-.45,ground+1.45),
                 (.48,.42,.38),mats["accent"] if crate==1 else mats["wood"],
                 collection,.03,(0,0,.08*crate),False)
    board_ground = terrain_height(region_id,0,7)
    cube(f"EOTR_{cfg['short']}_VillageNoticeBoard",(0,7,board_ground+1.30),
         (1.75,.16,2.35),mats["wood"],collection,.04,collision=False)
    for side in (-1,1):
        rod(f"EOTR_{cfg['short']}_NoticePost_{side}",
            (side*.62,7,board_ground+.12),(side*.62,7,board_ground+2.5),
            .08,mats["metal"],collection,.05,8,True)
    cube(f"EOTR_{cfg['short']}_NoticeHeader",(0,6.88,board_ground+2.45),
         (1.95,.20,.35),mats["accent"],collection,.03,collision=False)


def build_landmark(region_id, cfg, mats, collection, props, seed):
    rng = random.Random(seed)
    # A region-specific civic landmark is deliberately kept outside the clear plaza.
    positions = {
        "verdant_reach": (-20.0,0.0),
        "ember_scar": (-20.0,0.0),
        "frostveil": (-20.0,0.0),
        "drowned_mire": (32.0,8.0),
        "hollow_citadel": (0.0,-25.0),
    }
    x,y = positions[region_id]
    z = terrain_height(region_id,x,y)
    base = z+.18
    torus(f"EOTR_{cfg['short']}_{cfg['landmark']}_BaseRing",
         (x,y,base+.25),1.45,.12,mats["metal"],collection)
    for index in range(8):
        angle=index*math.tau/8
        px=x+math.cos(angle)*1.25
        py=y+math.sin(angle)*1.25
        rod(f"EOTR_{cfg['short']}_{cfg['landmark']}_Pillar_{index}",
            (px,py,base+.25),(px,py,base+2.5),.12,
            mats["stone"],collection,.06,7,True)
    ico(f"EOTR_{cfg['short']}_{cfg['landmark']}_Core",
        (x,y,base+3.15),(.36,.36,.72),mats["glow"],collection,2,False)
    torus(f"EOTR_{cfg['short']}_{cfg['landmark']}_Halo",
          (x,y,base+3.55),.92,.075,mats["accent"],collection,(math.pi*.5,0,0),False)
    for index in range(4):
        angle=index*math.pi*.5
        px=x+math.cos(angle)*2.1
        py=y+math.sin(angle)*2.1
        cube(f"EOTR_{cfg['short']}_{cfg['landmark']}_Marker_{index}",
             (px,py,terrain_height(region_id,px,py)+.85),
             (.48,.48,1.7),mats["stone"],collection,.04,(0,0,angle),True)


def join_objects(collection, objects, name):
    bpy.context.view_layer.update()
    # The join input can contain freshly copied collision meshes. A newly linked
    # object may exist in the active scene and its owning collection before Blender
    # refreshes the view-layer object index. Test datablock + scene membership here;
    # filtering against view_layer.objects could silently remove every valid copy.
    visible=[
        obj for obj in objects
        if obj is not None and obj.type=="MESH" and
        bpy.data.objects.get(obj.name) is obj and
        obj.name in bpy.context.scene.objects
    ]
    if not visible:
        collection_meshes = [
            obj.name for obj in collection.objects if obj.type == "MESH"
        ]
        raise RuntimeError(
            f"No settlement geometry was authored for {name}; "
            f"passed={len(objects)}; collection_meshes={len(collection_meshes)}."
        )
    bpy.ops.object.select_all(action="DESELECT")
    for obj in visible:
        if obj.name not in bpy.context.view_layer.objects:
            bpy.context.view_layer.update()
        obj.select_set(True)
    bpy.context.view_layer.objects.active=visible[0]
    bpy.ops.object.join()
    combined=bpy.context.object
    combined.name=name
    combined.data.name=name+"_Mesh"
    combined["eotr_asset_role"]="Original five-region furnished settlement environment"
    combined["eotr_region_id"]=name
    return combined


def generate_lightmap_uv2(obj, region_id):
    """Generate a packed secondary UV set for static LightmapGI baking."""
    if obj is None or obj.type != "MESH" or obj.data is None:
        raise RuntimeError(f"{region_id} cannot generate lightmap UV2 for a non-mesh object.")
    mesh = obj.data
    if not mesh.uv_layers:
        raise RuntimeError(f"{region_id} lost its authored material UV0 before lightmap unwrap.")

    # Keep source UV0 as both the material and render UV layer. Rebuild only
    # the secondary channel so repeated deterministic exports cannot stack UVs.
    for layer in list(mesh.uv_layers):
        if layer.name == "UV2_Lightmap":
            mesh.uv_layers.remove(layer)
    original_active_index = min(mesh.uv_layers.active_index, len(mesh.uv_layers) - 1)
    original_render_index = min(mesh.uv_layers.active_render_index, len(mesh.uv_layers) - 1)

    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    if obj.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    result = bpy.ops.uv.lightmap_pack(
        PREF_CONTEXT="SEL_FACES",
        PREF_PACK_IN_ONE=True,
        PREF_NEW_UVLAYER=True,
        PREF_BOX_DIV=24,
        PREF_MARGIN_DIV=.06)
    bpy.ops.object.mode_set(mode="OBJECT")

    if "FINISHED" not in result or len(mesh.uv_layers) < 2:
        raise RuntimeError(f"{region_id} Blender lightmap unwrap did not create a secondary UV layer.")

    lightmap_uv = mesh.uv_layers[-1]
    lightmap_uv.name = "UV2_Lightmap"
    uv_values = [tuple(item.uv) for item in lightmap_uv.data]
    if len(uv_values) != len(mesh.loops) or not uv_values:
        raise RuntimeError(f"{region_id} lightmap UV2 does not cover every mesh loop.")
    if any(
        not math.isfinite(u) or not math.isfinite(v) or
        u < -.0001 or u > 1.0001 or v < -.0001 or v > 1.0001
        for u, v in uv_values
    ):
        raise RuntimeError(f"{region_id} lightmap UV2 contains coordinates outside the 0-1 atlas.")

    mesh.uv_layers.active_index = original_active_index
    mesh.uv_layers.active_render_index = original_render_index
    obj["eotr_lightmap_uv2"] = True
    obj["eotr_lightmap_uv2_name"] = "UV2_Lightmap"
    obj["eotr_lightmap_uv2_loop_count"] = len(uv_values)
    print(
        f"EOTR_LIGHTMAP_UV2 {region_id}: uv0={mesh.uv_layers[0].name}; "
        f"uv2={lightmap_uv.name}; loops={len(uv_values)}; "
        f"islands_packed=True; material_uv0_preserved=True")
    return {
        "uv2_layer": "UV2_Lightmap",
        "uv2_loop_count": len(uv_values),
        "uv2_bounds": [min(value[0] for value in uv_values),
                       min(value[1] for value in uv_values),
                       max(value[0] for value in uv_values),
                       max(value[1] for value in uv_values)]
    }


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
        raise RuntimeError("Settlement FBX is missing or unexpectedly small: "+str(filepath))


def main():
    args=parse_args()
    if tuple(bpy.app.version)!=PINNED_BLENDER:
        raise RuntimeError(f"Expected Blender {PINNED_BLENDER}, got {tuple(bpy.app.version)}")
    source=Path(bpy.data.filepath).resolve()
    if not source.is_file() or source.name!="EOTR_AAA_Region_Expansion_Source.blend":
        raise RuntimeError("Run additive settlements from the preserved EOTR_AAA_Region_Expansion_Source.blend.")
    root=Path.cwd().resolve()
    output=(root/args.output_dir).resolve()
    source_dir=(root/args.source_dir).resolve()
    output.mkdir(parents=True,exist_ok=True)
    source_dir.mkdir(parents=True,exist_ok=True)
    all_records=[]
    region_records=[]
    for region_index,(region_id,cfg) in enumerate(SETTLEMENTS.items()):
        random.seed(args.seed+region_index*127)
        collection=bpy.data.collections.new("EOTR_RegionalSettlement_"+region_id)
        bpy.context.scene.collection.children.link(collection)
        mats=materials_for(region_id,cfg)
        props=[]
        collision_sources=[]
        names=[]
        for building_index,(name,x,y,kind) in enumerate(cfg["buildings"]):
            # Doors face the civic plaza; the central NPC and merchant positions stay open.
            dx,dy=-x,-y
            yaw=math.atan2(dx,-dy) if abs(dx)+abs(dy)>.001 else 0.0
            building_name=f"EOTR_{cfg['short']}_{name}"
            ground,dimensions=build_building(
                region_id,cfg,mats,collection,props,collision_sources,
                building_name,x,y,kind,yaw,args.seed+region_index*100+building_index)
            names.append({
                "id":name,"kind":kind,"position":[x,y,ground],
                "dimensions":list(dimensions),"door":"open-and-walkable",
                "furnished_interior":True
            })
        add_plaza(region_id,cfg,mats,collection,props,args.seed+region_index*1000)
        add_plaza_life_details(region_id,cfg,mats,collection,props,args.seed+region_index*3000)
        build_landmark(region_id,cfg,mats,collection,props,args.seed+region_index*2000)

        # Capture the custom-property count while the original Blender objects
        # are still alive. Joining the visual and collision meshes removes those
        # source Object datablocks, so counting afterwards would dereference
        # invalid StructRNA handles.
        life_detail_count = sum(
            1 for obj in props
            if obj.get("eotr_settlement_life_detail", False)
        )
        if life_detail_count < 40:
            raise RuntimeError(
                f"{region_id} settlement has only {life_detail_count} lived-in detail props; expected at least 40."
            )

        # Merge walkable structures into one static collider; decorative furniture,
        # glass, banners and lanterns remain render-only.
        collision_duplicates=[]
        for source_obj in collision_sources:
            duplicate=source_obj.copy()
            duplicate.data=source_obj.data.copy()
            duplicate.name="EOTR_"+cfg["short"]+"_SettlementCollision_"+source_obj.name
            collection.objects.link(duplicate)
            duplicate.data.materials.clear()
            collision_duplicates.append(duplicate)
        collision=join_objects(
            collection,collision_duplicates,
            "EOTR_"+cfg["short"]+"_Settlement_TerrainCollision")
        collision["eotr_asset_role"]="Merged static collision for walkable settlement architecture"
        collision["eotr_settlement_buildings"]=len(names)

        # Export every visual object in the settlement collection, including
        # plaza props and landmarks that are intentionally not structural collision.
        visible_objects=[
            obj for obj in list(collection.objects)
            if obj.type=="MESH" and obj != collision and obj not in collision_duplicates
        ]
        if len(visible_objects) < 180:
            raise RuntimeError(
                f"{region_id} settlement detail pass produced too few visible meshes: "
                f"{len(visible_objects)}/180."
            )
        visible=join_objects(
            collection,visible_objects,
            "EOTR_"+cfg["short"]+"_Settlement_Environment_LOD0")
        lightmap_uv2 = generate_lightmap_uv2(visible, region_id)
        region_dir=output/region_id
        region_dir.mkdir(parents=True,exist_ok=True)
        prefix=("EOTR_VerdantReach_Settlement" if region_id=="verdant_reach"
                else f"EOTR_{cfg['short']}_AAA_Settlement")

        lod_ratios=(("LOD0",1.0),("LOD1",.58),("LOD2",.28))
        for lod_name,ratio in lod_ratios:
            if lod_name=="LOD0":
                lod_obj=visible
            else:
                lod_obj=visible.copy()
                lod_obj.data=visible.data.copy()
                collection.objects.link(lod_obj)
                lod_obj.name=f"{prefix}_Environment_{lod_name}"
                # Only near-field LOD0 is a static LightmapGI candidate. Far
                # LOD1/2 remain mobile PBR geometry and do not carry a wasted UV2.
                for uv_layer in list(lod_obj.data.uv_layers):
                    if uv_layer.name == "UV2_Lightmap":
                        lod_obj.data.uv_layers.remove(uv_layer)
                modifier=lod_obj.modifiers.new("Settlement mobile LOD reduction","DECIMATE")
                modifier.ratio=ratio
                bpy.ops.object.select_all(action="DESELECT")
                lod_obj.select_set(True)
                bpy.context.view_layer.objects.active=lod_obj
                bpy.ops.object.modifier_apply(modifier=modifier.name)
            filepath=region_dir/f"{prefix}_Environment_{lod_name}.fbx"
            export_fbx(filepath,lod_obj)
            all_records.append({
                "name":filepath.stem,"path":f"{region_id}/{filepath.name}",
                "type":"settlement-environment","region":region_id,"lod":lod_name,
                "vertices":len(lod_obj.data.vertices),
                "triangles":sum(len(poly.vertices)-2 for poly in lod_obj.data.polygons),
                "materials":sorted({mat.name for mat in lod_obj.data.materials if mat}),
                "uv2_layer":lightmap_uv2["uv2_layer"] if lod_name=="LOD0" else "",
                "uv2_loop_count":len(lod_obj.data.loops) if lod_name=="LOD0" else 0,
                "uv2_bounds":lightmap_uv2["uv2_bounds"] if lod_name=="LOD0" else [],
                "uv2_generated_from_uv0":lod_name=="LOD0",
                "lightmap_static_candidate":lod_name=="LOD0",
                "bytes":filepath.stat().st_size,"sha256":sha256(filepath),
                "git_blob_sha1":git_blob_sha1(filepath)
            })
            print(
                f"EOTR_SETTLEMENT_ASSET {region_id}/{lod_name}: "
                f"bytes={filepath.stat().st_size}; "
                f"uv2={'UV2_Lightmap' if lod_name=='LOD0' else 'not-needed-for-far-lod'}")
        collision_path=region_dir/f"{prefix}_TerrainCollision.fbx"
        export_fbx(collision_path,collision)
        all_records.append({
            "name":collision_path.stem,"path":f"{region_id}/{collision_path.name}",
            "type":"settlement-collider","region":region_id,
            "vertices":len(collision.data.vertices),
            "triangles":sum(len(poly.vertices)-2 for poly in collision.data.polygons),
            "bytes":collision_path.stat().st_size,"sha256":sha256(collision_path),
            "git_blob_sha1":git_blob_sha1(collision_path)
        })
        region_records.append({
            "region_id":region_id,"display_name":cfg["short"],
            "collection":collection.name,"building_count":len(names),
            "interior_count":len(names),"life_detail_count":life_detail_count,"buildings":names,
            "plaza":"open central village square with paving, well, benches, stalls and five lanterns",
            "landmark":cfg["landmark"]
        })
        print(f"EOTR_SETTLEMENT_BUILT {region_id}: buildings={len(names)}; LOD0/1/2; merged collision.")

    source_copy=source_dir/"EOTR_Regional_Settlement_Expansion_Source.blend"
    if hasattr(bpy.context.preferences.filepaths,"save_version"):
        bpy.context.preferences.filepaths.save_version=0
    backup=Path(str(source_copy)+".blend1")
    if backup.exists():
        backup.unlink()
    bpy.ops.wm.save_as_mainfile(filepath=str(source_copy))

    manifest={
        "project":"ECHOES OF THE RIFT",
        "pipeline":"Preserved AAA regional Blender master -> additive furnished settlements -> FBX LOD/collision -> Godot 4.8",
        "blender_version":bpy.app.version_string,
        "source_master":"Tools/Blender/Generated/Source/EOTR_AAA_Region_Expansion_Source.blend",
        "source_master_modified":False,
        "unity_sources_modified":False,
        "regions":region_records,
        "assets":all_records,
        "source_blend":{
            "path":"Tools/Blender/Generated/Source/EOTR_Regional_Settlement_Expansion_Source.blend",
            "bytes":source_copy.stat().st_size,"sha256":sha256(source_copy)
        }
    }
    manifest_path=output.parent/"EOTR_Godot_Settlement_Manifest.json"
    manifest_path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    expected=5*4
    if len(all_records)!=expected or sum(item["building_count"] for item in region_records)!=25:
        raise RuntimeError(f"Expected {expected} settlement FBX assets and 25 buildings; found {len(all_records)} assets.")
    print(f"EOTR_SETTLEMENT_EXPANSION_OK regions=5 buildings=25 assets={len(all_records)}")


if __name__=="__main__":
    main()
