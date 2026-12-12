using Godot;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

public partial class SaveService : Node
{
    public static SaveService Instance { get; private set; } = null!;
    public const int SlotCount = 3;
    private const int SchemaVersion = 1;
    private bool _autosaveRequested;
    private double _autosaveClock;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = false };

    public override void _EnterTree() => Instance = this;

    public override void _Process(double delta)
    {
        if (!_autosaveRequested) return;
        _autosaveClock += delta;
        if (_autosaveClock < 1.2) return;
        _autosaveClock = 0;
        _autosaveRequested = false;
        SaveSlot(1);
    }

    public void RequestAutosave() => _autosaveRequested = true;

    private string SaveDirectory => Path.Combine(OS.GetUserDataDir(), "saves");
    private string SlotPath(int slot) => Path.Combine(SaveDirectory, $"slot_{slot}.json");

    public bool HasSlot(int slot) => slot is >= 1 and <= SlotCount &&
        (TryRead(SlotPath(slot)) is not null || TryRead(SlotPath(slot) + ".bak") is not null);

    public bool HasAnySave() => Enumerable.Range(1, SlotCount).Any(HasSlot);

    public int LatestSlot()
    {
        int bestSlot = 0;
        long bestTimestamp = -1;
        for (int slot = 1; slot <= SlotCount; slot++)
        {
            SavePayload? payload = TryRead(SlotPath(slot));
            if (payload is not null && payload.Timestamp > bestTimestamp)
            {
                bestTimestamp = payload.Timestamp;
                bestSlot = slot;
            }
        }
        return bestSlot;
    }

    public bool SaveSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount) return false;
        try
        {
            Directory.CreateDirectory(SaveDirectory);
            var payload = new SavePayload
            {
                SchemaVersion = SchemaVersion,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                GameState = GameState.Instance.Capture(),
                Progression = ProgressionService.Instance.Capture(),
                Inventory = InventoryService.Instance.Capture(),
                Quests = QuestService.Instance.Capture(),
                World = WorldService.Instance.Capture()
            };
            string payloadJson = JsonSerializer.Serialize(payload, _jsonOptions);
            string checksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payloadJson)));
            var envelope = new SaveEnvelope { PayloadJson = payloadJson, Checksum = checksum };
            string destination = SlotPath(slot);
            string temporary = destination + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(envelope, _jsonOptions));
            if (File.Exists(destination))
                File.Copy(destination, destination + ".bak", overwrite: true);
            File.Move(temporary, destination, overwrite: true);
            GD.Print($"[EOTR] Save slot {slot} committed.");
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError($"[EOTR] Save slot {slot} failed: {exception.Message}");
            return false;
        }
    }

    public bool LoadSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount) return false;
        SavePayload? payload = TryRead(SlotPath(slot)) ?? TryRead(SlotPath(slot) + ".bak");
        if (payload is null) return false;
        try
        {
            GameState.Instance.Restore(payload.GameState);
            ProgressionService.Instance.Restore(payload.Progression);
            InventoryService.Instance.Restore(payload.Inventory);
            QuestService.Instance.Restore(payload.Quests);
            WorldService.Instance.Restore(payload.World);
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError($"[EOTR] Save restore failed: {exception.Message}");
            return false;
        }
    }

    private SavePayload? TryRead(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            SaveEnvelope? envelope = JsonSerializer.Deserialize<SaveEnvelope>(File.ReadAllText(path), _jsonOptions);
            if (envelope is null || string.IsNullOrEmpty(envelope.PayloadJson) || string.IsNullOrEmpty(envelope.Checksum))
                return null;
            string actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(envelope.PayloadJson)));
            if (!CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(actual), Convert.FromHexString(envelope.Checksum)))
                return null;
            SavePayload? payload = JsonSerializer.Deserialize<SavePayload>(envelope.PayloadJson, _jsonOptions);
            if (payload is null || payload.SchemaVersion > SchemaVersion) return null;
            return payload;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[EOTR] Ignoring invalid save '{Path.GetFileName(path)}': {exception.Message}");
            return null;
        }
    }

    private sealed class SaveEnvelope
    {
        public string PayloadJson { get; set; } = "";
        public string Checksum { get; set; } = "";
    }

    private sealed class SavePayload
    {
        public int SchemaVersion { get; set; }
        public long Timestamp { get; set; }
        public PlayerSnapshot GameState { get; set; } = new();
        public ProgressionSnapshot Progression { get; set; } = new();
        public InventorySnapshot Inventory { get; set; } = new();
        public QuestSnapshot Quests { get; set; } = new();
        public WorldSnapshot World { get; set; } = new();
    }
}
