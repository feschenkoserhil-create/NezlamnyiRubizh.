# Android content size and delivery plan

This is a production target, not a claim about the current build. The repository does not yet contain the art assets listed below and no APK/AAB has been built.

## Size target

Target the complete installed game content at **15–20 GB**, with an absolute project ceiling of **27 GB**. The 1.12–1.47 GB table below is only the initial content subset, not the complete game target. The actual installed size depends on Android texture/audio compression and device-specific formats. Do not add padding files or duplicate assets to reach a number: every byte must be real, referenced game content.

Indicative content budget (planning estimates, not measured files):

| Content group | Installed budget |
|---|---:|
| Main Ukrainian tactical world, terrain materials, roads, vegetation and landmarks | 350–450 MB |
| Buildings and settlement kits (urban, village, industrial, damaged variants) | 280–350 MB |
| Soldier models, faction uniforms, equipment, rigs and animation clips | 120–160 MB |
| Vehicles and their materials, interiors, wheels and damage variants | 140–180 MB |
| Weapons, attachments, first-person/third-person presentation and effects | 70–100 MB |
| Environment, weapon, vehicle, radio and UI audio | 110–160 MB |
| UI, icons, localization, shaders, lighting probes and miscellaneous content | 50–70 MB |
| **Initial subset only** | **1.12–1.47 GB** |

The initial-subset range is a planning envelope, not the complete 15–20 GB target. It must be expanded with real, referenced world, settlement, military, vehicle, animation, audio and optional HD content, then revised using actual imported asset sizes and Android build reports. The 27 GB ceiling is a hard maximum, not a size goal.

## Delivery formats

- **Direct APK distribution:** use a small install APK plus an Android expansion file (OBB) for the large content. The APK and OBB must be delivered together, with an installer/readme that puts the OBB in the correct Android expansion directory. A single monolithic APK is not the preferred route for a game of this size.
- **Google Play distribution:** build an Android App Bundle (AAB) and use Play Asset Delivery (PAD) asset packs. This is the supported route for install-time/fast-follow/on-demand content packs; PAD is served through Google Play, not as a standalone APK download.
- Do not claim that a PAD AAB can be installed by tapping it like an APK. Do not promise that a lone APK contains all >1 GB of assets when the build actually uses OBB or PAD.

## Content grouping

1. **Core install:** executable, boot scene, login/session UI, player controller, minimal HUD, initial region, essential shaders and fallback assets.
2. **World pack:** high-resolution terrain tiles, roads, settlements, buildings, vegetation, decals and region-specific ambience.
3. **Combat pack:** ZSU and occupier character sets, rigs, animations, uniforms, equipment, weapons, projectiles and impact effects.
4. **Vehicles pack:** vehicle meshes, interiors, wheel/physics presentation, engine/horn/impact audio.
5. **Audio/localization pack:** radio/UI/ambience/voice assets and Ukrainian text/audio resources.

## Acceptance checks before calling it complete

- Record actual APK, OBB/AAB, asset-pack and installed-size measurements from a release build.
- Verify every pack is present, has a manifest/hash, and can be loaded after a clean install.
- Test a clean install and first launch on a real Android phone, including interrupted/continued content download where applicable.
- Confirm the game can enter the online session after content initialization.
- Keep low-memory Android devices in mind: stream world regions and avoid loading the entire world into RAM at once.
- No dummy files, copied duplicates or arbitrary padding to inflate size.


## Existing Unity scene 3D coverage — audited 2026-12-25

The Unity scene builder is already implemented in Assets/Game/Editor/TacticalWorldSceneBootstrap.cs; do not replace it with a new placeholder scene. Its build pass calls the existing world, settlement, authored-building, environment and network-prefab builders.

### Scene content authored by the current builder
- Tactical terrain: 2,048 m square, 128 resolution, generated from a deterministic seed; ground PBR materials use CC0 Grass002, Ground002 and Asphalt016 color/normal maps.
- Roads: five connected arterial road strips with gravel shoulders, conforming to terrain height.
- Settlements: nine named city/town districts (Kyiv, Zaporizhzhia, Kharkiv, Dnipro, Lviv, Huliaipole, Berdiansk, Donetsk, Luhansk) plus three rural hamlets.
- Imported architecture: 35 placements using seven CC0 GLB building types, each with collision meshes and high/low LOD groups.
- Environment: seven forest patches with 280 procedurally meshed pine trees; sector cover at each of 16 capture points.
- Vehicles: seven networked placements (three utility 4x4s, two quad bikes, one dune buggy, one motorcycle/sidecar) using the current network vehicle prefab builders.
- Weapons: assault rifle, DMR and pump shotgun GLB models are downloaded by CI and assigned to the player visual prefab.
- Infantry: 12 rigged generic Vinish.Dev soldier GLBs are prepared in the free asset bundle. Four are currently assigned to ZSU/occupier male/female slots for rig/animation testing only. They are not faction-accurate uniforms and must not be represented as final.
- Runtime systems already wired by the scene bootstrap: NetworkManager/UnityTransport, player spawn coordinator, squad roster, match director, session UI, Android HUD and touch controls.

### Build/verification truth
- Run #200 successfully completed prepare-free-assets and uploaded the free asset bundle; its Android job still stopped at the explicit missing UNITY_LICENSE secret check. Thus the asset downloads and archive checks passed, but Unity Editor import, scene serialization, Android APK build and device testing were not reached.
- The generated scene is authored by the Editor bootstrap at build time. A successful source-code commit or successful asset-preparation job alone is not proof that the Unity-generated .unity scene, prefabs or APK have been produced and tested.
- Next integration priorities: acquire the permitted downloadable ZSU MM-14 and separate opposing-faction source files; inspect their actual rig/UV/material/license contents; replace the four generic character slots; then run Unity Editor import, scene build, validator, Android build and on-device visual/performance checks.


## Expanded infantry roster — 2026-12-25
The existing network soldier prefab builder now imports the complete 12-model rigged pack into two separately replicated faction rosters (12 ZSU appearance slots and 12 opposing-faction appearance slots). Server chooses a default variant per connected owner and validates requested changes. Four procedural cloth material assets are generated for ZSU digital pixel / Multicam-style and opposing field / Multicam-style palettes. The validator checks roster population and material assignment. This is a functional first pass only: generic source meshes and procedural patterns are not proof of authentic MM-14 or official Multicam uniforms. Actual mesh material slots, gear, patches, proportions and Android appearance remain to be visually inspected.
