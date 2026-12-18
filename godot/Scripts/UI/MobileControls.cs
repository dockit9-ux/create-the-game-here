using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;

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
        new("interact", "◎", new(.56f,.83f), .042f),
        new("lock_on", "⊙", new(.57f,.66f), .042f),
        new("sprint", "»", new(.59f,.47f), .042f)
    ];

    private readonly Dictionary<int, string> _actionPointers = new();
    private int _stickPointer = -1;
    private int _cameraPointer = -1;
    private int _pinchPointer = -1;
    private readonly Dictionary<int, Vector2> _touchPositions = new();
    private const float MinimumTouchTargetDiameter = 48f;
    private const float JoystickDeadZone = .10f;
    private float _lastPinchDistance;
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

    public override void _Process(double delta)
    {
        float opacity = Mathf.Clamp(GameState.Instance.HudOpacity, .25f, 1f);
        if (Math.Abs(Modulate.A - opacity) > .005f)
            Modulate = new Color(1f, 1f, 1f, opacity);
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (inputEvent is InputEventScreenTouch touch)
            HandleTouch(touch);
        else if (inputEvent is InputEventScreenDrag drag)
            HandleDrag(drag);
    }

    public override void _Notification(int what)
    {
        // 2017 = NOTIFICATION_APPLICATION_FOCUS_OUT in Godot 4.8.
        if (what == 2017)
            ResetPointers();
    }

    public override void _ExitTree() => ResetPointers();

    private Rect2 SafeRect()
    {
        Rect2 result = new(Vector2.Zero, Size);
        Vector2I screen = DisplayServer.WindowGetSize();
        Rect2I safe = DisplayServer.GetDisplaySafeArea();
        if (screen.X > 0 && screen.Y > 0 && safe.Size.X > 0 && safe.Size.Y > 0)
        {
            result.Position = new Vector2(
                safe.Position.X / (float)screen.X * Size.X,
                safe.Position.Y / (float)screen.Y * Size.Y);
            result.Size = new Vector2(
                safe.Size.X / (float)screen.X * Size.X,
                safe.Size.Y / (float)screen.Y * Size.Y);
        }
        return result;
    }

    private Vector2 EffectiveAnchor(Vector2 anchor)
    {
        if (GameState.Instance.LeftHandedLayout)
            anchor.X = 1f - anchor.X;
        return anchor;
    }

    private Vector2 AnchorPosition(Vector2 anchor)
    {
        Rect2 safe = SafeRect();
        Vector2 effective = EffectiveAnchor(anchor);
        return safe.Position + new Vector2(effective.X * safe.Size.X, effective.Y * safe.Size.Y);
    }

    private bool IsJoystickSide(float x) =>
        GameState.Instance.LeftHandedLayout ? x > Size.X * .58f : x < Size.X * .42f;

    private void HandleTouch(InputEventScreenTouch touch)
    {
        if (touch.Pressed)
        {
            string? action = ActionAt(touch.Position);
            if (action is not null)
            {
                _actionPointers[touch.Index] = action;
                _player?.SetMobileAction(action, true);
                _player?.TriggerHapticFeedback(.22f, .03f);
            }
            else if (touch.Position.Y > Size.Y * .46f && IsJoystickSide(touch.Position.X) && _stickPointer == -1)
            {
                _stickPointer = touch.Index;
                _stickOrigin = touch.Position;
                UpdateStick(touch.Position);
            }
            else if (_cameraPointer == -1)
            {
                _cameraPointer = touch.Index;
                _touchPositions[touch.Index] = touch.Position;
            }
            else if (_pinchPointer == -1)
            {
                _pinchPointer = touch.Index;
                _touchPositions[touch.Index] = touch.Position;
                _lastPinchDistance = CurrentPinchDistance();
            }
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
            _touchPositions.Remove(touch.Index);
            if (touch.Index == _cameraPointer)
            {
                _cameraPointer = _pinchPointer;
                _pinchPointer = -1;
                _lastPinchDistance = 0;
            }
            else if (touch.Index == _pinchPointer)
            {
                _pinchPointer = -1;
                _lastPinchDistance = 0;
            }
            QueueRedraw();
        }
    }

    private void HandleDrag(InputEventScreenDrag drag)
    {
        if (drag.Index == _stickPointer)
            UpdateStick(drag.Position);
        else if (drag.Index == _cameraPointer || drag.Index == _pinchPointer)
        {
            float previousDistance = _lastPinchDistance;
            _touchPositions[drag.Index] = drag.Position;
            if (_cameraPointer >= 0 && _pinchPointer >= 0)
            {
                float currentDistance = CurrentPinchDistance();
                if (previousDistance > 0 && currentDistance > 0)
                    _player?.SetMobileZoomDelta(-(currentDistance - previousDistance) * .012f);
                _lastPinchDistance = currentDistance;
            }
            else if (drag.Index == _cameraPointer)
                _player?.SetMobileCameraDelta(drag.Relative);
        }
    }

    private float CurrentPinchDistance()
    {
        if (!_touchPositions.TryGetValue(_cameraPointer, out Vector2 first) ||
            !_touchPositions.TryGetValue(_pinchPointer, out Vector2 second))
            return 0;
        return first.DistanceTo(second);
    }

    public static Vector2 ApplyRadialDeadZone(Vector2 input, float deadZone = JoystickDeadZone)
    {
        float safeDeadZone = Mathf.Clamp(deadZone, 0f, .45f);
        float magnitude = input.Length();
        if (!float.IsFinite(magnitude) || magnitude <= safeDeadZone)
            return Vector2.Zero;

        float remappedMagnitude = Mathf.Clamp(
            (magnitude - safeDeadZone) / (1f - safeDeadZone), 0f, 1f);
        return input / magnitude * remappedMagnitude;
    }

    public static float ComputeTouchTargetRadius(float visualRadius, float controlScale)
    {
        float safeScale = Mathf.Clamp(controlScale, .7f, 1.5f);
        float minimumRadius = MinimumTouchTargetDiameter * .5f * Math.Max(1f, safeScale);
        return Math.Max(Math.Max(0f, visualRadius), minimumRadius);
    }

    private void UpdateStick(Vector2 position)
    {
        float scale = Math.Clamp(GameState.Instance.ControlScale, .7f, 1.5f);
        float radius = Math.Min(Size.X, Size.Y) * .105f * scale;
        Vector2 raw = ((position - _stickOrigin) / Math.Max(radius, 1)).LimitLength(1f);
        _stickValue = ApplyRadialDeadZone(raw);
        _player?.SetMobileMove(_stickValue);
        QueueRedraw();
    }

    private string? ActionAt(Vector2 position)
    {
        float scale = Math.Clamp(GameState.Instance.ControlScale, .7f, 1.5f);
        float basis = Math.Min(Size.X, Size.Y);
        foreach (ActionButton button in Buttons)
        {
            Vector2 center = AnchorPosition(button.Anchor);
            float visualRadius = button.Radius * basis * scale;
            float hitRadius = ComputeTouchTargetRadius(visualRadius, scale);
            if (position.DistanceTo(center) <= hitRadius) return button.Id;
        }
        return null;
    }

    private void ResetPointers()
    {
        foreach (string action in _actionPointers.Values.ToArray())
            _player?.SetMobileAction(action, false);
        _actionPointers.Clear();
        _stickPointer = -1;
        _cameraPointer = -1;
        _pinchPointer = -1;
        _touchPositions.Clear();
        _lastPinchDistance = 0;
        _stickValue = Vector2.Zero;
        _player?.SetMobileMove(Vector2.Zero);
        _player?.CancelMobileCameraInertia();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.X <= 0 || Size.Y <= 0) return;
        float basis = Math.Min(Size.X, Size.Y);
        float scale = Math.Clamp(GameState.Instance.ControlScale, .7f, 1.5f);
        Rect2 safe = SafeRect();

        float stickX = GameState.Instance.LeftHandedLayout ? .84f : .16f;
        Vector2 stickCenter = _stickPointer >= 0
            ? _stickOrigin
            : safe.Position + new Vector2(safe.Size.X * stickX, safe.Size.Y * .79f);
        float stickRadius = basis * .105f * scale;
        DrawCircle(stickCenter, stickRadius, new Color(.02f, .06f, .10f, .26f));
        DrawArc(stickCenter, stickRadius, 0, Mathf.Tau, 48, new Color(.72f,.88f,.96f,.42f), 2);
        DrawCircle(stickCenter + _stickValue * stickRadius * .62f,
            stickRadius * .4f, new Color(.55f,.78f,.92f,.46f));

        foreach (ActionButton button in Buttons)
        {
            Vector2 center = AnchorPosition(button.Anchor);
            float radius = button.Radius * basis * scale;
            bool active = _actionPointers.Values.Contains(button.Id);
            DrawCircle(center, radius,
                active ? new Color(.10f,.25f,.38f,.80f) : new Color(.02f,.07f,.13f,.40f));
            DrawArc(center, radius, 0, Mathf.Tau, 36, new Color(.60f,.86f,.98f,.68f), 2);
            DrawString(ThemeDB.FallbackFont,
                center + new Vector2(-radius * .34f, radius * .31f),
                button.Glyph, HorizontalAlignment.Center, radius * .72f, 22, Colors.White);
        }
    }
}
