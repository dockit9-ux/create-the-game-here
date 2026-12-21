from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_each_live_quest_giver_has_a_unique_role_specific_four_period_profile():
    catalog = read("godot/Scripts/World/NpcRoutineCatalog.cs")
    expected_ids = (
        "npc.mira", "npc.rami", "npc.sahar", "npc.nabil",
        "npc.ember.marek", "npc.ember.baran",
        "npc.frost.eira", "npc.frost.helia",
        "npc.mire.salim", "npc.mire.sada",
        "npc.citadel.veyra", "npc.citadel.orin",
        "npc.verdant.alen",
    )
    for npc_id in expected_ids:
        assert f'"{npc_id}"' in catalog
    assert "Profiles.Length != GameCatalog.NpcById.Count" in catalog
    assert "spawnedIds.SetEquals(ByNpcId.Keys)" in catalog
    assert "DawnOffsets" in catalog
    assert "DayOffsets" in catalog
    assert "EveningOffsets" in catalog
    assert "NightOffsets" in catalog
    assert 'Profiles.Length == 13' in catalog


def test_shared_world_clock_selects_dawn_work_evening_and_night_periods():
    routine = read("godot/Scripts/World/AmbientVillagerWanderBehaviour.cs")
    assert "ResolveSchedulePeriod(float worldHour)" in routine
    assert "hour >= 20f || hour < 5f" in routine
    assert "hour >= 5f && hour < 8f" in routine
    assert "hour >= 17f" in routine
    assert "WorldService.Instance.WorldTimeHours" in routine
    assert "NpcRoutinePeriod.Dawn when HasDawnRoute" in routine
    assert "NpcRoutinePeriod.Evening when HasEveningRoute" in routine
    assert "NpcRoutinePeriod.Night when HasNightRoute" in routine


def test_live_region_population_fails_closed_when_an_npc_lacks_an_authored_schedule():
    composer = read("godot/Scripts/World/RegionPopulationComposer.cs")
    assert "NpcRoutineCatalog.TryGet(spec.NpcId" in composer
    assert "Missing authored four-period routine" in composer
    assert "WorldRoute(routineProfile.DawnOffsets)" in composer
    assert "WorldRoute(routineProfile.DayOffsets)" in composer
    assert "WorldRoute(routineProfile.EveningOffsets)" in composer
    assert "WorldRoute(routineProfile.NightOffsets)" in composer


def test_runtime_acceptance_checks_all_thirteen_profiles_and_schedule_boundaries():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "NpcRoutineCatalog.Validate" in runner
    assert "all_thirteen_npcs_have_unique_role_based_dawn_work_evening_and_night_routes" in runner
    assert "ResolveSchedulePeriod(4.99f)" in runner
    assert "ResolveSchedulePeriod(5f)" in runner
    assert "ResolveSchedulePeriod(17f)" in runner
    assert "ResolveSchedulePeriod(20f)" in runner



def test_npc_routines_follow_region_navigation_mesh_and_use_dynamic_avoidance():
    routine = read("godot/Scripts/World/AmbientVillagerWanderBehaviour.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "new NavigationAgent3D" in routine
    assert "AvoidanceEnabled = true" in routine
    assert "VelocityComputed += OnNavigationVelocityComputed" in routine
    assert "NavigationServer3D.MapGetClosestPoint" in routine
    assert "GetNextPathPosition()" in routine
    assert "MapGetIterationId(map) == 0" in routine
    assert "OnNavigationVelocityComputed(Vector3 safeVelocity)" in routine
    assert "Fail closed rather than walking through walls" in routine
    assert "NavigationAgentAcceptance" in runner
    assert "navigationAgentPathValid" in runner



def test_npc_profession_animations_use_authored_fbx_work_talk_and_interact_clips():
    catalog = read("godot/Scripts/World/NpcRoutineCatalog.cs")
    behaviour = read("godot/Scripts/World/AmbientVillagerWanderBehaviour.cs")
    dialogue = read("godot/Scripts/World/NpcDialogueController.cs")
    actor_visual = read("godot/Scripts/Actors/OriginalActorVisual.cs")
    blender = read("Tools/Blender/generate_actor_expansions.py")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "GetAmbientAnimation(NpcRoutineProfile profile, NpcRoutinePeriod period)" in catalog
    assert '"Work"' in catalog and '"Interact"' in catalog and '"Talk"' in catalog
    assert "NpcRoutineCatalog.GetAmbientAnimation(_routineProfile, _schedulePeriod)" in behaviour
    assert "SetAmbientRoutineAnimation(string requestedClip)" in dialogue
    assert "if (IsDialogueActive" in dialogue
    assert "_actorVisual.HasClip(clip)" in dialogue
    assert 'art.add_action(rig, "Work"' in blender
    assert 'art.add_action(rig, "Talk"' in blender
    assert 'art.add_action(rig, "Interact"' in blender
    assert "CanonicalClipName" in actor_visual
    assert "npc_profession_animations_switch_between_work_interact_talk_and_night_idle" in runner
