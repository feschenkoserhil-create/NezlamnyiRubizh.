using UnityEngine;
using Unity.Netcode;
using UnityEngine.AI;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Plays recorded CC0 sand/stone footfalls for locally rendered network soldiers.
    /// Movement and stance are read from the same server-replicated animation state
    /// used by the soldier Animator, so nearby clients hear consistent footfalls.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class SoldierFootstepAudio : MonoBehaviour
    {
        private static AudioClip[] sandTakes;
        private static AudioClip[] stoneTakes;
        private AudioSource source;
        private NetworkSoldierVisuals visuals;
        private CombatHealth health;
        private NavMeshAgent navAgent;
        private CharacterController characterController;
        private Animator animator;
        private Vector3 previousPosition;
        private float nextStepAt;
        private bool leftFoot;

        private void Awake()
        {
            visuals = GetComponent<NetworkSoldierVisuals>();
            health = GetComponent<CombatHealth>();
            navAgent = GetComponent<NavMeshAgent>();
            characterController = GetComponent<CharacterController>();
            animator = GetComponentInChildren<Animator>(true);
            previousPosition = transform.position;
            source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 1f;
            source.spatialize = true;
            source.dopplerLevel = 0.05f;
            source.spread = 20f;
            source.minDistance = 1.5f;
            source.maxDistance = 34f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.priority = 96;
            source.volume = 0.68f;
        }

        private void Update()
        {
            if (source == null || visuals == null ||
                NetworkManager.Singleton == null || !NetworkManager.Singleton.IsClient)
                return;
            if (health != null && health.IsDead)
            {
                nextStepAt = Time.time + 0.1f;
                return;
            }

            float movement;
            bool grounded;
            SoldierStance stance;
            if (visuals != null)
            {
                movement = visuals.ReplicatedMoveSpeed;
                grounded = visuals.ReplicatedGrounded;
                stance = visuals.ReplicatedStance;
            }
            else
            {
                // Server-driven NPCs do not use the player visual synchronizer.
                // Estimate their replicated transform speed on each rendering client.
                float delta = Vector3.Distance(transform.position, previousPosition);
                movement = Mathf.Clamp(delta / Mathf.Max(Time.deltaTime, 0.001f) / 3f, 0f, 1.5f);
                previousPosition = transform.position;
                grounded = characterController != null
                    ? characterController.isGrounded
                    : Physics.Raycast(transform.position + Vector3.up * 0.25f,
                        Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore);
                stance = animator != null
                    ? (SoldierStance)Mathf.Clamp(animator.GetInteger("Stance"), 0, 3)
                    : SoldierStance.Standing;
            }
            if (!grounded || movement < 0.18f)
            {
                nextStepAt = Time.time + 0.04f;
                return;
            }
            if (Time.time < nextStepAt) return;

            PlayFootstep();
            float interval = stance == SoldierStance.Prone ? 0.92f :
                stance == SoldierStance.Kneeling ? 0.76f :
                stance == SoldierStance.Crouching ? 0.68f :
                movement > 1.2f ? 0.36f : 0.54f;
            nextStepAt = Time.time + interval * Random.Range(0.92f, 1.08f);
        }

        private void PlayFootstep()
        {
            if (sandTakes == null)
                sandTakes = Resources.LoadAll<AudioClip>("CombatAudio/Footsteps/Sand");
            if (stoneTakes == null)
                stoneTakes = Resources.LoadAll<AudioClip>("CombatAudio/Footsteps/Stone");

            bool stoneSurface = false;
            Vector3 origin = transform.position + Vector3.up * 1.1f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 2.4f,
                ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && hit.collider.transform != transform &&
                    !hit.collider.transform.IsChildOf(transform))
                {
                    string surface = hit.collider.name.ToLowerInvariant();
                    if (hit.collider.sharedMaterial != null)
                        surface += " " + hit.collider.sharedMaterial.name.ToLowerInvariant();
                    stoneSurface = surface.Contains("road") || surface.Contains("asphalt") ||
                        surface.Contains("concrete") || surface.Contains("stone") ||
                        surface.Contains("pavement") || surface.Contains("tile");
                }
            }

            AudioClip[] takes = stoneSurface ? stoneTakes : sandTakes;
            if (takes == null || takes.Length == 0) return;
            AudioClip clip = takes[Random.Range(0, takes.Length)];
            if (clip == null) return;
            source.pitch = Random.Range(0.96f, 1.04f);
            source.PlayOneShot(clip, leftFoot ? 0.95f : 0.88f);
            leftFoot = !leftFoot;
        }
    }
}
