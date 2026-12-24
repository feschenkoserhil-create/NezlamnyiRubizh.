using System.Collections;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Server-authoritative infantry weapon for networked player prefabs.
    /// Attach to the same NetworkObject as the owning player. Input calls RequestFire/RequestReload.
    /// Damage, cadence, ammunition and reload completion are decided by the server.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkInfantryWeapon : NetworkBehaviour
    {
        [Header("Weapon tuning")]
        [SerializeField, Min(1f)] private float damage = 28f;
        [SerializeField, Min(1f)] private float roundsPerMinute = 650f;
        [SerializeField, Min(1f)] private float range = 450f;
        [SerializeField, Min(1)] private int magazineCapacity = 30;
        [SerializeField, Min(0)] private int startingReserve = 120;
        [SerializeField, Min(0.1f)] private float reloadSeconds = 2.2f;
        [Header("Server raycast")]
        [SerializeField] private Transform serverMuzzle;
        [SerializeField] private LayerMask hitMask = ~0;

        private readonly NetworkVariable<int> magazine = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> reserve = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> reloading = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private float nextAllowedShot;
        private float nextClientRequestAt;
        private FactionIdentity faction;
        private CombatHealth ownerHealth;

        public int Magazine => magazine.Value;
        public int ReserveAmmo => reserve.Value;
        public bool IsReloading => reloading.Value;

        public override void OnNetworkSpawn()
        {
            faction = GetComponentInParent<FactionIdentity>();
            ownerHealth = GetComponentInParent<CombatHealth>();
            if (IsServer)
            {
                magazine.Value = Mathf.Max(1, magazineCapacity);
                reserve.Value = Mathf.Max(0, startingReserve);
            }
        }

        public void RequestFire()
        {
            if (!IsSpawned || !IsOwner || Time.time < nextClientRequestAt) return;
            nextClientRequestAt = Time.time + 60f / Mathf.Max(1f, roundsPerMinute);
            Transform aim = Camera.main != null ? Camera.main.transform : transform;
            FireRequestRpc(aim.forward);
        }

        public void RequestReload()
        {
            if (!IsSpawned || !IsOwner) return;
            ReloadRequestRpc();
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void FireRequestRpc(Vector3 requestedDirection, RpcParams rpcParams = default)
        {
            if (!IsServer || reloading.Value || magazine.Value <= 0) return;
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (ownerHealth != null && ownerHealth.IsDead) return;

            float interval = 60f / Mathf.Max(1f, roundsPerMinute);
            if (Time.time < nextAllowedShot) return;
            if (!IsFinite(requestedDirection) || requestedDirection.sqrMagnitude < 0.5f || requestedDirection.sqrMagnitude > 1.5f)
                return;
            nextAllowedShot = Time.time + interval;
            Transform originTransform = serverMuzzle != null ? serverMuzzle : transform;
            Vector3 origin = originTransform.position;
            Vector3 direction = requestedDirection.normalized;
            magazine.Value--;

            if (Physics.Raycast(origin, direction, out RaycastHit hit, range, hitMask,
                    QueryTriggerInteraction.Ignore))
            {
                CombatHealth target = hit.collider.GetComponentInParent<CombatHealth>();
                FactionIdentity targetFaction = hit.collider.GetComponentInParent<FactionIdentity>();
                if (target != null && !target.IsDead &&
                    (faction == null || targetFaction == null || !faction.IsFriendlyTo(targetFaction)))
                {
                    target.ApplyServerDamage(damage);
                }
            }
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void ReloadRequestRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || reloading.Value || magazine.Value >= magazineCapacity ||
                reserve.Value <= 0 || rpcParams.Receive.SenderClientId != OwnerClientId ||
                (ownerHealth != null && ownerHealth.IsDead)) return;
            StartCoroutine(ServerReloadRoutine());
        }

        private static bool IsFinite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z) &&
            !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);

        private IEnumerator ServerReloadRoutine()
        {
            reloading.Value = true;
            yield return new WaitForSeconds(reloadSeconds);
            int amount = Mathf.Min(magazineCapacity - magazine.Value, reserve.Value);
            magazine.Value += amount;
            reserve.Value -= amount;
            reloading.Value = false;
        }
    }
}
