from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[1]


def read(relative: str) -> str:
    return (ROOT / relative).read_text(encoding="utf-8")


class GodotArabicFontTests(unittest.TestCase):
    def test_redistributable_arabic_font_and_license_are_bundled(self):
        font = ROOT / "godot/assets/fonts/NotoSansArabic-Variable.ttf"
        license_file = ROOT / "godot/assets/fonts/OFL.txt"
        self.assertTrue(font.is_file())
        self.assertGreater(font.stat().st_size, 500_000)
        self.assertTrue(license_file.is_file())
        license_text = license_file.read_text(encoding="utf-8")
        self.assertIn("SIL OPEN FONT LICENSE Version 1.1", license_text)

    def test_editor_theme_uses_the_bundled_arabic_and_latin_font(self):
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        self.assertIn("res://assets/fonts/NotoSansArabic-Variable.ttf", plugin)
        self.assertIn("ResourceLoader.Load<FontFile>(ArabicFontPath)", plugin)
        self.assertIn("DefaultFont = arabicFont", plugin)

    def test_runtime_acceptance_loads_the_generated_theme_with_the_same_font(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("ResourceLoader.Load<FontFile>", runner)
        self.assertIn("ResourceLoader.Load<Theme>", runner)
        self.assertIn("themeFont.ResourcePath == arabicUiFont.ResourcePath", runner)
        self.assertIn("licensed_noto_sans_arabic_font_is_imported_and_assigned_to_the_premium_mobile_theme", runner)

    def test_runtime_switches_nested_control_direction_for_arabic_and_english(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        locale = read("godot/Scripts/Core/LocaleService.cs")
        self.assertIn("TestArabicRtlAndEnglishLtrLayout()", runner)
        self.assertIn("Control.LayoutDirectionEnum.Rtl", runner)
        self.assertIn("Control.LayoutDirectionEnum.Ltr", runner)
        self.assertIn('locale.SetLanguage("ar")', runner)
        self.assertIn('locale.SetLanguage("en")', runner)
        self.assertIn('locale.Text("game_title") == "أصداء الصدع"', runner)
        self.assertIn('locale.Text("game_title") == "ECHOES OF THE RIFT"', runner)
        self.assertIn("locale.ApplyDirection(root)", runner)
        self.assertIn("foreach (Node child in control.GetChildren())", locale)

    def test_device_shaping_is_not_misreported_as_complete(self):
        acceptance = read("Documentation/ANDROID_ARABIC_FONT_ACCEPTANCE.md")
        self.assertIn("Realme X2 Pro", acceptance)
        self.assertIn("release gate remains open", acceptance)
        self.assertIn("not proof of correct", acceptance)


if __name__ == "__main__":
    unittest.main()
