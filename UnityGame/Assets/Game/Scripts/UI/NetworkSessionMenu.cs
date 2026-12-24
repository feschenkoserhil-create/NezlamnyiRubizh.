using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.UI
{
    /// <summary>Minimal mobile-ready entry screen for listen-host and remote client sessions.</summary>
    public sealed class NetworkSessionMenu : MonoBehaviour
    {
        [SerializeField] private OnlineSessionController session;
        [SerializeField] private string serverAddress = "127.0.0.1";
        [SerializeField] private string portText = "7777";
        private string message = "Оберіть створення кімнати або підключення.";
        private bool collapsed;

        private void Awake()
        {
            if (session == null) session = FindFirstObjectByType<OnlineSessionController>();
        }

        private void OnGUI()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && (manager.IsClient || manager.IsServer))
            {
                Rect status = new Rect(12f, Screen.height - 58f, 360f, 44f);
                GUI.Box(status, manager.IsHost ? "Ви — HOST" :
                    manager.IsServer ? "Виділений сервер" : "ПІДКЛЮЧЕНО ДО СЕРВЕРА");
                if (GUI.Button(new Rect(Screen.width - 152f, Screen.height - 58f, 140f, 44f), "ВІДКЛЮЧИТИСЬ"))
                    manager.Shutdown();

                NetworkObject player = manager.LocalClient != null ? manager.LocalClient.PlayerObject : null;
                if (player != null && player.IsSpawned)
                {
                    NetworkFactionSelection faction = player.GetComponent<NetworkFactionSelection>();
                    NetworkSoldierVisuals visuals = player.GetComponent<NetworkSoldierVisuals>();
                    Rect selection = new Rect(12f, 72f, 300f, 158f);
                    GUI.Box(selection, "ВИБІР ПІДРОЗДІЛУ / БІЙЦЯ");
                    if (faction != null)
                    {
                        if (GUI.Button(new Rect(22f, 104f, 88f, 42f), "ЗСУ")) faction.SelectZsu();
                        if (GUI.Button(new Rect(116f, 104f, 88f, 42f), "СБУ")) faction.SelectSbu();
                        if (GUI.Button(new Rect(210f, 104f, 88f, 42f), "ОКУПАНТИ")) faction.SelectOccupier();
                    }
                    if (visuals != null)
                    {
                        if (GUI.Button(new Rect(22f, 158f, 136f, 42f), "ЧОЛОВІК"))
                            visuals.RequestBodyType(SoldierBodyType.Male);
                        if (GUI.Button(new Rect(162f, 158f, 136f, 42f), "ЖІНКА"))
                            visuals.RequestBodyType(SoldierBodyType.Female);
                    }

                    NetworkInfantryWeapon loadout = player.GetComponent<NetworkInfantryWeapon>();
                    Rect weaponsPanel = new Rect(12f, 240f, 300f, 112f);
                    GUI.Box(weaponsPanel, "ВИБІР ЗБРОЇ");
                    if (loadout != null)
                    {
                        if (GUI.Button(new Rect(22f, 276f, 88f, 42f), "АВТОМАТ"))
                            loadout.RequestWeaponClass(InfantryWeaponClass.AssaultRifle);
                        if (GUI.Button(new Rect(116f, 276f, 88f, 42f), "DMR"))
                            loadout.RequestWeaponClass(InfantryWeaponClass.Marksman);
                        if (GUI.Button(new Rect(210f, 276f, 88f, 42f), "ДРОБОВИК"))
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
            float height = 300f;
            Rect panel = new Rect((Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f, width, height);
            GUI.Box(panel, "НЕЗЛАМНИЙ РУБІЖ — ОНЛАЙН");

            GUI.Label(new Rect(panel.x + 18f, panel.y + 42f, width - 36f, 24f), "IP-АДРЕСА СЕРВЕРА");
            serverAddress = GUI.TextField(new Rect(panel.x + 18f, panel.y + 68f, width - 36f, 42f), serverAddress);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 116f, 90f, 24f), "ПОРТ");
            portText = GUI.TextField(new Rect(panel.x + 108f, panel.y + 112f, 100f, 38f), portText);

            if (GUI.Button(new Rect(panel.x + 18f, panel.y + 160f, width - 36f, 48f), "СТВОРИТИ КІМНАТУ"))
                StartSession(true);
            if (GUI.Button(new Rect(panel.x + 18f, panel.y + 216f, width - 36f, 48f), "ПІДКЛЮЧИТИСЯ"))
                StartSession(false);

            GUI.Label(new Rect(panel.x + 18f, panel.y + 270f, width - 36f, 24f), message);
        }

        private void StartSession(bool host)
        {
            if (session == null)
            {
                message = "Помилка: OnlineSessionController не знайдено.";
                return;
            }
            if (!ushort.TryParse(portText, out ushort port) || port == 0)
            {
                message = "Неправильний порт.";
                return;
            }
            session.SetServerAddress(serverAddress, port);
            bool started = host ? session.StartHost() : session.StartClient();
            message = started
                ? (host ? "Кімнату створено. Для інших пристроїв потрібна доступна адреса сервера."
                        : "Запит на підключення надіслано.")
                : "Не вдалося запустити мережеву сесію. Перевірте конфігурацію сервера.";
        }
    }
}
