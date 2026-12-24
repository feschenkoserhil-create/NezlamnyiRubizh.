# Незламний рубіж — Unity 3D foundation

Separate Unity 6 project line. The old Godot prototype is preserved and is not the Unity game.

## Latest engineering checkpoint
- `NetworkPlayerSetup` now explicitly leaves `ThirdPersonMotor` and `NetworkThirdPersonInputRelay` under the relay's control. This prevents an owner-only behaviour list from disabling server-side movement simulation for remote players, regardless of NGO component callback order.
- `NetworkVehicleController` rejects NaN/Infinity driving input before it reaches server-side vehicle physics; removed unused horn state.
- GitHub Actions run #43 (`51679794414`) reached the Unity Android preflight and stopped because the `UNITY_LICENSE` repository secret is empty/missing. The build step was skipped; no APK was produced. The branch also still has no authored `.unity` scene, which is a separate build blocker.
- These source changes are committed, but they have not been compiled in Unity or runtime-tested. Do not treat this checkpoint as a working APK.

## Implemented source foundations
- Unity 6 / URP project package manifest, Netcode for GameObjects, Unity Transport and glTFast 6.21.0 for GLB model import.
- Deterministic 2 km procedural terrain mesh with vertex-colour surface and collision mesh.
- Host/client session entry point (requires a configured NetworkManager, transport and registered player prefab in a real scene).
- Server-side spawn coordinator for automatically spawned NGO player objects, with faction-specific spawn arrays, fallback point and least-occupied-point selection; accepted faction changes now request a matching respawn.
- Server-managed replicated squad roster: automatically assigns connected players to the least-populated four-player squad per faction, removes disconnected players, and refreshes membership when faction selection changes.
- Server-authoritative sector capture uses connected network player objects, faction advantage, capture progress and defender recovery; sectors change control only after full capture.
- Replicated push-to-talk radio state: tap toggles transmit on/off and all clients receive the state. This is a radio-state hook only; voice audio transport still requires a voice service.
- Third-person CharacterController motor with keyboard-axis fallback, sprint, jump and animator parameters.
- Server-authoritative movement input relay: the owning client forwards movement, sprint, jump and camera yaw; the server rate-limits and validates input before simulating the CharacterController. The player prefab must include `NetworkThirdPersonInputRelay`, and its `NetworkTransform` must be configured for server authority. This source change has not yet been compiled or tested with two clients.
- Owner-only tactical HUD source (`NetworkTacticalHud`) displays faction/callsign, squad number and roster, health, ammunition and the nearest spawned sector's control pressure. It now also draws a live top-left minimap with nearby network players and sector markers (north-up, 1.8 km view). It uses Unity IMGUI and must be attached to the player prefab.
- Soldier visual binding (`NetworkSoldierVisuals`) now selects one of four authored model slots (ZSU/occupier × male/female), instantiates the selected rig as a local visual child, connects its Animator to `ThirdPersonMotor`, and replicates validated body-type selection from the owning client. It intentionally does not create a capsule/primitive fallback. The four model prefab references are still empty until licensed GLB/FBX soldier assets are imported and configured.
- Reusable Android UI components: virtual joystick, sprint/jump touch actions, continuous fire/reload touch buttons and drag-to-look camera area (must be wired into a Canvas/EventSystem in the game scene).
- Third-person follow camera with shoulder offset and obstruction sphere-cast.
- Server-replicated ZSU/occupier faction identity and callsign; configure the faction on the server before spawning the player NetworkObject.
- Owner-validated network faction selection (`NetworkFactionSelection`): ZSU is the default; the server validates ZSU/occupier requests and replicates the selected faction.
- Weapon input bridge routes fire/reload to the server-authoritative network weapon when present; the older local weapon remains only as an offline prototype.
- Server-authoritative network infantry weapon component: server-controlled fire cadence, magazine/reserve ammunition, reload completion, camera-directed server raycast and faction-aware damage. Dead players are now rejected for firing/reloading. Attach it to the owned player NetworkObject and call RequestFire/RequestReload from the input layer.
- Server-controlled player respawn (`NetworkPlayerRespawn`) waits a configurable delay after death, clears movement/jump state, asks the scene spawn coordinator to place the player at a faction spawn, and restores server health. The HUD displays a death/respawn overlay. Requires `CombatHealth.destroyOnDeath = false`, `NetworkPlayerRespawn` on the player prefab and a configured scene spawn coordinator. This code is not yet runtime-tested.
- Server-authoritative network vehicle controller: validated driver entry/exit, networked seat parenting, rate-limited driver controls, server-side WheelCollider simulation, disconnect cleanup and replicated horn. Real vehicle mesh, seat anchors, wheel colliders and audio sources are still required.
- The tactical-world scene bootstrapper generates 16 region assets and networked sector capture points on the procedural terrain, with Ukrainian names and exactly four fictional occupier regions. These are strategic control points only, not realistic settlements.
- Added `Nezlamnyi Rubizh/Build Tactical World Scene` editor command (`Assets/Game/Editor/TacticalWorldSceneBootstrap.cs`). It creates/updates 16 named region ScriptableObjects (including all nine requested Ukrainian locations and exactly four fictional occupier regions), a region catalog, visible networked sector capture points, a 2 km terrain scene, lighting/fog, faction spawn transforms aligned to terrain height, NetworkManager + UnityTransport, a shared network squad roster and the session/spawn controllers, then adds the scene to Build Settings. It deliberately does not invent a capsule soldier. The command has been committed but cannot be run or validated without a licensed Unity Editor environment.

## Android size target
The complete installed game is planned for approximately 1.2–1.8 GB of real content. The content groups, budget and delivery constraints are documented in `ANDROID_CONTENT_PLAN.md`. This is a production target, not the measured size of an existing build; no asset packs or APK/OBB have been built yet. For direct APK distribution, the large content is planned as APK + OBB; for Google Play, use AAB + Play Asset Delivery.

## Honest status — not a playable game or APK yet
This branch is a source-code foundation, not a playable build. No soldier model binaries have been imported yet; `NetworkSoldierVisuals` is only the binding layer and its four prefab slots still need real rigged model assets; no finished Ukrainian settlement/map or authored 3D environments; scene bootstrapper exists but has not been run in Unity; no committed generated scene or player prefab; mobile HUD code exists but has not been attached to a player prefab or tested; spawn coordinator still needs scene spawn transforms and a registered NetworkManager player prefab; faction-selection UI is not yet wired; no deployed public dedicated server; radio voice audio is not yet transported; no two-phone test; no verified Android APK. The terrain is procedural and is only a technical foundation, not a finished realistic world. Unity compilation and runtime behavior have not been verified in this environment; the network scripts still require an in-editor compile and two-client runtime test. The older InfantryWeapon component is a local prototype; use NetworkInfantryWeapon for networked damage.

## Next build order
1. Run `Nezlamnyi Rubizh/Build Tactical World Scene` in Unity, compile/import, then create and configure the real player prefab with `CombatHealth.destroyOnDeath = false` and `NetworkPlayerRespawn`; configure the player prefab with NetworkObject, server-authoritative NetworkTransform, ThirdPersonMotor, NetworkThirdPersonInputRelay and NetworkTacticalHud; configure vehicle prefabs with NetworkVehicleController and seat/exit transforms; build the region assets and scene capture points; then create a playable scene with NetworkManager, transport and registered player prefab.
2. Add verified free/licensed rigged human assets, then animate and validate them on device. No paid assets or credits without approval.
3. Build the Ukrainian tactical map and settlements.
4. Add authored vehicle/soldier assets, animation, weapon presentation/audio, weather and full mobile HUD/radio.
5. Deploy authoritative dedicated servers; test two Android devices and load-test toward the 80–100 player target.
6. Produce and verify a directly installable Android APK.

Design target remains online-first ZSU vs occupiers, ZSU selection, male/female characters, realistic equipment, Ukrainian city/sector map, vehicles, squad/minimap and toggle radio.


## Soldier asset integration checkpoint
A suitable free model source has been identified: Vinish.Dev's 12 rigged GLB soldiers (CC BY 4.0), sharing a 17-bone humanoid rig with Idle/Walk/Run clips. The pack contains generic fictional uniforms and no weapons or real unit insignia, so it can be used as a base only after recolouring and adding the game's own equipment/markings. Attribution must be included in the game credits. Source: https://vinish.dev/free-3d-models/soldiers

Important: the models are not yet downloaded, imported or assigned to the player prefab. No visual integration or animation has been tested in Unity. The asset source is a verified candidate, not an included game asset.
