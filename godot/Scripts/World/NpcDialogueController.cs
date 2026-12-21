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
    private Button? _choicePrimaryButton;
    private Button? _choiceSecondaryButton;

    private NpcDefinition? _currentNpc;
    private PlayerCharacter? _player;
    private int _lineIndex;
    private bool _usingCompletedQuestDialogue;
    private string _offeredQuestId = "";
    private bool _offeringQuest;
    private bool _offeringStoryChoice;
    private NarrativeChoiceDefinition? _offeredStoryChoice;
    private bool _showingResult;
    private bool _treeWasPaused;
    private OriginalActorVisual? _actorVisual;
    private Tween? _dialogueTypingTween;
    private bool _dialogueTyping;
    private SubViewport? _portraitViewport;
    private OriginalActorVisual? _portraitVisual;

    public bool HasOriginalActorVisual => _actorVisual?.IsLoaded == true;
    public bool IsDialogueActive => _uiLayer is not null && GodotObject.IsInstanceValid(_uiLayer);

    public void SetAmbientAnimation(string clip)
    {
        if (IsDialogueActive || _actorVisual is null || !GodotObject.IsInstanceValid(_actorVisual))
            return;

        string safeClip = _actorVisual.HasClip(clip) ? clip : "Idle";
        _actorVisual.Play(safeClip);
    }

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
        _offeredQuestId = "";
        _offeringStoryChoice = false;
        _offeredStoryChoice = null;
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
            IReadOnlyList<DialogueLine> source = _usingCompletedQuestDialogue &&
                _currentNpc.CompletionDialogue.Count > 0
                ? _currentNpc.CompletionDialogue
                : _currentNpc.Dialogue;

            if (!_usingCompletedQuestDialogue ||
                !NarrativeChoiceCatalog.TryGetRecordedAftermath(
                    _currentNpc.Id, QuestService.Instance.StoryChoices, out DialogueLine aftermath))
                return source;

            var expanded = new List<DialogueLine>(source.Count + 1);
            foreach (DialogueLine line in source) expanded.Add(line);
            expanded.Add(aftermath);
            return expanded;
        }
    }

    private IEnumerable<string> GetNpcQuestSequence()
    {
        if (_currentNpc is null)
            yield break;

        if (!string.IsNullOrWhiteSpace(_currentNpc.QuestId))
            yield return GameCatalog.NormalizeQuestId(_currentNpc.QuestId);

        if (NarrativeChoiceCatalog.TryGetNpcFollowUpQuest(
                _currentNpc.Id, QuestService.Instance.StoryChoices, out string branchQuestId))
            yield return GameCatalog.NormalizeQuestId(branchQuestId);

        if (_currentNpc.AdditionalQuestIds is null)
            yield break;

        foreach (string questId in _currentNpc.AdditionalQuestIds)
            if (!string.IsNullOrWhiteSpace(questId))
                yield return GameCatalog.NormalizeQuestId(questId);
    }

    private string ResolvePendingNpcQuest()
    {
        foreach (string questId in GetNpcQuestSequence())
        {
            if (!GameCatalog.Quests.ContainsKey(questId) ||
                QuestService.Instance.CompletedQuests.Contains(questId))
                continue;

            if (QuestService.Instance.ActiveQuests.ContainsKey(questId))
                return "";

            return questId;
        }

        return "";
    }

    private bool CanOfferQuest()
    {
        _offeredQuestId = ResolvePendingNpcQuest();
        return !string.IsNullOrWhiteSpace(_offeredQuestId) &&
            QuestService.Instance.CanAccept(_offeredQuestId);
    }

    private bool CanOfferStoryChoice()
    {
        _offeredStoryChoice = null;
        return _usingCompletedQuestDialogue && _currentNpc is not null &&
            NarrativeChoiceCatalog.TryGetPending(
                _currentNpc.Id,
                QuestService.Instance.CompletedQuests,
                QuestService.Instance.StoryChoices,
                out _offeredStoryChoice);
    }

    private string GetQuestFlowHint()
    {
        bool english = LocaleService.Instance.CurrentLocale == "en";
        foreach (string questId in GetNpcQuestSequence())
        {
            if (QuestService.Instance.CompletedQuests.Contains(questId))
                continue;

            if (QuestService.Instance.ActiveQuests.TryGetValue(
                questId, out QuestProgress? activeProgress))
            {
                if (!activeProgress.Completed)
                    return "";

                string questName = GameCatalog.Quests.TryGetValue(
                    questId, out QuestDefinition? activeDefinition)
                    ? (english ? activeDefinition.NameEn : activeDefinition.NameAr)
                    : questId;
                return english
                    ? $"The chapter is complete. Claim the reward for \"{questName}\" in your journal to continue."
                    : $"اكتملت هذه المرحلة. استلم مكافأة \"{questName}\" من سجل المهام كي تتابع.";
            }

            IReadOnlyList<string> missing =
                QuestCampaignCatalog.GetMissingPrerequisites(
                    questId, QuestService.Instance.CompletedQuests);
            if (missing.Count == 0)
            {
                if (questId == "quest.campaign.final_resonance" &&
                    !NarrativeChoiceCatalog.AreRegionalConsequencesComplete(
                        QuestService.Instance.CompletedQuests, QuestService.Instance.StoryChoices))
                    return english
                        ? "The fivefold seal is not ready. Return to every regional guide, choose a path, and complete the consequence quest you unlocked."
                        : "لم يكتمل رنين المزارات بعد. عُد إلى مرشدي المناطق الخمس، واختر مصير كل منطقة، ثم أنجز مهمة العاقبة التي فتحها اختيارك.";
                return "";
            }

            string prerequisiteId = missing[0];
            string prerequisiteName = GameCatalog.Quests.TryGetValue(
                prerequisiteId, out QuestDefinition? prerequisite)
                ? (english ? prerequisite.NameEn : prerequisite.NameAr)
                : prerequisiteId;
            return english
                ? $"The next chapter is sealed. First complete and claim \"{prerequisiteName}\"."
                : $"الفصل التالي مختوم. أكمل مهمة \"{prerequisiteName}\" واستلم مكافأتها أولاً.";
        }

        return "";
    }

    private void ShowDialogueResult(string message)
    {
        _showingResult = true;
        ShowDialogueLine(message, animate: false);
        _nextButton!.Visible = false;
        _acceptButton!.Visible = false;
        _declineButton!.Visible = false;
        _choicePrimaryButton!.Visible = false;
        _choiceSecondaryButton!.Visible = false;
        _closeButton!.Visible = true;
        _closeButton.Text = LocaleService.Instance.CurrentLocale == "en" ? "Close" : "إغلاق";
    }

    private void AdvanceDialogue()
    {
        if (!IsDialogueActive || _offeringQuest || _offeringStoryChoice || _showingResult) return;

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

        if (CanOfferStoryChoice())
        {
            _offeringStoryChoice = true;
            RefreshDialogueInterface();
            return;
        }

        if (CanOfferQuest())
        {
            _offeringQuest = true;
            RefreshDialogueInterface();
            return;
        }

        string questFlowHint = GetQuestFlowHint();
        if (!string.IsNullOrWhiteSpace(questFlowHint))
        {
            ShowDialogueResult(questFlowHint);
            return;
        }

        CloseDialogue();
    }

    private void AcceptQuest()
    {
        if (!IsDialogueActive || !_offeringQuest || _currentNpc is null) return;

        string questId = _offeredQuestId;
        bool accepted = !string.IsNullOrWhiteSpace(questId) &&
            QuestService.Instance.Accept(questId);
        bool english = LocaleService.Instance.CurrentLocale == "en";
        string result = accepted
            ? (english
                ? "Quest accepted. Check your objective tracker."
                : "قُبلت المهمة. راقب أهدافك في سجل المهمات.")
            : (english
                ? "This chapter is not available yet. Review its prerequisites in the journal."
                : "هذا الفصل غير متاح بعد. راجع متطلباته في سجل المهمات.");
        _offeringQuest = false;
        ShowDialogueResult(result);
    }

    private void ResolveStoryChoice(string optionId)
    {
        if (!IsDialogueActive || !_offeringStoryChoice || _offeredStoryChoice is null)
            return;

        bool english = LocaleService.Instance.CurrentLocale == "en";
        bool recorded = QuestService.Instance.TryRecordStoryChoice(
            _offeredStoryChoice.Id, optionId, out NarrativeChoiceOption? option);
        _offeringStoryChoice = false;
        _offeredStoryChoice = null;

        string result = recorded && option is not null
            ? (english
                ? option.AftermathEn + "\n\nDecision recorded. Its reward and later dialogue are now saved."
                : option.AftermathAr + "\n\nتم حفظ القرار ومكافأته وأثره في الحوارات اللاحقة.")
            : (english
                ? "This decision is no longer available. Your previous story choice remains unchanged."
                : "لم يعد هذا القرار متاحاً. بقي اختيارك السابق محفوظاً دون تغيير.");
        ShowDialogueResult(result);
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
        _speakerLabel.AddThemeColorOverride("font_color", new Color(.80f, .91f, 1f));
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
        _choicePrimaryButton = MakeButton("الاختيار الأول", () =>
            ResolveStoryChoice(_offeredStoryChoice?.First.Id ?? ""));
        _choiceSecondaryButton = MakeButton("الاختيار الثاني", () =>
            ResolveStoryChoice(_offeredStoryChoice?.Second.Id ?? ""));
        actions.AddChild(_nextButton);
        actions.AddChild(_acceptButton);
        actions.AddChild(_declineButton);
        actions.AddChild(_closeButton);
        actions.AddChild(_choicePrimaryButton);
        actions.AddChild(_choiceSecondaryButton);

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
        var frameStyle = new StyleBoxFlat
        {
            BgColor = new Color(.012f, .028f, .055f, .98f),
            BorderColor = new Color(.27f, .62f, .82f, .88f)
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
        camera.LookAt(new Vector3(0f, 1.02f, 0f), Vector3.Up);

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
        _portraitVisual.Play("Talk", restart: true);
        return frame;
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
            _choicePrimaryButton!.Visible = false;
            _choiceSecondaryButton!.Visible = false;
            string offerText = GameCatalog.Quests.TryGetValue(
                _offeredQuestId, out QuestDefinition? offeredQuest)
                ? (english
                    ? offeredQuest.NameEn + "\n\n" + offeredQuest.DescriptionEn
                    : offeredQuest.NameAr + "\n\n" + offeredQuest.DescriptionAr)
                : (english ? "Will you accept this quest?" : "هل تقبل هذه المهمة؟");
            ShowDialogueLine(offerText, animate: false);
            _nextButton!.Visible = false;
            _acceptButton!.Visible = true;
            _declineButton!.Visible = true;
            _closeButton!.Visible = false;
            _acceptButton.Text = english ? "Accept" : "قبول المهمة";
            _declineButton.Text = english ? "Decline" : "رفض";
            return;
        }

        if (_offeringStoryChoice && _offeredStoryChoice is not null)
        {
            ShowDialogueLine(english
                ? _offeredStoryChoice.PromptEn
                : _offeredStoryChoice.PromptAr, animate: false);
            _nextButton!.Visible = false;
            _acceptButton!.Visible = false;
            _declineButton!.Visible = false;
            _closeButton!.Visible = false;
            _choicePrimaryButton!.Visible = true;
            _choiceSecondaryButton!.Visible = true;
            _choicePrimaryButton.Text = english
                ? _offeredStoryChoice.First.LabelEn
                : _offeredStoryChoice.First.LabelAr;
            _choiceSecondaryButton.Text = english
                ? _offeredStoryChoice.Second.LabelEn
                : _offeredStoryChoice.Second.LabelAr;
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
        _choicePrimaryButton!.Visible = false;
        _choiceSecondaryButton!.Visible = false;
        _closeButton!.Visible = false;
    }

    public void CloseDialogue()
    {
        if (!IsDialogueActive) return;

        FinishDialogueTyping();
        _portraitVisual?.Stop();
        _portraitVisual?.SetAlwaysProcess(false);
        _portraitVisual = null;
        _portraitViewport = null;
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
        _choicePrimaryButton = null;
        _choiceSecondaryButton = null;
        _currentNpc = null;
        _player = null;
        _lineIndex = 0;
        _offeringQuest = false;
        _offeringStoryChoice = false;
        _offeredStoryChoice = null;
        _showingResult = false;
        _usingCompletedQuestDialogue = false;
        _offeredQuestId = "";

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
