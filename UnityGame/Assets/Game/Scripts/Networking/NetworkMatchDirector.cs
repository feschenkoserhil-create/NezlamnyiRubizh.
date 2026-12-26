using Unity.Netcode;
using NezlamnyiRubizh.Combat;
using UnityEngine;
using System.Collections.Generic;
using NezlamnyiRubizh.World;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.AI;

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
        [SerializeField, Min(1)] private int sectorsForMajority = 13;
        [SerializeField, Min(5f)] private float majorityHoldSeconds = 90f;
        [SerializeField, Min(0.25f)] private float sampleInterval = 1f;

        private readonly NetworkVariable<int> zsuSectors = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> occupierSectors = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> zsuScore = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> occupierScore = new NetworkVariable<int>(0);
        private readonly NetworkVariable<float> timeRemaining = new NetworkVariable<float>(1800f);
        private readonly NetworkVariable<byte> winner = new NetworkVariable<byte>((byte)MatchWinner.None);
        private readonly NetworkVariable<bool> matchActive = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private float zsuMajorityTime;
        private float occupierMajorityTime;
        private float sampleTimer;
        private float zsuScoreRemainder;
        private float occupierScoreRemainder;
        private SectorCapturePoint[] cachedSectors = System.Array.Empty<SectorCapturePoint>();
        private readonly Dictionary<SectorCapturePoint, byte> lastSectorControllers =
            new Dictionary<SectorCapturePoint, byte>();

        public int ZsuSectors => zsuSectors.Value;
        public int OccupierSectors => occupierSectors.Value;
        public int ZsuScore => zsuScore.Value;
        public int OccupierScore => occupierScore.Value;
        public float TimeRemaining => timeRemaining.Value;
        public MatchWinner Winner => (MatchWinner)winner.Value;
        public bool MatchActive => matchActive.Value;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                timeRemaining.Value = matchDurationSeconds;
                sampleTimer = 0f;
                RefreshSectorCache();
            }
        }

        private void RefreshSectorCache()
        {
            cachedSectors = FindObjectsByType<SectorCapturePoint>(FindObjectsSortMode.None);
            lastSectorControllers.Clear();
            foreach (SectorCapturePoint sector in cachedSectors)
                if (sector != null) lastSectorControllers[sector] = sector.Controller;
        }

        private void AwardSectorCaptureIfChanged(SectorCapturePoint sector, byte currentController)
        {
            if (sector == null) return;
            if (!lastSectorControllers.TryGetValue(sector, out byte previousController))
            {
                lastSectorControllers[sector] = currentController;
                return;
            }
            if (previousController == currentController) return;
            lastSectorControllers[sector] = currentController;

            if (currentController == (byte)CombatFaction.ZSU)
                AwardFactionCredits(CombatFaction.ZSU, 25);
            else if (currentController == (byte)CombatFaction.Occupier)
                AwardFactionCredits(CombatFaction.Occupier, 25);
        }

        private void AwardFactionCredits(CombatFaction faction, int amount)
        {
            if (!IsServer || amount <= 0 || NetworkManager.Singleton == null) return;
            foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
            {
                NetworkObject player = client.PlayerObject;
                if (player == null || !player.IsSpawned) continue;
                CombatHealth health = player.GetComponent<CombatHealth>();
                if (health != null && health.IsDead) continue;
                FactionIdentity identity = player.GetComponent<FactionIdentity>();
                if (identity == null || identity.Faction != faction) continue;
                NetworkAccountCosmetics profile = player.GetComponent<NetworkAccountCosmetics>();
                if (profile != null) profile.AwardCreditsServer(amount);
            }
        }

        private void FinishMatch(MatchWinner result)
        {
            if (!IsServer || winner.Value != (byte)MatchWinner.None) return;
            winner.Value = (byte)result;
            if (result == MatchWinner.ZSU)
                AwardFactionCredits(CombatFaction.ZSU, 250);
            else if (result == MatchWinner.Occupier)
                AwardFactionCredits(CombatFaction.Occupier, 250);
        }

        private void CountLivingFactionPlayers(out int zsu, out int occupiers)
        {
            zsu = 0;
            occupiers = 0;
            NetworkManager manager = NetworkManager.Singleton;
            // A dedicated room with no connected humans must stay idle. Once at
            // least one real player joins, server-owned patrols may fill the other
            // side and let the frontline match run while more players connect.
            if (manager == null || manager.ConnectedClientsIds.Count == 0) return;

            foreach (NetworkClient client in manager.ConnectedClientsList)
            {
                NetworkObject player = client.PlayerObject;
                if (player == null || !player.IsSpawned) continue;
                CombatHealth health = player.GetComponent<CombatHealth>();
                if (health != null && health.IsDead) continue;
                FactionIdentity identity = player.GetComponent<FactionIdentity>();
                if (identity == null) continue;

                if (identity.Faction == CombatFaction.ZSU) zsu++;
                else if (identity.Faction == CombatFaction.Occupier) occupiers++;
            }

            // NPCs are genuine server-authoritative combatants for match start and
            // sector scoring. They never replace the requirement for at least one
            // connected human player, and dead patrols cannot keep a match alive.
            NetworkTacticalNpcBrain[] patrols =
                Object.FindObjectsByType<NetworkTacticalNpcBrain>(FindObjectsSortMode.None);
            foreach (NetworkTacticalNpcBrain patrol in patrols)
            {
                if (patrol == null || !patrol.IsSpawned) continue;
                CombatHealth health = patrol.GetComponent<CombatHealth>();
                if (health != null && health.IsDead) continue;
                FactionIdentity identity = patrol.GetComponent<FactionIdentity>();
                if (identity == null) continue;

                if (identity.Faction == CombatFaction.ZSU) zsu++;
                else if (identity.Faction == CombatFaction.Occupier) occupiers++;
            }
        }

        private void Update()
        {
            if (!IsServer || winner.Value != (byte)MatchWinner.None) return;

            sampleTimer += Time.deltaTime;
            if (sampleTimer < sampleInterval) return;
            float elapsed = sampleTimer;
            sampleTimer = 0f;
            int zsu = 0;
            int occupier = 0;
            if (cachedSectors == null || cachedSectors.Length == 0)
                RefreshSectorCache();
            foreach (SectorCapturePoint sector in cachedSectors)
            {
                if (sector == null || !sector.IsSpawned) continue;
                byte controller = sector.Controller;
                AwardSectorCaptureIfChanged(sector, controller);
                if (controller == (byte)CombatFaction.ZSU) zsu++;
                else if (controller == (byte)CombatFaction.Occupier) occupier++;
            }

            zsuSectors.Value = zsu;
            occupierSectors.Value = occupier;

            // A match must not run out its clock or award an uncontested victory
            // while one faction has nobody connected and alive. The server keeps
            // the current map state, then resumes scoring when both sides are present.
            CountLivingFactionPlayers(out int livingZsu, out int livingOccupiers);
            if (livingZsu == 0 || livingOccupiers == 0)
            {
                matchActive.Value = false;
                zsuMajorityTime = 0f;
                occupierMajorityTime = 0f;
                return;
            }

            matchActive.Value = true;
            timeRemaining.Value = Mathf.Max(0f, timeRemaining.Value - elapsed);

            // Preserve fractional score over short sample windows instead of rounding
            // every tick (which otherwise over-awards points at a 1-second interval).
            zsuScoreRemainder += zsu * elapsed;
            occupierScoreRemainder += occupier * elapsed;
            int zsuWholePoints = Mathf.FloorToInt(zsuScoreRemainder);
            int occupierWholePoints = Mathf.FloorToInt(occupierScoreRemainder);
            if (zsuWholePoints > 0)
            {
                zsuScore.Value += zsuWholePoints;
                zsuScoreRemainder -= zsuWholePoints;
            }
            if (occupierWholePoints > 0)
            {
                occupierScore.Value += occupierWholePoints;
                occupierScoreRemainder -= occupierWholePoints;
            }

            zsuMajorityTime = zsu >= sectorsForMajority ? zsuMajorityTime + elapsed : 0f;
            occupierMajorityTime = occupier >= sectorsForMajority ? occupierMajorityTime + elapsed : 0f;

            if (zsuMajorityTime >= majorityHoldSeconds)
                FinishMatch(MatchWinner.ZSU);
            else if (occupierMajorityTime >= majorityHoldSeconds)
                FinishMatch(MatchWinner.Occupier);
            else if (timeRemaining.Value <= 0f)
                FinishMatch(zsuScore.Value == occupierScore.Value
                    ? MatchWinner.Draw
                    : zsuScore.Value > occupierScore.Value
                        ? MatchWinner.ZSU : MatchWinner.Occupier);
        }
    }
}
