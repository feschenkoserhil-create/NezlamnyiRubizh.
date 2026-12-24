using System.Collections;
using UnityEngine;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.Combat
{
    public sealed class InfantryWeapon : MonoBehaviour
    {
        [Header("Weapon tuning")]
        [SerializeField] private float damage = 28f;
        [SerializeField] private float roundsPerMinute = 650f;
        [SerializeField] private float range = 450f;
        [SerializeField] private int magazineCapacity = 30;
        [SerializeField] private int reserveAmmo = 120;
        [SerializeField] private float reloadSeconds = 2.2f;
        [SerializeField] private bool automatic = true;
        [Header("References")]
        [SerializeField] private Transform muzzle;
        [SerializeField] private Camera aimCamera;
        [SerializeField] private ParticleSystem muzzleFlash;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip shotSound;
        [SerializeField] private AudioClip reloadSound;
        [SerializeField] private LayerMask hitMask = ~0;

        private int magazine;
        private float nextShot;
        private bool triggerHeld;
        private bool reloading;
        private FactionIdentity ownerFaction;

        public int Magazine => magazine;
        public int ReserveAmmo => reserveAmmo;
        public bool IsReloading => reloading;

        private void Awake()
        {
            magazine = magazineCapacity;
            ownerFaction = GetComponentInParent<FactionIdentity>();
            if (aimCamera == null) aimCamera = Camera.main;
        }

        private void Update()
        {
            if (triggerHeld && automatic) TryFire();
        }

        public void SetTrigger(bool held)
        {
            triggerHeld = held;
            if (held && !automatic) TryFire();
        }

        public void Reload()
        {
            if (!reloading && magazine < magazineCapacity && reserveAmmo > 0)
                StartCoroutine(ReloadRoutine());
        }

        public bool TryFire()
        {
            if (reloading || Time.time < nextShot || magazine <= 0) return false;
            nextShot = Time.time + 60f / Mathf.Max(1f, roundsPerMinute);
            magazine--;
            if (muzzleFlash != null) muzzleFlash.Play();
            if (audioSource != null && shotSound != null) audioSource.PlayOneShot(shotSound);

            if (aimCamera == null) return true;
            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, range, hitMask, QueryTriggerInteraction.Ignore))
            {
                CombatHealth target = hit.collider.GetComponentInParent<CombatHealth>();
                FactionIdentity targetFaction = hit.collider.GetComponentInParent<FactionIdentity>();
                if (target != null && (ownerFaction == null || targetFaction == null || !ownerFaction.IsFriendlyTo(targetFaction)))
                    target.ApplyLocalDamage(damage);
            }
            return true;
        }

        private IEnumerator ReloadRoutine()
        {
            reloading = true;
            triggerHeld = false;
            if (audioSource != null && reloadSound != null) audioSource.PlayOneShot(reloadSound);
            yield return new WaitForSeconds(reloadSeconds);
            int needed = magazineCapacity - magazine;
            int loaded = Mathf.Min(needed, reserveAmmo);
            magazine += loaded;
            reserveAmmo -= loaded;
            reloading = false;
        }
    }
}
