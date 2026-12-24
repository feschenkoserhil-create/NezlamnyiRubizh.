using UnityEngine;

namespace NezlamnyiRubizh.Vehicles
{
    /// <summary>Low-speed assisted balance for the networked motorcycle/sidecar rig.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class MotorcycleUprightStabilizer : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float uprightStrength = 9f;
        [SerializeField, Min(0f)] private float angularDamping = 2.4f;
        [SerializeField, Min(0f)] private float maximumCorrection = 18f;
        private Rigidbody body;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        private void FixedUpdate()
        {
            if (body == null) return;
            Vector3 correctionAxis = Vector3.Cross(transform.up, Vector3.up);
            Vector3 correction = correctionAxis * uprightStrength -
                Vector3.ProjectOnPlane(body.angularVelocity, transform.forward) * angularDamping;
            body.AddTorque(Vector3.ClampMagnitude(correction, maximumCorrection), ForceMode.Acceleration);
        }
    }
}
