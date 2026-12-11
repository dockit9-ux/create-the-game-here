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

The Source Branch and exact Editor version were changed in the Default Android target, saved, and verified by reopening the form. The SDK, method and package identifier were saved and verified by reopening the configuration details. No build has been started.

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
