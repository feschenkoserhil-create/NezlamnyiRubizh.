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
            float steerAngle = steering * maxSteerAngle;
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
            UpdateWheelVisuals();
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
