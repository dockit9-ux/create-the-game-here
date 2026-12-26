using System.Buffers.Binary;
using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Original runtime audio layer for ECHOES OF THE RIFT.
/// It creates an adaptive fantasy score, regional/weather ambience and a polyphonic
/// bank of synthesized original one-shots without external audio middleware.
/// AudioStreamGenerator is used for continuous music/ambience; short PCM waveforms
/// are synthesized once and mixed through a bounded voice pool.
/// </summary>
public partial class AudioManager : Node
{
    private enum ScoreState
    {
        Menu,
        Opening,
        Explore,
        Dialogue,
        Combat,
        Boss,
        Transformation,
        EndingSeal,
        EndingNames,
        EndingRift
    }

    private sealed class Voice
    {
        public float[] Samples = [];
        public int Cursor;
        public float Gain;
        public float Pan;
        public bool Active;
    }

    private const int MixRate = 22050;
    private const int VoiceCount = 8;
    private const int DialogueVoiceCount = 4;
    private const int SpatialVoiceCount = 12;
    private const float MusicBufferSeconds = .42f;
    private const float AmbienceBufferSeconds = .32f;

    private static readonly string[] Buses =
        ["Music", "SFX", "Ambience", "Dialogue", "InteriorReverb"];
    private static readonly string[] CueIds =
    [
        "ui_confirm", "ui_back", "sword_light", "sword_heavy", "hit",
        "critical", "dodge", "parry", "ability", "transformation",
        "transformation_rift_awakening", "transformation_wildheart",
        "transformation_astral", "transformation_sovereign",
        "ending_sting_seal", "ending_sting_names", "ending_sting_rift",
        "quest_complete", "chest_open", "enemy_death", "boss_telegraph", "discovery",
        "dialogue_advance", "dialogue_reveal",
        "weather_clear", "weather_rain", "weather_snow", "weather_blizzard",
        "weather_ash", "weather_rift_storm", "weather_eclipse", "weather_fog",
        "weather_toxic_mist", "weather_wind", "weather_heat_haze",
        "footstep_grass", "footstep_stone", "footstep_wood",
        "footstep_snow", "footstep_mud", "footstep_ash"
    ];

    private static readonly int[][] ChordDegrees =
    [
        [0, 3, 7, 12],
        [5, 8, 12, 17],
        [3, 7, 10, 15],
        [7, 10, 14, 19]
    ];

    private static readonly int[] ArpeggioDegrees = [0, 3, 7, 10, 12, 10, 7, 3];
    private static readonly int[] SealEndingProgression = [0, 2, 1, 3];
    private static readonly int[] NamesEndingProgression = [0, 3, 1, 2];
    private static readonly int[] RiftEndingProgression = [0, 1, 3, 0];

    // Sixteen-step original melodic phrases (two bars of eighth notes).
    // -1 is a deliberate breath/rest; all intervals stay inside the score's
    // minor-pentatonic/modal palette so each region can transpose the theme.
    private static readonly int[] MenuMotif =
        [-1, 12, -1, 15, -1, 17, 15, -1, 12, -1, 10, -1, 7, 10, 12, -1];
    private static readonly int[] OpeningMotif =
        [12, -1, 15, 17, 19, -1, 17, 15, 12, -1, 10, 12, 15, -1, 17, -1];
    private static readonly int[] ExploreMotif =
        [12, -1, 15, -1, 17, 15, 12, -1, 10, -1, 12, 15, 17, -1, 15, -1];
    private static readonly int[] DialogueMotif =
        [-1, -1, 12, -1, 15, -1, 17, 15, -1, 12, -1, 10, -1, 7, 10, -1];
    private static readonly int[] CombatMotif =
        [12, 15, 17, 19, 17, 15, 12, 10, 12, 15, 17, 22, 19, 17, 15, 12];
    private static readonly int[] BossMotif =
        [0, -1, 3, 5, -1, 7, 5, 3, 0, -1, 10, 7, -1, 5, 3, -1];
    private static readonly int[] TransformationMotif =
        [0, 3, 7, 10, 12, 15, 19, 22, 24, 22, 19, 15, 12, 10, 7, 3];
    private static readonly int[] EndingSealMotif =
        [12, -1, 15, 17, -1, 15, 12, -1, 10, -1, 7, 10, 12, -1, 15, -1];
    private static readonly int[] EndingNamesMotif =
        [-1, 12, 15, -1, 17, 19, 17, -1, 15, 12, -1, 10, 12, 15, -1, 17];
    private static readonly int[] EndingRiftMotif =
        [0, 3, 7, 12, 15, 19, 22, 24, 22, 19, 15, 12, 10, 7, 3, 0];

    public static AudioManager Instance { get; private set; } = null!;

    private readonly Dictionary<string, float[]> _cueSamples = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AudioStreamWav> _spatialCueStreams =
        new(StringComparer.Ordinal);
    private readonly List<AudioStreamPlayer3D> _spatialPlayers = [];
    private readonly Voice[] _voices = Enumerable.Range(0, VoiceCount)
        .Select(_ => new Voice()).ToArray();
    private readonly Voice[] _dialogueVoices = Enumerable.Range(0, DialogueVoiceCount)
        .Select(_ => new Voice()).ToArray();

    private AudioStreamGenerator? _musicGenerator;
    private AudioStreamGenerator? _ambienceGenerator;
    private AudioStreamGenerator? _sfxGenerator;
    private AudioStreamGenerator? _dialogueGenerator;
    private AudioStreamGeneratorPlayback? _musicPlayback;
    private AudioStreamGeneratorPlayback? _ambiencePlayback;
    private AudioStreamGeneratorPlayback? _sfxPlayback;
    private AudioStreamGeneratorPlayback? _dialoguePlayback;
    private AudioStreamPlayer? _musicPlayer;
    private AudioStreamPlayer? _ambiencePlayer;
    private AudioStreamPlayer? _sfxPlayer;
    private AudioStreamPlayer? _dialoguePlayer;

    private ScoreState _scoreState = ScoreState.Menu;
    private ScoreState _stateBeforeTransformation = ScoreState.Explore;
    private ScoreState _stateBeforeCombat = ScoreState.Explore;
    private ScoreState _stateBeforeCampaignEnding = ScoreState.Explore;
    private bool _campaignEndingActive;
    private string _regionId = "verdant_reach";
    private string _weatherId = "clear";
    private double _musicClock;
    private double _ambienceClock;
    private double _nextWildlifeCallTime = 3.8;
    private double _wildlifeCallStartTime = -1.0;
    private double _wildlifeCallEndTime = -1.0;
    private double _wildlifeCallPhase;
    private float _wildlifeCallStartFrequency;
    private float _wildlifeCallEndFrequency;
    private float _wildlifeCallAmplitude;
    private double _combatRemaining;
    private double _transformationRemaining;
    private double _weatherRefreshRemaining;
    private float _musicGain;
    private float _musicGainTarget = .7f;
    private float _ambienceGain;
    private float _ambienceGainTarget = .34f;
    private float _musicFadeSeconds = 2f;
    private uint _noiseState = 0xA341316Cu;
    private int _voiceCursor;
    private int _dialogueVoiceCursor;
    private int _spatialVoiceCursor;
    private int _sfxUnderrunCount;
    private int _musicUnderrunCount;
    private int _ambienceUnderrunCount;
    private int _dialogueUnderrunCount;
    private bool _initialized;

    public bool ProceduralAudioReady =>
        _musicPlayback is not null &&
        _ambiencePlayback is not null &&
        _sfxPlayback is not null &&
        _dialoguePlayback is not null;

    public bool HasProceduralAudio => _initialized;
    public int AvailableCueCount => _cueSamples.Count;
    public int AvailableSpatialCueCount => _spatialCueStreams.Count;
    public int SpatialVoicePoolSize => _spatialPlayers.Count;
    public int ActiveSpatialVoices => _spatialPlayers.Count(player => player.Playing);
    public string CurrentMusicState => _scoreState.ToString().ToLowerInvariant();
    public string CurrentRegionId => _regionId;
    public string CurrentWeatherId => _weatherId;
    public int ActiveSoundVoices => _voices.Count(voice => voice.Active);
    public int ActiveDialogueVoices => _dialogueVoices.Count(voice => voice.Active);
    public int MusicUnderruns => _musicUnderrunCount;
    public int AmbienceUnderruns => _ambienceUnderrunCount;
    public int SfxUnderruns => _sfxUnderrunCount;
    public int DialogueUnderruns => _dialogueUnderrunCount;

    public override void _EnterTree() => Instance = this;

    private bool _applicationAudioSuspended;

    public override void _Ready()
    {
        foreach (string bus in Buses)
            EnsureBus(bus);

        CreateGeneratorPlayers();
        BuildOriginalSoundCueLibrary();
        BuildSpatialCueStreamBank();
        CreateSpatialVoicePool();
        ConfigureInteriorReverbBus();
        ApplySavedVolumes();

        if (WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance))
        {
            _regionId = GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id);
            _weatherId = WorldService.Instance.CurrentWeather;
            WorldService.Instance.RegionChanged += OnRegionChanged;
            WorldService.Instance.LocationDiscovered += OnLocationDiscovered;
        }

        QuestService.Instance.QuestCompleted += OnQuestCompleted;
        _initialized = true;
        SetMusicState("menu", 1.8f);
        GD.Print($"[EOTR][AUDIO] Procedural score online: {_cueSamples.Count} original cues, " +
            $"music/ambience/SFX streams at {MixRate} Hz.");
    }

    private static void EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0)
            return;

        AudioServer.AddBus();
        AudioServer.SetBusName(AudioServer.BusCount - 1, name);
    }

    private void CreateGeneratorPlayers()
    {
        _musicGenerator = new AudioStreamGenerator
        {
            MixRate = MixRate,
            BufferLength = MusicBufferSeconds
        };
        _musicPlayer = CreateGeneratorPlayer("OriginalAdaptiveScore", _musicGenerator, "Music");
        _musicPlayback = _musicPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;

        _ambienceGenerator = new AudioStreamGenerator
        {
            MixRate = MixRate,
            BufferLength = AmbienceBufferSeconds
        };
        _ambiencePlayer = CreateGeneratorPlayer("OriginalRegionalAmbience", _ambienceGenerator, "Ambience");
        _ambiencePlayback = _ambiencePlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;

        _sfxGenerator = new AudioStreamGenerator
        {
            MixRate = MixRate,
            BufferLength = .22f
        };
        _sfxPlayer = CreateGeneratorPlayer("OriginalPolyphonicSfx", _sfxGenerator, "SFX");
        _sfxPlayback = _sfxPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;

        _dialogueGenerator = new AudioStreamGenerator
        {
            MixRate = MixRate,
            BufferLength = .22f
        };
        _dialoguePlayer = CreateGeneratorPlayer("OriginalDialogueCues", _dialogueGenerator, "Dialogue");
        _dialoguePlayback = _dialoguePlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    private AudioStreamPlayer CreateGeneratorPlayer(
        string nodeName, AudioStreamGenerator generator, string bus)
    {
        var player = new AudioStreamPlayer
        {
            Name = nodeName,
            Stream = generator,
            Bus = bus,
            ProcessMode = ProcessModeEnum.Always,
            Autoplay = false
        };
        AddChild(player);
        player.Play();
        return player;
    }

    private void BuildSpatialCueStreamBank()
    {
        _spatialCueStreams.Clear();
        foreach ((string cueId, float[] samples) in _cueSamples)
        {
            if (samples.Length == 0)
                continue;

            // The existing synthesis path owns the source samples. Convert once
            // into cached 16-bit mono WAV resources; playback never allocates PCM.
            byte[] pcm = new byte[samples.Length * sizeof(short)];
            for (int index = 0; index < samples.Length; index++)
            {
                float normalized = Math.Clamp(samples[index], -1f, 1f);
                short sample = (short)Math.Clamp(
                    (int)MathF.Round(normalized * short.MaxValue),
                    short.MinValue, short.MaxValue);
                BinaryPrimitives.WriteInt16LittleEndian(
                    pcm.AsSpan(index * sizeof(short), sizeof(short)), sample);
            }

            _spatialCueStreams[cueId] = new AudioStreamWav
            {
                Data = pcm,
                Format = AudioStreamWav.FormatEnum.Format16Bits,
                MixRate = MixRate,
                Stereo = false
            };
        }
    }

    private void CreateSpatialVoicePool()
    {
        _spatialPlayers.Clear();
        for (int index = 0; index < SpatialVoiceCount; index++)
        {
            var player = new AudioStreamPlayer3D
            {
                Name = $"EOTR_SpatialSfx_{index:00}",
                Bus = "SFX",
                AreaMask = 1,
                MaxDistance = 44f,
                UnitSize = 2f,
                MaxPolyphony = 1,
                VolumeDb = -80f,
                ProcessMode = ProcessModeEnum.Always
            };
            AddChild(player);
            _spatialPlayers.Add(player);
        }
    }

    private static void ConfigureInteriorReverbBus()
    {
        int bus = AudioServer.GetBusIndex("InteriorReverb");
        if (bus < 0)
            return;

        for (int effectIndex = 0; effectIndex < AudioServer.GetBusEffectCount(bus); effectIndex++)
        {
            if (AudioServer.GetBusEffect(bus, effectIndex) is AudioEffectReverb)
                return;
        }

        var reverb = new AudioEffectReverb
        {
            RoomSize = .78f,
            Damping = .68f,
            Spread = 1f,
            Dry = 0f,
            Wet = .62f
        };
        AudioServer.AddBusEffect(bus, reverb);
        AudioServer.SetBusVolumeLinear(bus, 1f);
        AudioServer.SetBusMute(bus, false);
    }

    /// <summary>
    /// Creates an Android-safe acoustic volume for caves, enclosed halls and interiors.
    /// The caller supplies world-space bounds from authored room-volume markers.
    /// </summary>
    public Area3D CreateInteriorReverbZone(
        Node3D parent,
        Vector3 worldCenter,
        Vector3 worldSize,
        float wetAmount = .58f,
        float uniformity = .82f,
        string zoneName = "EOTR_InteriorReverbZone")
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (!GodotObject.IsInstanceValid(parent) || !parent.IsInsideTree())
            throw new InvalidOperationException("An acoustic zone requires an active world parent.");

        Vector3 safeSize = new(
            Math.Max(1f, Math.Abs(worldSize.X)),
            Math.Max(1f, Math.Abs(worldSize.Y)),
            Math.Max(1f, Math.Abs(worldSize.Z)));
        var zone = new Area3D
        {
            Name = string.IsNullOrWhiteSpace(zoneName)
                ? "EOTR_InteriorReverbZone"
                : zoneName,
            CollisionLayer = 1,
            CollisionMask = 0,
            Monitoring = false,
            Monitorable = true,
            ReverbBusEnabled = true,
            ReverbBusName = "InteriorReverb",
            ReverbBusAmount = Mathf.Clamp(wetAmount, 0f, 1f),
            ReverbBusUniformity = Mathf.Clamp(uniformity, 0f, 1f)
        };
        zone.AddChild(new CollisionShape3D
        {
            Name = "AcousticVolume",
            Shape = new BoxShape3D { Size = safeSize }
        });
        // Resolve the world position against the live parent before adding the
        // Area3D. This avoids querying an off-tree node's global transform.
        zone.Position = parent.ToLocal(worldCenter);
        zone.AddToGroup("world_interior_reverb");
        parent.AddChild(zone);
        return zone;
    }

    public bool PlaySpatialCue(
        string cueId,
        Vector3 worldPosition,
        float gain = 1f,
        float maxDistance = 44f,
        float pitchScale = 1f,
        string bus = "SFX")
    {
        float channelVolume = bus switch
        {
            "SFX" => GameState.Instance.EffectsVolume,
            "Dialogue" => GameState.Instance.DialogueVolume,
            _ => 0f
        };
        if (_applicationAudioSuspended ||
            channelVolume <= .0001f ||
            (bus != "SFX" && bus != "Dialogue") ||
            AudioServer.GetBusIndex(bus) < 0 ||
            !_spatialCueStreams.TryGetValue(cueId, out AudioStreamWav? stream) ||
            _spatialPlayers.Count == 0)
            return false;

        AudioStreamPlayer3D? selected = null;
        for (int offset = 0; offset < _spatialPlayers.Count; offset++)
        {
            int index = (_spatialVoiceCursor + offset) % _spatialPlayers.Count;
            if (!_spatialPlayers[index].Playing)
            {
                selected = _spatialPlayers[index];
                _spatialVoiceCursor = (index + 1) % _spatialPlayers.Count;
                break;
            }
        }

        // A saturated pool steals the oldest round-robin slot instead of
        // allocating another player or allowing unbounded simultaneous voices.
        selected ??= _spatialPlayers[_spatialVoiceCursor];
        if (selected.Playing)
            selected.Stop();

        selected.Bus = bus;
        selected.Stream = stream;
        selected.GlobalPosition = worldPosition;
        selected.VolumeDb = 20f * MathF.Log10(Math.Clamp(gain, .0001f, 2.5f));
        selected.MaxDistance = Math.Clamp(maxDistance, 4f, 120f);
        selected.PitchScale = Mathf.Clamp(pitchScale, .8f, 1.2f);
        selected.Play();
        return true;
    }

    public override void _Process(double delta)
    {
        if (!_initialized)
            return;

        RefreshWeather(delta);
        UpdateMusicStateTimers(delta);

        _musicGain = Mathf.MoveToward(_musicGain, _musicGainTarget,
            (float)delta * Math.Max(.08f, .7f / _musicFadeSeconds));
        _ambienceGain = Mathf.MoveToward(_ambienceGain, _ambienceGainTarget, (float)delta * .48f);

        FillMusicBuffer();
        FillAmbienceBuffer();
        FillSfxBuffer();
        FillDialogueBuffer();
    }

    public void ApplySavedVolumes()
    {
        SetBusVolume("Master", GameState.Instance.MasterVolume);
        SetBusVolume("Music", GameState.Instance.MusicVolume);
        SetBusVolume("SFX", GameState.Instance.EffectsVolume);
        SetBusVolume("Ambience", GameState.Instance.AmbienceVolume);
        SetBusVolume("Dialogue", GameState.Instance.DialogueVolume);
        _musicGainTarget = GameState.Instance.MusicVolume <= .0001f ? 0f : .7f;
        _ambienceGainTarget = GameState.Instance.AmbienceVolume <= .0001f ? 0f : .34f;
    }

    public void SetVolume(string bus, float value)
    {
        float volume = Math.Clamp(value, 0f, 1f);
        switch (bus)
        {
            case "Master":
                GameState.Instance.MasterVolume = volume;
                break;
            case "Music":
                GameState.Instance.MusicVolume = volume;
                _musicGainTarget = volume <= .0001f ? 0f : .7f;
                break;
            case "SFX":
                GameState.Instance.EffectsVolume = volume;
                break;
            case "Dialogue":
                GameState.Instance.DialogueVolume = volume;
                break;
            case "Ambience":
                GameState.Instance.AmbienceVolume = volume;
                _ambienceGainTarget = volume <= .0001f ? 0f : .34f;
                break;
            default:
                return;
        }

        SetBusVolume(bus, volume);
        SaveService.Instance.RequestAutosave();
    }

    private static void SetBusVolume(string name, float volume)
    {
        int index = AudioServer.GetBusIndex(name);
        if (index < 0)
            return;

        AudioServer.SetBusVolumeLinear(index, volume);
        AudioServer.SetBusMute(index, volume <= .0001f);
    }

    public static bool IsSupportedCue(string cueId) =>
        CueIds.Contains(cueId, StringComparer.Ordinal);

    public bool PlayOneShot(string cueId, float gain = 1f, float pan = 0f)
    {
        if (!_cueSamples.TryGetValue(cueId, out float[]? samples) ||
            GameState.Instance.EffectsVolume <= .0001f)
            return false;

        Voice? voice = null;
        for (int offset = 0; offset < _voices.Length; offset++)
        {
            int index = (_voiceCursor + offset) % _voices.Length;
            if (!_voices[index].Active)
            {
                voice = _voices[index];
                _voiceCursor = (index + 1) % _voices.Length;
                break;
            }
        }

        // If all channels are busy, replace the voice nearest to completion.
        voice ??= _voices.OrderBy(item => item.Samples.Length - item.Cursor).First();
        voice.Samples = samples;
        voice.Cursor = 0;
        voice.Gain = Math.Clamp(gain, 0f, 2.5f);
        voice.Pan = Math.Clamp(pan, -1f, 1f);
        voice.Active = true;
        return true;
    }

    public bool PlayDialogueCue(string cueId, float gain = 1f, float pan = 0f)
    {
        if (!_cueSamples.TryGetValue(cueId, out float[]? samples) ||
            GameState.Instance.DialogueVolume <= .0001f)
            return false;

        Voice? voice = null;
        for (int offset = 0; offset < _dialogueVoices.Length; offset++)
        {
            int index = (_dialogueVoiceCursor + offset) % _dialogueVoices.Length;
            if (!_dialogueVoices[index].Active)
            {
                voice = _dialogueVoices[index];
                _dialogueVoiceCursor = (index + 1) % _dialogueVoices.Length;
                break;
            }
        }

        voice ??= _dialogueVoices
            .OrderBy(item => item.Samples.Length - item.Cursor)
            .First();
        voice.Samples = samples;
        voice.Cursor = 0;
        voice.Gain = Math.Clamp(gain, 0f, 2.5f);
        voice.Pan = Math.Clamp(pan, -1f, 1f);
        voice.Active = true;
        return true;
    }

    public void SetMusicState(string state, float fadeSeconds = 2f)
    {
        ScoreState next = state.ToLowerInvariant() switch
        {
            "menu" => ScoreState.Menu,
            "opening" or "cinematic" => ScoreState.Opening,
            "dialogue" => ScoreState.Dialogue,
            "combat" => ScoreState.Combat,
            "boss" => ScoreState.Boss,
            "transformation" => ScoreState.Transformation,
            "ending_seal" => ScoreState.EndingSeal,
            "ending_names" => ScoreState.EndingNames,
            "ending_rift" => ScoreState.EndingRift,
            _ => ScoreState.Explore
        };

        if (_scoreState == next)
            return;

        _scoreState = next;
        _musicFadeSeconds = Math.Clamp(fadeSeconds, .25f, 10f);
        _musicGainTarget = GameState.Instance.MusicVolume <= .0001f
            ? 0f
            : (next == ScoreState.Dialogue ? .52f : .7f);
        // A new musical state begins at a phrase boundary to avoid an abrupt
        // mid-note restart while still responding quickly to combat escalation.
        if (next is ScoreState.Combat or ScoreState.Boss or ScoreState.Transformation or
            ScoreState.EndingSeal or ScoreState.EndingNames or ScoreState.EndingRift)
            _musicClock = Math.Floor(_musicClock / 2.0) * 2.0;
    }

    public void RaiseCombatAlert(bool boss = false, float seconds = 14f)
    {
        if (_combatRemaining <= 0 &&
            _scoreState is not (ScoreState.Combat or ScoreState.Boss or ScoreState.Transformation))
            _stateBeforeCombat = _scoreState;
        _combatRemaining = Math.Max(_combatRemaining, seconds);
        if (_scoreState == ScoreState.Transformation)
            return;

        if (boss)
            SetMusicState("boss", .6f);
        else if (_scoreState is not ScoreState.Boss)
            SetMusicState("combat", .9f);
    }

    public static string ResolveCampaignEndingMusicState(string endingId) =>
        endingId switch
        {
            "ending.seal_restored" => "ending_seal",
            "ending.names_freed" => "ending_names",
            "ending.rift_bound" => "ending_rift",
            _ => ""
        };

    public static string ResolveCampaignEndingCue(string endingId) =>
        endingId switch
        {
            "ending.seal_restored" => "ending_sting_seal",
            "ending.names_freed" => "ending_sting_names",
            "ending.rift_bound" => "ending_sting_rift",
            _ => ""
        };

    public void SetCampaignEndingMusic(string endingId)
    {
        string state = ResolveCampaignEndingMusicState(endingId);
        if (!string.IsNullOrEmpty(state))
            SetMusicState(state, 2.8f);
    }

    /// <summary>Starts the dedicated adaptive-score state for the selected epilogue route.</summary>
    public void BeginCampaignEnding(CampaignEndingRoute route)
    {
        string state = route switch
        {
            CampaignEndingRoute.Restoration => "ending_seal",
            CampaignEndingRoute.Balance => "ending_names",
            CampaignEndingRoute.Containment => "ending_rift",
            _ => ""
        };
        if (string.IsNullOrEmpty(state))
            return;

        if (!_campaignEndingActive)
        {
            _stateBeforeCampaignEnding = _scoreState is
                ScoreState.EndingSeal or ScoreState.EndingNames or ScoreState.EndingRift
                    ? ScoreState.Explore
                    : _scoreState;
            _campaignEndingActive = true;
        }
        SetMusicState(state, 2.4f);
    }

    /// <summary>Returns to the prior gameplay score after the epilogue viewport is released.</summary>
    public void EndCampaignEnding()
    {
        if (!_campaignEndingActive)
            return;

        _campaignEndingActive = false;
        string state = _stateBeforeCampaignEnding switch
        {
            ScoreState.Menu => "menu",
            ScoreState.Opening => "opening",
            ScoreState.Dialogue => "dialogue",
            ScoreState.Combat => "combat",
            ScoreState.Boss => "boss",
            ScoreState.Transformation => "transformation",
            _ => "explore"
        };
        SetMusicState(state, 2.2f);
    }

    /// <summary>Plays the one-time, original synthesized stinger for a newly committed ending.</summary>
    public bool PlayCampaignEndingStinger(string endingId)
    {
        string cue = ResolveCampaignEndingCue(endingId);
        return !string.IsNullOrEmpty(cue) && PlayOneShot(cue, .92f);
    }

    public static string ResolveTransformationCue(string formId) =>
        GameCatalog.NormalizeFormId(formId) switch
        {
            "wildheart_ascension" => "transformation_wildheart",
            "astral_ascendant" => "transformation_astral",
            "rift_sovereign" => "transformation_sovereign",
            _ => "transformation_rift_awakening"
        };

    public void BeginTransformationCinematic(float seconds = 7f) =>
        BeginTransformationCinematic("rift_awakening", seconds);

    public void BeginTransformationCinematic(string formId, float seconds = 7f)
    {
        if (_scoreState != ScoreState.Transformation)
            _stateBeforeTransformation = _scoreState;
        _transformationRemaining = Math.Max(_transformationRemaining, seconds);
        SetMusicState("transformation", .45f);
        PlayOneShot("transformation", .24f);
        PlayOneShot(ResolveTransformationCue(formId), .96f);
    }

    public void EndTransformationCinematic()
    {
        if (_scoreState != ScoreState.Transformation)
            return;

        _transformationRemaining = 0;
        _scoreState = _combatRemaining > 0
            ? (_stateBeforeTransformation == ScoreState.Boss ? ScoreState.Boss : ScoreState.Combat)
            : (_stateBeforeTransformation is ScoreState.Combat or ScoreState.Boss
                ? ScoreState.Explore
                : _stateBeforeTransformation);
        _musicGainTarget = GameState.Instance.MusicVolume <= .0001f ? 0f : .7f;
    }

    public void SetRegion(string regionId)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        if (string.IsNullOrWhiteSpace(normalized) || _regionId == normalized)
            return;

        _regionId = normalized;
        _ambienceClock = 0;
        _wildlifeCallStartTime = -1.0;
        _wildlifeCallEndTime = -1.0;
        _wildlifeCallPhase = 0;
        _nextWildlifeCallTime = 2.8;
        PlayOneShot("ui_confirm", .55f);
    }

    public void SetWeather(string weatherId)
    {
        string normalized = string.IsNullOrWhiteSpace(weatherId) ? "clear" : weatherId;
        if (_weatherId == normalized)
            return;

        _weatherId = normalized;
        // Severe weather suppresses wildlife calls without disabling the regional
        // ambience bed or reallocating any audio voice/buffer.
        _nextWildlifeCallTime = Math.Max(
            _nextWildlifeCallTime,
            _ambienceClock + GetWildlifeWeatherDelay(normalized));
        string cue = normalized switch
        {
            "clear" => "weather_clear",
            "rain" => "weather_rain",
            "snow" => "weather_snow",
            "blizzard" => "weather_blizzard",
            "volcanic_ash" => "weather_ash",
            "rift_storm" => "weather_rift_storm",
            "eclipse" => "weather_eclipse",
            "fog" => "weather_fog",
            "toxic_mist" => "weather_toxic_mist",
            "wind" => "weather_wind",
            "heat_haze" => "weather_heat_haze",
            _ => ""
        };
        if (!string.IsNullOrEmpty(cue))
            PlayOneShot(cue, normalized is "rift_storm" or "blizzard" or "volcanic_ash" ? .42f : .22f);
    }

    private void RefreshWeather(double delta)
    {
        _weatherRefreshRemaining -= delta;
        if (_weatherRefreshRemaining > 0)
            return;
        _weatherRefreshRemaining = 1.4;
        if (WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance))
            SetWeather(WorldService.Instance.CurrentWeather);
    }

    private void UpdateMusicStateTimers(double delta)
    {
        if (_combatRemaining > 0)
        {
            _combatRemaining = Math.Max(0, _combatRemaining - delta);
            if (_combatRemaining <= 0 &&
                _scoreState is ScoreState.Combat or ScoreState.Boss)
            {
                string resumeState = _stateBeforeCombat switch
                {
                    ScoreState.EndingSeal => "ending_seal",
                    ScoreState.EndingNames => "ending_names",
                    ScoreState.EndingRift => "ending_rift",
                    ScoreState.Menu => "menu",
                    ScoreState.Opening => "opening",
                    ScoreState.Dialogue => "explore",
                    _ => "explore"
                };
                SetMusicState(resumeState, 3.5f);
            }
        }

        if (_transformationRemaining > 0)
        {
            _transformationRemaining = Math.Max(0, _transformationRemaining - delta);
            if (_transformationRemaining <= 0)
                EndTransformationCinematic();
        }
    }

    private void FillMusicBuffer()
    {
        if (_musicPlayback is null || _musicGain <= .0001f)
            return;

        int frames = _musicPlayback.GetFramesAvailable();
        if (frames <= 0)
        {
            _musicUnderrunCount += _musicPlayback.GetSkips();
            return;
        }

        float secondsPerFrame = 1f / MixRate;
        float bpm = _scoreState switch
        {
            ScoreState.Menu => 66f,
            ScoreState.Opening => 56f,
            ScoreState.Dialogue => 61f,
            ScoreState.Combat => 116f,
            ScoreState.Boss => 102f,
            ScoreState.Transformation => 88f,
            ScoreState.EndingSeal => 72f,
            ScoreState.EndingNames => 60f,
            ScoreState.EndingRift => 84f,
            _ => 78f
        };

        int rootMidi = RegionRootMidi(_regionId);
        rootMidi += _scoreState switch
        {
            ScoreState.Boss => -5,
            ScoreState.EndingSeal => 5,
            ScoreState.EndingNames => 2,
            ScoreState.EndingRift => -7,
            _ => 0
        };

        for (int i = 0; i < frames; i++)
        {
            double time = _musicClock;
            float beatLength = 60f / bpm;
            int beat = (int)(time / beatLength);
            float beatPhase = (float)(time / beatLength - beat);
            int bar = beat / 4;
            int chordIndex = _scoreState switch
            {
                ScoreState.EndingSeal => SealEndingProgression[bar & 3],
                ScoreState.EndingNames => NamesEndingProgression[bar & 3],
                ScoreState.EndingRift => RiftEndingProgression[bar & 3],
                _ => bar & 3
            };
            int chordRoot = rootMidi + ChordDegrees[chordIndex][0];
            double left = 0;
            double right = 0;

            float padPulse = .78f + .22f * Mathf.Sin((float)time * .37f);
            float padGain = _scoreState switch
            {
                ScoreState.Menu => .062f,
                ScoreState.Opening => .082f,
                ScoreState.Dialogue => .052f,
                ScoreState.Combat => .043f,
                ScoreState.Boss => .051f,
                ScoreState.Transformation => .094f,
                ScoreState.EndingSeal => .074f,
                ScoreState.EndingNames => .067f,
                ScoreState.EndingRift => .086f,
                _ => .056f
            } * padPulse;

            for (int tone = 0; tone < 4; tone++)
            {
                int midi = chordRoot + ChordDegrees[chordIndex][tone];
                float frequency = MidiFrequency(midi);
                left += Math.Sin(2.0 * Math.PI * frequency * time) * padGain * (tone == 0 ? .72 : .33);
                right += Math.Sin(2.0 * Math.PI * (frequency * 1.003f) * time) * padGain * (tone == 0 ? .72 : .33);
            }

            int step = (int)(time * bpm / 30.0);
            float stepPhase = (float)(time * bpm / 30.0 - step);
            int arpOctave = _scoreState switch
            {
                ScoreState.EndingNames => 17,
                ScoreState.EndingRift => 7,
                _ => 12
            };
            int arpNote = rootMidi + ChordDegrees[chordIndex][0] +
                ArpeggioDegrees[step & 7] + arpOctave;
            float arpEnvelope = Mathf.Exp(-6.8f * stepPhase);
            float arpGain = _scoreState switch
            {
                ScoreState.Menu => .012f,
                ScoreState.Opening => .017f,
                ScoreState.Dialogue => .008f,
                ScoreState.Combat => .028f,
                ScoreState.Boss => .023f,
                ScoreState.Transformation => .042f,
                ScoreState.EndingSeal => .017f,
                ScoreState.EndingNames => .024f,
                ScoreState.EndingRift => .031f,
                _ => .024f
            } * arpEnvelope;
            float arpFrequency = MidiFrequency(arpNote);
            double arp = Math.Sin(2.0 * Math.PI * arpFrequency * time) +
                .24 * Math.Sin(2.0 * Math.PI * arpFrequency * 2.01 * time);
            left += arp * arpGain;
            right += arp * arpGain * .84;

            // Independent authored lead motifs give the adaptive score a
            // memorable theme instead of relying on arpeggios alone.
            int[] melody = _scoreState switch
            {
                ScoreState.Menu => MenuMotif,
                ScoreState.Opening => OpeningMotif,
                ScoreState.Dialogue => DialogueMotif,
                ScoreState.Combat => CombatMotif,
                ScoreState.Boss => BossMotif,
                ScoreState.Transformation => TransformationMotif,
                ScoreState.EndingSeal => EndingSealMotif,
                ScoreState.EndingNames => EndingNamesMotif,
                ScoreState.EndingRift => EndingRiftMotif,
                _ => ExploreMotif
            };
            int melodyInterval = melody[step & 15];
            if (melodyInterval >= 0)
            {
                int melodyMidi = chordRoot + melodyInterval + 12;
                float melodyFrequency = MidiFrequency(melodyMidi);
                float vibrato = 1f + .0022f * Mathf.Sin((float)time * 32.672f);
                double melodyPhase = 2.0 * Math.PI * melodyFrequency * vibrato * time;
                double melodyWave =
                    Math.Sin(melodyPhase) +
                    .28 * Math.Sin(melodyPhase * 2.0) +
                    .075 * Math.Sin(melodyPhase * 3.0);
                float attack = Mathf.Min(1f, stepPhase * 22f);
                float release = Mathf.Exp(-3.5f * stepPhase);
                float melodyGain = _scoreState switch
                {
                    ScoreState.Menu => .010f,
                    ScoreState.Opening => .020f,
                    ScoreState.Dialogue => .008f,
                    ScoreState.Combat => .021f,
                    ScoreState.Boss => .024f,
                    ScoreState.Transformation => .034f,
                    ScoreState.EndingSeal => .017f,
                    ScoreState.EndingNames => .015f,
                    ScoreState.EndingRift => .028f,
                    _ => .014f
                } * attack * release;
                float melodyPan = .09f * Mathf.Sin((float)time * .21f);
                left += melodyWave * melodyGain * (1f - melodyPan);
                right += melodyWave * melodyGain * (1f + melodyPan);
            }

            float bassFrequency = MidiFrequency(rootMidi - 12 + (beat & 1) * 7);
            float bassEnvelope = .72f + .28f * Mathf.Exp(-beatPhase * 4.5f);
            float bassGain = _scoreState switch
            {
                ScoreState.Combat or ScoreState.Boss => .115f,
                ScoreState.EndingSeal => .056f,
                ScoreState.EndingNames => .042f,
                ScoreState.EndingRift => .092f,
                _ => .052f
            };
            double bass = Math.Sin(2.0 * Math.PI * bassFrequency * time) +
                .12 * Math.Sin(2.0 * Math.PI * bassFrequency * 2.0 * time);
            left += bass * bassEnvelope * bassGain;
            right += bass * bassEnvelope * bassGain;

            if (_scoreState is ScoreState.Combat or ScoreState.Boss &&
                beatPhase < .16f && (beat & 1) == 0)
            {
                float drumEnvelope = 1f - beatPhase / .16f;
                float drum = NextNoise() * drumEnvelope * (_scoreState == ScoreState.Boss ? .06f : .043f);
                left += drum;
                right += drum * .94f;
            }

            float master = _musicGain;
            _musicPlayback.PushFrame(new Vector2(
                (float)Math.Clamp(left * master, -.92, .92),
                (float)Math.Clamp(right * master, -.92, .92)));

            _musicClock += secondsPerFrame;
        }
    }

    private void FillAmbienceBuffer()
    {
        if (_ambiencePlayback is null || _ambienceGain <= .0001f)
            return;

        int frames = _ambiencePlayback.GetFramesAvailable();
        if (frames <= 0)
        {
            _ambienceUnderrunCount += _ambiencePlayback.GetSkips();
            return;
        }

        float secondsPerFrame = 1f / MixRate;
        float baseFrequency = _regionId switch
        {
            "ember_scar" => 42f,
            "frostveil" => 118f,
            "drowned_mire" => 73f,
            "hollow_citadel" => 36f,
            _ => 88f
        };
        float weatherNoise = _weatherId switch
        {
            "rain" => .14f,
            "snow" => .08f,
            "blizzard" => .22f,
            "rift_storm" or "volcanic_ash" => .19f,
            "toxic_mist" => .13f,
            "wind" or "fog" => .10f,
            "heat_haze" => .035f,
            _ => .025f
        };

        for (int i = 0; i < frames; i++)
        {
            double time = _ambienceClock;
            float t = (float)time;
            float slowWind = Mathf.Sin(t * .17f) * .5f + .5f;
            float gust = Mathf.Pow(slowWind, 2.2f);
            float lowDrone = Mathf.Sin((float)(time * Math.PI * 2.0 * baseFrequency)) * .12f;
            float harmonic = Mathf.Sin((float)(time * Math.PI * 2.0 * baseFrequency * 1.49)) * .035f;
            float noiseA = NextNoise();
            float noiseB = NextNoise();
            float noise = noiseA * weatherNoise * (.32f + gust * .68f);
            float weatherLayer = _weatherId switch
            {
                "rain" =>
                    noiseA * .055f + noiseB * .025f +
                    Mathf.Sin(t * 37f + noiseB * 2.2f) * .012f +
                    Mathf.Sin(t * 53f + noiseA) * .008f,
                "snow" =>
                    noiseA * .022f + Mathf.Sin(t * 1.25f) * .014f +
                    Mathf.Sin(t * 2.8f + .8f) * .008f,
                "blizzard" =>
                    (noiseA * .12f + noiseB * .045f) * (.3f + gust * 1.3f) +
                    Mathf.Sin(t * 2.4f) * .044f + Mathf.Sin(t * .63f) * .032f,
                "volcanic_ash" =>
                    noiseA * .055f + Mathf.Sin(t * 7.2f) * .025f +
                    Mathf.Sin(t * 1.05f) * .038f + Mathf.Abs(noiseB) * .018f,
                "rift_storm" =>
                    (noiseA * .075f + noiseB * .035f) * (.45f + gust) +
                    Mathf.Sin(t * 4.1f) * .05f + Mathf.Sin(t * .38f) * .045f,
                "eclipse" =>
                    noiseA * .02f + Mathf.Sin(t * .24f) * .048f +
                    Mathf.Sin(t * .71f) * .019f,
                "fog" =>
                    noiseA * .012f + Mathf.Sin(t * .42f) * .015f +
                    Mathf.Sin(t * .18f) * .011f,
                "toxic_mist" =>
                    noiseA * .03f + Mathf.Sin(t * 1.35f) * .021f +
                    Mathf.Sin(t * .49f) * .017f,
                "wind" =>
                    noiseA * .045f * (.25f + gust) +
                    Mathf.Sin(t * .53f) * .026f + Mathf.Sin(t * 1.9f) * .012f,
                "heat_haze" =>
                    Mathf.Sin(t * .82f) * .012f + Mathf.Sin(t * .21f) * .01f,
                _ => noiseA * .006f + Mathf.Sin(t * .11f) * .004f
            };
            float regionAccent = _regionId switch
            {
                "verdant_reach" => Mathf.Sin(t * 2.7f) * .009f,
                "ember_scar" => Mathf.Sin(t * 1.1f) * .04f,
                "frostveil" => Mathf.Sin(t * 5.1f) * .012f,
                "drowned_mire" => Mathf.Sin(t * 3.5f) * .021f,
                "hollow_citadel" => Mathf.Sin(t * .43f) * .038f,
                _ => 0f
            };

            if (_ambienceClock >= _nextWildlifeCallTime)
                BeginAmbientWildlifeCall(_ambienceClock);

            float wildlifeCall = SampleAmbientWildlifeCall(_ambienceClock);
            float sample = (lowDrone + harmonic + noise + weatherLayer +
                regionAccent + wildlifeCall) * _ambienceGain;
            float stereoDrift = Mathf.Sin(t * .13f + baseFrequency) * .045f * _ambienceGain;
            _ambiencePlayback.PushFrame(new Vector2(
                Mathf.Clamp(sample - stereoDrift, -.8f, .8f),
                Mathf.Clamp(sample + stereoDrift, -.8f, .8f)));
            _ambienceClock += secondsPerFrame;
        }
    }

    private void BeginAmbientWildlifeCall(double startTime)
    {
        float variation = (NextNoise() + 1f) * .5f;
        bool severeWeather = _weatherId is
            "blizzard" or "rift_storm" or "volcanic_ash" or "eclipse";
        float baseFrequency = GetWildlifeBirdBaseFrequency(_regionId);
        float duration = .29f + variation * .24f;

        _wildlifeCallStartTime = startTime;
        _wildlifeCallEndTime = startTime + duration;
        _wildlifeCallPhase = 0.0;
        _wildlifeCallStartFrequency = baseFrequency * (.92f + variation * .16f);
        _wildlifeCallEndFrequency = _wildlifeCallStartFrequency *
            (.64f + variation * .22f);
        _wildlifeCallAmplitude = severeWeather
            ? .0065f
            : .014f + variation * .009f;

        float interval = severeWeather
            ? 13.5f + variation * 8.0f
            : _weatherId is "rain" or "wind" or "fog"
                ? 7.2f + variation * 5.2f
                : 5.0f + variation * 4.2f;
        _nextWildlifeCallTime = _wildlifeCallEndTime + interval;
    }

    private float SampleAmbientWildlifeCall(double time)
    {
        if (_wildlifeCallStartTime < 0 ||
            time < _wildlifeCallStartTime ||
            time >= _wildlifeCallEndTime)
            return 0f;

        float duration = (float)(_wildlifeCallEndTime - _wildlifeCallStartTime);
        float progress = Mathf.Clamp(
            (float)((time - _wildlifeCallStartTime) / duration), 0f, 1f);
        float attack = Mathf.Clamp(progress * 18f, 0f, 1f);
        float release = Mathf.Clamp((1f - progress) * 10f, 0f, 1f);
        float envelope = attack * release;
        float frequency = Mathf.Lerp(
            _wildlifeCallStartFrequency,
            _wildlifeCallEndFrequency,
            Mathf.Pow(progress, .72f));
        frequency += MathF.Sin(progress * Mathf.Tau * 2f) * 42f;
        _wildlifeCallPhase += Math.PI * 2.0 * frequency / MixRate;

        float carrier = (float)Math.Sin(_wildlifeCallPhase);
        float overtone = (float)Math.Sin(_wildlifeCallPhase * 2.63) * .18f;
        float trill = .52f + .48f * MathF.Sin(progress * Mathf.Tau * 3f);
        return (carrier * .82f + overtone) * envelope * trill *
            _wildlifeCallAmplitude;
    }

    public static float GetWildlifeBirdBaseFrequency(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => 2180f,
            "ember_scar" => 1240f,
            "frostveil" => 1840f,
            "drowned_mire" => 960f,
            "hollow_citadel" => 1420f,
            _ => 1700f
        };

    private static float GetWildlifeWeatherDelay(string weather) =>
        weather switch
        {
            "blizzard" or "rift_storm" or "volcanic_ash" or "eclipse" => 14f,
            "rain" or "wind" or "fog" => 7f,
            _ => 2.2f
        };

    private void FillSfxBuffer()
    {
        if (_sfxPlayback is null || GameState.Instance.EffectsVolume <= .0001f)
            return;

        int frames = _sfxPlayback.GetFramesAvailable();
        if (frames <= 0)
        {
            _sfxUnderrunCount += _sfxPlayback.GetSkips();
            return;
        }

        float sfxScale = GameState.Instance.EffectsVolume;
        for (int i = 0; i < frames; i++)
        {
            float left = 0f;
            float right = 0f;
            foreach (Voice voice in _voices)
            {
                if (!voice.Active)
                    continue;

                if (voice.Cursor >= voice.Samples.Length)
                {
                    voice.Active = false;
                    continue;
                }

                float sample = voice.Samples[voice.Cursor++] * voice.Gain * sfxScale;
                left += sample * (voice.Pan > 0 ? 1f - voice.Pan : 1f);
                right += sample * (voice.Pan < 0 ? 1f + voice.Pan : 1f);
            }

            _sfxPlayback.PushFrame(new Vector2(
                Mathf.Clamp(left, -.95f, .95f),
                Mathf.Clamp(right, -.95f, .95f)));
        }
    }

    private void FillDialogueBuffer()
    {
        if (_dialoguePlayback is null || GameState.Instance.DialogueVolume <= .0001f)
            return;

        int frames = _dialoguePlayback.GetFramesAvailable();
        if (frames <= 0)
        {
            _dialogueUnderrunCount += _dialoguePlayback.GetSkips();
            return;
        }

        float dialogueScale = GameState.Instance.DialogueVolume;
        for (int i = 0; i < frames; i++)
        {
            float left = 0f;
            float right = 0f;
            foreach (Voice voice in _dialogueVoices)
            {
                if (!voice.Active)
                    continue;

                if (voice.Cursor >= voice.Samples.Length)
                {
                    voice.Active = false;
                    continue;
                }

                float sample = voice.Samples[voice.Cursor++] * voice.Gain * dialogueScale;
                left += sample * (voice.Pan > 0 ? 1f - voice.Pan : 1f);
                right += sample * (voice.Pan < 0 ? 1f + voice.Pan : 1f);
            }

            _dialoguePlayback.PushFrame(new Vector2(
                Mathf.Clamp(left, -.85f, .85f),
                Mathf.Clamp(right, -.85f, .85f)));
        }
    }

    private void BuildOriginalSoundCueLibrary()
    {
        _cueSamples["ui_confirm"] = CreateSweep(.12f, 920f, 610f, .16f, .02f, .7f);
        _cueSamples["ui_back"] = CreateSweep(.11f, 540f, 310f, .13f, .015f, .68f);
        _cueSamples["sword_light"] = CreateSweep(.19f, 720f, 145f, .21f, .46f, .8f);
        _cueSamples["sword_heavy"] = CreateSweep(.34f, 230f, 52f, .32f, .58f, .94f);
        _cueSamples["hit"] = CreateSweep(.13f, 155f, 42f, .38f, .66f, .9f);
        _cueSamples["critical"] = CreateSweep(.31f, 1120f, 180f, .28f, .35f, .9f);
        _cueSamples["dodge"] = CreateSweep(.18f, 820f, 210f, .24f, .44f, .65f);
        _cueSamples["parry"] = CreateSweep(.28f, 1580f, 440f, .42f, .32f, .82f);
        _cueSamples["ability"] = CreateSweep(.52f, 240f, 1240f, .54f, .16f, .82f);
        _cueSamples["transformation"] = CreateSweep(1.36f, 58f, 780f, .66f, .24f, 1f);
        // Each unlocked form has its own short signature cue layered under the
        // shared transformation score. Frequency and noise envelopes are authored
        // independently so the four reveals are distinguishable by sound alone.
        _cueSamples["transformation_rift_awakening"] =
            CreateSweep(1.42f, 46f, 980f, .76f, .32f, .92f);
        _cueSamples["transformation_wildheart"] =
            CreateSweep(1.58f, 72f, 440f, .62f, .56f, .88f);
        _cueSamples["transformation_astral"] =
            CreateSweep(1.64f, 880f, 1320f, .72f, .10f, .86f);
        _cueSamples["transformation_sovereign"] =
            CreateSweep(1.86f, 32f, 1160f, .84f, .46f, .96f);
        // Distinct original one-shot endings sit above their sustained score motifs:
        // warm brass-like rise for the restored seal, clear upper harmonics for freed
        // names, and a low distorted-to-bright arc for the controlled Rift.
        _cueSamples["ending_sting_seal"] =
            CreateSweep(1.08f, 196f, 784f, .48f, .035f, .78f);
        _cueSamples["ending_sting_names"] =
            CreateSweep(1.24f, 523f, 1174f, .58f, .012f, .66f);
        _cueSamples["ending_sting_rift"] =
            CreateSweep(1.18f, 42f, 392f, .74f, .34f, .88f);
        _cueSamples["quest_complete"] = CreateSweep(.62f, 440f, 990f, .34f, .015f, .8f);
        _cueSamples["chest_open"] = CreateSweep(.36f, 390f, 1280f, .22f, .08f, .74f);
        _cueSamples["enemy_death"] = CreateSweep(.27f, 180f, 58f, .3f, .38f, .76f);
        _cueSamples["boss_telegraph"] = CreateSweep(.7f, 72f, 196f, .82f, .1f, .86f);
        _cueSamples["discovery"] = CreateSweep(.48f, 520f, 1460f, .42f, .025f, .84f);
        _cueSamples["dialogue_advance"] = CreateSweep(.075f, 620f, 420f, .14f, .006f, .22f);
        _cueSamples["dialogue_reveal"] = CreateSweep(.055f, 960f, 680f, .10f, .004f, .16f);
        _cueSamples["weather_clear"] = CreateSweep(.24f, 980f, 620f, .08f, .02f, .12f);
        _cueSamples["weather_rain"] = CreateSweep(.42f, 1120f, 360f, .06f, .28f, .20f);
        _cueSamples["weather_snow"] = CreateSweep(.38f, 720f, 440f, .04f, .14f, .14f);
        _cueSamples["weather_blizzard"] = CreateSweep(.68f, 180f, 48f, .34f, .44f, .42f);
        _cueSamples["weather_ash"] = CreateSweep(.55f, 95f, 38f, .42f, .36f, .34f);
        _cueSamples["weather_rift_storm"] = CreateSweep(.78f, 54f, 210f, .62f, .24f, .43f);
        _cueSamples["weather_eclipse"] = CreateSweep(.64f, 42f, 128f, .5f, .18f, .28f);
        _cueSamples["weather_fog"] = CreateSweep(.46f, 390f, 220f, .11f, .13f, .15f);
        _cueSamples["weather_toxic_mist"] = CreateSweep(.52f, 260f, 74f, .22f, .25f, .22f);
        _cueSamples["weather_wind"] = CreateSweep(.44f, 540f, 160f, .18f, .21f, .17f);
        _cueSamples["weather_heat_haze"] = CreateSweep(.36f, 180f, 250f, .12f, .04f, .12f);

        _cueSamples["footstep_grass"] = CreateFootstep(.125f, 82f, 245f, .20f, .78f, .50f, 0xA11CE001u);
        _cueSamples["footstep_stone"] = CreateFootstep(.082f, 145f, 760f, .42f, .52f, .54f, 0xA11CE002u);
        _cueSamples["footstep_wood"] = CreateFootstep(.108f, 96f, 390f, .58f, .34f, .56f, 0xA11CE003u);
        _cueSamples["footstep_snow"] = CreateFootstep(.145f, 118f, 520f, .12f, .92f, .48f, 0xA11CE004u);
        _cueSamples["footstep_mud"] = CreateFootstep(.138f, 58f, 205f, .46f, .48f, .53f, 0xA11CE005u);
        _cueSamples["footstep_ash"] = CreateFootstep(.096f, 92f, 340f, .23f, .82f, .47f, 0xA11CE006u);
    }

    private static float[] CreateFootstep(
        float seconds,
        float lowFrequency,
        float highFrequency,
        float tonalMix,
        float gritMix,
        float amplitude,
        uint seed)
    {
        int count = Math.Max(1, (int)(seconds * MixRate));
        var samples = new float[count];
        double phase = 0;
        uint noiseState = seed;

        for (int index = 0; index < count; index++)
        {
            float t = count <= 1 ? 1f : index / (float)(count - 1);
            float frequency = Mathf.Lerp(lowFrequency, highFrequency, t);
            phase += Math.PI * 2.0 * frequency / MixRate;

            float grain = NextNoise(ref noiseState);
            float fineGrain = NextNoise(ref noiseState);
            float thump = (float)Math.Sin(phase) * .72f +
                (float)Math.Sin(phase * 2.37) * .28f;
            float transient = MathF.Exp(-t * 34f);
            float envelope = MathF.Min(1f, t * 32f) *
                MathF.Pow(1f - t, 2.65f);
            float texture = grain * gritMix * (.78f + fineGrain * .22f);
            float body = thump * tonalMix;
            float snap = fineGrain * transient * .12f;

            samples[index] = Mathf.Clamp(
                (body + texture + snap) * envelope * amplitude,
                -1f, 1f);
        }

        return samples;
    }

    private float[] CreateSweep(
        float seconds, float startFrequency, float endFrequency,
        float oscillatorMix, float noiseMix, float amplitude)
    {
        int count = Math.Max(1, (int)(seconds * MixRate));
        var samples = new float[count];
        uint seed = 0x9E3779B9u ^ (uint)(startFrequency * 13f + endFrequency * 7f);
        double phase = 0;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float frequency = Mathf.Lerp(startFrequency, endFrequency, Mathf.Pow(t, .72f));
            phase += Math.PI * 2.0 * frequency / MixRate;

            float attack = Math.Min(1f, t * 34f);
            float decay = Mathf.Pow(1f - t, seconds > 1f ? 1.45f : 2.7f);
            float envelope = attack * decay;

            float fundamental = (float)Math.Sin(phase);
            float harmonic = (float)Math.Sin(phase * 2.01) * .32f;
            float noise = NextNoise(ref seed);
            float tone = fundamental * .76f + harmonic * .24f;
            samples[i] = Mathf.Clamp(
                (tone * oscillatorMix + noise * noiseMix) * envelope * amplitude,
                -1f, 1f);
        }

        return samples;
    }

    private float NextNoise()
    {
        return NextNoise(ref _noiseState);
    }

    private static float NextNoise(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state / (float)uint.MaxValue) * 2f - 1f;
    }

    private static float MidiFrequency(int midiNote) =>
        440f * Mathf.Pow(2f, (midiNote - 69) / 12f);

    private static int RegionRootMidi(string regionId) => regionId switch
    {
        "ember_scar" => 45,
        "frostveil" => 50,
        "drowned_mire" => 43,
        "hollow_citadel" => 46,
        _ => 48
    };

    public static bool IsSupportedMusicState(string state) =>
        state.ToLowerInvariant() is "menu" or "opening" or "cinematic" or
            "explore" or "dialogue" or "combat" or "boss" or "transformation" or
            "ending_seal" or "ending_names" or "ending_rift";

    private void OnRegionChanged(string regionId)
    {
        SetRegion(regionId);
        if (_scoreState is ScoreState.Explore or ScoreState.Menu or ScoreState.Dialogue)
            SetMusicState("explore", 2.5f);
    }

    private void OnQuestCompleted(string _questId)
    {
        PlayOneShot("quest_complete", .92f);
    }

    private void OnLocationDiscovered(string _locationId)
    {
        PlayOneShot("discovery", .78f);
    }

    public override void _Notification(int what)
    {
        // Godot 4.8 Android/iOS application focus and pause notifications.
        if (what is 2017 or 2015)
        {
            SuspendApplicationAudio();
        }
        else if (what is 2016 or 2014)
        {
            ResumeApplicationAudio();
        }
    }

    private void SuspendApplicationAudio()
    {
        if (_applicationAudioSuspended)
            return;

        _applicationAudioSuspended = true;
        foreach (AudioStreamPlayer3D player in _spatialPlayers)
            player.Stop();
        int master = AudioServer.GetBusIndex("Master");
        if (master >= 0)
            AudioServer.SetBusMute(master, true);
    }

    private void ResumeApplicationAudio()
    {
        if (!_applicationAudioSuspended)
            return;

        _applicationAudioSuspended = false;
        ApplySavedVolumes();
    }

    public override void _ExitTree()
    {
        if (WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance))
        {
            WorldService.Instance.RegionChanged -= OnRegionChanged;
            WorldService.Instance.LocationDiscovered -= OnLocationDiscovered;
        }
        if (QuestService.Instance is not null &&
            GodotObject.IsInstanceValid(QuestService.Instance))
            QuestService.Instance.QuestCompleted -= OnQuestCompleted;

        static void StopAndDetach(AudioStreamPlayer? player)
        {
            if (player is null || !GodotObject.IsInstanceValid(player))
                return;
            player.Stop();
            player.Stream = null!;
        }

        StopAndDetach(_musicPlayer);
        StopAndDetach(_ambiencePlayer);
        StopAndDetach(_sfxPlayer);
        StopAndDetach(_dialoguePlayer);

        foreach (AudioStreamPlayer3D player in _spatialPlayers)
        {
            if (!GodotObject.IsInstanceValid(player))
                continue;
            player.Stop();
            player.Stream = null!;
        }

        // Detach every player before releasing its stream/playback resources.
        // AudioStreamGeneratorPlayback is a separate RefCounted native object; merely
        // dropping its managed field leaves a native playback allocation alive until
        // process teardown on headless/mobile shutdown paths.
        static void ReleaseResource(GodotObject? resource)
        {
            if (resource is not null && GodotObject.IsInstanceValid(resource))
                resource.Dispose();
        }

        ReleaseResource(_musicPlayback);
        ReleaseResource(_ambiencePlayback);
        ReleaseResource(_sfxPlayback);
        ReleaseResource(_dialoguePlayback);
        ReleaseResource(_musicGenerator);
        ReleaseResource(_ambienceGenerator);
        ReleaseResource(_sfxGenerator);
        ReleaseResource(_dialogueGenerator);

        foreach (AudioStreamWav stream in _spatialCueStreams.Values)
            ReleaseResource(stream);

        _musicPlayback = null;
        _ambiencePlayback = null;
        _sfxPlayback = null;
        _dialoguePlayback = null;
        _musicGenerator = null;
        _ambienceGenerator = null;
        _sfxGenerator = null;
        _dialogueGenerator = null;
        _musicPlayer = null;
        _ambiencePlayer = null;
        _sfxPlayer = null;
        _dialoguePlayer = null;

        _spatialPlayers.Clear();
        _spatialCueStreams.Clear();
        _initialized = false;
        if (Instance == this)
            Instance = null!;
    }
}
