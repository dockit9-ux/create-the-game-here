using Godot;
using System;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Godot port of the original Unity DialogueSession/NPCInteractable behavior:
/// sequential localized lines, completed-quest dialogue, explicit quest choice,
/// and a pause-safe UI that restores the previous tree pause state on close.
/// </summary>
public partial class NpcDialogueController : Area3D, IWorldInteractable
{
    private static NpcDialogueController? ActiveSession;

    [Export] public string NpcId { get; set; } = "npc.mira";

    private CanvasLayer? _uiLayer;
    private Label? _speakerLabel;
    private Label? _lineLabel;
    private Button? _nextButton;
    private Button? _acceptButton;
    private Button? _declineButton;
    private Button? _closeButton;

    private NpcDefinition? _currentNpc;
    private PlayerCharacter? _player;
    private int _lineIndex;
    private bool _usingCompletedQuestDialogue;
    private bool _offeringQuest;
    private bool _showingResult;
    private bool _treeWasPaused;
    private OriginalActorVisual? _actorVisual;
    private Tween? _dialogueTypingTween;
    private bool _dialogueTyping;

    public bool HasOriginalActorVisual => _actorVisual?.IsLoaded == true;
    public bool IsDialogueActive => _uiLayer is not null && GodotObject.IsInstanceValid(_uiLayer);

    public bool AttachOriginalVisual(string scenePath)
    {
        if (_actorVisual is not null)
            return false;

        var visual = new OriginalActorVisual
        {
            Name = "OriginalNpcVisual",
            Position = Vector3.Zero
        };
        AddChild(visual);
        if (!visual.LoadOriginalScene(scenePath, .92f))
        {
            visual.QueueFree();
            return false;
        }

        visual.Play("Idle", restart: true);
        _actorVisual = visual;
        return true;
    }

    public override void _Ready()
    {
        AddToGroup("interactables");
        CollisionLayer = 0;
        CollisionMask = 1;
    }

    public bool CanInteract(PlayerCharacter player) =>
        player is not null && GodotObject.IsInstanceValid(player) &&
        player.IsInsideTree() && !IsDialogueActive &&
        (ActiveSession is null || !ActiveSession.IsDialogueActive) &&
        !GetTree().Paused && GameCatalog.NpcById.ContainsKey(NpcId);

    public string GetPrompt(PlayerCharacter player) => GetPrompt();

    public string GetPrompt()
    {
        if (!GameCatalog.NpcById.TryGetValue(NpcId, out NpcDefinition? npc))
            return "";
        string name = LocaleService.Instance.IsRtl ? npc.NameAr : npc.NameEn;
        return LocaleService.Instance.IsRtl ? "تحدث مع " + name : "Talk to " + name;
    }

    public bool Interact(PlayerCharacter player)
    {
        if (player is null || !GodotObject.IsInstanceValid(player) ||
            IsDialogueActive || (ActiveSession is not null && ActiveSession.IsDialogueActive))
            return false;

        if (!GameCatalog.NpcById.TryGetValue(NpcId, out NpcDefinition? npc) ||
            npc.Dialogue.Count == 0)
            return false;

        SceneTree tree = GetTree();
        // Do not steal focus from an already-open pause/settings/map screen.
        if (tree.Paused) return false;

        _currentNpc = npc;
        _player = player;
        _lineIndex = 0;
        _offeringQuest = false;
        _showingResult = false;
        _treeWasPaused = tree.Paused;

        string questId = GameCatalog.NormalizeQuestId(npc.QuestId);
        _usingCompletedQuestDialogue =
            !string.IsNullOrWhiteSpace(npc.QuestId) &&
            QuestService.Instance.CompletedQuests.Contains(questId) &&
            npc.CompletionDialogue.Count > 0;

        ActiveSession = this;
        AudioManager.Instance.SetMusicState("dialogue", 1.4f);
        AudioManager.Instance.PlayOneShot("ui_confirm", .7f);
        _actorVisual?.Play("Talk", restart: true);
        _actorVisual?.SetAlwaysProcess(true);
        BuildDialogueInterface();
        tree.Paused = true;
        RefreshDialogueInterface();
        return true;
    }

    private IReadOnlyList<DialogueLine> ActiveLines
    {
        get
        {
            if (_currentNpc is null) return Array.Empty<DialogueLine>();
            if (_usingCompletedQuestDialogue && _currentNpc.CompletionDialogue.Count > 0)
                return _currentNpc.CompletionDialogue;
            return _currentNpc.Dialogue;
        }
    }

    private bool CanOfferQuest()
    {
        if (_currentNpc is null || string.IsNullOrWhiteSpace(_currentNpc.QuestId))
            return false;

        string questId = GameCatalog.NormalizeQuestId(_currentNpc.QuestId);
        return GameCatalog.Quests.ContainsKey(questId) &&
            !QuestService.Instance.ActiveQuests.ContainsKey(questId) &&
            !QuestService.Instance.CompletedQuests.Contains(questId);
    }

    private void AdvanceDialogue()
    {
        if (!IsDialogueActive || _offeringQuest || _showingResult) return;

        // The first tap completes the current sentence; a second tap advances the story.
        if (_dialogueTyping)
        {
            FinishDialogueTyping();
            AudioManager.Instance.PlayOneShot("ui_confirm", .35f);
            return;
        }

        _lineIndex++;
        if (_lineIndex < ActiveLines.Count)
        {
            RefreshDialogueInterface();
            return;
        }

        if (CanOfferQuest())
        {
            _offeringQuest = true;
            RefreshDialogueInterface();
            return;
        }

        CloseDialogue();
    }

    private void AcceptQuest()
    {
        if (!IsDialogueActive || !_offeringQuest || _currentNpc is null) return;

        string questId = GameCatalog.NormalizeQuestId(_currentNpc.QuestId);
        bool accepted = QuestService.Instance.Accept(questId);
        bool english = LocaleService.Instance.CurrentLocale == "en";
        ShowDialogueLine(accepted
            ? (english
                ? "Quest accepted. Check your objective tracker."
                : "قُبلت المهمة. راقب هدفك في سجل المهمات.")
            : (english
                ? "This quest is already active or completed."
                : "هذه المهمة مقبولة أو مكتملة بالفعل."), animate: false);

        _offeringQuest = false;
        _showingResult = true;
        _acceptButton!.Visible = false;
        _declineButton!.Visible = false;
        _nextButton!.Visible = false;
        _closeButton!.Visible = true;
        _closeButton.Text = english ? "Close" : "إغلاق";
    }

    private void BuildDialogueInterface()
    {
        _uiLayer = new CanvasLayer
        {
            Name = "NpcDialogueLayer",
            Layer = 40,
            ProcessMode = ProcessModeEnum.Always
        };
        GetTree().Root.AddChild(_uiLayer);

        var dimmer = new ColorRect
        {
            Name = "DialogueBackdrop",
            Color = new Color(0, 0, 0, .52f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            ProcessMode = ProcessModeEnum.Always
        };
        dimmer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _uiLayer.AddChild(dimmer);

        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        float panelWidth = Math.Min(920f, viewport.X * .88f);
        float panelHeight = Math.Min(390f, viewport.Y * .72f);
        var panel = new PanelContainer
        {
            Name = "DialoguePanel",
            ProcessMode = ProcessModeEnum.Always,
            MouseFilter = Control.MouseFilterEnum.Stop,
            Size = new Vector2(panelWidth, panelHeight),
            Position = new Vector2((viewport.X - panelWidth) * .5f, viewport.Y - panelHeight - 18f)
        };
        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(.025f, .045f, .085f, .98f),
            BorderColor = new Color(.33f, .58f, .78f, .95f)
        };
        panelStyle.SetBorderWidthAll(2);
        panelStyle.SetCornerRadiusAll(14);
        panelStyle.ContentMarginLeft = 20;
        panelStyle.ContentMarginRight = 20;
        panelStyle.ContentMarginTop = 15;
        panelStyle.ContentMarginBottom = 15;
        panel.AddThemeStyleboxOverride("panel", panelStyle);
        _uiLayer.AddChild(panel);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 12);
        panel.AddChild(content);

        _speakerLabel = new Label
        {
            Name = "Speaker",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _speakerLabel.AddThemeFontSizeOverride("font_size", 24);
        _speakerLabel.AddThemeColorOverride("font_color", new Color(.80f, .91f, 1f));
        content.AddChild(_speakerLabel);

        var separator = new HSeparator();
        content.AddChild(separator);

        _lineLabel = new Label
        {
            Name = "DialogueLine",
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center
        };
        _lineLabel.AddThemeFontSizeOverride("font_size", 20);
        _lineLabel.AddThemeColorOverride("font_color", new Color(.96f, .97f, 1f));
        content.AddChild(_lineLabel);

        var actions = new GridContainer
        {
            Name = "DialogueActions",
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        actions.AddThemeConstantOverride("h_separation", 10);
        actions.AddThemeConstantOverride("v_separation", 8);
        content.AddChild(actions);

        _nextButton = MakeButton("التالي", AdvanceDialogue);
        _acceptButton = MakeButton("قبول المهمة", AcceptQuest);
        _declineButton = MakeButton("رفض", CloseDialogue);
        _closeButton = MakeButton("إغلاق", CloseDialogue);
        actions.AddChild(_nextButton);
        actions.AddChild(_acceptButton);
        actions.AddChild(_declineButton);
        actions.AddChild(_closeButton);

        LocaleService.Instance.ApplyDirection(panel);
    }

    private static Button MakeButton(string text, Action action)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(120, 48),
            FocusMode = Control.FocusModeEnum.None,
            ProcessMode = ProcessModeEnum.Always
        };
        button.AddThemeFontSizeOverride("font_size", 17);
        button.Pressed += () =>
        {
            AudioManager.Instance.PlayOneShot("ui_confirm", .62f);
            action();
        };
        return button;
    }

    public static float CalculateTypewriterDuration(int characterCount) =>
        Mathf.Clamp(Math.Max(0, characterCount) * .022f, .35f, 2.2f);

    private void ShowDialogueLine(string text, bool animate)
    {
        if (_lineLabel is null || !GodotObject.IsInstanceValid(_lineLabel))
            return;

        _dialogueTypingTween?.Kill();
        _dialogueTypingTween = null;
        _dialogueTyping = false;
        _lineLabel.Text = text;

        if (!animate)
        {
            _lineLabel.VisibleCharacters = -1;
            return;
        }

        int characterCount = _lineLabel.GetTotalCharacterCount();
        if (characterCount <= 1)
        {
            _lineLabel.VisibleCharacters = -1;
            return;
        }

        _lineLabel.VisibleCharacters = 0;
        _dialogueTyping = true;
        _dialogueTypingTween = CreateTween();
        _dialogueTypingTween.SetPauseMode(Tween.TweenPauseMode.Process)
            .SetTrans(Tween.TransitionType.Linear);
        _dialogueTypingTween.TweenProperty(
            _lineLabel,
            new NodePath("visible_characters"),
            characterCount,
            CalculateTypewriterDuration(characterCount));
        _dialogueTypingTween.TweenCallback(Callable.From(() =>
        {
            if (_lineLabel is not null && GodotObject.IsInstanceValid(_lineLabel))
                _lineLabel.VisibleCharacters = -1;
            _dialogueTyping = false;
            _dialogueTypingTween = null;
        }));
    }

    private void FinishDialogueTyping()
    {
        _dialogueTypingTween?.Kill();
        _dialogueTypingTween = null;
        _dialogueTyping = false;
        if (_lineLabel is not null && GodotObject.IsInstanceValid(_lineLabel))
            _lineLabel.VisibleCharacters = -1;
    }

    private void RefreshDialogueInterface()
    {
        if (_currentNpc is null || _speakerLabel is null || _lineLabel is null) return;

        bool english = LocaleService.Instance.CurrentLocale == "en";
        _speakerLabel.Text = english ? _currentNpc.NameEn : _currentNpc.NameAr;

        if (_showingResult)
        {
            // Result text is set by AcceptQuest and must not be overwritten.
            return;
        }

        if (_offeringQuest)
        {
            ShowDialogueLine(english
                ? "Will you accept this quest?"
                : "هل تقبل هذه المهمة؟", animate: false);
            _nextButton!.Visible = false;
            _acceptButton!.Visible = true;
            _declineButton!.Visible = true;
            _closeButton!.Visible = false;
            _acceptButton.Text = english ? "Accept" : "قبول المهمة";
            _declineButton.Text = english ? "Decline" : "رفض";
            return;
        }

        IReadOnlyList<DialogueLine> lines = ActiveLines;
        if (lines.Count == 0)
        {
            CloseDialogue();
            return;
        }

        DialogueLine line = lines[Math.Clamp(_lineIndex, 0, lines.Count - 1)];
        ShowDialogueLine(english ? line.English : line.Arabic, animate: true);

        _nextButton!.Visible = true;
        _nextButton.Text = english ? "Next" : "التالي";
        _acceptButton!.Visible = false;
        _declineButton!.Visible = false;
        _closeButton!.Visible = false;
    }

    public void CloseDialogue()
    {
        if (!IsDialogueActive) return;

        FinishDialogueTyping();
        _actorVisual?.Play("Idle", restart: true);
        _actorVisual?.SetAlwaysProcess(false);
        CanvasLayer? layer = _uiLayer;
        _uiLayer = null;
        _speakerLabel = null;
        _lineLabel = null;
        _nextButton = null;
        _acceptButton = null;
        _declineButton = null;
        _closeButton = null;
        _currentNpc = null;
        _player = null;
        _lineIndex = 0;
        _offeringQuest = false;
        _showingResult = false;
        _usingCompletedQuestDialogue = false;

        if (ActiveSession == this) ActiveSession = null;
        if (GodotObject.IsInstanceValid(layer)) layer.QueueFree();
        if (AudioManager.Instance.CurrentMusicState == "dialogue")
            AudioManager.Instance.SetMusicState("explore", 1.4f);
        AudioManager.Instance.PlayOneShot("ui_back", .55f);

        if (IsInsideTree())
            GetTree().Paused = _treeWasPaused;
    }

    public override void _ExitTree()
    {
        if (IsDialogueActive) CloseDialogue();
        if (ActiveSession == this) ActiveSession = null;
    }
}
