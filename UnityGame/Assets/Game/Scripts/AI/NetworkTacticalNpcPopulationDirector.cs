using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.AI
{
    /// <summary>Server-owned opposing patrols spawned into the playable frontline.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkTacticalNpcPopulationDirector : NetworkBehaviour
    {
        [SerializeField] private NetworkObject[] factionPrefabs = new NetworkObject[2];
        [SerializeField] private Transform[] zsuSpawnPoints = new Transform[3];
        [SerializeField] private Transform[] occupierSpawnPoints = new Transform[3];
        [SerializeField, Range(1, 12)] private int soldiersPerFaction = 4;
        [SerializeField, Min(1f)] private float spawnRadius = 14f;
        [SerializeField, Min(0f)] private float spawnInterval = 0.12f;

        public override void OnNetworkSpawn()
        {
            if (IsServer) StartCoroutine(MaintainFrontlinePatrols());
        }

        private IEnumerator MaintainFrontlinePatrols()
        {
            if (factionPrefabs == null || factionPrefabs.Length < 2 ||
                factionPrefabs[0] == null || factionPrefabs[1] == null)
            {
                Debug.LogError("[TacticalNPC] Both faction prefabs must be registered before spawning.");
                yield break;
            }

            while (IsSpawned && IsServer)
            {
                int spawned = 0;
                spawned += SpawnFaction(factionPrefabs[0], zsuSpawnPoints, soldiersPerFaction);
                spawned += SpawnFaction(factionPrefabs[1], occupierSpawnPoints, soldiersPerFaction);
                if (spawned > 0)
                    Debug.Log("[TacticalNPC] Reinforced frontline with " + spawned + " networked armed soldiers.");
                yield return new WaitForSeconds(5f);
            }
        }

        private int SpawnFaction(NetworkObject prefab, Transform[] points, int targetCount)
        {
            if (prefab == null || points == null || points.Length == 0) return 0;
            FactionIdentity prefabFaction = prefab.GetComponent<FactionIdentity>();
            if (prefabFaction == null) return 0;

            int alive = 0;
            NetworkTacticalNpcBrain[] existing =
                Object.FindObjectsByType<NetworkTacticalNpcBrain>(FindObjectsSortMode.None);
            foreach (NetworkTacticalNpcBrain brain in existing)
            {
                if (brain == null || !brain.IsSpawned) continue;
                FactionIdentity identity = brain.GetComponent<FactionIdentity>();
                CombatHealth health = brain.GetComponent<CombatHealth>();
                if (identity != null && identity.Faction == prefabFaction.Faction &&
                    (health == null || !health.IsDead))
                    alive++;
            }

            int spawned = 0;
            int missing = Mathf.Max(0, targetCount - alive);
            for (int i = 0; i < missing; i++)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 8 && !placed; attempt++)
                {
                    Transform anchor = points[(alive + i + attempt) % points.Length];
                    if (anchor == null) continue;
                    Vector2 offset = Random.insideUnitCircle * spawnRadius;
                    Vector3 candidate = anchor.position + new Vector3(offset.x, 0f, offset.y);
                    if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, spawnRadius + 8f,
                        NavMesh.AllAreas))
                        continue;

                    NetworkObject soldier = Instantiate(prefab, hit.position,
                        Quaternion.Euler(0f, anchor.eulerAngles.y + Random.Range(-35f, 35f), 0f));
                    soldier.Spawn(true);
                    soldier.name = "FRONTLINE_NPC_" + soldier.NetworkObjectId;
                    spawned++;
                    placed = true;
                }
            }
            return spawned;
        }
    }
}
