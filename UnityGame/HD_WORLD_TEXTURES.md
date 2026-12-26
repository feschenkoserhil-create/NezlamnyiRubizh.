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

All materials are CC0 1.0 from ambientCG. Each archive is ZIP-tested before extraction, and the pipeline checks that every material contains real JPEG maps. The high-detail source library must contain at least 1.7 GB of extracted maps; the complete game-resource archive must remain between 1.8 GB and 7 GB. No filler files or duplicated archives are used to meet the size target.

The source library is retained at full 4K quality. Unity's Android texture importer builds ASTC-compressed, mipmapped textures; devices use the existing 1K ground maps for normal rendering and stream high-detail maps as needed. Do not load the entire 4K library into GPU memory at once.

Source and license: https://ambientcg.com/ — CC0 1.0.
