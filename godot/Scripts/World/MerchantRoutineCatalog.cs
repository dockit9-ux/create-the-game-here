using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Four-period routines for every original regional merchant. Routes remain
/// tightly local to each shop stall so a merchant can move, restock and greet
/// villagers without wandering away from their usable shop interaction area.
/// </summary>
public sealed record MerchantRoutineProfile(
    string MerchantId,
    string RoleId,
    float MoveSpeed,
    float TurnSpeedDegrees,
    float PauseAtWaypointSeconds,
    Vector3[] DawnOffsets,
    Vector3[] DayOffsets,
    Vector3[] EveningOffsets,
    Vector3[] NightOffsets,
    string DawnAnimation,
    string DayAnimation,
    string EveningAnimation,
    string NightAnimation);

public static class MerchantRoutineCatalog
{
    private static readonly MerchantRoutineProfile[] Profiles =
    [
        new("merchant.verdant.lina", "herbalist", .30f, 220f, 2.1f,
            [new(-.42f, 0, -.18f), new(.38f, 0, -.20f), new(.14f, 0, .36f)],
            [new(-.72f, 0, -.28f), new(.62f, 0, -.28f), new(.34f, 0, .58f), new(-.35f, 0, .54f)],
            [new(-.42f, 0, .38f), new(.45f, 0, .40f)],
            [new(-.07f, 0, .02f), new(.07f, 0, -.02f)],
            "Restock", "Present_Goods", "Talk", "Idle"),
        new("merchant.ember.tarek", "blacksmith", .34f, 245f, 1.8f,
            [new(-.55f, 0, -.22f), new(.46f, 0, -.22f), new(.24f, 0, .38f)],
            [new(-.82f, 0, -.30f), new(.78f, 0, -.26f), new(.38f, 0, .62f), new(-.42f, 0, .56f)],
            [new(-.48f, 0, .40f), new(.50f, 0, .42f)],
            [new(-.08f, 0, .02f), new(.08f, 0, -.02f)],
            "Restock", "Restock", "Trade", "Idle"),
        new("merchant.frost.edda", "trader", .28f, 210f, 2.4f,
            [new(-.38f, 0, -.20f), new(.40f, 0, -.18f), new(.15f, 0, .35f)],
            [new(-.68f, 0, -.28f), new(.68f, 0, -.26f), new(.40f, 0, .56f), new(-.36f, 0, .54f)],
            [new(-.45f, 0, .38f), new(.46f, 0, .38f)],
            [new(-.06f, 0, .02f), new(.06f, 0, -.02f)],
            "Restock", "Present_Goods", "Talk", "Idle"),
        new("merchant.mire.nour", "herbalist", .29f, 225f, 2.2f,
            [new(-.48f, 0, -.20f), new(.46f, 0, -.18f), new(.18f, 0, .34f)],
            [new(-.78f, 0, -.30f), new(.74f, 0, -.28f), new(.42f, 0, .58f), new(-.40f, 0, .56f)],
            [new(-.42f, 0, .40f), new(.44f, 0, .38f)],
            [new(-.07f, 0, .02f), new(.07f, 0, -.02f)],
            "Restock", "Present_Goods", "Talk", "Idle"),
        new("merchant.citadel.khal", "blacksmith", .31f, 235f, 2.0f,
            [new(-.46f, 0, -.24f), new(.48f, 0, -.22f), new(.24f, 0, .38f)],
            [new(-.74f, 0, -.32f), new(.76f, 0, -.28f), new(.38f, 0, .62f), new(-.42f, 0, .58f)],
            [new(-.48f, 0, .42f), new(.48f, 0, .42f)],
            [new(-.07f, 0, .02f), new(.07f, 0, -.02f)],
            "Restock", "Present_Goods", "Trade", "Idle")
    ];

    private static readonly IReadOnlyDictionary<string, MerchantRoutineProfile> ByMerchantId =
        Profiles.ToDictionary(profile => profile.MerchantId, StringComparer.Ordinal);

    public static IReadOnlyList<MerchantRoutineProfile> All => Profiles;

    public static bool TryGet(string merchantId, out MerchantRoutineProfile? profile)
    {
        if (ByMerchantId.TryGetValue(merchantId ?? "", out MerchantRoutineProfile? found))
        {
            profile = found;
            return true;
        }

        profile = null;
        return false;
    }

    public static string GetAmbientAnimation(
        MerchantRoutineProfile profile,
        NpcRoutinePeriod period)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return period switch
        {
            NpcRoutinePeriod.Dawn => profile.DawnAnimation,
            NpcRoutinePeriod.Day => profile.DayAnimation,
            NpcRoutinePeriod.Evening => profile.EveningAnimation,
            NpcRoutinePeriod.Night => profile.NightAnimation,
            _ => "Idle"
        };
    }

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        ShopkeeperSpawnSpec[] spawned = GameCatalog.Regions
            .SelectMany(region => RegionPopulationCatalog.ShopkeepersFor(region.Id))
            .ToArray();
        var spawnedIds = spawned.Select(item => item.MerchantId)
            .ToHashSet(StringComparer.Ordinal);
        if (Profiles.Length != RegionPopulationCatalog.AllMerchantIds.Count ||
            ByMerchantId.Count != Profiles.Length ||
            !spawnedIds.SetEquals(ByMerchantId.Keys))
            failures.Add("Each original regional shopkeeper must have exactly one authored four-period routine.");

        foreach (MerchantRoutineProfile profile in Profiles)
        {
            ShopkeeperSpawnSpec? spawn = spawned.FirstOrDefault(item =>
                string.Equals(item.MerchantId, profile.MerchantId, StringComparison.Ordinal));
            if (spawn is null || !string.Equals(spawn.RoleId, profile.RoleId, StringComparison.Ordinal))
                failures.Add("Merchant routine does not match its authored shopkeeper or profession: " + profile.MerchantId);

            Vector3[][] routes =
            [
                profile.DawnOffsets,
                profile.DayOffsets,
                profile.EveningOffsets,
                profile.NightOffsets
            ];
            if (routes.Any(route => route is null || route.Length < 2 || route.Length > 5))
                failures.Add("Merchant routine must contain two to five waypoints per period: " + profile.MerchantId);

            foreach (NpcRoutinePeriod period in Enum.GetValues<NpcRoutinePeriod>())
            {
                string clip = GetAmbientAnimation(profile, period);
                if (clip is not ("Idle" or "Talk" or "Trade" or "Present_Goods" or "Restock"))
                    failures.Add($"Unsupported merchant routine animation '{clip}' for {profile.MerchantId}.");
            }

            if (!float.IsFinite(profile.MoveSpeed) || profile.MoveSpeed < .2f || profile.MoveSpeed > .55f ||
                !float.IsFinite(profile.TurnSpeedDegrees) || profile.TurnSpeedDegrees < 120f ||
                profile.TurnSpeedDegrees > 300f ||
                !float.IsFinite(profile.PauseAtWaypointSeconds) ||
                profile.PauseAtWaypointSeconds < .5f || profile.PauseAtWaypointSeconds > 3.5f)
                failures.Add("Merchant routine contains an unsafe movement or pacing value: " + profile.MerchantId);

            foreach (Vector3 offset in routes.SelectMany(route => route ?? []))
            {
                if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y) || !float.IsFinite(offset.Z) ||
                    MathF.Abs(offset.Y) > .001f || new Vector2(offset.X, offset.Z).Length() > 1.55f)
                    failures.Add("Merchant routine leaves its safe shop-counter radius: " + profile.MerchantId);
            }
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0 && Profiles.Length == 5;
    }
}