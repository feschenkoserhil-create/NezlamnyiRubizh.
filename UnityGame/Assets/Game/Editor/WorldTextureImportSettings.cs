#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Keeps the large CC0 world texture library practical on Android.
    /// Source maps remain full-resolution in the project; Unity builds ASTC
    /// mobile textures with mip streaming instead of shipping uncompressed 4K JPGs.
    /// </summary>
    public sealed class WorldTextureImportSettings : AssetPostprocessor
    {
        private const int MobileMaxTextureSize = 4096;

        private void OnPreprocessTexture()
        {
            string path = assetPath;
            bool worldTexture =
                path.StartsWith("Assets/Game/Textures/HDWorld/") ||
                path.StartsWith("Assets/Game/Textures/Ground/");

            if (!worldTexture)
                return;

            TextureImporter importer = (TextureImporter)assetImporter;
            bool normalMap = path.IndexOf("_NormalGL", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool linearDataMap = normalMap ||
                path.IndexOf("_Roughness", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("_AmbientOcclusion", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("_Metalness", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("_Displacement", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("_Opacity", System.StringComparison.OrdinalIgnoreCase) >= 0;

            // Correct import semantics matter: normal maps need Unity's normal-map
            // conversion, while roughness/AO/height data must stay linear rather than
            // receiving an sRGB gamma transform. Only color/albedo maps are sRGB.
            importer.textureType = normalMap
                ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !linearDataMap;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = MobileMaxTextureSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.crunchedCompression = false;

            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = MobileMaxTextureSize;
            android.resizeAlgorithm = TextureResizeAlgorithm.Mitchell;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.CompressedHQ;
            android.compressionQuality = 90;
            importer.SetPlatformTextureSettings(android);
        }
    }
}
#endif
