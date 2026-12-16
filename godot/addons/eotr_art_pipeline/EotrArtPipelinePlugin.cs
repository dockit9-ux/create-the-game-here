using Godot;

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
    private const string VerdantFolder = "res://art/verdant_reach/";
    private const string GeneratedCharactersFolder = "res://scenes/generated/characters/";
    private const string GeneratedRegionsFolder = "res://scenes/generated/regions/";

    public override void _EnterTree()
    {
        _postImport = new EotrScenePostImportPlugin();
        AddScenePostImportPlugin(_postImport, firstPriority: true);
        AddToolMenuItem(MenuItem, Callable.From(ValidateAndBuildDerivedScenes));
        AddToolMenuItem(MobileSettingsMenuItem, Callable.From(ValidateMobileProjectSettings));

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

        string[] environmentSources =
        [
            "EOTR_VerdantReach_Environment_LOD0.fbx",
            "EOTR_VerdantReach_Environment_LOD1.fbx",
            "EOTR_VerdantReach_Environment_LOD2.fbx",
            "EOTR_VerdantReach_TerrainCollision.fbx"
        ];

        return environmentSources.All(fileName =>
            ResourceLoader.Exists(VerdantFolder + fileName, "PackedScene"));
    }

    private void ValidateMobileProjectSettings()
    {
        MobileProjectConfigurationValidator.ValidateAndReport();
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
        GD.Print($"[EOTR][ART] Derived scene pipeline finished: " +
            $"{builtHeroes}/{Heroes.Length} hero scenes, Verdant Reach scene={environmentBuilt}.");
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

        GD.Print($"[EOTR][ART] Verdant Reach derived scene contains {createdOrPreserved} original terrain collision shapes.");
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
