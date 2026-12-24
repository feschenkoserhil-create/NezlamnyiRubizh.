using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>
    /// Small session entry point. A configured NetworkManager and player prefab are
    /// required in the eventual game scene; this script deliberately does not fake
    /// multiplayer or claim that internet hosting is already deployed.
    /// </summary>
    public sealed class OnlineSessionController : MonoBehaviour
    {
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;

        public bool StartHost()
        {
            if (!TryGetNetwork(out var manager, out var transport)) return false;
            transport.SetConnectionData(address, port);
            return manager.StartHost();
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

        private static bool TryGetNetwork(out NetworkManager manager, out UnityTransport transport)
        {
            manager = NetworkManager.Singleton;
            transport = manager != null ? manager.GetComponent<UnityTransport>() : null;
            if (manager != null && transport != null) return true;
            Debug.LogError("Online session is not configured: add NetworkManager + UnityTransport and a network player prefab to the game scene.");
            return false;
        }
    }
}
