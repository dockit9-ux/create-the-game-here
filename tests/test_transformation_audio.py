from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_each_transformation_and_reveal_has_its_own_original_audio_cue():
    audio = read("godot/Scripts/Systems/AudioManager.cs")
    cue_ids = (
        "rift_awakening",
        "wildheart",
        "astral",
        "sovereign",
    )
    for suffix in cue_ids:
        assert f'"transform_{suffix}"' in audio
        assert f'"transform_reveal_{suffix}"' in audio
        assert f'_cueSamples["transform_{suffix}"]' in audio
        assert f'_cueSamples["transform_reveal_{suffix}"]' in audio


def test_audio_manager_resolves_form_cues_and_player_plays_them_at_both_beats():
    audio = read("godot/Scripts/Systems/AudioManager.cs")
    player = read("godot/Scripts/Actors/PlayerCharacter.cs")
    assert "ResolveTransformationCueId" in audio
    assert "PlayTransformationCue(string formId, bool reveal)" in audio
    assert "BeginTransformationCinematic(string formId" in audio
    assert "BeginTransformationCinematic(target, 6f)" in player
    assert "PlayTransformationCue(target, reveal: true)" in player


def test_runtime_test_runner_accepts_all_eight_transformation_cues():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "transformationCueLibraryValid" in runner
    assert "all_four_transformations_have_distinct_original_start_and_reveal_sound_cues" in runner
    assert "transformationScriptsValid" in runner
    assert "all_four_transformations_have_valid_timed_arabic_and_english_cinematic_dialogue" in runner
