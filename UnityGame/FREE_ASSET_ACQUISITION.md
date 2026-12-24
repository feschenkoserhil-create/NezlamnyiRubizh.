# Free 3D content acquisition — verified candidates

This list records assets that have been checked for an explicit free-use licence. Listing an asset here does **not** mean it has been downloaded, imported, adapted or tested.

## Infantry

- **Vinish.Dev — Soldiers pack**: 12 rigged GLB characters, shared 17-bone humanoid skeleton, Idle/Walk/Run clips, approx. 0.98–1.5 MB each. CC BY 4.0; credit is required. Generic fictional uniforms only; no weapons or real service insignia. Recolour and add the game's own equipment/markings before release.
- Page: https://vinish.dev/free-3d-models/soldiers
- ZIP: https://vinish-models.pages.dev/soldiers/soldiers.zip
- Unity import path recommended: add the free glTFast package, import GLB, verify humanoid avatar and animation clips, create four prefab variants (ZSU/occupier × male/female), and assign them to `NetworkSoldierVisuals`.

## Weapons

- **tevy — Assault Rifle**: generic original carbine, 38,446 triangles, three LODs, named moving parts (charging handle, bolt, trigger, selector, magazine). CC0 1.0. Use as the first rifle presentation candidate; it is not a licensed depiction of a specific service weapon.
- Page: https://tevy.dev/models/assault-rifle
- Pinned GLB: https://tevy.dev/models/assault-rifle/v1/lod0.glb
- **3DAssets.dev — Attacker Assault Rifle**: 4,008 triangles, two animation clips, CC0 1.0. Lower-detail fallback/secondary weapon candidate.
- Page: https://3dassets.dev/assets/tactical-shooter-hill-town-attacker-assault-rifle-b84190ac
- GLB: https://cdn.3dassets.dev/assets/27550/v1/model.glb
- The existing `NetworkInfantryWeapon` is gameplay logic only; it still needs a visible model, hand socket, muzzle, reload/fire presentation, sounds and Android input wiring.

## Vehicles

- **tevy — Tracked Infantry Fighting Vehicle**: 54,416 triangles, three LODs, turret/gun/hatches/ramp/wheels as named moving parts, CC0 1.0.
- Page: https://tevy.dev/models/tracked-infantry-fighting-vehicle
- Pinned GLB: https://tevy.dev/models/tracked-infantry-fighting-vehicle/v1/lod0.glb
- **tevy — Military Utility Vehicle**: 4x4 utility vehicle, CC0 1.0; see https://tevy.dev/models/military-utility-vehicle
- The vehicle controller already exists, but a downloaded model still needs correctly aligned WheelColliders, Rigidbody mass/COM, seat/exit anchors, LODs, audio and multiplayer testing.

## Environment props

- **3DAssets.dev — Tanks, Military Vehicles and Field Camp**: 74 GLB models, 3.5 MB total, CC0 1.0; includes vehicles, field structures, fortifications and supplies. Useful as props, not as a finished Ukrainian city or map.
- Page: https://3dassets.dev/packs/armoured-column-and-field-camp
- Starter scene: https://cdn.3dassets.dev/assets/23739/v1/model.glb
- The pack is a candidate for a later scene dressing pass. Inspect the individual models and performance before adding to Android.

## Integration rules

1. Do not spend money, buy credits or use a paid subscription.
2. Preserve each asset's exact licence and required attribution in the game's credits.
3. Keep source downloads and original files in a clearly named third-party folder.
4. Do not claim assets are integrated until the binary files are in the repository, imported in Unity, and visible in a real scene.
5. Before release, verify model scale, rig, materials, animation, LODs, colliders, draw calls and Android memory use.
