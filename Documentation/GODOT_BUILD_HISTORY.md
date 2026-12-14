# Godot 4.8 C# migration build history

| Date | Branch / commit | Change | CI evidence | APK/device |
|---|---|---|---|---|
| 2026-12-12 | `migration/godot-4.8-csharp` / `d9525b3` | Created the separate Godot 4.8 Mono project, first C# gameplay/service foundation, Android ARM64 export preset and original art copy. | First workflow stopped before source compile because an obsolete Android setup action requested a removed SDK `tools` package. | No APK. |
| 2026-12-12 | `c920f29` | Replaced Android setup with direct sdkmanager package installation; added combat/movement, mobile input, catalogues and save-import foundation. | Second workflow stopped at SDK licence acceptance because the shell treated the `yes` producer's early pipe close as a failure. | No APK. |
| 2026-12-12 | `ca0dcf7` | Fixed SDK licence handling and expanded C# UI, inventory/equipment/skills, map/journal, touch zoom and runtime quality profile. | SDK installation, official Godot Mono checksum, template download and static asset validation passed; C# compile found a missing class brace in `WorldBuilder.cs`. | No APK. |
| 2026-12-12 | `41c5a07` | Fixed Godot 4.8 C# API bindings for rotations, UI layout and notifications. | Follow-up compile reduced errors to six UI/rotation references. | No APK. |
| 2026-12-12 | `80e90e0` | Resolved remaining C# UI/rotation errors. | .NET build passed; Godot resource import passed; C# smoke tests passed: **47 passed, 0 failed**. Android export failed because Mono export templates were installed to `4.8.stable` instead of `4.8.stable.mono`. | No APK; device not tested. |
| 2026-12-12 | `f5fc0e2` | Added the original three boss attack patterns, 68%/32% phase thresholds, warning/recovery/cooldown behavior and boss tests. | This latest branch head has not yet completed CI. The Mono template directory fix is queued for the next run. | No APK; device not tested. |

A successful C# compile does not equal successful Godot import. An exported APK does not equal device acceptance until installed and exercised on the Realme X2 Pro / Android 11 reference phone.


| 2026-12-14 | feature/godot-mobile-rendering-foundation | Add the Godot C# solution required by the exporter, explicitly select Jolt Physics, configure 60 Hz physics/interpolation, add renderer/technology policy and hard-fail C# export errors. | Pull-request CI is required; no result is claimed before it runs. | Run-10 APK is not accepted due to C# export-plugin errors; new APK pending clean verification. |

| 2026-12-14 | `feature/godot-mobile-rendering-foundation` | Port bounded lease-safe pooling, route energy projectiles through it, add diagnostics overlay and pool reuse smoke test. | Godot run #11 passed solution build, resource import, 47 existing tests, C#-included Android ARM64 export and APK checks before this increment; new full CI run required. | New run-12 APK pending; run-11 test APK available, device not tested. |

| 2026-12-14 | `feature/godot-mobile-rendering-foundation` / `94e3447` | Fixed the missing World namespace in pooled projectile code and renamed the diagnostics visibility property to avoid hiding a Godot member. | Godot Actions run #20: .NET solution build succeeded; project import succeeded; **48 passed, 0 failed**; ARM64 APK export and archive/manifest/ABI verification succeeded; `EchoesOfTheRift.dll` confirmed in APK. | APK 46,922,314 bytes; SHA-256 `e0f41fa2c94655d8631a8bde7b4b8e50c983e32de240173fb55761b2b8cb4ffb`; physical device not tested. |

| 2026-12-14 | `feature/godot-mobile-rendering-foundation` / `83af80f` | Port Unity NPC DialogueSession semantics to Godot: sequential localized dialogue, completion dialogue, pause-safe UI, explicit quest choice and no automatic quest acceptance. | Godot Actions run #31: solution build, resource import, **48 passed / 0 failed**, ARM64 export, archive/manifest/ABI verification and managed C# assembly inclusion all passed. | APK 46,934,602 bytes; SHA-256 `bdfa129025878ffe597307a521f3a1816a3e859114f889892a82fcc5247adb41`; device not tested. |


| 2026-12-14 | `feature/godot-mobile-rendering-foundation` / `e922abdc` | Port shared player target resolver and match original Unity dodge, stamina regeneration, block and perfect-parry timings; correct combo buffering and hostile-projectile source identity. | Godot Actions run #73: solution build, resource import, **112 passed / 0 failed**, Android ARM64 export and APK ZIP/manifest/ABI verification succeeded. | APK 47,053,912 bytes; SHA-256 `1fb548c9e089ccb7b039f15c0a3b4a533b75bfed64ddfb35e302af9c3d3ea748`; device not tested. |

| 2026-12-14 | `feature/godot-mobile-rendering-foundation` / run #75 (`7d1417c5`) | Port ten original enemy AI profiles/behaviors, strengthen boss pattern/telegraph/phase parity, and align all eight ability behavior branches with Unity's PlayerAbilityCaster/RiftAbilityProjectile. | Run #75: .NET build, Godot import, **116 passed / 0 failed**, Android ARM64 export, APK ZIP/manifest/ABI and managed assembly verification all passed. | APK 47,058,093 bytes; SHA-256 `6b5552d36250c50542d2dca7fc7a5fe68da510e358ddc92ecc056776528268fe`; device not tested. |
