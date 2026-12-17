using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Lightweight, top-down regional cartography drawn from the same authored
/// world-space coordinates used by discovery and shrine travel. Only discovered
/// locations are supplied by the caller; hidden content is never revealed.
/// </summary>
public partial class WorldMapCanvas : Control
{
    private const float WorldMinX = -11f;
    private const float WorldMaxX = 11f;
    private const float WorldMinZ = -3f;
    private const float WorldMaxZ = 21f;
    private const float MapInset = 18f;

    private MapLocationDefinition[] _locations = [];
    private Vector3? _playerPosition;
    private string _regionId = "";

    public int VisibleMarkerCount => _locations.Length;
    public bool HasPlayerMarker => _playerPosition.HasValue;
    public string RegionId => _regionId;

    public static MapLocationDefinition[] GetDiscoveredLocations(
        string regionId,
        IEnumerable<MapLocationDefinition> catalog,
        IEnumerable<string> discoveredLocationIds)
    {
        string normalizedRegion = GameCatalog.NormalizeRegionId(regionId);
        HashSet<string> discovered = discoveredLocationIds.ToHashSet(StringComparer.Ordinal);
        return catalog
            .Where(location =>
                GameCatalog.NormalizeRegionId(location.RegionId) == normalizedRegion &&
                discovered.Contains(location.Id))
            .OrderBy(location => location.Id, StringComparer.Ordinal)
            .ToArray();
    }

    public static Vector2 WorldToMap(Vector3 worldPosition, Vector2 canvasSize)
    {
        float width = Math.Max(1f, canvasSize.X - MapInset * 2f);
        float height = Math.Max(1f, canvasSize.Y - MapInset * 2f);
        float x = Mathf.Clamp(
            (worldPosition.X - WorldMinX) / (WorldMaxX - WorldMinX), 0f, 1f);
        float z = Mathf.Clamp(
            (worldPosition.Z - WorldMinZ) / (WorldMaxZ - WorldMinZ), 0f, 1f);
        return new Vector2(MapInset + x * width, MapInset + z * height);
    }

    public void Configure(
        string regionId,
        IEnumerable<MapLocationDefinition> discoveredLocations,
        Vector3? playerPosition)
    {
        _regionId = GameCatalog.NormalizeRegionId(regionId);
        _locations = discoveredLocations
            .Where(location => GameCatalog.NormalizeRegionId(location.RegionId) == _regionId)
            .ToArray();
        _playerPosition = playerPosition;
        QueueRedraw();
    }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(520f, 212f);
        MouseFilter = MouseFilterEnum.Ignore;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Size.X < MapInset * 2f || Size.Y < MapInset * 2f)
            return;

        DrawRect(new Rect2(Vector2.Zero, Size),
            new Color(.012f, .028f, .052f, .98f), true);
        DrawRect(new Rect2(1f, 1f, Size.X - 2f, Size.Y - 2f),
            new Color(.16f, .30f, .39f, .9f), false, 1.5f);

        Rect2 plot = new(
            new Vector2(MapInset, MapInset),
            new Vector2(Size.X - MapInset * 2f, Size.Y - MapInset * 2f));

        // Cartographic grid and restrained topographic contours. These are map
        // graphics only; all gameplay markers remain anchored to authored positions.
        for (int i = 1; i <= 7; i++)
        {
            float x = plot.Position.X + plot.Size.X * i / 8f;
            float y = plot.Position.Y + plot.Size.Y * i / 8f;
            DrawLine(new Vector2(x, plot.Position.Y),
                new Vector2(x, plot.End.Y), new Color(.32f, .53f, .61f, .18f), 1f);
            DrawLine(new Vector2(plot.Position.X, y),
                new Vector2(plot.End.X, y), new Color(.32f, .53f, .61f, .18f), 1f);
        }

        DrawContour(new Vector2(.20f, .28f), .17f, new Color(.33f, .57f, .56f, .25f));
        DrawContour(new Vector2(.70f, .68f), .23f, new Color(.33f, .57f, .56f, .22f));
        DrawContour(new Vector2(.48f, .40f), .11f, new Color(.43f, .66f, .66f, .17f));

        // Northern compass cue.
        Vector2 compass = new(plot.End.X - 16f, plot.Position.Y + 12f);
        DrawLine(compass + new Vector2(0, 10), compass + new Vector2(0, -8),
            new Color(.78f, .88f, .90f, .88f), 1.7f, true);
        DrawLine(compass + new Vector2(0, -8), compass + new Vector2(-4, -2),
            new Color(.78f, .88f, .90f, .88f), 1.7f, true);
        DrawLine(compass + new Vector2(0, -8), compass + new Vector2(4, -2),
            new Color(.78f, .88f, .90f, .88f), 1.7f, true);

        foreach (MapLocationDefinition location in _locations)
            DrawLocationMarker(location);

        if (_playerPosition.HasValue)
            DrawPlayerMarker(_playerPosition.Value);
    }

    private void DrawContour(Vector2 normalizedCenter, float radius, Color color)
    {
        Vector2 center = new(
            MapInset + normalizedCenter.X * (Size.X - MapInset * 2f),
            MapInset + normalizedCenter.Y * (Size.Y - MapInset * 2f));
        float baseRadius = Math.Min(Size.X, Size.Y) * radius;
        for (int ring = 0; ring < 3; ring++)
        {
            float r = baseRadius * (1f + ring * .38f);
            DrawArc(center, r, .12f + ring * .24f, Mathf.Tau - .20f - ring * .17f,
                48, new Color(color.R, color.G, color.B, color.A / (ring + 1f)),
                1.15f, true);
        }
    }

    private void DrawLocationMarker(MapLocationDefinition location)
    {
        Vector2 point = WorldToMap(location.MarkerPosition, Size);
        Color color = MarkerColor(location.Kind);
        float radius = location.Kind switch
        {
            MapLocationKind.Boss => 6.4f,
            MapLocationKind.Shrine => 5.7f,
            MapLocationKind.Secret or MapLocationKind.Dungeon => 5.2f,
            _ => 4.6f
        };

        DrawCircle(point, radius + 3.0f, new Color(color.R, color.G, color.B, .18f));
        DrawCircle(point, radius, new Color(.012f, .025f, .04f, .98f));
        DrawArc(point, radius + 1.2f, 0f, Mathf.Tau, 28, color, 1.8f, true);

        if (location.Kind == MapLocationKind.Boss)
        {
            DrawLine(point + new Vector2(-3, -3), point + new Vector2(3, 3), color, 1.7f, true);
            DrawLine(point + new Vector2(3, -3), point + new Vector2(-3, 3), color, 1.7f, true);
        }
        else if (location.Kind == MapLocationKind.Shrine)
        {
            DrawLine(point + new Vector2(0, -3), point + new Vector2(0, 3), color, 1.7f, true);
            DrawLine(point + new Vector2(-3, 0), point + new Vector2(3, 0), color, 1.7f, true);
        }
        else
        {
            DrawCircle(point, 2.0f, color);
        }
    }

    private void DrawPlayerMarker(Vector3 playerPosition)
    {
        Vector2 point = WorldToMap(playerPosition, Size);
        Color playerColor = new(.96f, .98f, 1f, 1f);
        DrawCircle(point, 9.5f, new Color(.30f, .76f, 1f, .22f));
        DrawCircle(point, 5.2f, playerColor);
        DrawArc(point, 8.0f, 0f, Mathf.Tau, 28,
            new Color(.30f, .80f, 1f, .95f), 1.5f, true);
    }

    private static Color MarkerColor(MapLocationKind kind) => kind switch
    {
        MapLocationKind.Shrine => new Color(.25f, .91f, .78f),
        MapLocationKind.Boss => new Color(1f, .34f, .24f),
        MapLocationKind.Quest => new Color(1f, .79f, .30f),
        MapLocationKind.Cave or MapLocationKind.Dungeon => new Color(.62f, .68f, .98f),
        MapLocationKind.Secret => new Color(.82f, .55f, 1f),
        MapLocationKind.Village => new Color(.45f, .86f, .48f),
        MapLocationKind.LockedArea => new Color(.83f, .88f, .92f),
        _ => new Color(.50f, .78f, .95f)
    };
}
