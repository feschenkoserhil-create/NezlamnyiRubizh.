using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using System.Text;
using System;
using System.Collections;
using UnityEngine.Networking;
using NezlamnyiRubizh.Accounts;

namespace NezlamnyiRubizh.Accounts
{
    /// <summary>Temporary server-only mapping from NGO connection IDs to verified JWTs.</summary>
    public static class AccountSessionTokenRegistry
    {
        private static readonly System.Collections.Generic.Dictionary<ulong, string> Tokens =
            new System.Collections.Generic.Dictionary<ulong, string>();
        private static readonly object Sync = new object();

        public static void Set(ulong clientId, string token)
        {
            lock (Sync) Tokens[clientId] = token ?? "";
        }

        public static bool TryGet(ulong clientId, out string token)
        {
            lock (Sync) return Tokens.TryGetValue(clientId, out token);
        }

        public static void Remove(ulong clientId)
        {
            lock (Sync) Tokens.Remove(clientId);
        }
    }
}

namespace NezlamnyiRubizh.Networking
{
    /// <summary>Online-only session entry point for listen-host, dedicated server and remote client.</summary>
    public sealed class OnlineSessionController : MonoBehaviour
    {
        [SerializeField] private string address = "";
        [SerializeField] private ushort port = 7777;
        [SerializeField, Range(2, 100)] private int maxPlayers = 100;

        public bool StartHost()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Debug.LogWarning("[Online] A browser cannot host a Unity Transport server. Join a dedicated WebSocket room instead.");
            return false;
#else
            if (!TryGetNetwork(out var manager, out var transport)) return false;
            if (!TryGetAuthToken(out string token)) return false;
            ConfigureServer(manager);
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(token);
            // The host's local client uses loopback; the server socket binds all interfaces.
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            return manager.StartHost();
#endif
        }

        public bool StartDedicatedServer()
        {
            if (!TryGetNetwork(out var manager, out var transport)) return false;
            ConfigureServer(manager);
            transport.SetConnectionData("0.0.0.0", port, "0.0.0.0");
            return manager.StartServer();
        }

        public bool StartClient()
        {
            if (string.IsNullOrWhiteSpace(address) ||
                address == "127.0.0.1" || address.Equals("localhost", System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError("Online client requires a reachable public server address; loopback is not a remote server.");
                return false;
            }
            if (!TryGetAuthToken(out string token)) return false;
            if (!TryGetNetwork(out var manager, out var transport)) return false;
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(token);
#if UNITY_WEBGL && !UNITY_EDITOR
            // Browsers cannot open UDP sockets. Unity Transport uses its WebSocket protocol for WebGL clients.
            transport.UseWebSockets = true;
            // Browser builds are served over HTTPS, so connect with WSS through the public TLS reverse proxy.
            transport.UseEncryption = true;
            transport.SetClientSecrets(address.Trim());
#endif
            transport.SetConnectionData(address.Trim(), port);
            return manager.StartClient();
        }

        public void SetWebSocketTransport(bool enabled)
        {
            if (!TryGetNetwork(out _, out var transport)) return;
            transport.UseWebSockets = enabled;
        }

        public void SetServerAddress(string host, ushort serverPort)
        {
            address = string.IsNullOrWhiteSpace(host) ? "" : host.Trim();
            port = serverPort;
        }

        public void SetMaxPlayers(int requestedMaxPlayers) => maxPlayers = Mathf.Clamp(requestedMaxPlayers, 2, 100);
        public int MaxPlayers => maxPlayers;
        public ushort ServerPort => port;
        public int ConnectedPlayerCount => NetworkManager.Singleton != null
            ? NetworkManager.Singleton.ConnectedClientsIds.Count : 0;

        private void ConfigureServer(NetworkManager manager)
        {
            // Apply the same configured room limit to NGO itself and the approval
            // callback. Approval-only limits can otherwise leave transport/session
            // capacity dependent on the prefab's inspector default.
            manager.NetworkConfig.MaxConnectedClients = maxPlayers;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback -= ApproveConnection;
            manager.ConnectionApprovalCallback += ApproveConnection;
            manager.OnClientDisconnectCallback -= HandleClientDisconnected;
            manager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            string token = request.Payload == null ? "" : Encoding.UTF8.GetString(request.Payload);
            if (string.IsNullOrWhiteSpace(token) || token.Length > 4096)
            {
                Reject(response, "Увійдіть в акаунт перед підключенням до сервера.");
                return;
            }

            if (string.IsNullOrWhiteSpace(AccountAuthController.ServiceUrl) ||
                !AccountAuthController.ServiceUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                Reject(response, "Сервер перевірки акаунтів недоступний.");
                return;
            }

            // NGO supports deferred approval. Verify the signed token with the HTTPS auth
            // service so no private signing secret is embedded in Android clients.
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Pending = true;
            StartCoroutine(VerifyAndApprove(token, response, request.ClientNetworkId));
        }

        private IEnumerator VerifyAndApprove(string token,
            NetworkManager.ConnectionApprovalResponse response, ulong clientNetworkId)
        {
            string api = AccountAuthController.ServiceUrl.TrimEnd('/');
            string json = JsonUtility.ToJson(new TokenVerificationRequest { token = token });
            using (var request = new UnityWebRequest(api + "/auth/verify", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 10;
                yield return request.SendWebRequest();

                TokenVerificationResponse result = null;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    try { result = JsonUtility.FromJson<TokenVerificationResponse>(request.downloadHandler.text); }
                    catch { result = null; }
                }

                NetworkManager manager = NetworkManager.Singleton;
                bool requestStillPending = manager != null &&
                    manager.PendingClients.ContainsKey(clientNetworkId);
                if (!requestStillPending)
                {
                    // The peer may have closed the socket while HTTPS account
                    // verification was in flight. Never approve a stale request.
                    response.Pending = false;
                    response.Approved = false;
                    response.CreatePlayerObject = false;
                    yield break;
                }

                int connected = manager.ConnectedClientsIds.Count;
                int pending = manager.PendingClients.Count;
                int pendingIncludingRequest = pending;
                bool authenticated = result != null && result.valid &&
                    !string.IsNullOrWhiteSpace(result.userId);
                bool capacityAvailable = connected + pendingIncludingRequest <= maxPlayers;

                response.Pending = false;
                response.Approved = authenticated && capacityAvailable;
                response.CreatePlayerObject = response.Approved;
                if (!authenticated)
                    response.Reason = "Не вдалося підтвердити акаунт. Увійдіть знову та повторіть спробу.";
                else if (!capacityAvailable)
                    response.Reason = "Сервер заповнений. Спробуйте іншу кімнату.";
                else
                {
                    AccountSessionTokenRegistry.Set(clientNetworkId, token);
                    Debug.Log("[OnlineAuth] Authenticated online player: " + result.userId);
                }
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            AccountSessionTokenRegistry.Remove(clientId);
        }

        private static void Reject(NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Pending = false;
            response.Reason = reason;
        }

        [Serializable] private sealed class TokenVerificationRequest { public string token; }
        [Serializable] private sealed class TokenVerificationResponse
        {
            public bool valid;
            public string userId;
            public string provider;
            public string displayName;
        }

        private static bool TryGetAuthToken(out string token)
        {
            token = AccountAuthController.AccessToken;
            if (!string.IsNullOrEmpty(token) && token.Length <= 4096) return true;
            Debug.LogWarning("[OnlineAuth] Sign in before creating or joining an online room.");
            return false;
        }

        private static bool TryGetNetwork(out NetworkManager manager, out UnityTransport transport)
        {
            manager = NetworkManager.Singleton;
            transport = manager != null ? manager.GetComponent<UnityTransport>() : null;
            if (manager != null && transport != null) return true;
            Debug.LogError("Online session is not configured: add NetworkManager + UnityTransport and a network player prefab to the game scene.");
            return false;
        }

        private void OnDestroy()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null)
            {
                manager.ConnectionApprovalCallback -= ApproveConnection;
                manager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }
    }
}