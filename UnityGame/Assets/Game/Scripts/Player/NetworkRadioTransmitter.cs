using NezlamnyiRubizh.Combat;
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
        private bool localTransmitRequested;
        private CombatHealth ownerHealth;

        public bool IsTransmitting => transmitting.Value;

        public override void OnNetworkSpawn()
        {
            transmitting.OnValueChanged += OnTransmitStateChanged;
            localTransmitRequested = transmitting.Value;
            ownerHealth = GetComponentInParent<CombatHealth>();
            if (ownerHealth != null) ownerHealth.Died += OnOwnerDied;
        }

        public override void OnNetworkDespawn()
        {
            transmitting.OnValueChanged -= OnTransmitStateChanged;
            if (ownerHealth != null) ownerHealth.Died -= OnOwnerDied;
            localTransmitRequested = false;
            // A client can disconnect while transmitting. Clear the replicated
            // channel state on the server so the squad radio cannot remain stuck open.
            if (IsServer && transmitting.Value)
                transmitting.Value = false;
        }

        public void Toggle()
        {
            if (!IsSpawned || !IsOwner || (ownerHealth != null && ownerHealth.IsDead)) return;
            // Use the locally requested state, not the last replicated server value.
            // This makes two quick taps reliably start and stop despite network latency.
            localTransmitRequested = !localTransmitRequested;
            RequestTransmitStateRpc(localTransmitRequested);
        }

        public void StopTransmit()
        {
            if (!IsSpawned || !IsOwner || !localTransmitRequested) return;
            localTransmitRequested = false;
            RequestTransmitStateRpc(false);
        }

        private void OnOwnerDied()
        {
            localTransmitRequested = false;
            if (IsServer) transmitting.Value = false;
            else if (IsOwner && IsSpawned) RequestTransmitStateRpc(false);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void RequestTransmitStateRpc(bool requestedState, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId) return;

            // A delayed "start transmitting" packet must never reopen the radio
            // after the owner has died. Death is checked again on the server,
            // rather than trusting the client's local Toggle() guard.
            if (requestedState && ownerHealth != null && ownerHealth.IsDead)
                requestedState = false;

            if (transmitting.Value != requestedState)
                transmitting.Value = requestedState;
        }

        private void OnTransmitStateChanged(bool previous, bool current)
        {
            localTransmitRequested = current;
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
