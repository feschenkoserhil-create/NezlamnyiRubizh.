using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Items
{
    public enum ConsumablePickupType : byte { Cigarettes = 0, EnergyDrink = 1 }

    /// <summary>Server-authoritative world loot for replenishing player consumables.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(SphereCollider))]
    public sealed class NetworkConsumablePickup : NetworkBehaviour
    {
        [SerializeField] private ConsumablePickupType itemType;
        [SerializeField, Min(1)] private int amount = 1;
        private bool collected;

        public void Configure(ConsumablePickupType type, int count)
        {
            itemType = type;
            amount = Mathf.Max(1, count);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || collected || !IsSpawned) return;
            NetworkConsumableSystem inventory = other.GetComponentInParent<NetworkConsumableSystem>();
            if (inventory == null || !inventory.IsSpawned) return;
            bool added = itemType == ConsumablePickupType.Cigarettes
                ? inventory.AddCigarettesServer(amount)
                : inventory.AddEnergyDrinksServer(amount);
            if (!added) return;
            collected = true;
            GetComponent<NetworkObject>().Despawn(true);
        }
    }
}