# «Незламний рубіж» — вимоги та аудит реалізації

Остання перевірка гілки: `unity-3d-foundation`. Це аудит вихідного коду й інструментів редактора, а не підтвердження готової гри.

## Незмінні вимоги користувача

- Повноцінна реалістична 3D-гра для Android, фінально — встановлюваний APK.
- Основний режим — онлайн із реальними гравцями; цільова місткість до 100 гравців у кімнаті. Ліміт у конфігурації сам по собі не доводить таку продуктивність.
- Відчуття Arma 3 + PUBG Mobile: третя особа, великий тактичний світ, людські моделі, зброя, транспорт, фізика й мобільне керування.
- Фракції: українська сторона (ЗСУ та СБУ як окремі підрозділи однієї дружньої сторони) проти окупантів; ЗСУ — стандартний вибір. Поліцію й ДСНС не повертати.
- Українська сторона мапи: Київ, Запоріжжя, Харків, Дніпро, Львів, Гуляйполе, Бердянськ, Донецьк, Луганськ. На стороні окупантів — рівно чотири вигадані регіони.
- Людські моделі чоловіків і жінок з ригом, анімаціями й екіпіруванням; не показувати капсулу/примітив замість солдата.
- Мобільні джойстик і камера, стрільба, перезаряджання, біг, стрибок, утримувані нахили корпусу вліво/вправо з серверною передачею та мережевою синхронізацією, рація з перемиканням передачі натисканням.
- Транспорт має керування, фізику, звук і сигнал; бажані авто, мотоцикли з коляскою, багі та квадроцикли.
- Не використовувати платні ресурси/підписки/кредити без окремої згоди.

## Поточна реалізація в коді

| Система | Стан |
|---|---|
| Unity 6 + URP + Netcode + Unity Transport | Є конфігурація проєкту |
| 2 км процедурний рельєф | Є генератор; не є готовою картою |
| Дев'ять українських локацій + 3 кордонні сектори + рівно 4 вигадані регіони | Є генератор ScriptableObject і точок контролю |
| Дороги, квартали міст і сільські групи будинків | Є редакторний генератор геометрії; стилізована базова геометрія, не фінальна реалістична арт-якість |
| Лісосмуги, дерева та укриття біля секторів | Додано генератор 280 дерев у семи лісових зонах, 18 окремих мішків/2 бетонні бар'єри на кожен із 16 секторів; потрібні перевірка колізій і оптимізації на Android |
| Мережева сесія host/client/dedicated server | Є меню прямого IP/UDP підключення, host/client, bind сервера на 0.0.0.0 і автозапуск dedicated server через --server; NAT traversal/Relay, публічне розгортання й клієнтські тести відсутні |
| ЗСУ/СБУ/окупанти, вибір підрозділу, групи по 4 | Є реплікована ідентичність підрозділу; СБУ й ЗСУ належать до однієї дружньої сторони |
| Персонаж, рух, камера, серверна синхронізація | Є код і редакторний генератор prefab; не скомпільовано/не протестовано |
| Здоров'я, шкода, стрільба, боєзапас, перезаряджання | Є серверні профілі автомата, DMR і дробовика, вибір класу, магазини/запас/перезаряджання й розкид дробовика; 3 GLB-моделі є в asset artifact і призначаються prefab builder-ом до `Hand_R`. Потрібні візуальна перевірка хвату, VFX, звук і тести |
| Рахунок матчу, таймер і перемога за утримання більшості секторів | Є NetworkMatchDirector: 30-хвилинний матч, очки за контроль, перемога за 13/16 секторів протягом 90 секунд або за рахунком після таймера |
| Відродження | Є серверний код; вимагає перевірки в реальній сесії |
| HUD, список груп, мінімапа | Є код HUD, кешування маркерів мапи, рахунок матчу, стан рації, зброя й здоров'я; має бути перевірений на пристрої |
| Android touch HUD | Є генератор UI: джойстик, камера, прицілювання з плавним зумом, вогонь, перезаряджання, біг, стрибок, нахил вліво/вправо, рація; контекстні кнопки керування транспортом і посадки/висадки |
| Рація | Реплікується лише стан передачі; живий голосовий транспорт ще відсутній |
| Фізика транспортних засобів | 4x4, квадроцикл, багі та мотоцикл з коляскою мають генератори prefab; в asset artifact є моделі всіх цих типів. Додані WheelCollider, серверна фізика, синхронізація обертання коліс і стабілізація мотоцикла. Імпорт/фізику ще не перевірено в Unity; пасажирська посадка в коляску не реалізована |
| Моделі солдатів | 4 rigged GLB-моделі є в перевіреному asset artifact; prefab builder імпортує їх у Unity та заповнює слоти під час генерації. Сцена/prefab ще не згенеровані в Unity й не перевірені візуально |
| APK/AAB | Не створено |

## Обов'язкові системи, які ще треба завершити

1. **Персонажі й анімації:** запустити імпорт 4 GLB-моделей у Unity; перевірити humanoid rig, Idle/Walk/Run, хват зброї та стрічки на руці; додати death/reload/aim/fire анімації й художньо доробити Pixel/Multicam для фракцій.
2. **Зброя:** видимі моделі, точки хвату/дуло, віддача, прицілювання, перемикання класів, звуки, спалахи, сліди куль, попадання й перезаряджання.
3. **Світ:** 9 міст уже мають процедурні квартали будинків, є дороги, сім лісових зон і укриття біля 16 секторів; деталізувати будівлі/інтер'єри, мости, колізії, PBR-матеріали й текстури. Поточний 2 км рельєф — компактна основа, не великий відкритий світ.
4. **Транспорт:** імпортувати моделі з asset artifact і запустити генератори prefab; перевірити сидіння, WheelCollider, синхронізацію коліс, камеру, посадку/висадку та sidecar balance; додати пасажира, фари, поворотники, пошкодження й паливо.
5. **Онлайн:** створити й розгорнути виділений сервер; реєстрацію/пошук кімнат; перевірити NAT/підключення з різних мереж; реплікацію персонажів, зброї, секторів і транспорту; навантажувальні тести 2/16/32/64/100 гравців.
6. **Голосова рація:** інтегрувати voice transport із push-to-talk, каналами загону/фракції та перевіркою дозволу мікрофона.
7. **Ігрові режими й прогрес:** завдання, захоплення секторів, очки/ресурси, перемога/поразка, матчмейкінг, меню, налаштування, навчання керуванню.
8. **AI/NPC:** базова поведінка ботів лише як доповнення, не заміна реальним гравцям.
9. **Android:** оптимізація LOD/occlusion/texture compression, FPS і пам'яті; адаптація різних екранів; реальні APK-тести на телефонах.
10. **Збірка:** потрібен доступний Unity Editor/CI з Unity Personal license secret. Останні workflow runs зупинялися на preflight через відсутній `UNITY_LICENSE`; жодного APK поки немає.

## Інструменти редактора, додані в гілку

- `Nezlamnyi Rubizh/Build Tactical World Scene` — створює сцену, регіони, сектори, дороги/поселення, спавни, NetworkManager, гравця й мобільний HUD.
- `NetworkPlayerPrefabBuilder` — імпортує чотири моделі солдатів і три моделі зброї з asset bundle та створює мережевий prefab з CharacterController, NetworkTransform, рухом, камерою, здоров'ям, фракцією, рацією, HUD і відродженням.
- `NetworkLightVehiclePrefabBuilder` — створює мережеві prefab квадроцикла, багі та мотоцикла з коляскою з WheelCollider, сидінням, виходом, звуком двигуна й сигналом.
- `MotorcycleUprightStabilizer` — допоміжна стабілізація мотоцикла; реальна поведінка ще потребує Unity runtime-тесту.
- `NetworkVehicleWheelVisualSync` — передає швидкість і кут керма, щоб колеса рухалися на віддалених клієнтах без локальної фізики.
- `TacticalSettlementBuilder` — створює базові дороги, квартали й будинки.
- `TacticalEnvironmentBuilder` — створює лісові зони, дерева з колайдерами та укриття навколо секторів.
- `TacticalWorldValidator` — додатково перевіряє мережевий prefab транспорту, колеса, ліс і захисні укриття.
- `MobileHudBuilder` — створює Android touch controls через UGUI та Input System UI module, включно з утриманням прицілу та контекстними кнопками транспорту.
- `TouchAimButton` і `ThirdPersonCameraRig` — плавне наближення плечової камери та звуження поля зору під час прицілювання.
- `TouchActionButton`, `ThirdPersonMotor`, `NetworkThirdPersonInputRelay` і `NetworkSoldierVisuals` — утримувані кнопки нахилу ліворуч/праворуч, перевірка вводу на сервері та плавне відображення нахилу на всіх клієнтах.
- `NetworkSoldierVisuals` — приєднує модель вибраного автомата/DMR/дробовика до `Hand_R` і додає фракційні кольорові стрічки до лівого плеча.
- `NetworkInfantryWeapon` — серверно перевіряє вибір класу зброї, темп стрільби, шкоду, дистанцію, магазин, запас і перезаряджання; дробовик використовує кілька променів із розкидом.
- `NetworkSessionMenu` — просте меню створення/підключення до онлайн-кімнати, вибору фракції та статі.
- `NetworkMatchDirector` — серверний рахунок секторів, таймер і умови перемоги.
- `DedicatedServerAutoStart` — запускає сервер у headless build з аргументом `--server`, порт задається `--port=7777`.

**Asset pipeline:** окремий workflow успішно завантажив і перевірив GLB-заголовки 12 моделей (4 солдати, 3 типи зброї, 5 типів транспорту) та опублікував архів `NezlamnyiRubizh-Free-Game-Assets` розміром 20,781,550 байтів; артефакт діє до 23.01.2027.

**Важливо:** редакторні генератори закомічені, але їх ще не запускали в Unity. Тому згенерована сцена й prefab не вважаються перевіреними артефактами, а код не вважається скомпільованим. Жодної готовності APK не заявляємо.


## Infantry stance and firing update (2026-12-25)
- Added server-authoritative standing, kneeling, crouching, and prone stance state to the player motor.
- Stance changes resize the CharacterController smoothly; movement speed is reduced while kneeling/crouched/prone, and sprint/jump are restricted to standing.
- Added Android HUD actions for kneeling, crouching, and prone, alongside the existing lean controls.
- Replicated stance state to remote soldier Animator as integer parameter `Stance`; the assigned Animator Controller must define matching stance transitions to show authored kneel/crouch/prone poses.
- Server-side weapon ray origin now shifts for lean and low stances, allowing firing from those positions. Aim direction still comes from the owner's camera.
- Important: this is code-level implementation only. Unity compilation, Animator pose authoring/validation, in-game firing tests, and Android device tests have not yet been performed. Existing Animator Controllers without a `Stance` parameter will not display dedicated stance poses.


## Follow-up reliability and animation pipeline (2026-12-25)
- Mobile lean now tracks left/right holds independently. Releasing one finger no longer cancels the opposite lean while that other button is still held.
- Free asset workflow now downloads the KinemIQ 35-animation FBX package and verifies its published SHA-256 before extraction into `Assets/Game/Animations/CC0`. The archive is CC0; source and digest are recorded in third-party notices.
- Player prefab builder now scans the soldier model and imported CC0 FBX assets for animation clips, and creates Animator states for kneeling, crouching and prone only when matching clips actually exist. It adds the `Stance` Animator parameter and transitions.
- The available CC0 set is known to include crouch/locomotion but does not guarantee dedicated kneeling and prone idle clips. The builder logs missing clips rather than inventing fake poses. Dedicated rifle-aiming kneel/prone clips and runtime retarget validation remain outstanding.
- No Unity Editor compile, import test, scene generation, APK build, or Android multiplayer test has been run in this environment. The source and workflow changes are committed, but the downloaded asset archive has not yet been processed by this repository's workflow.



## Verified asset acquisition run (2026-12-24)
- GitHub Actions run #4, ID `51686185806`, completed successfully. The free-assets job downloaded all 12 GLB models and the KinemIQ CC0 FBX animation package; SHA-256 verification passed.
- The archive contains 35 FBX animation clips plus `KinemIQ_Mannequin.fbx`. Verified examples include `Idle_crouching.fbx`, `Walk_crouched_forwards.fbx`, `Run_sprint.fbx`, jump, hit-reaction, death, roll, get-up and locomotion clips.
- Uploaded asset artifact ID `17808079425`, 23,359,528 bytes, retained until 2027-01-23. This is an actual CI artifact; it is not yet an imported/visually validated Unity project build.
- The Android build workflow now downloads and verifies the same animation package, extracts it into `Assets/Game/Animations/CC0`, and packages it with the other free models before Unity import.
- Current controller generation supports a crouch idle/walk blend when the matching clips are imported. Dedicated kneeling and prone rifle-ready idle clips are not in this 35-clip CC0 set and remain an outstanding animation requirement.


## Networked weapon presentation and raycast correction (2026-12-25)
- Added server-authored shot start/end positions and a replicated shot sequence. Remote clients and the host render a short-lived tracer for each accepted shot.
- Server raycasts now sort hits by distance and skip colliders belonging to the firing player's own root, preventing the shooter from blocking their own muzzle ray.
- Shotgun still applies its individual pellet rays and uses the first pellet endpoint for the visible tracer.
- This is basic visible feedback only: no authored muzzle-flash, impact particles, weapon audio, recoil animation, or per-weapon tracer styling has been validated yet.
- Static source structure checks passed for the modified combat script. Unity compilation, host/client runtime testing and Android testing remain outstanding.


## Third-person camera collision correction (2026-12-25)
- Replaced the single-hit camera sphere cast with a reusable non-allocating hit buffer.
- Camera obstruction hits are ordered by distance and colliders belonging to the controlled soldier hierarchy are ignored, so the camera does not collide with the player's own body.
- Triggers remain excluded; camera distance is clamped before the nearest external obstruction.
- Source-level structure check passed. Actual in-editor camera behaviour, mobile frame-time and wall/vehicle edge cases still require Unity runtime validation.


## Independent weapon ammunition pools (2026-12-25)
- Rifle, marksman rifle and shotgun now retain separate server-authoritative magazine and reserve values.
- Switching weapon saves the current pool and restores the selected weapon's previous pool instead of refilling it. This closes an ammunition duplication/exploit path caused by repeated weapon switching.
- Firing and completed reloads persist their updated values to the matching weapon pool. The HUD continues to read the active weapon's replicated magazine/reserve values.
- Static source checks passed; no Unity compile or multiplayer runtime test is available in this environment.


## Procedural terrain surface material (2026-12-25)
- Added `TacticalTerrainSurfaceBuilder` in `Assets/Editor`.
- The scene-generation pass now creates and persists a 1024×1024 deterministic ground albedo texture with multi-scale field/soil variation and a reusable URP Lit material under `Assets/Game/GeneratedMaterials`.
- The generated material is assigned to the tactical terrain mesh renderer during editor scene generation; the texture is actual terrain content, not archive padding.
- Source changes committed, but Unity import, shader compatibility, Android texture compression, and on-device visual/performance checks remain unverified until a licensed Unity CI run succeeds.


## Tactical world art and multiplayer reliability update (2026-12-25)
- Added TacticalBuildingAssetBuilder to the scene-generation pipeline. It imports seven CC0 building models (apartment block, Soviet-style public housing slab, corner shop, steel warehouse, factory hall, village house and damaged warehouse) and places 35 authored buildings across the nine named cities and four fictional occupier regions.
- Each authored building now has high-detail LOD1 and low-detail LOD2 GLB variants, a distance-based LODGroup, and static mesh collision on the high-detail geometry. The scene validator checks all 35 buildings, their two populated LOD levels and collision meshes.
- Added CC0 ambientCG 1K PBR maps: Grass 002 for terrain albedo/normal, Ground 002 for gravel shoulders, and Asphalt 016 for roads. The asset workflow downloads and extracts only the required color and OpenGL normal maps; the scene builders configure sRGB/normal-map import, repeat tiling, trilinear filtering and anisotropic filtering. The validator checks the imported maps and assigned URP materials.
- TacticalWorldSceneBootstrap now calls the authored building pass after settlement/road generation and before forest/sector-cover generation.
- Match flow correction: the match clock and scoring pause until at least one living player is connected on each faction. The majority victory requirement is now 13 of 16 sectors held for 90 seconds, avoiding an automatic opening win from the initial 10:6 map control. HUD displays whether the round is waiting for both sides or active.
- Added five-second server-authoritative spawn protection. It is shown in the HUD and ends immediately when the player fires or enters a vehicle.
- Faction choice is available for a 30-second initial/respawn window, then locked for that life. Death opens the next choice window, preventing repeated live faction switching and spawn teleport abuse.
- Faction spawn selection prefers points outside a 55 m enemy radius; if every point is contested, it chooses the point farthest from the nearest enemy, with occupancy used as a tie-breaker.
- Weapon raycasts use a reusable 32-hit non-allocating buffer, with a RaycastAll fallback only when the buffer is saturated so the closest blocking hit is not lost. Vehicle entry prevents one player from occupying two vehicles, and occupied drivers are released when a vehicle despawns.
- Added finite-value damage validation and retained server-authoritative kill/death counters in the HUD.
- Source-level checks across the modified C# files found balanced braces and confirmed the scene-builder/validator hooks, 35 building placements, LOD2 asset entries and PBR texture entries. This is not a C# compilation or Unity runtime test.
- GitHub Actions run #184 (51695501523) successfully downloaded, verified and packaged the CC0 building models, LOD2 variants and PBR textures; the asset-install step also succeeded. The Android job then stopped at Verify project and required Unity license secret because UNITY_LICENSE is not configured. Scene generation, Unity import validation, dedicated-server build, Android APK build and device testing were skipped.
- No completed Unity scene import, runtime multiplayer test, dedicated-server package or APK is claimed. Unity Personal activation is still required in the GitHub Actions secret before those steps can run.

## Soldier rig and animation validation hardening (2026-12-25)

- The tactical-world validator now checks every primary soldier model slot and every expanded faction-roster entry for an imported, valid Humanoid Avatar. A non-Humanoid or missing Avatar is reported as a blocking issue because the shared locomotion controller cannot safely retarget generic clips across unrelated rigs.
- The validator also inspects the assigned Animator Controller: it requires the Float `MoveSpeed`, Bool `Grounded`, and Int `Stance` parameters, a default locomotion BlendTree driven by `MoveSpeed`, and valid Idle, Walk, and Run clips.
- This is a validation improvement, not proof that the current downloaded GLB/FBX models pass. The actual imported avatars, clip retargeting, stance transitions, weapon-holding poses, and animation playback still require Unity import/runtime validation after the Unity license gate is available.

## Player loadout and 100-slot scene validation (2026-12-25)

- Scene validation now requires the weapon input bridge, radio transmitter, camouflage shop, account cosmetics and building-interior components on the network player prefab.
- The validator requires the server-authoritative weapon muzzle transform and all four player weapon visuals: assault rifle, DMR, shotgun and generated Makarov PM.
- The validator now checks that the scene contains an OnlineSessionController configured for 100 places, connection approval is enabled, and the NGO tick rate is at least 30 Hz.
- GitHub Actions run #403 (ID `51727802639`, commit `3c3126aec7fdba946601ee4a32428cad2b7a9097`) passed the free-asset acquisition and syntax-only validation stages. The free asset artifact was published (56,846,888 bytes; SHA-256 `8d3cbb5717b388961e9ceff743c9d37b349af92ccc4db0edc5299b6159955ba4`). The Unity job is still subject to the missing `UNITY_LICENSE` gate; no Unity import, scene validation, APK build, dedicated-server build, or multiplayer load test is claimed.

## Weapon hit-origin alignment correction (2026-12-25)

- The player prefab previously assigned a fixed server muzzle transform on the character root. That was only a fallback position and could diverge from the currently equipped imported weapon model.
- `NetworkSoldierVisuals` now derives a muzzle socket from the equipped 3D weapon render bounds (local +Z barrel direction) and passes it to `NetworkInfantryWeapon` on the authoritative server. Weapon switching replaces the muzzle reference together with the visual.
- Commits: `9883b1ecc21d2866b249bca56be4c7d6ede8b2f6` and `30ad645ecc8df778072bc90273ef275fc60869a3`.
- This aligns the server raycast origin with the selected weapon model in code. It is not a claim of tested hit registration: Unity import, weapon orientation, muzzle placement, recoil, and live client/server firing still require an actual Unity runtime session.

## Rigged GLB asset inspection and CI preflight (2026-12-25)

- Downloaded the published free-asset bundle from workflow run `51728251432` (artifact `17826096995`, 56,848,059 bytes) and inspected the actual GLB files rather than relying only on filenames or file-size checks.
- Confirmed all 12 soldier GLBs contain one skin, 17 joints, and embedded `Idle`, `Walk`, and `Run` animations. Confirmed all downloaded weapon, vehicle, and building GLBs contain mesh data.
- Ran the same GLB 2.0 structure checks locally against the extracted artifact: all 12 soldier rigs passed and all model mesh checks passed.
- Added this binary glTF structural validation to `.github/workflows/unity-android-build.yml` (commits `a4f67a1133a7844f6657af86f892a5a5264886a4` and `94891bd767e2c2ad063b136e626dd4a5c03e5480`). The CI check is still running for the latest workflow revision.
- This verifies source asset structure only. Unity's GLB importer, Humanoid Avatar validity, material rendering, animation playback, and scene integration remain unverified until the Unity build job can pass its required license gate.

## Curated soldier animation set (2026-12-25)

- Restored the requested lean animation set: exactly 15 gameplay-relevant clips. The mannequin reference and unrelated zombie, sword, punch, dance, and formal clips are excluded from the packaged project.
- The 15 selected clips are: Action_interact, Action_pick_up_from_a_table, Death_fall_backwards, Dodge_roll, Hit_knockback, Hit_to_the_chest, Hit_to_the_head, Idle_crouching, Jump_in_the_air, Jump_landing, Jump_take_off, Move_get_up_from_the_ground, Run_sprint, Walk_carrying, Walk_crouched_forwards.
- Standing Idle/Walk/Run are already embedded in each of the 12 soldier GLBs and were confirmed in the asset-level GLB inspection. The selected FBX pack supplies crouched locomotion and additional gameplay actions.
- Both free-asset workflows now curate and verify exactly 15 FBX clips. The editor validator now expects exactly 15 imported animation models and at least 15 usable clips.
- The 15-file selection was checked against the downloaded CC0 archive: every requested filename exists. The older free-asset workflow completed successfully with the curation; the latest Unity Android workflow's syntax validation is running.

## Authored weapon sockets (2026-12-25)

- The downloaded assault-rifle and pump-shotgun GLBs contain authored `muzzle` and `shell_eject` nodes. Local inspection confirmed both sockets exist in both models.
- `NetworkSoldierVisuals` now prefers an authored muzzle node for server hit origin, falling back to mesh bounds only when a weapon has no authored socket (currently the DMR).
- `WeaponCasingEjector` now uses the authored shell-ejection node when available, instead of a generic hard-coded point.
- CI's GLB preflight now checks the muzzle and shell-ejection sockets in the assault-rifle and shotgun source models. These are source-asset checks; in-game weapon orientation and casing trajectories still need Unity runtime verification.


## Weapon audit and casing presentation fix (2026-12-26)

- Rechecked the actual asset workflow, player prefab builder, weapon network controller, soldier visual attachment, mechanism animator, casing ejector and static validation. Existing weapon set is four gameplay classes: assault rifle (generic CC0 carbine model), designated marksman rifle (CC0 GLB), pump shotgun (CC0 GLB), and a procedurally generated Makarov PM visual. Do not count this as a completed AK-74-specific model or a broad finished arsenal.
- The Android asset-preparation workflow downloads the three GLB weapon models into the Unity asset tree before the Editor build. The repository source tree itself does not store those downloaded binary files. The prefab builder assigns the three imported models and generates the Makarov fallback; Unity import, grip alignment, material quality and runtime appearance still require a licensed Editor build.
- Found a real integration gap: WeaponCasingEjector was attached to each equipped weapon, and its authored shell_eject socket was discovered, but the replicated shot presentation never called Eject(). Added the call to NetworkSoldierVisuals.PlayWeaponMechanismShot(). Ejection remains local presentation only, pooled, camera-distance limited, and does not affect server-authoritative hit/ammo logic.
- The earlier weapon-switch presentation fix remains: each shot RPC carries the fired weapon class so remote sound and owner recoil cannot accidentally use a newly selected weapon.
- Commits: aa51be211147e5ed8e3123529afc9b56246d09d5 (fired weapon class in shot RPC), 3ddcbe92bb403c440f89362343fd4dd4d48ce635 (trigger casing ejection), 4854a2b2f6a1c87891c7e75718361e9fcd34e421 (static validation guard).
- Static validation run 51905588521 for commit 4854a2b2f6a1c87891c7e75718361e9fcd34e421 completed successfully, including parsing all C# files and checking the casing-ejection integration.
- Remaining weapon work: import and visually validate assets in Unity; replace generic assault-rifle visual with an actual AK-74/AK-74M; add distinct machine-gun, sniper rifle, sidearm/shotgun variants and verified attachment assets; author proper first/third-person hand poses and reload/fire/aim animations; verify per-weapon sound, muzzle, shell trajectories and Android performance in runtime.
- No Unity compilation, gameplay test, multiplayer test or APK build is claimed. The Unity Android workflow remains blocked at the missing Unity Personal license secrets.
