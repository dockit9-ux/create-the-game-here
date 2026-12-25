using Godot;
using System.Collections.ObjectModel;

namespace EchoesOfTheRift.Core;

public enum InventoryKind { Consumable, Material, KeyItem, QuestItem }
public enum MapLocationKind { Shrine, Landmark, Quest, Boss, LockedArea, Cave, Secret, Dungeon, Village }
public enum SkillCategory { PhysicalCombat, WeaponMastery, EnergyTechniques, TransformationMastery, Defence, Mobility }
public enum RegionKind { EnchantedForest, VolcanicWastes, FrozenHighlands, CursedSwamp, RiftCitadel }
public enum WorldWeather { Clear, Rain, Fog, Storm, Snow, Blizzard, VolcanicAsh, RiftStorm }

public sealed record RegionDefinition(string Id, string UnityId, string NameAr, string NameEn, int UnlockLevel,
    string Biome, string[] Weather, Color FogColor, Color AmbientColor, float FogDensity,
    RegionKind Kind = RegionKind.EnchantedForest,
    WorldWeather DefaultWeather = WorldWeather.Clear,
    string SceneName = "")
{
    public string DefaultWeatherId => DefaultWeather switch
    {
        WorldWeather.Clear => "clear",
        WorldWeather.Rain => "rain",
        WorldWeather.Fog => "fog",
        WorldWeather.Storm => "rift_storm",
        WorldWeather.Snow => "snow",
        WorldWeather.Blizzard => "blizzard",
        WorldWeather.VolcanicAsh => "volcanic_ash",
        WorldWeather.RiftStorm => "rift_storm",
        _ => "clear"
    };

    /// <summary>
    /// Port of WorldRegionDefinition.Configure: preserves the Unity region ID,
    /// display names, scene identity, biome kind, unlock threshold, environment
    /// palette, default weather and fog density in one validated immutable record.
    /// </summary>
    public static RegionDefinition CreateSafe(
        string id,
        string arabicName,
        string englishName,
        string sceneName,
        RegionKind kind,
        int unlockLevel,
        Color fogColor,
        Color ambientColor,
        WorldWeather defaultWeather,
        float fogDensity,
        string[]? weatherProfiles = null)
    {
        static Color SafeColor(Color value, Color fallback) => new(
            float.IsFinite(value.R) ? Mathf.Clamp(value.R, 0f, 1f) : fallback.R,
            float.IsFinite(value.G) ? Mathf.Clamp(value.G, 0f, 1f) : fallback.G,
            float.IsFinite(value.B) ? Mathf.Clamp(value.B, 0f, 1f) : fallback.B,
            float.IsFinite(value.A) ? Mathf.Clamp(value.A, 0f, 1f) : fallback.A);

        string normalizedId = GameCatalog.NormalizeRegionId(id);
        RegionKind safeKind = Enum.IsDefined(kind) ? kind : RegionKind.EnchantedForest;
        WorldWeather safeWeather = Enum.IsDefined(defaultWeather) ? defaultWeather : WorldWeather.Clear;
        string biome = safeKind switch
        {
            RegionKind.EnchantedForest => "forest",
            RegionKind.VolcanicWastes => "volcanic",
            RegionKind.FrozenHighlands => "snow",
            RegionKind.CursedSwamp => "swamp",
            RegionKind.RiftCitadel => "rift",
            _ => "forest"
        };
        string[] safeProfiles = (weatherProfiles ?? [ResolveDefaultWeatherId(safeWeather)])
            .Where(profile => !string.IsNullOrWhiteSpace(profile))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (safeProfiles.Length == 0)
            safeProfiles = [ResolveDefaultWeatherId(safeWeather)];

        return new RegionDefinition(
            normalizedId,
            string.IsNullOrWhiteSpace(id) ? "" : id.Trim(),
            arabicName ?? "",
            string.IsNullOrWhiteSpace(englishName) ? id ?? "" : englishName.Trim(),
            Math.Max(1, unlockLevel),
            biome,
            safeProfiles,
            SafeColor(fogColor, new Color(.20f, .30f, .25f)),
            SafeColor(ambientColor, new Color(.30f, .35f, .30f)),
            float.IsFinite(fogDensity) ? Math.Max(0f, fogDensity) : .006f,
            safeKind,
            safeWeather,
            string.IsNullOrWhiteSpace(sceneName) ? normalizedId : sceneName.Trim());
    }

    private static string ResolveDefaultWeatherId(WorldWeather weather) => weather switch
    {
        WorldWeather.Clear => "clear",
        WorldWeather.Rain => "rain",
        WorldWeather.Fog => "fog",
        WorldWeather.Storm => "rift_storm",
        WorldWeather.Snow => "snow",
        WorldWeather.Blizzard => "blizzard",
        WorldWeather.VolcanicAsh => "volcanic_ash",
        WorldWeather.RiftStorm => "rift_storm",
        _ => "clear"
    };
}
public sealed record WeaponDefinition(string Id, string NameAr, string NameEn, string Category,
    float LightDamage, float HeavyDamage, float AttackRadius, float AttackReach, float EnergyPerHit,
    float LightWindup, float HeavyWindup, float LightActive, float HeavyActive,
    float LightRecovery, float HeavyRecovery, int UnlockCost = 150, int UpgradeCostBase = 60)
{
    public float Damage => LightDamage;
    public float Range => AttackReach;
    public float Windup => LightWindup;
    public float Active => LightActive;
    public float Recovery => LightRecovery;
    public string Style => Category;

    /// <summary>
    /// Safe factory for Unity ScriptableObject WeaponDefinition.Configure data.
    /// Godot catalog entries remain immutable; external/imported definitions use
    /// this boundary so malformed authored values cannot enter combat.
    /// </summary>
    public static WeaponDefinition CreateSafe(
        string id, string nameAr, string nameEn, string category,
        float lightDamage, float heavyDamage, float attackRadius,
        float attackReach, float energyPerHit, int unlockCost, int upgradeCostBase)
    {
        static float Safe(float value, float fallback, float minimum) =>
            float.IsFinite(value) ? Math.Max(minimum, value) : fallback;

        return new WeaponDefinition(
            string.IsNullOrWhiteSpace(id) ? "weapon.invalid" : id.Trim(),
            nameAr ?? "", nameEn ?? "",
            string.IsNullOrWhiteSpace(category) ? "single_sword" : category.Trim(),
            Safe(lightDamage, .1f, .1f),
            Safe(heavyDamage, .1f, .1f),
            Safe(attackRadius, .2f, .2f),
            Safe(attackReach, .1f, .1f),
            Safe(energyPerHit, 0f, 0f),
            .18f, .34f, .16f, .24f, .28f, .46f,
            Math.Max(0, unlockCost),
            Math.Max(1, upgradeCostBase));
    }
}
public sealed record ArmourDefinition(string Id, string NameAr, string NameEn, float DamageReduction,
    float MaximumHealthBonus, int UnlockCost, int UpgradeCostBase, float HealthPerUpgrade,
    float DamageReductionPerUpgrade, int MaximumUpgradeLevel);
public sealed record ItemDefinition(string Id, string NameAr, string NameEn, InventoryKind Kind,
    int MaximumStack, float HealthRestoration, float EnergyRestoration);
public sealed record CraftingIngredient(string ItemId, int Quantity);
public sealed record CraftingRecipe(string Id, string NameAr, string NameEn,
    IReadOnlyList<CraftingIngredient> Ingredients, string OutputItemId, int OutputQuantity, int CurrencyCost);
public sealed record FormDefinition(string Id, string UnityId, string NameAr, string NameEn,
    float Duration, float EnergyCost, float DamageMultiplier, float SpeedMultiplier,
    float DefenseMultiplier, string UnlockBossId, float Cooldown = 8f,
    Color AuraColor = default, string UniqueAbilityId = "")
{
    /// <summary>
    /// Safe data boundary matching the original Unity TransformationDefinition
    /// numeric and aura-channel clamping behavior.
    /// </summary>
    public static FormDefinition CreateSafe(
        string id, string unityId, string nameAr, string nameEn,
        float duration, float energyCost, float damageMultiplier,
        float speedMultiplier, float defenseMultiplier, string unlockBossId,
        Color auraColor, string uniqueAbilityId = "", float cooldown = 8f)
    {
        static float Safe(float value, float fallback, float minimum, float maximum) =>
            float.IsFinite(value) ? Mathf.Clamp(value, minimum, maximum) : fallback;

        Color safeAura = new(
            Safe(auraColor.R, .15f, 0f, 1f),
            Safe(auraColor.G, .9f, 0f, 1f),
            Safe(auraColor.B, 0f, 0f, 1f),
            Safe(auraColor.A, 1f, 0f, 1f));

        return new FormDefinition(
            id ?? "", unityId ?? "", nameAr ?? "", nameEn ?? "",
            Safe(duration, 25f, 1f, 180f),
            Safe(energyCost, 35f, 0f, 1000f),
            Safe(damageMultiplier, 1f, .1f, 10f),
            Safe(speedMultiplier, 1f, .1f, 5f),
            Safe(defenseMultiplier, 1f, .1f, 5f),
            unlockBossId ?? "",
            Safe(cooldown, 8f, 0f, 180f),
            safeAura,
            uniqueAbilityId ?? "");
    }
}
public sealed record AbilityDefinition(string Id, string UnityId, string NameAr, string NameEn,
    float EnergyCost, float Cooldown, float ForwardOffset, float Radius, float Damage, string Behavior,
    float ProjectileSpeed = 0, float DashDistance = 0, float Duration = 0,
    float DamageMultiplier = 1, float BonusEnergyCost = 0, float Delay = 0,
    int PierceCount = 0, string Color = "",
    float Knockback = 3f, float EffectLifetime = 3f);
public sealed record EnemyDefinition(string Id, float Health, float Damage, float Speed, float Range, string Role);
public enum BossAttackStyle { MeleeSweep, GroundShockwave, RiftProjectile }

public sealed record BossAttackPatternDefinition(
    string AttackId, BossAttackStyle Style, float MinimumRange, float MaximumRange,
    float Damage, float Radius, float TelegraphSeconds, float RecoverySeconds,
    float CooldownSeconds, float ProjectileSpeed);

public sealed record BossDefinition(string Id, string RegionId, string NameAr, string NameEn,
    float Health, float Speed, float Range, int ExperienceReward,
    float SecondPhaseThreshold, float FinalPhaseThreshold,
    IReadOnlyList<BossAttackPatternDefinition> AttackPatterns)
{
    public int PhaseCount => 3;
}
public sealed record SkillDefinition(string Id, string NameAr, string NameEn, SkillCategory Category,
    int RequiredLevel, int SkillPointCost, string PrerequisiteSkillId, float DamageMultiplier,
    float MovementMultiplier, float MaximumHealthBonus, float MaximumEnergyBonus,
    string DescriptionAr, string DescriptionEn,
    float AttackSpeedMultiplier = 1f,
    float StaminaCostMultiplier = 1f,
    float StaminaRegenerationMultiplier = 1f,
    float DamageReductionBonus = 0f,
    float AbilityCooldownMultiplier = 1f,
    float CriticalChanceBonus = 0f,
    float DodgeCooldownMultiplier = 1f,
    float HealingMultiplier = 1f,
    float EnergyRegenerationMultiplier = 1f,
    float TransformationDurationMultiplier = 1f,
    float ParryWindowBonus = 0f,
    float EnergyCostMultiplier = 1f,
    float TransformationDamageMultiplier = 1f,
    float DodgeDistanceMultiplier = 1f);
public sealed record QuestObjectiveDefinition(string Id, string SignalId, string DescriptionAr,
    string DescriptionEn, int RequiredCount);
public sealed record QuestDefinition(string Id, string NameAr, string NameEn, string DescriptionAr,
    string DescriptionEn, IReadOnlyList<QuestObjectiveDefinition> Objectives, int ExperienceReward, int CurrencyReward)
{
    public int Goal => Objectives.Sum(o => o.RequiredCount);
    public int Xp => ExperienceReward;
    public int Currency => CurrencyReward;

    /// <summary>Safe Godot replacement for nullable Unity QuestDefinition.Configure input.</summary>
    public static QuestDefinition CreateSafe(
        string id, string nameAr, string descriptionAr,
        IReadOnlyList<QuestObjectiveDefinition>? objectives,
        int experienceReward, int currencyReward,
        string nameEn, string descriptionEn)
    {
        var safeObjectives = (objectives ?? Array.Empty<QuestObjectiveDefinition>())
            .Where(objective => objective is not null &&
                !string.IsNullOrWhiteSpace(objective.Id) &&
                !string.IsNullOrWhiteSpace(objective.SignalId))
            .Select(objective => objective with
            {
                RequiredCount = Math.Max(1, objective.RequiredCount)
            })
            .ToArray();

        return new QuestDefinition(
            string.IsNullOrWhiteSpace(id) ? "quest.invalid" : id.Trim(),
            string.IsNullOrWhiteSpace(nameAr) ? nameEn ?? "" : nameAr,
            string.IsNullOrWhiteSpace(nameEn) ? nameAr ?? "" : nameEn,
            descriptionAr ?? "", descriptionEn ?? "",
            safeObjectives,
            Math.Max(0, experienceReward),
            Math.Max(0, currencyReward));
    }
}
public sealed record DialogueLine(
    string Arabic,
    string English,
    string Emotion = "neutral");

public enum DialogueConditionType
{
    PersistentFlagSet,
    PersistentFlagNotSet,
    QuestActive,
    QuestCompleted,
    HasItem,
    LevelAtLeast,
    RegionDiscovered,
    LocationDiscovered,
    BossDefeated,
    FormUnlocked
}

public enum DialogueEffectType
{
    SetPersistentFlag,
    ClearPersistentFlag,
    GiveItem,
    RemoveItem,
    AddCurrency,
    AcceptQuest,
    DiscoverLocation
}

public sealed record DialogueCondition(
    DialogueConditionType Type, string Value = "", int Amount = 0);

public sealed record DialogueEffect(
    DialogueEffectType Type, string Value = "", int Amount = 0);

public sealed record DialogueChoiceDefinition(
    string Id,
    string Arabic,
    string English,
    string NextNodeId,
    IReadOnlyList<DialogueCondition> Conditions,
    IReadOnlyList<DialogueEffect> Effects);

public sealed record DialogueNodeDefinition(
    string Id,
    DialogueLine Line,
    IReadOnlyList<DialogueChoiceDefinition> Choices,
    string NextNodeId = "",
    bool EndsConversation = false,
    bool OfferQuestOnEnd = true);

public sealed record NpcDefinition(string Id, string NameAr, string NameEn,
    IReadOnlyList<DialogueLine> Dialogue, string QuestId, IReadOnlyList<DialogueLine> CompletionDialogue,
    string Role = "villager",
    IReadOnlyDictionary<string, DialogueNodeDefinition>? DialogueGraph = null,
    string DialogueEntryNodeId = "");
public sealed record MapLocationDefinition(string Id, string RegionId, string NameAr, string NameEn,
    MapLocationKind Kind, Vector3 MarkerPosition, Vector3 TravelPosition, bool SupportsFastTravel,
    Quaternion TravelRotation = default)
{
    /// <summary>
    /// Unity serializes Euler angles, including all-zero angles. Existing Godot
    /// catalogue entries use the optional default quaternion, so interpret an
    /// unset/degenerate value as identity rather than forwarding a zero quaternion.
    /// </summary>
    public Quaternion SafeTravelRotation =>
        float.IsFinite(TravelRotation.X) && float.IsFinite(TravelRotation.Y) &&
        float.IsFinite(TravelRotation.Z) && float.IsFinite(TravelRotation.W) &&
        TravelRotation.LengthSquared() >= .0001f
            ? TravelRotation.Normalized()
            : Quaternion.Identity;

    /// <summary>Unity WorldMapLocationDefinition.Configure equivalent.</summary>
    public static MapLocationDefinition CreateSafe(
        string id,
        string regionId,
        string arabicName,
        string englishName,
        MapLocationKind kind,
        Vector3 markerPosition,
        Vector3 travelPosition,
        Vector3 travelEulerAngles,
        bool supportsFastTravel)
    {
        static Vector3 SafeVector(Vector3 value, Vector3 fallback) =>
            float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z)
                ? value
                : fallback;

        Vector3 safeEuler = SafeVector(travelEulerAngles, Vector3.Zero);
        Vector3 safeEulerRadians = new(
            Mathf.DegToRad(safeEuler.X),
            Mathf.DegToRad(safeEuler.Y),
            Mathf.DegToRad(safeEuler.Z));
        Quaternion rotation = Quaternion.FromEuler(safeEulerRadians).Normalized();
        if (!float.IsFinite(rotation.X) || !float.IsFinite(rotation.Y) ||
            !float.IsFinite(rotation.Z) || !float.IsFinite(rotation.W))
            rotation = Quaternion.Identity;

        return new MapLocationDefinition(
            string.IsNullOrWhiteSpace(id) ? "location.invalid" : id.Trim(),
            GameCatalog.NormalizeRegionId(regionId ?? ""),
            arabicName ?? "",
            string.IsNullOrWhiteSpace(englishName) ? arabicName ?? "" : englishName.Trim(),
            kind,
            SafeVector(markerPosition, Vector3.Zero),
            SafeVector(travelPosition, Vector3.Zero),
            supportsFastTravel && kind == MapLocationKind.Shrine,
            rotation);
    }
}

public static class GameCatalog
{
    private static readonly RegionDefinition[] RegionData =
    [
        new("verdant_reach", "VerdantReach", "فيردانت ريتش", "Verdant Reach", 1, "forest", ["clear", "rain", "fog", "wind"],
            new(.20f,.40f,.28f), new(.34f,.42f,.38f), .006f,
            RegionKind.EnchantedForest, WorldWeather.Clear, "VerdantReach"),
        new("ember_scar", "EmberScar", "ندبة الجمر", "Ember Scar", 3, "volcanic", ["volcanic_ash", "heat_haze", "rift_storm"],
            new(.34f,.12f,.08f), new(.28f,.17f,.14f), .018f,
            RegionKind.VolcanicWastes, WorldWeather.VolcanicAsh, "EmberScar"),
        new("frostveil", "Frostveil", "ستار الصقيع", "Frostveil", 6, "snow", ["snow", "blizzard", "clear"],
            new(.42f,.60f,.72f), new(.40f,.48f,.57f), .012f,
            RegionKind.FrozenHighlands, WorldWeather.Snow, "Frostveil"),
        new("drowned_mire", "DrownedMire", "المستنقع الغارق", "Drowned Mire", 9, "swamp", ["fog", "rain", "toxic_mist"],
            new(.18f,.28f,.20f), new(.22f,.28f,.23f), .025f,
            RegionKind.CursedSwamp, WorldWeather.Fog, "DrownedMire"),
        new("hollow_citadel", "HollowCitadel", "القلعة الجوفاء", "Hollow Citadel", 12, "rift", ["rift_storm", "eclipse", "clear"],
            new(.20f,.12f,.30f), new(.18f,.14f,.23f), .028f,
            RegionKind.RiftCitadel, WorldWeather.RiftStorm, "HollowCitadel")
    ];
    public static readonly IReadOnlyList<RegionDefinition> Regions = new ReadOnlyCollection<RegionDefinition>(RegionData);

    private static readonly Dictionary<string, WeaponDefinition> WeaponData = new()
    {
        ["weapon.training_sword"] = new("weapon.training_sword", "سيف التدريب", "Training Sword",
            "single_sword", 13, 27, 1.25f, 1.45f, 7, .12f, .28f, .13f, .18f, .34f, .62f),
        ["weapon.single_sword"] = new("weapon.single_sword", "سيف منفرد", "Single Sword",
            "single_sword", 13, 27, 1.2f, 1.45f, 7, .12f, .28f, .13f, .19f, .34f, .62f),
        ["weapon.dual_blades"] = new("weapon.dual_blades", "نصلان مزدوجان", "Dual Blades",
            "dual_blades", 8, 18, 1.0f, 1.1f, 5, .07f, .22f, .12f, .14f, .26f, .52f),
        ["weapon.greatsword"] = new("weapon.greatsword", "سيف عظيم", "Greatsword",
            "greatsword", 21, 45, 1.55f, 1.75f, 9, .20f, .36f, .20f, .28f, .48f, .84f),
        ["weapon.spear"] = new("weapon.spear", "رمح", "Spear",
            "spear", 12, 31, 1.1f, 2.1f, 7, .14f, .30f, .12f, .18f, .40f, .72f),
        ["weapon.bow"] = new("weapon.bow", "قوس", "Bow",
            "bow", 14, 34, .8f, 7f, 8, .24f, .40f, .08f, .12f, .46f, .78f),
        ["weapon.energy"] = new("weapon.energy", "سلاح طاقي", "Energy Weapon",
            "energy_weapon", 16, 38, 1.35f, 1.6f, 11, .14f, .32f, .16f, .24f, .38f, .76f)
    };
    public static readonly IReadOnlyDictionary<string, WeaponDefinition> Weapons =
        new ReadOnlyDictionary<string, WeaponDefinition>(WeaponData);

    public static readonly IReadOnlyDictionary<string, ArmourDefinition> Armours =
        new ReadOnlyDictionary<string, ArmourDefinition>(new Dictionary<string, ArmourDefinition>
        {
            ["armour.traveler"] = new("armour.traveler", "درع المسافر", "Traveler's Garb", .08f, 5, 0, 75, 3, .015f, 5),
            ["armour.rootguard"] = new("armour.rootguard", "حارس الجذور", "Rootguard", .18f, 15, 250, 90, 4, .02f, 5),
            ["armour.emberplate"] = new("armour.emberplate", "درع الجمر", "Emberplate", .28f, 22, 500, 120, 5, .02f, 5),
            ["armour.frostweave"] = new("armour.frostweave", "نسج الصقيع", "Frostweave", .22f, 20, 420, 110, 4, .02f, 5),
            ["armour.rift_aegis"] = new("armour.rift_aegis", "درع الصدع", "Rift Aegis", .36f, 35, 1000, 180, 7, .025f, 5)
        });

    public static readonly IReadOnlyDictionary<string, ItemDefinition> Items =
        new ReadOnlyDictionary<string, ItemDefinition>(new Dictionary<string, ItemDefinition>
        {
            ["item.healing_herb"] = new("item.healing_herb", "عشبة شفاء", "Healing Herb", InventoryKind.Consumable, 20, 35, 0),
            ["item.rift_shard"] = new("item.rift_shard", "شظية الصدع", "Rift Shard", InventoryKind.Material, 99, 0, 0),
            ["item.iron_ore"] = new("item.iron_ore", "خام الحديد", "Iron Ore", InventoryKind.Material, 99, 0, 0),
            ["item.frost_essence"] = new("item.frost_essence", "جوهر الصقيع", "Frost Essence", InventoryKind.Material, 99, 0, 0),
            ["item.ember_core"] = new("item.ember_core", "قلب الجمر", "Ember Core", InventoryKind.Material, 99, 0, 0),
            ["item.greater_healing_herb"] = new("item.greater_healing_herb", "جرعة الشفاء الكبرى", "Greater Healing Draught", InventoryKind.Consumable, 10, 80, 0),
            ["item.riftsteel_ingot"] = new("item.riftsteel_ingot", "سبيكة فولاذ الصدع", "Riftsteel Ingot", InventoryKind.Material, 99, 0, 0),
            ["item.rift_elixir"] = new("item.rift_elixir", "إكسير الصدع", "Rift Elixir", InventoryKind.Consumable, 10, 45, 45),
            ["item.ancient_key"] = new("item.ancient_key", "مفتاح الأطلال القديم", "Ancient Ruins Key", InventoryKind.KeyItem, 1, 0, 0),
            ["item.vault_seal_key"] = new("item.vault_seal_key", "مفتاح ختم قبو الفراغ", "Void Vault Seal Key", InventoryKind.KeyItem, 1, 0, 0)
        });

    public static readonly IReadOnlyDictionary<string, CraftingRecipe> Recipes =
        new ReadOnlyDictionary<string, CraftingRecipe>(new Dictionary<string, CraftingRecipe>
        {
            ["recipe.greater_healing"] = new("recipe.greater_healing", "جرعة الشفاء الكبرى", "Greater Healing Draught",
                [new("item.healing_herb", 2), new("item.rift_shard", 1)], "item.greater_healing_herb", 1, 12),
            ["recipe.riftsteel"] = new("recipe.riftsteel", "سبيكة فولاذ الصدع", "Riftsteel Ingot",
                [new("item.iron_ore", 2), new("item.rift_shard", 1)], "item.riftsteel_ingot", 1, 8),
            ["recipe.rift_elixir"] = new("recipe.rift_elixir", "إكسير الصدع", "Rift Elixir",
                [new("item.ember_core", 1), new("item.frost_essence", 1), new("item.rift_shard", 1)], "item.rift_elixir", 1, 20)
        });

    public static readonly IReadOnlyDictionary<string, FormDefinition> Forms =
        new ReadOnlyDictionary<string, FormDefinition>(new Dictionary<string, FormDefinition>
        {
            ["rift_awakening"] = new("rift_awakening", "form.rift_awakening", "يقظة الصدع", "Rift Awakening",
                25, 35, 1.30f, 1.12f, .82f, "", 8f, new(.05f, .90f, .78f), "rift_blast"),
            ["wildheart_ascension"] = new("wildheart_ascension", "form.wildheart_ascension", "ارتقاء القلب البري", "Wildheart Ascension",
                22, 40, 1.55f, 1.05f, .70f, "boss.verdant_guardian", 8f, new(.88f, .32f, .08f), "earthbreaker"),
            ["astral_ascendant"] = new("astral_ascendant", "form.astral_ascendant", "السامي النجمي", "Astral Ascendant",
                20, 48, 1.42f, 1.18f, .76f, "boss.frost_warden", 8f, new(.28f, .48f, 1f), "nova_burst"),
            ["rift_sovereign"] = new("rift_sovereign", "form.rift_sovereign", "سيّد الصدع", "Rift Sovereign",
                18, 60, 1.85f, 1.22f, .62f, "boss.mire_oracle", 8f, new(.86f, .12f, .94f), "void_impact")
        });

    public static readonly IReadOnlyDictionary<string, AbilityDefinition> Abilities =
        new ReadOnlyDictionary<string, AbilityDefinition>(new Dictionary<string, AbilityDefinition>
        {
            ["spiral_core"] = new("spiral_core", "ability.spiral_core", "النواة الحلزونية", "Spiral Core", 18, 4.5f, .6f, .4f, 26, "Projectile", 13),
            ["rift_blast"] = new("rift_blast", "ability.rift_blast", "انفجار الصدع", "Rift Blast", 22, 5, 2.5f, 2.1f, 34, "ForwardBlast", 12),
            ["shadow_flash"] = new("shadow_flash", "ability.shadow_flash", "وميض الظل", "Shadow Flash", 24, 6, .5f, 2.1f, 39, "DashStrike", 14, 6.2f),
            ["earthbreaker"] = new("earthbreaker", "ability.earthbreaker", "كاسر الأرض", "Earthbreaker", 30, 7, 1.8f, 3, 48, "GroundShockwave", 12),
            ["astral_edge"] = new("astral_edge", "ability.astral_edge", "النصل النجمي", "Astral Edge", 28, 11, 0, 1, 0, "WeaponEnhancement", 14, 0, 9, 1.65f, 9),
            ["nova_burst"] = new("nova_burst", "ability.nova_burst", "انفجار نوفا", "Nova Burst", 42, 9, 2.8f, 3.4f, 64, "RadialBurst", 12),
            ["celestial_spear"] = new("celestial_spear", "ability.celestial_spear", "الرمح السماوي", "Celestial Spear", 38, 9, .7f, .3f, 62, "PiercingProjectile", 22, 0, 0, 1, 0, 0, 4),
            ["void_impact"] = new("void_impact", "ability.void_impact", "صدمة الفراغ", "Void Impact", 55, 12, 3.2f, 3.8f, 82, "DelayedImpact", 12, 0, 0, 1, 0, 1.1f)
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

    private static IReadOnlyList<BossAttackPatternDefinition> CreateOriginalBossPatterns(string bossId) =>
    [
        new($"{bossId}.sweep", BossAttackStyle.MeleeSweep,
            0f, 4.2f, 24f, 2.2f, .85f, .7f, 2.8f, 11f),
        new($"{bossId}.shockwave", BossAttackStyle.GroundShockwave,
            0f, 8f, 32f, 4.4f, 1.25f, 1f, 5.4f, 11f),
        new($"{bossId}.rift_projectile", BossAttackStyle.RiftProjectile,
            4f, 20f, 27f, 1.2f, .9f, .8f, 4.3f, 13f)
    ];

    public static readonly IReadOnlyList<BossDefinition> Bosses = new ReadOnlyCollection<BossDefinition>(
    [
        new("boss.verdant_guardian", "verdant_reach", "حارس الجذور القديمة", "Guardian of Ancient Roots",
            850, 2.5f, 3f, 240, .68f, .32f, CreateOriginalBossPatterns("boss.verdant_guardian")),
        new("boss.ember_tyrant", "ember_scar", "طاغية الجمر", "Ember Tyrant",
            1250, 2.8f, 3.2f, 420, .68f, .32f, CreateOriginalBossPatterns("boss.ember_tyrant")),
        new("boss.frost_warden", "frostveil", "حارس الصقيع", "Frost Warden",
            1500, 2.2f, 3.4f, 600, .68f, .32f, CreateOriginalBossPatterns("boss.frost_warden")),
        new("boss.mire_oracle", "drowned_mire", "عرّافة المستنقع", "Mire Oracle",
            1850, 2.1f, 3.5f, 820, .68f, .32f, CreateOriginalBossPatterns("boss.mire_oracle")),
        new("boss.rift_sovereign", "hollow_citadel", "سيّد الصدع", "Rift Sovereign",
            2600, 3f, 3.8f, 1400, .68f, .32f, CreateOriginalBossPatterns("boss.rift_sovereign"))
    ]);

    public static readonly IReadOnlyDictionary<string, SkillDefinition> Skills =
        new ReadOnlyDictionary<string, SkillDefinition>(new Dictionary<string, SkillDefinition>
        {
            // PHYSICAL COMBAT — five linked nodes: raw force, speed and finishers.
            ["skill.physical.power_strike"] = new("skill.physical.power_strike", "ضربة حاسمة", "Mighty Strike", SkillCategory.PhysicalCombat, 1, 1, "", 1.05f, 1, 0, 0, "تزيد ضرر الضربات المباشرة.", "Increases direct attack damage."),
            ["skill.physical.heavy_hands"] = new("skill.physical.heavy_hands", "قبضة المدمّر", "Heavy Hands", SkillCategory.PhysicalCombat, 4, 1, "skill.physical.power_strike", 1.07f, 1, 0, 0, "تضاعف قوة الضربات الثقيلة.", "Increases heavy-attack damage.", StaminaCostMultiplier: .97f),
            ["skill.physical.flowing_combo"] = new("skill.physical.flowing_combo", "سلسلة منسابة", "Flowing Combo", SkillCategory.PhysicalCombat, 8, 2, "skill.physical.heavy_hands", 1.02f, 1, 0, 0, "تسرّع نوافذ الهجوم وتزيد ضرر السلاسل.", "Speeds attack windows and strengthens combo chains.", AttackSpeedMultiplier: 1.08f),
            ["skill.physical.executioner"] = new("skill.physical.executioner", "ضربة الإعدام", "Executioner", SkillCategory.PhysicalCombat, 14, 2, "skill.physical.flowing_combo", 1, 1, 0, 0, "تمنح فرصة إضافية للضربات الحرجة.", "Adds a chance to land critical strikes.", CriticalChanceBonus: .07f),
            ["skill.physical.unbroken_assault"] = new("skill.physical.unbroken_assault", "هجوم لا ينكسر", "Unbroken Assault", SkillCategory.PhysicalCombat, 22, 3, "skill.physical.executioner", 1.09f, 1, 0, 0, "يزيد الضرر ويقلل كلفة جهد الهجوم.", "Increases damage while reducing stamina costs.", StaminaCostMultiplier: .94f),

            // WEAPON MASTERY — weapon discipline, precision and attack rhythm.
            ["skill.weapon.discipline"] = new("skill.weapon.discipline", "إتقان السلاح", "Weapon Discipline", SkillCategory.WeaponMastery, 2, 1, "", 1.08f, 1, 0, 0, "تحسن إتقانك لكل أنواع الأسلحة.", "Improves damage with all weapon types."),
            ["skill.weapon.edge_precision"] = new("skill.weapon.edge_precision", "حدّ دقيق", "Edge Precision", SkillCategory.WeaponMastery, 7, 1, "skill.weapon.discipline", 1, 1, 0, 0, "ترفع دقة الضربات وفرصة الإصابة الحرجة.", "Improves precision and critical-strike chance.", CriticalChanceBonus: .04f),
            ["skill.weapon.weapon_rhythm"] = new("skill.weapon.weapon_rhythm", "إيقاع السلاح", "Weapon Rhythm", SkillCategory.WeaponMastery, 12, 2, "skill.weapon.edge_precision", 1, 1, 0, 0, "تقلل زمن التحضير والتعافي بين الضربات.", "Reduces attack wind-up and recovery.", AttackSpeedMultiplier: 1.06f),
            ["skill.weapon.heavy_training"] = new("skill.weapon.heavy_training", "تدريب الأسلحة الثقيلة", "Heavy Weapon Conditioning", SkillCategory.WeaponMastery, 18, 2, "skill.weapon.weapon_rhythm", 1.04f, 1, 0, 0, "تقلل الجهد المستهلك في القتال المسلح.", "Reduces exertion spent on weapon attacks.", StaminaCostMultiplier: .90f),
            ["skill.weapon.master_of_arms"] = new("skill.weapon.master_of_arms", "سيّد الأسلحة", "Master of Arms", SkillCategory.WeaponMastery, 28, 3, "skill.weapon.heavy_training", 1.12f, 1, 0, 0, "تجمع بين الضرر والسرعة في جميع الأسلحة.", "Combines damage and speed across every weapon.", AttackSpeedMultiplier: 1.04f),

            // ENERGY TECHNIQUES — capacity, efficiency, regeneration and cooldown.
            ["skill.energy.flow"] = new("skill.energy.flow", "تدفق الطاقة", "Energy Flow", SkillCategory.EnergyTechniques, 2, 1, "", 1, 1, 0, 20, "تزيد الحد الأقصى لطاقة الصدع.", "Increases maximum Rift energy."),
            ["skill.energy.efficient_channel"] = new("skill.energy.efficient_channel", "قناة مقتصدة", "Efficient Channel", SkillCategory.EnergyTechniques, 6, 1, "skill.energy.flow", 1, 1, 0, 0, "تقلل الطاقة اللازمة لإطلاق التقنيات.", "Reduces the energy cost of abilities.", EnergyCostMultiplier: .92f),
            ["skill.energy.rapid_channel"] = new("skill.energy.rapid_channel", "قناة متسارعة", "Rapid Channel", SkillCategory.EnergyTechniques, 11, 2, "skill.energy.efficient_channel", 1, 1, 0, 12, "تزيد استعادة طاقة الصدع.", "Improves Rift-energy recovery.", EnergyRegenerationMultiplier: 1.18f),
            ["skill.energy.arc_mastery"] = new("skill.energy.arc_mastery", "إتقان القوس الطاقي", "Arc Mastery", SkillCategory.EnergyTechniques, 18, 2, "skill.energy.rapid_channel", 1, 1, 0, 0, "تقلل زمن إعادة تجهيز التقنيات.", "Reduces ability cooldowns.", AbilityCooldownMultiplier: .92f),
            ["skill.energy.void_reservoir"] = new("skill.energy.void_reservoir", "خزان الفراغ", "Void Reservoir", SkillCategory.EnergyTechniques, 30, 3, "skill.energy.arc_mastery", 1, 1, 0, 28, "يوسّع مخزون الطاقة ويجعل التقنيات أكفأ.", "Expands energy reserves and improves ability efficiency.", EnergyCostMultiplier: .95f),

            // TRANSFORMATION MASTERY — stronger, longer and more efficient forms.
            ["skill.transformation.resonance"] = new("skill.transformation.resonance", "رنين التحول", "Transformation Resonance", SkillCategory.TransformationMastery, 4, 2, "skill.energy.flow", 1, 1, 0, 0, "تقوي ضرر التحولات وتتطلب تدفق الطاقة.", "Strengthens transformation damage; requires Energy Flow.", TransformationDamageMultiplier: 1.08f),
            ["skill.transformation.extended_form"] = new("skill.transformation.extended_form", "امتداد الهيئة", "Extended Form", SkillCategory.TransformationMastery, 10, 1, "skill.transformation.resonance", 1, 1, 0, 0, "تطيل مدة بقاء التحول.", "Extends transformation duration.", TransformationDurationMultiplier: 1.15f),
            ["skill.transformation.adaptive_form"] = new("skill.transformation.adaptive_form", "هيئة متكيّفة", "Adaptive Form", SkillCategory.TransformationMastery, 17, 2, "skill.transformation.extended_form", 1, 1.05f, 0, 0, "تحسن حركة البطل وقوة التحول معاً.", "Improves movement and transformation power.", TransformationDamageMultiplier: 1.06f),
            ["skill.transformation.sovereign_form"] = new("skill.transformation.sovereign_form", "هيئة السيادة", "Sovereign Form", SkillCategory.TransformationMastery, 26, 3, "skill.transformation.adaptive_form", 1, 1, 0, 0, "تزيد ضرر التحولات وتقلل كلفة تفعيلها.", "Increases form damage and reduces activation cost.", TransformationDamageMultiplier: 1.12f, EnergyCostMultiplier: .96f),
            ["skill.transformation.rift_convergence"] = new("skill.transformation.rift_convergence", "تجلّي الصدع", "Rift Convergence", SkillCategory.TransformationMastery, 40, 4, "skill.transformation.sovereign_form", 1, 1, 0, 16, "تطيل التحول وتزيد قوته وتسرّع تقنياته.", "Extends and empowers forms while accelerating techniques.", TransformationDurationMultiplier: 1.12f, TransformationDamageMultiplier: 1.10f, AbilityCooldownMultiplier: .96f),

            // DEFENCE — health, mitigation, recovery and parry mastery.
            ["skill.defence.stalwart"] = new("skill.defence.stalwart", "الثبات", "Stalwart Defence", SkillCategory.Defence, 1, 1, "", 1, 1, 25, 0, "تزيد الحد الأقصى للصحة.", "Increases maximum health."),
            ["skill.defence.iron_skin"] = new("skill.defence.iron_skin", "جلد فولاذي", "Iron Skin", SkillCategory.Defence, 6, 1, "skill.defence.stalwart", 1, 1, 0, 0, "تخفف الضرر الواصل من الأعداء.", "Reduces incoming damage.", DamageReductionBonus: .04f),
            ["skill.defence.second_wind"] = new("skill.defence.second_wind", "النَفَس الثاني", "Second Wind", SkillCategory.Defence, 12, 2, "skill.defence.iron_skin", 1, 1, 0, 0, "تزيد فاعلية الشفاء واستعادة العافية.", "Improves all healing received.", HealingMultiplier: 1.18f),
            ["skill.defence.perfect_guard"] = new("skill.defence.perfect_guard", "حارس اللحظة", "Perfect Guard", SkillCategory.Defence, 20, 2, "skill.defence.second_wind", 1, 1, 0, 0, "يوسّع نافذة الصد المثالي.", "Widens the perfect-parry timing window.", ParryWindowBonus: .07f),
            ["skill.defence.bulwark"] = new("skill.defence.bulwark", "حصن الصدع", "Rift Bulwark", SkillCategory.Defence, 32, 3, "skill.defence.perfect_guard", 1, 1, 45, 0, "تزيد الصحة وتمنح تخفيفاً إضافياً للضرر.", "Adds health and further damage mitigation.", DamageReductionBonus: .05f),

            // MOBILITY — faster traversal, longer dodges and sustained exertion.
            ["skill.mobility.wind_step"] = new("skill.mobility.wind_step", "خطوة الريح", "Wind Step", SkillCategory.Mobility, 1, 1, "", 1, 1.08f, 0, 0, "تحسن سرعة الحركة والتنقل.", "Improves movement speed and mobility."),
            ["skill.mobility.light_feet"] = new("skill.mobility.light_feet", "خطوات خفيفة", "Light Feet", SkillCategory.Mobility, 6, 1, "skill.mobility.wind_step", 1, 1.02f, 0, 0, "تقلل فترة الانتظار بين مراوغاتك.", "Reduces the cooldown between dodges.", DodgeCooldownMultiplier: .90f),
            ["skill.mobility.long_stride"] = new("skill.mobility.long_stride", "خطوة بعيدة", "Long Stride", SkillCategory.Mobility, 12, 2, "skill.mobility.light_feet", 1, 1.04f, 0, 0, "تزيد مسافة المراوغة وسرعة اجتياز العالم.", "Extends dodge distance and traversal speed.", DodgeDistanceMultiplier: 1.18f),
            ["skill.mobility.tireless"] = new("skill.mobility.tireless", "لا يعرف التعب", "Tireless", SkillCategory.Mobility, 19, 2, "skill.mobility.long_stride", 1, 1, 0, 0, "يسرّع استعادة القدرة على التحمل ويقلل استهلاكها.", "Improves stamina recovery and reduces exertion costs.", StaminaRegenerationMultiplier: 1.20f, StaminaCostMultiplier: .95f),
            ["skill.mobility.phantom_step"] = new("skill.mobility.phantom_step", "خطوة الشبح", "Phantom Step", SkillCategory.Mobility, 30, 3, "skill.mobility.tireless", 1, 1.06f, 0, 0, "تضاعف كفاءة المراوغة وتقلل زمن انتظارها.", "Greatly improves dodge range and recovery.", DodgeCooldownMultiplier: .82f, DodgeDistanceMultiplier: 1.15f)
        });

    public static readonly IReadOnlyList<string> SkillTrees =
        ["physical_combat", "weapon_mastery", "energy_techniques", "transformation_mastery", "defence", "mobility"];

    public static readonly IReadOnlyList<QuestDefinition> QuestList =
    [
        new("quest.first_echoes", "أولى الأصداء", "First Echoes",
            "استكشف الغابة واكتشف مصدر الهمسات التي تتردد بين الأطلال.",
            "Explore the forest and discover the source of the whispers among the ruins.",
            [
                new("first_echoes.defeat_stalkers", "combat.enemy_defeated", "اهزم مخلوقين من مخلوقات الصدع", "Defeat two creatures of the Rift", 2),
                new("first_echoes.open_cache", "world.treasure_opened", "افتح صندوق الكنز القديم", "Open the ancient treasure cache", 1)
            ], 90, 80),
        new("quest.rift_hunt", "صيد الصدع", "Rift Hunt",
            "يهدد الصيادون قرب الأطلال. خفف أعداد المخلوقات قبل حلول الظلام.",
            "Rift creatures threaten the ruins. Reduce their numbers before nightfall.",
            [new("rift_hunt.defeat_stalkers", "combat.enemy_defeated", "اقضِ على مخلوقين إضافيين من الصدع", "Hunt two additional Rift creatures", 2)], 75, 60),
        new("quest.shards_for_scholar", "عينات من الصدع", "Shards for the Scholar",
            "تحتاج الباحثة إلى عينات مستقرة لفهم أثر الصدع على الغابة.",
            "The scholar needs stable samples to understand the Rift's effect on the forest.",
            [new("shards.collect_rift", "world.resource_gathered.item.rift_shard", "اجمع شظيتي صدع من الغابة", "Gather two Rift Shards from the forest", 2)], 65, 45),
        new("quest.old_bridge", "درب الخرائط القديم", "The Old Cartographer's Trail",
            "تقول الخرائط إن جسراً قديماً يربط أطلال الغابة بممر أبعد.",
            "The maps say an old bridge connects the forest ruins to a distant pass.",
            [new("old_bridge.discover", "world.location_discovered.loc.verdant.bridge", "اكتشف الجسر الحجري القديم شمال الغابة", "Discover the ancient stone bridge in the northern forest", 1)], 55, 40),
        new("quest.ember.ashen_forge", "قلب المسبك", "Heart of the Forge",
            "أعد الحياة إلى المسبك القديم في ندبة الجمر.", "Restore the ancient forge in Ember Scar.",
            [new("ember.collect_cores", "world.resource_gathered.region.ember.item.ember_core", "اجمع قلبين من الجمر في ندبة الجمر", "Gather two Ember Cores in Ember Scar", 2),
             new("ember.find_forge", "world.location_discovered.loc.ember.ashen_forge", "اكتشف مسبك الرماد", "Discover the Ashen Forge", 1)], 120, 100),
        new("quest.frost.blueglass_cavern", "أصداء تحت الجليد", "Echoes Beneath the Ice",
            "اقتفِ أثر الحراس المفقودين في فروستفيل.", "Follow the lost watchers' trail in Frostveil.",
            [new("frost.collect_essence", "world.resource_gathered.region.frost.item.frost_essence", "اجمع جوهرين من الصقيع في فروستفيل", "Gather two Frost Essences in Frostveil", 2),
             new("frost.find_cavern", "world.location_discovered.loc.frost.blueglass_cavern", "اكتشف كهف الزجاج الأزرق", "Discover the Blueglass Cavern", 1)], 145, 120),
        new("quest.mire.drowned_chapel", "أنوار المستنقع", "Lanterns in the Mire",
            "أعد الشظايا إلى دليل العبّارة واكشف سر المعبد.", "Return the shards to the ferryman and uncover the chapel's secret.",
            [new("mire.collect_shards", "world.resource_gathered.region.mire.item.rift_shard", "اجمع شظيتين من الصدع في المستنقع", "Gather two Rift Shards in the Mire", 2),
             new("mire.find_chapel", "world.location_discovered.loc.mire.drowned_chapel", "اكتشف معبد الماء الغارق", "Discover the Drowned Chapel", 1)], 170, 140),
        new("quest.citadel.void_vault", "ختم الفراغ الأخير", "The Final Void Seal",
            "اجمع شظية الصدع، وابحث في أرشيف الرماد عن مفتاح الختم، ثم افتح قبو الفراغ لإتمام الطقس.",
            "Gather a Rift Shard, recover the seal key from the Ashen Archive, then open the Void Vault to complete the rite.",
            [new("citadel.collect_shard", "world.resource_gathered.region.citadel.item.rift_shard", "اجمع شظية صدع واحدة من القلعة", "Gather one Rift Shard in the Citadel", 1),
             new("citadel.find_archive", "world.location_discovered.loc.citadel.ashen_archive", "اكتشف أرشيف الرماد", "Discover the Ashen Archive", 1),
             new("citadel.obtain_seal_key", "world.item_acquired.item.vault_seal_key", "استعد مفتاح ختم قبو الفراغ من صندوق الأرشيف", "Recover the Void Vault Seal Key from the archive cache", 1),
             new("citadel.find_vault", "world.location_discovered.loc.citadel.void_vault", "اكتشف قبو الفراغ", "Discover the Void Vault", 1),
             new("citadel.open_vault", "world.door_opened.door.citadel.void_vault_seal", "افتح بوابة قبو الفراغ بمفتاح الختم", "Open the Void Vault gate with the Seal Key", 1)], 220, 180),
        new("quest.verdant.roots_that_remember", "جذور تتذكّر", "Roots That Remember",
            "تقول الحكايات إن كهف الجذور يحفظ ذاكرة الغابة. اجمع الأعشاب وافتح طريقه قبل أن تخبو الهمسات.",
            "The Rootbound Cavern is said to preserve the forest's memory. Gather healing herbs and find its entrance before the whispers fade.",
            [new("alen.gather_herbs", "world.resource_gathered.item.healing_herb", "اجمع عشبتين للشفاء", "Gather two healing herbs", 2),
             new("alen.find_cavern", "world.location_discovered.loc.verdant.rootbound_cavern", "اكتشف كهف الجذور", "Discover the Rootbound Cavern", 1)], 85, 70),
        new("quest.ember.ashen_pottery", "فخار من رماد الجبل", "Kiln Beneath the Ash",
            "يحتاج باران إلى خام الجمر النقي ليعيد بناء فرن الفخار قرب منجم الأوبسيديان.",
            "Baran needs pure ember ore to rebuild his pottery kiln beside the Obsidian Mine.",
            [new("baran.find_mine", "world.location_discovered.loc.ember.obsidian_mine", "اكتشف منجم الأوبسيديان", "Discover the Obsidian Mine", 1),
             new("baran.gather_cores", "world.resource_gathered.region.ember.item.ember_core", "اجمع قلبين من الجمر", "Gather two Ember Cores", 2)], 110, 95),
        new("quest.frost.windward_records", "سجلّات الريح الباردة", "Records of the North Wind",
            "تريد هيليا أن تحفظ أنماط الريح قبل أن تطمس العاصفة آثار الحراس.",
            "Helia wants to record the wind patterns before the blizzard erases the watchers' traces.",
            [new("helia.find_observatory", "world.location_discovered.loc.frost.windward_observatory", "اكتشف مرصد الرياح", "Discover the Windward Observatory", 1),
             new("helia.find_cavern", "world.location_discovered.loc.frost.blueglass_cavern", "عد إلى كهف الزجاج الأزرق", "Return to the Blueglass Cavern", 1)], 125, 105),
        new("quest.mire.last_lantern", "الفانوس الأخير", "The Last Lantern",
            "انطفأت مصابيح العبّارة القديمة. أشعل نار المخيم وابحث عن العبّارة الغارقة لتعيد الأمان إلى الطريق.",
            "The old ferry lanterns have gone dark. Rest at a campfire and find the Sunken Ferry to make the crossing safe again.",
            [new("sada.light_campfire", "world.campfire_used", "استرح عند نار المخيم", "Rest at a campfire", 1),
             new("sada.find_ferry", "world.location_discovered.loc.mire.sunken_ferry", "اكتشف عبّارة الغارقين", "Discover the Sunken Ferry", 1)], 150, 125),
        new("quest.citadel.names_in_ash", "أسماء في الرماد", "Names Written in Ash",
            "اختفت أسماء الحراس من السجل. ابحث في الأرشيف وفعّل آلية الختم لتكشف من محاها.",
            "The watcher's names have vanished from the records. Search the archive and activate the seal mechanism to learn who erased them.",
            [new("orin.find_archive", "world.location_discovered.loc.citadel.ashen_archive", "اكتشف أرشيف الرماد", "Discover the Ashen Archive", 1),
             new("orin.activate_mechanism", "world.mechanism_activated", "فعّل آلية أثرية واحدة", "Activate one ancient mechanism", 1)], 180, 150),
        new("quest.event.verdant.willowhaven_storm", "عاصفة الجذور", "Roots in the Storm",
            "استجب لنداء ويلوهيفن عندما تشتد أمطار الصدع، ثم احمِ القرية حتى تهدأ العاصفة.",
            "Answer Willowhaven's call when the Rift rain intensifies, then protect the village until the storm passes.",
            [new("event.verdant.begin", "world.regional_event.started.region.verdant_reach", "ابدأ الدفاع عن ويلوهيفن أثناء الطقس المضطرب", "Begin defending Willowhaven during severe weather", 1),
             new("event.verdant.protect", "world.village_protected.verdant_reach", "احمِ ويلوهيفن من موجات الصدع", "Protect Willowhaven from the Rift waves", 1)], 45, 30),
        new("quest.event.ember.ashfall_rescue", "نجدة مخيم الرماد", "Rescue at Ashfall",
            "افتح طريق الإخلاء عبر سحب الرماد وأوقف المهاجمين قبل وصولهم إلى المخيم.",
            "Open an evacuation route through the ash clouds and stop the attackers before they reach the camp.",
            [new("event.ember.begin", "world.regional_event.started.region.ember_scar", "ابدأ نجدة مخيم آشْفول أثناء عاصفة الرماد", "Begin the Ashfall rescue during the ash storm", 1),
             new("event.ember.protect", "world.village_protected.ember_scar", "احمِ مخيم آشْفول من المهاجمين", "Protect Ashfall Camp from the attackers", 1)], 60, 45),
        new("quest.event.frost.frostholm_whiteout", "نداء فروستهولم", "Frostholm's Distress Call",
            "تعقب نداء الاستغاثة وسط العاصفة البيضاء وأعد الأمان إلى ملاذ فروستهولم.",
            "Follow the distress call through the whiteout and restore safety to Frostholm Refuge.",
            [new("event.frost.begin", "world.regional_event.started.region.frostveil", "ابدأ إنقاذ ملاذ فروستهولم أثناء العاصفة", "Begin rescuing Frostholm Refuge during the blizzard", 1),
             new("event.frost.protect", "world.village_protected.frostveil", "احمِ الملاذ وأعد الناجين", "Defend the refuge and bring the survivors home", 1)], 70, 55),
        new("quest.event.mire.reedwater_lanterns", "فوانيس ريدووتر", "The Reedwater Lanterns",
            "أعد إشعال فوانيس المرسى وطهّر الطريق من الضباب السام والمخلوقات المتسللة.",
            "Relight the landing lanterns and clear the route of toxic mist and lurking creatures.",
            [new("event.mire.begin", "world.regional_event.started.region.drowned_mire", "ابدأ تطهير مرسى ريدووتر أثناء الضباب", "Begin clearing Reedwater Landing during the mist", 1),
             new("event.mire.protect", "world.village_protected.drowned_mire", "احمِ المرسى وأعد الطريق الآمن", "Protect the landing and restore the safe route", 1)], 80, 65),
        new("quest.event.citadel.last_vigil_siege", "الحصار الأخير", "The Last Vigil Siege",
            "اصمد أمام صدع الكسوف وأنقذ آخر مأوى للحراسة قبل انهياره.",
            "Hold against the eclipse breach and save the last watch refuge before it falls.",
            [new("event.citadel.begin", "world.regional_event.started.region.hollow_citadel", "ابدأ الدفاع عن مأوى الحراسة الأخيرة", "Begin defending the Last Vigil refuge", 1),
             new("event.citadel.protect", "world.village_protected.hollow_citadel", "اصمد أمام موجات الصدع واحمِ الناجين", "Survive the Rift waves and protect the survivors", 1)], 100, 85)
    ];
    public static readonly IReadOnlyDictionary<string, QuestDefinition> Quests =
        new ReadOnlyDictionary<string, QuestDefinition>(QuestList.ToDictionary(q => q.Id));

    private static IReadOnlyDictionary<string, DialogueNodeDefinition> BuildDialogueGraph(
        params DialogueNodeDefinition[] nodes) =>
        new ReadOnlyDictionary<string, DialogueNodeDefinition>(
            nodes.ToDictionary(node => node.Id, StringComparer.Ordinal));

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> MiraDialogueGraph =
        BuildDialogueGraph(
            new("mira_intro",
                new("قبل أن نبدأ، أريد أن أعرف كيف وصلت إلى هنا. هل سمعت صوت الصدع؟",
                    "Before we begin, I need to know how you reached us. Did you hear the Rift speaking?",
                    "concerned"),
                [
                    new("mira_trust", "أخبرها بما سمعته", "Tell her what you heard", "mira_truth",
                        [new(DialogueConditionType.PersistentFlagNotSet, "story.mira.trust")],
                        [new(DialogueEffectType.SetPersistentFlag, "story.mira.trust")]),
                    new("mira_question", "اسألها عمّا يريده الصدع", "Ask what the Rift wants", "mira_warning", [], []),
                    new("mira_leave", "لست مستعداً للكلام الآن", "I am not ready to talk", "mira_wait", [], [])
                ]),
            new("mira_truth",
                new("إذن لم يكن الصوت وهماً. الصدع يعرف العلامة التي تحملها، لكنه لا يعرف ما ستختار أن تفعله بها.",
                    "Then the voice was real. The Rift knows the mark you carry, but it does not know what you will choose to do with it.",
                    "surprised"),
                [
                    new("mira_ask_mark", "ما أصل هذه العلامة؟", "Where did the mark come from?", "mira_mark", [], []),
                    new("mira_accept_path", "أريد أن أساعد الغابة", "I want to help the forest", "mira_offer", [], [])
                ]),
            new("mira_trusted_return",
                new("لقد عدت. بعد ما شاركتني به، أستطيع أن أريك ما أخفاه الحراس عن بقية أهل الغابة.",
                    "You have returned. After what you shared with me, I can show you what the wardens hid from the rest of the forest."),
                [
                    new("mira_return_mark", "أرني سجل الحراس", "Show me the wardens' record", "mira_mark", [], []),
                    new("mira_return_offer", "لنؤمّن الطريق أولاً", "Let us secure the path first", "mira_offer", [], [])
                ]),
            new("mira_warning",
                new("الصدع لا يطلب شيئاً بصوت واحد. إنه يعرض عليك ما تريد سماعه، ثم يتركك تدفع الثمن.",
                    "The Rift does not ask for one thing in one voice. It offers what you want to hear, then leaves you to pay the price.",
                    "concerned"),
                [
                    new("mira_prepare", "سأتعلم كيف أواجهه", "I will learn how to face it", "mira_offer", [], []),
                    new("mira_wait", "أحتاج إلى وقت", "I need more time", "mira_wait", [], [])
                ]),
            new("mira_mark",
                new("كانت العلامة على حراس الأطلال قبل أن يولد هذا الجيل. سأخبرك بما نعرفه، لكن عليك أولاً أن تثبت أنك لن تهرب.",
                    "The mark belonged to the ruin wardens long before this generation. I will tell you what we know, but first you must prove you will not run."),
                [], "mira_offer"),
            new("mira_offer",
                new("هناك مخلوقات تحاصر الطريق وصندوق قديم يحمل مؤناً. ساعدني على تأمينهما، وسأكشف لك أول سجلّ للعلامة.",
                    "Creatures are closing in on the path, and an old cache holds supplies. Secure both, and I will show you the first record of the mark.",
                    "concerned"),
                [], "", true, true),
            new("mira_wait",
                new("سأبقى هنا. عندما تكون مستعداً، عد إليّ؛ فالغابة لا تنسى من يحاول حمايتها.",
                    "I will remain here. When you are ready, return to me. The forest remembers those who try to protect it."),
                [], "", true, false)
        );

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> SaharDialogueGraph =
        BuildDialogueGraph(
            new("sahar_intro",
                new("لا أدرس الشظايا من بعيد. كل عينة تحمل ذاكرة مختلفة، وبعضها يغيّر من يلمسها.",
                    "I cannot study the shards from a distance. Every sample carries a different memory, and some change whoever touches them."),
                [
                    new("sahar_show_sample", "أعطها شظية لتحليلها", "Give her a shard to examine", "sahar_sample",
                        [
                            new(DialogueConditionType.HasItem, "item.rift_shard", 1),
                            new(DialogueConditionType.PersistentFlagNotSet, "story.sahar.sample_examined")
                        ],
                        [
                            new(DialogueEffectType.RemoveItem, "item.rift_shard", 1),
                            new(DialogueEffectType.AddCurrency, "", 18),
                            new(DialogueEffectType.SetPersistentFlag, "story.sahar.sample_examined")
                        ]),
                    new("sahar_ask_origin", "اسألها عن مصدر الشظايا", "Ask where the shards come from", "sahar_origin", [], []),
                    new("sahar_leave", "اتركها تتابع بحثها", "Let her continue researching", "sahar_exit", [], [])
                ]),
            new("sahar_sample",
                new("هذه ليست شظية عادية. نمطها يطابق نقشاً في عمق الأطلال. خذ المقابل، لكن لا تجمع عينات أخرى دون حذر.",
                    "This is no ordinary shard. Its pattern matches an inscription deep in the ruins. Take this payment, but do not gather more samples carelessly.",
                    "surprised"),
                [], "", true, true),
            new("sahar_origin",
                new("أظن أن الشظايا ليست حجارة؛ إنها أجزاء من ذاكرة مكان انقسم إلى خمس مناطق. لا أملك الدليل الكامل بعد.",
                    "I suspect the shards are not stones. They are fragments of a memory belonging to a place split into five regions. I do not have the full proof yet."),
                [], "sahar_offer"),
            new("sahar_offer",
                new("أحتاج عينتين من الغابة لأقارن النمط. إن ساعدتني، فسأشاركك ما تكشفه سجلات الأطلال.",
                    "I need two samples from the forest to compare the pattern. Help me, and I will share what the ruin records reveal."),
                [], "", true, true),
            new("sahar_exit",
                new("سأعود إلى سجلاتي. لا تلمس الشظايا البنفسجية بيدك العارية.",
                    "I will return to my records. Do not touch the violet shards with your bare hands."),
                [], "", true, false)
        );

    private static DialogueCondition[] CampaignFinaleUnlockConditions() =>
    [
        new(DialogueConditionType.BossDefeated, "boss.rift_sovereign"),
        new(DialogueConditionType.QuestCompleted, "quest.citadel.void_vault")
    ];

    private static DialogueCondition[] CampaignEndingChoiceConditions(string? endingId = null)
    {
        var conditions = CampaignEndingCatalog.All
            .Select(ending => new DialogueCondition(
                DialogueConditionType.PersistentFlagNotSet, ending.PersistentFlag))
            .ToList();

        if (!string.IsNullOrWhiteSpace(endingId))
        {
            conditions.AddRange(CampaignEndingCatalog.RequiredStoryEvidence(endingId)
                .Select(flag => new DialogueCondition(
                    DialogueConditionType.PersistentFlagSet, flag)));
        }

        return conditions.ToArray();
    }

    private static DialogueCondition[] RecordedCampaignEndingConditions(string selectedFlag) =>
        new[]
        {
            new DialogueCondition(DialogueConditionType.PersistentFlagSet, selectedFlag)
        }.Concat(CampaignEndingCatalog.All
            .Where(ending => ending.PersistentFlag != selectedFlag)
            .Select(ending => new DialogueCondition(
                DialogueConditionType.PersistentFlagNotSet, ending.PersistentFlag)))
            .ToArray();

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> OrinDialogueGraph =
        BuildDialogueGraph(
            new("orin_intro",
                new("السجل يكتب نفسه أحياناً. هل رأيت اسماً يختفي من العالم ثم يعود؟",
                    "The ledger sometimes writes itself. Have you seen a name disappear from the world, then return?"),
                [
                    new("orin_record", "أخبره بما عثرت عليه في الأطلال", "Tell him what you found in the ruins", "orin_record",
                        [new(DialogueConditionType.PersistentFlagSet, "story.mira.trust")],
                        [new(DialogueEffectType.SetPersistentFlag, "story.orin.shared_record")]),
                    new("orin_boss", "اسأله عن سيد الصدع", "Ask about the Rift Sovereign", "orin_sovereign",
                        [.. CampaignFinaleUnlockConditions(), .. CampaignEndingChoiceConditions()], []),
                    new("orin_boss_ending_seal", "اقرأ خاتمة حارس الختم", "Read the Keeper of the Seal epilogue", "orin_ending_seal",
                        [.. CampaignFinaleUnlockConditions(), .. RecordedCampaignEndingConditions(CampaignEndingCatalog.SealRestoredFlag)], []),
                    new("orin_boss_ending_names", "اقرأ خاتمة الأسماء المحرّرة", "Read the Names Set Free epilogue", "orin_ending_names",
                        [.. CampaignFinaleUnlockConditions(), .. RecordedCampaignEndingConditions(CampaignEndingCatalog.NamesFreedFlag)], []),
                    new("orin_boss_ending_rift", "اقرأ خاتمة سيادة الصدع", "Read the Sovereign of the Rift epilogue", "orin_ending_rift",
                        [.. CampaignFinaleUnlockConditions(), .. RecordedCampaignEndingConditions(CampaignEndingCatalog.RiftBoundFlag)], []),
                    new("orin_leave", "لا تشاركه أسرارك", "Keep your secrets", "orin_exit", [], [])
                ]),
            new("orin_record",
                new("إذن ما قرأته صحيح. سأفتح لك هامش السجل المحظور؛ لكنه لن يظهر على الخريطة حتى تكتشف أرشيف الرماد.",
                    "Then what you read is true. I will open the margin of the forbidden ledger, but it will not appear on your map until you discover the Ashen Archive."),
                [
                    new("orin_accept_record", "افتح السجل المحظور", "Open the forbidden ledger", "orin_revelation", [],
                        [new(DialogueEffectType.SetPersistentFlag, "story.orin.forbidden_ledger")])
                ]),
            new("orin_sovereign",
                new("أسقطت سيّد الصدع، لكن مصير القوة والأسماء التي ابتلعها ما زال بين يديك. إعادة الختم متاحة؛ أما تحرير الأسماء فيحتاج شهادات ميرا وسحر وإيرا وسليم وفيرا، وحمل قوة الصدع يحتاج السجل المحظور وعهود مَرْكِن وباران وهيليا.",
                    "You defeated the Rift Sovereign, but the fate of its power and the names it consumed is still yours to decide. Restoring the seal is always possible. Freeing the names requires testimony from Mira, Sahar, Eira, Salim and Veyra; bearing the Rift requires the forbidden ledger and the oaths of Marek, Baran and Helia."),
                [
                    new("orin_choose_seal", "أعيد الختم وأحرسه", "Restore the seal and guard it", "orin_ending_seal",
                        CampaignEndingChoiceConditions(),
                        [new(DialogueEffectType.SetPersistentFlag, CampaignEndingCatalog.SealRestoredFlag)]),
                    new("orin_choose_names", "أحرّر الأسماء والأصوات", "Free the names and voices", "orin_ending_names",
                        CampaignEndingChoiceConditions("ending.names_freed"),
                        [new(DialogueEffectType.SetPersistentFlag, CampaignEndingCatalog.NamesFreedFlag)]),
                    new("orin_choose_rift", "أحمل قوة الصدع وأوجّهها", "Bear the Rift's power and guide it", "orin_ending_rift",
                        CampaignEndingChoiceConditions("ending.rift_bound"),
                        [new(DialogueEffectType.SetPersistentFlag, CampaignEndingCatalog.RiftBoundFlag)])
                ], "", false, false),
            new("orin_ending_seal",
                new("أُعيد الختم، وأصبحت حارسه. ستبقى الأسماء محفوظة، ولن يُترك الصدع بلا عين تراقبه.",
                    "The seal is restored, and you are its keeper. The names will be remembered, and the Rift will never again be left unwatched."),
                [], "", true, false),
            new("orin_ending_names",
                new("تحرّرت الأسماء من السجل. عاد المفقودون إلى ذاكرة أهلهم، وصار العالم يعرف قصتهم كاملة.",
                    "The names are free from the ledger. The lost have returned to their people's memory, and the world now knows their whole story."),
                [], "", true, false),
            new("orin_ending_rift",
                new("أصبحت قوة الصدع في عهدتك. اخترت السيطرة عليها، وعليك الآن أن تثبت أن القوة لن تبتلع إرادتك.",
                    "The Rift's power is now in your keeping. You chose to command it, and must prove that its force will not consume your will."),
                [], "", true, false),
            new("orin_revelation",
                new("في الهامش تاريخ لم يحدث بعد، واسم البطل الذي سيمنع تكراره. لم يعد بإمكاني إخفاء هذه الصفحة.",
                    "In the margin is a date that has not happened yet, and the name of the hero who will prevent it from repeating. I can no longer hide this page."),
                [], "", true, false),
            new("orin_exit",
                new("الأسرار لا تُفرض على أحد. عد عندما تريد أن تتشارك ما تعرفه.",
                    "Secrets cannot be forced from anyone. Return when you wish to share what you know."),
                [], "", true, false)
        );

    private static IReadOnlyDictionary<string, DialogueNodeDefinition> BuildQuestDialogueGraph(
        string prefix,
        DialogueLine introduction,
        DialogueLine lore,
        DialogueLine offer,
        DialogueLine farewell,
        string storyFlag)
    {
        string introId = prefix + "_intro";
        string loreId = prefix + "_lore";
        string offerId = prefix + "_offer";
        string exitId = prefix + "_exit";

        return BuildDialogueGraph(
            new(introId, introduction,
            [
                new(prefix + "_ask", "أخبرني بالمزيد", "Tell me more", loreId, [], []),
                new(prefix + "_promise", "سأساعدك في هذا الأمر", "I will help you with this", offerId,
                    [new(DialogueConditionType.PersistentFlagNotSet, storyFlag)],
                    [new(DialogueEffectType.SetPersistentFlag, storyFlag)]),
                new(prefix + "_decline", "سأعود لاحقاً", "I will return later", exitId, [], [])
            ]),
            new(loreId, lore,
            [
                new(prefix + "_lore_accept", "حسناً، لنبدأ", "All right, let us begin", offerId, [],
                    [new(DialogueEffectType.SetPersistentFlag, storyFlag)]),
                new(prefix + "_lore_decline", "أحتاج إلى بعض الوقت", "I need some time", exitId, [], [])
            ]),
            new(offerId, offer, [], "", true, true),
            new(exitId, farewell, [], "", true, false));
    }

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> RamiDialogueGraph =
        BuildQuestDialogueGraph("rami",
            new("آثار الصدع لا تسير عشوائياً. هناك من يوجّه المخلوقات نحو الممر الشمالي.",
                "Rift tracks do not wander at random. Something is directing the creatures toward the northern pass."),
            new("رأيت آثاراً مزدوجة قرب برج المراقبة. أحد الصيادين عاد، لكنه نسي الطريق الذي سلكه.",
                "I found paired tracks near the watchtower. One hunter returned, but forgot the route he had taken."),
            new("اصطد المخلوقات التي تسد الممر، ثم عد إليّ. أريد أن أعرف من يقودها.",
                "Hunt the creatures blocking the pass, then return. I need to know what is leading them."),
            new("لا تتبع الآثار وحدك. الصياد الجيد يعرف متى يعود إلى المخيم.",
                "Do not follow the tracks alone. A good hunter knows when to return to camp."),
            "story.rami.contract");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> NabilDialogueGraph =
        BuildQuestDialogueGraph("nabil",
            new("الخريطة لا تكذب، لكنها لا تقول كل شيء. الجسر القديم موجود، غير أن مدخله يتحرك مع المد.",
                "Maps do not lie, but they never tell the whole story. The ancient bridge exists, yet its entrance shifts with the tide."),
            new("وجدت حجراً يحمل علامة الجسر عند ضفة النهر. إذا اكتشفت موقعه، سأثبت الطريق على الخريطة.",
                "I found a stone bearing the bridge mark by the riverbank. Discover its location, and I can fix the route on the map."),
            new("اعثر على الجسر القديم وأعد وصفاً واضحاً لمعالمه. سأحدّث خرائط المناطق الخمس.",
                "Find the ancient bridge and bring back a clear description of its landmarks. I will update the maps of all five regions."),
            new("راقب العلامات الحجرية، لا اتجاه الريح وحده. الطريق الصحيح يترك أثراً.",
                "Watch the stone markers, not only the wind. A true route leaves a trace."),
            "story.nabil.bridge_map");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> MarekDialogueGraph =
        BuildQuestDialogueGraph("marek",
            new("المسبك لم يمت. كل ليلة أسمع المطرقة تضرب من تحت الرماد، مع أن لا أحد يعمل هناك.",
                "The forge is not dead. Every night I hear a hammer beneath the ash, though no one works there."),
            new("قلب الجمر يثبت حرارة الفرن، لكن النقوش القديمة تشير إلى أن هناك باباً لا يفتحه إلا عامل المسبك.",
                "An Ember Core can stabilize the furnace, but the old inscriptions say a forge-keeper must open the hidden door."),
            new("اكشف مدخل المسبك واجمع قلوب الجمر. سأعيد تشغيله وأصنع لك معدّة تتحمل الحرارة.",
                "Reveal the forge entrance and gather Ember Cores. I will restart it and craft equipment that can withstand the heat."),
            new("لا تقترب من الفرن حين يضيء وحده. الحرارة التي تأتي من الأسفل ليست ناراً عادية.",
                "Do not approach the furnace when it lights by itself. The heat rising from below is no ordinary fire."),
            "story.marek.forge_oath");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> EiraDialogueGraph =
        BuildQuestDialogueGraph("eira",
            new("الصقيع يحفظ الأصوات في الجليد. بعض الأصوات تنتمي إلى الحراس، وبعضها يقلدهم.",
                "Frost preserves voices in ice. Some belong to the watchers, and some only imitate them."),
            new("لا تكسر البلورة الزرقاء الكبيرة. اقرأ الانعكاس أولاً؛ فهو يكشف الطريق الذي اختفى.",
                "Do not break the great blue crystal. Read its reflection first; it reveals the path that vanished."),
            new("اعثر على كهف الزجاج الأزرق واجمع سجلات الحراس. يجب أن نعرف لماذا عادوا إلى النداء.",
                "Find Blueglass Cavern and recover the watchers' records. We must learn why they answered the call again."),
            new("لا تثق بالصوت الذي يناديك باسمك من داخل الجليد. قد لا يكون صاحبه حياً.",
                "Do not trust the voice that calls your name from inside the ice. Its owner may no longer be alive."),
            "story.eira.blueglass_research");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> SalimDialogueGraph =
        BuildQuestDialogueGraph("salim",
            new("الماء هنا لا يعكس السماء. إنه يعكس ما حدث قبل أن تغرق هذه الأرض.",
                "The water here does not reflect the sky. It reflects what happened before this land drowned."),
            new("المعبد يقع خلف قناة ضيقة. اتبع الأعمدة المكسورة، ولا تدخل الماء الساكن.",
                "The chapel lies beyond a narrow channel. Follow the broken pillars, and never enter still water."),
            new("اجمع شظايا الصدع واكتشف معبد الماء الغارق. سأفتح لك طريق العبّارة القديمة.",
                "Gather Rift Shards and discover the Drowned Chapel. I will open the route to the old ferry."),
            new("إذا سمعت جرساً تحت الماء، ابتعد عن الضفة. ذلك ليس جرس العبّارة.",
                "If you hear a bell beneath the water, leave the bank. That is not the ferry bell."),
            "story.salim.chapel_route");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> VeyraDialogueGraph =
        BuildQuestDialogueGraph("veyra",
            new("الختم لا ينكسر دفعة واحدة. كل شرخ صغير يفتح للصدع نافذة على القلعة.",
                "The seal does not break all at once. Every small fracture gives the Rift another window into the citadel."),
            new("الأرشيف الرمادي يحفظ مفتاح ختم القبو بين سجلات الحراس. لا تقترب من البوابة قبل استعادته.",
                "The Ashen Archive keeps the vault's seal key among the watcher's records. Do not approach the gate before recovering it."),
            new("اجمع شظية الصدع، واستعد مفتاح الختم من الأرشيف، ثم افتح قبو الفراغ. عندها نستطيع إتمام الطقس.",
                "Gather a Rift Shard, recover the Seal Key from the archive, then open the Void Vault. Only then can we complete the rite."),
            new("إذا خفت ضوء الختم، لا تحاول تقويته بقوة السلاح. أخبرني أولاً.",
                "If the seal's light dims, do not try to strengthen it with a weapon. Tell me first."),
            "story.veyra.seal_fragment");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> AlenDialogueGraph =
        BuildQuestDialogueGraph("alen",
            new("الأعشاب التي تنمو قرب الجذور تتذكر الأقدام التي مرّت بها. بعضها يشفي، وبعضها يحذر.",
                "Herbs growing near the roots remember the feet that passed them. Some heal; others warn."),
            new("كهف الجذور لا يظهر إلا بعد أن تنخفض همسات الأشجار. ابحث عن العلامة عند صخرة الصفصاف.",
                "Rootbound Cavern appears only when the trees' whispers fall quiet. Look for the mark beside the willow stone."),
            new("اكتشف كهف الجذور واجمع الأعشاب النادرة. سأحفظ لك جرعة لا تبطل مع الوقت.",
                "Discover Rootbound Cavern and gather the rare herbs. I will preserve a tonic for you that does not spoil."),
            new("لا تقطف الأوراق الفضية. إذا احترقت أطرافها، فالمكان يطلب منك العودة لا الاقتراب.",
                "Do not pick the silver leaves. If their edges are burned, the land is asking you to retreat, not come closer."),
            "story.alen.rootbound_herbs");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> BaranDialogueGraph =
        BuildQuestDialogueGraph("baran",
            new("الطين في هذا المخيم يتشقق قبل أن يجف. كأن الأرض تتنفس من تحت الأفران.",
                "The clay in this camp cracks before it dries, as though the ground were breathing beneath the kilns."),
            new("منجم الأوبسيديان يضم طبقة حجر سوداء لا تنكسر إلا بحرارة الجمر. لا تأخذ أكثر مما تستطيع حمله.",
                "The Obsidian Mine holds a black stone seam that only Ember heat can break. Do not take more than you can carry."),
            new("اعثر على المنجم واجمع قلب الجمر. سأصنع لك وعاءً يحفظ الطاقة دون أن يتشقق.",
                "Find the mine and gather Ember Cores. I will craft a vessel that stores energy without cracking."),
            new("إذا رأيت شقوقاً حمراء على الطين، اتركه يبرد. لا تحاول إغلاقها بيدك.",
                "If you see red cracks in the clay, let it cool. Never try to seal them with your hand."),
            "story.baran.ember_clay");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> HeliaDialogueGraph =
        BuildQuestDialogueGraph("helia",
            new("الريح تحمل كلمات من الماضي. أتعلم نسجها كي لا أفقد صوت أخي مرة أخرى.",
                "The wind carries words from the past. I weave them into cloth so I do not lose my brother's voice again."),
            new("مرصد الرياح يحوي آخر خريطة نسجها. إن استعدتها، أستطيع قراءة الاتجاه الذي سار إليه.",
                "The Windward Observatory holds the last map he wove. Recover it, and I can read the direction he followed."),
            new("اعثر على مرصد الرياح وسجل أخي. إذا عاد صوته، سأخبرك بما سمعه تحت الجليد.",
                "Find the Windward Observatory and my brother's record. If his voice returns, I will tell you what he heard beneath the ice."),
            new("حين تتوقف الرايات عن الرفرفة فجأة، لا ترفع رأسك. مرّ شيء فوقنا.",
                "When the banners suddenly stop moving, do not look up. Something has passed above us."),
            "story.helia.wind_map");

    private static readonly IReadOnlyDictionary<string, DialogueNodeDefinition> SadaDialogueGraph =
        BuildQuestDialogueGraph("sada",
            new("أبقي الفوانيس مضاءة كي يعرف العائدون أن هناك من ينتظرهم.",
                "I keep the lanterns lit so those returning know someone is waiting."),
            new("العبّارة الغارقة لم تحمل ركاباً فقط. كانت تنقل رسائل إلى مكان لا يظهر على الخرائط.",
                "The sunken ferry carried more than passengers. It carried letters to a place that does not appear on maps."),
            new("اعثر على العبّارة ورسالة أبي. أحتاج إلى معرفة من ترك الفانوس الأخير مضاءً.",
                "Find the ferry and my father's letter. I need to know who left the last lantern burning."),
            new("إن انطفأ الفانوس الأزرق وحده، أغلق الباب. لا تفتح الطريق حتى أعود.",
                "If the blue lantern goes dark on its own, close the door. Do not open the passage until I return."),
            "story.sada.last_lantern");

    public static readonly IReadOnlyList<NpcDefinition> Npcs =
    [
        new("npc.mira", "ميرا حارسة الأطلال", "Mira, Keeper of the Ruins",
            [new("أخيراً وصل حامل العلامة. الغابة تهمس باسمك منذ أن انشقّ الصدع.", "At last, the bearer of the mark has arrived. The forest has whispered your name since the Rift opened."),
             new("اهزم مخلوقين من مخلوقات الصدع وافتح الصندوق القديم؛ فقد تركت لك فيه مورداً يساعدك.", "Defeat two Rift creatures and open the ancient cache; I left supplies there to help you."),
             new("هذه أولى خطواتك. لا تثق بكل ما تسمعه من الصدع.", "This is only your first step. Do not trust everything you hear from the Rift.")],
            "quest.first_echoes",
            [new("لقد فعلتها. عادت همسات الغابة هادئة، وصار الطريق بين الأطلال أكثر أماناً.", "You did it. The forest whispers have quieted, and the path through the ruins is safer now.")],
            "villager", MiraDialogueGraph, "mira_intro"),
        new("npc.rami", "رامي صياد الصدع", "Rami, Rift Hunter",
            [new("انحسر الخطر الأول، لكنه لم ينتهِ. ما زالت آثار المخلوقات تظهر قرب الممر الشمالي.", "The first threat has faded, but it is not over. Creature tracks still appear near the northern pass."),
             new("أحتاج منك صيد مخلوقين آخرين. لا تقترب منهما دون استعداد.", "I need you to hunt two more creatures. Do not approach them unprepared.")],
            "quest.rift_hunt",
            [new("آثار المخلوقات بدأت تختفي. أحسنت الصيد، لكن لا تظن أن الصدع نسي أمرنا.", "The creature tracks are fading. Good hunting, but do not think the Rift has forgotten us.")],
            "hunter", RamiDialogueGraph, "rami_intro"),
        new("npc.sahar", "سحر باحثة الآثار", "Sahar, Relic Scholar",
            [new("الشظايا التي تتساقط من الصدع تحمل نمطاً لا أفهمه بعد.", "The shards falling from the Rift carry a pattern I do not yet understand."),
             new("اجمع شظيتين نظيفتين من الغابة وسأكافئك على العينة.", "Gather two clean shards from the forest and I will reward you for the samples.")],
            "quest.shards_for_scholar",
            [new("هذه العينات ستساعدني على فهم الشظايا. لقد منحت البحث بداية لم تكن أملكها.", "These samples will help me understand the shards. You have given my research a start I did not have.")],
            "villager", SaharDialogueGraph, "sahar_intro"),
        new("npc.nabil", "نبيل رسام الخرائط", "Nabil, Cartographer",
            [new("هناك جسر حجري قديم في الشمال، لكنه غاب عن الخرائط الجديدة.", "There is an ancient stone bridge to the north, but it has vanished from the newer maps."),
             new("اعثر عليه وأعد لي وصفاً للطريق. أحتاج إلى تحديث خريطتي.", "Find it and bring me a description of the route. I need to update my map.")],
            "quest.old_bridge",
            [new("أضفت الجسر إلى خرائطي. ستعرف الأجيال القادمة أن الطريق لم يضع إلى الأبد.", "I have added the bridge to my maps. Future travellers will know the route was never lost forever.")],
            "cartographer", NabilDialogueGraph, "nabil_intro"),
        new("npc.ember.marek", "مَرْكِن حارس المسبك", "Marek, Keeper of the Forge",
            [new("المسبك القديم ابتلعه الرماد، لكن قلبه ما زال ينبض تحت الصخور.", "Ash swallowed the old forge, but its heart still beats beneath the rock."),
             new("اجمع قلبين من الجمر واكشف مدخل المسبك لأعيد إشعال أفرانه.", "Gather two Ember Cores and find the forge entrance so I can relight its furnaces.")],
            "quest.ember.ashen_forge",
            [new("عاد قلب المسبك ينبض. سيجد أهل المخيم الدفء والعمل من جديد؛ لك مني الامتنان.", "The forge heart beats again. The camp will have warmth and work once more; you have my thanks.")],
            "blacksmith", MarekDialogueGraph, "marek_intro"),
        new("npc.frost.eira", "إيرا حارسة الصقيع", "Eira, Frost Watcher",
            [new("تحت الجليد الأزرق تتردد أصوات الحراس الذين لم يعودوا.", "Beneath the blue ice echo the voices of watchers who never returned."),
             new("اجمع جوهرين من الصقيع واكتشف الكهف الزجاجي.", "Gather two Frost Essences and discover the Blueglass Cavern.")],
            "quest.frost.blueglass_cavern",
            [new("هدأت أصداء الكهف، وأصبح ممكناً سماع الريح بدلاً من أصوات الماضي. أحسنت.", "The cavern echoes have softened, and now we can hear the wind instead of the past. Well done.")],
            "watcher", EiraDialogueGraph, "eira_intro"),
        new("npc.mire.salim", "سليم دليل المستنقع", "Salim, Mire Ferryman",
            [new("ابتلع الماء الطريق إلى المعبد، ولم يبقَ سوى ضوء خافت يدل عليه.", "The water swallowed the path to the chapel; only a dim light still points toward it."),
             new("اجمع شظيتين من الصدع واعثر على معبد الماء الغارق.", "Gather two Rift Shards and locate the Drowned Chapel.")],
            "quest.mire.drowned_chapel",
            [new("عاد ضوء المعبد يظهر فوق الماء. سأرشد العابرين إلى طريق أكثر أماناً.", "The chapel light shines over the water again. I will guide travellers along a safer path.")],
            "ferryman", SalimDialogueGraph, "salim_intro"),
        new("npc.citadel.veyra", "فيرا حارسة الختم", "Veyra, Keeper of the Seal",
            [new("القلعة تتداعى، والختم الأخير يخفت مع كل نبضة للصدع.", "The citadel is collapsing, and the final seal dims with every pulse of the Rift."),
             new("اجمع شظية الصدع، ثم اعثر على مفتاح الختم في أرشيف الرماد وافتح قبو الفراغ قبل أن ينكسر الختم.", "Gather a Rift Shard, recover the Seal Key from the Ashen Archive, and open the Void Vault before the seal breaks.")],
            "quest.citadel.void_vault",
            [new("استعاد الختم قوته، وتأجل انهيار القلعة. ما زال أمامنا طريق طويل، لكننا لم نعد وحدنا.", "The seal has regained its strength, and the citadel's fall is delayed. The road is long, but we are no longer alone.")],
            "keeper", VeyraDialogueGraph, "veyra_intro"),
        new("npc.verdant.alen", "ألين جامع الأعشاب", "Alen, Herb Gatherer",
            [new("جذور الغابة تحفظ ذكريات أقدم من القرية. لكن مدخل الكهف بدأ يختفي تحت الطحالب.", "The forest roots hold memories older than the village, but the cavern entrance is disappearing beneath the moss."),
             new("أحتاج عشبتين للشفاء، ثم اكتشف كهف الجذور. ربما نجد هناك سبب الهمسات.", "I need two healing herbs. Then find the Rootbound Cavern; perhaps we will learn why the trees whisper.")],
            "quest.verdant.roots_that_remember",
            [new("أصبحت الأعشاب جاهزة، والكهف لم يعد سراً. سمعت في داخله اسماً لم أنطقه منذ طفولتي.", "The herbs are ready, and the cavern is no longer hidden. Inside, I heard a name I have not spoken since childhood.")],
            "gatherer", AlenDialogueGraph, "alen_intro"),
        new("npc.ember.baran", "باران صانع الفخار", "Baran, Potter",
            [new("كان فرن عائلتي يعمل بحرارة قلب الجمر. انهار الطريق إلى منجم الأوبسيديان وبقي الفرن بارداً.", "My family's kiln once burned with the heat of an Ember Core. The road to the Obsidian Mine collapsed, and the kiln went cold."),
             new("اعثر على المنجم واجمع قلبين من الجمر. سأعيد إشعال الفرن وأصنع لك شيئاً لا يذوب في الرماد.", "Find the mine and gather two Ember Cores. I will relight the kiln and craft something that will not melt in the ash.")],
            "quest.ember.ashen_pottery",
            [new("عاد الفرن إلى الحياة. أول قطعة خرجت منه تحمل نقشاً يشبه خريطة تحت الجبل.", "The kiln lives again. The first piece bears a mark resembling a map beneath the mountain.")],
            "potter", BaranDialogueGraph, "baran_intro"),
        new("npc.frost.helia", "هيليا ناسجة الصوف", "Helia, Wool Weaver",
            [new("كنت أنسج خرائط الريح على القماش قبل أن أفقد أخي في العاصفة.", "I used to weave wind maps into cloth before I lost my brother in the blizzard."),
             new("مرصد الرياح وكهف الزجاج الأزرق يحملان آخر سجلّاته. ساعدني في العثور عليهما.", "The Windward Observatory and Blueglass Cavern hold his final records. Help me find them.")],
            "quest.frost.windward_records",
            [new("وجدت سجلّ أخي. لم يكن يبحث عن مخرج من العاصفة، بل عن شيء كان يناديه من تحت الجليد.", "I found my brother's record. He was not searching for a way out of the storm, but for something calling from beneath the ice.")],
            "trader", HeliaDialogueGraph, "helia_intro"),
        new("npc.mire.sada", "سَدى حارسة الفوانيس", "Sada, Lantern Keeper",
            [new("كان آخر فانوس على العبّارة يضيء قبل أن تختفي في الضباب. لا أحد عاد من هناك.", "The last lantern on the ferry was still burning when it vanished into the fog. No one has returned."),
             new("استرح عند نار المخيم، ثم اعثر على العبّارة. أريد أن أعرف من ترك الضوء مشتعلاً.", "Rest at a campfire, then find the ferry. I need to know who left the light burning.")],
            "quest.mire.last_lantern",
            [new("وجدت على العبّارة رسالة بخط أبي. لم يكن قد غرق؛ لقد تبع الضوء إلى مكان آخر.", "I found a letter in my father's hand on the ferry. He did not drown; he followed the light somewhere else.")],
            "lantern_keeper", SadaDialogueGraph, "sada_intro"),
        new("npc.citadel.orin", "أورين ناسخ السجلات", "Orin, Keeper of Records",
            [new("أسماء الحراس تختفي من السجل كلما دق الجرس، حتى اسمي رأيته يمحى أمامي.", "The watcher's names vanish whenever the bell rings. I watched my own name disappear."),
             new("ابحث في أرشيف الرماد وفعّل آلية الختم. أريد أن أعرف من يكتب التاريخ هنا.", "Search the Ashen Archive and activate the seal mechanism. I need to know who writes history here.")],
            "quest.citadel.names_in_ash",
            [new("عادت الأسماء، لكن الصفحة الأخيرة تحمل اسمك وتاريخاً لم يأتِ بعد.", "The names have returned, but the final page bears your name and a date that has not yet come.")],
            "villager", OrinDialogueGraph, "orin_intro")
    ];

    public static readonly IReadOnlyList<MapLocationDefinition> MapLocations =
    [
        new("loc.verdant.shrine","verdant_reach","مزار الغابة","Forest Shrine",MapLocationKind.Shrine,new(-2.4f,.35f,1),new(-2.4f,.06f,-1.4f),true),
        new("loc.verdant.bridge","verdant_reach","الجسر القديم","Ancient Bridge",MapLocationKind.Landmark,new(0,.6f,9),new(0,.06f,9),false),
        new("loc.verdant.mira","verdant_reach","مخيم ميرا","Mira's Camp",MapLocationKind.Quest,new(-1.65f,.5f,1.75f),new(-1.65f,.06f,1.75f),false),
        new("loc.verdant.boss","verdant_reach","عرين حارس الجذور","Ancient Roots Guardian Lair",MapLocationKind.Boss,new(7,.7f,7),new(7,.06f,7),false),
        new("loc.verdant.gate","verdant_reach","بوابة ندبة الجمر","Ember Scar Gate",MapLocationKind.LockedArea,new(0,1.4f,13.5f),new(0,.06f,13.5f),false),
        new("loc.ember.shrine","ember_scar","مذبح الجمر","Ember Altar",MapLocationKind.Shrine,new(-5,.35f,1),new(-5,.06f,-1.5f),true),
        new("loc.ember.crater","ember_scar","فوهة البازلت","Basalt Crater",MapLocationKind.Landmark,new(-5,2.3f,10),new(-5,.06f,10),false),
        new("loc.ember.boss","ember_scar","عرين طاغية الجمر","Ember Tyrant Lair",MapLocationKind.Boss,new(7,.7f,7),new(7,.06f,7),false),
        new("loc.ember.gate","ember_scar","ممر ستار الصقيع","Frostveil Pass",MapLocationKind.LockedArea,new(0,1.4f,13.5f),new(0,.06f,13.5f),false),
        new("loc.frost.shrine","frostveil","مزار الجليد","Glacial Shrine",MapLocationKind.Shrine,new(-5,.35f,1),new(-5,.06f,-1.5f),true),
        new("loc.frost.lake","frostveil","البحيرة المتجمدة","Frozen Lake",MapLocationKind.Landmark,new(0,.1f,6),new(0,.06f,6),false),
        new("loc.frost.boss","frostveil","عرين حارس الصقيع","Frost Warden Lair",MapLocationKind.Boss,new(7,.7f,7),new(7,.06f,7),false),
        new("loc.frost.gate","frostveil","طريق المستنقع الغارق","Drowned Mire Passage",MapLocationKind.LockedArea,new(0,1.4f,13.5f),new(0,.06f,13.5f),false),
        new("loc.mire.shrine","drowned_mire","مزار المستنقع","Mire Shrine",MapLocationKind.Shrine,new(-5,.35f,1),new(-5,.06f,-1.5f),true),
        new("loc.mire.pool","drowned_mire","البركة السامة","Toxic Pool",MapLocationKind.Landmark,new(-4.5f,.1f,6),new(-4.5f,.06f,6),false),
        new("loc.mire.boss","drowned_mire","عرين عرّافة المستنقع","Mire Oracle Lair",MapLocationKind.Boss,new(7,.7f,7),new(7,.06f,7),false),
        new("loc.mire.gate","drowned_mire","بوابة القلعة الجوفاء","Hollow Citadel Gate",MapLocationKind.LockedArea,new(0,1.4f,13.5f),new(0,.06f,13.5f),false),
        new("loc.citadel.shrine","hollow_citadel","مزار الصدع","Rift Shrine",MapLocationKind.Shrine,new(0,.35f,3),new(0,.06f,.5f),true),
        new("loc.citadel.core","hollow_citadel","قلب الصدع","Rift Core",MapLocationKind.Landmark,new(0,4,12),new(0,.06f,12),false),
        new("loc.citadel.boss","hollow_citadel","عرين سيد الصدع","Rift Sovereign Lair",MapLocationKind.Boss,new(7,.7f,7),new(7,.06f,7),false),
        new("loc.citadel.final","hollow_citadel","البوابة النهائية","Final Rift Gate",MapLocationKind.LockedArea,new(0,2.8f,18),new(0,.06f,18),false),
        new("loc.verdant.rootbound_cavern","verdant_reach","كهف الجذور","Rootbound Cavern",MapLocationKind.Cave,new(-8,.45f,16),new(-8,.06f,16),false),
        new("loc.verdant.watchtower","verdant_reach","برج المراقبة المنهار","Fallen Watchtower",MapLocationKind.Secret,new(8,.45f,16),new(8,.06f,16),false),
        new("loc.ember.obsidian_mine","ember_scar","منجم الأوبسيديان","Obsidian Mine",MapLocationKind.Cave,new(-40,.45f,-34),new(-40,.06f,-34),false),
        new("loc.ember.ashen_forge","ember_scar","مسبك الرماد","Ashen Forge",MapLocationKind.Dungeon,new(6,.45f,3),new(6,.06f,3),false),
        new("loc.frost.blueglass_cavern","frostveil","كهف الزجاج الأزرق","Blueglass Cavern",MapLocationKind.Cave,new(-8,.45f,15),new(-8,.06f,15),false),
        new("loc.frost.windward_observatory","frostveil","مرصد الرياح","Windward Observatory",MapLocationKind.Secret,new(27.2f,.45f,36),new(27.2f,.06f,36),false),
        new("loc.mire.sunken_ferry","drowned_mire","عبّارة الغارقين","Sunken Ferry",MapLocationKind.Secret,new(-40,.45f,36),new(-40,.06f,36),false),
        new("loc.mire.drowned_chapel","drowned_mire","معبد الماء الغارق","Drowned Chapel",MapLocationKind.Dungeon,new(8,.45f,16),new(8,.06f,16),false),
        new("loc.citadel.ashen_archive","hollow_citadel","أرشيف الرماد","Ashen Archive",MapLocationKind.Dungeon,new(-7,.45f,14),new(-7,.06f,14),false),
        new("loc.citadel.void_vault","hollow_citadel","قبو الفراغ","Void Vault",MapLocationKind.Secret,new(7,.45f,14),new(7,.06f,14),false),
        new("loc.verdant.willowhaven","verdant_reach","قرية ويلوهيفن","Willowhaven Village",MapLocationKind.Village,new(0,.45f,-3.35f),new(0,.06f,-3.35f),false),
        new("loc.ember.ashfall_camp","ember_scar","مخيم آشْفول","Ashfall Camp",MapLocationKind.Village,new(-3,.45f,-.5f),new(-3,.06f,-.5f),false),
        new("loc.frost.frostholm_refuge","frostveil","ملاذ فروستهولم","Frostholm Refuge",MapLocationKind.Village,new(-3,.45f,-.5f),new(-3,.06f,-.5f),false),
        new("loc.mire.reedwater_landing","drowned_mire","مرسى ريدووتر","Reedwater Landing",MapLocationKind.Village,new(-3,.45f,-.5f),new(-3,.06f,-.5f),false),
        new("loc.citadel.last_vigil","hollow_citadel","مأوى الحراسة الأخيرة","Last Vigil Refuge",MapLocationKind.Village,new(-3,.45f,-.5f),new(-3,.06f,-.5f),false),
        new("loc.ember.ashwatch_outpost","ember_scar","موقع مراقبة آشواتش","Ashwatch Outpost",MapLocationKind.Landmark,new(38,.45f,-34),new(38,.06f,-34),false),
        new("loc.frost.windward_monastery","frostveil","دير الرياح","Windward Monastery",MapLocationKind.Landmark,new(-39,.45f,-36),new(-39,.06f,-36),false),
        new("loc.mire.outer_reedwater_landing","drowned_mire","مرسى القصب الخارجي","Outer Reedwater Landing",MapLocationKind.Village,new(39,.45f,-36),new(39,.06f,-36),false),
        new("loc.citadel.outer_ossuary","hollow_citadel","مدفن الحراسة الأخيرة","Outer Ossuary",MapLocationKind.Dungeon,new(39,.45f,-36),new(39,.06f,-36),false),
        new("loc.citadel.outer_watch","hollow_citadel","برج الحراسة المنهار","Outer Watch-post",MapLocationKind.Secret,new(-40,.45f,36),new(-40,.06f,36),false),
        new("loc.citadel.throne_hall","hollow_citadel","قاعة العرش الجوفاء","Hollow Keep Throne Hall",MapLocationKind.Dungeon,new(0,.45f,-7),new(0,.06f,-7),false)
    ];

    private static readonly IReadOnlyDictionary<string, string> RegionAliases =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
        {
            ["VerdantReach"] = "verdant_reach", ["EmberScar"] = "ember_scar",
            ["Frostveil"] = "frostveil", ["DrownedMire"] = "drowned_mire",
            ["HollowCitadel"] = "hollow_citadel"
        });
    private static readonly IReadOnlyDictionary<string, string> WeaponAliases =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
        {
            ["training_sword"] = "weapon.training_sword", ["single_sword"] = "weapon.single_sword",
            ["dual_blades"] = "weapon.dual_blades", ["greatsword"] = "weapon.greatsword",
            ["spear"] = "weapon.spear", ["bow"] = "weapon.bow", ["energy_weapon"] = "weapon.energy"
        });
    private static readonly IReadOnlyDictionary<string, string> ArmourAliases =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
        {
            ["traveller"] = "armour.traveler", ["traveler"] = "armour.traveler"
        });
    private static readonly IReadOnlyDictionary<string, string> ItemAliases =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
        {
            ["herb"] = "item.healing_herb", ["health_potion"] = "item.healing_herb",
            ["energy_potion"] = "item.rift_elixir", ["rift_shard"] = "item.rift_shard",
            ["iron_ore"] = "item.iron_ore", ["frost_essence"] = "item.frost_essence",
            ["ember_core"] = "item.ember_core", ["ancient_key"] = "item.ancient_key",
            ["vault_seal_key"] = "item.vault_seal_key"
        });
    private static readonly IReadOnlyDictionary<string, string> FormAliases =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
        {
            ["form.rift_awakening"] = "rift_awakening", ["form.wildheart_ascension"] = "wildheart_ascension",
            ["form.astral_ascendant"] = "astral_ascendant", ["form.rift_sovereign"] = "rift_sovereign"
        });
    private static readonly IReadOnlyDictionary<string, string> QuestAliases =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
        {
            ["first_echoes"] = "quest.first_echoes", ["rift_hunt"] = "quest.rift_hunt",
            ["shards_for_scholar"] = "quest.shards_for_scholar", ["old_cartographer"] = "quest.old_bridge"
        });

    public static string NormalizeRegionId(string id) => RegionAliases.GetValueOrDefault(id, id);
    public static string NormalizeWeaponId(string id) => WeaponAliases.GetValueOrDefault(id, id);
    public static string NormalizeArmourId(string id) => ArmourAliases.GetValueOrDefault(id, id);
    public static string NormalizeItemId(string id) => ItemAliases.GetValueOrDefault(id, id);
    public static string NormalizeFormId(string id) => FormAliases.GetValueOrDefault(id, id);
    public static string NormalizeQuestId(string id) => QuestAliases.GetValueOrDefault(id, id);

    public static RegionDefinition GetRegion(string id)
    {
        string key = NormalizeRegionId(id);
        return Regions.FirstOrDefault(r => r.Id == key || r.UnityId == id) ?? Regions[0];
    }
    public static WeaponDefinition GetWeapon(string id) =>
        Weapons.GetValueOrDefault(NormalizeWeaponId(id)) ?? Weapons["weapon.training_sword"];

    public static string[] GetDialogueGraphIssues()
    {
        var issues = new List<string>();
        foreach (NpcDefinition npc in Npcs.Where(item => item.DialogueGraph is not null))
        {
            IReadOnlyDictionary<string, DialogueNodeDefinition> graph = npc.DialogueGraph!;
            if (string.IsNullOrWhiteSpace(npc.DialogueEntryNodeId) ||
                !graph.ContainsKey(npc.DialogueEntryNodeId))
            {
                issues.Add($"{npc.Id}: missing entry node '{npc.DialogueEntryNodeId}'.");
                continue;
            }

            foreach ((string key, DialogueNodeDefinition node) in graph)
            {
                if (!string.Equals(key, node.Id, StringComparison.Ordinal))
                    issues.Add($"{npc.Id}: graph key '{key}' does not match node id '{node.Id}'.");
                if (node.Line is null)
                {
                    issues.Add($"{npc.Id}/{node.Id}: dialogue node has no localized line.");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(node.Line.Arabic) ||
                    string.IsNullOrWhiteSpace(node.Line.English))
                    issues.Add($"{npc.Id}/{node.Id}: both Arabic and English dialogue lines are required.");

                if (!string.IsNullOrWhiteSpace(node.NextNodeId) &&
                    !graph.ContainsKey(node.NextNodeId))
                    issues.Add($"{npc.Id}/{node.Id}: next node '{node.NextNodeId}' does not exist.");

                if (node.EndsConversation && !string.IsNullOrWhiteSpace(node.NextNodeId))
                    issues.Add($"{npc.Id}/{node.Id}: a terminal node cannot also auto-advance.");

                if (!node.EndsConversation && string.IsNullOrWhiteSpace(node.NextNodeId) &&
                    node.Choices.Count == 0)
                    issues.Add($"{npc.Id}/{node.Id}: node has no choices, next node or terminal outcome.");

                var choiceIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (DialogueChoiceDefinition choice in node.Choices)
                {
                    if (string.IsNullOrWhiteSpace(choice.Id) || !choiceIds.Add(choice.Id))
                        issues.Add($"{npc.Id}/{node.Id}: choice ids must be non-empty and unique.");
                    if (string.IsNullOrWhiteSpace(choice.Arabic) ||
                        string.IsNullOrWhiteSpace(choice.English))
                        issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: choice labels must be bilingual.");
                    if (!graph.ContainsKey(choice.NextNodeId))
                        issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: destination '{choice.NextNodeId}' does not exist.");

                    foreach (DialogueCondition condition in choice.Conditions)
                    {
                        if (!Enum.IsDefined(condition.Type))
                            issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: unknown condition type.");
                        if (condition.Type is DialogueConditionType.PersistentFlagSet or
                            DialogueConditionType.PersistentFlagNotSet or
                            DialogueConditionType.LevelAtLeast or
                            DialogueConditionType.RegionDiscovered or
                            DialogueConditionType.LocationDiscovered or
                            DialogueConditionType.BossDefeated or
                            DialogueConditionType.FormUnlocked)
                        {
                            if (string.IsNullOrWhiteSpace(condition.Value) &&
                                condition.Type != DialogueConditionType.LevelAtLeast)
                                issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: condition value is required.");
                            if (condition.Type == DialogueConditionType.LevelAtLeast && condition.Amount < 1)
                                issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: level condition must be positive.");
                        }
                        if (condition.Type == DialogueConditionType.HasItem &&
                            (!Items.ContainsKey(NormalizeItemId(condition.Value)) || condition.Amount <= 0))
                            issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: item condition is invalid.");
                        if (condition.Type == DialogueConditionType.QuestActive ||
                            condition.Type == DialogueConditionType.QuestCompleted)
                        {
                            if (!Quests.ContainsKey(NormalizeQuestId(condition.Value)))
                                issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: quest condition '{condition.Value}' is invalid.");
                        }
                    }

                    foreach (DialogueEffect effect in choice.Effects)
                    {
                        if (!Enum.IsDefined(effect.Type))
                            issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: unknown effect type.");
                        if (effect.Type is DialogueEffectType.SetPersistentFlag or
                            DialogueEffectType.ClearPersistentFlag)
                        {
                            if (string.IsNullOrWhiteSpace(effect.Value))
                                issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: persistent flag effect requires a value.");
                        }
                        if (effect.Type == DialogueEffectType.AddCurrency && effect.Amount < 0)
                            issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: currency effect cannot be negative.");
                        if ((effect.Type == DialogueEffectType.GiveItem ||
                             effect.Type == DialogueEffectType.RemoveItem) &&
                            (!Items.ContainsKey(NormalizeItemId(effect.Value)) || effect.Amount <= 0))
                            issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: item effect is invalid.");
                        if (effect.Type == DialogueEffectType.AcceptQuest &&
                            !Quests.ContainsKey(NormalizeQuestId(effect.Value)))
                            issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: quest effect '{effect.Value}' is invalid.");
                        if (effect.Type == DialogueEffectType.DiscoverLocation &&
                            !MapLocations.Any(location => location.Id == effect.Value))
                            issues.Add($"{npc.Id}/{node.Id}/{choice.Id}: location effect '{effect.Value}' is invalid.");
                    }
                }
            }
        }
        return issues.ToArray();
    }

    public static readonly IReadOnlyDictionary<string, NpcDefinition> NpcById =
        new ReadOnlyDictionary<string, NpcDefinition>(Npcs.ToDictionary(n => n.Id));
}
