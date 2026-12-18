using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Godot equivalent of Unity AudioChannelSource. Each authored AudioStreamPlayer
/// selects the proper mixer bus and retains its per-source authored gain; global
/// user preferences remain applied once at the shared AudioServer bus, avoiding
/// multiplying the same user volume twice.
/// </summary>
public partial class AudioChannelSource : Node
{
    public enum AudioChannelKind
    {
        Music,
        SoundEffects,
        Ambience,
        Dialogue
    }

    [Export] public AudioChannelKind Channel { get; set; } = AudioChannelKind.SoundEffects;
    [Export] public NodePath AudioPlayerPath { get; set; } = new();
    [Export(PropertyHint.Range, "0,1,0.01")] public float AuthoredVolume { get; set; } = 1f;

    private Node? _audioPlayer;

    public override void _Ready()
    {
        _audioPlayer = string.IsNullOrWhiteSpace(AudioPlayerPath.ToString())
            ? null
            : GetNodeOrNull(AudioPlayerPath);
        ApplyVolume();
        GameState.Instance.SettingsChanged += OnSettingsChanged;
    }

    public void Configure(AudioChannelKind channel, Node? player, float authoredVolume = 1f)
    {
        Channel = channel;
        _audioPlayer = player;
        SetAuthoredVolume(authoredVolume);
        ApplyVolume();
    }

    public void SetAuthoredVolume(float volume)
    {
        AuthoredVolume = float.IsFinite(volume) ? Mathf.Clamp(volume, 0f, 1f) : 0f;
        ApplyVolume();
    }

    public static string BusFor(AudioChannelKind channel) => channel switch
    {
        AudioChannelKind.Music => "Music",
        AudioChannelKind.SoundEffects => "SFX",
        AudioChannelKind.Ambience => "Ambience",
        AudioChannelKind.Dialogue => "Dialogue",
        _ => "SFX"
    };

    private void OnSettingsChanged() => ApplyVolume();

    public void ApplyVolume()
    {
        if (_audioPlayer is null || !GodotObject.IsInstanceValid(_audioPlayer))
            return;
        if (_audioPlayer is not AudioStreamPlayer &&
            _audioPlayer is not AudioStreamPlayer2D &&
            _audioPlayer is not AudioStreamPlayer3D)
            return;

        _audioPlayer.Set("bus", BusFor(Channel));
        float safeVolume = float.IsFinite(AuthoredVolume)
            ? Mathf.Clamp(AuthoredVolume, 0.0001f, 1f)
            : 0.0001f;
        _audioPlayer.Set("volume_db", Mathf.LinearToDb(safeVolume));
    }

    public override void _ExitTree()
    {
        if (GameState.Instance is not null && GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.SettingsChanged -= OnSettingsChanged;
    }
}
