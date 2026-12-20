using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Drives time of day and regional atmospheric parameters using the already-imported world.
/// Weather presentation is lighting/fog only until original weather VFX/audio assets are available.
/// </summary>
public partial class WorldAtmosphere : Node
{
    [Export] public float DayLengthSeconds { get; set; } = 900f;
    [Export] public float WeatherChangeInterval { get; set; } = 35f;

    private Godot.Environment? _environment;
    private DirectionalLight3D? _sun;
    private double _weatherClock;
    private Color _nightSky;
    private Color _daySky;
    private ShaderMaterial? _skyMaterial;
    private double _skyUpdateClock;
    private Vector2 _skyWindOffset;
    private float _lastSkyDayFactor = -1f;
    private float _lastSkySunStrength = -1f;
    private Vector3 _lastSkySunDirection = Vector3.Zero;
    private string _lastSkyWeather = "";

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
        ApplyWeatherSkyProfile(force: true);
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

    private void RefreshRegionPalette()
    {
        RegionDefinition region = WorldService.Instance.CurrentRegion;
        _nightSky = region.FogColor.Darkened(.55f);
        _daySky = region.AmbientColor.Darkened(.12f);
        ApplyTimeOfDay();
    }

    private void OnRegionChanged(string _regionId)
    {
        if (!IsActiveRegion) return;
        _weatherClock = 0;
        _lastSkyWeather = "";
        RefreshRegionPalette();
        ApplyWeatherSkyProfile(force: true);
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
                string current = WorldService.Instance.CurrentWeather;
                string[] choices = weather.Where(value => value != current).ToArray();
                if (choices.Length == 0) choices = weather;
                string next = choices[GD.RandRange(0, choices.Length - 1)];
                WorldService.Instance.CurrentWeather = next;
            }
        }

        // Change cloud uniforms at a restrained rate. Sky shader uniform changes
        // invalidate the radiance cubemap; the automatic sky process mode handles
        // the update incrementally rather than forcing a full cubemap rebuild per frame.
        _skyUpdateClock += delta;
        if (_skyUpdateClock >= .5)
        {
            _skyUpdateClock = 0;
            _skyWindOffset = new Vector2(
                (_skyWindOffset.X + .018f) % 100f,
                (_skyWindOffset.Y + .009f) % 100f);
            _skyMaterial?.SetShaderParameter("wind_offset", _skyWindOffset);
            ApplyWeatherSkyProfile();
        }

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

        _environment.BackgroundColor = _nightSky.Lerp(_daySky, daylight);
        float skyDayFactor = Math.Clamp(MathF.Round(daylight * 100f) / 100f, 0f, 1f);
        if (_skyMaterial is not null && Math.Abs(skyDayFactor - _lastSkyDayFactor) >= .009f)
        {
            _lastSkyDayFactor = skyDayFactor;
            _skyMaterial.SetShaderParameter("day_factor", skyDayFactor);
            _skyMaterial.SetShaderParameter("sun_strength", .15f + daylight * .95f);
            _lastSkySunStrength = .15f + daylight * .95f;
        }
        _environment.AmbientLightColor = region.FogColor.Darkened(.2f).Lerp(region.AmbientColor, daylight);
        _environment.AmbientLightEnergy = .16f + daylight * .62f + twilight * .08f;

        float weatherFog = WorldService.Instance.CurrentWeather switch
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
        _environment.FogEnabled = true;
        _environment.FogLightColor = region.FogColor.Darkened(.22f).Lerp(region.FogColor, daylight);
        _environment.FogDensity = region.FogDensity * weatherFog;

        if (_sun is not null)
        {
            _sun.RotationDegrees = new Vector3(-((hour - 6f) / 24f) * 360f, -28f, 0);
            _sun.LightEnergy = .04f + daylight * 1.18f;
            _sun.ShadowEnabled = daylight > .22f && GameState.Instance.ShadowsEnabled;
            if (_skyMaterial is not null)
            {
                Vector3 towardSun = _sun.GlobalBasis.Z.Normalized();
                // Do not invalidate the sky radiance cubemap every rendered frame.
                // The visible sky remains smooth, while the incremental cubemap only
                // receives a new sun direction after a measurable angular change.
                if (_lastSkySunDirection == Vector3.Zero ||
                    _lastSkySunDirection.DistanceTo(towardSun) >= .01f)
                {
                    _lastSkySunDirection = towardSun;
                    _skyMaterial.SetShaderParameter("sun_direction", towardSun);
                }
            }
        }
    }

    private void ApplyWeatherSkyProfile(bool force = false)
    {
        if (_skyMaterial is null)
            return;

        string weather = WorldService.Instance.CurrentWeather;
        if (!force && string.Equals(weather, _lastSkyWeather, StringComparison.Ordinal))
            return;

        _lastSkyWeather = weather;
        (float coverage, float opacity) = weather switch
        {
            "rain" => (.48f, .82f),
            "snow" => (.56f, .74f),
            "blizzard" => (.34f, .96f),
            "volcanic_ash" => (.38f, .92f),
            "rift_storm" => (.32f, .98f),
            "eclipse" => (.44f, .94f),
            "fog" => (.62f, .62f),
            "toxic_mist" => (.56f, .72f),
            "wind" => (.72f, .58f),
            "heat_haze" => (.86f, .34f),
            _ => (.76f, .48f)
        };

        RegionDefinition region = WorldService.Instance.CurrentRegion;
        Color cloudColor = region.FogColor.Lerp(region.AmbientColor, .28f);
        if (weather is "volcanic_ash")
            cloudColor = new Color(.42f, .29f, .25f);
        else if (weather is "blizzard" or "snow")
            cloudColor = new Color(.76f, .84f, .92f);
        else if (weather is "rift_storm" or "eclipse")
            cloudColor = new Color(.25f, .31f, .52f);

        _skyMaterial.SetShaderParameter("cloud_coverage", coverage);
        _skyMaterial.SetShaderParameter("cloud_opacity", opacity);
        _skyMaterial.SetShaderParameter("cloud_tint", new Vector3(cloudColor.R, cloudColor.G, cloudColor.B));
    }

    public override void _ExitTree()
    {
        if (WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance))
            WorldService.Instance.RegionChanged -= OnRegionChanged;
    }
}
