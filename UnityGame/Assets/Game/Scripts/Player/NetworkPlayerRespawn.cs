using System.Collections;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Networking;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Server-owned delayed respawn for player objects. Requires CombatHealth with
    /// destroyOnDeath disabled and a scene NetworkPlayerSpawnCoordinator.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(CombatHealth))]
    public sealed class NetworkPlayerRespawn : NetworkBehaviour
    {
        [SerializeField, Min(1f)] private float respawnDelay = 8f;
        [SerializeField, Min(0)] private int logisticsCostPerRespawn = 1;
        [SerializeField] private NetworkPlayerSpawnCoordinator spawnCoordinator;
        private CombatHealth health;
        private ThirdPersonMotor motor;
        private Coroutine respawnRoutine;

        private void Awake()
        {
            health = GetComponent<CombatHealth>();
            motor = GetComponent<ThirdPersonMotor>();
        }

        public override void OnNetworkSpawn()
        {
            if (health == null) health = GetComponent<CombatHealth>();
            if (motor == null) motor = GetComponent<ThirdPersonMotor>();
            health.Died += HandleDeath;
            if (spawnCoordinator == null)
                spawnCoordinator = FindFirstObjectByType<NetworkPlayerSpawnCoordinator>();
        }

        public override void OnNetworkDespawn()
        {
            if (health != null) health.Died -= HandleDeath;
            if (respawnRoutine != null) StopCoroutine(respawnRoutine);
            respawnRoutine = null;
        }

        private void HandleDeath()
        {
            if (!IsServer || respawnRoutine != null || !IsSpawned) return;
            respawnRoutine = StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(respawnDelay);

            // Never restore health until the server has actually moved the player
            // to a valid faction spawn. If the scene is still initializing or its
            // spawn points are not ready, keep the player dead and retry safely.
            while (IsSpawned && IsServer && health != null && health.IsDead)
            {
                if (spawnCoordinator == null)
                    spawnCoordinator = FindFirstObjectByType<NetworkPlayerSpawnCoordinator>();

                if (spawnCoordinator != null)
                {
                    NetworkFrontlineCampaignController campaign =
                        FindFirstObjectByType<NetworkFrontlineCampaignController>();
                    FactionIdentity identity = GetComponent<FactionIdentity>();
                    bool hasCampaignCost = campaign != null && identity != null &&
                                           logisticsCostPerRespawn > 0;
                    bool canAfford = !hasCampaignCost ||
                        campaign.CanAffordRespawn(identity.Faction, logisticsCostPerRespawn);

                    if (canAfford)
                    {
                        if (motor != null) motor.ResetMotion();
                        if (spawnCoordinator.RefreshPlayerSpawn(OwnerClientId))
                        {
                            // Charge only after a valid faction spawn is confirmed.
                            if (!hasCampaignCost ||
                                campaign.TrySpendRespawn(identity.Faction, logisticsCostPerRespawn))
                            {
                                health.RestoreServerHealth();
                                respawnRoutine = null;
                                yield break;
                            }
                        }
                    }
                }

                yield return new WaitForSeconds(2f);
            }

            respawnRoutine = null;
        }
    }
}
