using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Vehicles
{
    /// <summary>
    /// Server-authoritative vehicle durability. Weapon hits reduce replicated health;
    /// a wreck loses drive power and presents smoke/fire locally on every client.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(VehicleDriveController))]
    public sealed class NetworkVehicleHealth : NetworkBehaviour
    {
        [SerializeField, Min(100f)] private float maximumHealth = 1200f;
        [SerializeField, Min(0.1f)] private float wreckSmokeLifetime = 0f;

        private readonly NetworkVariable<float> health = new NetworkVariable<float>(1200f,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> destroyed = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Rigidbody body;
        private VehicleDriveController drive;
        private ParticleSystem wreckEffect;
        private bool effectCreated;

        public float CurrentHealth => health.Value;
        public float MaximumHealth => maximumHealth;
        public bool IsDestroyed => destroyed.Value;

        public override void OnNetworkSpawn()
        {
            body = GetComponent<Rigidbody>();
            drive = GetComponent<VehicleDriveController>();
            health.OnValueChanged += OnHealthChanged;
            destroyed.OnValueChanged += OnDestroyedChanged;
            if (IsServer)
            {
                health.Value = maximumHealth;
                destroyed.Value = false;
            }
            ApplyWreckState(destroyed.Value);
        }

        public override void OnNetworkDespawn()
        {
            health.OnValueChanged -= OnHealthChanged;
            destroyed.OnValueChanged -= OnDestroyedChanged;
            if (wreckEffect != null)
            {
                Destroy(wreckEffect.gameObject);
                wreckEffect = null;
            }
            effectCreated = false;
        }

        public void ApplyServerDamage(float amount)
        {
            if (!IsServer || destroyed.Value || amount <= 0f ||
                float.IsNaN(amount) || float.IsInfinity(amount))
                return;

            health.Value = Mathf.Max(0f, health.Value - amount);
            if (health.Value <= 0f)
                SetDestroyed(true);
        }

        /// <summary>Server-only repair hook for a future field-repair interaction.</summary>
        public void ServerRepair(float amount)
        {
            if (!IsServer || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount))
                return;

            health.Value = Mathf.Min(maximumHealth, health.Value + amount);
            if (destroyed.Value && health.Value > 0f)
                SetDestroyed(false);
        }

        private void SetDestroyed(bool value)
        {
            if (!IsServer || destroyed.Value == value) return;
            destroyed.Value = value;
            if (value) health.Value = 0f;
            else if (health.Value <= 0f) health.Value = Mathf.Max(1f, maximumHealth * 0.25f);
            ApplyWreckState(value);
        }

        private void OnHealthChanged(float previous, float current)
        {
            // Hook point for vehicle health bars and hit feedback.
        }

        private void OnDestroyedChanged(bool previous, bool current) =>
            ApplyWreckState(current);

        private void ApplyWreckState(bool wrecked)
        {
            if (drive != null) drive.SetSimulationEnabled(!wrecked);
            if (body != null && wrecked)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            if (wrecked) EnsureWreckEffect();
            else if (wreckEffect != null) wreckEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void EnsureWreckEffect()
        {
            // A repaired vehicle may be destroyed again. Reuse its existing
            // particle system and restart emission instead of leaving a silent wreck.
            if (effectCreated)
            {
                if (wreckEffect != null && !wreckEffect.isPlaying)
                    wreckEffect.Play(true);
                return;
            }
            effectCreated = true;

            var effectObject = new GameObject("VEHICLE_WRECK_SMOKE");
            effectObject.transform.SetParent(transform, false);
            effectObject.transform.localPosition = Vector3.up * 1.35f;
            wreckEffect = effectObject.AddComponent<ParticleSystem>();

            var main = wreckEffect.main;
            main.loop = wreckSmokeLifetime <= 0f;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
            main.startColor = new Color(0.18f, 0.17f, 0.15f, 0.72f);
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = wreckEffect.emission;
            emission.rateOverTime = 14f;
            var shape = wreckEffect.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.28f;

            var renderer = wreckEffect.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.minParticleSize = 0.02f;
            renderer.maxParticleSize = 0.22f;
            wreckEffect.Play();
        }
    }
}
