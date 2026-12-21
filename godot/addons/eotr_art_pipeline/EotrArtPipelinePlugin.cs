using Godot;
using EchoesOfTheRift.World;
using GodotFileAccess = global::Godot.FileAccess;

namespace EchoesOfTheRift.Editor;

/// <summary>
/// Editor integration for the preserved Blender/FBX art pipeline.
/// The menu builds derived Godot scenes from source FBX files; source art is never edited.
/// </summary>
[Tool]
public partial class EotrArtPipelinePlugin : EditorPlugin
{
    private const string MenuItem = "EOTR/Art/Validate Original Assets and Build Derived Scenes";
    private const string MobileSettingsMenuItem = "EOTR/Project/Validate Android Input and Mobile Renderer";
    private const string PremiumThemeMenuItem = "EOTR/UI/Generate and Validate Premium Mobile Theme";
    private const string PremiumThemePath = "res://ui/themes/eotr_mobile_theme.tres";
    private EotrScenePostImportPlugin? _postImport;
    private EditorFileSystem? _editorFileSystem;
    private bool _autoBuildPending;
    private bool _autoBuildCompleted;

    private static readonly (string Form, string FileName, string SignatureClip)[] Heroes =
    [
        ("RiftAwakening", "EOTR_Hero_RiftAwakening.fbx", "Technique_RiftBlast"),
        ("WildheartAscension", "EOTR_Hero_WildheartAscension.fbx", "Finisher_Wildheart"),
        ("AstralAscendant", "EOTR_Hero_AstralAscendant.fbx", "Technique_CelestialSpear"),
        ("RiftSovereign", "EOTR_Hero_RiftSovereign.fbx", "Ultimate_VoidImpact")
    ];

    private const string HeroFolder = "res://art/characters/";
    private const string CombatHeroFolder = "res://art/characters_combat/";
    private const string VerdantFolder = "res://art/verdant_reach/";
    private const string VerdantLandmarkPath = "res://art/regions/verdant_reach/EOTR_VerdantReach_Landmarks.fbx";
    private const string VerdantInteriorPath = "res://art/regions/verdant_reach/EOTR_VerdantReach_Interiors.fbx";
    private const string GeneratedCharactersFolder = "res://scenes/generated/characters/";
    private const string GeneratedRegionsFolder = "res://scenes/generated/regions/";

    private sealed record RegionArtSpec(string Id, string ShortName, string SourceFolder);

    private static readonly RegionArtSpec[] AdditionalRegions =
    [
        new("ember_scar", "EmberScar", "res://art/regions/ember_scar/"),
        new("frostveil", "Frostveil", "res://art/regions/frostveil/"),
        new("drowned_mire", "DrownedMire", "res://art/regions/drowned_mire/"),
        new("hollow_citadel", "HollowCitadel", "res://art/regions/hollow_citadel/")
    ];

    private static readonly string[] RequiredRegionFiles =
    [
        "EOTR_{0}_Environment_LOD0.fbx",
        "EOTR_{0}_Environment_LOD1.fbx",
        "EOTR_{0}_Environment_LOD2.fbx",
        "EOTR_{0}_TerrainCollision.fbx",
        "EOTR_{0}_Landmarks.fbx",
        "EOTR_{0}_Interiors.fbx"
    ];

    private sealed record ActorArtSpec(string Family, string Id, string FileName);

    private const string GeneratedActorsFolder = "res://scenes/generated/actors/";

    private static readonly ActorArtSpec[] ActorAssets =
    [
        new("enemy", "riftling", "EOTR_Enemy_riftling.fbx"),
        new("enemy", "stalker", "EOTR_Enemy_stalker.fbx"),
        new("enemy", "brute", "EOTR_Enemy_brute.fbx"),
        new("enemy", "ranger", "EOTR_Enemy_ranger.fbx"),
        new("enemy", "wraith", "EOTR_Enemy_wraith.fbx"),
        new("enemy", "arcanist", "EOTR_Enemy_arcanist.fbx"),
        new("enemy", "skyrake", "EOTR_Enemy_skyrake.fbx"),
        new("enemy", "lurker", "EOTR_Enemy_lurker.fbx"),
        new("enemy", "elite_guard", "EOTR_Enemy_elite_guard.fbx"),
        new("enemy", "rift_hunter", "EOTR_Enemy_rift_hunter.fbx"),

        new("boss", "boss.verdant_guardian", "EOTR_Boss_boss_verdant_guardian.fbx"),
        new("boss", "boss.ember_tyrant", "EOTR_Boss_boss_ember_tyrant.fbx"),
        new("boss", "boss.frost_warden", "EOTR_Boss_boss_frost_warden.fbx"),
        new("boss", "boss.mire_oracle", "EOTR_Boss_boss_mire_oracle.fbx"),
        new("boss", "boss.rift_sovereign", "EOTR_Boss_boss_rift_sovereign.fbx"),

        new("npc", "npc.mira", "EOTR_Npc_npc_mira.fbx"),
        new("npc", "npc.rami", "EOTR_Npc_npc_rami.fbx"),
        new("npc", "npc.sahar", "EOTR_Npc_npc_sahar.fbx"),
        new("npc", "npc.nabil", "EOTR_Npc_npc_nabil.fbx"),
        new("npc", "npc.ember.marek", "EOTR_Npc_npc_ember_marek.fbx"),
        new("npc", "npc.frost.eira", "EOTR_Npc_npc_frost_eira.fbx"),
        new("npc", "npc.mire.salim", "EOTR_Npc_npc_mire_salim.fbx"),
        new("npc", "npc.citadel.veyra", "EOTR_Npc_npc_citadel_veyra.fbx"),
        new("npc", "npc.verdant.alen", "EOTR_Npc_npc_verdant_alen.fbx"),
        new("npc", "npc.ember.baran", "EOTR_Npc_npc_ember_baran.fbx"),
        new("npc", "npc.frost.helia", "EOTR_Npc_npc_frost_helia.fbx"),
        new("npc", "npc.mire.sada", "EOTR_Npc_npc_mire_sada.fbx"),
        new("npc", "npc.citadel.orin", "EOTR_Npc_npc_citadel_orin.fbx"),

        new("merchant", "merchant.verdant.lina", "EOTR_Merchant_merchant_verdant_lina.fbx"),
        new("merchant", "merchant.ember.tarek", "EOTR_Merchant_merchant_ember_tarek.fbx"),
        new("merchant", "merchant.frost.edda", "EOTR_Merchant_merchant_frost_edda.fbx"),
        new("merchant", "merchant.mire.nour", "EOTR_Merchant_merchant_mire_nour.fbx"),
        new("merchant", "merchant.citadel.khal", "EOTR_Merchant_merchant_citadel_khal.fbx")
    ];

    public override void _EnterTree()
    {
        _postImport = new EotrScenePostImportPlugin();
        AddScenePostImportPlugin(_postImport, firstPriority: true);
        AddToolMenuItem(MenuItem, Callable.From(ValidateAndBuildDerivedScenes));
        AddToolMenuItem(MobileSettingsMenuItem, Callable.From(ValidateMobileProjectSettings));
        AddToolMenuItem(PremiumThemeMenuItem, Callable.From(GeneratePremiumMobileTheme));

        // Wait until Godot has finished the initial filesystem scan and FBX import.
        // The first idle editor frame then builds scenes automatically from the
        // original imported assets. This replaces Unity's OnPostprocessAllAssets flow.
        _editorFileSystem = EditorInterface.Singleton.GetResourceFilesystem();
        _autoBuildPending = true;
        _autoBuildCompleted = false;
        SetProcess(true);
    }

    public override void _ExitTree()
    {
        SetProcess(false);
        RemoveToolMenuItem(MenuItem);
        RemoveToolMenuItem(MobileSettingsMenuItem);
        RemoveToolMenuItem(PremiumThemeMenuItem);
        if (_postImport is not null)
        {
            RemoveScenePostImportPlugin(_postImport);
            _postImport = null;
        }
        _editorFileSystem = null;
    }

    public override void _Process(double delta)
    {
        if (!_autoBuildPending || _autoBuildCompleted || _editorFileSystem is null)
            return;

        if (_editorFileSystem.IsScanning() || _editorFileSystem.IsImporting())
            return;

        if (!AllOriginalSourcesImported())
            return;

        _autoBuildPending = false;
        GeneratePremiumMobileTheme();
        ValidateAndBuildDerivedScenes();
        _autoBuildCompleted = true;

        // Make the newly saved derived scenes visible to the editor filesystem.
        if (_editorFileSystem is not null)
            _editorFileSystem.Scan();
        SetProcess(false);
    }

    private static bool AllOriginalSourcesImported()
    {
        foreach (var hero in Heroes)
        {
            if (!ResourceLoader.Exists(HeroFolder + hero.FileName, "PackedScene"))
                return false;
        }

        bool anyCombatMovesetImported = Heroes.Any(hero =>
            ResourceLoader.Exists(CombatHeroFolder + hero.FileName, "PackedScene"));
        if (anyCombatMovesetImported && Heroes.Any(hero =>
                !ResourceLoader.Exists(CombatHeroFolder + hero.FileName, "PackedScene")))
        {
            GD.PushError("[EOTR][ART] Combat hero batch is incomplete: all four weapon-moveset FBXs are required together.");
            return false;
        }

        string[] environmentSources =
        [
            "EOTR_VerdantReach_Environment_LOD0.fbx",
            "EOTR_VerdantReach_Environment_LOD1.fbx",
            "EOTR_VerdantReach_Environment_LOD2.fbx",
            "EOTR_VerdantReach_TerrainCollision.fbx"
        ];

        if (!environmentSources.All(fileName =>
            ResourceLoader.Exists(VerdantFolder + fileName, "PackedScene")))
            return false;

        if (!ResourceLoader.Exists(VerdantLandmarkPath, "PackedScene"))
        {
            GD.PushError("[EOTR][ART] Required Verdant Reach landmark architecture FBX is missing or not imported.");
            return false;
        }

        if (!ResourceLoader.Exists(VerdantInteriorPath, "PackedScene"))
        {
            GD.PushError("[EOTR][ART] Required Verdant Reach walkable interior FBX is missing or not imported.");
            return false;
        }

        // All five worlds are now release-required: each must contain its
        // original LOD0/1/2 and terrain collision batch before any derived art
        // scenes are generated. Missing source files never silently skip a region.
        foreach (RegionArtSpec region in AdditionalRegions)
        {
            string[] required = RequiredRegionFiles
                .Select(pattern => string.Format(pattern, region.ShortName))
                .ToArray();

            if (!required.All(fileName =>
                GodotFileAccess.FileExists(region.SourceFolder + fileName) &&
                ResourceLoader.Exists(region.SourceFolder + fileName, "PackedScene")))
            {
                GD.PushError($"[EOTR][ART] Original FBX source batch is incomplete for required region '{region.Id}'.");
                return false;
            }
        }

        foreach (ActorArtSpec actor in ActorAssets)
        {
            string folder = ActorSourceFolder(actor.Family);
            if (!ResourceLoader.Exists(folder + actor.FileName, "PackedScene"))
                return false;
        }

        return true;
    }

    private static string ResolveHeroSourcePath(string fileName, out bool hasWeaponMoveset)
    {
        string combatPath = CombatHeroFolder + fileName;
        hasWeaponMoveset = ResourceLoader.Exists(combatPath, "PackedScene");
        return hasWeaponMoveset ? combatPath : HeroFolder + fileName;
    }

    private static string ActorSourceFolder(string family) => family switch
    {
        "enemy" => "res://art/enemies/",
        "boss" => "res://art/bosses/",
        "npc" => "res://art/npcs/",
        "merchant" => "res://art/merchants/",
        _ => throw new ArgumentOutOfRangeException(nameof(family), family, "Unknown actor family.")
    };

    private static string ActorOutputFolder(string family) =>
        GeneratedActorsFolder + (family switch
        {
            "enemy" => "enemies/",
            "boss" => "bosses/",
            "npc" => "npcs/",
            "merchant" => "merchants/",
            _ => throw new ArgumentOutOfRangeException(nameof(family), family, "Unknown actor family.")
        });

    private void ValidateMobileProjectSettings()
    {
        MobileProjectConfigurationValidator.ValidateAndReport();
    }

    /// <summary>
    /// Godot-native replacement for the Unity premium UI resource setup.
    /// Generates a deterministic project Theme from reusable controls styles;
    /// the font remains Godot's platform fallback until the Android Arabic font
    /// and shaping acceptance gate has been completed on a physical device.
    /// </summary>
    private void GeneratePremiumMobileTheme()
    {
        EnsureFolder("res://ui/themes/");

        var theme = new Theme
        {
            ResourceName = "EOTR Premium Mobile Theme",
            DefaultFontSize = 18,
            DefaultBaseScale = 1.0f
        };

        Color text = new(.94f, .97f, 1f);
        Color muted = new(.69f, .78f, .88f);
        Color panel = new(.025f, .055f, .095f, .96f);
        Color panelBorder = new(.20f, .62f, .82f, .76f);
        Color primary = new(.30f, .19f, .49f, .99f);
        Color primaryHover = new(.40f, .27f, .62f, .99f);
        Color secondary = new(.07f, .15f, .24f, .98f);
        Color disabled = new(.14f, .17f, .22f, .78f);
        Color accent = new(.40f, .82f, 1f, 1f);

        theme.SetColor("font_color", "Label", text);
        theme.SetColor("font_shadow_color", "Label", new Color(0, .015f, .04f, .7f));
        theme.SetColor("font_color", "Button", text);
        theme.SetColor("font_hover_color", "Button", Colors.White);
        theme.SetColor("font_pressed_color", "Button", new Color(.82f, .87f, .98f));
        theme.SetColor("font_disabled_color", "Button", muted.Darkened(.25f));
        theme.SetColor("font_color", "LineEdit", text);
        theme.SetColor("font_placeholder_color", "LineEdit", muted);
        theme.SetColor("font_color", "OptionButton", text);
        theme.SetColor("font_hover_color", "OptionButton", Colors.White);
        theme.SetColor("font_pressed_color", "OptionButton", new Color(.82f, .87f, .98f));
        theme.SetColor("font_color", "CheckBox", text);
        theme.SetColor("font_color", "CheckButton", text);
        theme.SetColor("font_color", "ProgressBar", text);

        theme.SetConstant("separation", "VBoxContainer", 10);
        theme.SetConstant("separation", "HBoxContainer", 10);
        theme.SetConstant("h_separation", "GridContainer", 10);
        theme.SetConstant("v_separation", "GridContainer", 10);

        theme.SetStylebox("panel", "PanelContainer", MakeThemePanel(panel, panelBorder, 14, 1));
        theme.SetStylebox("normal", "Button", MakeThemePanel(secondary, panelBorder, 10, 1));
        theme.SetStylebox("hover", "Button", MakeThemePanel(secondary.Lightened(.14f), panelBorder.Lightened(.16f), 10, 1));
        theme.SetStylebox("pressed", "Button", MakeThemePanel(secondary.Darkened(.18f), accent, 10, 1));
        theme.SetStylebox("disabled", "Button", MakeThemePanel(disabled, Colors.Transparent, 10, 0));
        theme.SetStylebox("focus", "Button", MakeThemePanel(secondary, Colors.White, 10, 2));

        theme.SetStylebox("normal", "PrimaryActionButton", MakeThemePanel(primary, panelBorder, 12, 1));
        theme.SetStylebox("hover", "PrimaryActionButton", MakeThemePanel(primaryHover, accent, 12, 1));
        theme.SetStylebox("pressed", "PrimaryActionButton", MakeThemePanel(primary.Darkened(.18f), accent, 12, 1));

        var progressBackground = MakeThemePanel(new Color(.018f, .035f, .065f, .95f), Colors.Transparent, 5, 0);
        var progressFill = MakeThemePanel(new Color(.30f, .72f, .96f), Colors.Transparent, 5, 0);
        theme.SetStylebox("background", "ProgressBar", progressBackground);
        theme.SetStylebox("fill", "ProgressBar", progressFill);

        var sliderTrack = new StyleBoxLine
        {
            Color = new Color(.12f, .20f, .30f),
            Thickness = 6
        };
        var sliderFill = new StyleBoxLine
        {
            Color = new Color(.62f, .44f, .92f),
            Thickness = 6
        };
        theme.SetStylebox("slider", "HSlider", sliderTrack);
        theme.SetStylebox("grabber_area", "HSlider", sliderFill);

        Error save = ResourceSaver.Save(theme, PremiumThemePath);
        if (save != Error.Ok)
        {
            GD.PushError($"[EOTR][UI] Could not save the premium mobile theme: {save}");
            return;
        }

        ProjectSettings.SetSetting("gui/theme/custom", PremiumThemePath);
        Error projectSave = ProjectSettings.Save();
        if (projectSave != Error.Ok)
        {
            GD.PushError($"[EOTR][UI] Theme was generated but project settings could not be saved: {projectSave}");
            return;
        }

        GD.Print($"[EOTR][UI] Generated and assigned {PremiumThemePath}. " +
            "Arabic font shaping remains subject to Android device acceptance.");
    }

    private static StyleBoxFlat MakeThemePanel(Color background, Color border, int radius, int borderWidth)
    {
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = 14,
            ContentMarginTop = 9,
            ContentMarginRight = 14,
            ContentMarginBottom = 9
        };
        if (borderWidth > 0)
            style.SetBorderWidthAll(borderWidth);
        return style;
    }

    private void ValidateAndBuildDerivedScenes()
    {
        EnsureFolder(GeneratedCharactersFolder);
        EnsureFolder(GeneratedRegionsFolder);

        int builtHeroes = 0;
        foreach ((string form, string fileName, string signatureClip) in Heroes)
        {
            string sourcePath = ResolveHeroSourcePath(fileName, out bool hasWeaponMoveset);
            if (!TryLoadOriginalScene(sourcePath, out PackedScene? source) || source is null)
                continue;

            Node instance = source.Instantiate();
            try
            {
                if (!ValidateHeroInstance(instance, form, signatureClip, hasWeaponMoveset))
                    continue;

                Node3D root = new() { Name = "EOTR_Hero_" + form };
                root.AddChild(instance);
                instance.Name = "Visual_" + form;
                SetOwnerRecursively(root, root);

                string destination = GeneratedCharactersFolder + "EOTR_Hero_" + form + ".tscn";
                if (SaveDerivedScene(root, destination))
                    builtHeroes++;
                root.Free();
            }
            catch (Exception exception)
            {
                GD.PushError($"EOTR could not build derived hero scene '{form}': {exception}");
                if (GodotObject.IsInstanceValid(instance))
                    instance.Free();
            }
        }

        bool environmentBuilt = BuildVerdantReachScene();
        int additionalRegionsBuilt = 0;
        foreach (RegionArtSpec region in AdditionalRegions)
        {
            string sourceCheck = string.Format(RequiredRegionFiles[0], region.ShortName);
            if (!GodotFileAccess.FileExists(region.SourceFolder + sourceCheck))
                continue;

            if (BuildAdditionalRegionScene(region))
                additionalRegionsBuilt++;
        }

        int builtActors = BuildActorScenes();

        GD.Print($"[EOTR][ART] Derived scene pipeline finished: " +
            $"{builtHeroes}/{Heroes.Length} hero scenes, Verdant Reach={environmentBuilt}, " +
            $"additional authored regions={additionalRegionsBuilt}/{AdditionalRegions.Length}, " +
            $"rigged actors={builtActors}/{ActorAssets.Length}.");
    }

    private int BuildActorScenes()
    {
        int built = 0;
        foreach (string family in ActorAssets.Select(actor => actor.Family).Distinct(StringComparer.Ordinal))
            EnsureFolder(ActorOutputFolder(family));

        foreach (ActorArtSpec actor in ActorAssets)
        {
            string sourcePath = ActorSourceFolder(actor.Family) + actor.FileName;
            if (!TryLoadOriginalScene(sourcePath, out PackedScene? source) || source is null)
                continue;

            Node? visual = null;
            Node3D? root = null;
            try
            {
                visual = source.Instantiate();
                if (!ValidateActorInstance(visual, actor))
                    continue;

                root = new Node3D { Name = Path.GetFileNameWithoutExtension(actor.FileName) };
                visual.Name = "OriginalRiggedVisual";
                root.AddChild(visual);
                SetOwnerRecursively(root, root);

                string destination = ActorOutputFolder(actor.Family) + Path.GetFileNameWithoutExtension(actor.FileName) + ".tscn";
                if (SaveDerivedScene(root, destination))
                {
                    built++;
                    GD.Print($"[EOTR][ART] Saved original rigged {actor.Family} scene: {destination}");
                }
            }
            catch (Exception exception)
            {
                GD.PushError($"EOTR could not build original actor scene '{actor.Id}': {exception}");
            }
            finally
            {
                if (root is not null && GodotObject.IsInstanceValid(root))
                    root.Free();
                else if (visual is not null && GodotObject.IsInstanceValid(visual))
                    visual.Free();
            }
        }

        if (built != ActorAssets.Length)
            GD.PushError($"[EOTR][ART] Only {built}/{ActorAssets.Length} original actor scenes were generated. The Godot import gate must reject this incomplete batch.");

        return built;
    }

    private bool ValidateActorInstance(Node root, ActorArtSpec actor)
    {
        List<Skeleton3D> skeletons = FindDescendants<Skeleton3D>(root).ToList();
        List<AnimationPlayer> players = FindDescendants<AnimationPlayer>(root).ToList();
        bool hasSkin = FindDescendants<MeshInstance3D>(root)
            .Any(mesh => mesh.Mesh is not null && mesh.Skin is not null);
        Skeleton3D? skeleton = skeletons.OrderByDescending(item => item.GetBoneCount()).FirstOrDefault();
        HashSet<string> bones = skeleton is null
            ? new(StringComparer.OrdinalIgnoreCase)
            : Enumerable.Range(0, skeleton.GetBoneCount())
                .Select(index => skeleton.GetBoneName(index).ToString())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string> clips = players.SelectMany(player => player.GetAnimationList())
            .Select(value => CanonicalClip(value.ToString()))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string[] requiredBones =
        [
            "Root", "Hips", "Spine", "Chest", "Neck", "Head",
            "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot"
        ];
        string[] requiredClips = actor.Family switch
        {
            "npc" => ["Idle", "Walk", "Run", "Talk", "Work", "Interact", "Victory", "Defeat"],
            "merchant" => ["Idle", "Walk", "Run", "Talk", "Work", "Interact", "Victory", "Defeat",
                "Trade", "Present_Goods", "Restock"],
            "boss" => ["Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy", "HitReact",
                "Dodge", "Block", "Parry", "Boss_Sweep", "Boss_Shockwave", "Boss_RiftProjectile"],
            _ => ["Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy", "HitReact",
                "Dodge", "Block", "Parry", "Jump", "Fall", "Land", "Interact", "Cast"]
        };

        string[] missingBones = requiredBones.Where(name => !bones.Contains(name)).ToArray();
        string[] missingClips = requiredClips.Where(name => !clips.Contains(name)).ToArray();
        bool valid = hasSkin && skeleton is not null && skeleton.GetBoneCount() >= 20 &&
            missingBones.Length == 0 && missingClips.Length == 0;

        if (!valid)
        {
            GD.PushError($"Original actor '{actor.Id}' failed production rig validation. " +
                $"Skin={hasSkin}; bones={skeleton?.GetBoneCount() ?? 0}; " +
                $"missing bones=[{string.Join(", ", missingBones)}]; " +
                $"missing clips=[{string.Join(", ", missingClips)}].");
            return false;
        }

        GD.Print($"[EOTR][ART] Original {actor.Family} '{actor.Id}' accepted: " +
            $"{skeleton!.GetBoneCount()} bones, {clips.Count} animations.");
        return true;
    }

    private bool ValidateHeroInstance(Node root, string form, string signatureClip, bool requireWeaponMoveset)
    {
        List<Skeleton3D> skeletons = FindDescendants<Skeleton3D>(root).ToList();
        List<AnimationPlayer> animationPlayers = FindDescendants<AnimationPlayer>(root).ToList();
        bool hasSkin = FindDescendants<MeshInstance3D>(root)
            .Any(mesh => mesh.Mesh is not null && mesh.Skin is not null);

        Skeleton3D? skeleton = skeletons.OrderByDescending(value => value.GetBoneCount()).FirstOrDefault();
        string[] clipNames = animationPlayers.SelectMany(player => player.GetAnimationList())
            .Select(value => CanonicalClip(value.ToString()))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        string[] required =
        [
            "Idle", "Walk", "Run", "Attack_Light", "Attack_Heavy", "Dodge",
            "Transform", "Transform_End", "Block", "Parry", "HitReact",
            "Jump", "Fall", "Land", "Interact", "Cast", "Victory", "Defeat",
            signatureClip
        ];
        string[] styleTokens = ["SingleSword", "DualBlades", "Greatsword", "Spear", "Bow", "EnergyWeapon"];
        string[] weaponMovesetClips = styleTokens.SelectMany(token => new[]
        {
            $"Weapon_{token}_Light_1", $"Weapon_{token}_Light_2",
            $"Weapon_{token}_Light_3", $"Weapon_{token}_Heavy"
        }).ToArray();
        string[] formCinematicClips =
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
        if (requireWeaponMoveset)
            required = required.Concat(weaponMovesetClips).Concat(formCinematicClips).ToArray();

        bool valid = hasSkin && skeleton is not null && skeleton.GetBoneCount() >= 18 &&
            required.All(name => clipNames.Contains(name, StringComparer.OrdinalIgnoreCase));

        if (!valid)
        {
            string missing = string.Join(", ", required.Where(name =>
                !clipNames.Contains(name, StringComparer.OrdinalIgnoreCase)));
            GD.PushError(
                $"Original hero '{form}' failed derived-scene acceptance. " +
                $"Skin={hasSkin}; bones={skeleton?.GetBoneCount() ?? 0}; missing clips=[{missing}].");
            return false;
        }

        return true;
    }

    private bool BuildVerdantReachScene()
    {
        string[] lodFiles =
        [
            "EOTR_VerdantReach_Environment_LOD0.fbx",
            "EOTR_VerdantReach_Environment_LOD1.fbx",
            "EOTR_VerdantReach_Environment_LOD2.fbx"
        ];

        var root = new Node3D { Name = "EOTR_VerdantReach_Art" };
        try
        {
            (float begin, float end)[] ranges = [(0, 42), (42, 90), (90, 190)];
            for (int index = 0; index < lodFiles.Length; index++)
            {
                if (!TryLoadOriginalScene(VerdantFolder + lodFiles[index], out PackedScene? source) ||
                    source is null)
                    return false;

                Node3D? lod = source.Instantiate() as Node3D;
                if (lod is null)
                {
                    GD.PushError("Verdant Reach LOD must import with a Node3D root: " + lodFiles[index]);
                    return false;
                }

                lod.Name = $"LOD{index}_Original";
                ApplyLodRange(lod, ranges[index].begin, ranges[index].end);
                root.AddChild(lod);
                SetOwnerRecursively(lod, root);
            }

            if (!TryLoadOriginalScene(VerdantFolder + "EOTR_VerdantReach_TerrainCollision.fbx",
                    out PackedScene? collisionSource) || collisionSource is null)
                return false;

            Node3D? collisionRoot = collisionSource.Instantiate() as Node3D;
            if (collisionRoot is null)
            {
                GD.PushError("Verdant Reach terrain collision did not import as Node3D.");
                return false;
            }

            collisionRoot.Name = "OriginalTerrainCollision";
            root.AddChild(collisionRoot);

            int collisionCount = CreateOriginalTerrainColliders(collisionRoot, root);
            if (collisionCount <= 0)
            {
                GD.PushError("Original Verdant Reach terrain FBX produced no saved collision shapes.");
                return false;
            }

            collisionRoot.Visible = false;
            SetOwnerRecursively(collisionRoot, root);

            if (!AddOriginalLandmarkKit(root, VerdantLandmarkPath, "verdant_reach"))
                return false;
            if (!AddOriginalInteriorKit(root, VerdantInteriorPath, "verdant_reach"))
                return false;
            if (!AddOriginalNavigationRegions(root, "verdant_reach"))
                return false;
            if (!ConfigureOutdoorStaticLighting(root, "verdant_reach"))
                return false;

            string destination = GeneratedRegionsFolder + "EOTR_VerdantReach_Art.tscn";
            return SaveDerivedScene(root, destination);
        }
        catch (Exception exception)
        {
            GD.PushError("EOTR could not build the derived Verdant Reach art scene: " + exception);
            return false;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(root))
                root.Free();
        }
    }

    private bool BuildAdditionalRegionScene(RegionArtSpec region)
    {
        var root = new Node3D { Name = "EOTR_" + region.ShortName + "_Art" };
        try
        {
            (float begin, float end)[] ranges = [(0, 42), (42, 90), (90, 190)];
            for (int index = 0; index < 3; index++)
            {
                string fileName = string.Format(RequiredRegionFiles[index], region.ShortName);
                if (!TryLoadOriginalScene(region.SourceFolder + fileName, out PackedScene? source) ||
                    source is null)
                    return false;

                if (source.Instantiate() is not Node3D lod)
                {
                    GD.PushError($"{region.Id} LOD{index} source must import with a Node3D root.");
                    return false;
                }

                lod.Name = $"LOD{index}_Original";
                ApplyLodRange(lod, ranges[index].begin, ranges[index].end);
                root.AddChild(lod);
                SetOwnerRecursively(lod, root);
            }

            string collisionFile = string.Format(RequiredRegionFiles[3], region.ShortName);
            if (!TryLoadOriginalScene(region.SourceFolder + collisionFile,
                    out PackedScene? collisionSource) || collisionSource is null)
                return false;

            if (collisionSource.Instantiate() is not Node3D collisionRoot)
            {
                GD.PushError($"{region.Id} terrain collider source must import with a Node3D root.");
                return false;
            }

            collisionRoot.Name = "OriginalTerrainCollision";
            root.AddChild(collisionRoot);
            int collisionCount = CreateOriginalTerrainColliders(collisionRoot, root);
            if (collisionCount <= 0)
            {
                GD.PushError($"{region.Id} produced no original static terrain collision shapes.");
                return false;
            }

            collisionRoot.Visible = false;
            SetOwnerRecursively(collisionRoot, root);

            string landmarkFile = string.Format(RequiredRegionFiles[4], region.ShortName);
            if (!AddOriginalLandmarkKit(root, region.SourceFolder + landmarkFile, region.Id))
                return false;

            string interiorFile = string.Format(RequiredRegionFiles[5], region.ShortName);
            if (!AddOriginalInteriorKit(root, region.SourceFolder + interiorFile, region.Id))
                return false;
            if (!AddOriginalNavigationRegions(root, region.Id))
                return false;
            if (!ConfigureOutdoorStaticLighting(root, region.Id))
                return false;

            string destination = GeneratedRegionsFolder + "EOTR_" + region.ShortName + "_Art.tscn";
            bool saved = SaveDerivedScene(root, destination);
            if (saved)
                GD.Print($"[EOTR][ART] Region '{region.Id}' has original LOD0/1/2 and {collisionCount} collider(s).");
            return saved;
        }
        catch (Exception exception)
        {
            GD.PushError($"EOTR could not build region art scene '{region.Id}': {exception}");
            return false;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(root))
                root.Free();
        }
    }

    private static bool AddOriginalLandmarkKit(Node3D regionRoot, string sourcePath, string regionId)
    {
        if (!TryLoadOriginalScene(sourcePath, out PackedScene? landmarkSource) ||
            landmarkSource is null)
            return false;

        if (landmarkSource.Instantiate() is not Node3D landmarkRoot)
        {
            GD.PushError($"Region '{regionId}' landmark FBX must import with a Node3D root.");
            return false;
        }

        landmarkRoot.Name = "OriginalLandmarkArchitecture";
        regionRoot.AddChild(landmarkRoot);

        MeshInstance3D[] landmarkMeshes = FindDescendants<MeshInstance3D>(landmarkRoot)
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();
        int namedPoiMeshes = landmarkMeshes.Count(mesh =>
            mesh.Name.ToString().StartsWith("EOTR_POI_", StringComparison.Ordinal));

        if (landmarkMeshes.Length < 7 || namedPoiMeshes < 7)
        {
            GD.PushError(
                $"Region '{regionId}' landmark kit is incomplete. " +
                $"Visible meshes={landmarkMeshes.Length}; named POIs={namedPoiMeshes}; expected at least 7.");
            landmarkRoot.Free();
            return false;
        }

        int colliderCount = CreateOriginalLandmarkColliders(landmarkRoot, regionRoot);
        if (colliderCount < landmarkMeshes.Length)
        {
            GD.PushError(
                $"Region '{regionId}' landmark collision coverage is incomplete: " +
                $"{colliderCount}/{landmarkMeshes.Length} visible POI meshes.");
            landmarkRoot.Free();
            return false;
        }

        landmarkRoot.SetMeta("eotr_landmark_poi_count", namedPoiMeshes);
        landmarkRoot.SetMeta("eotr_landmark_collider_count", colliderCount);
        SetOwnerRecursively(landmarkRoot, regionRoot);
        GD.Print(
            $"[EOTR][ART] Region '{regionId}' loaded {namedPoiMeshes} visible POI landmarks " +
            $"with {colliderCount} static collision shapes.");
        return true;
    }

    private static int CreateOriginalLandmarkColliders(Node root, Node sceneOwner)
    {
        int created = 0;
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(root).ToArray())
        {
            if (mesh.Mesh is null)
                continue;

            Shape3D? shapeResource = mesh.Mesh.CreateTrimeshShape();
            if (shapeResource is null)
                continue;

            var body = new StaticBody3D
            {
                Name = mesh.Name + "_LandmarkStaticBody",
                CollisionLayer = 1,
                CollisionMask = 1
            };
            var shape = new CollisionShape3D
            {
                Name = "LandmarkTrimeshCollision",
                Shape = shapeResource
            };

            // Parenting the body beneath the imported mesh preserves the exact
            // FBX transform, including its local position, rotation and scale.
            mesh.AddChild(body);
            body.AddChild(shape);
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            SetOwnerRecursively(body, sceneOwner);
            created++;
        }

        return created;
    }

    /// <summary>
    /// Adds a directional mobile LightmapGI bake target to the original LOD0
    /// environment and landmark geometry. Far LODs remain real-time dynamic.
    /// The node is saved with an explicit pending state until the editor GPU
    /// baker writes its LightmapGIData resource.
    /// </summary>
    private static bool ConfigureOutdoorStaticLighting(Node3D regionRoot, string regionId)
    {
        Node3D? lod0 = regionRoot.GetNodeOrNull<Node3D>("LOD0_Original");
        Node3D? landmarks = regionRoot.GetNodeOrNull<Node3D>("OriginalLandmarkArchitecture");
        if (lod0 is null || landmarks is null)
        {
            GD.PushError($"Region '{regionId}' cannot configure outdoor LightmapGI without LOD0 and original landmarks.");
            return false;
        }

        MeshInstance3D[] staticMeshes = FindDescendants<MeshInstance3D>(lod0)
            .Concat(FindDescendants<MeshInstance3D>(landmarks))
            .Where(mesh => mesh.Mesh is not null &&
                mesh.HasMeta("eotr_static_lightmap_candidate") &&
                mesh.GetMeta("eotr_static_lightmap_candidate").AsBool())
            .ToArray();

        if (staticMeshes.Length < 7)
        {
            GD.PushError(
                $"Region '{regionId}' has insufficient validated static UV2 geometry for outdoor baking: " +
                $"{staticMeshes.Length} meshes.");
            return false;
        }

        foreach (MeshInstance3D mesh in staticMeshes)
        {
            mesh.Set("gi_mode", 1); // GI_MODE_STATIC
            mesh.Set("gi_lightmap_texel_scale", 1.0f);
        }

        var lightmap = new LightmapGI
        {
            Name = "OutdoorLightmapGI",
            Visible = true,
            Directional = true,
            Bounces = 2,
            UseDenoiser = true,
            TexelScale = 1.0f,
            MaxTextureSize = 4096
        };
        lightmap.Set("quality", 1); // BAKE_QUALITY_MEDIUM
        lightmap.Set("generate_probes_subdiv", 1); // GENERATE_PROBES_SUBDIV_4
        lightmap.SetMeta("eotr_lightmap_region_id", regionId);
        lightmap.SetMeta("eotr_lightmap_static_mesh_count", staticMeshes.Length);
        lightmap.SetMeta("eotr_lightmap_uv2_validated", true);
        lightmap.SetMeta("eotr_bake_status", "pending_editor_gpu_bake");
        lightmap.SetMeta("eotr_bake_data_path",
            $"res://scenes/generated/lightmaps/{regionId}_outdoor.lmbake");
        regionRoot.AddChild(lightmap);
        SetOwnerRecursively(lightmap, regionRoot);

        regionRoot.SetMeta("eotr_outdoor_lightmap_node_count", 1);
        regionRoot.SetMeta("eotr_outdoor_lightmap_static_mesh_count", staticMeshes.Length);
        regionRoot.SetMeta("eotr_outdoor_lightmap_bake_required", true);
        GD.Print(
            $"[EOTR][LIGHTMAP] Region '{regionId}' prepared one outdoor directional LightmapGI " +
            $"for {staticMeshes.Length} validated LOD0/landmark meshes; editor GPU bake pending.");
        return true;
    }

    private static void ConfigureInteriorStaticLighting(
        Node3D interiorRoot,
        IReadOnlyList<WorldInteriorDefinition> rooms,
        string regionId)
    {
        MeshInstance3D[] roomMeshes = FindDescendants<MeshInstance3D>(interiorRoot)
            .Where(mesh => mesh.Mesh is not null &&
                mesh.Name.ToString().StartsWith("EOTR_INTERIOR_", StringComparison.Ordinal))
            .ToArray();

        foreach (MeshInstance3D mesh in roomMeshes)
        {
            if (!mesh.HasMeta("eotr_static_lightmap_candidate") ||
                !mesh.GetMeta("eotr_static_lightmap_candidate").AsBool())
                throw new InvalidOperationException(
                    $"Interior '{mesh.Name}' did not pass imported LightmapUV validation.");
            mesh.Set("gi_mode", 1); // GI_MODE_STATIC
            mesh.Set("gi_lightmap_texel_scale", 0.85f);
        }

        var lightmap = new LightmapGI
        {
            Name = "InteriorLightmapGI",
            Visible = true,
            Directional = true,
            Interior = true,
            MaxTextureSize = 2048
        };
        lightmap.Set("quality", 1); // BAKE_QUALITY_MEDIUM
        lightmap.Set("generate_probes_subdiv", 1); // GENERATE_PROBES_SUBDIV_4
        lightmap.Set("texel_scale", 0.8f);
        lightmap.SetMeta("eotr_lightmap_region_id", regionId);
        lightmap.SetMeta("eotr_lightmap_room_count", rooms.Count);
        lightmap.SetMeta("eotr_bake_status", "pending_editor_gpu_bake");
        lightmap.SetMeta("eotr_bake_data_path",
            $"res://scenes/generated/lightmaps/{regionId}_interiors.lmbake");
        interiorRoot.AddChild(lightmap);

        // The FBX carries the fixture geometry, not Light3D nodes. These static
        // warm/cool sources make a real interior light pass possible without
        // relying on the outdoor sun or expensive real-time shadow maps.
        foreach (WorldInteriorDefinition room in rooms)
        {
            AddBakedInteriorLight(interiorRoot, room,
                "Ceiling", room.Center + new Vector3(0f, 4.1f, 0f),
                new Color(1f, 0.78f, 0.53f), 1.45f, 8.2f);
            AddBakedInteriorLight(interiorRoot, room,
                "FillLeft", room.Center + new Vector3(-5.1f, 2.7f, -1.2f),
                new Color(0.62f, 0.78f, 1f), 0.48f, 5.6f);
            AddBakedInteriorLight(interiorRoot, room,
                "FillRight", room.Center + new Vector3(5.1f, 2.7f, 1.2f),
                new Color(1f, 0.56f, 0.31f), 0.48f, 5.6f);
        }

        interiorRoot.SetMeta("eotr_lightmap_node_count", 1);
        interiorRoot.SetMeta("eotr_lightmap_uv2_validated", roomMeshes.Length == rooms.Count);
        interiorRoot.SetMeta("eotr_lightmap_bake_required", true);
    }

    private static void AddBakedInteriorLight(
        Node3D parent,
        WorldInteriorDefinition room,
        string suffix,
        Vector3 position,
        Color color,
        float energy,
        float range)
    {
        var light = new OmniLight3D
        {
            Name = "BakeLight_" + room.Id.Replace('.', '_') + "_" + suffix,
            Position = position,
            LightColor = color,
            LightEnergy = energy,
            OmniRange = range,
            ShadowEnabled = false
        };
        light.Set("light_bake_mode", 1); // BAKE_STATIC for LightmapGI
        parent.AddChild(light);
    }

    private static bool AddOriginalInteriorKit(Node3D regionRoot, string sourcePath, string regionId)
    {
        if (!TryLoadOriginalScene(sourcePath, out PackedScene? interiorSource) ||
            interiorSource is null)
            return false;

        if (interiorSource.Instantiate() is not Node3D interiorRoot)
        {
            GD.PushError($"Region '{regionId}' interior FBX must import with a Node3D root.");
            return false;
        }

        interiorRoot.Name = "OriginalWalkableInteriors";
        regionRoot.AddChild(interiorRoot);

        MeshInstance3D[] interiorMeshes = FindDescendants<MeshInstance3D>(interiorRoot)
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();
        int expectedRooms = WorldInteriorCatalog.ForRegion(regionId).Count;
        int namedRooms = interiorMeshes.Count(mesh =>
            mesh.Name.ToString().StartsWith("EOTR_INTERIOR_", StringComparison.Ordinal));

        if (expectedRooms < 3 || namedRooms != expectedRooms)
        {
            GD.PushError(
                $"Region '{regionId}' interior kit is incomplete. " +
                $"Named rooms={namedRooms}; expected={expectedRooms}; visible meshes={interiorMeshes.Length}.");
            interiorRoot.Free();
            return false;
        }

        int uv2ReadyRooms = interiorMeshes.Count(mesh =>
            mesh.HasMeta("eotr_static_lightmap_candidate") &&
            mesh.GetMeta("eotr_static_lightmap_candidate").AsBool());
        if (uv2ReadyRooms != expectedRooms)
        {
            GD.PushError(
                $"Region '{regionId}' interior UV2 coverage is incomplete: " +
                $"{uv2ReadyRooms}/{expectedRooms} rooms passed real imported UV2-array validation.");
            interiorRoot.Free();
            return false;
        }

        int colliderCount = CreateOriginalInteriorColliders(interiorRoot, regionRoot);
        if (colliderCount < expectedRooms)
        {
            GD.PushError(
                $"Region '{regionId}' interior collision coverage is incomplete: " +
                $"{colliderCount}/{expectedRooms} room meshes.");
            interiorRoot.Free();
            return false;
        }

        ConfigureInteriorStaticLighting(
            interiorRoot, WorldInteriorCatalog.ForRegion(regionId), regionId);
        interiorRoot.SetMeta("eotr_interior_room_count", namedRooms);
        interiorRoot.SetMeta("eotr_interior_collider_count", colliderCount);
        interiorRoot.SetMeta("eotr_interior_uv2_valid_room_count", uv2ReadyRooms);
        SetOwnerRecursively(interiorRoot, regionRoot);
        GD.Print(
            $"[EOTR][ART] Region '{regionId}' loaded {namedRooms} walkable interiors " +
            $"with {colliderCount} static collision shapes.");
        return true;
    }

    private static bool AddOriginalNavigationRegions(Node3D regionRoot, string regionId)
    {
        Node3D? outdoorLod = regionRoot.GetNodeOrNull<Node3D>("LOD0_Original");
        Node3D? landmarks = regionRoot.GetNodeOrNull<Node3D>("OriginalLandmarkArchitecture");
        Node3D? interiors = regionRoot.GetNodeOrNull<Node3D>("OriginalWalkableInteriors");

        if (outdoorLod is null || landmarks is null || interiors is null)
        {
            GD.PushError($"[EOTR][NAV] Region '{regionId}' is missing original LOD0, landmarks or interiors.");
            return false;
        }

        MeshInstance3D[] outdoorMeshes = FindDescendants<MeshInstance3D>(outdoorLod)
            .Concat(FindDescendants<MeshInstance3D>(landmarks))
            .Where(mesh => mesh.Mesh is not null)
            .ToArray();

        if (!TryBakeOriginalNavigationMesh(
                regionRoot, outdoorMeshes, regionId + "_Outdoor",
                agentRadius: .42f, cellSize: .21f,
                out NavigationMesh? outdoorNavigation, out int outdoorPolygons) ||
            outdoorNavigation is null)
            return false;

        var outdoorRegion = new NavigationRegion3D
        {
            Name = "OutdoorNavigationRegion",
            NavigationLayers = 1,
            NavigationMesh = outdoorNavigation
        };
        outdoorRegion.SetMeta("eotr_navigation_role", "outdoor");
        outdoorRegion.SetMeta("eotr_navigation_polygon_count", outdoorPolygons);
        regionRoot.AddChild(outdoorRegion);
        SetOwnerRecursively(outdoorRegion, regionRoot);

        MeshInstance3D[] roomMeshes = FindDescendants<MeshInstance3D>(interiors)
            .Where(mesh => mesh.Mesh is not null &&
                mesh.Name.ToString().StartsWith("EOTR_INTERIOR_", StringComparison.Ordinal))
            .ToArray();
        int expectedRooms = WorldInteriorCatalog.ForRegion(regionId).Count;
        if (roomMeshes.Length != expectedRooms)
        {
            GD.PushError(
                $"[EOTR][NAV] Region '{regionId}' has {roomMeshes.Length} room meshes; expected {expectedRooms}.");
            return false;
        }

        int indoorPolygonTotal = 0;
        foreach (WorldInteriorDefinition room in WorldInteriorCatalog.ForRegion(regionId))
        {
            // Use the original catalogue ID as the source of truth. FBX export
            // turns dots into underscores, but underscores can also occur inside
            // an ID token, so the name cannot safely be reversed by replacement.
            string roomId = room.Id;
            string expectedMeshName = "EOTR_INTERIOR_" + roomId.Replace('.', '_');
            MeshInstance3D[] matchingMeshes = roomMeshes.Where(mesh =>
                string.Equals(mesh.Name.ToString(), expectedMeshName, StringComparison.Ordinal))
                .ToArray();
            if (matchingMeshes.Length != 1)
            {
                GD.PushError(
                    $"[EOTR][NAV] Room '{roomId}' resolved to {matchingMeshes.Length} FBX meshes; expected one.");
                return false;
            }

            MeshInstance3D roomMesh = matchingMeshes[0];
            if (!TryBakeOriginalNavigationMesh(
                    regionRoot, [roomMesh], regionId + "_" + roomId,
                    agentRadius: .42f, cellSize: .21f,
                    out NavigationMesh? roomNavigation, out int roomPolygons) ||
                roomNavigation is null)
                return false;

            var roomRegion = new NavigationRegion3D
            {
                Name = "InteriorNavigation_" + roomId.Replace('.', '_'),
                NavigationLayers = 1,
                NavigationMesh = roomNavigation
            };
            roomRegion.SetMeta("eotr_navigation_role", "interior");
            roomRegion.SetMeta("eotr_interior_id", roomId);
            roomRegion.SetMeta("eotr_navigation_polygon_count", roomPolygons);
            roomRegion.SetMeta("eotr_dungeon_floor_count",
                WorldDungeonCatalog.TryGetByInterior(roomId, out WorldDungeonDefinition dungeon)
                    ? dungeon.Floors.Count : 1);
            regionRoot.AddChild(roomRegion);
            SetOwnerRecursively(roomRegion, regionRoot);
            indoorPolygonTotal += roomPolygons;
        }

        GD.Print(
            $"[EOTR][NAV] Region '{regionId}' built {outdoorPolygons} outdoor polygons and " +
            $"{indoorPolygonTotal} indoor polygons across {roomMeshes.Length} rooms.");
        return outdoorPolygons > 0 && roomMeshes.Length == expectedRooms && indoorPolygonTotal > 0;
    }

    private static bool TryBakeOriginalNavigationMesh(
        Node3D regionRoot,
        IEnumerable<MeshInstance3D> sourceMeshes,
        string bakeId,
        float agentRadius,
        float cellSize,
        out NavigationMesh? navigationMesh,
        out int polygonCount)
    {
        navigationMesh = null;
        polygonCount = 0;

        var sourceGeometry = new NavigationMeshSourceGeometryData3D();
        int sourceMeshCount = 0;
        try
        {
            foreach (MeshInstance3D source in sourceMeshes)
            {
                if (source.Mesh is null)
                    continue;

                Transform3D transform = GetTransformRelativeTo(source, regionRoot);
                sourceGeometry.AddMesh(source.Mesh, transform);
                sourceMeshCount++;
            }

            if (sourceMeshCount <= 0 || !sourceGeometry.HasData())
            {
                GD.PushError($"[EOTR][NAV] '{bakeId}' has no triangulated Blender source geometry.");
                return false;
            }

            var baked = new NavigationMesh
            {
                AgentHeight = 1.8f,
                AgentRadius = agentRadius,
                AgentMaxClimb = .4f,
                AgentMaxSlope = 48f,
                CellSize = cellSize,
                CellHeight = .10f,
                FilterWalkableLowHeightSpans = true,
                FilterLedgeSpans = true,
                FilterLowHangingObstacles = true,
                RegionMinSize = 1.5f,
                RegionMergeSize = 16.0f,
                SamplePartitionType = NavigationMesh.SamplePartitionTypeEnum.Monotone,
                VerticesPerPolygon = 6
            };

            // Blender's exported source meshes already contain the outdoor terrain,
            // landmark obstacles, full indoor shells, and connected staircase treads.
            // Baking those exact meshes during editor import stores the final nav data
            // in the derived scene; no runtime first-frame bake is required.
            NavigationServer3D.BakeFromSourceGeometryData(baked, sourceGeometry);
            polygonCount = baked.GetPolygonCount();
            if (polygonCount <= 0)
            {
                GD.PushError($"[EOTR][NAV] '{bakeId}' produced no traversable polygons.");
                return false;
            }

            navigationMesh = baked;
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError($"[EOTR][NAV] Original geometry bake failed for '{bakeId}': {exception.Message}");
            return false;
        }
    }

    private static Transform3D GetTransformRelativeTo(Node3D node, Node3D ancestor)
    {
        var transforms = new Stack<Transform3D>();
        Node? cursor = node;
        while (cursor is Node3D current && current != ancestor)
        {
            transforms.Push(current.Transform);
            cursor = current.GetParent();
        }

        if (cursor != ancestor)
            throw new InvalidOperationException(
                $"Navigation source '{node.Name}' is not under '{ancestor.Name}'.");

        Transform3D result = Transform3D.Identity;
        while (transforms.Count > 0)
            result *= transforms.Pop();
        return result;
    }

    private static int CreateOriginalInteriorColliders(Node root, Node sceneOwner)
    {
        int created = 0;
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(root).ToArray())
        {
            if (mesh.Mesh is null ||
                !mesh.Name.ToString().StartsWith("EOTR_INTERIOR_", StringComparison.Ordinal))
                continue;

            Shape3D? shapeResource = mesh.Mesh.CreateTrimeshShape();
            if (shapeResource is null)
                continue;

            var body = new StaticBody3D
            {
                Name = mesh.Name + "_InteriorStaticBody",
                CollisionLayer = 1,
                CollisionMask = 1
            };
            var shape = new CollisionShape3D
            {
                Name = "InteriorTrimeshCollision",
                Shape = shapeResource
            };

            // The body inherits the exact imported FBX room transform.
            mesh.AddChild(body);
            body.AddChild(shape);
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            SetOwnerRecursively(body, sceneOwner);
            created++;
        }

        return created;
    }

    private static int CreateOriginalTerrainColliders(Node root, Node sceneOwner)
    {
        int createdOrPreserved = 0;

        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(root).ToArray())
        {
            if (mesh.Mesh is null)
                continue;

            bool existingCollider = FindDescendants<CollisionShape3D>(mesh)
                .Any(shape => shape.Shape is not null);
            if (existingCollider)
            {
                mesh.Visible = false;
                createdOrPreserved++;
                continue;
            }

            Shape3D? shapeResource = mesh.Mesh.CreateTrimeshShape();
            if (shapeResource is null)
                continue;

            var body = new StaticBody3D
            {
                Name = mesh.Name + "_StaticBody3D",
                CollisionLayer = 1,
                CollisionMask = 1
            };
            var collision = new CollisionShape3D
            {
                Name = "OriginalTerrainTrimesh",
                Shape = shapeResource
            };

            mesh.AddChild(body);
            body.AddChild(collision);
            SetOwnerRecursively(body, sceneOwner);
            mesh.Visible = false;
            createdOrPreserved++;
        }

        GD.Print($"[EOTR][ART] Authored derived region scene contains {createdOrPreserved} original terrain collision shapes.");
        return createdOrPreserved;
    }

    private static bool TryLoadOriginalScene(string path, out PackedScene? packed)
    {
        packed = null;
        if (!ResourceLoader.Exists(path, "PackedScene"))
        {
            GD.PushError("Required original art source is not imported as a PackedScene: " + path);
            return false;
        }

        packed = ResourceLoader.Load<PackedScene>(path);
        if (packed is null)
        {
            GD.PushError("Could not load original art source: " + path);
            return false;
        }

        return true;
    }

    private static void ApplyLodRange(Node node, float begin, float end)
    {
        if (node is GeometryInstance3D geometry)
        {
            geometry.VisibilityRangeBegin = begin;
            geometry.VisibilityRangeEnd = end;
            geometry.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled;
        }

        foreach (Node child in node.GetChildren())
            ApplyLodRange(child, begin, end);
    }

    private static bool SaveDerivedScene(Node3D root, string path)
    {
        var packed = new PackedScene();
        Error packError = packed.Pack(root);
        if (packError != Error.Ok)
        {
            GD.PushError($"Could not pack derived EOTR scene '{path}': {packError}");
            return false;
        }

        Error saveError = ResourceSaver.Save(packed, path);
        if (saveError != Error.Ok)
        {
            GD.PushError($"Could not save derived EOTR scene '{path}': {saveError}");
            return false;
        }

        GD.Print("[EOTR][ART] Saved source-derived scene: " + path);
        return true;
    }

    private static void SetOwnerRecursively(Node node, Node owner)
    {
        if (node != owner)
            node.Owner = owner;

        foreach (Node child in node.GetChildren())
            SetOwnerRecursively(child, owner);
    }

    private static void EnsureFolder(string path)
    {
        string absolute = ProjectSettings.GlobalizePath(path);
        if (DirAccess.DirExistsAbsolute(absolute))
            return;

        Error error = DirAccess.MakeDirRecursiveAbsolute(absolute);
        if (error != Error.Ok)
            throw new IOException($"Could not create EOTR derived-art folder '{path}': {error}");
    }

    private static string CanonicalClip(string source)
    {
        string name = source;
        int pipe = name.LastIndexOf('|');
        if (pipe >= 0 && pipe + 1 < name.Length)
            name = name[(pipe + 1)..];
        int slash = name.LastIndexOf('/');
        if (slash >= 0 && slash + 1 < name.Length)
            name = name[(slash + 1)..];
        return name;
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;

        foreach (Node child in root.GetChildren())
        {
            foreach (T descendant in FindDescendants<T>(child))
                yield return descendant;
        }
    }
}
