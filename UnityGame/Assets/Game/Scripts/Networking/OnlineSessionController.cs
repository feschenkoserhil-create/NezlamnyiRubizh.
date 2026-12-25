using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>
    /// Session entry point for listen-host, dedicated server and client.
    /// A configured NetworkManager and registered player prefab are still required.
    /// The admission limit is a hard ceiling, not a promise of tested server capacity.
    /// </summary>
    public sealed class OnlineSessionController : MonoBehaviour
    {
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [SerializeField, Range(2, 100)] private int maxPlayers = 100;

        public bool StartHost()
        {
            if (!TryGetNetwork(out var manager, out var transport)) return false;
            ConfigureServer(manager);
            // Bind all server interfaces so another phone/PC can reach this host over LAN.
            transport.SetConnectionData(address, port, "0.0.0.0");
            return manager.StartHost();
        }

        /// <summary>Starts a headless-capable dedicated server process without a local player.</summary>
        public bool StartDedicatedServer()
        {
            if (!TryGetNetwork(out var manager, out var transport)) return false;
            ConfigureServer(manager);
            // Dedicated server must listen on every interface, not loopback only.
            transport.SetConnectionData(address, port, "0.0.0.0");
            return manager.StartServer();
        }

        public bool StartClient()
        {
            if (!TryGetNetwork(out var manager, out var transport)) return false;
            transport.SetConnectionData(address, port);
            return manager.StartClient();
        }

        public void SetServerAddress(string host, ushort serverPort)
        {
            address = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            port = serverPort;
        }

        /// <summary>
        /// Sets the admission ceiling before a host/server starts. This is a safety
        /// limit only; actual stable capacity still requires device and network load tests.
        /// </summary>
        public void SetMaxPlayers(int requestedMaxPlayers)
        {
            maxPlayers = Mathf.Clamp(requestedMaxPlayers, 2, 100);
        }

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
            NetworkManager manager = NetworkManager.Singleton;
            int connected = manager != null ? manager.ConnectedClientsIds.Count : maxPlayers;
            int pending = manager != null ? manager.PendingClients.Count : 0;

            // PendingClients includes connections accepted by the transport but not
            // yet synchronized, preventing simultaneous approvals from overshooting.
            response.Approved = connected + pending < maxPlayers;
            response.CreatePlayerObject = response.Approved;
            response.Pending = false;
            if (!response.Approved)
                response.Reason = "Сервер заповнений. Спробуйте іншу кімнату.";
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
                manager.ConnectionApprovalCallback -= ApproveConnection;
        }
    }
}
