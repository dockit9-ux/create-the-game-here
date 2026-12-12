# Godot migration known issues

Updated: 2026-12-12.

## Toolchain and acceptance

- Godot 4.8 Stable Mono and .NET 10 are pinned. C# Android export is officially experimental; the first ARM64 export is an early acceptance gate, not assumed to work.
- The first CI run must verify the exact Mono editor, matching mono export templates, .NET 10, JDK 17, Android platform/build-tools and NDK versions.
- No real Godot compile, C# test scene run, APK, installation or Realme X2 Pro measurement is claimed until CI and device evidence exist.

## Content and gameplay

- Four hero transformation FBX assets and Verdant Reach LOD/collision FBX assets are preserved byte-for-byte. Verify Godot's ufbx import, rig/clip extraction and material mapping.
- Only the first region has an original environment FBX batch in the manifest. Do not invent or claim final environments for Ember Scar, Frostveil, Drowned Mire or Hollow Citadel; they need verified original content or explicit production work.
- The first C# enemy/boss scripts use a capsule test rig because no production enemy/boss model was present in the verified original art manifest. This is a blockout only, not final art.
- NavigationAgent3D components exist, but no baked NavigationRegion3D navmesh is currently included; path-following is not yet acceptance-ready.
- Six weapon categories have data definitions but unique animation-driven movesets, charged/air/sprint combo parity and bow-specific projectile presentation remain incomplete.
- Eight abilities have early logic; distinct final effects, audio, impact rules and form-ultimate interactions remain incomplete.
- Four transformations currently switch to preserved FBX form scenes. Unique cinematic choreography, transition animations and full form-specific movesets remain pending.
- Arabic/English labels are present; RTL shaping, font glyph coverage, mixed-direction punctuation and Android UI layout require actual device tests.
- Three-slot save persistence uses checksum/backup foundations; old Unity schema-v8 save migration is not implemented yet.
- World time/weather selection exists, but full day/night lighting, weather surface effects, atmosphere audio and region-specific presentation remain incomplete.
- FPS/frame-time text is not an Android performance benchmark. Memory/GPU/thermal/battery metrics and long-session stability remain unmeasured.

## Strict asset and cost policy

- No new generated character, creature, environment, texture, animation, logo, music or image asset is part of this migration.
- Original Blender source/generator and existing FBX assets are retained but the generator is not run.
- No paid asset services, paid build workers, Unity Build Automation, Codespaces, TinyFish or pay-as-you-go services are used.
- Standard GitHub-hosted Actions only; if included free allowance is exhausted, do not add payment information or enable overages.
