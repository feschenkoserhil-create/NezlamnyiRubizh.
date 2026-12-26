using Unity.Netcode;
using System;
using System.Collections;
using System.Text;
using UnityEngine.Networking;
using UnityEngine;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Accounts;

namespace NezlamnyiRubizh.UI
{
    /// <summary>Minimal mobile-ready entry screen for listen-host and remote client sessions.</summary>
    public sealed class NetworkSessionMenu : MonoBehaviour
    {
        [SerializeField] private OnlineSessionController session;
        [SerializeField] private string serverAddress = "";
        [SerializeField] private string portText = "7777";
        [SerializeField, Range(2, 128)] private int maxPlayers = 128;
        private string capacityText = "128";
        private string message = "Оберіть створення кімнати або підключення.";
        private bool collapsed;
        private bool hasSeenConnected;
        private NetworkManager subscribedManager;
        private ServerListing[] availableServers = Array.Empty<ServerListing>();
        private Vector2 serverListScroll;
        private bool refreshingServers;
        private float nextServerRefreshTime;

        private void Awake()
        {
            if (session == null) session = FindFirstObjectByType<OnlineSessionController>();
        }

        private void Update()
        {
            if (!AccountAuthController.IsAuthenticated || refreshingServers || collapsed ||
                (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening))
                return;
            if (Time.unscaledTime < nextServerRefreshTime) return;
            nextServerRefreshTime = Time.unscaledTime + 30f;
            StartCoroutine(RefreshServers());
        }

        private void OnGUI()
        {
            if (!AccountAuthController.IsAuthenticated) return;
            NetworkManager manager = NetworkManager.Singleton;
            EnsureNetworkCallbacks(manager);
            bool connected = manager != null && (manager.IsClient || manager.IsServer);
            if (connected && !hasSeenConnected)
            {
                hasSeenConnected = true;
                collapsed = true;
            }
            else if (!connected && hasSeenConnected)
            {
                hasSeenConnected = false;
                collapsed = false;
            }

            if (connected)
            {
                Rect status = new Rect(12f, Screen.height - 58f,
                    Mathf.Min(360f, Screen.width - 170f), 44f);
                string sessionStatus = manager.IsHost ? "ВИ — HOST" :
                    manager.IsServer ? "ВИДІЛЕНИЙ СЕРВЕР" : "ПІДКЛЮЧЕНО ДО СЕРВЕРА";
                if (manager.IsServer && session != null)
                    sessionStatus += "  •  ГРАВЦІ " + session.ConnectedPlayerCount + "/" + session.MaxPlayers;
                GUI.Box(status, sessionStatus);
                if (GUI.Button(new Rect(Screen.width - 152f, Screen.height - 58f, 140f, 44f), "ВІДКЛЮЧИТИСЬ"))
                    manager.Shutdown();

                if (collapsed)
                {
                    if (GUI.Button(new Rect(Screen.width - 210f, 12f, 198f, 42f),
                        "ВИБІР БІЙЦЯ / ЗБРОЇ")) collapsed = false;
                    return;
                }
                if (GUI.Button(new Rect(Screen.width - 112f, 12f, 100f, 42f), "ЗАКРИТИ"))
                {
                    collapsed = true;
                    return;
                }

                NetworkObject player = manager.LocalClient != null ? manager.LocalClient.PlayerObject : null;
                if (player != null && player.IsSpawned)
                {
                    float selectionX = Mathf.Max(12f, (Screen.width - 300f) * 0.5f);
                    NetworkFactionSelection faction = player.GetComponent<NetworkFactionSelection>();
                    NetworkSoldierVisuals visuals = player.GetComponent<NetworkSoldierVisuals>();
                    Rect selection = new Rect(selectionX, 72f, 300f, 158f);
                    GUI.Box(selection, "ВИБІР ПІДРОЗДІЛУ / БІЙЦЯ");
                    if (faction != null)
                    {
                        if (GUI.Button(new Rect(selectionX + 10f, 104f, 88f, 42f), "ЗСУ")) faction.SelectZsu();
                        if (GUI.Button(new Rect(selectionX + 104f, 104f, 88f, 42f), "СБУ")) faction.SelectSbu();
                        if (GUI.Button(new Rect(selectionX + 198f, 104f, 88f, 42f), "ОКУПАНТИ")) faction.SelectOccupier();
                    }
                    if (visuals != null)
                    {
                        if (GUI.Button(new Rect(selectionX + 10f, 158f, 136f, 42f), "ЧОЛОВІК"))
                            visuals.RequestBodyType(SoldierBodyType.Male);
                        if (GUI.Button(new Rect(selectionX + 154f, 158f, 136f, 42f), "ЖІНКА"))
                            visuals.RequestBodyType(SoldierBodyType.Female);
                    }

                    NetworkInfantryWeapon loadout = player.GetComponent<NetworkInfantryWeapon>();
                    Rect weaponsPanel = new Rect(selectionX, 240f, 300f, 112f);
                    GUI.Box(weaponsPanel, "ВИБІР ЗБРОЇ");
                    if (loadout != null)
                    {
                        if (GUI.Button(new Rect(selectionX + 10f, 276f, 88f, 42f), "АВТОМАТ"))
                            loadout.RequestWeaponClass(InfantryWeaponClass.AssaultRifle);
                        if (GUI.Button(new Rect(selectionX + 104f, 276f, 88f, 42f), "DMR"))
                            loadout.RequestWeaponClass(InfantryWeaponClass.Marksman);
                        if (GUI.Button(new Rect(selectionX + 198f, 276f, 88f, 42f), "ДРОБОВИК"))
                            loadout.RequestWeaponClass(InfantryWeaponClass.Shotgun);
                    }
                }
                return;
            }

            if (collapsed)
            {
                if (GUI.Button(new Rect(12f, 12f, 170f, 46f), "МЕРЕЖЕВА ГРА"))
                    collapsed = false;
                return;
            }

            float width = Mathf.Min(430f, Screen.width - 28f);
            float height = Mathf.Min(500f, Screen.height - 20f);
            Rect panel = new Rect((Screen.width - width) * 0.5f,
                Mathf.Max(10f, (Screen.height - height) * 0.5f), width, height);
            GUI.Box(panel, "НЕЗЛАМНИЙ РУБІЖ — ОНЛАЙН");

            GUI.Label(new Rect(panel.x + 18f, panel.y + 42f, width - 36f, 24f), "IP-АДРЕСА СЕРВЕРА");
            serverAddress = GUI.TextField(new Rect(panel.x + 18f, panel.y + 68f, width - 36f, 42f), serverAddress);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 116f, 70f, 24f), "ПОРТ");
            portText = GUI.TextField(new Rect(panel.x + 88f, panel.y + 112f, 100f, 38f), portText);
            GUI.Label(new Rect(panel.x + 210f, panel.y + 116f, 92f, 24f), "ГРАВЦІ 2–128");
            capacityText = GUI.TextField(new Rect(panel.x + 306f, panel.y + 112f, 92f, 38f), capacityText);

            if (GUI.Button(new Rect(panel.x + 18f, panel.y + 160f, width - 36f, 44f), "СТВОРИТИ КІМНАТУ"))
                StartSession(true);
            if (GUI.Button(new Rect(panel.x + 18f, panel.y + 210f, width - 36f, 44f), "ПІДКЛЮЧИТИСЯ ЗА IP"))
                StartSession(false);

            GUI.Label(new Rect(panel.x + 18f, panel.y + 260f, width - 150f, 24f), message);
            GUI.enabled = !refreshingServers;
            if (GUI.Button(new Rect(panel.x + width - 132f, panel.y + 256f, 114f, 32f),
                refreshingServers ? "ОНОВЛЕННЯ..." : "ОНОВИТИ"))
                StartCoroutine(RefreshServers());
            GUI.enabled = true;

            float listTop = panel.y + 294f;
            float listHeight = Mathf.Max(34f, panel.height - 306f);
            GUI.Label(new Rect(panel.x + 18f, listTop, width - 36f, 22f), "ДОСТУПНІ ОНЛАЙН-СЕРВЕРИ");
            Rect viewport = new Rect(panel.x + 12f, listTop + 22f, width - 24f, Mathf.Max(12f, listHeight - 22f));
            float contentHeight = Mathf.Max(viewport.height, availableServers.Length * 38f);
            serverListScroll = GUI.BeginScrollView(viewport, serverListScroll,
                new Rect(0f, 0f, viewport.width - 18f, contentHeight));
            for (int i = 0; i < availableServers.Length; i++)
            {
                ServerListing server = availableServers[i];
                if (server == null) continue;
                float rowY = i * 38f;
                bool joinable = !string.IsNullOrWhiteSpace(server.host) &&
                    server.port > 0 && server.port <= 65535 &&
                    server.players >= 0 && server.maxPlayers >= 2 &&
                    server.players < server.maxPlayers;
                string label = server.name + "  " + server.players + "/" + server.maxPlayers +
                    "  •  " + server.region + "  •  " + server.host + ":" + server.port +
                    (joinable ? "" : "  •  ЗАПОВНЕНИЙ / НЕДОСТУПНИЙ");
                GUI.enabled = joinable;
                if (GUI.Button(new Rect(0f, rowY, viewport.width - 22f, 34f), label))
                {
                    serverAddress = server.host;
                    portText = server.port.ToString();
                    StartSession(false);
                }
                GUI.enabled = true;
            }
            GUI.EndScrollView();
        }

        private IEnumerator RefreshServers()
        {
            string api = AccountAuthController.ServiceUrl;
            if (string.IsNullOrWhiteSpace(api) || !api.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                message = "Налаштуйте HTTPS-сервіс авторизації.";
                yield break;
            }
            refreshingServers = true;
            nextServerRefreshTime = Time.unscaledTime + 30f;
            using (UnityWebRequest request = UnityWebRequest.Get(api.TrimEnd('/') + "/servers"))
            {
                request.timeout = 12;
                yield return request.SendWebRequest();
                refreshingServers = false;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    message = "Не вдалося отримати список серверів.";
                    yield break;
                }
                ServerListResponse response;
                try { response = JsonUtility.FromJson<ServerListResponse>(request.downloadHandler.text); }
                catch { response = null; }
                availableServers = response != null && response.servers != null
                    ? response.servers : Array.Empty<ServerListing>();
                Array.Sort(availableServers, (a, b) =>
                {
                    bool aValid = a != null && !string.IsNullOrWhiteSpace(a.host) &&
                        a.port > 0 && a.port <= 65535 && a.players >= 0 && a.maxPlayers >= 2 &&
                        a.players < a.maxPlayers;
                    bool bValid = b != null && !string.IsNullOrWhiteSpace(b.host) &&
                        b.port > 0 && b.port <= 65535 && b.players >= 0 && b.maxPlayers >= 2 &&
                        b.players < b.maxPlayers;
                    if (aValid != bValid) return aValid ? -1 : 1;
                    if (a == null || b == null) return a == null ? (b == null ? 0 : 1) : -1;
                    return b.players.CompareTo(a.players);
                });
                message = availableServers.Length == 0
                    ? "Зараз немає активних публічних кімнат."
                    : "Знайдено серверів: " + availableServers.Length;
                serverListScroll = Vector2.zero;
            }
        }

        [Serializable] private sealed class ServerListResponse { public ServerListing[] servers; }
        [Serializable] private sealed class ServerListing
        {
            public string id;
            public string name;
            public string host;
            public int port;
            public int players;
            public int maxPlayers;
            public string map;
            public string region;
        }

        private void EnsureNetworkCallbacks(NetworkManager manager)
        {
            if (subscribedManager == manager) return;
            if (subscribedManager != null)
            {
                subscribedManager.OnClientConnectedCallback -= OnClientConnected;
                subscribedManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            subscribedManager = manager;
            if (subscribedManager != null)
            {
                subscribedManager.OnClientConnectedCallback += OnClientConnected;
                subscribedManager.OnClientDisconnectCallback += OnClientDisconnected;
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            NetworkManager manager = subscribedManager;
            if (manager == null || manager.LocalClientId != clientId) return;
            message = "ПІДКЛЮЧЕНО ДО СЕРВЕРА. Приємної гри!";
            collapsed = true;
        }

        private void OnClientDisconnected(ulong clientId)
        {
            NetworkManager manager = subscribedManager;
            if (manager == null || manager.LocalClientId != clientId) return;
            message = "З'єднання розірвано. Перевірте IP-адресу, UDP-порт і доступність сервера.";
            collapsed = false;
            hasSeenConnected = false;
        }

        private void OnDestroy()
        {
            if (subscribedManager == null) return;
            subscribedManager.OnClientConnectedCallback -= OnClientConnected;
            subscribedManager.OnClientDisconnectCallback -= OnClientDisconnected;
            subscribedManager = null;
        }

        private void StartSession(bool host)
        {
            if (session == null)
            {
                message = "Помилка: OnlineSessionController не знайдено.";
                return;
            }
            if (!host && string.IsNullOrWhiteSpace(serverAddress))
            {
                message = "Введіть IP-адресу комп’ютера або сервера, де створено кімнату.";
                return;
            }
            if (!ushort.TryParse(portText, out ushort port) || port == 0)
            {
                message = "Неправильний порт.";
                return;
            }
            session.SetServerAddress(serverAddress, port);
            if (host)
            {
                if (!int.TryParse(capacityText, out int requestedCapacity) || requestedCapacity < 2 || requestedCapacity > 128)
                {
                    message = "Кількість гравців має бути від 2 до 128.";
                    return;
                }
                maxPlayers = requestedCapacity;
                session.SetMaxPlayers(maxPlayers);
            }
            bool started = host ? session.StartHost() : session.StartClient();
            message = started
                ? (host ? "Кімнату створено на цьому пристрої. Іншим гравцям потрібна IP-адреса хоста та доступний UDP-порт."
                        : "Запит на підключення надіслано на " + serverAddress + ":" + port + ".")
                : "Не вдалося запустити мережеву сесію. Перевірте конфігурацію сервера.";
        }
    }
}
