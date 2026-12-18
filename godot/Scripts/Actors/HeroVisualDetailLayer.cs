using Godot;
using System;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Non-destructive PBR detail meshes attached to the preserved hero Skeleton3D.
/// Original FBX geometry, Skin, AnimationPlayer, AnimationTree and IK are retained.
/// </summary>
public static class HeroVisualDetailLayer
{
    private const string ClothShaderPath = "res://shaders/eotr_hero_cloth_wind.gdshader";

    private readonly record struct Palette(Color Armour, Color Trim, Color Cloth,
        Color Energy, Color Skin, Color Eye);

    public static int Apply(Skeleton3D skeleton, string importedModelName)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        if (!GodotObject.IsInstanceValid(skeleton) || !skeleton.IsInsideTree())
            return 0;
        if (skeleton.GetChildren().Any(child =>
            child.Name.ToString().StartsWith("EOTR_AAA_", StringComparison.Ordinal)))
            return 0;

        string form = CanonicalForm(importedModelName);
        Palette palette = GetPalette(form);
        int count = 0;

        BoneAttachment3D? head = Attach(skeleton, "Head");
        if (head is not null) count += AddFace(head, palette);
        BoneAttachment3D? chest = Attach(skeleton, "Chest");
        if (chest is not null)
        {
            count += AddChest(chest, palette);
            count += AddMantle(chest, palette, form);
        }
        BoneAttachment3D? hips = Attach(skeleton, "Hips");
        if (hips is not null) count += AddWaist(hips, palette, form);

        foreach ((string bone, float side) in new[]
        {
            ("LeftShoulder", -1f), ("RightShoulder", 1f)
        })
        {
            BoneAttachment3D? attach = Attach(skeleton, bone);
            if (attach is not null) count += AddPauldron(attach, palette, side);
        }

        foreach ((string bone, float side) in new[]
        {
            ("LeftLowerArm", -1f), ("RightLowerArm", 1f)
        })
        {
            BoneAttachment3D? attach = Attach(skeleton, bone);
            if (attach is not null) count += AddForearm(attach, palette, side);
        }

        foreach ((string bone, float side) in new[]
        {
            ("LeftLowerLeg", -1f), ("RightLowerLeg", 1f)
        })
        {
            BoneAttachment3D? attach = Attach(skeleton, bone);
            if (attach is not null) count += AddGreave(attach, palette, side);
        }

        skeleton.SetMeta("eotr_aaa_detail_layer", true);
        skeleton.SetMeta("eotr_aaa_detail_piece_count", count);
        skeleton.SetMeta("eotr_aaa_visual_form", form);
        GD.Print($"[EOTR][HERO_DETAIL] {form}: {count} rig-attached detail pieces.");
        return count;
    }

    private static string CanonicalForm(string source)
    {
        string value = source.Replace("ImportedForm_", "", StringComparison.OrdinalIgnoreCase)
            .Replace("EOTR_Hero_", "", StringComparison.OrdinalIgnoreCase).ToLowerInvariant();
        if (value.Contains("wildheart", StringComparison.Ordinal)) return "wildheart_ascension";
        if (value.Contains("astral", StringComparison.Ordinal)) return "astral_ascendant";
        if (value.Contains("sovereign", StringComparison.Ordinal)) return "rift_sovereign";
        return "rift_awakening";
    }

    private static Palette GetPalette(string form) => form switch
    {
        "wildheart_ascension" => new(
            new Color(.28f,.36f,.17f), new Color(.83f,.58f,.22f),
            new Color(.12f,.24f,.075f), new Color(.36f,.92f,.25f),
            new Color(.31f,.24f,.15f), new Color(.84f,.96f,.72f)),
        "astral_ascendant" => new(
            new Color(.40f,.52f,.75f), new Color(.84f,.88f,1f),
            new Color(.075f,.12f,.27f), new Color(.39f,.68f,1f),
            new Color(.23f,.25f,.36f), new Color(.86f,.94f,1f)),
        "rift_sovereign" => new(
            new Color(.22f,.14f,.32f), new Color(.80f,.57f,.93f),
            new Color(.065f,.025f,.12f), new Color(.79f,.16f,1f),
            new Color(.19f,.15f,.25f), new Color(.95f,.82f,1f)),
        _ => new(
            new Color(.12f,.34f,.38f), new Color(.73f,.84f,.72f),
            new Color(.025f,.16f,.19f), new Color(.035f,.90f,.84f),
            new Color(.13f,.24f,.28f), new Color(.82f,1f,.96f))
    };

    private static BoneAttachment3D? Attach(Skeleton3D skeleton, string bone)
    {
        int index = skeleton.FindBone(bone);
        if (index < 0) return null;
        var attach = new BoneAttachment3D
        {
            Name = "EOTR_AAA_" + bone + "_Detail",
            BoneName = bone
        };
        skeleton.AddChild(attach);
        return attach;
    }

    private static StandardMaterial3D Pbr(Color color, float metallic, float roughness,
        Color? emission = null)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = color, Metallic = metallic, Roughness = roughness
        };
        if (emission.HasValue)
        {
            material.EmissionEnabled = true;
            material.Emission = emission.Value;
            material.EmissionEnergyMultiplier = 1.25f;
        }
        return material;
    }

    private static void Sphere(Node3D parent, string name, Vector3 position,
        Vector3 scale, StandardMaterial3D material, int radial = 20, int rings = 12)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = new SphereMesh
            {
                Radius = 1f, Height = 2f, RadialSegments = radial, Rings = rings
            },
            MaterialOverride = material,
            Position = position,
            Scale = scale,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private static void Box(Node3D parent, string name, Vector3 position,
        Vector3 size, StandardMaterial3D material)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = material,
            Position = position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private static int AddFace(BoneAttachment3D head, Palette p)
    {
        StandardMaterial3D skin = Pbr(p.Skin, .04f, .64f);
        StandardMaterial3D eye = Pbr(new Color(.78f,.88f,.88f), .04f, .2f);
        StandardMaterial3D iris = Pbr(p.Eye, .28f, .18f, p.Energy);
        StandardMaterial3D pupil = Pbr(new Color(.01f,.015f,.02f), .04f, .12f);
        StandardMaterial3D brow = Pbr(p.Armour.Darkened(.2f), .68f, .34f);

        foreach (float side in new[] { -1f, 1f })
        {
            Sphere(head, "AAA_EyeSocket_" + side, new(side*.075f,-.166f,.145f),
                new(.047f,.026f,.032f), skin, 16, 10);
            Sphere(head, "AAA_EyeSclera_" + side, new(side*.075f,-.186f,.145f),
                new(.033f,.018f,.022f), eye, 16, 10);
            Sphere(head, "AAA_EyeIris_" + side, new(side*.075f,-.201f,.145f),
                new(.020f,.011f,.020f), iris, 14, 8);
            Sphere(head, "AAA_EyePupil_" + side, new(side*.075f,-.210f,.145f),
                new(.009f,.006f,.012f), pupil, 12, 8);
            Sphere(head, "AAA_Ear_" + side, new(side*.183f,-.005f,.12f),
                new(.047f,.055f,.094f), skin, 16, 10);
            Box(head, "AAA_Brow_" + side, new(side*.075f,-.184f,.205f),
                new(.105f,.035f,.032f), brow);
        }
        Sphere(head, "AAA_NoseBridge", new(0,-.177f,.112f),
            new(.026f,.034f,.072f), skin, 14, 8);
        Sphere(head, "AAA_NoseTip", new(0,-.196f,.075f),
            new(.035f,.038f,.027f), skin, 14, 8);
        Box(head, "AAA_JawPlate", new(0,-.135f,-.005f),
            new(.25f,.055f,.075f), Pbr(p.Armour,.72f,.33f));
        return 15;
    }

    private static int AddChest(BoneAttachment3D chest, Palette p)
    {
        StandardMaterial3D dark = Pbr(p.Armour.Darkened(.5f), .82f, .28f);
        StandardMaterial3D trim = Pbr(p.Trim, .84f, .23f, p.Energy);
        StandardMaterial3D core = Pbr(p.Energy, .32f, .18f, p.Energy);
        Box(chest,"AAA_CollarPlate",new(0,-.17f,.205f),new(.48f,.085f,.12f),dark);
        Sphere(chest,"AAA_ChestSigil",new(0,-.235f,.025f),new(.105f,.035f,.135f),trim);
        Sphere(chest,"AAA_ChestCore",new(0,-.270f,.025f),new(.057f,.022f,.077f),core);
        Box(chest,"AAA_ChestLowerRib_L",new(-.17f,-.205f,-.15f),new(.16f,.055f,.22f),dark);
        Box(chest,"AAA_ChestLowerRib_R",new(.17f,-.205f,-.15f),new(.16f,.055f,.22f),dark);
        return 5;
    }

    private static int AddPauldron(BoneAttachment3D shoulder, Palette p, float side)
    {
        Sphere(shoulder,"AAA_OuterPauldron_"+side,new(side*.095f,-.005f,.035f),
            new(.255f,.205f,.205f),Pbr(p.Armour,.82f,.29f),22,14);
        Sphere(shoulder,"AAA_PauldronCrest_"+side,new(side*.115f,-.157f,.075f),
            new(.145f,.036f,.105f),Pbr(p.Trim,.88f,.22f,p.Energy),18,10);
        Box(shoulder,"AAA_ShoulderStrap_"+side,new(side*.07f,.005f,-.135f),
            new(.24f,.10f,.045f),Pbr(p.Armour.Darkened(.38f),.75f,.38f));
        return 3;
    }

    private static int AddForearm(BoneAttachment3D forearm, Palette p, float side)
    {
        Sphere(forearm,"AAA_ForearmShell_"+side,new(side*.008f,-.075f,-.12f),
            new(.125f,.075f,.18f),Pbr(p.Armour,.78f,.31f),18,10);
        Box(forearm,"AAA_WristBand_"+side,new(0,-.025f,-.30f),
            new(.17f,.15f,.065f),Pbr(p.Trim,.86f,.22f));
        return 2;
    }

    private static int AddGreave(BoneAttachment3D shin, Palette p, float side)
    {
        Sphere(shin,"AAA_ShinShell_"+side,new(side*.005f,-.075f,-.14f),
            new(.14f,.075f,.23f),Pbr(p.Armour,.84f,.31f),18,10);
        Box(shin,"AAA_GreaveRidge_"+side,new(0,-.133f,-.12f),
            new(.038f,.025f,.27f),Pbr(p.Trim,.86f,.23f));
        Box(shin,"AAA_AnkleRim_"+side,new(0,-.025f,-.34f),
            new(.18f,.14f,.055f),Pbr(p.Trim,.86f,.23f));
        return 3;
    }

    private static int AddWaist(BoneAttachment3D hips, Palette p, string form)
    {
        Box(hips,"AAA_WaistGirdle",new(0,-.12f,.02f),new(.49f,.16f,.12f),
            Pbr(p.Armour,.77f,.36f));
        Sphere(hips,"AAA_GirdleSigil",new(0,-.215f,.02f),new(.09f,.025f,.075f),
            Pbr(p.Trim,.84f,.25f,p.Energy),18,10);
        float length = form == "rift_sovereign" ? .53f : .42f;
        for (int i=0;i<5;i++)
        {
            float angle = Mathf.Tau*i/5f;
            Vector3 radial = new(Mathf.Sin(angle),-Mathf.Cos(angle),0);
            var panel = new MeshInstance3D
            {
                Name="AAA_SkirtPanel_"+i,
                Mesh=new BoxMesh { Size=new Vector3(.19f,.075f,length) },
                MaterialOverride=i%2==0 ? Pbr(p.Armour,.77f,.36f) : Pbr(p.Cloth,.08f,.84f),
                Position=new Vector3(radial.X*.20f,-.035f+radial.Y*.17f,-.22f),
                Rotation=new Vector3(0,angle,Mathf.Sin(angle)*.08f),
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
            };
            hips.AddChild(panel);
        }
        return 7;
    }

    private static int AddMantle(BoneAttachment3D chest, Palette p, string form)
    {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        const int rows=10, columns=10;
        float length = form == "rift_sovereign" ? 1.28f :
            form == "astral_ascendant" ? 1.18f :
            form == "wildheart_ascension" ? 1.0f : .92f;
        for (int row=0;row<rows-1;row++)
        {
            float v0=row/(float)(rows-1), v1=(row+1)/(float)(rows-1);
            for (int column=0;column<columns-1;column++)
            {
                float u0=column/(float)(columns-1), u1=(column+1)/(float)(columns-1);
                Vector3 a=CapePoint(u0,v0,length,form), b=CapePoint(u1,v0,length,form);
                Vector3 c=CapePoint(u0,v1,length,form), d=CapePoint(u1,v1,length,form);
                CapeVertex(surface,a,u0,v0); CapeVertex(surface,c,u0,v1); CapeVertex(surface,b,u1,v0);
                CapeVertex(surface,b,u1,v0); CapeVertex(surface,c,u0,v1); CapeVertex(surface,d,u1,v1);
            }
        }
        surface.GenerateNormals();
        ArrayMesh mesh=surface.Commit();
        Shader? shader=GD.Load<Shader>(ClothShaderPath);
        Material material;
        if (shader is not null)
        {
            var cloth=new ShaderMaterial { Shader=shader };
            cloth.SetShaderParameter("cloth_color",p.Cloth);
            cloth.SetShaderParameter("cloth_accent",p.Trim);
            cloth.SetShaderParameter("wind_strength",form=="rift_sovereign" ? .075f : .052f);
            cloth.SetShaderParameter("wind_speed",form=="wildheart_ascension" ? 1.35f : .92f);
            cloth.SetShaderParameter("cloth_roughness",.82f);
            cloth.SetShaderParameter("cloth_metallic",.06f);
            material=cloth;
        }
        else material=Pbr(p.Cloth,.06f,.84f);

        chest.AddChild(new MeshInstance3D
        {
            Name="AAA_WindAnimatedClothMantle",
            Mesh=mesh,
            MaterialOverride=material,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        });
        StandardMaterial3D edge=Pbr(p.Trim,.78f,.28f,p.Energy);
        Box(chest,"AAA_MantleLeftTrim",new(-.39f,.205f,-length*.53f),new(.024f,.035f,length),edge);
        Box(chest,"AAA_MantleRightTrim",new(.39f,.205f,-length*.53f),new(.024f,.035f,length),edge);
        Box(chest,"AAA_MantleCollar",new(0,.17f,-.015f),new(.56f,.09f,.095f),edge);
        return 4;
    }

    private static Vector3 CapePoint(float u,float v,float length,string form)
    {
        float edge=MathF.Abs(u*2f-1f);
        float width=Mathf.Lerp(.25f,.53f,v);
        if (form=="wildheart_ascension") width*=1f+.10f*MathF.Sin(v*13f);
        else if (form=="rift_sovereign") width*=1f+.06f*MathF.Sin(v*18f);
        float x=(u-.5f)*width*2f;
        float y=.19f+.08f*MathF.Sin(v*Mathf.Pi)+.045f*edge*edge;
        float z=-.055f-v*length+edge*edge*.11f;
        if (form=="astral_ascendant") z+=.025f*MathF.Sin(u*Mathf.Tau*4f);
        return new Vector3(x,y,z);
    }

    private static void CapeVertex(SurfaceTool surface,Vector3 position,float u,float v)
    {
        surface.SetUV(new Vector2(u,v));
        surface.SetColor(new Color(1,1,1,v));
        surface.AddVertex(position);
    }
}
