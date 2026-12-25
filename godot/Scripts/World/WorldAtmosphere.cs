using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public readonly record struct WeatherSurfaceState(
    float Wetness,
    float SnowCoverage,
    float AshCoverage,
    float WaterDisturbance);

/// <summary>
/// Drives time of day and regional atmospheric parameters using the already-imported world.
/// Weather presentation is lighting/fog only until original weather VFX/audio assets are available.
/// </summary>
public partial class WorldAtmosphere : Node
{
    [Export] public float DayLengthSeconds { get; set; } = 1200f;
    [Export] public float WeatherChangeInterval { get; set; } = 35f;

    private Godot.Environment? _environment;
    private ShaderMaterial? _skyMaterial;
    private DirectionalLight3D? _sun;
    private double _weatherClock;
    private Color _nightSky;
    private Color _daySky;
    private string _weatherProfile = "";
    private bool _weatherProfileInitialized;
    private float _targetCloudCoverage = .22f;
    private float _smoothedCloudCoverage = .22f;
    private float _targetWeatherFog = 1f;
    private float _smoothedWeatherFog = 1f;
    private float _targetSunVisibility = 1f;
    private float _smoothedSunVisibility = 1f;
    private WeatherSurfaceState _targetSurfaceState = new(.02f, 0f, 0f, .015f);
    private WeatherSurfaceState _smoothedSurfaceState = new(.02f, 0f, 0f, .015f);
    private readonly List<(ShaderMaterial Material, string Family)> _weatherMaterials = [];
    private double _weatherMaterialRescanRemaining;
    private double _weatherMaterialUpdateRemaining;
    private bool _weatherMaterialsCached;
    private bool _weatherSurfaceInitialized;
    private const float WeatherTransitionResponse = 1.2f;

    public override void _Ready()
    {
        // A destination region is instantiated beside the old region before it is
        // committed. Resolve lighting only inside this WorldBuilder, never globally,
        // or the candidate could bind to the previous region's environment.
        Node? regionRoot = GetParent();
        if (regionRoot is not null)
        {
            foreach (Node child in regionRoot.GetChildren())
            {
                if (_environment is null && child is WorldEnvironment worldEnvironment)
                    _environment = worldEnvironment.Environment;
                if (_sun is null && child is DirectionalLight3D sun &&
                    sun.IsInGroup("world_sun"))
                    _sun = sun;
            }
        }

        _skyMaterial = _environment?.Sky?.SkyMaterial as ShaderMaterial;
        WorldService.Instance.RegionChanged += OnRegionChanged;
        RefreshRegionPalette();
    }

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

    /// <summary>Unity WorldAtmosphereController.Configure equivalent.</summary>
    public void Configure(
        DirectionalLight3D? directionalLight,
        RegionDefinition region,
        float dayDurationSeconds = 1200f)
    {
        if (directionalLight is not null && GodotObject.IsInstanceValid(directionalLight))
            _sun = directionalLight;
        DayLengthSeconds = float.IsFinite(dayDurationSeconds)
            ? Math.Max(60f, dayDurationSeconds)
            : 1200f;
        ApplyRegion(region);
    }

    /// <summary>Unity WorldAtmosphereController.ApplyRegion equivalent.</summary>
    public void ApplyRegion(RegionDefinition? region)
    {
        if (region is null)
            return;

        _nightSky = region.FogColor.Darkened(.55f);
        _daySky = region.AmbientColor.Darkened(.12f);
        _skyMaterial?.SetShaderParameter("day_zenith_color", _daySky.Lightened(.18f));
        _skyMaterial?.SetShaderParameter("day_horizon_color", region.AmbientColor.Lightened(.12f));
        _skyMaterial?.SetShaderParameter("night_zenith_color", _nightSky.Darkened(.38f));
        _skyMaterial?.SetShaderParameter("night_horizon_color", _nightSky.Lightened(.08f));
        _skyMaterial?.SetShaderParameter("twilight_color", region.FogColor.Lightened(.34f));
        _skyMaterial?.SetShaderParameter("sky_time_phase", region.Id.Sum(character => character) * .013f);
        if (WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance))
            SetWeatherTargets(WorldService.Instance.CurrentWeather, snap: true);
        ApplyTimeOfDay();
    }

    /// <summary>Unity normalized 0..1 time-of-day API, backed by the persistent 24-hour world clock.</summary>
    public void SetTimeOfDay(float normalizedTime)
    {
        if (!float.IsFinite(normalizedTime) ||
            WorldService.Instance is null ||
            !GodotObject.IsInstanceValid(WorldService.Instance))
            return;

        WorldService.Instance.WorldTimeHours = (normalizedTime - MathF.Floor(normalizedTime)) * 24f;
        ApplyTimeOfDay();
        SaveService.Instance.RequestAutosave();
    }

    /// <summary>Unity WorldAtmosphereController.SetWeather equivalent.</summary>
    public bool SetWeather(string weatherId)
    {
        if (!IsActiveRegion)
            return false;
        return WorldService.Instance.SetWeather(weatherId);
    }

    /// <summary>
    /// Mobile counterpart to Unity ConfigureWeatherParticles. Godot uses one
    /// bounded GPUParticles3D weather controller instead of dozens of authored
    /// PC-oriented ParticleSystem bindings.
    /// </summary>
    public void ConfigureWeatherParticles(RegionalWeatherFx? weatherFx)
    {
        if (weatherFx is null || !GodotObject.IsInstanceValid(weatherFx))
            return;
        weatherFx.ApplyWeatherProfile(IsActiveRegion
            ? WorldService.Instance.CurrentWeather
            : "clear");
    }

    private void RefreshRegionPalette() =>
        ApplyRegion(WorldService.Instance.CurrentRegion);

    private void OnRegionChanged(string _regionId)
    {
        if (!IsActiveRegion) return;
        _weatherClock = 0;
        RefreshRegionPalette();
    }

    public override void _Process(double delta)
    {
        // A candidate WorldBuilder is prepared alongside the active region.
        // Only the region committed by WorldService may advance global time/weather.
        if (!IsActiveRegion) return;

        if (DayLengthSeconds > 0)
        {
            WorldService.Instance.WorldTimeHours =
                (WorldService.Instance.WorldTimeHours + (float)delta * 24f / DayLengthSeconds) % 24f;
        }

        _weatherClock += delta;
        if (_weatherClock >= Math.Max(5f, WeatherChangeInterval))
        {
            _weatherClock = 0;
            string[] weather = WorldService.Instance.CurrentRegion.Weather;
            if (weather.Length > 1)
            {
                string next = weather[GD.RandRange(0, weather.Length - 1)];
                WorldService.Instance.SetWeather(next);
            }
        }

        UpdateWeatherTransition((float)delta);
        UpdateWeatherMaterialSurfaces(delta);
        ApplyTimeOfDay();
    }

    private void ApplyTimeOfDay()
    {
        if (_environment is null) return;
        RegionDefinition region = WorldService.Instance.CurrentRegion;
        float hour = WorldService.Instance.WorldTimeHours;
        float phase = (hour - 6f) / 24f * Mathf.Tau;
        float daylight = Math.Clamp(Mathf.Sin(phase) * 1.45f + .25f, .04f, 1f);
        float twilight = 1f - Math.Clamp(Math.Abs(hour - 6f) / 2f, 0f, 1f);
        twilight = Math.Max(twilight, 1f - Math.Clamp(Math.Abs(hour - 18f) / 2f, 0f, 1f));

        RegionalLightingProfile lighting = RegionalLightingCatalog.Get(region.Id);
        _environment.BackgroundColor = _nightSky.Lerp(_daySky, daylight);
        Color ambientAtDay = region.FogColor.Darkened(.2f).Lerp(region.AmbientColor, daylight);
        _environment.AmbientLightColor = lighting.NightAmbientColor.Lerp(ambientAtDay, daylight);

        _skyMaterial?.SetShaderParameter("daylight", daylight);
        _skyMaterial?.SetShaderParameter("twilight", twilight);
        _skyMaterial?.SetShaderParameter("cloud_coverage", _smoothedCloudCoverage);
        _skyMaterial?.SetShaderParameter("cloud_opacity", .48f + _smoothedCloudCoverage * .40f);
        _skyMaterial?.SetShaderParameter("star_intensity", (1f - daylight) * (1f - twilight * .6f));
        _skyMaterial?.SetShaderParameter("atmosphere_haze", Math.Clamp(region.FogDensity * 32f, .12f, .82f));
        _environment.AmbientLightEnergy = .16f + daylight * .62f + twilight * .08f;

        _environment.FogEnabled = true;
        _environment.FogLightColor = region.FogColor.Darkened(.22f).Lerp(region.FogColor, daylight);
        _environment.FogDensity = region.FogDensity * _smoothedWeatherFog;

        if (_sun is not null)
        {
            _sun.RotationDegrees = new Vector3(-((hour - 6f) / 24f) * 360f, -28f, 0);
            _skyMaterial?.SetShaderParameter("sun_direction", -_sun.GlobalBasis.Z.Normalized());
            _sun.LightColor = RegionalLightingCatalog.ResolveSunColor(region.Id, daylight, twilight);
            _sun.LightEnergy =
                (.04f + daylight * 1.18f) * lighting.SunEnergyMultiplier * _smoothedSunVisibility;
            _sun.ShadowEnabled = daylight > .22f && _smoothedSunVisibility > .34f;
        }
    }


    public static float GetTargetCloudCoverage(string weatherId) =>
        NormalizeWeatherId(weatherId) switch
        {
            "clear" => .22f,
            "wind" => .34f,
            "heat_haze" => .28f,
            "rain" => .76f,
            "snow" => .68f,
            "blizzard" => .92f,
            "fog" or "toxic_mist" => .86f,
            "volcanic_ash" => .88f,
            "rift_storm" or "eclipse" => .96f,
            _ => .38f
        };

    public static float GetTargetWeatherFogMultiplier(string weatherId) =>
        NormalizeWeatherId(weatherId) switch
        {
            "fog" => 1.85f,
            "rift_storm" => 1.6f,
            "volcanic_ash" => 1.55f,
            "blizzard" => 1.75f,
            "toxic_mist" => 1.65f,
            "eclipse" => 1.55f,
            "heat_haze" => 1.22f,
            "rain" => 1.10f,
            "snow" => 1.18f,
            _ => 1f
        };

    /// <summary>Maps a live weather profile to bounded per-surface visual response.</summary>
    public static WeatherSurfaceState ResolveWeatherSurfaceState(
        string weatherId, string regionId = "")
    {
        string region = GameCatalog.NormalizeRegionId(regionId);
        bool frostRegion = region == "frostveil";
        bool emberRegion = region == "ember_scar";
        return NormalizeWeatherId(weatherId) switch
        {
            "clear" => new(.02f, 0f, 0f, .015f),
            "wind" => new(.055f, 0f, 0f, .18f),
            "heat_haze" => new(.07f, 0f, 0f, .12f),
            "rain" => new(.94f, 0f, 0f, .62f),
            "snow" => new(.26f, frostRegion ? .62f : .06f, 0f, .24f),
            "blizzard" => new(.42f, frostRegion ? .94f : .12f, 0f, .86f),
            "fog" => new(.26f, 0f, 0f, .08f),
            "toxic_mist" => new(.38f, 0f, .12f, .12f),
            "volcanic_ash" => new(.08f, 0f, emberRegion ? .86f : .14f, .32f),
            "rift_storm" => new(.78f, .08f, .10f, 1f),
            "eclipse" => new(.10f, 0f, 0f, .06f),
            _ => new(.04f, 0f, 0f, .04f)
        };
    }

    public static WeatherSurfaceState SmoothWeatherSurfaceState(
        WeatherSurfaceState current,
        WeatherSurfaceState target,
        float delta) =>
        new(
            SmoothWeatherParameter(current.Wetness, target.Wetness, delta),
            SmoothWeatherParameter(current.SnowCoverage, target.SnowCoverage, delta),
            SmoothWeatherParameter(current.AshCoverage, target.AshCoverage, delta),
            SmoothWeatherParameter(current.WaterDisturbance, target.WaterDisturbance, delta));

    /// <summary>
    /// Frame-rate-independent easing for weather and surface response. Delta is
    /// bounded so an Android resume hitch cannot pop the complete transition.
    /// </summary>
    public static float SmoothWeatherParameter(
        float current, float target, float delta, float response = WeatherTransitionResponse)
    {
        if (!float.IsFinite(target))
            return float.IsFinite(current) ? current : 0f;
        if (!float.IsFinite(current))
            current = target;

        float safeDelta = Mathf.Clamp(float.IsFinite(delta) ? delta : 0f, 0f, .25f);
        float safeResponse = Mathf.Clamp(
            float.IsFinite(response) ? response : WeatherTransitionResponse,
            .1f, 8f);
        float blend = 1f - MathF.Exp(-safeResponse * safeDelta);
        return Mathf.Lerp(current, target, blend);
    }

    private static string NormalizeWeatherId(string weatherId) =>
        (weatherId ?? "").Trim().ToLowerInvariant();

    private void SetWeatherTargets(string weatherId, bool snap)
    {
        string normalized = NormalizeWeatherId(weatherId);
        if (string.IsNullOrEmpty(normalized))
            normalized = "clear";

        if (string.Equals(_weatherProfile, normalized, StringComparison.Ordinal) &&
            _weatherProfileInitialized)
            return;

        _weatherProfile = normalized;
        _targetCloudCoverage = GetTargetCloudCoverage(normalized);
        _targetWeatherFog = GetTargetWeatherFogMultiplier(normalized);
        _targetSunVisibility = RegionalLightingCatalog.GetWeatherSunVisibility(normalized);
        _targetSurfaceState = ResolveWeatherSurfaceState(
            normalized, WorldService.Instance.CurrentRegion.Id);

        if (snap || !_weatherProfileInitialized)
        {
            _smoothedCloudCoverage = _targetCloudCoverage;
            _smoothedWeatherFog = _targetWeatherFog;
            _smoothedSunVisibility = _targetSunVisibility;
            _smoothedSurfaceState = _targetSurfaceState;
        }
        _weatherSurfaceInitialized = true;
        _weatherProfileInitialized = true;
    }

    private void UpdateWeatherTransition(float delta)
    {
        string weather = WorldService.Instance.CurrentWeather;
        if (!_weatherProfileInitialized ||
            !string.Equals(_weatherProfile, NormalizeWeatherId(weather), StringComparison.Ordinal))
            SetWeatherTargets(weather, snap: !_weatherProfileInitialized);

        _smoothedCloudCoverage = SmoothWeatherParameter(
            _smoothedCloudCoverage, _targetCloudCoverage, delta);
        _smoothedWeatherFog = SmoothWeatherParameter(
            _smoothedWeatherFog, _targetWeatherFog, delta);
        _smoothedSunVisibility = SmoothWeatherParameter(
            _smoothedSunVisibility, _targetSunVisibility, delta);
        _smoothedSurfaceState = SmoothWeatherSurfaceState(
            _smoothedSurfaceState, _targetSurfaceState, delta);
    }

    private void UpdateWeatherMaterialSurfaces(double delta)
    {
        if (!IsActiveRegion || GetParent() is not WorldBuilder builder ||
            !builder.EnvironmentReady || !_weatherSurfaceInitialized)
            return;

        _weatherMaterialRescanRemaining -= delta;
        if (!_weatherMaterialsCached || _weatherMaterialRescanRemaining <= 0d)
        {
            CacheWeatherMaterials(builder);
            _weatherMaterialRescanRemaining = 1.25d;
        }

        if (_weatherMaterials.Count == 0)
            return;

        _weatherMaterialUpdateRemaining -= delta;
        if (_weatherMaterialUpdateRemaining > 0d)
            return;

        _weatherMaterialUpdateRemaining = .14d;
        WeatherSurfaceState state = _smoothedSurfaceState;
        foreach ((ShaderMaterial material, string family) in _weatherMaterials)
        {
            if (!GodotObject.IsInstanceValid(material))
                continue;

            if (family == "water")
            {
                material.SetShaderParameter("weather_disturbance", state.WaterDisturbance);
                continue;
            }

            material.SetShaderParameter("weather_wetness", state.Wetness);
            material.SetShaderParameter("weather_snow_coverage", state.SnowCoverage);
            material.SetShaderParameter("weather_ash_coverage", state.AshCoverage);
        }
    }

    private static string ResolveWeatherMaterialFamily(ShaderMaterial material)
    {
        string shaderPath = material.Shader?.ResourcePath ?? "";
        string resourceName = material.ResourceName ?? "";
        string identity = shaderPath + " " + resourceName;

        if (identity.Contains("eotr_water.gdshader", StringComparison.OrdinalIgnoreCase) ||
            identity.Contains("EOTR_River_MobileWater", StringComparison.Ordinal))
            return "water";
        if (identity.Contains("eotr_biome_terrain_mobile.gdshader", StringComparison.OrdinalIgnoreCase) ||
            identity.Contains("EOTR_BiomeTerrain_PBR_", StringComparison.Ordinal))
            return "terrain";
        if (identity.Contains("eotr_foliage_wind.gdshader", StringComparison.OrdinalIgnoreCase) ||
            identity.Contains("EOTR_WindFoliage", StringComparison.Ordinal))
            return "foliage";
        if (identity.Contains("eotr_triplanar_pbr.gdshader", StringComparison.OrdinalIgnoreCase) ||
            identity.Contains("EOTR_PBR_", StringComparison.Ordinal))
            return "pbr";
        return "";
    }

    private void CacheWeatherMaterials(WorldBuilder builder)
    {
        _weatherMaterials.Clear();
        var seen = new HashSet<ulong>();
        int terrainCount = 0;
        int pbrCount = 0;
        int foliageCount = 0;
        int waterCount = 0;

        // Persistent node groups are an optional diagnostic. Imported PackedScenes
        // and streamed region chunks can lose editor-only group membership, so
        // classify the actual ShaderMaterial resource instead of relying on groups.
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(builder))
        {
            if (mesh.Mesh is null)
                continue;

            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                Material? source = mesh.GetSurfaceOverrideMaterial(surface) ??
                    mesh.Mesh.SurfaceGetMaterial(surface);
                if (source is not ShaderMaterial material ||
                    !GodotObject.IsInstanceValid(material))
                    continue;

                string family = ResolveWeatherMaterialFamily(material);
                if (string.IsNullOrEmpty(family) || !seen.Add(material.GetInstanceId()))
                    continue;

                _weatherMaterials.Add((material, family));
                switch (family)
                {
                    case "terrain": terrainCount++; break;
                    case "pbr": pbrCount++; break;
                    case "foliage": foliageCount++; break;
                    case "water": waterCount++; break;
                }
            }
        }

        _weatherMaterialsCached = true;
        GD.Print($"[EOTR][WEATHER_SURFACES] {builder.ActiveRegionId}: " +
            $"total={_weatherMaterials.Count}, terrain={terrainCount}, pbr={pbrCount}, " +
            $"foliage={foliageCount}, water={waterCount} materials bound to live weather.");
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;
        foreach (Node child in root.GetChildren())
            foreach (T nested in FindDescendants<T>(child))
                yield return nested;
    }

    public override void _ExitTree()
    {
        if (WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance))
            WorldService.Instance.RegionChanged -= OnRegionChanged;
        _weatherMaterials.Clear();
        _weatherMaterialsCached = false;
    }
}
