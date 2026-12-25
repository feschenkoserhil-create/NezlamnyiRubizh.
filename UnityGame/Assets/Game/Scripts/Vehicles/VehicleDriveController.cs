using UnityEngine;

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

        public float SpeedKph => body != null ? body.linearVelocity.magnitude * 3.6f : 0f;
        public float SignedSpeedKph => body != null
            ? Vector3.Dot(body.linearVelocity, transform.forward) * 3.6f : 0f;
        public WheelCollider[] FrontWheels => frontWheels;
        public WheelCollider[] RearWheels => rearWheels;
        public Transform[] WheelMeshes => wheelMeshes;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (frontWheels == null) frontWheels = System.Array.Empty<WheelCollider>();
            if (rearWheels == null) rearWheels = System.Array.Empty<WheelCollider>();
            if (wheelMeshes == null) wheelMeshes = System.Array.Empty<Transform>();
            body.centerOfMass += Vector3.down * 0.35f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            ConfigureWheelFriction(frontWheels);
            ConfigureWheelFriction(rearWheels);
            int visualCount = wheelMeshes != null ? wheelMeshes.Length : 0;
            wheelMeshRotationOffsets = new Quaternion[visualCount];
            for (int i = 0; i < visualCount; i++)
                wheelMeshRotationOffsets[i] = wheelMeshes[i] != null
                    ? Quaternion.Inverse(transform.rotation) * wheelMeshes[i].rotation
                    : Quaternion.identity;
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
            float speedFactor = Mathf.InverseLerp(maxSpeedKph, 0f, SpeedKph);
            float torque = throttle * motorTorque * Mathf.Clamp01(speedFactor);
            float speedSteering = Mathf.Lerp(1f, highSpeedSteeringFactor,
                Mathf.Clamp01(SpeedKph / steeringSpeedReferenceKph));
            float steerAngle = steering * maxSteerAngle * speedSteering;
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
            ApplyAntiRoll(frontWheels, frontAntiRoll);
            ApplyAntiRoll(rearWheels, rearAntiRoll);
            if (body != null && aerodynamicDownforce > 0f)
                body.AddForce(-transform.up * SpeedKph * aerodynamicDownforce, ForceMode.Force);
            UpdateWheelVisuals();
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
            if (wheelMeshes == null) return;
            int count = Mathf.Min(wheelMeshes.Length, frontWheels.Length + rearWheels.Length);
            for (int i = 0; i < count; i++)
            {
                WheelCollider wheel = i < frontWheels.Length ? frontWheels[i] : rearWheels[i - frontWheels.Length];
                Transform visual = wheelMeshes[i];
                if (wheel != null && visual != null)
                {
                    wheel.GetWorldPose(out Vector3 pos, out Quaternion rot);
                    Quaternion visualRotation = wheelMeshRotationOffsets != null &&
                        i < wheelMeshRotationOffsets.Length
                        ? rot * wheelMeshRotationOffsets[i] : rot;
                    visual.SetPositionAndRotation(pos, visualRotation);
                }
            }
        }
    }
}
