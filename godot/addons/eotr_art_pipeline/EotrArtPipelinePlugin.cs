using Godot;
using System.Text;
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
    private const string LightmapBakeMenuItem = "EOTR/Lighting/Bake and Verify All Five Region Lightmaps";
    private const string PremiumThemePath = "res://ui/themes/eotr_mobile_theme.tres";
    private const string ArabicFontPath = "res://assets/fonts/NotoSansArabic-Variable.ttf";
    private EotrScenePostImportPlugin? _postImport;
    private EditorFileSystem? _editorFileSystem;
    private bool _autoBuildPending;
    private bool _autoBuildCompleted;
    private bool _autoLightmapBakePending;
    private bool _lightmapBakeInProgress;
    private static bool _regionAssetsWaitLogged;

    private static readonly (string RegionId, string ScenePath)[] LightmapRegionScenes =
    [
        ("verdant_reach", "res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn"),
        ("ember_scar", "res://scenes/generated/regions/EOTR_EmberScar_AAA_Art.tscn"),
        ("frostveil", "res://scenes/generated/regions/EOTR_Frostveil_AAA_Art.tscn"),
        ("drowned_mire", "res://scenes/generated/regions/EOTR_DrownedMire_AAA_Art.tscn"),
        ("hollow_citadel", "res://scenes/generated/regions/EOTR_HollowCitadel_AAA_Art.tscn")
    ];

    private static readonly (string Form, string FileName, string SignatureClip)[] Heroes =
    [
        ("RiftAwakening", "EOTR_Hero_RiftAwakening.fbx", "Technique_RiftBlast"),
        ("WildheartAscension", "EOTR_Hero_WildheartAscension.fbx", "Finisher_Wildheart"),
        ("AstralAscendant", "EOTR_Hero_AstralAscendant.fbx", "Technique_CelestialSpear"),
        ("RiftSovereign", "EOTR_Hero_RiftSovereign.fbx", "Ultimate_VoidImpact")
    ];

    private const string HeroFolder = "res://art/characters/";
    private const string VerdantFolder = "res://art/verdant_reach/";
    private const string GeneratedCharactersFolder = "res://scenes/generated/characters/";
    private const string GeneratedRegionsFolder = "res://scenes/generated/regions/";

    private sealed record RegionArtSpec(string Id, string ShortName, string SourceFolder);

    private static readonly RegionArtSpec[] AdditionalRegions =
    [
        new("ember_scar", "EmberScar", "res://art/regions_aaa/ember_scar/"),
        new("frostveil", "Frostveil", "res://art/regions_aaa/frostveil/"),
        new("drowned_mire", "DrownedMire", "res://art/regions_aaa/drowned_mire/"),
        new("hollow_citadel", "HollowCitadel", "res://art/regions_aaa/hollow_citadel/")
    ];

    private static readonly string[] RequiredRegionFiles =
    [
        "EOTR_{0}_AAA_Environment_LOD0.fbx",
        "EOTR_{0}_AAA_Environment_LOD1.fbx",
        "EOTR_{0}_AAA_Environment_LOD2.fbx",
        "EOTR_{0}_AAA_TerrainCollision.fbx"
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
        AddToolMenuItem(LightmapBakeMenuItem, Callable.From(BakeAllFiveRegionLightmaps));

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
        RemoveToolMenuItem(LightmapBakeMenuItem);
        _autoLightmapBakePending = false;
        if (_postImport is not null)
        {
            RemoveScenePostImportPlugin(_postImport);
            _postImport = null;
        }
        _editorFileSystem = null;
    }

    public override void _Process(double delta)
    {
        if (_autoLightmapBakePending)
        {
            if (_editorFileSystem is null ||
                _editorFileSystem.IsScanning() || _editorFileSystem.IsImporting())
                return;

            _autoLightmapBakePending = false;
            CallDeferred(nameof(BakeAllFiveRegionLightmaps));
            SetProcess(false);
            return;
        }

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
        _editorFileSystem.Scan();
        if (string.Equals(
                global::System.Environment.GetEnvironmentVariable("EOTR_BAKE_LIGHTMAPS"),
                "1", StringComparison.Ordinal))
        {
            _autoLightmapBakePending = true;
            SetProcess(true);
        }
        else
        {
            SetProcess(false);
        }
    }

    private static bool AllOriginalSourcesImported()
    {
        foreach (var hero in Heroes)
        {
            if (!ResourceLoader.Exists(HeroFolder + hero.FileName, "PackedScene"))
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

        // All five worlds are now release-required: each must contain its
        // original LOD0/1/2 and terrain collision batch before any derived art
        // scenes are generated. Missing source files never silently skip a region.
        foreach (RegionArtSpec region in AdditionalRegions)
        {
            string[] required = RequiredRegionFiles
                .Select(pattern => string.Format(pattern, region.ShortName))
                .ToArray();

            string[] requiredChunks = (
                from cellY in Enumerable.Range(0, 4)
                from cellX in Enumerable.Range(0, 4)
                select $"EOTR_{region.ShortName}_AAA_Chunk_X{cellX}_Y{cellY}.fbx"
            ).ToArray();
            if (!required.All(fileName =>
                GodotFileAccess.FileExists(region.SourceFolder + fileName) &&
                ResourceLoader.Exists(region.SourceFolder + fileName, "PackedScene")) ||
                !requiredChunks.All(fileName =>
                    GodotFileAccess.FileExists(region.SourceFolder + fileName) &&
                    ResourceLoader.Exists(region.SourceFolder + fileName, "PackedScene")))
            {
                if (!_regionAssetsWaitLogged)
                {
                    GD.Print($"[EOTR][ART] Waiting for the additive AAA FBX import batch for region '{region.Id}'.");
                    _regionAssetsWaitLogged = true;
                }
                return false;
            }
        }

        _regionAssetsWaitLogged = false;

        string[] requiredStoryGateAssets =
        [
            RegionalStoryGateComposer.FrameAssetPath,
            RegionalStoryGateComposer.LeafAssetPath
        ];
        if (!requiredStoryGateAssets.All(path =>
            GodotFileAccess.FileExists(path) && ResourceLoader.Exists(path, "PackedScene")))
        {
            GD.Print("[EOTR][ART] Waiting for the two original Blender Void Vault gate FBXs.");
            return false;
        }

        string[] requiredInteriorFiles =
        [
            "res://art/regions_aaa/ember_scar/EOTR_EmberScar_AAA_AshwatchInterior.fbx",
            "res://art/regions_aaa/ember_scar/EOTR_EmberScar_AAA_ObsidianMineInterior.fbx",
            "res://art/regions_aaa/ember_scar/EOTR_EmberScar_AAA_AshenForgeInterior.fbx",
            "res://art/regions_aaa/frostveil/EOTR_Frostveil_AAA_WindwardMonasteryInterior.fbx",
            "res://art/regions_aaa/frostveil/EOTR_Frostveil_AAA_ObservatoryShelterInterior.fbx",
            "res://art/regions_aaa/frostveil/EOTR_Frostveil_AAA_BlueglassCavernInterior.fbx",
            "res://art/regions_aaa/drowned_mire/EOTR_DrownedMire_AAA_SunkenFerryInterior.fbx",
            "res://art/regions_aaa/drowned_mire/EOTR_DrownedMire_AAA_DrownedChapelInterior.fbx",
            "res://art/regions_aaa/hollow_citadel/EOTR_HollowCitadel_AAA_OuterOssuaryInterior.fbx",
            "res://art/regions_aaa/hollow_citadel/EOTR_HollowCitadel_AAA_OuterWatchInterior.fbx",
            "res://art/regions_aaa/hollow_citadel/EOTR_HollowCitadel_AAA_HollowKeepThroneHall.fbx",
            "res://art/regions_aaa/hollow_citadel/EOTR_HollowCitadel_AAA_AshenArchiveInterior.fbx",
            "res://art/regions_aaa/hollow_citadel/EOTR_HollowCitadel_AAA_VoidVaultInterior.fbx",
            "res://art/regions_aaa/verdant_reach/EOTR_VerdantReach_AAA_RootboundCavernInterior.fbx",
            "res://art/regions_aaa/verdant_reach/EOTR_VerdantReach_AAA_FallenWatchtowerInterior.fbx"
        ];
        if (!requiredInteriorFiles.All(path =>
            GodotFileAccess.FileExists(path) && ResourceLoader.Exists(path, "PackedScene")))
        {
            GD.Print("[EOTR][ART] Waiting for all fifteen walk-in, cave and dungeon FBXs across the five regions.");
            return false;
        }

        foreach (ActorArtSpec actor in ActorAssets)
        {
            string folder = ActorSourceFolder(actor.Family);
            if (!ResourceLoader.Exists(folder + actor.FileName, "PackedScene"))
                return false;
        }

        return true;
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
    /// Generates a deterministic mobile Theme using the bundled Noto Sans Arabic
    /// variable font for Arabic and Latin text. Physical-device shaping and layout
    /// acceptance remains a separate release requirement.
    /// </summary>
    private void GeneratePremiumMobileTheme()
    {
        EnsureFolder("res://ui/themes/");

        FontFile? arabicFont = ResourceLoader.Load<FontFile>(ArabicFontPath);
        if (arabicFont is null)
        {
            GD.PushError($"[EOTR][UI] Required bundled Arabic font could not be loaded: {ArabicFontPath}");
            return;
        }

        var theme = new Theme
        {
            ResourceName = "EOTR Premium Mobile Theme",
            DefaultFont = arabicFont,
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

        GD.Print($"[EOTR][UI] Generated and assigned {PremiumThemePath} with {ArabicFontPath}. " +
            "Physical-device Arabic shaping and layout acceptance remains pending.");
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
            string sourcePath = HeroFolder + fileName;
            if (!TryLoadOriginalScene(sourcePath, out PackedScene? source) || source is null)
                continue;

            Node instance = source.Instantiate();
            source.Dispose();
            try
            {
                if (!ValidateHeroInstance(instance, form, signatureClip))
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

    private static IEnumerable<(string RegionId, string ScenePath)> GetAllLightmapBakeTargets()
    {
        foreach ((string regionId, string scenePath) in LightmapRegionScenes)
            yield return (regionId, scenePath);

        // Four expanded regions stream 16 LOD0 scenes each. Their lightmaps must
        // travel with the PackedScene that is loaded/unloaded, not with the far-HLOD
        // parent scene, so every LOD0 chunk has its own LightmapGIData resource.
        foreach (RegionArtSpec region in AdditionalRegions)
        {
            for (int cellX = 0; cellX < 4; cellX++)
            {
                for (int cellY = 0; cellY < 4; cellY++)
                {
                    string stem = $"EOTR_{region.ShortName}_AAA_Chunk_X{cellX}_Y{cellY}";
                    string scenePath = GeneratedRegionsFolder + region.Id + "/chunks/" + stem + ".tscn";
                    yield return ($"{region.Id}_chunk_{cellX}_{cellY}", scenePath);
                }
            }
        }
    }

    private async Task<Node> OpenAndSelectBakeScene(
        EditorInterface editor, string scenePath, string sceneLabel)
    {
        // EditorInterface.OpenSceneFromPath intentionally ignores requests while
        // Godot is transitioning scene tabs. Retry until the requested scene is
        // actually the active edited root; merely existing in GetOpenScenes is
        // not enough because the editor may have several tabs open.
        const int retryIntervalFrames = 120;
        const int maximumOpenAttempts = 5;
        int nextOpenAttemptFrame = 0;
        int openAttempts = 0;
        for (int frame = 0; frame < 3600; frame++)
        {
            Node? root = editor.GetEditedSceneRoot();
            if (root is not null &&
                string.Equals(root.SceneFilePath, scenePath, StringComparison.Ordinal))
                return root;

            // OpenSceneFromPath can itself present an editor transition/save dialog.
            // Repeating it every 12 frames while that dialog is still attached causes
            // duplicate-parent popup errors and can leave the editor on the old tab.
            // Retry only after a full two seconds, with a strict cap, then let the
            // scene transition finish or fail through the explicit timeout below.
            if (frame >= nextOpenAttemptFrame && openAttempts < maximumOpenAttempts)
            {
                editor.OpenSceneFromPath(scenePath);
                openAttempts++;
                nextOpenAttemptFrame = frame + retryIntervalFrames;
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        Node? activeRoot = editor.GetEditedSceneRoot();
        string activePath = activeRoot?.SceneFilePath ?? "<no-edited-scene>";
        string openScenes = string.Join(", ", editor.GetOpenScenes());
        throw new InvalidOperationException(
            $"Godot editor did not activate the {sceneLabel} scene. " +
            $"requested={scenePath}; active={activePath}; open=[{openScenes}].");
    }

    /// <summary>
    /// Runs Godot's real editor LightmapGI bake operation for each authored region.
    /// The empty LightmapGIData created below is only assigned an output path; its
    /// data is populated and saved exclusively by Godot's LightmapGI::bake routine.
    /// A region is accepted only when the resulting .lmbake exists and contains
    /// both lightmap atlas textures and at least one baked mesh user.
    /// </summary>
    private async void BakeAllFiveRegionLightmaps()
    {
        if (_lightmapBakeInProgress)
            return;

        _lightmapBakeInProgress = true;
        bool automated = string.Equals(
            global::System.Environment.GetEnvironmentVariable("EOTR_BAKE_LIGHTMAPS"),
            "1", StringComparison.Ordinal);

        try
        {
            EditorInterface editor = EditorInterface.Singleton;
            editor.SaveAllScenes();

            Node? editorRoot = editor.GetBaseControl().GetParent();
            Node? lightmapEditorPlugin = editorRoot?
                .FindChildren("", "LightmapGIEditorPlugin", recursive: true, owned: false)
                .FirstOrDefault();
            if (lightmapEditorPlugin is null)
                throw new InvalidOperationException(
                    "Godot's built-in LightmapGIEditorPlugin was not found; no bake was attempted.");

            (string RegionId, string ScenePath)[] bakeTargets = GetAllLightmapBakeTargets().ToArray();
            foreach ((string regionId, string scenePath) in bakeTargets)
            {
                if (!GodotFileAccess.FileExists(scenePath))
                    throw new FileNotFoundException(
                        $"The authored {regionId} art scene is missing: {scenePath}");

                Node root = await OpenAndSelectBakeScene(editor, scenePath, regionId);
                LightmapGI? lightmap = root.FindChild(
                    "SettlementLightmapGI", recursive: true, owned: false) as LightmapGI;
                if (lightmap is null)
                    throw new InvalidOperationException(
                        $"The {regionId} scene has no SettlementLightmapGI node.");

                string lightmapDataPath = scenePath[..scenePath.LastIndexOf(".tscn", StringComparison.Ordinal)] +
                    "_LightmapGI.lmbake";
                LightmapGIData outputData = lightmap.LightData ?? new LightmapGIData();
                outputData.TakeOverPath(lightmapDataPath);
                lightmap.LightData = outputData;
                editor.MarkSceneAsUnsaved();

                // Editing the node informs Godot's built-in editor plugin which
                // LightmapGI instance it should bake. _bake is the same operation
                // connected to the visible 3D editor toolbar button in Godot 4.8.
                editor.EditNode(lightmap);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                lightmapEditorPlugin.Call("_bake");

                LightmapGIData? bakedData = lightmap.LightData;
                if (bakedData is null || bakedData.GetUserCount() <= 0 ||
                    bakedData.LightmapTextures.Count <= 0 ||
                    !GodotFileAccess.FileExists(lightmapDataPath))
                {
                    throw new InvalidOperationException(
                        $"Godot did not produce a valid baked LightmapGIData for {regionId}. " +
                        $"users={bakedData?.GetUserCount() ?? 0}; " +
                        $"atlases={bakedData?.LightmapTextures.Count ?? 0}; " +
                        $"file={GodotFileAccess.FileExists(lightmapDataPath)}. " +
                        "Check GPU lightmapper support and the editor bake diagnostics.");
                }

                Error saveError = editor.SaveScene();
                if (saveError != Error.Ok)
                    throw new IOException(
                        $"Godot baked {regionId} but could not save its scene: {saveError}.");

                string bakedFingerprint = ComputeLightmapBakeFingerprint(root as Node3D ??
                    throw new InvalidOperationException($"Baked scene root '{scenePath}' is not Node3D."));
                WriteLightmapFingerprintSidecar(scenePath, bakedFingerprint);
                long bytes = GodotFileAccess.GetFileAsBytes(lightmapDataPath).Length;
                GD.Print(
                    $"[EOTR][LIGHTMAP_BAKE] region={regionId}; status=baked-preserved; " +
                    $"users={bakedData.GetUserCount()}; atlases={bakedData.LightmapTextures.Count}; " +
                    $"fingerprint={bakedFingerprint}; data={lightmapDataPath}; data_bytes={bytes}.");
            }

            // Verify persisted scene data rather than trusting only the in-memory
            // result returned by the bake command.
            editor.SaveAllScenes();
            editor.GetResourceFilesystem().Scan();
            for (int frame = 0; frame < 180 &&
                (editor.GetResourceFilesystem().IsScanning() ||
                 editor.GetResourceFilesystem().IsImporting()); frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            foreach ((string regionId, string scenePath) in bakeTargets)
            {
                Node root = await OpenAndSelectBakeScene(editor, scenePath, regionId + " bake verification");
                LightmapGI? lightmap = root.FindChild(
                    "SettlementLightmapGI", recursive: true, owned: false) as LightmapGI;
                LightmapGIData? data = lightmap?.LightData;
                string expectedPath = scenePath[..scenePath.LastIndexOf(".tscn", StringComparison.Ordinal)] +
                    "_LightmapGI.lmbake";
                string expectedFingerprint = ComputeLightmapBakeFingerprint(root as Node3D ??
                    throw new InvalidOperationException($"Verified scene root '{scenePath}' is not Node3D."));
                bool fingerprintPersisted = TryReadLightmapFingerprintSidecar(
                    scenePath, out string savedFingerprint) && savedFingerprint == expectedFingerprint;
                if (data is null || data.GetUserCount() <= 0 ||
                    data.LightmapTextures.Count <= 0 ||
                    !GodotFileAccess.FileExists(expectedPath) || !fingerprintPersisted)
                    throw new InvalidDataException(
                        $"Saved {regionId} scene did not reload complete baked data and matching fingerprint. " +
                        $"users={data?.GetUserCount() ?? 0}; atlases={data?.LightmapTextures.Count ?? 0}; " +
                        $"fingerprint={fingerprintPersisted}.");

                GD.Print(
                    $"[EOTR][LIGHTMAP_BAKE_VERIFY] region={regionId}; status=baked-preserved; " +
                    $"users={data.GetUserCount()}; atlases={data.LightmapTextures.Count}; " +
                    $"fingerprint={savedFingerprint}; path={expectedPath}.");
            }

            editor.SaveAllScenes();
            GD.Print(
                $"[EOTR][LIGHTMAP_BAKE_COMPLETE] region_scenes=5; streamed_lod0_chunks=64; " +
                $"total_scenes={bakeTargets.Length}; all=baked-preserved; no_placeholder_data=true.");
            if (automated)
                GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError("[EOTR][LIGHTMAP_BAKE_FAILED] " + exception);
            if (automated)
                GetTree().Quit(1);
        }
        finally
        {
            _lightmapBakeInProgress = false;
        }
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
                source.Dispose();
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

    private bool ValidateHeroInstance(Node root, string form, string signatureClip)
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
                source.Dispose();
                if (lod is null)
                {
                    GD.PushError("Verdant Reach LOD must import with a Node3D root: " + lodFiles[index]);
                    return false;
                }

                lod.Name = $"LOD{index}_Original";
                ApplyLodRange(lod, ranges[index].begin, ranges[index].end);
                RemoveEmbeddedTerrainCollisionMeshes(lod);
                root.AddChild(lod);
                SetOwnerRecursively(lod, root);
            }

            if (!TryLoadOriginalScene(VerdantFolder + "EOTR_VerdantReach_TerrainCollision.fbx",
                    out PackedScene? collisionSource) || collisionSource is null)
                return false;

            Node3D? collisionRoot = collisionSource.Instantiate() as Node3D;
            collisionSource.Dispose();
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

            AddSettlementLightmapGi(root);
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
            // LOD0 is split into 16 individually streamable near-field scenes.
            // The global region root keeps only the two far-field HLOD levels.
            if (!BuildAdditionalRegionChunkScenes(region))
                return false;

            (float begin, float end)[] ranges = [(0, 42), (42, 90), (90, 190)];
            for (int index = 1; index < 3; index++)
            {
                string fileName = string.Format(RequiredRegionFiles[index], region.ShortName);
                if (!TryLoadOriginalScene(region.SourceFolder + fileName, out PackedScene? source) ||
                    source is null)
                    return false;

                Node? sourceInstance = source.Instantiate();
                source.Dispose();
                if (sourceInstance is not Node3D lod)
                {
                    sourceInstance?.QueueFree();
                    GD.PushError($"{region.Id} LOD{index} source must import with a Node3D root.");
                    return false;
                }

                lod.Name = $"LOD{index}_Original";
                ApplyLodRange(lod, ranges[index].begin, ranges[index].end);
                RemoveEmbeddedTerrainCollisionMeshes(lod);
                root.AddChild(lod);
                SetOwnerRecursively(lod, root);
            }

            string collisionFile = string.Format(RequiredRegionFiles[3], region.ShortName);
            if (!TryLoadOriginalScene(region.SourceFolder + collisionFile,
                    out PackedScene? collisionSource) || collisionSource is null)
                return false;

            Node? collisionInstance = collisionSource.Instantiate();
            collisionSource.Dispose();
            if (collisionInstance is not Node3D collisionRoot)
            {
                collisionInstance?.QueueFree();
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

            AddSettlementLightmapGi(root);
            string destination = GeneratedRegionsFolder + "EOTR_" + region.ShortName + "_AAA_Art.tscn";
            bool saved = SaveDerivedScene(root, destination);
            if (saved)
                GD.Print($"[EOTR][ART] Region '{region.Id}' has streamed 4x4 LOD0 cells, HLOD1/HLOD2 and {collisionCount} original collider(s).");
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

    private bool BuildAdditionalRegionChunkScenes(RegionArtSpec region)
    {
        string folder = GeneratedRegionsFolder + region.Id + "/chunks/";
        EnsureFolder(folder);
        int built = 0;

        for (int cellY = 0; cellY < 4; cellY++)
        {
            for (int cellX = 0; cellX < 4; cellX++)
            {
                string stem = $"EOTR_{region.ShortName}_AAA_Chunk_X{cellX}_Y{cellY}";
                string sourcePath = region.SourceFolder + stem + ".fbx";
                if (!TryLoadOriginalScene(sourcePath, out PackedScene? source) || source is null)
                    return false;

                Node? instance = source.Instantiate();
                source.Dispose();
                if (instance is not Node3D chunk)
                {
                    instance?.QueueFree();
                    GD.PushError($"Spatial region source '{sourcePath}' did not import as Node3D.");
                    return false;
                }

                try
                {
                    chunk.Name = stem;
                    ApplyLodRange(chunk, 0f, 42f);
                    RemoveEmbeddedTerrainCollisionMeshes(chunk);
                    AddSettlementLightmapGi(chunk);
                    SetOwnerRecursively(chunk, chunk);
                    string destination = folder + stem + ".tscn";
                    if (!SaveDerivedScene(chunk, destination))
                        return false;
                    built++;
                }
                catch (Exception exception)
                {
                    GD.PushError($"Could not generate streamed region chunk '{sourcePath}': {exception}");
                    return false;
                }
                finally
                {
                    if (GodotObject.IsInstanceValid(chunk))
                        chunk.Free();
                }
            }
        }

        if (built != 16)
        {
            GD.PushError($"Region '{region.Id}' generated {built}/16 spatial chunk scenes.");
            return false;
        }

        GD.Print($"[EOTR][ART] Region '{region.Id}' built {built} independently loadable LOD0 spatial cells.");
        return true;
    }

    private static int CreateOriginalTerrainColliders(Node root, Node sceneOwner)
    {
        int createdOrPreserved = 0;

        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(root).ToArray())
        {
            if (mesh.Mesh is null)
                continue;

            // TerrainCollision FBXs exist only as authoring sources for generated
            // StaticBody3D trimesh shapes. They are hidden in every derived region
            // scene and must not consume LightmapGI atlas space or cast shadows.
            mesh.SetMeta("eotr_collision_only", true);
            mesh.Set("gi_mode", 0); // GeometryInstance3D.GI_MODE_DISABLED.
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            mesh.Visible = false;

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

    private static int RemoveEmbeddedTerrainCollisionMeshes(Node root)
    {
        MeshInstance3D[] duplicates = FindDescendants<MeshInstance3D>(root)
            .Where(mesh => mesh.Mesh is not null &&
                mesh.Name.ToString().Contains(
                    "TerrainCollision", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        foreach (MeshInstance3D duplicate in duplicates)
        {
            Node? parent = duplicate.GetParent();
            if (parent is null)
                continue;

            // LOD FBXs sometimes carry a second hidden terrain-collision mesh.
            // The separate original TerrainCollision FBX is the authoritative
            // source of physical trimesh colliders, so keep render LOD scenes
            // free of duplicated collision geometry and its duplicate bodies.
            parent.RemoveChild(duplicate);
            duplicate.Free();
        }

        if (duplicates.Length > 0)
            GD.Print($"[EOTR][ART] Removed {duplicates.Length} duplicated TerrainCollision mesh(es) from render LOD '{root.Name}'.");
        return duplicates.Length;
    }

    private static int ConfigureCollisionOnlyMeshes(Node root)
    {
        int configured = 0;
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(root))
        {
            if (mesh.Mesh is null ||
                !mesh.Name.ToString().Contains("TerrainCollision", StringComparison.OrdinalIgnoreCase))
                continue;

            // Some original environment LOD FBXs contain a hidden collision-only
            // mesh in addition to the dedicated TerrainCollision FBX. Configure
            // every such node before packing the final resident scene, not just
            // the separate collision source tree.
            mesh.SetMeta("eotr_collision_only", true);
            mesh.Set("gi_mode", 0);
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            mesh.Visible = false;
            configured++;
        }

        return configured;
    }

    private static LightmapGI AddSettlementLightmapGi(Node3D root)
    {
        LightmapGI? existing = root.GetNodeOrNull<LightmapGI>("SettlementLightmapGI");
        if (existing is not null)
            return existing;

        // Keep each independently loaded region/chunk self-contained: streamed
        // LOD0 PackedScenes must carry their own baked data rather than depend on
        // a LightmapGI node in a parent region scene that is not their parent.
        // No LightmapGIData placeholder is attached here; Godot creates it only
        // after a successful GPU editor bake.
        var lightmap = new LightmapGI
        {
            Name = "SettlementLightmapGI",
            Directional = true,
            TexelScale = 1f,
            Bounces = 2,
            UseDenoiser = true
        };
        root.AddChild(lightmap);
        lightmap.Owner = root;
        return lightmap;
    }

    private static string GetLightmapDataPath(string scenePath) =>
        scenePath[..scenePath.LastIndexOf(".tscn", StringComparison.Ordinal)] + "_LightmapGI.lmbake";

    private static string GetLightmapFingerprintSidecarPath(string scenePath) =>
        scenePath + ".lightmap.sha256";

    private static void WriteLightmapFingerprintSidecar(string scenePath, string fingerprint)
    {
        string sidecarPath = ProjectSettings.GlobalizePath(GetLightmapFingerprintSidecarPath(scenePath));
        System.IO.File.WriteAllText(sidecarPath, fingerprint + global::System.Environment.NewLine, Encoding.UTF8);
    }

    private static bool TryReadLightmapFingerprintSidecar(string scenePath, out string fingerprint)
    {
        fingerprint = "";
        string sidecarPath = ProjectSettings.GlobalizePath(GetLightmapFingerprintSidecarPath(scenePath));
        if (!System.IO.File.Exists(sidecarPath))
            return false;

        fingerprint = System.IO.File.ReadAllText(sidecarPath, Encoding.UTF8).Trim();
        return !string.IsNullOrWhiteSpace(fingerprint);
    }

    private static void PrepareLightmapBakeStatus(Node3D root, string scenePath)
    {
        LightmapGI? current = root.GetNodeOrNull<LightmapGI>("SettlementLightmapGI");
        if (current is null)
            return;

        string fingerprint = ComputeLightmapBakeFingerprint(root);
        current.SetMeta("eotr_lightmap_fingerprint", fingerprint);
        current.SetMeta("eotr_lightmap_status", "uv2-ready-not-baked");

        // Do not instantiate the previous PackedScene just to inspect its
        // LightmapGI node. Instantiating a scene containing Window/Dialog nodes
        // can invoke Window.popup_exclusive() on already-parented windows while
        // the editor is still restoring its layout. Read the successful-bake
        // fingerprint from a sidecar and load the .lmbake resource directly.
        // This avoids creating a second copy of the entire scene tree.
        string lightmapDataPath = GetLightmapDataPath(scenePath);
        bool sidecarMatches = TryReadLightmapFingerprintSidecar(
            scenePath, out string previousFingerprint) && previousFingerprint == fingerprint;
        LightmapGIData? previousData = null;
        if (sidecarMatches && GodotFileAccess.FileExists(lightmapDataPath))
            previousData = ResourceLoader.Load<LightmapGIData>(lightmapDataPath);

        bool hasReusableBake = previousData is not null &&
            previousData.GetUserCount() > 0 &&
            previousData.LightmapTextures.Count > 0 &&
            string.Equals(previousData.ResourcePath, lightmapDataPath, StringComparison.Ordinal);
        if (hasReusableBake)
        {
            current.LightData = previousData;
            current.SetMeta("eotr_lightmap_status", "baked-preserved");
            GD.Print(
                $"[EOTR][LIGHTMAP] scene={scenePath}; status=baked-preserved; " +
                $"users={previousData!.GetUserCount()}; fingerprint={fingerprint}.");
        }
        else
        {
            string status = previousData is not null && previousData.GetUserCount() > 0
                ? "bake-invalidated"
                : "uv2-ready-not-baked";
            current.LightData = null;
            current.SetMeta("eotr_lightmap_status", status);
            GD.Print(
                $"[EOTR][LIGHTMAP] scene={scenePath}; status={status}; " +
                $"previous_users={previousData?.GetUserCount() ?? 0}; " +
                $"sidecar_matches={sidecarMatches}; fingerprint={fingerprint}.");
        }
    }

    private static string ComputeLightmapBakeFingerprint(Node3D root)
    {
        var builder = new StringBuilder(4096);
        var sourceHashes = new Dictionary<string, string>(StringComparer.Ordinal);
        AppendLightmapFingerprintNode(root, root.Name.ToString(), builder, sourceHashes);
        byte[] hash = global::System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void AppendLightmapFingerprintNode(
        Node node,
        string nodePath,
        StringBuilder builder,
        Dictionary<string, string> sourceHashes)
    {
        builder.Append(nodePath).Append('|').Append(node.GetClass());
        if (node is Node3D spatial)
            builder.Append('|').Append(spatial.Transform);

        if (node is MeshInstance3D mesh && mesh.Mesh is not null && mesh.Visible &&
            !mesh.HasMeta("eotr_collision_only") &&
            !mesh.Name.ToString().Contains("TerrainCollision", StringComparison.OrdinalIgnoreCase) &&
            mesh.Get("gi_mode").AsInt32() == 1)
        {
            Mesh source = mesh.Mesh;
            builder.Append("|mesh=").Append(source.ResourcePath)
                .Append('|').Append(source.GetSurfaceCount())
                .Append('|').Append(source.GetAabb());

            for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
            {
                int format = source is ArrayMesh arrayMesh
                    ? (int)arrayMesh.SurfaceGetFormat(surface)
                    : -1;
                builder.Append("|surface=").Append(surface).Append(':').Append(format);
            }

            string sourcePath = source.ResourcePath;
            int subresource = sourcePath.IndexOf("::", StringComparison.Ordinal);
            if (subresource >= 0)
                sourcePath = sourcePath[..subresource];
            if (sourcePath.StartsWith("res://", StringComparison.Ordinal) &&
                GodotFileAccess.FileExists(sourcePath))
            {
                if (!sourceHashes.TryGetValue(sourcePath, out string? contentHash))
                {
                    byte[] sourceBytes = GodotFileAccess.GetFileAsBytes(sourcePath);
                    contentHash = Convert.ToHexString(
                        global::System.Security.Cryptography.SHA256.HashData(sourceBytes))
                        .ToLowerInvariant();
                    sourceHashes.Add(sourcePath, contentHash);
                }
                builder.Append("|source_sha256=").Append(contentHash);
            }
        }

        if (node is Light3D light)
        {
            builder.Append("|light=").Append(light.LightColor)
                .Append('|').Append(light.LightEnergy)
                .Append('|').Append(light.ShadowEnabled)
                .Append('|').Append(light.Get("light_bake_mode"));
        }
        else if (node is WorldEnvironment worldEnvironment && worldEnvironment.Environment is not null)
        {
            builder.Append("|world_environment=")
                .Append(worldEnvironment.Environment.ResourcePath)
                .Append('|').Append(worldEnvironment.Environment.BackgroundMode)
                .Append('|').Append(worldEnvironment.Environment.AmbientLightSource);
        }
        else if (node is LightmapGI lightmap)
        {
            builder.Append("|lightmap_settings=")
                .Append(lightmap.Directional)
                .Append('|').Append(lightmap.TexelScale)
                .Append('|').Append(lightmap.Bounces)
                .Append('|').Append(lightmap.UseDenoiser)
                .Append('|').Append(lightmap.GenerateProbesSubdiv)
                .Append('|').Append(lightmap.Quality);
        }

        foreach (Node child in node.GetChildren())
            AppendLightmapFingerprintNode(
                child, nodePath + "/" + child.Name, builder, sourceHashes);
    }

    private static bool SaveDerivedScene(Node3D root, string path)
    {
        int collisionOnlyMeshes = ConfigureCollisionOnlyMeshes(root);
        PrepareLightmapBakeStatus(root, path);
        GD.Print(
            $"[EOTR][ART] Final scene '{path}' marks {collisionOnlyMeshes} terrain collision-only meshes GI-disabled.");
        // PackedScene is a temporary RefCounted resource created solely for
        // this synchronous Pack/Save transaction. Dispose the managed wrapper
        // immediately afterwards instead of leaving more than 100 scene-resource
        // finalizers for the importer's later GC pass; the serialized .tscn and
        // all resources referenced by it remain saved and independently loadable.
        var packed = new PackedScene();
        try
        {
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
        finally
        {
            packed.Dispose();
        }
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
