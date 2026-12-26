using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Owner-facing team selection. The server validates and replicates the choice.
    /// ZSU is the default faction; UI buttons may call SelectZsu or SelectOccupier.
    /// Attach to the same spawned player NetworkObject as FactionIdentity.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkFactionSelection : NetworkBehaviour
    {
        // Keep RPC request codes independent from CombatFaction and UnitBranch enum
        // values; those enums describe different concepts and may evolve separately.
        private enum FactionChoiceRequest : byte { Zsu = 1, Sbu = 2, Occupier = 3 }

        [SerializeField] private FactionIdentity identity;
        [SerializeField] private bool allowOccupierSelection = true;
        private readonly NetworkVariable<bool> factionLockedThisLife = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private CombatHealth health;
        [SerializeField, Min(5f)] private float factionChoiceWindowSeconds = 30f;
        private float factionChoiceDeadline;

        private void Awake()
        {
            if (identity == null) identity = GetComponent<FactionIdentity>();
            health = GetComponent<CombatHealth>();
        }

        public override void OnNetworkSpawn()
        {
            if (health == null) health = GetComponent<CombatHealth>();
            if (IsServer)
            {
                factionChoiceDeadline = Time.time + factionChoiceWindowSeconds;
                if (health != null) health.Died += HandleDeath;
                BalanceNewPlayerFaction();
            }
        }

        private void Update()
        {
            if (!IsServer || factionLockedThisLife.Value || Time.time < factionChoiceDeadline)
                return;

            // The choice window must close even if a prefab is missing CombatHealth.
            // A missing health component must never grant unlimited faction switching.
            if (health != null && health.IsDead) return;
            factionLockedThisLife.Value = true;
        }

        public override void OnNetworkDespawn()
        {
            if (health != null) health.Died -= HandleDeath;
        }

        private void HandleDeath()
        {
            if (IsServer)
            {
                factionLockedThisLife.Value = false;
                factionChoiceDeadline = Time.time + factionChoiceWindowSeconds;
            }
        }

        private void BalanceNewPlayerFaction()
        {
            if (!IsServer || identity == null || NetworkManager.Singleton == null) return;

            // New arrivals start on the player's requested home faction: ZSU.
            // Team balance is still enforced when a player explicitly requests a
            // faction change, but must not silently spawn a new player as occupier.
            identity.Configure(CombatFaction.ZSU, identity.Callsign);
            identity.ConfigureBranch(UnitBranch.ZSU);
        }

        private bool CanJoinBalancedFaction(CombatFaction requested)
        {
            CountOtherFactionPlayers(out int zsu, out int occupiers);
            return requested == CombatFaction.ZSU ? zsu <= occupiers : occupiers <= zsu;
        }

        private void CountOtherFactionPlayers(out int zsu, out int occupiers)
        {
            zsu = 0;
            occupiers = 0;
            if (NetworkManager.Singleton == null) return;
            foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
            {
                if (client.ClientId == OwnerClientId || client.PlayerObject == null ||
                    !client.PlayerObject.IsSpawned) continue;
                FactionIdentity other = client.PlayerObject.GetComponent<FactionIdentity>();
                if (other == null) continue;
                if (other.Faction == CombatFaction.ZSU) zsu++;
                else if (other.Faction == CombatFaction.Occupier) occupiers++;
            }
        }

        public void SelectZsu()
        {
            if (IsSpawned && IsOwner) RequestFactionRpc((byte)FactionChoiceRequest.Zsu);
        }

        public void SelectSbu()
        {
            if (IsSpawned && IsOwner) RequestFactionRpc((byte)FactionChoiceRequest.Sbu);
        }

        public void SelectOccupier()
        {
            if (IsSpawned && IsOwner && allowOccupierSelection)
                RequestFactionRpc((byte)FactionChoiceRequest.Occupier);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void RequestFactionRpc(byte requestedFaction, RpcParams rpcParams = default)
        {
            if (!IsServer || identity == null ||
                rpcParams.Receive.SenderClientId != OwnerClientId ||
                (factionLockedThisLife.Value && (health == null || !health.IsDead)) ||
                (!factionLockedThisLife.Value && Time.time >= factionChoiceDeadline &&
                 (health == null || !health.IsDead))) return;

            CombatFaction requestedCombatFaction;
            if (requestedFaction == (byte)FactionChoiceRequest.Zsu || requestedFaction == (byte)FactionChoiceRequest.Sbu)
                requestedCombatFaction = CombatFaction.ZSU;
            else if (requestedFaction == (byte)FactionChoiceRequest.Occupier && allowOccupierSelection)
                requestedCombatFaction = CombatFaction.Occupier;
            else
                return;

            // Keep live teams balanced: a player may join the smaller side or stay
            // on their current side, but cannot create a numerical advantage.
            if (identity.Faction != requestedCombatFaction && !CanJoinBalancedFaction(requestedCombatFaction))
                return;

            bool accepted = false;
            if (requestedFaction == (byte)FactionChoiceRequest.Zsu)
            {
                identity.Configure(CombatFaction.ZSU, identity.Callsign);
                identity.ConfigureBranch(UnitBranch.ZSU);
                accepted = true;
            }
            else if (requestedFaction == (byte)FactionChoiceRequest.Sbu)
            {
                identity.Configure(CombatFaction.ZSU, identity.Callsign);
                identity.ConfigureBranch(UnitBranch.SBU);
                accepted = true;
            }
            else if (requestedFaction == (byte)FactionChoiceRequest.Occupier && allowOccupierSelection)
            {
                identity.Configure(CombatFaction.Occupier, identity.Callsign);
                identity.ConfigureBranch(UnitBranch.Occupier);
                accepted = true;
            }

            if (!accepted) return;
            // A living player cannot switch sides repeatedly to evade combat or
            // teleport between faction spawns. A death unlocks the next-life choice.
            factionLockedThisLife.Value = true;

            NetworkSquadRoster roster = FindFirstObjectByType<NetworkSquadRoster>();
            if (roster != null) roster.RefreshPlayer(OwnerClientId);

            NetworkPlayerSpawnCoordinator spawns = FindFirstObjectByType<NetworkPlayerSpawnCoordinator>();
            if (spawns != null) spawns.RefreshPlayerSpawn(OwnerClientId);
        }
    }
}
