using UnityEngine;
using UnityEngine.Events;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Tap once to open radio transmit; tap again to stop transmitting.</summary>
    public sealed class ToggleRadio : MonoBehaviour
    {
        [SerializeField] private UnityEvent onTransmitStarted;
        [SerializeField] private UnityEvent onTransmitStopped;
        [SerializeField] private AudioSource radioClick;
        [SerializeField] private AudioClip startClick;
        [SerializeField] private AudioClip stopClick;
        public bool IsTransmitting { get; private set; }

        public void Toggle()
        {
            IsTransmitting = !IsTransmitting;
            if (radioClick != null)
            {
                AudioClip clip = IsTransmitting ? startClick : stopClick;
                if (clip != null) radioClick.PlayOneShot(clip);
            }
            if (IsTransmitting) onTransmitStarted?.Invoke();
            else onTransmitStopped?.Invoke();
        }

        public void StopTransmit()
        {
            if (!IsTransmitting) return;
            IsTransmitting = false;
            onTransmitStopped?.Invoke();
        }

        private void OnDisable() => StopTransmit();
    }
}
