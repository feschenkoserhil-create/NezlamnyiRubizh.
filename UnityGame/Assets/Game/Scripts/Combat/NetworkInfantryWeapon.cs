using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Combat
{
    public enum InfantryWeaponClass : byte { AssaultRifle = 0, Marksman = 1, Shotgun = 2 }

    /// <summary>
    /// Server-authoritative infantry loadout, firing cadence, ammo, reload and damage.
    /// The three weapon profiles are game-balance values, not real-world specifications.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkInfantryWeapon : NetworkBehaviour
    {
        [Header("Assault rifle profile")]
        [SerializeField, Min(1f)] private float rifleDamage = 28f;
        [SerializeField, Min(1f)] private float rifleRoundsPerMinute = 650f;
        [SerializeField, Min(1f)] private float rifleRange = 450f;
        [SerializeField, Min(1)] private int rifleMagazine = 30;
        [SerializeField, Min(0)] private int rifleReserve = 120;
        [SerializeField, Min(0.1f)] private float rifleReloadSeconds = 2.2f;
        [Header("Marksman profile")]
        [SerializeField, Min(1f)] private float marksmanDamage = 62f;
        [SerializeField, Min(1f)] private float marksmanRoundsPerMinute = 220f;
        [SerializeField, Min(1f)] private float marksmanRange = 800f;
        [SerializeField, Min(1)] private int marksmanMagazine = 10;
        [SerializeField, Min(0)] private int marksmanReserve = 50;
        [SerializeField, Min(0.1f)] private float marksmanReloadSeconds = 2.8f;
        [Header("Shotgun profile")]
        [SerializeField, Min(1f)] private float shotgunPelletDamage = 11f;
        [SerializeField, Min(1f)] private float shotgunRoundsPerMinute = 90f;
        [SerializeField, Min(1f)] private float shotgunRange = 115f;
        [SerializeField, Min(1)] private int shotgunMagazine = 8;
        [SerializeField, Min(0)] private int shotgunReserve = 48;
        [SerializeField, Min(0.1f)] private float shotgunReloadSeconds = 3f;
        [SerializeField, Min(1)] private int shotgunPellets = 8;
        [SerializeField, Range(0.005f, 0.15f)] private float shotgunSpread = 0.065f;
        [Header("Server raycast")]
        [SerializeField] private Transform serverMuzzle;
        [SerializeField] private LayerMask hitMask = ~0;

        private readonly NetworkVariable<int> magazine = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> reserve = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> reloading = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> selectedClass = new NetworkVariable<byte>(
            (byte)InfantryWeaponClass.AssaultRifle,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private float nextAllowedShot;
        private float nextClientRequestAt;
        private Coroutine reloadRoutine;
        private FactionIdentity faction;
        private CombatHealth ownerHealth;

        public int Magazine => magazine.Value;
        public int ReserveAmmo => reserve.Value;
        public bool IsReloading => reloading.Value;
        public InfantryWeaponClass SelectedWeapon => (InfantryWeaponClass)selectedClass.Value;
        public event Action<InfantryWeaponClass> WeaponClassChanged;

        public override void OnNetworkSpawn()
        {
            faction = GetComponentInParent<FactionIdentity>();
            ownerHealth = GetComponentInParent<CombatHealth>();
            selectedClass.OnValueChanged += OnSelectedClassChanged;
            if (IsServer)
            {
                selectedClass.Value = (byte)InfantryWeaponClass.AssaultRifle;
                magazine.Value = GetMagazineCapacity(InfantryWeaponClass.AssaultRifle);
                reserve.Value = GetStartingReserve(InfantryWeaponClass.AssaultRifle);
            }
        }

        public override void OnNetworkDespawn()
        {
            selectedClass.OnValueChanged -= OnSelectedClassChanged;
        }

        private void OnSelectedClassChanged(byte previous, byte current)
        {
            WeaponClassChanged?.Invoke((InfantryWeaponClass)current);
        }

        public void RequestWeaponClass(InfantryWeaponClass weaponClass)
        {
            if (!IsSpawned || !IsOwner || (byte)weaponClass > (byte)InfantryWeaponClass.Shotgun) return;
            WeaponClassRequestRpc((byte)weaponClass);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void WeaponClassRequestRpc(byte requestedClass, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId ||
                requestedClass > (byte)InfantryWeaponClass.Shotgun ||
                (ownerHealth != null && ownerHealth.IsDead)) return;
            InfantryWeaponClass weaponClass = (InfantryWeaponClass)requestedClass;
            if (selectedClass.Value == requestedClass) return;
            if (reloadRoutine != null)
            {
                StopCoroutine(reloadRoutine);
                reloadRoutine = null;
            }
            selectedClass.Value = requestedClass;
            magazine.Value = GetMagazineCapacity(weaponClass);
            reserve.Value = GetStartingReserve(weaponClass);
            reloading.Value = false;
            nextAllowedShot = 0f;
        }

        public void RequestFire()
        {
            if (!IsSpawned || !IsOwner || Time.time < nextClientRequestAt) return;
            nextClientRequestAt = Time.time + 60f / GetRoundsPerMinute(SelectedWeapon);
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
            if (!IsServer || reloading.Value || magazine.Value <= 0 ||
                rpcParams.Receive.SenderClientId != OwnerClientId ||
                (ownerHealth != null && ownerHealth.IsDead)) return;

            InfantryWeaponClass weaponClass = SelectedWeapon;
            float interval = 60f / GetRoundsPerMinute(weaponClass);
            if (Time.time < nextAllowedShot) return;
            if (!IsFinite(requestedDirection) || requestedDirection.sqrMagnitude < 0.5f ||
                requestedDirection.sqrMagnitude > 1.5f) return;

            nextAllowedShot = Time.time + interval;
            Transform originTransform = serverMuzzle != null ? serverMuzzle : transform;
            ThirdPersonMotor stanceMotor = GetComponentInParent<ThirdPersonMotor>();
            Vector3 origin = originTransform.position + (stanceMotor != null ? stanceMotor.GetShotOriginOffset() : Vector3.zero);
            Vector3 direction = requestedDirection.normalized;
            magazine.Value--;

            if (weaponClass == InfantryWeaponClass.Shotgun)
            {
                Quaternion aimRotation = Quaternion.LookRotation(direction);
                for (int i = 0; i < shotgunPellets; i++)
                {
                    Vector2 spread = UnityEngine.Random.insideUnitCircle * shotgunSpread;
                    Vector3 pelletDirection = (aimRotation *
                        new Vector3(spread.x, spread.y, 1f)).normalized;
                    ApplyServerRay(origin, pelletDirection, shotgunRange, shotgunPelletDamage);
                }
            }
            else
            {
                ApplyServerRay(origin, direction, GetRange(weaponClass), GetDamage(weaponClass));
            }
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void ReloadRequestRpc(RpcParams rpcParams = default)
        {
            InfantryWeaponClass weaponClass = SelectedWeapon;
            if (!IsServer || reloading.Value ||
                magazine.Value >= GetMagazineCapacity(weaponClass) || reserve.Value <= 0 ||
                rpcParams.Receive.SenderClientId != OwnerClientId ||
                (ownerHealth != null && ownerHealth.IsDead)) return;
            reloadRoutine = StartCoroutine(ServerReloadRoutine());
        }

        private void ApplyServerRay(Vector3 origin, Vector3 direction, float range, float damage)
        {
            if (!Physics.Raycast(origin, direction, out RaycastHit hit, range, hitMask,
                    QueryTriggerInteraction.Ignore)) return;
            CombatHealth target = hit.collider.GetComponentInParent<CombatHealth>();
            FactionIdentity targetFaction = hit.collider.GetComponentInParent<FactionIdentity>();
            if (target != null && !target.IsDead &&
                (faction == null || targetFaction == null || !faction.IsFriendlyTo(targetFaction)))
                target.ApplyServerDamage(damage);
        }

        private IEnumerator ServerReloadRoutine()
        {
            InfantryWeaponClass weaponClass = SelectedWeapon;
            reloading.Value = true;
            yield return new WaitForSeconds(GetReloadSeconds(weaponClass));
            int amount = Mathf.Min(GetMagazineCapacity(weaponClass) - magazine.Value, reserve.Value);
            magazine.Value += amount;
            reserve.Value -= amount;
            reloading.Value = false;
        }

        private float GetDamage(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanDamage : rifleDamage;
        private float GetRoundsPerMinute(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanRoundsPerMinute :
            type == InfantryWeaponClass.Shotgun ? shotgunRoundsPerMinute : rifleRoundsPerMinute;
        private float GetRange(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanRange :
            type == InfantryWeaponClass.Shotgun ? shotgunRange : rifleRange;
        private int GetMagazineCapacity(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanMagazine :
            type == InfantryWeaponClass.Shotgun ? shotgunMagazine : rifleMagazine;
        private int GetStartingReserve(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanReserve :
            type == InfantryWeaponClass.Shotgun ? shotgunReserve : rifleReserve;
        private float GetReloadSeconds(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanReloadSeconds :
            type == InfantryWeaponClass.Shotgun ? shotgunReloadSeconds : rifleReloadSeconds;

        private static bool IsFinite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z) &&
            !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);
    }
}
