using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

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
            if (IsServer) StartCoroutine(SpawnFrontlinePatrols());
        }

        private IEnumerator SpawnFrontlinePatrols()
        {
            if (factionPrefabs == null || factionPrefabs.Length < 2 ||
                factionPrefabs[0] == null || factionPrefabs[1] == null)
            {
                Debug.LogError("[TacticalNPC] Both faction prefabs must be registered before spawning.");
                yield break;
            }

            int spawned = 0;
            spawned += SpawnFaction(factionPrefabs[0], zsuSpawnPoints, soldiersPerFaction);
            spawned += SpawnFaction(factionPrefabs[1], occupierSpawnPoints, soldiersPerFaction);
            Debug.Log("[TacticalNPC] Spawned " + spawned + " networked armed patrol soldiers.");
            yield return null;
        }

        private int SpawnFaction(NetworkObject prefab, Transform[] points, int count)
        {
            if (points == null || points.Length == 0) return 0;
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                Transform anchor = points[i % points.Length];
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
            }
            return spawned;
        }
    }
}
