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
    private const string CombatHeroPrefix = "res://art/characters_combat/EOTR_Hero_";
    private const string EnvironmentPrefix = "res://art/verdant_reach/EOTR_VerdantReach_Environment_";
    private const string TerrainCollisionPath = "res://art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx";
    private const string RegionPrefix = "res://art/regions/";

    private static readonly string[] RequiredBoneNames =
    [
        "Root", "Hips", "Spine", "Chest", "Neck", "Head",
        "LeftUpperArm", "LeftLowerArm", "LeftHand",
        "RightUpperArm", "RightLowerArm", "RightHand",
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
        "RightUpperLeg", "RightLowerLeg", "RightFoot"
    ];

    private static readonly string[] RequiredWeaponClips =
    [
        "Weapon_SingleSword_Light_1", "Weapon_SingleSword_Light_2", "Weapon_SingleSword_Light_3", "Weapon_SingleSword_Heavy",
        "Weapon_DualBlades_Light_1", "Weapon_DualBlades_Light_2", "Weapon_DualBlades_Light_3", "Weapon_DualBlades_Heavy",
        "Weapon_Greatsword_Light_1", "Weapon_Greatsword_Light_2", "Weapon_Greatsword_Light_3", "Weapon_Greatsword_Heavy",
        "Weapon_Spear_Light_1", "Weapon_Spear_Light_2", "Weapon_Spear_Light_3", "Weapon_Spear_Heavy",
        "Weapon_Bow_Light_1", "Weapon_Bow_Light_2", "Weapon_Bow_Light_3", "Weapon_Bow_Heavy",
        "Weapon_EnergyWeapon_Light_1", "Weapon_EnergyWeapon_Light_2", "Weapon_EnergyWeapon_Light_3", "Weapon_EnergyWeapon_Heavy"
    ];

    private static readonly string[] RequiredFormCinematicClips =
    [
        "Transform_RiftAwakening_Entry",
        "Transform_RiftAwakening_Reveal",
        "Transform_WildheartAscension_Entry",
        "Transform_WildheartAscension_Reveal",
        "Transform_AstralAscendant_Entry",
        "Transform_AstralAscendant_Reveal",
        "Transform_RiftSovereign_Entry",
        "Transform_RiftSovereign_Reveal"
    ];

    private static readonly string[] RequiredBaseClips =
    [
        "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy",
        "Dodge", "Transform", "Transform_End", "Block", "Parry",
        "HitReact", "Jump", "Fall", "Land", "Interact", "Cast",
        "Victory", "Defeat"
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

        if (profile.StartsWith("hero_moveset:", StringComparison.Ordinal))
            ValidateHeroRig(scene, profile["hero_moveset:".Length..], requireWeaponMoveset: true);
        else if (profile.StartsWith("hero:", StringComparison.Ordinal))
            ValidateHeroRig(scene, profile["hero:".Length..], requireWeaponMoveset: false);
        else if (profile.StartsWith("environment_lod", StringComparison.Ordinal) ||
                 profile.StartsWith("region_lod", StringComparison.Ordinal))
            ApplyLodProfile(scene, profile);
        else if (profile.StartsWith("actor_", StringComparison.Ordinal))
            ValidateActorRig(scene, profile);
        else if (profile == "terrain_collision")
            ApplyTerrainCollisionProfile(scene);
        else if (profile == "region_landmarks")
            ValidateLandmarkKit(scene);
        else if (profile == "region_interiors")
            ValidateInteriorKit(scene);

        if (profile is "environment_lod0" or "region_lod0" or
            "region_landmarks" or "region_interiors")
            ApplyStaticLightmapCandidateProfile(scene, profile);
        else if (profile is "environment_lod1" or "environment_lod2" or
                 "region_lod1" or "region_lod2")
            ApplyDynamicGiProfile(scene, profile);
    }

    private static string ResolveProfile(string sourcePath)
    {
        if ((sourcePath.StartsWith(HeroPrefix, StringComparison.Ordinal) ||
             sourcePath.StartsWith(CombatHeroPrefix, StringComparison.Ordinal)) &&
            sourcePath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
        {
            string form = Path.GetFileNameWithoutExtension(sourcePath)
                .Replace("EOTR_Hero_", "", StringComparison.Ordinal);
            return sourcePath.StartsWith(CombatHeroPrefix, StringComparison.Ordinal)
                ? "hero_moveset:" + form
                : "hero:" + form;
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
            if (fileName.EndsWith("_Environment_LOD0", StringComparison.OrdinalIgnoreCase))
                return "region_lod0";
            if (fileName.EndsWith("_Environment_LOD1", StringComparison.OrdinalIgnoreCase))
                return "region_lod1";
            if (fileName.EndsWith("_Environment_LOD2", StringComparison.OrdinalIgnoreCase))
                return "region_lod2";
            if (fileName.EndsWith("_TerrainCollision", StringComparison.OrdinalIgnoreCase))
                return "terrain_collision";
            if (fileName.EndsWith("_Landmarks", StringComparison.OrdinalIgnoreCase))
                return "region_landmarks";
            if (fileName.EndsWith("_Interiors", StringComparison.OrdinalIgnoreCase))
                return "region_interiors";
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

    /// <summary>
    /// A LightmapGI bake is only valid when each static surface imports an actual
    /// secondary UV array. A Blender metadata tag alone is not accepted as proof.
    /// </summary>
    private static bool HasValidLightmapUv2(Mesh? mesh, out int vertexCount)
    {
        vertexCount = 0;
        if (mesh is null || mesh.GetSurfaceCount() <= 0)
            return false;

        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
            Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Vector2[] uv2 = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
            if (vertices.Length == 0 || uv2.Length != vertices.Length)
                return false;

            foreach (Vector2 uv in uv2)
            {
                if (!float.IsFinite(uv.X) || !float.IsFinite(uv.Y) ||
                    uv.X < -0.001f || uv.Y < -0.001f ||
                    uv.X > 1.001f || uv.Y > 1.001f)
                    return false;
            }

            vertexCount += vertices.Length;
        }

        return vertexCount > 0;
    }

    /// <summary>
    /// FBX importers do not consistently preserve a second Blender UV channel.
    /// Generate UV2 through Godot's supported ArrayMesh lightmap unwrap in the
    /// editor import pass, then verify the actual ARRAY_TEX_UV2 buffers.
    /// </summary>
    private static bool EnsureValidLightmapUv2(
        MeshInstance3D instance,
        float texelSize,
        out int vertexCount)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (HasValidLightmapUv2(instance.Mesh, out vertexCount))
            return true;

        if (instance.Mesh is not ArrayMesh sourceMesh)
        {
            vertexCount = 0;
            return false;
        }

        ArrayMesh generatedMesh = (ArrayMesh)sourceMesh.Duplicate();
        Error unwrapResult = generatedMesh.LightmapUnwrap(instance.GlobalTransform, texelSize);
        if (unwrapResult != Error.Ok ||
            !HasValidLightmapUv2(generatedMesh, out vertexCount))
        {
            vertexCount = 0;
            return false;
        }

        // Keep the source FBX mesh untouched and assign a local import derivative.
        instance.Mesh = generatedMesh;
        instance.SetMeta("eotr_uv2_generated_by_godot", true);
        instance.SetMeta("eotr_uv2_texel_size", texelSize);
        return true;
    }

    private static void ApplyDynamicGiProfile(Node root, string profile)
    {
        int dynamicMeshes = 0;
        foreach (MeshInstance3D mesh in Descendants<MeshInstance3D>(root))
        {
            if (mesh.Mesh is null)
                continue;

            // Only the near LOD0 geometry participates in the static atlas.
            // LOD1/2 are mutually exclusive runtime replacements and must not
            // create overlapping baked UV charts or frozen duplicate shadows.
            mesh.Set("gi_mode", 2); // GI_MODE_DYNAMIC
            mesh.SetMeta("eotr_static_lightmap_candidate", false);
            dynamicMeshes++;
        }

        root.SetMeta("eotr_dynamic_gi_mesh_count", dynamicMeshes);
        root.SetMeta("eotr_static_lightmap_candidate_count", 0);
        root.SetMeta("eotr_lightmap_bake_required", false);
        root.SetMeta("eotr_import_validation_ok", dynamicMeshes > 0);
        if (dynamicMeshes == 0)
            GD.PushError($"EOTR far LOD '{profile}' contains no dynamic geometry.");
        else
            GD.Print($"[EOTR][IMPORT] {profile}: {dynamicMeshes} runtime-dynamic LOD meshes excluded from static lightmaps.");
    }

    private static void ApplyStaticLightmapCandidateProfile(Node root, string profile)
    {
        int staticCandidates = 0;
        int foliageExcluded = 0;
        int settlementDynamic = 0;
        int invalidUv2Meshes = 0;
        int uv2VertexCount = 0;
        foreach (MeshInstance3D mesh in Descendants<MeshInstance3D>(root))
        {
            if (mesh.Mesh is null)
                continue;

            // Animated wind-card foliage must retain real-time lighting and must
            // not contribute frozen direct shadows to a static lightmap.
            string meshName = mesh.Name.ToString();
            bool windAnimated = meshName.Contains("FoliageCard", StringComparison.OrdinalIgnoreCase) ||
                meshName.Contains("WindCard", StringComparison.OrdinalIgnoreCase) ||
                meshName.Contains("GrassCard", StringComparison.OrdinalIgnoreCase);

            if (windAnimated)
            {
                mesh.Set("gi_mode", 2); // GI_MODE_DYNAMIC
                mesh.SetMeta("eotr_static_lightmap_candidate", false);
                foliageExcluded++;
                continue;
            }

            // Six joined regional service buildings contain many individual
            // facade, roof, counter and prop islands. They remain static,
            // visible and collision-backed, but use realtime GI in the mobile
            // renderer. Their atlas space is reserved for the terrain/POI set.
            bool settlementRuntimeDynamic =
                meshName.StartsWith("EOTR_SETTLEMENT_", StringComparison.Ordinal);
            if (settlementRuntimeDynamic)
            {
                mesh.Set("gi_mode", 2); // GI_MODE_DYNAMIC
                mesh.SetMeta("eotr_static_lightmap_candidate", false);
                mesh.SetMeta("eotr_dynamic_gi_reason", "regional_service_building_mobile_budget");
                settlementDynamic++;
                continue;
            }

            float texelSize = profile == "region_lod0" ? .62f : .36f;
            if (!EnsureValidLightmapUv2(mesh, texelSize, out int meshUv2Vertices))
            {
                mesh.Set("gi_mode", 0); // GI_MODE_DISABLED until a real UV2 array is available
                mesh.SetMeta("eotr_static_lightmap_candidate", false);
                invalidUv2Meshes++;
                continue;
            }

            mesh.Set("gi_mode", 1); // GI_MODE_STATIC
            mesh.SetMeta("eotr_static_lightmap_candidate", true);
            mesh.SetMeta("eotr_expected_uv2_layer", "LightmapUV");
            mesh.SetMeta("eotr_uv2_vertex_count", meshUv2Vertices);
            staticCandidates++;
            uv2VertexCount += meshUv2Vertices;
        }

        root.SetMeta("eotr_static_lightmap_candidate_count", staticCandidates);
        root.SetMeta("eotr_dynamic_foliage_mesh_count", foliageExcluded);
        root.SetMeta("eotr_dynamic_settlement_mesh_count", settlementDynamic);
        root.SetMeta("eotr_invalid_uv2_mesh_count", invalidUv2Meshes);
        root.SetMeta("eotr_uv2_vertex_count", uv2VertexCount);
        root.SetMeta("eotr_lightmap_bake_required", staticCandidates > 0);
        root.SetMeta("eotr_import_validation_ok", staticCandidates > 0 && invalidUv2Meshes == 0);

        if (staticCandidates == 0 || invalidUv2Meshes > 0)
        {
            GD.PushError(
                $"EOTR region art '{profile}' rejected for LightmapGI: " +
                $"static UV2-ready meshes={staticCandidates}, invalid UV2 meshes={invalidUv2Meshes}.");
            return;
        }

        GD.Print($"[EOTR][IMPORT] {profile}: {staticCandidates} static LightmapGI candidates " +
            $"({uv2VertexCount} UV2 vertices), {foliageExcluded} animated foliage and " +
            $"{settlementDynamic} service-building meshes kept runtime-dynamic.");
    }

    private static void ValidateLandmarkKit(Node root)
    {
        MeshInstance3D[] meshes = Descendants<MeshInstance3D>(root)
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();
        int namedPoiMeshes = meshes.Count(mesh =>
            mesh.Name.ToString().StartsWith("EOTR_POI_", StringComparison.Ordinal));

        root.SetMeta("eotr_landmark_mesh_count", meshes.Length);
        root.SetMeta("eotr_landmark_poi_count", namedPoiMeshes);
        if (meshes.Length < 7 || namedPoiMeshes < 7)
        {
            GD.PushError(
                $"Original landmark FBX failed POI acceptance: " +
                $"visible meshes={meshes.Length}, named POIs={namedPoiMeshes}; expected at least 7.");
        }
    }

    private static void ValidateInteriorKit(Node root)
    {
        MeshInstance3D[] meshes = Descendants<MeshInstance3D>(root)
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();
        MeshInstance3D[] roomMeshes = meshes.Where(mesh =>
            mesh.Name.ToString().StartsWith("EOTR_INTERIOR_", StringComparison.Ordinal)).ToArray();
        int validUv2Rooms = 0;
        foreach (MeshInstance3D room in roomMeshes)
        {
            if (EnsureValidLightmapUv2(room, .28f, out int roomUv2Vertices))
            {
                room.SetMeta("eotr_uv2_vertex_count", roomUv2Vertices);
                validUv2Rooms++;
            }
        }

        root.SetMeta("eotr_interior_mesh_count", meshes.Length);
        root.SetMeta("eotr_interior_room_count", roomMeshes.Length);
        root.SetMeta("eotr_interior_uv2_valid_room_count", validUv2Rooms);
        root.SetMeta("eotr_lightmap_bake_required", validUv2Rooms > 0);
        root.SetMeta("eotr_import_validation_ok",
            roomMeshes.Length >= 3 && roomMeshes.Length == meshes.Length &&
            validUv2Rooms == roomMeshes.Length);

        if (roomMeshes.Length < 3 || roomMeshes.Length != meshes.Length ||
            validUv2Rooms != roomMeshes.Length)
        {
            GD.PushError(
                $"Original interior FBX failed room/LightmapUV acceptance: " +
                $"visible meshes={meshes.Length}, named rooms={roomMeshes.Length}, " +
                $"UV2-ready rooms={validUv2Rooms}; expected every named room to have valid UV2.");
        }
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

    private static void ValidateHeroRig(Node root, string form, bool requireWeaponMoveset)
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
        if (skeleton is null || skeleton.GetBoneCount() < RequiredBoneNames.Length)
        {
            MarkInvalid(root, $"Hero FBX '{form}' has no skeleton with at least {RequiredBoneNames.Length} bones.");
            return;
        }

        HashSet<string> boneNames = Enumerable.Range(0, skeleton.GetBoneCount())
            .Select(index => skeleton.GetBoneName(index).ToString())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] missingBones = RequiredBoneNames.Where(name => !boneNames.Contains(name)).ToArray();

        HashSet<string> clips = animationPlayers
            .SelectMany(player => player.GetAnimationList())
            .Select(name => CanonicalClipName(name.ToString()))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        List<string> requiredClipList = RequiredBaseClips.ToList();
        if (requireWeaponMoveset)
        {
            requiredClipList.AddRange(RequiredWeaponClips);
            // Godot's FBX importer retains the two cinematic takes authored
            // for this specific hero form. Validate the current form's pair only;
            // other forms are supplied by their own independently imported FBXs.
            requiredClipList.AddRange(RequiredFormCinematicClips);
        }
        IEnumerable<string> requiredClips = requiredClipList;
        string[] missingClips = requiredClips
            .Where(name => !clips.Contains(name)).ToArray();
        string signatureClip = form switch
        {
            "WildheartAscension" => "Finisher_Wildheart",
            "AstralAscendant" => "Technique_CelestialSpear",
            "RiftSovereign" => "Ultimate_VoidImpact",
            _ => "Technique_RiftBlast"
        };

        if (!clips.Contains(signatureClip))
            missingClips = missingClips.Append(signatureClip).ToArray();

        bool valid = missingBones.Length == 0 && missingClips.Length == 0;
        root.SetMeta("eotr_import_validation_ok", valid);
        root.SetMeta("eotr_missing_bones", missingBones);
        root.SetMeta("eotr_missing_clips", missingClips);

        if (!valid)
        {
            GD.PushError(
                $"EOTR original hero import '{form}' failed parity validation. " +
                $"Missing bones: [{string.Join(", ", missingBones)}]. " +
                $"Missing clips: [{string.Join(", ", missingClips)}].");
            return;
        }

        GD.Print($"[EOTR][IMPORT] Hero '{form}' passed rig/animation import policy " +
            $"({skeleton.GetBoneCount()} bones, {clips.Count} clips).");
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

    private static void ApplyLodProfile(Node root, string profile)
    {
        (float begin, float end) = profile switch
        {
            "environment_lod0" or "region_lod0" => (0f, 42f),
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

    private static void ApplyTerrainCollisionProfile(Node root)
    {
        int generated = 0;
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
                Name = "TerrainTrimesh",
                Shape = mesh.Mesh.CreateTrimeshShape()
            };

            if (shape.Shape is null)
            {
                body.Free();
                continue;
            }

            mesh.AddChild(body);
            body.AddChild(shape);
            mesh.Visible = false;
            mesh.SetMeta("eotr_collision_generated", true);
            generated++;
        }

        root.SetMeta("eotr_collision_mesh_count", generated);
        root.SetMeta("eotr_import_validation_ok", generated > 0);

        if (generated == 0)
            GD.PushError("EOTR terrain collision FBX produced no valid trimesh collision shapes.");
        else
            GD.Print($"[EOTR][IMPORT] Original terrain collision created {generated} static trimesh colliders.");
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
