# Android storage and downloadable content budget

## Product target

The full installed game target is **15–20 GB** on Android. This is a storage budget for real, usable game content—not a target for the APK file and never a target to satisfy with padding, duplicate archives, unused textures, or arbitrary files.

The APK must remain a small installer/bootstrap. Large world content is delivered as independently verifiable downloadable packs after installation. A player must be able to install and launch the base game without downloading every optional high-resolution pack.

## Delivery layout

| Pack | Planned installed budget | Contents |
|---|---:|---|
| Base game | 2–3 GB | Unity runtime, core gameplay, networking, essential map, starter soldier, essential weapons/vehicles, low/medium texture mip levels, UI and audio |
| World and settlements | 4–5 GB | Terrain regions, city/rural building variants, roads, vegetation, environmental props, collision and navigation data |
| Military content | 3–4 GB | Soldier/faction variants, equipment, weapons, wheeled/tracked vehicles, aircraft, weapon/vehicle audio and animations |
| High-definition upgrade | 4–6 GB | Optional high-resolution PBR textures, additional material variants, high-detail meshes and high-quality audio |
| Expansion reserve | 2 GB | Future map sectors, seasonal environments and additional gameplay assets |
| **Total target** | **15–20 GB** | Real game content across the base install and optional packs |

These are planning envelopes, not claims that the packs already exist or have been built. The current verified resource archive is a separate, smaller deliverable; its measured size must be reported as-is.

## Android delivery rules

1. Keep the APK separate from large content archives. Do not embed the entire 15–20 GB library in the APK.
2. Split downloadable content into independently versioned packs, each below the hosting provider's single-artifact limit. Use multiple artifacts/releases or a dedicated object store; never assume one GitHub Actions artifact can hold the whole game.
3. Base game must include a playable low/medium quality world. HD content is optional and downloaded only when selected.
4. Use Unity Android texture compression (ASTC where supported), mipmaps and LODs. Keep original source maps out of runtime bundles unless the build pipeline explicitly needs them.
5. Each pack needs a manifest with pack ID, version, byte size, SHA-256, file inventory, license/attribution, and dependencies. Verify hashes before installation and after download.
6. Avoid duplicate content across packs. Shared assets belong in the base/common pack and are referenced by stable IDs.
7. Provide pause/resume, retry, free-space checks, Wi-Fi-only preference, and a clear per-pack download size before downloading.
8. Do not mark a pack complete until its actual files, checksums, Unity import/build result and runtime references have been validated.

## Current verified state (26 December 2026)

- Thirty distinct ambientCG 4K CC0 PBR material sets are defined in the existing pipeline.
- The current downloadable resource artifact previously measured 2.99 GB. This is not a 15–20 GB game and is not an APK.
- The Unity Android build is still blocked until the repository owner adds the Unity Personal license secret `UNITY_LICENSE`. Do not claim a playable Android build or runtime-validated asset packs before that build succeeds.

## Acceptance criteria for the 15–20 GB target

- Sum of unique, installed, referenced game assets across all required and optional packs is between 15 and 20 GB.
- Each file is referenced by a scene, prefab, gameplay system, or documented optional content feature.
- Duplicate-file and unused-asset audits pass.
- Every downloadable pack passes inventory, license, size and SHA-256 checks.
- Base install launches without optional packs; missing optional packs show a clear download action rather than broken references.
- Android build, install, first launch, pack download, offline relaunch and in-game streaming are smoke-tested on a real Android device.

Until every criterion passes, report the current measured size and the remaining gap; do not report the target as achieved.
