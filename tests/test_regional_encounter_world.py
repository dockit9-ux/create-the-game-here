from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GODOT = ROOT / "godot"


def read(relative: str) -> str:
    return (GODOT / relative).read_text(encoding="utf-8")


def test_regional_encounter_catalog_expands_all_five_regions_with_original_squads():
    catalog = read("Scripts/World/RegionalEncounterCatalog.cs")
    assert catalog.count('new("encounter.') == 15
    for region in (
        "verdant_reach",
        "ember_scar",
        "frostveil",
        "drowned_mire",
        "hollow_citadel",
    ):
        assert catalog.count(f'"{region}"') >= 3
    assert "ActorSceneCatalog.HasEnemy(archetype)" in catalog
    assert "EnemyArchetypes.Length != 3" in catalog


def test_encounter_director_is_attached_to_real_regions_and_uses_original_actor_visuals():
    director = read("Scripts/World/RegionalEncounterDirector.cs")
    builder = read("Scripts/World/WorldBuilder.cs")
    assert "PlayerTargetResolver.Resolve(GetTree())" in director
    assert "ActivationRadius = 22f" in director
    assert "MaxConcurrentEncounterActors = 3" in director
    assert 'res://scenes/actors/enemy.tscn' in director
    assert "HasOriginalActorVisual" in director
    assert "ResolveGroundPosition" in director
    assert "IsCommittedRegion()" in director
    assert "ConfigureRegion(_region.Id)" in builder
    assert "new RegionalEncounterDirector" in builder
    assert "Procedural" not in director
    assert "PrimitiveMesh" not in director


def test_encounter_completion_is_saved_and_contributes_to_quest_signal_history():
    state = read("Scripts/Systems/WorldPersistentState.cs")
    service = read("Scripts/Systems/WorldService.cs")
    director = read("Scripts/World/RegionalEncounterDirector.cs")
    assert "ClearedEncounterIds" in state
    assert "MarkEncounterCleared" in state
    assert "IsEncounterCleared" in state
    assert "ClearedEncounterIds = ClearedEncounterIds.ToArray()" in state
    assert "snapshot.ClearedEncounterIds ?? []" in state
    assert "RecordEncounterCleared(_regionId, encounter.Id)" in director
    assert "world.encounter_cleared.region." in service
    assert "world.encounter_cleared.id." in service
