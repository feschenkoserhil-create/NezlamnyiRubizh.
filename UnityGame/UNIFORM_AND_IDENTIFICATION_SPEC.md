# Soldier uniforms and faction identification

This is the visual acceptance specification for the player and replicated soldier characters.

## ZSU
- Field uniform variants: Ukrainian Pixel and Multicam. These must be real fabric patterns on the uniform UVs, not a flat green tint.
- Correct military silhouette: combat shirt/trousers, plate carrier, helmet, boots, gloves, knee protection and modular pouches.
- Faction tape: blue, yellow or green cloth wraps on the sleeves. A selected tape colour must be consistent for that player and visible to every network client.
- Optional role equipment: radio set and antenna, medic pouch/medical armband, engineer tools and backpack. Medical markings are separate from faction tape.

## Occupier faction
- Separate field-uniform and Multicam-style variants; do not reuse ZSU insignia or ZSU tape colours.
- Faction tape colours are red or white only.
- Separate material palette, helmet/vest/pouch setup and silhouette details from the ZSU character.

## Tape and cloth construction
- Identification tape must wrap around the arm geometry, follow the arm bone and remain attached during animation.
- It must read as matte woven cloth with visible edges, not a floating UI label, flat decal, glossy plastic ring or oversized primitive.
- The current runtime implementation creates wrapped low-poly mesh strips on both upper arms and replicates the faction identity from the server. A final art pass still needs a fabric weave/edge texture and in-game scale review.

## Per-player appearance and online replication
- Body type and faction are server-authoritative and visible to all connected clients.
- Extend the same server-authoritative appearance profile to uniform pattern, tape colour, helmet, vest, backpack and role equipment before exposing a customization menu.
- Save the selected appearance with the player profile; late joiners must receive the same appearance state.
- Never let a client choose the opposing faction's identification colours.

## Faction-specific downloadable candidates (not yet integrated)

- ZSU MM-14 candidates: doctortex models at Sketchfab IDs `94f74f6bdd994733a8a40c7ff088e12f` (20.4k triangles) and `b5d8f735b24c49f7ab5b9cc21af4b229` (31.2k triangles), both listed CC BY. Rig/animations/material files still need inspection.
- Opposing-faction candidate: 42manako Russian VDV retexture at `c156ef37ab124b74beaace949f8b4edf` (18.6k triangles), listed CC BY; it is described as based on the doctortex Russian Soldier and has white arm/leg bands. Verify attribution chain and files before use.
- Bzovius Russian Soldier (`66df4b2856194d40a546afe2d1d77cfe`, 51.9k triangles), listed CC BY; rig status is unverified.
- The separate 42manako Bucha 2022 VDV model is CC BY-NC and is explicitly excluded from this project.
- Source candidates are not integrated assets. No playable faction prefab is approved until the exact model files, licence text, rig, animations, UVs and textures are inspected.

## Asset/license notes
- The current free Vinish.Dev soldier pack is generic fictional military clothing, not authentic Ukrainian Pixel/Multicam or real opposing-force uniforms. It is a rigged animation-ready base only.
- Vinish.Dev models are CC BY 4.0 and require attribution in the game credits. Do not describe them as faction-accurate until custom uniform materials and insignia have been authored and reviewed.
- Do not purchase assets, subscriptions or credits. Use free resources only unless the user explicitly approves spending.

## Acceptance checks before calling this finished
1. Inspect the imported soldier models in Unity at real scale and confirm the humanoid skeleton and Idle/Walk/Run clips.
2. Review ZSU Pixel, ZSU Multicam and opposing-faction variants separately in a side-by-side scene.
3. Inspect arm tape from close and gameplay camera distances while walking, running, crouching and aiming.
4. Verify the same faction, uniform and tape appear on a second connected client and after late join.
5. Profile Android memory, draw calls and frame time with a full squad; use LODs and shared materials where needed.


## Expanded soldier roster implementation — 2026-12-25
- The network player visual now supports a replicated appearance variant index and separate 12-entry rosters for ZSU and opposing faction. Server assigns a default variant based on the owning client's ID so nearby players do not all render as the same model; the owner can request a validated roster index through the server RPC.
- The player prefab builder loads the full 12-model free Vinish.Dev pack into both faction rosters: Infantry, Winter, Desert, Medic, Tank Crewman, Pilot, Radio Operator, Field Officer, Paratrooper, Jungle Scout, Navy Sailor and Combat Engineer.
- Four separate procedural fabric materials are generated: ZSU MM-14-inspired digital pixel pattern, ZSU Multicam-style organic pattern, opposing-faction field pattern, and opposing-faction Multicam-style pattern. The material pass only replaces renderer slots whose material names identify clothing/fabric; it logs a warning if no clothing slot is recognised.
- These are a first roster/material implementation, not final authentic clothing. The Vinish meshes are generic fictional uniforms; generated pixel/organic patterns are not certified exact MM-14 or official Multicam artwork. Helmets, plate carriers, pouches, boots, patches and body silhouettes still require model-specific inspection and material-slot assignment. Do not mark the uniform acceptance gate complete until side-by-side in-game review confirms it.
- The Unity validator now requires all 12 models in both faction rosters and all four faction fabric materials.

- Roster qualification: the current 12-model arrays provide the expanded male/role appearance roster; female appearance still uses the existing dedicated female model slot for each faction. The 12-pack is not verified as 12 distinct female-compatible bodies. A matching female roster is a separate art task, not to be faked by reusing male meshes.
- The current 12-pack includes specialist silhouettes (tank crew, pilot, sailor) as well as infantry roles. Do not present every slot as a standard rifle infantryman; role-specific equipment and spawn/loadout restrictions need to match the character.
