using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System;
using System.Collections;
using Unity.Netcode;
using NezlamnyiRubizh.Accounts;
using NezlamnyiRubizh.Networking;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Online session panel. Joining requires a real server address; loopback is never prefilled.</summary>
    public sealed class OnlineConnectionPanel : MonoBehaviour
    {
        [SerializeField] private OnlineSessionController session;
        private InputField addressField;
        private InputField capacityField;
        private Text statusText;
        private Text serverListText;
        private Button refreshServersButton;
        private bool refreshingServers;

        private void Awake()
        {
            if (session == null) session = FindFirstObjectByType<OnlineSessionController>();
            BuildPanel();
            RefreshStatus();
        }

        private void Update()
        {
            if (statusText == null || NetworkManager.Singleton == null) return;
            var manager = NetworkManager.Singleton;
            if (!manager.IsListening) return;
            statusText.text = manager.IsServer
                ? "СЕРВЕР АКТИВНИЙ · " + manager.ConnectedClientsIds.Count + "/" + (session != null ? session.MaxPlayers : 100)
                : manager.IsConnectedClient ? "ПІДКЛЮЧЕНО ДО СЕРВЕРА" : "ПІДКЛЮЧЕННЯ...";
        }

        private void BuildPanel()
        {
            var panel = new GameObject("ONLINE_CONNECTION_PANEL", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -18f);
            rect.sizeDelta = new Vector2(620f, 318f);
            panel.GetComponent<Image>().color = new Color(0.035f, 0.055f, 0.05f, 0.88f);

            statusText = MakeText(panel.transform, "НЕ ПІДКЛЮЧЕНО · ПОТРІБЕН ОНЛАЙН-СЕРВЕР",
                new Vector2(0f, -20f), new Vector2(580f, 30f), 20);
            addressField = MakeInput(panel.transform, "ПУБЛІЧНА IP-АДРЕСА СЕРВЕРА",
                new Vector2(0f, -58f), new Vector2(580f, 44f));
            addressField.text = string.Empty;
            capacityField = MakeInput(panel.transform, "МІСЦЬ 2–100",
                new Vector2(210f, -112f), new Vector2(150f, 40f));
            capacityField.text = "100";
            MakeButton(panel.transform, "СТВОРИТИ HOST-КІМНАТУ", new Vector2(-145f, -165f), StartHost);
            MakeButton(panel.transform, "ПІДКЛЮЧИТИСЯ", new Vector2(145f, -165f), JoinServer);
            refreshServersButton = MakeButton(panel.transform, "ОНОВИТИ СПИСОК СЕРВЕРІВ",
                new Vector2(0f, -214f), RefreshServers);
            serverListText = MakeText(panel.transform, "НАТИСНІТЬ «ОНОВИТИ СПИСОК СЕРВЕРІВ»",
                new Vector2(0f, -270f), new Vector2(580f, 56f), 16);
            serverListText.alignment = TextAnchor.MiddleCenter;
        }

        private void StartHost()
        {
            if (session == null) { SetStatus("ПОМИЛКА: НЕМАЄ МЕРЕЖЕВОГО КОНТРОЛЕРА"); return; }
            if (!int.TryParse(capacityField.text, out int capacity) || capacity < 2 || capacity > 100)
            {
                SetStatus("ЛІМІТ ГРАВЦІВ МАЄ БУТИ ВІД 2 ДО 100");
                return;
            }
            session.SetMaxPlayers(capacity);
            SetStatus(session.StartHost()
                ? "HOST-КІМНАТА ЗАПУЩЕНА · UDP 7777 · ДЛЯ ІНТЕРНЕТУ ПОТРІБЕН ПУБЛІЧНИЙ СЕРВЕР/ПОРТ-ФОРВАРДИНГ"
                : "НЕ ВДАЛОСЯ СТВОРИТИ HOST-КІМНАТУ");
        }

        private void JoinServer()
        {
            if (session == null) { SetStatus("ПОМИЛКА: НЕМАЄ МЕРЕЖЕВОГО КОНТРОЛЕРА"); return; }
            string host = addressField.text.Trim();
            if (string.IsNullOrWhiteSpace(host) || host == "127.0.0.1" || host.Equals("localhost", System.StringComparison.OrdinalIgnoreCase))
            {
                SetStatus("ВКАЖІТЬ ЗОВНІШНЮ IP-АДРЕСУ АБО ДОМЕН ПУБЛІЧНОГО СЕРВЕРА");
                return;
            }
            session.SetServerAddress(host, 7777);
            SetStatus(session.StartClient() ? "НАДСИЛАЄМО ЗАПИТ НА ПІДКЛЮЧЕННЯ..." : "НЕ ВДАЛОСЯ ПОЧАТИ ПІДКЛЮЧЕННЯ");
        }

        private void RefreshServers()
        {
            if (refreshingServers) return;
            if (string.IsNullOrWhiteSpace(AccountAuthController.ServiceUrl) ||
                !AccountAuthController.ServiceUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (serverListText != null) serverListText.text = "СПИСОК СЕРВЕРІВ ПОТРЕБУЄ НАЛАШТОВАНОГО HTTPS API";
                return;
            }
            StartCoroutine(LoadServers());
        }

        private IEnumerator LoadServers()
        {
            refreshingServers = true;
            if (refreshServersButton != null) refreshServersButton.interactable = false;
            if (serverListText != null) serverListText.text = "ШУКАЄМО АКТИВНІ СЕРВЕРИ...";
            string url = AccountAuthController.ServiceUrl.TrimEnd('/') + "/servers";
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    if (serverListText != null) serverListText.text = "НЕ ВДАЛОСЯ ОТРИМАТИ СПИСОК: " + request.error;
                }
                else
                {
                    ServerListResponse response = null;
                    try { response = JsonUtility.FromJson<ServerListResponse>(request.downloadHandler.text); }
                    catch { response = null; }
                    ServerInfo[] servers = response != null && response.servers != null
                        ? response.servers : Array.Empty<ServerInfo>();
                    if (servers.Length == 0)
                    {
                        if (serverListText != null) serverListText.text = "ЗАРАЗ НЕМАЄ АКТИВНИХ ПУБЛІЧНИХ КІМНАТ";
                    }
                    else
                    {
                        Array.Sort(servers, (a, b) => (a.players >= a.maxPlayers ? 1 : 0)
                            .CompareTo(b.players >= b.maxPlayers ? 1 : 0));
                        ServerInfo selected = servers[0];
                        if (serverListText != null)
                        {
                            serverListText.text = selected.name + " · " + selected.players + "/" +
                                selected.maxPlayers + " · " + selected.map + " · " + selected.region;
                            if (servers.Length > 1)
                                serverListText.text += "\nЩЕ АКТИВНИХ КІМНАТ: " + (servers.Length - 1) +
                                    " · ПЕРШИЙ СЕРВЕР ВИБРАНО";
                        }
                        if (addressField != null) addressField.text = selected.host;
                        if (session != null) session.SetServerAddress(selected.host, (ushort)Mathf.Clamp(selected.port, 1, 65535));
                    }
                }
            }
            refreshingServers = false;
            if (refreshServersButton != null) refreshServersButton.interactable = true;
        }

        [Serializable] private sealed class ServerListResponse { public ServerInfo[] servers; }
        [Serializable] private sealed class ServerInfo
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

        private void RefreshStatus()
        {
            if (statusText != null) SetStatus(NetworkManager.Singleton != null &&
                NetworkManager.Singleton.IsListening ? "МЕРЕЖА АКТИВНА" : "НЕ ПІДКЛЮЧЕНО");
        }

        private void SetStatus(string value)
        {
            if (statusText != null) statusText.text = value;
        }

        private static InputField MakeInput(Transform parent, string placeholder, Vector2 position, Vector2 size)
        {
            var go = new GameObject("SERVER_ADDRESS", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(0.16f, 0.19f, 0.17f, 1f);
            Text text = MakeText(go.transform, "", Vector2.zero, size - new Vector2(20f, 8f), 22);
            text.alignment = TextAnchor.MiddleLeft;
            Text hint = MakeText(go.transform, placeholder, Vector2.zero, size - new Vector2(20f, 8f), 18);
            hint.color = new Color(0.72f, 0.76f, 0.72f, 0.7f);
            hint.alignment = TextAnchor.MiddleLeft;
            var input = go.GetComponent<InputField>();
            input.textComponent = text;
            input.placeholder = hint;
            input.targetGraphic = go.GetComponent<Image>();
            input.contentType = InputField.ContentType.Standard;
            return input;
        }

        private static Button MakeButton(Transform parent, string caption, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(270f, 44f);
            go.GetComponent<Image>().color = new Color(0.20f, 0.30f, 0.23f, 1f);
            Button button = go.GetComponent<Button>();
            button.onClick.AddListener(action);
            Text label = MakeText(go.transform, caption, Vector2.zero, new Vector2(260f, 40f), 19);
            label.raycastTarget = false;
            return button;
        }

        private static Text MakeText(Transform parent, string value, Vector2 position, Vector2 size, int fontSize)
        {
            var go = new GameObject("TEXT", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = value;
            return text;
        }
    }
}