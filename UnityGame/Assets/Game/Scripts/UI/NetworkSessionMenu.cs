using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.UI
{
    /// <summary>Mobile-ready entry screen for listen-host and remote client sessions.</summary>
    public sealed class NetworkSessionMenu : MonoBehaviour
    {
        [SerializeField] private OnlineSessionController session;
        [SerializeField] private string serverAddress = "";
        [SerializeField] private string portText = "7777";
        [SerializeField, Range(2, 100)] private int maxPlayers = 100;
        private string capacityText = "100";
        private string message = "Оберіть створення кімнати або підключення.";
        private bool collapsed;
        private bool hasSeenConnected;
        private NetworkManager subscribedManager;

        private void Awake()
        {
            if (session == null) session = FindFirstObjectByType<OnlineSessionController>();
        }

        private void OnGUI()
        {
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

            DrawLobbyPanel();
        }

        private void DrawLobbyPanel()
        {
            // Keep every control inside the panel on narrow Android screens.
            float width = Mathf.Min(430f, Screen.width - 28f);
            const float height = 352f;
            Rect panel = new Rect((Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f, width, height);
            GUI.Box(panel, "НЕЗЛАМНИЙ РУБІЖ — ОНЛАЙН");

            float left = panel.x + 18f;
            float innerWidth = width - 36f;
            float top = panel.y + 42f;

            GUI.Label(new Rect(left, top, innerWidth, 22f),
                "IP-АДРЕСА СЕРВЕРА (ДЛЯ ПІДКЛЮЧЕННЯ)");
            serverAddress = GUI.TextField(
                new Rect(left, top + 22f, innerWidth, 40f), serverAddress);

            float gap = 12f;
            float columnWidth = (innerWidth - gap) * 0.5f;
            float rowY = top + 70f;
            GUI.Label(new Rect(left, rowY, columnWidth, 22f), "ПОРТ");
            GUI.Label(new Rect(left + columnWidth + gap, rowY, columnWidth, 22f),
                "КІЛЬКІСТЬ ГРАВЦІВ");
            portText = GUI.TextField(
                new Rect(left, rowY + 22f, columnWidth, 38f), portText);
            capacityText = GUI.TextField(
                new Rect(left + columnWidth + gap, rowY + 22f, columnWidth, 38f),
                capacityText);

            if (GUI.Button(new Rect(left, top + 174f, innerWidth, 46f),
                "СТВОРИТИ КІМНАТУ"))
                StartSession(true);
            if (GUI.Button(new Rect(left, top + 228f, innerWidth, 46f),
                "ПІДКЛЮЧИТИСЯ"))
                StartSession(false);

            GUI.Label(new Rect(left, top + 282f, innerWidth, 48f), message);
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
                if (!int.TryParse(capacityText, out int requestedCapacity) ||
                    requestedCapacity < 2 || requestedCapacity > 100)
                {
                    message = "Кількість гравців має бути від 2 до 100.";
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
