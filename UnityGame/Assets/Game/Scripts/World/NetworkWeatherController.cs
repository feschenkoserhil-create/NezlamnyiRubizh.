using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;

namespace NezlamnyiRubizh.World
{
    public enum WorldWeather : byte
    {
        Clear = 0,
        Overcast = 1,
        Rain = 2,
        Fog = 3,
        Storm = 4,
        Snow = 5
    }

    /// <summary>
    /// Deterministic shared weather. All clients derive the same weather and
    /// lightning schedule from Netcode server time; particle effects stay local.
    /// </summary>
    public sealed class NetworkWeatherController : MonoBehaviour
    {
        [SerializeField, Min(60f)] private float weatherWindowSeconds = 420f;
        [SerializeField, Min(0f)] private float transitionSeconds = 24f;
        [SerializeField, Min(0f)] private float clearFogDensity = 0.00025f;
        [SerializeField, Min(0f)] private float overcastFogDensity = 0.00065f;
        [SerializeField, Min(0f)] private float rainFogDensity = 0.0011f;
        [SerializeField, Min(0f)] private float stormFogDensity = 0.0018f;
        [SerializeField, Min(0f)] private float snowFogDensity = 0.0012f;
        [SerializeField] private Color clearFog = new Color(0.56f, 0.59f, 0.58f);
        [SerializeField] private Color stormFog = new Color(0.19f, 0.23f, 0.29f);
        [SerializeField, Min(0f)] private float rainParticlesPerSecond = 520f;
        [SerializeField, Min(0f)] private float snowParticlesPerSecond = 150f;

        private ParticleSystem precipitation;
        private WindZone wind;
        private Light lightningFlash;
        private Light sunLight;
        private float weatherLightingMultiplier = 1f;
        private Camera activeCamera;
        private NetworkWorldTimeController worldTime;
        private MeshRenderer terrainRenderer;
        private MaterialPropertyBlock terrainProperties;
        private readonly List<MeshRenderer> weatherSurfaceRenderers = new List<MeshRenderer>();
        private readonly Dictionary<MeshRenderer, Color> weatherBaseColors =
            new Dictionary<MeshRenderer, Color>();
        private float currentSurfaceWetness;
        private float currentSnowCoverage;
        private float nextSurfaceUpdateAt;
        private float transitionFromSurfaceWetness;
        private float transitionFromSnowCoverage;
        private WorldWeather currentWeather;
        private WorldWeather previousWeather;
        private float transitionStartedAt;
        private float currentFogDensity;
        private Color currentFogColor;
        private float currentWind;
        private float currentPrecipitation;
        private Color currentParticleColor;
        private float transitionFromFogDensity;
        private Color transitionFromFogColor;
        private float transitionFromWind;
        private float transitionFromPrecipitation;
        private Color transitionFromParticleColor;
        private double nextLightningAt;
        private double lightningEndsAt;
        private long lightningWindow = long.MinValue;

        public WorldWeather CurrentWeather => currentWeather;

        private void Awake()
        {
            currentFogDensity = clearFogDensity;
            currentFogColor = clearFog;
            currentParticleColor = new Color(0.72f, 0.82f, 0.95f, 0.58f);
            transitionFromFogDensity = currentFogDensity;
            transitionFromFogColor = currentFogColor;
            transitionFromParticleColor = currentParticleColor;
            worldTime = FindFirstObjectByType<NetworkWorldTimeController>();
            sunLight = RenderSettings.sun;
            TacticalWorldGenerator terrain = FindFirstObjectByType<TacticalWorldGenerator>();
            if (terrain != null) terrainRenderer = terrain.GetComponent<MeshRenderer>();
            terrainProperties = new MaterialPropertyBlock();
            CacheWeatherSurfaceRenderers();
            currentWeather = WorldWeather.Clear;
            previousWeather = WorldWeather.Clear;

            CreatePrecipitation();

            var windObject = new GameObject("WORLD WIND ZONE");
            windObject.transform.SetParent(transform, false);
            wind = windObject.AddComponent<WindZone>();
            wind.mode = WindZoneMode.Directional;
            wind.windMain = 0.15f;
            wind.windTurbulence = 0.1f;
            wind.windPulseMagnitude = 0.15f;
            wind.windPulseFrequency = 0.1f;

            var flashObject = new GameObject("SYNCHRONIZED LIGHTNING FLASH");
            flashObject.transform.SetParent(transform, false);
            lightningFlash = flashObject.AddComponent<Light>();
            lightningFlash.type = LightType.Directional;
            lightningFlash.color = new Color(0.72f, 0.82f, 1f);
            lightningFlash.intensity = 0f;
            lightningFlash.shadows = LightShadows.None;

            // The environment controller owns the local ambience component so
            // every client follows the same weather/day-night soundscape.
            if (GetComponent<WorldAmbienceAudio>() == null)
                gameObject.AddComponent<WorldAmbienceAudio>();
        }

        private void Update()
        {
            double sharedTime = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                ? NetworkManager.Singleton.ServerTime.Time
                : Time.timeAsDouble;

            long window = (long)(sharedTime / weatherWindowSeconds);
            WorldWeather target = WeatherForWindow(window);
            if (target != currentWeather)
            {
                // Derive the actual preceding global weather window. A client joining
                // mid-window must not invent a clear-weather starting state.
                previousWeather = WeatherForWindow(window - 1);
                currentWeather = target;

                // Anchor the transition to the shared weather-window boundary, not
                // the local scene-entry/frame time. A late-joining client therefore
                // renders the same transition phase as everyone already in the match.
                transitionStartedAt = (float)(window * (double)weatherWindowSeconds);
                GetWeatherTargets(previousWeather, out transitionFromFogDensity,
                    out transitionFromFogColor, out transitionFromWind,
                    out transitionFromPrecipitation, out transitionFromParticleColor);
                GetSurfaceTargets(previousWeather, out transitionFromSurfaceWetness, out transitionFromSnowCoverage);
            }

            float blend = transitionSeconds <= 0f
                ? 1f
                : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(((float)sharedTime - transitionStartedAt) / transitionSeconds));
            ApplyWeather(target, blend);
            weatherLightingMultiplier = GetWeatherLightingMultiplier(previousWeather, target, blend);
            UpdateLightning(sharedTime, window);
            FollowCamera();
        }

        private static WorldWeather WeatherForWindow(long window)
        {
            unchecked
            {
                uint value = (uint)window + 0x9E3779B9u;
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                int roll = (int)(value % 100u);
                if (roll < 38) return WorldWeather.Clear;
                if (roll < 58) return WorldWeather.Overcast;
                if (roll < 76) return WorldWeather.Rain;
                if (roll < 86) return WorldWeather.Fog;
                if (roll < 94) return WorldWeather.Storm;
                return WorldWeather.Snow;
            }
        }

        private void ApplyWeather(WorldWeather weather, float blend)
        {
            GetWeatherTargets(weather, out float targetFog, out Color targetFogColor,
                out float targetWind, out float targetPrecipitation, out Color targetParticleColor);

            // Interpolate from one captured snapshot. Repeatedly lerping the already
            // interpolated value makes the transition finish much earlier than configured.
            currentFogDensity = Mathf.Lerp(transitionFromFogDensity, targetFog, blend);
            currentFogColor = Color.Lerp(transitionFromFogColor, targetFogColor, blend);
            currentWind = Mathf.Lerp(transitionFromWind, targetWind, blend);
            currentPrecipitation = Mathf.Lerp(transitionFromPrecipitation, targetPrecipitation, blend);
            currentParticleColor = Color.Lerp(transitionFromParticleColor, targetParticleColor, blend);
            GetSurfaceTargets(weather, out float targetWetness, out float targetSnow);
            currentSurfaceWetness = Mathf.Lerp(transitionFromSurfaceWetness, targetWetness, blend);
            currentSnowCoverage = Mathf.Lerp(transitionFromSnowCoverage, targetSnow, blend);
            ApplyTerrainSurfaceWeather();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = currentFogDensity;
            if (worldTime == null)
                worldTime = FindFirstObjectByType<NetworkWorldTimeController>();
            float daylight = worldTime != null ? worldTime.DaylightFactor : 1f;
            Color nightFog = new Color(0.018f, 0.028f, 0.065f);
            RenderSettings.fogColor = Color.Lerp(nightFog, currentFogColor, daylight);

            if (wind != null)
            {
                wind.windMain = currentWind;
                wind.windTurbulence = weather == WorldWeather.Storm ? 0.9f * blend : currentWind * 0.35f;
                wind.windPulseMagnitude = weather == WorldWeather.Storm ? 0.8f * blend : currentWind * 0.25f;
            }

            if (precipitation != null)
            {
                var main = precipitation.main;
                main.startColor = currentParticleColor;
                var emission = precipitation.emission;
                emission.rateOverTime = currentPrecipitation;
                var velocity = precipitation.velocityOverLifetime;
                bool snow = weather == WorldWeather.Snow;
                velocity.x = snow
                    ? new ParticleSystem.MinMaxCurve(-2.4f, 2.4f)
                    : new ParticleSystem.MinMaxCurve(weather == WorldWeather.Storm ? -3.5f : -0.7f,
                        weather == WorldWeather.Storm ? 3.5f : 0.7f);
                velocity.y = snow
                    ? new ParticleSystem.MinMaxCurve(-1.5f, -0.25f)
                    : new ParticleSystem.MinMaxCurve(-20f, -13f);
                if (currentPrecipitation > 0.5f && !precipitation.isPlaying)
                    precipitation.Play();
                else if (currentPrecipitation <= 0.5f && precipitation.isPlaying)
                    precipitation.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static float GetWeatherLightingMultiplier(WorldWeather from, WorldWeather to, float blend)
        {
            return Mathf.Lerp(GetWeatherLightingTarget(from), GetWeatherLightingTarget(to), blend);
        }

        private static float GetWeatherLightingTarget(WorldWeather weather)
        {
            return weather switch
            {
                WorldWeather.Overcast => 0.82f,
                WorldWeather.Rain => 0.68f,
                WorldWeather.Fog => 0.78f,
                WorldWeather.Storm => 0.43f,
                WorldWeather.Snow => 0.88f,
                _ => 1f
            };
        }

        private void LateUpdate()
        {
            // World-time owns the baseline day/night lighting in Update; weather
            // applies a second multiplier afterwards so clouds and storms dim the
            // scene without fighting the synchronized sun clock. Without that
            // baseline controller, leave lighting untouched rather than compounding
            // the multiplier across frames.
            if (worldTime == null) return;
            RenderSettings.ambientIntensity *= weatherLightingMultiplier;
            if (sunLight != null)
                sunLight.intensity *= weatherLightingMultiplier;
        }

        private static void GetSurfaceTargets(WorldWeather weather, out float wetness, out float snowCoverage)
        {
            wetness = 0f;
            snowCoverage = 0f;
            switch (weather)
            {
                case WorldWeather.Rain: wetness = 0.72f; break;
                case WorldWeather.Storm: wetness = 0.92f; break;
                case WorldWeather.Snow: snowCoverage = 0.68f; break;
            }
        }

        private void CacheWeatherSurfaceRenderers()
        {
            weatherSurfaceRenderers.Clear();
            weatherBaseColors.Clear();
            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            foreach (MeshRenderer renderer in renderers)
            {
                if (renderer == null || !IsWeatherSurfaceRenderer(renderer)) continue;
                weatherSurfaceRenderers.Add(renderer);
                Material material = renderer.sharedMaterial;
                Color baseColor = Color.white;
                if (material != null)
                {
                    if (material.HasProperty("_BaseColor")) baseColor = material.GetColor("_BaseColor");
                    else if (material.HasProperty("_Color")) baseColor = material.GetColor("_Color");
                }
                weatherBaseColors[renderer] = baseColor;
            }

            if (terrainRenderer != null && !weatherBaseColors.ContainsKey(terrainRenderer))
            {
                weatherSurfaceRenderers.Add(terrainRenderer);
                Material material = terrainRenderer.sharedMaterial;
                Color baseColor = material != null && material.HasProperty("_BaseColor")
                    ? material.GetColor("_BaseColor") : Color.white;
                weatherBaseColors[terrainRenderer] = baseColor;
            }
        }

        private static bool IsWeatherSurfaceRenderer(MeshRenderer renderer)
        {
            if (renderer.gameObject.isStatic) return true;
            Transform current = renderer.transform;
            while (current != null)
            {
                string name = current.name;
                if (name.Contains("ROAD") || name.Contains("BUILDING") ||
                    name.Contains("DISTRICT_") || name.Contains("URBAN") ||
                    name.Contains("INDUSTRIAL") || name.Contains("TERRAIN"))
                    return true;
                current = current.parent;
            }
            return false;
        }

        private void ApplyTerrainSurfaceWeather()
        {
            // Surface property blocks update at 5 Hz; precipitation and lighting
            // remain frame-smooth without a per-frame scan of all world renderers.
            if (Time.unscaledTime < nextSurfaceUpdateAt) return;
            nextSurfaceUpdateAt = Time.unscaledTime + 0.2f;
            if (terrainProperties == null) terrainProperties = new MaterialPropertyBlock();
            float snowTint = currentSnowCoverage * 0.42f;
            Color snowColor = new Color(0.78f, 0.84f, 0.91f);
            // Apply per-renderer property blocks to terrain, asphalt, gravel and
            // authored building surfaces without instantiating mobile materials.
            for (int i = weatherSurfaceRenderers.Count - 1; i >= 0; i--)
            {
                MeshRenderer renderer = weatherSurfaceRenderers[i];
                if (renderer == null)
                {
                    weatherSurfaceRenderers.RemoveAt(i);
                    continue;
                }
                Material material = renderer.sharedMaterial;
                if (material == null) continue;
                renderer.GetPropertyBlock(terrainProperties);
                if (material.HasProperty("_Smoothness"))
                    terrainProperties.SetFloat("_Smoothness",
                        Mathf.Lerp(0.18f, 0.78f, currentSurfaceWetness));
                if (material.HasProperty("_Metallic"))
                    terrainProperties.SetFloat("_Metallic", 0f);
                Color original = weatherBaseColors.TryGetValue(renderer, out Color saved)
                    ? saved : Color.white;
                Color surfaceTint = Color.Lerp(original, snowColor, snowTint);
                if (material.HasProperty("_BaseColor"))
                    terrainProperties.SetColor("_BaseColor", surfaceTint);
                if (material.HasProperty("_Color"))
                    terrainProperties.SetColor("_Color", surfaceTint);
                renderer.SetPropertyBlock(terrainProperties);
            }
        }
        private void GetWeatherTargets(WorldWeather weather, out float fog, out Color fogColor,
            out float windStrength, out float emission, out Color particleColor)
        {
            fog = clearFogDensity;
            fogColor = clearFog;
            windStrength = 0.15f;
            emission = 0f;
            particleColor = new Color(0.72f, 0.82f, 0.95f, 0.58f);

            switch (weather)
            {
                case WorldWeather.Overcast:
                    fog = overcastFogDensity;
                    fogColor = new Color(0.48f, 0.52f, 0.55f);
                    windStrength = 0.35f;
                    break;
                case WorldWeather.Rain:
                    fog = rainFogDensity;
                    fogColor = new Color(0.35f, 0.40f, 0.45f);
                    windStrength = 0.65f;
                    emission = rainParticlesPerSecond;
                    break;
                case WorldWeather.Fog:
                    fog = 0.0032f;
                    fogColor = new Color(0.48f, 0.51f, 0.54f);
                    windStrength = 0.08f;
                    break;
                case WorldWeather.Storm:
                    fog = stormFogDensity;
                    fogColor = stormFog;
                    windStrength = 1.35f;
                    emission = rainParticlesPerSecond * 1.25f;
                    particleColor = new Color(0.64f, 0.73f, 0.88f, 0.72f);
                    break;
                case WorldWeather.Snow:
                    fog = snowFogDensity;
                    fogColor = new Color(0.72f, 0.77f, 0.82f);
                    windStrength = 0.8f;
                    emission = snowParticlesPerSecond;
                    particleColor = new Color(0.94f, 0.97f, 1f, 0.92f);
                    break;
            }
        }

        private void UpdateLightning(double sharedTime, long window)
        {
            if (window != lightningWindow)
            {
                lightningWindow = window;
                uint hash = unchecked((uint)window * 747796405u + 2891336453u);
                nextLightningAt = (window * (double)weatherWindowSeconds) + 12d + (hash % 17000u) / 1000d;
                lightningEndsAt = 0d;
            }

            if (currentWeather == WorldWeather.Storm && sharedTime >= nextLightningAt)
            {
                lightningEndsAt = sharedTime + 0.22d;
                uint hash = unchecked((uint)window * 277803737u + (uint)(nextLightningAt * 1000d));
                nextLightningAt = sharedTime + 14d + (hash % 16000u) / 1000d;
            }

            if (lightningFlash != null)
            {
                float remaining = (float)(lightningEndsAt - sharedTime);
                lightningFlash.intensity = remaining > 0f
                    ? 3.2f * Mathf.Clamp01(remaining / 0.22f)
                    : 0f;
            }
        }

        private void FollowCamera()
        {
            if (activeCamera == null || !activeCamera.isActiveAndEnabled)
                activeCamera = Camera.main;
            if (activeCamera == null || precipitation == null) return;

            Vector3 cameraPosition = activeCamera.transform.position;
            precipitation.transform.position = new Vector3(cameraPosition.x, cameraPosition.y + 15f, cameraPosition.z);
        }

        private void CreatePrecipitation()
        {
            var go = new GameObject("LOCAL RAIN AND SNOW PARTICLES");
            go.transform.SetParent(transform, false);
            precipitation = go.AddComponent<ParticleSystem>();

            var main = precipitation.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 2200;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(12f, 21f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var shape = precipitation.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(42f, 1f, 42f);

            var emission = precipitation.emission;
            emission.rateOverTime = 0f;

            var velocity = precipitation.velocityOverLifetime;
            velocity.enabled = true;
            velocity.y = new ParticleSystem.MinMaxCurve(-18f, -12f);

            var renderer = precipitation.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 3f;
            renderer.velocityScale = 0.05f;
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                                    Shader.Find("Particles/Standard Unlit");
            if (particleShader != null)
            {
                var material = new Material(particleShader) { name = "Weather_Precipitation_Unlit" };
                renderer.sharedMaterial = material;
            }
        }
    }
}
