using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    public sealed class CameraLookTouchArea : MonoBehaviour, IDragHandler
    {
        [SerializeField] private ThirdPersonCameraRig cameraRig;

        private void Awake()
        {
            if (cameraRig == null) cameraRig = FindFirstObjectByType<ThirdPersonCameraRig>();
        }

        public void OnDrag(PointerEventData eventData)
        {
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
