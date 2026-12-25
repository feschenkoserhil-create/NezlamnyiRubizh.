using UnityEngine;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Routes all player weapon input exclusively through the server-authoritative
    /// network weapon. There is deliberately no local/offline combat fallback.
    /// </summary>
    [RequireComponent(typeof(NetworkInfantryWeapon))]
    public sealed class WeaponInputBridge : MonoBehaviour
    {
        [SerializeField] private NetworkInfantryWeapon networkWeapon;
        private bool fireHeld;

        public bool IsLocalOwner => networkWeapon != null &&
            networkWeapon.IsSpawned && networkWeapon.IsOwner;

        private void Awake()
        {
            if (networkWeapon == null)
                networkWeapon = GetComponent<NetworkInfantryWeapon>();
            if (networkWeapon == null)
            {
                Debug.LogError("[Nezlamnyi Rubizh] WeaponInputBridge requires NetworkInfantryWeapon; local combat is disabled.", this);
                enabled = false;
            }
        }

        private void Update()
        {
            if (fireHeld && IsLocalOwner)
                networkWeapon.RequestFire();
        }

        public void SetFire(bool held)
        {
            fireHeld = held && IsLocalOwner;
        }

        public void Reload()
        {
            if (IsLocalOwner)
                networkWeapon.RequestReload();
        }

        public void FireOnce()
        {
            if (IsLocalOwner)
                networkWeapon.RequestFire();
        }

        private void OnDisable()
        {
            fireHeld = false;
        }
    }
}
