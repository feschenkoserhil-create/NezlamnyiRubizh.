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
        [SerializeField, Min(0f)] private float enemySpawnSafetyRadius = 55f;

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

            // Prefer a spawn outside enemy sight/pressure, then minimize overlap.
            // If every point is contested, choose the one farthest from the nearest enemy.
            int bestSafeIndex = -1;
            int bestFallbackIndex = -1;
            int bestSafeOccupancy = int.MaxValue;
            int bestFallbackOccupancy = int.MaxValue;
            float bestFallbackEnemyDistance = -1f;
            float safetyRadiusSquared = enemySpawnSafetyRadius * enemySpawnSafetyRadius;

            for (int i = 0; i < points.Length; i++)
            {
                Transform candidate = points[i];
                if (candidate == null) continue;
                int occupancy = 0;
                float nearestEnemySquared = float.MaxValue;

                foreach (NetworkClient client in manager.ConnectedClientsList)
                {
                    NetworkObject otherPlayer = client.PlayerObject;
                    if (otherPlayer == null || !otherPlayer.IsSpawned) continue;
                    float distanceSquared =
                        (otherPlayer.transform.position - candidate.position).sqrMagnitude;
                    if (distanceSquared < 4f) occupancy++;

                    FactionIdentity otherIdentity = otherPlayer.GetComponent<FactionIdentity>();
                    if (otherIdentity != null && otherIdentity.Faction != faction &&
                        distanceSquared < nearestEnemySquared)
                        nearestEnemySquared = distanceSquared;
                }

                bool safe = nearestEnemySquared >= safetyRadiusSquared;
                if (safe && occupancy < bestSafeOccupancy)
                {
                    bestSafeOccupancy = occupancy;
                    bestSafeIndex = i;
                }

                if (nearestEnemySquared > bestFallbackEnemyDistance ||
                    (Mathf.Approximately(nearestEnemySquared, bestFallbackEnemyDistance) &&
                     occupancy < bestFallbackOccupancy))
                {
                    bestFallbackEnemyDistance = nearestEnemySquared;
                    bestFallbackOccupancy = occupancy;
                    bestFallbackIndex = i;
                }
            }

            int selectedIndex = bestSafeIndex >= 0 ? bestSafeIndex : bestFallbackIndex;
            return selectedIndex >= 0 ? points[selectedIndex] : null;
        }
    }
}
