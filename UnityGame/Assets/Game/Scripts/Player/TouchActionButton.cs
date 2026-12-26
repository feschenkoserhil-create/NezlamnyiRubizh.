using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    public enum TouchAction { Sprint, Jump, LeanLeft, LeanRight, Kneel, Crouch, Prone }

    public sealed class TouchActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IPointerExitHandler
    {
        [SerializeField] private TouchAction action;
        [SerializeField] private ThirdPersonMotor motor;
        [SerializeField] private NetworkThirdPersonInputRelay networkRelay;

        private void Awake() { ResolveOwnedPlayer(); }
        private void ResolveOwnedPlayer()
        {
            if (networkRelay != null && networkRelay.IsOwner) return;
            NetworkThirdPersonInputRelay[] relays = FindObjectsByType<NetworkThirdPersonInputRelay>(FindObjectsSortMode.None);
            foreach (NetworkThirdPersonInputRelay relay in relays)
                if (relay.IsOwner) { networkRelay = relay; motor = relay.GetComponent<ThirdPersonMotor>(); return; }
            if (networkRelay == null && motor == null) motor = FindFirstObjectByType<ThirdPersonMotor>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            ResolveOwnedPlayer();
            if (motor == null) return;
            if (action == TouchAction.Sprint) motor.SetSprint(true);
            else if (action == TouchAction.LeanLeft) motor.SetLeanButton(true, true);
            else if (action == TouchAction.LeanRight) motor.SetLeanButton(false, true);
        }

        public void OnPointerUp(PointerEventData eventData) => ReleaseContinuousAction();

        public void OnPointerExit(PointerEventData eventData) => ReleaseContinuousAction();

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ReleaseContinuousAction();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ReleaseContinuousAction();
        }

        private void OnDisable() => ReleaseContinuousAction();

        private void ReleaseContinuousAction()
        {
            if (motor == null) return;
            if (action == TouchAction.Sprint) motor.SetSprint(false);
            else if (action == TouchAction.LeanLeft) motor.SetLeanButton(true, false);
            else if (action == TouchAction.LeanRight) motor.SetLeanButton(false, false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            ResolveOwnedPlayer();
            if (motor == null) return;
            if (action == TouchAction.Jump)
            {
                if (networkRelay != null && networkRelay.IsOwner) networkRelay.QueueNetworkJump();
                else motor.QueueJump();
            }
            else if (action == TouchAction.Kneel) motor.ToggleStance(SoldierStance.Kneeling);
            else if (action == TouchAction.Crouch) motor.ToggleStance(SoldierStance.Crouching);
            else if (action == TouchAction.Prone) motor.ToggleStance(SoldierStance.Prone);
        }
    }
}