using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Vehicles
{
    /// <summary>Replicates vehicle speed/steering so remote clients animate wheel meshes without local physics.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(VehicleDriveController))]
    public sealed class NetworkVehicleWheelVisualSync : NetworkBehaviour
    {
        [SerializeField] private VehicleDriveController drive;
        [SerializeField] private WheelCollider[] wheelColliders;
        [SerializeField] private Transform[] wheelMeshes;
        [SerializeField, Min(0.03f)] private float sendInterval = 0.08f;

        private readonly NetworkVariable<float> replicatedSpeedKph =
            new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone,
                NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> replicatedSteerAngle =
            new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone,
                NetworkVariableWritePermission.Server);
        private Quaternion[] baseRotations;
        private float spinAngle;
        private float nextSend;

        private void Awake()
        {
            if (drive == null) drive = GetComponent<VehicleDriveController>();
            if (wheelMeshes == null || wheelMeshes.Length == 0)
                wheelMeshes = drive != null ? drive.WheelMeshes : null;
            if (wheelColliders == null || wheelColliders.Length == 0)
                wheelColliders = drive != null
                    ? Combine(drive.FrontWheels, drive.RearWheels,
                        drive.LeftTrackWheels, drive.RightTrackWheels) : null;
            CacheBaseRotations();
        }

        public override void OnNetworkSpawn()
        {
            CacheBaseRotations();
        }

        private void Update()
        {
            if (!IsSpawned || drive == null || wheelMeshes == null) return;
            if (IsServer)
            {
                if (Time.unscaledTime < nextSend) return;
                nextSend = Time.unscaledTime + sendInterval;
                float speed = drive.SignedSpeedKph;
                float steer = drive.FrontWheels != null && drive.FrontWheels.Length > 0 &&
                    drive.FrontWheels[0] != null ? drive.FrontWheels[0].steerAngle : 0f;
                if (Mathf.Abs(replicatedSpeedKph.Value - speed) > 0.4f)
                    replicatedSpeedKph.Value = speed;
                if (Mathf.Abs(replicatedSteerAngle.Value - steer) > 0.4f)
                    replicatedSteerAngle.Value = steer;
            }
            else
            {
                float speedMps = replicatedSpeedKph.Value / 3.6f;
                float referenceRadius = wheelColliders != null && wheelColliders.Length > 0 &&
                    wheelColliders[0] != null ? wheelColliders[0].radius : 0.48f;
                if (referenceRadius > 0.01f)
                    spinAngle = Mathf.Repeat(spinAngle +
                        speedMps / referenceRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
                int frontWheelCount = drive.FrontWheels != null ? drive.FrontWheels.Length : 0;
                for (int i = 0; i < wheelMeshes.Length; i++)
                {
                    Transform wheel = wheelMeshes[i];
                    if (wheel == null) continue;
                    Quaternion steer = i < frontWheelCount
                        ? Quaternion.Euler(0f, replicatedSteerAngle.Value, 0f)
                        : Quaternion.identity;
                    wheel.localRotation = baseRotations[i] * steer *
                        Quaternion.AngleAxis(spinAngle, Vector3.right);

                }
            }
        }

        private void CacheBaseRotations()
        {
            if (wheelMeshes == null) return;
            baseRotations = new Quaternion[wheelMeshes.Length];
            for (int i = 0; i < wheelMeshes.Length; i++)
                baseRotations[i] = wheelMeshes[i] != null ? wheelMeshes[i].localRotation : Quaternion.identity;
        }

        private static WheelCollider[] Combine(WheelCollider[] front, WheelCollider[] rear,
            WheelCollider[] leftTrack, WheelCollider[] rightTrack)
        {
            int a = front != null ? front.Length : 0;
            int b = rear != null ? rear.Length : 0;
            int c = leftTrack != null ? leftTrack.Length : 0;
            int d = rightTrack != null ? rightTrack.Length : 0;
            var result = new WheelCollider[a + b + c + d];
            int offset = 0;
            if (a > 0) { front.CopyTo(result, offset); offset += a; }
            if (b > 0) { rear.CopyTo(result, offset); offset += b; }
            if (c > 0) { leftTrack.CopyTo(result, offset); offset += c; }
            if (d > 0) rightTrack.CopyTo(result, offset);
            return result;
        }
    }
}
