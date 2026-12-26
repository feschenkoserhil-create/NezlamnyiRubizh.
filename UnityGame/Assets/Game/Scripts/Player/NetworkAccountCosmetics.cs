using Unity.Netcode;
using UnityEngine;
using System;
using System.Collections;
using System.Text;
using UnityEngine.Networking;
using NezlamnyiRubizh.Accounts;
using NezlamnyiRubizh.Items;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Server-authoritative profile progression and cosmetic unlocks.
    /// Credits are earned through server gameplay rewards; clients cannot mint currency.
    /// Player progression is loaded from and saved to the trusted HTTPS account service.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkAccountCosmetics : NetworkBehaviour
    {
        public enum FacialHair : byte { Clean = 0, ShortBeard = 1, FullBeard = 2, Mustache = 3 }
        public enum VehiclePaint : byte { Standard = 0, Woodland = 1, Desert = 2, Winter = 3, Blackout = 4 }

        private readonly NetworkVariable<int> credits = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> ownedHair = new NetworkVariable<byte>(1,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> equippedHair = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> ownedVehiclePaints = new NetworkVariable<byte>(1,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> equippedVehiclePaint = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<byte> ownedCamouflageSuits = new NetworkVariable<byte>(1,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> equippedCamouflageSuit = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<bool> profileLoaded = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private string profileToken = "";
        private string profileApiUrl = "";
        private string serverRegistrationKey = "";
        private bool profileSaveRunning;
        private bool profileDirty;
        private int pendingCredits;
        private int storedCigarettes;
        private int storedEnergyDrinks;
        private int storedRepairKits;

        [Serializable] private sealed class ProfileEnvelope { public ProfileData profile; }
        [Serializable] private sealed class ProfileData
        {
            public int credits;
            public int ownedHair;
            public int equippedHair;
            public int ownedVehiclePaints;
            public int equippedVehiclePaint;
            public int ownedCamouflageSuits;
            public int equippedCamouflageSuit;
            public int cigarettes;
            public int energyDrinks;
            public int repairKits;
        }

        public event Action<byte> EquippedHairChanged;
        public event Action ConsumableInventoryLoaded;
        public int Credits => credits.Value;
        public bool IsProfileLoaded => profileLoaded.Value;
        public event Action<byte> EquippedCamouflageSuitChanged;
        public byte EquippedCamouflageSuit => equippedCamouflageSuit.Value;
        public bool OwnsCamouflageSuit(byte suitId) =>
            suitId <= 3 && (ownedCamouflageSuits.Value & (1 << suitId)) != 0;

        public bool TryBuyOrEquipCamouflageSuitServer(byte suitId, int price)
        {
            if (!IsServer || !IsSpawned || !profileLoaded.Value ||
                suitId < 1 || suitId > 3 || price < 0)
                return false;
            byte bit = (byte)(1 << suitId);
            if ((ownedCamouflageSuits.Value & bit) == 0)
            {
                if (credits.Value < price) return false;
                credits.Value -= price;
                ownedCamouflageSuits.Value |= bit;
            }
            equippedCamouflageSuit.Value = suitId;
            SaveProfileServer();
            return true;
        }

        /// <summary>Spend account-backed credits from a trusted server gameplay/shop system.</summary>
        public bool TrySpendCreditsServer(int amount)
        {
            if (!IsServer || !IsSpawned || !profileLoaded.Value ||
                amount <= 0 || credits.Value < amount)
                return false;
            credits.Value -= amount;
            SaveProfileServer();
            return true;
        }

        /// <summary>Atomically charges and grants a shop supply bundle on the server.</summary>
        public bool TryPurchaseSupplyServer(byte itemId, int price)
        {
            if (!IsServer || !IsSpawned || !profileLoaded.Value ||
                itemId < 1 || itemId > 3 || price <= 0 || credits.Value < price)
                return false;

            NetworkConsumableSystem inventory = GetComponent<NetworkConsumableSystem>();
            if (inventory == null) return false;

            int current = itemId == 1 ? storedCigarettes :
                itemId == 2 ? storedEnergyDrinks : storedRepairKits;
            int quantity = itemId == 1 ? 5 : itemId == 2 ? 3 : 1;
            if (current + quantity > 30) return false;

            // Currency and inventory are committed together in the same authoritative
            // server operation, then written in one profile snapshot.
            credits.Value -= price;
            if (itemId == 1) storedCigarettes += quantity;
            else if (itemId == 2) storedEnergyDrinks += quantity;
            else storedRepairKits += quantity;
            inventory.LoadInventoryServer(storedCigarettes, storedEnergyDrinks, storedRepairKits);
            SaveProfileServer();
            return true;
        }

        public void RestoreConsumableInventoryServer(NetworkConsumableSystem inventory)
        {
            if (!IsServer || !IsSpawned || !profileLoaded.Value || inventory == null) return;
            inventory.LoadInventoryServer(storedCigarettes, storedEnergyDrinks, storedRepairKits);
        }

        public void SaveConsumableInventoryServer(int cigarettes, int energyDrinks, int repairKits)
        {
            if (!IsServer || !IsSpawned || !profileLoaded.Value) return;
            storedCigarettes = Mathf.Clamp(cigarettes, 0, 30);
            storedEnergyDrinks = Mathf.Clamp(energyDrinks, 0, 30);
            storedRepairKits = Mathf.Clamp(repairKits, 0, 30);
            SaveProfileServer();
        }

        public FacialHair EquippedHair => (FacialHair)equippedHair.Value;
        public VehiclePaint EquippedVehiclePaint => (VehiclePaint)equippedVehiclePaint.Value;
        public bool OwnsHair(FacialHair value) => (ownedHair.Value & (1 << (int)value)) != 0;
        public bool OwnsVehiclePaint(VehiclePaint value) =>
            (ownedVehiclePaints.Value & (1 << (int)value)) != 0;

        /// <summary>Call only from authoritative match systems after a validated objective or combat event.</summary>
        public void AwardCreditsServer(int amount)
        {
            if (!IsServer || !IsSpawned || amount <= 0 || amount > 500) return;
            if (!profileLoaded.Value)
            {
                pendingCredits = Mathf.Min(5000, pendingCredits + amount);
                return;
            }
            credits.Value = Mathf.Min(999999, credits.Value + amount);
            SaveProfileServer();
        }

        public void BuyOrEquipHair(FacialHair style)
        {
            if (!IsSpawned || !IsOwner || (byte)style > 3) return;
            BuyHairRpc((byte)style);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void BuyHairRpc(byte style, RpcParams rpc = default)
        {
            if (!IsServer || !profileLoaded.Value || rpc.Receive.SenderClientId != OwnerClientId || style > 3) return;
            byte bit = (byte)(1 << style);
            if ((ownedHair.Value & bit) == 0)
            {
                int price = HairPrice(style);
                if (credits.Value < price) return;
                credits.Value -= price;
                ownedHair.Value |= bit;
            }
            equippedHair.Value = style;
            SaveProfileServer();
        }

        public void BuyOrEquipVehiclePaint(VehiclePaint paint)
        {
            if (!IsSpawned || !IsOwner || (byte)paint > 4) return;
            BuyPaintRpc((byte)paint);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void BuyPaintRpc(byte paint, RpcParams rpc = default)
        {
            if (!IsServer || !profileLoaded.Value || rpc.Receive.SenderClientId != OwnerClientId || paint > 4) return;
            byte bit = (byte)(1 << paint);
            if ((ownedVehiclePaints.Value & bit) == 0)
            {
                int price = PaintPrice(paint);
                if (credits.Value < price) return;
                credits.Value -= price;
                ownedVehiclePaints.Value |= bit;
            }
            equippedVehiclePaint.Value = paint;
            SaveProfileServer();
        }

        public override void OnNetworkSpawn()
        {
            equippedHair.OnValueChanged += HandleHairChanged;
            equippedCamouflageSuit.OnValueChanged += HandleCamouflageSuitChanged;
            if (IsServer) StartCoroutine(LoadProfileServer());
        }

        public override void OnNetworkDespawn()
        {
            equippedHair.OnValueChanged -= HandleHairChanged;
            equippedCamouflageSuit.OnValueChanged -= HandleCamouflageSuitChanged;
            if (IsServer) AccountSessionTokenRegistry.Remove(OwnerClientId);
        }

        private IEnumerator LoadProfileServer()
        {
            profileApiUrl = (Environment.GetEnvironmentVariable("NR_AUTH_API_URL") ??
                AccountAuthController.ServiceUrl ?? "").Trim().TrimEnd('/');
            serverRegistrationKey = Environment.GetEnvironmentVariable("NR_SERVER_REGISTRATION_KEY") ?? "";
            int loadAttempt = 0;
            while (IsSpawned && !profileLoaded.Value)
            {
                loadAttempt++;
                if (string.IsNullOrEmpty(profileToken))
                    AccountSessionTokenRegistry.TryGet(OwnerClientId, out profileToken);

                if (!profileApiUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                    profileToken.Length < 100 || serverRegistrationKey.Length < 16)
                {
                    // Authentication may finish after the NGO player object spawns,
                    // and dedicated services can restart independently of a match.
                    // Keep the account locked (never grant a temporary default wallet)
                    // but retry until the trusted profile becomes reachable.
                    yield return new WaitForSeconds(Mathf.Min(30f, 2f * loadAttempt));
                    continue;
                }

                using (var request = new UnityWebRequest(profileApiUrl + "/profile", "GET"))
                {
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Authorization", "Bearer " + profileToken);
                    request.SetRequestHeader("X-Server-Key", serverRegistrationKey);
                    request.timeout = 12;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        ProfileEnvelope envelope = null;
                        try { envelope = JsonUtility.FromJson<ProfileEnvelope>(request.downloadHandler.text); }
                        catch { envelope = null; }
                        if (envelope != null && envelope.profile != null &&
                            IsValidProfile(envelope.profile))
                        {
                            credits.Value = envelope.profile.credits;
                            ownedHair.Value = (byte)envelope.profile.ownedHair;
                            equippedHair.Value = (byte)envelope.profile.equippedHair;
                            ownedVehiclePaints.Value = (byte)envelope.profile.ownedVehiclePaints;
                            equippedVehiclePaint.Value = (byte)envelope.profile.equippedVehiclePaint;
                            ownedCamouflageSuits.Value = (byte)envelope.profile.ownedCamouflageSuits;
                            equippedCamouflageSuit.Value = (byte)envelope.profile.equippedCamouflageSuit;
                            storedCigarettes = Mathf.Clamp(envelope.profile.cigarettes, 0, 30);
                            storedEnergyDrinks = Mathf.Clamp(envelope.profile.energyDrinks, 0, 30);
                            storedRepairKits = Mathf.Clamp(envelope.profile.repairKits, 0, 30);
                            NetworkConsumableSystem inventory = GetComponent<NetworkConsumableSystem>();
                            if (inventory != null)
                                inventory.LoadInventoryServer(storedCigarettes, storedEnergyDrinks, storedRepairKits);
                            profileLoaded.Value = true;
                            ConsumableInventoryLoaded?.Invoke();
                            if (pendingCredits > 0)
                            {
                                credits.Value = Mathf.Min(999999, credits.Value + pendingCredits);
                                pendingCredits = 0;
                                SaveProfileServer();
                            }
                            yield break;
                        }
                    }
                    Debug.LogWarning("[AccountProfile] Profile load failed: " + request.error +
                        " HTTP " + request.responseCode);
                }
                yield return new WaitForSeconds(Mathf.Min(30f, 2f * loadAttempt));
            }
        }

        private static bool IsValidProfile(ProfileData data)
        {
            return data.credits >= 0 && data.credits <= 999999 &&
                data.ownedHair >= 1 && data.ownedHair <= 15 &&
                data.equippedHair >= 0 && data.equippedHair <= 3 &&
                (data.ownedHair & (1 << data.equippedHair)) != 0 &&
                data.ownedVehiclePaints >= 1 && data.ownedVehiclePaints <= 31 &&
                data.equippedVehiclePaint >= 0 && data.equippedVehiclePaint <= 4 &&
                (data.ownedVehiclePaints & (1 << data.equippedVehiclePaint)) != 0 &&
                data.ownedCamouflageSuits >= 1 && data.ownedCamouflageSuits <= 15 &&
                data.equippedCamouflageSuit >= 0 && data.equippedCamouflageSuit <= 3 &&
                (data.ownedCamouflageSuits & (1 << data.equippedCamouflageSuit)) != 0 &&
                data.cigarettes >= 0 && data.cigarettes <= 30 &&
                data.energyDrinks >= 0 && data.energyDrinks <= 30 &&
                data.repairKits >= 0 && data.repairKits <= 30;
        }

        private void SaveProfileServer()
        {
            if (!IsServer || !IsSpawned || !profileLoaded.Value) return;
            profileDirty = true;
            if (!profileSaveRunning) StartCoroutine(FlushProfileServer());
        }

        private IEnumerator FlushProfileServer()
        {
            profileSaveRunning = true;
            int retries = 0;
            while (profileDirty && IsSpawned)
            {
                profileDirty = false;
                ProfileData snapshot = new ProfileData {
                    credits = credits.Value,
                    ownedHair = ownedHair.Value,
                    equippedHair = equippedHair.Value,
                    ownedVehiclePaints = ownedVehiclePaints.Value,
                    equippedVehiclePaint = equippedVehiclePaint.Value,
                    ownedCamouflageSuits = ownedCamouflageSuits.Value,
                    equippedCamouflageSuit = equippedCamouflageSuit.Value,
                    cigarettes = storedCigarettes,
                    energyDrinks = storedEnergyDrinks,
                    repairKits = storedRepairKits
                };
                string json = JsonUtility.ToJson(snapshot);
                using (var request = new UnityWebRequest(profileApiUrl + "/profile", "PUT"))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("Authorization", "Bearer " + profileToken);
                    request.SetRequestHeader("X-Server-Key", serverRegistrationKey);
                    request.timeout = 12;
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        profileDirty = true;
                        retries++;
                        Debug.LogError("[AccountProfile] Profile save failed: " + request.error +
                            " HTTP " + request.responseCode);
                        // Keep the dirty profile queued until the trusted API
                        // recovers or the player object despawns. Three failed writes
                        // must not silently strand a purchased inventory in memory.
                        yield return new WaitForSeconds(Mathf.Min(30f, 2f * retries));
                    }
                    else retries = 0;
                }
            }
            profileSaveRunning = false;
        }
        private void HandleHairChanged(byte previous, byte current) => EquippedHairChanged?.Invoke(current);
        private void HandleCamouflageSuitChanged(byte previous, byte current) =>
            EquippedCamouflageSuitChanged?.Invoke(current);

        private static int HairPrice(byte style) =>
            style == 0 ? 0 : style == 1 ? 250 : style == 2 ? 450 : 300;

        private static int PaintPrice(byte paint) =>
            paint == 0 ? 0 : paint == 1 ? 350 : paint == 2 ? 400 : paint == 3 ? 450 : 600;

        private void OnGUI()
        {
            if (!IsSpawned || !IsOwner) return;
            if (!profileLoaded.Value)
            {
                GUI.Box(new Rect(12f, 12f, 300f, 44f), "ЗАВАНТАЖЕННЯ ПРОФІЛЮ...");
                return;
            }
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
