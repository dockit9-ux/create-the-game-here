using Godot;

namespace EchoesOfTheRift.Core;

public partial class GameState : Node
{
    public static GameState Instance { get; private set; } = null!;

    [Signal] public delegate void StateChangedEventHandler();
    [Signal] public delegate void PlayerDamagedEventHandler(float amount);
    [Signal] public delegate void PlayerDefeatedEventHandler();

    public float MaxHealth { get; set; } = 100;
    public float Health { get; set; } = 100;
    public float MaxEnergy { get; set; } = 100;
    public float Energy { get; set; } = 100;
    public float MaxStamina { get; set; } = 100;
    public float Stamina { get; set; } = 100;
    public int Level { get; set; } = 1;
    public int Experience { get; set; }
    public int Currency { get; set; } = 100;
    public string EquippedWeapon { get; set; } = "single_sword";
    public string EquippedArmour { get; set; } = "traveller";
    public string ActiveForm { get; set; } = "";
    public HashSet<string> UnlockedForms { get; set; } = ["rift_awakening"];
    public string CurrentRegion { get; set; } = "verdant_reach";
    public Vector3 PlayerPosition { get; set; } = new(0, 1, 0);
    public string QualityPreset { get; set; } = "balanced";
    public string Language { get; set; } = "ar";
    public float MusicVolume { get; set; } = .75f;
    public float EffectsVolume { get; set; } = .9f;
    public float AmbienceVolume { get; set; } = .7f;
    public bool VibrationEnabled { get; set; } = true;
    private double _staminaRegenDelay;

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null!;
    }

    public override void _Process(double delta)
    {
        if (_staminaRegenDelay > 0)
            _staminaRegenDelay = Math.Max(0, _staminaRegenDelay - delta);
        else if (Stamina < MaxStamina)
        {
            Stamina = Math.Min(MaxStamina, Stamina + 18f * (float)delta);
            EmitSignal(SignalName.StateChanged);
        }
    }

    public void ApplyDamage(float amount)
    {
        if (amount <= 0 || Health <= 0) return;
        Health = Math.Max(0, Health - amount);
        EmitSignal(SignalName.PlayerDamaged, amount);
        EmitSignal(SignalName.StateChanged);
        if (Health <= 0) EmitSignal(SignalName.PlayerDefeated);
    }

    public void Heal(float amount)
    {
        Health = Math.Min(MaxHealth, Health + Math.Max(0, amount));
        EmitSignal(SignalName.StateChanged);
    }

    public bool SpendEnergy(float amount)
    {
        if (amount < 0 || Energy < amount) return false;
        Energy -= amount;
        EmitSignal(SignalName.StateChanged);
        return true;
    }

    public void RestoreEnergy(float amount)
    {
        Energy = Math.Min(MaxEnergy, Energy + Math.Max(0, amount));
        EmitSignal(SignalName.StateChanged);
    }

    public bool SpendStamina(float amount)
    {
        if (amount < 0 || Stamina < amount) return false;
        Stamina -= amount;
        _staminaRegenDelay = .8;
        EmitSignal(SignalName.StateChanged);
        return true;
    }

    public PlayerSnapshot Capture() => new()
    {
        MaxHealth = MaxHealth, Health = Health, MaxEnergy = MaxEnergy, Energy = Energy,
        MaxStamina = MaxStamina, Stamina = Stamina, Level = Level, Experience = Experience,
        Currency = Currency, EquippedWeapon = EquippedWeapon, EquippedArmour = EquippedArmour,
        ActiveForm = ActiveForm, UnlockedForms = UnlockedForms.ToArray(), CurrentRegion = CurrentRegion,
        Position = [PlayerPosition.X, PlayerPosition.Y, PlayerPosition.Z], QualityPreset = QualityPreset,
        Language = Language, MusicVolume = MusicVolume, EffectsVolume = EffectsVolume,
        AmbienceVolume = AmbienceVolume, VibrationEnabled = VibrationEnabled
    };

    public void Restore(PlayerSnapshot s)
    {
        MaxHealth = Math.Max(1, s.MaxHealth);
        Health = Math.Clamp(s.Health, 0, MaxHealth);
        MaxEnergy = Math.Max(1, s.MaxEnergy);
        Energy = Math.Clamp(s.Energy, 0, MaxEnergy);
        MaxStamina = Math.Max(1, s.MaxStamina);
        Stamina = Math.Clamp(s.Stamina, 0, MaxStamina);
        Level = Math.Max(1, s.Level);
        Experience = Math.Max(0, s.Experience);
        Currency = Math.Max(0, s.Currency);
        EquippedWeapon = GameCatalog.Weapons.ContainsKey(s.EquippedWeapon) ? s.EquippedWeapon : "single_sword";
        EquippedArmour = string.IsNullOrWhiteSpace(s.EquippedArmour) ? "traveller" : s.EquippedArmour;
        ActiveForm = GameCatalog.Forms.ContainsKey(s.ActiveForm) ? s.ActiveForm : "";
        UnlockedForms = (s.UnlockedForms ?? ["rift_awakening"]).Where(GameCatalog.Forms.ContainsKey).ToHashSet();
        if (UnlockedForms.Count == 0) UnlockedForms.Add("rift_awakening");
        CurrentRegion = GameCatalog.Regions.Any(r => r.Id == s.CurrentRegion) ? s.CurrentRegion : "verdant_reach";
        if (s.Position is { Length: 3 }) PlayerPosition = new(s.Position[0], s.Position[1], s.Position[2]);
        QualityPreset = s.QualityPreset is "performance" or "balanced" or "high" ? s.QualityPreset : "balanced";
        Language = s.Language == "en" ? "en" : "ar";
        MusicVolume = Math.Clamp(s.MusicVolume, 0, 1);
        EffectsVolume = Math.Clamp(s.EffectsVolume, 0, 1);
        AmbienceVolume = Math.Clamp(s.AmbienceVolume, 0, 1);
        VibrationEnabled = s.VibrationEnabled;
        EmitSignal(SignalName.StateChanged);
    }
}

public sealed class PlayerSnapshot
{
    public float MaxHealth { get; set; } = 100;
    public float Health { get; set; } = 100;
    public float MaxEnergy { get; set; } = 100;
    public float Energy { get; set; } = 100;
    public float MaxStamina { get; set; } = 100;
    public float Stamina { get; set; } = 100;
    public int Level { get; set; } = 1;
    public int Experience { get; set; }
    public int Currency { get; set; }
    public string EquippedWeapon { get; set; } = "single_sword";
    public string EquippedArmour { get; set; } = "traveller";
    public string ActiveForm { get; set; } = "";
    public string[] UnlockedForms { get; set; } = ["rift_awakening"];
    public string CurrentRegion { get; set; } = "verdant_reach";
    public float[] Position { get; set; } = [0, 1, 0];
    public string QualityPreset { get; set; } = "balanced";
    public string Language { get; set; } = "ar";
    public float MusicVolume { get; set; } = .75f;
    public float EffectsVolume { get; set; } = .9f;
    public float AmbienceVolume { get; set; } = .7f;
    public bool VibrationEnabled { get; set; } = true;
}
