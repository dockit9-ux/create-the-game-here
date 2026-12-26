from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


EXPECTED_MERCHANTS = (
    ("merchant.verdant.lina", "herbalist"),
    ("merchant.ember.tarek", "blacksmith"),
    ("merchant.frost.edda", "trader"),
    ("merchant.mire.nour", "herbalist"),
    ("merchant.citadel.khal", "blacksmith"),
)


def test_all_five_original_merchants_have_profession_specific_four_period_routines():
    catalog = read("godot/Scripts/World/MerchantRoutineCatalog.cs")
    for merchant_id, role_id in EXPECTED_MERCHANTS:
        assert f'new("{merchant_id}", "{role_id}"' in catalog
    for field in (
        "DawnOffsets", "DayOffsets", "EveningOffsets", "NightOffsets",
        "DawnAnimation", "DayAnimation", "EveningAnimation", "NightAnimation",
        '"Restock"', '"Present_Goods"', '"Trade"', '"Talk"', '"Idle"',
    ):
        assert field in catalog
    assert "Profiles.Length == 5" in catalog
    assert "RegionPopulationCatalog.AllMerchantIds" in catalog
    assert "spawnedIds.SetEquals(ByMerchantId.Keys)" in catalog


def test_merchant_routines_use_the_shared_world_clock_and_keep_each_route_inside_the_stall_radius():
    routine = read("godot/Scripts/World/AmbientMerchantRoutineBehaviour.cs")
    catalog = read("godot/Scripts/World/MerchantRoutineCatalog.cs")
    assert "AmbientVillagerWanderBehaviour.ResolveSchedulePeriod(hour)" in routine
    assert "WorldService.Instance.WorldTimeHours" in routine
    assert "GetRoute(_schedulePeriod)" in routine
    assert "new NavigationAgent3D" in routine
    assert "AvoidanceEnabled = true" in routine
    assert "VelocityComputed += OnNavigationVelocityComputed" in routine
    assert "NavigationServer3D.MapGetClosestPoint" in routine
    assert "GetNextPathPosition()" in routine
    assert "PathMaxDistance = 1.05f" in routine
    assert "Vector2(offset.X, offset.Z).Length() > 1.55f" in catalog
    assert "Reject any point that is" in routine


def test_merchant_ambient_animation_never_overrides_trading_crafting_or_pause_state():
    merchant = read("godot/Scripts/World/ShopkeeperInteractable.cs")
    routine = read("godot/Scripts/World/AmbientMerchantRoutineBehaviour.cs")
    assert "public bool IsAmbientRoutinePaused" in merchant
    assert "_talking || GetTree().Paused" in merchant
    assert "ShopService.Instance.IsOpen" in merchant
    assert "CraftingService.Instance.IsOpen" in merchant
    assert "SetAmbientRoutineAnimation(string requestedClip)" in merchant
    assert '_visual.HasClip("Walk")' in merchant
    assert "if (IsAmbientRoutinePaused" in merchant
    assert "if (_merchant.IsAmbientRoutinePaused)" in routine
    assert "_merchant.SetAmbientRoutineAnimation(clip)" in routine
    assert 'if (_talking && !ShopService.Instance.IsOpen)' in merchant
    assert '_visual?.Play("Trade", restart: true)' in merchant


def test_region_population_requires_one_valid_ambient_routine_for_each_original_merchant():
    composer = read("godot/Scripts/World/RegionPopulationComposer.cs")
    assert "MerchantRoutineCatalog.TryGet(spec.MerchantId" in composer
    assert "Missing authored four-period merchant routine" in composer
    assert "new AmbientMerchantRoutineBehaviour" in composer
    assert "merchantRoutine.Configure(merchantRoutineProfile)" in composer
    assert "merchant.AddChild(merchantRoutine)" in composer


def test_runtime_acceptance_checks_all_five_merchant_routines_and_navigation_agents():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "MerchantRoutineCatalog.Validate" in runner
    assert "all_five_regional_merchants_have_valid_dawn_work_evening_and_night_routines" in runner
    assert "everyMerchantHasDailyRoutine" in runner
    assert "merchantRoutine.HasFourPeriodRoutes" in runner
    assert "merchantRoutine.HasNavigationAgent" in runner
    assert "merchantRoutine.UsesDynamicAvoidance" in runner
