using UnityEngine;
using UnityEngine.EventSystems;
using Unity.Netcode;
using NezlamnyiRubizh.Vehicles;

namespace NezlamnyiRubizh.Player
{
    public enum VehicleTouchAction : byte
    {
        Accelerate, Reverse, SteerLeft, SteerRight, Brake, Handbrake, Horn, EnterOrExit
    }

    /// <summary>Hold controls for driving and tap controls for horn/enter/exit.</summary>
    public sealed class VehicleTouchButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private VehicleTouchAction action;
        private VehicleInputBridge bridge;
        private bool held;
        private int activePointerId = int.MinValue;

        private void ResolveBridge()
        {
            if (bridge != null && bridge.IsLocalDriver) return;
            VehicleInputBridge[] all = FindObjectsByType<VehicleInputBridge>(FindObjectsSortMode.None);
            bridge = null;
            foreach (VehicleInputBridge candidate in all)
                if (candidate != null && candidate.IsLocalDriver) { bridge = candidate; break; }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (held) return;
            ResolveBridge();
            if (bridge == null) return;
            held = true;
            activePointerId = eventData.pointerId;
            switch (action)
            {
                case VehicleTouchAction.Accelerate: bridge.SetDrive(1f); break;
                case VehicleTouchAction.Reverse: bridge.SetDrive(-1f); break;
                case VehicleTouchAction.SteerLeft: bridge.SetSteer(-1f); break;
                case VehicleTouchAction.SteerRight: bridge.SetSteer(1f); break;
                case VehicleTouchAction.Brake: bridge.SetBrake(1f); break;
                case VehicleTouchAction.Handbrake: bridge.SetHandbrake(true); break;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!held || (eventData != null && eventData.pointerId != activePointerId)) return;
            ReleaseHeldInput();
        }

        private void ReleaseHeldInput()
        {
            if (!held) return;
            held = false;
            activePointerId = int.MinValue;
            if (bridge == null) return;
            switch (action)
            {
                case VehicleTouchAction.Accelerate:
                case VehicleTouchAction.Reverse: bridge.SetDrive(0f); break;
                case VehicleTouchAction.SteerLeft:
                case VehicleTouchAction.SteerRight: bridge.SetSteer(0f); break;
                case VehicleTouchAction.Brake: bridge.SetBrake(0f); break;
                case VehicleTouchAction.Handbrake: bridge.SetHandbrake(false); break;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ReleaseHeldInput();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ReleaseHeldInput();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (action == VehicleTouchAction.Horn)
            {
                ResolveBridge();
                bridge?.Honk();
            }
            else if (action == VehicleTouchAction.EnterOrExit)
            {
                ResolveBridge();
                if (bridge != null && bridge.IsLocalDriver) bridge.ExitVehicle();
                else
                {
                    NetworkObject localPlayer = NetworkManager.Singleton != null &&
                        NetworkManager.Singleton.LocalClient != null
                            ? NetworkManager.Singleton.LocalClient.PlayerObject : null;
                    if (localPlayer == null) return;
                    NetworkVehicleController[] vehicles =
                        FindObjectsByType<NetworkVehicleController>(FindObjectsSortMode.None);
                    NetworkVehicleController nearest = null;
                    float best = 4.5f;
                    foreach (NetworkVehicleController vehicle in vehicles)
                    {
                        if (vehicle == null || !vehicle.IsSpawned || vehicle.IsOccupied) continue;
                        float distance = Vector3.Distance(localPlayer.transform.position, vehicle.transform.position);
                        if (distance < best) { best = distance; nearest = vehicle; }
                    }
                    nearest?.RequestEnter();
                }
            }
        }

        private void OnDisable()
        {
            ReleaseHeldInput();
        }
    }
}
