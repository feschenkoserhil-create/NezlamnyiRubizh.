using System.Collections;
using UnityEngine;
using System.Collections.Generic;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Client-side pooled 3D cartridge ejection attached to the rendered weapon.
    /// It is presentation-only; damage and ammunition remain server-authoritative.
    /// </summary>
    public sealed class WeaponCasingEjector : MonoBehaviour
    {
        [SerializeField, Range(2, 16)] private int poolSize = 8;
        [SerializeField, Min(0.5f)] private float casingLifetime = 3.2f;
        [SerializeField, Min(0.01f)] private float ejectionImpulse = 0.9f;
        [SerializeField, Min(5f)] private float maxEffectDistance = 55f;
        private Rigidbody[] bodies;
        private Collider[] colliders;
        private Transform[] casings;
        private int nextIndex;
        private int[] generations;
        private Transform authoredEjectionPort;
        private static Material brassMaterial;
        private static Mesh casingMesh;

        private void Awake()
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                string nodeName = child.name.Replace("_", "").Replace("-", "")
                    .Replace(" ", "").ToLowerInvariant();
                if (nodeName == "shelleject" || nodeName == "ejectionport" ||
                    nodeName == "shellport")
                {
                    authoredEjectionPort = child;
                    break;
                }
            }
            EnsurePool();
        }


        private void OnDisable()
        {
            // Coroutines stop when this component is disabled or its soldier is despawned.
            // Reclaim detached casings here so pooled rigidbodies cannot remain as
            // orphaned physics objects after a player leaves the session.
            if (bodies == null || casings == null) return;
            for (int i = 0; i < bodies.Length; i++)
            {
                Rigidbody body = bodies[i];
                Transform shell = casings[i];
                if (body == null || shell == null) continue;
                generations[i]++;
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                if (colliders != null && colliders[i] != null)
                    colliders[i].enabled = false;
                shell.SetParent(transform, false);
                shell.localPosition = Vector3.zero;
                shell.localRotation = Quaternion.identity;
                shell.gameObject.SetActive(false);
            }
        }

        private void EnsurePool()
        {
            if (bodies != null) return;
            bodies = new Rigidbody[poolSize];
            colliders = new Collider[poolSize];
            casings = new Transform[poolSize];
            generations = new int[poolSize];
            if (brassMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                brassMaterial = new Material(shader)
                {
                    name = "Shared_Cartridge_Brass",
                    color = new Color(0.62f, 0.39f, 0.12f),
                    enableInstancing = true
                };
                if (brassMaterial.HasProperty("_Metallic")) brassMaterial.SetFloat("_Metallic", 0.78f);
                if (brassMaterial.HasProperty("_Smoothness")) brassMaterial.SetFloat("_Smoothness", 0.68f);
            }

            for (int i = 0; i < poolSize; i++)
            {
                GameObject shell = new GameObject("POOLED_BRASS_CASING_" + i);
                shell.transform.SetParent(transform, false);
                MeshFilter filter = shell.AddComponent<MeshFilter>();
                filter.sharedMesh = GetCasingMesh();
                MeshRenderer renderer = shell.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = brassMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                CapsuleCollider collider = shell.AddComponent<CapsuleCollider>();
                collider.direction = 1;
                collider.radius = 0.0042f;
                collider.height = 0.019f;
                collider.enabled = false;
                Rigidbody body = shell.AddComponent<Rigidbody>();
                body.mass = 0.008f;
                body.drag = 0.12f;
                body.angularDrag = 0.08f;
                body.useGravity = true;
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                bodies[i] = body;
                colliders[i] = collider;
                casings[i] = shell.transform;
                shell.SetActive(false);
            }
        }

        private static Mesh GetCasingMesh()
        {
            if (casingMesh != null) return casingMesh;

            // A small lathed 9x19-style case silhouette: extractor rim, tapered
            // body, shoulder, neck and a recessed mouth instead of a solid cylinder.
            const int segments = 16;
            float[,] profile =
            {
                { 0.00435f, -0.0095f },
                { 0.00475f, -0.0091f },
                { 0.00475f, -0.0082f },
                { 0.00435f, -0.0078f },
                { 0.00425f,  0.0048f },
                { 0.00375f,  0.0067f },
                { 0.00285f,  0.0078f },
                { 0.00275f,  0.0092f },
                { 0.00225f,  0.0092f },
                { 0.00225f,  0.0060f },
                { 0.0002f,  -0.0068f }
            };

            List<Vector3> vertices = new List<Vector3>(profile.GetLength(0) * segments);
            List<int> triangles = new List<int>((profile.GetLength(0) - 1) * segments * 6);
            for (int ring = 0; ring < profile.GetLength(0); ring++)
            {
                float radius = profile[ring, 0];
                float y = profile[ring, 1];
                for (int side = 0; side < segments; side++)
                {
                    float angle = side * Mathf.PI * 2f / segments;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radius, y,
                        Mathf.Sin(angle) * radius));
                }
            }

            for (int ring = 0; ring < profile.GetLength(0) - 1; ring++)
            {
                int current = ring * segments;
                int next = (ring + 1) * segments;
                for (int side = 0; side < segments; side++)
                {
                    int a = current + side;
                    int b = current + (side + 1) % segments;
                    int c = next + side;
                    int d = next + (side + 1) % segments;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            }

            casingMesh = new Mesh { name = "Procedural_9x19_Brass_Casing" };
            casingMesh.SetVertices(vertices);
            casingMesh.SetTriangles(triangles, 0);
            casingMesh.RecalculateNormals();
            casingMesh.RecalculateBounds();
            return casingMesh;
        }

        public void Eject()
        {
            if (!isActiveAndEnabled) return;

            // Shells are local visual effects only. Avoid simulating distant shots,
            // and never create physics effects on a headless/dedicated server.
            Camera viewCamera = Camera.main;
            if (viewCamera == null) return;
            float maxDistanceSqr = maxEffectDistance * maxEffectDistance;
            if ((viewCamera.transform.position - transform.position).sqrMagnitude > maxDistanceSqr)
                return;

            EnsurePool();
            int index = nextIndex++ % bodies.Length;
            Rigidbody body = bodies[index];
            Transform shell = casings[index];
            if (body == null || shell == null) return;

            int generation = ++generations[index];
            shell.SetParent(null, true);
            Vector3 port = authoredEjectionPort != null
                ? authoredEjectionPort.position
                : transform.TransformPoint(new Vector3(0.055f, 0.035f, 0.015f));
            shell.position = port;
            shell.rotation = transform.rotation * Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            shell.gameObject.SetActive(true);
            body.isKinematic = false;
            colliders[index].enabled = true;
            Vector3 direction = transform.right * Random.Range(0.7f, 1f) +
                transform.up * Random.Range(0.35f, 0.75f) -
                transform.forward * Random.Range(0.05f, 0.22f);
            body.AddForce(direction.normalized * ejectionImpulse, ForceMode.Impulse);
            body.AddTorque(Random.insideUnitSphere * 0.035f, ForceMode.Impulse);
            StartCoroutine(ReturnToPool(index, generation));
        }

        private IEnumerator ReturnToPool(int index, int generation)
        {
            Transform shell = casings[index];
            Rigidbody body = bodies[index];
            yield return new WaitForSeconds(casingLifetime);
            if (shell == null || body == null || generations[index] != generation) yield break;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            colliders[index].enabled = false;
            shell.SetParent(transform, false);
            shell.localPosition = Vector3.zero;
            shell.localRotation = Quaternion.identity;
            shell.gameObject.SetActive(false);
        }
    }
}