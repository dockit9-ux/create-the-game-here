# Verified toolchain decision

Decision date: 2026-12-10. Revalidated against official release and Build Automation pages on 2026-12-11.

| Component | Pinned selection | Status |
|---|---|---|
| Unity Editor | 6000.3.30f1 (Unity 6.3 LTS) | Official stable patch; 6000.3 LTS is listed as supported by Unity Build Automation |
| Render pipeline | URP 17.3.0 | Unity 6.3 / 6000.3 package line |
| Input System | 1.20.2 | Stable registry release; package metadata declares Unity 6000.0 minimum |
| Android backend | IL2CPP | Set in build script; not yet run |
| Android architecture | ARM64 | Set in build script; not yet run |
| Android NDK | r27c (27.2.12479018) | Unity 6000.0+ dependency documentation |
| Android JDK | OpenJDK 17 | Unity 6000.0+ dependency documentation |
| Android SDK build tools | 36.0.0 | Unity 6000.3.28f1+ dependency table |
| Android SDK command-line tools | 21.0 | Unity 6000.3.28f1+ dependency table |
| Android platform tools | 37.0.1 | Unity 6000.3.28f1+ dependency table |

## Why this exact Editor version?

Unity 6000.3.30f1 was officially released on 2026-12-03. It is the latest verified patch in the 6000.3 LTS line at the decision date. The release notes include an Android fix for an intermittent crash on Adreno GPUs using OpenGL ES. This is relevant to the target Adreno 640 device, although it does not prove that a particular graphics API path or device build is crash-free.

Unity 6.7 LTS (6000.7.0f1) was released on 2026-12-09. However, the current Unity Build Automation supported-version page still lists 6000.7 as **Beta**, not as a supported LTS release. UBA states that it typically adds an official Editor release within five business days and deprecates a Beta version when it is officially released. Therefore, 6000.7.0f1 is not selected until UBA lists the released LTS version as supported and the project can be validated against it.

Unity 6000.3 LTS is the newest stable LTS line explicitly listed as supported by the current UBA table. The project is therefore pinned to its latest verified patch, 6000.3.30f1, rather than upgrading to an Editor version whose stable LTS support is not yet listed.

## Unity 6.7 LTS support re-check — 2026-12-11

Unity officially released 6000.7.0f1 (Unity 6.7 LTS) on 2026-12-09. However, the published Unity Build Automation supported-version table still labels 6000.7 as Beta, while explicitly listing 6000.3 LTS as Supported. Unity Build Automation states that it typically adds an official Editor release within five business days. Because this release is only two calendar days old at this re-check, do not treat the Beta row as verified stable-LTS support.

Keep 6000.3.30f1 pinned for the first cloud validation build. Reconsider 6000.7 only after the UBA table explicitly lists the released LTS line as supported and a clean package import, C# compile, Unity test pass, and Android ARM64 validation build succeed.

References:
- Unity 6.7 LTS release announcement: https://unity.com/blog/unity-6.7-lts-is-now-available
- Unity Build Automation supported versions: https://docs.unity.com/en-us/build-automation/reference/supported-unity-versions
- Pinned Unity 6000.3.30f1 release notes: https://unity.com/releases/editor/whats-new/6000.3.30f1

## Active Input Handling

The project pins Input System 1.20.2 and uses its APIs for player movement, camera, combat, targeting, touch, abilities, and transformations. Installing the package alone does not prove the runtime backend is enabled. The Editor bootstrap therefore selects Input System Package (New) (activeInputHandler = 1) in both global Player Settings and the active Build Profile override, when present. The cloud pre-export hook and local Android build entry point fail early if this setting cannot be read or verified.

This follows the serialized setting path used by the pinned Input System package's own EditorPlayerSettingHelpers implementation. It remains source-configured, not Unity-verified, until a real UBA import/build confirms the setting and the device touch tests pass.

Reference: https://github.com/Unity-Technologies/InputSystem/blob/1.20.2/Packages/com.unity.inputsystem/InputSystem/Editor/Settings/EditorPlayerSettingHelpers.cs

## Android build configuration

Unity Build Automation supports Android. For Unity 6000.3.26 or later, its available SDK table lists SDK 35, 36, and 37 plus NDK r27c. Availability does not guarantee compatibility; the actual UBA target configuration must be confirmed in the Unity Dashboard. Unity 6000.3.30f1's Android dependency table lists SDK build tools 36.0.0, command-line tools 21.0, platform tools 37.0.1, NDK r27c, and OpenJDK 17.

The owner requirement is Android 11 or newer. Target SDK is not hard-coded until the actual cloud worker, current Android distribution requirements, and project settings are confirmed. During UBA configuration, select the maximum SDK version available for that Editor target as required by UBA's current guidance.

## Package policy

- Keep URP 17.3 aligned with Editor 6000.3; do not independently upgrade core rendering packages.
- Input System 1.20.2 is pinned in Packages/manifest.json.
- RTL Text Mesh Pro 4.0.0 is pinned through its Unity-6-compatible Git UPM package to provide Arabic/Persian/Hebrew shaping. It relies on TextMeshPro from the uGUI core package shipped with the pinned Editor; do not override that core package independently.
- Cinemachine, Addressables, AI Navigation, and other packages are not added until a feature requires them and their versions are checked.
- Do not upgrade the Editor or packages again without a clean import, package resolution, compile and test pass.

## Still to validate

- UBA project access and repository authorization in Unity Dashboard.
- Actual worker package resolution (including RTLTMPro) and Unity project import using 6000.3.30f1.
- Create/assign a properly licensed Arabic TextMeshPro font asset and fallback chain; validate shaping, punctuation, Arabic/Latin numerals and glyph coverage on Android.
- Active URP asset creation and assignment in the real Editor.
- Unity C# compilation and Unity EditMode/PlayMode tests.
- Android ARM64 IL2CPP build and APK archive integrity.
- Install and profile on the Realme X2 Pro, including the actual selected graphics API.

No Unity compilation, Android build, APK, or device benchmark has been performed by this bootstrap.
