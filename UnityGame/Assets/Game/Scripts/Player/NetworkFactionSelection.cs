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
        [SerializeField] private FactionIdentity identity;
        [SerializeField] private bool allowOccupierSelection = true;

        private void Awake()
        {
            if (identity == null) identity = GetComponent<FactionIdentity>();
        }

        public void SelectZsu()
        {
            if (IsSpawned && IsOwner) RequestFactionRpc((byte)CombatFaction.ZSU);
        }

        public void SelectSbu()
        {
            if (IsSpawned && IsOwner) RequestFactionRpc((byte)UnitBranch.SBU);
        }

        public void SelectOccupier()
        {
            if (IsSpawned && IsOwner && allowOccupierSelection)
                RequestFactionRpc((byte)UnitBranch.Occupier);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void RequestFactionRpc(byte requestedFaction, RpcParams rpcParams = default)
        {
            if (!IsServer || identity == null ||
                rpcParams.Receive.SenderClientId != OwnerClientId) return;

            bool accepted = false;
            if (requestedFaction == (byte)UnitBranch.ZSU)
            {
                identity.Configure(CombatFaction.ZSU, identity.Callsign);
                identity.ConfigureBranch(UnitBranch.ZSU);
                accepted = true;
            }
            else if (requestedFaction == (byte)UnitBranch.SBU)
            {
                identity.Configure(CombatFaction.ZSU, identity.Callsign);
                identity.ConfigureBranch(UnitBranch.SBU);
                accepted = true;
            }
            else if (requestedFaction == (byte)UnitBranch.Occupier && allowOccupierSelection)
            {
                identity.Configure(CombatFaction.Occupier, identity.Callsign);
                identity.ConfigureBranch(UnitBranch.Occupier);
                accepted = true;
            }

            if (!accepted) return;

            NetworkSquadRoster roster = FindFirstObjectByType<NetworkSquadRoster>();
            if (roster != null) roster.RefreshPlayer(OwnerClientId);

            NetworkPlayerSpawnCoordinator spawns = FindFirstObjectByType<NetworkPlayerSpawnCoordinator>();
            if (spawns != null) spawns.RefreshPlayerSpawn(OwnerClientId);
        }
    }
}
