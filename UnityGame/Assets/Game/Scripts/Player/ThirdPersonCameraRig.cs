using System;
using System.Collections.Generic;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    public sealed class ThirdPersonCameraRig : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 shoulderOffset = new Vector3(0.55f, 1.55f, 0f);
        [SerializeField] private float distance = 4.2f;
        [SerializeField, Min(0.5f)] private float aimDistance = 2.15f;
        [SerializeField] private Vector3 aimShoulderOffset = new Vector3(0.28f, 1.5f, 0f);
        [SerializeField, Range(35f, 80f)] private float aimFieldOfView = 58f;
        [SerializeField, Range(0.03f, 0.5f)] private float sensitivity = 0.12f;
        [SerializeField] private float minPitch = -45f;
        [SerializeField] private float maxPitch = 68f;
        [SerializeField] private float followSharpness = 16f;
        [SerializeField] private float aimSharpness = 12f;
        [SerializeField] private LayerMask obstructionMask = ~0;
        private float yaw;
        private float pitch = 12f;
        private bool aiming;
        private Camera attachedCamera;
        private float defaultFieldOfView;
        private float currentDistance;
        private Vector3 currentShoulderOffset;
        private readonly RaycastHit[] obstructionHits = new RaycastHit[32];
        private static readonly Comparison<RaycastHit> hitDistanceComparison =
            (a, b) => a.distance.CompareTo(b.distance);

        private void Awake()
        {
            attachedCamera = GetComponent<Camera>();
            if (attachedCamera != null) defaultFieldOfView = attachedCamera.fieldOfView;
            currentDistance = distance;
            currentShoulderOffset = shoulderOffset;
        }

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

        public void SetAiming(bool value) => aiming = value;

        private void LateUpdate()
        {
            if (target == null) return;

            float targetDistance = aiming ? aimDistance : distance;
            Vector3 targetOffset = aiming ? aimShoulderOffset : shoulderOffset;
            currentDistance = Mathf.Lerp(currentDistance, targetDistance,
                1f - Mathf.Exp(-aimSharpness * Time.deltaTime));
            currentShoulderOffset = Vector3.Lerp(currentShoulderOffset, targetOffset,
                1f - Mathf.Exp(-aimSharpness * Time.deltaTime));
            if (attachedCamera != null)
            {
                float targetFov = aiming ? aimFieldOfView : defaultFieldOfView;
                attachedCamera.fieldOfView = Mathf.Lerp(attachedCamera.fieldOfView, targetFov,
                    1f - Mathf.Exp(-aimSharpness * Time.deltaTime));
            }

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = target.position + Vector3.up * currentShoulderOffset.y +
                target.right * currentShoulderOffset.x;
            Vector3 desired = pivot - rotation * Vector3.forward * currentDistance;
            Vector3 direction = desired - pivot;
            float castDistance = direction.magnitude;
            Vector3 castDirection = castDistance > 0.001f ? direction / castDistance : -transform.forward;
            int hitCount = Physics.SphereCastNonAlloc(pivot, 0.18f, castDirection,
                obstructionHits, castDistance, obstructionMask, QueryTriggerInteraction.Ignore);
            if (hitCount > 1)
                Array.Sort(obstructionHits, 0, hitCount, Comparer<RaycastHit>.Create(hitDistanceComparison));

            for (int i = 0; i < hitCount; i++)
            {
                Collider obstruction = obstructionHits[i].collider;
                if (obstruction == null || (target != null &&
                    (obstruction.transform == target || obstruction.transform.IsChildOf(target.root))))
                    continue;
                desired = pivot + castDirection * Mathf.Max(0.35f, obstructionHits[i].distance - 0.12f);
                break;
            }
            transform.position = Vector3.Lerp(transform.position, desired,
                1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            transform.rotation = rotation;
        }
    }
}
