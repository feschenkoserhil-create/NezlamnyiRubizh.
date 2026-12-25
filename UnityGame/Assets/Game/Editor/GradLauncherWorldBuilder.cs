#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using NezlamnyiRubizh.Vehicles;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Builds low-cost, faction-coloured 3D BM-21-style Grad world vehicles.
    /// The launchers are visual/static battlefield assets; no firing behaviour is implied.
    /// </summary>
    public static class GradLauncherWorldBuilder
    {
        private const int TubeColumns = 10;
        private const int TubeRows = 4;
        private const int TubeSides = 12;

        public static void Build(TacticalWorldGenerator terrain)
        {
            BuildVehicle(terrain, "ZSU_BM21_GRAD_3D", -560f, -430f, 35f,
                new Color(0.19f, 0.24f, 0.16f));
            BuildVehicle(terrain, "OCCUPIER_BM21_GRAD_3D", 560f, 430f, 215f,
                new Color(0.25f, 0.27f, 0.23f));
            Debug.Log("[Nezlamnyi Rubizh] Added two factional 3D Grad launcher trucks with 40-tube banks, six-wheel chassis, cab glazing and static collision.");
        }

        private static void BuildVehicle(TacticalWorldGenerator terrain, string name,
            float x, float z, float yaw, Color bodyColor)
        {
            var root = new GameObject(name);
            root.transform.position = new Vector3(x, terrain.SampleHeight(x, z), z);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Material body = MakeMaterial(name + "_Body", bodyColor);
            Material rubber = MakeMaterial(name + "_Rubber", new Color(0.045f, 0.05f, 0.045f));
            Material glass = MakeMaterial(name + "_Glass", new Color(0.045f, 0.075f, 0.085f));
            Material metal = MakeMaterial(name + "_LauncherMetal", new Color(0.12f, 0.14f, 0.12f));

            // Six-wheel 6x6 truck silhouette: front cab, long chassis and rear deck.
            AddBox(root.transform, "CHASSIS", new Vector3(0f, 1.05f, 0f),
                new Vector3(2.15f, 0.48f, 6.8f), body);
            AddBox(root.transform, "FRONT_BUMPER", new Vector3(0f, 0.92f, -3.48f),
                new Vector3(2.35f, 0.24f, 0.32f), metal);
            AddBox(root.transform, "ENGINE_HOOD", new Vector3(0f, 1.55f, -2.72f),
                new Vector3(1.95f, 0.62f, 1.25f), body);
            AddBox(root.transform, "CAB", new Vector3(0f, 2.18f, -1.75f),
                new Vector3(2.12f, 1.55f, 1.75f), body);
            AddBox(root.transform, "WINDSCREEN", new Vector3(0f, 2.48f, -2.64f),
                new Vector3(1.72f, 0.78f, 0.035f), glass);
            AddBox(root.transform, "LEFT_SIDE_WINDOW", new Vector3(-1.075f, 2.43f, -1.78f),
                new Vector3(0.035f, 0.66f, 0.92f), glass);
            AddBox(root.transform, "RIGHT_SIDE_WINDOW", new Vector3(1.075f, 2.43f, -1.78f),
                new Vector3(0.035f, 0.66f, 0.92f), glass);
            AddBox(root.transform, "REAR_DECK", new Vector3(0f, 1.42f, 1.72f),
                new Vector3(2.18f, 0.25f, 3.05f), body);
            AddBox(root.transform, "LAUNCHER_BASE", new Vector3(0f, 1.78f, 1.65f),
                new Vector3(1.88f, 0.34f, 2.55f), metal);
            AddBox(root.transform, "LAUNCHER_REAR_FRAME", new Vector3(0f, 2.04f, 2.78f),
                new Vector3(1.9f, 0.18f, 0.22f), body);
            AddBox(root.transform, "LAUNCHER_FRONT_FRAME", new Vector3(0f, 2.04f, 0.48f),
                new Vector3(1.9f, 0.18f, 0.22f), body);

            // Six visible wheels are paired with six WheelColliders. The front axle steers;
            // all six wheels receive drive torque through the shared vehicle controller.
            var frontWheels = new WheelCollider[2];
            var rearWheels = new WheelCollider[4];
            var wheelMeshes = new Transform[6];
            int wheelIndex = 0;
            for (int axle = 0; axle < 3; axle++)
            {
                float wheelZ = -2.25f + axle * 2.25f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name = "6X6_WHEEL_" + axle + "_" + side;
                    wheel.transform.SetParent(root.transform, false);
                    wheel.transform.localPosition = new Vector3(side * 1.13f, 0.68f, wheelZ);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wheel.transform.localScale = new Vector3(0.78f, 0.22f, 0.78f);
                    wheel.GetComponent<Renderer>().sharedMaterial = rubber;
                    Object.DestroyImmediate(wheel.GetComponent<Collider>());
                    wheelMeshes[wheelIndex] = wheel.transform;

                    var wheelColliderObject = new GameObject("WHEEL_COLLIDER_" + axle + "_" + side);
                    wheelColliderObject.transform.SetParent(root.transform, false);
                    wheelColliderObject.transform.localPosition = wheel.transform.localPosition;
                    wheelColliderObject.transform.localRotation = Quaternion.identity;
                    WheelCollider wheelCollider = wheelColliderObject.AddComponent<WheelCollider>();
                    wheelCollider.radius = 0.39f;
                    wheelCollider.suspensionDistance = 0.28f;
                    wheelCollider.mass = 42f;
                    wheelCollider.wheelDampingRate = 1.6f;
                    wheelCollider.forceAppPointDistance = 0.25f;
                    if (axle == 0) frontWheels[side < 0 ? 0 : 1] = wheelCollider;
                    else rearWheels[(axle - 1) * 2 + (side < 0 ? 0 : 1)] = wheelCollider;
                    wheelIndex++;
                }
            }

            // The forty open-ended guide tubes are merged into one mesh for mobile rendering.
            var tubeMesh = BuildTubeBankMesh();
            var tubeObject = new GameObject("40_TUBE_LAUNCHER_BANK");
            tubeObject.transform.SetParent(root.transform, false);
            var filter = tubeObject.AddComponent<MeshFilter>();
            filter.sharedMesh = tubeMesh;
            var renderer = tubeObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = metal;

            // Dynamic network vehicle: server-owned rigidbody and six-wheel suspension.
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = 11800f;
            body.drag = 0.035f;
            body.angularDrag = 1.35f;
            body.centerOfMass = new Vector3(0f, 0.82f, 0.15f);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.72f, 0.05f);
            collider.size = new Vector3(2.8f, 2.45f, 7.55f);

            VehicleDriveController drive = root.AddComponent<VehicleDriveController>();
            var driveData = new SerializedObject(drive);
            SetArray(driveData.FindProperty("frontWheels"), frontWheels);
            SetArray(driveData.FindProperty("rearWheels"), rearWheels);
            SetArray(driveData.FindProperty("wheelMeshes"), wheelMeshes);
            driveData.FindProperty("motorTorque").floatValue = 5200f;
            driveData.FindProperty("maxSpeedKph").floatValue = 82f;
            driveData.FindProperty("maxSteerAngle").floatValue = 26f;
            driveData.FindProperty("allWheelDrive").boolValue = true;
            driveData.FindProperty("frontAntiRoll").floatValue = 9800f;
            driveData.FindProperty("rearAntiRoll").floatValue = 7600f;
            driveData.ApplyModifiedPropertiesWithoutUndo();

            var seat = new GameObject("DRIVER_SEAT");
            seat.transform.SetParent(root.transform, false);
            seat.transform.localPosition = new Vector3(-0.48f, 1.12f, -1.7f);
            var exit = new GameObject("DRIVER_EXIT");
            exit.transform.SetParent(root.transform, false);
            exit.transform.localPosition = new Vector3(2.25f, 0.3f, -1.5f);

            var engineObject = new GameObject("ENGINE_AUDIO");
            engineObject.transform.SetParent(root.transform, false);
            AudioSource engine = engineObject.AddComponent<AudioSource>();
            engine.clip = CreateLoopClip(name + "_Engine", 72f, 108f);
            engine.loop = true;
            engine.playOnAwake = false;
            engine.spatialBlend = 1f;
            engine.minDistance = 6f;
            engine.maxDistance = 100f;
            var hornObject = new GameObject("HORN_AUDIO");
            hornObject.transform.SetParent(root.transform, false);
            AudioSource horn = hornObject.AddComponent<AudioSource>();
            horn.clip = CreateHornClip(name + "_Horn");
            horn.spatialBlend = 1f;
            horn.playOnAwake = false;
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
            NetworkVehicleTireDamage tireDamage = root.AddComponent<NetworkVehicleTireDamage>();
            var tireData = new SerializedObject(tireDamage);
            WheelCollider[] allWheels = new WheelCollider[6];
            frontWheels.CopyTo(allWheels, 0);
            rearWheels.CopyTo(allWheels, 2);
            SetArray(tireData.FindProperty("wheels"), allWheels);
            SetArray(tireData.FindProperty("wheelMeshes"), wheelMeshes);
            tireData.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Mesh BuildTubeBankMesh()
        {
            var vertices = new List<Vector3>(TubeColumns * TubeRows * TubeSides * 4);
            var triangles = new List<int>(TubeColumns * TubeRows * TubeSides * 24);
            const float outerRadius = 0.078f;
            const float innerRadius = 0.060f;
            const float tubeLength = 2.62f;
            const float spacingX = 0.178f;
            const float spacingY = 0.178f;
            const float centerY = 2.53f;
            const float centerZ = 1.66f;

            for (int row = 0; row < TubeRows; row++)
            for (int column = 0; column < TubeColumns; column++)
            {
                float cx = (column - (TubeColumns - 1) * 0.5f) * spacingX;
                float cy = centerY + (row - (TubeRows - 1) * 0.5f) * spacingY;
                AppendOpenTube(vertices, triangles, new Vector3(cx, cy, centerZ),
                    outerRadius, innerRadius, tubeLength);
            }

            var mesh = new Mesh { name = "BM21_40_Open_Guide_Tubes" };
            mesh.indexFormat = vertices.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AppendOpenTube(List<Vector3> vertices, List<int> triangles,
            Vector3 center, float outerRadius, float innerRadius, float length)
        {
            int start = vertices.Count;
            float half = length * 0.5f;
            // Four rings: outer front/rear and inner front/rear. The rear end remains open.
            for (int ring = 0; ring < 4; ring++)
            {
                float radius = ring < 2 ? outerRadius : innerRadius;
                float z = ring == 0 || ring == 2 ? -half : half;
                for (int side = 0; side < TubeSides; side++)
                {
                    float angle = side * Mathf.PI * 2f / TubeSides;
                    vertices.Add(center + new Vector3(
                        Mathf.Cos(angle) * radius,
                        Mathf.Sin(angle) * radius,
                        z));
                }
            }

            for (int side = 0; side < TubeSides; side++)
            {
                int next = (side + 1) % TubeSides;
                AddQuad(triangles, start + side, start + next,
                    start + TubeSides + next, start + TubeSides + side);
                AddQuad(triangles, start + 2 * TubeSides + side,
                    start + 3 * TubeSides + side, start + 3 * TubeSides + next,
                    start + 2 * TubeSides + next);
                AddQuad(triangles, start + side, start + 2 * TubeSides + side,
                    start + 2 * TubeSides + next, start + next);
                AddQuad(triangles, start + TubeSides + side,
                    start + TubeSides + next, start + 3 * TubeSides + next,
                    start + 3 * TubeSides + side);
            }
        }

        private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static AudioClip CreateLoopClip(string clipName, float baseFrequency, float harmonic)
        {
            const int sampleRate = 22050;
            int samples = sampleRate * 2;
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float modulation = 0.78f + 0.16f * Mathf.Sin(2f * Mathf.PI * 2.1f * t);
                data[i] = modulation * (0.10f * Mathf.Sin(2f * Mathf.PI * baseFrequency * t) +
                    0.035f * Mathf.Sin(2f * Mathf.PI * harmonic * t));
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHornClip(string clipName)
        {
            const int sampleRate = 22050;
            int samples = Mathf.RoundToInt(sampleRate * 0.62f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float envelope = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.62f - t) / 0.12f);
                data[i] = envelope * 0.22f * (Mathf.Sin(2f * Mathf.PI * 392f * t) +
                    0.7f * Mathf.Sin(2f * Mathf.PI * 494f * t));
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void AddBox(Transform parent, string name, Vector3 position,
            Vector3 scale, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(box.GetComponent<Collider>());
        }

        private static Material MakeMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = name, color = color };
            material.enableInstancing = true;
            return material;
        }
    }
}
#endif
