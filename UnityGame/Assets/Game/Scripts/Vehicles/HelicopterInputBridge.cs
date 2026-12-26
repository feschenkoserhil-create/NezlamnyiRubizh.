using UnityEngine;

namespace NezlamnyiRubizh.Vehicles
{
    /// <summary>Collects touch flight controls for the locally piloted network helicopter.</summary>
    public sealed class HelicopterInputBridge : MonoBehaviour
    {
        [SerializeField] private NetworkHelicopterController helicopter;
        private float lift, pitch, yaw, roll;

        private void Awake()
        {
            if (helicopter == null) helicopter = GetComponentInParent<NetworkHelicopterController>();
        }

        public bool IsLocalPilot => helicopter != null && helicopter.IsLocalPilot;
        public void SetLift(float value) => lift = Mathf.Clamp(value, -1f, 1f);
        public void SetPitch(float value) => pitch = Mathf.Clamp(value, -1f, 1f);
        public void SetYaw(float value) => yaw = Mathf.Clamp(value, -1f, 1f);
        public void SetRoll(float value) => roll = Mathf.Clamp(value, -1f, 1f);
        public void EnterOrExit()
        {
            if (helicopter != null && helicopter.IsLocalPilot) helicopter.RequestLeavePilotSeat();
            else
            {
                NetworkHelicopterController nearest = null;
                NetworkHelicopterController[] all =
                    FindObjectsByType<NetworkHelicopterController>(FindObjectsSortMode.None);
                float best = 5f;
                foreach (NetworkHelicopterController candidate in all)
                {
                    if (candidate == null || !candidate.IsSpawned || candidate.IsOccupied) continue;
                    NetworkObject player = Unity.Netcode.NetworkManager.Singleton != null &&
                        Unity.Netcode.NetworkManager.Singleton.LocalClient != null
                        ? Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject : null;
                    if (player == null) return;
                    float distance = Vector3.Distance(player.transform.position, candidate.transform.position);
                    if (distance < best) { best = distance; nearest = candidate; }
                }
                nearest?.RequestPilotSeat();
            }
        }

        private void Update()
        {
            if (IsLocalPilot) helicopter.SetFlightInput(lift, pitch, yaw, roll);
            else lift = pitch = yaw = roll = 0f;
        }
    }
}