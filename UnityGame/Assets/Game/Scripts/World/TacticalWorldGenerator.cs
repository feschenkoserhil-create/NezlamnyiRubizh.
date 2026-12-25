using UnityEngine;

namespace NezlamnyiRubizh.World
{
    /// <summary>
    /// Deterministic, runtime-generated terrain foundation. This is a terrain system,
    /// not a substitute for the authored Ukrainian settlement/map assets planned next.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class TacticalWorldGenerator : MonoBehaviour
    {
        [Header("Terrain dimensions (metres)")]
        [Min(128)] public int worldSize = 2048;
        [Range(32, 256)] public int resolution = 128;
        [Min(1f)] public float heightScale = 42f;
        [Min(0.0001f)] public float noiseScale = 0.0018f;
        [Range(0f, 1f)] public float roughness = 0.35f;
        public int seed = 24122026;

        [Header("Surface palette")]
        public Color lowland = new Color(0.24f, 0.29f, 0.19f);
        public Color fields = new Color(0.39f, 0.37f, 0.22f);
        public Color highland = new Color(0.31f, 0.34f, 0.28f);

        public float SampleHeight(float worldX, float worldZ)
        {
            float ox = seed * 0.0137f;
            float oz = seed * 0.0211f;
            float broad = Mathf.PerlinNoise((worldX + ox) * noiseScale, (worldZ + oz) * noiseScale);
            float detail = Mathf.PerlinNoise((worldX - oz) * noiseScale * 4.7f, (worldZ + ox) * noiseScale * 4.7f);
            float ridges = 1f - Mathf.Abs(2f * Mathf.PerlinNoise((worldX + 900f) * noiseScale * 1.8f, (worldZ - 500f) * noiseScale * 1.8f) - 1f);
            return Mathf.Max(0f, (broad * 0.68f + detail * roughness * 0.18f + ridges * 0.14f) * heightScale - heightScale * 0.36f);
        }

        [ContextMenu("Generate terrain")]
        public void Generate()
        {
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
                uv[i] = new Vector2((float)x / resolution, (float)z / resolution);
                float blend = Mathf.InverseLerp(2f, heightScale * 0.55f, h);
                colors[i] = Color.Lerp(lowland, fields, Mathf.Clamp01(blend * 1.6f));
                colors[i] = Color.Lerp(colors[i], highland, Mathf.Clamp01((blend - 0.58f) * 1.8f));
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

            var mesh = new Mesh { name = "TacticalTerrain_Procedural" };
            mesh.indexFormat = vertices.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.colors = colors;
            mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

#if UNITY_EDITOR
            // The scene bootstrap generates terrain before saving the scene. Persist
            // this mesh as a real project asset so the saved scene never references
            // a transient editor-only mesh object.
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
