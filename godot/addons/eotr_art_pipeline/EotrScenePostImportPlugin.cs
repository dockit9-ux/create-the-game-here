using Godot;

namespace EchoesOfTheRift.Editor;

/// <summary>
/// Godot 4.8 replacement for Unity GeneratedArtAssetPostprocessor's import policy.
/// Applies deterministic validation and conservative material/LOD/collision settings
/// to the preserved original Blender FBX assets. It never rewrites source FBX/BLEND files.
/// </summary>
[Tool]
public partial class EotrScenePostImportPlugin : EditorScenePostImportPlugin
{
    private const string HeroPrefix = "res://art/characters/EOTR_Hero_";
    private const string EnvironmentPrefix = "res://art/verdant_reach/EOTR_VerdantReach_Environment_";
    private const string TerrainCollisionPath = "res://art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx";
    private const string WillowhavenInteriorPath =
        "res://art/verdant_reach/EOTR_VerdantReach_WillowhavenElderHall.fbx";
    private const string RegionPrefix = "res://art/regions_aaa/";

    private static readonly string[] RequiredBoneNames =
    [
        "Root", "Hips", "Spine", "Chest", "Neck", "Head",
        "LeftUpperArm", "LeftLowerArm", "LeftHand",
        "RightUpperArm", "RightLowerArm", "RightHand",
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
        "RightUpperLeg", "RightLowerLeg", "RightFoot"
    ];

    private static readonly string[] RequiredHeroFacialBoneNames =
    [
        "Jaw", "Eye_L", "Eye_R", "Brow_L", "Brow_R", "Eyelid_L", "Eyelid_R"
    ];

    private static readonly string[] RequiredWeaponVisualStyles =
    [
        "single_sword", "dual_blades", "greatsword", "spear", "bow", "energy_weapon"
    ];

    private static readonly string[] RequiredBaseClips =
    [
        "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy",
        "Dodge", "Transform", "Transform_End", "Block", "Parry",
        "HitReact", "Jump", "Fall", "Land", "Interact", "Cast",
        "Victory", "Defeat", "Cinematic_RiftAwakening",
        "Dialogue_Talk", "Facial_Blink", "Facial_Anger", "Facial_Surprise",
        "Attack_Sword_Light_1", "Attack_Sword_Light_2", "Attack_Sword_Light_3",
        "Attack_Sword_Heavy",
        "Attack_Dual_Light_1", "Attack_Dual_Light_2", "Attack_Dual_Light_3",
        "Attack_Dual_Heavy",
        "Attack_Greatsword_Light", "Attack_Greatsword_Heavy",
        "Attack_Spear_Light", "Attack_Spear_Heavy",
        "Attack_Bow_Light", "Attack_Bow_Heavy",
        "Attack_Energy_Light", "Attack_Energy_Heavy"
    ];

    public override void _GetImportOptions(string path)
    {
        AddImportOption("eotr_asset_profile", ResolveProfile(path));
    }

    public override void _PostProcess(Node scene)
    {
        string profile = GetOptionValue("eotr_asset_profile").AsString();
        if (string.IsNullOrWhiteSpace(profile) || profile == "none")
            return;

        int meshCount = ApplyConservativePbrProfile(scene);
        scene.SetMeta("eotr_import_profile", profile);
        scene.SetMeta("eotr_import_mesh_count", meshCount);

        if (profile.StartsWith("hero:", StringComparison.Ordinal))
        {
            ApplyOriginalCharacterMaterials(scene);
            ValidateHeroRig(scene, profile["hero:".Length..]);
        }
        else if (profile.StartsWith("environment_lod", StringComparison.Ordinal) ||
                 profile.StartsWith("region_lod", StringComparison.Ordinal) ||
                 profile == "region_chunk_lod0")
        {
            ApplyLodProfile(scene, profile);
            int textureResolution = ResolvePbrTextureResolution(profile);
            ApplyOriginalEnvironmentShaders(
                scene,
                validateBiomeCoverage: profile != "region_chunk_lod0",
                textureResolution: textureResolution);
        }
        else if (profile == "willowhaven_interior")
        {
            ApplyOriginalEnvironmentShaders(
                scene, validateBiomeCoverage: false, textureResolution: 512);
            ApplyWillowhavenInteriorCollisionProfile(scene);
        }
        else if (profile == "regional_interior")
        {
            ApplyOriginalEnvironmentShaders(
                scene, validateBiomeCoverage: false, textureResolution: 512);
            ApplyRegionalInteriorCollisionProfile(scene);
        }
        else if (profile.StartsWith("story_gate_", StringComparison.Ordinal))
            ApplyStoryGateAssetProfile(scene, profile);
        else if (profile.StartsWith("actor_", StringComparison.Ordinal))
        {
            ApplyOriginalCharacterMaterials(scene);
            ValidateActorRig(scene, profile);
        }
        else if (profile == "terrain_collision")
            ApplyTerrainCollisionProfile(scene);
    }

    private static string ResolveProfile(string sourcePath)
    {
        if (string.Equals(sourcePath, WillowhavenInteriorPath, StringComparison.Ordinal))
            return "willowhaven_interior";

        if (sourcePath.StartsWith(HeroPrefix, StringComparison.Ordinal) &&
            sourcePath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
        {
            string form = Path.GetFileNameWithoutExtension(sourcePath)
                .Replace("EOTR_Hero_", "", StringComparison.Ordinal);
            return "hero:" + form;
        }

        if (sourcePath.StartsWith(EnvironmentPrefix, StringComparison.Ordinal))
        {
            if (sourcePath.EndsWith("_LOD0.fbx", StringComparison.OrdinalIgnoreCase))
                return "environment_lod0";
            if (sourcePath.EndsWith("_LOD1.fbx", StringComparison.OrdinalIgnoreCase))
                return "environment_lod1";
            if (sourcePath.EndsWith("_LOD2.fbx", StringComparison.OrdinalIgnoreCase))
                return "environment_lod2";
        }

        if (sourcePath == TerrainCollisionPath)
            return "terrain_collision";

        if (sourcePath.StartsWith(RegionPrefix, StringComparison.Ordinal) &&
            sourcePath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
        {
            string fileName = Path.GetFileNameWithoutExtension(sourcePath);
            if (fileName.EndsWith("Interior", StringComparison.OrdinalIgnoreCase))
                return "regional_interior";
            if (fileName.Contains("_Chunk_X", StringComparison.OrdinalIgnoreCase))
                return "region_chunk_lod0";
            if (fileName.EndsWith("_Environment_LOD0", StringComparison.OrdinalIgnoreCase))
                return "region_lod0";
            if (fileName.EndsWith("_Environment_LOD1", StringComparison.OrdinalIgnoreCase))
                return "region_lod1";
            if (fileName.EndsWith("_Environment_LOD2", StringComparison.OrdinalIgnoreCase))
                return "region_lod2";
            if (fileName.EndsWith("_TerrainCollision", StringComparison.OrdinalIgnoreCase))
                return "terrain_collision";
        }

        if (sourcePath.StartsWith("res://art/props/", StringComparison.Ordinal))
        {
            string fileName = Path.GetFileNameWithoutExtension(sourcePath);
            if (fileName == "EOTR_HollowCitadel_AAA_VoidVaultGateFrame")
                return "story_gate_frame";
            if (fileName == "EOTR_HollowCitadel_AAA_VoidVaultGateLeaf")
                return "story_gate_leaf";
        }

        if (sourcePath.StartsWith("res://art/enemies/", StringComparison.Ordinal))
            return "actor_enemy";
        if (sourcePath.StartsWith("res://art/bosses/", StringComparison.Ordinal))
            return "actor_boss";
        if (sourcePath.StartsWith("res://art/npcs/", StringComparison.Ordinal))
            return "actor_npc";
        if (sourcePath.StartsWith("res://art/merchants/", StringComparison.Ordinal))
            return "actor_merchant";

        return "none";
    }

    private static int ApplyConservativePbrProfile(Node root)
    {
        int meshCount = 0;
        foreach (MeshInstance3D mesh in Descendants<MeshInstance3D>(root))
        {
            if (mesh.Mesh is null)
                continue;

            meshCount++;
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;

            // FBX source materials are already separate imported resources. Adjust
            // their physical ranges in place rather than creating per-scene override
            // materials; this preserves texture slots and avoids null override slots.
            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                Material? source = mesh.GetSurfaceOverrideMaterial(surface) ??
                    mesh.Mesh.SurfaceGetMaterial(surface);
                if (source is StandardMaterial3D standard)
                {
                    standard.Metallic = Mathf.Clamp(standard.Metallic, 0f, 1f);
                    standard.Roughness = Mathf.Clamp(standard.Roughness, .15f, 1f);
                }
            }

            if (mesh.MaterialOverride is StandardMaterial3D overrideMaterial)
            {
                overrideMaterial.Metallic = Mathf.Clamp(overrideMaterial.Metallic, 0f, 1f);
                overrideMaterial.Roughness = Mathf.Clamp(overrideMaterial.Roughness, .15f, 1f);
            }
        }

        return meshCount;
    }

    private static void ValidateHeroRig(Node root, string form)
    {
        List<Skeleton3D> skeletons = Descendants<Skeleton3D>(root).ToList();
        List<AnimationPlayer> animationPlayers = Descendants<AnimationPlayer>(root).ToList();

        bool hasSkinnedMeshes = Descendants<MeshInstance3D>(root)
            .Any(mesh => mesh.Skin is not null && mesh.Mesh is not null);
        if (!hasSkinnedMeshes)
        {
            MarkInvalid(root, $"Hero FBX '{form}' contains no skinned MeshInstance3D.");
            return;
        }

        Skeleton3D? skeleton = skeletons.OrderByDescending(item => item.GetBoneCount()).FirstOrDefault();
        int requiredHeroBoneCount = RequiredBoneNames.Length + RequiredHeroFacialBoneNames.Length;
        if (skeleton is null || skeleton.GetBoneCount() < requiredHeroBoneCount)
        {
            MarkInvalid(root, $"Hero FBX '{form}' has no skeleton with at least {requiredHeroBoneCount} humanoid/facial bones.");
            return;
        }

        HashSet<string> boneNames = Enumerable.Range(0, skeleton.GetBoneCount())
            .Select(index => skeleton.GetBoneName(index).ToString())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] missingBones = RequiredBoneNames
            .Concat(RequiredHeroFacialBoneNames)
            .Where(name => !boneNames.Contains(name))
            .ToArray();

        HashSet<string> clips = animationPlayers
            .SelectMany(player => player.GetAnimationList())
            .Select(name => CanonicalClipName(name.ToString()))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string[] missingClips = RequiredBaseClips.Where(name => !clips.Contains(name)).ToArray();
        string signatureClip = form switch
        {
            "WildheartAscension" => "Finisher_Wildheart",
            "AstralAscendant" => "Technique_CelestialSpear",
            "RiftSovereign" => "Ultimate_VoidImpact",
            _ => "Technique_RiftBlast"
        };

        if (!clips.Contains(signatureClip))
            missingClips = missingClips.Append(signatureClip).ToArray();

        MeshInstance3D[] weaponMeshes = Descendants<MeshInstance3D>(root)
            .Where(mesh => mesh.Mesh is not null &&
                mesh.Name.ToString().Contains("_WeaponVisual_", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string WeaponStyleOf(MeshInstance3D mesh)
        {
            string name = mesh.Name.ToString();
            int marker = name.LastIndexOf("_WeaponVisual_", StringComparison.OrdinalIgnoreCase);
            return marker >= 0
                ? name[(marker + "_WeaponVisual_".Length)..].Trim().ToLowerInvariant()
                : "";
        }
        HashSet<string> importedWeaponStyles = weaponMeshes
            .Select(WeaponStyleOf)
            .Where(style => !string.IsNullOrEmpty(style))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string> skinnedWeaponStyles = weaponMeshes
            .Where(mesh => mesh.Skin is not null)
            .Select(WeaponStyleOf)
            .Where(style => !string.IsNullOrEmpty(style))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] missingWeaponStyles = RequiredWeaponVisualStyles
            .Where(style => !importedWeaponStyles.Contains(style))
            .ToArray();
        string[] unskinnedWeaponStyles = RequiredWeaponVisualStyles
            .Where(style => !skinnedWeaponStyles.Contains(style))
            .ToArray();

        bool valid = missingBones.Length == 0 && missingClips.Length == 0 &&
            missingWeaponStyles.Length == 0 && unskinnedWeaponStyles.Length == 0;
        root.SetMeta("eotr_import_validation_ok", valid);
        root.SetMeta("eotr_missing_bones", missingBones);
        root.SetMeta("eotr_missing_clips", missingClips);
        root.SetMeta("eotr_missing_weapon_styles", missingWeaponStyles);
        root.SetMeta("eotr_unskinned_weapon_styles", unskinnedWeaponStyles);
        root.SetMeta("eotr_weapon_visual_count", importedWeaponStyles.Count);
        root.SetMeta("eotr_skinned_weapon_visual_count", skinnedWeaponStyles.Count);

        if (!valid)
        {
            GD.PushError(
                $"EOTR original hero import '{form}' failed parity validation. " +
                $"Missing bones: [{string.Join(", ", missingBones)}]. " +
                $"Missing clips: [{string.Join(", ", missingClips)}]. " +
                $"Missing weapon styles: [{string.Join(", ", missingWeaponStyles)}]. " +
                $"Unskinned weapon styles: [{string.Join(", ", unskinnedWeaponStyles)}].");
            return;
        }

        GD.Print($"[EOTR][IMPORT] Hero '{form}' passed rig/animation/equipment import policy " +
            $"({skeleton.GetBoneCount()} bones, {clips.Count} clips, " +
            $"{importedWeaponStyles.Count} skinned weapon meshes).");
    }

    private static void ValidateActorRig(Node root, string profile)
    {
        string family = profile["actor_".Length..];
        List<Skeleton3D> skeletons = Descendants<Skeleton3D>(root).ToList();
        List<AnimationPlayer> players = Descendants<AnimationPlayer>(root).ToList();
        bool hasSkin = Descendants<MeshInstance3D>(root)
            .Any(mesh => mesh.Mesh is not null && mesh.Skin is not null);
        Skeleton3D? skeleton = skeletons.OrderByDescending(item => item.GetBoneCount()).FirstOrDefault();
        HashSet<string> bones = skeleton is null
            ? new(StringComparer.OrdinalIgnoreCase)
            : Enumerable.Range(0, skeleton.GetBoneCount())
                .Select(index => skeleton.GetBoneName(index).ToString())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] missingBones = RequiredBoneNames.Where(name => !bones.Contains(name)).ToArray();

        HashSet<string> clips = players.SelectMany(player => player.GetAnimationList())
            .Select(name => CanonicalClipName(name.ToString()))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] requiredClips = family switch
        {
            "npc" => ["Idle", "Walk", "Talk", "Work", "Interact"],
            "merchant" => ["Idle", "Walk", "Run", "Talk", "Work", "Interact",
                "Trade", "Present_Goods", "Restock"],
            "boss" => ["Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy",
                "HitReact", "Dodge", "Boss_Sweep", "Boss_Shockwave", "Boss_RiftProjectile"],
            _ => ["Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy",
                "HitReact", "Dodge", "Block", "Parry"]
        };
        string[] missingClips = requiredClips.Where(name => !clips.Contains(name)).ToArray();
        bool valid = hasSkin && skeleton is not null &&
            skeleton.GetBoneCount() >= RequiredBoneNames.Length &&
            missingBones.Length == 0 && missingClips.Length == 0;
        root.SetMeta("eotr_actor_family", family);
        root.SetMeta("eotr_import_validation_ok", valid);
        root.SetMeta("eotr_missing_bones", missingBones);
        root.SetMeta("eotr_missing_clips", missingClips);
        root.SetMeta("eotr_vertex_mesh_count",
            Descendants<MeshInstance3D>(root).Count(mesh => mesh.Mesh is not null));

        if (!valid)
        {
            GD.PushError(
                $"EOTR {family} original FBX failed rig/animation acceptance. " +
                $"Skin={hasSkin}; bones={skeleton?.GetBoneCount() ?? 0}; " +
                $"missing bones=[{string.Join(", ", missingBones)}]; " +
                $"missing clips=[{string.Join(", ", missingClips)}].");
            return;
        }

        GD.Print($"[EOTR][IMPORT] {family} actor passed production rig policy: " +
            $"{skeleton!.GetBoneCount()} bones, {clips.Count} clips, " +
            $"{Descendants<MeshInstance3D>(root).Count(mesh => mesh.Mesh is not null)} mesh.");
    }

    private static void ApplyOriginalCharacterMaterials(Node root)
    {
        Shader? characterShader = GD.Load<Shader>(
            "res://shaders/eotr_character_pbr_mobile.gdshader");
        if (characterShader is null)
        {
            GD.PushError("[EOTR][CHARACTER_MATERIAL] Mobile character PBR shader is missing.");
            return;
        }

        int bodySurfaces = 0;
        int armourSurfaces = 0;
        int energySurfaces = 0;
        int clothSurfaces = 0;
        int untouchedSurfaces = 0;

        foreach (MeshInstance3D mesh in Descendants<MeshInstance3D>(root))
        {
            if (mesh.Mesh is null)
                continue;

            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                Material? source = mesh.GetSurfaceOverrideMaterial(surface) ??
                    mesh.Mesh.SurfaceGetMaterial(surface);
                if (source is not StandardMaterial3D standard)
                {
                    untouchedSurfaces++;
                    continue;
                }

                string materialName = standard.ResourceName;
                string identity = $"{mesh.Name} {materialName}";
                bool isBody = identity.Contains("Body", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("Skin", StringComparison.OrdinalIgnoreCase);
                bool isEnergy = identity.Contains("Energy", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("Aura", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("Glow", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("RiftCore", StringComparison.OrdinalIgnoreCase);
                bool isCloth = !isBody && !isEnergy &&
                    (identity.Contains("Cloth", StringComparison.OrdinalIgnoreCase) ||
                     identity.Contains("Apron", StringComparison.OrdinalIgnoreCase) ||
                     identity.Contains("Mantle", StringComparison.OrdinalIgnoreCase) ||
                     identity.Contains("WingMembrane", StringComparison.OrdinalIgnoreCase) ||
                     identity.Contains("Satchel", StringComparison.OrdinalIgnoreCase));
                bool isArmour = !isBody && !isEnergy && !isCloth;
                string materialCategory = isBody ? "Body" :
                    isEnergy ? "Energy" : isCloth ? "Cloth" : "Armour";
                string sourceMaterialName = string.IsNullOrWhiteSpace(materialName)
                    ? "Surface_" + surface
                    : materialName;

                var material = new ShaderMaterial
                {
                    Shader = characterShader,
                    ResourceName = $"EOTR_Character_{materialCategory}_{sourceMaterialName}"
                };

                material.SetShaderParameter("base_color", standard.AlbedoColor);
                material.SetShaderParameter("surface_metallic",
                    isCloth
                        ? Mathf.Clamp(standard.Metallic, 0f, .08f)
                        : Mathf.Clamp(standard.Metallic, 0f, 1f));
                material.SetShaderParameter("surface_roughness",
                    isCloth
                        ? Mathf.Clamp(Math.Max(standard.Roughness, .72f), .65f, 1f)
                        : Mathf.Clamp(standard.Roughness, .12f, 1f));
                material.SetShaderParameter("detail_scale",
                    isBody ? 4.4f : isEnergy ? 9.2f : isCloth ? 5.6f : 7.4f);
                material.SetShaderParameter("detail_strength",
                    isBody ? .055f : isEnergy ? .12f : isCloth ? .14f : .10f);
                material.SetShaderParameter("normal_strength",
                    standard.NormalEnabled ? .34f :
                    isBody ? .25f : isEnergy ? .46f : isCloth ? .30f : .34f);
                material.SetShaderParameter("backlight_color",
                    isBody ? new Color(.92f, .46f, .34f) : standard.AlbedoColor.Lightened(.12f));
                material.SetShaderParameter("backlight_strength", isBody ? .18f : 0f);
                material.SetShaderParameter("rim_strength",
                    isEnergy ? .34f : isBody ? .10f : isCloth ? .09f : .16f);
                material.SetShaderParameter("rim_tint", isBody ? .74f : .92f);
                material.SetShaderParameter("emission_color",
                    standard.EmissionEnabled ? standard.Emission : standard.AlbedoColor);
                material.SetShaderParameter("emission_strength",
                    isEnergy
                        ? Math.Max(.45f, standard.EmissionEnabled
                            ? standard.EmissionEnergyMultiplier
                            : .9f)
                        : standard.EmissionEnabled
                            ? standard.EmissionEnergyMultiplier
                            : 0f);
                material.SetShaderParameter("emission_pulse", isEnergy ? .19f : 0f);
                material.SetShaderParameter("pulse_speed", isEnergy ? 1.55f : 1.0f);
                material.SetShaderParameter("instance_phase",
                    (float)((mesh.GetInstanceId() % 1009) * .00621 + surface * .173));

                // Preserve authored maps where present. Missing channels are supplied by
                // the deterministic, tileable hero PBR library: skin pores, forged metal
                // grain or crystal-energy facets. This remains an additive Godot import
                // derivative; no original Blender or Unity material source is rewritten.
                string textureFamily = isBody ? "skin" :
                    isEnergy ? "crystal" : isCloth ? "cloth" : "metal";
                EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet textureSet =
                    EotrProceduralPbrTextureFactory.Get("verdant_reach", textureFamily, 512);
                Texture2D albedoTexture = standard.AlbedoTexture ?? textureSet.Albedo;
                Texture2D ormTexture = standard.OrmTexture ?? textureSet.Orm;
                Texture2D normalTexture = standard.NormalEnabled &&
                    standard.NormalTexture is Texture2D authoredNormal
                        ? authoredNormal
                        : textureSet.Normal;

                material.SetShaderParameter("albedo_texture", albedoTexture);
                material.SetShaderParameter("orm_texture", ormTexture);
                material.SetShaderParameter("normal_texture", normalTexture);
                material.SetShaderParameter("use_albedo_texture", true);
                material.SetShaderParameter("use_orm_texture", true);
                material.SetShaderParameter("use_normal_texture", true);
                material.SetMeta("eotr_pbr_texture_set", "hero/" + textureFamily + "/512");
                material.SetMeta("eotr_character_material_family", textureFamily);
                material.SetMeta("eotr_orm_channel_layout", "R=AO;G=Roughness;B=Metallic");

                mesh.SetSurfaceOverrideMaterial(surface, material);
                if (isBody) bodySurfaces++;
                else if (isEnergy) energySurfaces++;
                else if (isCloth) clothSurfaces++;
                else if (isArmour) armourSurfaces++;
            }
        }

        root.SetMeta("eotr_character_body_surfaces", bodySurfaces);
        root.SetMeta("eotr_character_armour_surfaces", armourSurfaces);
        root.SetMeta("eotr_character_energy_surfaces", energySurfaces);
        root.SetMeta("eotr_character_cloth_surfaces", clothSurfaces);
        root.SetMeta("eotr_character_material_surfaces_untouched", untouchedSurfaces);

        if (bodySurfaces + armourSurfaces + energySurfaces + clothSurfaces == 0)
            GD.PushWarning("[EOTR][CHARACTER_MATERIAL] No StandardMaterial3D source surfaces were converted.");
        else
            GD.Print($"[EOTR][CHARACTER_MATERIAL] Mobile character PBR assigned: " +
                $"body={bodySurfaces}, armour={armourSurfaces}, energy={energySurfaces}, cloth={clothSurfaces}, " +
                $"unsupported-source={untouchedSurfaces}.");
    }

    private static int ResolvePbrTextureResolution(string profile) =>
        profile switch
        {
            "environment_lod0" or "region_lod0" or "region_chunk_lod0" => 512,
            "environment_lod1" or "region_lod1" => 384,
            _ => 256
        };

    private static void ApplyOriginalEnvironmentShaders(
        Node root, bool validateBiomeCoverage = true, int textureResolution = 512,
        bool classifyWindFoliage = true)
    {
        Shader? waterShader = GD.Load<Shader>("res://shaders/eotr_water.gdshader");
        Shader? foliageShader = GD.Load<Shader>("res://shaders/eotr_foliage_wind.gdshader");
        Shader? pbrShader = GD.Load<Shader>("res://shaders/eotr_triplanar_pbr.gdshader");
        Shader? riftPortalShader = GD.Load<Shader>("res://shaders/eotr_rift_portal.gdshader");
        if (waterShader is null || foliageShader is null || pbrShader is null ||
            riftPortalShader is null)
        {
            GD.PushError("[EOTR][IMPORT] Required mobile water, foliage, triplanar PBR or Rift portal shader resource is missing.");
            return;
        }

        string importedRootName = root.Name.ToString();
        string biomeId = ResolvePbrBiome(importedRootName);
        int waterSurfaces = 0;
        int foliageSurfaces = 0;
        int pbrSurfaces = 0;
        int riftPortalSurfaces = 0;
        int proceduralPbrSets = 0;
        int triplanarSurfaces = 0;
        foreach (MeshInstance3D mesh in Descendants<MeshInstance3D>(root))
        {
            if (mesh.Mesh is null)
                continue;

            string nodeName = mesh.Name.ToString();
            bool meshLooksLikeWater = nodeName.Contains("River", StringComparison.OrdinalIgnoreCase) ||
                nodeName.Contains("Water", StringComparison.OrdinalIgnoreCase);
            bool meshLooksLikeFoliage = nodeName.Contains("Canopy", StringComparison.OrdinalIgnoreCase) ||
                nodeName.Contains("Fern", StringComparison.OrdinalIgnoreCase) ||
                nodeName.Contains("Foliage", StringComparison.OrdinalIgnoreCase);
            bool meshHasWater = false;
            bool meshHasFoliage = false;

            // Godot's FBX import can combine many Blender objects into a single
            // MeshInstance3D with multiple material surfaces. Classify each imported
            // surface by its authored Blender material/surface name as well as node name.
            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                Material? source = mesh.GetSurfaceOverrideMaterial(surface) ??
                    mesh.Mesh.SurfaceGetMaterial(surface);
                string materialName = source?.ResourceName ?? "";
                string identity = $"{nodeName} {materialName}";

                bool isWater = meshLooksLikeWater ||
                    identity.Contains("River_Enamel", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("Water", StringComparison.OrdinalIgnoreCase);
                bool isRiftPortal = identity.Contains("RiftPortal", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("PortalSurface", StringComparison.OrdinalIgnoreCase);
                bool isWindFoliage = classifyWindFoliage &&
                    (meshLooksLikeFoliage ||
                    identity.Contains("Deep_Foliage", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("Forest_Canopy", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("Fern_Green", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("Foliage", StringComparison.OrdinalIgnoreCase) ||
                    identity.Contains("Leaf", StringComparison.OrdinalIgnoreCase));

                if (isRiftPortal)
                {
                    var portal = new ShaderMaterial
                    {
                        Shader = riftPortalShader,
                        ResourceName = "EOTR_HollowCitadel_RiftPortal_Mobile"
                    };
                    Color sourceColor = source is StandardMaterial3D standardPortal
                        ? standardPortal.AlbedoColor
                        : new Color(.22f, .045f, .72f, 1f);
                    Color sourceEmission = source is StandardMaterial3D emittedPortal &&
                        emittedPortal.EmissionEnabled
                            ? emittedPortal.Emission
                            : new Color(.34f, .07f, 1f, 1f);
                    portal.SetShaderParameter("portal_color", sourceColor);
                    portal.SetShaderParameter("core_color", new Color(.68f, .42f, 1f, 1f));
                    portal.SetShaderParameter("rim_color", sourceEmission);
                    portal.SetShaderParameter("portal_intensity", 2.7f);
                    portal.SetShaderParameter("vortex_speed", .31f);
                    portal.SetShaderParameter("swirl_scale", 7.8f);
                    portal.SetShaderParameter("distortion_strength", .075f);
                    mesh.SetSurfaceOverrideMaterial(surface, portal);
                    riftPortalSurfaces++;
                    mesh.SetMeta("eotr_animated_rift_portal", true);
                    mesh.AddToGroup("world_rift_portal", true);
                    continue;
                }

                if (isWater)
                {
                    var material = new ShaderMaterial
                    {
                        Shader = waterShader,
                        ResourceName = "EOTR_River_MobileWater"
                    };
                    if (source is StandardMaterial3D standardWater)
                    {
                        Color sourceColor = standardWater.AlbedoColor;
                        material.SetShaderParameter("deep_water_color", sourceColor.Darkened(.72f));
                        material.SetShaderParameter("shallow_water_color", sourceColor);
                    }

                    // Physical water is a dielectric, not a metallic blue surface.
                    // A single depth and bounded screen-color sample provide the
                    // mobile absorption/refraction approximation.
                    material.SetShaderParameter("water_metallic", 0.0f);
                    material.SetShaderParameter("water_roughness", .085f);
                    material.SetShaderParameter("water_opacity", .955f);
                    material.SetShaderParameter("depth_absorption_density", .32f);
                    material.SetShaderParameter("refraction_strength", .085f);
                    material.SetShaderParameter("refraction_depth_scale", .55f);
                    material.SetShaderParameter("shore_foam_distance", 1.35f);
                    material.SetShaderParameter("foam_strength", .42f);
                    material.SetShaderParameter("current_direction", new Vector2(.82f, .35f));
                    mesh.SetSurfaceOverrideMaterial(surface, material);
                    waterSurfaces++;
                    meshHasWater = true;
                    continue;
                }

                if (!isWindFoliage && source is StandardMaterial3D standardPbr)
                {
                    string pbrName = string.IsNullOrWhiteSpace(materialName)
                        ? "Surface_" + surface
                        : materialName;
                    var pbr = new ShaderMaterial
                    {
                        Shader = pbrShader,
                        ResourceName = "EOTR_PBR_" + pbrName
                    };
                    pbr.SetShaderParameter("base_color", standardPbr.AlbedoColor);
                    pbr.SetShaderParameter("surface_metallic",
                        Mathf.Clamp(standardPbr.Metallic, 0f, 1f));
                    pbr.SetShaderParameter("surface_roughness",
                        Mathf.Clamp(standardPbr.Roughness, .12f, 1f));
                    pbr.SetShaderParameter("emission_color",
                        standardPbr.EmissionEnabled ? standardPbr.Emission : Colors.Black);
                    pbr.SetShaderParameter("emission_energy",
                        standardPbr.EmissionEnabled
                            ? standardPbr.EmissionEnergyMultiplier
                            : 0f);

                    float detailScale = materialName.Contains("Bark", StringComparison.OrdinalIgnoreCase)
                        ? 7.4f
                        : materialName.Contains("Terrain", StringComparison.OrdinalIgnoreCase)
                            ? 1.45f
                            : materialName.Contains("Bronze", StringComparison.OrdinalIgnoreCase)
                                ? 5.8f
                                : materialName.Contains("Crystal", StringComparison.OrdinalIgnoreCase)
                                    ? 8.2f
                                    : 3.6f;
                    pbr.SetShaderParameter("detail_scale", detailScale);
                    pbr.SetShaderParameter("detail_strength",
                        materialName.Contains("Crystal", StringComparison.OrdinalIgnoreCase) ? .19f : .12f);
                    pbr.SetShaderParameter("normal_strength",
                        materialName.Contains("Bark", StringComparison.OrdinalIgnoreCase) ? .36f : .24f);
                    pbr.SetShaderParameter("detail_normal_strength", .16f);

                    string family = ResolvePbrSurfaceFamily(materialName);
                    EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet textureSet =
                        EotrProceduralPbrTextureFactory.Get(biomeId, family, textureResolution);
                    Texture2D pbrAlbedo = standardPbr.AlbedoTexture ?? textureSet.Albedo;
                    Texture2D pbrOrm = standardPbr.OrmTexture ?? textureSet.Orm;
                    Texture2D pbrNormal = standardPbr.NormalEnabled &&
                        standardPbr.NormalTexture is Texture2D sourceNormal
                            ? sourceNormal
                            : textureSet.Normal;
                    pbr.SetShaderParameter("albedo_texture", pbrAlbedo);
                    pbr.SetShaderParameter("orm_texture", pbrOrm);
                    pbr.SetShaderParameter("normal_texture", pbrNormal);
                    pbr.SetShaderParameter("use_albedo_texture", true);
                    pbr.SetShaderParameter("use_orm_texture", true);
                    pbr.SetShaderParameter("use_normal_texture", true);
                    bool terrainProjection = family == "terrain";
                    pbr.SetShaderParameter("use_triplanar", terrainProjection);
                    pbr.SetShaderParameter("texture_scale",
                        terrainProjection ? .26f : family == "bark" ? 1.35f : 1.1f);
                    pbr.SetMeta("eotr_pbr_texture_set",
                        biomeId + "/" + family + "/" + textureResolution);
                    pbr.SetMeta("eotr_orm_channel_layout", "R=AO;G=Roughness;B=Metallic");
                    proceduralPbrSets++;
                    if (terrainProjection)
                        triplanarSurfaces++;

                    mesh.SetSurfaceOverrideMaterial(surface, pbr);
                    pbrSurfaces++;
                    continue;
                }

                if (!isWindFoliage)
                    continue;

                var foliage = new ShaderMaterial { Shader = foliageShader, ResourceName = "EOTR_WindFoliage" };
                EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet foliageTextures =
                    EotrProceduralPbrTextureFactory.Get(biomeId, "foliage", textureResolution);
                foliage.SetShaderParameter("base_color",
                    source is StandardMaterial3D baseFoliage ? baseFoliage.AlbedoColor : Colors.White);
                foliage.SetShaderParameter("foliage_metallic",
                    source is StandardMaterial3D metalFoliage
                        ? Mathf.Clamp(metalFoliage.Metallic, 0f, .12f)
                        : 0f);
                foliage.SetShaderParameter("foliage_roughness",
                    source is StandardMaterial3D roughFoliage
                        ? Mathf.Clamp(roughFoliage.Roughness, .45f, 1f)
                        : .84f);
                Texture2D foliageAlbedo = source is StandardMaterial3D foliageSource &&
                    foliageSource.AlbedoTexture is Texture2D foliageSourceAlbedo
                        ? foliageSourceAlbedo
                        : foliageTextures.Albedo;
                Texture2D foliageOrm = source is StandardMaterial3D ormSource &&
                    ormSource.OrmTexture is Texture2D sourceOrm
                        ? sourceOrm
                        : foliageTextures.Orm;
                Texture2D foliageNormal = source is StandardMaterial3D normalSource &&
                    normalSource.NormalEnabled && normalSource.NormalTexture is Texture2D sourceNormalMap
                        ? sourceNormalMap
                        : foliageTextures.Normal;
                foliage.SetShaderParameter("albedo_texture", foliageAlbedo);
                foliage.SetShaderParameter("orm_texture", foliageOrm);
                foliage.SetShaderParameter("normal_texture", foliageNormal);
                foliage.SetShaderParameter("use_albedo_texture", true);
                foliage.SetShaderParameter("use_orm_texture", true);
                foliage.SetShaderParameter("use_normal_texture", true);
                foliage.SetShaderParameter("normal_strength", .28f);
                foliage.SetShaderParameter("foliage_translucency", .18f);
                proceduralPbrSets++;
                foliage.SetShaderParameter("instance_phase",
                    (float)((mesh.GetInstanceId() % 1009) * .00621 + surface * .173));
                mesh.SetSurfaceOverrideMaterial(surface, foliage);
                foliageSurfaces++;
                meshHasFoliage = true;
            }

            if (meshHasFoliage)
            {
                mesh.SetMeta("eotr_dynamic_wind", true);
                mesh.AddToGroup("world_foliage", true);
            }
            if (meshHasWater)
                mesh.SetMeta("eotr_animated_water", true);
        }

        root.SetMeta("eotr_water_shader_surface_count", waterSurfaces);
        root.SetMeta("eotr_wind_foliage_surface_count", foliageSurfaces);
        root.SetMeta("eotr_triplanar_pbr_surface_count", pbrSurfaces);
        root.SetMeta("eotr_rift_portal_surface_count", riftPortalSurfaces);
        root.SetMeta("eotr_procedural_pbr_texture_set_count", proceduralPbrSets);
        root.SetMeta("eotr_triplanar_texture_surface_count", triplanarSurfaces);
        bool terrainCollisionAsset = importedRootName.Contains("TerrainCollision", StringComparison.OrdinalIgnoreCase);
        bool portalExpected =
            importedRootName.Contains("HollowCitadel", StringComparison.OrdinalIgnoreCase) &&
            !terrainCollisionAsset;
        bool waterExpected =
            importedRootName.Contains("VerdantReach", StringComparison.OrdinalIgnoreCase) ||
            importedRootName.Contains("DrownedMire", StringComparison.OrdinalIgnoreCase);
        if (validateBiomeCoverage && portalExpected && riftPortalSurfaces == 0)
            GD.PushError("[EOTR][IMPORT] Hollow Citadel is missing its animated Rift portal surface.");
        if (validateBiomeCoverage &&
            ((waterExpected && waterSurfaces == 0) || foliageSurfaces == 0 || pbrSurfaces == 0))
        {
            GD.PushWarning($"[EOTR][IMPORT] Required biome shader coverage incomplete: water={waterSurfaces} (expected={waterExpected}), wind foliage={foliageSurfaces}, triplanar PBR={pbrSurfaces}, rift portal={riftPortalSurfaces} (expected={portalExpected}).");
        }
        else if (pbrSurfaces == 0)
        {
            GD.PushError($"[EOTR][IMPORT] Environment source '{importedRootName}' has no converted mobile PBR surfaces.");
        }
        else
        {
            GD.Print($"[EOTR][IMPORT] Mobile material stack assigned: water={waterSurfaces} (expected={waterExpected}), wind foliage={foliageSurfaces}, PBR={pbrSurfaces}, procedural-map surfaces={proceduralPbrSets}, triplanar-terrain={triplanarSurfaces}, rift portal={riftPortalSurfaces} (expected={portalExpected}, biome-validation={validateBiomeCoverage}).");
        }
    }

    private static string ResolvePbrBiome(string importedRootName)
    {
        if (importedRootName.Contains("EmberScar", StringComparison.OrdinalIgnoreCase))
            return "ember_scar";
        if (importedRootName.Contains("Frostveil", StringComparison.OrdinalIgnoreCase))
            return "frostveil";
        if (importedRootName.Contains("DrownedMire", StringComparison.OrdinalIgnoreCase))
            return "drowned_mire";
        if (importedRootName.Contains("HollowCitadel", StringComparison.OrdinalIgnoreCase))
            return "hollow_citadel";
        return "verdant_reach";
    }

    private static string ResolvePbrSurfaceFamily(string materialName)
    {
        if (materialName.Contains("Terrain", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Ground", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Sand", StringComparison.OrdinalIgnoreCase))
            return "terrain";
        if (materialName.Contains("Bark", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Wood", StringComparison.OrdinalIgnoreCase))
            return "bark";
        if (materialName.Contains("Foliage", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Fern", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Leaf", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Canopy", StringComparison.OrdinalIgnoreCase))
            return "foliage";
        if (materialName.Contains("Bronze", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Metal", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Iron", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Steel", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Accent", StringComparison.OrdinalIgnoreCase))
            return "metal";
        if (materialName.Contains("Crystal", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Rift", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Rune", StringComparison.OrdinalIgnoreCase) ||
            materialName.Contains("Energy", StringComparison.OrdinalIgnoreCase))
            return "crystal";
        return "stone";
    }

    private static void ApplyLodProfile(Node root, string profile)
    {
        (float begin, float end) = profile switch
        {
            "environment_lod0" or "region_lod0" or "region_chunk_lod0" => (0f, 42f),
            "environment_lod1" or "region_lod1" => (42f, 90f),
            _ => (90f, 190f)
        };

        foreach (GeometryInstance3D geometry in Descendants<GeometryInstance3D>(root))
        {
            geometry.VisibilityRangeBegin = begin;
            geometry.VisibilityRangeEnd = end;
            geometry.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled;
        }

        root.SetMeta("eotr_lod_begin", begin);
        root.SetMeta("eotr_lod_end", end);
    }

    private static void ApplyWillowhavenInteriorCollisionProfile(Node root)
    {
        int generated = 0;
        foreach (MeshInstance3D mesh in Descendants<MeshInstance3D>(root).ToArray())
        {
            if (mesh.Mesh is null ||
                !mesh.Name.ToString().Contains(
                    "WillowhavenElderHall_Geometry", StringComparison.Ordinal))
                continue;

            ConcavePolygonShape3D? trimesh = mesh.Mesh.CreateTrimeshShape();
            if (trimesh is null)
                continue;

            if (mesh.Owner is null)
                mesh.Owner = root;

            var body = new StaticBody3D
            {
                Name = "WillowhavenInteriorStaticCollision",
                CollisionLayer = 1,
                CollisionMask = 1
            };
            body.SetMeta("eotr_willowhaven_interior_collision", true);
            body.AddToGroup("world_interior_collision");

            var shape = new CollisionShape3D
            {
                Name = "WillowhavenImportedArchitectureTrimesh",
                Shape = trimesh
            };

            // The Blender FBX mesh remains visible. Only physics is derived here.
            mesh.AddChild(body);
            body.Owner = root;
            body.AddChild(shape);
            shape.Owner = root;
            mesh.SetMeta("eotr_willowhaven_collision_source", true);
            generated++;
        }

        root.SetMeta("eotr_willowhaven_interior_collision_count", generated);
        root.SetMeta("eotr_willowhaven_interior_collision_present", generated == 1);
        if (generated != 1)
            GD.PushError(
                $"Willowhaven FBX must contain exactly one joined hall geometry mesh; colliders created={generated}.");
        else
            GD.Print(
                "[EOTR][IMPORT] Willowhaven Elder Hall retained its visible Blender FBX and received one static trimesh collider.");
    }

    private static void ApplyRegionalInteriorCollisionProfile(Node root)
    {
        int generated = 0;
        foreach (MeshInstance3D mesh in Descendants<MeshInstance3D>(root).ToArray())
        {
            if (mesh.Mesh is null ||
                !mesh.Name.ToString().EndsWith("_Interior_Geometry", StringComparison.Ordinal))
                continue;

            ConcavePolygonShape3D? trimesh = mesh.Mesh.CreateTrimeshShape();
            if (trimesh is null)
                continue;

            if (mesh.Owner is null)
                mesh.Owner = root;

            var body = new StaticBody3D
            {
                Name = "RegionalInteriorStaticCollision",
                CollisionLayer = 1,
                CollisionMask = 1
            };
            body.SetMeta("eotr_regional_interior_collision", true);
            body.AddToGroup("world_interior_collision");

            var shape = new CollisionShape3D
            {
                Name = "RegionalInteriorArchitectureTrimesh",
                Shape = trimesh
            };

            // The joined Blender mesh remains visible; the trimesh is physics-only.
            mesh.AddChild(body);
            body.Owner = root;
            body.AddChild(shape);
            shape.Owner = root;
            mesh.SetMeta("eotr_regional_interior_collision_source", true);
            generated++;
        }

        root.SetMeta("eotr_regional_interior_collision_count", generated);
        root.SetMeta("eotr_regional_interior_collision_present", generated == 1);
        if (generated != 1)
            GD.PushError(
                $"Regional interior FBX must contain exactly one joined interior geometry mesh; colliders created={generated}.");
        else
            GD.Print(
                "[EOTR][IMPORT] Furnished regional interior retained its visible Blender FBX and received one static trimesh collider.");
    }

    private static void ApplyStoryGateAssetProfile(Node root, string profile)
    {
        ApplyOriginalEnvironmentShaders(
            root, validateBiomeCoverage: false, textureResolution: 512,
            classifyWindFoliage: false);

        MeshInstance3D[] meshes = Descendants<MeshInstance3D>(root)
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();
        int surfaceCount = meshes.Sum(mesh => mesh.Mesh!.GetSurfaceCount());
        int mobilePbrSurfaceCount = meshes.Sum(mesh =>
            Enumerable.Range(0, mesh.Mesh?.GetSurfaceCount() ?? 0)
                .Count(surface => mesh.GetSurfaceOverrideMaterial(surface) is ShaderMaterial));
        bool accepted = meshes.Length == 1 &&
            surfaceCount >= 4 &&
            mobilePbrSurfaceCount >= 4;

        root.SetMeta("eotr_story_gate_original_geometry", accepted);
        root.SetMeta("eotr_story_gate_asset_profile", profile);
        root.SetMeta("eotr_story_gate_mesh_count", meshes.Length);
        root.SetMeta("eotr_story_gate_material_surface_count", surfaceCount);
        root.SetMeta("eotr_story_gate_mobile_pbr_surface_count", mobilePbrSurfaceCount);

        foreach (MeshInstance3D mesh in meshes)
        {
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            mesh.SetMeta("eotr_story_gate_original_geometry", true);
        }

        if (!accepted)
            GD.PushError(
                $"[EOTR][IMPORT] Original Void Vault gate asset '{profile}' failed import acceptance: " +
                $"joined meshes={meshes.Length}, source surfaces={surfaceCount}, " +
                $"mobile PBR surfaces={mobilePbrSurfaceCount}.");
        else
            GD.Print(
                $"[EOTR][IMPORT] Original Blender Void Vault {profile} retained: " +
                $"joined meshes={meshes.Length}, mobile PBR surfaces={mobilePbrSurfaceCount}; " +
                "no runtime visible geometry or collision was substituted.");
    }

    private static void ApplyTerrainCollisionProfile(Node root)
    {
        int generated = 0;
        int mireArchitectureComponents = ReadMireArchitectureCollisionCount(root);
        int regionArchitectureComponents = ReadRegionArchitectureCollisionCount(root);
        int regionArchitectureMinimum = ReadRegionArchitectureCollisionMinimum(root);
        bool regionArchitectureExpected = regionArchitectureMinimum > 0;
        bool regionArchitectureAccepted = !regionArchitectureExpected ||
            regionArchitectureComponents >= regionArchitectureMinimum;
        foreach (MeshInstance3D mesh in Descendants<MeshInstance3D>(root).ToArray())
        {
            if (mesh.Mesh is null || mesh.HasMeta("eotr_collision_generated"))
                continue;

            StaticBody3D body = new()
            {
                Name = mesh.Name + "_StaticCollision",
                CollisionLayer = 1,
                CollisionMask = 1
            };
            CollisionShape3D shape = new()
            {
                Name = "TerrainAndSettlementTrimesh",
                Shape = mesh.Mesh.CreateTrimeshShape()
            };

            if (shape.Shape is null)
            {
                // The shape is not yet a child of body on this failure path.
                // Free both native Node instances explicitly; freeing only the
                // body would leave an unparented CollisionShape3D for the C# GC
                // finalizer while Godot is still importing hundreds of meshes.
                shape.Free();
                body.Free();
                continue;
            }

            body.SetMeta(
                "eotr_mire_hut_architecture_collision_components",
                mireArchitectureComponents);
            body.SetMeta(
                "eotr_region_architecture_collision_components",
                regionArchitectureComponents);
            body.SetMeta(
                "eotr_region_architecture_collision_minimum",
                regionArchitectureMinimum);
            // Nodes created by an import post-processor are not serialized into
            // the imported PackedScene unless their Owner is set to the scene root.
            if (mesh.Owner is null)
                mesh.Owner = root;
            mesh.AddChild(body);
            body.Owner = root;
            body.AddChild(shape);
            shape.Owner = root;
            mesh.Visible = false;
            mesh.SetMeta("eotr_collision_generated", true);
            generated++;
        }

        root.SetMeta("eotr_collision_mesh_count", generated);
        root.SetMeta(
            "eotr_mire_hut_architecture_collision_components",
            mireArchitectureComponents);
        root.SetMeta(
            "eotr_region_architecture_collision_components",
            regionArchitectureComponents);
        root.SetMeta(
            "eotr_region_architecture_collision_minimum",
            regionArchitectureMinimum);
        root.SetMeta(
            "eotr_region_architecture_collision_present",
            regionArchitectureAccepted);
        root.SetMeta(
            "eotr_mire_hut_architecture_collision_present",
            mireArchitectureComponents >= 100);
        root.SetMeta("eotr_import_validation_ok", generated > 0 && regionArchitectureAccepted);

        if (generated == 0)
            GD.PushError("EOTR terrain collision FBX produced no valid trimesh collision shapes.");
        else if (!regionArchitectureAccepted)
            GD.PushError(
                $"EOTR expanded region architecture collision is incomplete: " +
                $"{regionArchitectureComponents}/{regionArchitectureMinimum} static components.");
        else
            GD.Print(
                $"[EOTR][IMPORT] Original terrain collision created {generated} static trimesh collider(s); " +
                $"regional architecture={regionArchitectureComponents}/{regionArchitectureMinimum}, " +
                $"legacy Drowned Mire hut components={mireArchitectureComponents}.");
    }

    private static int ReadRegionArchitectureCollisionCount(Node root)
    {
        const string metadataKey = "eotr_region_architecture_collision_component_count";
        int count = root.HasMeta(metadataKey)
            ? root.GetMeta(metadataKey).AsInt32()
            : 0;
        foreach (Node node in Descendants<Node>(root))
        {
            if (node.HasMeta(metadataKey))
                count = Math.Max(count, node.GetMeta(metadataKey).AsInt32());

            string nodeName = node.Name.ToString();
            int marker = nodeName.IndexOf("_ARCH", StringComparison.Ordinal);
            if (marker >= 0)
            {
                int numberStart = marker + 5;
                int numberEnd = nodeName.IndexOf("_MIN", numberStart, StringComparison.Ordinal);
                if (numberEnd > numberStart &&
                    int.TryParse(nodeName[numberStart..numberEnd], out int encodedCount))
                    count = Math.Max(count, encodedCount);
            }
        }
        return Math.Max(0, count);
    }

    private static int ReadRegionArchitectureCollisionMinimum(Node root)
    {
        const string metadataKey = "eotr_region_architecture_collision_minimum";
        int minimum = root.HasMeta(metadataKey)
            ? root.GetMeta(metadataKey).AsInt32()
            : 0;
        foreach (Node node in Descendants<Node>(root))
        {
            if (node.HasMeta(metadataKey))
                minimum = Math.Max(minimum, node.GetMeta(metadataKey).AsInt32());

            string nodeName = node.Name.ToString();
            int marker = nodeName.IndexOf("_MIN", StringComparison.Ordinal);
            if (marker >= 0 &&
                int.TryParse(nodeName[(marker + 4)..], out int encodedMinimum))
                minimum = Math.Max(minimum, encodedMinimum);
        }
        return Math.Max(0, minimum);
    }

    private static int ReadMireArchitectureCollisionCount(Node root)
    {
        const string metadataKey = "eotr_mire_hut_collision_component_count";
        int count = root.HasMeta(metadataKey)
            ? root.GetMeta(metadataKey).AsInt32()
            : 0;

        foreach (Node node in Descendants<Node>(root))
        {
            if (node.HasMeta(metadataKey))
                count = Math.Max(count, node.GetMeta(metadataKey).AsInt32());
        }

        return Math.Max(0, Math.Max(count, ReadRegionArchitectureCollisionCount(root)));
    }

    private static void MarkInvalid(Node root, string message)
    {
        root.SetMeta("eotr_import_validation_ok", false);
        GD.PushError("[EOTR][IMPORT] " + message);
    }

    private static string CanonicalClipName(string source)
    {
        string name = source;
        int pipe = name.LastIndexOf('|');
        if (pipe >= 0 && pipe < name.Length - 1)
            name = name[(pipe + 1)..];

        int slash = name.LastIndexOf('/');
        if (slash >= 0 && slash < name.Length - 1)
            name = name[(slash + 1)..];

        return name;
    }

    private static IEnumerable<T> Descendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;

        foreach (Node child in root.GetChildren())
        {
            foreach (T descendant in Descendants<T>(child))
                yield return descendant;
        }
    }
}
