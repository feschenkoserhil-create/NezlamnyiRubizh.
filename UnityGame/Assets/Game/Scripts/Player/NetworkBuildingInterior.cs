using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Server-authoritative building entry/exit teleport for the owning player.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkBuildingInterior : NetworkBehaviour
    {
        private const float MaximumDoorwayDistance = 12f;
        private const float TeleportCooldownSeconds = 0.65f;

        private readonly NetworkVariable<bool> insideBuilding = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private CharacterController characterController;
        private ThirdPersonMotor motor;
        private double nextTeleportTime;

        public bool IsInsideBuilding => insideBuilding.Value;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            motor = GetComponent<ThirdPersonMotor>();
        }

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
            if (NetworkManager == null || NetworkManager.ShutdownInProgress) return;
            if (NetworkManager.ServerTime.Time < nextTeleportTime) return;
            if (!IsFinite(destination) || !IsFinite(transform.position)) return;

            // Door interactions may only move a player a short distance. Reject
            // malformed or remote client-supplied destinations on the server.
            if ((destination - transform.position).sqrMagnitude >
                MaximumDoorwayDistance * MaximumDoorwayDistance) return;

            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (motor == null) motor = GetComponent<ThirdPersonMotor>();

            if (characterController != null) characterController.enabled = false;
            transform.position = destination;
            if (characterController != null) characterController.enabled = true;

            // Clear stale movement/jump input so it cannot carry through a doorway.
            if (motor != null) motor.ResetMotion();

            insideBuilding.Value = entering;
            nextTeleportTime = NetworkManager.ServerTime.Time + TeleportCooldownSeconds;
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}