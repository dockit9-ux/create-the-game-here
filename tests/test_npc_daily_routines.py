from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GODOT = ROOT / "godot"


def read(relative: str) -> str:
    return (GODOT / relative).read_text(encoding="utf-8")


def test_all_spawned_npcs_have_authored_daily_schedule_profiles():
    catalog = read("Scripts/World/NpcDailyScheduleCatalog.cs")
    assert catalog.count('["npc.') == 13
    for region in (
        "verdant_reach",
        "ember_scar",
        "frostveil",
        "drowned_mire",
        "hollow_citadel",
    ):
        assert region in catalog or region in read("Scripts/World/RegionPopulationCatalog.cs")
    assert "NpcDailyPhase.Rest" in catalog
    assert "NpcDailyPhase.Morning" in catalog
    assert "NpcDailyPhase.Work" in catalog
    assert "NpcDailyPhase.Social" in catalog
    assert "IsCompleteForSpawnedPopulation" in catalog


def test_daily_routines_are_attached_to_real_npc_dialogue_actors():
    composer = read("Scripts/World/RegionPopulationComposer.cs")
    routine = read("Scripts/World/NpcDailyRoutineController.cs")
    dialogue = read("Scripts/World/NpcDialogueController.cs")
    assert "new NpcDailyRoutineController" in composer
    assert "dailyRoutine.Configure(spec.NpcId, region.Id)" in composer
    assert "NpcDialogueController" in routine
    assert "IsDialogueActive" in routine
    assert "WorldService.Instance.WorldTimeHours" in routine
    assert "IsActiveRegion()" in routine
    assert "MoveToward" in routine
    assert "SetAmbientAnimation(\"Walk\")" in routine
    assert "SetAmbientAnimation(\"Idle\")" in routine
    assert "SetAmbientAnimation(string clip)" in dialogue


def test_npc_routines_are_local_bounded_and_pause_safe():
    routine = read("Scripts/World/NpcDailyRoutineController.cs")
    catalog = read("Scripts/World/NpcDailyScheduleCatalog.cs")
    assert "GetTree().Paused" in routine
    assert "PauseAfterArrival" in catalog
    assert "safeDelta = Math.Clamp" in routine
    assert "ResolveGroundPosition" in routine
    assert "AnimationTree" not in routine
