using UnityEngine;

namespace NezlamnyiRubizh.Vehicles
{
    public sealed class VehicleInputBridge : MonoBehaviour
    {
        [SerializeField] private VehicleDriveController vehicle;
        [SerializeField] private NetworkVehicleController networkVehicle;
        private float drive;
        private float steer;
        private float brake;
        private bool handbrake;

        private void Awake()
        {
            if (vehicle == null) vehicle = GetComponentInParent<VehicleDriveController>();
            if (networkVehicle == null) networkVehicle = GetComponentInParent<NetworkVehicleController>();
        }

        public bool IsLocalDriver => networkVehicle != null && networkVehicle.IsLocalDriver;

        public void SetDrive(float value) => drive = Mathf.Clamp(value, -1f, 1f);
        public void SetSteer(float value) => steer = Mathf.Clamp(value, -1f, 1f);
        public void SetBrake(float value) => brake = Mathf.Clamp01(value);
        public void SetHandbrake(bool value) => handbrake = value;

        public void EnterVehicle() { if (networkVehicle != null) networkVehicle.RequestEnter(); }
        public void ExitVehicle() { if (networkVehicle != null) networkVehicle.RequestExit(); }
        public void Honk() { if (networkVehicle != null) networkVehicle.RequestHorn(); }

        private void FixedUpdate()
        {
            if (networkVehicle != null && networkVehicle.IsLocalDriver)
                networkVehicle.SetLocalControls(drive, steer, brake, handbrake);
            else if (vehicle != null && networkVehicle == null)
                vehicle.SetControls(drive, steer, brake, handbrake);
        }
    }
}
