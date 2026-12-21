#!/usr/bin/env python3
"""Append weapon-specific NLA attack clips to preserved EOTR hero rigs."""
from __future__ import annotations
import hashlib,json,runpy,sys
from pathlib import Path
import bpy

PINNED=(5,2,5)
FORMS=(("RiftAwakening","EOTR_Hero_RiftAwakening"),("WildheartAscension","EOTR_Hero_WildheartAscension"),
       ("AstralAscendant","EOTR_Hero_AstralAscendant"),("RiftSovereign","EOTR_Hero_RiftSovereign"))
STYLES=("SingleSword","DualBlades","Greatsword","Spear","Bow","EnergyWeapon")
STEPS=(1,2,3)

def parse_args():
    import argparse
    raw=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    p=argparse.ArgumentParser()
    p.add_argument("--source-blend",default="Tools/Blender/Generated/Source/EOTR_Art_Source.blend")
    p.add_argument("--output-dir",default="Assets/EchoesOfTheRift/Art/Generated/WeaponMovesets")
    p.add_argument("--source-dir",default="Tools/Blender/Generated/Source")
    return p.parse_args(raw)

def sha(path):
    h=hashlib.sha256()
    with Path(path).open("rb") as f:
        for block in iter(lambda:f.read(1024*1024),b""): h.update(block)
    return h.hexdigest()

def scale(pose,factor):
    return {k:tuple(v[i]*factor for i in range(3)) for k,v in pose.items()}

def vary(pose,step):
    amount=(-1,0,1)[step-1]*13.0
    result=dict(pose)
    for key in ("Hips","Spine","Chest"):
        if key in result:
            x,y,z=result[key]; result[key]=(x,y+amount,z)
    return result

def phases(style,heavy,step):
    profiles={
      "SingleSword":(
        {"Spine":(-8,-12,0),"Chest":(-7,-12,0),"RightUpperArm":(22,-18,36),"RightLowerArm":(-22,0,24),"LeftUpperArm":(10,0,-20)},
        {"Spine":(10,14,0),"Chest":(14,16,0),"RightUpperArm":(-30,12,-68),"RightLowerArm":(-12,0,-28),"LeftUpperArm":(-8,0,-18)},
        {"Chest":(-2,4,0),"RightUpperArm":(-6,0,-26),"RightLowerArm":(-6,0,-8)}),
      "DualBlades":(
        {"Spine":(-9,-12,0),"Chest":(-8,-12,0),"RightUpperArm":(14,-22,44),"RightLowerArm":(-18,0,26),"LeftUpperArm":(14,22,-44),"LeftLowerArm":(-18,0,-26)},
        {"Spine":(18,16,0),"Chest":(17,16,0),"RightUpperArm":(-25,14,-64),"RightLowerArm":(-14,0,-24),"LeftUpperArm":(-25,-14,64),"LeftLowerArm":(-14,0,24)},
        {"Spine":(4,0,0),"RightUpperArm":(-8,0,-22),"LeftUpperArm":(-8,0,22)}),
      "Greatsword":(
        {"Hips":(-8,-12,0),"Spine":(-18,-12,0),"Chest":(-14,-12,0),"RightUpperArm":(48,-14,48),"RightLowerArm":(-38,0,8),"LeftUpperArm":(38,14,-46),"LeftLowerArm":(-34,0,-8)},
        {"Hips":(16,12,0),"Spine":(23,16,0),"Chest":(20,14,0),"RightUpperArm":(-42,16,-72),"RightLowerArm":(-26,0,-10),"LeftUpperArm":(-38,-16,70),"LeftLowerArm":(-23,0,10),"LeftUpperLeg":(8,0,-5),"RightUpperLeg":(-8,0,5)},
        {"Hips":(6,0,0),"Spine":(8,0,0),"RightUpperArm":(-20,0,-30),"LeftUpperArm":(-18,0,28)}),
      "Spear":(
        {"Hips":(-4,-10,0),"Spine":(-8,-10,0),"Chest":(-8,-10,0),"RightUpperArm":(22,-8,24),"RightLowerArm":(-42,0,12),"LeftUpperArm":(-20,0,-22),"LeftLowerArm":(-34,0,-6)},
        {"Hips":(6,4,0),"Spine":(18,4,0),"Chest":(12,4,0),"RightUpperArm":(-22,3,-8),"RightLowerArm":(-7,0,-4),"LeftUpperArm":(-48,0,12),"LeftLowerArm":(-16,0,4),"LeftUpperLeg":(12,0,-6),"RightUpperLeg":(-8,0,6)},
        {"Spine":(6,0,0),"RightUpperArm":(-8,0,-8),"LeftUpperArm":(-26,0,8)}),
      "Bow":(
        {"Spine":(-6,-8,0),"Chest":(-5,-6,0),"LeftUpperArm":(-42,0,-18),"LeftLowerArm":(-12,0,-6),"RightUpperArm":(-24,-38,38),"RightLowerArm":(-58,0,24)},
        {"Spine":(3,3,0),"Chest":(2,3,0),"LeftUpperArm":(-40,0,-16),"LeftLowerArm":(-8,0,-4),"RightUpperArm":(-18,22,18),"RightLowerArm":(-26,0,10)},
        {"Spine":(1,0,0),"LeftUpperArm":(-24,0,-10),"RightUpperArm":(-8,-8,10),"RightLowerArm":(-10,0,6)}),
      "EnergyWeapon":(
        {"Spine":(-10,-4,0),"Chest":(-12,0,0),"LeftUpperArm":(-38,0,-45),"LeftLowerArm":(-45,0,-12),"RightUpperArm":(-38,0,45),"RightLowerArm":(-45,0,12)},
        {"Spine":(14,6,0),"Chest":(18,0,0),"LeftUpperArm":(-62,0,-18),"LeftLowerArm":(-18,0,-6),"RightUpperArm":(-62,0,18),"RightLowerArm":(-18,0,6)},
        {"Spine":(4,0,0),"Chest":(4,0,0),"LeftUpperArm":(-30,0,-10),"RightUpperArm":(-30,0,10)})}
    wind,hit,recover=profiles[style]
    wind,vhit,vrecover=vary(wind,step),vary(hit,step),vary(recover,step)
    if heavy: wind, vhit=scale(wind,1.2),scale(vhit,1.12)
    return [(1,{}),(5,wind),(10 if heavy else 8,vhit),(18 if heavy else 14,vrecover),(28 if heavy else 22,{})]

def main():
    if tuple(bpy.app.version)!=PINNED: raise RuntimeError(f"Expected Blender {PINNED}, got {tuple(bpy.app.version)}")
    args=parse_args(); root=Path.cwd().resolve()
    master=(root/args.source_blend).resolve()
    if not master.is_file() or Path(bpy.data.filepath).resolve()!=master:
        raise RuntimeError("Run from original EOTR_Art_Source.blend; it is never overwritten.")
    master_hash=sha(master)
    output=(root/args.output_dir).resolve(); source_dir=(root/args.source_dir).resolve()
    output.mkdir(parents=True,exist_ok=True); source_dir.mkdir(parents=True,exist_ok=True)
    api=runpy.run_path(str(root/"Tools/Blender/generate_eotr_assets.py"))
    add_action,export_fbx=api["add_action"],api["export_fbx"]
    expected=sorted({f"Weapon_{s}_Light_{n}" for s in STYLES for n in STEPS} |
                    {f"Weapon_{s}_Heavy" for s in STYLES})
    manifest={"project":"ECHOES OF THE RIFT","blender_version":bpy.app.version_string,
      "original_master":{"path":str(master.relative_to(root)),"sha256":master_hash,"modified":False},
      "weapon_clip_count":24,"weapon_styles":list(STYLES),"forms":[]}
    for form,objname in FORMS:
        rig,mesh=bpy.data.objects.get(objname+"_Rig"),bpy.data.objects.get(objname+"_SkinnedMesh")
        if rig is None or mesh is None or rig.type!="ARMATURE" or mesh.type!="MESH":
            raise RuntimeError("Original hero rig/mesh missing: "+form)
        # The source builder skins this mesh with an Armature modifier and
        # parents it to the rig; Blender keeps parent_type="OBJECT" by default.
        # Validate the actual deformation link rather than an unrelated parent enum.
        has_skinning=any(modifier.type=="ARMATURE" and modifier.object==rig
                         for modifier in mesh.modifiers)
        if mesh.parent!=rig or not has_skinning or len(rig.data.bones)<18 or len(mesh.data.vertices)<700:
            raise RuntimeError("Original hero rig/mesh contract failed: "+form)
        original=sorted({strip.name for track in rig.animation_data.nla_tracks for strip in track.strips})
        if len(original)!=19: raise RuntimeError(f"Expected 19 source clips for {form}, got {len(original)}")
        for style in STYLES:
            for step in STEPS: add_action(rig,f"Weapon_{style}_Light_{step}",phases(style,False,step))
            add_action(rig,f"Weapon_{style}_Heavy",phases(style,True,1))
        clips=sorted({strip.name for track in rig.animation_data.nla_tracks for strip in track.strips})
        if len(clips)!=43 or not set(expected).issubset(set(clips)):
            raise RuntimeError(f"Incomplete weapon clip set for {form}: {len(clips)}")
        path=output/(objname+".fbx")
        sockets=[o for o in bpy.context.scene.objects if o.type=="EMPTY" and o.parent==rig]
        export_fbx(path,[rig,mesh]+sockets,include_animation=True)
        manifest["forms"].append({"form":form,"path":str(path.relative_to(root)),
          "vertices":len(mesh.data.vertices),"triangles":sum(len(p.vertices)-2 for p in mesh.data.polygons),
          "bones":len(rig.data.bones),"original_clip_count":len(original),"weapon_clip_count":24,
          "total_clip_count":len(clips),"original_clips":original,"weapon_clips":expected,
          "all_clips":clips,"sha256":sha(path)})
    derivative=source_dir/"EOTR_WeaponMoveset_Source.blend"
    if hasattr(bpy.context.preferences.filepaths,"save_version"): bpy.context.preferences.filepaths.save_version=0
    backup=Path(str(derivative)+".blend1")
    if backup.exists(): backup.unlink()
    bpy.ops.wm.save_as_mainfile(filepath=str(derivative))
    manifest["derivative_blend"]={"path":str(derivative.relative_to(root)),
      "size_bytes":derivative.stat().st_size,"sha256":sha(derivative)}
    manifest_path=output/"EOTR_WeaponMoveset_Manifest.json"
    manifest_path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    if sha(master)!=master_hash: raise RuntimeError("Original Blender master changed.")
    for hero in manifest["forms"]:
        path=root/hero["path"]
        if not path.is_file() or path.stat().st_size<4096 or sha(path)!=hero["sha256"]:
            raise RuntimeError("Weapon FBX integrity failed: "+str(path))
    if derivative.stat().st_size<4096 or sha(derivative)!=manifest["derivative_blend"]["sha256"]:
        raise RuntimeError("Weapon source blend integrity failed.")
    print("EOTR_WEAPON_MOVESETS_OK")
    print("4 hero forms; 6 styles; 24 new clips per form; 43 clips per hero.")

if __name__=="__main__": main()
