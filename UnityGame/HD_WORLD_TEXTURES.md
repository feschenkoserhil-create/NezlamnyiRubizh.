# High-detail world material pack

The Android resource pipeline acquires thirty complete 4K-JPG PBR material sets from ambientCG into `Assets/Game/Textures/HDWorld`:

**Concrete and asphalt**
- Concrete049, Concrete004, Concrete011, Concrete022, Concrete023, Concrete040, Concrete047A
- Road001, Asphalt016

**Brick and masonry**
- Bricks004, Bricks010, Bricks101, Bricks106B, Bricks108A, Bricks031, Bricks105

**Ground, paving and tile**
- Ground107, PavingStones102, PavingStones143, PavingStones146, PavingStones010
- Tiles001, Tiles140, Tiles143

**Metal and wood**
- Metal001
- Wood001, Wood075, Wood092, Wood093, Wood003

## In-game use

All thirty sets are assigned to actual generated world materials by `TacticalSettlementBuilder`:
- 2 asphalt/gravel road and shoulder surfaces;
- 18 concrete, brick, metal and timber wall finishes;
- 10 tile, paving, slate and timber roof finishes.

The nine named cities and three rural hamlets select from these material variants when their building meshes are generated. The 2 km terrain mesh also receives a separate CC0 grass albedo and tangent-space normal material through `TacticalTerrainSurfaceBuilder`. Roads use 1K CC0 asphalt/ground maps as their fallback/detail source while the 4K maps supply the final road/building PBR variants.

All materials use color/albedo maps in sRGB and normal/roughness/metalness/height data in linear space. The Unity importer builds mipmapped ASTC-compressed Android textures; it does not load the original 4K JPGs as raw GPU textures at runtime.

The source library must contain at least 1.7 GB of extracted maps across exactly 30 distinct material sets; the complete game-resource archive must remain between 1.8 GB and 7 GB. The workflow verifies ZIP integrity, map presence, imported textures, assigned material references, material count, byte sizes and SHA-256. No filler files or duplicated archives are used to meet the size target.

Source and license: https://ambientcg.com/ — CC0 1.0.
