using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Relays owner touch/keyboard input to the server. The server runs the actual
    /// CharacterController simulation; clients receive movement through NetworkTransform.
    /// Configure the player's NetworkTransform for server authority.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkThirdPersonInputRelay : NetworkBehaviour
    {
        [SerializeField] private ThirdPersonMotor motor;
        [SerializeField, Range(5f, 30f)] private float sendRate = 20f;
        [SerializeField] private float maximumAcceptedInputMagnitude = 1.05f;
        private float nextSendAt;
        private float nextServerInputAt;
        private bool jumpPending;
        [SerializeField] private Transform localCamera;
        private CombatHealth health;

        private void Awake()
        {
            if (motor == null) motor = GetComponent<ThirdPersonMotor>();
            health = GetComponent<CombatHealth>();
        }

        public override void OnNetworkSpawn()
        {
            if (motor == null)
            {
                Debug.LogError("NetworkThirdPersonInputRelay requires ThirdPersonMotor.");
                enabled = false;
                return;
            }
            motor.enabled = IsServer;
            motor.SetExternalNetworkInputMode(IsServer);
            if (IsOwner && localCamera == null && Camera.main != null) localCamera = Camera.main.transform;
        }

        private void Update()
        {
            if (!IsOwner || motor == null || Time.unscaledTime < nextSendAt) return;
            nextSendAt = Time.unscaledTime + 1f / sendRate;
            Vector2 move = Vector2.ClampMagnitude(motor.CurrentMoveInput, 1f);
            bool sprint = motor.CurrentSprintInput;
            float lean = motor.CurrentLeanInput;
            bool jump = jumpPending;
            jumpPending = false;
            float yaw = localCamera != null ? localCamera.eulerAngles.y : transform.eulerAngles.y;
            SubmitInputRpc(move, sprint, jump, lean, yaw);
        }

        public void SetLocalCamera(Transform cameraTransform)
        {
            if (IsOwner) localCamera = cameraTransform;
        }

        public void QueueNetworkJump()
        {
            if (IsOwner) jumpPending = true;
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void SubmitInputRpc(Vector2 move, bool sprint, bool jump, float lean, float cameraYaw, RpcParams rpcParams = default)
        {
            if (!IsServer || motor == null || rpcParams.Receive.SenderClientId != OwnerClientId)
                return;
            if (health != null && health.IsDead)
            {
                motor.SetMoveInput(Vector2.zero);
                motor.SetSprint(false);
                motor.SetLeanInput(0f);
                return;
            }
            if (Time.unscaledTime < nextServerInputAt) return;
            nextServerInputAt = Time.unscaledTime + 1f / sendRate;
            if (float.IsNaN(cameraYaw) || float.IsInfinity(cameraYaw) ||
                float.IsNaN(lean) || float.IsInfinity(lean)) return;
            if (move.sqrMagnitude > maximumAcceptedInputMagnitude * maximumAcceptedInputMagnitude)
                move = Vector2.ClampMagnitude(move, 1f);
            motor.SetMoveInput(move);
            motor.SetSprint(sprint);
            motor.SetLeanInput(Mathf.Clamp(lean, -1f, 1f));
            motor.SetServerCameraYaw(cameraYaw);
            if (jump) motor.QueueJump();
        }

        public override void OnNetworkDespawn()
        {
            if (motor != null)
            {
                motor.SetExternalNetworkInputMode(false);
                motor.enabled = true;
            }
        }
    }
}
