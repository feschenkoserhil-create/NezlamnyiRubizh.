using Unity.Netcode;
using UnityEngine;
using System;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Server-authoritative profile progression and cosmetic unlocks.
    /// Credits are earned through server gameplay rewards; clients cannot mint currency.
    /// Durable cross-session account storage is intentionally delegated to a future backend.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkAccountCosmetics : NetworkBehaviour
    {
        public enum FacialHair : byte { Clean = 0, ShortBeard = 1, FullBeard = 2, Mustache = 3 }
        public enum VehiclePaint : byte { Standard = 0, Woodland = 1, Desert = 2, Winter = 3, Blackout = 4 }

        private readonly NetworkVariable<int> credits = new NetworkVariable<int>(500,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> ownedHair = new NetworkVariable<byte>(1,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> equippedHair = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> ownedVehiclePaints = new NetworkVariable<byte>(1,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> equippedVehiclePaint = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public event Action<byte> EquippedHairChanged;
        public int Credits => credits.Value;
        public FacialHair EquippedHair => (FacialHair)equippedHair.Value;
        public VehiclePaint EquippedVehiclePaint => (VehiclePaint)equippedVehiclePaint.Value;
        public bool OwnsHair(FacialHair value) => (ownedHair.Value & (1 << (int)value)) != 0;
        public bool OwnsVehiclePaint(VehiclePaint value) =>
            (ownedVehiclePaints.Value & (1 << (int)value)) != 0;

        /// <summary>Call only from authoritative match systems after a validated objective or combat event.</summary>
        public void AwardCreditsServer(int amount)
        {
            if (!IsServer || !IsSpawned || amount <= 0 || amount > 500) return;
            credits.Value = Mathf.Min(999999, credits.Value + amount);
        }

        public void BuyOrEquipHair(FacialHair style)
        {
            if (!IsSpawned || !IsOwner || (byte)style > 3) return;
            BuyHairRpc((byte)style);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void BuyHairRpc(byte style, RpcParams rpc = default)
        {
            if (!IsServer || rpc.Receive.SenderClientId != OwnerClientId || style > 3) return;
            byte bit = (byte)(1 << style);
            if ((ownedHair.Value & bit) == 0)
            {
                int price = HairPrice(style);
                if (credits.Value < price) return;
                credits.Value -= price;
                ownedHair.Value |= bit;
            }
            equippedHair.Value = style;
        }

        public void BuyOrEquipVehiclePaint(VehiclePaint paint)
        {
            if (!IsSpawned || !IsOwner || (byte)paint > 4) return;
            BuyPaintRpc((byte)paint);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void BuyPaintRpc(byte paint, RpcParams rpc = default)
        {
            if (!IsServer || rpc.Receive.SenderClientId != OwnerClientId || paint > 4) return;
            byte bit = (byte)(1 << paint);
            if ((ownedVehiclePaints.Value & bit) == 0)
            {
                int price = PaintPrice(paint);
                if (credits.Value < price) return;
                credits.Value -= price;
                ownedVehiclePaints.Value |= bit;
            }
            equippedVehiclePaint.Value = paint;
        }

        public override void OnNetworkSpawn() => equippedHair.OnValueChanged += HandleHairChanged;
        public override void OnNetworkDespawn() => equippedHair.OnValueChanged -= HandleHairChanged;
        private void HandleHairChanged(byte previous, byte current) => EquippedHairChanged?.Invoke(current);

        private static int HairPrice(byte style) =>
            style == 0 ? 0 : style == 1 ? 250 : style == 2 ? 450 : 300;

        private static int PaintPrice(byte paint) =>
            paint == 0 ? 0 : paint == 1 ? 350 : paint == 2 ? 400 : paint == 3 ? 450 : 600;

        private void OnGUI()
        {
            if (!IsSpawned || !IsOwner) return;
            float width = Mathf.Clamp(Screen.width * 0.25f, 165f, 230f);
            float height = Mathf.Clamp(Screen.height * 0.047f, 34f, 48f);
            float x = Screen.width - width - 12f;
            float y = 14f;
            GUI.Box(new Rect(x, y, width, height), "ПРОФІЛЬ  •  " + Credits + " КРЕДИТІВ");
            y += height + 4f;
            GUI.Box(new Rect(x, y, width, height), "ЗОВНІШНІСТЬ");
            y += height;
            DrawHair(x, ref y, width, height, FacialHair.Clean, "БЕЗ БОРОДИ");
            DrawHair(x, ref y, width, height, FacialHair.ShortBeard, "ЩЕТИНА / 250");
            DrawHair(x, ref y, width, height, FacialHair.FullBeard, "БОРОДА / 450");
            DrawHair(x, ref y, width, height, FacialHair.Mustache, "ВУСА / 300");
            y += 5f;
            GUI.Box(new Rect(x, y, width, height), "ФАРБУВАННЯ ТЕХНІКИ");
            y += height;
            DrawPaint(x, ref y, width, height, VehiclePaint.Standard, "СТАНДАРТ");
            DrawPaint(x, ref y, width, height, VehiclePaint.Woodland, "ЛІС / 350");
            DrawPaint(x, ref y, width, height, VehiclePaint.Desert, "ПІСОК / 400");
            DrawPaint(x, ref y, width, height, VehiclePaint.Winter, "ЗИМА / 450");
            DrawPaint(x, ref y, width, height, VehiclePaint.Blackout, "BLACKOUT / 600");
        }

        private void DrawHair(float x, ref float y, float width, float height, FacialHair style, string title)
        {
            bool owned = OwnsHair(style);
            string suffix = equippedHair.Value == (byte)style ? "  ✓" : owned ? "  ОДЯГНУТИ" : "";
            if (GUI.Button(new Rect(x, y, width, height), title + suffix)) BuyOrEquipHair(style);
            y += height + 2f;
        }

        private void DrawPaint(float x, ref float y, float width, float height, VehiclePaint paint, string title)
        {
            bool owned = OwnsVehiclePaint(paint);
            string suffix = equippedVehiclePaint.Value == (byte)paint ? "  ✓" : owned ? "  ОБРАТИ" : "";
            if (GUI.Button(new Rect(x, y, width, height), title + suffix)) BuyOrEquipVehiclePaint(paint);
            y += height + 2f;
        }
    }
}
