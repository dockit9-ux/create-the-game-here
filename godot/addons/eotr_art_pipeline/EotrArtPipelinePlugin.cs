using Godot;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using EchoesOfTheRift.Core;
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
    private const string BakeMenuPrefix = "EOTR/Lighting/Open and Select Bake Scene - ";
    private string _pendingLightmapScenePath = "";
    private const string VerdantBakeScenePath = "res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn";
    private const string ArabicFontPath = "res://fonts/NotoSansArabic-Variable.ttf";
    private static bool _arabicFontWaitLogged;
    private EotrScenePostImportPlugin? _postImport;
    private EditorFileSystem? _editorFileSystem;
    private bool _autoBuildPending;
    private bool _autoBuildCompleted;
    private static bool _regionAssetsWaitLogged;

    private static readonly (string Form, string FileName, string SignatureClip)[] Heroes =
    [
        ("RiftAwakening", "EOTR_Hero_RiftAwakening.fbx", "Technique_RiftBlast"),
        ("WildheartAscension", "EOTR_Hero_WildheartAscension.fbx", "Finisher_Wildheart"),
        ("AstralAscendant", "EOTR_Hero_AstralAscendant.fbx", "Technique_CelestialSpear"),
        ("RiftSovereign", "EOTR_Hero_RiftSovereign.fbx", "Ultimate_VoidImpact")
    ];

    private const string HeroFolder = "res://art/characters/";
    private const string VerdantFolder = "res://art/verdant_reach/";
    private const string VerdantSettlementFolder = "res://art/regions_aaa/verdant_reach/";
    private const string GeneratedCharactersFolder = "res://scenes/generated/characters/";
    private const string GeneratedRegionsFolder = "res://scenes/generated/regions/";
    private const string VerdantSettlementPrefix = "EOTR_VerdantReach_Settlement";

    private static readonly string[] SettlementLodFiles =
    [
        "{0}_Environment_LOD0.fbx",
        "{0}_Environment_LOD1.fbx",
        "{0}_Environment_LOD2.fbx"
    ];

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
        AddLightmapBakeSceneMenuItems();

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
        RemoveLightmapBakeSceneMenuItems();
        _pendingLightmapScenePath = "";
        if (_postImport is not null)
        {
            RemoveScenePostImportPlugin(_postImport);
            _postImport = null;
        }
        _editorFileSystem = null;
    }

    public override void _Process(double delta)
    {
        if (!string.IsNullOrWhiteSpace(_pendingLightmapScenePath))
        {
            SelectPendingLightmapNode();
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
        if (_editorFileSystem is not null)
            _editorFileSystem.Scan();
        SetProcess(false);
    }

    private static readonly (string RegionLabel, string ScenePath)[] LightmapBakeScenes =
    [
        ("Verdant Reach", VerdantBakeScenePath),
        ("Ember Scar", "res://scenes/generated/regions/EOTR_EmberScar_AAA_Art.tscn"),
        ("Frostveil", "res://scenes/generated/regions/EOTR_Frostveil_AAA_Art.tscn"),
        ("Drowned Mire", "res://scenes/generated/regions/EOTR_DrownedMire_AAA_Art.tscn"),
        ("Hollow Citadel", "res://scenes/generated/regions/EOTR_HollowCitadel_AAA_Art.tscn")
    ];

    private void AddLightmapBakeSceneMenuItems()
    {
        foreach ((string regionLabel, string scenePath) in LightmapBakeScenes)
        {
            string menuItem = BakeMenuPrefix + regionLabel;
            AddToolMenuItem(menuItem,
                Callable.From(() => OpenLightmapBakeScene(scenePath, regionLabel)));
        }
    }

    private void RemoveLightmapBakeSceneMenuItems()
    {
        foreach ((string regionLabel, _) in LightmapBakeScenes)
            RemoveToolMenuItem(BakeMenuPrefix + regionLabel);
    }

    private void OpenLightmapBakeScene(string scenePath, string regionLabel)
    {
        if (!GodotFileAccess.FileExists(scenePath))
        {
            GD.PushError(
                $"[EOTR][LIGHTMAP_ASSISTANT] Generated bake scene for {regionLabel} is missing. " +
                "Run EOTR/Art/Validate Original Assets and Build Derived Scenes first.");
            return;
        }

        _pendingLightmapScenePath = scenePath;
        EditorInterface.Singleton.OpenSceneFromPath(scenePath);
        SetProcess(true);
        GD.Print(
            $"[EOTR][LIGHTMAP_ASSISTANT] Opening {regionLabel}. " +
            "The plugin will select SettlementLightmapGI when the scene finishes loading.");
    }

    private void SelectPendingLightmapNode()
    {
        Node? root = EditorInterface.Singleton.GetEditedSceneRoot();
        if (root is null ||
            !string.Equals(root.SceneFilePath, _pendingLightmapScenePath, StringComparison.Ordinal))
            return;

        LightmapGI? lightmap = FindDescendants<LightmapGI>(root)
            .FirstOrDefault(node => node.Name == "SettlementLightmapGI");
        if (lightmap is null)
        {
            GD.PushError(
                $"[EOTR][LIGHTMAP_ASSISTANT] '{_pendingLightmapScenePath}' has no SettlementLightmapGI node.");
            _pendingLightmapScenePath = "";
            SetProcess(false);
            return;
        }

        EditorInterface.Singleton.EditNode(lightmap);
        int staticMeshes = FindDescendants<MeshInstance3D>(root)
            .Count(mesh => mesh.HasMeta("eotr_lightmap_static_candidate") &&
                mesh.Mesh is not null && HasValidLightmapUv2(mesh.Mesh));
        int staticLights = FindDescendants<Light3D>(root)
            .Count(light => light.Get("light_bake_mode").AsInt32() == 1);
        int reflectionProbes = FindDescendants<ReflectionProbe>(root)
            .Count(probe => probe.HasMeta("eotr_settlement_building_id"));
        int bakedUsers = lightmap.LightData?.GetUserCount() ?? 0;
        string status = lightmap.HasMeta("eotr_lightmap_bake_status")
            ? lightmap.GetMeta("eotr_lightmap_bake_status").AsString()
            : "status-missing";

        GD.Print(
            $"[EOTR][LIGHTMAP_ASSISTANT] selected={lightmap.GetPath()}; " +
            $"uv2StaticMeshes={staticMeshes}; staticLights={staticLights}; " +
            $"reflectionProbes={reflectionProbes}; bakedUsers={bakedUsers}; status={status}.");
        GD.Print(
            "[EOTR][LIGHTMAP_ASSISTANT] Select Bake Lightmaps in the 3D editor toolbar, " +
            "wait for the bake to finish, then save the scene. This helper does not fabricate or " +
            "invoke private editor bake APIs.");

        _pendingLightmapScenePath = "";
        SetProcess(false);
    }

    private static bool AllOriginalSourcesImported()
    {
        // The first editor scan may finish before the font importer has registered
        // the TTF loader. Do not call GD.Load<FontFile> until the resource is visible.
        if (!ResourceLoader.Exists(ArabicFontPath, "FontFile"))
        {
            if (!_arabicFontWaitLogged)
            {
                GD.Print("[EOTR][UI] Waiting for the embedded Noto Sans Arabic font import.");
                _arabicFontWaitLogged = true;
            }
            return false;
        }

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

        if (!SettlementLodFiles.Select(fileName =>
                string.Format(fileName, VerdantSettlementPrefix))
            .Append(VerdantSettlementPrefix + "_TerrainCollision.fbx")
            .All(fileName =>
                GodotFileAccess.FileExists(VerdantSettlementFolder + fileName) &&
                ResourceLoader.Exists(VerdantSettlementFolder + fileName, "PackedScene")))
            return false;

        // All five worlds are now release-required: each must contain its
        // original LOD0/1/2 and terrain collision batch before any derived art
        // scenes are generated. Missing source files never silently skip a region.
        foreach (RegionArtSpec region in AdditionalRegions)
        {
            string[] required = RequiredRegionFiles
                .Select(pattern => string.Format(pattern, region.ShortName))
                .ToArray();
            string settlementPrefix = $"EOTR_{region.ShortName}_AAA_Settlement";
            string[] requiredSettlements = SettlementLodFiles
                .Select(pattern => string.Format(pattern, settlementPrefix))
                .Append(settlementPrefix + "_TerrainCollision.fbx")
                .ToArray();

            string[] requiredChunks = (
                from cellY in Enumerable.Range(0, 4)
                from cellX in Enumerable.Range(0, 4)
                select $"EOTR_{region.ShortName}_AAA_Chunk_X{cellX}_Y{cellY}.fbx"
            ).ToArray();
            if (!required.All(fileName =>
                GodotFileAccess.FileExists(region.SourceFolder + fileName) &&
                ResourceLoader.Exists(region.SourceFolder + fileName, "PackedScene")) ||
                !requiredSettlements.All(fileName =>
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
    /// Generates the mobile Theme with the embedded, SIL OFL-licensed Noto Sans
    /// Arabic font. Physical Android shaping and layout acceptance remains a
    /// separate device gate; it does not remove the font from the shipped Theme.
    /// </summary>
    private void GeneratePremiumMobileTheme()
    {
        EnsureFolder("res://ui/themes/");

        if (!ResourceLoader.Exists(ArabicFontPath, "FontFile"))
        {
            GD.PushWarning("[EOTR][UI] Premium theme generation postponed until the embedded Arabic font is imported.");
            return;
        }

        FontFile? arabicFont = GD.Load<FontFile>(ArabicFontPath);
        if (arabicFont is null)
        {
            GD.PushError("[EOTR][UI] Embedded Noto Sans Arabic could not be loaded; " +
                "the premium mobile Theme was not generated.");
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
            string sourcePath = HeroFolder + fileName;
            if (!TryLoadOriginalScene(sourcePath, out PackedScene? source) || source is null)
                continue;

            Node instance = source.Instantiate();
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

            Node? instance = null;
            Node3D? root = null;
            try
            {
                instance = source.Instantiate();
                if (instance is not Node3D originalRoot)
                {
                    GD.PushError(
                        $"Original actor scene '{actor.Id}' must have a Node3D root.");
                    continue;
                }

                if (!ValidateActorInstance(originalRoot, actor))
                    continue;

                // Keep the Blender FBX root as the generated PackedScene root.
                // Wrapping it in a second Node3D preserved a nested scene instance
                // whose rig descendants survived streamed-actor teardown in Godot
                // 4.8. Saving the original rig root directly gives the runtime
                // adapter one real owned subtree to release.
                root = originalRoot;
                root.Name = "OriginalRiggedVisual";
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
                else if (instance is not null && GodotObject.IsInstanceValid(instance))
                    instance.Free();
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
                if (!TryLoadOriginalScene(VerdantFolder + lodFiles[index],
                    out PackedScene? source) || source is null)
                    return false;

                Node? imported = source.Instantiate();
                if (imported is not Node3D lodSource)
                {
                    imported?.Free();
                    GD.PushError("Verdant Reach LOD must import with a Node3D root: " + lodFiles[index]);
                    return false;
                }

                try
                {
                    ApplyLodRange(lodSource, ranges[index].begin, ranges[index].end);
                    if (!AppendFlattenedGeometry(
                        lodSource, root, $"LOD{index}_", ranges[index].begin, ranges[index].end,
                        out int copiedMeshes))
                        return false;

                    AddLodMarker(root, $"LOD{index}_Original");
                    GD.Print($"[EOTR][ART_FLATTEN] Verdant Reach LOD{index}: " +
                        $"copiedGeometry={copiedMeshes}; nestedImportedRoot=False.");
                }
                finally
                {
                    if (GodotObject.IsInstanceValid(lodSource))
                        lodSource.Free();
                }
            }

            if (!AppendSettlementLods(
                root, VerdantSettlementFolder, VerdantSettlementPrefix, "verdant_reach"))
                return false;
            if (!CreateSettlementLightmapRig(root, "verdant_reach"))
                return false;

            if (!TryLoadOriginalScene(
                VerdantFolder + "EOTR_VerdantReach_TerrainCollision.fbx",
                out PackedScene? collisionSource) || collisionSource is null)
                return false;

            Node? importedCollision = collisionSource.Instantiate();
            if (importedCollision is not Node3D collisionRoot)
            {
                importedCollision?.Free();
                GD.PushError("Verdant Reach terrain collision did not import as Node3D.");
                return false;
            }

            int collisionCount;
            try
            {
                collisionCount = CreateOriginalTerrainColliders(
                    collisionRoot, root, "VerdantTerrain");
            }
            finally
            {
                if (GodotObject.IsInstanceValid(collisionRoot))
                    collisionRoot.Free();
            }

            if (collisionCount <= 0)
            {
                GD.PushError("Original Verdant Reach terrain FBX produced no saved collision shapes.");
                return false;
            }

            AddLodMarker(root, "OriginalTerrainCollision");
            if (!AppendSettlementCollision(
                root, VerdantSettlementFolder,
                VerdantSettlementPrefix + "_TerrainCollision.fbx",
                "verdant_reach"))
                return false;

            string destination = GeneratedRegionsFolder + "EOTR_VerdantReach_Art.tscn";
            return SaveDerivedScene(root, destination);
        }
        catch (Exception exception)
        {
            GD.PushError("EOTR could not build the flattened Verdant Reach art scene: " + exception);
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
            // Near-field LOD0 remains split into sixteen streamable scenes.
            // Their source FBX hierarchies are flattened before packing each cell.
            if (!BuildAdditionalRegionChunkScenes(region))
                return false;

            (float begin, float end)[] ranges = [(0, 42), (42, 90), (90, 190)];
            for (int index = 1; index < 3; index++)
            {
                string fileName = string.Format(RequiredRegionFiles[index], region.ShortName);
                if (!TryLoadOriginalScene(region.SourceFolder + fileName,
                    out PackedScene? source) || source is null)
                    return false;

                Node? imported = source.Instantiate();
                if (imported is not Node3D lodSource)
                {
                    imported?.Free();
                    GD.PushError($"{region.Id} LOD{index} source must import with a Node3D root.");
                    return false;
                }

                try
                {
                    ApplyLodRange(lodSource, ranges[index].begin, ranges[index].end);
                    if (!AppendFlattenedGeometry(
                        lodSource, root, $"LOD{index}_", ranges[index].begin, ranges[index].end,
                        out int copiedMeshes))
                        return false;

                    AddLodMarker(root, $"LOD{index}_Original");
                    GD.Print($"[EOTR][ART_FLATTEN] {region.Id} LOD{index}: " +
                        $"copiedGeometry={copiedMeshes}; nestedImportedRoot=False.");
                }
                finally
                {
                    if (GodotObject.IsInstanceValid(lodSource))
                        lodSource.Free();
                }
            }

            string settlementPrefix = $"EOTR_{region.ShortName}_AAA_Settlement";
            if (!AppendSettlementLods(
                root, region.SourceFolder, settlementPrefix, region.Id))
                return false;
            if (!CreateSettlementLightmapRig(root, region.Id))
                return false;

            string collisionFile = string.Format(RequiredRegionFiles[3], region.ShortName);
            if (!TryLoadOriginalScene(region.SourceFolder + collisionFile,
                out PackedScene? collisionSource) || collisionSource is null)
                return false;

            Node? importedCollision = collisionSource.Instantiate();
            if (importedCollision is not Node3D collisionRoot)
            {
                importedCollision?.Free();
                GD.PushError($"{region.Id} terrain collider source must import as Node3D.");
                return false;
            }

            int collisionCount;
            try
            {
                collisionCount = CreateOriginalTerrainColliders(
                    collisionRoot, root, region.ShortName + "Terrain");
            }
            finally
            {
                if (GodotObject.IsInstanceValid(collisionRoot))
                    collisionRoot.Free();
            }

            if (collisionCount <= 0)
            {
                GD.PushError($"{region.Id} produced no original static terrain collision shapes.");
                return false;
            }

            AddLodMarker(root, "OriginalTerrainCollision");
            if (!AppendSettlementCollision(
                root, region.SourceFolder,
                settlementPrefix + "_TerrainCollision.fbx", region.Id))
                return false;

            string destination = GeneratedRegionsFolder + "EOTR_" + region.ShortName + "_AAA_Art.tscn";
            bool saved = SaveDerivedScene(root, destination);
            if (saved)
                GD.Print($"[EOTR][ART] Region '{region.Id}' built flattened 4x4 LOD0 cells, " +
                    $"HLOD1/HLOD2 and {collisionCount} original collider(s).");
            return saved;
        }
        catch (Exception exception)
        {
            GD.PushError($"EOTR could not build flattened region art scene '{region.Id}': {exception}");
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

                Node? imported = source.Instantiate();
                if (imported is not Node3D sourceChunk)
                {
                    imported?.Free();
                    GD.PushError($"Spatial region source '{sourcePath}' did not import as Node3D.");
                    return false;
                }

                var chunk = new Node3D { Name = stem };
                try
                {
                    ApplyLodRange(sourceChunk, 0f, 42f);
                    if (!AppendFlattenedGeometry(
                        sourceChunk, chunk, "LOD0_", 0f, 42f, out int copiedMeshes))
                        return false;

                    if (!SaveDerivedScene(chunk, folder + stem + ".tscn"))
                        return false;

                    GD.Print($"[EOTR][ART_FLATTEN] {region.Id} {stem}: " +
                        $"copiedGeometry={copiedMeshes}; nestedImportedRoot=False.");
                    built++;
                }
                catch (Exception exception)
                {
                    GD.PushError($"Could not generate flattened region chunk '{sourcePath}': {exception}");
                    return false;
                }
                finally
                {
                    if (GodotObject.IsInstanceValid(sourceChunk))
                        sourceChunk.Free();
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

        GD.Print($"[EOTR][ART] Region '{region.Id}' built {built} independently loadable flattened LOD0 cells.");
        return true;
    }

    private bool AppendSettlementLods(
        Node3D destinationRoot,
        string sourceFolder,
        string settlementPrefix,
        string regionId)
    {
        (float begin, float end)[] ranges = [(0f, 42f), (42f, 90f), (90f, 190f)];
        for (int index = 0; index < SettlementLodFiles.Length; index++)
        {
            string fileName = string.Format(SettlementLodFiles[index], settlementPrefix);
            if (!TryLoadOriginalScene(sourceFolder + fileName, out PackedScene? source) ||
                source is null)
                return false;

            Node? imported = source.Instantiate();
            if (imported is not Node3D settlementLod)
            {
                imported?.Free();
                GD.PushError(
                    $"Settlement '{regionId}' LOD{index} must import with a Node3D root.");
                return false;
            }

            try
            {
                ApplyLodRange(settlementLod, ranges[index].Item1, ranges[index].Item2);
                if (!AppendFlattenedGeometry(
                    settlementLod, destinationRoot,
                    $"SettlementLOD{index}_",
                    ranges[index].Item1, ranges[index].Item2,
                    out int copiedMeshes,
                    giMode: index == 0 ? 1 : 0))
                    return false;

                AddLodMarker(destinationRoot, $"SettlementLOD{index}_Original");
                GD.Print(
                    $"[EOTR][SETTLEMENT] {regionId} LOD{index}: " +
                    $"copiedGeometry={copiedMeshes}; no nested imported roots.");
            }
            finally
            {
                if (GodotObject.IsInstanceValid(settlementLod))
                    settlementLod.Free();
            }
        }

        return true;
    }

    private static bool HasValidLightmapUv2(Mesh mesh)
    {
        if (mesh.GetSurfaceCount() <= 0)
            return false;

        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
            if (arrays.Count <= (int)Mesh.ArrayType.TexUV2)
                return false;

            Vector2[] uv2 = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
            if (uv2.Length == 0 || uv2.Any(value =>
                !float.IsFinite(value.X) || !float.IsFinite(value.Y) ||
                value.X < -.001f || value.X > 1.001f ||
                value.Y < -.001f || value.Y > 1.001f))
                return false;
        }

        return true;
    }

    private static bool CreateSettlementLightmapRig(Node3D sceneRoot, string regionId)
    {
        const string manifestPath = "res://art/EOTR_Godot_Settlement_Manifest.json";
        string manifestText = GodotFileAccess.GetFileAsString(manifestPath);
        if (string.IsNullOrWhiteSpace(manifestText))
        {
            GD.PushError("[EOTR][LIGHTMAP] Settlement manifest is missing: " + manifestPath);
            return false;
        }

        try
        {
            using JsonDocument manifest = JsonDocument.Parse(manifestText);
            JsonElement regions = manifest.RootElement.GetProperty("regions");
            JsonElement region = regions.EnumerateArray().FirstOrDefault(item =>
                string.Equals(
                    item.GetProperty("region_id").GetString(),
                    regionId,
                    StringComparison.Ordinal));
            if (region.ValueKind != JsonValueKind.Object)
            {
                GD.PushError("[EOTR][LIGHTMAP] No authored settlement anchors for " + regionId);
                return false;
            }

            MeshInstance3D[] staticSettlementMeshes = FindDescendants<MeshInstance3D>(sceneRoot)
                .Where(mesh => mesh.HasMeta("eotr_lightmap_static_candidate"))
                .ToArray();
            JsonElement assets = manifest.RootElement.GetProperty("assets");
            JsonElement lod0Asset = assets.EnumerateArray().FirstOrDefault(item =>
                string.Equals(item.GetProperty("region").GetString(), regionId, StringComparison.Ordinal) &&
                string.Equals(item.GetProperty("type").GetString(), "settlement-environment", StringComparison.Ordinal) &&
                string.Equals(item.GetProperty("lod").GetString(), "LOD0", StringComparison.Ordinal));
            if (lod0Asset.ValueKind != JsonValueKind.Object ||
                string.IsNullOrWhiteSpace(lod0Asset.GetProperty("sha256").GetString()))
            {
                GD.PushError("[EOTR][LIGHTMAP] No verified LOD0 source fingerprint for " + regionId);
                return false;
            }
            string bakeFingerprintSource =
                regionId + "|" +
                lod0Asset.GetProperty("sha256").GetString() + "|" +
                region.GetProperty("buildings").GetRawText() + "|" +
                "bounces=2;quality=1;directional=false;texel=.85;max=4096;probes=1;denoiser=true;environment=3;lights=15;reflections=5";
            string bakeFingerprint = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(bakeFingerprintSource)));
            if (staticSettlementMeshes.Length == 0 ||
                staticSettlementMeshes.Any(mesh => mesh.Mesh is null || !HasValidLightmapUv2(mesh.Mesh)))
            {
                GD.PushError(
                    $"[EOTR][LIGHTMAP] {regionId} has no static settlement mesh with valid UV2.");
                return false;
            }

            var lightmap = new LightmapGI
            {
                Name = "SettlementLightmapGI"
            };
            // The bake is authored once in the editor. Runtime uses only the
            // serialized LightmapGIData and low-cost probe interpolation.
            lightmap.Set("bounces", 2);
            lightmap.Set("quality", 1);
            lightmap.Set("directional", false);
            lightmap.Set("texel_scale", .85f);
            lightmap.Set("max_texture_size", 4096);
            lightmap.Set("generate_probes_subdiv", 1);
            lightmap.Set("use_denoiser", true);
            lightmap.Set("environment_mode", 3);
            lightmap.Set("environment_custom_color", GetSettlementAmbientColor(regionId));
            lightmap.Set("environment_custom_energy", .62f);
            sceneRoot.AddChild(lightmap);
            lightmap.Owner = sceneRoot;
            lightmap.SetMeta("eotr_lightmap_bake_status", "uv2-ready-not-baked");
            lightmap.SetMeta("eotr_lightmap_static_mesh_count", staticSettlementMeshes.Length);
            lightmap.SetMeta("eotr_lightmap_region_id", regionId);
            lightmap.SetMeta("eotr_lightmap_bake_fingerprint", bakeFingerprint);

            JsonElement buildings = region.GetProperty("buildings");
            int probeCount = 0;
            int staticLightCount = 0;
            foreach (JsonElement building in buildings.EnumerateArray())
            {
                string buildingId = building.GetProperty("id").GetString() ?? "";
                JsonElement position = building.GetProperty("position");
                JsonElement dimensions = building.GetProperty("dimensions");
                float x = position[0].GetSingle();
                float sourceY = position[1].GetSingle();
                float floorY = position[2].GetSingle();
                float width = dimensions[0].GetSingle();
                float depth = dimensions[1].GetSingle();
                float wallHeight = dimensions[2].GetSingle();

                // Blender exports Z-up to Godot Y-up with source Y becoming -Z.
                Vector3 roomCenter = new(x, floorY + wallHeight * .53f, -sourceY);
                var reflection = new ReflectionProbe
                {
                    Name = "SettlementInteriorReflection_" + buildingId,
                    Position = roomCenter,
                    Size = new Vector3(
                        Math.Max(2.8f, width - 1.1f),
                        Math.Max(3.4f, wallHeight + .55f),
                        Math.Max(2.8f, depth - 1.1f)),
                    Intensity = .78f,
                    MaxDistance = Math.Max(width, depth) * 1.8f,
                    UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
                    EnableShadows = false
                };
                reflection.Set("box_projection", true);
                reflection.AddToGroup("world_reflection_probe");
                reflection.SetMeta("eotr_settlement_building_id", buildingId);
                sceneRoot.AddChild(reflection);
                reflection.Owner = sceneRoot;
                probeCount++;

                // Layer three static fixtures per room: a warm ceiling pendant
                // gives the room its key light, while paired low-energy sconces
                // fill the side walls without creating a single harsh light pool.
                // All sources are captured by LightmapGI and cost no dynamic light pass.
                CreateSettlementStaticBakeLight(
                    sceneRoot, regionId, buildingId, "Pendant",
                    roomCenter + Vector3.Up * (wallHeight * .22f),
                    .58f, Math.Max(5.5f, Math.Max(width, depth) * .9f));
                CreateSettlementStaticBakeLight(
                    sceneRoot, regionId, buildingId, "SconceLeft",
                    roomCenter + new Vector3(-width * .34f, wallHeight * .08f, -depth * .10f),
                    .22f, Math.Max(3.5f, width * .68f));
                CreateSettlementStaticBakeLight(
                    sceneRoot, regionId, buildingId, "SconceRight",
                    roomCenter + new Vector3(width * .34f, wallHeight * .08f, -depth * .10f),
                    .22f, Math.Max(3.5f, width * .68f));
                staticLightCount += 3;
            }

            if (probeCount != 5 || staticLightCount != 15)
            {
                GD.PushError(
                    $"[EOTR][LIGHTMAP] {regionId} requires five interior probes and fifteen baked light sources; " +
                    $"probes={probeCount}; staticLights={staticLightCount}.");
                return false;
            }

            GD.Print(
                $"[EOTR][LIGHTMAP] {regionId}: uv2StaticMeshes={staticSettlementMeshes.Length}; " +
                $"LightmapGI configured; staticInteriorLights={staticLightCount}; " +
                $"boxReflectionProbes={probeCount}; editorBakeRequired=True.");
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError("[EOTR][LIGHTMAP] Could not configure settlement lightmap rig: " + exception);
            return false;
        }
    }

    private static void CreateSettlementStaticBakeLight(
        Node3D sceneRoot,
        string regionId,
        string buildingId,
        string fixture,
        Vector3 position,
        float energy,
        float range)
    {
        var light = new OmniLight3D
        {
            Name = "SettlementInteriorBakeLight_" + buildingId + "_" + fixture,
            Position = position,
            LightColor = GetSettlementInteriorLightColor(regionId),
            LightEnergy = energy,
            OmniRange = range,
            ShadowEnabled = true
        };
        light.Set("light_bake_mode", 1); // Light3D.BAKE_STATIC for LightmapGI.
        light.SetMeta("eotr_settlement_static_bake_light", true);
        light.SetMeta("eotr_settlement_building_id", buildingId);
        light.SetMeta("eotr_settlement_fixture", fixture);
        sceneRoot.AddChild(light);
        light.Owner = sceneRoot;
    }

    private static Color GetSettlementAmbientColor(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "ember_scar" => new Color(.28f, .12f, .075f),
            "frostveil" => new Color(.12f, .19f, .32f),
            "drowned_mire" => new Color(.09f, .20f, .18f),
            "hollow_citadel" => new Color(.17f, .105f, .25f),
            _ => new Color(.16f, .24f, .17f)
        };

    private static Color GetSettlementInteriorLightColor(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "ember_scar" => new Color(1f, .48f, .22f),
            "frostveil" => new Color(.62f, .82f, 1f),
            "drowned_mire" => new Color(.55f, .92f, .72f),
            "hollow_citadel" => new Color(.79f, .55f, 1f),
            _ => new Color(1f, .79f, .52f)
        };

    private bool AppendSettlementCollision(
        Node3D destinationRoot,
        string sourceFolder,
        string fileName,
        string regionId)
    {
        if (!TryLoadOriginalScene(
            sourceFolder + fileName, out PackedScene? source) || source is null)
            return false;

        Node? imported = source.Instantiate();
        if (imported is not Node3D collisionRoot)
        {
            imported?.Free();
            GD.PushError(
                $"Settlement '{regionId}' static collider must import with a Node3D root.");
            return false;
        }

        try
        {
            int collisionCount = CreateOriginalTerrainColliders(
                collisionRoot, destinationRoot,
                "Settlement_" + regionId.Replace('.', '_'));
            if (collisionCount <= 0)
            {
                GD.PushError(
                    $"Settlement '{regionId}' did not produce any owned static collision shapes.");
                return false;
            }

            AddLodMarker(destinationRoot, "OriginalSettlementCollision");
            GD.Print(
                $"[EOTR][SETTLEMENT] {regionId}: {collisionCount} static settlement collision shapes.");
            return true;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(collisionRoot))
                collisionRoot.Free();
        }
    }

    private static int CreateOriginalTerrainColliders(
        Node3D sourceRoot,
        Node3D sceneOwner,
        string namePrefix)
    {
        int createdOrPreserved = 0;
        StaticBody3D[] sourceBodies = FindDescendants<StaticBody3D>(sourceRoot)
            .Where(body => FindNearestStaticBodyAncestor(body, sourceRoot) is null)
            .ToArray();

        foreach (StaticBody3D sourceBody in sourceBodies)
        {
            CollisionShape3D[] sourceShapes = FindDescendants<CollisionShape3D>(sourceBody)
                .Where(shape => shape.Shape is not null &&
                    FindNearestStaticBodyAncestor(shape, sourceRoot) == sourceBody)
                .ToArray();
            if (sourceShapes.Length == 0)
                continue;

            var bodyCopy = new StaticBody3D
            {
                Name = $"{namePrefix}_{createdOrPreserved:D4}_{sourceBody.Name}",
                Transform = ComposeSourceTransform(sourceBody, sourceRoot),
                CollisionLayer = sourceBody.CollisionLayer,
                CollisionMask = sourceBody.CollisionMask,
                CollisionPriority = sourceBody.CollisionPriority,
                PhysicsMaterialOverride = sourceBody.PhysicsMaterialOverride
            };
            bodyCopy.SetMeta("eotr_navigation_collision_source", true);
            sceneOwner.AddChild(bodyCopy);

            int copiedShapes = 0;
            foreach (CollisionShape3D sourceShape in sourceShapes)
            {
                var shapeCopy = new CollisionShape3D
                {
                    Name = sourceShape.Name,
                    Shape = sourceShape.Shape,
                    Transform = GetTransformRelativeToRoot(sourceShape, sourceBody),
                    Disabled = sourceShape.Disabled
                };
                bodyCopy.AddChild(shapeCopy);
                copiedShapes++;
            }

            if (copiedShapes == 0)
            {
                bodyCopy.Free();
                continue;
            }

            SetOwnerRecursively(bodyCopy, sceneOwner);
            createdOrPreserved++;
        }

        // Some imported collision batches contain render-mesh collision markers
        // without a serialized StaticBody3D. Recreate only those missing bodies as
        // native scene nodes; existing importer-generated bodies are copied above.
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(sourceRoot).ToArray())
        {
            if (mesh.Mesh is null)
                continue;

            bool hasNestedBody = FindDescendants<StaticBody3D>(mesh).Any();
            bool hasMatchingImportedBody = sourceBodies.Any(body =>
                body.Name.ToString().Equals(mesh.Name + "_StaticCollision", StringComparison.Ordinal));
            if (hasNestedBody || hasMatchingImportedBody)
                continue;

            Shape3D? shapeResource = mesh.Mesh.CreateTrimeshShape();
            if (shapeResource is null)
                continue;

            var body = new StaticBody3D
            {
                Name = $"{namePrefix}_{createdOrPreserved:D4}_{mesh.Name}_StaticBody3D",
                CollisionLayer = 1,
                CollisionMask = 1,
                Transform = ComposeSourceTransform(mesh, sourceRoot)
            };
            var collision = new CollisionShape3D
            {
                Name = "OriginalTerrainTrimesh",
                Shape = shapeResource
            };
            body.AddChild(collision);
            body.SetMeta("eotr_navigation_collision_source", true);
            sceneOwner.AddChild(body);
            SetOwnerRecursively(body, sceneOwner);
            createdOrPreserved++;
        }

        // Preserve collision-quality metadata from the source FBX scene on the
        // generated region root so all existing import acceptance checks remain valid.
        string[] preservedMetadata =
        [
            "eotr_collision_mesh_count",
            "eotr_mire_hut_architecture_collision_components",
            "eotr_region_architecture_collision_components",
            "eotr_region_architecture_collision_minimum",
            "eotr_region_architecture_collision_present",
            "eotr_mire_hut_architecture_collision_present",
            "eotr_import_validation_ok"
        ];
        foreach (string key in preservedMetadata)
        {
            if (sourceRoot.HasMeta(key))
                sceneOwner.SetMeta(key, sourceRoot.GetMeta(key));
        }

        GD.Print($"[EOTR][ART_FLATTEN] Terrain collision copied {createdOrPreserved} " +
            $"native static bodies into '{sceneOwner.Name}'; imported FBX root discarded.");
        return createdOrPreserved;
    }

    private static StaticBody3D? FindNearestStaticBodyAncestor(Node node, Node stopRoot)
    {
        for (Node? parent = node.GetParent();
            parent is not null && parent != stopRoot;
            parent = parent.GetParent())
        {
            if (parent is StaticBody3D body)
                return body;
        }

        return null;
    }

    private static Transform3D ComposeSourceTransform(Node3D node, Node3D sourceRoot) =>
        sourceRoot.Transform * GetTransformRelativeToRoot(node, sourceRoot);

    private static bool AppendFlattenedGeometry(
        Node3D sourceRoot,
        Node3D destinationRoot,
        string namePrefix,
        float lodBegin,
        float lodEnd,
        out int copiedGeometry,
        int giMode = 0)
    {
        copiedGeometry = 0;
        GeometryInstance3D[] sourceGeometry =
            FindDescendants<GeometryInstance3D>(sourceRoot).ToArray();
        if (sourceGeometry.Length == 0)
        {
            GD.PushError($"[EOTR][ART_FLATTEN] '{sourceRoot.Name}' has no GeometryInstance3D nodes.");
            return false;
        }

        foreach (GeometryInstance3D source in sourceGeometry)
        {
            if (source is MeshInstance3D skinnedMesh && skinnedMesh.Skin is not null)
            {
                GD.PushError($"[EOTR][ART_FLATTEN] Static region art unexpectedly contains a skinned mesh '{source.Name}'.");
                return false;
            }

            Node? duplicate = source.Duplicate(0);
            if (duplicate is not GeometryInstance3D copy)
            {
                duplicate?.Free();
                GD.PushError($"[EOTR][ART_FLATTEN] Could not duplicate geometry node '{source.Name}'.");
                return false;
            }

            copy.Name = $"{namePrefix}{copiedGeometry:D4}_{source.Name}";
            copy.Owner = null;
            copy.Transform = ComposeSourceTransform(source, sourceRoot);
            copy.VisibilityRangeBegin = lodBegin;
            copy.VisibilityRangeEnd = lodEnd;
            copy.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled;
            copy.Set("gi_mode", giMode);
            if (giMode == 1)
            {
                if (copy is not MeshInstance3D staticMesh ||
                    staticMesh.Mesh is null ||
                    !HasValidLightmapUv2(staticMesh.Mesh))
                {
                    copy.Free();
                    GD.PushError(
                        $"[EOTR][LIGHTMAP] Static settlement geometry '{source.Name}' has no valid imported UV2 atlas.");
                    return false;
                }
                copy.SetMeta("eotr_lightmap_static_candidate", true);
            }

            destinationRoot.AddChild(copy);
            SetOwnerRecursively(copy, destinationRoot);
            copiedGeometry++;
        }

        GD.Print($"[EOTR][ART_FLATTEN] '{sourceRoot.Name}' -> '{destinationRoot.Name}': " +
            $"geometry={copiedGeometry}; importedParentWrappers=0.");
        return copiedGeometry > 0;
    }

    private static void AddLodMarker(Node3D sceneRoot, string markerName)
    {
        if (sceneRoot.GetNodeOrNull<Node3D>(markerName) is not null)
            return;

        var marker = new Node3D { Name = markerName };
        sceneRoot.AddChild(marker);
        marker.Owner = sceneRoot;
    }

    private static Transform3D GetTransformRelativeToRoot(Node3D node, Node root)
    {
        Transform3D relative = node.Transform;
        Node? parent = node.GetParent();
        while (parent is not null && parent != root)
        {
            if (parent is Node3D parent3D)
                relative = parent3D.Transform * relative;
            parent = parent.GetParent();
        }

        if (parent != root)
            throw new InvalidOperationException(
                $"Terrain collision node '{node.Name}' is not a descendant of the derived scene root.");
        return relative;
    }

    private static bool TryLoadOriginalScene(string path, out PackedScene? packed)
    {
        packed = null;
        if (!ResourceLoader.Exists(path, "PackedScene"))
        {
            GD.PushError("Required original art source is not imported as a PackedScene: " + path);
            return false;
        }

        // Source FBXs are instantiated only to create additive derived scenes.
        // Do not retain imported animation libraries, skins, meshes and PBR
        // material dependencies in the editor's process-wide resource cache.
        packed = ResourceLoader.Load<PackedScene>(
            path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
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

    private static void PreserveMatchingBakedLightmapData(Node3D newRoot, string path)
    {
        LightmapGI? newLightmap = FindDescendants<LightmapGI>(newRoot)
            .FirstOrDefault(node => node.Name == "SettlementLightmapGI");
        if (newLightmap is null || !ResourceLoader.Exists(path, "PackedScene"))
            return;

        Node? previousInstance = null;
        try
        {
            PackedScene? previousScene = ResourceLoader.Load<PackedScene>(
                path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
            previousInstance = previousScene?.Instantiate();
            if (previousInstance is not Node3D previousRoot)
                return;

            LightmapGI? previousLightmap = FindDescendants<LightmapGI>(previousRoot)
                .FirstOrDefault(node => node.Name == "SettlementLightmapGI");
            if (previousLightmap is null || previousLightmap.LightData is null)
                return;

            string previousFingerprint = previousLightmap.HasMeta("eotr_lightmap_bake_fingerprint")
                ? previousLightmap.GetMeta("eotr_lightmap_bake_fingerprint").AsString()
                : "";
            string newFingerprint = newLightmap.HasMeta("eotr_lightmap_bake_fingerprint")
                ? newLightmap.GetMeta("eotr_lightmap_bake_fingerprint").AsString()
                : "";

            if (!string.IsNullOrWhiteSpace(previousFingerprint) &&
                string.Equals(previousFingerprint, newFingerprint, StringComparison.Ordinal) &&
                previousLightmap.LightData.GetUserCount() > 0)
            {
                // Keep the editor-generated resource; never fabricate LightmapGIData.
                newLightmap.LightData = previousLightmap.LightData;
                newLightmap.SetMeta("eotr_lightmap_bake_status", "baked-preserved");
                GD.Print(
                    $"[EOTR][LIGHTMAP] Preserved baked LightmapGIData for '{path}' " +
                    $"with {previousLightmap.LightData.GetUserCount()} static users; source fingerprint unchanged.");
            }
            else
            {
                newLightmap.SetMeta("eotr_lightmap_bake_status", "bake-invalidated");
                GD.PushWarning(
                    $"[EOTR][LIGHTMAP] Existing baked data for '{path}' was not reused because " +
                    "the LOD0 geometry, room layout or bake settings changed. Re-bake this region in the editor.");
            }
        }
        catch (Exception exception)
        {
            newLightmap.SetMeta("eotr_lightmap_bake_status", "uv2-ready-not-baked");
            GD.PushWarning(
                $"[EOTR][LIGHTMAP] Could not inspect previous baked data for '{path}': {exception.Message}");
        }
        finally
        {
            if (previousInstance is not null && GodotObject.IsInstanceValid(previousInstance))
                previousInstance.Free();
        }
    }

    private static bool SaveDerivedScene(Node3D root, string path)
    {
        PreserveMatchingBakedLightmapData(root, path);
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
