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
            if (cameraRig != null) cameraRig.AddLookInput(eventData.delta);
        }
    }
}
