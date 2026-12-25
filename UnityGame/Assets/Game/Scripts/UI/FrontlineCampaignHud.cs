using UnityEngine;
using UnityEngine.UI;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.UI
{
    /// <summary>Compact replicated campaign overview displayed on the Android HUD.</summary>
    public sealed class FrontlineCampaignHud : MonoBehaviour
    {
        [SerializeField] private Vector2 panelSize = new Vector2(470f, 92f);
        [SerializeField] private Vector2 topOffset = new Vector2(0f, -24f);

        private Text campaignText;
        private NetworkFrontlineCampaignController campaign;
        private float refreshTimer;

        private void Awake()
        {
            BuildPanel();
        }

        private void Update()
        {
            refreshTimer += Time.unscaledDeltaTime;
            if (refreshTimer < 0.5f) return;
            refreshTimer = 0f;

            if (campaign == null)
                campaign = FindFirstObjectByType<NetworkFrontlineCampaignController>();

            if (campaign == null || !campaign.IsSpawned)
            {
                campaignText.text = "КАМПАНІЯ: очікування з'єднання";
                return;
            }

            string phase = campaign.Phase switch
            {
                FrontlineCampaignPhase.ZsuAdvance => "НАСТУП ЗСУ",
                FrontlineCampaignPhase.OccupierAdvance => "НАСТУП ОКУПАНТІВ",
                _ => "ЛІНІЯ ФРОНТУ СТАБІЛЬНА"
            };

            campaignText.text =
                $"ФРОНТ  |  ЗСУ: {campaign.ZsuControlledSectors}/{campaign.TotalSectors}   " +
                $"ОКУПАНТИ: {campaign.OccupierControlledSectors}/{campaign.TotalSectors}\n" +
                $"СПІРНІ: {campaign.ContestedSectors}   |   " +
                $"ПОСТАЧАННЯ: {campaign.ZsuLogistics} : {campaign.OccupierLogistics}\n" +
                phase;
        }

        private void BuildPanel()
        {
            GameObject panel = new GameObject("FRONTLINE CAMPAIGN PANEL",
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

            GameObject label = new GameObject("FRONTLINE CAMPAIGN TEXT",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            label.transform.SetParent(panel.transform, false);
            RectTransform textRect = label.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 7f);
            textRect.offsetMax = new Vector2(-12f, -7f);

            campaignText = label.GetComponent<Text>();
            campaignText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            campaignText.fontSize = 19;
            campaignText.lineSpacing = 1.05f;
            campaignText.alignment = TextAnchor.MiddleCenter;
            campaignText.horizontalOverflow = HorizontalWrapMode.Wrap;
            campaignText.verticalOverflow = VerticalWrapMode.Overflow;
            campaignText.color = Color.white;
            campaignText.raycastTarget = false;
            campaignText.text = "КАМПАНІЯ: завантаження фронту";
        }
    }
}
