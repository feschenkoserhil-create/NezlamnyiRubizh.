using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.AI
{
    public enum TacticalNpcState : byte
    {
        Patrol = 0, Investigate = 1, Engage = 2, SeekCover = 3,
        Flank = 4, Regroup = 5, Retreat = 6, ReviveAlly = 7
    }

    /// <summary>
    /// Server-authoritative tactical decision layer for NPC soldiers.
    /// Requires a baked NavMesh and a NetworkTransform on the spawned NPC prefab.
    /// It deliberately does not fake weapon damage: firing remains owned by the
    /// server-authoritative weapon/combat system.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(NavMeshAgent))]
    public sealed class NetworkTacticalNpcBrain : NetworkBehaviour
    {
        [Header("Perception")]
        [SerializeField, Min(5f)] private float sightRange = 85f;
        [SerializeField, Range(30f, 180f)] private float fieldOfView = 125f;
        [SerializeField, Min(1f)] private float hearingRange = 145f;
        [SerializeField] private LayerMask lineOfSightMask = ~0;
        [Header("Tactics")]
        [SerializeField, Min(2f)] private float preferredEngagementDistance = 24f;
        [SerializeField, Min(1f)] private float coverSearchRadius = 18f;
        [SerializeField, Min(0.2f)] private float decisionInterval = 0.8f;
        [SerializeField, Min(1f)] private float regroupDistance = 32f;
        [SerializeField, Min(0f)] private float deadBodyLifetime = 8f;
        [SerializeField, Min(1f)] private float retreatHealthFraction = 0.22f;

        private readonly NetworkVariable<byte> replicatedState = new NetworkVariable<byte>(
            (byte)TacticalNpcState.Patrol, NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<Vector3> replicatedLookPoint = new NetworkVariable<Vector3>(
            Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> replicatedMoveSpeed = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private NavMeshAgent agent;
        private FactionIdentity faction;
        private CombatHealth health;
        private NetworkInfantryWeapon weapon;
        private Animator animator;
        private Transform target;
        private float nextDecision;
        private float lastThreatTime = -1000f;
        private Vector3 lastThreatPosition;
        private Vector3 squadAnchor;
        private float nextPatrol;
        // Reused physics query buffers avoid per-decision garbage on every server NPC.
        private readonly Collider[] perceptionBuffer = new Collider[128];
        private readonly Collider[] squadBuffer = new Collider[64];
        private readonly RaycastHit[] visibilityBuffer = new RaycastHit[64];

        public TacticalNpcState State => (TacticalNpcState)replicatedState.Value;
        public Vector3 LookPoint => replicatedLookPoint.Value;

        public override void OnNetworkSpawn()
        {
            agent = GetComponent<NavMeshAgent>();
            if (agent != null)
                agent.enabled = IsServer; // Navigation is simulated only by the authoritative server.
            faction = GetComponent<FactionIdentity>();
            health = GetComponent<CombatHealth>();
            if (IsServer && health != null) health.Died += HandleNpcDeath;
            weapon = GetComponentInChildren<NetworkInfantryWeapon>(true);
            animator = GetComponentInChildren<Animator>(true);
            replicatedMoveSpeed.OnValueChanged += OnReplicatedMoveSpeedChanged;
            ApplyLocomotion(replicatedMoveSpeed.Value);
            agent.updateRotation = true;
            agent.updatePosition = true;
            agent.stoppingDistance = 1.6f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.avoidancePriority = Random.Range(35, 65);
            if (IsServer)
            {
                if (!activeServerBrains.Contains(this)) activeServerBrains.Add(this);
                squadAnchor = transform.position;
                nextPatrol = Time.time + Random.Range(1f, 4f);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer) activeServerBrains.Remove(this);
            replicatedMoveSpeed.OnValueChanged -= OnReplicatedMoveSpeedChanged;
            if (health != null) health.Died -= HandleNpcDeath;
        }

        private void HandleNpcDeath()
        {
            if (!IsServer || !IsSpawned) return;
            StartCoroutine(DespawnAfterDeath());
        }

        private IEnumerator DespawnAfterDeath()
        {
            if (deadBodyLifetime > 0f)
                yield return new WaitForSeconds(deadBodyLifetime);
            if (!IsServer || !IsSpawned) yield break;
            NetworkObject networkObject = GetComponent<NetworkObject>();
            if (networkObject != null && networkObject.IsSpawned)
                networkObject.Despawn(true);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
                if (health != null && health.IsDead) { agent.isStopped = true; return; }
                if (Time.time >= nextDecision)
                {
                    nextDecision = Time.time + decisionInterval;
                    Think();
                }
                // Server-owned patrols must reload through the same authoritative
                // magazine/reserve coroutine as players. Without this, each bot
                // permanently stopped fighting after its first magazine.
                if (weapon != null && weapon.Magazine <= 0 &&
                    weapon.ReserveAmmo > 0 && !weapon.IsReloading)
                    weapon.ServerRequestReload();

                UpdateMovement();
                if (animator != null && agent != null)
                {
                    float normalizedSpeed = Mathf.Clamp01(agent.velocity.magnitude / 3.25f) * 1.5f;
                    if (Mathf.Abs(replicatedMoveSpeed.Value - normalizedSpeed) > 0.06f)
                        replicatedMoveSpeed.Value = normalizedSpeed;
                }
            }
            else
            {
                // NetworkTransform owns remote position and rotation. Clients only
                // consume replicated locomotion speed; local steering would fight
                // the authoritative transform stream and cause visible jitter.
                ApplyLocomotion(replicatedMoveSpeed.Value);
            }
        }

        private void Think()
        {
            target = FindBestVisibleEnemy();
            if (target != null)
            {
                lastThreatPosition = target.position;
                lastThreatTime = Time.time;
                replicatedLookPoint.Value = target.position;
                if (HealthFraction() <= retreatHealthFraction)
                {
                    SetState(TacticalNpcState.Retreat);
                    MoveTo(FindCoverPosition(target.position, true));
                }
                else if (Vector3.Distance(transform.position, target.position) < preferredEngagementDistance * 0.72f)
                {
                    SetState(TacticalNpcState.SeekCover);
                    MoveTo(FindCoverPosition(target.position, false));
                }
                else if (Random.value < 0.28f)
                {
                    SetState(TacticalNpcState.Flank);
                    MoveTo(FindFlankPosition(target.position));
                }
                else
                {
                    SetState(TacticalNpcState.Engage);
                    Vector3 offset = (transform.position - target.position).normalized * preferredEngagementDistance;
                    MoveTo(target.position + offset);
                }
                return;
            }

            if (Time.time - lastThreatTime < 12f)
            {
                SetState(TacticalNpcState.Investigate);
                MoveTo(lastThreatPosition);
                return;
            }

            Transform leader = FindNearbyFriendlyLeader();
            if (leader != null && Vector3.Distance(transform.position, leader.position) > regroupDistance)
            {
                SetState(TacticalNpcState.Regroup);
                MoveTo(leader.position + Random.insideUnitSphere * 4f);
                return;
            }

            if (Time.time >= nextPatrol || !agent.hasPath || agent.remainingDistance < 2.5f)
            {
                SetState(TacticalNpcState.Patrol);
                Vector2 roam = Random.insideUnitCircle * 24f;
                MoveTo(squadAnchor + new Vector3(roam.x, 0f, roam.y));
                nextPatrol = Time.time + Random.Range(7f, 15f);
            }
        }

        private Transform FindBestVisibleEnemy()
        {
            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, sightRange,
                perceptionBuffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Transform best = null;
            float bestScore = float.MaxValue;
            Vector3 eye = transform.position + Vector3.up * 1.55f;
            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                Collider hit = perceptionBuffer[hitIndex];
                if (hit == null || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                FactionIdentity otherFaction = hit.GetComponentInParent<FactionIdentity>();
                if (otherFaction == null || faction == null || otherFaction.Faction == faction.Faction) continue;
                CombatHealth otherHealth = hit.GetComponentInParent<CombatHealth>();
                if (otherHealth != null && otherHealth.IsDead) continue;
                Transform candidate = otherFaction.transform;
                Vector3 aim = candidate.position + Vector3.up * 1.2f;
                Vector3 delta = aim - eye;
                float distance = delta.magnitude;
                if (distance > sightRange || Vector3.Angle(transform.forward, delta) > fieldOfView * 0.5f) continue;
                // The ray starts inside the NPC's own capsule/gear. A single-hit
                // Raycast can therefore report the shooter's own collider and make
                // every enemy appear hidden. Inspect all contacts, ignore this NPC's
                // hierarchy, then let the nearest remaining collider decide LOS.
                int visibilityCount = Physics.RaycastNonAlloc(eye, delta.normalized,
                    visibilityBuffer, distance, lineOfSightMask, QueryTriggerInteraction.Ignore);
                float nearestBlocker = float.MaxValue;
                Transform nearestTransform = null;
                for (int visibilityIndex = 0; visibilityIndex < visibilityCount; visibilityIndex++)
                {
                    RaycastHit visibilityHit = visibilityBuffer[visibilityIndex];
                    if (visibilityHit.collider == null ||
                        visibilityHit.collider.transform == transform ||
                        visibilityHit.collider.transform.IsChildOf(transform))
                        continue;
                    if (visibilityHit.distance >= nearestBlocker) continue;
                    nearestBlocker = visibilityHit.distance;
                    nearestTransform = visibilityHit.collider.transform;
                }
                if (nearestTransform != null &&
                    nearestTransform != candidate &&
                    !nearestTransform.IsChildOf(candidate)) continue;
                float score = distance + (otherHealth != null && otherHealth.IsDead ? 1000f : 0f);
                if (score < bestScore) { bestScore = score; best = candidate; }
            }
            return best;
        }

        private Vector3 FindCoverPosition(Vector3 threat, bool urgent)
        {
            Vector3 best = transform.position - (threat - transform.position).normalized * coverSearchRadius;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < 18; i++)
            {
                float angle = i * 137.5f * Mathf.Deg2Rad;
                float radius = coverSearchRadius * (0.35f + 0.65f * ((i % 6) / 5f));
                Vector3 candidate = transform.position + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit nav, 5f, NavMesh.AllAreas)) continue;
                Vector3 chest = nav.position + Vector3.up * 1.2f;
                bool blockedFromThreat = Physics.Linecast(threat + Vector3.up, chest, lineOfSightMask, QueryTriggerInteraction.Ignore);
                float distanceFromThreat = Vector3.Distance(nav.position, threat);
                float score = (blockedFromThreat ? 30f : -20f) - Mathf.Abs(distanceFromThreat - (urgent ? 30f : 18f));
                if (score > bestScore) { bestScore = score; best = nav.position; }
            }
            return best;
        }

        private Vector3 FindFlankPosition(Vector3 enemy)
        {
            Vector3 toEnemy = (enemy - transform.position).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toEnemy) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 candidate = enemy - toEnemy * 10f + side * Random.Range(14f, 23f);
            return NavMesh.SamplePosition(candidate, out NavMeshHit hit, 12f, NavMesh.AllAreas)
                ? hit.position : FindCoverPosition(enemy, false);
        }

        private Transform FindNearbyFriendlyLeader()
        {
            int nearbyCount = Physics.OverlapSphereNonAlloc(transform.position, regroupDistance,
                squadBuffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Transform best = null;
            float bestDistance = float.MaxValue;
            for (int nearbyIndex = 0; nearbyIndex < nearbyCount; nearbyIndex++)
            {
                Collider hit = squadBuffer[nearbyIndex];
                if (hit == null) continue;
                FactionIdentity other = hit.GetComponentInParent<FactionIdentity>();
                if (other == null || faction == null || other.Faction != faction.Faction || other.transform == transform) continue;
                float distance = (other.transform.position - transform.position).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = other.transform; }
            }
            return best;
        }

        private float HealthFraction()
        {
            if (health == null) return 1f;
            return health.MaxHealth > 0f ? Mathf.Clamp01(health.CurrentHealth / health.MaxHealth) : 1f;
        }

        private void MoveTo(Vector3 destination)
        {
            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
        }

        private void UpdateMovement()
        {
            if (target != null)
            {
                replicatedLookPoint.Value = target.position;
                Vector3 direction = target.position - transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.2f)
                    transform.rotation = Quaternion.Slerp(transform.rotation,
                        Quaternion.LookRotation(direction), Time.deltaTime * 4f);

                // NPCs fire only on the server through the same network weapon
                // pipeline as players: real magazine state, cadence, raycasts,
                // friendly-fire checks, damage and replicated shot presentation.
                if (IsServer && weapon != null &&
                    State == TacticalNpcState.Engage &&
                    direction.sqrMagnitude <= sightRange * sightRange)
                {
                    Vector3 aimPoint = target.position + Vector3.up * 1.2f +
                        Random.insideUnitSphere * 0.22f;
                    weapon.ServerFireAt(aimPoint);
                }
            }
        }

        private void OnReplicatedMoveSpeedChanged(float previous, float current)
        {
            ApplyLocomotion(current);
        }

        private void ApplyLocomotion(float speed)
        {
            if (animator == null || !animator.isActiveAndEnabled) return;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.name == "MoveSpeed" &&
                    parameter.type == AnimatorControllerParameterType.Float)
                {
                    animator.SetFloat("MoveSpeed", speed, 0.12f, Time.deltaTime);
                    return;
                }
            }
        }

        private void SetState(TacticalNpcState value)
        {
            if (replicatedState.Value != (byte)value) replicatedState.Value = (byte)value;
        }

        private static float nextGlobalNoiseBroadcast;
        private static readonly List<NetworkTacticalNpcBrain> activeServerBrains =
            new List<NetworkTacticalNpcBrain>(64);

        public static IReadOnlyList<NetworkTacticalNpcBrain> ActiveServerBrains => activeServerBrains;

        /// <summary>Server broadcasts gunfire to nearby patrols so they investigate the source.</summary>
        public static void BroadcastNoise(Vector3 position, float loudness)
        {
            if (Time.time < nextGlobalNoiseBroadcast) return;
            nextGlobalNoiseBroadcast = Time.time + 0.18f;
            // Reuse the server's spawn registry instead of allocating a scene-wide
            // FindObjectsByType array for every burst of gunfire.
            for (int i = activeServerBrains.Count - 1; i >= 0; i--)
            {
                NetworkTacticalNpcBrain listener = activeServerBrains[i];
                if (listener == null || !listener.IsSpawned)
                {
                    activeServerBrains.RemoveAt(i);
                    continue;
                }
                listener.ReportNoise(position, loudness);
            }
        }

        /// <summary>Called by server-side sound events to make nearby NPCs investigate.</summary>
        public void ReportNoise(Vector3 position, float loudness)
        {
            if (!IsServer || loudness <= 0f || Vector3.Distance(transform.position, position) > hearingRange * loudness) return;
            lastThreatPosition = position;
            lastThreatTime = Time.time;
            if (target == null) SetState(TacticalNpcState.Investigate);
        }
    }
}
