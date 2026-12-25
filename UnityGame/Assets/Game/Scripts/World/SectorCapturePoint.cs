using UnityEngine;
using Unity.Netcode;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.World
{
    /// <summary>
    /// Server-authoritative two-stage sector capture. Progress represents pressure
    /// against the current controller; a sector changes hands only at full progress.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class SectorCapturePoint : NetworkBehaviour
    {
        [SerializeField] private TacticalRegion region;
        [SerializeField, Min(1)] private int playersForFullRate = 4;
        [SerializeField, Min(1f)] private float secondsToCapture = 90f;
        [SerializeField, Min(1f)] private float radius = 30f;
        [SerializeField, Range(0f, 1f)] private float defenderRecoveryMultiplier = 0.5f;
        [SerializeField, Min(0.05f)] private float captureTickSeconds = 0.25f;
        private float captureTickTimer;

        // 1 = ZSU, 2 = occupiers. Progress is always the attackers' pressure
        // against the current controller, not a permanent faction-specific bar.
        private readonly NetworkVariable<float> progress = new NetworkVariable<float>(0f,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> controller = new NetworkVariable<byte>(0,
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
            if (!IsServer || region == null || controller.Value == 0) return;
            captureTickTimer += Time.deltaTime;
            if (captureTickTimer < captureTickSeconds) return;
            float elapsed = captureTickTimer;
            captureTickTimer = 0f;

            int zsu = 0;
            int occupiers = 0;
            foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
            {
                NetworkObject player = client.PlayerObject;
                if (player == null || !player.IsSpawned) continue;
                // Dead or downed players must not hold or capture objectives.
                CombatHealth health = player.GetComponent<CombatHealth>();
                if (health != null && health.IsDead) continue;

                Vector3 offset = player.transform.position - transform.position;
                if (offset.sqrMagnitude > radius * radius) continue;

                FactionIdentity identity = player.GetComponent<FactionIdentity>();
                if (identity == null) continue;
                if (identity.Faction == CombatFaction.ZSU) zsu++;
                else occupiers++;
            }

            int attackers = controller.Value == 1 ? occupiers : zsu;
            int defenders = controller.Value == 1 ? zsu : occupiers;
            int advantage = Mathf.Clamp(attackers, 0, playersForFullRate) -
                            Mathf.Clamp(defenders, 0, playersForFullRate);

            if (advantage > 0)
            {
                float rate = elapsed / secondsToCapture *
                             advantage / playersForFullRate;
                progress.Value = Mathf.Clamp01(progress.Value + rate);
                if (progress.Value >= 1f)
                {
                    controller.Value = controller.Value == 1 ? (byte)2 : (byte)1;
                    progress.Value = 0f;
                }
            }
            else if (advantage < 0 || attackers == 0)
            {
                // Defenders clear enemy pressure when they hold the area.
                progress.Value = Mathf.Max(0f, progress.Value -
                    elapsed / secondsToCapture * defenderRecoveryMultiplier);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 0.4f, 0.25f);
            Gizmos.DrawSphere(transform.position, radius);
        }
    }
}
