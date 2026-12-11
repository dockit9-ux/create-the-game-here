# Unity Build Automation setup

## Verified Dashboard configuration

- Organization: `18968566234865`
- Project: `f5f1e5a0-9075-4e08-a17e-72a505e9c1a1`
- Unity Dashboard account shown: `dockit9`
- GitHub repository: `dockit9-ux/create-the-game-here`
- Source-control provider: GitHub
- Validation branch: `feature/unity-foundation`
- Build target: `Default Android`
- Unity Editor: `6000.3.30f1`
- Builder OS inspected: Windows 11 24H2
- Machine inspected: Windows Micro (free-tier eligible at the time checked)

The owner supplied a screenshot showing a green check beside the saved Personal Access Token field and the success toast, “Your project's source control settings have been successfully configured.” The exact repository remained selected. Treat the saved Source Control configuration as complete; do not ask the owner to recreate or send the token.

The Source Branch and exact Editor version were changed in the Default Android target, saved, and verified by reopening the form. The SDK, method and package identifier were saved and verified by reopening the configuration details. Unity Build Automation Builds #1 and #2 have now been launched; both checked out the branch but failed during C# compilation before Android export.

## Target settings saved and verified

- Android SDK: **37** (saved and verified).
- Pre-Export Method: **`EchoesOfTheRift.CloudBuild.CloudBuildPreExport.PreExport`** (saved and verified).
- Bundle ID: **`com.dockit9.echoesofthe.rift`** (saved and verified to match the pre-export script).
- Keep this as an Android / Windows builder target; Xcode is not applicable to Android.
- Keep machine selection within the current free-trial allowance. Do not upgrade, activate paid usage or raise spending limits without explicit owner approval.

## Cloud pre-export preparation

The repository includes `Assets/Editor/CloudBuildPreExport.cs`. Unity Build Automation calls its public static `PreExport()` method after Unity script compilation and before project export.

Before the scene and Android setup, the Editor bootstrap configures Active Input Handling as Input System Package (New) for global Player Settings and the active Build Profile override, if present. The pre-export method verifies the value and stops if Unity needs to reload scripts before the build can continue.

The method:
1. Fails if the Editor is not exactly Unity 6000.3.30f1 or the active build target is not Android.
2. Creates/assigns the pinned URP asset and verifies the active pipeline.
3. Generates missing MainMenu, OpeningCinematic and Validation scenes, plus missing scenes for Verdant Reach, Ember Scar, Frostveil, Drowned Mire and Hollow Citadel.
4. Labels generated region environments as graybox placeholders, not production art.
5. Sets IL2CPP, ARM64 only, minimum API 30 (Android 11), automatic target SDK, landscape-only orientation, fullscreen, package identifier and APK output.
6. Verifies the enabled scene list and Android Player settings, then writes a preparation log line.

The hook does **not** call `BuildPipeline.BuildPlayer`; Unity Build Automation is responsible for the actual player build. Python source checks are not Unity compilation or execution evidence.

## First cloud validation gate

When a technical cloud validation build is approved, retain the full worker log and verify:

- GitHub checkout succeeds for `feature/unity-foundation`.
- Editor version is 6000.3.30f1.
- Packages resolve without errors.
- The pre-export method runs and logs its verified settings.
- URP asset and all eight enabled scene entries are present.
- C# scripts compile with no errors.
- Unity EditMode/PlayMode tests run and reports are retained.
- Android ARM64 IL2CPP export succeeds and the APK archive is non-empty and structurally valid.

A saved Dashboard setting, green source-validation workflow or pre-export source file is not proof of a successful Unity compile or APK build.

## Build output policy

- No final APK/AAB is delivered until the master prompt's full feature scope and acceptance checklist are complete.
- An internal technical validation build may be used later to prove the Unity toolchain; label it as an internal test artifact, not the final game.
- A release APK/AAB requires verified secure signing. Signing keys and passwords must stay in protected cloud secrets and never be committed to Git.
- Automatic builds remain disabled until manual validation succeeds and usage limits are understood.

## Billing safety

Build Automation is part of Unity DevOps. Its free allowance is shared across DevOps services; build minutes, concurrency and artifact storage affect usage. Do not enable paid usage, upgrade a machine, raise spending limits or activate paid services without the account owner's explicit choice.

## First Unity worker result — 2026-12-11

The first manual technical validation build was launched on the saved `Default Android` target with no settings or billing changes. Unity Build Automation successfully checked out `feature/unity-foundation` at commit `5a08f1b9d010f8f54e144d738b3b0da1171e9dbe` using the pinned Editor `6000.3.30f1` and free-tier Windows Micro worker. The build phase failed during C# compilation (21 reported compiler errors); Android player export and publish did not complete, and no APK artifact exists. The failed run consumed 4:36 of the included Windows allowance.

The report's actionable source defects have been corrected on the feature branch: duplicate members in `PlayerEquipment.cs` were removed; the three `PerformanceDiagnosticsOverlay` callers now import `EchoesOfTheRift.Diagnostics`; and the manifest now pins Unity's built-in Animation, Audio and Particle System modules (`1.0.0`). Three new regression tests guard these fixes. Repository Quality Gate run [#48723491948](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48723491948) passed 103 Python tests. This CI result does not prove that Unity now compiles; a second cloud worker run is the next validation gate.

## Second Unity worker result — 2026-12-11

Build #2 checked out the updated branch, but Unity compilation failed with `CS0246`: `TouchControl` could not be resolved at `Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs(112,35)`. The Input System API defines `TouchControl` in `UnityEngine.InputSystem.Controls`, not the root namespace. That namespace import is now committed, with a regression test and validator check; [Repository Quality Gate run #48727048715](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48727048715) passed 104 Python tests. Build #2 did not execute the pre-export method, URP/scene generation, Unity tests or Android player export. No APK was generated. A third Unity worker compile is required.

## Fourth Unity worker result — 2026-12-11

Build #4 checked out `feature/unity-foundation` at commit `62b21670dc8af08f9ed9cf1cf6e423fc74a084fe`, restored the project cache, and completed package resolution. Unity compilation then failed with five distinct errors: ambiguous `Random` in `BossBrain.cs`, unresolved `QuestSignalBus` in `WorldMapDiscoveryTrigger.cs`, and unresolved `GameLocale` in `TreasureCache.cs`. The code now explicitly uses `UnityEngine.Random.Range` and imports the existing `EchoesOfTheRift.Quests` / `EchoesOfTheRift.Localization` namespaces. Regression checks and validator gates were added; latest source Quality Gate run [#48730051386](https://github.com/dockit9-ux/create-the-game-here/actions/runs/48730051386) passed 107 Python tests. Build #4 did not execute the pre-export method, URP/scene generation, Unity tests or Android player export. No APK was generated. A fresh Unity worker compile is required.

## Fifth Unity worker attempt — 2026-12-11

After correcting the compiler findings reported by Builds #1, #2 and #4, Build #5 was launched through the saved `Default Android` target. Before launch, the Dashboard showed the Free tier, Windows Micro free eligibility and remaining included quota; Editor `6000.3.30f1`, Windows 11 24H2 / Windows Micro, SDK 37, bundle ID `com.dockit9.echoesofthe.rift`, APK output (`App bundles (.aab) = No`) and `EchoesOfTheRift.CloudBuild.CloudBuildPreExport.PreExport` were verified unchanged. No paid service, payment method or spending setting was enabled. Build #5 was reported as Queued at the latest check. Its worker checkout, C# compilation, pre-export, Unity tests, Android export and artifact result remain unverified.


## Owner's free-only policy — 2026-12-11

The owner has explicitly prohibited spending, payment cards, paid subscriptions, pay-as-you-go, machine upgrades, and paid usage. This is a hard release constraint.

Unity's official 2026 pricing update lists the monthly included DevOps allowance as 200 Windows Minutes (Micro), 100 Mac Minutes (Standard), 100 Linux Minutes (Micro), 25 GB shared public-cloud storage, and 100 GB egress. These are organization-level allowances shared across DevOps services where specified; do not assume a fresh quota for each build or project. Check the live **Manage organization → Usage allowance** before every cloud build.

Operational rules:

1. Keep the existing Windows Micro worker only while the account shows remaining included free minutes.
2. Check shared storage and egress allowance before exporting or downloading artifacts.
3. Never enable pay-as-you-go, add a payment method, upgrade the worker/plan, or raise a spending limit.
4. If a free allowance is exhausted or the dashboard indicates any billable action is required, stop. Do not proceed until a genuinely free path is verified.
5. Unity Personal is free for eligible users and does not require a credit card; this does not make every cloud service or overage unlimited/free.

Official references:
- https://unity.com/products/pricing-updates
- https://unity.com/products/unity-personal
- https://docs.unity.com/en-us/devops/pricing/free-plan
- https://docs.unity.com/en-us/build-automation/pricing-and-usage

## Licensing finding — GitHub-hosted Unity CLI experiment — 2026-12-11

A separate GitHub Actions attempt installed the standalone Unity CLI and the pinned Editor/Android modules, then stalled at interactive Personal account sign-in. It did not reach Editor import/compilation. Unity's official CLI reference says service-account auth cannot activate Unity licenses; Unity 6.3 manual .ulf activation excludes Unity Personal. Signing in to the Unity Dashboard/UBA is not a license activation on a newly provisioned GitHub runner. The experimental GitHub CLI workflow has been removed. Do not request another OAuth login from the owner or enable a paid service to bypass this.

**Preserved route:** continue only with the already-saved `Default Android` Unity Build Automation target on the included Windows Micro worker after checking current free DevOps usage. The free allowance is limited, not unlimited. If the included allowance is exhausted, stop with no payment. No successful post-fix Unity compile or APK is presently verified.
