# Asset and license manifest

The first original Blender art-production batch is generated from source authored in this repository. It does not use external models, textures, animation packs or paid asset services. The remaining final art/audio content has not yet been produced.

| Asset / source | Type | License | Restrictions | Status |
|---|---|---|---|---|
| Unity built-in primitive geometry created by the validation scene tool | Temporary graybox | Unity Editor built-in resource | Technical validation only; not production art | Existing source placeholder |
| `Tools/Blender/generate_eotr_assets.py` and `Tools/Blender/Generated/Source/EOTR_Art_Source.blend` | Original hero forms and Verdant Reach environment source | Original project source; authored for ECHOES OF THE RIFT | Procedural geometry/materials/rigs/animations; no external assets; Blender 5.2.5 LTS source retained | Generated in GitHub Actions; editable source committed |
| Four EOTR hero FBX files | Original skinned character models | Original project content generated from repository source | 20-bone hierarchy, 19 clips per form, form-specific geometry; Unity import/runtime acceptance pending | Generated and SHA-256 recorded in manifest |
| Verdant Reach environment LOD0/LOD1/LOD2 FBX | Original static environment | Original project content generated from repository source | Original river, trees, shrine, bridge and ruins; LOD mesh reduction; final textures/shaders remain pending | Generated and SHA-256 recorded in manifest |
| Verdant Reach terrain collision FBX | Terrain-only collision mesh | Original project content generated from repository source | Separate from foliage/props/water; intended for Unity non-convex MeshCollider; Unity runtime acceptance pending | Generated and SHA-256 recorded in manifest |
| RTL Text Mesh Pro (`com.nosuchstudio.rtltmpro` 4.0.0) | Arabic/Persian/Hebrew shaping and bidirectional text support | MIT | Pinned UPM Git dependency; requires the TextMeshPro/uGUI core package supplied by the pinned Unity Editor | Source integrated; package resolution/compile pending |
| Noto Sans Arabic variable font (godot/assets/fonts/NotoSansArabic-Variable.ttf) | Arabic/Latin UI typeface | SIL Open Font License 1.1 | Google / The Noto Project Authors; upstream google/fonts source commit 6c8320740db19efbb3127c3697b0ee5d0fa62319; complete OFL.txt shipped beside the font | Bundled and assigned as Godot mobile Theme default; physical-device shaping review pending |
| Future enemy and boss models, region-specific assets beyond Verdant Reach, UI logo, music and SFX | Original content or licensed content | To be recorded per asset before import | No third-party or commercial-game extraction; no purchases or paid services without explicit owner approval | Not started / pending |
| Final hand-painted PBR texture atlases, water shaders, weather VFX and hero cinematic assets | Original content | To be recorded per asset | Android performance and license review required | Not started |

Never extract copyrighted assets from commercial games. Never purchase assets, start a paid subscription, or enable paid cloud usage without explicit authorization.
