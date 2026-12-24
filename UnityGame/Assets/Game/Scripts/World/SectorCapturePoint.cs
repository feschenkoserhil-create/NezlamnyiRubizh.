using UnityEngine;
using Unity.Netcode;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.World
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class SectorCapturePoint : NetworkBehaviour
    {
        [SerializeField] private TacticalRegion region;
        [SerializeField, Min(1)] private int playersForFullRate = 4;
        [SerializeField, Min(1f)] private float secondsToCapture = 90f;
        [SerializeField] private float radius = 30f;

        private NetworkVariable<float> progress = new NetworkVariable<float>(0f,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private NetworkVariable<byte> controller = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public float Progress => progress.Value;
        public byte Controller => controller.Value;
        public string SectorName => region != null ? region.DisplayName : "Сектор";

        public override void OnNetworkSpawn()
        {
            if (IsServer && region != null)
                controller.Value = region.IsUkrainianControlledAtStart ? (byte)1 : (byte)2;
        }

        private void Update()
        {
            if (!IsServer || region == null || controller.Value == 3) return;
            int zsu = 0, occupiers = 0;
            foreach (FactionIdentity fighter in FindObjectsByType<FactionIdentity>(FindObjectsSortMode.None))
            {
                if (fighter == null || !fighter.IsSpawnedObject()) continue;
                if (Vector3.Distance(transform.position, fighter.transform.position) > radius) continue;
                if (fighter.Faction == CombatFaction.ZSU) zsu++; else occupiers++;
            }

            int difference = Mathf.Clamp(zsu, 0, playersForFullRate) - Mathf.Clamp(occupiers, 0, playersForFullRate);
            if (difference == 0) return;
            float rate = Time.deltaTime / secondsToCapture * Mathf.Abs(difference) / playersForFullRate;
            progress.Value = Mathf.Clamp01(progress.Value + Mathf.Sign(difference) * rate);
            if (progress.Value >= 1f) controller.Value = 1;
            else if (progress.Value <= 0f) controller.Value = 2;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 0.4f, 0.25f);
            Gizmos.DrawSphere(transform.position, radius);
        }
    }

    internal static class FactionIdentityNetworkExtensions
    {
        public static bool IsSpawnedObject(this FactionIdentity identity)
        {
            NetworkObject netObj = identity.GetComponent<NetworkObject>();
            return netObj != null && netObj.IsSpawned;
        }
    }
}
