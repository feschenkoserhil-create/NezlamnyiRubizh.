using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.World;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Networking
{
    public enum MatchWinner : byte { None = 0, ZSU = 1, Occupier = 2, Draw = 3 }

    /// <summary>
    /// Server-authoritative match loop. Sector control generates score; holding a
    /// majority for the configured time wins, otherwise the timer decides the result.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkMatchDirector : NetworkBehaviour
    {
        [SerializeField, Min(60f)] private float matchDurationSeconds = 1800f;
        [SerializeField, Min(1)] private int sectorsForMajority = 9;
        [SerializeField, Min(5f)] private float majorityHoldSeconds = 90f;
        [SerializeField, Min(0.25f)] private float sampleInterval = 1f;

        private readonly NetworkVariable<int> zsuSectors = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> occupierSectors = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> zsuScore = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> occupierScore = new NetworkVariable<int>(0);
        private readonly NetworkVariable<float> timeRemaining = new NetworkVariable<float>(1800f);
        private readonly NetworkVariable<byte> winner = new NetworkVariable<byte>((byte)MatchWinner.None);
        private float zsuMajorityTime;
        private float occupierMajorityTime;
        private float sampleTimer;

        public int ZsuSectors => zsuSectors.Value;
        public int OccupierSectors => occupierSectors.Value;
        public int ZsuScore => zsuScore.Value;
        public int OccupierScore => occupierScore.Value;
        public float TimeRemaining => timeRemaining.Value;
        public MatchWinner Winner => (MatchWinner)winner.Value;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                timeRemaining.Value = matchDurationSeconds;
                sampleTimer = 0f;
            }
        }

        private void Update()
        {
            if (!IsServer || winner.Value != (byte)MatchWinner.None) return;

            timeRemaining.Value = Mathf.Max(0f, timeRemaining.Value - Time.deltaTime);
            sampleTimer += Time.deltaTime;
            if (sampleTimer < sampleInterval) return;
            float elapsed = sampleTimer;
            sampleTimer = 0f;

            int zsu = 0;
            int occupier = 0;
            SectorCapturePoint[] sectors = FindObjectsByType<SectorCapturePoint>(FindObjectsSortMode.None);
            foreach (SectorCapturePoint sector in sectors)
            {
                if (sector == null || !sector.IsSpawned) continue;
                if (sector.Controller == (byte)CombatFaction.ZSU) zsu++;
                else if (sector.Controller == (byte)CombatFaction.Occupier) occupier++;
            }

            zsuSectors.Value = zsu;
            occupierSectors.Value = occupier;
            zsuScore.Value += Mathf.RoundToInt(zsu * elapsed);
            occupierScore.Value += Mathf.RoundToInt(occupier * elapsed);

            zsuMajorityTime = zsu >= sectorsForMajority ? zsuMajorityTime + elapsed : 0f;
            occupierMajorityTime = occupier >= sectorsForMajority ? occupierMajorityTime + elapsed : 0f;

            if (zsuMajorityTime >= majorityHoldSeconds)
                winner.Value = (byte)MatchWinner.ZSU;
            else if (occupierMajorityTime >= majorityHoldSeconds)
                winner.Value = (byte)MatchWinner.Occupier;
            else if (timeRemaining.Value <= 0f)
                winner.Value = zsuScore.Value == occupierScore.Value
                    ? (byte)MatchWinner.Draw
                    : zsuScore.Value > occupierScore.Value
                        ? (byte)MatchWinner.ZSU : (byte)MatchWinner.Occupier;
        }
    }
}
