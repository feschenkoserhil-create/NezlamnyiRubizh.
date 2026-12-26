using UnityEngine;
using UnityEngine.EventSystems;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    public enum WeaponTouchAction : byte { Fire, Reload }

    /// <summary>Mobile fire/reload button. Fire is continuous while pressed; reload triggers once on click.</summary>
    public sealed class TouchWeaponButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IPointerExitHandler
    {
        [SerializeField] private WeaponTouchAction action;
        [SerializeField] private WeaponInputBridge weaponInput;
        private bool pressed;
        private int activePointerId = int.MinValue;

        private void Awake() => ResolveWeaponInput();

        private void ResolveWeaponInput()
        {
            // A respawn replaces the owned network player and its weapon bridge.
            // Do not retain a bridge belonging to a despawned/non-owned player.
            if (weaponInput != null && weaponInput.isActiveAndEnabled && weaponInput.IsLocalOwner)
                return;

            weaponInput = null;
            WeaponInputBridge[] bridges = FindObjectsByType<WeaponInputBridge>(FindObjectsSortMode.None);
            foreach (WeaponInputBridge bridge in bridges)
            {
                if (bridge != null && bridge.isActiveAndEnabled && bridge.IsLocalOwner)
                {
                    weaponInput = bridge;
                    return;
                }
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left ||
                pressed || action != WeaponTouchAction.Fire)
                return;

            ResolveWeaponInput();
            if (weaponInput == null) return;
            pressed = true;
            activePointerId = eventData.pointerId;
            weaponInput.SetFire(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData != null && eventData.pointerId == activePointerId)
                ReleaseFire();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData != null && eventData.pointerId == activePointerId)
                ReleaseFire();
        }

        private void ReleaseFire()
        {
            if (!pressed) return;
            pressed = false;
            activePointerId = int.MinValue;
            if (weaponInput != null && weaponInput.isActiveAndEnabled && weaponInput.IsLocalOwner)
                weaponInput.SetFire(false);
            weaponInput = null;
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
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left ||
                action != WeaponTouchAction.Reload)
                return;

            ResolveWeaponInput();
            if (weaponInput != null) weaponInput.Reload();
        }

        private void OnDisable() => ReleaseFire();
    }
}