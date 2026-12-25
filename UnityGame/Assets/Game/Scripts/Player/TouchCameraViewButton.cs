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
            RefreshLabel();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            if (rig == null) rig = camera.GetComponent<ThirdPersonCameraRig>();
            if (rig == null) return;
            rig.ToggleViewMode();
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            if (label == null) label = GetComponentInChildren<Text>(true);
            if (label == null) return;
            if (rig == null && Camera.main != null)
                rig = Camera.main.GetComponent<ThirdPersonCameraRig>();
            label.text = rig != null && rig.IsFirstPerson ? "1-ША ОСОБА" : "3-ТЯ ОСОБА";
        }
    }
}
