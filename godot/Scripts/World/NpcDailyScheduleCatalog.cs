using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public enum NpcDailyPhase
{
    Rest,
    Morning,
    Work,
    Social
}

public sealed record NpcDailySchedule(
    Vector3 MorningOffset,
    Vector3 WorkOffset,
    Vector3 SocialOffset,
    float MoveSpeed = .68f,
    float PauseAfterArrival = .45f);

/// <summary>
/// Small, authored daily routes for every NPC currently placed in the five regions.
/// Offsets stay close to each NPC's home anchor so schedules add life without
/// requiring unverified navmesh paths or sending characters off the settlement.
/// </summary>
public static class NpcDailyScheduleCatalog
{
    private static readonly IReadOnlyDictionary<string, NpcDailySchedule> Schedules =
        new Dictionary<string, NpcDailySchedule>(StringComparer.Ordinal)
        {
            ["npc.mira"] = new(new(-1.1f, 0, -1.0f), new(1.4f, 0, -.4f), new(.2f, 0, 1.2f)),
            ["npc.rami"] = new(new(1.0f, 0, -1.0f), new(-1.3f, 0, .2f), new(.8f, 0, 1.0f)),
            ["npc.sahar"] = new(new(-.8f, 0, 1.0f), new(1.2f, 0, .7f), new(-1.0f, 0, -.5f)),
            ["npc.nabil"] = new(new(1.0f, 0, .8f), new(-1.2f, 0, -.8f), new(.4f, 0, -1.2f)),
            ["npc.verdant.alen"] = new(new(-1.0f, 0, .7f), new(1.1f, 0, -.9f), new(-.4f, 0, -1.2f)),

            ["npc.ember.marek"] = new(new(-1.0f, 0, -.8f), new(1.3f, 0, .2f), new(.4f, 0, 1.1f), .62f),
            ["npc.ember.baran"] = new(new(1.0f, 0, -.8f), new(-1.2f, 0, .4f), new(-.3f, 0, 1.1f), .62f),

            ["npc.frost.eira"] = new(new(-1.0f, 0, .7f), new(1.2f, 0, -.6f), new(-.3f, 0, -1.1f), .60f),
            ["npc.frost.helia"] = new(new(1.0f, 0, .6f), new(-1.2f, 0, -.6f), new(.3f, 0, -1.1f), .60f),

            ["npc.mire.salim"] = new(new(-1.0f, 0, -.7f), new(1.2f, 0, .5f), new(.2f, 0, 1.1f), .58f),
            ["npc.mire.sada"] = new(new(1.0f, 0, -.6f), new(-1.1f, 0, .5f), new(-.2f, 0, 1.0f), .58f),

            ["npc.citadel.veyra"] = new(new(-1.0f, 0, .7f), new(1.2f, 0, -.5f), new(-.2f, 0, -1.1f), .62f),
            ["npc.citadel.orin"] = new(new(1.0f, 0, .7f), new(-1.2f, 0, -.5f), new(.2f, 0, -1.1f), .62f)
        };

    public static bool TryGet(string npcId, out NpcDailySchedule schedule) =>
        Schedules.TryGetValue(npcId, out schedule!);

    public static bool IsCompleteForSpawnedPopulation(out string reason)
    {
        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            foreach (NpcSpawnSpec npc in RegionPopulationCatalog.NpcsFor(region.Id))
            {
                if (!Schedules.ContainsKey(npc.NpcId))
                {
                    reason = $"NPC '{npc.NpcId}' in '{region.Id}' has no daily schedule.";
                    return false;
                }
            }
        }

        reason = "";
        return true;
    }

    public static int ScheduledNpcCount => Schedules.Count;

    public static NpcDailyPhase PhaseAt(float hour)
    {
        float normalized = ((hour % 24f) + 24f) % 24f;
        if (normalized < 6f || normalized >= 22f)
            return NpcDailyPhase.Rest;
        if (normalized < 9f)
            return NpcDailyPhase.Morning;
        if (normalized < 17f)
            return NpcDailyPhase.Work;
        return NpcDailyPhase.Social;
    }

    public static Vector3 OffsetFor(NpcDailySchedule schedule, NpcDailyPhase phase) =>
        phase switch
        {
            NpcDailyPhase.Morning => schedule.MorningOffset,
            NpcDailyPhase.Work => schedule.WorkOffset,
            NpcDailyPhase.Social => schedule.SocialOffset,
            _ => Vector3.Zero
        };
}
