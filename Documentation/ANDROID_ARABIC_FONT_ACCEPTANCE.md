# Android Arabic Font and Shaping Acceptance

## Bundled font and source integration

The Godot project includes the Noto Sans Arabic variable OpenType font at
`godot/assets/fonts/NotoSansArabic-Variable.ttf`. Google Fonts metadata identifies
the typeface as SIL Open Font License (OFL), with Arabic, Latin, Latin Extended,
math and symbol subsets. The upstream source commit is
`6c8320740db19efbb3127c3697b0ee5d0fa62319`; the full `OFL.txt` is stored beside
the font in the project.

`EotrArtPipelinePlugin.GeneratePremiumMobileTheme` loads this bundled
`FontFile` and assigns it as the premium mobile Theme's `DefaultFont`. The Godot
smoke runner checks that the font imports and that the generated Theme references
that same font resource. Arabic-first locale selection and RTL container direction
remain handled by `LocaleService`.

## Still open before Android acceptance

- Verify joined Arabic letters, ligatures, punctuation, diacritics and mixed
  right-to-left / left-to-right text, including Arabic-Indic and Western digits.
- Review line height, baselines, clipping, dialogue portraits, captions and
  font weights across the main menu, HUD, pause/settings, dialogue, quest journal,
  map and inventory.
- Capture screenshot-based visual acceptance for those screens on the
  Realme X2 Pro (Android 11), then check font fallback and memory usage.

A bundled font plus a successful resource-import test is not proof of correct
Arabic shaping or visual fit on the physical Android device. The Arabic font
release gate remains open until those checks are recorded.
