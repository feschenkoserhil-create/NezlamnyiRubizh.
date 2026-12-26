using System;
using UnityEngine;
using Unity.Netcode;

namespace NezlamnyiRubizh.Combat
{
    public sealed class CombatHealth : NetworkBehaviour
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField] private bool destroyOnDeath;
        private NetworkVariable<float> health = new NetworkVariable<float>(100f,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private bool dead;
        private readonly NetworkVariable<int> kills = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> deaths = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> spawnProtected = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        [SerializeField, Min(0f)] private float spawnProtectionSeconds = 5f;
        private float spawnProtectionEndsAt;
        public event Action Died;
        public event Action<float> Damaged;
        public event Action Revived;

        public int Kills => kills.Value;
        public int Deaths => deaths.Value;
        public bool IsSpawnProtected => spawnProtected.Value;
        public float CurrentHealth => IsSpawned ? health.Value : localHealth;
        public float MaxHealth => maxHealth;
        private float localHealth = 100f;
        public bool IsDead => dead || CurrentHealth <= 0f;

        public override void OnNetworkSpawn()
        {
            health.OnValueChanged += HandleReplicatedHealthChanged;
            if (IsServer)
            {
                health.Value = maxHealth;
                dead = false;
                BeginSpawnProtection();
            }
        }

        public override void OnNetworkDespawn()
        {
            health.OnValueChanged -= HandleReplicatedHealthChanged;
        }

        private void HandleReplicatedHealthChanged(float previous, float current)
        {
            if (current < previous)
                Damaged?.Invoke(previous - current);

            // The server owns death bookkeeping and invokes Died from Die().
            // Remote clients mirror the same event from the replicated health value.
            if (IsServer) return;
            if (current <= 0f && !dead)
            {
                dead = true;
                Died?.Invoke();
            }
            else if (current > previous && current > 0f && dead)
            {
                dead = false;
                Revived?.Invoke();
            }
        }

        private void Update()
        {
            if (!IsServer || !spawnProtected.Value || Time.time < spawnProtectionEndsAt) return;
            spawnProtected.Value = false;
        }

        private void BeginSpawnProtection()
        {
            if (!IsServer || spawnProtectionSeconds <= 0f)
            {
                spawnProtected.Value = false;
                return;
            }
            spawnProtectionEndsAt = Time.time + spawnProtectionSeconds;
            spawnProtected.Value = true;
        }

        public void ClearSpawnProtection()
        {
            if (!IsServer || !spawnProtected.Value) return;
            spawnProtected.Value = false;
            spawnProtectionEndsAt = 0f;
        }

        public void ApplyLocalDamage(float amount)
        {
            if (IsSpawned) { if (IsServer) ApplyServerDamage(amount); return; }
            if (dead || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            localHealth = Mathf.Max(0f, localHealth - amount);
            if (localHealth <= 0f) Die(ulong.MaxValue);
        }

        public void ApplyServerDamage(float amount, ulong attackerClientId = ulong.MaxValue)
        {
            if (!IsServer || dead || amount <= 0f || float.IsNaN(amount) ||
                float.IsInfinity(amount) || spawnProtected.Value) return;
            health.Value = Mathf.Max(0f, health.Value - amount);
            if (health.Value <= 0f) Die(attackerClientId);
        }

        public void RestoreServerHealth()
        {
            if (!IsServer || destroyOnDeath) return;
            dead = false;
            health.Value = maxHealth;
            BeginSpawnProtection();
            Revived?.Invoke();
        }

        private void Die(ulong attackerClientId)
        {
            if (dead) return;
            dead = true;
            if (IsSpawned && IsServer)
            {
                deaths.Value++;
                if (attackerClientId != ulong.MaxValue && attackerClientId != OwnerClientId &&
                    NetworkManager.Singleton != null &&
                    NetworkManager.Singleton.ConnectedClients.TryGetValue(attackerClientId, out NetworkClient attacker) &&
                    attacker.PlayerObject != null)
                {
                    CombatHealth attackerHealth = attacker.PlayerObject.GetComponent<CombatHealth>();
                    if (attackerHealth != null && !attackerHealth.IsDead)
                        attackerHealth.kills.Value++;
                }
            }
            Died?.Invoke();
            if (destroyOnDeath)
            {
                // Tactical NPCs own a timed death-body lifecycle so their replicated
                // hit/death animation remains visible to nearby clients before despawn.
                // Other disposable combat objects still despawn immediately.
                bool npcOwnsDeathLifecycle =
                    GetComponent<NezlamnyiRubizh.AI.NetworkTacticalNpcBrain>() != null;
                if (IsSpawned && IsServer && !npcOwnsDeathLifecycle)
                    GetComponent<NetworkObject>()?.Despawn(true);
                else if (!IsSpawned)
                    Destroy(gameObject);
            }
        }
    }
}
