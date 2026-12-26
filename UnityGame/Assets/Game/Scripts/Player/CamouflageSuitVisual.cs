using UnityEngine;
using System.Collections.Generic;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Procedural, low-cost ghillie overlay made from curved tapered foliage ribbons.
    /// This is a runtime fallback visual; final authored cloth/foliage assets remain preferred.
    /// </summary>
    public sealed class CamouflageSuitVisual : MonoBehaviour
    {
        private GameObject suitRoot;
        private static readonly Dictionary<byte, Mesh[]> SharedSuitMeshes = new Dictionary<byte, Mesh[]>();
        private static readonly Dictionary<string, Material> SharedMaterials = new Dictionary<string, Material>();
        private const int LeafSegments = 5;
        private static Mesh sharedLeafMesh;

        private static readonly Color[][] Palettes =
        {
            new[] { Color.clear },
            new[] { new Color(0.12f, 0.20f, 0.09f), new Color(0.25f, 0.31f, 0.12f), new Color(0.39f, 0.36f, 0.19f), new Color(0.08f, 0.13f, 0.07f) },
            new[] { new Color(0.30f, 0.17f, 0.08f), new Color(0.48f, 0.31f, 0.13f), new Color(0.20f, 0.22f, 0.10f), new Color(0.56f, 0.42f, 0.24f) },
            new[] { new Color(0.78f, 0.81f, 0.78f), new Color(0.48f, 0.54f, 0.53f), new Color(0.91f, 0.91f, 0.86f), new Color(0.34f, 0.40f, 0.42f) }
        };

        private sealed class MeshBucket
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();
        }

        public void SetSuit(byte suitId)
        {
            ClearSuit();
            if (suitId == 0 || suitId >= Palettes.Length) return;

            Transform anchor = FindTorsoBone(transform);
            if (anchor == null) anchor = transform;

            suitRoot = new GameObject("CAMOUFLAGE_GHILLIE_OVERLAY");
            suitRoot.transform.SetParent(anchor, false);
            suitRoot.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            suitRoot.transform.localRotation = Quaternion.identity;
            suitRoot.transform.localScale = Vector3.one;

            if (SharedSuitMeshes.TryGetValue(suitId, out Mesh[] cachedMeshes))
            {
                AttachCachedMeshes(cachedMeshes, Palettes[suitId]);
                return;
            }

            Color[] palette = Palettes[suitId];
            var buckets = new MeshBucket[palette.Length];
            for (int i = 0; i < buckets.Length; i++) buckets[i] = new MeshBucket();

            // Dense overlapping leaf ribbons around the torso, shoulders and lower hem.
            // Alternating pitch/roll breaks the repeated "cylinder of strips" silhouette.
            const int radialLeaves = 36;
            for (int i = 0; i < radialLeaves; i++)
            {
                float angle = i * Mathf.PI * 2f / radialLeaves;
                float ring = (i % 3 == 0) ? 0.185f : 0.155f;
                float length = 0.30f + (i % 5) * 0.035f;
                float width = 0.075f + (i % 4) * 0.012f;
                Vector3 position = new Vector3(Mathf.Sin(angle) * ring,
                    -0.17f - (i % 4) * 0.018f, Mathf.Cos(angle) * ring);
                Quaternion rotation = Quaternion.Euler(
                    -18f + (i % 6) * 7f,
                    angle * Mathf.Rad2Deg + (i % 2 == 0 ? 12f : -12f),
                    -24f + (i % 5) * 12f);
                int color = (i * 7 + suitId) % palette.Length;
                AddLeaf(buckets[color], position, rotation, width, length, 0.035f + (i % 3) * 0.012f);
            }

            // Shorter overlapping foliage on the upper chest and back.
            for (int i = 0; i < 18; i++)
            {
                float angle = i * Mathf.PI * 2f / 18f + 0.12f;
                Vector3 position = new Vector3(Mathf.Sin(angle) * 0.115f,
                    0.075f + (i % 3) * 0.025f, Mathf.Cos(angle) * 0.115f);
                Quaternion rotation = Quaternion.Euler(-42f + (i % 4) * 13f,
                    angle * Mathf.Rad2Deg, (i % 2 == 0 ? -18f : 18f));
                int color = (i * 3 + suitId + 1) % palette.Length;
                AddLeaf(buckets[color], position, rotation, 0.055f + (i % 3) * 0.012f,
                    0.19f + (i % 4) * 0.025f, 0.045f);
            }

            // A few longer hanging strands soften the waist/side outline.
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI * 2f / 12f;
                Vector3 position = new Vector3(Mathf.Sin(angle) * 0.17f, -0.22f,
                    Mathf.Cos(angle) * 0.17f);
                Quaternion rotation = Quaternion.Euler(12f + (i % 3) * 9f,
                    angle * Mathf.Rad2Deg, (i % 2 == 0 ? -10f : 10f));
                int color = (i * 5 + suitId) % palette.Length;
                AddLeaf(buckets[color], position, rotation, 0.065f, 0.34f, 0.06f);
            }

            Mesh[] suitMeshes = new Mesh[buckets.Length];
            for (int color = 0; color < buckets.Length; color++)
            {
                MeshBucket bucket = buckets[color];
                if (bucket.Vertices.Count == 0) continue;

                Mesh mesh = new Mesh { name = "GhillieSuit_" + suitId + "_Foliage_" + color };
                if (bucket.Vertices.Count > 65000)
                    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(bucket.Vertices);
                mesh.SetTriangles(bucket.Triangles, 0, true);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                suitMeshes[color] = mesh;

                var cluster = new GameObject("GHILLIE_FOLIAGE_" + color);
                cluster.transform.SetParent(suitRoot.transform, false);
                cluster.AddComponent<MeshFilter>().sharedMesh = mesh;
                cluster.AddComponent<MeshRenderer>().sharedMaterial =
                    GetSharedMaterial(suitId, color, palette[color]);
            }
            SharedSuitMeshes[suitId] = suitMeshes;
        }

        private void AttachCachedMeshes(Mesh[] meshes, Color[] palette)
        {
            for (int color = 0; color < meshes.Length; color++)
            {
                if (meshes[color] == null) continue;
                var cluster = new GameObject("GHILLIE_FOLIAGE_" + color);
                cluster.transform.SetParent(suitRoot.transform, false);
                cluster.AddComponent<MeshFilter>().sharedMesh = meshes[color];
                cluster.AddComponent<MeshRenderer>().sharedMaterial =
                    GetSharedMaterial((byte)System.Array.IndexOf(Palettes, palette), color, palette[color]);
            }
        }

        private static void AddLeaf(MeshBucket bucket, Vector3 position, Quaternion rotation,
            float width, float length, float curl)
        {
            Mesh leaf = GetLeafMesh();
            Matrix4x4 transform = Matrix4x4.TRS(position, rotation, new Vector3(width, length, 1f));
            int offset = bucket.Vertices.Count;
            Vector3[] vertices = leaf.vertices;
            for (int i = 0; i < vertices.Length; i++)
                bucket.Vertices.Add(transform.MultiplyPoint3x4(new Vector3(
                    vertices[i].x, vertices[i].y, vertices[i].z * (curl / 0.05f))));
            int[] triangles = leaf.triangles;
            for (int i = 0; i < triangles.Length; i++)
                bucket.Triangles.Add(offset + triangles[i]);
        }

        private static Mesh GetLeafMesh()
        {
            if (sharedLeafMesh != null) return sharedLeafMesh;
            var vertices = new Vector3[(LeafSegments + 1) * 2];
            var triangles = new List<int>(LeafSegments * 12);
            for (int i = 0; i <= LeafSegments; i++)
            {
                float t = i / (float)LeafSegments;
                float halfWidth = Mathf.Sin(t * Mathf.PI) * 0.5f;
                float centerZ = Mathf.Sin(t * Mathf.PI) * 0.12f;
                vertices[i * 2] = new Vector3(-halfWidth, t - 0.5f, centerZ);
                vertices[i * 2 + 1] = new Vector3(halfWidth, t - 0.5f, centerZ);
                if (i == LeafSegments) continue;
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                // Both sides are rendered so thin foliage remains visible from every angle.
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
                triangles.Add(b); triangles.Add(c); triangles.Add(a);
                triangles.Add(d); triangles.Add(c); triangles.Add(b);
            }
            var mesh = new Mesh { name = "Shared_Ghillie_Leaf_Template" };
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateNormals();
            sharedLeafMesh = mesh;
            return sharedLeafMesh;
        }

        private void ClearSuit()
        {
            if (suitRoot != null) Destroy(suitRoot);
            suitRoot = null;
            // Meshes are shared by every soldier and must outlive individual suit roots.
        }

        private void OnDestroy() => ClearSuit();

        private static Material GetSharedMaterial(byte suitId, int colorIndex, Color color)
        {
            string key = suitId + "_" + colorIndex;
            if (!SharedMaterials.TryGetValue(key, out Material material) || material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader == null) return null;
                material = new Material(shader)
                {
                    name = "Ghillie_Camo_Shared_" + key,
                    color = color,
                    enableInstancing = true
                };
                SharedMaterials[key] = material;
            }
            return material;
        }

        private static Transform FindTorsoBone(Transform root)
        {
            foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
            {
                string n = bone.name.Replace(" ", "").ToLowerInvariant();
                if (n == "spine2" || n == "spine_02" || n == "mixamorig:spine2" ||
                    n == "chest" || n == "upperchest") return bone;
            }
            return null;
        }
    }
}