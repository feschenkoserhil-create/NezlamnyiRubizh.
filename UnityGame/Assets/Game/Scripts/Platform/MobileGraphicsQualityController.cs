using UnityEngine;

namespace NezlamnyiRubizh.Platform
{
    /// <summary>
    /// Applies a device-aware 3D rendering profile at startup. Keeps the highest
    /// practical texture/LOD quality while limiting expensive mobile shadows.
    /// No external assets or paid runtime packages are required.
    /// </summary>
    public sealed class MobileGraphicsQualityController : MonoBehaviour
    {
        private enum DeviceTier { Performance, Balanced, High }

        [SerializeField, Range(30, 120)] private int targetFps = 60;
        [SerializeField, Min(20f)] private float highShadowDistance = 95f;
        [SerializeField, Min(20f)] private float balancedShadowDistance = 58f;
        [SerializeField, Min(10f)] private float performanceShadowDistance = 32f;

        private static bool configured;

        private void Awake()
        {
            if (configured)
            {
                Destroy(gameObject);
                return;
            }

            configured = true;
            DontDestroyOnLoad(gameObject);
            ApplyDeviceProfile();
        }

        private void ApplyDeviceProfile()
        {
            DeviceTier tier = DetectTier();
            QualitySettings.vSyncCount = 0;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.streamingMipmapsActive = true;
            QualitySettings.streamingMipmapsMemoryBudget = tier == DeviceTier.High ? 512f :
                tier == DeviceTier.Balanced ? 320f : 192f;
            QualitySettings.asyncUploadTimeSlice = 2;
            QualitySettings.asyncUploadBufferSize = 16;
            QualitySettings.particleRaycastBudget = 64;
            QualitySettings.shadows = tier == DeviceTier.Performance
                ? ShadowQuality.HardOnly
                : ShadowQuality.All;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.softVegetation = true;
            QualitySettings.softParticles = tier != DeviceTier.Performance;
            QualitySettings.realtimeReflectionProbes = tier == DeviceTier.High;
            QualitySettings.billboardsFaceCameraPosition = true;
            Application.targetFrameRate = targetFps;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            switch (tier)
            {
                case DeviceTier.High:
                    QualitySettings.antiAliasing = 4;
                    QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                    QualitySettings.shadowCascades = 4;
                    QualitySettings.shadowDistance = highShadowDistance;
                    QualitySettings.lodBias = 1.8f;
                    QualitySettings.masterTextureLimit = 0;
                    Application.targetFrameRate = targetFps;
                    break;
                case DeviceTier.Balanced:
                    QualitySettings.antiAliasing = 2;
                    QualitySettings.shadowResolution = ShadowResolution.High;
                    QualitySettings.shadowCascades = 2;
                    QualitySettings.shadowDistance = balancedShadowDistance;
                    QualitySettings.lodBias = 1.35f;
                    QualitySettings.masterTextureLimit = 0;
                    Application.targetFrameRate = Mathf.Min(targetFps, 45);
                    break;
                default:
                    QualitySettings.antiAliasing = 0;
                    QualitySettings.shadowResolution = ShadowResolution.Medium;
                    QualitySettings.shadowCascades = 2;
                    QualitySettings.shadowDistance = performanceShadowDistance;
                    QualitySettings.lodBias = 1f;
                    QualitySettings.masterTextureLimit = 1;
                    Application.targetFrameRate = Mathf.Min(targetFps, 30);
                    break;
            }

            Debug.Log("[Nezlamnyi Rubizh] 3D graphics profile: " + tier +
                "; GPU=" + SystemInfo.graphicsDeviceName +
                "; VRAM=" + SystemInfo.graphicsMemorySize + " MB" +
                "; shadows=" + QualitySettings.shadowDistance + " m" +
                "; LOD=" + QualitySettings.lodBias +
                "; AA=" + QualitySettings.antiAliasing +
                "; target=" + Application.targetFrameRate + " FPS");
        }

        private static DeviceTier DetectTier()
        {
            // Android drivers often report graphicsMemorySize as 0 or a small
            // placeholder even when the device has shared system/GPU memory.
            // Use total RAM as a fallback instead of incorrectly forcing capable
            // phones into the lowest graphics profile.
            int graphicsMemory = SystemInfo.graphicsMemorySize;
            int systemMemory = SystemInfo.systemMemorySize;
            int shader = SystemInfo.graphicsShaderLevel;
            int cores = SystemInfo.processorCount;
            int effectiveMemory = graphicsMemory >= 1024
                ? graphicsMemory
                : Mathf.RoundToInt(systemMemory * 0.45f);

            if (effectiveMemory >= 4096 && systemMemory >= 8192 && shader >= 45 && cores >= 8)
                return DeviceTier.High;
            if (effectiveMemory >= 2048 && systemMemory >= 4096 && shader >= 35 && cores >= 6)
                return DeviceTier.Balanced;
            return DeviceTier.Performance;
        }
    }
}
