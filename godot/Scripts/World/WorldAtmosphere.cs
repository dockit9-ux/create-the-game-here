using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public partial class WorldAtmosphere : Node
{
    [Export] public float DayLengthSeconds { get; set; } = 900f;
    private double _weatherClock;

    public override void _Process(double delta)
    {
        WorldService.Instance.WorldTimeHours =
            (WorldService.Instance.WorldTimeHours + (float)delta * 24f / DayLengthSeconds) % 24f;
        _weatherClock += delta;
        if (_weatherClock < 20) return;
        _weatherClock = 0;
        string[] weather = GameCatalog.GetRegion(GameState.Instance.CurrentRegion).Weather;
        if (weather.Length > 0)
            WorldService.Instance.CurrentWeather = weather[GD.RandRange(0, weather.Length - 1)];
    }
}
