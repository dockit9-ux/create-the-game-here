using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using EchoesOfTheRift.Core;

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
    private Vector3 _lastPublishedPosition = new(float.NaN, float.NaN, float.NaN);
    private bool _configured;

    public int ManagedMaterialCount => _materials.Length;
    public Vector3 LastPublishedPosition => _lastPublishedPosition;

    public void Configure(IEnumerable<ShaderMaterial> materials, Vector3 initialPlayerPosition)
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

        PublishPlayerPosition(initialPlayerPosition, force: true);
        foreach (ShaderMaterial material in _materials)
            material.SetShaderParameter("player_bend_enabled", 1.0f);

        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (!_configured || _materials.Length == 0 || !GameState.Instance.IsInsideTree())
            return;

        PublishPlayerPosition(GameState.Instance.PlayerPosition);
    }

    public bool PublishPlayerPosition(Vector3 worldPosition, bool force = false)
    {
        if (!_configured || _materials.Length == 0)
            return false;

        if (!force && _lastPublishedPosition.IsFinite() &&
            _lastPublishedPosition.DistanceSquaredTo(worldPosition) < PositionUpdateThresholdSquared)
            return false;

        for (int index = _materials.Length - 1; index >= 0; index--)
        {
            ShaderMaterial material = _materials[index];
            if (!GodotObject.IsInstanceValid(material))
            {
                _materials = _materials.Where(GodotObject.IsInstanceValid).ToArray();
                continue;
            }

            material.SetShaderParameter("player_world_position", worldPosition);
        }

        _lastPublishedPosition = worldPosition;
        return true;
    }
}
