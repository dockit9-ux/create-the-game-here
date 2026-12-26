using Godot;
using System;
using System.Linq;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Adds a form-specific finish layer to the preserved Blender hero:
/// GPU-wind mantle and hip cloth plus low-cost PBR armour plates, gorget,
/// upper-arm guards, forearm rails, greaves and hand gauntlets. The imported
/// face, skeleton, animation clips, original armour and weapon remain intact.
/// </summary>
public static class HeroVisualDetailLayer
{
    private const string ClothShaderPath = "res://shaders/eotr_hero_cloth_wind.gdshader";
    private readonly record struct Palette(Color Trim, Color Cloth, Color Energy);

    public static int Apply(
        Skeleton3D skeleton,
        string importedModelName,
        Node3D originalModel,
        out int armorPieceCount)
    {
        armorPieceCount = 0;
        ArgumentNullException.ThrowIfNull(skeleton);
        ArgumentNullException.ThrowIfNull(originalModel);
        if (!GodotObject.IsInstanceValid(skeleton) || !skeleton.IsInsideTree() ||
            !GodotObject.IsInstanceValid(originalModel))
            return 0;
        if (skeleton.GetChildren().Any(child =>
            child.Name.ToString().StartsWith("EOTR_AAA_Cloth_", StringComparison.Ordinal) ||
            child.Name.ToString().StartsWith("EOTR_AAA_Armor_", StringComparison.Ordinal)))
            return 0;

        Shader? clothShader = GD.Load<Shader>(ClothShaderPath);
        if (clothShader is null)
        {
            GD.PushError("[EOTR][HERO_CLOTH] Required GPU cloth shader is missing: " + ClothShaderPath);
            return 0;
        }

        string form = CanonicalForm(importedModelName);
        HeroPresentationProfile identity = HeroPresentationProfiles.Get(form);
        Palette palette = GetPalette(form);
        ShaderMaterial? importedArmour = FindImportedCharacterMaterial(originalModel, "Armour");
        if (importedArmour is null)
        {
            GD.PushError($"[EOTR][HERO_ARMOUR] {form} has no imported character PBR armour material to extend.");
            return 0;
        }

        ShaderMaterial armourMaterial = CreateLayeredArmourMaterial(importedArmour, identity, form);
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
            armorPieceCount += AddArmorMesh(chest, "Chest", form, 0, identity, armourMaterial);
        }
        if (hips is not null)
        {
            skeleton.AddChild(hips);
            hips.AddChild(waistMantle);
            pieces++;
            armorPieceCount += AddArmorMesh(hips, "Hips", form, 0, identity, armourMaterial);
        }

        foreach ((string bone, string name, int side) in new[]
        {
            ("Neck", "NeckGuard", 0),
            ("LeftShoulder", "Shoulder_L", -1),
            ("RightShoulder", "Shoulder_R", 1),
            ("LeftUpperArm", "Bicep_L", -1),
            ("RightUpperArm", "Bicep_R", 1),
            ("LeftLowerArm", "Forearm_L", -1),
            ("RightLowerArm", "Forearm_R", 1),
            ("LeftHand", "Gauntlet_L", -1),
            ("RightHand", "Gauntlet_R", 1),
            ("LeftUpperLeg", "Thigh_L", -1),
            ("RightUpperLeg", "Thigh_R", 1),
            ("LeftLowerLeg", "Greave_L", -1),
            ("RightLowerLeg", "Greave_R", 1),
            ("Head", "Crest", 0)
        })
        {
            BoneAttachment3D? attachment = CreateAttachment(
                skeleton, bone, "EOTR_AAA_Armor_" + name);
            if (attachment is null)
                continue;

            skeleton.AddChild(attachment);
            armorPieceCount += AddArmorMesh(
                attachment, name, form, side, identity, armourMaterial);
        }

        if (pieces == 0)
        {
            GD.PushWarning("[EOTR][HERO_CLOTH] Original rig has neither Chest nor Hips attachment point.");
            return 0;
        }

        skeleton.SetMeta("eotr_aaa_cloth_layer", true);
        skeleton.SetMeta("eotr_aaa_cloth_piece_count", pieces);
        skeleton.SetMeta("eotr_aaa_cloth_form", form);
        skeleton.SetMeta("eotr_aaa_armor_layer", armorPieceCount >= 16);
        skeleton.SetMeta("eotr_aaa_armor_piece_count", armorPieceCount);
        skeleton.SetMeta("eotr_aaa_armor_form", form);
        GD.Print($"[EOTR][HERO_PRESENTATION] {form}: cloth={pieces}; " +
            $"PBR armour detail meshes={armorPieceCount}; imported rig/materials preserved.");
        return pieces + armorPieceCount;
    }

    private static ShaderMaterial? FindImportedCharacterMaterial(Node3D root, string category)
    {
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(root))
        {
            if (mesh.Mesh is null)
                continue;

            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                Material? candidate = mesh.GetSurfaceOverrideMaterial(surface) ??
                    mesh.Mesh.SurfaceGetMaterial(surface);
                if (candidate is not ShaderMaterial shaderMaterial ||
                    shaderMaterial.Shader?.ResourcePath != "res://shaders/eotr_character_pbr_mobile.gdshader")
                    continue;

                if (shaderMaterial.ResourceName.Contains(
                    category, StringComparison.OrdinalIgnoreCase))
                    return shaderMaterial;
            }
        }

        return null;
    }

    private static ShaderMaterial CreateLayeredArmourMaterial(
        ShaderMaterial imported,
        HeroPresentationProfile identity,
        string form)
    {
        var material = (ShaderMaterial)imported.Duplicate();
        material.ResourceName = $"EOTR_{form}_LayeredArmour_PBR";
        material.SetShaderParameter("base_color", GetArmourBaseColor(form));
        material.SetShaderParameter("surface_metallic", .78f);
        material.SetShaderParameter("surface_roughness", .29f);
        material.SetShaderParameter("detail_scale", 10.5f);
        material.SetShaderParameter("detail_strength", .17f);
        material.SetShaderParameter("normal_strength", .48f);
        material.SetShaderParameter("form_tint", identity.SurfaceTint);
        material.SetShaderParameter("form_tint_strength", .052f);
        material.SetShaderParameter("form_accent_color", identity.PrimaryAccent);
        material.SetShaderParameter("form_accent_strength", .12f);
        material.SetShaderParameter("form_accent_emission", .085f);
        material.SetShaderParameter("emission_color", identity.PrimaryAccent);
        material.SetShaderParameter("emission_strength", .08f);
        material.SetShaderParameter("emission_pulse", .045f);
        material.SetShaderParameter("pulse_speed", 1.6f);
        // Vertex channels let one mesh carry dark forged plates, metallic trim and
        // restrained form-energy engravings without adding a draw call per ornament.
        material.SetShaderParameter("vertex_tint_strength", .72f);
        material.SetShaderParameter("vertex_emission_strength", .22f);
        return material;
    }

    private static Color GetArmourBaseColor(string form) => form switch
    {
        "wildheart_ascension" => new Color(.34f, .36f, .22f),
        "astral_ascendant" => new Color(.28f, .38f, .59f),
        "rift_sovereign" => new Color(.24f, .16f, .39f),
        _ => new Color(.24f, .39f, .43f)
    };

    private static int AddArmorMesh(
        Node3D parent,
        string piece,
        string form,
        int side,
        HeroPresentationProfile identity,
        ShaderMaterial material)
    {
        ArrayMesh mesh = BuildArmorMesh(piece, form, side, identity);
        if (mesh.GetSurfaceCount() == 0)
        {
            GD.PushError($"[EOTR][HERO_ARMOUR] {form}/{piece} produced an empty armour mesh.");
            return 0;
        }

        var instance = new MeshInstance3D
        {
            Name = "AAA_Armor_" + piece,
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        instance.AddToGroup("hero_armor_detail", true);
        instance.SetMeta("eotr_armor_form", form);
        instance.SetMeta("eotr_armor_piece", piece);
        parent.AddChild(instance);
        return 1;
    }

    private static ArrayMesh BuildArmorMesh(
        string piece,
        string form,
        int side,
        HeroPresentationProfile identity)
    {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        Color forged = new(1f, 1f, 1f, 0f);
        Color accent = new(
            identity.PrimaryAccent.R,
            identity.PrimaryAccent.G,
            identity.PrimaryAccent.B,
            1f);
        Color trim = new(
            identity.SecondaryAccent.R,
            identity.SecondaryAccent.G,
            identity.SecondaryAccent.B,
            .58f);

        switch (piece)
        {
            case "Chest":
                AddChamferedPlate(surface, new Vector3(-.135f, .115f, -.273f),
                    new Vector3(.205f, .175f, .055f), .034f, forged);
                AddChamferedPlate(surface, new Vector3(.135f, .115f, -.273f),
                    new Vector3(.205f, .175f, .055f), .034f, forged);
                AddChamferedPlate(surface, new Vector3(0f, .255f, -.245f),
                    new Vector3(.43f, .052f, .045f), .018f, trim);
                AddChamferedPlate(surface, new Vector3(0f, -.015f, -.235f),
                    new Vector3(.34f, .050f, .042f), .015f, trim);
                AddChamferedPlate(surface, new Vector3(0f, -.085f, -.215f),
                    new Vector3(.30f, .045f, .04f), .014f, forged);
                AddChamferedPlate(surface, new Vector3(0f, .11f, -.315f),
                    new Vector3(.035f, .125f, .024f), .009f, accent);
                AddChamferedPlate(surface, new Vector3(-.245f, .09f, -.22f),
                    new Vector3(.075f, .12f, .045f), .018f, trim);
                AddChamferedPlate(surface, new Vector3(.245f, .09f, -.22f),
                    new Vector3(.075f, .12f, .045f), .018f, trim);
                AddDiamondGem(surface, new Vector3(0f, .105f, -.352f),
                    .105f, .142f, .026f, accent);
                AddDiamondGem(surface, new Vector3(-.28f, .195f, -.252f),
                    .035f, .042f, .014f, trim);
                AddDiamondGem(surface, new Vector3(.28f, .195f, -.252f),
                    .035f, .042f, .014f, trim);
                // Eight fasteners and a three-piece dorsal spine finish the
                // plate assembly without adding separate material draw calls.
                foreach (float x in new[] { -.31f, -.205f, .205f, .31f })
                {
                    AddDiamondGem(surface, new Vector3(x, .245f, -.286f),
                        .018f, .022f, .009f, trim);
                    AddChamferedPlate(surface, new Vector3(x, -.025f, -.265f),
                        new Vector3(.026f, .06f, .018f), .006f, accent);
                }
                for (int index = 0; index < 3; index++)
                {
                    AddChamferedPlate(surface,
                        new Vector3(0f, .205f - index * .105f, .205f),
                        new Vector3(.12f - index * .018f, .072f, .032f),
                        .018f, index == 1 ? accent : forged);
                }
                AddChamferedPlate(surface, new Vector3(-.365f, .07f, -.17f),
                    new Vector3(.042f, .16f, .026f), .012f, forged);
                AddChamferedPlate(surface, new Vector3(.365f, .07f, -.17f),
                    new Vector3(.042f, .16f, .026f), .012f, forged);
                break;

            case "Hips":
                AddChamferedPlate(surface, new Vector3(0f, .19f, -.158f),
                    new Vector3(.46f, .09f, .045f), .022f, forged);
                AddChamferedPlate(surface, new Vector3(-.175f, .015f, -.15f),
                    new Vector3(.115f, .245f, .05f), .025f, forged);
                AddChamferedPlate(surface, new Vector3(.175f, .015f, -.15f),
                    new Vector3(.115f, .245f, .05f), .025f, forged);
                AddChamferedPlate(surface, new Vector3(0f, .19f, -.19f),
                    new Vector3(.12f, .065f, .032f), .018f, accent);
                AddChamferedPlate(surface, new Vector3(0f, .13f, -.19f),
                    new Vector3(.31f, .018f, .018f), .006f, trim);
                AddDiamondGem(surface, new Vector3(0f, .19f, -.219f),
                    .085f, .105f, .018f, accent);
                AddChamferedPlate(surface, new Vector3(-.31f, -.105f, -.145f),
                    new Vector3(.10f, .28f, .042f), .022f, trim);
                AddChamferedPlate(surface, new Vector3(.31f, -.105f, -.145f),
                    new Vector3(.10f, .28f, .042f), .022f, trim);
                for (int index = 0; index < 3; index++)
                {
                    float x = -.26f + index * .26f;
                    AddDiamondGem(surface, new Vector3(x, .18f, -.215f),
                        .025f, .032f, .01f, index == 1 ? accent : trim);
                }
                AddChamferedPlate(surface, new Vector3(0f, -.235f, -.12f),
                    new Vector3(.32f, .045f, .028f), .012f, forged);
                break;

            case "Shoulder_L":
            case "Shoulder_R":
                AddChamferedPlate(surface, new Vector3(side * .035f, .015f, -.055f),
                    new Vector3(.245f, .17f, .075f), .042f, forged);
                AddChamferedPlate(surface, new Vector3(side * .035f, .03f, -.105f),
                    new Vector3(.19f, .058f, .028f), .02f, accent);
                AddChamferedPlate(surface, new Vector3(side * .12f, -.025f, -.02f),
                    new Vector3(.075f, .19f, .055f), .021f, trim);
                if (form == "wildheart_ascension")
                    AddChamferedPlate(surface, new Vector3(side * .145f, .075f, .025f),
                        new Vector3(.075f, .16f, .05f), .025f, accent);
                else if (form == "astral_ascendant")
                    AddChamferedPlate(surface, new Vector3(side * .12f, .10f, -.045f),
                        new Vector3(.065f, .11f, .04f), .02f, accent);
                else if (form == "rift_sovereign")
                    AddChamferedPlate(surface, new Vector3(side * .18f, .025f, .005f),
                        new Vector3(.055f, .24f, .052f), .016f, forged);
                else
                    AddChamferedPlate(surface, new Vector3(side * .12f, .08f, -.06f),
                        new Vector3(.045f, .11f, .03f), .012f, accent);
                AddDiamondGem(surface, new Vector3(side * .035f, .025f, -.142f),
                    .075f, .095f, .024f, accent);
                for (int index = 0; index < 3; index++)
                {
                    AddChamferedPlate(surface,
                        new Vector3(side * (.06f + index * .045f),
                            .14f - index * .065f, -.122f),
                        new Vector3(.11f, .032f, .024f),
                        .009f, index == 1 ? accent : trim);
                }
                AddDiamondGem(surface, new Vector3(side * .20f, .025f, -.10f),
                    .028f, .038f, .012f, trim);
                break;

            case "Forearm_L":
            case "Forearm_R":
                AddChamferedPlate(surface, new Vector3(0f, -.02f, -.065f),
                    new Vector3(.145f, .31f, .052f), .03f, forged);
                AddChamferedPlate(surface, new Vector3(0f, .105f, -.088f),
                    new Vector3(.16f, .043f, .035f), .013f, trim);
                AddChamferedPlate(surface, new Vector3(0f, -.145f, -.088f),
                    new Vector3(.15f, .043f, .035f), .013f, trim);
                AddChamferedPlate(surface, new Vector3(0f, -.02f, -.097f),
                    new Vector3(.027f, .21f, .02f), .008f, accent);
                AddDiamondGem(surface, new Vector3(0f, -.02f, -.124f),
                    .075f, .105f, .018f, accent);
                AddDiamondGem(surface, new Vector3(-.055f, .145f, -.09f),
                    .028f, .035f, .012f, trim);
                AddDiamondGem(surface, new Vector3(.055f, -.185f, -.09f),
                    .028f, .035f, .012f, trim);
                AddChamferedPlate(surface, new Vector3(-.105f, -.02f, -.068f),
                    new Vector3(.034f, .25f, .024f), .008f, trim);
                AddChamferedPlate(surface, new Vector3(.105f, -.02f, -.068f),
                    new Vector3(.034f, .25f, .024f), .008f, forged);
                for (int index = 0; index < 3; index++)
                    AddDiamondGem(surface, new Vector3(0f, -.115f + index * .095f, -.126f),
                        .018f, .022f, .009f, trim);
                break;

            case "Thigh_L":
            case "Thigh_R":
                AddChamferedPlate(surface, new Vector3(0f, -.01f, -.055f),
                    new Vector3(.18f, .29f, .048f), .03f, forged);
                AddChamferedPlate(surface, new Vector3(0f, -.01f, -.086f),
                    new Vector3(.027f, .20f, .018f), .008f, accent);
                AddDiamondGem(surface, new Vector3(0f, .045f, -.11f),
                    .075f, .10f, .018f, accent);
                AddChamferedPlate(surface, new Vector3(-.105f, -.02f, -.045f),
                    new Vector3(.045f, .22f, .026f), .01f, trim);
                AddChamferedPlate(surface, new Vector3(.105f, -.02f, -.045f),
                    new Vector3(.045f, .22f, .026f), .01f, trim);
                AddChamferedPlate(surface, new Vector3(0f, .155f, -.075f),
                    new Vector3(.22f, .035f, .026f), .009f, accent);
                break;

            case "Greave_L":
            case "Greave_R":
                AddChamferedPlate(surface, new Vector3(0f, -.01f, -.06f),
                    new Vector3(.17f, .29f, .055f), .032f, forged);
                AddChamferedPlate(surface, new Vector3(0f, -.01f, -.096f),
                    new Vector3(.035f, .22f, .02f), .01f, accent);
                AddChamferedPlate(surface, new Vector3(0f, .12f, -.08f),
                    new Vector3(.18f, .036f, .025f), .012f, trim);
                AddDiamondGem(surface, new Vector3(0f, .02f, -.126f),
                    .075f, .10f, .022f, accent);
                AddChamferedPlate(surface, new Vector3(0f, -.205f, -.09f),
                    new Vector3(.18f, .045f, .03f), .012f, trim);
                AddChamferedPlate(surface, new Vector3(0f, -.245f, -.06f),
                    new Vector3(.20f, .028f, .025f), .008f, forged);
                for (int index = 0; index < 3; index++)
                    AddDiamondGem(surface,
                        new Vector3(-.07f + index * .07f, .12f, -.114f),
                        .018f, .022f, .009f, trim);
                break;

            case "Crest":
                AddChamferedPlate(surface, new Vector3(0f, .105f, -.13f),
                    new Vector3(.27f, .055f, .042f), .018f, forged);
                AddChamferedPlate(surface, new Vector3(0f, .20f, -.055f),
                    new Vector3(.075f, .15f, .052f), .022f, trim);
                if (form == "rift_sovereign" || form == "wildheart_ascension")
                {
                    AddChamferedPlate(surface, new Vector3(-.105f, .205f, -.035f),
                        new Vector3(.055f, .20f, .042f), .016f, accent);
                    AddChamferedPlate(surface, new Vector3(.105f, .205f, -.035f),
                        new Vector3(.055f, .20f, .042f), .016f, accent);
                }
                else
                    AddChamferedPlate(surface, new Vector3(0f, .235f, -.09f),
                        new Vector3(.18f, .035f, .026f), .01f, accent);
                AddDiamondGem(surface, new Vector3(0f, .105f, -.16f),
                    .105f, .135f, .026f, accent);
                AddChamferedPlate(surface, new Vector3(0f, .035f, -.164f),
                    new Vector3(.32f, .028f, .024f), .009f, trim);
                AddChamferedPlate(surface, new Vector3(-.155f, .10f, -.105f),
                    new Vector3(.04f, .12f, .04f), .012f, forged);
                AddChamferedPlate(surface, new Vector3(.155f, .10f, -.105f),
                    new Vector3(.04f, .12f, .04f), .012f, forged);
                AddDiamondGem(surface, new Vector3(0f, .26f, -.105f),
                    .04f, .055f, .018f, trim);
                break;

            case "NeckGuard":
                AddChamferedPlate(surface, new Vector3(0f, .015f, -.085f),
                    new Vector3(.27f, .115f, .045f), .022f, forged);
                AddChamferedPlate(surface, new Vector3(0f, -.06f, -.11f),
                    new Vector3(.19f, .055f, .035f), .014f, trim);
                AddDiamondGem(surface, new Vector3(0f, .02f, -.135f),
                    .045f, .062f, .018f, accent);
                AddChamferedPlate(surface, new Vector3(-.15f, .025f, -.065f),
                    new Vector3(.045f, .14f, .035f), .012f, trim);
                AddChamferedPlate(surface, new Vector3(.15f, .025f, -.065f),
                    new Vector3(.045f, .14f, .035f), .012f, trim);
                break;

            case "Bicep_L":
            case "Bicep_R":
                AddChamferedPlate(surface, new Vector3(0f, .005f, -.055f),
                    new Vector3(.17f, .25f, .055f), .028f, forged);
                AddChamferedPlate(surface, new Vector3(0f, .105f, -.09f),
                    new Vector3(.18f, .045f, .03f), .012f, trim);
                AddChamferedPlate(surface, new Vector3(0f, -.105f, -.09f),
                    new Vector3(.18f, .045f, .03f), .012f, trim);
                AddChamferedPlate(surface, new Vector3(0f, .005f, -.091f),
                    new Vector3(.03f, .17f, .018f), .008f, accent);
                AddDiamondGem(surface, new Vector3(0f, .005f, -.116f),
                    .05f, .068f, .016f, accent);
                break;

            case "Gauntlet_L":
            case "Gauntlet_R":
                AddChamferedPlate(surface, new Vector3(0f, .015f, -.055f),
                    new Vector3(.17f, .20f, .045f), .028f, forged);
                AddChamferedPlate(surface, new Vector3(0f, -.085f, -.085f),
                    new Vector3(.14f, .055f, .03f), .014f, trim);
                for (int index = 0; index < 4; index++)
                {
                    float x = -.06f + index * .04f;
                    AddChamferedPlate(surface, new Vector3(x, .10f, -.072f),
                        new Vector3(.028f, .095f, .032f), .012f,
                        index == 1 || index == 2 ? accent : trim);
                }
                AddDiamondGem(surface, new Vector3(0f, .015f, -.091f),
                    .045f, .06f, .016f, accent);
                break;
        }

        surface.GenerateNormals();
        return surface.Commit();
    }

    private static void AddChamferedPlate(
        SurfaceTool surface,
        Vector3 center,
        Vector3 size,
        float chamfer,
        Color tint)
    {
        float halfX = size.X * .5f;
        float halfY = size.Y * .5f;
        float halfZ = size.Z * .5f;
        float cut = Math.Clamp(chamfer, .002f, Math.Min(halfX, halfY) * .48f);
        Vector2[] outline =
        [
            new(-halfX + cut, -halfY),
            new(halfX - cut, -halfY),
            new(halfX, -halfY + cut),
            new(halfX, halfY - cut),
            new(halfX - cut, halfY),
            new(-halfX + cut, halfY),
            new(-halfX, halfY - cut),
            new(-halfX, -halfY + cut)
        ];
        Vector3 frontCenter = new(center.X, center.Y, center.Z - halfZ);
        Vector3 backCenter = new(center.X, center.Y, center.Z + halfZ);
        Vector3[] front = outline.Select(point =>
            new Vector3(center.X + point.X, center.Y + point.Y, center.Z - halfZ)).ToArray();
        Vector3[] back = outline.Select(point =>
            new Vector3(center.X + point.X, center.Y + point.Y, center.Z + halfZ)).ToArray();

        for (int index = 0; index < outline.Length; index++)
        {
            int next = (index + 1) % outline.Length;
            AddArmorTriangle(surface, frontCenter, front[next], front[index], tint);
            AddArmorTriangle(surface, backCenter, back[index], back[next], tint);
            AddArmorQuad(surface, front[index], front[next], back[next], back[index], tint);
        }
    }

    private static void AddDiamondGem(
        SurfaceTool surface,
        Vector3 center,
        float width,
        float height,
        float depth,
        Color tint)
    {
        float halfWidth = Math.Max(.008f, width * .5f);
        float halfHeight = Math.Max(.008f, height * .5f);
        float halfDepth = Math.Max(.004f, depth * .5f);
        Vector3 front = center + new Vector3(0f, 0f, -halfDepth);
        Vector3 back = center + new Vector3(0f, 0f, halfDepth);
        Vector3 left = center + new Vector3(-halfWidth, 0f, 0f);
        Vector3 top = center + new Vector3(0f, halfHeight, 0f);
        Vector3 right = center + new Vector3(halfWidth, 0f, 0f);
        Vector3 bottom = center + new Vector3(0f, -halfHeight, 0f);

        AddArmorTriangle(surface, front, left, top, tint);
        AddArmorTriangle(surface, front, top, right, tint);
        AddArmorTriangle(surface, front, right, bottom, tint);
        AddArmorTriangle(surface, front, bottom, left, tint);
        AddArmorTriangle(surface, back, top, left, tint);
        AddArmorTriangle(surface, back, right, top, tint);
        AddArmorTriangle(surface, back, bottom, right, tint);
        AddArmorTriangle(surface, back, left, bottom, tint);
    }

    private static void AddArmorQuad(
        SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
    {
        AddArmorTriangle(surface, a, b, c, tint);
        AddArmorTriangle(surface, a, c, d, tint);
    }

    private static void AddArmorTriangle(
        SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Color tint)
    {
        surface.SetColor(tint);
        surface.SetUV(new Vector2(0f, 0f));
        surface.AddVertex(a);
        surface.SetUV(new Vector2(1f, 0f));
        surface.AddVertex(b);
        surface.SetUV(new Vector2(.5f, 1f));
        surface.AddVertex(c);
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is T match)
                yield return match;
            foreach (T nested in FindDescendants<T>(child))
                yield return nested;
        }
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

    private static Palette GetPalette(string form)
    {
        HeroPresentationProfile identity = HeroPresentationProfiles.Get(form);
        Color cloth = identity.FormId switch
        {
            "wildheart_ascension" => new Color(.12f, .24f, .075f),
            "astral_ascendant" => new Color(.075f, .12f, .27f),
            "rift_sovereign" => new Color(.065f, .025f, .12f),
            _ => new Color(.025f, .16f, .19f)
        };
        return new Palette(identity.SecondaryAccent, cloth, identity.PrimaryAccent);
    }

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
