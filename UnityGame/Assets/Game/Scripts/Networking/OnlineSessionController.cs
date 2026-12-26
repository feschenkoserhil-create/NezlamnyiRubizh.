using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using System.Text;
using System;
using System.Collections;
using UnityEngine.Networking;
using NezlamnyiRubizh.Accounts;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>Online-only session entry point for listen-host, dedicated server and remote client.</summary>
    public sealed class OnlineSessionController : MonoBehaviour
    {
        [SerializeField] private string address = "";
        [SerializeField] private ushort port = 7777;
        [SerializeField, Range(2, 128)] private int maxPlayers = 128;

        public bool StartHost()
        {
            if (!TryGetNetwork(out var manager, out var transport)) return false;
            if (!TryGetAuthToken(out string token)) return false;
            ConfigureServer(manager);
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(token);
            // The host's local client uses loopback; the server socket binds all interfaces.
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            return manager.StartHost();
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
            transport.SetConnectionData(address.Trim(), port);
            return manager.StartClient();
        }

        public void SetServerAddress(string host, ushort serverPort)
        {
            address = string.IsNullOrWhiteSpace(host) ? "" : host.Trim();
            port = serverPort;
        }

        public void SetMaxPlayers(int requestedMaxPlayers) => maxPlayers = Mathf.Clamp(requestedMaxPlayers, 2, 128);
        public int MaxPlayers => maxPlayers;
        public ushort ServerPort => port;
        public int ConnectedPlayerCount => NetworkManager.Singleton != null
            ? NetworkManager.Singleton.ConnectedClientsIds.Count : 0;

        private void ConfigureServer(NetworkManager manager)
        {
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.MaxConnectedClients = maxPlayers;
            manager.ConnectionApprovalCallback -= ApproveConnection;
            manager.ConnectionApprovalCallback += ApproveConnection;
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
                int connected = manager != null ? manager.ConnectedClientsIds.Count : maxPlayers;
                int pending = manager != null ? manager.PendingClients.Count : maxPlayers;
                bool requestAlreadyPending = manager != null &&
                    manager.PendingClients.ContainsKey(clientNetworkId);
                int pendingIncludingRequest = pending + (requestAlreadyPending ? 0 : 1);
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
                    Debug.Log("[OnlineAuth] Authenticated online player: " + result.userId);
            }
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
            if (manager != null) manager.ConnectionApprovalCallback -= ApproveConnection;
        }
    }
}