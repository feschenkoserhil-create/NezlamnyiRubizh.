using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    public enum TouchAction { Sprint, Jump }

    public sealed class TouchActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private TouchAction action;
        [SerializeField] private ThirdPersonMotor motor;
        [SerializeField] private NetworkThirdPersonInputRelay networkRelay;

        private void Awake()
        {
            if (motor == null) motor = FindFirstObjectByType<ThirdPersonMotor>();
            if (networkRelay == null) networkRelay = FindFirstObjectByType<NetworkThirdPersonInputRelay>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (motor != null && action == TouchAction.Sprint) motor.SetSprint(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (motor != null && action == TouchAction.Sprint) motor.SetSprint(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (networkRelay != null && networkRelay.IsOwner) networkRelay.QueueNetworkJump();
            else if (motor != null) motor.QueueJump();
        }
    }
}
