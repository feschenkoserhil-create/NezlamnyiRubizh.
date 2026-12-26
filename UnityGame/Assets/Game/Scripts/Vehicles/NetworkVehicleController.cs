using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Items;

namespace NezlamnyiRubizh.Vehicles
{
    /// <summary>
    /// Server-authoritative vehicle seat and driving input.
    /// Add NetworkObject + server-authoritative NetworkTransform, VehicleDriveController,
    /// Rigidbody/WheelColliders and this component to the vehicle prefab.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(VehicleDriveController))]
    public sealed class NetworkVehicleController : NetworkBehaviour
    {
        [SerializeField, Min(1f)] private float enterRadius = 3.5f;
        [SerializeField, Range(5f, 30f)] private float inputSendRate = 15f;
        [SerializeField, Min(0.1f)] private float maximumInputMagnitude = 1.05f;
        [SerializeField, Min(0.1f)] private float driverInputTimeout = 0.5f;
        [SerializeField] private VehicleAudio vehicleAudio;
        [SerializeField] private Transform driverSeat;
        [SerializeField] private Transform exitPoint;

        private readonly NetworkVariable<byte> replicatedPaintStyle = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> replicatedBrakeLamp = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> replicatedReverseLamp = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<ulong> driverClientId = new NetworkVariable<ulong>(
            ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private VehicleDriveController drive;
        private Rigidbody body;
        private float throttle;
        private float steering;
        private float brake;
        private bool handbrake;
        private float nextInputAt;
        private float nextServerInputAt;
        private float nextServerHornAt;
        private float lastServerInputAt;
        private bool driverInputTimedOut;
        private Renderer[] paintRenderers;
        private MaterialPropertyBlock paintBlock;

        public bool IsOccupied => driverClientId.Value != ulong.MaxValue;
        public ulong DriverClientId => driverClientId.Value;
        public bool IsLocalDriver => IsSpawned && IsOccupied && driverClientId.Value == NetworkManager.LocalClientId;

        private void Awake()
        {
            drive = GetComponent<VehicleDriveController>();
            body = GetComponent<Rigidbody>();
            if (vehicleAudio == null) vehicleAudio = GetComponentInChildren<VehicleAudio>();
            paintRenderers = GetComponentsInChildren<Renderer>(true);
            paintBlock = new MaterialPropertyBlock();
        }

        public override void OnNetworkSpawn()
        {
            if (drive == null) drive = GetComponent<VehicleDriveController>();
            if (drive != null)
            {
                // Keep the controller active on clients for local lamp presentation;
                // only the server runs WheelCollider/Rigidbody simulation.
                drive.enabled = true;
                drive.SetSimulationEnabled(IsServer);
            }
            if (body != null)
            {
                body.isKinematic = !IsServer;
                body.interpolation = IsServer
                    ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            }
            WheelCollider[] wheelColliders = GetComponentsInChildren<WheelCollider>(true);
            foreach (WheelCollider wheel in wheelColliders)
                if (wheel != null) wheel.enabled = IsServer;
            driverClientId.OnValueChanged += OnDriverChanged;
            replicatedPaintStyle.OnValueChanged += OnPaintStyleChanged;
            replicatedBrakeLamp.OnValueChanged += OnReplicatedLampChanged;
            replicatedReverseLamp.OnValueChanged += OnReplicatedLampChanged;
            ApplyReplicatedLampState();
            ApplyVehiclePaint(replicatedPaintStyle.Value);
            RefreshEngineAudio();
            if (IsServer && NetworkManager != null)
                NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        public override void OnNetworkDespawn()
        {
            // The NetworkManager outlives pooled/despawned vehicles. Unsubscribe its
            // disconnect callback so it cannot retain stale vehicle instances or
            // invoke duplicate handlers if this NetworkObject is spawned again.
            if (NetworkManager != null)
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;

            driverClientId.OnValueChanged -= OnDriverChanged;
            replicatedPaintStyle.OnValueChanged -= OnPaintStyleChanged;
            replicatedBrakeLamp.OnValueChanged -= OnReplicatedLampChanged;
            replicatedReverseLamp.OnValueChanged -= OnReplicatedLampChanged;

            if (vehicleAudio != null)
                vehicleAudio.SetEngineRunning(false);
        }

        public void RequestEnter()
        {
            if (IsSpawned && IsClient && !IsOccupied) RequestEnterRpc();
        }

        public void RequestExit()
        {
            if (IsLocalDriver) RequestExitRpc();
        }

        public void SetLocalControls(float driveInput, float steerInput, float brakeInput, bool parkingBrake)
        {
            if (!IsLocalDriver) return;
            throttle = Mathf.Clamp(driveInput, -1f, 1f);
            steering = Mathf.Clamp(steerInput, -1f, 1f);
            brake = Mathf.Clamp01(brakeInput);
            handbrake = parkingBrake;
        }

        public void RequestHorn()
        {
            if (IsLocalDriver) RequestHornRpc();
        }

        public void RequestRepair()
        {
            if (IsSpawned && IsClient) RequestRepairRpc();
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RequestRepairRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!IsServer || IsOccupied ||
                !NetworkManager.ConnectedClients.TryGetValue(sender, out NetworkClient client) ||
                client.PlayerObject == null || !client.PlayerObject.IsSpawned) return;

            float distanceSquared =
                (client.PlayerObject.transform.position - transform.position).sqrMagnitude;
            if (distanceSquared > 4f * 4f) return;

            CombatHealth playerHealth = client.PlayerObject.GetComponent<CombatHealth>();
            if (playerHealth != null && playerHealth.IsDead) return;
            NetworkVehicleHealth vehicleHealth = GetComponent<NetworkVehicleHealth>();
            NetworkConsumableSystem supplies = client.PlayerObject.GetComponent<NetworkConsumableSystem>();
            if (vehicleHealth == null || supplies == null ||
                vehicleHealth.CurrentHealth >= vehicleHealth.MaximumHealth) return;

            // Consume only after every server-side validation succeeds.
            if (!supplies.TryConsumeRepairKitServer()) return;
            vehicleHealth.ServerRepair(400f);
        }

        private void Update()
        {
            if (!IsLocalDriver || Time.unscaledTime < nextInputAt) return;
            nextInputAt = Time.unscaledTime + 1f / inputSendRate;
            SubmitDriveInputRpc(throttle, steering, brake, handbrake);
        }

        private void FixedUpdate()
        {
            if (!IsServer || drive == null) return;

            // An empty vehicle holds its parking brake and replicates that lamp
            // state too; otherwise clients could keep showing the last driver's
            // reverse/brake lights after the driver exits or disconnects.
            if (!IsOccupied)
            {
                throttle = steering = 0f;
                brake = 1f;
                handbrake = true;
                drive.SetControls(0f, 0f, 1f, true);
                replicatedBrakeLamp.Value = true;
                replicatedReverseLamp.Value = false;
                ApplyReplicatedLampState();
                return;
            }

            // A driver can die while seated. Do not leave a dead player in control
            // of a moving vehicle until the respawn timer completes.
            if (NetworkManager != null &&
                NetworkManager.ConnectedClients.TryGetValue(driverClientId.Value, out NetworkClient activeDriver) &&
                activeDriver.PlayerObject != null)
            {
                CombatHealth driverHealth = activeDriver.PlayerObject.GetComponent<CombatHealth>();
                if (driverHealth != null && driverHealth.IsDead)
                {
                    ServerReleaseDriver(activeDriver.PlayerObject);
                    return;
                }
            }

            if (!driverInputTimedOut &&
                Time.unscaledTime - lastServerInputAt > driverInputTimeout)
            {
                throttle = steering = 0f;
                brake = 1f;
                handbrake = true;
                driverInputTimedOut = true;
            }

            drive.SetControls(throttle, steering, brake, handbrake);
            replicatedBrakeLamp.Value = brake > 0.05f || handbrake;
            replicatedReverseLamp.Value = throttle < -0.05f;
            ApplyReplicatedLampState();
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RequestEnterRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            NetworkVehicleHealth vehicleHealth = GetComponent<NetworkVehicleHealth>();
            if (!IsServer || IsOccupied || (vehicleHealth != null && vehicleHealth.IsDestroyed) ||
                !NetworkManager.ConnectedClients.TryGetValue(sender, out NetworkClient client) ||
                client.PlayerObject == null || !client.PlayerObject.IsSpawned)
                return;

            CombatHealth playerHealth = client.PlayerObject.GetComponent<CombatHealth>();
            if (playerHealth != null && playerHealth.IsDead) return;

            // A player can occupy only one vehicle at a time. Without this guard,
            // a second enter request could reparent the player while the first
            // vehicle still considers that client its driver.
            NetworkVehicleController occupiedVehicle =
                client.PlayerObject.GetComponentInParent<NetworkVehicleController>();
            if (occupiedVehicle != null && occupiedVehicle != this) return;

            float distanceSquared =
                (client.PlayerObject.transform.position - transform.position).sqrMagnitude;
            if (distanceSquared > enterRadius * enterRadius) return;
            if (driverSeat == null)
            {
                Debug.LogError("Network vehicle has no driver seat anchor; entry rejected.");
                return;
            }
            if (!client.PlayerObject.TrySetParent(NetworkObject, true))
            {
                Debug.LogError("Could not parent player NetworkObject to vehicle; entry rejected.");
                return;
            }

            // Entering is an active action, but rejected distance/seat/parent requests
            // must not strip temporary spawn protection from a player.
            if (playerHealth != null) playerHealth.ClearSpawnProtection();

            driverClientId.Value = sender;
            NetworkAccountCosmetics accountCosmetics = client.PlayerObject.GetComponent<NetworkAccountCosmetics>();
            replicatedPaintStyle.Value = accountCosmetics != null ? (byte)accountCosmetics.EquippedVehiclePaint : 0;
            lastServerInputAt = Time.unscaledTime;
            driverInputTimedOut = false;
            client.PlayerObject.transform.SetPositionAndRotation(driverSeat.position, driverSeat.rotation);
            ThirdPersonMotor motor = client.PlayerObject.GetComponent<ThirdPersonMotor>();
            if (motor != null) motor.enabled = false;
            CharacterController characterController = client.PlayerObject.GetComponent<CharacterController>();
            if (characterController != null) characterController.enabled = false;
            throttle = steering = brake = 0f;
            handbrake = true;
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RequestExitRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != driverClientId.Value) return;
            if (NetworkManager.ConnectedClients.TryGetValue(driverClientId.Value, out NetworkClient client) &&
                client.PlayerObject != null)
            {
                client.PlayerObject.TryRemoveParent(true);
                Transform playerTransform = client.PlayerObject.transform;
                Vector3 safeExitPosition = exitPoint != null
                    ? exitPoint.position
                    : transform.position + transform.right * 2.5f + Vector3.up * 0.5f;
                Quaternion safeExitRotation = exitPoint != null
                    ? exitPoint.rotation
                    : Quaternion.LookRotation(transform.forward, Vector3.up);
                playerTransform.SetPositionAndRotation(safeExitPosition, safeExitRotation);
                ThirdPersonMotor motor = client.PlayerObject.GetComponent<ThirdPersonMotor>();
                if (motor != null) motor.enabled = true;
                CharacterController characterController = client.PlayerObject.GetComponent<CharacterController>();
                if (characterController != null) characterController.enabled = true;
            }

            driverClientId.Value = ulong.MaxValue;
            throttle = steering = 0f;
            brake = 1f;
            handbrake = true;
            if (drive != null) drive.SetControls(0f, 0f, 1f, true);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void SubmitDriveInputRpc(float driveInput, float steerInput, float brakeInput,
            bool parkingBrake, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != driverClientId.Value) return;
            if (!IsFinite(driveInput) || !IsFinite(steerInput) || !IsFinite(brakeInput)) return;
            if (Time.unscaledTime < nextServerInputAt) return;
            nextServerInputAt = Time.unscaledTime + 1f / inputSendRate;

            Vector2 movement = new Vector2(driveInput, steerInput);
            if (movement.sqrMagnitude > maximumInputMagnitude * maximumInputMagnitude)
                movement = Vector2.ClampMagnitude(movement, 1f);
            throttle = movement.x;
            steering = movement.y;
            brake = Mathf.Clamp01(brakeInput);
            handbrake = parkingBrake;
            lastServerInputAt = Time.unscaledTime;
            driverInputTimedOut = false;
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RequestHornRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != driverClientId.Value ||
                Time.unscaledTime < nextServerHornAt) return;

            if (NetworkManager.ConnectedClients.TryGetValue(driverClientId.Value, out NetworkClient client) &&
                client.PlayerObject != null)
            {
                CombatHealth playerHealth = client.PlayerObject.GetComponent<CombatHealth>();
                if (playerHealth != null && playerHealth.IsDead) return;
            }

            nextServerHornAt = Time.unscaledTime + 1f;
            PlayHornRpc();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayHornRpc()
        {
            if (vehicleAudio != null) vehicleAudio.Honk();
        }

        private void OnDriverChanged(ulong previous, ulong current) => RefreshEngineAudio();

        private void OnPaintStyleChanged(byte previous, byte current) => ApplyVehiclePaint(current);

        private void OnReplicatedLampChanged(bool previous, bool current) => ApplyReplicatedLampState();

        private void ApplyReplicatedLampState()
        {
            if (drive != null)
                drive.SetReplicatedLampState(replicatedBrakeLamp.Value, replicatedReverseLamp.Value);
        }

        private void ApplyVehiclePaint(byte style)
        {
            if (paintRenderers == null) paintRenderers = GetComponentsInChildren<Renderer>(true);
            if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
            Color tint = style == 1 ? new Color(0.22f, 0.30f, 0.18f) :
                style == 2 ? new Color(0.62f, 0.48f, 0.29f) :
                style == 3 ? new Color(0.78f, 0.82f, 0.84f) :
                style == 4 ? new Color(0.10f, 0.11f, 0.12f) : Color.white;
            foreach (Renderer target in paintRenderers)
            {
                if (target == null) continue;

                // Paint only exterior body panels. Preserve glass, tyres, lights,
                // seats, weapons, trim and interior materials.
                bool isBodyPanel = HasPaintableBodyMaterial(target);
                if (!isBodyPanel) continue;

                target.GetPropertyBlock(paintBlock);
                paintBlock.SetColor("_Color", tint);
                paintBlock.SetColor("_BaseColor", tint);
                target.SetPropertyBlock(paintBlock);
            }
        }

        private static bool HasPaintableBodyMaterial(Renderer target)
        {
            string objectName = target.name.ToLowerInvariant();
            bool bodyObject = objectName.Contains("body") || objectName.Contains("hull") ||
                objectName.Contains("chassis") || objectName.Contains("fender") ||
                objectName.Contains("door") || objectName.Contains("bonnet") ||
                objectName.Contains("hood") || objectName.Contains("turret");
            Material[] materials = target.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null) continue;
                string name = material.name.ToLowerInvariant();
                bool protectedSurface = name.Contains("glass") || name.Contains("window") ||
                    name.Contains("tire") || name.Contains("tyre") || name.Contains("rubber") ||
                    name.Contains("wheel") || name.Contains("light") || name.Contains("lamp") ||
                    name.Contains("chrome") || name.Contains("metal_trim") ||
                    name.Contains("seat") || name.Contains("interior");
                bool namedBody = name.Contains("body") || name.Contains("paint") ||
                    name.Contains("hull") || name.Contains("vehicle") ||
                    name.Contains("carpaint") || name.Contains("exterior");
                if (!protectedSurface && (namedBody || bodyObject)) return true;
            }
            return false;
        }

        private void RefreshEngineAudio()
        {
            if (vehicleAudio != null) vehicleAudio.SetEngineRunning(driverClientId.Value != ulong.MaxValue);
        }

        private void ServerReleaseDriver(NetworkObject player)
        {
            if (!IsServer) return;

            if (player != null && player.IsSpawned)
            {
                player.TryRemoveParent(true);
                player.transform.SetPositionAndRotation(
                    exitPoint != null ? exitPoint.position : transform.position + transform.right * 2.5f + Vector3.up * 0.5f,
                    exitPoint != null ? exitPoint.rotation : Quaternion.LookRotation(transform.forward, Vector3.up));
                ThirdPersonMotor motor = player.GetComponent<ThirdPersonMotor>();
                if (motor != null) motor.enabled = true;
                CharacterController controller = player.GetComponent<CharacterController>();
                if (controller != null) controller.enabled = true;
            }

            driverClientId.Value = ulong.MaxValue;
            throttle = steering = 0f;
            brake = 1f;
            handbrake = true;
            driverInputTimedOut = true;
            if (drive != null) drive.SetControls(0f, 0f, 1f, true);
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (!IsServer || driverClientId.Value != clientId) return;

            // A disconnect can happen while the player is parented to this vehicle.
            // Detach and restore local movement components if the player object still exists.
            if (NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) &&
                client.PlayerObject != null)
            {
                NetworkObject player = client.PlayerObject;
                player.TryRemoveParent(true);
                player.transform.SetPositionAndRotation(
                    exitPoint != null ? exitPoint.position : transform.position + transform.right * 2.5f + Vector3.up * 0.5f,
                    exitPoint != null ? exitPoint.rotation : Quaternion.LookRotation(transform.forward, Vector3.up));
                ThirdPersonMotor motor = player.GetComponent<ThirdPersonMotor>();
                if (motor != null) motor.enabled = true;
                CharacterController controller = player.GetComponent<CharacterController>();
                if (controller != null) controller.enabled = true;
            }

            driverClientId.Value = ulong.MaxValue;
            throttle = steering = 0f;
            brake = 1f;
            handbrake = true;
            driverInputTimedOut = true;
            if (drive != null) drive.SetControls(0f, 0f, 1f, true);
        }

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;

                // If the vehicle is despawned while occupied, detach its driver
                // before the vehicle hierarchy disappears and restore player movement.
                if (driverClientId.Value != ulong.MaxValue &&
                    NetworkManager.ConnectedClients.TryGetValue(driverClientId.Value, out NetworkClient driver) &&
                    driver.PlayerObject != null)
                    ServerReleaseDriver(driver.PlayerObject);
                else
                {
                    driverClientId.Value = ulong.MaxValue;
                    throttle = steering = 0f;
                    brake = 1f;
                    handbrake = true;
                }
            }
            driverClientId.OnValueChanged -= OnDriverChanged;
            replicatedPaintStyle.OnValueChanged -= OnPaintStyleChanged;
            replicatedBrakeLamp.OnValueChanged -= OnReplicatedLampChanged;
            replicatedReverseLamp.OnValueChanged -= OnReplicatedLampChanged;
            if (vehicleAudio != null) vehicleAudio.SetEngineRunning(false);
            if (drive != null) drive.enabled = true;
            if (body != null) body.isKinematic = false;
            WheelCollider[] wheelColliders = GetComponentsInChildren<WheelCollider>(true);
            foreach (WheelCollider wheel in wheelColliders)
                if (wheel != null) wheel.enabled = true;
        }
    }
}
