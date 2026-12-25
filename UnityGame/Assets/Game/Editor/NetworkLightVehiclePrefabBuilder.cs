#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using NezlamnyiRubizh.Vehicles;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Builds network-ready quad-bike and dune-buggy prefabs from free CC0 GLB models.</summary>
    public static class NetworkLightVehiclePrefabBuilder
    {
        private const string PrefabFolder = "Assets/Game/Prefabs";
        private const int SampleRate = 22050;

        public static GameObject BuildQuadBike()
        {
            return Build("Assets/Game/Models/Vehicles/QuadBike.glb", "NetworkQuadBike",
                520f, 75f, 680f, new Vector3(0f, 0.78f, 0.08f),
                new Vector3(1.55f, 0.15f, 0.1f));
        }

        public static GameObject BuildDuneBuggy()
        {
            return Build("Assets/Game/Models/Vehicles/DuneBuggy.glb", "NetworkDuneBuggy",
                980f, 112f, 1450f, new Vector3(-0.42f, 0.9f, 0.28f),
                new Vector3(2.1f, 0.18f, 0.1f));
        }


        public static GameObject BuildMotorcycleWithSidecar()
        {
            const string modelPath = "Assets/Game/Models/Vehicles/SportMotorcycle.glb";
            const string prefabPath = PrefabFolder + "/NetworkMotorcycleSidecar.prefab";
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
                AssetDatabase.CreateFolder("Assets/Game", "Prefabs");
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelPrefab == null)
            {
                Debug.LogError("Motorcycle model is missing or failed to import: " + modelPath);
                return null;
            }

            var root = new GameObject("NetworkMotorcycleSidecar");
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = 360f;
            body.drag = 0.04f;
            body.angularDrag = 1.1f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            model.name = "MOTORCYCLE_MODEL";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            Transform frontVisual = FindDeep(model.transform, "wheel_F");
            Transform rearVisual = FindDeep(model.transform, "wheel_R");
            if (frontVisual == null || rearVisual == null)
            {
                Debug.LogError("Sport motorcycle GLB must contain wheel_F and wheel_R nodes.");
                Object.DestroyImmediate(root);
                return null;
            }

            WheelCollider front = CreateWheelCollider(root.transform, frontVisual, "FRONT_WHEEL", 0.31f);
            WheelCollider rear = CreateWheelCollider(root.transform, rearVisual, "REAR_WHEEL", 0.31f);

            var sidecar = new GameObject("SIDECAR");
            sidecar.transform.SetParent(root.transform, false);
            sidecar.transform.localPosition = new Vector3(-0.92f, 0.38f, 0.12f);
            GameObject sidecarBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sidecarBody.name = "SIDECAR_BODY";
            sidecarBody.transform.SetParent(sidecar.transform, false);
            sidecarBody.transform.localPosition = new Vector3(0f, 0.28f, 0.02f);
            sidecarBody.transform.localScale = new Vector3(0.72f, 0.58f, 1.18f);
            Material sidecarMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Game/GeneratedMaterials/Sidecar_Olive.mat");
            if (sidecarMaterial == null)
            {
                EnsureAudioFolder();
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                sidecarMaterial = new Material(shader) { name = "Sidecar_Olive",
                    color = new Color(0.25f, 0.31f, 0.22f) };
                AssetDatabase.CreateAsset(sidecarMaterial,
                    "Assets/Game/GeneratedMaterials/Sidecar_Olive.mat");
            }
            sidecarBody.GetComponent<Renderer>().sharedMaterial = sidecarMaterial;

            var passengerSeat = new GameObject("SIDECAR_PASSENGER_SEAT");
            passengerSeat.transform.SetParent(sidecar.transform, false);
            passengerSeat.transform.localPosition = new Vector3(0f, 0.62f, 0.02f);

            GameObject sidecarWheelVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            sidecarWheelVisual.name = "SIDECAR_WHEEL_VISUAL";
            sidecarWheelVisual.transform.SetParent(sidecar.transform, false);
            sidecarWheelVisual.transform.localPosition = new Vector3(0f, -0.22f, 0.02f);
            sidecarWheelVisual.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            sidecarWheelVisual.transform.localScale = new Vector3(0.58f, 0.16f, 0.58f);
            Collider sidecarPrimitiveCollider = sidecarWheelVisual.GetComponent<Collider>();
            Object.DestroyImmediate(sidecarPrimitiveCollider);
            WheelCollider sidecarWheel = CreateWheelCollider(root.transform,
                sidecarWheelVisual.transform, "SIDECAR_WHEEL", 0.29f);

            BoxCollider chassis = root.AddComponent<BoxCollider>();
            Bounds bounds = GetCombinedBounds(model);
            chassis.center = root.transform.InverseTransformPoint(bounds.center);
            chassis.size = bounds.size * new Vector3(0.82f, 0.55f, 0.86f);

            VehicleDriveController drive = root.AddComponent<VehicleDriveController>();
            var driveData = new SerializedObject(drive);
            SetArray(driveData.FindProperty("frontWheels"), new Object[] { front });
            SetArray(driveData.FindProperty("rearWheels"), new Object[] { rear, sidecarWheel });
            SetArray(driveData.FindProperty("wheelMeshes"),
                new Object[] { frontVisual, rearVisual, sidecarWheelVisual.transform });
            driveData.FindProperty("motorTorque").floatValue = 900f;
            driveData.FindProperty("maxSpeedKph").floatValue = 95f;
            driveData.FindProperty("maxSteerAngle").floatValue = 28f;
            driveData.FindProperty("allWheelDrive").boolValue = false;
            driveData.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<MotorcycleUprightStabilizer>();

            var seat = new GameObject("DRIVER_SEAT");
            seat.transform.SetParent(root.transform, false);
            seat.transform.localPosition = new Vector3(0f, 0.92f, 0.12f);
            var exit = new GameObject("DRIVER_EXIT");
            exit.transform.SetParent(root.transform, false);
            exit.transform.localPosition = new Vector3(1.45f, 0.18f, 0.1f);

            AudioSource engine = CreateAudioSource(root.transform, "ENGINE_AUDIO",
                GetOrCreateEngineClip(), true);
            AudioSource horn = CreateAudioSource(root.transform, "HORN_AUDIO",
                GetOrCreateHornClip(), false);
            VehicleAudio audio = root.AddComponent<VehicleAudio>();
            var audioData = new SerializedObject(audio);
            audioData.FindProperty("vehicle").objectReferenceValue = drive;
            audioData.FindProperty("engine").objectReferenceValue = engine;
            audioData.FindProperty("horn").objectReferenceValue = horn;
            audioData.ApplyModifiedPropertiesWithoutUndo();

            NetworkVehicleController network = root.AddComponent<NetworkVehicleController>();
            var networkData = new SerializedObject(network);
            networkData.FindProperty("vehicleAudio").objectReferenceValue = audio;
            networkData.FindProperty("driverSeat").objectReferenceValue = seat.transform;
            networkData.FindProperty("exitPoint").objectReferenceValue = exit.transform;
            networkData.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<VehicleInputBridge>();
            root.AddComponent<NetworkVehicleWheelVisualSync>();
            root.AddComponent<GroundImprintTrail>();
            AddTireDamage(root, new[] { front, rear, sidecarWheel },
                new[] { frontVisual, rearVisual, sidecarWheelVisual.transform });

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (prefab == null) throw new System.InvalidOperationException("Could not save motorcycle sidecar prefab.");
            return prefab;
        }

        private static WheelCollider CreateWheelCollider(Transform parent, Transform visual,
            string objectName, float fallbackRadius)
        {
            var wheelObject = new GameObject("WHEEL_COLLIDER_" + objectName);
            wheelObject.transform.SetParent(parent, false);
            wheelObject.transform.position = visual.position;
            wheelObject.transform.rotation = parent.rotation;
            WheelCollider wheel = wheelObject.AddComponent<WheelCollider>();
            Renderer renderer = visual.GetComponentInChildren<Renderer>(true);
            wheel.radius = renderer != null ? Mathf.Clamp(renderer.bounds.extents.y, 0.22f, 0.52f) : fallbackRadius;
            wheel.suspensionDistance = 0.16f;
            wheel.mass = 14f;
            wheel.wheelDampingRate = 1.4f;
            return wheel;
        }

        private static GameObject Build(string modelPath, string prefabName, float mass,
            float maxSpeed, float torque, Vector3 seatOffset, Vector3 exitOffset)
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
                AssetDatabase.CreateFolder("Assets/Game", "Prefabs");
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelPrefab == null)
            {
                Debug.LogError("Light vehicle model is missing or failed to import: " + modelPath);
                return null;
            }

            var root = new GameObject(prefabName);
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = mass;
            body.drag = 0.035f;
            body.angularDrag = 0.8f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            model.name = prefabName + "_MODEL";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            string[] names = { "wheel_FL", "wheel_FR", "wheel_RL", "wheel_RR" };
            Transform[] wheels = names.Select(n => FindDeep(model.transform, n)).ToArray();
            if (wheels.Any(w => w == null))
            {
                Debug.LogError("Four-wheel vehicle model is missing wheel nodes: " + modelPath);
                Object.DestroyImmediate(root);
                return null;
            }

            var front = new WheelCollider[2];
            var rear = new WheelCollider[2];
            for (int i = 0; i < wheels.Length; i++)
            {
                Transform visual = wheels[i];
                var wheelObject = new GameObject("WHEEL_COLLIDER_" + names[i]);
                wheelObject.transform.SetParent(root.transform, false);
                wheelObject.transform.position = visual.position;
                wheelObject.transform.rotation = visual.rotation;
                WheelCollider wheel = wheelObject.AddComponent<WheelCollider>();
                Renderer renderer = visual.GetComponentInChildren<Renderer>(true);
                float radius = renderer != null ? renderer.bounds.extents.y : 0.34f;
                wheel.radius = Mathf.Clamp(radius, 0.22f, 0.62f);
                wheel.suspensionDistance = 0.18f;
                wheel.mass = 16f;
                wheel.forceAppPointDistance = 0.12f;
                wheel.wheelDampingRate = 1.35f;
                if (i < 2) front[i] = wheel;
                else rear[i - 2] = wheel;
            }

            Bounds bounds = GetCombinedBounds(model);
            BoxCollider chassis = root.AddComponent<BoxCollider>();
            chassis.center = root.transform.InverseTransformPoint(bounds.center);
            chassis.size = bounds.size * new Vector3(0.78f, 0.58f, 0.84f);

            VehicleDriveController drive = root.AddComponent<VehicleDriveController>();
            var driveData = new SerializedObject(drive);
            SetArray(driveData.FindProperty("frontWheels"), front);
            SetArray(driveData.FindProperty("rearWheels"), rear);
            SetArray(driveData.FindProperty("wheelMeshes"), wheels);
            driveData.FindProperty("motorTorque").floatValue = torque;
            driveData.FindProperty("maxSpeedKph").floatValue = maxSpeed;
            driveData.FindProperty("maxSteerAngle").floatValue = 27f;
            driveData.ApplyModifiedPropertiesWithoutUndo();

            var seat = new GameObject("DRIVER_SEAT");
            seat.transform.SetParent(root.transform, false);
            seat.transform.localPosition = seatOffset;
            var exit = new GameObject("DRIVER_EXIT");
            exit.transform.SetParent(root.transform, false);
            exit.transform.localPosition = exitOffset;

            AudioSource engine = CreateAudioSource(root.transform, "ENGINE_AUDIO",
                GetOrCreateEngineClip(), true);
            AudioSource horn = CreateAudioSource(root.transform, "HORN_AUDIO",
                GetOrCreateHornClip(), false);
            VehicleAudio audio = root.AddComponent<VehicleAudio>();
            var audioData = new SerializedObject(audio);
            audioData.FindProperty("vehicle").objectReferenceValue = drive;
            audioData.FindProperty("engine").objectReferenceValue = engine;
            audioData.FindProperty("horn").objectReferenceValue = horn;
            audioData.ApplyModifiedPropertiesWithoutUndo();

            NetworkVehicleController network = root.AddComponent<NetworkVehicleController>();
            var networkData = new SerializedObject(network);
            networkData.FindProperty("vehicleAudio").objectReferenceValue = audio;
            networkData.FindProperty("driverSeat").objectReferenceValue = seat.transform;
            networkData.FindProperty("exitPoint").objectReferenceValue = exit.transform;
            networkData.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<VehicleInputBridge>();
            root.AddComponent<NetworkVehicleWheelVisualSync>();
            root.AddComponent<GroundImprintTrail>();
            AddTireDamage(root, front.Concat(rear).ToArray(), wheels);

            string prefabPath = PrefabFolder + "/" + prefabName + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (prefab == null) throw new System.InvalidOperationException("Could not save " + prefabName);
            return prefab;
        }

        private static void AddTireDamage(GameObject root, WheelCollider[] colliders,
            Transform[] visuals)
        {
            NetworkVehicleTireDamage damage = root.AddComponent<NetworkVehicleTireDamage>();
            var serialized = new SerializedObject(damage);
            SetArray(serialized.FindProperty("wheels"), colliders);
            SetArray(serialized.FindProperty("wheelMeshes"), visuals);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AudioSource CreateAudioSource(Transform parent, string name, AudioClip clip, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = loop;
            source.spatialBlend = 1f;
            source.minDistance = 4f;
            source.maxDistance = 75f;
            return source;
        }

        private static AudioClip GetOrCreateEngineClip()
        {
            const string path = "Assets/Game/GeneratedMaterials/LightVehicleEngine.asset";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) return clip;
            EnsureAudioFolder();
            int samples = SampleRate * 2;
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                data[i] = 0.12f * Mathf.Sin(2f * Mathf.PI * 62f * t) +
                    0.035f * Mathf.Sin(2f * Mathf.PI * 124f * t);
            }
            clip = AudioClip.Create("LightVehicleEngine", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static AudioClip GetOrCreateHornClip()
        {
            const string path = "Assets/Game/GeneratedMaterials/LightVehicleHorn.asset";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) return clip;
            EnsureAudioFolder();
            int samples = Mathf.RoundToInt(SampleRate * 0.5f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float fade = Mathf.Clamp01(t / 0.025f) * Mathf.Clamp01((0.5f - t) / 0.1f);
                data[i] = fade * 0.2f * (Mathf.Sin(2f * Mathf.PI * 440f * t) +
                    0.65f * Mathf.Sin(2f * Mathf.PI * 554f * t));
            }
            clip = AudioClip.Create("LightVehicleHorn", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static void EnsureAudioFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Game/GeneratedMaterials"))
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");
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
            if (renderers.Length == 0) return new Bounds(Vector3.zero, new Vector3(1.5f, 1.5f, 2.5f));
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
    }
}
#endif
