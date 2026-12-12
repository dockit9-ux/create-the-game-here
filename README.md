# ECHOES OF THE RIFT — أصداء الصدع

A Unity 3D mobile action-RPG project for Android.

## Development status

The active development work lives on `feature/unity-foundation` and is reviewed through draft pull request #1 into `develop`. The default `main` branch remains the stable repository starting point.

The development branch currently contains a broad **source foundation** for third-person movement and camera, mobile touch input, combat, enemy and boss logic, abilities, transformations, progression, quests and dialogue, inventory/crafting/shops, equipment, save slots, region streaming and discovery, shrine fast travel, world interactions, settings, a generated main menu, and a skippable opening sequence. Premium Canvas/RTLTextMeshPro source views now cover the main menu, opening-cinematic captions/skip/loading, gameplay HUD, inventory, quest journal, discovered-content map, crafting, merchant and performance-diagnostics screens. The repository quality gate also checks that legacy IMGUI views immediately stand down whenever their Canvas replacements are active. These are implementation foundations, not a claim that the complete game is finished.

A first original art-production batch now exists: four distinct Blender-generated, skinned transformation hero forms (20-bone humanoid rigs, 19 animation clips per form), plus a Verdant Reach forest/river/ruins/shrine environment at three LODs and a separate terrain collision mesh. The editable Blender source, per-file SHA-256 manifest, Blender cloud workflow and Unity FBX import/prefab-generation source are committed. Verdant Reach scene generation is wired to use the environment prefab after Unity import. These are stylized production foundations, not final high-resolution sculpted/UV-textured AAA assets; the base hero fallback, enemies and bosses, the other four regions, interiors, water/shaders, final weapon-specific movesets, bespoke cinematics, VFX, music and sound remain in production.

## Verification status

- Repository source validation and Python integrity tests: **235 tests passing on Quality Gate #972/#973, corrective runs #48926466912/#48926473186, and latest Animator regression runs #48927609042/#48927611476**.
- Blender 5.2.5 LTS cloud art pipeline: **run #17 succeeded**, generating four hero forms with 19 clips each, three Verdant Reach LODs, a separate terrain collider and editable Blender source.
- Unity project import and package resolution: **not yet verified**.
- C# compilation in the pinned Unity Editor: **not yet verified**.
- Unity EditMode / PlayMode tests: **not yet run**.
- Android ARM64 IL2CPP APK/AAB: **not built**.
- Realme X2 Pro installation, frame-time, thermal, memory, battery, and crash profiling: **not tested**.

A green source-validation workflow is not proof of Unity compilation or a working Android build. Do not describe the project as a complete game or share a release APK until the full acceptance checklist is satisfied.

## Verified project rules

- Unity + C# + Universal Render Pipeline (URP).
- Pinned Editor: Unity 6000.3.30f1 (Unity 6.3 LTS); URP 17.3.0; Input System 1.20.2.
- Android ARM64 / IL2CPP target; landscape orientation.
- Arabic-first localization with English available.
- Offline-first single-player gameplay.
- Keep `main` stable; integrate accepted work through `develop`.
- Keep experimental work isolated on feature branches.
- Never commit signing credentials, tokens, or other secrets.

## Development documentation

See `Documentation/` on `feature/unity-foundation` for:

- `PROJECT_STATUS.md` — implemented source, missing production scope, and hard blockers.
- `PROMPT_COVERAGE_MATRIX.md` — section-by-section audit of the owner's complete master prompt and release gate.
- `ACCEPTANCE_TRACKER.md` — milestone status and evidence required for acceptance.
- `KNOWN_ISSUES.md` — unverified behaviour and open technical gaps.
- `TOOLCHAIN.md` — pinned Editor, packages, and Android dependencies.
- `BUILD_HISTORY.md` — source changes, CI results, and explicit Unity/APK status.
- `CLOUD_BUILD_SETUP.md` — the remaining Unity Build Automation authorization and configuration steps.
- `ASSET_LICENSES.md` — asset provenance and licensing policy.

## Free-only build policy

- Use Unity Personal where eligible; no subscription, payment card, pay-as-you-go plan, or paid asset is authorized.
- Use only Unity DevOps' included free monthly usage. Official 2026 allowances list 200 Windows Micro minutes, 100 Mac Standard minutes, 100 Linux Micro minutes, 25 GB shared cloud storage, and 100 GB egress. Verify the account's remaining allowance before every cloud build.
- Stop cloud builds immediately when a free allowance is exhausted. Never upgrade the machine, add a payment method, enable pay-as-you-go, raise spending limits, or continue using billable overages.

## Delivery policy

No final APK or release claim is made until the project has been imported and compiled by the pinned Unity Editor, the required Unity tests have passed, all five regions and core gameplay systems have met their acceptance criteria, Android ARM64 builds are verified, and device testing has been recorded. Cloud-build access and any paid usage must be explicitly authorized by the repository owner.

## Unity Personal and no-cost cloud build constraint

Unity Personal is free for eligible users, but a free license is not an unlimited hosted build service. A GitHub-hosted Unity CLI experiment installed the pinned Editor and Android modules but stopped at fresh-runner Personal authentication: Unity service-account tokens cannot activate Editor licenses, and Unity 6.3 manual .ulf activation excludes Personal. The experimental CLI workflow was removed rather than repeatedly asking the owner to sign in. The already-connected Unity Build Automation target remains the current phone-only route only while included free DevOps usage remains; it is limited. Never enable paid usage. See `Documentation/FREE_UNITY_CI.md`.

## Free Unity Personal Android test APK

The supported phone-only cloud build route is the existing Unity Build Automation
`Default Android` target, configured for the Windows 11 24H2 / Windows Micro
worker, Unity 6000.3.30f1 and Android SDK 37. This route does not use Codespaces.
Use only the included free DevOps allowance and stop if it is exhausted; never
add a card, upgrade, or enable paid usage.

The last recorded attempt (Build #5) was queued on 2026-12-11, and its terminal
result has not been verified here. Inspect the existing build result before
starting another build. See
[Documentation/UNITY_BUILD_AUTOMATION_ANDROID.md](Documentation/UNITY_BUILD_AUTOMATION_ANDROID.md)
for the saved configuration and APK retrieval instructions.
