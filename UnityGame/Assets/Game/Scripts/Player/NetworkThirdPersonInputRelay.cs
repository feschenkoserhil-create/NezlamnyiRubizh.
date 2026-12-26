using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkThirdPersonInputRelay : NetworkBehaviour
    {
        [SerializeField] private ThirdPersonMotor motor;
        [SerializeField, Range(5f, 30f)] private float sendRate = 20f;
        [SerializeField] private float maximumAcceptedInputMagnitude = 1.05f;
        [SerializeField, Min(0.1f)] private float serverInputTimeout = 0.45f;
        private float nextSendAt;
        private float nextServerInputAt;
        private float nextServerJumpAt;
        private float lastServerInputAt;
        private bool serverInputTimedOut;
        private bool jumpPending;
        private uint nextInputSequence;
        private uint lastServerInputSequence;
        private bool hasServerInputSequence;
        [SerializeField] private Transform localCamera;
        private CombatHealth health;

        private void Awake()
        {
            if (motor == null) motor = GetComponent<ThirdPersonMotor>();
            health = GetComponent<CombatHealth>();
        }

        public override void OnNetworkSpawn()
        {
            if (motor == null) { Debug.LogError("NetworkThirdPersonInputRelay requires ThirdPersonMotor."); enabled = false; return; }
            motor.enabled = IsServer;
            motor.SetExternalNetworkInputMode(IsServer);
            lastServerInputAt = Time.unscaledTime;
            serverInputTimedOut = false;
            if (IsOwner && localCamera == null && Camera.main != null) localCamera = Camera.main.transform;
        }

        private void Update()
        {
            if (IsServer && motor != null &&
                !serverInputTimedOut &&
                Time.unscaledTime - lastServerInputAt > serverInputTimeout)
            {
                // If a mobile client drops packets or backgrounds the app, do not
                // let its last movement command keep driving the server character.
                motor.SetMoveInput(Vector2.zero);
                motor.SetSprint(false);
                motor.SetLeanInput(0f);
                serverInputTimedOut = true;
            }

            if (!IsOwner || motor == null || Time.unscaledTime < nextSendAt) return;
            nextSendAt = Time.unscaledTime + 1f / sendRate;
            Vector2 move = Vector2.ClampMagnitude(motor.CurrentMoveInput, 1f);
            bool sprint = motor.CurrentSprintInput;
            float lean = motor.CurrentLeanInput;
            byte stance = (byte)motor.CurrentStance;
            bool jump = jumpPending; jumpPending = false;
            float yaw = localCamera != null ? localCamera.eulerAngles.y : transform.eulerAngles.y;
            float pitch = localCamera != null ? Mathf.DeltaAngle(0f, localCamera.eulerAngles.x) : 0f;
            SubmitInputRpc(move, sprint, lean, stance, yaw, pitch, ++nextInputSequence);
            if (jump) SubmitJumpRpc();
        }

        public void SetLocalCamera(Transform cameraTransform) { if (IsOwner) localCamera = cameraTransform; }
        public void QueueNetworkJump() { if (IsOwner) jumpPending = true; }

        [Rpc(SendTo.Server, RequireOwnership = true, Delivery = RpcDelivery.Unreliable)]
        private void SubmitInputRpc(Vector2 move, bool sprint, float lean, byte stance, float cameraYaw, float cameraPitch, uint sequence, RpcParams rpcParams = default)
        {
            if (!IsServer || motor == null || rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (health != null && health.IsDead)
            {
                lastServerInputAt = Time.unscaledTime;
                serverInputTimedOut = false;
                motor.SetMoveInput(Vector2.zero); motor.SetSprint(false);
                motor.SetLeanInput(0f); motor.SetStance(SoldierStance.Standing); return;
            }
            // Movement is state, not an event: discard stale/out-of-order UDP snapshots
            // so an old packet can never rewind a newer position or camera direction.
            if (hasServerInputSequence && unchecked((int)(sequence - lastServerInputSequence)) <= 0)
                return;
            if (Time.unscaledTime < nextServerInputAt) return;
            nextServerInputAt = Time.unscaledTime + 1f / sendRate;
            lastServerInputSequence = sequence;
            hasServerInputSequence = true;
            // Reject malformed vectors before ClampMagnitude/CharacterController sees them.
            // NaN values can bypass ordinary magnitude comparisons and poison movement state.
            if (float.IsNaN(move.x) || float.IsInfinity(move.x) ||
                float.IsNaN(move.y) || float.IsInfinity(move.y) ||
                float.IsNaN(cameraYaw) || float.IsInfinity(cameraYaw) ||
                float.IsNaN(cameraPitch) || float.IsInfinity(cameraPitch) ||
                float.IsNaN(lean) || float.IsInfinity(lean) ||
                stance > (byte)SoldierStance.Prone) return;
            if (move.sqrMagnitude > maximumAcceptedInputMagnitude * maximumAcceptedInputMagnitude)
                move = Vector2.ClampMagnitude(move, 1f);
            cameraYaw = Mathf.Repeat(cameraYaw, 360f);
            lastServerInputAt = Time.unscaledTime;
            serverInputTimedOut = false;
            motor.SetStance((SoldierStance)stance);
            motor.SetMoveInput(move); motor.SetSprint(sprint);
            motor.SetLeanInput(Mathf.Clamp(lean, -1f, 1f));
            motor.SetServerCameraRotation(cameraYaw, cameraPitch);
        }

        // Jump is a one-shot action, unlike movement state. Send it reliably so
        // a single dropped unreliable movement snapshot cannot eat the jump press.
        [Rpc(SendTo.Server, RequireOwnership = true, Delivery = RpcDelivery.Reliable)]
        private void SubmitJumpRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || motor == null ||
                rpcParams.Receive.SenderClientId != OwnerClientId)
                return;
            if (health != null && health.IsDead) return;
            if (serverInputTimedOut || Time.unscaledTime - lastServerInputAt > serverInputTimeout)
                return;
            if (motor.CurrentStance != SoldierStance.Standing ||
                Time.unscaledTime < nextServerJumpAt)
                return;

            nextServerJumpAt = Time.unscaledTime + 0.25f;
            motor.QueueJump();
        }

        public override void OnNetworkDespawn()
        {
            if (motor != null) { motor.SetExternalNetworkInputMode(false); motor.enabled = true; }
        }
    }
}