using UnityEngine;

namespace NezlamnyiRubizh.World
{
    /// <summary>
    /// Deterministic 4 km tactical terrain with layered macro, ridge and erosion-like
    /// detail. The generated mesh is persisted by the editor scene builder.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class TacticalWorldGenerator : MonoBehaviour
    {
        [Header("Terrain dimensions (metres)")]
        [Min(128)] public int worldSize = 4096;
        [Range(64, 512)] public int resolution = 512;
        [Min(1f)] public float heightScale = 34f;
        [Min(0.0001f)] public float noiseScale = 0.0018f;
        [Range(0f, 1f)] public float roughness = 0.42f;
        [Range(0f, 1f)] public float detailStrength = 0.34f;
        public int seed = 24122026;

        [Header("Surface palette")]
        public Color lowland = new Color(0.22f, 0.28f, 0.18f);
        public Color fields = new Color(0.43f, 0.39f, 0.23f);
        public Color highland = new Color(0.31f, 0.34f, 0.29f);
        public Color rock = new Color(0.39f, 0.39f, 0.36f);

        public float SampleHeight(float worldX, float worldZ)
        {
            float ox = seed * 0.0137f;
            float oz = seed * 0.0211f;
            float nx = (worldX + ox) * noiseScale;
            float nz = (worldZ + oz) * noiseScale;
            float broad = Mathf.PerlinNoise(nx, nz);
            float hills = Mathf.PerlinNoise(nx * 2.35f + 17.3f, nz * 2.35f - 8.1f);
            float detail = Mathf.PerlinNoise(nx * 7.8f - 31.7f, nz * 7.8f + 12.4f);
            float micro = Mathf.PerlinNoise(nx * 19.5f + 4.2f, nz * 19.5f - 26.8f);
            float ridgeNoise = Mathf.PerlinNoise(nx * 1.55f + 73f, nz * 1.55f - 41f);
            float ridges = 1f - Mathf.Abs(2f * ridgeNoise - 1f);
            float erosion = Mathf.PerlinNoise(nx * 4.1f + hills * 0.7f, nz * 4.1f + broad * 0.6f);
            float combined = broad * 0.49f + hills * 0.20f +
                             ridges * 0.13f + erosion * 0.10f +
                             detail * roughness * 0.06f +
                             micro * detailStrength * 0.02f;
            return Mathf.Max(0f, (combined * 1.18f - 0.43f) * heightScale);
        }

        [ContextMenu("Generate terrain")]
        public void Generate()
        {
            // Keep serialized scene overrides inside the supported mesh budget.
            worldSize = Mathf.Max(128, worldSize);
            resolution = Mathf.Clamp(resolution, 64, 512);
            int side = resolution + 1;
            var vertices = new Vector3[side * side];
            var colors = new Color[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[resolution * resolution * 6];
            float step = (float)worldSize / resolution;

            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                int i = z * side + x;
                float px = x * step - worldSize * 0.5f;
                float pz = z * step - worldSize * 0.5f;
                float h = SampleHeight(px, pz);
                vertices[i] = new Vector3(px, h, pz);
                uv[i] = new Vector2(px / 18f, pz / 18f);

                float elevation = Mathf.InverseLerp(1.5f, heightScale * 0.68f, h);
                float biomeNoise = Mathf.PerlinNoise((px + seed) * 0.0027f, (pz - seed) * 0.0027f);
                float dry = Mathf.SmoothStep(0.48f, 0.76f, biomeNoise);
                Color baseColor = Color.Lerp(lowland, fields, dry * 0.72f);
                baseColor = Color.Lerp(baseColor, highland, Mathf.Clamp01((elevation - 0.42f) * 1.4f));
                float fleck = (Mathf.PerlinNoise(px * 0.035f, pz * 0.035f) - 0.5f) * 0.09f;
                colors[i] = baseColor + new Color(fleck, fleck * 0.94f, fleck * 0.72f);
            }

            int t = 0;
            for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
            {
                int a = z * side + x;
                int b = a + 1;
                int c = a + side;
                int d = c + 1;
                triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
            }

            var mesh = new Mesh { name = "TacticalTerrain_Procedural_" + resolution };
            mesh.indexFormat = vertices.Length > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.colors = colors;
            mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Game"))
                    UnityEditor.AssetDatabase.CreateFolder("Assets", "Game");
                if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Game/GeneratedMeshes"))
                    UnityEditor.AssetDatabase.CreateFolder("Assets/Game", "GeneratedMeshes");
                const string terrainMeshPath = "Assets/Game/GeneratedMeshes/TacticalTerrain_Procedural.asset";
                Mesh oldTerrainMesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(terrainMeshPath);
                if (oldTerrainMesh != null)
                    UnityEditor.AssetDatabase.DeleteAsset(terrainMeshPath);
                UnityEditor.AssetDatabase.CreateAsset(mesh, terrainMeshPath);
                mesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(terrainMeshPath);
            }
#endif

            var filter = GetComponent<MeshFilter>();
            var collider = GetComponent<MeshCollider>();
            filter.sharedMesh = null;
            collider.sharedMesh = null;
            filter.sharedMesh = mesh;
            collider.sharedMesh = mesh;

            var renderer = GetComponent<MeshRenderer>();
            if (renderer.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                var material = new Material(shader) { name = "Terrain_VertexColour" };
                renderer.sharedMaterial = material;
            }
            renderer.sharedMaterial.enableInstancing = true;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                NezlamnyiRubizh.EditorTools.TacticalTerrainSurfaceBuilder.Apply(renderer);
#endif
        }
    }
}
