using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.World
{
    public enum FrontlineCampaignPhase : byte
    {
        Stalemate = 0,
        ZsuAdvance = 1,
        OccupierAdvance = 2
    }

    /// <summary>
    /// Server-authoritative live campaign summary built from the existing networked
    /// capture points. It tracks territory, contested sectors, logistics reserves
    /// and which faction currently has the strategic initiative.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkFrontlineCampaignController : NetworkBehaviour
    {
        [SerializeField, Min(0.5f)] private float updateInterval = 5f;
        [SerializeField, Min(1f)] private float logisticsPointInterval = 60f;
        [SerializeField, Min(1)] private int initiativeThreshold = 2;

        private readonly NetworkVariable<int> zsuControlled = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> occupierControlled = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> contestedSectors = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> totalSectors = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> zsuLogistics = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> occupierLogistics = new NetworkVariable<int>(0);
        private readonly NetworkVariable<byte> phase = new NetworkVariable<byte>(
            (byte)FrontlineCampaignPhase.Stalemate);

        private SectorCapturePoint[] sectors = System.Array.Empty<SectorCapturePoint>();
        private float updateTimer;
        private float zsuLogisticsRemainder;
        private float occupierLogisticsRemainder;

        public int ZsuControlledSectors => zsuControlled.Value;
        public int OccupierControlledSectors => occupierControlled.Value;
        public int ContestedSectors => contestedSectors.Value;
        public int TotalSectors => totalSectors.Value;
        public int ZsuLogistics => zsuLogistics.Value;
        public int OccupierLogistics => occupierLogistics.Value;
        public FrontlineCampaignPhase Phase => (FrontlineCampaignPhase)phase.Value;

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            RefreshSectorCache();
            // Opening reserves keep the first casualties from being blocked.
            zsuLogistics.Value = Mathf.Max(zsuLogistics.Value, 20);
            occupierLogistics.Value = Mathf.Max(occupierLogistics.Value, 20);
            RecalculateCampaign(0f);
        }

        public bool CanAffordRespawn(CombatFaction faction, int cost)
        {
            if (!IsServer || cost <= 0) return true;
            return faction == CombatFaction.ZSU
                ? zsuLogistics.Value >= cost
                : occupierLogistics.Value >= cost;
        }

        public bool TrySpendRespawn(CombatFaction faction, int cost)
        {
            if (!IsServer || cost <= 0) return true;
            if (!CanAffordRespawn(faction, cost)) return false;

            if (faction == CombatFaction.ZSU)
                zsuLogistics.Value -= cost;
            else
                occupierLogistics.Value -= cost;
            return true;
        }

        public override void OnNetworkDespawn()
        {
            sectors = System.Array.Empty<SectorCapturePoint>();
        }

        private void RefreshSectorCache()
        {
            sectors = FindObjectsByType<SectorCapturePoint>(FindObjectsSortMode.None);
        }

        private void Update()
        {
            if (!IsServer) return;

            updateTimer += Time.deltaTime;
            if (updateTimer < updateInterval) return;

            float elapsed = updateTimer;
            updateTimer = 0f;
            if (sectors == null || sectors.Length == 0)
                RefreshSectorCache();

            RecalculateCampaign(elapsed);
        }

        private void RecalculateCampaign(float elapsed)
        {
            int zsu = 0;
            int occupier = 0;
            int contested = 0;
            int total = 0;

            foreach (SectorCapturePoint sector in sectors)
            {
                if (sector == null || !sector.IsSpawned) continue;
                total++;

                if (sector.Controller == (byte)CombatFaction.ZSU) zsu++;
                else if (sector.Controller == (byte)CombatFaction.Occupier) occupier++;

                if (sector.Progress > 0.001f) contested++;
            }

            zsuControlled.Value = zsu;
            occupierControlled.Value = occupier;
            contestedSectors.Value = contested;
            totalSectors.Value = total;

            // Logistics are a strategic campaign reserve earned by holding territory,
            // with a one-point baseline income so a depleted faction can always recover.
            if (elapsed > 0f && logisticsPointInterval > 0f)
            {
                // A faction with no captured territory still receives one baseline
                // logistics point per interval. This prevents a depleted side from
                // becoming permanently unable to respawn and recover the frontline.
                int zsuIncomeSectors = Mathf.Max(1, zsu);
                int occupierIncomeSectors = Mathf.Max(1, occupier);
                zsuLogisticsRemainder += zsuIncomeSectors * elapsed / logisticsPointInterval;
                occupierLogisticsRemainder += occupierIncomeSectors * elapsed / logisticsPointInterval;

                int zsuEarned = Mathf.FloorToInt(zsuLogisticsRemainder);
                int occupierEarned = Mathf.FloorToInt(occupierLogisticsRemainder);
                if (zsuEarned > 0)
                {
                    zsuLogistics.Value += zsuEarned;
                    zsuLogisticsRemainder -= zsuEarned;
                }
                if (occupierEarned > 0)
                {
                    occupierLogistics.Value += occupierEarned;
                    occupierLogisticsRemainder -= occupierEarned;
                }
            }

            int advantage = zsu - occupier;
            if (advantage >= initiativeThreshold)
                phase.Value = (byte)FrontlineCampaignPhase.ZsuAdvance;
            else if (advantage <= -initiativeThreshold)
                phase.Value = (byte)FrontlineCampaignPhase.OccupierAdvance;
            else
                phase.Value = (byte)FrontlineCampaignPhase.Stalemate;
        }
    }
}
