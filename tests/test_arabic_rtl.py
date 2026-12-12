import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def extract_gui_calls(source: str):
    """Return complete GUI.Label/GUI.Button calls, respecting nested parentheses and strings."""
    for match in re.finditer(r"GUI\.(?:Label|Button)\(", source):
        opening = match.end() - 1
        depth = 0
        in_string = False
        in_char = False
        escaped = False
        index = opening
        while index < len(source):
            char = source[index]
            if in_string or in_char:
                if escaped:
                    escaped = False
                elif char == "\\":
                    escaped = True
                elif in_string and char == '"':
                    in_string = False
                elif in_char and char == "'":
                    in_char = False
            else:
                if char == '"':
                    in_string = True
                elif char == "'":
                    in_char = True
                elif char == "(":
                    depth += 1
                elif char == ")":
                    depth -= 1
                    if depth == 0:
                        yield source[match.start():index + 1]
                        break
            index += 1


class ArabicRtlLocalizationTests(unittest.TestCase):
    def test_rtl_tmpro_is_pinned_to_the_unity_6_release(self):
        manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
        dependency = manifest["dependencies"]["com.nosuchstudio.rtltmpro"]
        self.assertIn("RTLTMPro.git?path=/UPMPackage#v4.0.0", dependency)

    def test_runtime_assembly_references_rtl_tmpro(self):
        asmdef = json.loads(
            (ROOT / "Assets/EchoesOfTheRift/Runtime/EchoesOfTheRift.Runtime.asmdef").read_text(
                encoding="utf-8"
            )
        )
        self.assertIn("RTLTMPro", asmdef["references"])

    def test_arabic_is_default_and_uses_real_shaping_bidi_and_number_preservation(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Localization/GameLocale.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("PlayerPrefs.GetInt(PreferenceKey, 0)", source)
        self.assertIn("RTLSupport.FixRTL(value, output", source)
        self.assertIn("output.Reverse()", source)
        self.assertIn("preserveNumbers: true", source)
        self.assertIn("MaximumCachedStrings", source)
        for unicode_range in ("\\u0600", "\\u0750", "\\u08A0", "\\uFB50", "\\uFE70"):
            self.assertIn(unicode_range, source)

    def test_language_switch_clears_formatted_cache(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Localization/GameLocale.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("DisplayCache.Clear()", source)
        self.assertIn("LanguageChanged?.Invoke(language)", source)

    def test_all_visible_imgui_labels_and_buttons_are_formatted(self):
        relative_paths = (
            "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/OpeningCinematicController.cs",
            "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs",
            "Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs",
            "Assets/EchoesOfTheRift/Runtime/Crafting/PlayerCraftingController.cs",
            "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs",
        )
        total_calls = 0
        for relative_path in relative_paths:
            source = (ROOT / relative_path).read_text(encoding="utf-8")
            calls = list(extract_gui_calls(source))
            self.assertTrue(calls, relative_path)
            for call in calls:
                self.assertIn("GameLocale.ForDisplay(", call, relative_path + ": " + call)
            total_calls += len(calls)
        self.assertGreaterEqual(total_calls, 50)

    def test_hud_labels_have_english_and_arabic_variants_and_rtl_bar_direction(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs").read_text(encoding="utf-8")
        self.assertIn('GameLocale.Text("الصحة  ", "Health  ")', source)
        self.assertIn('GameLocale.Text("الطاقة  ", "Energy  ")', source)
        self.assertIn('GameLocale.Text("التحمل  ", "Stamina  ")', source)
        self.assertIn("GameLocale.DirectionalX", source)
        self.assertIn("rect.xMax - fillWidth", source)

    def test_main_menu_and_settings_controls_mirror_for_arabic(self):
        menu = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs").read_text(encoding="utf-8")
        settings = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
        self.assertIn("safe.xMax - buttonWidth - 40f", menu)
        self.assertIn("visualSlot = GameLocale.IsRightToLeft", menu)
        self.assertIn("GameLocale.IsRightToLeft ? safe.x + 12f", settings)
        self.assertIn("GameLocale.IsRightToLeft ? panel.x + 18f", settings)
        self.assertIn("GameLocale.ApplyTextAlignment(rowStyle", settings)

    def test_map_shop_crafting_and_diagnostics_are_formatted_and_directional(self):
        mapping = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs").read_text(encoding="utf-8")
        shop = (ROOT / "Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs").read_text(encoding="utf-8")
        crafting = (ROOT / "Assets/EchoesOfTheRift/Runtime/Crafting/PlayerCraftingController.cs").read_text(encoding="utf-8")
        diagnostics = (ROOT / "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs").read_text(encoding="utf-8")
        self.assertIn("float screenWidth = Screen.width", mapping)
        self.assertIn("GameLocale.ApplyTextAlignment(bodyStyle", mapping)
        self.assertIn("GameLocale.IsRightToLeft ? 8f", mapping)
        self.assertIn("GameLocale.ApplyTextAlignment(detailStyle", shop)
        self.assertIn("GameLocale.IsRightToLeft ? 18f", shop)
        self.assertIn("GameLocale.ApplyTextAlignment(detailStyle", crafting)
        self.assertIn("GameLocale.IsRightToLeft ? 8f", crafting)
        self.assertIn("GameLocale.ApplyTextAlignment(detailStyle", diagnostics)
        self.assertIn("GameLocale.IsRightToLeft ? panel.x + 12f", diagnostics)

    def test_ability_and_transformation_names_are_bilingual_and_backfilled(self):
        ability = (ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/AbilityDefinition.cs").read_text(encoding="utf-8")
        form = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationDefinition.cs").read_text(encoding="utf-8")
        bootstrap = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
        caster = (ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/PlayerAbilityCaster.cs").read_text(encoding="utf-8")
        hud = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs").read_text(encoding="utf-8")
        for current in (ability, form):
            self.assertIn("displayNameEnglish", current)
            self.assertIn("DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish)", current)
            self.assertIn("SetEnglishName(string englishName)", current)
        for name in ("Rift Blast", "Earthbreaker", "Nova Burst", "Void Impact", "Spiral Core",
                     "Shadow Flash", "Astral Edge", "Celestial Spear", "Rift Awakening",
                     "Wildheart Ascension", "Astral Ascendant", "Rift Sovereign"):
            self.assertIn('"' + name + '"', bootstrap)
        self.assertIn("asset.SetEnglishName(englishName)", bootstrap)
        self.assertIn("secondaryAbility.DisplayName", caster)
        self.assertIn('ability.DisplayName + " • Projectile"', caster)
        self.assertIn("transformations.CurrentForm.DisplayName", hud)

    def test_all_five_world_regions_have_explicit_english_display_names(self):
        region = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldRegionDefinition.cs").read_text(encoding="utf-8")
        bootstrap = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
        self.assertIn("displayNameEnglish", region)
        self.assertIn("DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish)", region)
        for name in ("Verdant Reach", "Ember Scar", "Frostveil", "Drowned Mire", "Hollow Citadel"):
            self.assertIn('"' + name + '"', bootstrap)
        self.assertIn("asset.Configure(id, arabicName, englishName, sceneName", bootstrap)

    def test_inventory_and_journal_apply_rtl_alignment_and_mirror_actions(self):
        inventory = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs").read_text(encoding="utf-8")
        journal = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs").read_text(encoding="utf-8")
        self.assertIn("GameLocale.ApplyTextAlignment(detailStyle", inventory)
        self.assertIn("GameLocale.IsRightToLeft ? 18f", inventory)
        self.assertIn("GameLocale.ApplyTextAlignment(lineStyle", journal)
        self.assertIn("GameLocale.IsRightToLeft ? panel.x + 18f", journal)


if __name__ == "__main__":
    unittest.main()
