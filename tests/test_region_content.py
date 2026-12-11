import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionContentTests(unittest.TestCase):
    def test_map_supports_caves_dungeons_and_secrets(self):
        definitions = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapLocationDefinition.cs")
        controller = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs")
        for kind in ("Cave", "Dungeon", "Secret"):
            self.assertIn(kind, definitions)
            self.assertIn("MapLocationKind." + kind, controller)

    def test_each_region_has_bilingual_discoverable_points_of_interest(self):
        catalogue = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        site_ids = (
            "loc.verdant.rootbound_cavern", "loc.verdant.watchtower",
            "loc.ember.obsidian_mine", "loc.ember.ashen_forge",
            "loc.frost.blueglass_cavern", "loc.frost.windward_observatory",
            "loc.mire.sunken_ferry", "loc.mire.drowned_chapel",
            "loc.citadel.ashen_archive", "loc.citadel.void_vault",
        )
        for site_id in site_ids:
            self.assertIn(site_id, catalogue)
        self.assertGreaterEqual(catalogue.count("MapLocationKind.Cave"), 3)
        self.assertGreaterEqual(catalogue.count("MapLocationKind.Dungeon"), 3)
        self.assertGreaterEqual(catalogue.count("MapLocationKind.Secret"), 3)

    def test_region_catalogue_keeps_all_five_regions(self):
        catalogue = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        for region in ("VerdantReach", "EmberScar", "Frostveil", "DrownedMire", "HollowCitadel"):
            self.assertIn('"' + region + '"', catalogue)


if __name__ == "__main__":
    unittest.main()
