using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    public enum TouchAction { Sprint, Jump }

    public sealed class TouchActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private TouchAction action;
        [SerializeField] private ThirdPersonMotor motor;

        private void Awake()
        {
            if (motor == null) motor = FindFirstObjectByType<ThirdPersonMotor>();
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
            if (motor != null && action == TouchAction.Jump) motor.QueueJump();
        }
    }
}
