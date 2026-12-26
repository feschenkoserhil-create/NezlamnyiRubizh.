using System.Collections;
using System.Collections.Generic;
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
        [Header("Population balancing")]
        [SerializeField, Range(0, 60)] private int targetBattlefieldPopulation = 60;
        [SerializeField, Range(0, 64)] private int maxBots = 32;
        [SerializeField] private bool fillEmptySlotsWithBots = true;
        [SerializeField, Range(0, 12)] private int minimumPatrolPerFaction = 4;
        [SerializeField, Min(1f)] private float spawnRadius = 14f;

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
                NetworkManager manager = NetworkManager.Singleton;
                if (manager == null || manager.ConnectedClientsIds.Count == 0)
                {
                    // An empty server must not fill itself with bots before real players arrive.
                    yield return new WaitForSeconds(5f);
                    continue;
                }

                int zsuPlayers;
                int occupierPlayers;
                CountHumanPlayers(manager, out zsuPlayers, out occupierPlayers);

                int zsuTarget = minimumPatrolPerFaction;
                int occupierTarget = minimumPatrolPerFaction;
                if (fillEmptySlotsWithBots)
                    CalculateBotTargets(manager.ConnectedClientsIds.Count,
                        zsuPlayers, occupierPlayers, out zsuTarget, out occupierTarget);

                // Patrol-only mode must obey the same global cap as population-fill
                // mode. A full 60/78-player room cannot gain extra NPC slots simply
                // because the minimum patrol option is enabled.
                int availableBotBudget = Mathf.Min(maxBots,
                    Mathf.Max(0, targetBattlefieldPopulation - manager.ConnectedClientsIds.Count));
                while (zsuTarget + occupierTarget > availableBotBudget)
                {
                    if (zsuTarget >= occupierTarget && zsuTarget > 0) zsuTarget--;
                    else if (occupierTarget > 0) occupierTarget--;
                    else break;
                }

                int spawned = 0;
                spawned += SpawnFaction(factionPrefabs[0], zsuSpawnPoints, zsuTarget);
                spawned += SpawnFaction(factionPrefabs[1], occupierSpawnPoints, occupierTarget);
                if (spawned > 0)
                    Debug.Log("[TacticalNPC] Reinforced frontline with " + spawned +
                              " networked soldiers. Targets: ZSU " + zsuTarget +
                              ", occupiers " + occupierTarget + ".");
                yield return new WaitForSeconds(5f);
            }
        }

        private void CountHumanPlayers(NetworkManager manager, out int zsuPlayers, out int occupierPlayers)
        {
            zsuPlayers = 0;
            occupierPlayers = 0;
            foreach (NetworkClient client in manager.ConnectedClientsList)
            {
                NetworkObject player = client.PlayerObject;
                if (player == null || !player.IsSpawned) continue;
                FactionIdentity identity = player.GetComponent<FactionIdentity>();
                if (identity == null) continue;
                if (identity.Faction == CombatFaction.ZSU) zsuPlayers++;
                else if (identity.Faction == CombatFaction.Occupier) occupierPlayers++;
            }
        }

        private void CalculateBotTargets(int connectedPlayers, int zsuPlayers,
            int occupierPlayers, out int zsuTarget, out int occupierTarget)
        {
            zsuTarget = 0;
            occupierTarget = 0;
            int openSlots = Mathf.Max(0, targetBattlefieldPopulation - connectedPlayers);
            int botBudget = Mathf.Min(maxBots, openSlots);
            int factionPopulationTarget = Mathf.CeilToInt(targetBattlefieldPopulation * 0.5f);
            int zsuDeficit = Mathf.Max(minimumPatrolPerFaction, factionPopulationTarget - zsuPlayers);
            int occupierDeficit = Mathf.Max(minimumPatrolPerFaction, factionPopulationTarget - occupierPlayers);

            // Allocate bots to the more under-populated faction first, preserving
            // a small patrol for each side while never exceeding the room population.
            while (botBudget > 0 && (zsuDeficit > 0 || occupierDeficit > 0))
            {
                if (zsuDeficit >= occupierDeficit && zsuDeficit > 0)
                {
                    zsuTarget++;
                    zsuDeficit--;
                }
                else if (occupierDeficit > 0)
                {
                    occupierTarget++;
                    occupierDeficit--;
                }
                botBudget--;
            }
        }

        private int SpawnFaction(NetworkObject prefab, Transform[] points, int targetCount)
        {
            if (prefab == null || points == null || points.Length == 0) return 0;
            FactionIdentity prefabFaction = prefab.GetComponent<FactionIdentity>();
            if (prefabFaction == null) return 0;

            IReadOnlyList<NetworkTacticalNpcBrain> existing =
                NetworkTacticalNpcBrain.ActiveServerBrains;
            var livingFactionBots = new System.Collections.Generic.List<NetworkTacticalNpcBrain>(existing.Count);
            for (int existingIndex = 0; existingIndex < existing.Count; existingIndex++)
            {
                NetworkTacticalNpcBrain brain = existing[existingIndex];
                if (brain == null || !brain.IsSpawned) continue;
                FactionIdentity identity = brain.GetComponent<FactionIdentity>();
                CombatHealth health = brain.GetComponent<CombatHealth>();
                if (identity == null || identity.Faction != prefabFaction.Faction ||
                    (health != null && health.IsDead))
                    continue;
                livingFactionBots.Add(brain);
            }

            // Real players can join after the server has filled vacancies with bots.
            // Remove surplus bots before reinforcing so humans + NPCs never exceed
            // the configured battlefield population when the room fills up.
            livingFactionBots.Sort((a, b) =>
                a.NetworkObjectId.CompareTo(b.NetworkObjectId));
            while (livingFactionBots.Count > targetCount)
            {
                NetworkTacticalNpcBrain surplus = livingFactionBots[livingFactionBots.Count - 1];
                livingFactionBots.RemoveAt(livingFactionBots.Count - 1);
                NetworkObject networkObject = surplus.GetComponent<NetworkObject>();
                if (networkObject != null && networkObject.IsSpawned)
                    networkObject.Despawn(true);
            }

            int alive = livingFactionBots.Count;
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
