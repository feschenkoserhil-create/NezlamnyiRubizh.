using System;
using UnityEngine;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>Starts a headless dedicated server when launched with --server.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class DedicatedServerAutoStart : MonoBehaviour
    {
        [SerializeField] private OnlineSessionController session;
        [SerializeField] private ushort defaultPort = 7777;
        private bool attempted;

        private void Awake()
        {
            if (session == null) session = GetComponent<OnlineSessionController>();
            string[] args = Environment.GetCommandLineArgs();
            bool serverMode = false;
            ushort port = defaultPort;
            int maxPlayers = 100;
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--server", StringComparison.OrdinalIgnoreCase))
                    serverMode = true;
                else if (arg.StartsWith("--port=", StringComparison.OrdinalIgnoreCase) &&
                    ushort.TryParse(arg.Substring("--port=".Length), out ushort parsed) && parsed > 0)
                    port = parsed;
                else if (arg.StartsWith("--max-clients=", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(arg.Substring("--max-clients=".Length), out int parsedMax))
                    maxPlayers = Mathf.Clamp(parsedMax, 2, 100);
            }

            if (!serverMode) return;
            attempted = true;
            if (session == null)
            {
                Debug.LogError("Dedicated server requested but OnlineSessionController is missing.");
                Application.Quit(2);
                return;
            }

            session.SetServerAddress("127.0.0.1", port);
            session.SetMaxPlayers(maxPlayers);
            Debug.Log("[Nezlamnyi Rubizh] Dedicated server admission limit: " + maxPlayers + " clients.");
            if (!session.StartDedicatedServer())
            {
                Debug.LogError("Dedicated server failed to start on UDP port " + port + ".");
                Application.Quit(3);
            }
            else
            {
                Debug.Log("[Nezlamnyi Rubizh] Dedicated server listening on UDP " + port + ".");
            }
        }

        private void OnApplicationQuit()
        {
            if (!attempted) return;
            Debug.Log("[Nezlamnyi Rubizh] Dedicated server process stopping.");
        }
    }
}
