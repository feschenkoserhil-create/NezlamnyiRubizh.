using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.World
{
    public enum WorldTimePhase : byte { Dawn = 0, Day = 1, Dusk = 2, Night = 3 }

    /// <summary>
    /// Shared day/night clock. Clients derive identical sun, moon and star visibility
    /// from server time; all sky effects are local presentation objects.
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
        [SerializeField, Range(0f, 0.5f)] private float moonIntensity = 0.18f;
        [SerializeField, Min(100f)] private float starSphereRadius = 850f;
        [SerializeField, Range(100, 1600)] private int starCount = 620;

        private float normalizedTime;
        private Light moon;
        private ParticleSystem stars;
        private ParticleSystemRenderer starRenderer;
        private Material starMaterial;
        private Camera activeCamera;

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

            CreateMoon();
            CreateStarField();
        }

        private void Update()
        {
            double sharedSeconds = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                ? NetworkManager.Singleton.ServerTime.Time
                : Time.timeAsDouble;
            normalizedTime = Mathf.Repeat(startingTime + (float)(sharedSeconds / fullDaySeconds), 1f);
            ApplyLighting();
            FollowCamera();
        }

        private void ApplyLighting()
        {
            if (sun == null) return;
            float daylight = Mathf.Clamp01((Mathf.Sin((normalizedTime - 0.25f) * Mathf.PI * 2f) + 0.12f) / 0.72f);
            float darkness = 1f - daylight;

            sun.transform.rotation = Quaternion.Euler((normalizedTime * 360f) - 90f, 32f, 0f);
            sun.intensity = Mathf.Lerp(0.015f, 1.2f, daylight) *
                Mathf.Max(0.02f, sunIntensity.Evaluate(normalizedTime));
            sun.color = sunColor.Evaluate(normalizedTime);

            if (moon != null)
            {
                moon.transform.rotation = Quaternion.Euler(
                    sun.transform.eulerAngles.x + 180f, sun.transform.eulerAngles.y + 180f, 0f);
                moon.intensity = moonIntensity * darkness;
                moon.enabled = darkness > 0.08f;
            }

            RenderSettings.ambientIntensity = Mathf.Lerp(nightAmbient, dayAmbient, daylight);
            RenderSettings.ambientSkyColor = Color.Lerp(
                new Color(0.025f, 0.035f, 0.085f), new Color(0.42f, 0.48f, 0.56f), daylight);
            RenderSettings.ambientEquatorColor = Color.Lerp(
                new Color(0.018f, 0.024f, 0.045f), new Color(0.30f, 0.32f, 0.27f), daylight);
            RenderSettings.ambientGroundColor = Color.Lerp(
                new Color(0.008f, 0.012f, 0.025f), new Color(0.12f, 0.13f, 0.11f), daylight);
            RenderSettings.fogColor = Color.Lerp(
                new Color(0.018f, 0.028f, 0.065f), new Color(0.56f, 0.59f, 0.58f), daylight);

            if (starRenderer != null && starMaterial != null)
            {
                float visibility = Mathf.SmoothStep(0.08f, 0.82f, darkness);
                Color starTint = Color.white;
                starTint.a = visibility;
                if (starMaterial.HasProperty("_BaseColor")) starMaterial.SetColor("_BaseColor", starTint);
                if (starMaterial.HasProperty("_Color")) starMaterial.SetColor("_Color", starTint);
                starRenderer.enabled = visibility > 0.015f;
            }
        }

        private void CreateMoon()
        {
            var moonObject = new GameObject("WORLD MOONLIGHT");
            moonObject.transform.SetParent(transform, false);
            moon = moonObject.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.42f, 0.52f, 0.78f);
            moon.intensity = 0f;
            moon.shadows = LightShadows.None;
            moon.renderMode = LightRenderMode.Auto;
        }

        private void CreateStarField()
        {
            var root = new GameObject("WORLD NIGHT SKY STARS");
            root.transform.SetParent(transform, false);
            stars = root.AddComponent<ParticleSystem>();

            var main = stars.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = starCount + 8;
            main.startLifetime = 100000f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = 0f;

            var shape = stars.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = starSphereRadius;
            shape.radiusThickness = 0.015f;

            var emission = stars.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)starCount) });

            starRenderer = stars.GetComponent<ParticleSystemRenderer>();
            starRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            starRenderer.alignment = ParticleSystemRenderSpace.View;
            starRenderer.sortingOrder = -100;

            Shader shader = Shader.Find("Particles/Standard Unlit") ??
                            Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null)
            {
                starMaterial = new Material(shader) { name = "Night_Sky_Stars_Unlit" };
                starMaterial.renderQueue = 3000;
                if (starMaterial.HasProperty("_Color"))
                    starMaterial.SetColor("_Color", new Color(1f, 1f, 1f, 0f));
                if (starMaterial.HasProperty("_BaseColor"))
                    starMaterial.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
                starRenderer.sharedMaterial = starMaterial;
            }

            stars.Play();
        }

        private void FollowCamera()
        {
            if (activeCamera == null || !activeCamera.isActiveAndEnabled)
                activeCamera = Camera.main;
            if (activeCamera == null) return;

            if (stars != null)
            {
                stars.transform.position = activeCamera.transform.position;
                stars.transform.rotation = Quaternion.Euler(0f, normalizedTime * 360f, 0f);
            }
        }
    }
}
