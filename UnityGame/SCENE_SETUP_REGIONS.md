# Scene setup: tactical regions and capture points

## Build the region data

1. Open the Unity project.
2. Run `Nezlamnyi Rubizh → Build initial region assets`.
3. Confirm that 16 `TacticalRegion` assets exist in `Assets/Game/Data/Regions/`.

## Place networked capture points

1. Add a `TacticalWorldGenerator` to the active scene and generate its terrain mesh.
2. Run `Nezlamnyi Rubizh → Build sector capture points in active scene`.
3. Save the active scene. The builder creates one scene `NetworkObject` and `SectorCapturePoint` for each region asset, using its local map coordinates and capture radius.
4. Add a configured `NetworkManager` and `UnityTransport` to the scene. Scene NetworkObjects are expected to be spawned by NGO scene management when the scene is loaded through the configured network session.

The builder is repeatable: it replaces the generated `TacticalSectors_Generated` root instead of accumulating duplicate points.

## Important limits

The procedural terrain is still a 2 km heightfield foundation. These are strategic control points, not realistic towns or a finished map. No roads, buildings, bridges, landmarks, foliage, urban layouts, destruction, or terrain material texture set are generated. Capture points must be visually dressed with real licensed assets before the map can be considered finished.

Do not use the generated scene as evidence that the game is ready to play. Unity compilation, scene validation, network host/client testing and Android device testing remain outstanding.