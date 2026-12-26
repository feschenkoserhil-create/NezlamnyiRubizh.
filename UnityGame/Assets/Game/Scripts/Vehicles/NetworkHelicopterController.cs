using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Vehicles
{
    /// <summary>Server-authoritative helicopter flight and pilot seat. Mobile HUD can drive SetFlightInput.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
    public sealed class NetworkHelicopterController : NetworkBehaviour
    {
        [SerializeField] private Transform pilotSeat;
        [SerializeField] private Transform exitPoint;
        [SerializeField] private Transform mainRotor;
        [SerializeField] private Transform tailRotor;
        [SerializeField, Min(1f)] private float enterRadius = 5f;
        [SerializeField, Min(100f)] private float liftForce = 60000f;
        [SerializeField, Min(1f)] private float pitchTorque = 6800f;
        [SerializeField, Min(1f)] private float rollTorque = 6800f;
        [SerializeField, Min(1f)] private float yawTorque = 2600f;
        [SerializeField, Range(0f, 1f)] private float stability = 0.22f;
        [SerializeField, Min(0.1f)] private float inputTimeout = 0.6f;

        private readonly NetworkVariable<ulong> pilotId = new NetworkVariable<ulong>(
            ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private Rigidbody body;
        private float lift, pitch, yaw, roll, lastInputAt;
        private float nextInputAt;
        private float nextControlSyncAt;
        private bool localPilotControlApplied;
        private const float InputRate = 15f;

        public bool IsOccupied => pilotId.Value != ulong.MaxValue;
        public bool IsLocalPilot => IsSpawned && IsOccupied && pilotId.Value == NetworkManager.LocalClientId;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 3200f;
            body.drag = 0.18f;
            body.angularDrag = 1.8f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.useGravity = true;
        }

        public override void OnNetworkSpawn()
        {
            body.isKinematic = !IsServer;
            pilotId.OnValueChanged += OnPilotChanged;
            if (IsServer && NetworkManager != null)
                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
            ApplyPilotControlState();
        }

        public override void OnNetworkDespawn()
        {
            RestoreLocalPlayerControl();
            pilotId.OnValueChanged -= OnPilotChanged;
            if (NetworkManager != null)
                NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        public void RequestPilotSeat()
        {
            if (IsSpawned && IsClient && !IsOccupied) RequestPilotRpc();
        }

        public void RequestLeavePilotSeat()
        {
            if (IsLocalPilot) RequestLeaveRpc();
        }

        // lift: -1..1 (hover at approximately 0.55), pitch/roll/yaw: -1..1.
        public void SetFlightInput(float liftInput, float pitchInput, float yawInput, float rollInput)
        {
            if (!IsLocalPilot) return;
            lift = Mathf.Clamp(liftInput, -1f, 1f);
            pitch = Mathf.Clamp(pitchInput, -1f, 1f);
            yaw = Mathf.Clamp(yawInput, -1f, 1f);
            roll = Mathf.Clamp(rollInput, -1f, 1f);
        }

        private void Update()
        {
            // NetworkVariable callbacks can arrive before the local PlayerObject exists.
            // Retry at a low rate so late-spawned clients still apply the pilot movement lock.
            if (Time.unscaledTime >= nextControlSyncAt)
            {
                nextControlSyncAt = Time.unscaledTime + 0.25f;
                ApplyPilotControlState();
            }

            if (mainRotor != null) mainRotor.Rotate(Vector3.up, 1050f * Time.deltaTime, Space.Self);
            if (tailRotor != null) tailRotor.Rotate(Vector3.right, 1550f * Time.deltaTime, Space.Self);

            if (!IsLocalPilot) return;
            if (Keyboard.current != null)
            {
                bool keyboardActive = Keyboard.current.spaceKey.isPressed ||
                    Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.wKey.isPressed ||
                    Keyboard.current.sKey.isPressed || Keyboard.current.aKey.isPressed ||
                    Keyboard.current.dKey.isPressed || Keyboard.current.eKey.isPressed ||
                    Keyboard.current.qKey.isPressed;
                if (keyboardActive)
                {
                    lift = Keyboard.current.spaceKey.isPressed ? 1f :
                        Keyboard.current.leftCtrlKey.isPressed ? -1f : 0f;
                    pitch = (Keyboard.current.wKey.isPressed ? 1f : 0f) -
                        (Keyboard.current.sKey.isPressed ? 1f : 0f);
                    roll = (Keyboard.current.dKey.isPressed ? 1f : 0f) -
                        (Keyboard.current.aKey.isPressed ? 1f : 0f);
                    yaw = (Keyboard.current.eKey.isPressed ? 1f : 0f) -
                        (Keyboard.current.qKey.isPressed ? 1f : 0f);
                }
            }
            // Android touch input is submitted too; no keyboard is required on mobile.
            if (Time.unscaledTime >= nextInputAt)
            {
                nextInputAt = Time.unscaledTime + 1f / InputRate;
                SubmitFlightInputRpc(lift, pitch, yaw, roll);
            }
        }

        private void FixedUpdate()
        {
            if (!IsServer) return;
            if (!IsOccupied)
            {
                lift = 0f;
                pitch = yaw = roll = 0f;
                return;
            }

            if (NetworkManager.ConnectedClients.TryGetValue(pilotId.Value, out NetworkClient pilot) &&
                pilot.PlayerObject != null)
            {
                CombatHealth health = pilot.PlayerObject.GetComponent<CombatHealth>();
                if (health != null && health.IsDead) { ReleasePilot(pilot.PlayerObject); return; }
            }

            if (Time.unscaledTime - lastInputAt > inputTimeout)
                lift = pitch = yaw = roll = 0f;

            float collective = Mathf.Clamp01(0.55f + lift * 0.45f);
            body.AddForce(transform.up * (liftForce * collective), ForceMode.Force);
            body.AddRelativeTorque(Vector3.right * (pitch * pitchTorque), ForceMode.Force);
            body.AddRelativeTorque(Vector3.forward * (-roll * rollTorque), ForceMode.Force);
            body.AddRelativeTorque(Vector3.up * (yaw * yawTorque), ForceMode.Force);
            Vector3 levelTorque = Vector3.Cross(transform.up, Vector3.up);
            body.AddTorque(levelTorque * stability * body.mass, ForceMode.Force);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RequestPilotRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!IsServer || IsOccupied ||
                !NetworkManager.ConnectedClients.TryGetValue(sender, out NetworkClient client) ||
                client.PlayerObject == null || !client.PlayerObject.IsSpawned ||
                (client.PlayerObject.transform.position - transform.position).sqrMagnitude > enterRadius * enterRadius)
                return;
            CombatHealth health = client.PlayerObject.GetComponent<CombatHealth>();
            if (health != null && health.IsDead) return;
            if (client.PlayerObject.GetComponentInParent<NetworkVehicleController>() != null ||
                client.PlayerObject.GetComponentInParent<NetworkHelicopterController>() != null) return;
            if (pilotSeat == null || !client.PlayerObject.TrySetParent(NetworkObject, true)) return;
            pilotId.Value = sender;
            client.PlayerObject.transform.SetPositionAndRotation(pilotSeat.position, pilotSeat.rotation);
            SetPlayerControl(client.PlayerObject, false);
            lastInputAt = Time.unscaledTime;
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RequestLeaveRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != pilotId.Value) return;
            if (NetworkManager.ConnectedClients.TryGetValue(pilotId.Value, out NetworkClient client) &&
                client.PlayerObject != null) ReleasePilot(client.PlayerObject);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void SubmitFlightInputRpc(float newLift, float newPitch, float newYaw, float newRoll,
            RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != pilotId.Value) return;
            lift = Mathf.Clamp(newLift, -1f, 1f);
            pitch = Mathf.Clamp(newPitch, -1f, 1f);
            yaw = Mathf.Clamp(newYaw, -1f, 1f);
            roll = Mathf.Clamp(newRoll, -1f, 1f);
            lastInputAt = Time.unscaledTime;
        }

        private void OnPilotChanged(ulong previousPilot, ulong newPilot)
        {
            ApplyPilotControlState();
        }

        private void ApplyPilotControlState()
        {
            if (NetworkManager == null || NetworkManager.LocalClient == null) return;
            NetworkObject localPlayer = NetworkManager.LocalClient.PlayerObject;
            if (localPlayer == null) return;
            bool isLocalPilot = pilotId.Value == NetworkManager.LocalClientId;
            if (isLocalPilot)
            {
                SetPlayerControl(localPlayer, false);
                localPilotControlApplied = true;
            }
            else
            {
                // Only the helicopter that disabled this local player's controls may restore them.
                // Other unoccupied helicopters must never re-enable a pilot's movement.
                RestoreLocalPlayerControl();
            }
        }

        private void RestoreLocalPlayerControl()
        {
            if (!localPilotControlApplied) return;
            if (NetworkManager != null && NetworkManager.LocalClient != null)
            {
                NetworkObject localPlayer = NetworkManager.LocalClient.PlayerObject;
                if (localPlayer != null) SetPlayerControl(localPlayer, true);
            }
            localPilotControlApplied = false;
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (IsServer && clientId == pilotId.Value) pilotId.Value = ulong.MaxValue;
        }

        private void ReleasePilot(NetworkObject player)
        {
            if (player == null) return;
            player.TryRemoveParent(true);
            Vector3 exit = exitPoint != null ? exitPoint.position : transform.position + transform.right * 4f;
            player.transform.SetPositionAndRotation(exit, Quaternion.LookRotation(transform.forward, Vector3.up));
            SetPlayerControl(player, true);
            pilotId.Value = ulong.MaxValue;
            lift = pitch = yaw = roll = 0f;
        }

        private static void SetPlayerControl(NetworkObject player, bool enabled)
        {
            ThirdPersonMotor motor = player.GetComponent<ThirdPersonMotor>();
            if (motor != null) motor.enabled = enabled;
            CharacterController character = player.GetComponent<CharacterController>();
            if (character != null) character.enabled = enabled;
        }
    }
}