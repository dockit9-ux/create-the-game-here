# Godot migration known issues

Updated: 2026-12-12.

## Toolchain and build acceptance

- The project pins Godot 4.8 Stable Mono, Godot.NET.Sdk 4.8.0 and .NET 10.
- C# Android export is documented as experimental. It is an explicit early acceptance gate, not assumed to work.
- The first CI attempt failed in an obsolete Android setup action because it requested a removed `tools` package.
- The second CI attempt failed in `yes | sdkmanager --licenses` because shell `pipefail` treated the SDK manager's early stdin close as a failed `yes` process. The workflow now tolerates only that producer-side pipe closure and separately verifies the SDK manager confirms accepted licences.
- No successful Godot source import, C# compilation, test scene, Android APK, phone install or Realme X2 Pro profiling is claimed yet.

## Original art and world content

- Four original hero transformation FBX files, Verdant Reach environment LOD0/1/2 and its terrain collision FBX are copied byte-for-byte from the original repository. The original Blender source, generator source and art manifest are also preserved.
- The checked original committed art tree has no production enemy/boss models or NPC models.
- The checked original art tree has no production environment batch for Ember Scar, Frostveil, Drowned Mire or Hollow Citadel. Those region records and progression data exist, but the Godot runtime blocks travel rather than opening an empty or fabricated region.
- Do not run the Blender generator, generate images, create replacement 3D models, or present primitive shapes as production art.
- The first region uses only the original FBX environment, original terrain collision and a collision interaction at the original shrine. Other undiscovered sites should not be revealed through invisible triggers when no original landmark is present.
- Enemy and boss C# logic is present, but the world builder does not spawn enemies/bosses until matching original character assets are found and imported.
- NPC dialogue/catalogue logic is present, but no NPCs are populated in the world without verified original NPC models.
- The original hero AnimationPlayer clips must be inspected after ufbx import; clip names and model rig bindings are not yet validated by a real Godot run.

## Gameplay parity still incomplete

- Six weapon profiles and combat timing exist. Fully unique attack trees, animation-driven combos for every category, airborne/sprint attacks, weapon attachment sockets, finishers and complete hit feedback remain pending.
- Eight techniques have early C# behaviors. Their distinct original animation/VFX/audio/impact presentation and form-ultimate links remain incomplete.
- Four form unlocks, costs, timers and original FBX switching exist. Individual transition choreography, form-specific attacks and transformation animation acceptance remain pending.
- Five boss records and phase escalation exist. Boss models, unique phase attack sets, arenas and audio are absent/unverified.
- NavigationAgent3D components exist, but no baked NavigationRegion3D navmesh has been committed; direct pursuit fallback is only an initial AI path.
- Inventory, crafting, equipment, upgrades, six original starter skills, quest definitions and NPC dialogue data are wired to service and UI foundations. Merchant NPC population, full loot balancing, wider skill graph and runtime quest progression are pending.
- Door, lever, bridge, treasure, resource, campfire, destructible and hazard behavior classes exist, but most require original authored scene nodes and IDs before activation.
- Weather states and day/night lighting/fog logic exist. Rain/snow/ash particle systems, ground response, environmental sound, region lighting art direction and transitions are pending.
- Three save slots, checksum/backup handling and Unity schema-v1–v8 import are authored but unverified. Android package identity/data-path compatibility and old Unity save discovery require device confirmation.

## Mobile and production acceptance

- Multi-touch movement/actions/camera, two-finger zoom, safe-area placement, left-handed layout, size scaling, lock-on, sprint and vibration are authored; only actual Android touch tests can establish responsiveness.
- Arabic and English text exists. Font glyph coverage, Arabic shaping, mixed-direction punctuation and RTL layout must be checked in the imported Godot font environment and on the phone.
- FPS/frame-time telemetry and quality controls are code foundations, not performance benchmarks. GPU time, CPU time, memory, thermal throttling, battery usage, scene loading and long-session stability are unmeasured.
- Runtime 3D resolution scaling, frame cap, shadow distance and LOD scaling are wired to saved settings. Performance presets still need profiling and tuning against the actual Realme X2 Pro.
- No final original music/SFX/VFX collection has been verified in the source art directories.

## Strict asset and cost policy

- No generated character, creature, environment, texture, animation, logo, music or image asset is part of this migration.
- The existing Blender source/generator and existing FBX assets are retained, but the generator is not executed.
- No paid asset service, paid build worker, Unity Build Automation, Codespaces, TinyFish, payment card or pay-as-you-go service is used.
- Standard GitHub-hosted Actions only; if the included free allowance is exhausted, stop instead of enabling billing or overages.
