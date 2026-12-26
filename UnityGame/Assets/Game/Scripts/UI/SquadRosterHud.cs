using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.UI
{
    /// <summary>Live Android squad panel backed by the server-owned NetworkSquadRoster.</summary>
    public sealed class SquadRosterHud : MonoBehaviour
    {
        [SerializeField] private Vector2 panelSize = new Vector2(300f, 224f);
        [SerializeField] private Vector2 topLeftOffset = new Vector2(18f, -140f);
        [SerializeField, Min(0.1f)] private float refreshInterval = 0.5f;

        private Text rosterText;
        private NetworkSquadRoster roster;
        private float refreshTimer;

        private void Awake()
        {
            BuildPanel();
        }

        private void Update()
        {
            refreshTimer += Time.unscaledDeltaTime;
            if (refreshTimer < refreshInterval) return;
            refreshTimer = 0f;

            if (roster == null)
                roster = FindFirstObjectByType<NetworkSquadRoster>();

            RefreshRoster();
        }

        private void RefreshRoster()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening ||
                manager.LocalClient == null || manager.LocalClient.PlayerObject == null)
            {
                rosterText.text = "ЗАГІН\nОчікування підключення...";
                return;
            }

            if (roster == null || !roster.IsSpawned)
            {
                rosterText.text = "ЗАГІН\nСинхронізація складу...";
                return;
            }

            FactionIdentity localIdentity =
                manager.LocalClient.PlayerObject.GetComponent<FactionIdentity>();
            if (localIdentity == null)
            {
                rosterText.text = "ЗАГІН\nФракцію не визначено";
                return;
            }

            byte faction = (byte)localIdentity.Faction;
            byte squadNumber = byte.MaxValue;
            int memberCount = 0;
            var names = new StringBuilder(160);

            for (int i = 0; i < roster.Members.Count; i++)
            {
                SquadRosterEntry entry = roster.Members[i];
                if (entry.ClientId == manager.LocalClientId && entry.Faction == faction)
                {
                    squadNumber = entry.SquadNumber;
                    break;
                }
            }

            if (squadNumber == byte.MaxValue)
            {
                rosterText.text = "ЗАГІН\nРозподіл бійця...";
                return;
            }

            for (int i = 0; i < roster.Members.Count; i++)
            {
                SquadRosterEntry entry = roster.Members[i];
                if (entry.Faction != faction || entry.SquadNumber != squadNumber) continue;
                memberCount++;
                names.Append("\n").Append(memberCount).Append(". ")
                    .Append(entry.Callsign.ToString());
                if (entry.IsDead) names.Append("  [ЗАГИНУВ]");
                else names.Append("  [").Append(Mathf.RoundToInt(entry.HealthPermille / 10f)).Append("%]");
                if (entry.ClientId == manager.LocalClientId) names.Append("  (ТИ)");
            }

            string factionName = faction == (byte)CombatFaction.ZSU ? "ЗСУ" : "ОКУПАНТИ";
            rosterText.text = $"{factionName}  |  ЗАГІН {squadNumber + 1}\n" +
                              $"БІЙЦІ: {memberCount}/7{names}";
        }

        private void BuildPanel()
        {
            GameObject panel = new GameObject("SQUAD ROSTER PANEL",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(transform, false);

            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = topLeftOffset;
            panelRect.sizeDelta = panelSize;

            Image background = panel.GetComponent<Image>();
            background.color = new Color(0.025f, 0.045f, 0.04f, 0.76f);
            background.raycastTarget = false;

            GameObject label = new GameObject("SQUAD ROSTER TEXT",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            label.transform.SetParent(panel.transform, false);
            RectTransform textRect = label.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 9f);
            textRect.offsetMax = new Vector2(-12f, -9f);

            rosterText = label.GetComponent<Text>();
            rosterText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            rosterText.fontSize = 19;
            rosterText.lineSpacing = 1.08f;
            rosterText.alignment = TextAnchor.UpperLeft;
            rosterText.horizontalOverflow = HorizontalWrapMode.Wrap;
            rosterText.verticalOverflow = VerticalWrapMode.Overflow;
            rosterText.color = Color.white;
            rosterText.raycastTarget = false;
            rosterText.text = "ЗАГІН\nОчікування підключення...";
        }
    }
}
