#if UNITY_EDITOR
using System;
using System.IO;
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
        private const int TextureSize = 512;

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
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
            Texture2D importedTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (importedTexture == null)
                throw new InvalidOperationException("Could not import generated faction fabric texture: " + texturePath);
            TextureImporter albedoImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (albedoImporter != null)
            {
                albedoImporter.textureType = TextureImporterType.Default;
                albedoImporter.sRGBTexture = true;
                albedoImporter.mipmapEnabled = true;
                albedoImporter.wrapMode = TextureWrapMode.Repeat;
                albedoImporter.filterMode = FilterMode.Trilinear;
                albedoImporter.anisoLevel = 8;
                albedoImporter.SaveAndReimport();
            }

            string normalPath = TextureFolder + "/" + name + "_Fabric_Normal.png";
            BuildAndImportFabricNormal(normalPath, style);
            Texture2D normalTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normalTexture == null)
                throw new InvalidOperationException("Could not import generated fabric normal map: " + normalPath);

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
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", importedTexture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", importedTexture);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.08f);
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normalTexture);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 0.42f);
            material.EnableKeyword("_NORMALMAP");
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }


        private static void BuildAndImportFabricNormal(string path, int style)
        {
            int size = TextureSize;
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float weaveA = Mathf.Sin((x + (style * 3)) * Mathf.PI * 0.5f);
                    float weaveB = Mathf.Sin((y + (style * 5)) * Mathf.PI * 0.5f);
                    float micro = Mathf.Sin((x * 0.173f) + (y * 0.119f) + style * 2.1f) *
                                  Mathf.Sin((y * 0.151f) - (x * 0.087f));
                    float macro = style == 0
                        ? Mathf.Sin(u * size / 8f * Mathf.PI) * Mathf.Sin(v * size / 8f * Mathf.PI)
                        : Mathf.Sin(u * 43f * Mathf.PI * 2f + style) *
                          Mathf.Sin(v * 37f * Mathf.PI * 2f + style * 0.7f);
                    height[y * size + x] = weaveA * 0.10f + weaveB * 0.10f +
                        micro * 0.045f + macro * 0.055f;
                }

            var pixels = new Color[size * size];
            const float strength = 2.2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int left = y * size + ((x - 1 + size) % size);
                    int right = y * size + ((x + 1) % size);
                    int down = ((y - 1 + size) % size) * size + x;
                    int up = ((y + 1) % size) * size + x;
                    float dx = (height[right] - height[left]) * strength;
                    float dy = (height[up] - height[down]) * strength;
                    Vector3 normal = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * size + x] = new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f, 1f);
                }

            var normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = System.IO.Path.GetFileNameWithoutExtension(path),
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            normal.SetPixels(pixels);
            normal.Apply(true, false);
            File.WriteAllBytes(path, normal.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(normal);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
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
