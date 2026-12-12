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

    public string ActiveForm { get; private set; } = "";
    public double RemainingSeconds => _remaining;

    public override void _Ready()
    {
        _owner = GetParent<PlayerCharacter>();
        if (!string.IsNullOrEmpty(GameState.Instance.ActiveForm) &&
            GameState.Instance.UnlockedForms.Contains(GameState.Instance.ActiveForm))
        {
            ActiveForm = GameState.Instance.ActiveForm;
            _remaining = GameCatalog.Forms[ActiveForm].Duration;
        }
    }

    public override void _Process(double delta)
    {
        if (string.IsNullOrEmpty(ActiveForm)) return;
        _remaining = Math.Max(0, _remaining - delta);
        if (_remaining <= 0) Deactivate();
    }

    public bool ActivateNextAvailable()
    {
        string[] available = FormOrder.Where(GameState.Instance.UnlockedForms.Contains).ToArray();
        if (available.Length == 0) return false;
        int current = Array.IndexOf(available, ActiveForm);
        string next = available[(current + 1) % available.Length];
        return Activate(next);
    }

    public bool Activate(string formId)
    {
        if (!GameCatalog.Forms.TryGetValue(formId, out FormDefinition? form) ||
            !GameState.Instance.UnlockedForms.Contains(formId)) return false;
        if (ActiveForm == formId)
        {
            Deactivate();
            return true;
        }
        if (!GameState.Instance.SpendEnergy(form.EnergyCost)) return false;
        ActiveForm = formId;
        GameState.Instance.ActiveForm = formId;
        _remaining = form.Duration;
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
