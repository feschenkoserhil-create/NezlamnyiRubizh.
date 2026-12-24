using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Server-authoritative damage gate. Clients request a hit against a spawned
    /// NetworkObject; the server verifies ownership, range, faction and health.
    /// Production gameplay must additionally validate server-side weapon cadence,
    /// line of sight and ammo before accepting the request.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkCombatAuthority : NetworkBehaviour
    {
        [SerializeField, Min(1f)] private float maxValidatedRange = 500f;
        [SerializeField] private FactionIdentity faction;

        private void Awake()
        {
            if (faction == null) faction = GetComponent<FactionIdentity>();
        }

        public void RequestDamage(NetworkObject target, float requestedDamage, Vector3 reportedHitPoint)
        {
            if (!IsSpawned || target == null || requestedDamage <= 0f) return;
            RequestDamageRpc(new NetworkObjectReference(target), Mathf.Clamp(requestedDamage, 1f, 100f), reportedHitPoint);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void RequestDamageRpc(NetworkObjectReference targetReference, float requestedDamage,
            Vector3 reportedHitPoint, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!targetReference.TryGet(out NetworkObject targetObject)) return;
            if (targetObject == NetworkObject) return;

            Vector3 origin = transform.position + Vector3.up * 1.4f;
            Vector3 delta = reportedHitPoint - origin;
            if (delta.sqrMagnitude > maxValidatedRange * maxValidatedRange) return;
            if (Physics.Linecast(origin, reportedHitPoint, out RaycastHit obstruction,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                obstruction.collider.GetComponentInParent<NetworkObject>() != targetObject)
                return;

            FactionIdentity targetFaction = targetObject.GetComponent<FactionIdentity>();
            if (faction != null && targetFaction != null && faction.IsFriendlyTo(targetFaction)) return;

            CombatHealth health = targetObject.GetComponent<CombatHealth>();
            if (health != null) health.ApplyServerDamage(requestedDamage);
        }
    }
}
