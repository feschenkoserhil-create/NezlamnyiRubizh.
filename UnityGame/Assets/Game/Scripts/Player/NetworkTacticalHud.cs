using System.Text;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Lightweight owner-only tactical HUD for the squad roster, faction, health and ammo.
    /// Attach to the network player prefab. Uses IMGUI to avoid an extra UI package dependency.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkTacticalHud : NetworkBehaviour
    {
        [SerializeField] private NetworkSquadRoster roster;
        [SerializeField] private FactionIdentity identity;
        [SerializeField] private CombatHealth health;
        [SerializeField] private NetworkInfantryWeapon weapon;
        [SerializeField, Range(180f, 420f)] private float panelWidth = 280f;
        [SerializeField, Range(180f, 360f)] private float panelHeight = 270f;
        [SerializeField, Min(100f)] private float sectorSearchRadius = 1200f;
        private SectorCapturePoint nearestSector;
        private float nextSectorLookup;

        private GUIStyle panelStyle;
        private GUIStyle headingStyle;
        private GUIStyle lineStyle;
        private float nextRosterLookup;

        private void Awake()
        {
            if (identity == null) identity = GetComponent<FactionIdentity>();
            if (health == null) health = GetComponent<CombatHealth>();
            if (weapon == null) weapon = GetComponent<NetworkInfantryWeapon>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) { enabled = false; return; }
            ResolveRoster();
        }

        private void Update()
        {
            if (roster == null && Time.unscaledTime >= nextRosterLookup)
            {
                nextRosterLookup = Time.unscaledTime + 1f;
                ResolveRoster();
            }
            if (Time.unscaledTime >= nextSectorLookup)
            {
                nextSectorLookup = Time.unscaledTime + 2f;
                ResolveNearestSector();
            }
        }

        private void ResolveRoster()
        {
            if (roster == null) roster = FindFirstObjectByType<NetworkSquadRoster>();
        }

        private void ResolveNearestSector()
        {
            nearestSector = null;
            SectorCapturePoint[] points = FindObjectsByType<SectorCapturePoint>(FindObjectsSortMode.None);
            float bestDistance = sectorSearchRadius;
            foreach (SectorCapturePoint point in points)
            {
                if (point == null || !point.IsSpawned) continue;
                float distance = Vector3.Distance(transform.position, point.transform.position);
                if (distance < bestDistance) { bestDistance = distance; nearestSector = point; }
            }
        }

        private void EnsureStyles()
        {
            if (panelStyle != null) return;
            panelStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 15,
                padding = new RectOffset(12, 10, 10, 8),
                normal = { textColor = Color.white }
            };
            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.78f, 0.9f, 0.72f) }
            };
            lineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                normal = { textColor = Color.white }
            };
        }

        private void OnGUI()
        {
            if (!IsSpawned || !IsOwner) return;
            EnsureStyles();

            float scale = Mathf.Clamp(Screen.width / 900f, 0.72f, 1.15f);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            float x = 12f;
            float y = 12f;
            float width = panelWidth;
            float height = panelHeight;
            GUI.Box(new Rect(x, y, width, height), GUIContent.none, panelStyle);
            GUI.Label(new Rect(x + 12, y + 8, width - 24, 24), "НЕЗЛАМНИЙ РУБІЖ  |  ЗАГІН", headingStyle);

            string factionName = identity != null && identity.Faction == CombatFaction.ZSU
                ? "ЗСУ" : "Окупанти";
            string callsign = identity != null ? identity.Callsign : "Боєць";
            GUI.Label(new Rect(x + 12, y + 34, width - 24, 22),
                factionName + "  •  " + callsign, lineStyle);

            int squad = -1;
            int squadMembers = 0;
            if (roster != null)
            {
                for (int i = 0; i < roster.Members.Count; i++)
                {
                    SquadRosterEntry entry = roster.Members[i];
                    if (entry.ClientId != OwnerClientId) continue;
                    squad = entry.SquadNumber + 1;
                    for (int j = 0; j < roster.Members.Count; j++)
                    {
                        SquadRosterEntry member = roster.Members[j];
                        if (member.Faction == entry.Faction && member.SquadNumber == entry.SquadNumber)
                            squadMembers++;
                    }
                    break;
                }
            }

            GUI.Label(new Rect(x + 12, y + 58, width - 24, 22),
                squad > 0 ? "Група " + squad + "  •  " + squadMembers + "/4 бійців" : "Загін: очікування сервера",
                lineStyle);

            GUI.Label(new Rect(x + 12, y + 84, width - 24, 22), "СКЛАД ГРУПИ", headingStyle);
            float memberY = y + 108;
            int shown = 0;
            if (roster != null && squad > 0)
            {
                SquadRosterEntry self = default;
                bool foundSelf = false;
                for (int i = 0; i < roster.Members.Count; i++)
                    if (roster.Members[i].ClientId == OwnerClientId) { self = roster.Members[i]; foundSelf = true; break; }

                if (foundSelf)
                {
                    for (int i = 0; i < roster.Members.Count && shown < 4; i++)
                    {
                        SquadRosterEntry entry = roster.Members[i];
                        if (entry.Faction != self.Faction || entry.SquadNumber != self.SquadNumber) continue;
                        string marker = entry.ClientId == OwnerClientId ? " • ви" : "";
                        GUI.Label(new Rect(x + 14, memberY + shown * 20f, width - 28, 20),
                            "— " + entry.Callsign + marker, lineStyle);
                        shown++;
                    }
                }
            }
            if (shown == 0)
                GUI.Label(new Rect(x + 14, memberY, width - 28, 20), "Очікування списку загону…", lineStyle);

            if (nearestSector != null)
            {
                string controllerName = nearestSector.Controller == (byte)CombatFaction.ZSU ? "ЗСУ" : "ОКУПАНТИ";
                int progressPercent = Mathf.RoundToInt(nearestSector.Progress * 100f);
                GUI.Label(new Rect(x + 12, y + 184, width - 24, 22),
                    "СЕКТОР: " + nearestSector.SectorName, headingStyle);
                GUI.Label(new Rect(x + 12, y + 207, width - 24, 20),
                    "Контроль: " + controllerName + "  •  тиск: " + progressPercent + "%", lineStyle);
            }
            else
            {
                GUI.Label(new Rect(x + 12, y + 194, width - 24, 20), "Поруч немає активного сектора", lineStyle);
            }

            float bottomY = y + height - 34f;
            string hp = health != null ? Mathf.CeilToInt(health.CurrentHealth) + "/" +
                Mathf.CeilToInt(health.MaxHealth) : "—";
            string ammo = weapon != null ? weapon.Magazine + " / " + weapon.ReserveAmmo : "—";
            GUI.Label(new Rect(x + 12, bottomY, width - 24, 20), "ЗДОРОВ'Я  " + hp + "     БОЄПРИПАСИ  " + ammo, headingStyle);

            GUI.matrix = oldMatrix;
        }
    }
}
