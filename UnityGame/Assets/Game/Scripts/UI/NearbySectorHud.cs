using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.UI
{
    /// <summary>
    /// Shows the closest networked capture sector on the Android HUD.
    /// All displayed ownership and capture progress comes from server-replicated
    /// SectorCapturePoint NetworkVariables.
    /// </summary>
    public sealed class NearbySectorHud : MonoBehaviour
    {
        [SerializeField, Min(25f)] private float visibleDistance = 450f;
        [SerializeField, Min(0.1f)] private float refreshInterval = 0.35f;
        [SerializeField] private Vector2 panelSize = new Vector2(390f, 62f);
        [SerializeField] private Vector2 topOffset = new Vector2(0f, -126f);

        private Text sectorText;
        private SectorCapturePoint[] sectors = System.Array.Empty<SectorCapturePoint>();
        private float refreshTimer;
        private float sectorScanTimer;

        private void Awake()
        {
            BuildPanel();
            RefreshSectorCache();
        }

        private void Update()
        {
            refreshTimer += Time.unscaledDeltaTime;
            sectorScanTimer += Time.unscaledDeltaTime;
            if (sectorScanTimer >= 2f)
            {
                sectorScanTimer = 0f;
                RefreshSectorCache();
            }

            if (refreshTimer < refreshInterval) return;
            refreshTimer = 0f;
            RefreshDisplay();
        }

        private void RefreshSectorCache()
        {
            sectors = FindObjectsByType<SectorCapturePoint>(FindObjectsSortMode.None);
        }

        private void RefreshDisplay()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening ||
                manager.LocalClient == null || manager.LocalClient.PlayerObject == null)
            {
                sectorText.text = "СЕКТОР: очікування появи бійця";
                sectorText.color = Color.white;
                return;
            }

            Transform player = manager.LocalClient.PlayerObject.transform;
            FactionIdentity identity = manager.LocalClient.PlayerObject.GetComponent<FactionIdentity>();
            float bestDistanceSquared = visibleDistance * visibleDistance;
            SectorCapturePoint nearest = null;

            foreach (SectorCapturePoint sector in sectors)
            {
                if (sector == null || !sector.IsSpawned) continue;
                float distanceSquared = (sector.transform.position - player.position).sqrMagnitude;
                if (distanceSquared < bestDistanceSquared)
                {
                    bestDistanceSquared = distanceSquared;
                    nearest = sector;
                }
            }

            if (nearest == null)
            {
                sectorText.text = "СЕКТОР: немає цілей поблизу";
                sectorText.color = new Color(0.82f, 0.86f, 0.82f);
                return;
            }

            string owner = nearest.Controller == (byte)CombatFaction.ZSU
                ? "ЗСУ" : nearest.Controller == (byte)CombatFaction.Occupier
                    ? "ОКУПАНТИ" : "НЕЙТРАЛЬНИЙ";
            string pressure = string.Empty;
            if (nearest.Progress > 0.001f)
            {
                string attackingFaction = nearest.Controller == (byte)CombatFaction.ZSU
                    ? "ОКУПАНТИ" : "ЗСУ";
                pressure = $"  |  ТИСК {attackingFaction}: {Mathf.RoundToInt(nearest.Progress * 100f)}%";
            }

            int distance = Mathf.RoundToInt(Mathf.Sqrt(bestDistanceSquared));
            sectorText.text = $"{nearest.SectorName.ToUpperInvariant()}  |  {distance} м\n" +
                               $"КОНТРОЛЬ: {owner}{pressure}";

            sectorText.color = identity != null &&
                               (byte)identity.Faction == nearest.Controller
                ? new Color(0.88f, 0.94f, 0.82f)
                : new Color(1f, 0.82f, 0.66f);
        }

        private void BuildPanel()
        {
            GameObject panel = new GameObject("NEARBY SECTOR PANEL",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(transform, false);

            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 1f);
            panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = topOffset;
            panelRect.sizeDelta = panelSize;

            Image background = panel.GetComponent<Image>();
            background.color = new Color(0.035f, 0.055f, 0.05f, 0.78f);
            background.raycastTarget = false;

            GameObject label = new GameObject("NEARBY SECTOR TEXT",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            label.transform.SetParent(panel.transform, false);
            RectTransform textRect = label.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(10f, 5f);
            textRect.offsetMax = new Vector2(-10f, -5f);

            sectorText = label.GetComponent<Text>();
            sectorText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            sectorText.fontSize = 17;
            sectorText.lineSpacing = 1.05f;
            sectorText.alignment = TextAnchor.MiddleCenter;
            sectorText.horizontalOverflow = HorizontalWrapMode.Wrap;
            sectorText.verticalOverflow = VerticalWrapMode.Overflow;
            sectorText.color = Color.white;
            sectorText.raycastTarget = false;
            sectorText.text = "СЕКТОР: завантаження";
        }
    }
}
