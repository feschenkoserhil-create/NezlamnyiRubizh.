using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [SerializeField] private ThirdPersonMotor motor;
        private NetworkThirdPersonInputRelay networkRelay;
        [SerializeField, Range(20f, 180f)] private float radius = 90f;
        private Camera uiCamera;
        private int activePointerId = int.MinValue;

        private void Awake()
        {
            if (background == null) background = transform as RectTransform;
            ResolveOwnedMotor();
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                uiCamera = canvas.worldCamera;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue) return;
            activePointerId = eventData.pointerId;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId) UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            // Ignore other fingers: releasing the camera/fire finger must not
            // cancel movement while the joystick finger is still held down.
            if (eventData.pointerId != activePointerId) return;
            activePointerId = int.MinValue;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
            ResolveOwnedMotor();
            if (motor != null) motor.SetMoveInput(Vector2.zero);
        }

        private void OnDisable()
        {
            activePointerId = int.MinValue;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
            ResolveOwnedMotor();
            if (motor != null) motor.SetMoveInput(Vector2.zero);
        }

        private void ResolveOwnedMotor()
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

        private void UpdateStick(PointerEventData eventData)
        {
            ResolveOwnedMotor();
            if (background == null || handle == null || motor == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, uiCamera, out Vector2 local))
                return;
            Vector2 value = Vector2.ClampMagnitude(local / radius, 1f);
            handle.anchoredPosition = value * radius;
            motor.SetMoveInput(value);
        }
    }
}
