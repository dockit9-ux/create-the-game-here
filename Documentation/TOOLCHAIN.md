# Verified toolchain decision

Decision date: 2026-12-10.

| Component | Pinned selection | Status |
|---|---|---|
| Unity Editor | 6000.3.28f1 (Unity 6.3 LTS) | Stable LTS shown as supported by Unity Build Automation |
| Render pipeline | URP 17.3.0 | Unity 6.3 / 6000.3 package line |
| Input System | 1.20.2 | Stable registry release; package metadata declares Unity 6000.0 minimum |
| Android backend | IL2CPP | Set in build script; not yet run |
| Android architecture | ARM64 | Set in build script; not yet run |
| Android NDK | r27c (27.2.12479018) | Unity 6000.3 dependency documentation |
| Android JDK | OpenJDK 17 | Unity 6000.3 dependency documentation |
| Android SDK build tools | 36.0.0 | Unity 6000.3.28f1+ dependency table |
| Android SDK command-line tools | 21.0 | Unity 6000.3.28f1+ dependency table |
| Android platform tools | 37.0.1 | Unity 6000.3.28f1+ dependency table |

## Why not Unity 6.7 LTS yet?

Unity announced Unity 6.7 LTS on 2026-12-09. On 2026-12-10, the UBA supported-version table still listed 6000.7 as Beta and did not list 6000.7 LTS as supported. Unity says UBA typically adds an official Editor release within five business days. The production rule therefore forbids selecting 6000.7 until that exact released LTS build appears as supported.

Unity 6000.3 LTS is the highest stable LTS explicitly listed as supported by the current UBA table. Exact patch 6000.3.28f1 is an official stable release with a documented Android toolchain.

## Android build configuration

Unity Build Automation supports Android. For Unity 6000.3.26 or later, its available SDK table lists SDK 35, 36, and 37 plus NDK r27c. Availability does not guarantee compatibility; the actual UBA target configuration must be confirmed in the Unity Dashboard. The owner requirement is Android 11 or newer. Target SDK is not hard-coded until the actual cloud worker and distribution requirements are confirmed.

## Package policy

- Keep URP 17.3 aligned with Editor 6000.3; do not independently upgrade core rendering packages.
- Input System 1.20.2 is pinned in Packages/manifest.json.
- Cinemachine, Addressables, AI Navigation, TextMesh Pro, and other packages are not added until a feature requires them and their versions are checked.

## Still to validate

- UBA project access and repository authorization in Unity Dashboard.
- Actual worker package resolution and Unity project import.
- Unity C# compilation and Unity Test Framework runs.
- Android ARM64 IL2CPP build and APK archive integrity.
- Install and profile on the Realme X2 Pro.

No Unity compilation, Android build, APK, or device benchmark has been performed by this bootstrap.
