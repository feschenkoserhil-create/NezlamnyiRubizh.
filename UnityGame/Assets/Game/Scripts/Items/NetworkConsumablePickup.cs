using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Items
{
    public enum ConsumablePickupType : byte { Cigarettes = 0, EnergyDrink = 1 }

    /// <summary>Legacy pickup component intentionally disabled: consumables are store-only.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(SphereCollider))]
    public sealed class NetworkConsumablePickup : NetworkBehaviour
    {
        [SerializeField] private ConsumablePickupType itemType;
        [SerializeField, Min(1)] private int amount = 1;
        // Kept as a compatibility shell for old scene references. No world pickup may grant supplies.

        public void Configure(ConsumablePickupType type, int count)
        {
            itemType = type;
            amount = Mathf.Max(1, count);
        }

        private void OnTriggerEnter(Collider other)
        {
            // Cigarettes and energy drinks can only be purchased in NetworkCamouflageShop.
            // This legacy trigger intentionally grants nothing, even on the server.
        }
    }
}