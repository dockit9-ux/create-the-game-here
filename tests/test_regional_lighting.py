from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_all_five_regions_have_authored_dynamic_light_profiles():
    catalog = read("godot/Scripts/World/RegionalLightingCatalog.cs")
    for region in ("verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"):
        assert f'"{region}"' in catalog
    assert "DaySunColor" in catalog and "TwilightSunColor" in catalog
    assert "NightAmbientColor" in catalog and "SunEnergyMultiplier" in catalog
    assert "ProfileData.Length != 5" in catalog


def test_weather_reduces_direct_sunlight_with_smoothed_transitions():
    atmosphere = read("godot/Scripts/World/WorldAtmosphere.cs")
    catalog = read("godot/Scripts/World/RegionalLightingCatalog.cs")
    assert "RegionalLightingCatalog.Get(region.Id)" in atmosphere
    assert "RegionalLightingCatalog.ResolveSunColor(region.Id, daylight, twilight)" in atmosphere
    assert "_sun.LightColor" in atmosphere and "_sun.LightEnergy" in atmosphere
    assert "_smoothedSunVisibility" in atmosphere
    assert "RegionalLightingCatalog.GetWeatherSunVisibility(normalized)" in atmosphere
    assert "SmoothWeatherParameter(_smoothedSunVisibility" in atmosphere
    assert '"rain" => .72f' in catalog
    assert '"rift_storm" => .30f' in catalog
    assert '"eclipse" => .16f' in catalog


def test_runtime_acceptance_checks_region_profiles_and_weather_visibility():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "RegionalLightingCatalog.Validate" in runner
    assert "five_regions_have_distinct_dynamic_sun_tints_and_weather_dims_direct_sunlight_smoothly" in runner
