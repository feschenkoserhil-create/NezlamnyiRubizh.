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
        public event Action Died;

        public int Kills => kills.Value;
        public int Deaths => deaths.Value;
        public float CurrentHealth => IsSpawned ? health.Value : localHealth;
        public float MaxHealth => maxHealth;
        private float localHealth = 100f;
        public bool IsDead => dead || CurrentHealth <= 0f;

        public override void OnNetworkSpawn()
        {
            if (IsServer) health.Value = maxHealth;
        }

        public void ApplyLocalDamage(float amount)
        {
            if (IsSpawned) { if (IsServer) ApplyServerDamage(amount); return; }
            if (dead || amount <= 0f) return;
            localHealth = Mathf.Max(0f, localHealth - amount);
            if (localHealth <= 0f) Die(ulong.MaxValue);
        }

        public void ApplyServerDamage(float amount, ulong attackerClientId = ulong.MaxValue)
        {
            if (!IsServer || dead || amount <= 0f) return;
            health.Value = Mathf.Max(0f, health.Value - amount);
            if (health.Value <= 0f) Die(attackerClientId);
        }

        public void RestoreServerHealth()
        {
            if (!IsServer || destroyOnDeath) return;
            dead = false;
            health.Value = maxHealth;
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
                if (IsSpawned && IsServer) GetComponent<NetworkObject>()?.Despawn(true);
                else Destroy(gameObject);
            }
        }
    }
}
