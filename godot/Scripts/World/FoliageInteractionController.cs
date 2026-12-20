using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Publishes the current player position to the small set of shared foliage
/// shader materials in the active region. GPU wind remains shader-driven; this
/// controller only updates the proximity-bend uniform when the player moves.
/// </summary>
public partial class FoliageInteractionController : Node
{
    private const float PositionUpdateThresholdSquared = .04f; // 20 cm
    private ShaderMaterial[] _materials = Array.Empty<ShaderMaterial>();
    private float[] _baseWindSpeeds = Array.Empty<float>();
    private float[] _baseWindStrengths = Array.Empty<float>();
    private Vector3[] _baseWindDirections = Array.Empty<Vector3>();
    private Vector3 _lastPublishedPosition = new(float.NaN, float.NaN, float.NaN);
    private bool _configured;
    private string _lastWeatherProfile = "";

    public int ManagedMaterialCount => _materials.Length;
    public Vector3 LastPublishedPosition => _lastPublishedPosition;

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

    public void Configure(
        IEnumerable<ShaderMaterial> materials,
        Vector3 initialPlayerPosition,
        string initialWeather = "clear")
    {
        if (_configured)
            throw new InvalidOperationException("Foliage interaction materials may only be configured once.");

        _materials = materials?
            .Where(material => material is not null && GodotObject.IsInstanceValid(material))
            .Distinct()
            .ToArray() ?? Array.Empty<ShaderMaterial>();

        _configured = true;
        if (_materials.Length == 0)
        {
            SetProcess(false);
            return;
        }

        _baseWindSpeeds = new float[_materials.Length];
        _baseWindStrengths = new float[_materials.Length];
        _baseWindDirections = new Vector3[_materials.Length];
        for (int index = 0; index < _materials.Length; index++)
        {
            ShaderMaterial material = _materials[index];
            _baseWindSpeeds[index] = Math.Max(
                .05f, (float)material.GetShaderParameter("wind_speed").AsDouble());
            _baseWindStrengths[index] = Math.Max(
                0f, (float)material.GetShaderParameter("wind_strength").AsDouble());
            _baseWindDirections[index] = material.GetShaderParameter("wind_direction")
                .AsVector3().Normalized();
        }

        PublishPlayerPosition(initialPlayerPosition, force: true);
        foreach (ShaderMaterial material in _materials)
            material.SetShaderParameter("player_bend_enabled", 1.0f);

        ApplyWeatherProfile(initialWeather);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (!_configured || _materials.Length == 0 ||
            !GameState.Instance.IsInsideTree() || !IsActiveRegion)
            return;

        PublishPlayerPosition(GameState.Instance.PlayerPosition);

        string weather = WorldService.Instance.CurrentWeather;
        if (!string.Equals(weather, _lastWeatherProfile, StringComparison.Ordinal))
            ApplyWeatherProfile(weather);
    }

    public void ApplyWeatherProfile(string weather)
    {
        if (!_configured || _materials.Length == 0)
            return;

        string profile = string.IsNullOrWhiteSpace(weather) ? "clear" : weather;
        if (string.Equals(profile, _lastWeatherProfile, StringComparison.Ordinal))
            return;

        _lastWeatherProfile = profile;
        (float speedMultiplier, float strengthMultiplier, Vector3 directionBias) = profile switch
        {
            "rain" => (1.25f, 1.30f, new Vector3(.22f, 0f, .15f)),
            "snow" => (1.50f, 1.15f, new Vector3(.15f, 0f, .10f)),
            "blizzard" => (2.15f, 2.05f, new Vector3(.52f, 0f, .22f)),
            "volcanic_ash" => (1.85f, 1.70f, new Vector3(.76f, 0f, .12f)),
            "rift_storm" or "eclipse" => (2.35f, 2.15f, new Vector3(.14f, 0f, -.58f)),
            "wind" => (2.20f, 2.30f, new Vector3(1f, 0f, .20f)),
            "fog" or "toxic_mist" => (.48f, .42f, Vector3.Zero),
            "heat_haze" => (.68f, .58f, new Vector3(.10f, 0f, .05f)),
            _ => (1f, 1f, Vector3.Zero)
        };

        for (int index = 0; index < _materials.Length; index++)
        {
            ShaderMaterial material = _materials[index];
            if (!GodotObject.IsInstanceValid(material))
                continue;

            Vector3 blendedDirection = (
                _baseWindDirections[index] * .78f + directionBias * .22f).Normalized();
            if (blendedDirection.LengthSquared() < .0001f)
                blendedDirection = _baseWindDirections[index];

            material.SetShaderParameter("wind_direction", blendedDirection);
            material.SetShaderParameter(
                "wind_speed", Math.Clamp(_baseWindSpeeds[index] * speedMultiplier, .05f, 4.8f));
            material.SetShaderParameter(
                "wind_strength", Math.Clamp(_baseWindStrengths[index] * strengthMultiplier, 0f, .35f));
        }
    }

    public bool PublishPlayerPosition(Vector3 worldPosition, bool force = false)
    {
        if (!_configured || _materials.Length == 0)
            return false;

        if (!force && _lastPublishedPosition.IsFinite() &&
            _lastPublishedPosition.DistanceSquaredTo(worldPosition) < PositionUpdateThresholdSquared)
            return false;

        foreach (ShaderMaterial material in _materials)
        {
            if (GodotObject.IsInstanceValid(material))
                material.SetShaderParameter("player_world_position", worldPosition);
        }

        _lastPublishedPosition = worldPosition;
        return true;
    }
}
