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
    assert "GetFinalWavesForRoute" in director
    assert "waves.Length != 3" in director
    assert "ActorSceneCatalog.HasEnemy(archetype)" in director
    assert "IsFinalConvergenceBoss = true" in director
    assert "GetBossChallengeProfile" in director
    assert '"restoration" => new FinalBossChallengeProfile(2.12f, 1.24f)' in director
    assert '"containment" => new FinalBossChallengeProfile(2.72f, 1.52f)' in director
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


def test_five_regional_choices_drive_distinct_finale_enemy_rosters_and_epilogues():
    consequences = read("Scripts/Core/CampaignConsequenceCatalog.cs")
    director = read("Scripts/World/RiftConvergenceDirector.cs")
    ending = read("Scripts/UI/RiftConvergenceEnding.cs")
    assert "RequiredDecisionCount = 5" in consequences
    assert 'route = !complete' in consequences
    assert '"restoration"' in consequences
    assert '"containment"' in consequences
    assert "RestorationDecisions" in consequences
    assert "FinalWaveRoutes" in director
    assert '["restoration"]' in director
    assert '["balance"]' in director
    assert '["containment"]' in director
    assert "ending.Configure(_consequenceOutcome)" in director
    assert "CampaignConsequenceCatalog.GetEndingBody" in ending
    assert "CampaignConsequenceCatalog.GetDecisionSummary" in ending
