using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.World
{
    public enum WorldTimePhase : byte { Dawn = 0, Day = 1, Dusk = 2, Night = 3 }

    /// <summary>Server-authoritative shared world clock and lighting cycle.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkWorldTimeController : NetworkBehaviour
    {
        [SerializeField] private Light sun;
        [SerializeField, Min(120f)] private float fullDaySeconds = 1800f;
        [SerializeField, Range(0f, 1f)] private float startingTime = 0.28f;
        [SerializeField] private Gradient sunColor;
        [SerializeField] private AnimationCurve sunIntensity = AnimationCurve.EaseInOut(0f, 0.02f, 1f, 1f);
        [SerializeField, Range(0f, 1f)] private float nightAmbient = 0.035f;
        [SerializeField, Range(0f, 1f)] private float dayAmbient = 0.55f;

        private readonly NetworkVariable<float> normalizedTime = new NetworkVariable<float>(
            0.28f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public float NormalizedTime => normalizedizedTimeSafe;
        private float normalizedizedTimeSafe => normalizedTime.Value;
        public WorldTimePhase Phase
        {
            get
            {
                float t = normalizedTime.Value;
                if (t < 0.22f) return WorldTimePhase.Night;
                if (t < 0.30f) return WorldTimePhase.Dawn;
                if (t < 0.72f) return WorldTimePhase.Day;
                if (t < 0.80f) return WorldTimePhase.Dusk;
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

        public override void OnNetworkSpawn()
        {
            if (IsServer) normalizedTime.Value = startingTime;
            normalizedTime.OnValueChanged += OnTimeChanged;
            ApplyLighting();
        }

        public override void OnNetworkDespawn()
        {
            normalizedTime.OnValueChanged -= OnTimeChanged;
        }

        private void Update()
        {
            if (IsServer && IsSpawned)
            {
                normalizedTime.Value = Mathf.Repeat(normalizedTime.Value + Time.deltaTime / fullDaySeconds, 1f);
            }
            ApplyLighting();
        }

        private void OnTimeChanged(float previous, float current) => ApplyLighting();

        private void ApplyLighting()
        {
            if (sun == null) return;
            float t = normalizedTime.Value;
            float daylight = Mathf.Clamp01((Mathf.Sin((t - 0.25f) * Mathf.PI * 2f) + 0.12f) / 0.72f);
            sun.transform.rotation = Quaternion.Euler((t * 360f) - 90f, 32f, 0f);
            sun.intensity = Mathf.Lerp(0.015f, 1.2f, daylight) * Mathf.Max(0.02f, sunIntensity.Evaluate(t));
            sun.color = sunColor.Evaluate(t);
            RenderSettings.ambientIntensity = Mathf.Lerp(nightAmbient, dayAmbient, daylight);
            RenderSettings.fogColor = Color.Lerp(new Color(0.018f, 0.028f, 0.065f), new Color(0.56f, 0.59f, 0.58f), daylight);
        }
    }
}
