using System.Collections.Generic;
using UnityEngine;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Lightweight local weapon-part presentation for imported GLB models.
    /// Moves authored bolt/charging-handle, pump/fore-end, slide and magazine
    /// nodes without adding per-shot rigidbodies or network objects.
    /// Damage and ammunition remain exclusively server-authoritative.
    /// </summary>
    public sealed class WeaponMechanismAnimator : MonoBehaviour
    {
        private sealed class Part
        {
            public Transform Transform;
            public Vector3 RestPosition;
            public Quaternion RestRotation;
        }

        [SerializeField, Min(0.005f)] private float rifleBoltTravel = 0.035f;
        [SerializeField, Min(0.005f)] private float shotgunPumpTravel = 0.075f;
        [SerializeField, Min(0.005f)] private float pistolSlideTravel = 0.025f;
        [SerializeField, Min(0.05f)] private float shotCycleSeconds = 0.11f;
        [SerializeField, Min(0.1f)] private float reloadCycleSeconds = 0.62f;

        private readonly List<Part> boltParts = new List<Part>(2);
        private readonly List<Part> pumpParts = new List<Part>(2);
        private readonly List<Part> slideParts = new List<Part>(2);
        private readonly List<Part> magazineParts = new List<Part>(2);
        private InfantryWeaponClass weaponClass;
        private float shotPhase = -1f;
        private float reloadPhase = -1f;

        private void Awake()
        {
            foreach (Transform node in GetComponentsInChildren<Transform>(true))
            {
                if (node == transform) continue;
                string name = Normalize(node.name);
                if (ContainsAny(name, "bolt", "charginghandle", "charginghandle"))
                    AddPart(boltParts, node);
                if (ContainsAny(name, "pump", "foreend", "forend"))
                    AddPart(pumpParts, node);
                if (ContainsAny(name, "slide"))
                    AddPart(slideParts, node);
                if (ContainsAny(name, "magazine", "mag"))
                    AddPart(magazineParts, node);
            }
        }

        public void Configure(InfantryWeaponClass selected)
        {
            weaponClass = selected;
        }

        public void PlayShot()
        {
            shotPhase = 0f;
        }

        public void PlayReload()
        {
            reloadPhase = 0f;
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (shotPhase >= 0f)
            {
                shotPhase += delta / shotCycleSeconds;
                float pulse = shotPhase < 0.5f
                    ? Mathf.SmoothStep(0f, 1f, shotPhase * 2f)
                    : 1f - Mathf.SmoothStep(0f, 1f, (shotPhase - 0.5f) * 2f);
                if (weaponClass == InfantryWeaponClass.Shotgun)
                    ApplyTravel(pumpParts, -shotgunPumpTravel * pulse, Vector3.forward);
                else if (weaponClass == InfantryWeaponClass.MakarovPM)
                    ApplyTravel(slideParts, -pistolSlideTravel * pulse, Vector3.forward);
                else
                    ApplyTravel(boltParts, -rifleBoltTravel * pulse, Vector3.forward);
                if (shotPhase >= 1f)
                {
                    shotPhase = -1f;
                    ResetParts(boltParts);
                    ResetParts(pumpParts);
                    ResetParts(slideParts);
                }
            }

            if (reloadPhase >= 0f)
            {
                reloadPhase += delta / reloadCycleSeconds;
                float pulse = reloadPhase < 0.42f
                    ? Mathf.SmoothStep(0f, 1f, reloadPhase / 0.42f)
                    : 1f - Mathf.SmoothStep(0f, 1f, (reloadPhase - 0.42f) / 0.58f);
                ApplyTravel(magazineParts, -0.075f * pulse, Vector3.up);
                if (reloadPhase >= 1f)
                {
                    reloadPhase = -1f;
                    ResetParts(magazineParts);
                }
            }
        }

        private static void AddPart(List<Part> parts, Transform node)
        {
            for (int i = 0; i < parts.Count; i++)
                if (parts[i].Transform == node) return;
            parts.Add(new Part
            {
                Transform = node,
                RestPosition = node.localPosition,
                RestRotation = node.localRotation
            });
        }

        private static void ApplyTravel(List<Part> parts, float distance, Vector3 localAxis)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.Transform == null) continue;
                part.Transform.localPosition = part.RestPosition + localAxis * distance;
            }
        }

        private static void ResetParts(List<Part> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.Transform == null) continue;
                part.Transform.localPosition = part.RestPosition;
                part.Transform.localRotation = part.RestRotation;
            }
        }

        private static string Normalize(string value)
        {
            return value.Replace("_", "").Replace("-", "").Replace(" ", "").ToLowerInvariant();
        }

        private static bool ContainsAny(string value, params string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
                if (value.Contains(tokens[i])) return true;
            return false;
        }

        private void OnDisable()
        {
            ResetParts(boltParts);
            ResetParts(pumpParts);
            ResetParts(slideParts);
            ResetParts(magazineParts);
            shotPhase = -1f;
            reloadPhase = -1f;
        }
    }
}