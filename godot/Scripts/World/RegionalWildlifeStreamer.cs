using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using System;
using System.Linq;

/// <summary>
/// Lightweight ambient bird flocks for the five authored biomes.
/// One MultiMesh draw call renders a deterministic V formation. Wings animate in
/// the vertex shader; there are no rigid bodies, navigation agents or per-bird Nodes.
/// </summary>
namespace EchoesOfTheRift.World;

public partial class RegionalWildlifeStreamer : Node3D
{
    private const string BirdShaderPath = "res://shaders/eotr_ambient_bird.gdshader";
    private const float RefreshIntervalSeconds = .12f;
    private const float OrbitRadiusMeters = 18f;

    private PlayerCharacter? _player;
    private MultiMeshInstance3D? _flockInstance;
    private MultiMesh? _flock;
    private ShaderMaterial? _material;
    private Shader? _shader;
    private string _regionId = "";
    private string _qualityPreset = "";
    private string _weatherProfile = "";
    private float _elapsed;
    private float _refreshClock;
    private bool _configured;
    private bool _shuttingDown;

    public string RegionId => _regionId;
    public int ActiveBirdCount => _flock?.InstanceCount ?? 0;
    public string ActiveWeatherProfile => _weatherProfile;
    public bool IsFlockVisible =>
        _flockInstance is not null &&
        GodotObject.IsInstanceValid(_flockInstance) &&
        _flockInstance.Visible;

    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException(
                "Wildlife streamer must be configured before entering the scene tree.");

        _regionId = GameCatalog.NormalizeRegionId(regionId);
        if (!GameCatalog.Regions.Any(region => region.Id == _regionId))
            throw new ArgumentException(
                $"Unknown authored wildlife biome '{regionId}'.", nameof(regionId));
        _configured = true;
    }

    public override void _Ready()
    {
        if (!_configured)
        {
            GD.PushError("[EOTR][WILDLIFE] Refusing to start without an authored region.");
            SetProcess(false);
            return;
        }

        _shader = GD.Load<Shader>(BirdShaderPath);
        if (_shader is null)
        {
            GD.PushError("[EOTR][WILDLIFE] Required mobile bird shader is missing.");
            SetProcess(false);
            return;
        }

        _qualityPreset = MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset);
        if (string.IsNullOrWhiteSpace(_qualityPreset))
            _qualityPreset = "medium";

        BuildFlock(_qualityPreset);
        GameState.Instance.SettingsChanged += OnSettingsChanged;
        AddToGroup("world_wildlife");
        ProcessPriority = 30;
        SetProcess(true);
    }

    public static int GetBirdBudget(string regionId, string preset)
    {
        string quality = MobilePerformanceProfile.NormalizePreset(preset);
        int baseCount = quality switch
        {
            "low" => 3,
            "medium" => 5,
            "high" => 8,
            "ultra" => 11,
            _ => 5
        };

        float biomeScale = GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => 1.15f,
            "frostveil" => 1.0f,
            "drowned_mire" => .95f,
            "ember_scar" => .78f,
            "hollow_citadel" => .68f,
            _ => .85f
        };
        return Math.Clamp((int)MathF.Round(baseCount * biomeScale), 2, 14);
    }

    public static Color GetBiomeBirdColor(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => new Color(.34f, .66f, .43f),
            "ember_scar" => new Color(.30f, .20f, .15f),
            "frostveil" => new Color(.70f, .84f, .91f),
            "drowned_mire" => new Color(.20f, .43f, .29f),
            "hollow_citadel" => new Color(.48f, .38f, .66f),
            _ => new Color(.38f, .60f, .49f)
        };

    private void BuildFlock(string preset)
    {
        if (_flockInstance is not null && GodotObject.IsInstanceValid(_flockInstance))
            _flockInstance.QueueFree();

        _flockInstance = null;
        _flock = null;
        _material = null;

        if (_shader is null)
            return;

        int count = GetBirdBudget(_regionId, preset);
        _material = new ShaderMaterial
        {
            Shader = _shader,
            ResourceName = $"EOTR_{_regionId}_AmbientBirdFlock"
        };
        _material.SetShaderParameter("bird_color", GetBiomeBirdColor(_regionId));
        _material.SetShaderParameter("wing_flap_strength", .17f);
        _material.SetShaderParameter("wing_flap_speed", _regionId == "frostveil" ? 5.8f : 4.8f);
        _material.SetShaderParameter("body_roughness", .82f);
        _material.SetShaderParameter("body_metallic", 0f);

        var flockMesh = BuildBirdMesh();
        _flock = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = flockMesh,
            InstanceCount = count
        };

        var random = new Random(StableSeed(_regionId));
        for (int index = 0; index < count; index++)
        {
            Vector3 formation = GetFormationOffset(index);
            float yaw = ((float)random.NextDouble() - .5f) * .14f;
            float scale = .72f + (float)random.NextDouble() * .44f;
            Basis basis = new Basis(Vector3.Up, yaw).Scaled(Vector3.One * scale);
            _flock.SetInstanceTransform(index, new Transform3D(basis, formation));
            _flock.SetInstanceColor(index, GetInstanceColor(_regionId, index));
            _flock.SetInstanceCustomData(index, new Color(
                (float)random.NextDouble(),
                .82f + (float)random.NextDouble() * .36f,
                (float)random.NextDouble(),
                1f));
        }

        _flockInstance = new MultiMeshInstance3D
        {
            Name = "InstancedAmbientBirdFlock",
            Multimesh = _flock,
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(
                new Vector3(-12f, -3f, -14f),
                new Vector3(24f, 10f, 28f))
        };
        _flockInstance.AddToGroup("world_wildlife", true);
        _flockInstance.SetMeta("eotr_wildlife_region", _regionId);
        _flockInstance.SetMeta("eotr_wildlife_species", GetSpeciesName(_regionId));
        AddChild(_flockInstance);

        GD.Print($"[EOTR][WILDLIFE] {_regionId}: {count} {GetSpeciesName(_regionId)} birds, " +
            $"quality={preset}, one MultiMesh draw call.");
    }

    private void OnSettingsChanged()
    {
        if (_shuttingDown || GameState.Instance is null)
            return;

        string preset = MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset);
        if (string.IsNullOrWhiteSpace(preset))
            preset = "medium";
        if (string.Equals(preset, _qualityPreset, StringComparison.Ordinal))
            return;

        _qualityPreset = preset;
        BuildFlock(preset);
    }

    public override void _Process(double delta)
    {
        if (_shuttingDown || _flockInstance is null ||
            !GodotObject.IsInstanceValid(_flockInstance))
            return;

        if (!IsCommittedRegion())
        {
            _flockInstance.Visible = false;
            return;
        }

        _flockInstance.Visible = true;
        _elapsed += (float)delta;
        _refreshClock += (float)delta;
        if (_refreshClock < RefreshIntervalSeconds)
            return;
        _refreshClock = 0f;

        if (_player is null || !GodotObject.IsInstanceValid(_player) ||
            !_player.IsInsideTree())
            _player = GetTree().GetFirstNodeInGroup("player") as PlayerCharacter;
        if (_player is null || !GodotObject.IsInstanceValid(_player) ||
            !_player.IsInsideTree())
            return;

        _weatherProfile = WorldService.Instance.CurrentWeather;
        Vector3 playerLocal = ToLocal(_player.GlobalPosition);
        float halfExtent = RegionalFoliageStreamer.GetRegionHalfExtent(_regionId);
        float orbit = _elapsed * GetOrbitRate(_weatherProfile);
        float orbitX = MathF.Cos(orbit) * OrbitRadiusMeters;
        float orbitZ = MathF.Sin(orbit) * OrbitRadiusMeters;
        float x = Mathf.Clamp(playerLocal.X + orbitX, -halfExtent + 4f, halfExtent - 4f);
        float z = Mathf.Clamp(playerLocal.Z + orbitZ, -halfExtent + 4f, halfExtent - 4f);
        float ground = RegionalFoliageStreamer.SampleTerrainHeight(_regionId, x, z);
        float altitude = GetFlightAltitude(_weatherProfile);
        float bob = MathF.Sin(_elapsed * .43f) * .85f;

        _flockInstance.Position = new Vector3(x, ground + altitude + bob, z);
        _flockInstance.Rotation = new Vector3(
            0f, orbit + Mathf.Pi + MathF.Sin(_elapsed * .11f) * .12f, 0f);

        if (_material is not null && GodotObject.IsInstanceValid(_material))
            _material.SetShaderParameter("wing_flap_speed", GetWingSpeed(_weatherProfile));
    }

    public override void _ExitTree()
    {
        _shuttingDown = true;
        if (GameState.Instance is not null &&
            GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.SettingsChanged -= OnSettingsChanged;

        _player = null;
        _flock = null;
        _material = null;
        _flockInstance = null;
        _shader = null;
    }

    private bool IsCommittedRegion() =>
        WorldService.Instance is not null &&
        GodotObject.IsInstanceValid(WorldService.Instance) &&
        GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id) == _regionId;

    private static string GetSpeciesName(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => "canopy_swifts",
            "ember_scar" => "ash_kites",
            "frostveil" => "frost_gulls",
            "drowned_mire" => "marsh_herons",
            "hollow_citadel" => "rift_crows",
            _ => "wild_birds"
        };

    private static float GetOrbitRate(string weather) =>
        weather switch
        {
            "blizzard" or "rift_storm" or "volcanic_ash" => .055f,
            "wind" or "rain" => .082f,
            _ => .11f
        };

    private static float GetFlightAltitude(string weather) =>
        weather switch
        {
            "blizzard" => 17f,
            "rift_storm" or "volcanic_ash" => 16f,
            "fog" or "toxic_mist" => 8.5f,
            _ => 12f
        };

    private static float GetWingSpeed(string weather) =>
        weather switch
        {
            "blizzard" or "rift_storm" or "wind" => 6.6f,
            "rain" or "volcanic_ash" => 5.5f,
            _ => 4.8f
        };

    private static Vector3 GetFormationOffset(int index)
    {
        if (index == 0)
            return Vector3.Zero;
        int rank = (index + 1) / 2;
        float side = index % 2 == 1 ? -1f : 1f;
        return new Vector3(side * (.62f + rank * .18f), .08f * (rank % 2), rank * .92f);
    }

    private static Color GetInstanceColor(string regionId, int index)
    {
        Color baseColor = GetBiomeBirdColor(regionId);
        float variation = 1f + ((index % 4) - 1.5f) * .045f;
        return new Color(
            Mathf.Clamp(baseColor.R * variation, 0f, 1f),
            Mathf.Clamp(baseColor.G * variation, 0f, 1f),
            Mathf.Clamp(baseColor.B * variation, 0f, 1f),
            1f);
    }

    private static int StableSeed(string regionId)
    {
        unchecked
        {
            int seed = 0x2D2816;
            foreach (char character in regionId)
                seed = seed * 31 + character;
            return seed;
        }
    }

    private static ArrayMesh BuildBirdMesh()
    {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Vector3 top = new(0f, .075f, -.005f);
        Vector3 bottom = new(0f, -.065f, .015f);
        Vector3 left = new(-.052f, 0f, .005f);
        Vector3 right = new(.052f, 0f, .005f);
        Vector3 front = new(0f, .005f, -.235f);
        Vector3 back = new(0f, 0f, .19f);

        AddBirdTriangle(surface, top, left, front, 0f, 0f);
        AddBirdTriangle(surface, top, front, right, 0f, 0f);
        AddBirdTriangle(surface, top, right, back, 0f, 0f);
        AddBirdTriangle(surface, top, back, left, 0f, 0f);
        AddBirdTriangle(surface, bottom, front, left, 0f, 0f);
        AddBirdTriangle(surface, bottom, right, front, 0f, 0f);
        AddBirdTriangle(surface, bottom, back, right, 0f, 0f);
        AddBirdTriangle(surface, bottom, left, back, 0f, 0f);

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 root = new(side * .045f, .016f, -.015f);
            Vector3 shoulder = new(side * .24f, .026f, -.005f);
            Vector3 tip = new(side * .57f, .018f, -.13f);
            Vector3 rear = new(side * .34f, .014f, .11f);
            AddBirdTriangle(surface, root, shoulder, tip, 1f, side);
            AddBirdTriangle(surface, root, tip, rear, 1f, side);

            Vector3 tailRoot = new(side * .015f, .005f, .13f);
            Vector3 tailTip = new(side * .075f, .006f, .245f);
            AddBirdTriangle(surface, tailRoot, tailTip, back, .12f, side);
        }

        surface.GenerateNormals();
        ArrayMesh mesh = surface.Commit();
        mesh.ResourceName = "EOTR_Original_Procedural_AmbientBird";
        return mesh;
    }

    private static void AddBirdTriangle(
        SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, float wingWeight, float side)
    {
        Vector2 wingData = new(wingWeight, side);
        surface.SetUV2(wingData);
        surface.AddVertex(a);
        surface.SetUV2(wingData);
        surface.AddVertex(b);
        surface.SetUV2(wingData);
        surface.AddVertex(c);
    }
}
