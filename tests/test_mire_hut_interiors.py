import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class MireHutInteriorSourceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.generator = read("Tools/Blender/generate_aaa_region_expansions.py")

    def test_stilt_hut_generator_creates_real_door_and_window_gaps(self):
        self.assertIn("def add_stilt_hut_interior(", self.generator)
        for part in ("FrontWall_", "RearWall_", "DoorHeader",
                     "RearWindowSill", "OpenDoorLeaf", "WindowFrameTop"):
            self.assertIn(part, self.generator)
        self.assertIn("rear opening admits daylight", self.generator)
        self.assertIn("door is left ajar", self.generator)

    def test_hut_interiors_have_readable_furniture_and_lighting(self):
        for prop in ("WorkTableTop", "WorkTableLeg_", "BenchSeat",
                     "RearShelf", "SupplyChest", "HangingLantern",
                     "CeramicVessel_", "DryingHerb_", "WovenFloorMat"):
            self.assertIn(prop, self.generator)

    def test_six_village_huts_use_the_dressed_interior_builder(self):
        self.assertIn('props, f"MireHut_{index}", x, y, z + .175', self.generator)
        self.assertIn("3.2, 2.6, 1.925", self.generator)
        self.assertNotIn('primitive_cube(f"MireHut_Wall_{index}"', self.generator)
        self.assertNotIn('primitive_cube(f"MireHut_Door_{index}"', self.generator)

    def test_four_reedwater_huts_use_the_dressed_interior_builder(self):
        self.assertIn('props, f"Mire_ReedwaterLanding_Hut_{index}", x, y, z + .19', self.generator)
        self.assertIn("3.7, 3.0, 2.41", self.generator)
        self.assertNotIn('primitive_cube(\n            f"Mire_ReedwaterLanding_Hut_{index}"', self.generator)

    def test_existing_additive_export_and_source_preservation_contract_is_retained(self):
        self.assertIn("Never remove or rebuild existing collections", self.generator)
        self.assertIn("source_master_was_modified\":False", self.generator)
        self.assertIn("if len(spatial_chunks) != 64:", self.generator)
        self.assertIn("if len(records) != 80:", self.generator)


if __name__ == "__main__":
    unittest.main()
