using System.Collections;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.World
{
    /// <summary>
    /// Local, low-volume environmental soundscape. All clients choose the same
    /// ambience from the shared day/night and weather state; no voice or gameplay
    /// audio is routed through these background loops.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldAmbienceAudio : MonoBehaviour
    {
        private NetworkWeatherController weather;
        private NetworkWorldTimeController worldTime;
        private AudioSource outdoorSource;
        private AudioSource citySource;
        private AudioSource rainSource;
        private AudioSource windSource;
        private AudioClip forestClip;
        private AudioClip nightClip;
        private AudioClip cityNightClip;
        private AudioClip rainClip;
        private AudioClip rainRoofClip;
        private AudioClip windClip;
        private Transform[] cityDistricts = System.Array.Empty<Transform>();
        private Coroutine outdoorFade;
        private Coroutine cityFade;
        private Coroutine rainFade;
        private Coroutine windFade;
        private float nextRefreshAt;

        private void Awake()
        {
            weather = FindFirstObjectByType<NetworkWeatherController>();
            worldTime = FindFirstObjectByType<NetworkWorldTimeController>();
            forestClip = Resources.Load<AudioClip>("Ambience/Forest");
            nightClip = Resources.Load<AudioClip>("Ambience/Night");
            cityNightClip = Resources.Load<AudioClip>("Ambience/CityNight");
            rainClip = Resources.Load<AudioClip>("Ambience/Rain");
            rainRoofClip = Resources.Load<AudioClip>("Ambience/RainRoof");
            windClip = Resources.Load<AudioClip>("Ambience/Wind");

            outdoorSource = CreateLoopSource("OUTDOOR_AMBIENCE");
            citySource = CreateLoopSource("CITY_NIGHT_AMBIENCE");
            rainSource = CreateLoopSource("WEATHER_RAIN_AMBIENCE");
            windSource = CreateLoopSource("WEATHER_WIND_AMBIENCE");

            var districts = new System.Collections.Generic.List<Transform>();
            foreach (Transform candidate in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (candidate.name.StartsWith("DISTRICT_"))
                    districts.Add(candidate);
            cityDistricts = districts.ToArray();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefreshAt) return;
            nextRefreshAt = Time.unscaledTime + 1f;

            WorldTimePhase phase = worldTime != null ? worldTime.Phase : WorldTimePhase.Day;
            bool night = phase == WorldTimePhase.Night;
            SetTrack(ref outdoorFade, outdoorSource, night ? nightClip : forestClip, 0.13f);

            WorldWeather current = weather != null ? weather.CurrentWeather : WorldWeather.Clear;
            bool raining = current == WorldWeather.Rain || current == WorldWeather.Storm;
            NetworkBuildingInterior interior = Camera.main != null
                ? Camera.main.GetComponentInParent<NetworkBuildingInterior>() : null;
            AudioClip rainTrack = interior != null && interior.IsInsideBuilding
                ? rainRoofClip : rainClip;
            SetTrack(ref rainFade, rainSource, raining ? rainTrack : null,
                current == WorldWeather.Storm ? 0.19f : 0.13f);

            bool windy = current == WorldWeather.Overcast || current == WorldWeather.Fog ||
                         current == WorldWeather.Storm || current == WorldWeather.Snow;
            float windVolume = current == WorldWeather.Storm ? 0.16f :
                current == WorldWeather.Snow ? 0.13f : 0.07f;
            SetTrack(ref windFade, windSource, windy ? windClip : null, windVolume);

            bool nearCity = night && IsNearCity();
            SetTrack(ref cityFade, citySource, nearCity ? cityNightClip : null, 0.075f);
        }

        private AudioSource CreateLoopSource(string sourceName)
        {
            var sourceObject = new GameObject(sourceName);
            sourceObject.transform.SetParent(transform, false);
            AudioSource source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 190;
            source.ignoreListenerPause = true;
            return source;
        }

        private void SetTrack(ref Coroutine fade, AudioSource source, AudioClip clip, float volume)
        {
            if (source == null) return;
            if (source.clip == clip)
            {
                if (clip != null && !source.isPlaying) source.Play();
                source.volume = Mathf.MoveTowards(source.volume, clip != null ? volume : 0f,
                    Time.unscaledDeltaTime * 0.35f);
                return;
            }

            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Crossfade(source, clip, volume));
        }

        private IEnumerator Crossfade(AudioSource source, AudioClip nextClip, float targetVolume)
        {
            const float fadeSeconds = 0.8f;
            float startVolume = source.volume;
            float elapsed = 0f;
            while (elapsed < fadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(startVolume, 0f, Mathf.Clamp01(elapsed / fadeSeconds));
                yield return null;
            }

            source.Stop();
            source.clip = nextClip;
            source.volume = 0f;
            if (nextClip != null) source.Play();

            if (nextClip != null)
            {
                elapsed = 0f;
                while (elapsed < fadeSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    source.volume = Mathf.Lerp(0f, targetVolume,
                        Mathf.Clamp01(elapsed / fadeSeconds));
                    yield return null;
                }
                source.volume = targetVolume;
            }
        }

        private bool IsNearCity()
        {
            Camera camera = Camera.main;
            if (camera == null || cityDistricts.Length == 0) return false;
            const float cityAmbienceRadius = 420f;
            float radiusSquared = cityAmbienceRadius * cityAmbienceRadius;
            foreach (Transform district in cityDistricts)
            {
                if (district == null) continue;
                Vector3 offset = district.position - camera.transform.position;
                if (offset.sqrMagnitude <= radiusSquared) return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            if (outdoorFade != null) StopCoroutine(outdoorFade);
            if (cityFade != null) StopCoroutine(cityFade);
            if (rainFade != null) StopCoroutine(rainFade);
            if (windFade != null) StopCoroutine(windFade);
        }
    }
}
