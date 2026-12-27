using System;
using System.Collections;
using UnityEngine;
using Unity.Netcode;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>Starts the headless dedicated server after all scene NetworkManagers have awakened.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class DedicatedServerAutoStart : MonoBehaviour
    {
        [SerializeField] private OnlineSessionController session;
        [SerializeField] private ushort defaultPort = 7777;
        private bool serverModeRequested;
        private bool attempted;
        private ushort requestedPort;
        private int requestedMaxPlayers = 100;
        private bool useWebSockets;

        private void Awake()
        {
            if (session == null) session = GetComponent<OnlineSessionController>();
            string[] args = Environment.GetCommandLineArgs();
            requestedPort = defaultPort;
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--server", StringComparison.OrdinalIgnoreCase))
                    serverModeRequested = true;
                else if (string.Equals(arg, "--websocket", StringComparison.OrdinalIgnoreCase))
                    useWebSockets = true;
                else if (arg.StartsWith("--port=", StringComparison.OrdinalIgnoreCase) &&
                    ushort.TryParse(arg.Substring("--port=".Length), out ushort parsed) && parsed > 0)
                    requestedPort = parsed;
                else if (arg.StartsWith("--max-clients=", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(arg.Substring("--max-clients=".Length), out int parsedMax))
                    requestedMaxPlayers = Mathf.Clamp(parsedMax, 2, 100);
            }
        }

        private void Start()
        {
            if (serverModeRequested) StartCoroutine(StartDedicatedWhenReady());
        }

        private IEnumerator StartDedicatedWhenReady()
        {
            attempted = true;
            // NetworkManager may be on a later scene object. Wait until its Awake has run.
            for (int frame = 0; frame < 30 && NetworkManager.Singleton == null; frame++)
                yield return null;

            if (session == null)
            {
                Debug.LogError("Dedicated server requested but OnlineSessionController is missing.");
                Application.Quit(2);
                yield break;
            }
            if (NetworkManager.Singleton == null)
            {
                Debug.LogError("Dedicated server requested but NetworkManager did not initialize.");
                Application.Quit(2);
                yield break;
            }

            session.SetServerAddress("0.0.0.0", requestedPort);
            session.SetMaxPlayers(requestedMaxPlayers);
            session.SetWebSocketTransport(useWebSockets);
            Debug.Log("[Nezlamnyi Rubizh] Dedicated server admission limit: " + requestedMaxPlayers + " clients.");
            Debug.Log("[Nezlamnyi Rubizh] Transport protocol: " + (useWebSockets ? "WebSocket" : "UDP") + ".");
            if (!session.StartDedicatedServer())
            {
                Debug.LogError("Dedicated server failed to start on UDP port " + requestedPort + ".");
                Application.Quit(3);
            }
            else
            {
                Debug.Log("[Nezlamnyi Rubizh] Dedicated server listening on UDP " + requestedPort + ".");
            }
        }

        private void OnApplicationQuit()
        {
            if (!attempted) return;
            Debug.Log("[Nezlamnyi Rubizh] Dedicated server process stopping.");
        }
    }
}
