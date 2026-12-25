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
