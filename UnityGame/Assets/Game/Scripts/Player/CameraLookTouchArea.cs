using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    public sealed class CameraLookTouchArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private ThirdPersonCameraRig cameraRig;
        private int activePointerId = int.MinValue;

        private void Awake()
        {
            if (cameraRig == null) cameraRig = FindFirstObjectByType<ThirdPersonCameraRig>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId == int.MinValue)
                activePointerId = eventData.pointerId;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
                activePointerId = int.MinValue;
        }

        private void OnDisable()
        {
            activePointerId = int.MinValue;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) activePointerId = int.MinValue;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) activePointerId = int.MinValue;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            // The scene Canvas is created before the network player prefab is spawned.
            // Resolve lazily so the first camera drag after joining actually works.
            if (cameraRig == null || !cameraRig.isActiveAndEnabled)
            {
                ThirdPersonCameraRig[] rigs =
                    FindObjectsByType<ThirdPersonCameraRig>(FindObjectsSortMode.None);
                cameraRig = null;
                foreach (ThirdPersonCameraRig candidate in rigs)
                {
                    if (candidate != null && candidate.isActiveAndEnabled)
                    {
                        cameraRig = candidate;
                        break;
                    }
                }
            }
            if (cameraRig != null) cameraRig.AddLookInput(eventData.delta);
        }
    }
}
