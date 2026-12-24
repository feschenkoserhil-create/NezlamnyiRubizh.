using UnityEngine;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Routes player input to the authoritative network weapon when present.
    /// The legacy InfantryWeapon is retained only as a local/offline prototype.
    /// </summary>
    public sealed class WeaponInputBridge : MonoBehaviour
    {
        [SerializeField] private NetworkInfantryWeapon networkWeapon;
        [SerializeField] private InfantryWeapon localWeapon;
        private bool fireHeld;
        public bool IsLocalOwner => networkWeapon != null &&
            networkWeapon.IsSpawned && networkWeapon.IsOwner;

        private void Awake()
        {
            if (networkWeapon == null) networkWeapon = GetComponentInChildren<NetworkInfantryWeapon>();
            if (localWeapon == null) localWeapon = GetComponentInChildren<InfantryWeapon>();
        }

        private void Update()
        {
            if (fireHeld && IsLocalOwner)
                networkWeapon.RequestFire();
        }

        public void SetFire(bool held)
        {
            fireHeld = held;
            if (networkWeapon == null) localWeapon?.SetTrigger(held);
        }

        public void Reload()
        {
            if (networkWeapon != null) networkWeapon.RequestReload();
            else localWeapon?.Reload();
        }

        public void FireOnce()
        {
            if (networkWeapon != null) networkWeapon.RequestFire();
            else localWeapon?.TryFire();
        }

        private void OnDisable()
        {
            fireHeld = false;
            localWeapon?.SetTrigger(false);
        }
    }
}
