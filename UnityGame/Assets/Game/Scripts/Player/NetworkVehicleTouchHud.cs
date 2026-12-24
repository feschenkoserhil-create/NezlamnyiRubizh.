using UnityEngine;
using Unity.Netcode;
using UnityEngine.UI;
using NezlamnyiRubizh.Vehicles;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Shows vehicle touch controls only while driving or standing near an empty vehicle.</summary>
    public sealed class NetworkVehicleTouchHud : MonoBehaviour
    {
        [SerializeField] private CanvasGroup controls;
        [SerializeField, Min(1f)] private float enterDistance = 4.5f;
        private float nextCheck;

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.25f;
            if (controls == null) return;

            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.LocalClient != null
                ? manager.LocalClient.PlayerObject : null;
            bool show = false;

            NetworkVehicleController[] vehicles =
                FindObjectsByType<NetworkVehicleController>(FindObjectsSortMode.None);
            foreach (NetworkVehicleController vehicle in vehicles)
            {
                if (vehicle == null || !vehicle.IsSpawned) continue;
                if (vehicle.IsLocalDriver) { show = true; break; }
                if (player != null && !vehicle.IsOccupied &&
                    Vector3.Distance(player.transform.position, vehicle.transform.position) <= enterDistance)
                    show = true;
            }

            controls.alpha = show ? 1f : 0f;
            controls.interactable = show;
            controls.blocksRaycasts = show;
        }
    }
}
