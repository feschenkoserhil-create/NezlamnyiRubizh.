using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Networked push-to-talk state. Tap to request transmit, tap again to stop.
    /// This synchronizes radio state only; it does not encode or transport voice audio.
    /// Connect onTransmitStarted/onTransmitStopped to a separately configured voice service.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkRadioTransmitter : NetworkBehaviour
    {
        [SerializeField] private UnityEvent onTransmitStarted;
        [SerializeField] private UnityEvent onTransmitStopped;
        [SerializeField] private AudioSource radioClick;
        [SerializeField] private AudioClip startClick;
        [SerializeField] private AudioClip stopClick;

        private readonly NetworkVariable<bool> transmitting = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public bool IsTransmitting => transmitting.Value;

        public override void OnNetworkSpawn()
        {
            transmitting.OnValueChanged += OnTransmitStateChanged;
        }

        public override void OnNetworkDespawn()
        {
            transmitting.OnValueChanged -= OnTransmitStateChanged;
            // A client can disconnect while transmitting. Clear the replicated
            // channel state on the server so the squad radio cannot remain stuck open.
            if (IsServer && transmitting.Value)
                transmitting.Value = false;
        }

        public void Toggle()
        {
            if (!IsSpawned || !IsOwner) return;
            RequestTransmitStateRpc(!transmitting.Value);
        }

        public void StopTransmit()
        {
            if (!IsSpawned || !IsOwner || !transmitting.Value) return;
            RequestTransmitStateRpc(false);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void RequestTransmitStateRpc(bool requestedState, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId) return;
            transmitting.Value = requestedState;
        }

        private void OnTransmitStateChanged(bool previous, bool current)
        {
            AudioClip clip = current ? startClick : stopClick;
            if (radioClick != null && clip != null) radioClick.PlayOneShot(clip);
            if (current) onTransmitStarted?.Invoke();
            else onTransmitStopped?.Invoke();
        }

        private void OnDisable()
        {
            if (IsOwner) StopTransmit();
        }
    }
}
