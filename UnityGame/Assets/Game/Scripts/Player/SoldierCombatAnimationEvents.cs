using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Mirrors replicated health events into the shared humanoid Animator.
    /// Used by server-driven AI soldiers that do not use NetworkSoldierVisuals.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class SoldierCombatAnimationEvents : NetworkBehaviour
    {
        private CombatHealth health;
        private Animator animator;

        private void Awake()
        {
            health = GetComponent<CombatHealth>();
            animator = GetComponentInChildren<Animator>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (health == null) health = GetComponent<CombatHealth>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (health == null) return;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            health.Revived += OnRevived;
        }

        public override void OnNetworkDespawn()
        {
            if (health == null) return;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            health.Revived -= OnRevived;
        }

        private bool CanPresent => animator != null && !(IsServer && !IsClient);

        private void OnDamaged(float amount)
        {
            if (!CanPresent) return;
            animator.ResetTrigger("Death");
            animator.SetTrigger("Hit");
        }

        private void OnDied()
        {
            if (!CanPresent) return;
            animator.ResetTrigger("Hit");
            animator.SetTrigger("Death");
        }

        private void OnRevived()
        {
            if (!CanPresent) return;
            animator.ResetTrigger("Death");
            animator.SetTrigger("Revive");
        }
    }
}
