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
public partial class NpcDialogueController : Area3D, IWorldInteractable, IRegionStreamable
{
    private static NpcDialogueController? ActiveSession;

    public static Color ResolveDialogueRegionAccent(string regionId) =>
        RegionalLightingCatalog.Get(regionId).TwilightSunColor.Lightened(.14f);

    private static string ResolveCurrentDialogueRegionId()
    {
        if (WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance))
            return WorldService.Instance.CurrentRegion.Id;
        return GameState.Instance.CurrentRegion;
    }

    [Export] public string NpcId { get; set; } = "npc.mira";

    private CanvasLayer? _uiLayer;
    private Label? _speakerLabel;
    private Label? _lineLabel;
    private Button? _nextButton;
    private Button? _acceptButton;
    private Button? _declineButton;
    private Button? _closeButton;
    private VBoxContainer? _choiceContainer;

    private NpcDefinition? _currentNpc;
    private PlayerCharacter? _player;
    private int _lineIndex;
    private string _dialogueNodeId = "";
    private bool _usingCompletedQuestDialogue;
    private DialogueLine? _regionalEventReaction;
    private bool _offeringQuest;
    private bool _offeringNarrativeChoice;
    private NarrativeChoiceDefinition? _pendingNarrativeChoice;
    private bool _showingResult;
    private bool _treeWasPaused;
    private OriginalActorVisual? _actorVisual;
    private uint _streamCollisionLayer;
    private uint _streamCollisionMask;
    private Tween? _dialogueTypingTween;
    private bool _dialogueTyping;
    private bool _ambientWalking;
    private string _ambientRoutineClip = "";
    private SubViewport? _portraitViewport;
    private OriginalActorVisual? _portraitVisual;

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
        _streamCollisionLayer = WorldInteractionLayers.Interactable;
        _streamCollisionMask = 0;
        AddToGroup("interactables");
        AddToGroup("npcs");
        CollisionLayer = _streamCollisionLayer;
        CollisionMask = _streamCollisionMask;
    }

    public Vector3 StreamWorldPosition => GlobalPosition;
    public bool KeepStreamActive => IsDialogueActive;

    public void SetStreamingState(bool visible, bool simulationEnabled)
    {
        if (IsDialogueActive)
        {
            visible = true;
            simulationEnabled = true;
        }

        Visible = visible;
        CollisionLayer = simulationEnabled ? _streamCollisionLayer : 0u;
        CollisionMask = simulationEnabled ? _streamCollisionMask : 0u;
        ProcessMode = simulationEnabled
            ? ProcessModeEnum.Inherit
            : ProcessModeEnum.Disabled;
        _actorVisual?.SetAlwaysProcess(IsDialogueActive);
    }

    public void SetAmbientMovementAnimation(bool walking) =>
        SetAmbientRoutineAnimation(walking ? "Walk" : "Idle");

    public void SetAmbientRoutineAnimation(string requestedClip)
    {
        if (IsDialogueActive || _actorVisual is null ||
            !GodotObject.IsInstanceValid(_actorVisual) || !_actorVisual.IsLoaded)
            return;

        string clip = requestedClip switch
        {
            "Walk" or "Work" or "Interact" or "Talk" or "Idle" => requestedClip,
            _ => "Idle"
        };
        // Every NPC actor FBX is authored with Work/Interact/Talk actions.
        // If an older imported rig is encountered, fall back to its guaranteed
        // Idle clip rather than leaving the character frozen on a missing action.
        if (!_actorVisual.HasClip(clip))
            clip = "Idle";
        if (!_actorVisual.HasClip(clip))
            return;

        _ambientWalking = string.Equals(clip, "Walk", StringComparison.Ordinal);
        // Remember the requested ambient state even for one-shot Interact clips:
        // do not restart that gesture every physics frame after it has completed.
        if (string.Equals(_ambientRoutineClip, clip, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(_actorVisual.CurrentClip, clip, StringComparison.OrdinalIgnoreCase))
            return;

        _ambientRoutineClip = clip;
        _actorVisual.SetTalking(string.Equals(clip, "Talk", StringComparison.Ordinal));
        _actorVisual.Play(clip, restart: false);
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
        bool hasRegionalEventReaction =
            RegionalNpcReactionCatalog.TryGetCompletedReaction(npc.Id, out DialogueLine eventReaction);
        _regionalEventReaction = hasRegionalEventReaction ? eventReaction : null;
        if (hasRegionalEventReaction)
            RegionalNpcReactionCatalog.MarkReactionSeen(npc.Id);
        _player = player;
        _player.SetDialoguePresentation(true, this);
        _lineIndex = 0;
        _dialogueNodeId = npc.DialogueGraph is not null &&
            npc.DialogueGraph.ContainsKey(npc.DialogueEntryNodeId)
                ? npc.DialogueEntryNodeId
                : "";
        _offeringQuest = false;
        _offeringNarrativeChoice = false;
        _pendingNarrativeChoice = null;
        _showingResult = false;
        _treeWasPaused = tree.Paused;

        string questId = GameCatalog.NormalizeQuestId(npc.QuestId);
        _usingCompletedQuestDialogue =
            _regionalEventReaction is null &&
            !string.IsNullOrWhiteSpace(npc.QuestId) &&
            QuestService.Instance.CompletedQuests.Contains(questId) &&
            npc.CompletionDialogue.Count > 0;
        // Completed-quest epilogues take priority over the first-encounter graph.
        _dialogueNodeId = _regionalEventReaction is null &&
            !_usingCompletedQuestDialogue &&
            npc.DialogueGraph is not null &&
            npc.DialogueGraph.ContainsKey(npc.DialogueEntryNodeId)
                ? npc.DialogueEntryNodeId
                : "";
        if (_regionalEventReaction is null &&
            !_usingCompletedQuestDialogue && npc.Id == "npc.mira" &&
            WorldService.Instance.HasPersistentFlag("story.mira.trust") &&
            npc.DialogueGraph?.ContainsKey("mira_trusted_return") == true)
            _dialogueNodeId = "mira_trusted_return";

        ActiveSession = this;
        AudioManager.Instance.SetMusicState("dialogue", 1.4f);
        AudioManager.Instance.PlaySpatialCue(
            "dialogue_reveal", GlobalPosition + Vector3.Up * 1.35f,
            .7f, maxDistance: 26f, bus: "Dialogue");
        _ambientWalking = false;
        _actorVisual?.SetTalking(true);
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
            if (_regionalEventReaction is not null)
                return new[] { _regionalEventReaction! };
            if (_usingCompletedQuestDialogue && _currentNpc.CompletionDialogue.Count > 0)
            {
                if (NarrativeChoiceCatalog.TryGetRecordedAftermath(
                    _currentNpc.Id, QuestService.Instance.StoryChoices, out DialogueLine aftermath))
                    return _currentNpc.CompletionDialogue.Concat(new[] { aftermath }).ToArray();
                return _currentNpc.CompletionDialogue;
            }
            return _currentNpc.Dialogue;
        }
    }

    private bool CanOfferQuest()
    {
        if (_regionalEventReaction is not null ||
            _currentNpc is null || string.IsNullOrWhiteSpace(_currentNpc.QuestId))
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
            AudioManager.Instance.PlaySpatialCue(
                "dialogue_advance", GlobalPosition + Vector3.Up * 1.35f,
                .55f, maxDistance: 24f, bus: "Dialogue");
            return;
        }

        if (_currentNpc?.DialogueGraph is not null && !string.IsNullOrEmpty(_dialogueNodeId))
        {
            AdvanceGraphDialogue();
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

        if (TryOfferPendingNarrativeChoice())
            return;

        CloseDialogue();
    }

    private bool TryOfferPendingNarrativeChoice()
    {
        if (_currentNpc is null ||
            !NarrativeChoiceCatalog.TryGetPending(
                _currentNpc.Id,
                QuestService.Instance.CompletedQuests,
                QuestService.Instance.StoryChoices,
                out NarrativeChoiceDefinition? pendingChoice) ||
            pendingChoice is null)
            return false;

        _pendingNarrativeChoice = pendingChoice;
        _offeringNarrativeChoice = true;
        RefreshDialogueInterface();
        return true;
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
        // Give each live dialogue UI a stable speaker identity. More than one
        // NPC may open/close a dialogue during a single frame in world streaming
        // and headless acceptance, so finding the first CanvasLayer by name alone
        // can accidentally bind the next speaker's test/UI automation to an
        // already queued dialogue layer.
        string dialogueRegionId = ResolveCurrentDialogueRegionId();
        Color regionAccent = ResolveDialogueRegionAccent(dialogueRegionId);
        _uiLayer.SetMeta("eotr_dialogue_npc_id", _currentNpc?.Id ?? "");
        _uiLayer.SetMeta("eotr_dialogue_region_id", dialogueRegionId);
        _uiLayer.SetMeta("eotr_dialogue_region_accent", regionAccent.ToHtml());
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
            BorderColor = new Color(
                regionAccent.R, regionAccent.G, regionAccent.B, .95f)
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

        // Render the actual imported NPC rig in a small independent 3D viewport.
        // If the original character scene is unavailable, omit the portrait rather
        // than inserting a capsule, icon or generated substitute.
        var conversationRow = new HBoxContainer
        {
            Name = "DialogueConversationRow",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        conversationRow.AddThemeConstantOverride("separation", 14);
        content.AddChild(conversationRow);

        _choiceContainer = new VBoxContainer
        {
            Name = "DialogueBranchChoices",
            Visible = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _choiceContainer.AddThemeConstantOverride("separation", 8);
        content.AddChild(_choiceContainer);

        Control? portraitFrame = BuildOriginalNpcPortrait(viewport);
        if (portraitFrame is not null)
            conversationRow.AddChild(portraitFrame);

        var dialogueColumn = new VBoxContainer
        {
            Name = "DialogueTextColumn",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        dialogueColumn.AddThemeConstantOverride("separation", 8);
        conversationRow.AddChild(dialogueColumn);

        _speakerLabel = new Label
        {
            Name = "Speaker",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _speakerLabel.AddThemeFontSizeOverride("font_size", 24);
        _speakerLabel.AddThemeColorOverride(
            "font_color", regionAccent.Lightened(.18f));
        dialogueColumn.AddChild(_speakerLabel);

        var separator = new HSeparator();
        dialogueColumn.AddChild(separator);

        _lineLabel = new Label
        {
            Name = "DialogueLine",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center
        };
        _lineLabel.AddThemeFontSizeOverride("font_size", 20);
        _lineLabel.AddThemeColorOverride("font_color", new Color(.96f, .97f, 1f));
        dialogueColumn.AddChild(_lineLabel);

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

    public static bool HasOriginalNpcPortrait(string npcId) =>
        GameCatalog.NpcById.ContainsKey(npcId) && ActorSceneCatalog.HasNpc(npcId);

    private Control? BuildOriginalNpcPortrait(Vector2 viewportSize)
    {
        if (_currentNpc is null ||
            !HasOriginalNpcPortrait(_currentNpc.Id))
            return null;

        float portraitWidth = Mathf.Clamp(viewportSize.X * .28f, 88f, 138f);
        float portraitHeight = Mathf.Clamp(viewportSize.Y * .23f, 126f, 162f);
        var frame = new PanelContainer
        {
            Name = "OriginalNpcPortraitFrame",
            CustomMinimumSize = new Vector2(portraitWidth, portraitHeight),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        Color portraitAccent = ResolveDialogueRegionAccent(
            ResolveCurrentDialogueRegionId());
        var frameStyle = new StyleBoxFlat
        {
            BgColor = new Color(.012f, .028f, .055f, .98f),
            BorderColor = new Color(
                portraitAccent.R, portraitAccent.G, portraitAccent.B, .88f)
        };
        frameStyle.SetBorderWidthAll(2);
        frameStyle.SetCornerRadiusAll(10);
        frame.AddThemeStyleboxOverride("panel", frameStyle);

        var container = new SubViewportContainer
        {
            Name = "OriginalNpcPortraitViewportContainer",
            Stretch = true,
            StretchShrink = 1,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        frame.AddChild(container);

        _portraitViewport = new SubViewport
        {
            Name = "OriginalNpcPortraitViewport",
            Size = new Vector2I(320, 420),
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            HandleInputLocally = false,
            ProcessMode = ProcessModeEnum.Always
        };
        container.AddChild(_portraitViewport);

        var stage = new Node3D
        {
            Name = "OriginalNpcPortraitStage",
            ProcessMode = ProcessModeEnum.Always
        };
        _portraitViewport.AddChild(stage);

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(.012f, .028f, .054f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(.50f, .64f, .78f),
            AmbientLightEnergy = .82f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        stage.AddChild(new WorldEnvironment
        {
            Name = "PortraitEnvironment",
            Environment = environment
        });

        var camera = new Camera3D
        {
            Name = "OriginalNpcPortraitCamera",
            Position = new Vector3(0f, 1.18f, 3.35f),
            Fov = 35f,
            Current = true
        };
        stage.AddChild(camera);
        // The complete portrait hierarchy is assembled off-tree before its frame
        // is attached to the dialogue panel. Use the explicit-position variant so
        // the preview camera can orient safely before entering its SubViewport tree.
        camera.LookAtFromPosition(
            camera.Position,
            new Vector3(0f, 1.02f, 0f),
            Vector3.Up);

        stage.AddChild(new DirectionalLight3D
        {
            Name = "PortraitKeyLight",
            RotationDegrees = new Vector3(-28f, -24f, 0f),
            LightColor = new Color(.88f, .94f, 1f),
            LightEnergy = 1.35f,
            ShadowEnabled = false
        });
        stage.AddChild(new OmniLight3D
        {
            Name = "PortraitRimLight",
            Position = new Vector3(1.45f, 1.85f, -.7f),
            LightColor = new Color(.18f, .62f, .98f),
            LightEnergy = 1.15f,
            OmniRange = 4.2f,
            ShadowEnabled = false
        });

        _portraitVisual = new OriginalActorVisual
        {
            Name = "OriginalNpcPortraitRig",
            Position = Vector3.Zero,
            ProcessMode = ProcessModeEnum.Always
        };
        stage.AddChild(_portraitVisual);

        if (!_portraitVisual.LoadOriginalScene(ActorSceneCatalog.NpcScenePath(_currentNpc.Id), .92f))
        {
            _portraitVisual.QueueFree();
            _portraitVisual = null;
            _portraitViewport.QueueFree();
            _portraitViewport = null;
            frame.QueueFree();
            return null;
        }

        _portraitVisual.SetAlwaysProcess(true);
        _portraitVisual.SetTalking(true);
        _portraitVisual.Play("Talk", restart: true);
        return frame;
    }

    private Button MakeButton(string text, Action action)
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
            AudioManager.Instance.PlaySpatialCue(
                "dialogue_advance", GlobalPosition + Vector3.Up * 1.35f,
                .55f, maxDistance: 24f, bus: "Dialogue");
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
        ApplyFacialCueFromDialogueText(text);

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

    private void ApplyFacialCueFromDialogueText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        string? expression = ContainsAny(text,
            "anger", "angry", "betray", "traitor", "hate", "revenge",
            "destroy", "attack", "kill", "غضب", "غاضب", "خيانة", "خائن",
            "انتقام", "هجوم", "اقتل", "دمّر")
            ? "Facial_Anger"
            : ContainsAny(text,
                "impossible", "suddenly", "unbelievable", "what happened",
                "really?", "i cannot believe", "danger", "مستحيل", "فجأة",
                "لا أصدق", "ماذا حدث", "حقاً", "صدمة", "خطر")
                ? "Facial_Surprise"
                : ContainsAny(text,
                    "thank you", "welcome", "hope", "glad", "wonderful", "saved",
                    "شكراً", "مرحباً", "أمل", "سعيد", "ممتن", "نجوت")
                    ? "Facial_Happy"
                    : ContainsAny(text,
                        "lost", "grief", "miss you", "sorry", "mourning", "dead",
                        "فقدت", "حزن", "أشتاق", "اشتقت", "أسف", "رحل", "مات")
                        ? "Facial_Sad"
                        : ContainsAny(text,
                            "run", "monster", "terrified", "panic", "hide", "flee",
                            "اهرب", "وحش", "خائف", "رعب", "اختبئ", "فرّ")
                            ? "Facial_Fear"
                            : ContainsAny(text,
                                "worried", "careful", "please", "be cautious",
                                "قلق", "انتبه", "احذر", "رجاء", "أرجوك")
                                ? "Facial_Concern"
                                : null;

        foreach (OriginalActorVisual? visual in new[] { _actorVisual, _portraitVisual })
        {
            if (visual is null || !GodotObject.IsInstanceValid(visual))
                continue;
            visual.ClearFacialExpression();
            if (expression is not null)
                visual.SetFacialExpression(expression, 1.08f);
            visual.SetTalking(true);
        }
    }

    private static bool ContainsAny(string text, params string[] terms)
    {
        foreach (string term in terms)
            if (text.Contains(term, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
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

        if (_offeringNarrativeChoice && _pendingNarrativeChoice is not null)
        {
            RefreshNarrativeChoice(english);
            return;
        }

        if (_currentNpc.DialogueGraph is not null &&
            !string.IsNullOrWhiteSpace(_dialogueNodeId))
        {
            RefreshBranchingDialogue(english);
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

    private void RefreshNarrativeChoice(bool english)
    {
        if (_pendingNarrativeChoice is null ||
            _choiceContainer is null ||
            !GodotObject.IsInstanceValid(_choiceContainer))
        {
            CloseDialogue();
            return;
        }

        NarrativeChoiceDefinition choice = _pendingNarrativeChoice;
        ShowDialogueLine(
            english ? choice.PromptEn : choice.PromptAr,
            animate: true);

        foreach (Node child in _choiceContainer.GetChildren())
            child.QueueFree();
        _choiceContainer.Visible = true;

        var firstButton = MakeButton(
            english ? choice.First.LabelEn : choice.First.LabelAr,
            () => SelectNarrativeChoice(choice.First.Id));
        firstButton.Name = "CampaignChoice_" + choice.Id + "_" + choice.First.Id;
        firstButton.CustomMinimumSize = new Vector2(0, 48);
        firstButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _choiceContainer.AddChild(firstButton);

        var secondButton = MakeButton(
            english ? choice.Second.LabelEn : choice.Second.LabelAr,
            () => SelectNarrativeChoice(choice.Second.Id));
        secondButton.Name = "CampaignChoice_" + choice.Id + "_" + choice.Second.Id;
        secondButton.CustomMinimumSize = new Vector2(0, 48);
        secondButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _choiceContainer.AddChild(secondButton);

        _nextButton!.Visible = false;
        _acceptButton!.Visible = false;
        _declineButton!.Visible = false;
        _closeButton!.Visible = false;
    }

    private void SelectNarrativeChoice(string optionId)
    {
        if (!IsDialogueActive || !_offeringNarrativeChoice ||
            _pendingNarrativeChoice is null)
            return;

        if (!QuestService.Instance.TryRecordStoryChoice(
            _pendingNarrativeChoice.Id, optionId, out NarrativeChoiceOption? option) ||
            option is null)
        {
            RefreshDialogueInterface();
            return;
        }

        foreach (Node node in GetTree().GetNodesInGroup("bosses"))
            if (node is BossCharacter boss &&
                GodotObject.IsInstanceValid(boss) &&
                boss.BossId == "boss.rift_sovereign")
                boss.RefreshCampaignConsequenceProfile();

        // A saved final-boss victory followed by the fifth choice unlocks the
        // ending immediately; a live final boss receives the new route profile.
        QuestService.Instance.NotifyFinalBossDefeated();

        bool english = LocaleService.Instance.CurrentLocale == "en";
        _offeringNarrativeChoice = false;
        _pendingNarrativeChoice = null;

        if (_choiceContainer is not null && GodotObject.IsInstanceValid(_choiceContainer))
        {
            foreach (Node child in _choiceContainer.GetChildren())
                child.QueueFree();
            _choiceContainer.Visible = false;
        }

        ShowDialogueLine(
            english ? option.AftermathEn : option.AftermathAr,
            animate: false);
        _showingResult = true;
        _nextButton!.Visible = false;
        _acceptButton!.Visible = false;
        _declineButton!.Visible = false;
        _closeButton!.Visible = true;
        _closeButton.Text = english ? "Close" : "إغلاق";

        AudioManager.Instance.PlaySpatialCue(
            "quest_complete", GlobalPosition + Vector3.Up * 1.35f,
            .72f, maxDistance: 26f, bus: "Dialogue");
    }

    private void RefreshBranchingDialogue(bool english)
    {
        if (_currentNpc?.DialogueGraph is null ||
            !_currentNpc.DialogueGraph.TryGetValue(_dialogueNodeId, out DialogueNodeDefinition? node))
        {
            CloseDialogue();
            return;
        }

        ShowDialogueLine(english ? node.Line.English : node.Line.Arabic, animate: true);
        IReadOnlyList<DialogueChoiceDefinition> visibleChoices = node.Choices
            .Where(IsDialogueChoiceAvailable)
            .ToArray();
        RebuildDialogueChoices(visibleChoices, english);

        _nextButton!.Visible = visibleChoices.Count == 0;
        _nextButton.Text = english
            ? (node.EndsConversation ? "Continue" : "Next")
            : (node.EndsConversation ? "متابعة" : "التالي");
        _acceptButton!.Visible = false;
        _declineButton!.Visible = false;
        _closeButton!.Visible = false;
    }

    private void RebuildDialogueChoices(
        IReadOnlyList<DialogueChoiceDefinition> choices, bool english)
    {
        if (_choiceContainer is null || !GodotObject.IsInstanceValid(_choiceContainer))
            return;

        foreach (Node child in _choiceContainer.GetChildren())
            child.QueueFree();

        _choiceContainer.Visible = choices.Count > 0;
        foreach (DialogueChoiceDefinition choice in choices)
        {
            var button = MakeButton(
                english ? choice.English : choice.Arabic,
                () => SelectDialogueChoice(choice.Id));
            button.Name = "DialogueChoice_" + choice.Id;
            button.CustomMinimumSize = new Vector2(0, 46);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _choiceContainer.AddChild(button);
        }
    }

    private bool IsDialogueChoiceAvailable(DialogueChoiceDefinition choice) =>
        choice.Conditions.All(EvaluateDialogueCondition);

    private static bool EvaluateDialogueCondition(DialogueCondition condition)
    {
        return condition.Type switch
        {
            DialogueConditionType.PersistentFlagSet =>
                WorldService.Instance.HasPersistentFlag(condition.Value),
            DialogueConditionType.PersistentFlagNotSet =>
                !WorldService.Instance.HasPersistentFlag(condition.Value),
            DialogueConditionType.QuestActive =>
                QuestService.Instance.ActiveQuests.ContainsKey(
                    GameCatalog.NormalizeQuestId(condition.Value)),
            DialogueConditionType.QuestCompleted =>
                QuestService.Instance.CompletedQuests.Contains(
                    GameCatalog.NormalizeQuestId(condition.Value)),
            DialogueConditionType.HasItem =>
                InventoryService.Instance.Count(condition.Value) >= Math.Max(1, condition.Amount),
            DialogueConditionType.LevelAtLeast =>
                GameState.Instance.Level >= Math.Max(1, condition.Amount),
            DialogueConditionType.RegionDiscovered =>
                WorldService.Instance.DiscoveredRegions.Contains(
                    GameCatalog.NormalizeRegionId(condition.Value)),
            DialogueConditionType.LocationDiscovered =>
                WorldService.Instance.DiscoveredLocations.Contains(condition.Value),
            DialogueConditionType.BossDefeated =>
                WorldService.Instance.CompletedBosses.Contains(condition.Value),
            DialogueConditionType.FormUnlocked =>
                GameState.Instance.UnlockedForms.Contains(condition.Value),
            _ => false
        };
    }

    private void SelectDialogueChoice(string choiceId)
    {
        if (!IsDialogueActive || _currentNpc?.DialogueGraph is null ||
            !_currentNpc.DialogueGraph.TryGetValue(_dialogueNodeId, out DialogueNodeDefinition? node))
            return;

        DialogueChoiceDefinition? choice = node.Choices.FirstOrDefault(item => item.Id == choiceId);
        if (choice is null || !IsDialogueChoiceAvailable(choice) ||
            !CanApplyDialogueEffects(choice.Effects))
        {
            RefreshDialogueInterface();
            return;
        }

        // The game tree is paused for the dialogue. All effects are prevalidated
        // before the first mutation, making a selected story choice transactional
        // with respect to quest, inventory, world flags and location discovery.
        foreach (DialogueEffect effect in choice.Effects)
        {
            if (!ApplyDialogueEffect(effect))
            {
                GD.PushError($"[EOTR][DIALOGUE] Prevalidated effect failed: {effect.Type}/{effect.Value}.");
                RefreshDialogueInterface();
                return;
            }
        }

        if (string.IsNullOrWhiteSpace(choice.NextNodeId) ||
            !_currentNpc.DialogueGraph.ContainsKey(choice.NextNodeId))
        {
            GD.PushError($"[EOTR][DIALOGUE] Choice '{choice.Id}' points to a missing story node.");
            CloseDialogue();
            return;
        }

        _dialogueNodeId = choice.NextNodeId;
        AudioManager.Instance.PlaySpatialCue(
            "dialogue_reveal", GlobalPosition + Vector3.Up * 1.35f,
            .65f, maxDistance: 26f, bus: "Dialogue");
        RefreshDialogueInterface();
    }

    private bool CanApplyDialogueEffects(IReadOnlyList<DialogueEffect> effects)
    {
        foreach (DialogueEffect effect in effects)
        {
            int amount = Math.Max(1, effect.Amount);
            bool allowed = effect.Type switch
            {
                DialogueEffectType.SetPersistentFlag or DialogueEffectType.ClearPersistentFlag =>
                    !string.IsNullOrWhiteSpace(effect.Value),
                DialogueEffectType.GiveItem =>
                    effect.Amount > 0 && InventoryService.Instance.CanAddItem(effect.Value, effect.Amount),
                DialogueEffectType.RemoveItem =>
                    effect.Amount > 0 && InventoryService.Instance.Count(effect.Value) >= effect.Amount,
                DialogueEffectType.AddCurrency =>
                    effect.Amount >= 0 && GameState.Instance.Currency <= int.MaxValue - effect.Amount,
                DialogueEffectType.AcceptQuest =>
                    GameCatalog.Quests.ContainsKey(GameCatalog.NormalizeQuestId(effect.Value)) &&
                    !QuestService.Instance.ActiveQuests.ContainsKey(GameCatalog.NormalizeQuestId(effect.Value)) &&
                    !QuestService.Instance.CompletedQuests.Contains(GameCatalog.NormalizeQuestId(effect.Value)),
                DialogueEffectType.DiscoverLocation =>
                    GameCatalog.MapLocations.Any(location => location.Id == effect.Value) &&
                    !WorldService.Instance.DiscoveredLocations.Contains(effect.Value),
                _ => false
            };
            if (!allowed)
                return false;
        }
        return true;
    }

    private bool ApplyDialogueEffect(DialogueEffect effect)
    {
        int amount = Math.Max(0, effect.Amount);
        return effect.Type switch
        {
            DialogueEffectType.SetPersistentFlag =>
                WorldService.Instance.SetPersistentFlag(effect.Value) ||
                WorldService.Instance.HasPersistentFlag(effect.Value),
            DialogueEffectType.ClearPersistentFlag =>
                WorldService.Instance.SetPersistentFlag(effect.Value, false) ||
                !WorldService.Instance.HasPersistentFlag(effect.Value),
            DialogueEffectType.GiveItem =>
                InventoryService.Instance.AddItem(effect.Value, amount),
            DialogueEffectType.RemoveItem =>
                InventoryService.Instance.RemoveItem(effect.Value, amount),
            DialogueEffectType.AddCurrency =>
                AddDialogueCurrency(amount),
            DialogueEffectType.AcceptQuest =>
                QuestService.Instance.Accept(effect.Value),
            DialogueEffectType.DiscoverLocation =>
                WorldService.Instance.DiscoverLocation(effect.Value),
            _ => false
        };
    }

    private static bool AddDialogueCurrency(int amount)
    {
        InventoryService.Instance.AddCurrency(amount);
        return true;
    }

    private void AdvanceGraphDialogue()
    {
        if (_currentNpc?.DialogueGraph is null ||
            !_currentNpc.DialogueGraph.TryGetValue(_dialogueNodeId, out DialogueNodeDefinition? node))
        {
            CloseDialogue();
            return;
        }

        if (!string.IsNullOrWhiteSpace(node.NextNodeId))
        {
            if (!_currentNpc.DialogueGraph.ContainsKey(node.NextNodeId))
            {
                GD.PushError($"[EOTR][DIALOGUE] Node '{node.Id}' points to missing node '{node.NextNodeId}'.");
                CloseDialogue();
                return;
            }
            _dialogueNodeId = node.NextNodeId;
            RefreshDialogueInterface();
            return;
        }

        if (node.EndsConversation)
        {
            if (node.OfferQuestOnEnd && CanOfferQuest())
            {
                _offeringQuest = true;
                RefreshDialogueInterface();
                return;
            }

            // Completed chapter quests still need their permanent decision.
            // Graph-based NPC dialogue used to close here before the shared
            // narrative-choice path could run.
            if (TryOfferPendingNarrativeChoice())
                return;

            CloseDialogue();
            return;
        }

        if (node.Choices.Count == 0)
        {
            GD.PushError($"[EOTR][DIALOGUE] Node '{node.Id}' has no choices, next node or end condition.");
            CloseDialogue();
        }
    }

    public void CloseDialogue()
    {
        if (!IsDialogueActive) return;

        FinishDialogueTyping();
        _portraitVisual?.SetTalking(false);
        _portraitVisual?.ClearFacialExpression();
        _portraitVisual?.Stop();
        _portraitVisual?.SetAlwaysProcess(false);
        _portraitVisual = null;
        _portraitViewport = null;
        _ambientWalking = false;
        _actorVisual?.SetTalking(false);
        _actorVisual?.ClearFacialExpression();
        _actorVisual?.Play("Idle", restart: true);
        _actorVisual?.SetAlwaysProcess(false);
        _player?.SetDialoguePresentation(false, null);
        CanvasLayer? layer = _uiLayer;
        _uiLayer = null;
        _speakerLabel = null;
        _lineLabel = null;
        _nextButton = null;
        _choiceContainer = null;
        _dialogueNodeId = "";
        _acceptButton = null;
        _declineButton = null;
        _closeButton = null;
        _currentNpc = null;
        _player = null;
        _lineIndex = 0;
        _offeringQuest = false;
        _offeringNarrativeChoice = false;
        _pendingNarrativeChoice = null;
        _showingResult = false;
        _usingCompletedQuestDialogue = false;
        _regionalEventReaction = null;

        if (ActiveSession == this) ActiveSession = null;
        if (GodotObject.IsInstanceValid(layer)) layer.QueueFree();
        if (AudioManager.Instance.CurrentMusicState == "dialogue")
            AudioManager.Instance.SetMusicState("explore", 1.4f);
        AudioManager.Instance.PlaySpatialCue(
            "dialogue_advance", GlobalPosition + Vector3.Up * 1.35f,
            .4f, maxDistance: 24f, bus: "Dialogue");

        if (IsInsideTree())
            GetTree().Paused = _treeWasPaused;
    }

    public override void _ExitTree()
    {
        if (IsDialogueActive) CloseDialogue();
        if (ActiveSession == this) ActiveSession = null;
    }
}
