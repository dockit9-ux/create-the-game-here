using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Places one real interaction site at every authored cave, dungeon, secret and
/// landmark. Content composition is transactional: a region is rejected rather
/// than silently shipping with missing activities.
/// </summary>
public static class RegionalActivityComposer
{
    public static bool TryCompose(
        Node3D regionRoot,
        RegionDefinition region,
        out int createdCount,
        out string failure)
    {
        createdCount = 0;
        failure = "";

        if (regionRoot is null || !GodotObject.IsInstanceValid(regionRoot) ||
            !regionRoot.IsInsideTree())
        {
            failure = "Regional activities require a live region root.";
            return false;
        }

        if (!RegionalActivityCatalog.Validate(out string[] issues))
        {
            failure = "Regional activity catalogue is incomplete: " + string.Join("; ", issues);
            return false;
        }

        var created = new List<Node>();
        foreach (RegionalActivityDefinition definition in RegionalActivityCatalog.ForRegion(region.Id))
        {
            MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(item =>
                item.Id == definition.LocationId && item.RegionId == region.Id);
            if (location is null)
                return Fail(
                    $"Regional activity '{definition.Id}' has no authored location.",
                    created, out createdCount, out failure);

            var activity = new RegionalWorldActivityInteractable
            {
                Name = "Activity_" + definition.Id.Replace('.', '_'),
                Position = location.MarkerPosition,
                CollisionLayer = WorldInteractionLayers.Interactable,
                CollisionMask = 0
            };
            activity.Configure(definition);
            activity.AddChild(new CollisionShape3D
            {
                Name = "ActivityInteractionRadius",
                Position = Vector3.Up * .95f,
                Shape = new SphereShape3D { Radius = 1.45f }
            });

            regionRoot.AddChild(activity);
            created.Add(activity);
            if (!activity.IsInsideTree() || activity.GetNodeOrNull<CollisionShape3D>(
                    "ActivityInteractionRadius")?.Shape is not SphereShape3D)
                return Fail(
                    $"Regional activity '{definition.Id}' failed to enter the active scene.",
                    created, out createdCount, out failure);
            createdCount++;
        }

        GD.Print(
            $"[EOTR][WORLD_ACTIVITY] Region '{region.Id}' composed {createdCount} " +
            "persistent, wave-based exploration activities.");
        return true;
    }

    private static bool Fail(
        string reason,
        IEnumerable<Node> created,
        out int createdCount,
        out string failure)
    {
        foreach (Node node in created)
            if (GodotObject.IsInstanceValid(node))
                node.QueueFree();

        createdCount = 0;
        failure = reason;
        GD.PushError("[EOTR][WORLD_ACTIVITY] Composition rejected: " + reason);
        return false;
    }
}
