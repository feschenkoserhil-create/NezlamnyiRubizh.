using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    public enum CombatFaction : byte { ZSU = 1, Occupier = 2 }

    /// <summary>Faction and callsign replicated from the server to every client.</summary>
    public sealed class FactionIdentity : NetworkBehaviour
    {
        [SerializeField] private CombatFaction faction = CombatFaction.ZSU;
        [SerializeField] private string callsign = "Боєць";

        private readonly NetworkVariable<byte> networkFaction = new NetworkVariable<byte>(
            (byte)CombatFaction.ZSU, NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<FixedString64Bytes> networkCallsign =
            new NetworkVariable<FixedString64Bytes>(new FixedString64Bytes("Боєць"),
                NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public CombatFaction Faction => IsSpawned ? (CombatFaction)networkFaction.Value : faction;
        public string Callsign => IsSpawned ? networkCallsign.Value.ToString() : callsign;
        public bool IsFriendlyTo(FactionIdentity other) => other != null && other.Faction == Faction;

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            networkFaction.Value = (byte)faction;
            networkCallsign.Value = new FixedString64Bytes(
                string.IsNullOrWhiteSpace(callsign) ? "Боєць" : callsign.Trim());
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
                networkCallsign.Value = new FixedString64Bytes(callsign);
            }
        }
    }
}
