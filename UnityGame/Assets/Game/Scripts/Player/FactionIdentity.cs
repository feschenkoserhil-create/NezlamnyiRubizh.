using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    public enum CombatFaction : byte { ZSU = 1, Occupier = 2 }
    public enum UnitBranch : byte { ZSU = 1, SBU = 2, Occupier = 3 }

    /// <summary>Faction and callsign replicated from the server to every client.</summary>
    public sealed class FactionIdentity : NetworkBehaviour
    {
        [SerializeField] private CombatFaction faction = CombatFaction.ZSU;
        [SerializeField] private string callsign = "Боєць";

        private readonly NetworkVariable<byte> networkFaction = new NetworkVariable<byte>(
            (byte)CombatFaction.ZSU, NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> networkBranch = new NetworkVariable<byte>(
            (byte)UnitBranch.ZSU, NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<FixedString64Bytes> networkCallsign =
            new NetworkVariable<FixedString64Bytes>(new FixedString64Bytes("Боєць"),
                NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public event Action<CombatFaction, CombatFaction> OnFactionChanged;
        public CombatFaction Faction => IsSpawned ? (CombatFaction)networkFaction.Value : faction;
        public UnitBranch Branch => IsSpawned ? (UnitBranch)networkBranch.Value :
            (faction == CombatFaction.Occupier ? UnitBranch.Occupier : UnitBranch.ZSU);
        public string Callsign => IsSpawned ? networkCallsign.Value.ToString() : callsign;
        public bool IsFriendlyTo(FactionIdentity other) => other != null && other.Faction == Faction;

        public override void OnNetworkSpawn()
        {
            networkFaction.OnValueChanged += HandleFactionChanged;
            if (!IsServer) return;
            networkFaction.Value = (byte)faction;
            networkBranch.Value = faction == CombatFaction.Occupier
                ? (byte)UnitBranch.Occupier : (byte)UnitBranch.ZSU;
            networkCallsign.Value = new FixedString64Bytes(
                string.IsNullOrWhiteSpace(callsign) ? "Боєць" : callsign.Trim());
        }

        public override void OnNetworkDespawn()
        {
            networkFaction.OnValueChanged -= HandleFactionChanged;
        }

        private void HandleFactionChanged(byte previous, byte current)
        {
            OnFactionChanged?.Invoke((CombatFaction)previous, (CombatFaction)current);
        }

        /// <summary>Call on the server before spawning the player's NetworkObject.</summary>
        public void Configure(CombatFaction selectedFaction, string selectedCallsign)
        {
            if (IsSpawned && !IsServer) return;
            faction = selectedFaction;
            callsign = string.IsNullOrWhiteSpace(selectedCallsign) ? "Боєць" : selectedCallsign.Trim();
            if (IsSpawned)
            {
                networkFaction.Value = (byte)faction;
                networkBranch.Value = faction == CombatFaction.Occupier
                    ? (byte)UnitBranch.Occupier : (byte)UnitBranch.ZSU;
                networkCallsign.Value = new FixedString64Bytes(callsign);
            }
        }

        public void ConfigureBranch(UnitBranch selectedBranch)
        {
            if (IsSpawned && !IsServer) return;
            if (selectedBranch == UnitBranch.Occupier)
                faction = CombatFaction.Occupier;
            else
                faction = CombatFaction.ZSU;
            if (IsSpawned)
            {
                networkFaction.Value = (byte)faction;
                networkBranch.Value = (byte)selectedBranch;
            }
        }
    }
}
