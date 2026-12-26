using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NezlamnyiRubizh.Player
{
    /// <summary>In-match mobile toggle between first-person and third-person camera.</summary>
    public sealed class TouchCameraViewButton : MonoBehaviour, IPointerClickHandler
    {
        private Text label;
        private ThirdPersonCameraRig rig;

        private void Awake()
        {
            label = GetComponentInChildren<Text>(true);
            ResolveCameraRig();
            RefreshLabel();
        }

        private void OnEnable()
        {
            ResolveCameraRig();
            RefreshLabel();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            ResolveCameraRig();
            if (rig == null) return;

            rig.ToggleViewMode();
            RefreshLabel();
        }

        private void ResolveCameraRig()
        {
            if (rig != null && rig.isActiveAndEnabled) return;

            rig = null;
            ThirdPersonCameraRig[] candidates =
                FindObjectsByType<ThirdPersonCameraRig>(FindObjectsSortMode.None);
            for (int i = 0; i < candidates.Length; i++)
            {
                ThirdPersonCameraRig candidate = candidates[i];
                if (candidate == null || !candidate.isActiveAndEnabled) continue;
                rig = candidate;
                break;
            }

            // Keep the explicit main-camera lookup as a fallback for scenes that
            // have not yet enabled the owning player's rig during initialisation.
            if (rig == null && Camera.main != null)
                rig = Camera.main.GetComponent<ThirdPersonCameraRig>();
        }

        private void RefreshLabel()
        {
            if (label == null) label = GetComponentInChildren<Text>(true);
            if (label == null) return;

            ResolveCameraRig();
            label.text = rig != null && rig.IsFirstPerson ? "1-ША ОСОБА" : "3-ТЯ ОСОБА";
        }
    }
}
