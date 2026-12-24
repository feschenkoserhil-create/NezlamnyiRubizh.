# Tactical world region data

The Unity branch now includes an editor command that creates editable TacticalRegion assets for the initial strategic layout.

## Generate the assets

After opening the Unity project, run:

**Nezlamnyi Rubizh → Build initial region assets**

The command creates or updates assets in `Assets/Game/Data/Regions/`. It is idempotent: running it again updates the same 16 assets rather than creating duplicates.

## Initial layout

The 16 region records include:
- Kyiv, Zaporizhzhia, Kharkiv, Dnipro and Lviv;
- Huliaipole and Berdiansk as their own named sectors;
- Donetsk and Luhansk;
- three border sectors;
- exactly four fictional occupier-side regions.

Coordinates are local metres on the current 2 km procedural terrain foundation. They are fictional gameplay layout coordinates, not GPS coordinates or a geographically accurate map. Capture radii and starting control are editable per asset.

## Current limits

This is strategic region data, not finished 3D settlement art. It does not create buildings, roads, terrain textures, landmarks, vegetation, destructible environments, spawn transforms, capture-point scene objects or a playable scene. Those require real licensed models and scene/prefab integration. No generated placeholder buildings or primitive soldiers are presented as finished content.

The current squad roster default has been raised to 25 squads per faction, four members each. That provides room for 100 roster entries per faction in the data model, but it is not evidence of 100-player server performance. Network load testing remains mandatory.