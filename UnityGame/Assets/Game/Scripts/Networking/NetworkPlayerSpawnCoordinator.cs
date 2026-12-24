using System.Collections;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>
    /// Places automatically spawned NGO player objects at faction-specific spawn points.
    /// Add to the network scene beside NetworkManager. Player prefab needs NetworkObject,
    /// NetworkTransform and FactionIdentity. ZSU is the safe default until team UI is used.
    /// </summary>
    public sealed class NetworkPlayerSpawnCoordinator : MonoBehaviour
    {
        [Header("Spawn points")]
        [SerializeField] private Transform[] zsuSpawnPoints;
        [SerializeField] private Transform[] occupierSpawnPoints;
        [SerializeField] private Transform fallbackSpawn;
        [SerializeField, Min(0f)] private float spawnLift = 0.15f;

        private NetworkManager manager;
        private bool spawnConfigurationWarningLogged;

        private void Start()
        {
            manager = NetworkManager.Singleton;
            if (manager == null)
            {
                Debug.LogError("Spawn coordinator requires a NetworkManager in the active scene.");
                enabled = false;
                return;
            }

            manager.OnClientConnectedCallback += OnClientConnected;
            if (manager.IsServer)
            {
                foreach (ulong clientId in manager.ConnectedClientsIds)
                    StartCoroutine(PlaceWhenReady(clientId));
            }
        }

        private void OnDestroy()
        {
            if (manager != null)
                manager.OnClientConnectedCallback -= OnClientConnected;
        }

        private void OnClientConnected(ulong clientId)
        {
            if (manager != null && manager.IsServer)
                StartCoroutine(PlaceWhenReady(clientId));
        }

        private IEnumerator PlaceWhenReady(ulong clientId)
        {
            // NGO may finish automatic PlayerObject creation immediately after the
            // connection callback. Wait briefly rather than assuming it exists now.
            float timeout = Time.time + 5f;
            while (manager != null && Time.time < timeout)
            {
                if (manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) &&
                    client.PlayerObject != null && client.PlayerObject.IsSpawned)
                {
                    PlacePlayer(client.PlayerObject);
                    yield break;
                }
                yield return null;
            }

            Debug.LogWarning("Player spawn timed out for client " + clientId +
                             ". Check NetworkManager Player Prefab registration.");
        }

        private bool PlacePlayer(NetworkObject player)
        {
            if (player == null || !player.IsSpawned || !manager.IsServer) return false;

            FactionIdentity identity = player.GetComponent<FactionIdentity>();
            if (identity == null)
            {
                Debug.LogError("Registered player prefab is missing FactionIdentity.");
                return false;
            }

            Transform point = PickSpawn(identity.Faction);
            if (point == null)
            {
                Debug.LogWarning("No faction spawn points configured; using fallback spawn.");
                point = fallbackSpawn;
            }

            if (point == null)
            {
                if (!spawnConfigurationWarningLogged)
                {
                    Debug.LogError("No spawn point configured. Player was not repositioned; respawn will retry.");
                    spawnConfigurationWarningLogged = true;
                }
                return false;
            }

            player.transform.SetPositionAndRotation(
                point.position + Vector3.up * spawnLift, point.rotation);
            spawnConfigurationWarningLogged = false;
            return true;
        }

        public bool RefreshPlayerSpawn(ulong clientId)
        {
            if (manager == null || !manager.IsServer) return false;
            if (!manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) ||
                client.PlayerObject == null || !client.PlayerObject.IsSpawned)
                return false;
            return PlacePlayer(client.PlayerObject);
        }

        private Transform PickSpawn(CombatFaction faction)
        {
            // SBU is represented by the ZSU combat faction and therefore uses
            // the same Ukrainian spawn points; UnitBranch distinguishes the branch.
            Transform[] points = faction == CombatFaction.ZSU
                ? zsuSpawnPoints : occupierSpawnPoints;
            if (points == null || points.Length == 0) return null;

            // Pick the least occupied spawn to reduce player overlap.
            int bestIndex = -1;
            int bestCount = int.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                Transform candidate = points[i];
                if (candidate == null) continue;
                int count = 0;
                foreach (NetworkClient client in manager.ConnectedClientsList)
                {
                    if (client.PlayerObject == null || !client.PlayerObject.IsSpawned) continue;
                    if (Vector3.Distance(client.PlayerObject.transform.position, candidate.position) < 2f)
                        count++;
                }
                if (count < bestCount)
                {
                    bestCount = count;
                    bestIndex = i;
                }
            }
            return bestIndex >= 0 ? points[bestIndex] : null;
        }
    }
}
