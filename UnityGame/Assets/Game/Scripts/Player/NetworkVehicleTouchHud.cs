using UnityEngine;
using Unity.Netcode;
using UnityEngine.UI;
using NezlamnyiRubizh.Vehicles;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Shows the matching touch panel only near or inside a drivable vehicle.</summary>
    public sealed class NetworkVehicleTouchHud : MonoBehaviour
    {
        [SerializeField] private CanvasGroup controls;
        [SerializeField] private CanvasGroup helicopterControls;
        [SerializeField, Min(1f)] private float enterDistance = 4.5f;
        private float nextCheck;

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.2f;
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.LocalClient != null
                ? manager.LocalClient.PlayerObject : null;
            bool showVehicle = false;
            bool showHelicopter = false;

            foreach (NetworkVehicleController vehicle in
                FindObjectsByType<NetworkVehicleController>(FindObjectsSortMode.None))
            {
                if (vehicle == null || !vehicle.IsSpawned) continue;
                if (vehicle.IsLocalDriver) { showVehicle = true; break; }
                if (player != null && !vehicle.IsOccupied &&
                    Vector3.Distance(player.transform.position, vehicle.transform.position) <= enterDistance)
                    showVehicle = true;
            }

            foreach (NetworkHelicopterController helicopter in
                FindObjectsByType<NetworkHelicopterController>(FindObjectsSortMode.None))
            {
                if (helicopter == null || !helicopter.IsSpawned) continue;
                if (helicopter.IsLocalPilot) { showHelicopter = true; break; }
                if (player != null && !helicopter.IsOccupied &&
                    Vector3.Distance(player.transform.position, helicopter.transform.position) <= enterDistance)
                    showHelicopter = true;
            }

            SetVisible(controls, showVehicle);
            SetVisible(helicopterControls, showHelicopter);
        }

        private static void SetVisible(CanvasGroup group, bool visible)
        {
            if (group == null) return;
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }
}