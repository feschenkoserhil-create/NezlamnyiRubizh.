using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.AI
{
    public enum CivilianNpcState : byte
    {
        Idle = 0,
        WalkingRoutine = 1,
        Fleeing = 2,
        Sheltering = 3
    }

    /// <summary>
    /// Server-authoritative ambient civilian behaviour.
    /// Attach to a networked civilian prefab with NetworkTransform and NavMeshAgent.
    /// Civilians wander locally, avoid armed faction actors and seek a safer NavMesh point.
    /// This component does not create or spawn prefabs; the world population system owns that.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(NavMeshAgent))]
    public sealed class NetworkCivilianNpcBrain : NetworkBehaviour
    {
        [Header("Routine")]
        [SerializeField, Min(2f)] private float routineRadius = 28f;
        [SerializeField, Min(1f)] private float routineIntervalMin = 5f;
        [SerializeField, Min(1f)] private float routineIntervalMax = 12f;
        [SerializeField, Min(0.5f)] private float decisionInterval = 0.65f;
        [Header("Threat response")]
        [SerializeField, Min(5f)] private float threatDetectionRadius = 38f;
        [SerializeField, Min(1f)] private float fleeDistance = 32f;
        [SerializeField, Min(1f)] private float shelterSearchRadius = 22f;
        [SerializeField] private LayerMask lineOfSightMask = ~0;
        [Header("Presentation")]
        [SerializeField] private Animator animator;

        private readonly NetworkVariable<byte> replicatedState = new NetworkVariable<byte>(
            (byte)CivilianNpcState.Idle, NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> replicatedMoveSpeed = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NavMeshAgent agent;
        private Vector3 homePosition;
        private float nextDecision;
        private float nextRoutine;
        private float lastThreatSeen = -1000f;
        private Vector3 lastThreatPosition;

        public CivilianNpcState State => (CivilianNpcState)replicatedState.Value;

        public override void OnNetworkSpawn()
        {
            agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (IsServer)
            {
                homePosition = transform.position;
                agent.enabled = true;
                agent.speed = Random.Range(1.15f, 1.55f);
                agent.acceleration = 8f;
                agent.angularSpeed = 420f;
                agent.stoppingDistance = 0.7f;
                agent.autoBraking = true;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
                agent.avoidancePriority = Random.Range(20, 80);
                nextRoutine = Time.time + Random.Range(1f, 4f);
            }
            else if (agent != null)
            {
                // Only the server simulates navigation; NetworkTransform replicates motion.
                agent.enabled = false;
            }
            replicatedMoveSpeed.OnValueChanged += OnMoveSpeedChanged;
            ApplyAnimation(replicatedMoveSpeed.Value);
        }

        public override void OnNetworkDespawn()
        {
            replicatedMoveSpeed.OnValueChanged -= OnMoveSpeedChanged;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
                if (Time.time >= nextDecision)
                {
                    nextDecision = Time.time + decisionInterval;
                    Think();
                }
                float speed = agent.velocity.magnitude;
                if (Mathf.Abs(replicatedMoveSpeed.Value - speed) > 0.08f)
                    replicatedMoveSpeed.Value = speed;
            }
        }

        private void Think()
        {
            Transform threat = FindNearbyThreat();
            if (threat != null)
            {
                lastThreatPosition = threat.position;
                lastThreatSeen = Time.time;
                SetState(CivilianNpcState.Fleeing);
                Vector3 away = (transform.position - threat.position).normalized;
                Vector3 candidate = transform.position + away * fleeDistance +
                    new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
                if (NavMesh.SamplePosition(candidate, out NavMeshHit fleePoint,
                    shelterSearchRadius, NavMesh.AllAreas))
                    agent.SetDestination(fleePoint.position);
                return;
            }

            if (Time.time - lastThreatSeen < 8f)
            {
                SetState(CivilianNpcState.Sheltering);
                Vector3 away = (transform.position - lastThreatPosition).normalized;
                Vector3 shelter = transform.position + away * shelterSearchRadius;
                if (NavMesh.SamplePosition(shelter, out NavMeshHit safePoint,
                    shelterSearchRadius, NavMesh.AllAreas) &&
                    (!agent.hasPath || agent.remainingDistance < 1.5f))
                    agent.SetDestination(safePoint.position);
                return;
            }

            if (!agent.pathPending && (!agent.hasPath || agent.remainingDistance < 1.2f) &&
                Time.time >= nextRoutine)
            {
                Vector2 offset = Random.insideUnitCircle * routineRadius;
                Vector3 destination = homePosition + new Vector3(offset.x, 0f, offset.y);
                if (NavMesh.SamplePosition(destination, out NavMeshHit routinePoint,
                    routineRadius, NavMesh.AllAreas))
                {
                    agent.SetDestination(routinePoint.position);
                    SetState(CivilianNpcState.WalkingRoutine);
                }
                else
                {
                    SetState(CivilianNpcState.Idle);
                }
                nextRoutine = Time.time + Random.Range(routineIntervalMin, routineIntervalMax);
            }
            else if (!agent.hasPath || agent.remainingDistance < 1.2f)
            {
                SetState(CivilianNpcState.Idle);
            }
        }

        private Transform FindNearbyThreat()
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, threatDetectionRadius);
            Transform best = null;
            float bestDistance = float.MaxValue;
            Vector3 eye = transform.position + Vector3.up * 1.45f;
            foreach (Collider hit in hits)
            {
                if (hit == null || hit.transform == transform || hit.transform.IsChildOf(transform))
                    continue;
                FactionIdentity identity = hit.GetComponentInParent<FactionIdentity>();
                if (identity == null) continue;
                CombatHealth health = hit.GetComponentInParent<CombatHealth>();
                if (health != null && health.IsDead) continue;
                Vector3 targetPoint = identity.transform.position + Vector3.up * 1.2f;
                Vector3 delta = targetPoint - eye;
                float distance = delta.magnitude;
                if (distance >= bestDistance) continue;
                if (Physics.Raycast(eye, delta.normalized, out RaycastHit obstruction,
                    distance, lineOfSightMask, QueryTriggerInteraction.Ignore) &&
                    !obstruction.transform.IsChildOf(identity.transform) &&
                    obstruction.transform != identity.transform)
                    continue;
                best = identity.transform;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>Server-side sound stimulus; louder events can be heard farther away.</summary>
        public void ReportNoise(Vector3 position, float loudness)
        {
            if (!IsServer || loudness <= 0f ||
                Vector3.Distance(transform.position, position) > threatDetectionRadius * loudness)
                return;
            lastThreatPosition = position;
            lastThreatSeen = Time.time;
            SetState(CivilianNpcState.Sheltering);
        }

        private void SetState(CivilianNpcState state)
        {
            if (replicatedState.Value != (byte)state)
                replicatedState.Value = (byte)state;
        }

        private void OnMoveSpeedChanged(float previous, float current) => ApplyAnimation(current);

        private void ApplyAnimation(float speed)
        {
            if (animator == null) return;
            if (animator.isActiveAndEnabled)
            {
                if (HasParameter(animator, "MoveSpeed"))
                    animator.SetFloat("MoveSpeed", speed, 0.12f, Time.deltaTime);
                else if (HasParameter(animator, "Speed"))
                    animator.SetFloat("Speed", speed, 0.12f, Time.deltaTime);
            }
        }

        private static bool HasParameter(Animator target, string parameter)
        {
            foreach (AnimatorControllerParameter item in target.parameters)
                if (item.name == parameter && item.type == AnimatorControllerParameterType.Float)
                    return true;
            return false;
        }
    }
}
