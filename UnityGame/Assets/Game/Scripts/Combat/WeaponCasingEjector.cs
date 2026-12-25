using System.Collections;
using UnityEngine;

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
        private static Material brassMaterial;

        private void Awake()
        {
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
                GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shell.name = "POOLED_BRASS_CASING_" + i;
                shell.transform.SetParent(transform, false);
                shell.transform.localScale = new Vector3(0.009f, 0.018f, 0.009f);
                Renderer renderer = shell.GetComponent<Renderer>();
                renderer.sharedMaterial = brassMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                Collider collider = shell.GetComponent<Collider>();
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
            Vector3 port = transform.TransformPoint(new Vector3(0.055f, 0.035f, 0.015f));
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