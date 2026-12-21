using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Distinct life periods driven by the shared world clock.
/// Dawn is 05:00-08:00, workday 08:00-17:00,
/// evening 17:00-20:00 and night 20:00-05:00.
/// </summary>
public enum NpcRoutinePeriod
{
    Dawn,
    Day,
    Evening,
    Night
}

/// <summary>
/// Authored offsets from an NPC's home/work anchor. These remain local to the
/// character's settlement footprint rather than sending quest givers across
/// an unverified navigation mesh or through distant combat spaces.
/// </summary>
public sealed record NpcRoutineProfile(
    string NpcId,
    string RoleId,
    float MoveSpeed,
    float TurnSpeedDegrees,
    float PauseAtWaypointSeconds,
    Vector3[] DawnOffsets,
    Vector3[] DayOffsets,
    Vector3[] EveningOffsets,
    Vector3[] NightOffsets);

/// <summary>
/// Each original quest giver has a four-period routine tuned to their role.
/// Movement remains distance-budgeted by AmbientVillagerWanderBehaviour and
/// pauses during dialogue, inactive-region streaming and gameplay pause.
/// </summary>
public static class NpcRoutineCatalog
{
    private static readonly NpcRoutineProfile[] Profiles =
    [
        new("npc.mira", "forest_keeper", .56f, 270f, 1.6f,
            [new(-1.1f, 0, -.4f), new(1.0f, 0, -.5f), new(.1f, 0, 1.0f)],
            [new(-1.8f, 0, -.2f), new(-.3f, 0, 1.8f), new(1.7f, 0, .2f), new(.2f, 0, -1.5f)],
            [new(-.9f, 0, .5f), new(.9f, 0, .5f), new(.2f, 0, -.7f)],
            [new(-.16f, 0, .02f), new(.16f, 0, -.02f)]),
        new("npc.rami", "rift_hunter", .72f, 300f, 1.1f,
            [new(-1.8f, 0, -1.2f), new(1.4f, 0, -1.4f), new(.4f, 0, 1.8f)],
            [new(-2.8f, 0, -1.0f), new(-1.1f, 0, 2.5f), new(2.6f, 0, 1.1f), new(1.2f, 0, -2.4f)],
            [new(-1.3f, 0, .5f), new(1.4f, 0, .3f)],
            [new(-.2f, 0, .02f), new(.2f, 0, -.02f)]),
        new("npc.sahar", "relic_scholar", .42f, 220f, 2.4f,
            [new(-.8f, 0, -.25f), new(.75f, 0, -.25f), new(.6f, 0, .55f)],
            [new(-.95f, 0, -.35f), new(.95f, 0, -.35f), new(.95f, 0, .55f), new(-.95f, 0, .55f)],
            [new(-.8f, 0, .6f), new(.8f, 0, .6f)],
            [new(-.12f, 0, 0), new(.12f, 0, 0)]),
        new("npc.nabil", "cartographer", .48f, 235f, 2.0f,
            [new(-1.2f, 0, -.7f), new(.9f, 0, -.8f), new(.3f, 0, .9f)],
            [new(-1.9f, 0, -.5f), new(-.3f, 0, 1.5f), new(1.8f, 0, .4f), new(.3f, 0, -1.4f)],
            [new(-1.0f, 0, .5f), new(1.0f, 0, .5f)],
            [new(-.14f, 0, .02f), new(.14f, 0, -.02f)]),
        new("npc.ember.marek", "ash_smith", .46f, 225f, 2.1f,
            [new(-.6f, 0, -.35f), new(.7f, 0, -.35f), new(.7f, 0, .5f)],
            [new(-.95f, 0, -.55f), new(.95f, 0, -.55f), new(.95f, 0, .6f), new(-.95f, 0, .6f)],
            [new(-1.1f, 0, .8f), new(1.1f, 0, .8f)],
            [new(-.12f, 0, 0), new(.12f, 0, 0)]),
        new("npc.ember.baran", "potter", .48f, 225f, 2.0f,
            [new(-.9f, 0, -.3f), new(.8f, 0, -.3f), new(.7f, 0, .6f)],
            [new(-1.25f, 0, -.45f), new(-.15f, 0, 1.25f), new(1.2f, 0, .4f), new(.2f, 0, -1.1f)],
            [new(-1.2f, 0, .75f), new(1.2f, 0, .75f)],
            [new(-.13f, 0, .01f), new(.13f, 0, -.01f)]),
        new("npc.frost.eira", "ice_sentinel", .62f, 285f, 1.3f,
            [new(-1.2f, 0, -1.0f), new(1.2f, 0, -1.0f), new(1.0f, 0, 1.2f)],
            [new(-2.2f, 0, -.8f), new(-.8f, 0, 2.0f), new(2.2f, 0, .8f), new(.8f, 0, -2.0f)],
            [new(-1.0f, 0, .5f), new(1.0f, 0, .5f)],
            [new(-.16f, 0, .02f), new(.16f, 0, -.02f)]),
        new("npc.frost.helia", "wind_weaver", .40f, 220f, 2.5f,
            [new(-.75f, 0, -.3f), new(.7f, 0, -.3f), new(.55f, 0, .6f)],
            [new(-.9f, 0, -.5f), new(.9f, 0, -.5f), new(.9f, 0, .55f), new(-.9f, 0, .55f)],
            [new(-1.1f, 0, .6f), new(1.1f, 0, .6f)],
            [new(-.12f, 0, 0), new(.12f, 0, 0)]),
        new("npc.mire.salim", "mire_ferryman", .64f, 265f, 1.5f,
            [new(-1.6f, 0, -.8f), new(1.5f, 0, -.8f), new(1.1f, 0, 1.4f)],
            [new(-2.2f, 0, -.7f), new(-.8f, 0, 2.0f), new(2.2f, 0, .8f), new(.7f, 0, -1.9f)],
            [new(-1.4f, 0, .7f), new(1.4f, 0, .7f)],
            [new(-.16f, 0, 0), new(.16f, 0, 0)]),
        new("npc.mire.sada", "lantern_keeper", .50f, 245f, 1.9f,
            [new(-1.0f, 0, -.5f), new(.9f, 0, -.5f), new(.7f, 0, .8f)],
            [new(-1.7f, 0, -.8f), new(-.5f, 0, 1.7f), new(1.7f, 0, .8f), new(.5f, 0, -1.6f)],
            [new(-1.5f, 0, .8f), new(1.5f, 0, .8f)],
            [new(-.13f, 0, .02f), new(.13f, 0, -.02f)]),
        new("npc.citadel.veyra", "citadel_guard", .66f, 300f, 1.2f,
            [new(-1.5f, 0, -.7f), new(1.5f, 0, -.7f), new(.4f, 0, 1.6f)],
            [new(-2.4f, 0, -.9f), new(-.8f, 0, 2.2f), new(2.4f, 0, .9f), new(.8f, 0, -2.2f)],
            [new(-1.2f, 0, .65f), new(1.2f, 0, .65f)],
            [new(-.16f, 0, .02f), new(.16f, 0, -.02f)]),
        new("npc.citadel.orin", "archive_keeper", .38f, 215f, 2.6f,
            [new(-.7f, 0, -.3f), new(.65f, 0, -.3f), new(.55f, 0, .55f)],
            [new(-.9f, 0, -.45f), new(.9f, 0, -.45f), new(.9f, 0, .45f), new(-.9f, 0, .45f)],
            [new(-1.0f, 0, .65f), new(1.0f, 0, .65f)],
            [new(-.11f, 0, 0), new(.11f, 0, 0)]),
        new("npc.verdant.alen", "herb_gatherer", .60f, 255f, 1.5f,
            [new(-1.4f, 0, -.7f), new(1.2f, 0, -.8f), new(.9f, 0, 1.3f)],
            [new(-2.0f, 0, -.8f), new(-.7f, 0, 2.0f), new(2.0f, 0, .7f), new(.7f, 0, -1.9f)],
            [new(-1.2f, 0, .6f), new(1.2f, 0, .6f)],
            [new(-.14f, 0, .02f), new(.14f, 0, -.02f)])
    ];

    private static readonly IReadOnlyDictionary<string, NpcRoutineProfile> ByNpcId =
        Profiles.ToDictionary(profile => profile.NpcId, StringComparer.Ordinal);

    public static IReadOnlyList<NpcRoutineProfile> All => Profiles;

    public static string GetAmbientAnimation(NpcRoutineProfile profile, NpcRoutinePeriod period)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (period == NpcRoutinePeriod.Night)
            return "Idle";
        if (period == NpcRoutinePeriod.Day)
            return "Work";

        if (period == NpcRoutinePeriod.Evening)
            return profile.RoleId switch
            {
                "citadel_guard" or "ice_sentinel" => "Work",
                _ => "Talk"
            };

        // Dawn activities differ by profession, avoiding a synchronized crowd
        // of identical gestures at the start of every day.
        return profile.RoleId switch
        {
            "rift_hunter" or "ice_sentinel" or "citadel_guard" => "Talk",
            "ash_smith" or "potter" or "mire_ferryman" or
                "lantern_keeper" or "herb_gatherer" => "Work",
            "forest_keeper" or "relic_scholar" or "cartographer" or
                "wind_weaver" or "archive_keeper" => "Interact",
            _ => "Idle"
        };
    }

    public static bool TryGet(string npcId, out NpcRoutineProfile? profile)
    {
        if (ByNpcId.TryGetValue(npcId ?? "", out NpcRoutineProfile? found))
        {
            profile = found;
            return true;
        }

        profile = null;
        return false;
    }

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        var spawnedIds = GameCatalog.Regions
            .SelectMany(region => RegionPopulationCatalog.NpcsFor(region.Id))
            .Select(spawn => spawn.NpcId)
            .ToHashSet(StringComparer.Ordinal);

        if (Profiles.Length != GameCatalog.NpcById.Count ||
            ByNpcId.Count != Profiles.Length ||
            !spawnedIds.SetEquals(ByNpcId.Keys))
            failures.Add("Each live regional NPC must have exactly one authored routine profile.");

        foreach (NpcRoutineProfile profile in Profiles)
        {
            if (!GameCatalog.NpcById.ContainsKey(profile.NpcId) ||
                !spawnedIds.Contains(profile.NpcId))
                failures.Add("Routine profile references an NPC that is not spawned: " + profile.NpcId);

            Vector3[][] routes =
            [
                profile.DawnOffsets,
                profile.DayOffsets,
                profile.EveningOffsets,
                profile.NightOffsets
            ];
            if (routes.Any(route => route is null || route.Length < 2 || route.Length > 6))
                failures.Add("NPC routine must provide two to six waypoints in every period: " + profile.NpcId);

            foreach (NpcRoutinePeriod period in Enum.GetValues<NpcRoutinePeriod>())
            {
                string clip = GetAmbientAnimation(profile, period);
                if (clip is not ("Idle" or "Walk" or "Work" or "Interact" or "Talk"))
                    failures.Add($"Unsupported ambient animation '{clip}' for {profile.NpcId}.");
            }

            if (!float.IsFinite(profile.MoveSpeed) || profile.MoveSpeed < .25f || profile.MoveSpeed > .9f ||
                !float.IsFinite(profile.TurnSpeedDegrees) || profile.TurnSpeedDegrees < 120f ||
                profile.TurnSpeedDegrees > 360f ||
                !float.IsFinite(profile.PauseAtWaypointSeconds) ||
                profile.PauseAtWaypointSeconds < .5f || profile.PauseAtWaypointSeconds > 4f)
                failures.Add("NPC routine contains an unsafe movement or pacing value: " + profile.NpcId);

            foreach (Vector3 offset in routes.SelectMany(route => route ?? []))
            {
                if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y) || !float.IsFinite(offset.Z) ||
                    MathF.Abs(offset.Y) > .001f || new Vector2(offset.X, offset.Z).Length() > 3.5f)
                    failures.Add("NPC routine leaves its grounded settlement work radius: " + profile.NpcId);
            }
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0 && Profiles.Length == 13;
    }
}
