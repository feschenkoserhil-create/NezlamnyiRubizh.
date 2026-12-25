#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using NezlamnyiRubizh.Vehicles;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Builds drivable networked tracked vehicles. Eight hidden WheelColliders
    /// provide left/right track traction and differential steering under the 3D hull.
    /// </summary>
    public static class TrackedVehicleWorldBuilder
    {
        private const string VehicleFolder = "Assets/Game/Models/Vehicles";
        private const string PrefabFolder = "Assets/Game/Prefabs";

        public static void Build(TacticalWorldGenerator terrain)
        {
            BuildAndPlace(terrain, "MainBattleTank_LOD1.glb", "NetworkMainBattleTank",
                "ZSU_DRIVABLE_MAIN_BATTLE_TANK", -590f, -500f, 28f, 28500f, 62f, 15500f);
            BuildAndPlace(terrain, "MainBattleTank_LOD1.glb", "NetworkMainBattleTank",
                "OCCUPIER_DRIVABLE_MAIN_BATTLE_TANK", 650f, 520f, 208f, 28500f, 62f, 15500f);
            BuildAndPlace(terrain, "TrackedInfantryFightingVehicle_LOD1.glb", "NetworkTrackedIFV",
                "ZSU_DRIVABLE_TRACKED_IFV", -485f, -565f, 18f, 19000f, 78f, 11800f);
            BuildAndPlace(terrain, "TrackedInfantryFightingVehicle_LOD1.glb", "NetworkTrackedIFV",
                "OCCUPIER_DRIVABLE_TRACKED_IFV", 735f, 585f, 198f, 19000f, 78f, 11800f);
            Debug.Log("[Nezlamnyi Rubizh] Added four networked drivable 3D tracked vehicles: two MBTs and two IFVs. Server-authoritative differential track steering uses eight hidden WheelColliders per vehicle.");
        }

        private static void BuildAndPlace(TacticalWorldGenerator terrain, string modelFile,
            string prefabName, string sceneName, float x, float z, float yaw,
            float mass, float maxSpeed, float torque)
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
                AssetDatabase.CreateFolder("Assets/Game", "Prefabs");
            string modelPath = VehicleFolder + "/" + modelFile;
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelPrefab == null)
                throw new System.IO.FileNotFoundException("Tracked vehicle model is missing: " + modelPath);

            string prefabPath = PrefabFolder + "/" + prefabName + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            float modelBottomOffset = GetBounds(modelPrefab).min.y;
            if (prefab == null)
            {
            var root = new GameObject(prefabName);
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = mass;
            body.drag = 0.035f;
            body.angularDrag = 2.1f;
            body.centerOfMass = new Vector3(0f, 0.45f, 0.12f);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            model.name = "3D_HULL_AND_TRACKS";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            Bounds bounds = GetBounds(model);
            modelBottomOffset = bounds.min.y;
            var hullCollider = root.AddComponent<BoxCollider>();
            hullCollider.center = bounds.center;
            hullCollider.size = new Vector3(
                Mathf.Max(1.8f, bounds.size.x * 0.82f),
                Mathf.Max(1.25f, bounds.size.y * 0.62f),
                Mathf.Max(2.6f, bounds.size.z * 0.84f));

            var left = new WheelCollider[4];
            var right = new WheelCollider[4];
            var wheelVisuals = new Transform[8];
            Material roadWheelMaterial = CreateTrackWheelMaterial(prefabName + "_RoadWheel");
            float trackX = Mathf.Max(0.65f, bounds.extents.x * 0.72f);
            float wheelRadius = Mathf.Clamp(bounds.extents.y * 0.27f, 0.32f, 0.62f);
            float bottom = bounds.min.y + wheelRadius + 0.05f;
            for (int i = 0; i < 4; i++)
            {
                float t = i / 3f;
                float z = Mathf.Lerp(-bounds.extents.z * 0.72f, bounds.extents.z * 0.72f, t);
                Vector3 leftPosition = new Vector3(-trackX, bottom, z);
                Vector3 rightPosition = new Vector3(trackX, bottom, z);
                left[i] = CreateTrackWheel(root.transform, "LEFT_TRACK_WHEEL_" + i,
                    leftPosition, wheelRadius);
                right[i] = CreateTrackWheel(root.transform, "RIGHT_TRACK_WHEEL_" + i,
                    rightPosition, wheelRadius);
                wheelVisuals[i] = CreateTrackWheelVisual(root.transform,
                    "LEFT_TRACK_ROAD_WHEEL_VISUAL_" + i, leftPosition, wheelRadius, roadWheelMaterial);
                wheelVisuals[i + 4] = CreateTrackWheelVisual(root.transform,
                    "RIGHT_TRACK_ROAD_WHEEL_VISUAL_" + i, rightPosition, wheelRadius, roadWheelMaterial);
            }

            VehicleDriveController drive = root.AddComponent<VehicleDriveController>();
            var driveData = new SerializedObject(drive);
            driveData.FindProperty("differentialTrackDrive").boolValue = true;
            driveData.FindProperty("motorTorque").floatValue = torque;
            driveData.FindProperty("maxSpeedKph").floatValue = maxSpeed;
            driveData.FindProperty("maxSteerAngle").floatValue = 0f;
            driveData.FindProperty("allWheelDrive").boolValue = false;
            SetArray(driveData.FindProperty("frontWheels"), new Object[0]);
            SetArray(driveData.FindProperty("rearWheels"), new Object[0]);
            SetArray(driveData.FindProperty("leftTrackWheels"), left);
            SetArray(driveData.FindProperty("rightTrackWheels"), right);
            SetArray(driveData.FindProperty("wheelMeshes"), wheelVisuals);
            driveData.FindProperty("frontAntiRoll").floatValue = 0f;
            driveData.FindProperty("rearAntiRoll").floatValue = 0f;
            driveData.FindProperty("aerodynamicDownforce").floatValue = 0f;
            driveData.ApplyModifiedPropertiesWithoutUndo();

            var seat = new GameObject("DRIVER_SEAT");
            seat.transform.SetParent(root.transform, false);
            seat.transform.localPosition = new Vector3(-bounds.extents.x * 0.25f,
                bounds.min.y + bounds.size.y * 0.74f, -bounds.extents.z * 0.2f);
            var exit = new GameObject("DRIVER_EXIT");
            exit.transform.SetParent(root.transform, false);
            exit.transform.localPosition = new Vector3(bounds.extents.x + 1.5f, 0.35f, 0f);

            AudioSource engine = CreateAudio(root.transform, "ENGINE_AUDIO",
                CreateEngineClip(prefabName + "_Engine"), true);
            AudioSource horn = CreateAudio(root.transform, "HORN_AUDIO",
                CreateHornClip(prefabName + "_Horn"), false);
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

            prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            if (prefab == null)
                throw new System.InvalidOperationException("Could not save tracked vehicle prefab: " + prefabPath);
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = sceneName;
            instance.transform.position = new Vector3(x,
                terrain.SampleHeight(x, z) - modelBottomOffset + 0.08f, z);
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static Transform CreateTrackWheelVisual(Transform parent, string name,
            Vector3 localPosition, float radius, Material material)
        {
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = name;
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = localPosition;
            visual.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            visual.transform.localScale = new Vector3(radius * 2f, 0.16f, radius * 2f);
            visual.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            return visual.transform;
        }

        private static Material CreateTrackWheelMaterial(string name)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = name };
            Color color = new Color(0.10f, 0.11f, 0.105f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }

        private static WheelCollider CreateTrackWheel(Transform parent, string name,
            Vector3 localPosition, float radius)
        {
            var wheelObject = new GameObject(name);
            wheelObject.transform.SetParent(parent, false);
            wheelObject.transform.localPosition = localPosition;
            WheelCollider wheel = wheelObject.AddComponent<WheelCollider>();
            wheel.radius = radius;
            wheel.suspensionDistance = 0.22f;
            wheel.mass = 95f;
            wheel.wheelDampingRate = 2.4f;
            wheel.forceAppPointDistance = 0.2f;
            return wheel;
        }

        private static Bounds GetBounds(GameObject model)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(Vector3.zero, new Vector3(3.2f, 2.2f, 6.2f));
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return new Bounds(model.transform.InverseTransformPoint(bounds.center), bounds.size);
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static AudioSource CreateAudio(Transform parent, string name, AudioClip clip, bool loop)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 8f;
            source.maxDistance = 140f;
            return source;
        }

        private static AudioClip CreateEngineClip(string name)
        {
            const int rate = 22050;
            int count = rate * 2;
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                samples[i] = 0.13f * Mathf.Sin(2f * Mathf.PI * 48f * t) +
                    0.055f * Mathf.Sin(2f * Mathf.PI * 96f * t) +
                    0.025f * Mathf.Sin(2f * Mathf.PI * 144f * t);
            }
            AudioClip clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateHornClip(string name)
        {
            const int rate = 22050;
            int count = Mathf.RoundToInt(rate * 0.6f);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float fade = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.6f - t) / 0.12f);
                samples[i] = fade * 0.2f * (Mathf.Sin(2f * Mathf.PI * 392f * t) +
                    0.72f * Mathf.Sin(2f * Mathf.PI * 494f * t));
            }
            AudioClip clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
#endif
