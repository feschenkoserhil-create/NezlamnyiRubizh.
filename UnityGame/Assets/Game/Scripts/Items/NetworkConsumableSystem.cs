using System.Collections;
using Unity.Netcode;
using NezlamnyiRubizh.Combat;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Items
{
    /// <summary>
    /// Server-authoritative consumables: cigarettes are a cosmetic/social action;
    /// energy drinks grant a short sprint-speed boost. No real-world health claims.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkConsumableSystem : NetworkBehaviour
    {
        private const int StartingCigarettes = 0;
        private const int StartingEnergyDrinks = 0;
        private const int StartingRepairKits = 0;
        private const int MaximumConsumables = 30;
        private const float SmokeDuration = 12f;
        private const float EnergyBoostDuration = 18f;
        private const float EnergySpeedMultiplier = 1.22f;

        private readonly NetworkVariable<int> cigarettes = new NetworkVariable<int>(StartingCigarettes,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> repairKits = new NetworkVariable<int>(StartingRepairKits,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> energyDrinks = new NetworkVariable<int>(StartingEnergyDrinks,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<double> energyBoostUntil = new NetworkVariable<double>(0d,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> smoking = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        [Header("Use limits")]
        [SerializeField, Min(0.5f)] private float cigaretteCooldown = 20f;
        [SerializeField, Min(1f)] private float energyCooldown = 30f;
        [Header("Visual attachment")]
        [SerializeField] private Transform visualRoot;
        private NetworkAccountCosmetics account;
        private bool profileInventoryRestored;
        private ThirdPersonMotor motor;
        private Animator soldierAnimator;
        private Transform hand;
        private GameObject cigaretteVisual;
        private GameObject drinkVisual;
        private Material cigarettePaperMaterial;
        private Material cigaretteFilterMaterial;
        private Material cigaretteEmberMaterial;
        private Material energyCanBodyMaterial;
        private Material energyCanMetalMaterial;
        private Material energyCanAccentMaterial;
        private ParticleSystem smokeParticles;
        private Coroutine smokeRoutine;
        private Coroutine drinkRoutine;
        private double nextCigaretteAt;
        private double nextEnergyAt;
        private bool localSmokeVisual;

        public int Cigarettes => cigarettes.Value;
        public int EnergyDrinks => energyDrinks.Value;
        public int RepairKits => repairKits.Value;

        /// <summary>Restores account-backed inventory after the trusted profile loads.</summary>
        public void LoadInventoryServer(int cigaretteCount, int energyDrinkCount, int repairKitCount)
        {
            if (!IsServer || !IsSpawned) return;
            cigarettes.Value = Mathf.Clamp(cigaretteCount, 0, MaximumConsumables);
            energyDrinks.Value = Mathf.Clamp(energyDrinkCount, 0, MaximumConsumables);
            repairKits.Value = Mathf.Clamp(repairKitCount, 0, MaximumConsumables);
        }

        private void RestoreProfileInventory()
        {
            if (!IsServer || !IsSpawned || profileInventoryRestored || account == null ||
                !account.IsProfileLoaded) return;
            account.RestoreConsumableInventoryServer(this);
            profileInventoryRestored = true;
        }

        private void PersistInventoryServer()
        {
            if (!IsServer) return;
            NetworkAccountCosmetics account = GetComponent<NetworkAccountCosmetics>();
            if (account != null)
                account.SaveConsumableInventoryServer(cigarettes.Value, energyDrinks.Value, repairKits.Value);
        }

        public bool AddRepairKitsServer(int amount)
        {
            if (!IsServer || amount <= 0 || repairKits.Value >= MaximumConsumables) return false;
            int next = Mathf.Min(MaximumConsumables, repairKits.Value + amount);
            if (next == repairKits.Value) return false;
            repairKits.Value = next;
            PersistInventoryServer();
            return true;
        }

        public bool TryConsumeRepairKitServer()
        {
            if (!IsServer || repairKits.Value <= 0) return false;
            repairKits.Value--;
            PersistInventoryServer();
            return true;
        }

        public bool AddCigarettesServer(int amount)
        {
            if (!IsServer || amount <= 0 || cigarettes.Value >= MaximumConsumables) return false;
            int next = Mathf.Min(MaximumConsumables, cigarettes.Value + amount);
            if (next == cigarettes.Value) return false;
            cigarettes.Value = next;
            PersistInventoryServer();
            return true;
        }

        public bool AddEnergyDrinksServer(int amount)
        {
            if (!IsServer || amount <= 0 || energyDrinks.Value >= MaximumConsumables) return false;
            int next = Mathf.Min(MaximumConsumables, energyDrinks.Value + amount);
            if (next == energyDrinks.Value) return false;
            energyDrinks.Value = next;
            PersistInventoryServer();
            return true;
        }
        public bool IsSmoking => smoking.Value;
        public bool HasEnergyBoost => NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ServerTime.Time < energyBoostUntil.Value;

        private void Awake()
        {
            motor = GetComponent<ThirdPersonMotor>();
            if (visualRoot == null) visualRoot = transform;
        }

        public override void OnNetworkSpawn()
        {
            smoking.OnValueChanged += OnSmokingChanged;
            if (IsServer)
            {
                cigarettes.Value = StartingCigarettes;
                energyDrinks.Value = StartingEnergyDrinks;
                repairKits.Value = StartingRepairKits;
                account = GetComponent<NetworkAccountCosmetics>();
                profileInventoryRestored = false;
                if (account != null)
                {
                    account.ConsumableInventoryLoaded += RestoreProfileInventory;
                    // Account and inventory NetworkBehaviours may spawn in either
                    // order. Restore immediately if the trusted profile already loaded.
                    RestoreProfileInventory();
                }
            }
            ResolveVisuals();
            if (IsServer) ApplySprintBoost();
        }

        public override void OnNetworkDespawn()
        {
            smoking.OnValueChanged -= OnSmokingChanged;
            if (account != null) account.ConsumableInventoryLoaded -= RestoreProfileInventory;
            account = null;
            profileInventoryRestored = false;
            if (smokeRoutine != null) StopCoroutine(smokeRoutine);
            if (drinkRoutine != null) StopCoroutine(drinkRoutine);
            if (cigaretteVisual != null) Destroy(cigaretteVisual);
            if (drinkVisual != null) Destroy(drinkVisual);
            if (smokeParticles != null) Destroy(smokeParticles.gameObject);
            if (cigarettePaperMaterial != null) Destroy(cigarettePaperMaterial);
            if (cigaretteFilterMaterial != null) Destroy(cigaretteFilterMaterial);
            if (cigaretteEmberMaterial != null) Destroy(cigaretteEmberMaterial);
            if (energyCanBodyMaterial != null) Destroy(energyCanBodyMaterial);
            if (energyCanMetalMaterial != null) Destroy(energyCanMetalMaterial);
            if (energyCanAccentMaterial != null) Destroy(energyCanAccentMaterial);
            if (motor != null) motor.SetConsumableSpeedMultiplier(1f);
        }

        private void Update()
        {
            if (IsServer) ApplySprintBoost();
            if (IsOwner && (cigaretteVisual == null || drinkVisual == null)) ResolveVisuals();
        }

        public void UseCigarette()
        {
            if (!IsSpawned || !IsOwner || cigarettes.Value <= 0) return;
            UseCigaretteRpc();
        }

        public void UseEnergyDrink()
        {
            if (!IsSpawned || !IsOwner || energyDrinks.Value <= 0) return;
            UseEnergyDrinkRpc();
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void UseCigaretteRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId ||
                cigarettes.Value <= 0 || ServerNow < nextCigaretteAt) return;
            CombatHealth health = GetComponent<Combat.CombatHealth>();
            if (health != null && health.IsDead) return;
            nextCigaretteAt = ServerNow + cigaretteCooldown;
            cigarettes.Value--;
            PersistInventoryServer();
            smoking.Value = true;
            if (smokeRoutine != null) StopCoroutine(smokeRoutine);
            smokeRoutine = StartCoroutine(ServerSmokeRoutine());
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void UseEnergyDrinkRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId ||
                energyDrinks.Value <= 0 || ServerNow < nextEnergyAt) return;
            Combat.CombatHealth health = GetComponent<Combat.CombatHealth>();
            if (health != null && health.IsDead) return;
            nextEnergyAt = ServerNow + energyCooldown;
            energyDrinks.Value--;
            PersistInventoryServer();
            energyBoostUntil.Value = ServerNow + EnergyBoostDuration;
            ApplySprintBoost();
            PlayDrinkVisualRpc();
        }

        [Rpc(SendTo.Everyone)]
        private void PlayDrinkVisualRpc()
        {
            if (drinkVisual == null) ResolveVisuals();
            if (drinkVisual == null) return;
            if (drinkRoutine != null) StopCoroutine(drinkRoutine);
            drinkRoutine = StartCoroutine(AnimateDrinkCan());
        }

        private IEnumerator AnimateDrinkCan()
        {
            drinkVisual.SetActive(true);
            Transform can = drinkVisual.transform;
            Vector3 restPosition = can.localPosition;
            Quaternion restRotation = can.localRotation;
            Vector3 mouthPosition = restPosition + new Vector3(-0.018f, 0.045f, -0.012f);
            Quaternion mouthRotation = restRotation * Quaternion.Euler(0f, 0f, -72f);
            const float liftDuration = 0.42f;
            float elapsed = 0f;
            while (elapsed < liftDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / liftDuration));
                can.localPosition = Vector3.Lerp(restPosition, mouthPosition, t);
                can.localRotation = Quaternion.Slerp(restRotation, mouthRotation, t);
                yield return null;
            }
            can.localPosition = mouthPosition;
            can.localRotation = mouthRotation;
            yield return new WaitForSeconds(0.72f);
            elapsed = 0f;
            while (elapsed < liftDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / liftDuration));
                can.localPosition = Vector3.Lerp(mouthPosition, restPosition, t);
                can.localRotation = Quaternion.Slerp(mouthRotation, restRotation, t);
                yield return null;
            }
            can.localPosition = restPosition;
            can.localRotation = restRotation;
            drinkVisual.SetActive(false);
            drinkRoutine = null;
        }

        private IEnumerator ServerSmokeRoutine()
        {
            yield return new WaitForSeconds(SmokeDuration);
            if (IsServer) smoking.Value = false;
            smokeRoutine = null;
        }

        private void OnSmokingChanged(bool previous, bool current)
        {
            if (current) StartSmokeVisual();
            else StopSmokeVisual();
        }

        private void ResolveVisuals()
        {
            if (visualRoot == null) visualRoot = transform;
            if (soldierAnimator == null) soldierAnimator = visualRoot.GetComponentInChildren<Animator>(true);
            if (hand == null && soldierAnimator != null)
                hand = soldierAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) hand = visualRoot;
            if (cigaretteVisual == null)
            {
                // Build a recognisable three-part cigarette instead of a featureless
                // grey cylinder: white paper, tan filter and a small glowing ember.
                cigaretteVisual = new GameObject("CIGARETTE_VISUAL");
                cigaretteVisual.transform.SetParent(hand, false);
                cigaretteVisual.transform.localPosition = new Vector3(0.035f, 0.015f, 0.07f);
                cigaretteVisual.transform.localRotation = Quaternion.Euler(90f, 0f, 18f);
                cigaretteVisual.transform.localScale = Vector3.one;

                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                cigarettePaperMaterial = new Material(shader) { name = "Cigarette_Paper_OffWhite" };
                cigarettePaperMaterial.color = new Color(0.88f, 0.86f, 0.79f);
                cigaretteFilterMaterial = new Material(shader) { name = "Cigarette_Filter_Tan" };
                cigaretteFilterMaterial.color = new Color(0.55f, 0.31f, 0.13f);
                cigaretteEmberMaterial = new Material(shader) { name = "Cigarette_Ember" };
                cigaretteEmberMaterial.color = new Color(1f, 0.19f, 0.035f);
                if (cigaretteEmberMaterial.HasProperty("_EmissionColor"))
                {
                    cigaretteEmberMaterial.EnableKeyword("_EMISSION");
                    cigaretteEmberMaterial.SetColor("_EmissionColor", new Color(1f, 0.055f, 0.008f) * 1.8f);
                }

                CreateCigaretteSegment(cigaretteVisual.transform, "PAPER", cigarettePaperMaterial,
                    new Vector3(0f, 0f, 0.038f), new Vector3(0.0028f, 0.030f, 0.0028f));
                CreateCigaretteSegment(cigaretteVisual.transform, "FILTER", cigaretteFilterMaterial,
                    new Vector3(0f, 0f, 0.008f), new Vector3(0.0030f, 0.009f, 0.0030f));
                CreateCigaretteSegment(cigaretteVisual.transform, "EMBER", cigaretteEmberMaterial,
                    new Vector3(0f, 0f, 0.069f), new Vector3(0.0027f, 0.0022f, 0.0027f));
                cigaretteVisual.SetActive(false);
            }
            if (drinkVisual == null)
            {
                Shader canShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                drinkVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                drinkVisual.name = "ENERGY_DRINK_CAN_VISUAL";
                drinkVisual.transform.SetParent(hand, false);
                drinkVisual.transform.localPosition = new Vector3(0.035f, 0.015f, 0.075f);
                drinkVisual.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
                drinkVisual.transform.localScale = new Vector3(0.035f, 0.055f, 0.035f);
                energyCanBodyMaterial = new Material(canShader) { name = "EnergyCan_Anodised_Blue" };
                energyCanBodyMaterial.color = new Color(0.035f, 0.22f, 0.48f);
                if (energyCanBodyMaterial.HasProperty("_Metallic"))
                    energyCanBodyMaterial.SetFloat("_Metallic", 0.72f);
                if (energyCanBodyMaterial.HasProperty("_Smoothness"))
                    energyCanBodyMaterial.SetFloat("_Smoothness", 0.78f);
                energyCanMetalMaterial = new Material(canShader) { name = "EnergyCan_Brushed_Aluminium" };
                energyCanMetalMaterial.color = new Color(0.68f, 0.72f, 0.75f);
                if (energyCanMetalMaterial.HasProperty("_Metallic"))
                    energyCanMetalMaterial.SetFloat("_Metallic", 0.88f);
                energyCanAccentMaterial = new Material(canShader) { name = "EnergyCan_Electric_Accent" };
                energyCanAccentMaterial.color = new Color(0.92f, 0.16f, 0.035f);
                if (energyCanAccentMaterial.HasProperty("_EmissionColor"))
                {
                    energyCanAccentMaterial.EnableKeyword("_EMISSION");
                    energyCanAccentMaterial.SetColor("_EmissionColor", new Color(0.9f, 0.045f, 0.008f) * 0.35f);
                }
                Renderer renderer = drinkVisual.GetComponent<Renderer>();
                if (renderer != null) renderer.sharedMaterial = energyCanBodyMaterial;
                RemoveCollider(drinkVisual);
                CreateCanDetail(drinkVisual.transform, "CAN_TOP_RIM", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.052f, 0f), new Vector3(0.0305f, 0.0032f, 0.0305f), energyCanMetalMaterial);
                CreateCanDetail(drinkVisual.transform, "CAN_BOTTOM_RIM", PrimitiveType.Cylinder,
                    new Vector3(0f, -0.052f, 0f), new Vector3(0.0305f, 0.0028f, 0.0305f), energyCanMetalMaterial);
                CreateCanDetail(drinkVisual.transform, "CAN_PULL_TAB", PrimitiveType.Capsule,
                    new Vector3(0f, 0.056f, -0.004f), new Vector3(0.009f, 0.0018f, 0.004f), energyCanMetalMaterial);
                CreateCanDetail(drinkVisual.transform, "CAN_LABEL_STRIPE", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.006f, 0f), new Vector3(0.0355f, 0.010f, 0.0355f), energyCanAccentMaterial);
                CreateCanDetail(drinkVisual.transform, "CAN_LABEL_BADGE", PrimitiveType.Cube,
                    new Vector3(0f, 0.008f, 0.034f), new Vector3(0.012f, 0.018f, 0.0015f), energyCanMetalMaterial);
                drinkVisual.SetActive(false);
            }
        }

        private static void CreateCanDetail(Transform parent, string partName, PrimitiveType shape,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            RemoveCollider(part);
        }

        private static void CreateCigaretteSegment(Transform parent, string segmentName,
            Material material, Vector3 localPosition, Vector3 localScale)
        {
            GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            segment.name = segmentName;
            segment.transform.SetParent(parent, false);
            segment.transform.localPosition = localPosition;
            segment.transform.localRotation = Quaternion.identity;
            segment.transform.localScale = localScale;
            Renderer renderer = segment.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            RemoveCollider(segment);
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
        }

        private void StartSmokeVisual()
        {
            localSmokeVisual = true;
            if (cigaretteVisual == null) ResolveVisuals();
            if (cigaretteVisual != null) cigaretteVisual.SetActive(true);
            if (soldierAnimator != null && HasParameter(soldierAnimator, "Smoking"))
                soldierAnimator.SetBool("Smoking", true);
            if (smokeParticles == null)
            {
                var smokeObject = new GameObject("CIGARETTE_SMOKE");
                smokeObject.transform.SetParent(hand != null ? hand : transform, false);
                smokeObject.transform.localPosition = new Vector3(0.035f, 0.02f, 0.12f);
                smokeParticles = smokeObject.AddComponent<ParticleSystem>();
                var main = smokeParticles.main;
                main.duration = 1.2f; main.loop = true; main.startLifetime = 1.1f;
                main.startSpeed = 0.12f; main.startSize = 0.035f;
                main.startColor = new Color(0.78f, 0.8f, 0.78f, 0.35f);
                var emission = smokeParticles.emission; emission.rateOverTime = 5f;
                var shape = smokeParticles.shape; shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 12f; shape.radius = 0.008f;
            }
            if (!smokeParticles.isPlaying) smokeParticles.Play();
        }

        private void StopSmokeVisual()
        {
            localSmokeVisual = false;
            if (cigaretteVisual != null) cigaretteVisual.SetActive(false);
            if (soldierAnimator != null && HasParameter(soldierAnimator, "Smoking"))
                soldierAnimator.SetBool("Smoking", false);
            if (smokeParticles != null && smokeParticles.isPlaying) smokeParticles.Stop();
        }

        private static bool HasParameter(Animator animator, string parameter)
        {
            foreach (AnimatorControllerParameter item in animator.parameters)
                if (item.name == parameter && item.type == AnimatorControllerParameterType.Bool) return true;
            return false;
        }

        private IEnumerator HideAfter(GameObject visual, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (visual != null) visual.SetActive(false);
        }

        private double ServerNow => NetworkManager.Singleton != null
            ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;

        private void ApplySprintBoost()
        {
            if (!IsServer || motor == null) return;
            motor.SetConsumableSpeedMultiplier(ServerNow < energyBoostUntil.Value ? EnergySpeedMultiplier : 1f);
        }

        private void OnGUI()
        {
            if (!IsSpawned || !IsOwner) return;
            float scale = Mathf.Clamp(Screen.width / 900f, 0.72f, 1.15f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float x = Screen.width / scale - 270f;
            float y = Screen.height / scale - 165f;
            GUI.Box(new Rect(x, y, 250f, 148f), "ПОБУТ / ВИТРАТНІ ПРЕДМЕТИ");
            GUI.Label(new Rect(x + 10f, y + 25f, 230f, 22f), "Цигарки: " + cigarettes.Value + (smoking.Value ? " • паління" : ""));
            if (GUI.Button(new Rect(x + 10f, y + 49f, 230f, 34f), "🚬 ЗАПАЛИТИ"))
                UseCigarette();
            GUI.Label(new Rect(x + 10f, y + 86f, 230f, 20f), "Енергетики: " + energyDrinks.Value +
                (HasEnergyBoost ? " • ПРИСКОРЕННЯ" : ""));
            if (GUI.Button(new Rect(x + 10f, y + 108f, 230f, 32f), "🥤 ВИПИТИ ЕНЕРГЕТИК"))
                UseEnergyDrink();
            GUI.matrix = old;
        }
    }
}