using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Server-authoritative building entry/exit teleport for the owning player.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkBuildingInterior : NetworkBehaviour
    {
        private readonly NetworkVariable<bool> insideBuilding = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private CharacterController characterController;
        public bool IsInsideBuilding => insideBuilding.Value;

        private void Awake() => characterController = GetComponent<CharacterController>();

        public void RequestBuildingTeleport(Vector3 destination, bool entering)
        {
            if (!IsSpawned || !IsOwner) return;
            RequestBuildingTeleportRpc(destination, entering);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void RequestBuildingTeleportRpc(Vector3 destination, bool entering,
            RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (insideBuilding.Value == entering) return;
            if (Vector3.Distance(transform.position, destination) > 35f) return;
            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (characterController != null) characterController.enabled = false;
            transform.position = destination;
            if (characterController != null) characterController.enabled = true;
            insideBuilding.Value = entering;
        }
    }
}