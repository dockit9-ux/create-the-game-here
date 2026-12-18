using Godot;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

public partial class SaveService : Node
{
    public static SaveService Instance { get; private set; } = null!;
    public const int SlotCount = 3;
    public const int CurrentSchemaVersion = 3;
    private const string LegacySlotPrefix = "echoes-save-slot-";
    private const string LegacySingleSave = "echoes-save.json";
    private bool _autosaveRequested;
    private double _autosaveClock;
    private int _activeSlot = 1;
    private long _saveWorkerTaskId = -1;
    private int _pendingSaveSlot;
    private BackgroundSaveResult? _pendingSaveResult;

    public event Action<int, bool, string>? SaveCompleted;
    public bool IsAsyncSavePending => _saveWorkerTaskId >= 0;
    private string SettingsPath => Path.Combine(OS.GetUserDataDir(), "eotr-settings.cfg");
    public int ActiveSlot => Math.Clamp(_activeSlot, 1, SlotCount);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        var settings = new ConfigFile();
        if (settings.Load(SettingsPath) == Error.Ok)
            _activeSlot = Math.Clamp((int)settings.GetValue("save", "active_slot", 1).AsInt64(), 1, SlotCount);
    }

    public bool SelectSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount) return false;
        _activeSlot = slot;
        var settings = new ConfigFile();
        settings.SetValue("save", "active_slot", slot);
        Error result = settings.Save(SettingsPath);
        if (result != Error.Ok)
            GD.PushWarning($"[EOTR] Could not persist the active save slot: {result}");
        return true;
    }

    public override void _ExitTree()
    {
        // Prevent a worker from continuing to touch user:// after the service is
        // gone. Shutdown is the one intentionally blocking persistence boundary.
        CompletePendingAsyncSave(wait: true, notify: false);
        if (Instance == this)
            Instance = null!;
    }

    public override void _Notification(int what)
    {
        // Godot 4.8: 2017=application focus out, 2015=application paused,
        // 2014=application resumed, 1007=Android Back, 1006=desktop close,
        // 2009=low-memory warning. Mobile can be killed while suspended, so
        // queue on focus loss and make the paused boundary durable.
        if (what == 2017)
        {
            if (GameState.Instance is not null && !IsAsyncSavePending)
                QueueSaveSlot(ActiveSlot);
            return;
        }

        if (what is 1006 or 1007 or 2015 or 2009)
        {
            if (GameState.Instance is null)
                return;

            int slot = ActiveSlot;
            bool hadPendingSlot = IsAsyncSavePending && _pendingSaveSlot == slot;
            bool pendingWriteSucceeded = CompletePendingAsyncSave(wait: true, notify: true);
            if (!hadPendingSlot || !pendingWriteSucceeded)
                SaveSlot(slot);
        }
    }

    public override void _Process(double delta)
    {
        CompletePendingAsyncSave(wait: false, notify: true);

        if (!_autosaveRequested)
            return;

        _autosaveClock += delta;
        if (_autosaveClock < 1.2 || IsAsyncSavePending)
            return;

        // Keep the request queued if another save is still completing. Capture
        // gameplay state on the main thread; serialization and disk I/O run off-thread.
        if (QueueSaveSlot(ActiveSlot))
        {
            _autosaveClock = 0;
            _autosaveRequested = false;
        }
    }

    private string SaveDirectory => Path.Combine(OS.GetUserDataDir(), "saves");
    private string SlotPath(int slot) => Path.Combine(SaveDirectory, $"slot_{slot}.json");
    private string LegacySlotPath(int slot) => Path.Combine(OS.GetUserDataDir(), LegacySlotPrefix + slot + ".json");
    private string LegacySlotBackupPath(int slot) => LegacySlotPath(slot) + ".bak";

    public void RequestAutosave() => _autosaveRequested = true;

    public bool HasSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount) return false;
        return TryReadEnvelope(SlotPath(slot)) is not null ||
               TryReadEnvelope(SlotPath(slot) + ".bak") is not null ||
               TryReadUnitySave(LegacySlotPath(slot)) is not null ||
               TryReadUnitySave(LegacySlotBackupPath(slot)) is not null ||
               (slot == 1 && (TryReadUnitySave(Path.Combine(OS.GetUserDataDir(), LegacySingleSave)) is not null ||
                              TryReadUnitySave(Path.Combine(OS.GetUserDataDir(), LegacySingleSave + ".bak")) is not null));
    }

    public bool HasAnySave() => Enumerable.Range(1, SlotCount).Any(HasSlot);

    public int LatestSlot()
    {
        int bestSlot = 0;
        long bestTimestamp = long.MinValue;
        for (int slot = 1; slot <= SlotCount; slot++)
        {
            SavePayload? modern = TryReadEnvelope(SlotPath(slot)) ??
                                   TryReadEnvelope(SlotPath(slot) + ".bak");
            if (modern is not null)
            {
                long timestamp = DateTimeOffset.UnixEpoch.UtcDateTime.Ticks +
                    modern.Timestamp * TimeSpan.TicksPerSecond;
                if (timestamp > bestTimestamp) { bestTimestamp = timestamp; bestSlot = slot; }
            }
            string legacyPath = LegacySlotPath(slot);
            string legacyCandidate = TryReadUnitySave(legacyPath) is not null ? legacyPath :
                TryReadUnitySave(LegacySlotBackupPath(slot)) is not null ? LegacySlotBackupPath(slot) : "";
            if (!string.IsNullOrEmpty(legacyCandidate))
            {
                long timestamp = File.GetLastWriteTimeUtc(legacyCandidate).Ticks;
                if (timestamp > bestTimestamp) { bestTimestamp = timestamp; bestSlot = slot; }
            }
        }
        if (bestSlot == 0)
        {
            string legacySingle = Path.Combine(OS.GetUserDataDir(), LegacySingleSave);
            string legacyCandidate = TryReadUnitySave(legacySingle) is not null ? legacySingle :
                TryReadUnitySave(legacySingle + ".bak") is not null ? legacySingle + ".bak" : "";
            if (!string.IsNullOrEmpty(legacyCandidate)) bestSlot = 1;
        }
        return bestSlot;
    }

    /// <summary>
    /// Queues an automatic/background save. All engine/service snapshots are
    /// captured on the main thread; only plain DTO serialization, hashing and
    /// durable file operations execute inside WorkerThreadPool.
    /// </summary>
    public bool QueueSaveSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount || !IsInsideTree() || IsAsyncSavePending)
            return false;

        try
        {
            SavePayload payload = CapturePayload();
            string destination = SlotPath(slot);
            var result = new BackgroundSaveResult();
            _pendingSaveSlot = slot;
            _pendingSaveResult = result;
            _saveWorkerTaskId = WorkerThreadPool.AddTask(
                Callable.From(() => WriteSnapshotToDisk(payload, destination, result)),
                highPriority: false,
                description: $"EOTR asynchronous save slot {slot}");
            return _saveWorkerTaskId >= 0;
        }
        catch (Exception exception)
        {
            _saveWorkerTaskId = -1;
            _pendingSaveSlot = 0;
            _pendingSaveResult = null;
            GD.PushError($"[EOTR] Could not queue save slot {slot}: {exception.Message}");
            return false;
        }
    }

    /// <summary>
    /// Synchronous durable save retained for app pause/close and explicit
    /// lifecycle fallback. It first joins any background save to prevent races.
    /// </summary>
    public bool SaveSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount)
            return false;

        CompletePendingAsyncSave(wait: true, notify: true);
        try
        {
            var result = new BackgroundSaveResult();
            WriteSnapshotToDisk(CapturePayload(), SlotPath(slot), result);
            if (!result.Succeeded)
            {
                GD.PushError($"[EOTR] Save slot {slot} failed: {result.Message}");
                return false;
            }

            GD.Print($"[EOTR] Save slot {slot} committed (schema {CurrentSchemaVersion}).");
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError($"[EOTR] Save slot {slot} failed: {exception.Message}");
            return false;
        }
    }

    private static SavePayload CapturePayload() => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        GameState = GameState.Instance.Capture(),
        Progression = ProgressionService.Instance.Capture(),
        Inventory = InventoryService.Instance.Capture(),
        Equipment = EquipmentService.Instance.Capture(),
        Quests = QuestService.Instance.Capture(),
        World = WorldService.Instance.Capture(),
        WorldObjects = WorldPersistentState.Instance.Capture()
    };

    private bool CompletePendingAsyncSave(bool wait, bool notify)
    {
        long taskId = _saveWorkerTaskId;
        if (taskId < 0)
            return false;

        if (!wait && !WorkerThreadPool.IsTaskCompleted(taskId))
            return false;

        Error waitResult = WorkerThreadPool.WaitForTaskCompletion(taskId);
        int slot = _pendingSaveSlot;
        BackgroundSaveResult? result = _pendingSaveResult;
        bool succeeded = waitResult == Error.Ok && result?.Succeeded == true;
        string message = waitResult != Error.Ok
            ? $"WorkerThreadPool wait failed: {waitResult}"
            : result?.Message ?? "Background save returned no result.";

        // Clear ownership before notifying listeners, so listeners may safely queue
        // the next autosave from their completion callback.
        _saveWorkerTaskId = -1;
        _pendingSaveSlot = 0;
        _pendingSaveResult = null;

        if (succeeded)
            GD.Print($"[EOTR] Background save slot {slot} committed.");
        else
            GD.PushError($"[EOTR] Background save slot {slot} failed: {message}");

        if (notify)
            SaveCompleted?.Invoke(slot, succeeded, message);
        return succeeded;
    }

    private static void WriteSnapshotToDisk(
        SavePayload payload, string destination, BackgroundSaveResult result)
    {
        string temporary = destination + ".tmp";
        string backup = destination + ".bak";
        string backupTemporary = backup + ".tmp";

        try
        {
            string? directory = Path.GetDirectoryName(destination);
            if (string.IsNullOrWhiteSpace(directory))
                throw new IOException("Save destination has no parent directory.");
            Directory.CreateDirectory(directory);

            string payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
            string checksum = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(payloadJson)));
            var envelope = new SaveEnvelope
            {
                PayloadJson = payloadJson,
                Checksum = checksum
            };
            string envelopeJson = JsonSerializer.Serialize(envelope, JsonOptions);
            WriteDurableText(temporary, envelopeJson);

            // Preserve the last valid primary file through a separate durable
            // backup temp before replacing the backup. A power loss during copy
            // cannot destroy the previously committed backup.
            if (File.Exists(destination))
            {
                File.Copy(destination, backupTemporary, overwrite: true);
                FlushDurableFile(backupTemporary);
                File.Move(backupTemporary, backup, overwrite: true);
            }

            // Same-directory rename is atomic on the Android/Linux filesystem.
            File.Move(temporary, destination, overwrite: true);
            result.Message = $"slot committed; payload SHA-256={checksum}";
            result.Succeeded = true;
        }
        catch (Exception exception)
        {
            result.Succeeded = false;
            result.Message = exception.Message;
            TryDeleteTemporary(temporary);
            TryDeleteTemporary(backupTemporary);
        }
    }

    private static void WriteDurableText(string path, string content)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        using var stream = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.Create,
            Access = System.IO.FileAccess.Write,
            Share = FileShare.None,
            BufferSize = 64 * 1024,
            Options = FileOptions.WriteThrough
        });
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush(flushToDisk: true);
    }

    private static void FlushDurableFile(string path)
    {
        using var stream = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = System.IO.FileAccess.ReadWrite,
            Share = FileShare.None,
            BufferSize = 4096,
            Options = FileOptions.WriteThrough
        });
        stream.Flush(flushToDisk: true);
    }

    private static void TryDeleteTemporary(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // The valid primary/backup remains the recovery source. A stale temp
            // file is ignored by the loader and is safe to remove on the next save.
        }
    }

    public bool LoadSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount) return false;

        CompletePendingAsyncSave(wait: true, notify: true);
        SavePayload? payload = TryReadEnvelope(SlotPath(slot)) ??
                               TryReadEnvelope(SlotPath(slot) + ".bak");
        if (payload is not null)
        {
            RestorePayload(payload);
            return true;
        }

        // Automatically migrate original Unity schema-v8 files without deleting them.
        UnitySaveData? unity = TryReadUnitySave(LegacySlotPath(slot)) ??
                               TryReadUnitySave(LegacySlotBackupPath(slot));
        if (unity is null && slot == 1)
        {
            string legacySingle = Path.Combine(OS.GetUserDataDir(), LegacySingleSave);
            unity = TryReadUnitySave(legacySingle) ??
                    TryReadUnitySave(legacySingle + ".bak");
        }
        if (unity is null) return false;

        try
        {
            ImportUnitySave(unity);
            if (SaveSlot(slot))
                GD.Print($"[EOTR] Imported Unity save schema {unity.SchemaVersion} into Godot slot {slot}; source file retained.");
            else
                GD.PushWarning($"[EOTR] Unity save schema {unity.SchemaVersion} was loaded into memory, but the migrated Godot slot could not be written. The original source file is retained for retry.");
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError($"[EOTR] Unity save migration failed: {exception.Message}");
            return false;
        }
    }

    private void RestorePayload(SavePayload payload)
    {
        if (payload.SchemaVersion < 3)
        {
            payload.GameState.InvertCameraY = false;
            payload.GameState.AimAssistEnabled = true;
            payload.GameState.HudOpacity = .92f;
            payload.SchemaVersion = 3;
        }
        GameState.Instance.Restore(payload.GameState);
        ProgressionService.Instance.Restore(payload.Progression);
        EquipmentService.Instance.Restore(payload.Equipment);
        InventoryService.Instance.Restore(payload.Inventory);
        QuestService.Instance.Restore(payload.Quests);
        WorldService.Instance.Restore(payload.World);
        WorldPersistentState.Instance.Restore(payload.WorldObjects);
        LocaleService.Instance.SetLanguage(GameState.Instance.Language);
        AudioManager.Instance.ApplySavedVolumes();
    }

    private SavePayload? TryReadEnvelope(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            SaveEnvelope? envelope = JsonSerializer.Deserialize<SaveEnvelope>(File.ReadAllText(path), JsonOptions);
            if (envelope is null || string.IsNullOrWhiteSpace(envelope.PayloadJson) ||
                string.IsNullOrWhiteSpace(envelope.Checksum))
                return null;
            byte[] expected = Convert.FromHexString(envelope.Checksum);
            byte[] actual = SHA256.HashData(Encoding.UTF8.GetBytes(envelope.PayloadJson));
            if (!CryptographicOperations.FixedTimeEquals(expected, actual)) return null;
            SavePayload? payload = JsonSerializer.Deserialize<SavePayload>(envelope.PayloadJson, JsonOptions);
            if (payload is null || payload.SchemaVersion < 1 || payload.SchemaVersion > CurrentSchemaVersion)
                return null;
            return payload;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[EOTR] Ignoring invalid save '{Path.GetFileName(path)}': {exception.Message}");
            return null;
        }
    }

    private UnitySaveData? TryReadUnitySave(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            UnitySaveData? data = JsonSerializer.Deserialize<UnitySaveData>(File.ReadAllText(path), JsonOptions);
            if (data is null || data.SchemaVersion is < 1 or > 8) return null;
            data.NormalizeSchema();
            return data;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[EOTR] Could not parse legacy Unity save '{Path.GetFileName(path)}': {exception.Message}");
            return null;
        }
    }

    private void ImportUnitySave(UnitySaveData data)
    {
        GameState state = GameState.Instance;
        state.CurrentRegion = GameCatalog.NormalizeRegionId(data.CurrentRegion);
        state.PlayerPosition = data.PlayerPosition?.ToVector3() ?? Vector3.Zero;
        state.PlayerRotation = data.PlayerRotation?.ToQuaternion() ?? Quaternion.Identity;
        state.Level = Math.Clamp(data.PlayerLevel, 1, 99);
        state.Experience = Math.Max(0, data.Experience);
        state.Currency = Math.Max(0, data.Currency);
        state.Vitality = Math.Clamp(data.Vitality, 0, 20);
        state.Strength = Math.Clamp(data.Strength, 0, 20);
        state.Agility = Math.Clamp(data.Agility, 0, 20);
        state.Spirit = Math.Clamp(data.Spirit, 0, 20);
        state.Health = Math.Max(0, data.Health);
        state.Energy = Math.Max(0, data.Energy);
        state.Stamina = Math.Max(0, data.Stamina);
        state.EquippedWeapon = GameCatalog.NormalizeWeaponId(data.EquippedWeaponId);
        state.EquippedArmour = GameCatalog.NormalizeArmourId(data.EquippedArmourId);
        state.UnlockedForms = (data.UnlockedTransformationIds ?? ["form.rift_awakening"])
            .Select(GameCatalog.NormalizeFormId).Where(GameCatalog.Forms.ContainsKey).ToHashSet();
        if (state.UnlockedForms.Count == 0) state.UnlockedForms.Add("rift_awakening");
        state.Language = data.LanguageIndex == 1 ? "en" : "ar";
        state.QualityPreset = data.QualityPreset switch { 0 => "performance", 2 => "high", _ => "balanced" };
        state.TargetFrameRate = data.TargetFrameRate is 30 or 60 or 90 or 120 ? data.TargetFrameRate : 60;
        state.CameraSensitivity = data.CameraSensitivity;
        state.ControlScale = data.ControlScale;
        state.InvertCameraY = false;
        state.AimAssistEnabled = true;
        state.HudOpacity = .92f;
        state.LeftHandedLayout = data.LeftHandedLayout;
        state.VibrationEnabled = data.VibrationEnabled;
        state.ReducedCameraShake = data.ReducedCameraShake;
        state.MusicVolume = data.MusicVolume;
        state.EffectsVolume = data.SoundEffectsVolume;
        state.AmbienceVolume = data.AmbienceVolume;
        state.RenderScale = data.RenderScale;
        state.TextureMipmapLimit = data.TextureMipmapLimit;
        state.ShadowsEnabled = data.ShadowsEnabled;
        state.ShadowQuality = data.ShadowQuality;
        state.ShadowDistance = data.ShadowDistance;
        state.LodDetailScale = data.LodDetailScale;
        state.SoftParticles = data.SoftParticles;

        ProgressionService.Instance.RestoreLegacy(data.SkillPoints, data.UnlockedSkillIds ?? []);
        EquipmentService.Instance.RestoreLegacy(
            data.UnlockedWeaponIds ?? ["weapon.training_sword"],
            data.UnlockedArmourIds ?? ["armour.traveler"],
            (data.WeaponUpgrades ?? []).Select(item => new KeyValuePair<string, int>(item.WeaponId, item.Level)),
            (data.ArmourUpgrades ?? []).Select(item => new KeyValuePair<string, int>(item.ArmourId, item.Level)));
        InventoryService.Instance.RestoreLegacyStacks(
            (data.InventoryStacks ?? []).Select(stack => new LegacyInventoryStack(stack.ItemId, stack.Quantity)),
            data.InventoryItemIds ?? []);
        var legacyQuestProgress = (data.ActiveQuestProgress ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item.QuestId))
            .GroupBy(item => item.QuestId)
            .ToDictionary(group => group.Key, group => group
                .SelectMany(item => item.Objectives ?? [])
                .GroupBy(objective => objective.ObjectiveId)
                .ToDictionary(objective => objective.Key, objective => objective.Max(item => item.Progress)));
        QuestService.Instance.RestoreLegacy(data.CompletedQuestIds ?? [], legacyQuestProgress);
        WorldService.Instance.RestoreLegacy(
            data.DiscoveredRegionIds ?? ["VerdantReach"],
            data.DiscoveredLocationIds ?? [],
            data.CompletedBossIds ?? []);
        WorldPersistentState.Instance.RestoreLegacy(
            data.OpenedCacheIds ?? [], data.OpenedDoorIds ?? [],
            data.ActivatedMechanismIds ?? [], data.DestroyedObjectIds ?? [],
            data.CollectedWorldDropIds ?? []);
        EquipmentService.Instance.Reapply();
        state.RecalculateResourceMaximums();

        // Recalculating bonuses after equipment/skill import can increase resource
        // maxima. Preserve the absolute values from the Unity save instead of
        // accidentally healing/refilling the player during an engine migration.
        state.Health = Math.Clamp(data.Health, 0f, state.MaxHealth);
        state.Energy = Math.Clamp(data.Energy, 0f, state.MaxEnergy);
        state.Stamina = Math.Clamp(data.Stamina, 0f, state.MaxStamina);

        LocaleService.Instance.SetLanguage(state.Language);
        AudioManager.Instance.ApplySavedVolumes();
        state.EmitSignal(GameState.SignalName.StateChanged);
    }

    public bool DeleteSaveSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount) return false;
        CompletePendingAsyncSave(wait: true, notify: true);
        try
        {
            DeleteIfExists(SlotPath(slot));
            DeleteIfExists(SlotPath(slot) + ".bak");
            DeleteIfExists(SlotPath(slot) + ".tmp");
            DeleteIfExists(SlotPath(slot) + ".bak.tmp");
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError($"[EOTR] Delete save slot {slot} failed: {exception.Message}");
            return false;
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private sealed class BackgroundSaveResult
    {
        public bool Succeeded { get; set; }
        public string Message { get; set; } = "";
    }

    private sealed class SaveEnvelope
    {
        public SaveEnvelope() { }
        public string PayloadJson { get; set; } = "";
        public string Checksum { get; set; } = "";
    }

    private sealed class SavePayload
    {
        public SavePayload() { }
        public int SchemaVersion { get; set; }
        public long Timestamp { get; set; }
        public PlayerSnapshot GameState { get; set; } = new();
        public ProgressionSnapshot Progression { get; set; } = new();
        public InventorySnapshot Inventory { get; set; } = new();
        public EquipmentSnapshot Equipment { get; set; } = new();
        public QuestSnapshot Quests { get; set; } = new();
        public WorldSnapshot World { get; set; } = new();
        public WorldObjectSnapshot WorldObjects { get; set; } = new();
    }

    // DTOs match the original Unity JsonUtility field names from schema 1 through schema 8.
    private sealed class UnitySaveData
    {
        public UnitySaveData() { }
        [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
        [JsonPropertyName("currentRegion")] public string CurrentRegion { get; set; } = "VerdantReach";
        [JsonPropertyName("playerPosition")] public UnityVector3? PlayerPosition { get; set; }
        [JsonPropertyName("playerRotation")] public UnityQuaternion? PlayerRotation { get; set; }
        [JsonPropertyName("playerLevel")] public int PlayerLevel { get; set; } = 1;
        [JsonPropertyName("experience")] public long Experience { get; set; }
        [JsonPropertyName("skillPoints")] public int SkillPoints { get; set; }
        [JsonPropertyName("vitality")] public int Vitality { get; set; }
        [JsonPropertyName("strength")] public int Strength { get; set; }
        [JsonPropertyName("agility")] public int Agility { get; set; }
        [JsonPropertyName("spirit")] public int Spirit { get; set; }
        [JsonPropertyName("health")] public float Health { get; set; } = 100;
        [JsonPropertyName("energy")] public float Energy { get; set; } = 25;
        [JsonPropertyName("stamina")] public float Stamina { get; set; } = 100;
        [JsonPropertyName("equippedWeaponId")] public string EquippedWeaponId { get; set; } = "weapon.training_sword";
        [JsonPropertyName("equippedArmourId")] public string EquippedArmourId { get; set; } = "armour.traveler";
        [JsonPropertyName("unlockedWeaponIds")] public string[]? UnlockedWeaponIds { get; set; } = ["weapon.training_sword"];
        [JsonPropertyName("unlockedArmourIds")] public string[]? UnlockedArmourIds { get; set; } = ["armour.traveler"];
        [JsonPropertyName("weaponUpgrades")] public UnityWeaponUpgrade[]? WeaponUpgrades { get; set; } = [];
        [JsonPropertyName("armourUpgrades")] public UnityArmourUpgrade[]? ArmourUpgrades { get; set; } = [];
        [JsonPropertyName("inventoryItemIds")] public string[]? InventoryItemIds { get; set; } = [];
        [JsonPropertyName("inventoryStacks")] public UnityInventoryStack[]? InventoryStacks { get; set; } = [];
        [JsonPropertyName("currency")] public int Currency { get; set; }
        [JsonPropertyName("languageIndex")] public int LanguageIndex { get; set; }
        [JsonPropertyName("unlockedTransformationIds")] public string[]? UnlockedTransformationIds { get; set; } = ["form.rift_awakening"];
        [JsonPropertyName("unlockedSkillIds")] public string[]? UnlockedSkillIds { get; set; } = [];
        [JsonPropertyName("completedQuestIds")] public string[]? CompletedQuestIds { get; set; } = [];
        [JsonPropertyName("activeQuestProgress")] public UnityQuestProgress[]? ActiveQuestProgress { get; set; } = [];
        [JsonPropertyName("completedBossIds")] public string[]? CompletedBossIds { get; set; } = [];
        [JsonPropertyName("discoveredRegionIds")] public string[]? DiscoveredRegionIds { get; set; } = ["VerdantReach"];
        [JsonPropertyName("discoveredLocationIds")] public string[]? DiscoveredLocationIds { get; set; } = [];
        [JsonPropertyName("openedCacheIds")] public string[]? OpenedCacheIds { get; set; } = [];
        [JsonPropertyName("openedDoorIds")] public string[]? OpenedDoorIds { get; set; } = [];
        [JsonPropertyName("activatedMechanismIds")] public string[]? ActivatedMechanismIds { get; set; } = [];
        [JsonPropertyName("destroyedObjectIds")] public string[]? DestroyedObjectIds { get; set; } = [];
        [JsonPropertyName("collectedWorldDropIds")] public string[]? CollectedWorldDropIds { get; set; } = [];
        [JsonPropertyName("qualityPreset")] public int QualityPreset { get; set; } = 1;
        [JsonPropertyName("targetFrameRate")] public int TargetFrameRate { get; set; } = 60;
        [JsonPropertyName("cameraSensitivity")] public float CameraSensitivity { get; set; } = .09f;
        [JsonPropertyName("controlScale")] public float ControlScale { get; set; } = 1;
        [JsonPropertyName("leftHandedLayout")] public bool LeftHandedLayout { get; set; }
        [JsonPropertyName("vibrationEnabled")] public bool VibrationEnabled { get; set; } = true;
        [JsonPropertyName("reducedCameraShake")] public bool ReducedCameraShake { get; set; } = true;
        [JsonPropertyName("musicVolume")] public float MusicVolume { get; set; } = .8f;
        [JsonPropertyName("soundEffectsVolume")] public float SoundEffectsVolume { get; set; } = 1;
        [JsonPropertyName("ambienceVolume")] public float AmbienceVolume { get; set; } = .8f;
        [JsonPropertyName("renderScale")] public float RenderScale { get; set; } = .9f;
        [JsonPropertyName("textureMipmapLimit")] public int TextureMipmapLimit { get; set; } = 1;
        [JsonPropertyName("shadowsEnabled")] public bool ShadowsEnabled { get; set; } = true;
        [JsonPropertyName("shadowQuality")] public int ShadowQuality { get; set; } = 1;
        [JsonPropertyName("shadowDistance")] public float ShadowDistance { get; set; } = 38;
        [JsonPropertyName("lodDetailScale")] public float LodDetailScale { get; set; } = 1;
        [JsonPropertyName("softParticles")] public bool SoftParticles { get; set; } = true;

        public void NormalizeSchema()
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, 8);
            if (SchemaVersion == 1)
            {
                SkillPoints = Vitality = Strength = Agility = Spirit = 0;
                UnlockedSkillIds = [];
                ActiveQuestProgress = [];
                DiscoveredRegionIds = ["VerdantReach"];
                DiscoveredLocationIds = [];
                SchemaVersion = 2;
            }
            if (SchemaVersion == 2)
            {
                InventoryStacks = [];
                Currency = 0;
                LanguageIndex = 0;
                CompletedBossIds = [];
                SchemaVersion = 3;
            }
            if (SchemaVersion == 3)
            {
                EquippedArmourId = "armour.traveler";
                UnlockedWeaponIds ??= [EquippedWeaponId];
                UnlockedArmourIds = ["armour.traveler"];
                WeaponUpgrades = [];
                ArmourUpgrades = [];
                SchemaVersion = 4;
            }
            if (SchemaVersion == 4)
            {
                QualityPreset = 1;
                TargetFrameRate = 60;
                CameraSensitivity = .09f;
                ControlScale = 1;
                LeftHandedLayout = false;
                VibrationEnabled = true;
                ReducedCameraShake = true;
                MusicVolume = .8f;
                SoundEffectsVolume = 1;
                AmbienceVolume = .8f;
                SchemaVersion = 5;
            }
            if (SchemaVersion == 5)
            {
                Stamina = 100;
                SchemaVersion = 6;
            }
            if (SchemaVersion == 6)
            {
                OpenedCacheIds = [];
                OpenedDoorIds = [];
                ActivatedMechanismIds = [];
                DestroyedObjectIds = [];
                CollectedWorldDropIds = [];
                SchemaVersion = 7;
            }
            if (SchemaVersion == 7)
            {
                RenderScale = .9f;
                TextureMipmapLimit = 1;
                ShadowsEnabled = true;
                ShadowQuality = 1;
                ShadowDistance = 38;
                LodDetailScale = 1;
                SoftParticles = true;
                SchemaVersion = 8;
            }
            InventoryItemIds ??= [];
            InventoryStacks ??= [];
            UnlockedWeaponIds ??= ["weapon.training_sword"];
            UnlockedArmourIds ??= ["armour.traveler"];
            WeaponUpgrades ??= [];
            ArmourUpgrades ??= [];
            UnlockedTransformationIds ??= ["form.rift_awakening"];
            UnlockedSkillIds ??= [];
            CompletedQuestIds ??= [];
            ActiveQuestProgress ??= [];
            CompletedBossIds ??= [];
            DiscoveredRegionIds ??= ["VerdantReach"];
            DiscoveredLocationIds ??= [];
            OpenedCacheIds ??= [];
            OpenedDoorIds ??= [];
            ActivatedMechanismIds ??= [];
            DestroyedObjectIds ??= [];
            CollectedWorldDropIds ??= [];
        }
    }

    private sealed class UnityVector3
    {
        public UnityVector3() { }
        public float x { get; set; }
        public float y { get; set; }
        public float z { get; set; }
        public Vector3 ToVector3() => new(x, y, z);
    }

    private sealed class UnityQuaternion
    {
        public UnityQuaternion() { }
        public float x { get; set; }
        public float y { get; set; }
        public float z { get; set; }
        public float w { get; set; } = 1;
        public Quaternion ToQuaternion() => new Quaternion(x, y, z, w).Normalized();
    }

    private sealed class UnityInventoryStack
    {
        public UnityInventoryStack() { }
        public string ItemId { get; set; } = "";
        public int Quantity { get; set; }
    }

    private sealed class UnityWeaponUpgrade
    {
        public UnityWeaponUpgrade() { }
        public string WeaponId { get; set; } = "";
        public int Level { get; set; }
    }

    private sealed class UnityArmourUpgrade
    {
        public UnityArmourUpgrade() { }
        public string ArmourId { get; set; } = "";
        public int Level { get; set; }
    }

    private sealed class UnityQuestProgress
    {
        public UnityQuestProgress() { }
        public string QuestId { get; set; } = "";
        public UnityObjectiveProgress[] Objectives { get; set; } = [];
    }

    private sealed class UnityObjectiveProgress
    {
        public UnityObjectiveProgress() { }
        public string ObjectiveId { get; set; } = "";
        public int Progress { get; set; }
    }
}
