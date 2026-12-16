using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Resolves immutable Blender-derived actor scenes by the same catalogue IDs
/// used by combat, boss progression and NPC dialogue. Missing production models
/// fail closed; primitive placeholder capsules are never accepted as final art.
/// </summary>
public static class ActorSceneCatalog
{
    public static string EnemyScenePath(string enemyId) =>
        $"res://scenes/generated/actors/enemies/EOTR_Enemy_{Normalize(enemyId)}.tscn";

    public static string BossScenePath(string bossId) =>
        $"res://scenes/generated/actors/bosses/EOTR_Boss_{Normalize(bossId)}.tscn";

    public static string NpcScenePath(string npcId) =>
        $"res://scenes/generated/actors/npcs/EOTR_Npc_{Normalize(npcId)}.tscn";

    public static string MerchantScenePath(string merchantId) =>
        $"res://scenes/generated/actors/merchants/EOTR_Merchant_{Normalize(merchantId)}.tscn";

    public static bool HasEnemy(string id) =>
        GameCatalog.Enemies.ContainsKey(id) &&
        ResourceLoader.Exists(EnemyScenePath(id), "PackedScene");

    public static bool HasBoss(string id) =>
        GameCatalog.Bosses.Any(boss => boss.Id == id) &&
        ResourceLoader.Exists(BossScenePath(id), "PackedScene");

    public static bool HasNpc(string id) =>
        GameCatalog.NpcById.ContainsKey(id) &&
        ResourceLoader.Exists(NpcScenePath(id), "PackedScene");

    public static bool HasMerchant(string id) =>
        ResourceLoader.Exists(MerchantScenePath(id), "PackedScene");

    public static bool AllProductionActorsAvailable()
    {
        return GameCatalog.Enemies.Keys.All(HasEnemy) &&
            GameCatalog.Bosses.All(boss => HasBoss(boss.Id)) &&
            GameCatalog.NpcById.Keys.All(HasNpc) &&
            RegionPopulationCatalog.AllMerchantIds.All(HasMerchant);
    }

    public static string[] GetMissingProductionActors()
    {
        var missing = new List<string>();
        missing.AddRange(GameCatalog.Enemies.Keys.Where(id => !HasEnemy(id)).Select(id => "enemy:" + id));
        missing.AddRange(GameCatalog.Bosses.Select(boss => boss.Id).Where(id => !HasBoss(id)).Select(id => "boss:" + id));
        missing.AddRange(GameCatalog.NpcById.Keys.Where(id => !HasNpc(id)).Select(id => "npc:" + id));
        missing.AddRange(RegionPopulationCatalog.AllMerchantIds.Where(id => !HasMerchant(id)).Select(id => "merchant:" + id));
        return missing.ToArray();
    }

    private static string Normalize(string id) => id.Replace('.', '_');
}
