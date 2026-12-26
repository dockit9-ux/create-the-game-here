using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Editor;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Materializes the permanent choice made in each regional story quest as a
/// visible landmark beside that quest's authored world location. The scene is
/// rebuilt from the saved choice when a region streams in, and can be updated
/// immediately when the player records a choice while already in that region.
/// </summary>
public static class CampaignChoiceWorldConsequenceComposer
{
    private const string ShaderPath = "res://shaders/eotr_interior_surface_mobile.gdshader";
    private const string RootPrefix = "CampaignChoiceLandmark_";
    private static Shader? _surfaceShader;

    private sealed record LandmarkAnchor(
        string ChoiceId,
        string LocationId,
        Vector3 LocalOffset,
        Color RestorationAccent,
        Color ContainmentAccent);

    private static readonly LandmarkAnchor[] Anchors =
    [
        new("choice.verdant.root_memory", "loc.verdant.rootbound_cavern",
            new Vector3(3.4f, .12f, 1.8f),
            new Color(.22f, .92f, .48f), new Color(.94f, .36f, .16f)),
        new("choice.ember.kiln_future", "loc.ember.ashen_forge",
            new Vector3(3.8f, .12f, -2.2f),
            new Color(1f, .42f, .10f), new Color(.96f, .68f, .22f)),
        new("choice.frost.watcher_record", "loc.frost.windward_observatory",
            new Vector3(3.2f, .12f, 2.6f),
            new Color(.42f, .82f, 1f), new Color(.64f, .88f, 1f)),
        new("choice.mire.last_lantern", "loc.mire.sunken_ferry",
            new Vector3(2.8f, .12f, 2.1f),
            new Color(.48f, 1f, .68f), new Color(.34f, .82f, .94f)),
        new("choice.citadel.erased_names", "loc.citadel.ashen_archive",
            new Vector3(3.4f, .12f, -2.7f),
            new Color(.82f, .48f, 1f), new Color(.46f, .34f, .92f))
    ];

    public static IReadOnlyList<string> ChoiceIds =>
        Anchors.Select(anchor => anchor.ChoiceId).ToArray();

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        if (Anchors.Length != NarrativeChoiceCatalog.Choices.Count ||
            Anchors.Select(anchor => anchor.ChoiceId)
                .Distinct(StringComparer.Ordinal).Count() != Anchors.Length)
            failures.Add("Every permanent regional decision must have one unique world landmark.");

        foreach (LandmarkAnchor anchor in Anchors)
        {
            if (!NarrativeChoiceCatalog.TryGet(anchor.ChoiceId, out _))
                failures.Add("World consequence references a missing story choice: " + anchor.ChoiceId);

            MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(item =>
                item.Id == anchor.LocationId);
            if (location is null || location.Kind is not (
                MapLocationKind.Cave or MapLocationKind.Dungeon or MapLocationKind.Secret))
                failures.Add("World consequence must anchor to an existing authored story POI: " + anchor.LocationId);
        }

        issues = failures.ToArray();
        return issues.Length == 0;
    }

    public static bool TryApply(
        Node3D regionRoot,
        string regionId,
        out bool applied,
        out string failure)
    {
        applied = false;
        failure = "";

        string normalizedRegion = GameCatalog.NormalizeRegionId(regionId ?? "");
        if (regionRoot is null || !GodotObject.IsInstanceValid(regionRoot) ||
            !regionRoot.IsInsideTree())
        {
            failure = "Campaign world consequence requires a live region root.";
            return false;
        }

        if (!Validate(out string[] issues))
        {
            failure = "Campaign world consequence catalogue is incomplete: " +
                string.Join("; ", issues);
            return false;
        }

        EchoesOfTheRift.Systems.CampaignChapterDefinition? chapter = CampaignChapterJournal.Chapters.FirstOrDefault(item =>
            item.RegionId == normalizedRegion);
        if (chapter is null)
        {
            failure = $"No campaign chapter exists for region '{normalizedRegion}'.";
            return false;
        }

        if (!QuestService.Instance.StoryChoices.TryGetValue(
                chapter.StoryChoiceId, out string? optionId))
            return true;

        if (!NarrativeChoiceCatalog.TryResolveOption(
                chapter.StoryChoiceId, optionId,
                out NarrativeChoiceDefinition? choice,
                out NarrativeChoiceOption? option) ||
            choice is null || option is null)
        {
            failure = $"Saved campaign decision '{chapter.StoryChoiceId}' is invalid.";
            return false;
        }

        LandmarkAnchor anchor = Anchors.First(item =>
            item.ChoiceId == chapter.StoryChoiceId);
        MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(item =>
            item.Id == anchor.LocationId && item.RegionId == normalizedRegion);
        if (location is null)
        {
            failure = $"Campaign landmark anchor '{anchor.LocationId}' is missing from '{normalizedRegion}'.";
            return false;
        }

        string nodeName = RootPrefix + normalizedRegion;
        Node? previous = regionRoot.GetNodeOrNull<Node>(nodeName);
        if (previous is not null)
        {
            if (previous.HasMeta("campaign_choice_id") &&
                previous.GetMeta("campaign_choice_id").AsString() == chapter.StoryChoiceId &&
                previous.HasMeta("campaign_option_id") &&
                previous.GetMeta("campaign_option_id").AsString() == option.Id)
                return true;

            previous.QueueFree();
        }

        _surfaceShader ??= GD.Load<Shader>(ShaderPath);
        if (_surfaceShader is null)
        {
            failure = "Mobile PBR shader for regional story landmarks could not be loaded.";
            return false;
        }

        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet stoneTextures =
            EotrProceduralPbrTextureFactory.Get(normalizedRegion, "stone", 256);
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet crystalTextures =
            EotrProceduralPbrTextureFactory.Get(normalizedRegion, "crystal", 256);

        Color accent = option.IsRestoration
            ? anchor.RestorationAccent
            : anchor.ContainmentAccent;
        ShaderMaterial stone = CreateMaterial(
            stoneTextures, new Color(.66f, .70f, .72f), 2.5f);
        ShaderMaterial darkStone = CreateMaterial(
            stoneTextures, new Color(.34f, .39f, .42f), 3.1f);
        ShaderMaterial accentStone = CreateMaterial(
            stoneTextures, accent.Darkened(.22f), 2.1f, accent, .25f);
        ShaderMaterial crystal = CreateMaterial(
            crystalTextures, accent.Lightened(.28f), 2.8f, accent, .8f);

        var landmark = new CampaignConsequenceLandmarkVisual
        {
            Name = nodeName,
            Position = location.MarkerPosition + anchor.LocalOffset
        };
        landmark.SetMeta("campaign_choice_id", chapter.StoryChoiceId);
        landmark.SetMeta("campaign_option_id", option.Id);
        landmark.SetMeta("campaign_landmark_location_id", anchor.LocationId);
        landmark.AddToGroup("campaign_choice_landmarks");
        BuildBase(landmark, stone, darkStone, accentStone);
        BuildRegionalForm(
            landmark, normalizedRegion, option.Id,
            stone, darkStone, accentStone, crystal, accent);
        BuildEnergyPresentation(landmark, crystal, accent);
        landmark.Configure(
            rotationSpeed: option.IsRestoration ? .18f : .31f,
            pulseSpeed: option.IsRestoration ? 1.1f : 1.65f,
            baseLightEnergy: option.IsRestoration ? .72f : .88f);
        regionRoot.AddChild(landmark);

        if (!landmark.IsInsideTree() ||
            landmark.GetNodeOrNull<MeshInstance3D>("EnergyRing") is null ||
            landmark.GetNodeOrNull<OmniLight3D>("StoryAccentLight") is null ||
            FindMeshes(landmark) < 7)
        {
            landmark.QueueFree();
            failure = $"Regional story landmark '{chapter.StoryChoiceId}' failed visual composition.";
            return false;
        }

        applied = true;
        GD.Print(
            $"[EOTR][CAMPAIGN_WORLD] {normalizedRegion}: visible landmark applied for " +
            $"{chapter.StoryChoiceId} -> {option.Id} at {anchor.LocationId}.");
        return true;
    }

    private static ShaderMaterial CreateMaterial(
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet textures,
        Color tint,
        float uvScale,
        Color? emission = null,
        float emissionStrength = 0f)
    {
        var material = new ShaderMaterial
        {
            Shader = _surfaceShader,
            ResourceName = $"EOTR_Campaign_{textures.Biome}_{textures.Family}"
        };
        material.SetShaderParameter("albedo_texture", textures.Albedo);
        material.SetShaderParameter("normal_texture", textures.Normal);
        material.SetShaderParameter("orm_texture", textures.Orm);
        material.SetShaderParameter("base_tint", tint);
        material.SetShaderParameter("uv_scale", uvScale);
        material.SetShaderParameter("normal_strength", .78f);
        material.SetShaderParameter("emission_color", emission ?? Colors.Black);
        material.SetShaderParameter("emission_strength", emissionStrength);
        return material;
    }

    private static void BuildBase(
        Node3D root,
        Material stone,
        Material darkStone,
        Material accentStone)
    {
        AddCylinder(root, "LandmarkFoundation", Vector3.Zero,
            3.7f, .52f, .35f, 16, darkStone);
        AddTorus(root, "FoundationInlay", new Vector3(0f, .56f, 0f),
            2.95f, 3.04f, accentStone,
            new Vector3(Mathf.Pi * .5f, 0f, 0f));
        AddCylinder(root, "FoundationUpperBand", new Vector3(0f, .72f, 0f),
            3.25f, .22f, .22f, 16, stone);
    }

    private static void BuildRegionalForm(
        Node3D root,
        string regionId,
        string optionId,
        Material stone,
        Material darkStone,
        Material accentStone,
        Material crystal,
        Color accent)
    {
        switch (regionId)
        {
            case "verdant_reach":
                if (optionId == "preserve_roots")
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float angle = i * Mathf.Tau / 5f;
                        Vector3 direction = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                        Vector3 position = direction * 1.75f + Vector3.Up * 1.85f;
                        AddCylinder(root, "LivingRoot_" + i, position,
                            .20f, .48f, 3.6f + (i % 2) * .75f, 8, accentStone,
                            new Vector3(0f, 0f, -direction.X * .20f));
                    }
                    AddOrb(root, "PreservedRootHeart", new Vector3(0f, 3.15f, 0f),
                        .62f, crystal);
                    AddTorus(root, "RootMemoryHalo", new Vector3(0f, 2.7f, 0f),
                        .92f, 1.02f, crystal,
                        new Vector3(Mathf.Pi * .5f, 0f, 0f));
                }
                else
                {
                    AddCylinder(root, "HarvestedRootStump", new Vector3(0f, 1.25f, 0f),
                        .82f, 1.18f, 1.95f, 12, darkStone);
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = i * Mathf.Tau / 4f;
                        Vector3 position = new(Mathf.Cos(angle) * 1.7f, 1.25f, Mathf.Sin(angle) * 1.7f);
                        AddCylinder(root, "SeveredRoot_" + i, position,
                            .18f, .38f, 1.65f, 7, accentStone,
                            new Vector3(.24f, angle, -.18f));
                    }
                    AddOrb(root, "HarvestedRiftCore", new Vector3(0f, 2.52f, 0f),
                        .46f, crystal);
                }
                break;

            case "ember_scar":
                if (optionId == "restore_kiln")
                {
                    AddCylinder(root, "RestoredKilnBody", new Vector3(0f, 1.35f, 0f),
                        .9f, 1.35f, 2.1f, 16, stone);
                    AddCylinder(root, "KilnFireBowl", new Vector3(0f, 2.38f, 0f),
                        .62f, .76f, .45f, 16, accentStone);
                    AddOrb(root, "KilnLivingFlame", new Vector3(0f, 2.92f, 0f),
                        .46f, crystal);
                    for (int i = 0; i < 3; i++)
                    {
                        float angle = i * Mathf.Tau / 3f;
                        AddCylinder(root, "KilnChimney_" + i,
                            new Vector3(Mathf.Cos(angle) * 2.1f, 1.9f, Mathf.Sin(angle) * 2.1f),
                            .22f, .32f, 3.2f, 8, darkStone);
                    }
                }
                else
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float x = (i - 2) * 1.28f;
                        AddCylinder(root, "PassFortificationPillar_" + i,
                            new Vector3(x, 1.8f, 0f), .28f, .48f, 3.6f, 10, stone);
                        AddOrb(root, "PassSignal_" + i,
                            new Vector3(x, 3.8f, 0f), .25f, crystal);
                    }
                    AddBox(root, "FortifiedPassCrossBeam",
                        new Vector3(0f, 3.05f, 0f), new Vector3(6.0f, .48f, .58f),
                        accentStone);
                }
                break;

            case "frostveil":
                if (optionId == "reveal_record")
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float x = (i - 1) * 1.8f;
                        AddBox(root, "WatcherRecordMonolith_" + i,
                            new Vector3(x, 2.15f, 0f),
                            new Vector3(1.12f, 3.5f + (i == 1 ? .9f : 0f), .42f),
                            i == 1 ? crystal : stone);
                        AddTorus(root, "RecordSealRing_" + i,
                            new Vector3(x, 2.55f, -.28f), .52f, .62f,
                            accentStone, new Vector3(Mathf.Pi * .5f, 0f, 0f));
                    }
                }
                else
                {
                    AddBox(root, "RefugeProtectiveShield",
                        new Vector3(0f, 2.2f, 0f), new Vector3(5.6f, 3.1f, .32f),
                        accentStone);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i - 1.5f) * 1.7f;
                        AddCylinder(root, "RefugeShieldPillar_" + i,
                            new Vector3(x, 1.75f, 0f), .18f, .32f, 3.5f, 8, stone);
                        AddOrb(root, "RefugeShieldBeacon_" + i,
                            new Vector3(x, 3.7f, 0f), .28f, crystal);
                    }
                }
                break;

            case "drowned_mire":
                if (optionId == "follow_lantern")
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float z = (i - 1.5f) * 1.42f;
                        AddCylinder(root, "FerryGuidanceLanternPost_" + i,
                            new Vector3(0f, 1.45f, z), .12f, .18f, 2.8f, 8, darkStone);
                        AddOrb(root, "FerryGuidanceLantern_" + i,
                            new Vector3(0f, 2.95f, z), .27f, crystal);
                    }
                    AddBox(root, "FerryGuidanceBeam",
                        new Vector3(0f, 3.05f, 0f), new Vector3(.28f, .28f, 5.4f),
                        accentStone);
                }
                else
                {
                    AddBox(root, "SecuredFerryLanding",
                        new Vector3(0f, .9f, 0f), new Vector3(5.7f, .38f, 2.5f),
                        stone);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i - 1.5f) * 1.65f;
                        AddCylinder(root, "LandingGuardPost_" + i,
                            new Vector3(x, 1.9f, -1.05f), .18f, .28f, 2.5f, 8, darkStone);
                        AddOrb(root, "LandingLantern_" + i,
                            new Vector3(x, 3.2f, -1.05f), .25f, crystal);
                    }
                    AddBox(root, "LandingSafetyRail",
                        new Vector3(0f, 2.35f, -1.05f), new Vector3(6.2f, .28f, .34f),
                        accentStone);
                }
                break;

            case "hollow_citadel":
                if (optionId == "restore_names")
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float angle = i * Mathf.Tau / 5f;
                        Vector3 position = new(
                            Mathf.Cos(angle) * 1.9f, 2.0f, Mathf.Sin(angle) * 1.9f);
                        AddBox(root, "RestoredWatchersNameStone_" + i,
                            position, new Vector3(.62f, 3.6f + (i % 2) * .5f, .38f),
                            i % 2 == 0 ? crystal : stone);
                        AddOrb(root, "RestoredNameLight_" + i,
                            position + Vector3.Up * 2.1f, .20f, crystal);
                    }
                    AddTorus(root, "WatchersMemoryCircle",
                        new Vector3(0f, 1.0f, 0f), 2.6f, 2.72f, accentStone);
                }
                else
                {
                    AddBox(root, "SealedArchiveDoor",
                        new Vector3(0f, 2.25f, 0f), new Vector3(4.2f, 4.2f, .72f),
                        darkStone);
                    AddTorus(root, "ArchiveContainmentSeal",
                        new Vector3(0f, 2.5f, -.48f), 1.35f, 1.52f, crystal,
                        new Vector3(Mathf.Pi * .5f, 0f, 0f));
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i % 2 == 0 ? -1 : 1) * 2.5f;
                        float z = i < 2 ? -1.4f : 1.4f;
                        AddCylinder(root, "ArchiveSealPillar_" + i,
                            new Vector3(x, 1.9f, z), .22f, .38f, 3.8f, 10, accentStone);
                    }
                }
                break;
        }

        _ = accent;
    }

    private static void BuildEnergyPresentation(
        CampaignConsequenceLandmarkVisual root,
        Material crystal,
        Color accent)
    {
        AddTorus(root, "EnergyRing",
            new Vector3(0f, 3.0f, 0f), 2.12f, 2.2f, crystal,
            new Vector3(Mathf.Pi * .5f, 0f, 0f));
        AddTorus(root, "SecondaryEnergyRing",
            new Vector3(0f, 2.95f, 0f), 2.48f, 2.53f, crystal,
            new Vector3(Mathf.Pi * .5f, .42f, .28f));
        root.AddChild(new OmniLight3D
        {
            Name = "StoryAccentLight",
            Position = new Vector3(0f, 3.0f, .1f),
            LightColor = accent,
            LightEnergy = .78f,
            OmniRange = 9f,
            ShadowEnabled = false
        });
    }

    private static void AddBox(
        Node3D root, string nodeName, Vector3 position, Vector3 size, Material material)
    {
        root.AddChild(new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = material,
            Position = position
        });
    }

    private static void AddCylinder(
        Node3D root,
        string nodeName,
        Vector3 position,
        float topRadius,
        float bottomRadius,
        float height,
        int segments,
        Material material,
        Vector3? rotation = null)
    {
        root.AddChild(new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new CylinderMesh
            {
                TopRadius = topRadius,
                BottomRadius = bottomRadius,
                Height = height,
                RadialSegments = segments,
                Rings = 2
            },
            MaterialOverride = material,
            Position = position,
            Rotation = rotation ?? Vector3.Zero
        });
    }

    private static void AddTorus(
        Node3D root,
        string nodeName,
        Vector3 position,
        float innerRadius,
        float outerRadius,
        Material material,
        Vector3? rotation = null)
    {
        root.AddChild(new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new TorusMesh
            {
                InnerRadius = innerRadius,
                OuterRadius = outerRadius,
                Rings = 8,
                RingSegments = 36
            },
            MaterialOverride = material,
            Position = position,
            Rotation = rotation ?? Vector3.Zero
        });
    }

    private static void AddOrb(
        Node3D root,
        string nodeName,
        Vector3 position,
        float radius,
        Material material)
    {
        root.AddChild(new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new SphereMesh
            {
                Radius = radius,
                Height = radius * 2f,
                RadialSegments = 12,
                Rings = 6
            },
            MaterialOverride = material,
            Position = position
        });
    }

    private static int FindMeshes(Node root) =>
        root.GetChildren().OfType<MeshInstance3D>().Count() +
        root.GetChildren().OfType<Node>().Where(child => child is not MeshInstance3D)
            .Sum(FindMeshes);
}
