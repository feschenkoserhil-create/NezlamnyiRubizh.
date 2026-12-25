#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Creates a deterministic, tileable ground albedo texture and a persistent URP
    /// material for the tactical terrain. This is generated game content, not padding.
    /// </summary>
    public static class TacticalTerrainSurfaceBuilder
    {
        private const string Folder = "Assets/Game/GeneratedMaterials";
        private const string TexturePath = Folder + "/TacticalGround_Albedo.asset";
        private const string MaterialPath = Folder + "/TacticalGround.mat";
        private const string GrassAlbedoPath =
            "Assets/Game/Textures/Ground/Grass002/Grass002_1K-JPG_Color.jpg";
        private const string GrassNormalPath =
            "Assets/Game/Textures/Ground/Grass002/Grass002_1K-JPG_NormalGL.jpg";
        private const int TextureSize = 1024;

        public static void Apply(MeshRenderer renderer)
        {
            if (renderer == null) throw new System.ArgumentNullException(nameof(renderer));
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");

            Texture2D texture = LoadTexture(GrassAlbedoPath, false);
            if (texture == null)
            {
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
                if (texture == null)
                {
                    texture = BuildTexture();
                    AssetDatabase.CreateAsset(texture, TexturePath);
                }
            }
            Texture2D normalMap = LoadTexture(GrassNormalPath, true);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("No supported terrain shader found.");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "TacticalGround_PBR_Base" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetTextureScale("_BaseMap", new Vector2(480f, 480f));
            material.SetTextureScale("_MainTex", new Vector2(480f, 480f));
            material.SetColor("_BaseColor", Color.white);
            material.color = Color.white;
            material.SetFloat("_Smoothness", 0.12f);
            if (normalMap != null)
            {
                material.SetTexture("_BumpMap", normalMap);
                material.SetTextureScale("_BumpMap", new Vector2(480f, 480f));
                material.SetFloat("_BumpScale", 0.55f);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.DisableKeyword("_NORMALMAP");
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            renderer.sharedMaterial = material;
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssets();
        }

        private static Texture2D LoadTexture(string path, bool normalMap)
        {
            if (!System.IO.File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                TextureImporterType desiredType = normalMap
                    ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != desiredType)
                {
                    importer.textureType = desiredType;
                    changed = true;
                }
                if (importer.sRGBTexture == normalMap)
                {
                    importer.sRGBTexture = !normalMap;
                    changed = true;
                }
                if (importer.wrapMode != TextureWrapMode.Repeat)
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                    changed = true;
                }
                if (importer.filterMode != FilterMode.Trilinear)
                {
                    importer.filterMode = FilterMode.Trilinear;
                    changed = true;
                }
                if (importer.anisoLevel != 8)
                {
                    importer.anisoLevel = 8;
                    changed = true;
                }
                if (changed) importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D BuildTexture()
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true, false)
            {
                name = "TacticalGround_Albedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            var pixels = new Color32[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                float u = (float)x / TextureSize;
                float v = (float)y / TextureSize;
                float broad = Mathf.PerlinNoise(u * 13.0f + 7.2f, v * 13.0f + 2.8f);
                float medium = Mathf.PerlinNoise(u * 71.0f + 19.1f, v * 71.0f + 4.6f);
                float fine = Mathf.PerlinNoise(u * 263.0f + 3.7f, v * 263.0f + 29.4f);
                float grain = Mathf.PerlinNoise(u * 510.0f + 41.0f, v * 510.0f + 17.0f);
                float value = (broad - 0.5f) * 0.16f + (medium - 0.5f) * 0.14f +
                              (fine - 0.5f) * 0.11f + (grain - 0.5f) * 0.08f;
                float dryPatch = Mathf.SmoothStep(0.54f, 0.78f, broad * 0.72f + medium * 0.28f);
                Color baseColor = Color.Lerp(new Color(0.20f, 0.255f, 0.15f),
                                             new Color(0.39f, 0.345f, 0.205f), dryPatch);
                baseColor += new Color(value, value * 0.92f, value * 0.68f);
                float fleck = fine > 0.78f ? 0.035f : 0f;
                baseColor += new Color(fleck, fleck * 0.92f, fleck * 0.78f);
                pixels[y * TextureSize + x] = baseColor;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }
    }
}
#endif
