from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_all_four_transformations_have_distinct_bilingual_three_line_scripts():
    source = read("godot/Scripts/Core/TransformationDialogueCatalog.cs")
    expected = (
        "rift_awakening",
        "wildheart_ascension",
        "astral_ascendant",
        "rift_sovereign",
    )
    for form_id in expected:
        assert f'["{form_id}"]' in source
    assert source.count('new(0.') >= 4
    assert "SpeakerArabic" in source and "SpeakerEnglish" in source
    assert "TextArabic" in source and "TextEnglish" in source
    assert "lines.Length != 3" in source
    assert "line.StartSeconds <= lines[index - 1].StartSeconds" in source


def test_transformation_cinematic_schedules_and_localizes_subtitles():
    source = read("godot/Scripts/Actors/TransformationCinematicDirector.cs")
    assert "BuildSubtitlePresentation(profile);" in source
    assert "PlaySubtitleSequence(profile);" in source
    assert "TransformationDialogueCatalog.GetLines(profile.FormId)" in source
    assert "LocaleService.Instance.LanguageChanged += OnSubtitleLanguageChanged" in source
    assert "bool english = !LocaleService.Instance.IsRtl" in source
    assert "LocaleService.Instance.ApplyDirection(_subtitlePanel)" in source


def test_subtitle_overlay_is_cleaned_on_completion_and_skip():
    source = read("godot/Scripts/Actors/TransformationCinematicDirector.cs")
    complete = source.split("private void Complete()", 1)[1].split(
        "private void CancelAndRestore()", 1
    )[0]
    cancel = source.split("private void CancelAndRestore()", 1)[1].split(
        "private void RestoreCamera()", 1
    )[0]
    cleanup = source.split("private void ClearSubtitleOverlay", 1)[1].split(
        "private void RunCameraAndEnergyChoreography", 1
    )[0]
    assert "ClearSubtitleOverlay();" in complete
    assert "ClearSubtitleOverlay();" in cancel
    assert "_subtitleTimeline.Kill()" in cleanup
    assert "LanguageChanged -= OnSubtitleLanguageChanged" in cleanup
    assert "_subtitleLayer.QueueFree()" in cleanup

def test_transformation_subtitle_beats_drive_form_specific_facial_performance_without_replacing_body_cinematics():
    director = read("godot/Scripts/Actors/TransformationCinematicDirector.cs")
    player = read("godot/Scripts/Actors/PlayerCharacter.cs")
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    assert "ResolveSubtitleFacialExpression(profile.FormId, lineIndex)" in director
    assert "SetSubtitleLine(line, facialExpression)" in director
    assert '("rift_awakening", 0) => "Facial_Surprise"' in director
    assert '("wildheart_ascension", 1) => "Facial_Surprise"' in director
    assert '("astral_ascendant", 0) => "Facial_Surprise"' in director
    assert '("rift_sovereign", 1) => "Facial_Anger"' in director
    assert "ApplyCinematicFacialExpression(expression)" in player
    assert "It is deliberately independent of the AnimationTree action lock" in driver
