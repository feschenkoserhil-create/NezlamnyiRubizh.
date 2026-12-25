#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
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

            // Wheels are visual meshes only; this static prop is not a drivable vehicle.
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
                    EditorUtility.SetDirty(wheel);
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

            // A single simple collider avoids dozens of tiny static colliders.
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.72f, 0.05f);
            collider.size = new Vector3(2.8f, 3.35f, 7.55f);

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root.transform) continue;
                child.gameObject.isStatic = true;
            }
            root.isStatic = true;
            StaticBatchingUtility.Combine(root);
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
