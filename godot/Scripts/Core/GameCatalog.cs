using Godot;
using System.Collections.ObjectModel;

namespace EchoesOfTheRift.Core;

public sealed record RegionDefinition(string Id, string NameAr, string NameEn, int UnlockLevel, string Biome, string[] Weather);
public sealed record WeaponDefinition(string Id, string NameAr, string NameEn, float Damage, float Range, float Windup, float Active, float Recovery, string Style, int Strikes = 1);
public sealed record FormDefinition(string Id, string NameAr, string NameEn, float DamageMultiplier, float SpeedMultiplier, float Duration, float EnergyCost);
public sealed record AbilityDefinition(string Id, string NameAr, string NameEn, float Damage, float EnergyCost, float Cooldown, string Kind);
public sealed record EnemyDefinition(string Id, float Health, float Damage, float Speed, float Range, string Role);
public sealed record BossDefinition(string Id, string Region, string NameAr, string NameEn, float Health, int Phases);
public sealed record QuestDefinition(string Id, string NameAr, string NameEn, string DescriptionAr, string DescriptionEn, int Goal, int Xp, int Currency);

public partial class GameCatalog : Node
{
    public static readonly IReadOnlyList<RegionDefinition> Regions = new ReadOnlyCollection<RegionDefinition>(
    [
        new("verdant_reach", "الغابة الخضراء", "Verdant Reach", 1, "forest", ["clear", "rain", "fog"]),
        new("ember_scar", "أرض اللهب", "Ember Scar", 8, "volcanic", ["ash", "heat", "rift_storm"]),
        new("frostveil", "مملكة الجليد", "Frostveil", 16, "snow", ["snow", "blizzard", "clear"]),
        new("drowned_mire", "المستنقع الغارق", "Drowned Mire", 24, "swamp", ["fog", "rain", "toxic_mist"]),
        new("hollow_citadel", "قلعة الصدع", "Hollow Citadel", 32, "rift", ["rift_storm", "eclipse", "clear"])
    ]);

    public static readonly IReadOnlyDictionary<string, WeaponDefinition> Weapons =
        new ReadOnlyDictionary<string, WeaponDefinition>(new Dictionary<string, WeaponDefinition>
        {
            ["single_sword"] = new("single_sword", "سيف منفرد", "Single Sword", 18, 2.6f, .16f, .22f, .32f, "balanced"),
            ["dual_blades"] = new("dual_blades", "نصلان مزدوجان", "Dual Blades", 10, 2.3f, .10f, .14f, .18f, "rapid", 2),
            ["greatsword"] = new("greatsword", "سيف عظيم", "Greatsword", 34, 3.1f, .36f, .30f, .52f, "cleave"),
            ["spear"] = new("spear", "رمح", "Spear", 22, 3.8f, .22f, .24f, .34f, "thrust"),
            ["bow"] = new("bow", "قوس", "Bow", 25, 18, .28f, .08f, .38f, "projectile"),
            ["energy_weapon"] = new("energy_weapon", "سلاح طاقي", "Energy Weapon", 28, 3.4f, .24f, .26f, .40f, "energy")
        });

    public static readonly IReadOnlyDictionary<string, FormDefinition> Forms =
        new ReadOnlyDictionary<string, FormDefinition>(new Dictionary<string, FormDefinition>
        {
            ["rift_awakening"] = new("rift_awakening", "صحوة الصدع", "Rift Awakening", 1.20f, 1.08f, 32, 35),
            ["wildheart_ascension"] = new("wildheart_ascension", "ارتقاء القلب البري", "Wildheart Ascension", 1.42f, 1.05f, 28, 45),
            ["astral_ascendant"] = new("astral_ascendant", "السامي النجمي", "Astral Ascendant", 1.32f, 1.18f, 26, 55),
            ["rift_sovereign"] = new("rift_sovereign", "سيّد الصدع", "Rift Sovereign", 1.75f, 1.22f, 22, 100)
        });

    public static readonly IReadOnlyDictionary<string, AbilityDefinition> Abilities =
        new ReadOnlyDictionary<string, AbilityDefinition>(new Dictionary<string, AbilityDefinition>
        {
            ["spiral_core"] = new("spiral_core", "النواة الحلزونية", "Spiral Core", 52, 24, 8, "projectile"),
            ["rift_blast"] = new("rift_blast", "انفجار الصدع", "Rift Blast", 46, 20, 7, "wave"),
            ["shadow_flash"] = new("shadow_flash", "وميض الظل", "Shadow Flash", 34, 16, 5, "dash"),
            ["earthbreaker"] = new("earthbreaker", "كاسر الأرض", "Earthbreaker", 62, 28, 10, "area"),
            ["astral_edge"] = new("astral_edge", "النصل النجمي", "Astral Edge", 42, 18, 6, "weapon"),
            ["nova_burst"] = new("nova_burst", "انفجار نوفا", "Nova Burst", 88, 48, 18, "area"),
            ["celestial_spear"] = new("celestial_spear", "الرمح السماوي", "Celestial Spear", 72, 34, 13, "projectile"),
            ["void_impact"] = new("void_impact", "ضربة الفراغ", "Void Impact", 96, 50, 20, "delayed")
        });

    public static readonly IReadOnlyDictionary<string, EnemyDefinition> Enemies =
        new ReadOnlyDictionary<string, EnemyDefinition>(new Dictionary<string, EnemyDefinition>
        {
            ["riftling"] = new("riftling", 55, 8, 3.3f, 1.8f, "melee"),
            ["stalker"] = new("stalker", 42, 11, 5, 1.6f, "ambush"),
            ["brute"] = new("brute", 150, 24, 2.1f, 2.4f, "heavy"),
            ["ranger"] = new("ranger", 68, 13, 2.7f, 10, "ranged"),
            ["wraith"] = new("wraith", 72, 15, 4, 2, "flanker"),
            ["arcanist"] = new("arcanist", 80, 18, 2.5f, 9, "magic"),
            ["skyrake"] = new("skyrake", 64, 12, 4.4f, 2.2f, "flying"),
            ["lurker"] = new("lurker", 58, 16, 3.6f, 1.7f, "burrow"),
            ["elite_guard"] = new("elite_guard", 240, 28, 2.8f, 2.6f, "elite"),
            ["rift_hunter"] = new("rift_hunter", 125, 20, 3.7f, 2.3f, "hunter")
        });

    public static readonly IReadOnlyList<BossDefinition> Bosses = new ReadOnlyCollection<BossDefinition>(
    [
        new("verdant_warden", "verdant_reach", "حارس الغابة", "Verdant Warden", 1300, 2),
        new("ember_colossus", "ember_scar", "عملاق اللهب", "Ember Colossus", 1900, 3),
        new("frost_matriarch", "frostveil", "أم الجليد", "Frost Matriarch", 2100, 3),
        new("mire_abomination", "drowned_mire", "مسخ المستنقع", "Mire Abomination", 2350, 3),
        new("rift_sovereign_boss", "hollow_citadel", "الملك المنسي", "The Forgotten King", 3600, 4)
    ]);

    public static readonly IReadOnlyDictionary<string, QuestDefinition> Quests =
        new ReadOnlyDictionary<string, QuestDefinition>(new Dictionary<string, QuestDefinition>
        {
            ["first_echoes"] = new("first_echoes", "الأصداء الأولى", "First Echoes", "اكتشف أول أثر للصدع.", "Discover the first trace of the Rift.", 1, 90, 80),
            ["rift_hunt"] = new("rift_hunt", "صيد الصدع", "Rift Hunt", "اهزم مخلوقات الصدع.", "Defeat Rift creatures.", 5, 140, 110),
            ["shards_for_scholar"] = new("shards_for_scholar", "شظايا للباحث", "Shards for the Scholar", "اجمع شظايا الصدع.", "Collect Rift shards.", 3, 120, 95),
            ["old_cartographer"] = new("old_cartographer", "درب الخرائطي القديم", "Old Cartographer's Trail", "اكتشف مواقع مخفية.", "Discover hidden locations.", 3, 160, 130)
        });

    public static readonly string[] SkillTrees =
        ["physical_combat", "weapon_mastery", "energy_techniques", "transformation_mastery", "defence", "mobility"];

    public override void _Ready()
    {
        GD.Print($"[EOTR] Catalog loaded: {Regions.Count} regions, {Weapons.Count} weapons, {Forms.Count} forms.");
    }

    public static RegionDefinition GetRegion(string id) =>
        Regions.FirstOrDefault(r => r.Id == id) ?? Regions[0];
}
