using System.Collections.Generic;
using UnityEngine;

namespace NezlamnyiRubizh.World
{
    /// <summary>
    /// Local presentation of footprints and wheel ruts on muddy terrain.
    /// Every client derives marks from replicated player/vehicle movement; no
    /// network object is spawned for cosmetic ground detail.
    /// </summary>
    public sealed class GroundImprintTrail : MonoBehaviour
    {
        [Header("Footprints")]
        [SerializeField] private float footstepSpacing = 0.56f;
        [SerializeField] private float footprintWidth = 0.17f;
        [SerializeField] private float footprintLength = 0.31f;
        [Header("Wheel tracks")]
        [SerializeField] private float wheelTrackSpacing = 0.72f;
        [SerializeField] private float wheelTrackWidth = 0.22f;
        [Header("Mud detection")]
        [SerializeField] private float rayHeight = 1.4f;
        [SerializeField] private float rayDistance = 3.2f;
        [SerializeField] private float minimumMudNoise = 0.53f;
        [Header("Visual lifetime")]
        [SerializeField, Range(8, 60)] private int localTrailBudget = 28;
        [SerializeField] private float markLifetime = 48f;

        private CharacterController character;
        private WheelCollider[] wheels;
        private Vector3 lastFootPosition;
        private Vector3[] lastWheelPositions;
        private bool hasFootPosition;
        private bool[] hasWheelPosition;
        private int footSide;
        private static readonly List<Mark> Marks = new List<Mark>(512);
        private static Material mudMaterial;
        private static Mesh footprintMesh;
        private static Mesh rutMesh;
        private static readonly MaterialPropertyBlock Properties = new MaterialPropertyBlock();
        private static int lastPoolUpdateFrame = -1;
        private static int globalBudget = 420;

        private sealed class Mark
        {
            public GameObject Object;
            public MeshRenderer Renderer;
            public float Born;
            public float Lifetime;
            public bool Active;
            public int OwnerId;
        }

        private void Awake()
        {
            character = GetComponent<CharacterController>();
            wheels = GetComponentsInChildren<WheelCollider>(true);
            if (wheels == null) wheels = new WheelCollider[0];
            lastWheelPositions = new Vector3[wheels.Length];
            hasWheelPosition = new bool[wheels.Length];
        }

        private void OnEnable()
        {
            if (character != null) lastFootPosition = transform.position;
            hasFootPosition = false;
        }

        private void OnDisable()
        {
            hasFootPosition = false;
            if (hasWheelPosition != null)
                for (int i = 0; i < hasWheelPosition.Length; i++) hasWheelPosition[i] = false;
        }

        private void Update()
        {
            UpdateSharedPool();
            if (character != null) UpdateFootprints();
            if (wheels != null && wheels.Length > 0) UpdateWheelTracks();
        }

        private void UpdateFootprints()
        {
            if (!character.isGrounded || character.velocity.sqrMagnitude < 0.35f)
            {
                hasFootPosition = false;
                return;
            }

            Vector3 position = transform.position;
            if (!hasFootPosition)
            {
                lastFootPosition = position;
                hasFootPosition = true;
                return;
            }

            Vector3 forward = position - lastFootPosition;
            forward.y = 0f;
            float moved = forward.magnitude;
            if (moved < footstepSpacing || forward.sqrMagnitude < 0.001f) return;
            forward.Normalize();

            // Emit every crossed step interval, not just one decal per rendered frame.
            // This keeps sprinting footprints evenly spaced on fast Android devices.
            Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 stepPosition = lastFootPosition;
            float remaining = moved;
            while (remaining >= footstepSpacing)
            {
                stepPosition += forward * footstepSpacing;
                Vector3 foot = stepPosition + side * (footSide == 0 ? -0.105f : 0.105f);
                footSide ^= 1;
                if (TryGetMud(foot + Vector3.up * rayHeight, out RaycastHit hit))
                {
                    Quaternion rotation = Quaternion.LookRotation(forward, hit.normal);
                    rotation *= Quaternion.Euler(0f, footSide == 0 ? -5f : 5f, 0f);
                    Stamp(hit.point + hit.normal * 0.012f, rotation, footprintWidth,
                        footprintLength, false, markLifetime, GetInstanceID(), localTrailBudget);
                }
                remaining -= footstepSpacing;
            }

            lastFootPosition = position;
        }

        private void UpdateWheelTracks()
        {
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel == null) continue;
                wheel.GetWorldPose(out Vector3 wheelPosition, out Quaternion wheelRotation);
                if (!hasWheelPosition[i])
                {
                    lastWheelPositions[i] = wheelPosition;
                    hasWheelPosition[i] = true;
                    continue;
                }

                Vector3 delta = wheelPosition - lastWheelPositions[i];
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance < wheelTrackSpacing) continue;

                Vector3 direction = delta / distance;
                int samples = Mathf.Min(8, Mathf.FloorToInt(distance / wheelTrackSpacing));
                for (int sample = 1; sample <= samples; sample++)
                {
                    float travelled = sample * wheelTrackSpacing;
                    Vector3 samplePosition = lastWheelPositions[i] + direction * travelled;
                    if (!TryGetMud(samplePosition + Vector3.up * rayHeight, out RaycastHit hit))
                        continue;

                    Quaternion rotation = Quaternion.LookRotation(direction, hit.normal);
                    Stamp(hit.point + hit.normal * 0.009f, rotation,
                        wheelTrackWidth, wheelTrackSpacing * 1.12f, true, markLifetime,
                        GetInstanceID(), localTrailBudget);
                }
                lastWheelPositions[i] = wheelPosition;
            }
        }

        private bool TryGetMud(Vector3 origin, out RaycastHit hit)
        {
            if (!Physics.Raycast(origin, Vector3.down, out hit, rayDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            TacticalWorldGenerator terrain = hit.collider.GetComponent<TacticalWorldGenerator>();
            if (terrain == null) terrain = hit.collider.GetComponentInParent<TacticalWorldGenerator>();
            if (terrain == null) return false;

            // Wet lowland pockets are deterministic and shared across clients.
            // The same terrain seed and world coordinates always produce the same mud.
            float elevation = terrain.SampleHeight(hit.point.x, hit.point.z);
            if (elevation > 10.5f) return false;
            float wetness = Mathf.PerlinNoise(
                (hit.point.x + terrain.seed * 0.017f) * 0.00135f + 19.7f,
                (hit.point.z - terrain.seed * 0.011f) * 0.00135f - 8.3f);
            return wetness >= minimumMudNoise;
        }

        private static void Stamp(Vector3 position, Quaternion rotation, float width,
            float length, bool rut, float lifetime, int ownerId, int ownerBudget)
        {
            Mark mark = AcquireMark(ownerId, ownerBudget);
            if (mark == null) return;
            mark.Object.transform.SetPositionAndRotation(position, rotation);
            mark.Object.transform.localScale = new Vector3(width, 1f, length);
            mark.Object.GetComponent<MeshFilter>().sharedMesh = rut ? GetRutMesh() : GetFootprintMesh();
            mark.OwnerId = ownerId;
            mark.Born = Time.time;
            mark.Lifetime = Mathf.Max(2f, lifetime);
            mark.Active = true;
            mark.Object.SetActive(true);
            ApplyAlpha(mark, 0.72f);
        }

        private static Mark AcquireMark(int ownerId, int ownerBudget)
        {
            int ownedActive = 0;
            Mark oldestOwned = null;
            for (int i = 0; i < Marks.Count; i++)
            {
                Mark candidate = Marks[i];
                if (!candidate.Active) continue;
                if (candidate.OwnerId != ownerId) continue;
                ownedActive++;
                if (oldestOwned == null || candidate.Born < oldestOwned.Born)
                    oldestOwned = candidate;
            }

            // Each soldier/vehicle gets a predictable cosmetic budget so one
            // busy area cannot consume every client's footprint pool.
            if (ownedActive >= Mathf.Max(8, ownerBudget) && oldestOwned != null)
            {
                oldestOwned.Active = false;
                oldestOwned.Object.SetActive(false);
                return oldestOwned;
            }

            for (int i = 0; i < Marks.Count; i++)
                if (!Marks[i].Active) return Marks[i];

            if (Marks.Count >= globalBudget)
            {
                Mark oldest = Marks[0];
                for (int i = 1; i < Marks.Count; i++)
                    if (Marks[i].Born < oldest.Born) oldest = Marks[i];
                oldest.Active = false;
                oldest.Object.SetActive(false);
                return oldest;
            }

            EnsureMaterial();
            var go = new GameObject("LOCAL_MUD_IMPRINT");
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mudMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            var created = new Mark { Object = go, Renderer = renderer };
            Marks.Add(created);
            return created;
        }

        private static void UpdateSharedPool()
        {
            if (lastPoolUpdateFrame == Time.frameCount) return;
            lastPoolUpdateFrame = Time.frameCount;
            for (int i = 0; i < Marks.Count; i++)
            {
                Mark mark = Marks[i];
                if (!mark.Active) continue;
                float age = Time.time - mark.Born;
                if (age >= mark.Lifetime)
                {
                    mark.Active = false;
                    mark.Object.SetActive(false);
                    continue;
                }
                float fade = 1f - Mathf.Clamp01(age / mark.Lifetime);
                ApplyAlpha(mark, 0.72f * fade * fade);
            }
        }

        private static void ApplyAlpha(Mark mark, float alpha)
        {
            if (mark.Renderer == null) return;
            EnsureMaterial();
            Properties.Clear();
            Properties.SetColor("_BaseColor", new Color(0.19f, 0.145f, 0.095f, alpha));
            Properties.SetColor("_Color", new Color(0.19f, 0.145f, 0.095f, alpha));
            mark.Renderer.SetPropertyBlock(Properties);
        }

        private static void EnsureMaterial()
        {
            if (mudMaterial != null) return;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            mudMaterial = new Material(shader) { name = "Mud_Imprint_Transparent", renderQueue = 3000 };
            if (mudMaterial.HasProperty("_Surface")) mudMaterial.SetFloat("_Surface", 1f);
            if (mudMaterial.HasProperty("_Blend")) mudMaterial.SetFloat("_Blend", 0f);
            if (mudMaterial.HasProperty("_ZWrite")) mudMaterial.SetFloat("_ZWrite", 0f);
            mudMaterial.SetOverrideTag("RenderType", "Transparent");
            mudMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mudMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mudMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mudMaterial.SetInt("_ZWrite", 0);
        }

        private static Mesh GetFootprintMesh()
        {
            if (footprintMesh != null) return footprintMesh;
            // A tapered boot sole silhouette rather than a plain rectangular stamp.
            footprintMesh = new Mesh { name = "Mud_Footprint_Boot_Sole" };
            footprintMesh.vertices = new[] {
                new Vector3(-0.30f, 0f, -0.50f),
                new Vector3( 0.30f, 0f, -0.50f),
                new Vector3( 0.34f, 0f, -0.22f),
                new Vector3( 0.25f, 0f,  0.18f),
                new Vector3( 0.42f, 0f,  0.42f),
                new Vector3( 0.28f, 0f,  0.50f),
                new Vector3(-0.28f, 0f,  0.50f),
                new Vector3(-0.42f, 0f,  0.42f),
                new Vector3(-0.25f, 0f,  0.18f),
                new Vector3(-0.34f, 0f, -0.22f),
                Vector3.zero
            };
            footprintMesh.uv = new[] {
                new Vector2(0.2f,0f), new Vector2(0.8f,0f), new Vector2(0.84f,0.28f),
                new Vector2(0.75f,0.68f), new Vector2(0.92f,0.9f), new Vector2(0.78f,1f),
                new Vector2(0.22f,1f), new Vector2(0.08f,0.9f), new Vector2(0.25f,0.68f),
                new Vector2(0.16f,0.28f), new Vector2(0.5f,0.5f)
            };
            var triangles = new int[30];
            for (int i = 0; i < 10; i++)
            {
                triangles[i * 3] = 10;
                triangles[i * 3 + 1] = i;
                triangles[i * 3 + 2] = (i + 1) % 10;
            }
            footprintMesh.triangles = triangles;
            footprintMesh.RecalculateNormals();
            footprintMesh.RecalculateBounds();
            return footprintMesh;
        }

        private static Mesh GetRutMesh()
        {
            if (rutMesh != null) return rutMesh;
            rutMesh = CreateQuad("Mud_Wheel_Rut", 0.5f, 0.5f);
            return rutMesh;
        }

        private static Mesh CreateQuad(string name, float x, float z)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] {
                new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z),
                new Vector3(x, 0f, -z), new Vector3(x, 0f, z)
            };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one };
            mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
