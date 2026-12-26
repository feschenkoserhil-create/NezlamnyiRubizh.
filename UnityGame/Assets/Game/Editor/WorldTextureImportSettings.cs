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
            string path = assetPath.Replace((char)92, '/');
            bool worldTexture =
                path.StartsWith("Assets/Game/Textures/HDWorld/") ||
                path.StartsWith("Assets/Game/Textures/Ground/");

            if (!worldTexture)
                return;

            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = !path.Contains("_NormalGL");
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
