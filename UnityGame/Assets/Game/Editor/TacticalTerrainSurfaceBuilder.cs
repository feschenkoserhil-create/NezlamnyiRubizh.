#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Applies the verified CC0 grass PBR maps to the actual 2 km terrain mesh.
    /// Terrain vertex colours remain authored by TacticalWorldGenerator; the
    /// URP Lit material supplies real tiled albedo and tangent-space normal detail.
    /// </summary>
    public static class TacticalTerrainSurfaceBuilder
    {
        private const string MaterialPath = "Assets/Game/GeneratedMaterials/TacticalTerrain_PBR.mat";
        private const string GrassColorPath =
            "Assets/Game/Textures/Ground/Grass002/Grass002_1K-JPG_Color.jpg";
        private const string GrassNormalPath =
            "Assets/Game/Textures/Ground/Grass002/Grass002_1K-JPG_NormalGL.jpg";

        public static void Apply(MeshRenderer renderer)
        {
            if (renderer == null)
                throw new ArgumentNullException(nameof(renderer));

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(GrassColorPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(GrassNormalPath);
            if (albedo == null || normal == null)
                throw new InvalidOperationException(
                    "Verified CC0 terrain maps are missing. Expected " +
                    GrassColorPath + " and " + GrassNormalPath +
                    ". Run the free game asset preparation step before building the world.");

            string folder = "Assets/Game/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Game"))
                    AssetDatabase.CreateFolder("Assets", "Game");
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                throw new InvalidOperationException(
                    "No supported Lit shader is available for the tactical terrain.");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader)
                {
                    name = "TacticalTerrain_PBR",
                    enableInstancing = true
                };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            // URP Lit and Built-in Standard use different albedo property names.
            if (material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", albedo);
            if (material.HasProperty("_MainTex"))
                material.SetTexture("_MainTex", albedo);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", Color.white);

            if (material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
                if (material.HasProperty("_BumpScale"))
                    material.SetFloat("_BumpScale", 0.72f);
            }

            // Keep source UVs at the terrain generator's 18 m world-space scale.
            // The same material therefore tiles consistently across the full map.
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            renderer.sharedMaterial = material;
            EditorUtility.SetDirty(renderer);
        }
    }
}
#endif
