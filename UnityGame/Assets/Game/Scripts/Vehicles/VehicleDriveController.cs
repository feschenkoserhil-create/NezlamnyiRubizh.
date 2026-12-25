using UnityEngine;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.Vehicles
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleDriveController : MonoBehaviour
    {
        [Header("Powertrain")]
        [SerializeField] private float motorTorque = 1900f;
        [SerializeField] private float brakeTorque = 3200f;
        [SerializeField] private float maxSteerAngle = 30f;
        [SerializeField] private float maxSpeedKph = 145f;
        [SerializeField] private float steeringResponse = 5f;
        [Header("Wheel colliders")]
        [SerializeField] private WheelCollider[] frontWheels;
        [SerializeField] private WheelCollider[] rearWheels;
        [Header("Wheel visuals")]
        [SerializeField] private Transform[] wheelMeshes;
        [SerializeField] private bool allWheelDrive = true;
        [Header("Tracked vehicle drive")]
        [SerializeField] private bool differentialTrackDrive;
        [SerializeField] private WheelCollider[] leftTrackWheels;
        [SerializeField] private WheelCollider[] rightTrackWheels;
        [Header("Vehicle lighting")]
        [SerializeField] private Renderer[] brakeLightRenderers;
        [SerializeField] private Renderer[] reverseLightRenderers;
        [SerializeField] private Renderer[] headlightRenderers;
        [SerializeField] private Light[] headlampLights;
        [SerializeField] private Color headlightOffColor = new Color(0.12f, 0.12f, 0.10f);
        [SerializeField] private Color headlightOnColor = new Color(0.92f, 0.88f, 0.72f);
        [SerializeField, Min(0f)] private float headlightEmission = 1.8f;
        [SerializeField] private Color brakeOffColor = new Color(0.12f, 0.012f, 0.008f);
        [SerializeField] private Color brakeOnColor = new Color(1f, 0.025f, 0.008f);
        [SerializeField] private Color reverseOffColor = new Color(0.16f, 0.16f, 0.15f);
        [SerializeField] private Color reverseOnColor = new Color(0.88f, 0.9f, 0.82f);
        [SerializeField, Min(0f)] private float brakeEmission = 2.2f;
        [SerializeField, Min(0f)] private float reverseEmission = 1.1f;
        [Header("Handling and suspension")]
        [SerializeField, Min(0f)] private float frontAntiRoll = 6200f;
        [SerializeField, Min(0f)] private float rearAntiRoll = 4800f;
        [SerializeField, Min(0f)] private float aerodynamicDownforce = 32f;
        [SerializeField, Range(0.15f, 1f)] private float highSpeedSteeringFactor = 0.48f;
        [SerializeField, Min(1f)] private float steeringSpeedReferenceKph = 110f;

        private Rigidbody body;
        private Quaternion[] wheelMeshRotationOffsets;
        private float throttle;
        private float steering;
        private float brake;
        private bool handbrake;
        private MaterialPropertyBlock brakeBlock;
        private MaterialPropertyBlock reverseBlock;
        private MaterialPropertyBlock headlightBlock;
        private NetworkWorldTimeController worldTime;
        private bool simulationEnabled = true;
        private bool hasReplicatedLampState;
        private bool replicatedBrakeLamp;
        private bool replicatedReverseLamp;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public float SpeedKph => body != null ? body.linearVelocity.magnitude * 3.6f : 0f;
        public float SignedSpeedKph => body != null
            ? Vector3.Dot(body.linearVelocity, transform.forward) * 3.6f : 0f;
        public WheelCollider[] FrontWheels => frontWheels;
        public WheelCollider[] RearWheels => rearWheels;
        public WheelCollider[] LeftTrackWheels => leftTrackWheels;
        public WheelCollider[] RightTrackWheels => rightTrackWheels;
        public Transform[] WheelMeshes => wheelMeshes;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            brakeBlock = new MaterialPropertyBlock();
            reverseBlock = new MaterialPropertyBlock();
            headlightBlock = new MaterialPropertyBlock();
            worldTime = FindObjectOfType<NetworkWorldTimeController>();
            DiscoverVehicleLights();
            if (frontWheels == null) frontWheels = System.Array.Empty<WheelCollider>();
            if (rearWheels == null) rearWheels = System.Array.Empty<WheelCollider>();
            if (wheelMeshes == null) wheelMeshes = System.Array.Empty<Transform>();
            body.centerOfMass += Vector3.down * 0.35f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            ConfigureWheelFriction(frontWheels);
            ConfigureWheelFriction(rearWheels);
            // Tracked vehicles use dedicated left/right WheelCollider banks rather
            // than the road-wheel arrays; configure their grip and suspension too.
            ConfigureWheelFriction(leftTrackWheels);
            ConfigureWheelFriction(rightTrackWheels);
            int visualCount = wheelMeshes != null ? wheelMeshes.Length : 0;
            wheelMeshRotationOffsets = new Quaternion[visualCount];
            for (int i = 0; i < visualCount; i++)
                wheelMeshRotationOffsets[i] = wheelMeshes[i] != null
                    ? Quaternion.Inverse(transform.rotation) * wheelMeshes[i].rotation
                    : Quaternion.identity;
        }

        public void SetSimulationEnabled(bool enabled) => simulationEnabled = enabled;

        /// <summary>Applies server-replicated brake/reverse lamps on non-simulating clients.</summary>
        public void SetReplicatedLampState(bool braking, bool reversing)
        {
            replicatedBrakeLamp = braking;
            replicatedReverseLamp = reversing;
            hasReplicatedLampState = true;
        }

        public void SetControls(float drive, float turn, float braking, bool parkingBrake)
        {
            throttle = Mathf.Clamp(drive, -1f, 1f);
            steering = Mathf.Clamp(turn, -1f, 1f);
            brake = Mathf.Clamp01(braking);
            handbrake = parkingBrake;
        }

        private void FixedUpdate()
        {
            if (!simulationEnabled)
            {
                UpdateVehicleLights();
                return;
            }

            float speedFactor = Mathf.InverseLerp(maxSpeedKph, 0f, SpeedKph);
            float torque = throttle * motorTorque * Mathf.Clamp01(speedFactor);
            float speedSteering = Mathf.Lerp(1f, highSpeedSteeringFactor,
                Mathf.Clamp01(SpeedKph / steeringSpeedReferenceKph));
            float steerAngle = steering * maxSteerAngle * speedSteering;
            if (differentialTrackDrive)
            {
                // Tracked vehicles steer by varying left/right track speed rather than
                // turning front wheels. The network controller still supplies the same
                // normalized throttle/steering values used by the mobile driving HUD.
                // Distribute engine torque across each track bank. Applying the
                // full side torque to every road wheel multiplies total engine output
                // by the number of colliders and makes tracked vehicles uncontrollable.
                ApplyTrackTorque(leftTrackWheels, torque * (1f - steering), brake);
                ApplyTrackTorque(rightTrackWheels, torque * (1f + steering), brake);
            }
            else
            {
                foreach (WheelCollider wheel in frontWheels)
                {
                    if (wheel == null) continue;
                    wheel.steerAngle = Mathf.Lerp(wheel.steerAngle, steerAngle, steeringResponse * Time.fixedDeltaTime);
                    wheel.brakeTorque = brake * brakeTorque;
                }
                foreach (WheelCollider wheel in rearWheels)
                {
                    if (wheel == null) continue;
                    wheel.brakeTorque = Mathf.Max(brake, handbrake ? 1f : 0f) * brakeTorque;
                    wheel.motorTorque = torque;
                }
                if (allWheelDrive)
                    foreach (WheelCollider wheel in frontWheels)
                        if (wheel != null) wheel.motorTorque = torque;
            }
            ApplyAntiRoll(frontWheels, frontAntiRoll);
            ApplyAntiRoll(rearWheels, rearAntiRoll);
            if (body != null && aerodynamicDownforce > 0f)
                body.AddForce(-transform.up * SpeedKph * aerodynamicDownforce, ForceMode.Force);
            UpdateWheelVisuals();
            UpdateVehicleLights();
        }

        private void ApplyTrackTorque(WheelCollider[] trackWheels, float trackTorque, float braking)
        {
            if (trackWheels == null) return;
            int activeWheels = 0;
            foreach (WheelCollider wheel in trackWheels)
                if (wheel != null) activeWheels++;
            if (activeWheels == 0) return;

            float appliedBrake = Mathf.Max(braking, handbrake ? 1f : 0f) * brakeTorque;
            float torquePerWheel = trackTorque / activeWheels;
            foreach (WheelCollider wheel in trackWheels)
            {
                if (wheel == null) continue;
                wheel.steerAngle = 0f;
                wheel.motorTorque = torquePerWheel;
                wheel.brakeTorque = appliedBrake;
            }
        }

        private void DiscoverVehicleLights()
        {
            // Imported vehicle prefabs use varied naming conventions. Auto-bind only
            // renderers explicitly named as brake/stop or reverse lamps; never tint bodywork.
            Renderer[] all = GetComponentsInChildren<Renderer>(true);
            var brakes = new System.Collections.Generic.List<Renderer>();
            var reverses = new System.Collections.Generic.List<Renderer>();
            var headlights = new System.Collections.Generic.List<Renderer>();
            var lamps = new System.Collections.Generic.List<Light>();
            Light[] allLights = GetComponentsInChildren<Light>(true);
            foreach (Light lamp in allLights)
            {
                if (lamp == null) continue;
                string lightName = lamp.name.ToLowerInvariant();
                if (lightName.Contains("headlight") || lightName.Contains("head_light") ||
                    lightName.Contains("headlamp") || lightName.Contains("front_light"))
                    lamps.Add(lamp);
            }
            foreach (Renderer renderer in all)
            {
                if (renderer == null) continue;
                string n = renderer.name.ToLowerInvariant();
                if (n.Contains("brakelight") || n.Contains("brake_light") ||
                    n.Contains("stoplight") || n.Contains("stop_light"))
                    brakes.Add(renderer);
                else if (n.Contains("reverselight") || n.Contains("reverse_light") ||
                    n.Contains("backup_light"))
                    reverses.Add(renderer);
                else if (n.Contains("headlight") || n.Contains("head_light") ||
                    n.Contains("frontlight") || n.Contains("front_light"))
                    headlights.Add(renderer);
            }
            if (brakeLightRenderers == null || brakeLightRenderers.Length == 0)
                brakeLightRenderers = brakes.ToArray();
            if (reverseLightRenderers == null || reverseLightRenderers.Length == 0)
                reverseLightRenderers = reverses.ToArray();
            if (headlightRenderers == null || headlightRenderers.Length == 0)
                headlightRenderers = headlights.ToArray();
            if (headlampLights == null || headlampLights.Length == 0)
                headlampLights = lamps.ToArray();
        }

        private void UpdateVehicleLights()
        {
            bool braking = !simulationEnabled && hasReplicatedLampState
                ? replicatedBrakeLamp : brake > 0.05f || handbrake;
            bool reversing = !simulationEnabled && hasReplicatedLampState
                ? replicatedReverseLamp : SignedSpeedKph < -1.5f && throttle < -0.05f;
            ApplyLampState(brakeLightRenderers, brakeBlock, braking ? brakeOnColor : brakeOffColor,
                braking ? brakeEmission : 0f);
            ApplyLampState(reverseLightRenderers, reverseBlock, reversing ? reverseOnColor : reverseOffColor,
                reversing ? reverseEmission : 0f);

            // Every client derives this from the same replicated world clock, so
            // headlamps switch together at dawn/dusk/night without extra network traffic.
            if (worldTime == null) worldTime = FindObjectOfType<NetworkWorldTimeController>();
            bool lowLight = worldTime != null &&
                (worldTime.Phase == WorldTimePhase.Night ||
                 worldTime.Phase == WorldTimePhase.Dawn ||
                 worldTime.Phase == WorldTimePhase.Dusk);
            ApplyLampState(headlightRenderers, headlightBlock,
                lowLight ? headlightOnColor : headlightOffColor,
                lowLight ? headlightEmission : 0f);
            if (headlampLights != null)
                foreach (Light lamp in headlampLights)
                    if (lamp != null && lamp.enabled != lowLight) lamp.enabled = lowLight;
        }

        private static void ApplyLampState(Renderer[] renderers, MaterialPropertyBlock block,
            Color color, float emission)
        {
            if (renderers == null || block == null) return;
            Color emitted = color * emission;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(block);
                block.SetColor(BaseColorId, color);
                block.SetColor(ColorId, color);
                block.SetColor(EmissionColorId, emitted);
                renderer.SetPropertyBlock(block);
            }
        }

        private void ConfigureWheelFriction(WheelCollider[] wheels)
        {
            foreach (WheelCollider wheel in wheels)
            {
                if (wheel == null) continue;
                WheelFrictionCurve forward = wheel.forwardFriction;
                forward.extremumSlip = 0.38f;
                forward.extremumValue = 1f;
                forward.asymptoteSlip = 0.78f;
                forward.asymptoteValue = 0.72f;
                forward.stiffness = 1.15f;
                wheel.forwardFriction = forward;

                WheelFrictionCurve sideways = wheel.sidewaysFriction;
                sideways.extremumSlip = 0.24f;
                sideways.extremumValue = 1f;
                sideways.asymptoteSlip = 0.52f;
                sideways.asymptoteValue = 0.78f;
                sideways.stiffness = 1.25f;
                wheel.sidewaysFriction = sideways;

                JointSpring suspension = wheel.suspensionSpring;
                suspension.spring = Mathf.Max(suspension.spring, 28000f);
                suspension.damper = Mathf.Max(suspension.damper, 3800f);
                wheel.suspensionSpring = suspension;
            }
        }

        private void ApplyAntiRoll(WheelCollider[] axle, float antiRoll)
        {
            if (body == null || axle == null || axle.Length < 2 || antiRoll <= 0f) return;
            WheelCollider left = axle[0];
            WheelCollider right = axle[1];
            if (left == null || right == null) return;

            bool leftGrounded = left.GetGroundHit(out WheelHit leftHit);
            bool rightGrounded = right.GetGroundHit(out WheelHit rightHit);
            float leftTravel = leftGrounded
                ? (-left.transform.InverseTransformPoint(leftHit.point).y - left.radius) /
                    Mathf.Max(0.01f, left.suspensionDistance) : 1f;
            float rightTravel = rightGrounded
                ? (-right.transform.InverseTransformPoint(rightHit.point).y - right.radius) /
                    Mathf.Max(0.01f, right.suspensionDistance) : 1f;
            float force = (leftTravel - rightTravel) * antiRoll;
            if (leftGrounded)
                body.AddForceAtPosition(left.transform.up * -force, left.transform.position, ForceMode.Force);
            if (rightGrounded)
                body.AddForceAtPosition(right.transform.up * force, right.transform.position, ForceMode.Force);
        }

        private void UpdateWheelVisuals()
        {
            if (wheelMeshes == null || wheelMeshes.Length == 0) return;

            if (differentialTrackDrive)
            {
                // Tracked prefabs store left and right road wheels in separate
                // WheelCollider arrays. Their visual order is left bank first,
                // followed by right bank, matching TrackedVehicleWorldBuilder.
                int leftCount = leftTrackWheels != null ? leftTrackWheels.Length : 0;
                int rightCount = rightTrackWheels != null ? rightTrackWheels.Length : 0;
                int leftVisualCount = Mathf.Min(leftCount, wheelMeshes.Length);
                for (int i = 0; i < leftVisualCount; i++)
                    ApplyWheelVisual(leftTrackWheels[i], wheelMeshes[i], i);

                int rightVisualStart = leftCount;
                int rightVisualCount = Mathf.Min(rightCount,
                    Mathf.Max(0, wheelMeshes.Length - rightVisualStart));
                for (int i = 0; i < rightVisualCount; i++)
                    ApplyWheelVisual(rightTrackWheels[i],
                        wheelMeshes[rightVisualStart + i], rightVisualStart + i);
                return;
            }

            int count = Mathf.Min(wheelMeshes.Length, frontWheels.Length + rearWheels.Length);
            for (int i = 0; i < count; i++)
            {
                WheelCollider wheel = i < frontWheels.Length
                    ? frontWheels[i] : rearWheels[i - frontWheels.Length];
                ApplyWheelVisual(wheel, wheelMeshes[i], i);
            }
        }

        private void ApplyWheelVisual(WheelCollider wheel, Transform visual, int visualIndex)
        {
            if (wheel == null || visual == null) return;
            wheel.GetWorldPose(out Vector3 position, out Quaternion rotation);
            Quaternion visualRotation = wheelMeshRotationOffsets != null &&
                visualIndex < wheelMeshRotationOffsets.Length
                ? rotation * wheelMeshRotationOffsets[visualIndex] : rotation;
            visual.SetPositionAndRotation(position, visualRotation);
        }
    }
}
