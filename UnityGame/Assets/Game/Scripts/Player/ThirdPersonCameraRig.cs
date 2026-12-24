using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    public sealed class ThirdPersonCameraRig : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 shoulderOffset = new Vector3(0.55f, 1.55f, 0f);
        [SerializeField] private float distance = 4.2f;
        [SerializeField] private float sensitivity = 2.2f;
        [SerializeField] private float minPitch = -28f;
        [SerializeField] private float maxPitch = 68f;
        [SerializeField] private float followSharpness = 16f;
        [SerializeField] private LayerMask obstructionMask = ~0;
        private float yaw;
        private float pitch = 12f;

        public void SetTarget(Transform value)
        {
            target = value;
            if (target != null) yaw = target.eulerAngles.y;
        }

        public void AddLookInput(Vector2 delta)
        {
            yaw += delta.x * sensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
        }

        private void LateUpdate()
        {
            if (target == null) return;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = target.position + Vector3.up * shoulderOffset.y + target.right * shoulderOffset.x;
            Vector3 desired = pivot - rotation * Vector3.forward * distance;
            Vector3 direction = desired - pivot;
            if (Physics.SphereCast(pivot, 0.18f, direction.normalized, out RaycastHit hit,
                    direction.magnitude, obstructionMask, QueryTriggerInteraction.Ignore))
                desired = pivot + direction.normalized * Mathf.Max(0.35f, hit.distance - 0.12f);
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            transform.rotation = rotation;
        }
    }
}
