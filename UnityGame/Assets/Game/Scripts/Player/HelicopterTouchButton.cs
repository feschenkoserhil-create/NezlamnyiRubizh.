using UnityEngine;
using UnityEngine.EventSystems;
using NezlamnyiRubizh.Vehicles;

namespace NezlamnyiRubizh.Player
{
    public enum HelicopterTouchAction : byte
    {
        Climb, Descend, Forward, Backward, YawLeft, YawRight, BankLeft, BankRight, EnterOrExit
    }

    /// <summary>Mobile helicopter buttons: hold to fly, tap to enter or leave.</summary>
    public sealed class HelicopterTouchButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private HelicopterTouchAction action;
        private HelicopterInputBridge bridge;
        private bool held;
        private int pointerId = int.MinValue;

        private void ResolveBridge()
        {
            if (bridge != null && bridge.IsLocalPilot) return;
            bridge = null;
            foreach (HelicopterInputBridge item in FindObjectsByType<HelicopterInputBridge>(FindObjectsSortMode.None))
                if (item != null && item.IsLocalPilot) { bridge = item; break; }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (action == HelicopterTouchAction.EnterOrExit || held) return;
            ResolveBridge();
            if (bridge == null) return;
            held = true;
            pointerId = eventData.pointerId;
            Apply(1f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!held || (eventData != null && eventData.pointerId != pointerId)) return;
            Apply(0f);
            held = false;
            pointerId = int.MinValue;
        }

        private void Apply(float value)
        {
            if (bridge == null) return;
            switch (action)
            {
                case HelicopterTouchAction.Climb: bridge.SetLift(value); break;
                case HelicopterTouchAction.Descend: bridge.SetLift(-value); break;
                case HelicopterTouchAction.Forward: bridge.SetPitch(value); break;
                case HelicopterTouchAction.Backward: bridge.SetPitch(-value); break;
                case HelicopterTouchAction.YawLeft: bridge.SetYaw(-value); break;
                case HelicopterTouchAction.YawRight: bridge.SetYaw(value); break;
                case HelicopterTouchAction.BankLeft: bridge.SetRoll(-value); break;
                case HelicopterTouchAction.BankRight: bridge.SetRoll(value); break;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (action != HelicopterTouchAction.EnterOrExit) return;
            ResolveBridge();
            if (bridge == null || !bridge.IsLocalPilot)
            {
                // The bridge also handles the nearest unoccupied aircraft.
                if (bridge == null)
                {
                    HelicopterInputBridge[] all = FindObjectsByType<HelicopterInputBridge>(FindObjectsSortMode.None);
                    if (all.Length > 0) bridge = all[0];
                }
            }
            bridge?.EnterOrExit();
        }

        private void OnApplicationFocus(bool focus) { if (!focus) Release(); }
        private void OnApplicationPause(bool paused) { if (paused) Release(); }
        private void OnDisable() => Release();
        private void Release() { if (held) { Apply(0f); held = false; pointerId = int.MinValue; } }
    }
}