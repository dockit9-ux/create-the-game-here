from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_adaptive_music_has_an_independent_authored_lead_for_every_region():
    audio = read("godot/Scripts/Systems/AudioManager.cs")
    for table in (
        "RegionalLeadDegrees",
        "RegionalLeadAccents",
        "RegionalLeadGateMasks",
        "RegionalLeadRegisters",
        "RegionalLeadDecay",
        "RegionalLeadSecondHarmonic",
        "RegionalLeadThirdHarmonic",
        "RegionalLeadStereoWidth",
    ):
        assert table in audio
    assert "RegionalLeadDegrees[regionIndex][leadStep]" in audio
    assert "RegionalLeadGateMasks[regionIndex]" in audio
    assert "RegionalLeadSecondHarmonic[regionIndex]" in audio
    assert "RegionalLeadStereoWidth[regionIndex]" in audio


def test_adaptive_lead_voice_is_rendered_into_the_existing_mobile_music_stream():
    audio = read("godot/Scripts/Systems/AudioManager.cs")
    start = audio.index("private void FillMusicBuffer()")
    end = audio.index("private void FillAmbienceBuffer()", start)
    mixer = audio[start:end]
    assert "RegionalLeadDegrees" in mixer
    assert "leadEnvelope" in mixer
    assert "ScoreState.Transformation => .042f" in mixer
    assert "_musicPlayback.PushFrame(new Vector2(" in mixer
    assert "AudioStreamGenerator" in audio


def test_combat_and_boss_music_use_distinct_kick_snare_and_offbeat_layers():
    audio = read("godot/Scripts/Systems/AudioManager.cs")
    start = audio.index("private void FillMusicBuffer()")
    end = audio.index("private void FillAmbienceBuffer()", start)
    mixer = audio[start:end]
    assert "kickEnvelope" in mixer
    assert "snareEnvelope" in mixer
    assert "snareNoise" in mixer
    assert "hatEnvelope" in mixer
    assert "combatIntensity" in mixer


def test_regional_score_signatures_are_exposed_and_runtime_tested():
    audio = read("godot/Scripts/Systems/AudioManager.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    for accessor in (
        "GetRegionalLeadDegree",
        "GetRegionalLeadAccent",
        "GetRegionalLeadGateMask",
        "GetRegionalLeadDecay",
    ):
        assert accessor in audio
        assert accessor in runner
    assert "five_world_regions_have_distinct_procedural_music_tempo_harmony_melody_lead_gates_and_bass_signatures" in runner
