using System;
using System.Collections.Generic;
using UnityEngine;
using NezlamnyiRubizh.Combat;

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
        private bool firstPerson;
        private float recoilPitch;
        private float recoilYaw;
        private NetworkSoldierVisuals localVisuals;
        private NetworkInfantryWeapon localWeapon;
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
            if (target != null) { yaw = target.eulerAngles.y; localVisuals = target.GetComponent<NetworkSoldierVisuals>(); localWeapon = target.GetComponent<NetworkInfantryWeapon>(); }
        }

        public void AddLookInput(Vector2 delta)
        {
            yaw += delta.x * sensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
        }

        public void SetAiming(bool value) => aiming = value;

        public void AddWeaponRecoil(InfantryWeaponClass weaponClass)
        {
            float kick = weaponClass == InfantryWeaponClass.Marksman ? 1.65f :
                weaponClass == InfantryWeaponClass.Shotgun ? 2.1f :
                weaponClass == InfantryWeaponClass.MakarovPM ? 0.55f : 0.85f;
            recoilPitch = Mathf.Min(5f, recoilPitch + kick);
            recoilYaw = Mathf.Clamp(recoilYaw + UnityEngine.Random.Range(-0.32f, 0.32f), -1.2f, 1.2f);
        }
        public bool IsFirstPerson => firstPerson;
        public void ToggleViewMode() => SetFirstPerson(!firstPerson);
        public void SetFirstPerson(bool value)
        {
            firstPerson = value;
            if (localVisuals == null && target != null) localVisuals = target.GetComponent<NetworkSoldierVisuals>();
            if (localVisuals != null) localVisuals.SetFirstPersonView(firstPerson);
            currentDistance = firstPerson ? 0f : distance;
        }

        private void OnGUI()
        {
            if (!isActiveAndEnabled || !firstPerson || !aiming || localWeapon == null)
                return;
            InfantryWeaponClass weaponClass = localWeapon.SelectedWeapon;
            if (weaponClass != InfantryWeaponClass.Marksman &&
                weaponClass != InfantryWeaponClass.AssaultRifle) return;

            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;
            Color previous = GUI.color;
            Texture2D pixel = Texture2D.whiteTexture;
            if (weaponClass == InfantryWeaponClass.AssaultRifle)
            {
                GUI.color = new Color(0.92f, 0.18f, 0.10f, 0.95f);
                GUI.DrawTexture(new Rect(centerX - 2f, centerY - 2f, 4f, 4f), pixel);
                GUI.color = previous;
                return;
            }
            GUI.color = new Color(0.045f, 0.055f, 0.045f, 0.92f);
            GUI.DrawTexture(new Rect(centerX - 1f, centerY - 76f, 2f, 58f), pixel);
            GUI.DrawTexture(new Rect(centerX - 1f, centerY + 18f, 2f, 58f), pixel);
            GUI.DrawTexture(new Rect(centerX - 76f, centerY - 1f, 58f, 2f), pixel);
            GUI.DrawTexture(new Rect(centerX + 18f, centerY - 1f, 58f, 2f), pixel);
            GUI.DrawTexture(new Rect(centerX - 3f, centerY - 3f, 6f, 6f), pixel);
            for (int tick = 1; tick <= 3; tick++)
            {
                float offset = tick * 17f;
                GUI.DrawTexture(new Rect(centerX - 5f, centerY - 76f + offset, 10f, 1f), pixel);
                GUI.DrawTexture(new Rect(centerX - 5f, centerY + 76f - offset, 10f, 1f), pixel);
                GUI.DrawTexture(new Rect(centerX - 76f + offset, centerY - 5f, 1f, 10f), pixel);
                GUI.DrawTexture(new Rect(centerX + 76f - offset, centerY - 5f, 1f, 10f), pixel);
            }
            GUI.color = previous;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            float targetDistance = firstPerson ? 0f : (aiming ? aimDistance : distance);
            Vector3 targetOffset = firstPerson ? Vector3.up * 1.62f : (aiming ? aimShoulderOffset : shoulderOffset);
            currentDistance = Mathf.Lerp(currentDistance, targetDistance,
                1f - Mathf.Exp(-aimSharpness * Time.deltaTime));
            currentShoulderOffset = Vector3.Lerp(currentShoulderOffset, targetOffset,
                1f - Mathf.Exp(-aimSharpness * Time.deltaTime));
            if (attachedCamera != null)
            {
                float targetFov = defaultFieldOfView;
                if (aiming)
                {
                    targetFov = aimFieldOfView;
                    if (localWeapon != null)
                    {
                        switch (localWeapon.SelectedWeapon)
                        {
                            case InfantryWeaponClass.Marksman: targetFov = 22f; break;
                            case InfantryWeaponClass.AssaultRifle: targetFov = 42f; break;
                            case InfantryWeaponClass.Shotgun: targetFov = 50f; break;
                            case InfantryWeaponClass.MakarovPM: targetFov = 48f; break;
                        }
                    }
                }
                attachedCamera.fieldOfView = Mathf.Lerp(attachedCamera.fieldOfView, targetFov,
                    1f - Mathf.Exp(-aimSharpness * Time.deltaTime));
            }

            recoilPitch = Mathf.Lerp(recoilPitch, 0f, 1f - Mathf.Exp(-8f * Time.deltaTime));
            recoilYaw = Mathf.Lerp(recoilYaw, 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));
            Quaternion rotation = Quaternion.Euler(
                Mathf.Clamp(pitch - recoilPitch, minPitch, maxPitch), yaw + recoilYaw, 0f);
            Vector3 pivot = target.position + Vector3.up * currentShoulderOffset.y +
                (firstPerson ? target.forward * 0.06f : target.right * currentShoulderOffset.x);
            Vector3 desired = firstPerson ? pivot : pivot - rotation * Vector3.forward * currentDistance;
            Vector3 direction = desired - pivot;
            float castDistance = direction.magnitude;
            Vector3 castDirection = castDistance > 0.001f ? direction / castDistance : -transform.forward;
            int hitCount = firstPerson ? 0 : Physics.SphereCastNonAlloc(pivot, 0.18f, castDirection,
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
