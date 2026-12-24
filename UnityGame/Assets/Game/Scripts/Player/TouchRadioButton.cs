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
            if (transmitter == null)
            {
                NetworkRadioTransmitter[] radios =
                    FindObjectsByType<NetworkRadioTransmitter>(FindObjectsSortMode.None);
                foreach (NetworkRadioTransmitter candidate in radios)
                {
                    if (candidate != null && candidate.IsSpawned && candidate.IsOwner)
                    {
                        transmitter = candidate;
                        break;
                    }
                }
            }
            if (transmitter != null) transmitter.Toggle();
        }
    }
}
