using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.AI;
using NezlamnyiRubizh.Vehicles;

namespace NezlamnyiRubizh.Combat
{
    public enum InfantryWeaponClass : byte { AssaultRifle = 0, Marksman = 1, Shotgun = 2, MakarovPM = 3 }

    /// <summary>
    /// Server-authoritative infantry loadout, firing cadence, ammo, reload and damage.
    /// The three weapon profiles are game-balance values, not real-world specifications.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkInfantryWeapon : NetworkBehaviour
    {
        [Header("Assault rifle profile")]
        [SerializeField, Min(1f)] private float rifleDamage = 28f;
        [SerializeField, Min(1f)] private float rifleRoundsPerMinute = 650f;
        [SerializeField, Min(1f)] private float rifleRange = 450f;
        [SerializeField, Min(1)] private int rifleMagazine = 30;
        [SerializeField, Min(0)] private int rifleReserve = 120;
        [SerializeField, Min(0.1f)] private float rifleReloadSeconds = 2.2f;
        [Header("Marksman profile")]
        [SerializeField, Min(1f)] private float marksmanDamage = 62f;
        [SerializeField, Min(1f)] private float marksmanRoundsPerMinute = 220f;
        [SerializeField, Min(1f)] private float marksmanRange = 800f;
        [SerializeField, Min(1)] private int marksmanMagazine = 10;
        [SerializeField, Min(0)] private int marksmanReserve = 50;
        [SerializeField, Min(0.1f)] private float marksmanReloadSeconds = 2.8f;
        [Header("Shotgun profile")]
        [SerializeField, Min(1f)] private float shotgunPelletDamage = 11f;
        [SerializeField, Min(1f)] private float shotgunRoundsPerMinute = 90f;
        [SerializeField, Min(1f)] private float shotgunRange = 115f;
        [SerializeField, Min(1)] private int shotgunMagazine = 8;
        [SerializeField, Min(0)] private int shotgunReserve = 48;
        [SerializeField, Min(0.1f)] private float shotgunReloadSeconds = 3f;
        [SerializeField, Min(1)] private int shotgunPellets = 8;
        [SerializeField, Range(0.005f, 0.15f)] private float shotgunSpread = 0.065f;
        [Header("Makarov PM profile")]
        [SerializeField, Min(1f)] private float pistolDamage = 22f;
        [SerializeField, Min(1f)] private float pistolRoundsPerMinute = 300f;
        [SerializeField, Min(1f)] private float pistolRange = 90f;
        [SerializeField, Min(1)] private int pistolMagazine = 8;
        [SerializeField, Min(0)] private int pistolReserve = 40;
        [SerializeField, Min(0.1f)] private float pistolReloadSeconds = 1.7f;
        [Header("Server raycast")]
        [SerializeField] private Transform serverMuzzle;
        [SerializeField] private LayerMask hitMask = ~0;

        private readonly NetworkVariable<int> magazine = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> reserve = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> reloading = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> selectedClass = new NetworkVariable<byte>(
            (byte)InfantryWeaponClass.AssaultRifle,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // Each weapon keeps its own server-authoritative ammunition. Switching loadout
        // must not silently refill a weapon or duplicate reserve ammunition.
        private readonly NetworkVariable<int> rifleMagazineState = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> rifleReserveState = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> marksmanMagazineState = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> marksmanReserveState = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> shotgunMagazineState = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> shotgunReserveState = new NetworkVariable<int>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> pistolMagazineState = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> pistolReserveState = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        [Header("Shot presentation")]
        [SerializeField, Min(0.01f)] private float tracerDuration = 0.075f;
        [SerializeField, Min(0.001f)] private float tracerWidth = 0.012f;
        [SerializeField] private Color tracerColor = new Color(1f, 0.78f, 0.35f, 0.9f);
        private sealed class ActiveTracer
        {
            public LineRenderer Renderer;
            public float ExpiresAt;
        }

        private readonly System.Collections.Generic.List<LineRenderer> tracerPool =
            new System.Collections.Generic.List<LineRenderer>(8);
        private readonly System.Collections.Generic.List<ActiveTracer> activeTracers =
            new System.Collections.Generic.List<ActiveTracer>(8);
        private Material tracerMaterial;
        private Coroutine tracerCleanupRoutine;

        private readonly RaycastHit[] serverHitBuffer = new RaycastHit[32];
        private float nextAllowedShot;
        // Rate-limit every incoming fire RPC, including malformed/forged requests,
        // before doing vector validation and physics-related work.
        private float nextAcceptedFireRequestAt;
        private float nextClientRequestAt;
        private Coroutine reloadRoutine;
        private FactionIdentity faction;
        private CombatHealth ownerHealth;

        public int Magazine => magazine.Value;
        public int ReserveAmmo => reserve.Value;
        public bool IsReloading => reloading.Value;
        public InfantryWeaponClass SelectedWeapon => (InfantryWeaponClass)selectedClass.Value;
        public event Action<InfantryWeaponClass> WeaponClassChanged;

        /// <summary>
        /// Replaces the editor-generated fallback muzzle with the muzzle socket
        /// derived from the currently equipped imported weapon model. Only the
        /// authoritative server uses this transform for hit resolution.
        /// </summary>
        public void SetServerMuzzle(Transform muzzle)
        {
            if (IsServer && muzzle != null)
                serverMuzzle = muzzle;
        }

        public override void OnNetworkSpawn()
        {
            faction = GetComponentInParent<FactionIdentity>();
            ownerHealth = GetComponentInParent<CombatHealth>();
            selectedClass.OnValueChanged += OnSelectedClassChanged;
            if (ownerHealth != null) ownerHealth.Died += OnOwnerDied;
            if (IsServer)
            {
                selectedClass.Value = (byte)InfantryWeaponClass.AssaultRifle;
                rifleMagazineState.Value = GetMagazineCapacity(InfantryWeaponClass.AssaultRifle);
                rifleReserveState.Value = GetStartingReserve(InfantryWeaponClass.AssaultRifle);
                marksmanMagazineState.Value = GetMagazineCapacity(InfantryWeaponClass.Marksman);
                marksmanReserveState.Value = GetStartingReserve(InfantryWeaponClass.Marksman);
                shotgunMagazineState.Value = GetMagazineCapacity(InfantryWeaponClass.Shotgun);
                shotgunReserveState.Value = GetStartingReserve(InfantryWeaponClass.Shotgun);
                pistolMagazineState.Value = GetMagazineCapacity(InfantryWeaponClass.MakarovPM);
                pistolReserveState.Value = GetStartingReserve(InfantryWeaponClass.MakarovPM);
                LoadAmmoForClass(InfantryWeaponClass.AssaultRifle);
            }
        }

        public override void OnNetworkDespawn()
        {
            selectedClass.OnValueChanged -= OnSelectedClassChanged;
            if (ownerHealth != null) ownerHealth.Died -= OnOwnerDied;
            if (reloadRoutine != null)
            {
                StopCoroutine(reloadRoutine);
                reloadRoutine = null;
            }
            if (IsServer) reloading.Value = false;
            if (tracerCleanupRoutine != null)
            {
                StopCoroutine(tracerCleanupRoutine);
                tracerCleanupRoutine = null;
            }
            activeTracers.Clear();
            foreach (LineRenderer tracer in tracerPool)
                if (tracer != null) Destroy(tracer.gameObject);
            tracerPool.Clear();
            if (tracerMaterial != null) Destroy(tracerMaterial);
            tracerMaterial = null;
        }

        private void OnOwnerDied()
        {
            if (!IsServer) return;
            // Stop the reload immediately when health reaches zero. The coroutine's
            // post-wait guard remains as a second line of defence against stale state.
            if (reloadRoutine != null)
            {
                StopCoroutine(reloadRoutine);
                reloadRoutine = null;
            }
            reloading.Value = false;
        }

        private void OnSelectedClassChanged(byte previous, byte current)
        {
            WeaponClassChanged?.Invoke((InfantryWeaponClass)current);
        }

        public void RequestWeaponClass(InfantryWeaponClass weaponClass)
        {
            if (!IsSpawned || !IsOwner || (byte)weaponClass > (byte)InfantryWeaponClass.MakarovPM) return;
            WeaponClassRequestRpc((byte)weaponClass);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void WeaponClassRequestRpc(byte requestedClass, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId ||
                requestedClass > (byte)InfantryWeaponClass.MakarovPM ||
                (ownerHealth != null && ownerHealth.IsDead)) return;
            InfantryWeaponClass weaponClass = (InfantryWeaponClass)requestedClass;
            if (selectedClass.Value == requestedClass) return;
            if (reloadRoutine != null)
            {
                StopCoroutine(reloadRoutine);
                reloadRoutine = null;
            }
            SaveAmmoForClass(SelectedWeapon);
            selectedClass.Value = requestedClass;
            LoadAmmoForClass(weaponClass);
            reloading.Value = false;
            nextAllowedShot = 0f;
        }

        public void RequestFire()
        {
            if (!IsSpawned || !IsOwner || Time.time < nextClientRequestAt) return;
            nextClientRequestAt = Time.time + 60f / GetRoundsPerMinute(SelectedWeapon);
            Transform aim = Camera.main != null ? Camera.main.transform : transform;
            FireRequestRpc(aim.forward);
        }

        public void RequestReload()
        {
            if (!IsSpawned || !IsOwner) return;
            ReloadRequestRpc();
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void FireRequestRpc(Vector3 requestedDirection, RpcParams rpcParams = default)
        {
            if (!IsServer ||
                rpcParams.Receive.SenderClientId != OwnerClientId ||
                (ownerHealth != null && ownerHealth.IsDead)) return;

            InfantryWeaponClass weaponClass = SelectedWeapon;
            float interval = 60f / GetRoundsPerMinute(weaponClass);
            // Do not let invalid aim vectors bypass the request cadence and flood
            // the server with repeated validation work.
            if (Time.time < nextAcceptedFireRequestAt) return;
            nextAcceptedFireRequestAt = Time.time + interval;
            if (reloading.Value || magazine.Value <= 0 || Time.time < nextAllowedShot) return;
            if (!IsFinite(requestedDirection) || requestedDirection.sqrMagnitude < 0.5f ||
                requestedDirection.sqrMagnitude > 1.5f) return;

            ThirdPersonMotor stanceMotor = GetComponentInParent<ThirdPersonMotor>();
            // Validate the complete 3D aim vector against the latest server-accepted
            // camera yaw AND pitch. Checking yaw alone allowed forged shots straight
            // above/below the crosshair while keeping a valid horizontal direction.
            if (stanceMotor != null && stanceMotor.HasServerCameraYaw)
            {
                Vector3 expectedDirection = Quaternion.Euler(
                    stanceMotor.ServerCameraPitch, stanceMotor.ServerCameraYaw, 0f) * Vector3.forward;
                if (Vector3.Angle(requestedDirection.normalized, expectedDirection) > 12f)
                    return;
            }

            // Firing reveals the spawn-protected player's position; protection ends
            // immediately on the server when the first shot is accepted.
            if (ownerHealth != null) ownerHealth.ClearSpawnProtection();
            nextAllowedShot = Time.time + interval;
            Transform originTransform = serverMuzzle != null ? serverMuzzle : transform;
            Vector3 origin = originTransform.position + (stanceMotor != null ? stanceMotor.GetShotOriginOffset() : Vector3.zero);
            Vector3 direction = requestedDirection.normalized;
            magazine.Value--;
            SaveAmmoForClass(weaponClass);

            float shotRange = GetRange(weaponClass);
            Vector3 shotEnd = origin + direction * shotRange;
            if (weaponClass == InfantryWeaponClass.Shotgun)
            {
                Quaternion aimRotation = Quaternion.LookRotation(direction);
                for (int i = 0; i < shotgunPellets; i++)
                {
                    Vector2 spread = UnityEngine.Random.insideUnitCircle * shotgunSpread;
                    Vector3 pelletDirection = (aimRotation *
                        new Vector3(spread.x, spread.y, 1f)).normalized;
                    Vector3 pelletEnd = ApplyServerRay(origin, pelletDirection, shotgunRange, shotgunPelletDamage);
                    if (i == 0) shotEnd = pelletEnd;
                }
            }
            else
            {
                shotEnd = ApplyServerRay(origin, direction, shotRange, GetDamage(weaponClass));
            }
            PresentShotRpc(origin, shotEnd, (byte)weaponClass);
            NetworkTacticalNpcBrain.BroadcastNoise(origin, weaponClass == InfantryWeaponClass.Shotgun ? 1.8f : 1f);
        }

        /// <summary>
        /// Server-only firing entry point for server-owned tactical NPCs.
        /// Uses the same ammo, cadence, raycast, faction checks and damage path as players.
        /// </summary>
        public bool ServerFireAt(Vector3 targetPoint)
        {
            if (!IsServer || !IsSpawned || (ownerHealth != null && ownerHealth.IsDead) ||
                reloading.Value || magazine.Value <= 0)
                return false;

            InfantryWeaponClass weaponClass = SelectedWeapon;
            float interval = 60f / GetRoundsPerMinute(weaponClass);
            if (Time.time < nextAllowedShot || !IsFinite(targetPoint))
                return false;

            // The authored muzzle socket is already positioned at barrel height;
            // add an eye-height fallback only when no socket is assigned.
            Vector3 origin = serverMuzzle != null
                ? serverMuzzle.position
                : transform.position + Vector3.up * 1.4f;
            Vector3 delta = targetPoint - origin;
            float distance = delta.magnitude;
            float shotRange = GetRange(weaponClass);
            if (distance < 1f || distance > shotRange)
                return false;

            Vector3 direction = delta / distance;
            if (Physics.Linecast(origin, targetPoint, out RaycastHit obstruction,
                    hitMask, QueryTriggerInteraction.Ignore))
            {
                FactionIdentity blockingFaction =
                    obstruction.collider.GetComponentInParent<FactionIdentity>();
                CombatHealth blockingHealth =
                    obstruction.collider.GetComponentInParent<CombatHealth>();
                // Only an actual hostile combatant may be the first contact.
                // Terrain, structures, neutral actors and friendly soldiers all
                // stop the shot; NPCs must never fire through a non-hostile body.
                bool hostileBlocker = blockingFaction != null && faction != null &&
                    !faction.IsFriendlyTo(blockingFaction);
                if (!hostileBlocker)
                    return false;
            }

            nextAllowedShot = Time.time + interval;
            magazine.Value--;
            SaveAmmoForClass(weaponClass);

            Vector3 shotEnd;
            if (weaponClass == InfantryWeaponClass.Shotgun)
            {
                Quaternion aimRotation = Quaternion.LookRotation(direction);
                shotEnd = origin + direction * shotRange;
                for (int i = 0; i < shotgunPellets; i++)
                {
                    Vector2 spread = UnityEngine.Random.insideUnitCircle * shotgunSpread;
                    Vector3 pelletDirection = (aimRotation * new Vector3(spread.x, spread.y, 1f)).normalized;
                    Vector3 pelletEnd = ApplyServerRay(origin, pelletDirection, shotgunRange, shotgunPelletDamage);
                    if (i == 0) shotEnd = pelletEnd;
                }
            }
            else
            {
                shotEnd = ApplyServerRay(origin, direction, shotRange, GetDamage(weaponClass));
            }

            PresentShotRpc(origin, shotEnd, (byte)weaponClass);
            NetworkTacticalNpcBrain.BroadcastNoise(origin, weaponClass == InfantryWeaponClass.Shotgun ? 1.8f : 1f);
            return true;
        }

        /// <summary>
        /// Starts a reload for server-owned AI. This is deliberately separate from
        /// the owner-only player RPC so NPCs use the same authoritative ammo routine.
        /// </summary>
        public bool ServerRequestReload()
        {
            if (!IsServer || !IsSpawned || reloading.Value ||
                magazine.Value >= GetMagazineCapacity(SelectedWeapon) || reserve.Value <= 0 ||
                (ownerHealth != null && ownerHealth.IsDead) || reloadRoutine != null)
                return false;
            reloadRoutine = StartCoroutine(ServerReloadRoutine());
            return true;
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void ReloadRequestRpc(RpcParams rpcParams = default)
        {
            InfantryWeaponClass weaponClass = SelectedWeapon;
            if (!IsServer || reloading.Value ||
                magazine.Value >= GetMagazineCapacity(weaponClass) || reserve.Value <= 0 ||
                rpcParams.Receive.SenderClientId != OwnerClientId ||
                (ownerHealth != null && ownerHealth.IsDead)) return;
            reloadRoutine = StartCoroutine(ServerReloadRoutine());
        }

        private Vector3 ApplyServerRay(Vector3 origin, Vector3 direction, float range, float damage)
        {
            int hitCount = Physics.RaycastNonAlloc(origin, direction, serverHitBuffer, range,
                hitMask, QueryTriggerInteraction.Ignore);
            RaycastHit nearestHit = default;
            float nearestDistance = range;
            bool foundHit = false;

            // RaycastNonAlloc does not guarantee that a full buffer contains the
            // closest contacts. Fall back only on saturation so dense geometry
            // cannot make a nearer wall/player disappear from hit resolution.
            if (hitCount == serverHitBuffer.Length)
            {
                RaycastHit[] overflowHits = Physics.RaycastAll(origin, direction, range, hitMask,
                    QueryTriggerInteraction.Ignore);
                foreach (RaycastHit candidate in overflowHits)
                {
                    if (candidate.collider == null ||
                        candidate.collider.transform.IsChildOf(transform.root) ||
                        candidate.distance >= nearestDistance) continue;
                    nearestDistance = candidate.distance;
                    nearestHit = candidate;
                    foundHit = true;
                }
            }
            else
            {
                for (int i = 0; i < hitCount; i++)
                {
                    RaycastHit candidate = serverHitBuffer[i];
                    if (candidate.collider == null ||
                        candidate.collider.transform.IsChildOf(transform.root) ||
                        candidate.distance >= nearestDistance) continue;
                    nearestDistance = candidate.distance;
                    nearestHit = candidate;
                    foundHit = true;
                }
            }

            if (!foundHit) return origin + direction * range;

            RaycastHit hit = nearestHit;

            // A vehicle tyre is a separate, valid hit target. Damage is applied
            // only by this server-side raycast, never by a client request.
            NetworkVehicleTireDamage tireDamage =
                hit.collider.GetComponentInParent<NetworkVehicleTireDamage>();
            WheelCollider hitWheel = hit.collider.GetComponent<WheelCollider>();
            if (tireDamage != null && hitWheel != null)
                tireDamage.ServerPuncture(hitWheel);

            NetworkVehicleHealth vehicleHealth =
                hit.collider.GetComponentInParent<NetworkVehicleHealth>();
            FactionIdentity vehicleFaction =
                hit.collider.GetComponentInParent<FactionIdentity>();
            // Apply the same server-side faction protection to vehicles as to
            // infantry: a ZSU shooter cannot damage a ZSU vehicle and vice versa.
            if (vehicleHealth != null &&
                (faction == null || vehicleFaction == null ||
                 !faction.IsFriendlyTo(vehicleFaction)))
                vehicleHealth.ApplyServerDamage(damage);

            CombatHealth target = hit.collider.GetComponentInParent<CombatHealth>();
            FactionIdentity targetFaction = hit.collider.GetComponentInParent<FactionIdentity>();
            if (target != null && !target.IsDead &&
                (faction == null || targetFaction == null || !faction.IsFriendlyTo(targetFaction)))
                target.ApplyServerDamage(damage, OwnerClientId);
            return hit.point;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PresentShotRpc(Vector3 start, Vector3 end, byte firedWeaponType)
        {
            if (!IsClient || firedWeaponType > (byte)InfantryWeaponClass.MakarovPM) return;

            // A reliable per-shot RPC preserves every muzzle flash and tracer in
            // automatic fire. A replicated "latest shot" NetworkVariable could
            // collapse several rapid shots into one visual update.
            ShowTracer(start, end);
            SpatialCombatAudio spatialAudio = GetComponent<SpatialCombatAudio>();
            if (spatialAudio == null) spatialAudio = gameObject.AddComponent<SpatialCombatAudio>();
            spatialAudio.PlayWeaponReport(firedWeaponType);
            NetworkSoldierVisuals visuals = GetComponent<NetworkSoldierVisuals>();
            if (visuals != null)
            {
                visuals.PlayWeaponMuzzleFlash();
                visuals.PlayWeaponMechanismShot();
            }
            if (IsOwner && Camera.main != null)
            {
                ThirdPersonCameraRig cameraRig = Camera.main.GetComponent<ThirdPersonCameraRig>();
                if (cameraRig != null) cameraRig.AddWeaponRecoil((InfantryWeaponClass)firedWeaponType);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PresentReloadRpc(byte weaponType)
        {
            if (!IsClient || weaponType > (byte)InfantryWeaponClass.MakarovPM) return;
            NetworkSoldierVisuals visuals = GetComponent<NetworkSoldierVisuals>();
            if (visuals != null) visuals.PlayWeaponMechanismReload();
        }

        private void ShowTracer(Vector3 start, Vector3 end)
        {
            LineRenderer tracer = null;
            for (int i = 0; i < tracerPool.Count; i++)
            {
                LineRenderer candidate = tracerPool[i];
                if (candidate != null && !candidate.enabled)
                {
                    tracer = candidate;
                    break;
                }
            }

            if (tracer == null)
            {
                GameObject tracerObject = new GameObject("ReplicatedShotTracer");
                tracerObject.transform.SetParent(transform, false);
                tracer = tracerObject.AddComponent<LineRenderer>();
                tracer.positionCount = 2;
                tracer.useWorldSpace = true;
                tracer.numCapVertices = 2;
                tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tracer.receiveShadows = false;
                if (tracerMaterial == null)
                {
                    Shader shader = Shader.Find("Sprites/Default");
                    if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader != null)
                    {
                        tracerMaterial = new Material(shader);
                        tracerMaterial.name = "Runtime Shot Tracer (Shared)";
                    }
                }
                if (tracerMaterial != null) tracer.sharedMaterial = tracerMaterial;
                tracer.startColor = tracerColor;
                tracer.endColor = tracerColor;
                tracer.startWidth = tracerWidth;
                tracer.endWidth = tracerWidth * 0.35f;
                tracerPool.Add(tracer);
            }

            tracer.SetPosition(0, start);
            tracer.SetPosition(1, end);
            tracer.enabled = true;
            activeTracers.Add(new ActiveTracer
            {
                Renderer = tracer,
                ExpiresAt = Time.time + tracerDuration
            });

            if (tracerCleanupRoutine == null)
                tracerCleanupRoutine = StartCoroutine(CleanupExpiredTracers());
        }

        private IEnumerator CleanupExpiredTracers()
        {
            while (activeTracers.Count > 0)
            {
                for (int i = activeTracers.Count - 1; i >= 0; i--)
                {
                    ActiveTracer entry = activeTracers[i];
                    if (entry.Renderer == null || Time.time >= entry.ExpiresAt)
                    {
                        if (entry.Renderer != null) entry.Renderer.enabled = false;
                        activeTracers.RemoveAt(i);
                    }
                }
                if (activeTracers.Count > 0) yield return null;
            }
            tracerCleanupRoutine = null;
        }

        private IEnumerator ServerReloadRoutine()
        {
            InfantryWeaponClass weaponClass = SelectedWeapon;
            reloading.Value = true;
            PresentReloadRpc((byte)weaponClass);
            yield return new WaitForSeconds(GetReloadSeconds(weaponClass));

            // Death during a reload must not grant ammunition after the player is down.
            // Keep the partially used magazine/reserve exactly as they were.
            if (ownerHealth != null && ownerHealth.IsDead)
            {
                reloading.Value = false;
                reloadRoutine = null;
                yield break;
            }

            int amount = Mathf.Min(GetMagazineCapacity(weaponClass) - magazine.Value, reserve.Value);
            magazine.Value += amount;
            reserve.Value -= amount;
            SaveAmmoForClass(weaponClass);
            reloading.Value = false;
            reloadRoutine = null;
        }

        private void SaveAmmoForClass(InfantryWeaponClass type)
        {
            switch (type)
            {
                case InfantryWeaponClass.AssaultRifle:
                    rifleMagazineState.Value = magazine.Value;
                    rifleReserveState.Value = reserve.Value;
                    break;
                case InfantryWeaponClass.Marksman:
                    marksmanMagazineState.Value = magazine.Value;
                    marksmanReserveState.Value = reserve.Value;
                    break;
                case InfantryWeaponClass.Shotgun:
                    shotgunMagazineState.Value = magazine.Value;
                    shotgunReserveState.Value = reserve.Value;
                    break;
                case InfantryWeaponClass.MakarovPM:
                    pistolMagazineState.Value = magazine.Value;
                    pistolReserveState.Value = reserve.Value;
                    break;
            }
        }

        private void LoadAmmoForClass(InfantryWeaponClass type)
        {
            switch (type)
            {
                case InfantryWeaponClass.AssaultRifle:
                    magazine.Value = rifleMagazineState.Value;
                    reserve.Value = rifleReserveState.Value;
                    break;
                case InfantryWeaponClass.Marksman:
                    magazine.Value = marksmanMagazineState.Value;
                    reserve.Value = marksmanReserveState.Value;
                    break;
                case InfantryWeaponClass.Shotgun:
                    magazine.Value = shotgunMagazineState.Value;
                    reserve.Value = shotgunReserveState.Value;
                    break;
                case InfantryWeaponClass.MakarovPM:
                    magazine.Value = pistolMagazineState.Value;
                    reserve.Value = pistolReserveState.Value;
                    break;
            }
        }

        private float GetDamage(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanDamage :
            type == InfantryWeaponClass.MakarovPM ? pistolDamage : rifleDamage;
        private float GetRoundsPerMinute(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanRoundsPerMinute :
            type == InfantryWeaponClass.Shotgun ? shotgunRoundsPerMinute :
            type == InfantryWeaponClass.MakarovPM ? pistolRoundsPerMinute : rifleRoundsPerMinute;
        private float GetRange(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanRange :
            type == InfantryWeaponClass.Shotgun ? shotgunRange :
            type == InfantryWeaponClass.MakarovPM ? pistolRange : rifleRange;
        private int GetMagazineCapacity(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanMagazine :
            type == InfantryWeaponClass.Shotgun ? shotgunMagazine :
            type == InfantryWeaponClass.MakarovPM ? pistolMagazine : rifleMagazine;
        private int GetStartingReserve(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanReserve :
            type == InfantryWeaponClass.Shotgun ? shotgunReserve :
            type == InfantryWeaponClass.MakarovPM ? pistolReserve : rifleReserve;
        private float GetReloadSeconds(InfantryWeaponClass type) =>
            type == InfantryWeaponClass.Marksman ? marksmanReloadSeconds :
            type == InfantryWeaponClass.Shotgun ? shotgunReloadSeconds :
            type == InfantryWeaponClass.MakarovPM ? pistolReloadSeconds : rifleReloadSeconds;

        private static bool IsFinite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z) &&
            !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);
    }
}
