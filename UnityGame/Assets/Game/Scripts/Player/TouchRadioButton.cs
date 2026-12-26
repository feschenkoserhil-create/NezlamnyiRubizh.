using UnityEngine;
using UnityEngine.EventSystems;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Tap-to-toggle network radio transmit control for the locally owned player.</summary>
    public sealed class TouchRadioButton : MonoBehaviour, IPointerClickHandler
    {
        private NetworkRadioTransmitter transmitter;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
                return;

            // The previous owner object can be despawned on death/respawn.
            // Never keep a stale NetworkBehaviour reference across that lifecycle.
            if (transmitter == null || !transmitter.IsSpawned || !transmitter.IsOwner)
                transmitter = FindOwnedTransmitter();

            if (transmitter != null && transmitter.IsSpawned && transmitter.IsOwner)
                transmitter.Toggle();
        }

        private static NetworkRadioTransmitter FindOwnedTransmitter()
        {
            NetworkRadioTransmitter[] radios =
                FindObjectsByType<NetworkRadioTransmitter>(FindObjectsSortMode.None);
            foreach (NetworkRadioTransmitter candidate in radios)
            {
                if (candidate != null && candidate.IsSpawned && candidate.IsOwner)
                    return candidate;
            }
            return null;
        }

        private void OnDisable()
        {
            // Force a fresh owner lookup when the HUD is re-enabled.
            transmitter = null;
        }
    }
}