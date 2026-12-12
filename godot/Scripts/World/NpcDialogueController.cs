using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public partial class NpcDialogueController : Area3D
{
    [Export] public string NpcId { get; set; } = "npc.mira";
    private int _dialogueIndex;
    private AcceptDialog? _dialogue;

    public override void _Ready()
    {
        AddToGroup("interactables");
        CollisionLayer = 0;
        CollisionMask = 1;
    }

    public bool Interact(PlayerCharacter _player)
    {
        if (!GameCatalog.NpcById.TryGetValue(NpcId, out NpcDefinition? npc)) return false;
        string message;
        string title;
        string questId = GameCatalog.NormalizeQuestId(npc.QuestId);
        bool completed = !string.IsNullOrEmpty(npc.QuestId) &&
            QuestService.Instance.CompletedQuests.Contains(questId);
        title = LocaleService.Instance.IsRtl ? npc.NameAr : npc.NameEn;

        if (completed && npc.CompletionDialogue.Count > 0)
        {
            message = Pick(npc.CompletionDialogue[Math.Min(_dialogueIndex, npc.CompletionDialogue.Count - 1)]);
        }
        else
        {
            if (!string.IsNullOrEmpty(npc.QuestId) && !QuestService.Instance.ActiveQuests.ContainsKey(questId))
                QuestService.Instance.Accept(questId);
            if (npc.Dialogue.Count == 0) return false;
            message = Pick(npc.Dialogue[Math.Min(_dialogueIndex, npc.Dialogue.Count - 1)]);
        }

        _dialogueIndex = (_dialogueIndex + 1) %
            Math.Max(1, completed ? npc.CompletionDialogue.Count : npc.Dialogue.Count);
        ShowDialogue(title, message);
        return true;
    }

    private static string Pick(DialogueLine line) =>
        LocaleService.Instance.IsRtl ? line.Arabic : line.English;

    private void ShowDialogue(string title, string message)
    {
        if (_dialogue is not null && GodotObject.IsInstanceValid(_dialogue))
            _dialogue.QueueFree();
        _dialogue = new AcceptDialog
        {
            Title = title,
            DialogText = message,
            ProcessMode = ProcessModeEnum.Always
        };
        GetTree().Root.AddChild(_dialogue);
        _dialogue.Confirmed += () =>
        {
            if (_dialogue is not null && GodotObject.IsInstanceValid(_dialogue))
                _dialogue.QueueFree();
        };
        _dialogue.PopupCentered(new Vector2I(620, 250));
    }
}
