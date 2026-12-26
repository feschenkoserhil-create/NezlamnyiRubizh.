using UnityEngine;
using UnityEngine.EventSystems;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    public enum WeaponTouchAction : byte { Fire, Reload }

    /// <summary>Mobile fire/reload button. Fire is continuous while pressed; reload triggers once on release.</summary>
    public sealed class TouchWeaponButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IPointerExitHandler
    {
        [SerializeField] private WeaponTouchAction action;
        [SerializeField] private WeaponInputBridge weaponInput;
        private bool pressed;

        private void Awake() => ResolveWeaponInput();

        private void ResolveWeaponInput()
        {
            if (weaponInput != null && weaponInput.isActiveAndEnabled && weaponInput.IsLocalOwner) return;
            WeaponInputBridge[] bridges = FindObjectsByType<WeaponInputBridge>(FindObjectsSortMode.None);
            foreach (WeaponInputBridge bridge in bridges)
            {
                if (bridge != null && bridge.IsLocalOwner)
                {
                    weaponInput = bridge;
                    return;
                }
            }
            weaponInput = null;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            ResolveWeaponInput();
            if (action != WeaponTouchAction.Fire || weaponInput == null) return;
            pressed = true;
            weaponInput.SetFire(true);
        }

        public void OnPointerUp(PointerEventData eventData) => ReleaseFire();

        public void OnPointerExit(PointerEventData eventData) => ReleaseFire();

        private void ReleaseFire()
        {
            if (!pressed) return;
            pressed = false;
            if (weaponInput != null) weaponInput.SetFire(false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ReleaseFire();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ReleaseFire();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (action != WeaponTouchAction.Reload) return;
            ResolveWeaponInput();
            weaponInput?.Reload();
        }

        private void OnDisable() => ReleaseFire();
    }
}
