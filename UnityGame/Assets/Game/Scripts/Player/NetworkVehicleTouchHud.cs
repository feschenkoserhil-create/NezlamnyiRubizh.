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
        private Text conditionText;
        private Button repairButton;
        private NetworkVehicleController repairTarget;

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.2f;
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.LocalClient != null
                ? manager.LocalClient.PlayerObject : null;
            bool showVehicle = false;
            bool showHelicopter = false;
            NetworkVehicleController nearbyVehicle = null;
            float nearestVehicleDistance = float.MaxValue;

            foreach (NetworkVehicleController vehicle in
                FindObjectsByType<NetworkVehicleController>(FindObjectsSortMode.None))
            {
                if (vehicle == null || !vehicle.IsSpawned) continue;
                float distance = player != null
                    ? Vector3.Distance(player.transform.position, vehicle.transform.position)
                    : float.MaxValue;
                if (vehicle.IsLocalDriver)
                {
                    showVehicle = true;
                    nearbyVehicle = vehicle;
                    break;
                }
                if (player != null && !vehicle.IsOccupied && distance <= enterDistance)
                {
                    showVehicle = true;
                    if (distance < nearestVehicleDistance)
                    {
                        nearestVehicleDistance = distance;
                        nearbyVehicle = vehicle;
                    }
                }
            }
            RefreshVehicleCondition(nearbyVehicle);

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

        private void RefreshVehicleCondition(NetworkVehicleController vehicle)
        {
            if (conditionText == null)
            {
                GameObject label = new GameObject("VEHICLE CONDITION",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                label.transform.SetParent(transform, false);
                RectTransform rect = label.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(1f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                rect.anchoredPosition = new Vector2(-22f, -155f);
                rect.sizeDelta = new Vector2(300f, 58f);
                conditionText = label.GetComponent<Text>();
                GameObject repairObject = new GameObject("VEHICLE REPAIR ACTION",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                repairObject.transform.SetParent(transform, false);
                RectTransform repairRect = repairObject.GetComponent<RectTransform>();
                repairRect.anchorMin = new Vector2(1f, 1f);
                repairRect.anchorMax = new Vector2(1f, 1f);
                repairRect.pivot = new Vector2(1f, 1f);
                repairRect.anchoredPosition = new Vector2(-22f, -218f);
                repairRect.sizeDelta = new Vector2(260f, 52f);
                repairButton = repairObject.GetComponent<Button>();
                repairButton.onClick.AddListener(() => { if (repairTarget != null) repairTarget.RequestRepair(); });
                GameObject repairLabel = new GameObject("LABEL", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                repairLabel.transform.SetParent(repairObject.transform, false);
                RectTransform repairLabelRect = repairLabel.GetComponent<RectTransform>();
                repairLabelRect.anchorMin = Vector2.zero;
                repairLabelRect.anchorMax = Vector2.one;
                repairLabelRect.offsetMin = Vector2.zero;
                repairLabelRect.offsetMax = Vector2.zero;
                Text repairText = repairLabel.GetComponent<Text>();
                repairText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                repairText.fontSize = 20;
                repairText.alignment = TextAnchor.MiddleCenter;
                repairText.text = "РЕМОНТ  (-1 РЕМКОМПЛЕКТ)";
                repairText.color = Color.white;
                repairText.raycastTarget = false;
                repairObject.GetComponent<Image>().color = new Color(0.12f, 0.28f, 0.18f, 0.92f);
                repairObject.SetActive(false);
                conditionText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                conditionText.fontSize = 22;
                conditionText.alignment = TextAnchor.MiddleRight;
                conditionText.horizontalOverflow = HorizontalWrapMode.Overflow;
                conditionText.verticalOverflow = VerticalWrapMode.Overflow;
                conditionText.color = Color.white;
                conditionText.raycastTarget = false;
            }

            conditionText.enabled = vehicle != null;
            repairTarget = vehicle;
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject localPlayer = manager != null && manager.LocalClient != null
                ? manager.LocalClient.PlayerObject : null;
            NezlamnyiRubizh.Items.NetworkConsumableSystem supplies = localPlayer != null
                ? localPlayer.GetComponent<NezlamnyiRubizh.Items.NetworkConsumableSystem>() : null;
            NetworkVehicleHealth nearbyHealth = vehicle != null
                ? vehicle.GetComponent<NetworkVehicleHealth>() : null;
            bool canRepair = vehicle != null && !vehicle.IsOccupied && nearbyHealth != null &&
                nearbyHealth.CurrentHealth < nearbyHealth.MaximumHealth &&
                supplies != null && supplies.RepairKits > 0;
            if (repairButton != null) repairButton.gameObject.SetActive(canRepair);
            if (vehicle == null) return;

            NetworkVehicleHealth health = vehicle.GetComponent<NetworkVehicleHealth>();
            if (health == null)
            {
                conditionText.text = "ТЕХНІКА";
                return;
            }

            if (health.IsDestroyed)
            {
                conditionText.text = "ТЕХНІКА: ЗНИЩЕНА";
                conditionText.color = new Color(1f, 0.35f, 0.25f);
                return;
            }

            float ratio = health.MaximumHealth > 0f
                ? Mathf.Clamp01(health.CurrentHealth / health.MaximumHealth) : 0f;
            conditionText.text = "СТАН ТЕХНІКИ  " + Mathf.RoundToInt(ratio * 100f) + "%";
            conditionText.color = ratio <= 0.25f
                ? new Color(1f, 0.35f, 0.25f)
                : ratio <= 0.55f ? new Color(1f, 0.78f, 0.25f) : Color.white;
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