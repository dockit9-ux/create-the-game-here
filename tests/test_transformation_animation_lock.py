from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_transformation_entry_clips_are_held_by_the_cinematic_owner_not_the_animation_length():
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")

    assert "public static bool IsHeldActionState(string actionName)" in driver
    assert 'actionName.StartsWith("Cinematic_Transform_", StringComparison.OrdinalIgnoreCase)' in driver
    assert "!IsHeldActionState(_lockedState)" in driver
    assert "!IsHeldActionState(_upperLockedState)" in driver

    for clip in (
        "Cinematic_Transform_RiftAwakening",
        "Cinematic_Transform_WildheartAscension",
        "Cinematic_Transform_AstralAscendant",
        "Cinematic_Transform_RiftSovereign",
    ):
        assert clip in runner

    assert "everyTransformationEntryIsHeldByTheCinematic" in runner
    assert "transformationLockSurvivesImportedClipEnd" in runner
    assert "fullEntryClipLength + .08f" in runner
    assert "transformationLockSurvivesImportedClipEnd &&" in runner

    player = read("godot/Scripts/Actors/PlayerCharacter.cs")
    director = read("godot/Scripts/Actors/TransformationCinematicDirector.cs")
    assert "profile.ExitClip" in player
    assert "LastTransformationExitClipPlayed" in player
    assert "LastTransformationExitClipPlayed" in runner
    assert "beginExit: () =>" in player
    assert "float exitDurationSeconds = .78f" in director
    assert "The original imported exit animation begins while the camera returns" in director
    assert "_timeline.TweenCallback(Callable.From(() => _onExit?.Invoke()))" in director
    assert "_onExit = null;" in director
