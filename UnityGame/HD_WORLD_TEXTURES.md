# High-detail world material pack

The Android resource pipeline now acquires ten complete 4K-JPG PBR material sets from ambientCG into `Assets/Game/Textures/HDWorld`:

- Concrete049, Concrete004, Concrete011, Concrete022
- Bricks004, Bricks010
- PavingStones102, PavingStones143
- Ground107
- Asphalt016

These are CC0 1.0 materials from ambientCG. Each downloaded archive is ZIP-tested before extraction. The pipeline verifies that each material contains JPEG texture maps and checks that the extracted HD library exceeds 700 MB. The final combined game-resource archive (models, animation clips, standard ground maps and HD PBR maps) is required to exceed 1,000,000,000 bytes before it can be published or passed to the Android build job.

The HD set is a genuine optional-quality source library. Android devices should use the existing 1K ground set for normal mobile rendering and load 4K maps only for high-detail tiers or close-up assets; loading all 4K maps into GPU memory at once is not appropriate for ordinary phones.

Source and license: https://ambientcg.com/ — CC0 1.0.
