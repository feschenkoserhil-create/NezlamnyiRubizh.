# Verified free asset candidates for the first real art pass

Checked on 2026-12-25. These are candidate sources, not yet imported into the Unity project. No download or paid service is required to access the listed files. Do not represent any candidate as an in-game asset until it has actually been downloaded, inspected, imported, configured and tested.

## Rigged infantry candidates

### Vinish.Dev — 12 rigged soldier models
- Page: https://vinish.dev/free-3d-models/soldiers
- Pack download: https://vinish-models.pages.dev/soldiers/soldiers.zip
- License: CC BY 4.0; attribution must be included in game credits.
- Page states 12 rigged models, 15,108–17,740 triangles, 976 KB–1.5 MB each, GLB, shared 17-bone humanoid skeleton and Idle/Walk/Run clips.
- Useful candidates: Infantry Soldier, Winter Soldier, Combat Medic, Radio Operator, Paratrooper, Combat Engineer.
- Limitations: models are generic fictional uniforms, not Ukrainian Pixel/Multicam; no weapons, flags or real unit patches. Inspect the ZIP's own credits and model files before integration.
- Unity import path documented by source: use glTFast (com.unity.cloud.gltfast) to import GLB. Confirm package version compatibility with Unity 6 before adding it.

## Vehicle candidate

### tevy — Military Utility Vehicle
- Page: https://tevy.dev/models/military-utility-vehicle
- Pinned GLB download: https://tevy.dev/models/military-utility-vehicle/v1/lod0.glb
- LOD1: https://tevy.dev/models/military-utility-vehicle/v1/lod1.glb
- LOD2: https://tevy.dev/models/military-utility-vehicle/v1/lod2.glb
- License: CC0 1.0.
- Source lists 47,458 triangles / 2.0 MB for LOD0, 21,011 triangles / 1.0 MB for LOD1, and 5,844 triangles / 242 KB for LOD2; three LODs; 4.9 m-class utility vehicle with interior and separately named wheel/steering/door parts.
- This is a generic desert-tan armored 4x4, not a finished ZSU vehicle. Repaint/material work, collider setup, wheel collider alignment, interior interaction, audio and network authority still required.

## Integration gate

Before committing any binary asset:
1. Download the exact source and inspect the archive/model structure.
2. Verify the license text inside the downloaded asset as well as the source page.
3. Inspect mesh scale, orientation, skeleton, animation clip names, material maps and texture resolution.
4. Configure Unity import settings, humanoid avatar mapping, LODs and mobile texture compression.
5. Add source attribution to the in-game credits for CC BY assets.
6. Test on Android hardware for frame time, memory and draw calls.

The current repository still contains no imported model binaries. These sources are selected for the next asset-integration pass, not counted toward the game's 1GB+ content target yet.


## Humanoid animation package added 2026-12-25
- KinemIQ Free Game Animations, 35 FBX clips, CC0 1.0: https://github.com/Kinemiq/free-game-animations
- Exact package: `KinemIQ_Free_Animations_CC0_FBX.zip`, SHA-256 `4ecea37e2117a762c8d2be10c7e0f06d9c7c9005af0f9caa64c8ce5d424efb0e`.
- Verified clips include crouch idle/walk, jog, sprint, jump, hit reactions, death, roll and get-up. The pack does not include a dedicated prone rifle idle or kneeling rifle aim pose.
- Imported by the CI asset workflow into `Assets/Game/Animations/CC0/FBX`; Unity Humanoid retargeting still requires an Editor import/build validation.

## Expanded rigged soldier set and uniform requirements — 2026-12-25
- The Unity Android asset-preparation workflow now downloads and verifies all 12 Vinish.Dev rigged soldier GLBs, not only the original four: Infantry, Winter, Desert, Medic, Tank Crewman, Pilot, Radio Operator, Field Officer, Paratrooper, Jungle Scout, Navy Sailor and Combat Engineer.
- Eight additional files are checked individually and included in the prepared free-asset bundle. Their shared 17-bone humanoid rig and Idle/Walk/Run clips are stated by the source; the CI job verifies each downloaded file is a non-empty binary GLB.
- Source page and license: https://vinish.dev/free-3d-models/soldiers — CC BY 4.0, attribution required. Direct GLB files are served from https://vinish-models.pages.dev/soldiers/.
- Important: these are generic fictional uniform bases, not authentic ZSU Pixel/Multicam or opposing-faction uniforms. They are not to be represented as faction-accurate without separate uniform materials and visual review.
- The runtime faction identification bands were changed from primitive cylinders to wrapped mesh strips on both upper arms. This is an initial geometry improvement, not a finished cloth-texture art pass. The current colors remain ZSU blue/yellow/green and opposing faction red/white.
- Detailed visual acceptance requirements are in `UNIFORM_AND_IDENTIFICATION_SPEC.md`. The extra models are downloaded into the build asset bundle; assignment as additional playable character choices and Android runtime validation remain pending.


## Faction-specific character candidates — reviewed 2026-12-25

These are source candidates only. Sketchfab pages currently identify downloadable models and licences, but the binary files have not yet been acquired or inspected locally. Do not add them to a playable prefab or claim they are integrated until the exact files have passed the asset gate below.

### ZSU
- **Ukrainian Soldier — doctortex, MM-14**: https://sketchfab.com/3d-models/ukrainian-soldier-94f74f6bdd994733a8a40c7ff088e12f
  - 20.4k triangles; source page describes MM-14 camouflage and a free download; CC BY.
  - Rig, animation clips, UVs, texture maps, commercial-use compatibility and current downloadable file contents still require direct inspection.
- **Ukrainian Soldier — doctortex, MM-14 (second variant)**: https://sketchfab.com/3d-models/ukrainian-soldier-b5d8f735b24c49f7ab5b9cc21af4b229
  - 31.2k triangles; source page describes MM-14; CC BY.
  - Same inspection requirements. Do not assume it is rigged.

### Opposing faction
- **Russian VDV Paratrooper — 42manako**: https://sketchfab.com/3d-models/russian-vdv-paratrooper-c156ef37ab124b74beaace949f8b4edf
  - 18.6k triangles; source page describes Russian VDV re-texture with white arm/leg identification bands; CC BY.
  - Source description says it is a re-texture of doctortex's Russian Soldier. Inspect attribution chain, included textures, rig and animation before use.
- **Russian Soldier — Bzovius**: https://sketchfab.com/3d-models/russian-soldier-66df4b2856194d40a546afe2d1d77cfe
  - 51.9k triangles; CC BY.
  - The listing does not establish a usable humanoid rig or animation set. Treat as a visual candidate only until verified.

### Excluded from the game asset pool
- **Russian VDV Paratrooper — Bucha 2022, 42manako**: https://sketchfab.com/3d-models/russian-vdv-paratrooper-bucha-2022-af3c0fcb708749deb8b94b451758df03
  - Marked CC BY-NC. Non-commercial terms make it unsuitable for this project; do not download or integrate.
- Paid Sketchfab Store models are excluded unless the user explicitly approves spending.

### Required integration gate
1. Obtain the original downloadable file through the source's permitted download flow; do not scrape or bypass access controls.
2. Keep the original file and source licence/attribution record.
3. Inspect in Blender/Unity: mesh, UVs, material maps, skeleton, skin weights, animation clips, scale and orientation.
4. Verify that the ZSU model actually shows MM-14 and that the opposing-faction model is visually distinct; do not merely recolour one side's insignia.
5. If rigging is absent or incompatible, use a compatible rigging workflow only where the source licence permits modification and redistribution.
6. Optimise textures and LODs for Android, then create faction-specific prefabs and test network replication.
7. Keep the generic Vinish.Dev pack as rig/animation base only; never present its fictional uniforms as final ZSU or opposing-faction clothing.


## Scene coverage clarification
The existing Unity Editor scene builder authors terrain, PBR roads, nine settlements, 35 imported building placements, forest/sector cover, 16 capture points, seven networked vehicles and three imported weapon models. The four soldier slots currently use generic Vinish.Dev GLBs for rig/animation testing only; faction-accurate ZSU and opposing-faction uniforms remain pending. See ANDROID_CONTENT_PLAN.md for the audited scene inventory and CI limitations.


## Expanded soldier roster and first faction cloth-material pass — 2026-12-25
- Network soldier visuals now support 12 appearance variants per faction with server-replicated variant selection. The prefab builder loads all 12 already-prepared Vinish.Dev rigged GLBs into both faction rosters.
- The editor material builder generates four separate tileable camouflage fabrics: ZSU digital pixel-inspired, ZSU Multicam-style, opposing field camouflage and opposing Multicam-style. Clothing slot replacement is name-filtered and logs when a model's material slots are not recognised.
- This does not turn the generic Vinish.Dev fictional-uniform meshes into authentic ZSU or opposing-faction uniforms. The procedural Pixel-inspired texture is not a verified exact MM-14 pattern, and Multicam-style is not certified official Multicam. Real source models, insignia, gear details and visual inspection are still required.
- The Unity scene validator now blocks on missing roster entries or any of the four generated faction fabric materials.
