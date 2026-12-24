using UnityEngine;

namespace NezlamnyiRubizh.Vehicles
{
    public sealed class VehicleInputBridge : MonoBehaviour
    {
        [SerializeField] private VehicleDriveController vehicle;
        private float drive;
        private float steer;
        private float brake;
        private bool handbrake;

        private void Awake()
        {
            if (vehicle == null) vehicle = GetComponentInParent<VehicleDriveController>();
        }

        public void SetDrive(float value) => drive = Mathf.Clamp(value, -1f, 1f);
        public void SetSteer(float value) => steer = Mathf.Clamp(value, -1f, 1f);
        public void SetBrake(float value) => brake = Mathf.Clamp01(value);
        public void SetHandbrake(bool value) => handbrake = value;

        private void FixedUpdate()
        {
            if (vehicle != null) vehicle.SetControls(drive, steer, brake, handbrake);
        }
    }
}
