using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.World
{
    public enum WorldTimePhase : byte { Dawn = 0, Day = 1, Dusk = 2, Night = 3 }

    /// <summary>
    /// Shared world clock driven by Netcode server time. Every client derives the
    /// same lighting phase without requiring a dynamically spawned NetworkObject.
    /// </summary>
    public sealed class NetworkWorldTimeController : MonoBehaviour
    {
        [SerializeField] private Light sun;
        [SerializeField, Min(120f)] private float fullDaySeconds = 1800f;
        [SerializeField, Range(0f, 1f)] private float startingTime = 0.28f;
        [SerializeField] private Gradient sunColor;
        [SerializeField] private AnimationCurve sunIntensity = AnimationCurve.EaseInOut(0f, 0.02f, 1f, 1f);
        [SerializeField, Range(0f, 1f)] private float nightAmbient = 0.035f;
        [SerializeField, Range(0f, 1f)] private float dayAmbient = 0.55f;

        private float normalizedTime;
        public float NormalizedTime => normalizedTime;

        public WorldTimePhase Phase
        {
            get
            {
                if (normalizedTime < 0.22f) return WorldTimePhase.Night;
                if (normalizedTime < 0.30f) return WorldTimePhase.Dawn;
                if (normalizedTime < 0.72f) return WorldTimePhase.Day;
                if (normalizedTime < 0.80f) return WorldTimePhase.Dusk;
                return WorldTimePhase.Night;
            }
        }

        private void Awake()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (sunColor == null || sunColor.colorKeys == null || sunColor.colorKeys.Length == 0)
            {
                sunColor = new Gradient();
                sunColor.SetKeys(
                    new[] { new GradientColorKey(new Color(0.30f, 0.38f, 0.62f), 0f),
                            new GradientColorKey(new Color(1f, 0.58f, 0.32f), 0.25f),
                            new GradientColorKey(Color.white, 0.5f),
                            new GradientColorKey(new Color(1f, 0.45f, 0.24f), 0.75f),
                            new GradientColorKey(new Color(0.30f, 0.38f, 0.62f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            }
        }

        private void Update()
        {
            double sharedSeconds = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                ? NetworkManager.Singleton.ServerTime.Time
                : Time.timeAsDouble;
            normalizedTime = Mathf.Repeat(startingTime + (float)(sharedSeconds / fullDaySeconds), 1f);
            ApplyLighting();
        }

        private void ApplyLighting()
        {
            if (sun == null) return;
            float daylight = Mathf.Clamp01((Mathf.Sin((normalizedTime - 0.25f) * Mathf.PI * 2f) + 0.12f) / 0.72f);
            sun.transform.rotation = Quaternion.Euler((normalizedTime * 360f) - 90f, 32f, 0f);
            sun.intensity = Mathf.Lerp(0.015f, 1.2f, daylight) * Mathf.Max(0.02f, sunIntensity.Evaluate(normalizedTime));
            sun.color = sunColor.Evaluate(normalizedTime);
            RenderSettings.ambientIntensity = Mathf.Lerp(nightAmbient, dayAmbient, daylight);
            RenderSettings.fogColor = Color.Lerp(new Color(0.018f, 0.028f, 0.065f), new Color(0.56f, 0.59f, 0.58f), daylight);
        }
    }
}
