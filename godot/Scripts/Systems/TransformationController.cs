using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.Systems;

public partial class TransformationController : Node
{
    [Signal] public delegate void FormChangedEventHandler(string formId);
    private static readonly string[] FormOrder =
        ["rift_awakening", "wildheart_ascension", "astral_ascendant", "rift_sovereign"];
    private PlayerCharacter _owner = null!;
    private double _remaining;
    private double _cooldownRemaining;
    private int _selectedIndex = FormOrder.Length - 1;

    public string ActiveForm { get; private set; } = "";
    public double RemainingSeconds => _remaining;
    public double CooldownRemaining => _cooldownRemaining;
    public bool IsActive => !string.IsNullOrEmpty(ActiveForm);
    public string ActiveAbilityId =>
        GameCatalog.Forms.TryGetValue(ActiveForm, out FormDefinition? active)
            ? active.UniqueAbilityId : "";
    public AbilityDefinition? ActiveAbility =>
        GameCatalog.Abilities.TryGetValue(ActiveAbilityId, out AbilityDefinition? ability)
            ? ability : null;

    public override void _Ready()
    {
        _owner = GetParent<PlayerCharacter>();
        if (!string.IsNullOrEmpty(GameState.Instance.ActiveForm) &&
            GameState.Instance.UnlockedForms.Contains(GameState.Instance.ActiveForm))
        {
            ActiveForm = GameState.Instance.ActiveForm;
            _remaining = GameCatalog.Forms[ActiveForm].Duration *
                GameState.Instance.ProgressionTransformationDurationMultiplier;
        }
    }

    public override void _Process(double delta)
    {
        _cooldownRemaining = Math.Max(0, _cooldownRemaining - delta);
        if (string.IsNullOrEmpty(ActiveForm)) return;
        _remaining = Math.Max(0, _remaining - delta);
        if (_remaining <= 0) Deactivate();
    }

    public bool ActivateNextAvailable()
    {
        if (IsActive || _cooldownRemaining > 0) return false;
        for (int offset = 1; offset <= FormOrder.Length; offset++)
        {
            int candidate = (_selectedIndex + offset) % FormOrder.Length;
            string formId = FormOrder[candidate];
            if (!GameState.Instance.UnlockedForms.Contains(formId)) continue;
            if (!Activate(formId)) return false;
            return true;
        }
        return false;
    }

    public bool Activate(string formId)
    {
        if (!GameCatalog.Forms.TryGetValue(formId, out FormDefinition? form) ||
            !GameState.Instance.UnlockedForms.Contains(formId) ||
            IsActive || _cooldownRemaining > 0 ||
            !GameCatalog.Abilities.ContainsKey(form.UniqueAbilityId))
            return false;
        if (!GameState.Instance.SpendEnergy(form.EnergyCost)) return false;
        ActiveForm = formId;
        _selectedIndex = Array.IndexOf(FormOrder, formId);
        GameState.Instance.ActiveForm = formId;
        _remaining = form.Duration *
            GameState.Instance.ProgressionTransformationDurationMultiplier;
        _cooldownRemaining = Math.Max(0,
            form.Cooldown * GameState.Instance.ProgressionAbilityCooldownMultiplier);
        _owner.BeginTransformationSequence(formId);
        EmitSignal(SignalName.FormChanged, formId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool Unlock(string formId)
    {
        if (!GameCatalog.Forms.ContainsKey(formId)) return false;
        bool added = GameState.Instance.UnlockedForms.Add(formId);
        if (added) SaveService.Instance.RequestAutosave();
        return added;
    }

    public void Deactivate()
    {
        ActiveForm = "";
        _remaining = 0;
        GameState.Instance.ActiveForm = "";
        _owner.BeginTransformationSequence("");
        EmitSignal(SignalName.FormChanged, "");
        GameState.Instance.EmitSignal(GameState.SignalName.StateChanged);
        SaveService.Instance.RequestAutosave();
    }
}
