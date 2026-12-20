from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GODOT = ROOT / "godot"


def read(relative: str) -> str:
    return (GODOT / relative).read_text(encoding="utf-8")


def test_fifteen_regional_crises_cover_all_five_regions_with_three_three_enemy_waves():
    catalog = read("Scripts/World/RegionalCrisisCatalog.cs")
    assert catalog.count('new("crisis.') == 15
    assert "crisis.Waves.Count != 3" in catalog
    assert "wave.Length != 3" in catalog
    assert "ActorSceneCatalog.HasEnemy(enemyId)" in catalog
    for region in (
        "verdant_reach",
        "ember_scar",
        "frostveil",
        "drowned_mire",
        "hollow_citadel",
    ):
        assert catalog.count(f'"{region}"') >= 3


def test_crisis_director_streams_original_actors_and_rewards_only_after_all_waves():
    director = read("Scripts/World/RegionalCrisisDirector.cs")
    builder = read("Scripts/World/WorldBuilder.cs")
    assert "ActivationRadius = 6.5f" in director
    assert "InterWaveDelaySeconds" in director
    assert "SpawnWave(_active.WaveIndex)" in director
    assert "enemy.HasOriginalActorVisual" in director
    assert "CompleteCrisis()" in director
    assert "MarkRegionalCrisisCompleted" in director
    assert "ProgressionService.Instance.AddExperience" in director
    assert "InventoryService.Instance.AddCurrency" in director
    assert "new RegionalCrisisDirector" in builder
    assert "ConfigureRegion(_region.Id)" in builder


def test_regional_crisis_progress_is_persisted_and_exposed_in_the_gameplay_hud():
    state = read("Scripts/Systems/WorldPersistentState.cs")
    hud = read("Scripts/UI/GameplayHud.cs")
    service = read("Scripts/Systems/WorldService.cs")
    assert "CompletedRegionalCrisisIds" in state
    assert "IsRegionalCrisisCompleted" in state
    assert "MarkRegionalCrisisCompleted" in state
    assert "world.regional_crisis.completed.region." in service
    assert "GetHudObjective(english)" in hud
