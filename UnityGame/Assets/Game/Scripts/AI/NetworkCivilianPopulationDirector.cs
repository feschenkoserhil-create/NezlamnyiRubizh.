using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace NezlamnyiRubizh.AI
{
    /// <summary>
    /// Server-owned civilian population for the nine city districts and three rural hamlets.
    /// The scene bootstrap registers the civilian prefab with NetworkManager before sessions start.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkCivilianPopulationDirector : NetworkBehaviour
    {
        [SerializeField] private NetworkObject[] civilianPrefabs = new NetworkObject[4];
        [SerializeField, Range(1, 3)] private int civiliansPerCity = 1;
        [SerializeField, Range(1, 2)] private int civiliansPerHamlet = 1;
        [SerializeField, Range(1, 16)] private int maximumPopulation = 12;
        [SerializeField, Min(1f)] private float cityRadius = 42f;
        [SerializeField, Min(1f)] private float hamletRadius = 18f;
        [SerializeField, Min(0f)] private float spawnInterval = 0.08f;

        private static readonly Vector3[] CityCenters =
        {
            new Vector3(-520f, 0f, 420f),  // Kyiv
            new Vector3(420f, 0f, -160f),  // Zaporizhzhia
            new Vector3(650f, 0f, 520f),   // Kharkiv
            new Vector3(260f, 0f, 120f),   // Dnipro
            new Vector3(-820f, 0f, 520f),  // Lviv
            new Vector3(540f, 0f, -390f),  // Huliaipole
            new Vector3(820f, 0f, -690f),  // Berdiansk
            new Vector3(780f, 0f, 130f),   // Donetsk
            new Vector3(900f, 0f, 360f)    // Luhansk
        };

        private static readonly Vector3[] HamletCenters =
        {
            new Vector3(-80f, 0f, 760f),
            new Vector3(-720f, 0f, -250f),
            new Vector3(120f, 0f, -820f)
        };

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                StartCoroutine(SpawnPopulation());
        }

        private IEnumerator SpawnPopulation()
        {
            if (civilianPrefabs == null || civilianPrefabs.Length == 0)
            {
                Debug.LogError("[CivilianPopulation] Civilian prefab variants are not assigned; no civilians spawned.");
                yield break;
            }

            int spawned = 0;
            for (int district = 0; district < CityCenters.Length && spawned < maximumPopulation; district++)
            {
                for (int i = 0; i < civiliansPerCity && spawned < maximumPopulation; i++)
                {
                    if (TrySpawnNear(CityCenters[district], cityRadius)) spawned++;
                    if (spawnInterval > 0f) yield return new WaitForSeconds(spawnInterval);
                }
            }

            for (int hamlet = 0; hamlet < HamletCenters.Length && spawned < maximumPopulation; hamlet++)
            {
                for (int i = 0; i < civiliansPerHamlet && spawned < maximumPopulation; i++)
                {
                    if (TrySpawnNear(HamletCenters[hamlet], hamletRadius)) spawned++;
                    if (spawnInterval > 0f) yield return new WaitForSeconds(spawnInterval);
                }
            }

            Debug.Log("[CivilianPopulation] Spawned a low-density population of " + spawned + " network civilians across the map.");
        }

        private bool TrySpawnNear(Vector3 center, float radius)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * radius;
                Vector3 candidate = center + new Vector3(offset.x, 0f, offset.y);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, radius, NavMesh.AllAreas))
                    continue;

                NetworkObject selectedPrefab = civilianPrefabs[Random.Range(0, civilianPrefabs.Length)];
                if (selectedPrefab == null) continue;
                NetworkObject civilian = Instantiate(selectedPrefab, hit.position,
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                civilian.Spawn(true);
                civilian.name = "CIVILIAN_NPC_" + civilian.NetworkObjectId;
                return true;
            }
            return false;
        }
    }
}
