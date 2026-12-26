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
        Ending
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
        "transform_rift_awakening", "transform_wildheart", "transform_astral", "transform_sovereign",
        "transform_reveal_rift_awakening", "transform_reveal_wildheart",
        "transform_reveal_astral", "transform_reveal_sovereign",
        "quest_complete", "chest_open", "enemy_death", "boss_telegraph", "discovery",
        "dialogue_advance", "dialogue_reveal",
        "ending_restoration", "ending_balance", "ending_containment",
        "weather_clear", "weather_rain", "weather_snow", "weather_blizzard",
        "weather_ash", "weather_rift_storm", "weather_eclipse", "weather_fog",
        "weather_toxic_mist", "weather_wind", "weather_heat_haze",
        "footstep_grass", "footstep_stone", "footstep_wood",
        "footstep_snow", "footstep_mud", "footstep_ash"
    ];

    // Five distinct biome score signatures. These are an adaptive/procedural
    // score layer, not a substitute for the final authored/licensed soundtrack.
    // Each region owns its harmonic path, chord voicing, melodic contour, bass
    // motion, accents and exploration tempo; combat layers keep their own tempo.
    private static readonly int[][] RegionalChordRootOffsets =
    [
        [0, 5, 3, 7],   // Verdant Reach: open, hopeful woodland movement.
        [0, 1, 5, 8],   // Ember Scar: Phrygian tension and descending heat.
        [0, 7, 5, 2],   // Frostveil: spacious, suspended, glacial movement.
        [0, 3, 8, 5],   // Drowned Mire: minor, wavering, unsettled harmony.
        [0, 1, 6, 8]    // Hollow Citadel: symmetrical, ominous diminished pull.
    ];

    private static readonly int[][] RegionalChordVoicings =
    [
        [0, 4, 7, 11],   // Major seventh.
        [0, 3, 7, 10],   // Minor seventh.
        [0, 2, 7, 9],    // Suspended second / sixth.
        [0, 3, 7, 10],   // Dark minor seventh.
        [0, 3, 6, 9]     // Diminished seventh.
    ];

    private static readonly int[][] RegionalMotifDegrees =
    [
        [0, 2, 4, 7, 9, 7, 4, 2],
        [0, 1, 3, 5, 7, 8, 7, 3],
        [0, 2, 5, 7, 9, 12, 9, 5],
        [0, 3, 5, 6, 7, 10, 7, 3],
        [0, 1, 4, 6, 7, 9, 6, 1]
    ];

    private static readonly float[][] RegionalMotifAccents =
    [
        [.92f, .18f, .48f, .24f, .82f, .20f, .52f, .14f],
        [1.00f, .14f, .72f, .26f, .92f, .36f, .66f, .16f],
        [.68f, .12f, .34f, .08f, .74f, .12f, .46f, .10f],
        [.94f, .16f, .40f, .20f, .60f, .10f, .74f, .18f],
        [1.00f, .24f, .38f, .12f, .72f, .34f, .88f, .16f]
    ];

    // The lead voice is a separate two-bar regional phrase rather than a
    // doubled arpeggio. Its note gates, register, harmonic colour and decay
    // make each biome's score recognisable even when the adaptive state changes.
    private static readonly int[][] RegionalLeadDegrees =
    [
        [12, 9, 7, 4, 2, 4, 7, 9],   // Verdant: a warm rising/falling woodland call.
        [12, 10, 8, 7, 3, 5, 8, 10], // Ember: a tense descending Phrygian phrase.
        [14, 12, 9, 7, 5, 7, 9, 12], // Frost: high suspended glacial intervals.
        [10, 8, 7, 5, 3, 5, 7, 8],   // Mire: wavering low minor line.
        [12, 10, 7, 6, 3, 6, 7, 10]  // Citadel: diminished, ritualistic movement.
    ];

    private static readonly float[][] RegionalLeadAccents =
    [
        [.88f, .18f, .55f, .35f, .72f, .22f, .62f, .12f],
        [1.00f, .12f, .65f, .35f, .84f, .18f, .72f, .28f],
        [.62f, .20f, .40f, .10f, .78f, .22f, .48f, .12f],
        [.92f, .14f, .46f, .22f, .66f, .08f, .72f, .16f],
        [1.00f, .24f, .42f, .12f, .80f, .32f, .90f, .18f]
    ];

    // Bit zero is the first beat in the two-bar phrase. Rests are authored
    // regionally so the melody breathes differently in every environment.
    private static readonly int[] RegionalLeadGateMasks =
    [
        0b01101101,
        0b11011011,
        0b10110101,
        0b01110101,
        0b11100101
    ];

    private static readonly int[] RegionalLeadRegisters = [12, 12, 19, 7, 12];
    private static readonly float[] RegionalLeadDecay = [3.8f, 5.2f, 2.9f, 4.4f, 5.6f];
    private static readonly float[] RegionalLeadSecondHarmonic = [.24f, .38f, .12f, .28f, .46f];
    private static readonly float[] RegionalLeadThirdHarmonic = [.07f, .14f, .04f, .09f, .18f];
    private static readonly float[] RegionalLeadStereoWidth = [.14f, .20f, .08f, .25f, .12f];

    private static readonly int[][] RegionalBassDegrees =
    [
        [0, 0, 7, 0],
        [0, 0, 7, 12],
        [0, 7, 0, 5],
        [0, 3, 0, 7],
        [0, 0, 6, 0]
    ];

    private static readonly float[][] RegionalBassAccents =
    [
        [1.00f, .24f, .72f, .20f],
        [1.00f, .36f, .86f, .46f],
        [.80f, .22f, .68f, .18f],
        [1.00f, .20f, .54f, .34f],
        [1.00f, .42f, .72f, .10f]
    ];

    private static readonly int[] RegionalExploreTempo = [82, 96, 72, 68, 88];

    // The permanent campaign choice resolves into one of three short, loop-safe
    // epilogue motifs. These are independent from the five regional themes.
    private static readonly int[][] EndingMotifDegrees =
    [
        [12, 16, 19, 23, 21, 19, 16, 14], // Restoration: open, ascending, luminous.
        [12, 14, 19, 17, 14, 12, 9, 7],   // Balance: suspended and gently unresolved.
        [12, 13, 16, 18, 16, 13, 9, 6]    // Containment: tense, descending, ritualistic.
    ];
    private static readonly float[][] EndingMotifAccents =
    [
        [.82f, .22f, .62f, .30f, .92f, .28f, .60f, .18f],
        [.70f, .18f, .54f, .24f, .76f, .16f, .50f, .12f],
        [1.00f, .26f, .72f, .32f, .90f, .36f, .62f, .20f]
    ];
    private static readonly int[] EndingTempo = [76, 82, 88];
    private static readonly int[] EndingRootOffsets = [0, 2, -1];
    private static readonly int[] EndingGateMasks =
        [0b01111111, 0b01101101, 0b11011011];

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
    private ScoreState _stateBeforeEnding = ScoreState.Explore;
    private CampaignEndingRoute _endingRoute = CampaignEndingRoute.Balance;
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
    public bool HasCue(string cueId) =>
        !string.IsNullOrWhiteSpace(cueId) && _cueSamples.ContainsKey(cueId);
    public int AvailableSpatialCueCount => _spatialCueStreams.Count;
    public int SpatialVoicePoolSize => _spatialPlayers.Count;
    public int ActiveSpatialVoices => _spatialPlayers.Count(player => player.Playing);
    public string CurrentMusicState => _scoreState.ToString().ToLowerInvariant();
    public CampaignEndingRoute CurrentEndingRoute => _endingRoute;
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
            "ending" => ScoreState.Ending,
            _ => ScoreState.Explore
        };

        if (_scoreState == next)
            return;

        _scoreState = next;
        _musicFadeSeconds = Math.Clamp(fadeSeconds, .25f, 10f);
        _musicGainTarget = GameState.Instance.MusicVolume <= .0001f
            ? 0f
            : next switch
            {
                ScoreState.Dialogue => .52f,
                ScoreState.Ending => .82f,
                _ => .7f
            };
        // A new musical state begins at a phrase boundary to avoid an abrupt
        // mid-note restart while still responding quickly to combat escalation.
        if (next is ScoreState.Combat or ScoreState.Boss or ScoreState.Transformation)
            _musicClock = Math.Floor(_musicClock / 2.0) * 2.0;
    }

    public void RaiseCombatAlert(bool boss = false, float seconds = 14f)
    {
        _combatRemaining = Math.Max(_combatRemaining, seconds);
        if (_scoreState == ScoreState.Transformation)
            return;

        if (boss)
            SetMusicState("boss", .6f);
        else if (_scoreState is not ScoreState.Boss)
            SetMusicState("combat", .9f);
    }

    public void BeginTransformationCinematic(float seconds = 7f)
    {
        if (_scoreState != ScoreState.Transformation)
            _stateBeforeTransformation = _scoreState;
        _transformationRemaining = Math.Max(_transformationRemaining, seconds);
        SetMusicState("transformation", .45f);
        PlayOneShot("transformation", 1f);
    }

    public void BeginTransformationCinematic(string formId, float seconds = 7f)
    {
        if (_scoreState != ScoreState.Transformation)
            _stateBeforeTransformation = _scoreState;
        _transformationRemaining = Math.Max(_transformationRemaining, seconds);
        SetMusicState("transformation", .45f);
        PlayTransformationCue(formId, reveal: false);
    }

    public static string ResolveTransformationCueId(string formId, bool reveal)
    {
        string normalized = GameCatalog.NormalizeFormId(formId);
        string suffix = normalized switch
        {
            "wildheart_ascension" => "wildheart",
            "astral_ascendant" => "astral",
            "rift_sovereign" => "sovereign",
            _ => "rift_awakening"
        };
        return reveal ? $"transform_reveal_{suffix}" : $"transform_{suffix}";
    }

    public bool PlayTransformationCue(string formId, bool reveal)
    {
        string cueId = ResolveTransformationCueId(formId, reveal);
        return PlayOneShot(cueId, reveal ? .92f : 1f);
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

    public void BeginCampaignEnding(CampaignEndingRoute route)
    {
        if (_scoreState != ScoreState.Ending)
            _stateBeforeEnding = _scoreState;
        _endingRoute = route is CampaignEndingRoute.Restoration or
            CampaignEndingRoute.Balance or CampaignEndingRoute.Containment
            ? route
            : CampaignEndingRoute.Balance;
        _combatRemaining = 0;
        _transformationRemaining = 0;
        SetMusicState("ending", 3.2f);
        PlayOneShot(ResolveEndingCueId(_endingRoute), .94f);
    }

    public void EndCampaignEnding()
    {
        if (_scoreState != ScoreState.Ending)
            return;

        string previousState = _stateBeforeEnding == ScoreState.Ending
            ? "explore"
            : _stateBeforeEnding.ToString().ToLowerInvariant();
        SetMusicState(previousState, 3.4f);
    }

    public static string ResolveEndingCueId(CampaignEndingRoute route) => route switch
    {
        CampaignEndingRoute.Restoration => "ending_restoration",
        CampaignEndingRoute.Containment => "ending_containment",
        _ => "ending_balance"
    };

    public static int GetEndingMusicTempo(CampaignEndingRoute route) =>
        EndingTempo[GetEndingRouteIndex(route)];

    public static int GetEndingMotifDegree(CampaignEndingRoute route, int step) =>
        EndingMotifDegrees[GetEndingRouteIndex(route)][WrapIndex(step, 8)];

    private static int GetEndingRouteIndex(CampaignEndingRoute route) => route switch
    {
        CampaignEndingRoute.Restoration => 0,
        CampaignEndingRoute.Containment => 2,
        _ => 1
    };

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
                SetMusicState("explore", 3.5f);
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
        int regionIndex = GetRegionIndex(_regionId);
        float bpm = _scoreState switch
        {
            ScoreState.Menu => 66f,
            ScoreState.Opening => 56f,
            ScoreState.Dialogue => 61f,
            ScoreState.Combat => 116f,
            ScoreState.Boss => 102f,
            ScoreState.Transformation => 88f,
            ScoreState.Ending => EndingTempo[GetEndingRouteIndex(_endingRoute)],
            ScoreState.Explore => RegionalExploreTempo[regionIndex],
            _ => 78f
        };

        int rootMidi = RegionRootMidi(_regionId);
        if (_scoreState == ScoreState.Boss)
            rootMidi -= 5;
        else if (_scoreState == ScoreState.Ending)
            rootMidi += EndingRootOffsets[GetEndingRouteIndex(_endingRoute)];

        for (int i = 0; i < frames; i++)
        {
            double time = _musicClock;
            float beatLength = 60f / bpm;
            int beat = (int)(time / beatLength);
            float beatPhase = (float)(time / beatLength - beat);
            int bar = beat / 4;
            int chordIndex = bar & 3;
            int chordRoot = rootMidi + RegionalChordRootOffsets[regionIndex][chordIndex];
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
                ScoreState.Ending => .088f,
                _ => .056f
            } * padPulse;

            for (int tone = 0; tone < 4; tone++)
            {
                int midi = chordRoot + RegionalChordVoicings[regionIndex][tone];
                float frequency = MidiFrequency(midi);
                left += Math.Sin(2.0 * Math.PI * frequency * time) * padGain * (tone == 0 ? .72 : .33);
                right += Math.Sin(2.0 * Math.PI * (frequency * 1.003f) * time) * padGain * (tone == 0 ? .72 : .33);
            }

            int step = (int)(time * bpm / 30.0);
            int motifStep = step & 7;
            float stepPhase = (float)(time * bpm / 30.0 - step);
            int arpNote = chordRoot + RegionalMotifDegrees[regionIndex][motifStep] + 12;
            float arpRegionalAccent = RegionalMotifAccents[regionIndex][motifStep];
            float arpEnvelope = Mathf.Exp(-6.8f * stepPhase);
            float arpGain = _scoreState switch
            {
                ScoreState.Menu => .012f,
                ScoreState.Opening => .017f,
                ScoreState.Dialogue => .008f,
                ScoreState.Combat => .028f,
                ScoreState.Boss => .023f,
                ScoreState.Transformation => .042f,
                ScoreState.Ending => .035f,
                _ => .024f
            } * arpEnvelope * arpRegionalAccent;
            float arpFrequency = MidiFrequency(arpNote);
            double arp = Math.Sin(2.0 * Math.PI * arpFrequency * time) +
                .24 * Math.Sin(2.0 * Math.PI * arpFrequency * 2.01 * time);
            left += arp * arpGain;
            right += arp * arpGain * .84;

            // A dedicated plucked/bowed hybrid lead gives the exploration
            // score a memorable two-bar melodic phrase. Regional timbre values
            // are static tables, so audio mixing creates no managed allocations.
            int leadStep = beat & 7;
            bool leadNoteOn = (RegionalLeadGateMasks[regionIndex] & (1 << leadStep)) != 0;
            if (leadNoteOn)
            {
                int leadOctaveShift = (bar & 1) == 0 ? 0 : -12;
                int leadMidi = chordRoot +
                    RegionalLeadDegrees[regionIndex][leadStep] +
                    RegionalLeadRegisters[regionIndex] + leadOctaveShift;
                float leadFrequency = MidiFrequency(leadMidi);
                float leadPhase = (float)(time * Math.PI * 2.0 * leadFrequency);
                float leadSecond = RegionalLeadSecondHarmonic[regionIndex];
                float leadThird = RegionalLeadThirdHarmonic[regionIndex];
                float leadWave =
                    MathF.Sin(leadPhase) +
                    MathF.Sin(leadPhase * 2.006f) * leadSecond +
                    MathF.Sin(leadPhase * 3.013f) * leadThird;
                float leadEnvelope = Mathf.Exp(
                    -RegionalLeadDecay[regionIndex] * beatPhase);
                float leadAccent = RegionalLeadAccents[regionIndex][leadStep];
                float leadStateGain = _scoreState switch
                {
                    ScoreState.Menu => .007f,
                    ScoreState.Opening => .014f,
                    ScoreState.Dialogue => .006f,
                    ScoreState.Combat => .026f,
                    ScoreState.Boss => .030f,
                    ScoreState.Transformation => .042f,
                    ScoreState.Ending => .048f,
                    _ => .018f
                };
                float leadSample = leadWave * leadEnvelope * leadAccent * leadStateGain;
                float leadWidth = RegionalLeadStereoWidth[regionIndex];
                left += leadSample * (1f - leadWidth);
                right += leadSample * (1f + leadWidth);
            }

            if (_scoreState == ScoreState.Ending)
            {
                int routeIndex = GetEndingRouteIndex(_endingRoute);
                int endingStep = (beat + ((bar & 1) * 3)) & 7;
                bool noteEnabled = (EndingGateMasks[routeIndex] & (1 << endingStep)) != 0;
                if (noteEnabled)
                {
                    int endingMidi = chordRoot +
                        EndingMotifDegrees[routeIndex][endingStep] + 12;
                    float endingFrequency = MidiFrequency(endingMidi);
                    float endingPhase = (float)(time * Math.PI * 2.0 * endingFrequency);
                    float endingAccent = EndingMotifAccents[routeIndex][endingStep];
                    float endingEnvelope = Mathf.Exp(-3.4f * beatPhase);
                    float shimmer = MathF.Sin(endingPhase) +
                        MathF.Sin(endingPhase * 2.013f) * .22f +
                        MathF.Sin(endingPhase * 3.021f) * .07f;
                    float endingGain = .048f * endingAccent * endingEnvelope;
                    float routeWidth = routeIndex switch
                    {
                        0 => .20f,
                        1 => .12f,
                        _ => .24f
                    };
                    left += shimmer * endingGain * (1f - routeWidth);
                    right += shimmer * endingGain * (1f + routeWidth);
                }

                // A low, slow route drone adds weight under the regional bass
                // without creating a new stream, player or allocation.
                float droneFrequency = MidiFrequency(rootMidi - 24);
                float dronePulse = .66f + .34f * MathF.Sin(
                    (float)time * (routeIndex == 2 ? .38f : .24f));
                float drone = MathF.Sin((float)(time * Math.PI * 2.0 * droneFrequency));
                float droneGain = routeIndex == 2 ? .046f : .032f;
                left += drone * dronePulse * droneGain;
                right += drone * dronePulse * droneGain;
            }

            int bassBeat = beat & 3;
            float bassRegionalAccent = RegionalBassAccents[regionIndex][bassBeat];
            float bassFrequency = MidiFrequency(
                chordRoot - 12 + RegionalBassDegrees[regionIndex][bassBeat]);
            float bassEnvelope = .72f + .28f * Mathf.Exp(-beatPhase * 4.5f);
            float bassGain = (_scoreState is ScoreState.Combat or ScoreState.Boss
                ? .115f
                : _scoreState == ScoreState.Ending ? .072f : .052f) *
                bassRegionalAccent;
            double bass = Math.Sin(2.0 * Math.PI * bassFrequency * time) +
                .12 * Math.Sin(2.0 * Math.PI * bassFrequency * 2.0 * time);
            left += bass * bassEnvelope * bassGain;
            right += bass * bassEnvelope * bassGain;

            if (_scoreState is ScoreState.Combat or ScoreState.Boss)
            {
                float combatIntensity = _scoreState == ScoreState.Boss ? 1f : .78f;
                if (beatPhase < .24f)
                {
                    float transientPhase = beatPhase / .24f;
                    if (bassBeat == 0)
                    {
                        // Low tuned kick: a short downward pitch bend with a
                        // fast body decay, layered below the regional bass note.
                        float kickEnvelope = MathF.Exp(-transientPhase * 8.2f);
                        float kickFrequency = Mathf.Lerp(96f, 43f, transientPhase);
                        float kickPhase = transientPhase * .24f * beatLength * kickFrequency;
                        float kick = MathF.Sin(Mathf.Tau * kickPhase) *
                            kickEnvelope * .105f * combatIntensity;
                        left += kick;
                        right += kick * .96f;
                    }
                    else if (bassBeat == 2)
                    {
                        // The backbeat combines a filtered tonal body with a
                        // compact noise transient; it is not a second bass hit.
                        float snareEnvelope = MathF.Exp(-transientPhase * 12f);
                        float snarePhase = transientPhase * .24f * beatLength;
                        float snareTone = MathF.Sin(Mathf.Tau * 188f * snarePhase) * .022f;
                        float snareNoise = NextNoise() * .038f;
                        float snare = (snareTone + snareNoise) * snareEnvelope * combatIntensity;
                        left += snare;
                        right += snare * .92f;
                    }
                }

                // A quiet off-beat high-frequency tick gives combat a pulse
                // without filling the mobile mix with constant broadband noise.
                if (stepPhase < .045f && (step & 1) == 1)
                {
                    float hatEnvelope = 1f - stepPhase / .045f;
                    float hat = NextNoise() * hatEnvelope *
                        (_scoreState == ScoreState.Boss ? .010f : .007f);
                    left += hat;
                    right += hat * .82f;
                }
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
        // Distinct original synthesized signatures for every form and reveal beat.
        _cueSamples["transform_rift_awakening"] = CreateSweep(1.12f, 74f, 1180f, .72f, .17f, .92f);
        _cueSamples["transform_wildheart"] = CreateSweep(1.24f, 48f, 430f, .84f, .42f, .96f);
        _cueSamples["transform_astral"] = CreateSweep(1.18f, 360f, 1680f, .31f, .07f, .78f);
        _cueSamples["transform_sovereign"] = CreateSweep(1.48f, 34f, 940f, .88f, .36f, 1f);
        _cueSamples["transform_reveal_rift_awakening"] = CreateSweep(.42f, 760f, 1480f, .42f, .12f, .80f);
        _cueSamples["transform_reveal_wildheart"] = CreateSweep(.46f, 340f, 980f, .54f, .18f, .88f);
        _cueSamples["transform_reveal_astral"] = CreateSweep(.48f, 1220f, 1880f, .36f, .04f, .86f);
        _cueSamples["transform_reveal_sovereign"] = CreateSweep(.56f, 190f, 920f, .88f, .28f, 1f);
        _cueSamples["quest_complete"] = CreateSweep(.62f, 440f, 990f, .34f, .015f, .8f);
        _cueSamples["chest_open"] = CreateSweep(.36f, 390f, 1280f, .22f, .08f, .74f);
        _cueSamples["enemy_death"] = CreateSweep(.27f, 180f, 58f, .3f, .38f, .76f);
        _cueSamples["boss_telegraph"] = CreateSweep(.7f, 72f, 196f, .82f, .1f, .86f);
        _cueSamples["discovery"] = CreateSweep(.48f, 520f, 1460f, .42f, .025f, .84f);
        _cueSamples["dialogue_advance"] = CreateSweep(.075f, 620f, 420f, .14f, .006f, .22f);
        _cueSamples["dialogue_reveal"] = CreateSweep(.055f, 960f, 680f, .10f, .004f, .16f);
        _cueSamples["ending_restoration"] = CreateSweep(1.48f, 188f, 1240f, .44f, .04f, .62f);
        _cueSamples["ending_balance"] = CreateSweep(1.52f, 144f, 860f, .40f, .08f, .58f);
        _cueSamples["ending_containment"] = CreateSweep(1.62f, 42f, 540f, .76f, .22f, .72f);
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

    private static int GetRegionIndex(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "ember_scar" => 1,
            "frostveil" => 2,
            "drowned_mire" => 3,
            "hollow_citadel" => 4,
            _ => 0
        };

    private static int WrapIndex(int index, int length) =>
        ((index % length) + length) % length;

    public static int GetRegionalMusicTempo(string regionId) =>
        RegionalExploreTempo[GetRegionIndex(regionId)];

    public static int GetRegionalChordRootOffset(string regionId, int chordIndex)
    {
        int region = GetRegionIndex(regionId);
        return RegionalChordRootOffsets[region][WrapIndex(chordIndex, 4)];
    }

    public static int GetRegionalChordToneOffset(string regionId, int toneIndex)
    {
        int region = GetRegionIndex(regionId);
        return RegionalChordVoicings[region][WrapIndex(toneIndex, 4)];
    }

    public static int GetRegionalMotifDegree(string regionId, int step)
    {
        int region = GetRegionIndex(regionId);
        return RegionalMotifDegrees[region][WrapIndex(step, 8)];
    }

    public static float GetRegionalMotifAccent(string regionId, int step)
    {
        int region = GetRegionIndex(regionId);
        return RegionalMotifAccents[region][WrapIndex(step, 8)];
    }

    public static int GetRegionalBassDegree(string regionId, int beat)
    {
        int region = GetRegionIndex(regionId);
        return RegionalBassDegrees[region][WrapIndex(beat, 4)];
    }

    public static float GetRegionalBassAccent(string regionId, int beat)
    {
        int region = GetRegionIndex(regionId);
        return RegionalBassAccents[region][WrapIndex(beat, 4)];
    }

    public static int GetRegionalLeadDegree(string regionId, int step)
    {
        int region = GetRegionIndex(regionId);
        return RegionalLeadDegrees[region][WrapIndex(step, 8)];
    }

    public static float GetRegionalLeadAccent(string regionId, int step)
    {
        int region = GetRegionIndex(regionId);
        return RegionalLeadAccents[region][WrapIndex(step, 8)];
    }

    public static int GetRegionalLeadGateMask(string regionId) =>
        RegionalLeadGateMasks[GetRegionIndex(regionId)];

    public static float GetRegionalLeadDecay(string regionId) =>
        RegionalLeadDecay[GetRegionIndex(regionId)];

    public static bool IsSupportedMusicState(string state) =>
        state.ToLowerInvariant() is "menu" or "opening" or "cinematic" or
            "explore" or "dialogue" or "combat" or "boss" or "transformation" or "ending";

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

    public bool AudioResourcesReleased =>
        _musicPlayer is null && _ambiencePlayer is null &&
        _sfxPlayer is null && _dialoguePlayer is null &&
        _musicGenerator is null && _ambienceGenerator is null &&
        _sfxGenerator is null && _dialogueGenerator is null &&
        _musicPlayback is null && _ambiencePlayback is null &&
        _sfxPlayback is null && _dialoguePlayback is null &&
        _spatialPlayers.Count == 0 && _spatialCueStreams.Count == 0;

    private static void ReleaseGeneratorPlayer(ref AudioStreamPlayer? player)
    {
        AudioStreamPlayer? instance = player;
        player = null;
        if (instance is null || !GodotObject.IsInstanceValid(instance))
            return;

        instance.Stop();
        instance.Stream = null;
        Node? parent = instance.GetParent();
        if (parent is not null && parent.IsInsideTree())
            parent.RemoveChild(instance);
        if (GodotObject.IsInstanceValid(instance))
            instance.Free();
    }

    /// <summary>
    /// Stops and destroys every runtime audio player and native stream reference.
    /// Called after the final gameplay test and again as an application-exit fallback.
    /// </summary>
    public void ShutdownAudioResources()
    {
        // Drop playback handles before destroying their owning AudioStreamPlayers.
        _musicPlayback = null;
        _ambiencePlayback = null;
        _sfxPlayback = null;
        _dialoguePlayback = null;

        ReleaseGeneratorPlayer(ref _musicPlayer);
        ReleaseGeneratorPlayer(ref _ambiencePlayer);
        ReleaseGeneratorPlayer(ref _sfxPlayer);
        ReleaseGeneratorPlayer(ref _dialoguePlayer);

        _musicGenerator = null;
        _ambienceGenerator = null;
        _sfxGenerator = null;
        _dialogueGenerator = null;

        foreach (AudioStreamPlayer3D player in _spatialPlayers.ToArray())
        {
            if (!GodotObject.IsInstanceValid(player))
                continue;
            player.Stop();
            player.Stream = null;
            Node? parent = player.GetParent();
            if (parent is not null && parent.IsInsideTree())
                parent.RemoveChild(player);
            if (GodotObject.IsInstanceValid(player))
                player.Free();
        }
        _spatialPlayers.Clear();
        _spatialCueStreams.Clear();
        _initialized = false;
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

        // Ensure no player keeps a native stream/playback alive after application exit.
        ShutdownAudioResources();
        if (Instance == this)
            Instance = null!;
    }
}
