# Незламний рубіж — Unity 3D foundation

This is a separate Unity 6 project line. The old Godot prototype is preserved and is not used as the Unity game.

## Current contents
- Unity 6 project/package foundation (URP, Netcode for GameObjects, Unity Transport, Input System).
- Deterministic 2 km procedural terrain mesh generator with terrain collider and vertex-colour surface.
- Explicit host/client session entry point using Unity Netcode + Unity Transport.

## Important status — not a playable game yet
This foundation does **not** yet contain authored soldier/vehicle/building models, animation rigs, a finished map, combat, mobile HUD, deployed internet servers, or a verified Android APK. A successful Unity project import/build and two-device multiplayer test are still required. Do not describe this snapshot as the finished game.

## Planned build order
1. Import and compile the Unity project; create a real game scene and validate terrain rendering on Android.
2. Integrate licensed/free realistic human and vehicle assets with rigged animations; verify their licences and avoid paid assets/credits without approval.
3. Build the Ukrainian tactical map and settlements.
4. Add third-person movement, weapons, vehicles, sound, weather and mobile controls.
5. Configure authoritative dedicated servers, test two Android devices, then load-test toward the 80–100 player target.
6. Produce and verify a directly installable Android APK.

The intended game design remains ZSU vs occupiers, ZSU player selection, male/female characters, realistic equipment, Ukrainian city/sector map, vehicles, squad/minimap, toggle radio and online-first gameplay.
