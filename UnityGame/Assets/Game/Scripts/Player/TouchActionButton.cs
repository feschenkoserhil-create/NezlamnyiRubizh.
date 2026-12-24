using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    public enum TouchAction { Sprint, Jump, LeanLeft, LeanRight }

    public sealed class TouchActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private TouchAction action;
        [SerializeField] private ThirdPersonMotor motor;
        [SerializeField] private NetworkThirdPersonInputRelay networkRelay;

        private void Awake()
        {
            if (networkRelay == null)
            {
                NetworkThirdPersonInputRelay[] relays = FindObjectsByType<NetworkThirdPersonInputRelay>(FindObjectsSortMode.None);
                foreach (NetworkThirdPersonInputRelay relay in relays)
                    if (relay.IsOwner) { networkRelay = relay; break; }
            }
            if (motor == null && networkRelay != null) motor = networkRelay.GetComponent<ThirdPersonMotor>();
        }

        private void ResolveOwnedPlayer()
        {
            if (networkRelay != null && networkRelay.IsOwner) return;
            NetworkThirdPersonInputRelay[] relays = FindObjectsByType<NetworkThirdPersonInputRelay>(FindObjectsSortMode.None);
            foreach (NetworkThirdPersonInputRelay relay in relays)
            {
                if (!relay.IsOwner) continue;
                networkRelay = relay;
                motor = relay.GetComponent<ThirdPersonMotor>();
                return;
            }
            if (networkRelay == null && motor == null) motor = FindFirstObjectByType<ThirdPersonMotor>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            ResolveOwnedPlayer();
            if (motor == null) return;
            if (action == TouchAction.Sprint) motor.SetSprint(true);
            else if (action == TouchAction.LeanLeft) motor.SetLeanInput(-1f);
            else if (action == TouchAction.LeanRight) motor.SetLeanInput(1f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ResolveOwnedPlayer();
            if (motor == null) return;
            if (action == TouchAction.Sprint) motor.SetSprint(false);
            else if (action == TouchAction.LeanLeft || action == TouchAction.LeanRight)
                motor.SetLeanInput(0f);
        }

        private void OnDisable()
        {
            if (motor == null) return;
            if (action == TouchAction.Sprint) motor.SetSprint(false);
            else if (action == TouchAction.LeanLeft || action == TouchAction.LeanRight)
                motor.SetLeanInput(0f);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            ResolveOwnedPlayer();
            if (networkRelay != null && networkRelay.IsOwner) networkRelay.QueueNetworkJump();
            else if (motor != null) motor.QueueJump();
        }
    }
}
