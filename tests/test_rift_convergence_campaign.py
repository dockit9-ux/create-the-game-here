from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GODOT = ROOT / "godot"


def read(relative: str) -> str:
    return (GODOT / relative).read_text(encoding="utf-8")


def test_final_convergence_is_a_real_seventh_campaign_step_and_has_a_save_backed_end_state():
    campaign = read("Scripts/Core/QuestCampaignCatalog.cs")
    game = read("Scripts/Core/GameCatalog.cs")
    persistent = read("Scripts/Systems/WorldPersistentState.cs")
    assert '"quest.campaign.rift_convergence"' in campaign
    assert '"quest.campaign.final_resonance"' in campaign
    assert '"world.rift_convergence.completed"' in game
    assert "RiftConvergenceCompleted" in persistent
    assert "MarkRiftConvergenceCompleted" in persistent
    assert "RiftConvergenceCompleted = RiftConvergenceCompleted" in persistent


def test_final_gate_spawns_three_original_enemy_waves_and_empowered_rift_sovereign():
    director = read("Scripts/World/RiftConvergenceDirector.cs")
    interactable = read("Scripts/World/WorldInteractable.cs")
    builder = read("Scripts/World/WorldBuilder.cs")
    boss = read("Scripts/Actors/BossCharacter.cs")
    assert "FinalWaves.Length == 3" in director
    assert "wave.Length != 3" in director
    assert "ActorSceneCatalog.HasEnemy(archetype)" in director
    assert "IsFinalConvergenceBoss = true" in director
    assert "BossHealthMultiplier = 2.4f" in director
    assert "BossDamageMultiplier = 1.38f" in director
    assert "TryBeginFinalConvergence" in interactable
    assert 'if (_region.Id == "hollow_citadel")' in builder
    assert "IsFinalConvergenceBoss" in boss


def test_final_boss_victory_records_quest_progress_and_shows_localized_epilogue():
    director = read("Scripts/World/RiftConvergenceDirector.cs")
    ending = read("Scripts/UI/RiftConvergenceEnding.cs")
    hud = read("Scripts/UI/GameplayHud.cs")
    assert 'AddProgressBySignal("world.rift_convergence.started")' in director
    assert 'AddProgressBySignal("world.rift_convergence.completed")' in director
    assert "new RiftConvergenceEnding" in director
    assert "Continue Exploring" in ending
    assert "تابع استكشاف العالم" in ending
    assert "rift_convergence_directors" in hud
