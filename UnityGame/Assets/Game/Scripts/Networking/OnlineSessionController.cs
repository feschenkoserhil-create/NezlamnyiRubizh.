using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using System.Text;
using NezlamnyiRubizh.Accounts;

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

        public void SetMaxPlayers(int requestedMaxPlayers) => maxPlayers = Mathf.Clamp(requestedMaxPlayers, 2, 100);
        public int MaxPlayers => maxPlayers;
        public int ConnectedPlayerCount => NetworkManager.Singleton != null
            ? NetworkManager.Singleton.ConnectedClientsIds.Count : 0;

        private void ConfigureServer(NetworkManager manager)
        {
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback -= ApproveConnection;
            manager.ConnectionApprovalCallback += ApproveConnection;
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            if (!OnlineAccountToken.Validate(request.Payload, out string accountId, out string authReason))
            {
                response.Approved = false;
                response.CreatePlayerObject = false;
                response.Pending = false;
                response.Reason = authReason;
                Debug.LogWarning("[OnlineAuth] Rejected unauthenticated connection.");
                return;
            }

            NetworkManager manager = NetworkManager.Singleton;
            int connected = manager != null ? manager.ConnectedClientsIds.Count : maxPlayers;
            int pending = manager != null ? manager.PendingClients.Count : 0;
            response.Approved = connected + pending < maxPlayers;
            response.CreatePlayerObject = response.Approved;
            response.Pending = false;
            if (!response.Approved) response.Reason = "Сервер заповнений. Спробуйте іншу кімнату.";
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