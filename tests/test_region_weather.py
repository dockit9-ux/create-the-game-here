import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalWeatherTests(unittest.TestCase):
    def test_atmosphere_controller_accepts_generated_weather_bindings(self):
        source = read("Assets/EchoesOfTheRift/Runtime/World/WorldAtmosphereController.cs")
        self.assertIn("ConfigureWeatherParticles(WeatherParticleBinding[] bindings)", source)
        self.assertIn("weatherParticles = bindings", source)
        self.assertIn("ApplyWeather(currentWeather)", source)

    def test_regional_scene_wires_a_particle_system_to_its_default_weather(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreateRegionalWeatherParticles(region)", builder)
        self.assertIn("atmosphere.ConfigureWeatherParticles(new[]", builder)
        self.assertIn("weather = region.DefaultWeather", builder)
        self.assertIn("particles = weatherParticles", builder)

    def test_ash_snow_and_rift_storm_have_distinct_particle_profiles(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        for weather in ("WorldWeather.VolcanicAsh", "WorldWeather.Snow",
                        "WorldWeather.Blizzard", "WorldWeather.RiftStorm"):
            self.assertIn(weather, builder)
        self.assertIn("ParticleSystemShapeType.Box", builder)
        self.assertIn("ParticleSystemSimulationSpace.World", builder)
        self.assertIn("main.playOnAwake = false", builder)


if __name__ == "__main__":
    unittest.main()
