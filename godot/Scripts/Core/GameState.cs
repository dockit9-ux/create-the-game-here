using Godot;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.Core;

public partial class GameState : Node
{
    public static GameState Instance { get; private set; } = null!;

    [Signal] public delegate void StateChangedEventHandler();
    [Signal] public delegate void SettingsChangedEventHandler();
    [Signal] public delegate void PlayerDamagedEventHandler(float amount);
    [Signal] public delegate void PlayerDefeatedEventHandler();

    public event Action<string>? FormUnlocked;

    private float _baseMaximumHealth = 100f;
    private float _maxHealth = 100f;
    private float _health = 100f;
    private float _baseMaximumEnergy = 100f;
    private float _maxEnergy = 100f;
    private float _energy = 25f;
    private float _maxStamina = 100f;
    private float _stamina = 100f;

    public float BaseMaximumHealth
    {
        get => _baseMaximumHealth;
        set { if (IsFinite(value) && value >= 1f) _baseMaximumHealth = value; }
    }

    public float MaxHealth
    {
        get => _maxHealth;
        set
        {
            if (!IsFinite(value) || value < 1f) return;
            _maxHealth = value;
            _health = Math.Clamp(_health, 0f, _maxHealth);
        }
    }

    public float Health
    {
        get => _health;
        set { if (IsFinite(value)) _health = Math.Clamp(value, 0f, _maxHealth); }
    }

    public float BaseMaximumEnergy
    {
        get => _baseMaximumEnergy;
        set { if (IsFinite(value) && value >= 1f) _baseMaximumEnergy = value; }
    }

    public float MaxEnergy
    {
        get => _maxEnergy;
        set
        {
            if (!IsFinite(value)) return;
            float ratio = _maxEnergy > 0f ? _energy / _maxEnergy : 1f;
            _maxEnergy = Math.Max(1f, value);
            _energy = Math.Clamp(ratio * _maxEnergy, 0f, _maxEnergy);
        }
    }

    public float Energy
    {
        get => _energy;
        set { if (IsFinite(value)) _energy = Math.Clamp(value, 0f, _maxEnergy); }
    }

    public float NormalizedEnergy => _maxEnergy > 0f
        ? Math.Clamp(_energy / _maxEnergy, 0f, 1f)
        : 0f;

    public float MaxStamina
    {
        get => _maxStamina;
        set
        {
            if (!IsFinite(value)) return;
            float ratio = _maxStamina > 0f ? _stamina / _maxStamina : 1f;
            _maxStamina = Math.Max(1f, value);
            _stamina = Math.Clamp(ratio * _maxStamina, 0f, _maxStamina);
        }
    }

    public float Stamina
    {
        get => _stamina;
        set
        {
            if (!IsFinite(value)) return;
            _stamina = Math.Clamp(value, 0f, _maxStamina);
            _staminaRegenDelay = StaminaRegenerationDelay;
        }
    }

    public float NormalizedStamina => _maxStamina > 0f
        ? Math.Clamp(_stamina / _maxStamina, 0f, 1f)
        : 0f;
    public bool IsStaminaExhausted => _stamina <= .0001f;
    public const float StaminaRegenerationRate = 24f;
    public const float StaminaRegenerationDelay = .85f;

    public int Level { get; set; } = 1;
    public long Experience { get; set; }
    public int Currency { get; set; } = 100;
    public int Vitality { get; set; }
    public int Strength { get; set; }
    public int Agility { get; set; }
    public int Spirit { get; set; }

    public string EquippedWeapon { get; set; } = "weapon.training_sword";
    public string EquippedArmour { get; set; } = "armour.traveler";
    public string ActiveForm { get; set; } = "";
    public HashSet<string> UnlockedForms { get; set; } = ["rift_awakening"];
    public string CurrentRegion { get; set; } = "verdant_reach";
    public Vector3 PlayerPosition { get; set; } = new(0, 1, 0);
    public Quaternion PlayerRotation { get; set; } = Quaternion.Identity;

    public string QualityPreset { get; set; } = "medium";
    public int TargetFrameRate { get; set; } = 60;
    public float CameraSensitivity { get; set; } = .09f;
    public float ControlScale { get; set; } = 1f;
    public bool InvertCameraY { get; set; }
    public bool AimAssistEnabled { get; set; } = true;
    public float HudOpacity { get; set; } = .92f;
    public bool LeftHandedLayout { get; set; }
    public string Language { get; set; } = "ar";
    public float MasterVolume { get; set; } = 1f;
    public float MusicVolume { get; set; } = .8f;
    public float DialogueVolume { get; set; } = .85f;
    public float EffectsVolume { get; set; } = 1f;
    public float AmbienceVolume { get; set; } = .8f;
    public bool VibrationEnabled { get; set; } = true;
    public bool ReducedCameraShake { get; set; } = true;
    public float RenderScale { get; set; } = .9f;
    // 0=off, 1=2x MSAA, 2=4x MSAA, 3=8x MSAA, 4=FXAA, 5=SMAA.
    public int AntiAliasingMode { get; set; } = 1;
    public float TextureMipmapBias { get; set; } = .25f;
    // Godot Viewport anisotropic level: 0=off, 1=2x, 2=4x, 3=8x, 4=16x.
    public int AnisotropicFilteringLevel { get; set; } = 2;
    public int TextureMipmapLimit { get; set; } = 1;
    public bool ShadowsEnabled { get; set; } = true;
    public int ShadowQuality { get; set; } = 1;
    public float ShadowDistance { get; set; } = 38f;
    public float LodDetailScale { get; set; } = 1f;
    public bool SoftParticles { get; set; } = true;

    private double _staminaRegenDelay;

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null!;
    }

    private static bool IsFinite(float value) => float.IsFinite(value);

    public override void _Process(double delta)
    {
        if (!double.IsFinite(delta) || delta <= 0)
            return;

        if (_staminaRegenDelay > 0)
            _staminaRegenDelay = Math.Max(0, _staminaRegenDelay - delta);
        else if (_stamina < _maxStamina)
        {
            float regenerationMultiplier = ProgressionStaminaRegenerationMultiplier;
            if (!IsFinite(regenerationMultiplier) || regenerationMultiplier < 0f)
                regenerationMultiplier = 1f;

            float previous = _stamina;
            _stamina = Math.Min(_maxStamina, _stamina +
                StaminaRegenerationRate * regenerationMultiplier * (float)delta);
            if (!Mathf.IsEqualApprox(previous, _stamina))
                EmitSignal(SignalName.StateChanged);
        }
    }

    public bool UnlockForm(string formId)
    {
        string id = GameCatalog.NormalizeFormId(formId);
        if (!GameCatalog.Forms.ContainsKey(id) || !UnlockedForms.Add(id))
            return false;

        FormUnlocked?.Invoke(id);
        EmitSignal(SignalName.StateChanged);
        if (SaveService.Instance is not null &&
            GodotObject.IsInstanceValid(SaveService.Instance))
            SaveService.Instance.RequestAutosave();
        return true;
    }

    public void NotifySettingsChanged() =>
        EmitSignal(SignalName.SettingsChanged);

    public void ApplyDamage(float amount)
    {
        if (!IsFinite(amount) || amount <= 0 || Health <= 0) return;
        Health = Math.Max(0, Health - amount);
        EmitSignal(SignalName.PlayerDamaged, amount);
        EmitSignal(SignalName.StateChanged);
        if (Health <= 0) EmitSignal(SignalName.PlayerDefeated);
    }

    public void Heal(float amount)
    {
        if (!IsFinite(amount) || amount <= 0) return;
        float multiplier = ProgressionHealingMultiplier;
        if (!IsFinite(multiplier) || multiplier < 0) multiplier = 1f;
        Health = Math.Min(MaxHealth, Health + amount * multiplier);
        EmitSignal(SignalName.StateChanged);
    }

    public bool CanSpendEnergy(float amount)
    {
        if (!IsFinite(amount) || amount < 0) return false;
        float multiplier = ProgressionEnergyCostMultiplier;
        if (!IsFinite(multiplier) || multiplier < 0) return false;
        float adjustedCost = amount * multiplier;
        return IsFinite(adjustedCost) && Energy + .0001f >= adjustedCost;
    }

    public bool SpendEnergy(float amount)
    {
        if (!CanSpendEnergy(amount)) return false;
        if (amount <= 0f)
        {
            // Unity EnergyResource.TrySpend(0) succeeds and still raises ValueChanged.
            EmitSignal(SignalName.StateChanged);
            return true;
        }
        float adjustedCost = amount * ProgressionEnergyCostMultiplier;
        Energy -= adjustedCost;
        EmitSignal(SignalName.StateChanged);
        return true;
    }

    public void SetMaximumEnergy(float value)
    {
        if (!IsFinite(value)) return;
        MaxEnergy = Math.Max(1f, value);
        EmitSignal(SignalName.StateChanged);
    }

    public void SetCurrentEnergy(float value)
    {
        if (!IsFinite(value)) return;
        Energy = value;
        EmitSignal(SignalName.StateChanged);
    }

    public void RestoreEnergy(float amount)
    {
        if (!IsFinite(amount) || amount <= 0) return;
        float multiplier = ProgressionEnergyRegenerationMultiplier;
        if (!IsFinite(multiplier) || multiplier < 0) multiplier = 1f;
        Energy = Math.Min(MaxEnergy, Energy + amount * multiplier);
        EmitSignal(SignalName.StateChanged);
    }

    public bool CanSpendStamina(float amount)
    {
        if (!IsFinite(amount) || amount < 0) return false;
        float multiplier = ProgressionStaminaCostMultiplier;
        if (!IsFinite(multiplier) || multiplier < 0) return false;
        float adjustedCost = amount * multiplier;
        return IsFinite(adjustedCost) && Stamina + .0001f >= adjustedCost;
    }

    public bool SpendStamina(float amount)
    {
        if (!CanSpendStamina(amount)) return false;
        // Unity TrySpend(0) succeeds without touching the regeneration deadline.
        if (amount <= 0f) return true;
        float adjustedCost = amount * ProgressionStaminaCostMultiplier;
        Stamina = Math.Max(0f, _stamina - adjustedCost);
        _staminaRegenDelay = StaminaRegenerationDelay;
        EmitSignal(SignalName.StateChanged);
        return true;
    }

    public void SetMaximumStamina(float value)
    {
        if (!IsFinite(value)) return;
        MaxStamina = Math.Max(1f, value);
        EmitSignal(SignalName.StateChanged);
    }

    public void SetCurrentStamina(float value)
    {
        if (!IsFinite(value)) return;
        Stamina = value;
        EmitSignal(SignalName.StateChanged);
    }

    public void RestoreStamina(float amount)
    {
        if (!IsFinite(amount) || amount <= 0f) return;
        float previous = _stamina;
        _stamina = Math.Min(_maxStamina, _stamina + amount);
        if (!Mathf.IsEqualApprox(previous, _stamina))
            EmitSignal(SignalName.StateChanged);
        // Like Unity StaminaResource.Restore, this does not restart the spend deadline.
    }

    public void RecalculateResourceMaximums()
    {
        float healthBonus = Vitality * 10f;
        float energyBonus = Spirit * 8f;
        foreach (string skillId in ProgressionService.Instance.UnlockedSkills)
        {
            if (!GameCatalog.Skills.TryGetValue(skillId, out SkillDefinition? skill)) continue;
            healthBonus += skill.MaximumHealthBonus;
            energyBonus += skill.MaximumEnergyBonus;
        }
        if (EquipmentService.Instance is not null)
            healthBonus += EquipmentService.Instance.BonusMaximumHealth;

        float previousHealthMax = MaxHealth;
        float previousEnergyMax = MaxEnergy;
        MaxHealth = BaseMaximumHealth + healthBonus;
        MaxEnergy = BaseMaximumEnergy + energyBonus;
        Health = Math.Clamp(Health + Math.Max(0, MaxHealth - previousHealthMax), 0, MaxHealth);
        Energy = Math.Clamp(Energy + Math.Max(0, MaxEnergy - previousEnergyMax), 0, MaxEnergy);
        EmitSignal(SignalName.StateChanged);
    }

    public float ProgressionDamageMultiplier
    {
        get
        {
            float result = 1f + Strength * .02f;
            foreach (string skillId in ProgressionService.Instance.UnlockedSkills)
                if (GameCatalog.Skills.TryGetValue(skillId, out SkillDefinition? skill))
                    result *= skill.DamageMultiplier;
            return Math.Max(1f, result);
        }
    }

    public float ProgressionMovementMultiplier
    {
        get
        {
            float result = 1f + Agility * .015f;
            foreach (string skillId in ProgressionService.Instance.UnlockedSkills)
                if (GameCatalog.Skills.TryGetValue(skillId, out SkillDefinition? skill))
                    result *= skill.MovementMultiplier;
            return Math.Max(1f, result);
        }
    }

    private float SkillProduct(Func<SkillDefinition, float> selector)
    {
        float result = 1f;
        foreach (string skillId in ProgressionService.Instance.UnlockedSkills)
            if (GameCatalog.Skills.TryGetValue(skillId, out SkillDefinition? skill))
                result *= selector(skill);
        return result;
    }

    private float SkillSum(Func<SkillDefinition, float> selector)
    {
        float result = 0f;
        foreach (string skillId in ProgressionService.Instance.UnlockedSkills)
            if (GameCatalog.Skills.TryGetValue(skillId, out SkillDefinition? skill))
                result += selector(skill);
        return result;
    }

    public float ProgressionAttackSpeedMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.AttackSpeedMultiplier), 1f, 1.65f);

    public float ProgressionStaminaCostMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.StaminaCostMultiplier), .55f, 1f);

    public float ProgressionStaminaRegenerationMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.StaminaRegenerationMultiplier), 1f, 2f);

    public float ProgressionDamageReductionBonus =>
        Math.Clamp(SkillSum(skill => skill.DamageReductionBonus), 0f, .35f);

    public float ProgressionAbilityCooldownMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.AbilityCooldownMultiplier), .60f, 1f);

    public float ProgressionCriticalChanceBonus =>
        Math.Clamp(SkillSum(skill => skill.CriticalChanceBonus), 0f, .40f);

    public float ProgressionDodgeCooldownMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.DodgeCooldownMultiplier), .55f, 1f);

    public float ProgressionHealingMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.HealingMultiplier), 1f, 2f);

    public float ProgressionEnergyRegenerationMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.EnergyRegenerationMultiplier), 1f, 2.5f);

    public float ProgressionTransformationDurationMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.TransformationDurationMultiplier), 1f, 1.75f);

    public float ProgressionParryWindowBonus =>
        Math.Clamp(SkillSum(skill => skill.ParryWindowBonus), 0f, .20f);

    public float ProgressionEnergyCostMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.EnergyCostMultiplier), .55f, 1f);

    public float ProgressionTransformationDamageMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.TransformationDamageMultiplier), 1f, 1.75f);

    public float ProgressionDodgeDistanceMultiplier =>
        Math.Clamp(SkillProduct(skill => skill.DodgeDistanceMultiplier), 1f, 1.75f);

    public PlayerSnapshot Capture() => new()
    {
        BaseMaximumHealth = BaseMaximumHealth, MaxHealth = MaxHealth, Health = Health,
        BaseMaximumEnergy = BaseMaximumEnergy, MaxEnergy = MaxEnergy, Energy = Energy,
        MaxStamina = MaxStamina, Stamina = Stamina,
        Level = Level, Experience = Experience, Currency = Currency,
        Vitality = Vitality, Strength = Strength, Agility = Agility, Spirit = Spirit,
        EquippedWeapon = EquippedWeapon, EquippedArmour = EquippedArmour,
        ActiveForm = ActiveForm, UnlockedForms = UnlockedForms.ToArray(), CurrentRegion = CurrentRegion,
        Position = [PlayerPosition.X, PlayerPosition.Y, PlayerPosition.Z],
        Rotation = [PlayerRotation.X, PlayerRotation.Y, PlayerRotation.Z, PlayerRotation.W],
        QualityPreset = QualityPreset, TargetFrameRate = TargetFrameRate,
        CameraSensitivity = CameraSensitivity, ControlScale = ControlScale,
        InvertCameraY = InvertCameraY, AimAssistEnabled = AimAssistEnabled,
        HudOpacity = HudOpacity,
        LeftHandedLayout = LeftHandedLayout, Language = Language,
        MasterVolume = MasterVolume,
        MusicVolume = MusicVolume, DialogueVolume = DialogueVolume,
        EffectsVolume = EffectsVolume,
        AmbienceVolume = AmbienceVolume, VibrationEnabled = VibrationEnabled,
        ReducedCameraShake = ReducedCameraShake, RenderScale = RenderScale,
        AntiAliasingMode = AntiAliasingMode, TextureMipmapBias = TextureMipmapBias,
        AnisotropicFilteringLevel = AnisotropicFilteringLevel,
        TextureMipmapLimit = TextureMipmapLimit, ShadowsEnabled = ShadowsEnabled,
        ShadowQuality = ShadowQuality, ShadowDistance = ShadowDistance,
        LodDetailScale = LodDetailScale, SoftParticles = SoftParticles
    };

    public void Restore(PlayerSnapshot s)
    {
        BaseMaximumHealth = Math.Max(1, s.BaseMaximumHealth);
        BaseMaximumEnergy = Math.Max(1, s.BaseMaximumEnergy);
        Vitality = Math.Clamp(s.Vitality, 0, 20);
        Strength = Math.Clamp(s.Strength, 0, 20);
        Agility = Math.Clamp(s.Agility, 0, 20);
        Spirit = Math.Clamp(s.Spirit, 0, 20);
        MaxHealth = Math.Max(1, s.MaxHealth);
        Health = Math.Clamp(s.Health, 0, MaxHealth);
        MaxEnergy = Math.Max(1, s.MaxEnergy);
        Energy = Math.Clamp(s.Energy, 0, MaxEnergy);
        MaxStamina = Math.Max(1, s.MaxStamina);
        Stamina = Math.Clamp(s.Stamina, 0, MaxStamina);

        Level = Math.Clamp(s.Level, 1, 99);
        Experience = Math.Max(0, s.Experience);
        Currency = Math.Max(0, s.Currency);

        EquippedWeapon = GameCatalog.NormalizeWeaponId(s.EquippedWeapon);
        if (!GameCatalog.Weapons.ContainsKey(EquippedWeapon)) EquippedWeapon = "weapon.training_sword";
        EquippedArmour = GameCatalog.NormalizeArmourId(s.EquippedArmour);
        if (!GameCatalog.Armours.ContainsKey(EquippedArmour)) EquippedArmour = "armour.traveler";

        ActiveForm = GameCatalog.NormalizeFormId(s.ActiveForm);
        if (!GameCatalog.Forms.ContainsKey(ActiveForm)) ActiveForm = "";
        UnlockedForms = (s.UnlockedForms ?? ["rift_awakening"])
            .Select(GameCatalog.NormalizeFormId).Where(GameCatalog.Forms.ContainsKey).ToHashSet();
        // The introductory form is a permanent base-game entitlement. An old,
        // edited or partially-corrupt save must never lock the player out of
        // every transformation by omitting it from the serialized collection.
        UnlockedForms.Add("rift_awakening");
        if (!UnlockedForms.Contains(ActiveForm))
            ActiveForm = "";

        CurrentRegion = GameCatalog.NormalizeRegionId(s.CurrentRegion);
        if (!GameCatalog.Regions.Any(r => r.Id == CurrentRegion)) CurrentRegion = "verdant_reach";
        if (s.Position is { Length: 3 }) PlayerPosition = new(s.Position[0], s.Position[1], s.Position[2]);
        if (s.Rotation is { Length: 4 })
            PlayerRotation = new Quaternion(s.Rotation[0], s.Rotation[1], s.Rotation[2], s.Rotation[3]).Normalized();

        QualityPreset = s.QualityPreset switch
        {
            "performance" => "low",
            "balanced" => "medium",
            "low" or "medium" or "high" or "ultra" => s.QualityPreset,
            _ => "medium"
        };
        TargetFrameRate = s.TargetFrameRate is 30 or 60 or 90 or 120 ? s.TargetFrameRate : 60;
        CameraSensitivity = Math.Clamp(s.CameraSensitivity, .02f, .3f);
        ControlScale = Math.Clamp(s.ControlScale, .7f, 1.5f);
        InvertCameraY = s.InvertCameraY;
        AimAssistEnabled = s.AimAssistEnabled;
        HudOpacity = Math.Clamp(s.HudOpacity, .25f, 1f);
        LeftHandedLayout = s.LeftHandedLayout;
        Language = s.Language is "en" or "1" ? "en" : "ar";
        MasterVolume = Math.Clamp(s.MasterVolume, 0, 1);
        MusicVolume = Math.Clamp(s.MusicVolume, 0, 1);
        DialogueVolume = Math.Clamp(s.DialogueVolume, 0, 1);
        EffectsVolume = Math.Clamp(s.EffectsVolume, 0, 1);
        AmbienceVolume = Math.Clamp(s.AmbienceVolume, 0, 1);
        VibrationEnabled = s.VibrationEnabled;
        ReducedCameraShake = s.ReducedCameraShake;
        RenderScale = Math.Clamp(s.RenderScale, .5f, 1.2f);
        AntiAliasingMode = Math.Clamp(s.AntiAliasingMode, 0, 5);
        TextureMipmapBias = Math.Clamp(s.TextureMipmapBias, -.5f, 2f);
        AnisotropicFilteringLevel = Math.Clamp(s.AnisotropicFilteringLevel, 0, 4);
        TextureMipmapLimit = Math.Clamp(s.TextureMipmapLimit, 0, 4);
        ShadowsEnabled = s.ShadowsEnabled;
        ShadowQuality = Math.Clamp(s.ShadowQuality, 0, 2);
        ShadowDistance = Math.Clamp(s.ShadowDistance, 0, 100);
        LodDetailScale = Math.Clamp(s.LodDetailScale, .5f, 2f);
        SoftParticles = s.SoftParticles;
        RecalculateResourceMaximums();
        EmitSignal(SignalName.SettingsChanged);
        EmitSignal(SignalName.StateChanged);
    }
}

public sealed class PlayerSnapshot
{
    public float BaseMaximumHealth { get; set; } = 100;
    public float MaxHealth { get; set; } = 100;
    public float Health { get; set; } = 100;
    public float BaseMaximumEnergy { get; set; } = 100;
    public float MaxEnergy { get; set; } = 100;
    public float Energy { get; set; } = 25;
    public float MaxStamina { get; set; } = 100;
    public float Stamina { get; set; } = 100;
    public int Level { get; set; } = 1;
    public long Experience { get; set; }
    public int Currency { get; set; }
    public int Vitality { get; set; }
    public int Strength { get; set; }
    public int Agility { get; set; }
    public int Spirit { get; set; }
    public string EquippedWeapon { get; set; } = "weapon.training_sword";
    public string EquippedArmour { get; set; } = "armour.traveler";
    public string ActiveForm { get; set; } = "";
    public string[] UnlockedForms { get; set; } = ["rift_awakening"];
    public string CurrentRegion { get; set; } = "verdant_reach";
    public float[] Position { get; set; } = [0, 1, 0];
    public float[] Rotation { get; set; } = [0, 0, 0, 1];
    public string QualityPreset { get; set; } = "medium";
    public int TargetFrameRate { get; set; } = 60;
    public float CameraSensitivity { get; set; } = .09f;
    public float ControlScale { get; set; } = 1f;
    public bool InvertCameraY { get; set; }
    public bool AimAssistEnabled { get; set; } = true;
    public float HudOpacity { get; set; } = .92f;
    public bool LeftHandedLayout { get; set; }
    public string Language { get; set; } = "ar";
    public float MasterVolume { get; set; } = 1f;
    public float MusicVolume { get; set; } = .8f;
    public float DialogueVolume { get; set; } = .85f;
    public float EffectsVolume { get; set; } = 1f;
    public float AmbienceVolume { get; set; } = .8f;
    public bool VibrationEnabled { get; set; } = true;
    public bool ReducedCameraShake { get; set; } = true;
    public float RenderScale { get; set; } = .9f;
    public int AntiAliasingMode { get; set; } = 1;
    public float TextureMipmapBias { get; set; } = .25f;
    public int AnisotropicFilteringLevel { get; set; } = 2;
    public int TextureMipmapLimit { get; set; } = 1;
    public bool ShadowsEnabled { get; set; } = true;
    public int ShadowQuality { get; set; } = 1;
    public float ShadowDistance { get; set; } = 38;
    public float LodDetailScale { get; set; } = 1;
    public bool SoftParticles { get; set; } = true;
}
