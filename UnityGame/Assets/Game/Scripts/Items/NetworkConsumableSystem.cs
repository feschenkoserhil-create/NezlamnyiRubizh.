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
        private const int StartingCigarettes = 5;
        private const int StartingEnergyDrinks = 3;
        private const int MaximumConsumables = 30;
        private const float SmokeDuration = 12f;
        private const float EnergyBoostDuration = 18f;
        private const float EnergySpeedMultiplier = 1.22f;

        private readonly NetworkVariable<int> cigarettes = new NetworkVariable<int>(StartingCigarettes,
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
        private ThirdPersonMotor motor;
        private Animator soldierAnimator;
        private Transform hand;
        private GameObject cigaretteVisual;
        private GameObject drinkVisual;
        private ParticleSystem smokeParticles;
        private Coroutine smokeRoutine;
        private double nextCigaretteAt;
        private double nextEnergyAt;
        private bool localSmokeVisual;

        public int Cigarettes => cigarettes.Value;
        public int EnergyDrinks => energyDrinks.Value;

        public bool AddCigarettesServer(int amount)
        {
            if (!IsServer || amount <= 0 || cigarettes.Value >= MaximumConsumables) return false;
            int next = Mathf.Min(MaximumConsumables, cigarettes.Value + amount);
            if (next == cigarettes.Value) return false;
            cigarettes.Value = next;
            return true;
        }

        public bool AddEnergyDrinksServer(int amount)
        {
            if (!IsServer || amount <= 0 || energyDrinks.Value >= MaximumConsumables) return false;
            int next = Mathf.Min(MaximumConsumables, energyDrinks.Value + amount);
            if (next == energyDrinks.Value) return false;
            energyDrinks.Value = next;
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
            if (IsServer) { cigarettes.Value = StartingCigarettes; energyDrinks.Value = StartingEnergyDrinks; }
            ResolveVisuals();
            if (IsServer) ApplySprintBoost();
        }

        public override void OnNetworkDespawn()
        {
            smoking.OnValueChanged -= OnSmokingChanged;
            if (smokeRoutine != null) StopCoroutine(smokeRoutine);
            if (cigaretteVisual != null) Destroy(cigaretteVisual);
            if (drinkVisual != null) Destroy(drinkVisual);
            if (smokeParticles != null) Destroy(smokeParticles.gameObject);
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
            energyBoostUntil.Value = ServerNow + EnergyBoostDuration;
            ApplySprintBoost();
            PlayDrinkVisualRpc();
        }

        [Rpc(SendTo.Everyone)]
        private void PlayDrinkVisualRpc()
        {
            if (drinkVisual == null) ResolveVisuals();
            if (drinkVisual == null) return;
            drinkVisual.SetActive(true);
            StartCoroutine(HideAfter(drinkVisual, 2.4f));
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
                cigaretteVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cigaretteVisual.name = "CIGARETTE_VISUAL";
                cigaretteVisual.transform.SetParent(hand, false);
                cigaretteVisual.transform.localPosition = new Vector3(0.035f, 0.015f, 0.07f);
                cigaretteVisual.transform.localRotation = Quaternion.Euler(90f, 0f, 18f);
                cigaretteVisual.transform.localScale = new Vector3(0.006f, 0.045f, 0.006f);
                RemoveCollider(cigaretteVisual);
                cigaretteVisual.SetActive(false);
            }
            if (drinkVisual == null)
            {
                drinkVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                drinkVisual.name = "ENERGY_DRINK_CAN_VISUAL";
                drinkVisual.transform.SetParent(hand, false);
                drinkVisual.transform.localPosition = new Vector3(0.035f, 0.015f, 0.075f);
                drinkVisual.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
                drinkVisual.transform.localScale = new Vector3(0.035f, 0.055f, 0.035f);
                Renderer renderer = drinkVisual.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Material can = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                    can.color = new Color(0.08f, 0.48f, 0.82f);
                    renderer.material = can;
                }
                RemoveCollider(drinkVisual);
                drinkVisual.SetActive(false);
            }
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