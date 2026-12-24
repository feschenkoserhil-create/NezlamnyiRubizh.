# Android content size and delivery plan

This is a production target, not a claim about the current build. The repository does not yet contain the art assets listed below and no APK/AAB has been built.

## Size target

Target the complete installed game content at approximately **1.2–1.8 GB** after the full content download. The actual download size will depend on texture/audio compression and device-specific texture formats. Do not add padding files or duplicate assets to reach a number: every byte must be real game content.

Indicative content budget (planning estimates, not measured files):

| Content group | Installed budget |
|---|---:|
| Main Ukrainian tactical world, terrain materials, roads, vegetation and landmarks | 300–450 MB |
| Buildings and settlement kits (urban, village, industrial, damaged variants) | 250–350 MB |
| Soldier models, faction uniforms, equipment, rigs and animation clips | 100–160 MB |
| Vehicles and their materials, interiors, wheels and damage variants | 120–180 MB |
| Weapons, attachments, first-person/third-person presentation and effects | 60–100 MB |
| Environment, weapon, vehicle, radio and UI audio | 100–160 MB |
| UI, icons, localization, shaders, lighting probes and miscellaneous content | 40–70 MB |
| **Total indicative content** | **970 MB–1.47 GB** |

The target range is a planning envelope. It must be revised using actual imported asset sizes and Android build reports. Higher fidelity may increase it; texture/mesh/audio optimization may reduce it without reducing visual quality.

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
