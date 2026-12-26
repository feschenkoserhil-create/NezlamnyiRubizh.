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
        [SerializeField] private NetworkRadioTransmitter radio;
        [SerializeField] private NetworkMatchDirector matchDirector;
        [SerializeField, Range(180f, 420f)] private float panelWidth = 280f;
        [SerializeField, Range(180f, 420f)] private float panelHeight = 360f;
        [SerializeField, Min(100f)] private float sectorSearchRadius = 1200f;
        private SectorCapturePoint nearestSector;
        private float nextSectorLookup;

        private GUIStyle panelStyle;
        private GUIStyle headingStyle;
        private GUIStyle lineStyle;
        private GUIStyle cameraToggleStyle;
        private ThirdPersonCameraRig cameraRig;
        private float nextRosterLookup;
        private float nextMinimapRefresh;
        private FactionIdentity[] minimapPlayers;
        private SectorCapturePoint[] minimapSectors;

        private void Awake()
        {
            if (identity == null) identity = GetComponent<FactionIdentity>();
            if (health == null) health = GetComponent<CombatHealth>();
            if (weapon == null) weapon = GetComponent<NetworkInfantryWeapon>();
            if (radio == null) radio = GetComponent<NetworkRadioTransmitter>();
            if (matchDirector == null) matchDirector = FindFirstObjectByType<NetworkMatchDirector>();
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
            float bestDistanceSquared = sectorSearchRadius * sectorSearchRadius;
            foreach (SectorCapturePoint point in points)
            {
                if (point == null || !point.IsSpawned) continue;
                float distanceSquared = (transform.position - point.transform.position).sqrMagnitude;
                if (distanceSquared < bestDistanceSquared)
                {
                    bestDistanceSquared = distanceSquared;
                    nearestSector = point;
                }
            }
        }


        private void DrawMinimap(float x, float y, float size)
        {
            Rect map = new Rect(x, y, size, size);
            Color oldColor = GUI.color;
            GUI.color = new Color(0.055f, 0.075f, 0.065f, 0.92f);
            GUI.DrawTexture(map, Texture2D.whiteTexture);
            GUI.color = new Color(0.36f, 0.43f, 0.35f, 0.8f);
            GUI.DrawTexture(new Rect(x + size * 0.5f - 0.5f, y + 4f, 1f, size - 8f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + 4f, y + size * 0.5f - 0.5f, size - 8f, 1f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Box(map, "МІНІМАПА  •  N", GUI.skin.box);

            const float visibleRadius = 900f;
            Vector2 center = new Vector2(map.center.x, map.center.y + 5f);
            if (Time.unscaledTime >= nextMinimapRefresh ||
                minimapPlayers == null || minimapSectors == null)
            {
                nextMinimapRefresh = Time.unscaledTime + 0.35f;
                minimapPlayers = FindObjectsByType<FactionIdentity>(FindObjectsSortMode.None);
                minimapSectors = FindObjectsByType<SectorCapturePoint>(FindObjectsSortMode.None);
            }
            foreach (FactionIdentity player in minimapPlayers)
            {
                if (player == null || !player.IsSpawned) continue;
                Vector3 delta = player.transform.position - transform.position;
                if (Mathf.Abs(delta.x) > visibleRadius || Mathf.Abs(delta.z) > visibleRadius) continue;
                float px = center.x + delta.x / visibleRadius * (size * 0.46f);
                float py = center.y - delta.z / visibleRadius * (size * 0.46f);
                GUI.color = player == identity ? new Color(0.25f, 0.8f, 1f, 1f) :
                    (identity != null && player.IsFriendlyTo(identity)
                        ? new Color(0.25f, 0.9f, 0.4f, 1f)
                        : new Color(0.95f, 0.28f, 0.22f, 1f));
                GUI.DrawTexture(new Rect(px - 3f, py - 3f, 6f, 6f), Texture2D.whiteTexture);
            }

            foreach (SectorCapturePoint sector in minimapSectors)
            {
                if (sector == null || !sector.IsSpawned) continue;
                Vector3 delta = sector.transform.position - transform.position;
                if (Mathf.Abs(delta.x) > visibleRadius || Mathf.Abs(delta.z) > visibleRadius) continue;
                float px = center.x + delta.x / visibleRadius * (size * 0.46f);
                float py = center.y - delta.z / visibleRadius * (size * 0.46f);
                Color sectorColor = sector.Controller == (byte)CombatFaction.ZSU
                    ? new Color(0.35f, 0.62f, 1f, 1f)
                    : sector.Controller == (byte)CombatFaction.Occupier
                        ? new Color(1f, 0.5f, 0.2f, 1f)
                        : new Color(0.82f, 0.86f, 0.82f, 1f);
                GUI.color = sectorColor;
                GUI.DrawTexture(new Rect(px - 3.5f, py - 3.5f, 7f, 7f), Texture2D.whiteTexture);

                // Server-replicated capture pressure is shown as a small bar under each objective.
                if (sector.Progress > 0.001f)
                {
                    GUI.color = new Color(0.05f, 0.05f, 0.05f, 0.9f);
                    GUI.DrawTexture(new Rect(px - 5f, py + 5f, 10f, 2f), Texture2D.whiteTexture);
                    GUI.color = sector.Controller == (byte)CombatFaction.ZSU
                        ? new Color(1f, 0.5f, 0.2f, 1f)
                        : new Color(0.35f, 0.62f, 1f, 1f);
                    GUI.DrawTexture(new Rect(px - 5f, py + 5f, 10f * Mathf.Clamp01(sector.Progress), 2f),
                        Texture2D.whiteTexture);
                }
            }

            // Compact legend: friendly/enemy players and ZSU/occupier/neutral sectors.
            GUI.color = new Color(0.025f, 0.04f, 0.035f, 0.88f);
            GUI.DrawTexture(new Rect(x + 4f, y + size - 22f, size - 8f, 17f), Texture2D.whiteTexture);
            GUI.color = new Color(0.25f, 0.9f, 0.4f, 1f);
            GUI.DrawTexture(new Rect(x + 9f, y + size - 16f, 5f, 5f), Texture2D.whiteTexture);
            GUI.color = new Color(0.95f, 0.28f, 0.22f, 1f);
            GUI.DrawTexture(new Rect(x + 49f, y + size - 16f, 5f, 5f), Texture2D.whiteTexture);
            GUI.color = new Color(0.35f, 0.62f, 1f, 1f);
            GUI.DrawTexture(new Rect(x + 91f, y + size - 16f, 5f, 5f), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.5f, 0.2f, 1f);
            GUI.DrawTexture(new Rect(x + 125f, y + size - 16f, 5f, 5f), Texture2D.whiteTexture);
            GUI.color = new Color(0.82f, 0.86f, 0.82f, 1f);
            GUI.DrawTexture(new Rect(x + 150f, y + size - 16f, 5f, 5f), Texture2D.whiteTexture);

            GUI.color = Color.yellow;
            GUI.DrawTexture(new Rect(center.x - 3f, center.y - 3f, 6f, 6f), Texture2D.whiteTexture);
            GUI.color = oldColor;
        }

        private void DrawCameraViewToggle(float scale)
        {
            if (cameraRig == null)
            {
                Camera mainCamera = Camera.main;
                if (mainCamera != null)
                    cameraRig = mainCamera.GetComponent<ThirdPersonCameraRig>();
            }

            float right = Screen.width / scale;
            Rect buttonRect = new Rect(right - 184f, 16f, 172f, 48f);
            if (cameraToggleStyle == null)
            {
                cameraToggleStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true
                };
            }

            bool firstPerson = cameraRig != null && cameraRig.IsFirstPerson;
            string label = firstPerson ? "1-ША ОСОБА  •  ПЕРЕМИКНУТИ" :
                "3-ТЯ ОСОБА  •  ПЕРЕМИКНУТИ";
            bool canSwitch = cameraRig != null && cameraRig.isActiveAndEnabled;
            GUI.enabled = canSwitch;
            if (GUI.Button(buttonRect, label, cameraToggleStyle))
            {
                cameraRig.ToggleViewMode();
                GUI.FocusControl(null);
            }
            GUI.enabled = true;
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

            DrawMinimap(12f, 12f, 166f);
            DrawCameraViewToggle(scale);
            float x = 190f;
            float y = 12f;
            float width = panelWidth;
            float height = panelHeight;
            GUI.Box(new Rect(x, y, width, height), GUIContent.none, panelStyle);
            GUI.Label(new Rect(x + 12, y + 8, width - 24, 24), "НЕЗЛАМНИЙ РУБІЖ  |  ЗАГІН", headingStyle);

            string factionName = identity == null ? "ЗСУ" :
                identity.Branch == UnitBranch.SBU ? "СБУ" :
                identity.Branch == UnitBranch.Occupier ? "Окупанти" : "ЗСУ";
            string callsign = identity != null ? identity.Callsign : "Боєць";
            string combatRecord = health != null ? "  •  K/D " + health.Kills + "/" + health.Deaths : "";
            GUI.Label(new Rect(x + 12, y + 34, width - 24, 22),
                factionName + "  •  " + callsign + combatRecord, lineStyle);
            if (matchDirector == null) matchDirector = FindFirstObjectByType<NetworkMatchDirector>();
            if (matchDirector != null)
            {
                string time = Mathf.CeilToInt(matchDirector.TimeRemaining / 60f) + " хв";
                string sectorLine = "СЕКТОРИ  " + matchDirector.ZsuSectors + " : " +
                    matchDirector.OccupierSectors;
                string scoreLine = "РАХУНОК  " + matchDirector.ZsuScore + " : " +
                    matchDirector.OccupierScore + "    " + time;
                GUI.Label(new Rect(x + 12, y + 56, width - 24, 20), sectorLine, lineStyle);
                GUI.Label(new Rect(x + 12, y + 76, width - 24, 20), scoreLine, lineStyle);
                if (matchDirector.Winner != MatchWinner.None)
                {
                    string winnerText = matchDirector.Winner == MatchWinner.ZSU ? "ПЕРЕМОГА ЗСУ" :
                        matchDirector.Winner == MatchWinner.Occupier ? "ПЕРЕМОГА ОКУПАНТІВ" : "НІЧИЯ";
                    GUI.Label(new Rect(x + 12, y + 98, width - 24, 22), winnerText, headingStyle);
                }
                else
                {
                    string matchState = matchDirector.MatchActive
                        ? "БОЙОВИЙ РАУНД АКТИВНИЙ"
                        : "ОЧІКУВАННЯ ОБОХ СТОРІН";
                    GUI.Label(new Rect(x + 12, y + 98, width - 24, 22), matchState, headingStyle);
                }
            }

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

            float squadLineY = matchDirector != null ? y + 126 : y + 58;
            GUI.Label(new Rect(x + 12, squadLineY, width - 24, 22),
                squad > 0 ? "Група " + squad + "  •  " + squadMembers + "/7 бійців" : "Загін: очікування сервера",
                lineStyle);

            float rosterHeaderY = squadLineY + 26;
            GUI.Label(new Rect(x + 12, rosterHeaderY, width - 24, 22), "СКЛАД ГРУПИ", headingStyle);
            float memberY = rosterHeaderY + 24;
            int shown = 0;
            if (roster != null && squad > 0)
            {
                SquadRosterEntry self = default;
                bool foundSelf = false;
                for (int i = 0; i < roster.Members.Count; i++)
                    if (roster.Members[i].ClientId == OwnerClientId) { self = roster.Members[i]; foundSelf = true; break; }

                if (foundSelf)
                {
                    for (int i = 0; i < roster.Members.Count && shown < 7; i++)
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
                string controllerName = nearestSector.Controller == (byte)CombatFaction.ZSU
                    ? "ЗСУ"
                    : nearestSector.Controller == (byte)CombatFaction.Occupier
                        ? "ОКУПАНТИ" : "НЕЙТРАЛЬНИЙ";
                Vector3 sectorOffset = nearestSector.transform.position - transform.position;
                float distance = sectorOffset.magnitude;
                float bearing = Mathf.Repeat(
                    Mathf.Atan2(sectorOffset.x, sectorOffset.z) * Mathf.Rad2Deg, 360f);
                string compass = bearing < 22.5f || bearing >= 337.5f ? "Пн" :
                    bearing < 67.5f ? "ПнСх" : bearing < 112.5f ? "Сх" :
                    bearing < 157.5f ? "ПдСх" : bearing < 202.5f ? "Пд" :
                    bearing < 247.5f ? "ПдЗх" : bearing < 292.5f ? "Зх" : "ПнЗх";
                int progressPercent = Mathf.RoundToInt(nearestSector.Progress * 100f);
                string pressure = nearestSector.Progress > 0.001f
                    ? "  •  захоплення: " + progressPercent + "%"
                    : "  •  без бою за сектор";
                GUI.Label(new Rect(x + 12, y + 258, width - 24, 22),
                    "СЕКТОР: " + nearestSector.SectorName, headingStyle);
                GUI.Label(new Rect(x + 12, y + 282, width - 24, 20),
                    controllerName + "  •  " + compass + " " + Mathf.RoundToInt(bearing) +
                    "°  •  " + Mathf.RoundToInt(distance) + " м", lineStyle);
                GUI.Label(new Rect(x + 12, y + 302, width - 24, 20), pressure, lineStyle);
            }
            else
            {
                GUI.Label(new Rect(x + 12, y + 270, width - 24, 20),
                    "Поруч немає активного сектора", lineStyle);
            }

            float bottomY = y + height - 34f;
            string hp = health != null ? Mathf.CeilToInt(health.CurrentHealth) + "/" +
                Mathf.CeilToInt(health.MaxHealth) : "—";
            string ammo = weapon != null ? weapon.Magazine + " / " + weapon.ReserveAmmo : "—";
            string protection = health != null && health.IsSpawnProtected ? "  •  ЗАХИСТ" : "";
            string weaponName = weapon == null ? "—" :
                weapon.SelectedWeapon == InfantryWeaponClass.Marksman ? "DMR" :
                weapon.SelectedWeapon == InfantryWeaponClass.Shotgun ? "ДРОБОВИК" :
                weapon.SelectedWeapon == InfantryWeaponClass.MakarovPM ? "ПМ" : "АВТОМАТ";
            string radioState = radio != null && radio.IsTransmitting
                ? "РАЦІЯ  ПЕРЕДАЧА" : "РАЦІЯ  ГОТОВА";
            GUI.Label(new Rect(x + 12, bottomY - 40f, width - 24, 18), radioState, lineStyle);
            GUI.Label(new Rect(x + 12, bottomY - 20f, width - 24, 18),
                "ЗБРОЯ  " + weaponName, lineStyle);
            GUI.Label(new Rect(x + 12, bottomY, width - 24, 20),
                "ЗДОРОВ'Я  " + hp + "     БОЄПРИПАСИ  " + ammo + protection, headingStyle);

            if (health != null && health.IsDead)
            {
                Rect deathPanel = new Rect(Screen.width / scale * 0.5f - 170f,
                    Screen.height / scale * 0.5f - 52f, 340f, 104f);
                GUI.Box(deathPanel, GUIContent.none);
                GUI.Label(new Rect(deathPanel.x + 12f, deathPanel.y + 16f,
                    deathPanel.width - 24f, 30f), "ВИ ПОЛЯГЛИ", headingStyle);
                GUI.Label(new Rect(deathPanel.x + 12f, deathPanel.y + 52f,
                    deathPanel.width - 24f, 24f), "Очікуйте відродження на точці своєї фракції", lineStyle);
            }

            GUI.matrix = oldMatrix;
        }
    }
}
