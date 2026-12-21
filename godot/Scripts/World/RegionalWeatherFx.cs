using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.World;

/// <summary>
/// Lightweight, region-aware weather particles for Godot's Mobile renderer.
/// These are authored runtime effects layered over the preserved Blender worlds;
/// they never replace environment geometry or source art.
/// </summary>
public partial class RegionalWeatherFx : Node3D
{
    private GpuParticles3D? _precipitation;
    private GpuParticles3D? _secondary;
    private PlayerCharacter? _player;
    private string _activeProfile = "";
    private float _qualityScale = 1f;
    private readonly List<GeometryInstance3D> _foliageInstances = [];
    private readonly List<MeshInstance3D> _heroClothInstances = [];
    private readonly List<MeshInstance3D> _terrainInstances = [];
    private float _foliageScanClock;
    private float _windUpdateClock;
    private float _surfaceResponseClock;
    private float _surfaceWetness;
    private float _targetSurfaceWetness;
    private float _surfaceSnowCoverage;
    private float _targetSurfaceSnowCoverage;

    public string ActiveProfile => _activeProfile;
    public bool HasActiveParticles =>
        (_precipitation?.Emitting ?? false) || (_secondary?.Emitting ?? false);
    public int ActiveParticleBudget =>
        (_precipitation?.Emitting == true ? _precipitation.Amount : 0) +
        (_secondary?.Emitting == true ? _secondary.Amount : 0);

    private bool IsActiveRegion
    {
        get
        {
            if (GetParent() is not WorldBuilder builder ||
                WorldService.Instance is null ||
                !GodotObject.IsInstanceValid(WorldService.Instance))
                return false;

            return GameCatalog.NormalizeRegionId(builder.ActiveRegionId) ==
                GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id);
        }
    }

    public override void _Ready()
    {
        _qualityScale = ResolveQualityScale();
        GameState.Instance.SettingsChanged += OnSettingsChanged;

        _precipitation = CreateSystem("RegionalPrecipitation", 320);
        _secondary = CreateSystem("RegionalAtmosphere", 96);
        AddChild(_precipitation);
        AddChild(_secondary);
        ApplyWeatherProfile(IsActiveRegion ? WorldService.Instance.CurrentWeather : "clear");
        RefreshFoliageMeshes();
    }

    private static float ResolveQualityScale() =>
        MobilePerformanceProfile.NormalizePreset(GameState.Instance.QualityPreset) switch
        {
            "low" => .45f,
            "medium" => .65f,
            "high" => .84f,
            "ultra" => 1f,
            _ => .65f
        };

    private void OnSettingsChanged()
    {
        float newScale = ResolveQualityScale();
        if (Mathf.IsEqualApprox(newScale, _qualityScale))
            return;

        _qualityScale = newScale;
        // Rebuild only this region's bounded weather emitters when the player
        // changes quality. Candidate regions remain clear until committed.
        ApplyWeatherProfile(IsActiveRegion
            ? WorldService.Instance.CurrentWeather
            : "clear");
    }

    public override void _ExitTree()
    {
        if (GameState.Instance is not null && GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.SettingsChanged -= OnSettingsChanged;
    }

    public override void _Process(double delta)
    {
        // Candidate region effects are kept dormant until the loader commits them.
        if (!IsActiveRegion)
        {
            if (_precipitation is not null) _precipitation.Emitting = false;
            if (_secondary is not null) _secondary.Emitting = false;
            return;
        }

        if (_player is null || !GodotObject.IsInstanceValid(_player) || !_player.IsInsideTree())
            _player = GetTree().GetFirstNodeInGroup("player") as PlayerCharacter;

        if (_player is not null && GodotObject.IsInstanceValid(_player) && _player.IsInsideTree())
            GlobalPosition = _player.GlobalPosition + Vector3.Up * 8.0f;

        string weather = WorldService.Instance.CurrentWeather;
        if (!string.Equals(weather, _activeProfile, StringComparison.Ordinal))
            ApplyWeatherProfile(weather);

        _foliageScanClock += (float)delta;
        if (_foliageScanClock >= 2f)
        {
            _foliageScanClock = 0f;
            RefreshFoliageMeshes();
        }

        _windUpdateClock += (float)delta;
        _surfaceResponseClock += (float)delta;
        if (_windUpdateClock >= .15f)
        {
            _windUpdateClock = 0f;
            UpdateFoliageWind();
        }
        if (_surfaceResponseClock >= .15f)
        {
            float responseDelta = _surfaceResponseClock;
            _surfaceResponseClock = 0f;
            UpdateTerrainSurfaceResponse(responseDelta);
        }
    }

    private void RefreshFoliageMeshes()
    {
        _foliageInstances.Clear();
        _heroClothInstances.Clear();
        _terrainInstances.Clear();

        // Hero cloth is global player presentation, not world foliage. It receives
        // the same regional wind vector but never the vegetation player-bend force.
        foreach (Node node in GetTree().GetNodesInGroup("hero_cloth_wind"))
        {
            if (node is MeshInstance3D cloth &&
                GodotObject.IsInstanceValid(cloth) &&
                cloth.IsInsideTree())
                _heroClothInstances.Add(cloth);
        }

        Node? regionRoot = GetParent();
        if (regionRoot is null)
            return;

        foreach (Node node in GetTree().GetNodesInGroup("world_foliage"))
        {
            if (node is GeometryInstance3D geometry &&
                GodotObject.IsInstanceValid(geometry) &&
                geometry.IsInsideTree() &&
                BelongsToRegion(geometry, regionRoot))
                _foliageInstances.Add(geometry);
        }

        foreach (Node node in GetTree().GetNodesInGroup("world_terrain"))
        {
            if (node is MeshInstance3D terrain &&
                GodotObject.IsInstanceValid(terrain) &&
                terrain.IsInsideTree() &&
                BelongsToRegion(terrain, regionRoot))
                _terrainInstances.Add(terrain);
        }
    }

    private static bool BelongsToRegion(Node node, Node regionRoot)
    {
        Node? current = node;
        while (current is not null)
        {
            if (current == regionRoot)
                return true;
            current = current.GetParent();
        }
        return false;
    }

    public static float ComputeCameraFoliageFadeAlpha(
        float cameraDistance, float fadeRadius, float fadeSoftness, float fadeStrength)
    {
        if (!float.IsFinite(cameraDistance) ||
            !float.IsFinite(fadeRadius) ||
            !float.IsFinite(fadeSoftness) ||
            !float.IsFinite(fadeStrength))
            return 1f;

        float safeDistance = Math.Max(0f, cameraDistance);
        float safeRadius = Math.Clamp(fadeRadius, 0f, 4f);
        float safeSoftness = Math.Clamp(fadeSoftness, .05f, 4f);
        float safeStrength = Mathf.Clamp(fadeStrength, 0f, 1f);
        float fade = Mathf.SmoothStep(
            safeRadius, safeRadius + safeSoftness, safeDistance);
        return Mathf.Lerp(1f, fade, safeStrength);
    }

    private void UpdateFoliageWind()
    {
        if (_player is null || !GodotObject.IsInstanceValid(_player) ||
            !_player.IsInsideTree())
            return;

        Camera3D? activeCamera = GetViewport().GetCamera3D();
        Vector3 cameraPosition =
            activeCamera is not null &&
            GodotObject.IsInstanceValid(activeCamera) &&
            activeCamera.IsInsideTree()
                ? activeCamera.GlobalPosition
                : _player.GlobalPosition + Vector3.Up * 1.5f;
        float cameraFadeRadius = Mathf.Lerp(1.05f, 1.55f, _qualityScale);
        float cameraFadeSoftness = .9f;
        float cameraFadeStrength = Mathf.Lerp(.58f, .86f, _qualityScale);

        Vector3 direction = _activeProfile switch
        {
            "wind" => new Vector3(1.0f, 0.0f, .18f),
            "blizzard" => new Vector3(-.72f, 0.0f, .48f),
            "rift_storm" or "eclipse" => new Vector3(-.82f, 0.0f, -.25f),
            "volcanic_ash" => new Vector3(.24f, 0.0f, .97f),
            _ => new Vector3(.82f, 0.0f, .35f)
        };
        direction = direction.Normalized();

        float weatherMultiplier = _activeProfile switch
        {
            "wind" => 1.85f,
            "blizzard" => 1.55f,
            "rift_storm" => 1.70f,
            "eclipse" => 1.35f,
            "rain" => 1.22f,
            "volcanic_ash" => 1.30f,
            "snow" => .72f,
            "fog" or "toxic_mist" => .48f,
            "heat_haze" => .62f,
            _ => .78f
        };
        float windStrength = .055f * _qualityScale * weatherMultiplier;
        float windSpeed = _activeProfile switch
        {
            "wind" or "blizzard" or "rift_storm" => 1.8f,
            "rain" or "volcanic_ash" => 1.35f,
            _ => 1.05f
        };
        float gustStrength = _activeProfile switch
        {
            "wind" or "blizzard" or "rift_storm" => .58f,
            "rain" or "volcanic_ash" => .42f,
            _ => .28f
        };
        float playerBend = _qualityScale < .5f ? .07f : .12f;
        Vector3 playerPosition = _player.GlobalPosition;

        foreach (GeometryInstance3D geometry in _foliageInstances)
        {
            if (!GodotObject.IsInstanceValid(geometry) || !geometry.IsInsideTree())
                continue;

            if (geometry is MultiMeshInstance3D multi)
            {
                ApplyWindParameters(multi.MaterialOverride as ShaderMaterial,
                    direction, windStrength, windSpeed, gustStrength,
                    playerPosition, playerBend, cameraPosition,
                    cameraFadeRadius, cameraFadeSoftness, cameraFadeStrength);
                continue;
            }

            if (geometry is not MeshInstance3D mesh || mesh.Mesh is null)
                continue;

            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                ShaderMaterial? material =
                    mesh.GetSurfaceOverrideMaterial(surface) as ShaderMaterial ??
                    mesh.Mesh.SurfaceGetMaterial(surface) as ShaderMaterial;
                ApplyWindParameters(material, direction, windStrength, windSpeed,
                    gustStrength, playerPosition, playerBend, cameraPosition,
                    cameraFadeRadius, cameraFadeSoftness, cameraFadeStrength);
            }
        }

        foreach (MeshInstance3D cloth in _heroClothInstances)
        {
            if (!GodotObject.IsInstanceValid(cloth) || !cloth.IsInsideTree())
                continue;

            if (cloth.MaterialOverride is ShaderMaterial overrideMaterial)
                ApplyClothWindParameters(overrideMaterial, direction,
                    windStrength, windSpeed, gustStrength);

            if (cloth.Mesh is null)
                continue;
            for (int surface = 0; surface < cloth.Mesh.GetSurfaceCount(); surface++)
            {
                ShaderMaterial? material =
                    cloth.GetSurfaceOverrideMaterial(surface) as ShaderMaterial ??
                    cloth.Mesh.SurfaceGetMaterial(surface) as ShaderMaterial;
                if (material is not null)
                    ApplyClothWindParameters(material, direction,
                        windStrength, windSpeed, gustStrength);
            }
        }
    }

    private static void ApplyClothWindParameters(
        ShaderMaterial material, Vector3 direction, float strength, float speed, float gust)
    {
        material.SetShaderParameter("wind_direction", direction);
        material.SetShaderParameter("wind_strength", strength * .76f);
        material.SetShaderParameter("wind_speed", speed);
        material.SetShaderParameter("wind_frequency", .54f);
        material.SetShaderParameter("gust_strength", gust);
    }

    private static void ApplyWindParameters(
        ShaderMaterial? material, Vector3 direction, float strength, float speed,
        float gust, Vector3 playerPosition, float playerBend,
        Vector3 cameraPosition, float cameraFadeRadius,
        float cameraFadeSoftness, float cameraFadeStrength)
    {
        if (material is null || !GodotObject.IsInstanceValid(material))
            return;

        material.SetShaderParameter("wind_direction", direction);
        material.SetShaderParameter("wind_strength", strength);
        material.SetShaderParameter("wind_speed", speed);
        material.SetShaderParameter("gust_strength", gust);
        material.SetShaderParameter("player_world_position", playerPosition);
        material.SetShaderParameter("player_bend_radius", 2.8f);
        material.SetShaderParameter("player_bend_strength", playerBend);
        material.SetShaderParameter("camera_world_position", cameraPosition);
        material.SetShaderParameter("camera_fade_radius", cameraFadeRadius);
        material.SetShaderParameter("camera_fade_softness", cameraFadeSoftness);
        material.SetShaderParameter("camera_fade_strength", cameraFadeStrength);
    }

    private void ResolveTerrainWeatherTargets(string weather)
    {
        string regionId = GetParent() is WorldBuilder builder
            ? GameCatalog.NormalizeRegionId(builder.ActiveRegionId)
            : "verdant_reach";

        float regionalWetness = regionId switch
        {
            "drowned_mire" => .64f,
            "frostveil" => .16f,
            "ember_scar" => .025f,
            _ => .10f
        };
        float regionalSnow = regionId == "frostveil" ? .70f : 0f;

        (_targetSurfaceWetness, _targetSurfaceSnowCoverage) = weather switch
        {
            "rain" => (Mathf.Max(regionalWetness, .86f), regionalSnow),
            "snow" when regionId == "frostveil" => (.22f, .94f),
            "blizzard" when regionId == "frostveil" => (.28f, 1f),
            "snow" or "blizzard" => (regionalWetness, 0f),
            "volcanic_ash" when regionId == "ember_scar" => (.14f, 0f),
            "volcanic_ash" => (Mathf.Max(regionalWetness, .22f), regionalSnow),
            "fog" or "toxic_mist" => (Mathf.Max(regionalWetness, .42f), regionalSnow),
            "rift_storm" or "eclipse" => (Mathf.Max(regionalWetness, .36f), regionalSnow),
            _ => (regionalWetness, regionalSnow)
        };
    }

    private void UpdateTerrainSurfaceResponse(float delta)
    {
        if (_terrainInstances.Count == 0)
            return;

        float blend = 1f - Mathf.Exp(-4.5f * Math.Max(0f, delta));
        _surfaceWetness = Mathf.Lerp(_surfaceWetness, _targetSurfaceWetness, blend);
        _surfaceSnowCoverage = Mathf.Lerp(
            _surfaceSnowCoverage, _targetSurfaceSnowCoverage, blend);

        foreach (MeshInstance3D terrain in _terrainInstances)
        {
            if (!GodotObject.IsInstanceValid(terrain) ||
                !terrain.IsInsideTree() ||
                terrain.Mesh is null)
                continue;

            for (int surface = 0; surface < terrain.Mesh.GetSurfaceCount(); surface++)
            {
                ShaderMaterial? material =
                    terrain.GetSurfaceOverrideMaterial(surface) as ShaderMaterial ??
                    terrain.Mesh.SurfaceGetMaterial(surface) as ShaderMaterial;
                if (material is null ||
                    !GodotObject.IsInstanceValid(material) ||
                    !material.HasMeta("eotr_terrain_layer_families"))
                    continue;

                material.SetShaderParameter("surface_wetness", _surfaceWetness);
                material.SetShaderParameter("snow_coverage", _surfaceSnowCoverage);
            }
        }
    }

    public void ApplyWeatherProfile(string weather)
    {
        _activeProfile = string.IsNullOrWhiteSpace(weather) ? "clear" : weather;
        ResolveTerrainWeatherTargets(_activeProfile);
        if (_precipitation is null || _secondary is null)
            return;

        _precipitation.Emitting = false;
        _secondary.Emitting = false;

        switch (_activeProfile)
        {
            case "rain":
                Configure(_precipitation, 420, 2.0f,
                    new CapsuleMesh { Radius = .012f, Height = .44f },
                    new Color(.48f, .72f, .92f, .72f),
                    new Vector3(0, -1, 0), 2f, new Vector3(0, -1.5f, 0),
                    17f, 22f, .7f, 1.0f, new Vector3(17f, 8f, 17f));
                break;

            case "snow":
                Configure(_precipitation, 220, 6.0f,
                    new SphereMesh { Radius = .045f, Height = .09f },
                    new Color(.90f, .96f, 1f, .92f),
                    new Vector3(.12f, -1, .04f), 24f, new Vector3(0, -1.25f, 0),
                    .35f, 1.25f, .85f, 1.25f, new Vector3(17f, 8f, 17f));
                break;

            case "blizzard":
                Configure(_precipitation, 420, 4.4f,
                    new SphereMesh { Radius = .038f, Height = .076f },
                    new Color(.88f, .96f, 1f, .96f),
                    new Vector3(.45f, -.75f, .08f), 38f, new Vector3(0, -2.5f, 0),
                    1.4f, 4.2f, .75f, 1.25f, new Vector3(19f, 9f, 19f));
                break;

            case "volcanic_ash":
                Configure(_precipitation, 190, 5.5f,
                    new SphereMesh { Radius = .034f, Height = .068f },
                    new Color(.96f, .42f, .19f, .88f),
                    new Vector3(.22f, .7f, .05f), 32f, new Vector3(0, -.55f, 0),
                    .35f, 1.6f, .8f, 1.35f, new Vector3(18f, 7f, 18f));
                Configure(_secondary, 72, 3.2f,
                    new SphereMesh { Radius = .025f, Height = .05f },
                    new Color(1f, .24f, .055f, .95f),
                    new Vector3(.05f, .6f, 0), 48f, new Vector3(0, -.35f, 0),
                    .2f, .9f, .75f, 1.4f, new Vector3(16f, 5f, 16f), emission: true);
                break;

            case "rift_storm":
            case "eclipse":
                Configure(_precipitation, 145, 4.8f,
                    new SphereMesh { Radius = .028f, Height = .056f },
                    new Color(.30f, .72f, 1f, .9f),
                    new Vector3(.25f, .15f, -.1f), 55f, new Vector3(0, -.15f, 0),
                    .25f, 1.35f, .8f, 1.5f, new Vector3(18f, 7f, 18f), emission: true);
                Configure(_secondary, 125, 3.8f,
                    new SphereMesh { Radius = .042f, Height = .084f },
                    new Color(.70f, .18f, 1f, .96f),
                    new Vector3(0, .12f, 0), 180f, Vector3.Zero,
                    .18f, .85f, .7f, 1.6f, new Vector3(16f, 6f, 16f), emission: true);
                break;

            case "fog":
            case "toxic_mist":
                Configure(_secondary, _activeProfile == "fog" ? 52 : 88, 7f,
                    new SphereMesh { Radius = .22f, Height = .44f },
                    _activeProfile == "fog"
                        ? new Color(.68f, .78f, .82f, .12f)
                        : new Color(.26f, .88f, .42f, .20f),
                    new Vector3(.15f, .05f, .02f), 45f, Vector3.Zero,
                    .05f, .22f, 1.2f, 2.6f, new Vector3(18f, 4f, 18f));
                break;

            case "wind":
                Configure(_secondary, 90, 4.2f,
                    new SphereMesh { Radius = .018f, Height = .036f },
                    new Color(.75f, .88f, .94f, .58f),
                    new Vector3(1f, .08f, .18f), 14f, new Vector3(0, -.08f, 0),
                    1.6f, 3.5f, .65f, 1.1f, new Vector3(18f, 5f, 18f));
                break;

            case "heat_haze":
                Configure(_secondary, 42, 5.8f,
                    new SphereMesh { Radius = .16f, Height = .32f },
                    new Color(1f, .58f, .22f, .08f),
                    new Vector3(0, 1f, 0), 28f, Vector3.Zero,
                    .04f, .18f, 1.0f, 1.7f, new Vector3(16f, 3f, 16f));
                break;

            default:
                // "clear" intentionally emits no particles. Lighting, sky and regional fog
                // remain controlled by WorldAtmosphere.
                break;
        }
    }

    private GpuParticles3D CreateSystem(string nodeName, int amount) => new()
    {
        Name = nodeName,
        Amount = amount,
        Lifetime = 4f,
        LocalCoords = true,
        Emitting = false,
        VisibilityAabb = new Aabb(new Vector3(-24, -16, -24), new Vector3(48, 32, 48)),
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };

    private void Configure(GpuParticles3D system, int amount, float lifetime, Mesh mesh,
        Color color, Vector3 direction, float spread, Vector3 gravity,
        float velocityMin, float velocityMax, float scaleMin, float scaleMax,
        Vector3 emissionExtents, bool emission = false)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = emission,
            Emission = new Color(color.R, color.G, color.B, 1f),
            EmissionEnergyMultiplier = emission ? 1.4f : .35f
        };

        mesh.SurfaceSetMaterial(0, material);
        var process = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = emissionExtents,
            Direction = direction,
            Spread = spread,
            Gravity = gravity,
            InitialVelocityMin = velocityMin,
            InitialVelocityMax = velocityMax,
            ScaleMin = scaleMin,
            ScaleMax = scaleMax,
            Color = color,
            DampingMin = .05f,
            DampingMax = .35f
        };

        system.Emitting = false;
        system.Amount = Math.Max(1, (int)Math.Round(amount * _qualityScale));
        system.Lifetime = lifetime;
        system.DrawPass1 = mesh;
        system.ProcessMaterial = process;
        system.Restart();
        system.Emitting = true;
    }
}
