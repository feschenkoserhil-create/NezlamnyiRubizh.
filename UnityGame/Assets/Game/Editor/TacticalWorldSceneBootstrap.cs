#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Creates the first authored tactical-world scene from the existing runtime systems.
    /// This deliberately does not invent a capsule soldier or pretend missing character
    /// assets exist. A real network player prefab must still be assigned before play.
    /// </summary>
    public static class TacticalWorldSceneBootstrap
    {
        private const string SceneFolder = "Assets/Game/Scenes";
        private const string ScenePath = SceneFolder + "/TacticalWorld.unity";

        [MenuItem("Nezlamnyi Rubizh/Build Tactical World Scene")]
        public static void BuildScene()
        {
            if (!EditorUtility.DisplayDialog(
                "Build Tactical World Scene",
                "Create or replace the authored TacticalWorld scene? Existing scene content at this exact path will be replaced.",
                "Build scene", "Cancel"))
                return;

            if (!AssetDatabase.IsValidFolder("Assets/Game"))
                AssetDatabase.CreateFolder("Assets", "Game");
            if (!AssetDatabase.IsValidFolder(SceneFolder))
                AssetDatabase.CreateFolder("Assets/Game", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var world = new GameObject("TACTICAL WORLD - 2 KM");
            var terrain = world.AddComponent<TacticalWorldGenerator>();
            terrain.worldSize = 2048;
            terrain.resolution = 128;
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

            var session = new GameObject("ONLINE SESSION");
            session.AddComponent<OnlineSessionController>();

            var networkRoot = new GameObject("NETWORK MANAGER");
            var manager = networkRoot.AddComponent<NetworkManager>();
            var transport = networkRoot.AddComponent<UnityTransport>();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.TickRate = 30;
            manager.NetworkConfig.ConnectionApproval = true;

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

            var lighting = new GameObject("WORLD LIGHTING");
            var sun = lighting.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            lighting.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.48f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.32f, 0.27f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.13f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.56f, 0.59f, 0.58f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.00045f;

            var cameraObject = new GameObject("EDITOR OVERVIEW CAMERA");
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.transform.position = new Vector3(0f, 520f, -680f);
            cameraObject.transform.rotation = Quaternion.Euler(38f, 0f, 0f);
            camera.farClipPlane = 2500f;
            camera.fieldOfView = 55f;
            camera.tag = "MainCamera";
            cameraObject.AddComponent<AudioListener>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = world;
            EditorUtility.DisplayDialog(
                "Scene created",
                "TacticalWorld.unity was created and added to Build Settings. IMPORTANT: no playable soldier prefab or character models are included yet. Assign a real NetworkObject player prefab in NetworkManager before attempting an online session.",
                "OK");
            Debug.Log("[Nezlamnyi Rubizh] TacticalWorld scene created: " + ScenePath +
                ". Terrain, lighting, spawn points and NGO transport are authored. Player prefab remains an explicit blocker.");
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
