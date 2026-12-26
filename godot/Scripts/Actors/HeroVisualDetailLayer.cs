using Godot;
using System;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Adds only the missing cloth silhouette to the preserved Blender hero:
/// a vertically draped back mantle and articulated hip panels. Both surfaces
/// use GPU vertex wind; the original face, armour, ornaments, weapon and rig
/// remain the source of truth and are never duplicated or replaced.
/// </summary>
public static class HeroVisualDetailLayer
{
    private const string ClothShaderPath = "res://shaders/eotr_hero_cloth_wind.gdshader";
    private readonly record struct Palette(Color Trim, Color Cloth, Color Energy);

    public static int Apply(Skeleton3D skeleton, string importedModelName)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        if (!GodotObject.IsInstanceValid(skeleton) || !skeleton.IsInsideTree())
            return 0;
        if (skeleton.GetChildren().Any(child =>
            child.Name.ToString().StartsWith("EOTR_AAA_Cloth_", StringComparison.Ordinal)))
            return 0;

        Shader? clothShader = GD.Load<Shader>(ClothShaderPath);
        if (clothShader is null)
        {
            GD.PushError("[EOTR][HERO_CLOTH] Required GPU cloth shader is missing: " + ClothShaderPath);
            return 0;
        }

        string form = CanonicalForm(importedModelName);
        Palette palette = GetPalette(form);
        MeshInstance3D backMantle = CreateBackMantle(clothShader, palette, form);
        MeshInstance3D waistMantle = CreateWaistMantle(clothShader, palette, form);
        BoneAttachment3D? chest = CreateAttachment(skeleton, "Chest", "EOTR_AAA_Cloth_Chest");
        BoneAttachment3D? hips = CreateAttachment(skeleton, "Hips", "EOTR_AAA_Cloth_Hips");

        int pieces = 0;
        if (chest is not null)
        {
            skeleton.AddChild(chest);
            chest.AddChild(backMantle);
            AddMantleBindings(chest, palette, form);
            pieces += 4;
        }
        if (hips is not null)
        {
            skeleton.AddChild(hips);
            hips.AddChild(waistMantle);
            pieces++;
        }

        if (pieces == 0)
        {
            GD.PushWarning("[EOTR][HERO_CLOTH] Original rig has neither Chest nor Hips attachment point.");
            return 0;
        }

        skeleton.SetMeta("eotr_aaa_cloth_layer", true);
        skeleton.SetMeta("eotr_aaa_cloth_piece_count", pieces);
        skeleton.SetMeta("eotr_aaa_cloth_form", form);
        GD.Print($"[EOTR][HERO_CLOTH] {form}: added {pieces} GPU-wind cloth pieces.");
        return pieces;
    }

    private static string CanonicalForm(string source)
    {
        string value = source.Replace("ImportedForm_", "", StringComparison.OrdinalIgnoreCase)
            .Replace("EOTR_Hero_", "", StringComparison.OrdinalIgnoreCase).ToLowerInvariant();
        if (value.Contains("base", StringComparison.Ordinal)) return "base";
        if (value.Contains("wildheart", StringComparison.Ordinal)) return "wildheart_ascension";
        if (value.Contains("astral", StringComparison.Ordinal)) return "astral_ascendant";
        if (value.Contains("sovereign", StringComparison.Ordinal)) return "rift_sovereign";
        if (value.Contains("awakening", StringComparison.Ordinal)) return "rift_awakening";
        return "base";
    }

    private static Palette GetPalette(string form) => form switch
    {
        "base" => new(
            new Color(.64f, .69f, .76f), new Color(.075f, .11f, .16f), new Color(.16f, .34f, .49f)),
        "wildheart_ascension" => new(
            new Color(.83f, .58f, .22f), new Color(.12f, .24f, .075f), new Color(.36f, .92f, .25f)),
        "astral_ascendant" => new(
            new Color(.84f, .88f, 1f), new Color(.075f, .12f, .27f), new Color(.39f, .68f, 1f)),
        "rift_sovereign" => new(
            new Color(.80f, .57f, .93f), new Color(.065f, .025f, .12f), new Color(.79f, .16f, 1f)),
        _ => new(
            new Color(.73f, .84f, .72f), new Color(.025f, .16f, .19f), new Color(.035f, .90f, .84f))
    };

    private static BoneAttachment3D? CreateAttachment(
        Skeleton3D skeleton, string bone, string attachmentName)
    {
        int boneIndex = skeleton.FindBone(bone);
        if (boneIndex < 0)
        {
            GD.PushWarning($"[EOTR][HERO_CLOTH] The original rig has no '{bone}' bone.");
            return null;
        }

        return new BoneAttachment3D
        {
            Name = attachmentName,
            BoneName = bone,
            BoneIdx = boneIndex,
            OverridePose = false
        };
    }

    private static ShaderMaterial CreateClothMaterial(
        Shader shader, Palette palette, string form, bool waist)
    {
        var material = new ShaderMaterial
        {
            Shader = shader,
            ResourceName = $"EOTR_{form}_{(waist ? "Waist" : "Back")}_Cloth_GPUWind"
        };
        material.SetShaderParameter("cloth_color", palette.Cloth);
        material.SetShaderParameter("cloth_accent", palette.Trim);
        material.SetShaderParameter("wind_strength",
            waist ? .026f : form == "rift_sovereign" ? .082f : .058f);
        material.SetShaderParameter("wind_speed",
            form == "wildheart_ascension" ? 1.25f : .94f);
        material.SetShaderParameter("wind_frequency", waist ? .72f : .54f);
        material.SetShaderParameter("gust_strength", waist ? .22f : .38f);
        material.SetShaderParameter("cloth_roughness", .88f);
        material.SetShaderParameter("cloth_metallic", .015f);
        return material;
    }

    private static StandardMaterial3D CreateTrimMaterial(Palette palette) => new()
    {
        AlbedoColor = palette.Trim,
        Metallic = .72f,
        Roughness = .28f,
        EmissionEnabled = true,
        Emission = palette.Energy,
        EmissionEnergyMultiplier = .48f
    };

    private static MeshInstance3D CreateBackMantle(
        Shader shader, Palette palette, string form)
    {
        const int rows = 18;
        const int columns = 15;
        float length = form switch
        {
            "rift_sovereign" => 1.48f,
            "astral_ascendant" => 1.34f,
            "wildheart_ascension" => 1.18f,
            _ => 1.12f
        };
        float width = form switch
        {
            "rift_sovereign" => .72f,
            "wildheart_ascension" => .76f,
            _ => .66f
        };

        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int row = 0; row < rows - 1; row++)
        {
            float v0 = row / (float)(rows - 1);
            float v1 = (row + 1) / (float)(rows - 1);
            for (int column = 0; column < columns - 1; column++)
            {
                float u0 = column / (float)(columns - 1);
                float u1 = (column + 1) / (float)(columns - 1);
                AddClothVertex(surface, MantlePoint(u0, v0, width, length, form), u0, v0);
                AddClothVertex(surface, MantlePoint(u0, v1, width, length, form), u0, v1);
                AddClothVertex(surface, MantlePoint(u1, v0, width, length, form), u1, v0);
                AddClothVertex(surface, MantlePoint(u1, v0, width, length, form), u1, v0);
                AddClothVertex(surface, MantlePoint(u0, v1, width, length, form), u0, v1);
                AddClothVertex(surface, MantlePoint(u1, v1, width, length, form), u1, v1);
            }
        }

        surface.GenerateNormals();
        ArrayMesh mesh = surface.Commit();
        if (mesh.GetSurfaceCount() == 0)
            throw new InvalidOperationException("Hero back-mantle mesh generation produced no surface.");

        var mantle = new MeshInstance3D
        {
            Name = "AAA_BackMantle_GPUWind",
            Mesh = mesh,
            MaterialOverride = CreateClothMaterial(shader, palette, form, waist: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(
                new Vector3(-.9f, -length - .2f, -.15f),
                new Vector3(1.8f, length + .5f, .75f))
        };
        mantle.AddToGroup("hero_cloth_wind", true);
        mantle.SetMeta("eotr_cloth_surface", "back_mantle");
        return mantle;
    }

    private static Vector3 MantlePoint(float u, float v,
        float width, float length, string form)
    {
        float edge = MathF.Abs(u * 2f - 1f);
        float flare = form == "wildheart_ascension"
            ? 1f + .08f * MathF.Sin(v * 12f)
            : form == "rift_sovereign" ? 1f + .12f * v : 1f;

        float x = (u - .5f) * width * flare;
        // Blender forward imports as Godot -Z. Local -Y drapes down, +Z is behind the hero.
        float y = .13f - v * length + edge * edge * .07f;
        float z = .16f + .075f * MathF.Sin(v * Mathf.Pi) + edge * edge * .055f;
        if (form == "astral_ascendant")
            z += .018f * MathF.Sin(u * Mathf.Tau * 4f);
        return new Vector3(x, y, z);
    }

    private static MeshInstance3D CreateWaistMantle(
        Shader shader, Palette palette, string form)
    {
        const int panelCount = 5;
        const int rows = 11;
        const int columns = 7;
        float length = form == "rift_sovereign" ? .62f :
            form == "astral_ascendant" ? .54f : .48f;

        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int panel = 0; panel < panelCount; panel++)
        {
            float angle = Mathf.Tau * panel / panelCount;
            Vector3 radial = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 tangent = new(Mathf.Cos(angle), 0f, -Mathf.Sin(angle));

            for (int row = 0; row < rows - 1; row++)
            {
                float v0 = row / (float)(rows - 1);
                float v1 = (row + 1) / (float)(rows - 1);
                for (int column = 0; column < columns - 1; column++)
                {
                    float u0 = column / (float)(columns - 1);
                    float u1 = (column + 1) / (float)(columns - 1);
                    AddClothVertex(surface, WaistPoint(radial, tangent, u0, v0, length, panel), u0, v0);
                    AddClothVertex(surface, WaistPoint(radial, tangent, u0, v1, length, panel), u0, v1);
                    AddClothVertex(surface, WaistPoint(radial, tangent, u1, v0, length, panel), u1, v0);
                    AddClothVertex(surface, WaistPoint(radial, tangent, u1, v0, length, panel), u1, v0);
                    AddClothVertex(surface, WaistPoint(radial, tangent, u0, v1, length, panel), u0, v1);
                    AddClothVertex(surface, WaistPoint(radial, tangent, u1, v1, length, panel), u1, v1);
                }
            }
        }

        surface.GenerateNormals();
        ArrayMesh mesh = surface.Commit();
        if (mesh.GetSurfaceCount() == 0)
            throw new InvalidOperationException("Hero waist-cloth mesh generation produced no surface.");

        var waist = new MeshInstance3D
        {
            Name = "AAA_HangingWaistMantle_GPUWind",
            Mesh = mesh,
            MaterialOverride = CreateClothMaterial(shader, palette, form, waist: true),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(
                new Vector3(-.55f, -.9f, -.55f),
                new Vector3(1.1f, 1.0f, 1.1f))
        };
        waist.AddToGroup("hero_cloth_wind", true);
        waist.SetMeta("eotr_cloth_surface", "waist_panels");
        return waist;
    }

    private static Vector3 WaistPoint(Vector3 radial, Vector3 tangent,
        float u, float v, float length, int panel)
    {
        float width = .19f * (1f - v * .20f);
        float radius = .235f + .045f * v;
        float swing = MathF.Sin(v * Mathf.Pi + panel * .7f) * .035f;
        return radial * radius + tangent * ((u - .5f) * width) +
            new Vector3(0f, .17f - v * length, swing);
    }

    private static void AddClothVertex(
        SurfaceTool surface, Vector3 position, float u, float v)
    {
        surface.SetUV(new Vector2(u, v));
        surface.SetColor(new Color(1f, 1f, 1f, v));
        surface.AddVertex(position);
    }

    /// <summary>
    /// Adds a small, bounded set of form-coloured armour inlays to the preserved
    /// Blender skeleton. It does not replace or rebuild the source armour; it
    /// adds edge plates and trim on the original anatomical bones only.
    /// </summary>
    public static int ApplyArmor(Skeleton3D skeleton, string importedModelName)
    {
        ArgumentNullException.ThrowIfNull(skeleton);
        if (!GodotObject.IsInstanceValid(skeleton) || !skeleton.IsInsideTree())
            return 0;
        if (skeleton.GetChildren().Any(child =>
            child.Name.ToString().StartsWith("EOTR_AAA_Armor_", StringComparison.Ordinal)))
            return 0;

        string form = CanonicalForm(importedModelName);
        Palette palette = GetPalette(form);
        StandardMaterial3D armour = CreateTrimMaterial(palette);
        var darkMetal = new StandardMaterial3D
        {
            AlbedoColor = palette.Cloth.Lerp(new Color(.025f, .03f, .045f), .28f),
            Metallic = .64f,
            Roughness = .36f
        };
        var energyInlay = new StandardMaterial3D
        {
            AlbedoColor = palette.Energy,
            Metallic = .42f,
            Roughness = .24f,
            EmissionEnabled = true,
            Emission = palette.Energy,
            EmissionEnergyMultiplier = .82f
        };

        var attachments = new Dictionary<string, BoneAttachment3D>(StringComparer.Ordinal);
        BoneAttachment3D? Attachment(string bone)
        {
            if (attachments.TryGetValue(bone, out BoneAttachment3D? existing))
                return existing;
            BoneAttachment3D? created = CreateAttachment(
                skeleton, bone, "EOTR_AAA_Armor_" + bone);
            if (created is null)
                return null;
            skeleton.AddChild(created);
            attachments.Add(bone, created);
            return created;
        }

        int pieces = 0;
        void AddBox(string bone, string name, Vector3 position,
            Vector3 size, Material material, Vector3? rotation = null)
        {
            BoneAttachment3D? parent = Attachment(bone);
            if (parent is null)
                return;
            var detail = new MeshInstance3D
            {
                Name = "AAA_ArmorDetail_" + name,
                Mesh = new BoxMesh { Size = size },
                MaterialOverride = material,
                Position = position,
                Rotation = rotation ?? Vector3.Zero,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            detail.SetMeta("eotr_hero_armor_detail", true);
            parent.AddChild(detail);
            pieces++;
        }

        void AddSphere(string bone, string name, Vector3 position,
            Vector3 scale, Material material)
        {
            BoneAttachment3D? parent = Attachment(bone);
            if (parent is null)
                return;
            var detail = new MeshInstance3D
            {
                Name = "AAA_ArmorDetail_" + name,
                Mesh = new SphereMesh
                {
                    Radius = .5f,
                    Height = 1f,
                    RadialSegments = 12,
                    Rings = 8
                },
                MaterialOverride = material,
                Position = position,
                Scale = scale,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            detail.SetMeta("eotr_hero_armor_detail", true);
            parent.AddChild(detail);
            pieces++;
        }

        void AddNeckRing()
        {
            BoneAttachment3D? parent = Attachment("Neck");
            if (parent is null)
                return;
            var detail = new MeshInstance3D
            {
                Name = "AAA_ArmorDetail_ArticulatedNeckRing",
                Mesh = new TorusMesh
                {
                    InnerRadius = .078f,
                    OuterRadius = .108f,
                    Rings = 8,
                    RingSegments = 20
                },
                MaterialOverride = armour,
                Position = new Vector3(0f, 0f, -.015f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            detail.SetMeta("eotr_hero_armor_detail", true);
            parent.AddChild(detail);
            pieces++;
        }

        // A narrow brow crest frames the original face rather than covering it.
        AddBox("Head", "ForeheadCrest",
            new Vector3(0f, .105f, -.105f),
            new Vector3(.235f, .042f, .046f), armour);

        AddNeckRing();

        // Segmented chest edging follows the imported chest bone and leaves
        // the original Rift core, chestplate and face unobstructed.
        AddBox("Chest", "ChestLowerEdge",
            new Vector3(0f, -.125f, -.135f),
            new Vector3(.34f, .034f, .035f), armour);
        AddBox("Chest", "ChestLeftRibInlay",
            new Vector3(-.158f, -.015f, -.142f),
            new Vector3(.035f, .205f, .035f), energyInlay);
        AddBox("Chest", "ChestRightRibInlay",
            new Vector3(.158f, -.015f, -.142f),
            new Vector3(.035f, .205f, .035f), energyInlay);

        // The clasp is an inset detail on the existing hip belt, not a second belt.
        AddBox("Hips", "BeltClaspFrame",
            new Vector3(0f, -.018f, -.145f),
            new Vector3(.165f, .105f, .042f), armour);
        AddSphere("Hips", "BeltClaspGem",
            new Vector3(0f, -.018f, -.172f),
            new Vector3(.048f, .055f, .028f), energyInlay);

        // One low-poly pauldron inset per side, kept inside the original
        // shoulder silhouette so it does not interfere with hand/foot IK.
        AddSphere("LeftShoulder", "LeftPauldronInset",
            new Vector3(-.015f, .005f, -.018f),
            new Vector3(.205f, .145f, .16f), armour);
        AddSphere("RightShoulder", "RightPauldronInset",
            new Vector3(.015f, .005f, -.018f),
            new Vector3(.205f, .145f, .16f), armour);

        AddBox("LeftLowerArm", "LeftForearmInlay",
            new Vector3(-.005f, -.035f, -.064f),
            new Vector3(.105f, .19f, .045f), armour);
        AddBox("RightLowerArm", "RightForearmInlay",
            new Vector3(.005f, -.035f, -.064f),
            new Vector3(.105f, .19f, .045f), armour);

        AddBox("LeftLowerLeg", "LeftGreaveInlay",
            new Vector3(-.005f, -.045f, -.071f),
            new Vector3(.125f, .205f, .045f), darkMetal);
        AddBox("RightLowerLeg", "RightGreaveInlay",
            new Vector3(.005f, -.045f, -.071f),
            new Vector3(.125f, .205f, .045f), darkMetal);

        AddBox("LeftFoot", "LeftToeGuard",
            new Vector3(0f, -.075f, -.035f),
            new Vector3(.155f, .082f, .052f), armour);
        AddBox("RightFoot", "RightToeGuard",
            new Vector3(0f, -.075f, -.035f),
            new Vector3(.155f, .082f, .052f), armour);

        skeleton.SetMeta("eotr_aaa_armor_detail_piece_count", pieces);
        skeleton.SetMeta("eotr_aaa_armor_detail_form", form);
        GD.Print($"[EOTR][HERO_ARMOUR] {form}: added {pieces} bone-attached armour inlays.");
        return pieces;
    }

    private static void AddMantleBindings(BoneAttachment3D chest,
        Palette palette, string form)
    {
        float width = form == "rift_sovereign" ? .72f :
            form == "wildheart_ascension" ? .76f : .66f;
        float length = form switch
        {
            "rift_sovereign" => 1.48f,
            "astral_ascendant" => 1.34f,
            "wildheart_ascension" => 1.18f,
            _ => 1.12f
        };
        StandardMaterial3D trim = CreateTrimMaterial(palette);
        AddTrim(chest, "AAA_BackMantle_LeftBinding",
            new Vector3(-width * .52f, -length * .45f, .19f),
            new Vector3(.022f, length * .92f, .035f), trim);
        AddTrim(chest, "AAA_BackMantle_RightBinding",
            new Vector3(width * .52f, -length * .45f, .19f),
            new Vector3(.022f, length * .92f, .035f), trim);
        AddTrim(chest, "AAA_BackMantle_Collar",
            new Vector3(0f, .15f, .19f),
            new Vector3(width * .82f, .07f, .075f), trim);
    }

    private static void AddTrim(Node3D parent, string name,
        Vector3 position, Vector3 size, StandardMaterial3D material)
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
}
