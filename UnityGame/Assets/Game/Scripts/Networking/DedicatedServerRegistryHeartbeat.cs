using System;
using System.Collections;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Networking;
using NezlamnyiRubizh.Accounts;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>Publishes a live dedicated room to the account API server browser.</summary>
    public sealed class DedicatedServerRegistryHeartbeat : MonoBehaviour
    {
        [SerializeField] private OnlineSessionController session;
        private string serverId;
        private string publicAddress;
        private string registrationKey;
        private string serverName;
        private string region;
        private ushort publicPort;
        private bool heartbeatStarted;

        private void Awake()
        {
            if (session == null) session = GetComponent<OnlineSessionController>();
            serverId = Environment.GetEnvironmentVariable("NR_SERVER_ID");
            if (string.IsNullOrWhiteSpace(serverId)) serverId = Guid.NewGuid().ToString("N");
            publicAddress = Environment.GetEnvironmentVariable("NR_SERVER_PUBLIC_ADDRESS") ?? "";
            registrationKey = Environment.GetEnvironmentVariable("NR_SERVER_REGISTRATION_KEY") ?? "";
            serverName = Environment.GetEnvironmentVariable("NR_SERVER_NAME") ?? "Незламний рубіж — Україна";
            region = Environment.GetEnvironmentVariable("NR_SERVER_REGION") ?? "EU";
            string portValue = Environment.GetEnvironmentVariable("NR_SERVER_PUBLIC_PORT");
            publicPort = ushort.TryParse(portValue, out ushort parsedPort) && parsedPort > 0
                ? parsedPort : (session != null ? session.ServerPort : (ushort)7777);
        }

        private void Update()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (heartbeatStarted || manager == null || !manager.IsServer) return;
            heartbeatStarted = true;
            StartCoroutine(PublishHeartbeatLoop());
        }

        private IEnumerator PublishHeartbeatLoop()
        {
            if (session == null || string.IsNullOrWhiteSpace(publicAddress) ||
                string.IsNullOrWhiteSpace(registrationKey) ||
                string.IsNullOrWhiteSpace(AccountAuthController.ServiceUrl))
            {
                Debug.LogWarning("[ServerBrowser] Configure NR_SERVER_PUBLIC_ADDRESS, NR_SERVER_REGISTRATION_KEY and NR_AUTH_API_URL to publish this room.");
                yield break;
            }

            while (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                var heartbeat = new Heartbeat
                {
                    id = serverId,
                    name = serverName,
                    host = publicAddress,
                    port = publicPort,
                    players = session.ConnectedPlayerCount,
                    maxPlayers = session.MaxPlayers,
                    map = "Тактична Україна",
                    region = region
                };
                string json = JsonUtility.ToJson(heartbeat);
                using (var request = new UnityWebRequest(
                    AccountAuthController.ServiceUrl.TrimEnd('/') + "/servers/heartbeat", "POST"))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("X-Server-Key", registrationKey);
                    request.timeout = 10;
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                        Debug.LogWarning("[ServerBrowser] Heartbeat failed: " + request.error);
                }
                yield return new WaitForSecondsRealtime(15f);
            }
        }

        [Serializable] private sealed class Heartbeat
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
    }
}
