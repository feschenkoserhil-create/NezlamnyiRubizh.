using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    public enum CombatFaction : byte { ZSU = 1, Occupier = 2 }

    public sealed class FactionIdentity : MonoBehaviour
    {
        [SerializeField] private CombatFaction faction = CombatFaction.ZSU;
        [SerializeField] private string callsign = "Боєць";
        public CombatFaction Faction => faction;
        public string Callsign => callsign;
        public bool IsFriendlyTo(FactionIdentity other) => other != null && other.faction == faction;

        public void Configure(CombatFaction selectedFaction, string selectedCallsign)
        {
            faction = selectedFaction;
            callsign = string.IsNullOrWhiteSpace(selectedCallsign) ? "Боєць" : selectedCallsign.Trim();
        }
    }
}
