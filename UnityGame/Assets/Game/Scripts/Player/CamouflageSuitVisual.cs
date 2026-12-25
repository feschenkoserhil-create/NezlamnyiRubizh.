using UnityEngine;
using System.Collections.Generic;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Lightweight ghillie-style camouflage strips attached to the soldier's torso bone.</summary>
    public sealed class CamouflageSuitVisual : MonoBehaviour
    {
        private GameObject suitRoot;
        private static readonly Dictionary<string, Material> SharedMaterials = new Dictionary<string, Material>();
        private readonly List<Mesh> generatedMeshes = new List<Mesh>();
        private static readonly Color[][] Palettes =
        {
            new[] { Color.clear },
            new[] { new Color(0.12f,0.20f,0.09f), new Color(0.25f,0.31f,0.12f), new Color(0.39f,0.36f,0.19f), new Color(0.08f,0.13f,0.07f) },
            new[] { new Color(0.30f,0.17f,0.08f), new Color(0.48f,0.31f,0.13f), new Color(0.20f,0.22f,0.10f), new Color(0.56f,0.42f,0.24f) },
            new[] { new Color(0.78f,0.81f,0.78f), new Color(0.48f,0.54f,0.53f), new Color(0.91f,0.91f,0.86f), new Color(0.34f,0.40f,0.42f) }
        };

        public void SetSuit(byte suitId)
        {
            if (suitRoot != null) Destroy(suitRoot);
            suitRoot = null;
            for (int i = 0; i < generatedMeshes.Count; i++)
                if (generatedMeshes[i] != null) Destroy(generatedMeshes[i]);
            generatedMeshes.Clear();
            if (suitId == 0 || suitId >= Palettes.Length) return;

            Transform anchor = FindTorsoBone(transform);
            if (anchor == null) anchor = transform;
            suitRoot = new GameObject("CAMOUFLAGE_GHILLIE_OVERLAY");
            suitRoot.transform.SetParent(anchor, false);
            suitRoot.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            suitRoot.transform.localRotation = Quaternion.identity;
            suitRoot.transform.localScale = Vector3.one;

            Color[] palette = Palettes[suitId];
            var groups = new List<GameObject>[palette.Length];
            for (int g = 0; g < groups.Length; g++) groups[g] = new List<GameObject>();

            for (int i = 0; i < 18; i++)
            {
                float angle = i * Mathf.PI * 2f / 18f;
                float radius = i % 3 == 0 ? 0.19f : 0.145f;
                float width = 0.025f + (i % 4) * 0.006f;
                float height = 0.24f + (i % 5) * 0.035f;
                int colorIndex = (i * 7 + suitId) % palette.Length;
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "Leaf_Camo_" + i;
                strip.transform.SetParent(suitRoot.transform, false);
                strip.transform.localPosition = new Vector3(Mathf.Sin(angle) * radius,
                    -0.11f - height * 0.22f, Mathf.Cos(angle) * radius);
                strip.transform.localRotation = Quaternion.Euler(
                    (i % 2 == 0 ? -12f : 12f), angle * Mathf.Rad2Deg, (i % 3 - 1) * 8f);
                strip.transform.localScale = new Vector3(width, height, 0.012f);
                Collider collider = strip.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                groups[colorIndex].Add(strip);
            }

            // Merge same-colour strips into one mesh per palette colour. This reduces
            // 18 renderers/material instances per soldier to at most four shared draws.
            for (int colorIndex = 0; colorIndex < groups.Length; colorIndex++)
            {
                List<GameObject> parts = groups[colorIndex];
                if (parts.Count == 0) continue;
                var combine = new CombineInstance[parts.Count];
                for (int i = 0; i < parts.Count; i++)
                {
                    MeshFilter filter = parts[i].GetComponent<MeshFilter>();
                    combine[i] = new CombineInstance
                    {
                        mesh = filter.sharedMesh,
                        transform = suitRoot.transform.worldToLocalMatrix * parts[i].transform.localToWorldMatrix
                    };
                }

                var cluster = new GameObject("GHILLIE_MESH_" + colorIndex);
                cluster.transform.SetParent(suitRoot.transform, false);
                Mesh mesh = new Mesh { name = "GhillieSuit_" + suitId + "_Color_" + colorIndex };
                mesh.CombineMeshes(combine, true, true, false);
                generatedMeshes.Add(mesh);
                cluster.AddComponent<MeshFilter>().sharedMesh = mesh;
                cluster.AddComponent<MeshRenderer>().sharedMaterial = GetSharedMaterial(suitId, colorIndex, palette[colorIndex]);
                for (int i = 0; i < parts.Count; i++) Destroy(parts[i]);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < generatedMeshes.Count; i++)
                if (generatedMeshes[i] != null) Destroy(generatedMeshes[i]);
            generatedMeshes.Clear();
        }

        private static Material GetSharedMaterial(byte suitId, int colorIndex, Color color)
        {
            string key = suitId + "_" + colorIndex;
            if (!SharedMaterials.TryGetValue(key, out Material material) || material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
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
