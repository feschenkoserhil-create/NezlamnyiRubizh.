using System.Collections;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Networking;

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
            if (IsSpawned && IsServer && health != null && !health.IsDead)
            {
                respawnRoutine = null;
                yield break;
            }

            if (IsSpawned && IsServer)
            {
                if (spawnCoordinator == null)
                    spawnCoordinator = FindFirstObjectByType<NetworkPlayerSpawnCoordinator>();

                if (spawnCoordinator != null)
                {
                    if (motor != null) motor.ResetMotion();
                    spawnCoordinator.RefreshPlayerSpawn(OwnerClientId);
                    health.RestoreServerHealth();
                }
                else
                {
                    Debug.LogError("Player respawn failed: no NetworkPlayerSpawnCoordinator in the active scene.", this);
                }
            }
            respawnRoutine = null;
        }
    }
}
