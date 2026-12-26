#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Netcode;
using Unity.Netcode.Components;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.World;
using NezlamnyiRubizh.UI;
using NezlamnyiRubizh.Vehicles;
using NezlamnyiRubizh.Platform;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Audits the generated scene and prefab before anyone attempts a build.</summary>
    public static class TacticalWorldValidator
    {
        private const string ScenePath = "Assets/Game/Scenes/TacticalWorld.unity";
        private const string PlayerPath = "Assets/Game/Prefabs/NetworkSoldierPlayer.prefab";

        [MenuItem("Nezlamnyi Rubizh/Validate Tactical World")]
        public static void Validate()
        {
            var errors = new List<string>();
            var warnings = new List<string>();

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                {
                    EditorUtility.DisplayDialog("Validation failed",
                        "TacticalWorld scene does not exist. Run Build Tactical World Scene first.", "OK");
                    return;
                }
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.LandscapeLeft ||
                !PlayerSettings.allowedAutorotateToLandscapeLeft ||
                !PlayerSettings.allowedAutorotateToLandscapeRight ||
                PlayerSettings.allowedAutorotateToPortrait ||
                PlayerSettings.allowedAutorotateToPortraitUpsideDown)
                errors.Add("Android player settings must allow landscape only and prohibit portrait orientation.");

            MobileLandscapeOrientationLock orientationLock =
                Object.FindFirstObjectByType<MobileLandscapeOrientationLock>();
            if (orientationLock == null)
                errors.Add("Runtime Android landscape-only orientation lock is missing from the playable scene.");

            NetworkManager manager = Object.FindFirstObjectByType<NetworkManager>();
            if (manager == null) errors.Add("NetworkManager is missing.");
            else
            {
                if (manager.NetworkConfig.PlayerPrefab == null)
                    errors.Add("NetworkManager has no registered PlayerPrefab.");
                if (!manager.NetworkConfig.ConnectionApproval)
                    errors.Add("NetworkManager connection approval must be enabled for the 100-player admission ceiling.");
                if (manager.NetworkConfig.TickRate < 30)
                    errors.Add("NetworkManager tick rate is below the configured 30 Hz target.");
            }

            NetworkPlayerInterestManager interestManager =
                Object.FindFirstObjectByType<NetworkPlayerInterestManager>();
            if (interestManager == null)
                errors.Add("Server-side player distance interest management is missing from the playable scene.");
            else
            {
                SerializedObject interestSettings = new SerializedObject(interestManager);
                float radius = interestSettings.FindProperty("visibilityRadius").floatValue;
                float interval = interestSettings.FindProperty("updateInterval").floatValue;
                if (radius < 500f || radius > 1500f || interval <= 0f || interval > 1.5f)
                    errors.Add("Player interest management must use a practical 500-1500m radius and refresh within 1.5 seconds.");
            }

            OnlineSessionController onlineSession = Object.FindFirstObjectByType<OnlineSessionController>();
            if (onlineSession == null)
                errors.Add("OnlineSessionController is missing from the playable scene.");
            else if (onlineSession.MaxPlayers != 100)
                errors.Add("OnlineSessionController must be configured for the default 100-player room.");

            // Joining a room is not enough: every authenticated player must be
            // placed at a faction-safe location by the authoritative server.
            NetworkPlayerSpawnCoordinator spawnCoordinator =
                Object.FindFirstObjectByType<NetworkPlayerSpawnCoordinator>();
            if (spawnCoordinator == null)
                errors.Add("NetworkPlayerSpawnCoordinator is missing from the playable scene.");
            else
            {
                SerializedObject spawnSettings = new SerializedObject(spawnCoordinator);
                SerializedProperty zsuSpawns = spawnSettings.FindProperty("zsuSpawnPoints");
                SerializedProperty occupierSpawns = spawnSettings.FindProperty("occupierSpawnPoints");
                SerializedProperty fallbackSpawn = spawnSettings.FindProperty("fallbackSpawn");
                if (zsuSpawns == null || zsuSpawns.arraySize != 3 ||
                    occupierSpawns == null || occupierSpawns.arraySize != 3)
                    errors.Add("Both factions must have exactly three authored player spawn points.");
                else
                {
                    for (int i = 0; i < 3; i++)
                    {
                        if (zsuSpawns.GetArrayElementAtIndex(i).objectReferenceValue == null)
                            errors.Add("ZSU player spawn point " + i + " is not assigned.");
                        if (occupierSpawns.GetArrayElementAtIndex(i).objectReferenceValue == null)
                            errors.Add("Occupier player spawn point " + i + " is not assigned.");
                    }
                }
                if (fallbackSpawn == null || fallbackSpawn.objectReferenceValue == null)
                    errors.Add("A fallback player spawn point is not assigned.");
            }

            if (Object.FindFirstObjectByType<MobileGraphicsQualityController>() == null)
                errors.Add("Device-aware Android 3D graphics quality controller is missing.");
            if (Object.FindFirstObjectByType<NetworkVehicleTouchHud>() == null)
                errors.Add("Android vehicle-control visibility controller is missing.");

            NetworkHelicopterController[] helicopters =
                Object.FindObjectsByType<NetworkHelicopterController>(FindObjectsSortMode.None);
            int zsuHelicopters = 0, occupierHelicopters = 0;
            foreach (NetworkHelicopterController helicopter in helicopters)
            {
                if (helicopter == null || helicopter.GetComponent<NetworkObject>() == null ||
                    helicopter.GetComponent<NetworkTransform>() == null ||
                    helicopter.GetComponent<Rigidbody>() == null)
                {
                    errors.Add("Every helicopter must have NetworkObject, NetworkTransform and Rigidbody.");
                    continue;
                }
                if (helicopter.name.StartsWith("ZSU_HELICOPTER_")) zsuHelicopters++;
                if (helicopter.name.StartsWith("OCCUPIER_HELICOPTER_")) occupierHelicopters++;
            }
            if (zsuHelicopters != 4 || occupierHelicopters != 4 || helicopters.Length != 8)
                errors.Add("Playable world must contain exactly four ZSU and four occupier network helicopters.");
            NetworkHelicopterController[] helicopterPrefabs =
                AssetDatabase.LoadAllAssetsAtPath("Assets/Game/Prefabs/NetworkHelicopter_ZSU.prefab")
                    .Length > 0 ? new[] {
                        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetworkHelicopter_ZSU.prefab")
                            ?.GetComponent<NetworkHelicopterController>(),
                        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetworkHelicopter_OCCUPIER.prefab")
                            ?.GetComponent<NetworkHelicopterController>()
                    } : new NetworkHelicopterController[0];
            if (helicopterPrefabs.Length != 2 || helicopterPrefabs[0] == null || helicopterPrefabs[1] == null)
                errors.Add("Both faction helicopter network prefabs must be generated and saved.");
            else
            {
                foreach (NetworkHelicopterController helicopterPrefab in helicopterPrefabs)
                {
                    LODGroup helicopterLod = helicopterPrefab.GetComponent<LODGroup>();
                    if (helicopterLod == null)
                    {
                        errors.Add("Helicopter prefab is missing its distance-based LODGroup: " + helicopterPrefab.name);
                        continue;
                    }
                    LOD[] levels = helicopterLod.GetLODs();
                    if (levels.Length != 2 || levels[0].renderers == null || levels[0].renderers.Length == 0 ||
                        levels[1].renderers == null || levels[1].renderers.Length == 0)
                        errors.Add("Helicopter prefab must contain populated high-detail LOD0 and optimized LOD1 levels: " + helicopterPrefab.name);
                }
            }

            GameObject optimizedHelicopter = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Models/Vehicles/LightHelicopter_LOD1.glb");
            if (!HasRenderable3DGeometry(optimizedHelicopter))
                errors.Add("Optimized CC0 LightHelicopter_LOD1.glb must be imported with renderable 3D mesh geometry.");

            GameObject detailedHelicopter = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Models/Vehicles/LightHelicopter_LOD0.glb");
            if (!HasRenderable3DGeometry(detailedHelicopter))
                errors.Add("Detailed CC0 LightHelicopter_LOD0.glb must be imported with renderable 3D mesh geometry.");
            foreach (NetworkHelicopterController helicopter in helicopters)
            {
                if (helicopter == null) continue;
                bool hasModelMesh = false;
                foreach (MeshFilter filter in helicopter.GetComponentsInChildren<MeshFilter>(true))
                    hasModelMesh |= filter.sharedMesh != null && filter.sharedMesh.vertexCount > 1000;
                if (!hasModelMesh)
                    errors.Add("Helicopter has no detailed imported 3D airframe mesh: " + helicopter.name);
            }

            TacticalWorldGenerator[] terrainGenerators =
                Object.FindObjectsByType<TacticalWorldGenerator>(FindObjectsSortMode.None);
            if (terrainGenerators.Length != 1)
                errors.Add("Expected exactly one TacticalWorldGenerator.");
            else
            {
                TacticalWorldGenerator terrain = terrainGenerators[0];
                MeshFilter terrainFilter = terrain.GetComponent<MeshFilter>();
                MeshCollider terrainCollider = terrain.GetComponent<MeshCollider>();
                if (terrain.worldSize != 4096)
                    errors.Add("Playable tactical world must use the expanded 4096 metre terrain dimensions.");
                if (terrain.resolution != 512)
                    errors.Add("Playable tactical terrain must use the authored 512-cell resolution.");
                if (terrainFilter == null || terrainFilter.sharedMesh == null)
                    errors.Add("Generated terrain mesh is missing after scene reload.");
                else
                {
                    int expectedVertices = (terrain.resolution + 1) * (terrain.resolution + 1);
                    if (terrainFilter.sharedMesh.vertexCount != expectedVertices)
                        errors.Add("Generated terrain mesh vertex count does not match the configured resolution.");
                    if (terrainFilter.sharedMesh.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32)
                        errors.Add("High-resolution tactical terrain must use 32-bit mesh indices.");
                }
                if (terrainCollider == null || terrainCollider.sharedMesh == null)
                    errors.Add("Generated terrain MeshCollider is missing its persistent mesh.");
                else if (terrainFilter != null && terrainFilter.sharedMesh != null &&
                    terrainCollider.sharedMesh != terrainFilter.sharedMesh)
                    errors.Add("Terrain render mesh and collision mesh must use the same generated surface.");
            }
            if (Object.FindObjectsByType<SectorCapturePoint>(FindObjectsSortMode.None).Length != 16)
                errors.Add("Expected exactly 16 networked sector capture points.");

            if (RenderSettings.skybox == null ||
                RenderSettings.skybox.shader == null ||
                RenderSettings.skybox.shader.name != "Skybox/Procedural")
                errors.Add("Atmospheric procedural skybox is missing from the generated world.");

            Volume cinematicVolume = Object.FindFirstObjectByType<Volume>();
            if (cinematicVolume == null || !cinematicVolume.isGlobal ||
                cinematicVolume.sharedProfile == null)
                errors.Add("Global cinematic URP post-processing volume/profile is missing.");
            else
            {
                VolumeProfile profile = cinematicVolume.sharedProfile;
                if (!profile.TryGet<Tonemapping>(out Tonemapping tone) ||
                    !tone.active || tone.mode.value != TonemappingMode.ACES)
                    errors.Add("Cinematic post-processing must use active ACES tonemapping.");
                if (!profile.TryGet<ColorAdjustments>(out ColorAdjustments grading) || !grading.active)
                    errors.Add("Cinematic color grading override is missing or inactive.");
                if (!profile.TryGet<Bloom>(out Bloom bloom) || !bloom.active)
                    errors.Add("Subtle cinematic bloom override is missing or inactive.");
                if (!profile.TryGet<Vignette>(out Vignette vignette) || !vignette.active)
                    errors.Add("Cinematic vignette override is missing or inactive.");
            }

            // The two combat factions must have real rigged, armed, networked NPC prefabs.
            NezlamnyiRubizh.AI.NetworkTacticalNpcPopulationDirector npcDirector =
                Object.FindFirstObjectByType<NezlamnyiRubizh.AI.NetworkTacticalNpcPopulationDirector>();
            if (npcDirector == null)
                errors.Add("Server tactical NPC population director is missing from the playable scene.");
            else
            {
                SerializedObject npcSettings = new SerializedObject(npcDirector);
                SerializedProperty battlefieldPopulation = npcSettings.FindProperty("targetBattlefieldPopulation");
                SerializedProperty botLimit = npcSettings.FindProperty("maxBots");
                SerializedProperty botFillEnabled = npcSettings.FindProperty("fillEmptySlotsWithBots");
                SerializedProperty minimumPatrol = npcSettings.FindProperty("minimumPatrolPerFaction");
                if (battlefieldPopulation == null || battlefieldPopulation.intValue != 60 ||
                    botLimit == null || botLimit.intValue != 32 ||
                    botFillEnabled == null || !botFillEnabled.boolValue ||
                    minimumPatrol == null || minimumPatrol.intValue != 4)
                    errors.Add("Frontline bot population must adapt to a 60-player battlefield, fill vacant slots only, cap at 32 bots, and retain four patrol soldiers per faction.");
                SerializedProperty npcPrefabs = npcSettings.FindProperty("factionPrefabs");
                if (npcPrefabs == null || npcPrefabs.arraySize != 2)
                    errors.Add("Exactly two tactical NPC prefabs (ZSU and occupier) must be registered.");
                else
                {
                    for (int i = 0; i < npcPrefabs.arraySize; i++)
                    {
                        NetworkObject npcPrefab = npcPrefabs.GetArrayElementAtIndex(i).objectReferenceValue as NetworkObject;
                        string factionLabel = i == 0 ? "ZSU" : "occupier";
                        if (npcPrefab == null)
                        {
                            errors.Add("Tactical " + factionLabel + " NPC prefab reference is missing.");
                            continue;
                        }
                        if (npcPrefab.GetComponent<FactionIdentity>() == null ||
                            npcPrefab.GetComponent<CombatHealth>() == null ||
                            npcPrefab.GetComponent<NetworkInfantryWeapon>() == null ||
                            npcPrefab.GetComponent<NezlamnyiRubizh.AI.NetworkTacticalNpcBrain>() == null ||
                            npcPrefab.GetComponent<SoldierFootstepAudio>() == null ||
                            npcPrefab.GetComponent<SoldierCombatAnimationEvents>() == null ||
                            npcPrefab.GetComponent<UnityEngine.AI.NavMeshAgent>() == null)
                            errors.Add("Tactical " + factionLabel + " NPC is missing a required network/combat/AI component.");
                        CombatHealth npcHealth = npcPrefab.GetComponent<CombatHealth>();
                        if (npcHealth != null &&
                            !new SerializedObject(npcHealth).FindProperty("destroyOnDeath").boolValue)
                            errors.Add("Tactical " + factionLabel + " NPC must despawn on death so the server can replenish its patrol.");
                        FactionIdentity npcFaction = npcPrefab.GetComponent<FactionIdentity>();
                        if (npcFaction != null && npcFaction.Faction !=
                            (i == 0 ? CombatFaction.ZSU : CombatFaction.Occupier))
                            errors.Add("Tactical NPC prefab faction assignment is incorrect for " + factionLabel + ".");
                        Animator npcAnimator = npcPrefab.GetComponentInChildren<Animator>(true);
                        if (npcAnimator == null || npcAnimator.runtimeAnimatorController == null)
                            errors.Add("Tactical " + factionLabel + " NPC has no locomotion Animator Controller.");
                        if (npcPrefab.GetComponentInChildren<Renderer>(true) == null)
                            errors.Add("Tactical " + factionLabel + " NPC has no visible 3D soldier model.");
                        Transform soldierVisual = npcPrefab.transform.Find("RIGGED_SOLDIER_VISUAL");
                        bool hasRifle = false, hasHelmet = false, hasCarrier = false;
                        bool hasBackpack = false, hasRadio = false;
                        bool hasZsuBlueTape = false, hasZsuYellowTape = false, hasZsuGreenTape = false;
                        bool hasOccupierRedTape = false, hasOccupierWhiteTape = false;
                        bool hasFactionTape = false, hasFactionUniform = false;
                        bool hasWrongFactionTape = false;
                        if (soldierVisual != null)
                        {
                            foreach (Transform child in soldierVisual.GetComponentsInChildren<Transform>(true))
                            {
                                hasRifle |= child.name == "RIFLE_VISUAL";
                                hasHelmet |= child.name == "BALLISTIC_HELMET_SHELL";
                                hasCarrier |= child.name == "PLATE_CARRIER_FRONT";
                                hasBackpack |= child.name == "ASSAULT_BACKPACK";
                                hasRadio |= child.name == "RADIO_HOUSING";
                                hasZsuBlueTape |= child.name == "ZSU_BLUE_TAPE";
                                hasZsuYellowTape |= child.name == "ZSU_YELLOW_TAPE";
                                hasZsuGreenTape |= child.name == "ZSU_GREEN_TAPE";
                                hasOccupierRedTape |= child.name == "OCCUPIER_RED_TAPE";
                                hasOccupierWhiteTape |= child.name == "OCCUPIER_WHITE_TAPE";
                            }
                            hasFactionTape = factionLabel == "ZSU"
                                ? hasZsuBlueTape && hasZsuYellowTape && hasZsuGreenTape
                                : hasOccupierRedTape && hasOccupierWhiteTape;
                            hasWrongFactionTape = factionLabel == "ZSU"
                                ? hasOccupierRedTape || hasOccupierWhiteTape
                                : hasZsuBlueTape || hasZsuYellowTape || hasZsuGreenTape;
                            foreach (Renderer renderer in soldierVisual.GetComponentsInChildren<Renderer>(true))
                                foreach (Material material in renderer.sharedMaterials)
                                {
                                    if (material == null) continue;
                                    string materialName = material.name;
                                    hasFactionUniform |= factionLabel == "ZSU"
                                        ? materialName.StartsWith("ZSU_MM14_Pixel")
                                        : materialName.StartsWith("Occupier_Field");
                                }
                        }
                        if (!hasRifle)
                            errors.Add("Tactical " + factionLabel + " NPC has no attached 3D rifle visual.");
                        if (!hasHelmet || !hasCarrier || !hasBackpack || !hasRadio || !hasFactionTape)
                            errors.Add("Tactical " + factionLabel + " NPC is missing 3D helmet, plate carrier, backpack, radio or faction identification tape.");
                        if (!hasFactionUniform)
                            errors.Add("Tactical " + factionLabel + " NPC has no applied faction-specific textile material.");
                        if (hasWrongFactionTape)
                            errors.Add("Tactical " + factionLabel + " NPC has identification tape from the opposing faction.");
                    }
                }
                SerializedProperty zsuPoints = npcSettings.FindProperty("zsuSpawnPoints");
                SerializedProperty occupierPoints = npcSettings.FindProperty("occupierSpawnPoints");
                if (zsuPoints == null || zsuPoints.arraySize != 3 ||
                    occupierPoints == null || occupierPoints.arraySize != 3)
                    errors.Add("Tactical NPCs need three authored spawn points per faction.");
            }

            // Civilian NPCs are explicitly excluded from this combat-only game. Keep a
            // scene-level guard so a future scene-builder change cannot silently re-enable them.
            if (Object.FindObjectsByType<NezlamnyiRubizh.AI.NetworkCivilianPopulationDirector>(FindObjectsSortMode.None).Length != 0)
                errors.Add("Civilian population director must not be present; this world contains combatants only.");

            NetworkProximityMine[] mines =
                Object.FindObjectsByType<NetworkProximityMine>(FindObjectsSortMode.None);
            if (mines.Length != 12)
                errors.Add("Expected exactly 12 networked 3D proximity mines (six per faction).");
            foreach (NetworkProximityMine mine in mines)
            {
                if (mine.GetComponent<NetworkObject>() == null)
                    errors.Add("A 3D mine is missing its NetworkObject: " + mine.name);
                if (mine.GetComponentInChildren<Renderer>(true) == null)
                    errors.Add("A networked mine is missing its 3D visual model: " + mine.name);
            }

            // Heavy vehicles must exist as actual networked, physics-driven 3D scene
            // objects. A decorative mesh or an unregistered prefab is not sufficient.
            // Every heavy scene vehicle must be unique. Duplicate calls to a
            // builder can otherwise create two NetworkObjects at the same transform.
            string[] uniqueHeavyVehicleNames =
            {
                "ZSU_DRIVABLE_MAIN_BATTLE_TANK", "OCCUPIER_DRIVABLE_MAIN_BATTLE_TANK",
                "ZSU_DRIVABLE_TRACKED_IFV", "OCCUPIER_DRIVABLE_TRACKED_IFV",
                "ZSU_BM21_GRAD_3D", "OCCUPIER_BM21_GRAD_3D"
            };
            foreach (string uniqueName in uniqueHeavyVehicleNames)
            {
                int matchingObjects = 0;
                foreach (Transform candidate in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (candidate.name == uniqueName) matchingObjects++;
                if (matchingObjects != 1)
                    errors.Add("Expected exactly one heavy vehicle named " + uniqueName +
                        "; found " + matchingObjects + ". Duplicate network vehicles are not allowed.");
            }

            int drivableVehicleCount =
                Object.FindObjectsByType<NetworkVehicleController>(FindObjectsSortMode.None).Length;
            if (drivableVehicleCount != 22)
                errors.Add("Expected exactly 22 drivable network vehicles (16 wheeled/light, 4 tracked, 2 Grad); found " +
                    drivableVehicleCount + ".");

            foreach (string vehicleName in uniqueHeavyVehicleNames)
            {
                GameObject vehicleObject = GameObject.Find(vehicleName);
                if (vehicleObject == null)
                {
                    errors.Add("Required faction heavy vehicle is missing from the playable scene: " + vehicleName);
                    continue;
                }
                if (vehicleObject.GetComponent<NetworkObject>() == null)
                    errors.Add("Heavy vehicle has no NetworkObject: " + vehicleName);
                if (vehicleObject.GetComponent<NetworkVehicleController>() == null)
                    errors.Add("Heavy vehicle is not player-drivable/network controlled: " + vehicleName);
                if (vehicleObject.GetComponent<Rigidbody>() == null)
                    errors.Add("Heavy vehicle has no Rigidbody physics: " + vehicleName);
                if (!HasRenderable3DGeometry(vehicleObject))
                    errors.Add("Heavy vehicle has no valid visible 3D mesh geometry: " + vehicleName);
                if (vehicleObject.GetComponentsInChildren<WheelCollider>(true).Length < 6)
                    errors.Add("Heavy vehicle has insufficient wheel/track colliders: " + vehicleName);
            }

            foreach (string texturePath in new[]
            {
                "Assets/Game/Textures/Ground/Grass002/Grass002_1K-JPG_Color.jpg",
                "Assets/Game/Textures/Ground/Grass002/Grass002_1K-JPG_NormalGL.jpg",
                "Assets/Game/Textures/Ground/Ground002/Ground002_1K-JPG_Color.jpg",
                "Assets/Game/Textures/Ground/Ground002/Ground002_1K-JPG_NormalGL.jpg",
                "Assets/Game/Textures/Ground/Asphalt016/Asphalt016_1K-JPG_Color.jpg",
                "Assets/Game/Textures/Ground/Asphalt016/Asphalt016_1K-JPG_NormalGL.jpg"
            })
            {
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath) == null)
                    errors.Add("Required CC0 PBR ground texture is missing or failed to import: " + texturePath);
            }

            // Confirm the downloaded 4K PBR source maps are imported and actually
            // assigned to the materials used by the playable city and road meshes.
            foreach (string hdSet in new[]
            {
                "Concrete049", "Concrete004", "Concrete011", "Concrete022",
                "Bricks004", "Bricks010", "PavingStones102", "PavingStones143",
                "Ground107", "Asphalt016", "Concrete023", "Concrete040",
                "Concrete047A", "Road001", "PavingStones146", "Tiles001",
                "Tiles140", "Tiles143", "Bricks101", "Bricks106B",
                "Bricks108A", "Bricks031", "Bricks105", "Metal001",
                "PavingStones010", "Wood001", "Wood075", "Wood092",
                "Wood093", "Wood003"
            })
            {
                string folder = "Assets/Game/Textures/HDWorld/" + hdSet + "/";
                string[] colorFiles = System.IO.Directory.Exists(folder)
                    ? System.IO.Directory.GetFiles(folder, "*_4K-JPG_Color.jpg") : System.Array.Empty<string>();
                string[] normalFiles = System.IO.Directory.Exists(folder)
                    ? System.IO.Directory.GetFiles(folder, "*_4K-JPG_NormalGL.jpg") : System.Array.Empty<string>();
                if (colorFiles.Length == 0 || normalFiles.Length == 0)
                    errors.Add("Required 4K CC0 PBR color/normal maps are missing for " + hdSet + ".");
                else if (AssetDatabase.LoadAssetAtPath<Texture2D>(colorFiles[0].Replace("\\", "/")) == null ||
                    AssetDatabase.LoadAssetAtPath<Texture2D>(normalFiles[0].Replace("\\", "/")) == null)
                    errors.Add("4K CC0 PBR maps failed Unity import for " + hdSet + ".");
            }
            foreach (string materialPath in new[]
            {
                "Assets/Game/GeneratedMaterials/Building_Concrete.mat",
                "Assets/Game/GeneratedMaterials/Building_Concrete_Weathered.mat",
                "Assets/Game/GeneratedMaterials/Building_Concrete_Damaged.mat",
                "Assets/Game/GeneratedMaterials/Building_Concrete_Pale.mat",
                "Assets/Game/GeneratedMaterials/Building_Brick.mat",
                "Assets/Game/GeneratedMaterials/Building_Brick_Old.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Weathered.mat",
                "Assets/Game/GeneratedMaterials/Building_Concrete_Ribbed.mat",
                "Assets/Game/GeneratedMaterials/Building_Concrete_Panel.mat",
                "Assets/Game/GeneratedMaterials/Building_Concrete_Exposed.mat",
                "Assets/Game/GeneratedMaterials/Building_Brick_Red.mat",
                "Assets/Game/GeneratedMaterials/Building_Brick_Pale.mat",
                "Assets/Game/GeneratedMaterials/Building_Brick_Dark.mat",
                "Assets/Game/GeneratedMaterials/Building_Brick_Industrial.mat",
                "Assets/Game/GeneratedMaterials/Building_Brick_Weathered.mat",
                "Assets/Game/GeneratedMaterials/Building_Metal_Cladding.mat",
                "Assets/Game/GeneratedMaterials/Building_Timber_Cladding.mat",
                "Assets/Game/GeneratedMaterials/Building_Timber_Weathered.mat",
                "Assets/Game/GeneratedMaterials/Building_Timber_Dark.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Tile.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Tile_Dark.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Tile_Pale.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Paving.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Slate.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Timber.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Timber_Weathered.mat",
                "Assets/Game/GeneratedMaterials/Building_Roof_Timber_Dark.mat",
                "Assets/Game/GeneratedMaterials/Road_Asphalt.mat",
                "Assets/Game/GeneratedMaterials/Road_GravelShoulder.mat"
            })
            {
                Material worldMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (worldMaterial == null || worldMaterial.GetTexture("_BaseMap") == null ||
                    worldMaterial.GetTexture("_BumpMap") == null)
                    errors.Add("A 4K PBR world material is not fully configured: " + materialPath);
            }

            foreach (string materialPath in new[]
            {
                "Assets/Game/GeneratedMaterials/TacticalTerrain_PBR.mat",
                "Assets/Game/GeneratedMaterials/Road_Asphalt.mat",
                "Assets/Game/GeneratedMaterials/Road_GravelShoulder.mat"
            })
            {
                Material pbrMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (pbrMaterial == null)
                    errors.Add("Required PBR world material is missing: " + materialPath);
                else
                {
                    if (pbrMaterial.GetTexture("_BaseMap") == null)
                        errors.Add("PBR material has no albedo texture: " + materialPath);
                    if (pbrMaterial.GetTexture("_BumpMap") == null)
                        errors.Add("PBR material has no normal map: " + materialPath);
                }
            }

            TacticalRegionCatalog catalog = AssetDatabase.LoadAssetAtPath<TacticalRegionCatalog>(
                "Assets/Game/Regions/TacticalRegionCatalog.asset");
            if (catalog == null)
                errors.Add("TacticalRegionCatalog asset is missing.");
            else
            {
                if (catalog.Regions == null || catalog.Regions.Length != 16)
                    errors.Add("Region catalog must contain exactly 16 region definitions.");
                else
                {
                    int fictionalOccupierRegions = 0;
                    foreach (TacticalRegionDefinition region in catalog.Regions)
                    {
                        byte sectorValue = (byte)region.sector;
                        if (sectorValue >= (byte)TacticalSector.OccupierRegionOne &&
                            sectorValue <= (byte)TacticalSector.OccupierRegionFour)
                            fictionalOccupierRegions++;
                    }
                    if (fictionalOccupierRegions != 4)
                        errors.Add("Region catalog must contain exactly four fictional occupier regions.");
                }
            }

            string[] requiredDistricts =
            {
                "DISTRICT_КИЇВ", "DISTRICT_ЗАПОРІЖЖЯ", "DISTRICT_ХАРКІВ",
                "DISTRICT_ДНІПРО", "DISTRICT_ЛЬВІВ", "DISTRICT_ГУЛЯЙПОЛЕ",
                "DISTRICT_БЕРДЯНСЬК", "DISTRICT_ДОНЕЦЬК", "DISTRICT_ЛУГАНСЬК"
            };
            foreach (string district in requiredDistricts)
                if (GameObject.Find(district) == null)
                    errors.Add("Playable city district geometry is missing: " + district);

            string[] requiredOuterSettlements =
            {
                "СЕЛО_ПІВНІЧНИЙ_РУБІЖ", "СЕЛО_СХІДНИЙ_РУБІЖ",
                "СЕЛО_ПІВДЕННО_СХІДНЕ", "СЕЛО_ЗАХІДНИЙ_РУБІЖ",
                "СЕЛО_ПІВНІЧНО_ЗАХІДНЕ", "СЕЛО_ПІВНІЧНЕ_2",
                "СЕЛО_ПІВНІЧНО_СХІДНЕ", "СЕЛО_СХІДНЕ_2",
                "СЕЛО_ПІВДЕННО_СХІДНЕ_2", "СЕЛО_ПІВДЕННЕ_2",
                "СЕЛО_ПІВДЕННО_ЗАХІДНЕ", "СЕЛО_ЗАХІДНЕ_2"
            };
            foreach (string settlement in requiredOuterSettlements)
                if (GameObject.Find(settlement) == null)
                    errors.Add("Expanded-world rural settlement is missing: " + settlement);

            GameObject environmentRoot = GameObject.Find("TACTICAL FORESTS AND COVER");
            if (environmentRoot == null)
            {
                errors.Add("Tactical forest and cover environment is missing.");
            }
            else
            {
                int treeCount = 0;
                int brushCount = 0;
                int rockCount = 0;
                int agriculturalFieldCount = 0;
                for (int i = 0; i < environmentRoot.transform.childCount; i++)
                {
                    string childName = environmentRoot.transform.GetChild(i).name;
                    if (childName.StartsWith("IMPORTED_TREE_") || childName.StartsWith("PINE_TREE_"))
                        treeCount++;
                    else if (childName.StartsWith("FIELD_BRUSH_"))
                        brushCount++;
                    else if (childName.StartsWith("ROCK_OUTCROP_"))
                        rockCount++;
                    else if (childName.StartsWith("AGRICULTURAL_FIELD_"))
                        agriculturalFieldCount++;
                }
                if (treeCount < 800)
                    errors.Add("Expanded 4 km battlefield requires at least 800 forest trees; found " + treeCount + ".");
                if (brushCount < 500)
                    errors.Add("Expanded battlefield requires at least 500 field brush clusters; found " + brushCount + ".");
                if (rockCount < 90)
                    errors.Add("Expanded battlefield requires at least 90 rock outcrops; found " + rockCount + ".");
                if (agriculturalFieldCount < 8)
                    errors.Add("Expanded battlefield requires eight batched agricultural fields; found " + agriculturalFieldCount + ".");
            }

            if (Object.FindFirstObjectByType<NetworkSquadRoster>() == null)
                errors.Add("NetworkSquadRoster scene object is missing.");
            NetworkMatchDirector matchDirector = Object.FindFirstObjectByType<NetworkMatchDirector>();
            if (matchDirector == null)
                errors.Add("NetworkMatchDirector scene object is missing.");
            else
            {
                SerializedObject matchSettings = new SerializedObject(matchDirector);
                SerializedProperty majoritySectors = matchSettings.FindProperty("sectorsForMajority");
                SerializedProperty majorityDuration = matchSettings.FindProperty("majorityHoldSeconds");
                if (majoritySectors == null || majoritySectors.intValue != 13)
                    errors.Add("A faction must hold at least 13 of 16 sectors to win by majority.");
                if (majorityDuration == null || Mathf.Abs(majorityDuration.floatValue - 90f) > 0.01f)
                    errors.Add("A 13-sector majority must be held continuously for 90 seconds.");
            }
            NetworkFrontlineCampaignController[] campaignControllers =
                Object.FindObjectsByType<NetworkFrontlineCampaignController>(FindObjectsSortMode.None);
            if (campaignControllers.Length != 1)
                errors.Add("Expected exactly one NetworkFrontlineCampaignController for server-authoritative territory and logistics.");
            foreach (NetworkFrontlineCampaignController campaignController in campaignControllers)
                if (campaignController.GetComponent<NetworkObject>() == null)
                    errors.Add("NetworkFrontlineCampaignController is missing its NetworkObject.");

            FrontlineCampaignHud[] campaignHuds =
                Object.FindObjectsByType<FrontlineCampaignHud>(FindObjectsSortMode.None);
            if (campaignHuds.Length != 1)
                errors.Add("Expected exactly one FrontlineCampaignHud on the Android UI.");

            SectorCapturePoint[] capturePoints =
                Object.FindObjectsByType<SectorCapturePoint>(FindObjectsSortMode.None);
            if (capturePoints.Length != 16)
                errors.Add("Expected exactly 16 networked sector capture points.");
            foreach (SectorCapturePoint capturePoint in capturePoints)
                if (capturePoint.GetComponent<NetworkObject>() == null)
                    errors.Add("Sector capture point is missing its NetworkObject: " + capturePoint.name);
            if (Object.FindFirstObjectByType<NetworkSessionMenu>() == null)
                warnings.Add("Legacy IMGUI session menu is missing.");

            EventSystem eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null) errors.Add("EventSystem is missing.");
            else if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
                errors.Add("EventSystem must use InputSystemUIInputModule.");
            if (Object.FindFirstObjectByType<Canvas>() == null)
                errors.Add("Android UI Canvas is missing.");

            // A valid EventSystem/Canvas alone does not prove the mobile shooter
            // controls were authored. Audit the actual touch components that make
            // movement, camera, weapons, radio and vehicles usable on Android.
            if (Object.FindFirstObjectByType<VirtualJoystick>() == null)
                errors.Add("Android movement joystick is missing.");
            if (Object.FindFirstObjectByType<CameraLookTouchArea>() == null)
                errors.Add("Android right-side camera look area is missing.");
            if (Object.FindFirstObjectByType<TouchActionButton>() == null)
                errors.Add("Android soldier action buttons are missing.");
            if (Object.FindFirstObjectByType<TouchWeaponButton>() == null)
                errors.Add("Android fire/reload buttons are missing.");
            if (Object.FindFirstObjectByType<TouchAimButton>() == null)
                errors.Add("Android aim button is missing.");
            if (Object.FindFirstObjectByType<TouchRadioButton>() == null)
                errors.Add("Android tap-to-toggle radio button is missing.");
            if (Object.FindFirstObjectByType<VehicleTouchButton>() == null)
                errors.Add("Android vehicle driving controls are missing.");

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            if (prefab == null) errors.Add("NetworkSoldierPlayer prefab is missing.");
            else
            {
                Check<NetworkObject>(prefab, errors);
                Check<NetworkTransform>(prefab, errors);
                Check<CharacterController>(prefab, errors);
                Check<FactionIdentity>(prefab, errors);
                Check<NetworkFactionSelection>(prefab, errors);
                Check<CombatHealth>(prefab, errors);
                Check<ThirdPersonMotor>(prefab, errors);
                Check<GroundImprintTrail>(prefab, errors);
                Check<NetworkThirdPersonInputRelay>(prefab, errors);
                Check<NetworkInfantryWeapon>(prefab, errors);
                Check<WeaponInputBridge>(prefab, errors);
                Check<NetworkPlayerRespawn>(prefab, errors);
                Check<NetworkRadioTransmitter>(prefab, errors);
                Check<NetworkRadioVoiceTransport>(prefab, errors);
                Check<NetworkCamouflageShop>(prefab, errors);
                Check<NetworkAccountCosmetics>(prefab, errors);
                Check<NetworkBuildingInterior>(prefab, errors);
                Check<NetworkSoldierVisuals>(prefab, errors);
                Check<SoldierFootstepAudio>(prefab, errors);
                Check<NetworkTacticalHud>(prefab, errors);

                AudioClip[] ak47Audio = Resources.LoadAll<AudioClip>("CombatAudio/AK47");
                AudioClip[] dmrAudio = Resources.LoadAll<AudioClip>("CombatAudio/DMR");
                AudioClip[] shotgunAudio = Resources.LoadAll<AudioClip>("CombatAudio/Shotgun");
                AudioClip[] pistolAudio = Resources.LoadAll<AudioClip>("CombatAudio/Pistol");
                AudioClip[] sandFootsteps = Resources.LoadAll<AudioClip>("CombatAudio/Footsteps/Sand");
                AudioClip[] stoneFootsteps = Resources.LoadAll<AudioClip>("CombatAudio/Footsteps/Stone");
                if (ak47Audio.Length < 2 || dmrAudio.Length < 2 ||
                    shotgunAudio.Length < 2 || pistolAudio.Length < 2)
                    errors.Add("Recorded CC0 weapon audio is incomplete; require two takes for rifle, DMR, shotgun and pistol.");
                if (sandFootsteps.Length < 6 || stoneFootsteps.Length < 6)
                    errors.Add("Recorded CC0 soldier footstep audio is incomplete; require six sand and six stone takes.");

                NetworkInfantryWeapon weaponSystem = prefab.GetComponent<NetworkInfantryWeapon>();
                if (weaponSystem != null)
                {
                    SerializedObject weaponSerialized = new SerializedObject(weaponSystem);
                    if (weaponSerialized.FindProperty("serverMuzzle").objectReferenceValue == null)
                        errors.Add("NetworkInfantryWeapon server muzzle transform is not assigned.");
                }
                Camera playerCamera = prefab.GetComponentInChildren<Camera>(true);
                if (playerCamera == null)
                    errors.Add("Player prefab camera is missing.");
                else if (playerCamera.tag != "MainCamera")
                    errors.Add("Owner player camera must be tagged MainCamera for camera-relative aiming.");
                if (playerCamera != null)
                {
                    UniversalAdditionalCameraData cameraData =
                        playerCamera.GetComponent<UniversalAdditionalCameraData>();
                    if (cameraData == null || !cameraData.renderPostProcessing)
                        errors.Add("Owner player camera must enable URP cinematic post-processing.");
                    else if (cameraData.antialiasing == AntialiasingMode.None)
                        errors.Add("Owner player camera must enable mobile antialiasing.");
                }
                if (prefab.GetComponentInChildren<AudioListener>(true) == null)
                    errors.Add("Player prefab AudioListener is missing.");
                NetworkSoldierVisuals visuals = prefab.GetComponent<NetworkSoldierVisuals>();
                if (visuals != null)
                {
                    var so = new SerializedObject(visuals);
                    string[] slots = { "zsuMale", "zsuFemale", "occupierMale", "occupierFemale" };
                    foreach (string slot in slots)
                    {
                        GameObject model = so.FindProperty(slot).objectReferenceValue as GameObject;
                        if (model == null)
                        {
                            errors.Add("Soldier model slot is empty or GLB import failed: " + slot);
                            continue;
                        }
                        if (!HasRenderable3DGeometry(model))
                            errors.Add("Soldier model has no valid visible 3D mesh geometry: " + slot);
                        Animator animator = model.GetComponentInChildren<Animator>(true);
                        if (animator == null)
                            errors.Add("Soldier model has no Animator: " + slot);
                        else
                            ValidateHumanoidAnimator(animator, slot, errors);
                        if (!HasRightHandBone(model))
                            errors.Add("Soldier model has no compatible Hand_R/right-hand bone for weapon attachment: " + slot);
                        if (!HasLeftUpperArmBone(model))
                            errors.Add("Soldier model has no left upper-arm bone for faction tape: " + slot);
                    }
                    foreach (string rosterName in new[] { "zsuVariants", "occupierVariants" })
                    {
                        SerializedProperty roster = so.FindProperty(rosterName);
                        if (roster == null || roster.arraySize != 12)
                        {
                            errors.Add("Faction soldier roster must contain exactly 12 imported model variants: " + rosterName);
                            continue;
                        }
                        for (int i = 0; i < roster.arraySize; i++)
                        {
                            GameObject model = roster.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                            if (model == null)
                                errors.Add("Faction soldier model is missing: " + rosterName + "[" + i + "]");
                            else
                            {
                                if (!HasRenderable3DGeometry(model))
                                    errors.Add("Faction roster entry has no valid visible 3D mesh geometry: " + rosterName + "[" + i + "]");
                                Animator rosterAnimator = model.GetComponentInChildren<Animator>(true);
                                if (rosterAnimator == null)
                                    errors.Add("Faction soldier model has no Animator: " + rosterName + "[" + i + "]");
                                else
                                    ValidateHumanoidAnimator(rosterAnimator, rosterName + "[" + i + "]", errors);

                                // Only these nine variants are approved for ordinary infantry.
                                // Verify that each has a real imported uniform slot that the
                                // faction material mapper can replace (including FieldOfficer's
                                // Dress_Olive and Shirt_Khaki material names).
                                bool approvedInfantry = i == 0 || i == 1 || i == 2 || i == 3 ||
                                    i == 6 || i == 7 || i == 8 || i == 9 || i == 11;
                                if (approvedInfantry)
                                {
                                    bool hasUniformSlot = false;
                                    foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
                                    {
                                        foreach (Material material in renderer.sharedMaterials)
                                        {
                                            if (material == null) continue;
                                            string materialName = material.name.ToLowerInvariant();
                                            if (materialName.Contains("camo") ||
                                                materialName.Contains("shirt") ||
                                                materialName.Contains("dress") ||
                                                materialName.Contains("snow") ||
                                                materialName.Contains("knit") ||
                                                materialName.Contains("scarf") ||
                                                materialName.Contains("desert") ||
                                                materialName.Contains("jungle") ||
                                                materialName.Contains("tie"))
                                            {
                                                hasUniformSlot = true;
                                                break;
                                            }
                                        }
                                        if (hasUniformSlot) break;
                                    }
                                    if (!hasUniformSlot)
                                        errors.Add("Approved infantry model has no replaceable faction uniform material slot: " +
                                            rosterName + "[" + i + "]");
                                }
                            }
                        }
                    }
                    // The two armies must retain four separately authored 3D
                    // camouflage materials; a missing texture or a shared material
                    // silently collapses the visual distinction between factions.
                    string[] factionMaterialNames =
                    {
                        "zsuPixelMaterial", "zsuMulticamMaterial",
                        "occupierFieldMaterial", "occupierMulticamMaterial"
                    };
                    var factionMaterials = new System.Collections.Generic.HashSet<Material>();
                    foreach (string materialName in factionMaterialNames)
                    {
                        Material factionMaterial =
                            so.FindProperty(materialName).objectReferenceValue as Material;
                        if (factionMaterial == null)
                        {
                            errors.Add("Faction-specific uniform camouflage material is missing: " + materialName);
                            continue;
                        }
                        if (factionMaterial.mainTexture == null)
                            errors.Add("Faction camouflage material has no 3D fabric texture: " + materialName);
                        if (factionMaterial.GetTexture("_BumpMap") == null)
                            errors.Add("Faction camouflage material is missing its fabric weave normal map: " + materialName);
                        if (!factionMaterials.Add(factionMaterial))
                            errors.Add("Faction camouflage slots must use four distinct materials; duplicate at " + materialName);
                    }

                    foreach (string requiredMaterialPath in new[]
                    {
                        "Assets/Game/GeneratedMaterials/Uniforms/ZSU_MM14_Pixel.mat",
                        "Assets/Game/GeneratedMaterials/Uniforms/ZSU_Multicam.mat",
                        "Assets/Game/GeneratedMaterials/Uniforms/Occupier_Field.mat",
                        "Assets/Game/GeneratedMaterials/Uniforms/Occupier_Multicam.mat"
                    })
                    {
                        if (AssetDatabase.LoadAssetAtPath<Material>(requiredMaterialPath) == null)
                            errors.Add("Required authored faction uniform material asset is missing: " + requiredMaterialPath);
                    }

                    NetworkFactionSelection factionSelection = prefab.GetComponent<NetworkFactionSelection>();
                    if (factionSelection == null)
                        errors.Add("Online player prefab must include server-validated ZSU vs occupier faction selection.");
                    RuntimeAnimatorController assignedController =
                        so.FindProperty("soldierAnimatorController").objectReferenceValue as RuntimeAnimatorController;
                    if (assignedController == null)
                        errors.Add("Soldier locomotion Animator Controller is missing (Idle/Walk/Run clips required).");
                    else
                        ValidateSoldierAnimatorController(assignedController, errors);

                    GameObject baseSoldier = so.FindProperty("zsuMale").objectReferenceValue as GameObject;
                    Animator baseAnimator = baseSoldier != null
                        ? baseSoldier.GetComponentInChildren<Animator>(true) : null;
                    if (baseAnimator != null && baseAnimator.avatar != null)
                        ValidateRetargetedAnimationAssets(baseAnimator.avatar, errors);

                    GameObject rifle = so.FindProperty("rifleModel").objectReferenceValue as GameObject;
                    if (rifle == null)
                        errors.Add("Assault rifle GLB is not imported or assigned to NetworkSoldierVisuals.");
                    GameObject marksman = so.FindProperty("marksmanModel").objectReferenceValue as GameObject;
                    if (marksman == null)
                        errors.Add("DMR GLB is not imported or assigned to NetworkSoldierVisuals.");
                    GameObject shotgun = so.FindProperty("shotgunModel").objectReferenceValue as GameObject;
                    if (shotgun == null)
                        errors.Add("Pump shotgun GLB is not imported or assigned to NetworkSoldierVisuals.");
                    GameObject pistol = so.FindProperty("pistolModel").objectReferenceValue as GameObject;
                    if (pistol == null)
                        errors.Add("Makarov PM visual model is not generated or assigned to NetworkSoldierVisuals.");
                }
            }

            const string vehiclePath = "Assets/Game/Prefabs/NetworkMilitaryUtilityVehicle.prefab";
            GameObject vehiclePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(vehiclePath);
            if (vehiclePrefab == null)
                errors.Add("NetworkMilitaryUtilityVehicle prefab is missing.");
            else
            {
                CheckVehicle<NetworkObject>(vehiclePrefab, errors);
                CheckVehicle<NetworkTransform>(vehiclePrefab, errors);
                CheckVehicle<Rigidbody>(vehiclePrefab, errors);
                CheckVehicle<VehicleDriveController>(vehiclePrefab, errors);
                CheckVehicle<NetworkVehicleController>(vehiclePrefab, errors);
                CheckVehicle<NetworkVehicleHealth>(vehiclePrefab, errors);
                CheckVehicle<NetworkVehicleTireDamage>(vehiclePrefab, errors);
                CheckVehicle<NetworkVehicleWheelVisualSync>(vehiclePrefab, errors);
                CheckVehicle<GroundImprintTrail>(vehiclePrefab, errors);
                if (!HasRenderable3DGeometry(vehiclePrefab))
                    errors.Add("Utility 4x4 prefab has no valid visible 3D mesh geometry.");
                if (vehiclePrefab.GetComponentsInChildren<WheelCollider>(true).Length < 4)
                    errors.Add("Vehicle prefab must have four WheelColliders.");
                LODGroup vehicleLod = vehiclePrefab.GetComponent<LODGroup>();
                if (vehicleLod == null)
                    errors.Add("Utility 4x4 prefab is missing its distance-based LODGroup.");
                else
                {
                    LOD[] levels = vehicleLod.GetLODs();
                    if (levels.Length != 2 || levels[0].renderers == null || levels[0].renderers.Length == 0 ||
                        levels[1].renderers == null || levels[1].renderers.Length == 0)
                        errors.Add("Utility 4x4 prefab must contain populated high-detail LOD0 and optimized LOD1 levels.");
                }
            }
            GameObject utilityVehicleLod1 = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Models/Vehicles/MilitaryUtilityVehicle_LOD1.glb");
            if (!HasRenderable3DGeometry(utilityVehicleLod1))
                errors.Add("Optimized MilitaryUtilityVehicle_LOD1.glb must import with renderable 3D geometry.");

            foreach (string lightVehiclePath in new[]
            {
                "Assets/Game/Prefabs/NetworkQuadBike.prefab",
                "Assets/Game/Prefabs/NetworkDuneBuggy.prefab"
            })
            {
                GameObject lightVehicle = AssetDatabase.LoadAssetAtPath<GameObject>(lightVehiclePath);
                if (lightVehicle == null)
                {
                    errors.Add("Light vehicle prefab is missing: " + lightVehiclePath);
                    continue;
                }
                CheckVehicle<NetworkObject>(lightVehicle, errors);
                CheckVehicle<NetworkTransform>(lightVehicle, errors);
                CheckVehicle<VehicleDriveController>(lightVehicle, errors);
                CheckVehicle<NetworkVehicleController>(lightVehicle, errors);
                CheckVehicle<NetworkVehicleWheelVisualSync>(lightVehicle, errors);
                CheckVehicle<GroundImprintTrail>(lightVehicle, errors);
                if (!HasRenderable3DGeometry(lightVehicle))
                    errors.Add("Light vehicle prefab has no valid visible 3D mesh geometry: " + lightVehiclePath);
                if (lightVehicle.GetComponentsInChildren<WheelCollider>(true).Length < 4)
                    errors.Add("Light vehicle needs four WheelColliders: " + lightVehiclePath);
            }

            GameObject motorcycle = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Prefabs/NetworkMotorcycleSidecar.prefab");
            if (motorcycle == null)
                errors.Add("Network motorcycle with sidecar prefab is missing.");
            else
            {
                CheckVehicle<NetworkObject>(motorcycle, errors);
                CheckVehicle<NetworkTransform>(motorcycle, errors);
                CheckVehicle<VehicleDriveController>(motorcycle, errors);
                CheckVehicle<NetworkVehicleController>(motorcycle, errors);
                CheckVehicle<NetworkVehicleWheelVisualSync>(motorcycle, errors);
                CheckVehicle<MotorcycleUprightStabilizer>(motorcycle, errors);
                CheckVehicle<GroundImprintTrail>(motorcycle, errors);
                if (!HasRenderable3DGeometry(motorcycle))
                    errors.Add("Motorcycle/sidecar prefab has no valid visible 3D mesh geometry.");
                if (motorcycle.GetComponentsInChildren<WheelCollider>(true).Length < 3)
                    errors.Add("Motorcycle/sidecar prefab must have three WheelColliders.");
            }

            if (Object.FindObjectsByType<NetworkVehicleController>(FindObjectsSortMode.None).Length < 7)
                errors.Add("Expected at least seven placed network vehicles (3 utility 4x4, 2 quad bikes, 1 dune buggy, 1 motorcycle with sidecar).");
            GameObject authoredBuildings = GameObject.Find("AUTHORED URBAN AND INDUSTRIAL BUILDINGS");
            if (authoredBuildings == null)
                errors.Add("Authored CC0 city and industrial buildings are missing.");
            else
            {
                int buildingCount = authoredBuildings.transform.childCount;
                if (buildingCount != 80)
                    errors.Add("Expected 80 authored city/industrial building instances from seven model families; found " + buildingCount + ".");
                int buildingColliders = authoredBuildings.GetComponentsInChildren<MeshCollider>(true).Length;
                if (buildingColliders < 35)
                    errors.Add("Expected collision meshes on authored buildings; found " + buildingColliders + ".");
                LODGroup[] buildingGroups = authoredBuildings.GetComponentsInChildren<LODGroup>(true);
                if (buildingGroups.Length != 53)
                    errors.Add("Expected 53 distance-based building LOD groups; found " + buildingGroups.Length + ".");
                foreach (LODGroup group in buildingGroups)
                {
                    LOD[] levels = group.GetLODs();
                    if (levels.Length != 2 || levels[0].renderers.Length == 0 ||
                        levels[1].renderers.Length == 0 || !HasRenderable3DGeometry(group.gameObject))
                        errors.Add("Building LODGroup must contain populated high- and low-detail levels: " + group.name);
                }
            }

            foreach (string buildingModel in new[]
            {
                "ApartmentBlock", "PublicHousingSlab", "CornerShopBlock", "SteelWarehouse",
                "FactoryHall", "VillageHouse", "AbandonedWarehouse"
            })
            {
                string modelPath = "Assets/Game/Models/Buildings/" + buildingModel + ".glb";
                string lowModelPath = "Assets/Game/Models/Buildings/" + buildingModel + "_LOD2.glb";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) == null)
                    errors.Add("Required CC0 building model is missing or failed to import: " + modelPath);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(lowModelPath) == null)
                    errors.Add("Required CC0 building LOD2 model is missing or failed to import: " + lowModelPath);
            }

            if (Object.FindObjectsByType<NetworkWorldTimeController>(FindObjectsSortMode.None).Length != 1)
                errors.Add("Expected exactly one shared network day/night controller.");
            if (Object.FindObjectsByType<NetworkWeatherController>(FindObjectsSortMode.None).Length != 1)
                errors.Add("Expected exactly one shared deterministic weather controller.");

            GameObject environment = GameObject.Find("TACTICAL FORESTS AND COVER");
            if (environment == null)
                errors.Add("Procedural forest and sector cover environment is missing.");
            else
            {
                int trees = 0;
                int importedTrees = 0;
                bool hasScotsPine = false;
                bool hasNorwaySpruce = false;
                bool hasLombardyPoplar = false;
                bool hasDeadSpruce = false;
                foreach (Transform child in environment.transform)
                {
                    if (child.name.StartsWith("PINE_TREE_")) trees++;
                    if (!child.name.StartsWith("IMPORTED_TREE_")) continue;
                    trees++;
                    importedTrees++;
                    hasScotsPine |= child.name.Contains("ScotsPine");
                    hasNorwaySpruce |= child.name.Contains("NorwaySpruce");
                    hasLombardyPoplar |= child.name.Contains("LombardyPoplar");
                    hasDeadSpruce |= child.name.Contains("DeadSpruce");
                }
                if (trees < 200)
                    errors.Add("Expected at least 200 forest trees; found " + trees + ".");
                if (importedTrees < 200)
                    errors.Add("Expected at least 200 imported detailed forest trees; found " + importedTrees + ".");
                LODGroup[] treeLodGroups = environment.GetComponentsInChildren<LODGroup>(true);
                if (treeLodGroups.Length < importedTrees)
                    errors.Add("Every imported forest tree must have a distance LOD group; found " +
                        treeLodGroups.Length + " LOD groups for " + importedTrees + " imported trees.");
                foreach (LODGroup treeLod in treeLodGroups)
                {
                    LOD[] levels = treeLod.GetLODs();
                    if (levels.Length < 2 || levels[0].renderers.Length == 0 ||
                        levels[1].renderers.Length == 0)
                        errors.Add("Forest tree LOD must include detailed and distant 3D renderers: " + treeLod.name);
                }
                if (!hasScotsPine || !hasNorwaySpruce || !hasLombardyPoplar || !hasDeadSpruce)
                    errors.Add("Forest must include imported Scots pine, Norway spruce, Lombardy poplar and dead spruce species.");
                if (environment.GetComponentsInChildren<BoxCollider>(true).Length < 30)
                    errors.Add("Expected concrete barrier colliders around capture sectors.");
                if (environment.GetComponentsInChildren<CapsuleCollider>(true).Length < 500)
                    errors.Add("Expected tree trunks and individual sandbag colliders in the tactical environment.");
            }

            string[] spawns = {
                "ZSU_SPAWN_01", "ZSU_SPAWN_02", "ZSU_SPAWN_03",
                "OCCUPIER_SPAWN_01", "OCCUPIER_SPAWN_02", "OCCUPIER_SPAWN_03"
            };
            foreach (string spawn in spawns)
                if (GameObject.Find(spawn) == null) errors.Add("Spawn point is missing: " + spawn);

            foreach (string dir in new[] { "Assets/Game/GeneratedMeshes", "Assets/Game/GeneratedMaterials", "Assets/Game/Regions" })
                if (!AssetDatabase.IsValidFolder(dir)) warnings.Add("Generated content folder missing: " + dir);

            string report = "Errors: " + errors.Count + "\nWarnings: " + warnings.Count +
                "\n\n" + (errors.Count > 0 ? string.Join("\n", errors) : "No blocking scene/prefab errors.") +
                (warnings.Count > 0 ? "\n\nWarnings:\n" + string.Join("\n", warnings) : "");
            Debug.Log("[Nezlamnyi Rubizh] Validation report\n" + report);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
                return;
            }
            EditorUtility.DisplayDialog(errors.Count == 0 ? "Validation passed" : "Validation found blockers",
                report, "OK");
        }



        private static void ValidateRetargetedAnimationAssets(Avatar sourceAvatar, List<string> errors)
        {
            const string animationFolder = "Assets/Game/Animations/CC0";
            if (!AssetDatabase.IsValidFolder(animationFolder))
            {
                errors.Add("Licensed CC0 soldier animation folder is missing.");
                return;
            }

            int importedModels = 0;
            int importedClips = 0;
            bool hasStandingIdle = false, hasStandingWalk = false, hasRun = false;
            bool hasHit = false, hasDeath = false;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { animationFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                importedModels++;

                if (!importer.importAnimation)
                    errors.Add("Animation FBX has animation import disabled: " + path);
                if (importer.animationType != ModelImporterAnimationType.Human)
                    errors.Add("Animation FBX is not configured as Humanoid: " + path);
                if (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther)
                    errors.Add("Animation FBX must retarget from the soldier Humanoid Avatar: " + path);
                if (importer.sourceAvatar != sourceAvatar)
                    errors.Add("Animation FBX is not mapped to the base soldier Avatar: " + path);

                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    AnimationClip clip = asset as AnimationClip;
                    if (clip == null || clip.name.StartsWith("__preview__") || clip.length <= 0f)
                        continue;
                    importedClips++;
                    string name = clip.name.ToLowerInvariant();
                    if (name.Contains("idle") && !name.Contains("crouch") &&
                        !name.Contains("lying") && !name.Contains("sit") &&
                        !name.Contains("sword") && !name.Contains("zombie") &&
                        !name.Contains("fight") && !name.Contains("talk") &&
                        !name.Contains("phone") && !name.Contains("torch") &&
                        !name.Contains("water") && !name.Contains("folded") &&
                        !name.Contains("holding") && !name.Contains("leaning"))
                        hasStandingIdle = true;
                    if (name.Contains("walk") && !name.Contains("crouch") &&
                        !name.Contains("backward") && !name.Contains("sideways"))
                        hasStandingWalk = true;
                    if (name.Contains("run") && !name.Contains("crouch") &&
                        !name.Contains("backward") && !name.Contains("sideways"))
                        hasRun = true;
                    if (name.Contains("hit_to_the_chest") || name.Contains("hit_knockback") ||
                        name.Contains("hit_to_the_head")) hasHit = true;
                    if (name.Contains("death_fall_backwards") || name.Contains("death")) hasDeath = true;
                }
            }

            if (importedModels != 35)
                errors.Add("Expected all 35 CC0 gameplay animation FBX files; found " + importedModels + ".");
            if (importedClips < 35)
                errors.Add("Expected at least 35 usable imported animation clips; found " + importedClips + ".");
            if (!hasStandingIdle) errors.Add("Retargeted CC0 animation pack has no standing Idle clip distinct from crouch/lying/sitting.");
            if (!hasStandingWalk) errors.Add("Retargeted CC0 animation pack has no forward standing Walk clip distinct from crouched movement.");
            if (!hasRun) errors.Add("Retargeted CC0 animation pack has no Run clip.");
            if (!hasHit) errors.Add("Retargeted CC0 animation pack has no hit-reaction clip.");
            if (!hasDeath) errors.Add("Retargeted CC0 animation pack has no death-fall clip.");
        }

        private static bool HasRenderable3DGeometry(GameObject model)
        {
            if (model == null) return false;
            int validMeshes = 0;
            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = renderer.sharedMesh;
                if (mesh != null && mesh.vertexCount >= 3 && mesh.subMeshCount > 0)
                {
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        if (mesh.GetIndexCount(sub) >= 3) { validMeshes++; break; }
                }
            }
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null || mesh.vertexCount < 3 || mesh.subMeshCount == 0) continue;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled) continue;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    if (mesh.GetIndexCount(sub) >= 3) { validMeshes++; break; }
            }
            return validMeshes > 0;
        }

        private static void ValidateHumanoidAnimator(Animator animator, string label, List<string> errors)
        {
            Avatar avatar = animator.avatar;
            if (avatar == null)
            {
                errors.Add("Soldier Animator has no imported Avatar: " + label);
                return;
            }
            if (!avatar.isValid)
                errors.Add("Soldier Animator Avatar is invalid: " + label);
            if (!avatar.isHuman)
                errors.Add("Soldier Animator Avatar is not Humanoid; shared soldier locomotion clips cannot be safely retargeted: " + label);
        }

        private static void ValidateSoldierAnimatorController(RuntimeAnimatorController runtimeController,
            List<string> errors)
        {
            AnimatorController controller = runtimeController as AnimatorController;
            if (controller == null)
            {
                errors.Add("Soldier Animator Controller must be an editable AnimatorController for locomotion validation.");
                return;
            }

            bool HasParameter(string name, AnimatorControllerParameterType type)
            {
                foreach (AnimatorControllerParameter parameter in controller.parameters)
                    if (parameter.name == name && parameter.type == type) return true;
                return false;
            }

            if (!HasParameter("MoveSpeed", AnimatorControllerParameterType.Float))
                errors.Add("Soldier Animator Controller is missing Float parameter MoveSpeed.");
            if (!HasParameter("Grounded", AnimatorControllerParameterType.Bool))
                errors.Add("Soldier Animator Controller is missing Bool parameter Grounded.");
            if (!HasParameter("Stance", AnimatorControllerParameterType.Int))
                errors.Add("Soldier Animator Controller is missing Int parameter Stance.");
            if (!HasParameter("Hit", AnimatorControllerParameterType.Trigger))
                errors.Add("Soldier Animator Controller is missing Trigger parameter Hit.");
            if (!HasParameter("Death", AnimatorControllerParameterType.Trigger))
                errors.Add("Soldier Animator Controller is missing Trigger parameter Death.");
            if (!HasParameter("Revive", AnimatorControllerParameterType.Trigger))
                errors.Add("Soldier Animator Controller is missing Trigger parameter Revive.");

            if (controller.layers == null || controller.layers.Length == 0)
            {
                errors.Add("Soldier Animator Controller has no animation layer.");
                return;
            }

            AnimatorState defaultState = controller.layers[0].stateMachine.defaultState;
            BlendTree locomotion = defaultState != null ? defaultState.motion as BlendTree : null;
            if (locomotion == null)
            {
                errors.Add("Soldier Animator default state must contain an Idle/Walk/Run locomotion BlendTree.");
                return;
            }

            bool idle = false, walk = false, run = false;
            bool hasHitState = false, hasDeathState = false;
            foreach (ChildMotion child in locomotion.children)
            {
                AnimationClip clip = child.motion as AnimationClip;
                if (clip == null || clip.length <= 0f) continue;
                string name = clip.name.ToLowerInvariant();
                if (name.Contains("idle") && !name.Contains("crouch") &&
                    !name.Contains("lying") && !name.Contains("sit")) idle = true;
                if (name.Contains("walk") && !name.Contains("crouch") &&
                    !name.Contains("backward") && !name.Contains("sideways")) walk = true;
                if (name.Contains("run") && !name.Contains("crouch")) run = true;
            }
            foreach (ChildAnimatorState state in controller.layers[0].stateMachine.states)
            {
                if (state.state == null || state.state.motion == null) continue;
                string stateName = state.state.name.ToLowerInvariant();
                hasHitState |= stateName == "hit_reaction";
                hasDeathState |= stateName == "death_fall_backwards";
            }
            if (!hasHitState) errors.Add("Soldier Animator Controller has no retargeted Hit_Reaction state.");
            if (!hasDeathState) errors.Add("Soldier Animator Controller has no persistent Death_Fall_Backwards state.");
            if (!idle) errors.Add("Soldier locomotion BlendTree has no standing Idle clip; crouched idle is not a substitute.");
            if (!walk) errors.Add("Soldier locomotion BlendTree has no forward standing Walk clip; crouched walk is not a substitute.");
            if (!run) errors.Add("Soldier locomotion BlendTree has no valid Run clip.");
            if (locomotion.blendParameter != "MoveSpeed")
                errors.Add("Soldier locomotion BlendTree must use MoveSpeed as its blend parameter.");
        }

        private static bool HasLeftUpperArmBone(GameObject model)
        {
            foreach (Transform bone in model.GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.Replace(" ", "").ToLowerInvariant();
                if (name == "upperarm_l" || name == "leftarm" ||
                    name.Contains("mixamorig:upperarm_l") || name.Contains("mixamorig:leftarm"))
                    return true;
            }
            return false;
        }

        private static bool HasRightHandBone(GameObject model)
        {
            foreach (Transform bone in model.GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.Replace(" ", "").ToLowerInvariant();
                if (name == "hand_r" || name == "righthand" || name == "hand.r" ||
                    name == "handr" || name == "mixamorig:righthand")
                    return true;
            }
            return false;
        }

        private static void CheckVehicle<T>(GameObject prefab, List<string> errors) where T : Component
        {
            if (prefab.GetComponent<T>() == null)
                errors.Add("Vehicle prefab missing component: " + typeof(T).Name);
        }

        private static void Check<T>(GameObject prefab, List<string> errors) where T : Component
        {
            if (prefab.GetComponent<T>() == null)
                errors.Add("Player prefab missing component: " + typeof(T).Name);
        }
    }
}
#endif
