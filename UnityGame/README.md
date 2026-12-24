# Незламний рубіж — Unity 3D foundation

Separate Unity 6 project line. The old Godot prototype is preserved and is not the Unity game.

## Implemented source foundations
- Unity 6 / URP project package manifest, Netcode for GameObjects and Unity Transport.
- Deterministic 2 km procedural terrain mesh with vertex-colour surface and collision mesh.
- Host/client session entry point (requires a configured NetworkManager and transport in a real scene).
- Third-person CharacterController motor with keyboard-axis fallback, sprint, jump and animator parameters.
- Reusable Android UI components: virtual joystick, sprint/jump touch actions and drag-to-look camera area (must be wired into a Canvas/EventSystem in the game scene).
- Third-person follow camera with shoulder offset and obstruction sphere-cast.
- ZSU/occupier faction identity and friendly-faction check.

## Honest status — not a playable game or APK yet
No authored soldier, vehicle or building models; no rigged animation assets; no finished Ukrainian settlement/map; no weapon/combat implementation; no mobile HUD; no deployed public dedicated server; no two-phone test; no verified Android APK. The terrain is procedural and is only a technical foundation, not a finished realistic world. The scripts have not yet been compiled in Unity in this environment.

## Next build order
1. Compile/import and create a playable scene; verify terrain and controller on Android.
2. Add verified free/licensed rigged human assets, then animate and validate them on device. No paid assets or credits without approval.
3. Build the Ukrainian tactical map and settlements.
4. Add weapons, vehicles, audio, weather and full mobile HUD/radio.
5. Deploy authoritative dedicated servers; test two Android devices and load-test toward the 80–100 player target.
6. Produce and verify a directly installable Android APK.

Design target remains online-first ZSU vs occupiers, ZSU selection, male/female characters, realistic equipment, Ukrainian city/sector map, vehicles, squad/minimap and toggle radio.
