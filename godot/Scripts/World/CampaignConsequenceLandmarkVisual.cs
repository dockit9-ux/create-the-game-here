using Godot;

namespace EchoesOfTheRift.World;

/// <summary>
/// Subtle motion for persistent regional story landmarks. It animates only
/// lightweight mesh transforms and one shadow-free OmniLight3D, keeping the
/// presentation safe for tile-based mobile GPUs.
/// </summary>
public partial class CampaignConsequenceLandmarkVisual : Node3D
{
    private MeshInstance3D? _energyRing;
    private MeshInstance3D? _secondaryRing;
    private OmniLight3D? _accentLight;
    private float _elapsed;
    private float _rotationSpeed = .22f;
    private float _pulseSpeed = 1.4f;
    private float _baseLightEnergy = .78f;

    public void Configure(
        float rotationSpeed = .22f,
        float pulseSpeed = 1.4f,
        float baseLightEnergy = .78f)
    {
        _rotationSpeed = Mathf.Clamp(rotationSpeed, .03f, 1.2f);
        _pulseSpeed = Mathf.Clamp(pulseSpeed, .1f, 4f);
        _baseLightEnergy = Mathf.Clamp(baseLightEnergy, .1f, 2f);
    }

    public override void _Ready()
    {
        _energyRing = GetNodeOrNull<MeshInstance3D>("EnergyRing");
        _secondaryRing = GetNodeOrNull<MeshInstance3D>("SecondaryEnergyRing");
        _accentLight = GetNodeOrNull<OmniLight3D>("StoryAccentLight");
        SetProcess(_energyRing is not null || _secondaryRing is not null || _accentLight is not null);
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_energyRing is not null && GodotObject.IsInstanceValid(_energyRing))
            _energyRing.Rotation = new Vector3(
                Mathf.Pi * .5f,
                _elapsed * _rotationSpeed,
                Mathf.Sin(_elapsed * .35f) * .08f);

        if (_secondaryRing is not null && GodotObject.IsInstanceValid(_secondaryRing))
            _secondaryRing.Rotation = new Vector3(
                Mathf.Pi * .5f + Mathf.Sin(_elapsed * .22f) * .12f,
                -_elapsed * _rotationSpeed * .68f,
                0f);

        if (_accentLight is not null && GodotObject.IsInstanceValid(_accentLight))
            _accentLight.LightEnergy = _baseLightEnergy *
                (.82f + .18f * Mathf.Sin(_elapsed * _pulseSpeed));
    }
}
