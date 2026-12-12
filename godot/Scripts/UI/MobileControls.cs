using Godot;
using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.UI;

public partial class MobileControls : Control
{
    private sealed record ActionButton(string Id, string Glyph, Vector2 Anchor, float Radius);
    private static readonly ActionButton[] Buttons =
    [
        new("attack_light", "⚔", new(.86f,.82f), .065f),
        new("attack_heavy", "✦", new(.95f,.70f), .055f),
        new("jump", "↑", new(.74f,.88f), .048f),
        new("dodge", "↗", new(.73f,.72f), .048f),
        new("block", "◈", new(.95f,.89f), .048f),
        new("ability_primary", "✧", new(.65f,.58f), .045f),
        new("ability_secondary", "✺", new(.77f,.57f), .045f),
        new("transform", "⚡", new(.91f,.53f), .045f),
        new("interact", "◎", new(.56f,.83f), .042f)
    ];

    private readonly Dictionary<int, string> _actionPointers = new();
    private int _stickPointer = -1;
    private int _cameraPointer = -1;
    private Vector2 _stickOrigin;
    private Vector2 _stickValue;
    private PlayerCharacter? _player;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _player = GetTree().GetFirstNodeInGroup("player") as PlayerCharacter;
        QueueRedraw();
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (inputEvent is InputEventScreenTouch touch)
            HandleTouch(touch);
        else if (inputEvent is InputEventScreenDrag drag)
            HandleDrag(drag);
    }

    private void HandleTouch(InputEventScreenTouch touch)
    {
        if (touch.Pressed)
        {
            string? action = ActionAt(touch.Position);
            if (action is not null)
            {
                _actionPointers[touch.Index] = action;
                _player?.SetMobileAction(action, true);
            }
            else if (touch.Position.X < Size.X * .42f && touch.Position.Y > Size.Y * .46f && _stickPointer == -1)
            {
                _stickPointer = touch.Index;
                _stickOrigin = touch.Position;
                UpdateStick(touch.Position);
            }
            else if (touch.Position.X > Size.X * .42f && _cameraPointer == -1)
                _cameraPointer = touch.Index;
        }
        else
        {
            if (_actionPointers.Remove(touch.Index, out string? released))
                _player?.SetMobileAction(released, false);
            if (touch.Index == _stickPointer)
            {
                _stickPointer = -1;
                _stickValue = Vector2.Zero;
                _player?.SetMobileMove(Vector2.Zero);
            }
            if (touch.Index == _cameraPointer)
                _cameraPointer = -1;
            QueueRedraw();
        }
    }

    private void HandleDrag(InputEventScreenDrag drag)
    {
        if (drag.Index == _stickPointer)
            UpdateStick(drag.Position);
        else if (drag.Index == _cameraPointer)
            _player?.SetMobileCameraDelta(drag.Relative);
    }

    private void UpdateStick(Vector2 position)
    {
        float radius = Math.Min(Size.X, Size.Y) * .105f;
        _stickValue = ((position - _stickOrigin) / Math.Max(radius, 1)).LimitLength(1);
        _player?.SetMobileMove(_stickValue);
        QueueRedraw();
    }

    private string? ActionAt(Vector2 position)
    {
        foreach (ActionButton button in Buttons)
        {
            Vector2 center = new(button.Anchor.X * Size.X, button.Anchor.Y * Size.Y);
            float radius = button.Radius * Math.Min(Size.X, Size.Y);
            if (position.DistanceTo(center) <= radius) return button.Id;
        }
        return null;
    }

    public override void _Draw()
    {
        if (Size.X <= 0 || Size.Y <= 0) return;
        float basis = Math.Min(Size.X, Size.Y);
        Vector2 stickCenter = _stickPointer >= 0 ? _stickOrigin : new Vector2(Size.X * .16f, Size.Y * .79f);
        float stickRadius = basis * .105f;
        DrawCircle(stickCenter, stickRadius, new Color(.02f, .06f, .10f, .26f));
        DrawArc(stickCenter, stickRadius, 0, Mathf.Tau, 48, new Color(.72f,.88f,.96f,.42f), 2);
        DrawCircle(stickCenter + _stickValue * stickRadius * .62f, stickRadius * .4f, new Color(.55f,.78f,.92f,.46f));
        foreach (ActionButton button in Buttons)
        {
            Vector2 center = new(button.Anchor.X * Size.X, button.Anchor.Y * Size.Y);
            float radius = button.Radius * basis;
            bool active = _actionPointers.Values.Contains(button.Id);
            DrawCircle(center, radius, active ? new Color(.10f,.25f,.38f,.80f) : new Color(.02f,.07f,.13f,.40f));
            DrawArc(center, radius, 0, Mathf.Tau, 36, new Color(.60f,.86f,.98f,.68f), 2);
            DrawString(ThemeDB.FallbackFont, center + new Vector2(-radius * .34f, radius * .31f),
                button.Glyph, HorizontalAlignment.Center, radius * .72f, 22, Colors.White);
        }
    }
}
