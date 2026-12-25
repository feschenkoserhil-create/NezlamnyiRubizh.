using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Server-authoritative, fictional proximity mine for the multiplayer game.
    /// It has no real-world construction or deployment parameters: all values are
    /// abstract gameplay tuning. Only opposing-faction players can trigger it.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkProximityMine : NetworkBehaviour
    {
        [SerializeField, Min(0.5f)] private float triggerRadius = 3.2f;
        [SerializeField, Min(0.5f)] private float effectRadius = 4.5f;
        [SerializeField, Min(1f)] private float gameDamage = 100f;
        [SerializeField, Min(0f)] private float armingDelay = 2f;
        [SerializeField, Min(0.1f)] private float scanInterval = 0.15f;
        [SerializeField] private CombatFaction ownerFaction = CombatFaction.ZSU;
        [SerializeField] private Transform visualRoot;

        private readonly NetworkVariable<bool> armed = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> spent = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly Collider[] overlaps = new Collider[48];
        private float nextScan;
        private Coroutine armRoutine;

        public bool IsArmed => armed.Value;
        public bool IsSpent => spent.Value;

        public override void OnNetworkSpawn()
        {
            armed.OnValueChanged += OnArmedChanged;
            spent.OnValueChanged += OnSpentChanged;
            ApplyVisualState();
            if (IsServer) armRoutine = StartCoroutine(ArmAfterDelay());
        }

        public override void OnNetworkDespawn()
        {
            armed.OnValueChanged -= OnArmedChanged;
            spent.OnValueChanged -= OnSpentChanged;
            if (armRoutine != null) StopCoroutine(armRoutine);
        }

        private IEnumerator ArmAfterDelay()
        {
            yield return new WaitForSeconds(armingDelay);
            if (!IsSpawned || !IsServer || spent.Value) yield break;
            armed.Value = true;
            ApplyVisualState();
        }

        private void Update()
        {
            if (!IsServer || !armed.Value || spent.Value || Time.time < nextScan) return;
            nextScan = Time.time + scanInterval;
            int count = Physics.OverlapSphereNonAlloc(transform.position, triggerRadius,
                overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = overlaps[i];
                if (hit == null) continue;
                FactionIdentity identity = hit.GetComponentInParent<FactionIdentity>();
                if (identity == null || identity.Faction == ownerFaction) continue;
                CombatHealth health = identity.GetComponent<CombatHealth>();
                if (health == null || health.IsDead || health.IsSpawnProtected) continue;
                Detonate(identity.OwnerClientId);
                break;
            }
        }

        private void Detonate(ulong triggeringClientId)
        {
            if (!IsServer || spent.Value) return;
            spent.Value = true;
            armed.Value = false;
            int count = Physics.OverlapSphereNonAlloc(transform.position, effectRadius,
                overlaps, ~0, QueryTriggerInteraction.Ignore);
            var damagedPlayers = new HashSet<CombatHealth>();
            for (int i = 0; i < count; i++)
            {
                Collider hit = overlaps[i];
                if (hit == null) continue;
                FactionIdentity identity = hit.GetComponentInParent<FactionIdentity>();
                if (identity == null || identity.Faction == ownerFaction) continue;
                CombatHealth health = identity.GetComponent<CombatHealth>();
                if (health == null || health.IsDead || health.IsSpawnProtected ||
                    !damagedPlayers.Add(health)) continue;
                health.ApplyServerDamage(gameDamage, triggeringClientId);
            }
            PlayDetonationClientRpc();
            StartCoroutine(DespawnAfterEffect());
        }

        private IEnumerator DespawnAfterEffect()
        {
            yield return new WaitForSeconds(0.8f);
            if (IsServer && IsSpawned) NetworkObject.Despawn(true);
        }

        [ClientRpc]
        private void PlayDetonationClientRpc()
        {
            if (visualRoot != null) visualRoot.gameObject.SetActive(false);
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MINE_GAMEPLAY_EFFECT";
            flash.transform.position = transform.position + Vector3.up * 0.45f;
            flash.transform.localScale = Vector3.one * effectRadius * 0.65f;
            Collider collider = flash.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            Renderer renderer = flash.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader);
            Color glow = new Color(1f, 0.36f, 0.08f, 0.72f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", glow);
            if (material.HasProperty("_Color")) material.SetColor("_Color", glow);
            renderer.sharedMaterial = material;
            StartCoroutine(FadeGameplayEffect(flash, material));
        }

        private IEnumerator FadeGameplayEffect(GameObject effect, Material material)
        {
            float elapsed = 0f;
            Vector3 initial = effect.transform.localScale;
            while (elapsed < 0.45f && effect != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / 0.45f);
                effect.transform.localScale = initial * (1f + t * 0.8f);
                Color color = Color.Lerp(new Color(1f, 0.36f, 0.08f, 0.72f),
                    new Color(0.18f, 0.08f, 0.03f, 0f), t);
                if (material != null)
                {
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                }
                yield return null;
            }
            if (effect != null) Destroy(effect);
            if (material != null) Destroy(material);
        }

        private void OnArmedChanged(bool previous, bool current) => ApplyVisualState();
        private void OnSpentChanged(bool previous, bool current) => ApplyVisualState();

        private void ApplyVisualState()
        {
            if (visualRoot == null) return;
            Renderer[] renderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            Color color = spent.Value ? new Color(0.18f, 0.18f, 0.18f) :
                armed.Value ? new Color(0.85f, 0.22f, 0.12f) :
                new Color(0.72f, 0.58f, 0.22f);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            }
        }

#if UNITY_EDITOR
        public void Configure(CombatFaction faction, Transform visuals)
        {
            ownerFaction = faction;
            visualRoot = visuals;
        }
#endif
    }
}
