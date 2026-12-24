using UnityEngine;
using UnityEngine.EventSystems;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    public enum WeaponTouchAction : byte { Fire, Reload }

    /// <summary>Mobile fire/reload button. Fire is continuous while pressed; reload triggers once on release.</summary>
    public sealed class TouchWeaponButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private WeaponTouchAction action;
        [SerializeField] private WeaponInputBridge weaponInput;
        private bool pressed;

        private void Awake() => ResolveWeaponInput();

        private void ResolveWeaponInput()
        {
            if (weaponInput != null && weaponInput.isActiveAndEnabled) return;
            WeaponInputBridge[] bridges = FindObjectsByType<WeaponInputBridge>(FindObjectsSortMode.None);
            foreach (WeaponInputBridge bridge in bridges)
            {
                NetworkInfantryWeapon networkWeapon =
                    bridge.GetComponentInChildren<NetworkInfantryWeapon>();
                if (networkWeapon != null && networkWeapon.IsOwner)
                {
                    weaponInput = bridge;
                    return;
                }
            }
            if (weaponInput == null) weaponInput = FindFirstObjectByType<WeaponInputBridge>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            ResolveWeaponInput();
            if (action != WeaponTouchAction.Fire || weaponInput == null) return;
            pressed = true;
            weaponInput.SetFire(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (action != WeaponTouchAction.Fire || !pressed) return;
            pressed = false;
            if (weaponInput != null) weaponInput.SetFire(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (action != WeaponTouchAction.Reload) return;
            ResolveWeaponInput();
            weaponInput?.Reload();
        }

        private void OnDisable()
        {
            if (pressed && weaponInput != null) weaponInput.SetFire(false);
            pressed = false;
        }
    }
}
