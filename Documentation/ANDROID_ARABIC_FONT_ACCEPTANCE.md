# Android Arabic Font and Shaping Acceptance

## Current verified repository state

The Unity and Godot source trees contain no standalone `.ttf`, `.otf`, `.woff`, or `.woff2` font asset. The Godot project therefore uses the platform/Godot fallback font while retaining Arabic-first localized strings and right-to-left layout direction through `LocaleService`.

The Unity `PremiumUiProjectSetup` imports TextMeshPro essential resources and configures its UI theme. The Godot replacement generates a reusable mobile `Theme` and premium UI controls through `EotrArtPipelinePlugin.GeneratePremiumMobileTheme` and `PremiumCanvasUIFactory`. That replaces panel/control styling, not the absent Arabic font binary.

## Still open before migration acceptance

- Include a redistributable Arabic-capable font in the project, with license/attribution recorded.
- Assign it as the Godot Theme default font and verify Arabic shaping, ligatures, punctuation, diacritics and mixed RTL/LTR numbers.
- Verify text clipping, baseline, line height and font fallback in the Android Mobile renderer on the Realme X2 Pro (Android 11).
- Add screenshot-based UI acceptance cases for main menu, HUD, pause/settings, dialogue, quest journal, map and inventory.

Until those checks pass, `PremiumUiProjectSetup.cs` remains a partial migration item and the Arabic-font release gate remains closed. No font has been fabricated or silently replaced with an unlicensed asset.
