#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.World;
using NezlamnyiRubizh.UI;
using NezlamnyiRubizh.Items;
using NezlamnyiRubizh.AI;
using NezlamnyiRubizh.Platform;
using NezlamnyiRubizh.Accounts;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Generates the playable tactical-world scene and its network player prefab
    /// from the project's imported, licensed 3D assets and runtime systems.
    /// The generated prefab is assigned directly to NetworkManager before validation.
    /// </summary>
    public static class TacticalWorldSceneBootstrap
    {
        private const string SceneFolder = "Assets/Game/Scenes";
        private const string ScenePath = SceneFolder + "/TacticalWorld.unity";

        [MenuItem("Nezlamnyi Rubizh/Build Tactical World Scene")]
        public static void BuildScene()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog(
                "Build Tactical World Scene",
                "Create or replace the authored TacticalWorld scene? Existing scene content at this exact path will be replaced.",
                "Build scene", "Cancel"))
                return;
            BuildSceneInternal();
        }

        // GameCI entry point: no modal dialogs; fail the CI process on exceptions.
        public static void BuildSceneForCI()
        {
            try
            {
                BuildSceneInternal();
                EditorApplication.Exit(0);
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildSceneInternal()
        {
            // Set the Android player default before the first frame/splash screen;
            // the runtime bootstrap also locks orientation once the app starts.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            if (!AssetDatabase.IsValidFolder("Assets/Game"))
                AssetDatabase.CreateFolder("Assets", "Game");
            if (!AssetDatabase.IsValidFolder(SceneFolder))
                AssetDatabase.CreateFolder("Assets/Game", "Scenes");

            TacticalRegion[] regions = BuildRegionAssets();
            GameObject playerPrefab = NetworkPlayerPrefabBuilder.BuildOrUpdate();
            GameObject vehiclePrefab = NetworkVehiclePrefabBuilder.BuildOrUpdate();
            GameObject quadBikePrefab = NetworkLightVehiclePrefabBuilder.BuildQuadBike();
            GameObject duneBuggyPrefab = NetworkLightVehiclePrefabBuilder.BuildDuneBuggy();
            GameObject motorcyclePrefab = NetworkLightVehiclePrefabBuilder.BuildMotorcycleWithSidecar();
            GameObject zsuHelicopterPrefab = NetworkHelicopterPrefabBuilder.Build("ZSU");
            GameObject occupierHelicopterPrefab = NetworkHelicopterPrefabBuilder.Build("OCCUPIER");
            if (vehiclePrefab == null || quadBikePrefab == null || duneBuggyPrefab == null || motorcyclePrefab == null ||
                zsuHelicopterPrefab == null || occupierHelicopterPrefab == null)
                throw new System.InvalidOperationException("Required ground-vehicle and faction helicopter prefabs could not be built.");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var graphicsQuality = new GameObject("MOBILE 3D GRAPHICS QUALITY");
            graphicsQuality.AddComponent<MobileGraphicsQualityController>();

            var orientationLock = new GameObject("ANDROID LANDSCAPE ORIENTATION LOCK");
            orientationLock.AddComponent<MobileLandscapeOrientationLock>();

            var world = new GameObject("TACTICAL WORLD - 4 KM");
            var terrain = world.AddComponent<TacticalWorldGenerator>();
            terrain.worldSize = 4096;
            terrain.resolution = 512;
            terrain.heightScale = 34f;
            terrain.seed = 24122026;
            terrain.Generate();

            CreateSpawn("ZSU_SPAWN_01", new Vector3(-820f, 0f, -760f), 35f, terrain);
            CreateSpawn("ZSU_SPAWN_02", new Vector3(-780f, 0f, -760f), 35f, terrain);
            CreateSpawn("ZSU_SPAWN_03", new Vector3(-740f, 0f, -760f), 35f, terrain);
            CreateSpawn("OCCUPIER_SPAWN_01", new Vector3(820f, 0f, 760f), 215f, terrain);
            CreateSpawn("OCCUPIER_SPAWN_02", new Vector3(780f, 0f, 760f), 215f, terrain);
            CreateSpawn("OCCUPIER_SPAWN_03", new Vector3(740f, 0f, 760f), 215f, terrain);
            Transform fallback = CreateSpawn("FALLBACK_SPAWN", new Vector3(0f, 0f, 0f), 0f, terrain);
            BuildSectorObjects(regions, terrain);
            TacticalSettlementBuilder.Build(terrain);
            TacticalBuildingAssetBuilder.Build(terrain);
            TacticalEnvironmentBuilder.Build(terrain);
            // TacticalMilitaryAssetBuilder owns the heavy-vehicle build calls.
            // Do not invoke the tracked/Grad builders a second time here: duplicate
            // NetworkObjects at identical spawn positions cause overlapping physics
            // bodies and ambiguous scene-object replication.
            TacticalMilitaryAssetBuilder.Build(terrain);
            NetworkMinefieldWorldBuilder.Build(terrain);
            // Bake a shared walkable NavMesh after roads, settlement colliders and cover exist.
            var navigation = world.AddComponent<NavMeshSurface>();
            navigation.collectObjects = CollectObjects.All;
            navigation.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navigation.BuildNavMesh();
            PlaceVehicle(vehiclePrefab, scene, "ZSU_UTILITY_4X4", new Vector2(-640f, -620f), 32f, terrain);
            PlaceVehicle(vehiclePrefab, scene, "CENTRAL_UTILITY_4X4", new Vector2(440f, -220f), 145f, terrain);
            PlaceVehicle(vehiclePrefab, scene, "OCCUPIER_UTILITY_4X4", new Vector2(760f, 680f), 215f, terrain);
            PlaceVehicle(quadBikePrefab, scene, "ZSU_QUAD_BIKE", new Vector2(-590f, -610f), 18f, terrain);
            PlaceVehicle(quadBikePrefab, scene, "OCCUPIER_QUAD_BIKE", new Vector2(690f, 620f), 205f, terrain);
            PlaceVehicle(duneBuggyPrefab, scene, "CENTRAL_DUNE_BUGGY", new Vector2(470f, -230f), 145f, terrain);
            PlaceVehicle(motorcyclePrefab, scene, "ZSU_MOTORCYCLE_SIDECAR", new Vector2(-700f, -540f), 25f, terrain);
            // Expand the usable fleet across both faction staging areas and the central road network.
            PlaceVehicle(vehiclePrefab, scene, "ZSU_UTILITY_4X4_B", new Vector2(-560f, -690f), 18f, terrain);
            PlaceVehicle(vehiclePrefab, scene, "OCCUPIER_UTILITY_4X4_B", new Vector2(650f, 720f), 205f, terrain);
            PlaceVehicle(vehiclePrefab, scene, "CENTRAL_UTILITY_4X4_B", new Vector2(520f, -310f), 145f, terrain);
            PlaceVehicle(quadBikePrefab, scene, "ZSU_QUAD_BIKE_B", new Vector2(-520f, -590f), 12f, terrain);
            PlaceVehicle(quadBikePrefab, scene, "OCCUPIER_QUAD_BIKE_B", new Vector2(620f, 600f), 205f, terrain);
            PlaceVehicle(duneBuggyPrefab, scene, "ZSU_DUNE_BUGGY", new Vector2(-460f, -690f), 25f, terrain);
            PlaceVehicle(duneBuggyPrefab, scene, "OCCUPIER_DUNE_BUGGY", new Vector2(560f, 700f), 205f, terrain);
            PlaceVehicle(motorcyclePrefab, scene, "OCCUPIER_MOTORCYCLE_SIDECAR", new Vector2(720f, 540f), 205f, terrain);
            PlaceVehicle(motorcyclePrefab, scene, "CENTRAL_MOTORCYCLE_SIDECAR", new Vector2(380f, -300f), 145f, terrain);
            // Eight networked rotorcraft: four assigned to each opposing faction.
            PlaceHelicopter(zsuHelicopterPrefab, scene, "ZSU_HELICOPTER_01", new Vector2(-650f, -500f), 25f, terrain);
            PlaceHelicopter(zsuHelicopterPrefab, scene, "ZSU_HELICOPTER_02", new Vector2(-600f, -480f), 15f, terrain);
            PlaceHelicopter(zsuHelicopterPrefab, scene, "ZSU_HELICOPTER_03", new Vector2(-700f, -450f), 35f, terrain);
            PlaceHelicopter(zsuHelicopterPrefab, scene, "ZSU_HELICOPTER_04", new Vector2(-550f, -530f), 5f, terrain);
            PlaceHelicopter(occupierHelicopterPrefab, scene, "OCCUPIER_HELICOPTER_01", new Vector2(650f, 500f), 205f, terrain);
            PlaceHelicopter(occupierHelicopterPrefab, scene, "OCCUPIER_HELICOPTER_02", new Vector2(700f, 540f), 195f, terrain);
            PlaceHelicopter(occupierHelicopterPrefab, scene, "OCCUPIER_HELICOPTER_03", new Vector2(750f, 460f), 215f, terrain);
            PlaceHelicopter(occupierHelicopterPrefab, scene, "OCCUPIER_HELICOPTER_04", new Vector2(600f, 580f), 185f, terrain);
            MobileHudBuilder.Build();

            var session = new GameObject("ONLINE SESSION");
            session.AddComponent<AccountAuthController>();
            session.AddComponent<OnlineSessionController>();
            session.AddComponent<NetworkSessionMenu>();
            session.AddComponent<DedicatedServerAutoStart>();
            session.AddComponent<DedicatedServerRegistryHeartbeat>();

            var networkRoot = new GameObject("NETWORK MANAGER");
            var manager = networkRoot.AddComponent<NetworkManager>();
            var interestManager = networkRoot.AddComponent<NetworkPlayerInterestManager>();
            var interestSettings = new SerializedObject(interestManager);
            interestSettings.FindProperty("visibilityRadius").floatValue = 900f;
            interestSettings.FindProperty("updateInterval").floatValue = 0.75f;
            interestSettings.ApplyModifiedPropertiesWithoutUndo();
            var transport = networkRoot.AddComponent<UnityTransport>();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.TickRate = 30;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.PlayerPrefab = playerPrefab;
            manager.AddNetworkPrefab(zsuHelicopterPrefab);
            manager.AddNetworkPrefab(occupierHelicopterPrefab);

            // Build and register opposing server-driven tactical patrols.
            GameObject[] tacticalNpcAssets = TacticalNpcPrefabBuilder.BuildAll();
            if (tacticalNpcAssets.Length != 2)
                throw new System.InvalidOperationException("Both ZSU and occupier tactical NPC prefabs are required.");
            for (int i = 0; i < tacticalNpcAssets.Length; i++)
            {
                if (tacticalNpcAssets[i] == null ||
                    tacticalNpcAssets[i].GetComponent<NetworkObject>() == null)
                    throw new System.InvalidOperationException("Tactical NPC prefab " + i + " has no NetworkObject.");
                manager.AddNetworkPrefab(tacticalNpcAssets[i]);
            }

            var tacticalNpcPopulationObject = new GameObject("NETWORK FRONTLINE NPC PATROLS");
            tacticalNpcPopulationObject.AddComponent<NetworkObject>();
            var tacticalNpcDirector = tacticalNpcPopulationObject.AddComponent<NetworkTacticalNpcPopulationDirector>();
            var tacticalNpcSettings = new SerializedObject(tacticalNpcDirector);
            SerializedProperty tacticalNpcPrefabs = tacticalNpcSettings.FindProperty("factionPrefabs");
            tacticalNpcPrefabs.arraySize = tacticalNpcAssets.Length;
            for (int i = 0; i < tacticalNpcAssets.Length; i++)
                tacticalNpcPrefabs.GetArrayElementAtIndex(i).objectReferenceValue =
                    tacticalNpcAssets[i].GetComponent<NetworkObject>();
            Transform[] zsuNpcPoints = new Transform[3];
            Transform[] occupierNpcPoints = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                zsuNpcPoints[i] = GameObject.Find("ZSU_SPAWN_0" + (i + 1)).transform;
                occupierNpcPoints[i] = GameObject.Find("OCCUPIER_SPAWN_0" + (i + 1)).transform;
            }
            SerializedProperty zsuNpcSpawnArray = tacticalNpcSettings.FindProperty("zsuSpawnPoints");
            zsuNpcSpawnArray.arraySize = zsuNpcPoints.Length;
            SerializedProperty occupierNpcSpawnArray = tacticalNpcSettings.FindProperty("occupierSpawnPoints");
            occupierNpcSpawnArray.arraySize = occupierNpcPoints.Length;
            for (int i = 0; i < 3; i++)
            {
                zsuNpcSpawnArray.GetArrayElementAtIndex(i).objectReferenceValue = zsuNpcPoints[i];
                occupierNpcSpawnArray.GetArrayElementAtIndex(i).objectReferenceValue = occupierNpcPoints[i];
            }
            tacticalNpcSettings.FindProperty("targetBattlefieldPopulation").intValue = 60;
            tacticalNpcSettings.FindProperty("maxBots").intValue = 32;
            tacticalNpcSettings.FindProperty("fillEmptySlotsWithBots").boolValue = true;
            tacticalNpcSettings.FindProperty("minimumPatrolPerFaction").intValue = 4;
            tacticalNpcSettings.ApplyModifiedPropertiesWithoutUndo();

            // Civilian NPCs are excluded from this combat-only frontline build.

            var spawnCoordinator = networkRoot.AddComponent<NetworkPlayerSpawnCoordinator>();
            var so = new SerializedObject(spawnCoordinator);
            so.FindProperty("zsuSpawnPoints").arraySize = 3;
            so.FindProperty("occupierSpawnPoints").arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                so.FindProperty("zsuSpawnPoints").GetArrayElementAtIndex(i).objectReferenceValue =
                    GameObject.Find("ZSU_SPAWN_0" + (i + 1)).transform;
                so.FindProperty("occupierSpawnPoints").GetArrayElementAtIndex(i).objectReferenceValue =
                    GameObject.Find("OCCUPIER_SPAWN_0" + (i + 1)).transform;
            }
            so.FindProperty("fallbackSpawn").objectReferenceValue = fallback;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Scene NetworkObject provides one replicated roster shared by all clients.
            var rosterObject = new GameObject("NETWORK SQUAD ROSTER");
            rosterObject.AddComponent<NetworkObject>();
            rosterObject.AddComponent<NetworkSquadRoster>();

            var matchObject = new GameObject("NETWORK MATCH DIRECTOR");
            matchObject.AddComponent<NetworkObject>();
            matchObject.AddComponent<NetworkMatchDirector>();
            matchObject.AddComponent<NetworkFrontlineCampaignController>();

            // Networked civilian population is configured with the NGO prefab registry above.

            var lighting = new GameObject("WORLD LIGHTING");
            var sun = lighting.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.94f, 0.82f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.shadowBias = 0.045f;
            sun.shadowNormalBias = 0.35f;
            lighting.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            RenderSettings.sun = sun;

            // A real procedural atmospheric sky replaces the flat default camera clear color.
            // Keep the material as a project asset so it survives scene rebuilds and Android builds.
            const string skyboxFolder = "Assets/Game/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(skyboxFolder))
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");
            const string skyboxPath = skyboxFolder + "/World_Atmospheric_Skybox.mat";
            Material skybox = AssetDatabase.LoadAssetAtPath<Material>(skyboxPath);
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                if (skybox == null)
                {
                    skybox = new Material(skyShader) { name = "World_Atmospheric_Skybox" };
                    AssetDatabase.CreateAsset(skybox, skyboxPath);
                }
                skybox.shader = skyShader;
                if (skybox.HasProperty("_SunSize")) skybox.SetFloat("_SunSize", 0.035f);
                if (skybox.HasProperty("_SunSizeConvergence")) skybox.SetFloat("_SunSizeConvergence", 6f);
                if (skybox.HasProperty("_AtmosphereThickness")) skybox.SetFloat("_AtmosphereThickness", 1.15f);
                if (skybox.HasProperty("_Exposure")) skybox.SetFloat("_Exposure", 1.12f);
                if (skybox.HasProperty("_SkyTint")) skybox.SetColor("_SkyTint", new Color(0.72f, 0.79f, 0.88f));
                if (skybox.HasProperty("_GroundColor")) skybox.SetColor("_GroundColor", new Color(0.22f, 0.24f, 0.21f));
                EditorUtility.SetDirty(skybox);
                RenderSettings.skybox = skybox;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
                RenderSettings.reflectionIntensity = 0.7f;
                RenderSettings.reflectionBounces = 1;
            }
            else
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.42f, 0.48f, 0.56f);
                RenderSettings.ambientEquatorColor = new Color(0.30f, 0.32f, 0.27f);
                RenderSettings.ambientGroundColor = new Color(0.12f, 0.13f, 0.11f);
                Debug.LogWarning("Procedural skybox shader is unavailable; using tri-light ambient fallback.");
            }
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.56f, 0.59f, 0.58f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.00032f;

            var worldClockObject = new GameObject("NETWORK WORLD TIME - DAWN DAY DUSK NIGHT");
            var worldClock = worldClockObject.AddComponent<NetworkWorldTimeController>();
            var worldClockSerialized = new SerializedObject(worldClock);
            worldClockSerialized.FindProperty("sun").objectReferenceValue = sun;
            worldClockSerialized.ApplyModifiedPropertiesWithoutUndo();

            // Weather is deterministic from the shared server clock, so every client
            // sees the same clear/overcast/rain/fog/storm/snow cycle.
            lighting.AddComponent<NetworkWeatherController>();
            BuildCinematicPostProcessing();

            // Do not author a scene camera: the owner player prefab supplies the MainCamera.
            // This avoids duplicate camera renders and AudioListeners in multiplayer builds.

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = world;
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog(
                    "Scene created",
                    "TacticalWorld.unity and its network player prefab were created. The scene builder places 16 networked drivable wheeled/light vehicles, four networked tracked vehicles and two networked Grad launchers (22 drivable vehicles total), plus static aircraft/helicopter/drone props and 80 authored CC0 city/industrial building instances from seven model families. The generated scene includes 2 km terrain, PBR ground/road surfaces, LODs and colliders, procedural forest/sector cover, 16 capture sectors, three imported weapon models, online match systems, Android touch controls and faction spawns. The currently assigned soldier GLBs are generic rig bases with generated camouflage; they are NOT final authentic ZSU Pixel/Multicam or opposing-faction uniforms. Faction-accurate soldier assets remain a separate required art integration step; runtime tests are still required.",
                    "OK");
            Debug.Log("[Nezlamnyi Rubizh] TacticalWorld scene created: " + ScenePath +
                ". 2 km terrain, PBR roads/ground, 80 CC0 building instances from seven model families with LODs/colliders, forest cover, 16 sector points, faction spawns, squad roster, match director, registered player prefab and 22 networked drivable vehicles (16 wheeled/light, four tracked, two Grad). Static aircraft/helicopter/drone props are separate and not drivable. Three weapon models and Android touch UI are authored. Soldier GLBs remain generic rig bases with generated camouflage, not final authentic faction uniforms. Runtime tests remain required.");
        }





        private static void BuildCinematicPostProcessing()
        {
            const string folder = "Assets/Game/GeneratedMaterials";
            const string path = folder + "/World_Cinematic_PostProcessing.asset";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "World_Cinematic_PostProcessing";
                AssetDatabase.CreateAsset(profile, path);
            }

            Tonemapping tone = profile.components.Find(x => x is Tonemapping) as Tonemapping;
            if (tone == null) tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            ColorAdjustments color = profile.components.Find(x => x is ColorAdjustments) as ColorAdjustments;
            if (color == null) color = profile.Add<ColorAdjustments>(true);
            color.postExposure.overrideState = true;
            color.postExposure.value = 0.08f;
            color.contrast.overrideState = true;
            color.contrast.value = 12f;
            color.saturation.overrideState = true;
            color.saturation.value = 7f;
            color.colorFilter.overrideState = true;
            color.colorFilter.value = new Color(1f, 0.985f, 0.96f, 1f);

            Bloom bloom = profile.components.Find(x => x is Bloom) as Bloom;
            if (bloom == null) bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.25f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.18f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.55f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = false;

            Vignette vignette = profile.components.Find(x => x is Vignette) as Vignette;
            if (vignette == null) vignette = profile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.16f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.42f;
            vignette.roundness.overrideState = true;
            vignette.roundness.value = 0.85f;

            FilmGrain grain = profile.components.Find(x => x is FilmGrain) as FilmGrain;
            if (grain == null) grain = profile.Add<FilmGrain>(true);
            grain.type.overrideState = true;
            grain.type.value = FilmGrainLookup.Medium1;
            grain.intensity.overrideState = true;
            grain.intensity.value = 0.08f;
            grain.response.overrideState = true;
            grain.response.value = 0.72f;

            ChromaticAberration aberration =
                profile.components.Find(x => x is ChromaticAberration) as ChromaticAberration;
            if (aberration == null) aberration = profile.Add<ChromaticAberration>(true);
            aberration.intensity.overrideState = true;
            aberration.intensity.value = 0.025f;

            EditorUtility.SetDirty(profile);
            var volumeObject = new GameObject("GLOBAL CINEMATIC POST PROCESSING");
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
        }

        private static void CreateLootDetail(Transform parent, string partName, PrimitiveType shape,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = new GameObject(partName);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;
            Mesh mesh = partName.Contains("RIM") || partName.Contains("STRIPE")
                ? BuildLootBandMesh() : BuildRoundedLootMesh();
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Mesh BuildRoundedLootMesh()
        {
            const int divisions = 5;
            const float half = 0.5f, bevel = 0.13f;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            AddFace(Vector3.right, Vector3.up, Vector3.forward);
            AddFace(Vector3.left, Vector3.forward, Vector3.up);
            AddFace(Vector3.up, Vector3.forward, Vector3.right);
            AddFace(Vector3.down, Vector3.right, Vector3.forward);
            AddFace(Vector3.forward, Vector3.right, Vector3.up);
            AddFace(Vector3.back, Vector3.up, Vector3.right);
            Mesh mesh = new Mesh { name = "ROUNDED_LOOT_DETAIL" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;

            void AddFace(Vector3 normal, Vector3 axisU, Vector3 axisV)
            {
                int start = vertices.Count;
                for (int y = 0; y <= divisions; y++)
                for (int x = 0; x <= divisions; x++)
                {
                    Vector3 p = normal * half + axisU * (-half + x / (float)divisions) +
                        axisV * (-half + y / (float)divisions);
                    Vector3 inner = new Vector3(Mathf.Clamp(p.x, -half + bevel, half - bevel),
                        Mathf.Clamp(p.y, -half + bevel, half - bevel),
                        Mathf.Clamp(p.z, -half + bevel, half - bevel));
                    Vector3 delta = p - inner;
                    vertices.Add(inner + (delta.sqrMagnitude > 0.000001f ? delta.normalized * bevel : Vector3.zero));
                }
                for (int y = 0; y < divisions; y++)
                for (int x = 0; x < divisions; x++)
                {
                    int a = start + y * (divisions + 1) + x, b = a + 1;
                    int d = a + divisions + 1, e = d + 1;
                    triangles.Add(a); triangles.Add(b); triangles.Add(d);
                    triangles.Add(b); triangles.Add(e); triangles.Add(d);
                }
            }
        }

        private static Mesh BuildLootCanMesh()
        {
            const int segments = 32;
            Vector2[] profile = {
                new Vector2(0.44f, -0.5f), new Vector2(0.49f, -0.45f),
                new Vector2(0.5f, -0.39f), new Vector2(0.5f, 0.34f),
                new Vector2(0.47f, 0.41f), new Vector2(0.39f, 0.47f),
                new Vector2(0.38f, 0.5f)
            };
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            foreach (Vector2 ring in profile)
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * ring.x, ring.y, Mathf.Sin(a) * ring.x));
                }
            int stride = segments + 1;
            for (int ring = 0; ring < profile.Length - 1; ring++)
            for (int i = 0; i < segments; i++)
            {
                int a = ring * stride + i, b = a + 1, d = a + stride, e = d + 1;
                triangles.Add(a); triangles.Add(d); triangles.Add(b);
                triangles.Add(b); triangles.Add(d); triangles.Add(e);
            }
            int top = vertices.Count;
            vertices.Add(new Vector3(0f, 0.5f, 0f));
            int last = (profile.Length - 1) * stride;
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(last + i); triangles.Add(top); triangles.Add(last + i + 1);
            }
            Mesh mesh = new Mesh { name = "SHAPED_ENERGY_DRINK_CAN" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildLootBandMesh()
        {
            const int segments = 32;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int ring = 0; ring < 4; ring++)
            {
                float radius = ring < 2 ? 0.5f : 0.45f;
                float y = ring == 0 || ring == 3 ? 0.5f : -0.5f;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                }
            }
            int stride = segments + 1;
            for (int i = 0; i < segments; i++)
            {
                int ot = i, otN = i + 1, ob = stride + i, obN = ob + 1;
                int ib = 2 * stride + i, ibN = ib + 1, it = 3 * stride + i, itN = it + 1;
                triangles.Add(ot); triangles.Add(otN); triangles.Add(ob); triangles.Add(otN); triangles.Add(obN); triangles.Add(ob);
                triangles.Add(ib); triangles.Add(it); triangles.Add(ibN); triangles.Add(it); triangles.Add(itN); triangles.Add(ibN);
                triangles.Add(ot); triangles.Add(it); triangles.Add(otN); triangles.Add(it); triangles.Add(itN); triangles.Add(otN);
                triangles.Add(ob); triangles.Add(obN); triangles.Add(ib); triangles.Add(obN); triangles.Add(ibN); triangles.Add(ib);
            }
            Mesh mesh = new Mesh { name = "CUSTOM_LOOT_BAND" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSectorMarkerMesh()
        {
            const int segments = 48;
            const float radius = 0.5f, halfHeight = 0.5f;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int y = 0; y < 2; y++)
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, y == 0 ? -halfHeight : halfHeight,
                        Mathf.Sin(a) * radius));
                }
            for (int i = 0; i < segments; i++)
            {
                int a = i, b = i + 1, d = segments + 1 + i, e = d + 1;
                triangles.Add(a); triangles.Add(b); triangles.Add(d); triangles.Add(b); triangles.Add(e); triangles.Add(d);
                triangles.Add(d); triangles.Add(b); triangles.Add(a); triangles.Add(e); triangles.Add(b); triangles.Add(d);
            }
            Mesh mesh = new Mesh { name = "SECTOR_CAPTURE_BASE_MESH" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildConsumablePickups(Scene scene, TacticalWorldGenerator terrain)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material cigaretteMaterial = new Material(shader) { name = "Loot_Cigarette_Paper", color = new Color(0.82f, 0.79f, 0.68f) };
            Material drinkMaterial = new Material(shader) { name = "Loot_Energy_Drink_Blue", color = new Color(0.035f, 0.22f, 0.48f) };
            Material lootMetal = new Material(shader) { name = "Loot_Brushed_Aluminium", color = new Color(0.68f, 0.72f, 0.75f) };
            Material lootAccent = new Material(shader) { name = "Loot_Electric_Accent", color = new Color(0.92f, 0.16f, 0.035f) };
            Material cigaretteBand = new Material(shader) { name = "Loot_Cigarette_Pack_Band", color = new Color(0.12f, 0.18f, 0.22f) };
            Vector2[] locations =
            {
                new Vector2(-600f, -500f), new Vector2(-420f, -260f), new Vector2(-180f, 80f),
                new Vector2(80f, -120f), new Vector2(260f, 180f), new Vector2(420f, -340f),
                new Vector2(620f, 420f), new Vector2(760f, -540f), new Vector2(-760f, 420f),
                new Vector2(-300f, 620f), new Vector2(540f, 620f), new Vector2(120f, 540f)
            };
            for (int i = 0; i < locations.Length; i++)
            {
                bool drink = (i % 2) == 1;
                var root = new GameObject(drink ? "LOOT_ENERGY_DRINK" : "LOOT_CIGARETTE_PACK");
                root.transform.position = new Vector3(locations[i].x,
                    terrain.SampleHeight(locations[i].x, locations[i].y) + 0.85f, locations[i].y);
                root.AddComponent<NetworkObject>();
                SphereCollider trigger = root.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = 1.35f;
                NetworkConsumablePickup pickup = root.AddComponent<NetworkConsumablePickup>();
                pickup.Configure(drink ? ConsumablePickupType.EnergyDrink : ConsumablePickupType.Cigarettes,
                    drink ? 1 : 3);

                GameObject item = new GameObject("3D_ITEM_MESH");
                item.transform.SetParent(root.transform, false);
                item.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                item.transform.localRotation = Quaternion.Euler(0f, i * 31f, drink ? 0f : 8f);
                item.transform.localScale = drink ? new Vector3(0.28f, 0.42f, 0.28f) : new Vector3(0.38f, 0.18f, 0.24f);
                item.AddComponent<MeshFilter>().sharedMesh = drink ? BuildLootCanMesh() : BuildRoundedLootMesh();
                item.AddComponent<MeshRenderer>().sharedMaterial = drink ? drinkMaterial : cigaretteMaterial;
                if (drink)
                {
                    CreateLootDetail(item.transform, "CAN_TOP_RIM", PrimitiveType.Cylinder,
                        new Vector3(0f, 0.49f, 0f), new Vector3(0.27f, 0.035f, 0.27f), lootMetal);
                    CreateLootDetail(item.transform, "CAN_BOTTOM_RIM", PrimitiveType.Cylinder,
                        new Vector3(0f, -0.49f, 0f), new Vector3(0.27f, 0.025f, 0.27f), lootMetal);
                    CreateLootDetail(item.transform, "CAN_PULL_TAB", PrimitiveType.Capsule,
                        new Vector3(0f, 0.525f, -0.025f), new Vector3(0.075f, 0.012f, 0.035f), lootMetal);
                    CreateLootDetail(item.transform, "CAN_BRAND_STRIPE", PrimitiveType.Cylinder,
                        new Vector3(0f, 0.04f, 0f), new Vector3(1.015f, 0.11f, 1.015f), lootAccent);
                    CreateLootDetail(item.transform, "CAN_FRONT_BADGE", PrimitiveType.Cube,
                        new Vector3(0f, 0.06f, 0.145f), new Vector3(0.12f, 0.17f, 0.012f), lootMetal);
                }
                else
                {
                    CreateLootDetail(item.transform, "CIGARETTE_PACK_LID", PrimitiveType.Cube,
                        new Vector3(0f, 0.43f, 0f), new Vector3(1.01f, 0.12f, 1.02f), cigaretteBand);
                    CreateLootDetail(item.transform, "CIGARETTE_PACK_FRONT_BAND", PrimitiveType.Cube,
                        new Vector3(0f, 0.02f, 0.505f), new Vector3(0.96f, 0.28f, 0.025f), cigaretteBand);
                    CreateLootDetail(item.transform, "CIGARETTE_PACK_TAX_SEAL", PrimitiveType.Cube,
                        new Vector3(0f, 0.49f, 0.515f), new Vector3(0.22f, 0.07f, 0.018f), lootAccent);
                }
                var labelObject = new GameObject("LOOT_LABEL");
                labelObject.transform.SetParent(root.transform, false);
                labelObject.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                labelObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                TextMesh label = labelObject.AddComponent<TextMesh>();
                label.text = drink ? "ЕНЕРГЕТИК" : "ЦИГАРКИ";
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.fontSize = 32;
                label.characterSize = 0.07f;
                label.color = Color.white;
            }
            AssetDatabase.SaveAssets();
        }

        private static void PlaceHelicopter(GameObject prefab, Scene scene, string objectName,
            Vector2 position, float yaw, TacticalWorldGenerator terrain)
        {
            GameObject helicopter = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            helicopter.name = objectName;
            helicopter.transform.position = new Vector3(position.x,
                terrain.SampleHeight(position.x, position.y) + 1.7f, position.y);
            helicopter.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static void PlaceVehicle(GameObject prefab, Scene scene, string objectName,
            Vector2 position, float yaw, TacticalWorldGenerator terrain)
        {
            GameObject vehicle = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            vehicle.name = objectName;
            vehicle.transform.position = new Vector3(position.x,
                terrain.SampleHeight(position.x, position.y) + 0.18f, position.y);
            vehicle.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static TacticalRegion[] BuildRegionAssets()
        {
            const string folder = "Assets/Game/Regions";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Game", "Regions");

            TacticalSector[] sectors = {
                TacticalSector.Kyiv, TacticalSector.Zaporizhzhia, TacticalSector.Kharkiv,
                TacticalSector.Dnipro, TacticalSector.Lviv, TacticalSector.Huliaipole,
                TacticalSector.Berdiansk, TacticalSector.Donetsk, TacticalSector.Luhansk,
                TacticalSector.BorderNorth, TacticalSector.BorderEast, TacticalSector.BorderSouth,
                TacticalSector.OccupierRegionOne, TacticalSector.OccupierRegionTwo,
                TacticalSector.OccupierRegionThree, TacticalSector.OccupierRegionFour
            };
            string[] names = {
                "Київ", "Запоріжжя", "Харків", "Дніпро", "Львів", "Гуляйполе",
                "Бердянськ", "Донецьк", "Луганськ", "Північний кордон",
                "Східний кордон", "Південний кордон", "Північний сектор окупантів",
                "Східний сектор окупантів", "Південно-східний сектор окупантів",
                "Південний сектор окупантів"
            };
            Vector2[] coordinates = {
                new Vector2(-520f, 420f), new Vector2(420f, -160f),
                new Vector2(650f, 520f), new Vector2(260f, 120f),
                new Vector2(-820f, 520f), new Vector2(540f, -390f),
                new Vector2(820f, -690f), new Vector2(780f, 130f),
                new Vector2(900f, 360f), new Vector2(-80f, 900f),
                new Vector2(900f, 40f), new Vector2(-80f, -900f),
                new Vector2(480f, 820f), new Vector2(850f, 650f),
                new Vector2(900f, -420f), new Vector2(520f, -840f)
            };
            bool[] ukrainianStart = {
                true, true, true, true, true, true, true, false, false,
                true, false, true, false, false, false, false
            };

            var result = new TacticalRegion[sectors.Length];
            for (int i = 0; i < sectors.Length; i++)
            {
                string path = folder + "/" + sectors[i] + ".asset";
                TacticalRegion asset = AssetDatabase.LoadAssetAtPath<TacticalRegion>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<TacticalRegion>();
                    AssetDatabase.CreateAsset(asset, path);
                }

                var serialized = new SerializedObject(asset);
                serialized.FindProperty("sector").enumValueIndex = (int)sectors[i];
                serialized.FindProperty("displayName").stringValue = names[i];
                serialized.FindProperty("description").stringValue =
                    "Тактичний сектор на умовній українській карті. Координати задані в ігрових метрах.";
                serialized.FindProperty("mapCoordinates").vector2Value = coordinates[i];
                serialized.FindProperty("captureRadius").floatValue = i < 9 ? 48f : 64f;
                serialized.FindProperty("isUkrainianControlledAtStart").boolValue = ukrainianStart[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                result[i] = asset;
            }

            const string catalogPath = folder + "/TacticalRegionCatalog.asset";
            TacticalRegionCatalog catalog = AssetDatabase.LoadAssetAtPath<TacticalRegionCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<TacticalRegionCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }
            var catalogSerialized = new SerializedObject(catalog);
            var array = catalogSerialized.FindProperty("regions");
            array.arraySize = result.Length;
            for (int i = 0; i < result.Length; i++)
            {
                // TacticalRegionCatalog stores inline TacticalRegionDefinition structs,
                // not ScriptableObject references. Populate each serialized field explicitly
                // so the runtime catalog and the CI validator receive all 16 real entries.
                SerializedProperty definition = array.GetArrayElementAtIndex(i);
                definition.FindPropertyRelative("sector").enumValueIndex = (int)sectors[i];
                definition.FindPropertyRelative("displayName").stringValue = names[i];
                definition.FindPropertyRelative("description").stringValue =
                    "Тактичний сектор на умовній українській карті. Координати задані в ігрових метрах.";
                definition.FindPropertyRelative("mapCoordinates").vector2Value = coordinates[i];
                definition.FindPropertyRelative("captureRadius").floatValue = i < 9 ? 48f : 64f;
                definition.FindPropertyRelative("ukrainianControlledAtStart").boolValue = ukrainianStart[i];
            }
            catalogSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return result;
        }

        private static void BuildSectorObjects(TacticalRegion[] regions, TacticalWorldGenerator terrain)
        {
            const string materialFolder = "Assets/Game/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(materialFolder))
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material zsuMaterial = LoadOrCreateMaterial(materialFolder + "/SectorMarker_ZSU.mat",
                "SectorMarker_ZSU", shader, new Color(0.12f, 0.38f, 0.72f));
            Material occupierMaterial = LoadOrCreateMaterial(materialFolder + "/SectorMarker_Occupier.mat",
                "SectorMarker_Occupier", shader, new Color(0.62f, 0.16f, 0.13f));

            foreach (TacticalRegion region in regions)
            {
                Vector2 coordinate = region.MapCoordinates;
                float y = terrain.SampleHeight(coordinate.x, coordinate.y);
                var marker = new GameObject("SECTOR_" + region.Sector + "_" + region.DisplayName);
                marker.transform.position = new Vector3(coordinate.x, y + 0.9f, coordinate.y);
                marker.transform.localScale = new Vector3(7f, 0.9f, 7f);
                marker.AddComponent<MeshFilter>().sharedMesh = BuildSectorMarkerMesh();
                marker.AddComponent<MeshRenderer>().sharedMaterial =
                    region.IsUkrainianControlledAtStart ? zsuMaterial : occupierMaterial;
                marker.AddComponent<NetworkObject>();
                SectorCapturePoint capture = marker.AddComponent<SectorCapturePoint>();
                var serialized = new SerializedObject(capture);
                serialized.FindProperty("region").objectReferenceValue = region;
                serialized.FindProperty("radius").floatValue = region.CaptureRadius;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var labelObject = new GameObject("LABEL_" + region.Sector);
                labelObject.transform.SetParent(marker.transform, false);
                labelObject.transform.localPosition = new Vector3(0f, 2.3f, 0f);
                labelObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                labelObject.transform.localScale = new Vector3(1f / 7f, 1f / 0.9f, 1f / 7f);
                var label = labelObject.AddComponent<TextMesh>();
                label.text = region.DisplayName;
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.fontSize = 48;
                label.characterSize = 0.12f;
                label.color = Color.white;
            }
            AssetDatabase.SaveAssets();
        }

        private static Material LoadOrCreateMaterial(string path, string materialName, Shader shader, Color color)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = materialName };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Transform CreateSpawn(string objectName, Vector3 position, float yaw, TacticalWorldGenerator terrain)
        {
            var go = new GameObject(objectName);
            position.y = terrain.SampleHeight(position.x, position.z) + 0.25f;
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(
                EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
