#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using NezlamnyiRubizh.Vehicles;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Builds a network-ready 4x4 prefab from the free CC0 tevy GLB.</summary>
    public static class NetworkVehiclePrefabBuilder
    {
        private const string ModelPath = "Assets/Game/Models/Vehicles/MilitaryUtilityVehicle.glb";
        private const string LowDetailModelPath = "Assets/Game/Models/Vehicles/MilitaryUtilityVehicle_LOD1.glb";
        private const string PrefabFolder = "Assets/Game/Prefabs";
        private const string PrefabPath = PrefabFolder + "/NetworkMilitaryUtilityVehicle.prefab";
        private const int SampleRate = 22050;

        public static GameObject BuildOrUpdate()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
                AssetDatabase.CreateFolder("Assets/Game", "Prefabs");

            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelPrefab == null)
            {
                Debug.LogError("Military utility vehicle GLB is missing or failed to import: " + ModelPath);
                return null;
            }
            if (!File.Exists(LowDetailModelPath))
                throw new FileNotFoundException("Optimized military utility vehicle LOD1 is missing: " + LowDetailModelPath, LowDetailModelPath);
            AssetDatabase.ImportAsset(LowDetailModelPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject lowDetailPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LowDetailModelPath);
            if (lowDetailPrefab == null)
                throw new System.InvalidOperationException("Military utility vehicle LOD1 failed to import: " + LowDetailModelPath);

            var root = new GameObject("NetworkMilitaryUtilityVehicle");
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = 3200f;
            body.drag = 0.025f;
            body.angularDrag = 0.55f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            model.name = "MILITARY_UTILITY_VEHICLE_MODEL";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            GameObject lowDetailModel = (GameObject)PrefabUtility.InstantiatePrefab(lowDetailPrefab);
            lowDetailModel.name = "MILITARY_UTILITY_VEHICLE_LOD1";
            lowDetailModel.transform.SetParent(root.transform, false);
            lowDetailModel.transform.localPosition = Vector3.zero;
            lowDetailModel.transform.localRotation = Quaternion.identity;
            lowDetailModel.transform.localScale = Vector3.one;

            Renderer[] highDetailRenderers = model.GetComponentsInChildren<Renderer>(true);
            Renderer[] lowDetailRenderers = lowDetailModel.GetComponentsInChildren<Renderer>(true);
            if (highDetailRenderers.Length == 0 || lowDetailRenderers.Length == 0)
                throw new System.InvalidOperationException("Military utility vehicle LOD0 and LOD1 must both contain renderable meshes.");
            LODGroup lodGroup = root.AddComponent<LODGroup>();
            lodGroup.fadeMode = LODFadeMode.CrossFade;
            lodGroup.SetLODs(new[]
            {
                new LOD(0.16f, highDetailRenderers),
                new LOD(0.025f, lowDetailRenderers)
            });
            lodGroup.RecalculateBounds();

            string[] wheelNames = { "wheel_FL", "wheel_FR", "wheel_RL", "wheel_RR" };
            Transform[] wheelMeshes = wheelNames.Select(n => FindDeep(model.transform, n)).ToArray();
            if (wheelMeshes.Any(w => w == null))
            {
                Debug.LogError("The imported 4x4 model is missing one or more named wheel parts: " +
                    string.Join(", ", wheelNames.Where((n, i) => wheelMeshes[i] == null)));
                Object.DestroyImmediate(root);
                return null;
            }

            var front = new WheelCollider[2];
            var rear = new WheelCollider[2];
            for (int i = 0; i < wheelMeshes.Length; i++)
            {
                Transform mesh = wheelMeshes[i];
                var wheelObject = new GameObject("WHEEL_COLLIDER_" + wheelNames[i]);
                wheelObject.transform.SetParent(root.transform, false);
                wheelObject.transform.position = mesh.position;
                wheelObject.transform.rotation = root.transform.rotation;
                WheelCollider wheel = wheelObject.AddComponent<WheelCollider>();
                Renderer renderer = mesh.GetComponentInChildren<Renderer>(true);
                float radius = renderer != null ? renderer.bounds.extents.y : 0.48f;
                wheel.radius = Mathf.Clamp(radius, 0.36f, 0.72f);
                wheel.suspensionDistance = 0.24f;
                wheel.mass = 28f;
                wheel.forceAppPointDistance = 0.2f;
                wheel.wheelDampingRate = 1.1f;
                if (i < 2) front[i] = wheel;
                else rear[i - 2] = wheel;
            }

            Bounds bounds = GetCombinedBounds(model);
            BoxCollider chassis = root.AddComponent<BoxCollider>();
            chassis.center = root.transform.InverseTransformPoint(bounds.center);
            chassis.size = bounds.size * new Vector3(0.86f, 0.62f, 0.88f);

            VehicleDriveController drive = root.AddComponent<VehicleDriveController>();
            var driveSerialized = new SerializedObject(drive);
            SetArray(driveSerialized.FindProperty("frontWheels"), front);
            SetArray(driveSerialized.FindProperty("rearWheels"), rear);
            SetArray(driveSerialized.FindProperty("wheelMeshes"), wheelMeshes);
            driveSerialized.ApplyModifiedPropertiesWithoutUndo();

            var seat = new GameObject("DRIVER_SEAT");
            seat.transform.SetParent(root.transform, false);
            seat.transform.localPosition = new Vector3(-0.48f, 1.05f, 0.32f);
            var exit = new GameObject("DRIVER_EXIT");
            exit.transform.SetParent(root.transform, false);
            exit.transform.localPosition = new Vector3(2.4f, 0.2f, 0.1f);

            AudioClip engineClip = LoadOrCreateEngineClip();
            AudioClip hornClip = LoadOrCreateHornClip();
            var engineObject = new GameObject("ENGINE_AUDIO");
            engineObject.transform.SetParent(root.transform, false);
            AudioSource engine = engineObject.AddComponent<AudioSource>();
            engine.clip = engineClip;
            engine.loop = true;
            engine.playOnAwake = true;
            engine.spatialBlend = 1f;
            engine.minDistance = 5f;
            engine.maxDistance = 80f;
            var hornObject = new GameObject("HORN_AUDIO");
            hornObject.transform.SetParent(root.transform, false);
            AudioSource horn = hornObject.AddComponent<AudioSource>();
            horn.clip = hornClip;
            horn.loop = false;
            horn.playOnAwake = false;
            horn.spatialBlend = 1f;
            horn.minDistance = 7f;
            horn.maxDistance = 120f;

            VehicleAudio audio = root.AddComponent<VehicleAudio>();
            var audioSerialized = new SerializedObject(audio);
            audioSerialized.FindProperty("vehicle").objectReferenceValue = drive;
            audioSerialized.FindProperty("engine").objectReferenceValue = engine;
            audioSerialized.FindProperty("horn").objectReferenceValue = horn;
            audioSerialized.ApplyModifiedPropertiesWithoutUndo();

            NetworkVehicleController network = root.AddComponent<NetworkVehicleController>();
            var networkSerialized = new SerializedObject(network);
            networkSerialized.FindProperty("vehicleAudio").objectReferenceValue = audio;
            networkSerialized.FindProperty("driverSeat").objectReferenceValue = seat.transform;
            networkSerialized.FindProperty("exitPoint").objectReferenceValue = exit.transform;
            networkSerialized.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<VehicleInputBridge>();
            root.AddComponent<NetworkVehicleWheelVisualSync>();
            root.AddComponent<GroundImprintTrail>();
            root.AddComponent<NetworkVehicleHealth>();
            NetworkVehicleTireDamage tireDamage = root.AddComponent<NetworkVehicleTireDamage>();
            var tireSerialized = new SerializedObject(tireDamage);
            WheelCollider[] allWheels = front.Concat(rear).ToArray();
            SetArray(tireSerialized.FindProperty("wheels"), allWheels);
            SetArray(tireSerialized.FindProperty("wheelMeshes"), wheelMeshes);
            tireSerialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (prefab == null) throw new System.InvalidOperationException("Could not save network vehicle prefab.");
            return prefab;
        }

        private static Transform FindDeep(Transform root, string exactName)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == exactName) return child;
            return null;
        }

        private static Bounds GetCombinedBounds(GameObject model)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, new Vector3(2.2f, 2.2f, 4.8f));
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static AudioClip LoadOrCreateEngineClip()
        {
            const string path = "Assets/Game/GeneratedMaterials/VehicleEngineLoop.asset";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) return clip;
            EnsureMaterialFolder();
            int samples = SampleRate * 2;
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float envelope = 0.72f + 0.18f * Mathf.Sin(2f * Mathf.PI * 2.2f * t);
                data[i] = envelope * (0.11f * Mathf.Sin(2f * Mathf.PI * 55f * t) +
                    0.045f * Mathf.Sin(2f * Mathf.PI * 110f * t) +
                    0.018f * Mathf.Sin(2f * Mathf.PI * 165f * t));
            }
            clip = AudioClip.Create("VehicleEngineLoop", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static AudioClip LoadOrCreateHornClip()
        {
            const string path = "Assets/Game/GeneratedMaterials/VehicleHorn.asset";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) return clip;
            EnsureMaterialFolder();
            int samples = Mathf.RoundToInt(SampleRate * 0.62f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float fadeIn = Mathf.Clamp01(t / 0.035f);
                float fadeOut = Mathf.Clamp01((0.62f - t) / 0.12f);
                float envelope = fadeIn * fadeOut;
                data[i] = envelope * 0.23f * (
                    Mathf.Sin(2f * Mathf.PI * 392f * t) +
                    0.72f * Mathf.Sin(2f * Mathf.PI * 494f * t));
            }
            clip = AudioClip.Create("VehicleHorn", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static void EnsureMaterialFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Game/GeneratedMaterials"))
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");
        }
    }
}
#endif
