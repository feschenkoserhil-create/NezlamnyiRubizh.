#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Creates four distinct, tileable camouflage fabric materials for the faction roster.
    /// These are game-authored pattern materials, not claims that a generic source mesh is
    /// an authentic uniform. The imported mesh still needs visual slot review.
    /// </summary>
    public static class FactionUniformMaterialBuilder
    {
        private const string TextureFolder = "Assets/Game/Textures/Uniforms";
        private const string MaterialFolder = "Assets/Game/GeneratedMaterials/Uniforms";
        private const int TextureSize = 256;

        public static Material[] BuildAll()
        {
            EnsureFolder("Assets/Game", "Textures");
            EnsureFolder("Assets/Game/Textures", "Uniforms");
            EnsureFolder("Assets/Game", "GeneratedMaterials");
            EnsureFolder("Assets/Game/GeneratedMaterials", "Uniforms");

            return new[]
            {
                Build("ZSU_MM14_Pixel", 0, new[]
                {
                    new Color32(49, 66, 43, 255), new Color32(83, 103, 57, 255),
                    new Color32(116, 111, 72, 255), new Color32(38, 49, 36, 255),
                    new Color32(139, 126, 82, 255)
                }),
                Build("ZSU_Multicam", 1, new[]
                {
                    new Color32(75, 78, 51, 255), new Color32(124, 112, 78, 255),
                    new Color32(157, 137, 96, 255), new Color32(58, 65, 45, 255),
                    new Color32(185, 164, 119, 255)
                }),
                Build("Occupier_Field", 2, new[]
                {
                    new Color32(86, 83, 55, 255), new Color32(112, 101, 67, 255),
                    new Color32(65, 75, 48, 255), new Color32(139, 119, 78, 255),
                    new Color32(48, 55, 39, 255)
                }),
                Build("Occupier_Multicam", 3, new[]
                {
                    new Color32(91, 79, 57, 255), new Color32(145, 123, 87, 255),
                    new Color32(66, 69, 47, 255), new Color32(177, 150, 108, 255),
                    new Color32(107, 98, 70, 255)
                })
            };
        }

        private static Material Build(string name, int style, Color32[] palette)
        {
            string texturePath = TextureFolder + "/" + name + "_Fabric.png";
            Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true, false)
            {
                name = name + "_Fabric",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = style == 0 ? FilterMode.Point : FilterMode.Bilinear,
                anisoLevel = 4
            };
            var pixels = new Color32[TextureSize * TextureSize];
            var random = new System.Random(24122026 + style * 7919);
            if (style == 0)
            {
                // MM-14-inspired small digital blocks with irregular pixel clusters.
                const int cell = 8;
                for (int y = 0; y < TextureSize; y++)
                    for (int x = 0; x < TextureSize; x++)
                    {
                        int gx = x / cell, gy = y / cell;
                        int hash = (gx * 73856093) ^ (gy * 19349663) ^ ((gx + gy) * 83492791);
                        int index = Mathf.Abs(hash % palette.Length);
                        if (random.NextDouble() < 0.12) index = random.Next(palette.Length);
                        pixels[y * TextureSize + x] = palette[index];
                    }
            }
            else
            {
                // Organic, layered camouflage islands; tileable at texture boundaries.
                const int grid = 22;
                var seeds = new Vector2[grid * grid];
                var colors = new int[grid * grid];
                for (int gy = 0; gy < grid; gy++)
                    for (int gx = 0; gx < grid; gx++)
                    {
                        int i = gy * grid + gx;
                        seeds[i] = new Vector2(
                            (gx + (float)random.NextDouble()) / grid,
                            (gy + (float)random.NextDouble()) / grid);
                        colors[i] = random.Next(palette.Length);
                    }
                for (int y = 0; y < TextureSize; y++)
                    for (int x = 0; x < TextureSize; x++)
                    {
                        Vector2 uv = new Vector2(x / (float)TextureSize, y / (float)TextureSize);
                        float nearest = float.MaxValue;
                        float second = float.MaxValue;
                        int selected = 0;
                        for (int sy = -1; sy <= 1; sy++)
                            for (int sx = -1; sx <= 1; sx++)
                            {
                                int gx = Mathf.FloorToInt(uv.x * grid) + sx;
                                int gy = Mathf.FloorToInt(uv.y * grid) + sy;
                                int wx = (gx % grid + grid) % grid;
                                int wy = (gy % grid + grid) % grid;
                                int i = wy * grid + wx;
                                Vector2 point = seeds[i] + new Vector2(sx, sy) / grid;
                                float distance = Vector2.SqrMagnitude(uv - point);
                                if (distance < nearest)
                                {
                                    second = nearest;
                                    nearest = distance;
                                    selected = colors[i];
                                }
                                else if (distance < second) second = distance;
                            }
                        // Fine grain breaks up large flat areas without changing the palette.
                        if (second - nearest < 0.0018f && random.NextDouble() < 0.16)
                            selected = random.Next(palette.Length);
                        pixels[y * TextureSize + x] = palette[selected];
                    }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, false);

            Texture2D oldTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (oldTexture != null)
            {
                EditorUtility.CopySerialized(texture, oldTexture);
                UnityEngine.Object.DestroyImmediate(texture);
                texture = oldTexture;
            }
            else AssetDatabase.CreateAsset(texture, texturePath);

            string materialPath = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.12f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder(string parent, string name)
        {
            string path = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
