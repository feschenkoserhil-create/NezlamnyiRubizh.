using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Hold-to-aim control for the local third-person shoulder camera.</summary>
    public sealed class TouchAimButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private ThirdPersonCameraRig cameraRig;

        private void ResolveCamera()
        {
            if (cameraRig != null && cameraRig.isActiveAndEnabled) return;
            cameraRig = null;
            ThirdPersonCameraRig[] rigs =
                FindObjectsByType<ThirdPersonCameraRig>(FindObjectsSortMode.None);
            foreach (ThirdPersonCameraRig candidate in rigs)
            {
                if (candidate != null && candidate.isActiveAndEnabled)
                {
                    cameraRig = candidate;
                    break;
                }
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            ResolveCamera();
            if (cameraRig != null) cameraRig.SetAiming(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (cameraRig != null) cameraRig.SetAiming(false);
        }

        private void OnDisable()
        {
            if (cameraRig != null) cameraRig.SetAiming(false);
        }
    }
}
