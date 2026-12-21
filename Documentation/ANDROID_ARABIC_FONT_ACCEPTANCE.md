# Arabic font acceptance

## Implemented source and license

The Godot project now embeds **Noto Sans Arabic** as its default UI font:

- Font: `godot/fonts/NotoSansArabic[wdth,wght].ttf`
- Theme: `godot/themes/eotr_ui_theme.tres`
- Project default: `gui/theme/custom`
- Locale service sets both layout direction and text direction to RTL for Arabic and LTR for English.
- License: SIL Open Font License 1.1, copied to `godot/fonts/licenses/OFL.txt`.
- Upstream: Google Fonts `ofl/notosansarabic`; upstream Noto Arabic source revision `6c8320740db19efbb3127c3697b0ee5d0fa62319`.

The font may be embedded and redistributed with the game under OFL 1.1; it must not be sold by itself.

## Runtime acceptance in CI

`TestEmbeddedArabicFontAndBidi` verifies the imported font has Arabic and Latin/digit glyph coverage, non-empty layout bounds for Arabic and mixed-script sample strings, and that controls switch both their layout and text direction between RTL and LTR.

## Still pending — physical device acceptance

A successful headless engine test does not replace device rendering. Still required on the Realme X2 Pro / Android target:

- Verify contextual Arabic glyph shaping and ligatures on device.
- Verify Arabic + Latin identifiers, western digits, punctuation and mixed-direction strings.
- Check clipping, truncation, line wrapping, input caret order and safe-area placement across menus, HUD, inventory, journal, dialogue and settings.
- Capture screenshots at the supported Android display scale and safe-area configurations.

This file therefore records an embedded licensed font and code-level/engine-level acceptance, not final phone acceptance of every Arabic UI screen.
