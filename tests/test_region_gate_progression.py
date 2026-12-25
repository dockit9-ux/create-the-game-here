from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_four_regional_exits_use_the_existing_map_gate_markers_in_campaign_order():
    catalog = read("godot/Scripts/Core/RegionGateCatalog.cs")
    expected = (
        ('"verdant_reach"', '"loc.verdant.gate"', '"ember_scar"'),
        ('"ember_scar"', '"loc.ember.gate"', '"frostveil"'),
        ('"frostveil"', '"loc.frost.gate"', '"drowned_mire"'),
        ('"drowned_mire"', '"loc.mire.gate"', '"hollow_citadel"'),
    )
    for source, location, destination in expected:
        assert source in catalog
        assert location in catalog
        assert destination in catalog
    assert "GameCatalog.MapLocations" in catalog
    assert "MapLocationKind.LockedArea" in catalog
    assert "destinationIndex != sourceIndex + 1" in catalog
    assert "MeetsLevelRequirement" in catalog
    assert 'GameCatalog.Regions[^1].Id' in catalog


def test_world_builder_instantiates_physical_interactables_at_authored_gate_locations():
    builder = read("godot/Scripts/World/WorldBuilder.cs")
    assert "RegionGateCatalog.TryGetForRegion(_region.Id" in builder
    assert "location.Kind == MapLocationKind.LockedArea" in builder
    assert "Kind = WorldInteractable.InteractableKind.RegionGate" in builder
    assert "DestinationRegionId = gate.DestinationRegionId" in builder
    assert "ConfigureRegionGate(GameCatalog.GetRegion(gate.DestinationRegionId))" in builder
    assert "RegionGateInteractionShape" in builder
    assert "RegionGatePortalVisual" in builder


def test_region_entry_has_one_level_and_original_asset_readiness_contract():
    service = read("godot/Scripts/Systems/WorldService.cs")
    interactable = read("godot/Scripts/World/WorldInteractable.cs")
    assert "public bool CanEnterRegion(string regionId)" in service
    assert "RegionGateCatalog.MeetsLevelRequirement(id, GameState.Instance.Level)" in service
    assert "HasOriginalEnvironment(id)" in service
    assert "if (!CanEnterRegion(id))" in service
    assert "WorldService.Instance.CanEnterRegion(region.Id)" in interactable
    assert "WorldService.Instance.EnterRegion(region.Id)" in interactable
    assert "RegionTransitionInProgress" in interactable


def test_region_map_can_preview_undiscovered_areas_without_revealing_their_markers():
    hud = read("godot/Scripts/UI/GameplayHud.cs")
    assert "Disabled = !originalAvailable" in hud
    assert "if (!WorldService.Instance.DiscoveredRegions.Contains(_selectedMapRegionId)" in hud
    assert "This region is not discovered yet" in hud
    assert "GameCatalog.MapLocations" in hud
    assert "WorldService.Instance.DiscoveredLocations.Contains(item.Id)" in hud
    assert "WorldService.Instance.FastTravel(selected)" in hud


def test_portal_visuals_use_mobile_safe_shader_and_real_collision_frame_geometry():
    visual = read("godot/Scripts/World/RegionGatePortalVisual.cs")
    shader = read("godot/shaders/eotr_region_portal_mobile.gdshader")
    assert 'res://shaders/eotr_region_portal_mobile.gdshader' in visual
    assert "Portal_LeftPillar" in visual
    assert "Portal_RightPillar" in visual
    assert "Portal_UpperLintel" in visual
    assert "Portal_RiftMembrane" in visual
    assert "Portal_OrbitingEnergyRing" in visual
    assert "LightEnergy = .68f" in visual
    assert "render_mode unshaded, cull_disabled, blend_add, depth_draw_never" in shader
    assert "TIME" in shader
    assert "SCREEN_TEXTURE" not in shader
    assert "DEPTH_TEXTURE" not in shader


def test_runtime_suite_checks_four_exits_and_all_level_threshold_boundaries():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "RegionGateCatalog.Validate" in runner
    assert 'RegionGateCatalog.MeetsLevelRequirement("ember_scar", 2)' in runner
    assert 'RegionGateCatalog.MeetsLevelRequirement("frostveil", 6)' in runner
    assert 'RegionGateCatalog.MeetsLevelRequirement("drowned_mire", 9)' in runner
    assert 'RegionGateCatalog.MeetsLevelRequirement("hollow_citadel", 12)' in runner
    assert "four_authored_region_portals_require_prior_boss_victory_completed_main_quest_story_choice_and_destination_level" in runner

def test_runtime_suite_builds_and_validates_all_four_mobile_portal_visuals():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "TestRegionalGatePortalVisuals()" in runner
    assert "four_regional_gates_build_distinct_mobile_rift_membranes_stone_frames_energy_rings_and_glow_lights" in runner
    for required in (
        "Portal_LeftPillar",
        "Portal_RightPillar",
        "Portal_UpperLintel",
        "Portal_OuterEnergyRing",
        "Portal_OrbitingEnergyRing",
        "Portal_RiftMembrane",
        "Portal_RiftGlow",
    ):
        assert required in runner
    assert "auraColors.Count == destinationRegions.Length" in runner
    assert "portal.Free()" in runner

def test_regional_gates_require_previous_boss_defeat_and_recorded_main_story_decision():
    gates = read("godot/Scripts/Core/RegionGateCatalog.cs")
    world_service = read("godot/Scripts/Systems/WorldService.cs")
    interactable = read("godot/Scripts/World/WorldInteractable.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    for required_boss, required_choice in (
        ("boss.verdant_guardian", "choice.verdant.root_memory"),
        ("boss.ember_tyrant", "choice.ember.kiln_future"),
        ("boss.frost_warden", "choice.frost.watcher_record"),
        ("boss.mire_oracle", "choice.mire.last_lantern"),
    ):
        assert required_boss in gates
        assert required_choice in gates
    assert "MeetsCampaignRequirement(" in gates
    assert "completedBossIds.Contains(gate.RequiredBossId)" in gates
    assert "completedQuestIds.Contains(choice.UnlockQuestId)" in gates
    assert "recordedChoices.TryGetValue(gate.RequiredChoiceId" in gates
    assert "NarrativeChoiceCatalog.TryResolveOption(" in gates
    assert "RegionGateCatalog.MeetsCampaignRequirement(" in world_service
    assert "DiscoveredRegions.Contains(id)" in world_service
    assert "Defeat {bossName} first" in interactable
    assert "CompletedQuests.Contains(choice.UnlockQuestId)" in interactable
    assert "Complete the main quest first: {questName}" in interactable
    assert "أكمل المهمة الرئيسية أولاً:" in interactable
    assert "Speak with the regional guide and decide: {choiceName}" in interactable
    assert "missingBossStaysLocked" in runner
    assert "missingDecisionStaysLocked" in runner
    assert "missingMainQuestStaysLocked" in runner
    assert "allThreeChapterRequirementsUnlock" in runner
    assert "missingMainQuestStaysLocked" in runner
    assert "allThreeChapterRequirementsUnlock" in runner

def test_runtime_campaign_walkthrough_opens_each_chapter_only_after_boss_and_decision_then_restores_snapshots():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    start = runner.index("private bool TestEndToEndCampaignChapterProgression()")
    end = runner.index("private static bool TestCampaignChoiceRoutes()", start)
    method = runner[start:end]
    assert "WorldSnapshot originalWorld = world.Capture()" in method
    assert "QuestSnapshot originalQuests = quests.Capture()" in method
    assert "PlayerSnapshot originalPlayer = state.Capture()" in method
    assert "world.CanEnterRegion(\"verdant_reach\")" in method
    assert "foreach (RegionGateDefinition gate in RegionGateCatalog.Gates)" in method
    assert "lockedBeforeBoss" in method
    assert "lockedBeforeDecision" in method
    assert "quests.NotifyStoryChoiceRecorded(choice.Id, choice.First.Id)" in method
    assert "openedAfterBothRequirements" in method
    assert 'choice.Id == "choice.citadel.erased_names"' in method
    assert "ending.Route == CampaignEndingRoute.Restoration" in method
    assert "recap.Count == 5" in method
    assert "quests.Restore(originalQuests)" in method
    assert "world.Restore(originalWorld)" in method
    assert "state.Restore(originalPlayer)" in method
    assert 'TestEndToEndCampaignChapterProgression()' in runner
