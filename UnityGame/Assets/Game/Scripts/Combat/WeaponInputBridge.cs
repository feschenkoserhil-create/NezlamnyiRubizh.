using UnityEngine;

namespace NezlamnyiRubizh.Combat
{
    public sealed class WeaponInputBridge : MonoBehaviour
    {
        [SerializeField] private InfantryWeapon weapon;

        private void Awake()
        {
            if (weapon == null) weapon = GetComponentInChildren<InfantryWeapon>();
        }

        public void SetFire(bool held) => weapon?.SetTrigger(held);
        public void Reload() => weapon?.Reload();
        public void FireOnce() => weapon?.TryFire();
    }
}
