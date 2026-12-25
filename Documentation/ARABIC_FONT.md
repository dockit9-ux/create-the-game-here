# Arabic UI font

The Godot UI theme embeds **Noto Sans Arabic** from the Google Fonts repository.

- Source: https://github.com/google/fonts/tree/main/ofl/notosansarabic
- Upstream Noto Arabic source commit recorded by Google Fonts: `6c8320740db19efbb3127c3697b0ee5d0fa62319`
- License: SIL Open Font License 1.1 (see `godot/fonts/licenses/OFL.txt`)
- Coverage: Arabic-script languages plus Latin subsets; variable width and weight axes.
- Runtime verification: `TestEmbeddedArabicFontAndBidi` checks Arabic and mixed Arabic/Latin glyph coverage, non-zero shaped text bounds, and RTL/LTR control text direction.

The font is embedded as a game asset and is not sold separately. Physical Android glyph rasterization, safe-area layout and device-specific font fallback still require phone acceptance.
