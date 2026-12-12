using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

public partial class AudioManager : Node
{
    public static AudioManager Instance { get; private set; } = null!;
    private static readonly string[] Buses = ["Music", "SFX", "Ambience"];

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        foreach (string bus in Buses) EnsureBus(bus);
        ApplySavedVolumes();
    }

    private static void EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0) return;
        AudioServer.AddBus();
        AudioServer.SetBusName(AudioServer.BusCount - 1, name);
    }

    public void ApplySavedVolumes()
    {
        SetBusVolume("Music", GameState.Instance.MusicVolume);
        SetBusVolume("SFX", GameState.Instance.EffectsVolume);
        SetBusVolume("Ambience", GameState.Instance.AmbienceVolume);
    }

    public void SetVolume(string bus, float value)
    {
        float volume = Math.Clamp(value, 0, 1);
        switch (bus)
        {
            case "Music": GameState.Instance.MusicVolume = volume; break;
            case "SFX": GameState.Instance.EffectsVolume = volume; break;
            case "Ambience": GameState.Instance.AmbienceVolume = volume; break;
            default: return;
        }
        SetBusVolume(bus, volume);
        SaveService.Instance.RequestAutosave();
    }

    private static void SetBusVolume(string name, float volume)
    {
        int index = AudioServer.GetBusIndex(name);
        if (index < 0) return;
        AudioServer.SetBusVolumeLinear(index, volume);
        AudioServer.SetBusMute(index, volume <= 0.0001f);
    }
}
