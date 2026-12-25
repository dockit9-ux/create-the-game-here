using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Lightweight, mobile-safe visual treatment for an authored regional exit.
/// The portal frame is separate from the interactable collision, and the
/// animated membrane uses a small unshaded shader with no screen-texture reads.
/// </summary>
public partial class RegionGatePortalVisual : Node3D
{
    private MeshInstance3D? _orbitingRing;
    private float _elapsed;
    private string _destinationRegionId = "ember_scar";

    public void Configure(string destinationRegionId) =>
        _destinationRegionId = GameCatalog.NormalizeRegionId(destinationRegionId ?? "");

    public override void _Ready()
    {
        BuildFrame();
        SetProcess(_orbitingRing is not null);
    }

    public override void _Process(double delta)
    {
        if (_orbitingRing is null || !GodotObject.IsInstanceValid(_orbitingRing))
            return;

        _elapsed += (float)delta;
        _orbitingRing.Rotation = new Vector3(Mathf.Pi * .5f, 0f, _elapsed * .22f);
    }

    private void BuildFrame()
    {
        (Color aura, Color stone) = ResolvePalette(_destinationRegionId);
        var frameMaterial = new StandardMaterial3D
        {
            AlbedoColor = stone,
            Metallic = .48f,
            Roughness = .42f
        };
        var trimMaterial = new StandardMaterial3D
        {
            AlbedoColor = aura.Darkened(.28f),
            Metallic = .72f,
            Roughness = .28f,
            EmissionEnabled = true,
            Emission = aura,
            EmissionEnergyMultiplier = .42f
        };
        var ringMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(aura.R, aura.G, aura.B, .72f),
            EmissionEnabled = true,
            Emission = aura,
            EmissionEnergyMultiplier = 1.65f
        };

        AddBox("Portal_LeftPillar", new Vector3(-1.34f, 1.58f, 0f),
            new Vector3(.38f, 3.16f, .52f), frameMaterial);
        AddBox("Portal_RightPillar", new Vector3(1.34f, 1.58f, 0f),
            new Vector3(.38f, 3.16f, .52f), frameMaterial);
        AddBox("Portal_UpperLintel", new Vector3(0f, 3.22f, 0f),
            new Vector3(3.10f, .42f, .62f), frameMaterial);
        AddBox("Portal_LeftFoot", new Vector3(-1.34f, .18f, 0f),
            new Vector3(.58f, .36f, .76f), trimMaterial);
        AddBox("Portal_RightFoot", new Vector3(1.34f, .18f, 0f),
            new Vector3(.58f, .36f, .76f), trimMaterial);
        AddBox("Portal_CrownInlay", new Vector3(0f, 3.23f, -.34f),
            new Vector3(1.45f, .14f, .08f), trimMaterial);

        var outerRing = new MeshInstance3D
        {
            Name = "Portal_OuterEnergyRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 1.15f,
                OuterRadius = 1.25f,
                RingSegments = 12,
                Rings = 48
            },
            MaterialOverride = ringMaterial,
            Position = new Vector3(0f, 1.72f, -.31f),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f)
        };
        AddChild(outerRing);

        var innerRing = new MeshInstance3D
        {
            Name = "Portal_OrbitingEnergyRing",
            Mesh = new TorusMesh
            {
                InnerRadius = .92f,
                OuterRadius = .965f,
                RingSegments = 10,
                Rings = 40
            },
            MaterialOverride = ringMaterial.Duplicate() as StandardMaterial3D,
            Position = new Vector3(0f, 1.72f, -.34f),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f)
        };
        AddChild(innerRing);
        _orbitingRing = innerRing;

        Shader? portalShader = GD.Load<Shader>(
            "res://shaders/eotr_region_portal_mobile.gdshader");
        if (portalShader is null)
        {
            GD.PushError("[EOTR][PORTAL] Mobile portal shader could not be loaded.");
            return;
        }

        var portalMaterial = new ShaderMaterial
        {
            Shader = portalShader
        };
        portalMaterial.SetShaderParameter(
            "portal_color", new Color(aura.R, aura.G, aura.B, .90f));
        portalMaterial.SetShaderParameter("flow_speed", 1.35f);
        portalMaterial.SetShaderParameter("glow_strength", 1.8f);

        var membrane = new MeshInstance3D
        {
            Name = "Portal_RiftMembrane",
            Mesh = new PlaneMesh { Size = new Vector2(1.95f, 2.70f) },
            MaterialOverride = portalMaterial,
            Position = new Vector3(0f, 1.72f, -.24f),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f)
        };
        AddChild(membrane);

        var crown = new MeshInstance3D
        {
            Name = "Portal_RiftCrown",
            Mesh = new SphereMesh
            {
                Radius = .16f,
                Height = .32f,
                RadialSegments = 12,
                Rings = 6
            },
            MaterialOverride = ringMaterial,
            Position = new Vector3(0f, 3.58f, 0f)
        };
        AddChild(crown);

        AddChild(new OmniLight3D
        {
            Name = "Portal_RiftGlow",
            Position = new Vector3(0f, 1.75f, .1f),
            LightColor = aura,
            LightEnergy = .68f,
            OmniRange = 6.5f,
            ShadowEnabled = false
        });
    }

    private void AddBox(
        string nodeName,
        Vector3 position,
        Vector3 size,
        Material material)
    {
        AddChild(new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = material,
            Position = position
        });
    }

    private static (Color Aura, Color Stone) ResolvePalette(string regionId) =>
        regionId switch
        {
            "ember_scar" => (new Color(1f, .30f, .075f), new Color(.22f, .13f, .105f)),
            "frostveil" => (new Color(.28f, .70f, 1f), new Color(.22f, .32f, .42f)),
            "drowned_mire" => (new Color(.30f, .92f, .62f), new Color(.15f, .25f, .19f)),
            "hollow_citadel" => (new Color(.70f, .30f, 1f), new Color(.20f, .16f, .29f)),
            _ => (new Color(.16f, .78f, .95f), new Color(.16f, .24f, .29f))
        };
}
