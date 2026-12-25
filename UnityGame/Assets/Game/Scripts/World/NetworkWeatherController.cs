using Unity.Netcode;
using UnityEngine;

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
    /// Deterministic shared weather: all clients derive the same weather window
    /// from the Netcode server clock. Effects are local visuals, not network objects.
    /// </summary>
    public sealed class NetworkWeatherController : MonoBehaviour
    {
        [SerializeField, Min(60f)] private float weatherWindowSeconds = 420f;
        [SerializeField, Min(0f)] private float transitionSeconds = 18f;
        [SerializeField] private float clearFogDensity = 0.00035f;
        [SerializeField] private float rainFogDensity = 0.0012f;
        [SerializeField] private float stormFogDensity = 0.0021f;
        [SerializeField] private Color clearFog = new Color(0.56f, 0.59f, 0.58f);
        [SerializeField] private Color stormFog = new Color(0.19f, 0.23f, 0.29f);

        private ParticleSystem precipitation;
        private WindZone wind;
        private Light sun;
        private float lastLightningTime = -100f;
        private WorldWeather currentWeather;

        public WorldWeather CurrentWeather => currentWeather;

        private void Awake()
        {
            sun = RenderSettings.sun;
            CreatePrecipitation();
            var windObject = new GameObject("WORLD WIND ZONE");
            windObject.transform.SetParent(transform, false);
            wind = windObject.AddComponent<WindZone>();
            wind.mode = WindZoneMode.Directional;
            wind.windMain = 0.15f;
            wind.windTurbulence = 0.1f;
            wind.windPulseMagnitude = 0.15f;
            wind.windPulseFrequency = 0.1f;
        }

        private void Update()
        {
            double sharedTime = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                ? NetworkManager.Singleton.ServerTime.Time
                : Time.timeAsDouble;
            long window = (long)(sharedTime / weatherWindowSeconds);
            float withinWindow = (float)((sharedTime % weatherWindowSeconds) / weatherWindowSeconds);
            WorldWeather next = WeatherForWindow(window);
            currentWeather = next;
            float blend = transitionSeconds <= 0f ? 1f :
                Mathf.Clamp01((float)((sharedTime % weatherWindowSeconds) / transitionSeconds));
            ApplyWeather(next, blend, (float)sharedTime);
            if (next == WorldWeather.Storm)
                TryLightning((float)sharedTime, window);
        }

        private static WorldWeather WeatherForWindow(long window)
        {
            // Integer hash: identical on Android, desktop and dedicated server.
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

        private void ApplyWeather(WorldWeather weather, float blend, float sharedTime)
        {
            float fog = clearFogDensity;
            Color fogColor = clearFog;
            float windStrength = 0.15f;
            float emission = 0f;
            switch (weather)
            {
                case WorldWeather.Overcast:
                    fog = Mathf.Lerp(clearFogDensity, 0.0008f, blend);
                    windStrength = 0.35f;
                    if (sun != null) sun.intensity = Mathf.Min(sun.intensity, 0.85f);
                    break;
                case WorldWeather.Rain:
                    fog = Mathf.Lerp(clearFogDensity, rainFogDensity, blend);
                    fogColor = Color.Lerp(clearFog, new Color(0.35f, 0.40f, 0.45f), blend);
                    windStrength = 0.65f;
                    emission = 1f;
                    break;
                case WorldWeather.Fog:
                    fog = Mathf.Lerp(clearFogDensity, 0.0032f, blend);
                    fogColor = new Color(0.48f, 0.51f, 0.54f);
                    windStrength = 0.08f;
                    break;
                case WorldWeather.Storm:
                    fog = Mathf.Lerp(clearFogDensity, stormFogDensity, blend);
                    fogColor = Color.Lerp(clearFog, stormFog, blend);
                    windStrength = 1.35f;
                    emission = 1.6f;
                    break;
                case WorldWeather.Snow:
                    fog = Mathf.Lerp(clearFogDensity, 0.0015f, blend);
                    fogColor = new Color(0.72f, 0.77f, 0.82f);
                    windStrength = 0.8f;
                    emission = 0.75f;
                    break;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = fog;
            RenderSettings.fogColor = fogColor;
            if (wind != null)
            {
                wind.windMain = windStrength;
                wind.windTurbulence = weather == WorldWeather.Storm ? 0.9f : windStrength * 0.35f;
                wind.windPulseMagnitude = weather == WorldWeather.Storm ? 0.8f : windStrength * 0.25f;
            }
            if (precipitation != null)
            {
                var main = precipitation.main;
                main.startColor = weather == WorldWeather.Snow
                    ? new Color(0.92f, 0.96f, 1f, 0.9f)
                    : new Color(0.72f, 0.82f, 0.95f, 0.58f);
                var emissionModule = precipitation.emission;
                emissionModule.rateOverTime = emission * (weather == WorldWeather.Snow ? 95f : 260f);
                if (emission > 0f && !precipitation.isPlaying) precipitation.Play();
                if (emission <= 0f && precipitation.isPlaying) precipitation.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                var velocity = precipitation.velocityOverLifetime;
                velocity.x = weather == WorldWeather.Storm ? new ParticleSystem.MinMaxCurve(-2.5f, 2.5f) : new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);
                velocity.y = weather == WorldWeather.Snow ? new ParticleSystem.MinMaxCurve(-1.2f, -0.35f) : new ParticleSystem.MinMaxCurve(-18f, -12f);
            }
        }

        private void TryLightning(float sharedTime, long window)
        {
            float interval = 13f + (window % 7) * 2.1f;
            if (sharedTime - lastLightningTime < interval) return;
            lastLightningTime = sharedTime;
            if (sun == null) return;
            // Short synchronized visual flash; no damage or gameplay effect.
            sun.intensity = Mathf.Max(sun.intensity, 2.1f);
        }

        private void CreatePrecipitation()
        {
            var go = new GameObject("LOCAL RAIN AND SNOW PARTICLES");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 12f, 0f);
            precipitation = go.AddComponent<ParticleSystem>();
            var main = precipitation.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 1800;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(12f, 20f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = precipitation.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(38f, 1f, 38f);
            var emission = precipitation.emission;
            emission.rateOverTime = 0f;
            var velocity = precipitation.velocityOverLifetime;
            velocity.enabled = true;
            velocity.y = new ParticleSystem.MinMaxCurve(-16f, -11f);
            var renderer = precipitation.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 3f;
            renderer.velocityScale = 0.05f;
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                                        Shader.Find("Particles/Standard Unlit"));
            material.name = "Weather_Precipitation_Unlit";
            renderer.sharedMaterial = material;
        }
    }
}
