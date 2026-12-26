using Unity.Netcode;
using UnityEngine;
using System;
using NezlamnyiRubizh.Items;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Server-authoritative in-game credits and camouflage ghillie suit unlocks.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkCamouflageShop : NetworkBehaviour
    {
        public enum CamouflageSuit : byte { None = 0, Woodland = 1, Autumn = 2, Snow = 3 }
        private readonly NetworkVariable<byte> ownedSuits = new NetworkVariable<byte>(1,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> equippedSuit = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public event Action<byte> EquippedSuitChanged;
        private NetworkAccountCosmetics account;
        public int Credits => account != null ? account.Credits : 0;
        public CamouflageSuit EquippedSuit => (CamouflageSuit)equippedSuit.Value;
        public bool Owns(CamouflageSuit suit) => (ownedSuits.Value & (1 << (int)suit)) != 0;

        public override void OnNetworkSpawn()
        {
            account = GetComponent<NetworkAccountCosmetics>();
            equippedSuit.OnValueChanged += OnEquippedChanged;
        }
        public override void OnNetworkDespawn()
        {
            equippedSuit.OnValueChanged -= OnEquippedChanged;
            account = null;
        }
        private void OnEquippedChanged(byte previous, byte current) => EquippedSuitChanged?.Invoke(current);

        public void BuyOrEquip(int suitId)
        {
            if (!IsSpawned || !IsOwner || suitId < 1 || suitId > 3) return;
            BuyOrEquipRpc((byte)suitId);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void BuyOrEquipRpc(byte suitId, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId ||
                suitId < 1 || suitId > 3 || account == null || !account.IsProfileLoaded)
                return;
            byte bit = (byte)(1 << suitId);
            if ((ownedSuits.Value & bit) == 0)
            {
                int price = Price(suitId);
                if (!account.TrySpendCreditsServer(price)) return;
                ownedSuits.Value = (byte)(ownedSuits.Value | bit);
            }
            equippedSuit.Value = suitId;
        }

        private static int Price(byte suitId) => suitId == 1 ? 350 : suitId == 2 ? 500 : 650;

        public void BuySupply(byte itemId)
        {
            if (!IsSpawned || !IsOwner || itemId < 1 || itemId > 3) return;
            BuySupplyRpc(itemId);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void BuySupplyRpc(byte itemId, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId ||
                itemId < 1 || itemId > 3 || account == null || !account.IsProfileLoaded) return;
            NetworkConsumableSystem supplies = GetComponent<NetworkConsumableSystem>();
            if (supplies == null) return;
            int price = itemId == 1 ? 120 : itemId == 2 ? 180 : 250;
            if (account.Credits < price) return;
            bool added = itemId == 1
                ? supplies.AddCigarettesServer(5)
                : itemId == 2 ? supplies.AddEnergyDrinksServer(3)
                : supplies.AddRepairKitsServer(1);
            if (!added) return;
            if (!account.TrySpendCreditsServer(price))
            {
                Debug.LogError("[GameShop] Supply grant could not be charged; investigate profile state.");
                return;
            }
        }

        private bool shopOpen;

        private void OnGUI()
        {
            if (!IsSpawned || !IsOwner) return;
            float w = Mathf.Clamp(Screen.width * 0.28f, 190f, 270f);
            float h = Mathf.Clamp(Screen.height * 0.055f, 38f, 54f);
            float x = 14f;
            float toggleY = Screen.height * 0.42f;

            // The shop is a deliberate in-game interaction, not a permanent HUD overlay.
            if (GUI.Button(new Rect(x, toggleY, w, h),
                shopOpen ? "ЗАКРИТИ МАГАЗИН" : "МАГАЗИН"))
                shopOpen = !shopOpen;
            if (!shopOpen) return;

            float y = toggleY + h + 8f;
            GUI.Box(new Rect(x, y, w, h), "ІГРОВИЙ МАГАЗИН  |  " + Credits + " КРЕДИТІВ");
            y += h + 5f;
            DrawSuitButton(x, y, w, h, 1, "ЛІСОВИЙ", 350);
            DrawSuitButton(x, y + h + 5f, w, h, 2, "ОСІННІЙ", 500);
            DrawSuitButton(x, y + (h + 5f) * 2f, w, h, 3, "ЗИМОВИЙ", 650);
            float supplyY = y + (h + 5f) * 3f + 10f;
            GUI.Box(new Rect(x, supplyY - 4f, w, h * 3f + 50f), "ПОСТАЧАННЯ");
            if (GUI.Button(new Rect(x + 5f, supplyY + 20f, w - 10f, h - 4f),
                "+5 ЦИГАРОК  [120 КРЕДИТІВ]"))
                BuySupply(1);
            if (GUI.Button(new Rect(x + 5f, supplyY + h + 20f, w - 10f, h - 4f),
                "+3 ЕНЕРГЕТИКИ  [180 КРЕДИТІВ]"))
                BuySupply(2);
            if (GUI.Button(new Rect(x + 5f, supplyY + (h + 20f) * 2f, w - 10f, h - 4f),
                "+1 РЕМКОМПЛЕКТ  [250 КРЕДИТІВ]"))
                BuySupply(3);
        }

        private void DrawSuitButton(float x, float y, float w, float h, int id, string title, int price)
        {
            bool owned = Owns((CamouflageSuit)id);
            string suffix = equippedSuit.Value == id ? "  [ОДЯГНЕНО]" : owned ? "  [ОДЯГНУТИ]" : "  [" + price + "]";
            if (GUI.Button(new Rect(x, y, w, h), title + suffix))
                BuyOrEquip(id);
        }
    }
}
