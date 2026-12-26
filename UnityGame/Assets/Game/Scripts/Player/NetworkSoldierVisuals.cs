using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    public enum SoldierBodyType : byte { Male = 0, Female = 1 }

    /// <summary>
    /// Spawns the authored faction/body-type soldier model as a local visual child.
    /// Assign real rigged model prefabs in the player prefab; intentionally creates no primitive fallback.
    /// All four model prefabs must use compatible humanoid rigs and include an Animator.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(FactionIdentity))]
    public sealed class NetworkSoldierVisuals : NetworkBehaviour
    {
        [Header("Authored model prefabs (rigged GLB/FBX imported into Unity)")]
        [SerializeField] private GameObject zsuMale;
        [SerializeField] private GameObject zsuFemale;
        [SerializeField] private GameObject occupierMale;
        [SerializeField] private GameObject occupierFemale;
        [Header("Expanded faction roster (12 rigged variants per faction)")]
        [SerializeField] private GameObject[] zsuVariants = new GameObject[12];
        [SerializeField] private GameObject[] occupierVariants = new GameObject[12];
        [Header("Faction uniform materials")]
        [SerializeField] private Material zsuPixelMaterial;
        [SerializeField] private Material zsuMulticamMaterial;
        [SerializeField] private Material occupierFieldMaterial;
        [SerializeField] private Material occupierMulticamMaterial;
        [SerializeField] private RuntimeAnimatorController soldierAnimatorController;
        [SerializeField] private GameObject rifleModel;
        [SerializeField] private GameObject marksmanModel;
        [SerializeField] private GameObject shotgunModel;
        [SerializeField] private GameObject pistolModel;
        [SerializeField] private Vector3 weaponLocalPosition = new Vector3(0.025f, -0.015f, 0.035f);
        [SerializeField] private Vector3 weaponLocalEulerAngles = new Vector3(0f, 90f, 0f);
        [SerializeField] private Vector3 weaponLocalScale = Vector3.one * 0.72f;
        [Header("Presentation")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Vector3 localPosition;
        [SerializeField] private Vector3 localEulerAngles;
        [SerializeField] private Vector3 localScale = Vector3.one;
        [SerializeField, Range(5f, 35f)] private float leanAngle = 22f;
        [SerializeField, Range(0f, 0.35f)] private float leanOffset = 0.16f;
        [SerializeField, Min(1f)] private float leanSmoothing = 12f;
        [Header("Android field-kit rendering")]
        [SerializeField] private bool castEquipmentShadows = false;

        private readonly NetworkVariable<byte> bodyType = new NetworkVariable<byte>(
            (byte)SoldierBodyType.Male, NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> appearanceVariant = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> replicatedMoveSpeed = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> replicatedGrounded = new NetworkVariable<bool>(
            true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> replicatedLean = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> replicatedStance = new NetworkVariable<byte>(
            (byte)SoldierStance.Standing, NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private float displayedLean;
        private FactionIdentity factionIdentity;
        private GameObject activeVisual;
        private Animator activeAnimator;
        private GameObject activeWeapon;
        private GameObject muzzleFlashVisual;
        private Vector3 weaponRecoilOffset;
        private Quaternion weaponRecoilRotation = Quaternion.identity;
        private bool firstPersonView;
        private ThirdPersonMotor motor;
        private CharacterController characterController;
        private NetworkInfantryWeapon weapon;
        private CombatHealth health;
        private NetworkCamouflageShop camouflageShop;
        private NetworkAccountCosmetics accountCosmetics;
        private GameObject facialHairVisual;
        private readonly System.Collections.Generic.List<GameObject> equipmentVisuals =
            new System.Collections.Generic.List<GameObject>();
        private static readonly System.Collections.Generic.Dictionary<string, Material> equipmentMaterials =
            new System.Collections.Generic.Dictionary<string, Material>();
        private static readonly System.Collections.Generic.Dictionary<string, Material> factionFabricMaterials =
            new System.Collections.Generic.Dictionary<string, Material>();
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> factionFabricTextures =
            new System.Collections.Generic.Dictionary<string, Texture2D>();
        private static readonly System.Collections.Generic.Dictionary<string, Material> weaponDetailMaterials =
            new System.Collections.Generic.Dictionary<string, Material>();
        private static Material muzzleFlashMaterial;
        private CamouflageSuitVisual camouflageVisual;
        private static readonly System.Collections.Generic.Dictionary<string, Material> tapeMaterials =
            new System.Collections.Generic.Dictionary<string, Material>();
        private static readonly System.Collections.Generic.Dictionary<long, Mesh> tapeMeshes =
            new System.Collections.Generic.Dictionary<long, Mesh>();
        private static readonly System.Collections.Generic.Dictionary<string, Mesh> combinedEquipmentMeshes =
            new System.Collections.Generic.Dictionary<string, Mesh>();

        // The downloaded free pack also contains tank crew, a pilot and a navy sailor.
        // Keep those specialist models in the asset roster, but never assign them to
        // ordinary rifle infantry. Indices match NetworkPlayerPrefabBuilder.rosterFiles.
        private static readonly byte[] standardInfantryVariantIndices =
            { 0, 1, 2, 3, 6, 7, 8, 9, 11 };

        private bool IsApprovedInfantryVariant(byte selected, GameObject[] roster)
        {
            if (roster == null || selected >= roster.Length || roster[selected] == null) return false;
            for (int i = 0; i < standardInfantryVariantIndices.Length; i++)
                if (standardInfantryVariantIndices[i] == selected) return true;
            return false;
        }

        private byte SelectDefaultInfantryVariant(GameObject[] roster, ulong ownerId)
        {
            if (roster == null || roster.Length == 0) return 0;
            int start = (int)(ownerId % (ulong)standardInfantryVariantIndices.Length);
            for (int offset = 0; offset < standardInfantryVariantIndices.Length; offset++)
            {
                byte candidate = standardInfantryVariantIndices[
                    (start + offset) % standardInfantryVariantIndices.Length];
                if (candidate < roster.Length && roster[candidate] != null) return candidate;
            }
            return 0;
        }

        public SoldierBodyType BodyType => (SoldierBodyType)bodyType.Value;
        public byte AppearanceVariant => appearanceVariant.Value;
        public float ReplicatedMoveSpeed => replicatedMoveSpeed.Value;
        public bool ReplicatedGrounded => replicatedGrounded.Value;
        public SoldierStance ReplicatedStance => (SoldierStance)replicatedStance.Value;

        private void Awake()
        {
            factionIdentity = GetComponent<FactionIdentity>();
            motor = GetComponent<ThirdPersonMotor>();
            characterController = GetComponent<CharacterController>();
            weapon = GetComponent<NetworkInfantryWeapon>();
            health = GetComponent<CombatHealth>();
            camouflageShop = GetComponent<NetworkCamouflageShop>();
            accountCosmetics = GetComponent<NetworkAccountCosmetics>();
            if (visualRoot == null) visualRoot = transform;
        }

        public override void OnNetworkSpawn()
        {
            if (factionIdentity == null) factionIdentity = GetComponent<FactionIdentity>();
            bodyType.OnValueChanged += OnBodyTypeChanged;
            appearanceVariant.OnValueChanged += OnAppearanceVariantChanged;
            if (IsServer)
            {
                GameObject[] roster = factionIdentity.Faction == CombatFaction.ZSU
                    ? zsuVariants : occupierVariants;
                if (roster != null && roster.Length > 0)
                    appearanceVariant.Value = SelectDefaultInfantryVariant(roster, OwnerClientId);
            }
            if (weapon == null) weapon = GetComponent<NetworkInfantryWeapon>();
            if (weapon != null) weapon.WeaponClassChanged += OnWeaponClassChanged;
            if (health == null) health = GetComponent<CombatHealth>();
            if (health != null)
            {
                health.Damaged += OnHealthDamaged;
                health.Died += OnSoldierDied;
                health.Revived += OnSoldierRevived;
            }
            if (camouflageShop == null) camouflageShop = GetComponent<NetworkCamouflageShop>();
            if (camouflageShop != null) camouflageShop.EquippedSuitChanged += OnCamouflageSuitChanged;
            if (accountCosmetics == null) accountCosmetics = GetComponent<NetworkAccountCosmetics>();
            if (accountCosmetics != null)
            {
                accountCosmetics.EquippedHairChanged += OnFacialHairChanged;
                accountCosmetics.EquippedCamouflageSuitChanged += OnAccountCamouflageSuitChanged;
            }
            replicatedMoveSpeed.OnValueChanged += OnReplicatedAnimationChanged;
            replicatedGrounded.OnValueChanged += OnReplicatedGroundedChanged;
            replicatedStance.OnValueChanged += OnReplicatedStanceChanged;
            factionIdentity.OnFactionChanged += OnFactionChanged;
            factionIdentity.OnBranchChanged += OnBranchChanged;
            RefreshVisual();
        }

        public override void OnNetworkDespawn()
        {
            bodyType.OnValueChanged -= OnBodyTypeChanged;
            appearanceVariant.OnValueChanged -= OnAppearanceVariantChanged;
            if (weapon != null) weapon.WeaponClassChanged -= OnWeaponClassChanged;
            if (health != null)
            {
                health.Damaged -= OnHealthDamaged;
                health.Died -= OnSoldierDied;
                health.Revived -= OnSoldierRevived;
            }
            if (camouflageShop != null) camouflageShop.EquippedSuitChanged -= OnCamouflageSuitChanged;
            if (accountCosmetics != null)
            {
                accountCosmetics.EquippedHairChanged -= OnFacialHairChanged;
                accountCosmetics.EquippedCamouflageSuitChanged -= OnAccountCamouflageSuitChanged;
            }
            replicatedMoveSpeed.OnValueChanged -= OnReplicatedAnimationChanged;
            replicatedGrounded.OnValueChanged -= OnReplicatedGroundedChanged;
            replicatedStance.OnValueChanged -= OnReplicatedStanceChanged;
            if (factionIdentity != null)
            {
                factionIdentity.OnFactionChanged -= OnFactionChanged;
                factionIdentity.OnBranchChanged -= OnBranchChanged;
            }
        }

        /// <summary>Owner requests a body type; the server validates and replicates it.</summary>
        public void RequestBodyType(SoldierBodyType selected)
        {
            if ((byte)selected > (byte)SoldierBodyType.Female) return;
            if (!IsSpawned) return;
            if (IsServer) bodyType.Value = (byte)selected;
            else SetBodyTypeRpc((byte)selected);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void SetBodyTypeRpc(byte selected, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId ||
                selected > (byte)SoldierBodyType.Female) return;
            bodyType.Value = selected;
        }

        private void OnBodyTypeChanged(byte previous, byte current) => RefreshVisual();
        private void OnAppearanceVariantChanged(byte previous, byte current) => RefreshVisual();

        /// <summary>Owner requests one of the faction's approved appearance variants.</summary>
        public void RequestAppearanceVariant(byte selected)
        {
            if (!IsSpawned) return;
            if (factionIdentity == null) return;
            GameObject[] roster = factionIdentity.Faction == CombatFaction.ZSU
                ? zsuVariants : occupierVariants;
            if (!IsApprovedInfantryVariant(selected, roster)) return;
            if (IsServer) appearanceVariant.Value = selected;
            else SetAppearanceVariantRpc(selected);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        private void SetAppearanceVariantRpc(byte selected, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || factionIdentity == null) return;
            GameObject[] roster = factionIdentity.Faction == CombatFaction.ZSU
                ? zsuVariants : occupierVariants;
            if (IsApprovedInfantryVariant(selected, roster)) appearanceVariant.Value = selected;
        }
        private void OnWeaponClassChanged(InfantryWeaponClass selected)
        {
            AttachWeapon();
            if (firstPersonView) SetFirstPersonView(true);
        }
        private void OnFacialHairChanged(byte selected) => ApplyFacialHair(selected);
        private void OnCamouflageSuitChanged(byte selected)
        {
            if (camouflageVisual != null) camouflageVisual.SetSuit(selected);
        }
        private void OnAccountCamouflageSuitChanged(byte selected)
        {
            if (camouflageVisual != null) camouflageVisual.SetSuit(selected);
        }
        private void ApplyFacialHair(byte style)
        {
            if (activeVisual == null) return;
            if (facialHairVisual != null) Destroy(facialHairVisual);
            facialHairVisual = null;
            if (style == 0) return;

            Transform head = null;
            foreach (Transform candidate in activeVisual.GetComponentsInChildren<Transform>(true))
            {
                string n = candidate.name.ToLowerInvariant();
                if (n == "head" || n.EndsWith(":head") || n.Contains("head_joint"))
                { head = candidate; break; }
            }
            if (head == null) return;

            facialHairVisual = new GameObject("PLAYER_FACIAL_HAIR");
            facialHairVisual.transform.SetParent(head, false);
            Material hair = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            hair.name = "Runtime_FacialHair";
            hair.color = new Color(0.12f, 0.085f, 0.055f);
            if (style == 1 || style == 2)
            {
                CreateCustomVisualPart(facialHairVisual.transform,
                    style == 1 ? "SHORT_BEARD" : "FULL_BEARD",
                    new Vector3(0f, -0.105f, 0.072f),
                    style == 1 ? new Vector3(0.15f, 0.075f, 0.075f) :
                        new Vector3(0.18f, 0.12f, 0.09f), hair);
            }
            else if (style == 3)
            {
                for (int side = -1; side <= 1; side += 2)
                    CreateCustomVisualPart(facialHairVisual.transform, "MOUSTACHE_" + side,
                        new Vector3(side * 0.035f, -0.045f, 0.105f),
                        new Vector3(0.075f, 0.025f, 0.035f), hair);
            }
        }

        private void OnHealthDamaged(float amount)
        {
            if (activeAnimator == null || (IsServer && !IsClient)) return;
            activeAnimator.ResetTrigger("Death");
            activeAnimator.SetTrigger("Hit");
        }

        private void OnSoldierDied()
        {
            if (activeAnimator == null || (IsServer && !IsClient)) return;
            activeAnimator.ResetTrigger("Hit");
            activeAnimator.SetTrigger("Death");
        }

        private void OnSoldierRevived()
        {
            if (activeAnimator == null || (IsServer && !IsClient)) return;
            activeAnimator.ResetTrigger("Death");
            activeAnimator.SetTrigger("Revive");
        }

        private void OnFactionChanged(CombatFaction previous, CombatFaction current) => RefreshVisual();
        private void OnBranchChanged(UnitBranch previous, UnitBranch current) => RefreshVisual();
        private void OnReplicatedAnimationChanged(float previous, float current) => ApplyReplicatedAnimation();
        private void OnReplicatedGroundedChanged(bool previous, bool current) => ApplyReplicatedAnimation();
        private void OnReplicatedStanceChanged(byte previous, byte current) => ApplyReplicatedAnimation();

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                float speed = motor != null
                    ? motor.CurrentMoveInput.magnitude * (motor.CurrentSprintInput ? 1.5f : 1f)
                    : 0f;
                if (Mathf.Abs(replicatedMoveSpeed.Value - speed) > 0.025f)
                    replicatedMoveSpeed.Value = speed;
                bool grounded = characterController == null || characterController.isGrounded;
                if (replicatedGrounded.Value != grounded)
                    replicatedGrounded.Value = grounded;
                float lean = motor != null ? motor.CurrentLeanInput : 0f;
                if (Mathf.Abs(replicatedLean.Value - lean) > 0.025f)
                    replicatedLean.Value = Mathf.Clamp(lean, -1f, 1f);
                byte stance = motor != null ? (byte)motor.CurrentStance : (byte)SoldierStance.Standing;
                if (replicatedStance.Value != stance) replicatedStance.Value = stance;
            }
            else
            {
                ApplyReplicatedAnimation();
            }

            float targetLean = IsServer && motor != null ? motor.CurrentLeanInput : replicatedLean.Value;
            displayedLean = Mathf.Lerp(displayedLean, targetLean, 1f - Mathf.Exp(-leanSmoothing * Time.deltaTime));
            ApplyLeanPose(displayedLean);
        }




        private void LateUpdate()
        {
            if (activeWeapon == null) return;
            float recovery = 1f - Mathf.Exp(-18f * Time.deltaTime);
            weaponRecoilOffset = Vector3.Lerp(weaponRecoilOffset, Vector3.zero, recovery);
            weaponRecoilRotation = Quaternion.Slerp(weaponRecoilRotation, Quaternion.identity, recovery);
            activeWeapon.transform.localPosition = weaponLocalPosition + weaponRecoilOffset;
            activeWeapon.transform.localRotation =
                Quaternion.Euler(weaponLocalEulerAngles) * weaponRecoilRotation;
        }

        private void ApplyLeanPose(float lean)
        {
            if (activeVisual == null) return;
            Vector3 baseEuler = localEulerAngles;
            activeVisual.transform.localRotation = Quaternion.Euler(
                baseEuler.x, baseEuler.y, baseEuler.z - lean * leanAngle);
            activeVisual.transform.localPosition = localPosition +
                activeVisual.transform.parent.InverseTransformDirection(transform.right) * (lean * leanOffset);
        }

        private void AttachBranchInsignia()
        {
            if (activeVisual == null || factionIdentity == null ||
                factionIdentity.Branch != UnitBranch.SBU) return;

            Transform leftUpperArm = FindBone(activeVisual.transform, "upperarm_l", "leftarm");
            if (leftUpperArm == null) return;

            Material darkBlue = GetEquipmentMaterial(new Color(0.025f, 0.055f, 0.16f));
            Material signalBlue = GetEquipmentMaterial(new Color(0.035f, 0.24f, 0.68f));
            Material paleMark = GetEquipmentMaterial(new Color(0.78f, 0.84f, 0.92f));
            AddEquipmentPart(leftUpperArm, "SBU_ARM_PATCH_BACKING", PrimitiveType.Cube,
                new Vector3(0f, -0.035f, 0.052f), new Vector3(0.105f, 0.125f, 0.025f), darkBlue);
            AddEquipmentPart(leftUpperArm, "SBU_ARM_PATCH_FIELD", PrimitiveType.Cube,
                new Vector3(0f, -0.035f, 0.067f), new Vector3(0.082f, 0.098f, 0.012f), signalBlue);
            AddEquipmentPart(leftUpperArm, "SBU_ARM_PATCH_MARK", PrimitiveType.Cube,
                new Vector3(0f, -0.035f, 0.075f), new Vector3(0.044f, 0.012f, 0.008f), paleMark);
        }

        private void ApplyFactionUniformMaterial()
        {
            if (activeVisual == null || factionIdentity == null) return;
            bool zsu = factionIdentity.Faction == CombatFaction.ZSU;
            bool multicam = (appearanceVariant.Value % 2) == 1;
            Material uniform = zsu
                ? (multicam ? zsuMulticamMaterial : zsuPixelMaterial)
                : (multicam ? occupierMulticamMaterial : occupierFieldMaterial);
            // Keep authored faction materials when assigned; otherwise use the
            // matching generated textile so a missing Inspector slot never leaves
            // a soldier in a flat, untextured placeholder uniform.
            if (uniform == null) uniform = GetFactionFabricMaterial(zsu, false, multicam);

            int assigned = 0;
            foreach (Renderer renderer in activeVisual.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    string slot = materials[i].name.ToLowerInvariant();
                    // Match only explicit textile/uniform material names. A generic
                    // Material_0 slot can cover skin, boots and weapons on combined GLBs,
                    // so treating it as clothing would paint the entire soldier.
                    bool clothing = slot.Contains("cloth") || slot.Contains("uniform") ||
                        slot.Contains("fabric") || slot.Contains("shirt") || slot.Contains("pants") ||
                        slot.Contains("trouser") || slot.Contains("body") || slot.Contains("jacket") ||
                        slot.Contains("camo") || slot.Contains("dress") || slot.Contains("snow") ||
                        slot.Contains("knit") || slot.Contains("scarf") || slot.Contains("desert") ||
                        slot.Contains("jungle") || slot.Contains("tie");
                    bool protectedPart = slot.Contains("skin") || slot.Contains("face") ||
                        slot.Contains("eye") || slot.Contains("boot") || slot.Contains("shoe") ||
                        slot.Contains("metal") || slot.Contains("weapon") || slot.Contains("helmet") ||
                        slot.Contains("vest") || slot.Contains("pouch") || slot.Contains("gear");
                    if (clothing && !protectedPart)
                    {
                        materials[i] = uniform;
                        changed = true;
                        assigned++;
                    }
                }
                if (changed) renderer.sharedMaterials = materials;
            }
            if (assigned == 0)
                Debug.LogWarning("No clothing material slots were recognised on " +
                    activeVisual.name + ". Inspect this model's material names before approving its uniform.", activeVisual);
        }

        private void AttachFactionTape()
        {
            if (activeVisual == null || factionIdentity == null) return;
            Color[] colors = factionIdentity.Faction == CombatFaction.Occupier
                ? new[] { new Color(0.78f, 0.08f, 0.08f), new Color(0.92f, 0.92f, 0.86f) }
                : new[] { new Color(0.05f, 0.25f, 0.78f), new Color(0.98f, 0.78f, 0.08f),
                    new Color(0.12f, 0.48f, 0.20f) };

            // Fabric identification tape is wrapped around both upper arms, not shown as a floating UI marker.
            AttachTapeToArm(activeVisual.transform, "upperarm_l", "lowerarm_l", colors);
            AttachTapeToArm(activeVisual.transform, "upperarm_r", "lowerarm_r", colors);
        }

        private void AttachTapeToArm(Transform root, string upperName, string lowerName, Color[] colors)
        {
            Transform upperArm = FindBone(root, upperName, upperName == "upperarm_l" ? "leftarm" : "rightarm");
            Transform lowerArm = FindBone(root, lowerName, upperName == "upperarm_l" ? "leftforearm" : "rightforearm");
            if (upperArm == null || lowerArm == null) return;

            Vector3 armEnd = upperArm.InverseTransformPoint(lowerArm.position);
            float armLength = armEnd.magnitude;
            if (armLength < 0.0001f) return;
            Vector3 axis = armEnd / armLength;

            // Scale the cloth bands to the imported rig instead of assuming every
            // soldier model has the same arm dimensions.
            float armRadius = Mathf.Clamp(armLength * 0.145f, 0.035f, 0.082f);
            float tapeHalfWidth = Mathf.Clamp(armLength * 0.026f, 0.006f, 0.014f);
            float firstBand = 0.38f;
            float bandSpacing = Mathf.Clamp(0.075f, 0.045f, 0.09f);
            for (int i = 0; i < colors.Length; i++)
            {
                GameObject band = new GameObject("FACTION_CLOTH_TAPE_" + i);
                band.transform.SetParent(upperArm, false);
                band.transform.localPosition = armEnd * (firstBand + i * bandSpacing);
                band.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);

                MeshFilter filter = band.AddComponent<MeshFilter>();
                MeshRenderer renderer = band.AddComponent<MeshRenderer>();
                filter.sharedMesh = GetOrCreateTapeMesh(armRadius, tapeHalfWidth, 32);
                renderer.sharedMaterial = GetTapeMaterial(colors[i]);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
        }

        private static Mesh GetOrCreateTapeMesh(float armRadius, float halfWidth, int segments)
        {
            // Reuse wrapped tape geometry across soldiers with matching rig dimensions.
            long radiusKey = Mathf.RoundToInt(armRadius * 10000f);
            long widthKey = Mathf.RoundToInt(halfWidth * 10000f);
            long key = (radiusKey << 32) | (widthKey << 8) | (uint)segments;
            if (tapeMeshes.TryGetValue(key, out Mesh cached) && cached != null)
                return cached;

            Mesh mesh = CreateTapeMesh(armRadius, halfWidth, segments);
            mesh.name = "SharedWrappedClothFactionTape_" + radiusKey + "_" + widthKey;
            tapeMeshes[key] = mesh;
            return mesh;
        }

        private static Mesh CreateTapeMesh(float armRadius, float halfWidth, int segments)
        {
            var vertices = new Vector3[segments * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * armRadius;
                float z = Mathf.Sin(angle) * armRadius;
                vertices[i * 2] = new Vector3(x, -halfWidth, z);
                vertices[i * 2 + 1] = new Vector3(x, halfWidth, z);
                uvs[i * 2] = new Vector2(i / (float)segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);

                int next = (i + 1) % segments;
                int index = i * 6;
                int a = i * 2;
                int b = a + 1;
                int c = next * 2;
                int d = c + 1;
                triangles[index] = a;
                triangles[index + 1] = b;
                triangles[index + 2] = c;
                triangles[index + 3] = c;
                triangles[index + 4] = b;
                triangles[index + 5] = d;
            }

            var mesh = new Mesh { name = "WrappedClothFactionTape" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform FindBone(Transform root, string primary, string fallback)
        {
            foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.Replace(" ", "").ToLowerInvariant();
                if (name == primary || name == fallback ||
                    name.Contains("mixamorig:" + primary) || name.Contains("mixamorig:" + fallback))
                    return bone;
            }
            return null;
        }

        private static Material GetTapeMaterial(Color color)
        {
            string key = ColorUtility.ToHtmlStringRGB(color);
            if (!tapeMaterials.TryGetValue(key, out Material material) || material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader) { name = "FactionClothTape_" + key, color = color,
                    enableInstancing = true };
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.12f);
                tapeMaterials[key] = material;
            }
            return material;
        }

        /// <summary>
        /// Adds lightweight rig-following field kit to authored soldier rigs.
        /// These are presentation meshes only; all collision remains on the player body.
        /// </summary>
        private void AttachFieldEquipment()
        {
            ClearEquipmentVisuals();
            if (activeVisual == null) return;

            bool zsu = factionIdentity != null && factionIdentity.Faction == CombatFaction.ZSU;
            bool multicam = (appearanceVariant.Value % 2) == 1;
            Color hard = new Color(0.075f, 0.085f, 0.075f);
            Color buckle = new Color(0.27f, 0.27f, 0.22f);
            // Faction kit uses a real tiled fabric pattern instead of a flat tint:
            // pixel-block MM-14-inspired palette for ZSU and irregular woodland field
            // palette for the opposing faction. Shared textures/materials keep draw cost low.
            Material cloth = GetFactionFabricMaterial(zsu, false, multicam);
            Material straps = GetFactionFabricMaterial(zsu, true, multicam);
            Material polymer = GetEquipmentMaterial(hard);
            Material hardware = GetEquipmentMaterial(buckle);

            Transform root = activeVisual.transform;
            Transform head = FindBone(root, "head", "head");
            Transform chest = FindBone(root, "spine2", "spine_03");
            if (chest == null) chest = FindBone(root, "spine", "spine");
            Transform pelvis = FindBone(root, "hips", "pelvis");
            Transform leftUpperArm = FindBone(root, "upperarm_l", "leftarm");
            Transform leftLowerArm = FindBone(root, "lowerarm_l", "leftforearm");
            Transform leftThigh = FindBone(root, "thigh_l", "leftupleg");
            Transform leftCalf = FindBone(root, "calf_l", "leftleg");
            Transform rightCalf = FindBone(root, "calf_r", "rightleg");
            Transform leftHand = FindBone(root, "hand_l", "lefthand");
            Transform rightHand = FindBone(root, "hand_r", "righthand");
            Transform leftFoot = FindBone(root, "foot_l", "leftfoot");
            Transform rightFoot = FindBone(root, "foot_r", "rightfoot");

            // Combat helmet: shell, rolled rim, side rails, chin strap and front NVG mount.
            if (head != null)
            {
                AddEquipmentPart(head, "BALLISTIC_HELMET_SHELL", PrimitiveType.Sphere,
                    new Vector3(0f, 0.105f, -0.005f), new Vector3(0.235f, 0.19f, 0.245f), cloth);
                AddEquipmentPart(head, "HELMET_FRONT_BRIM", PrimitiveType.Cube,
                    new Vector3(0f, 0.045f, 0.105f), new Vector3(0.205f, 0.025f, 0.075f), straps);
                AddEquipmentPart(head, "HELMET_NAPE", PrimitiveType.Cube,
                    new Vector3(0f, -0.055f, -0.105f), new Vector3(0.19f, 0.07f, 0.07f), straps);
                AddEquipmentPart(head, "NVG_MOUNT", PrimitiveType.Cube,
                    new Vector3(0f, 0.02f, 0.135f), new Vector3(0.075f, 0.055f, 0.035f), hardware);
                for (int side = -1; side <= 1; side += 2)
                {
                    AddEquipmentPart(head, "HELMET_RAIL_" + side, PrimitiveType.Cube,
                        new Vector3(side * 0.112f, 0.005f, 0.015f), new Vector3(0.025f, 0.045f, 0.13f), polymer);
                    AddEquipmentPart(head, "CHIN_STRAP_" + side, PrimitiveType.Capsule,
                        new Vector3(side * 0.09f, -0.105f, 0.035f), new Vector3(0.018f, 0.07f, 0.018f), straps);
                }
            }

            // Plate carrier with shoulder straps, cummerbund and individual MOLLE pouches.
            if (chest != null)
            {
                AddEquipmentPart(chest, "PLATE_CARRIER_FRONT", PrimitiveType.Cube,
                    new Vector3(0f, -0.005f, 0.078f), new Vector3(0.33f, 0.32f, 0.105f), cloth);
                AddEquipmentPart(chest, "BALLISTIC_PLATE", PrimitiveType.Cube,
                    new Vector3(0f, -0.005f, 0.092f), new Vector3(0.285f, 0.275f, 0.025f), straps);
                for (int side = -1; side <= 1; side += 2)
                {
                    AddEquipmentPart(chest, "CARRIER_SHOULDER_STRAP_" + side, PrimitiveType.Cube,
                        new Vector3(side * 0.105f, 0.145f, 0.02f), new Vector3(0.065f, 0.19f, 0.07f), straps);
                    AddEquipmentPart(chest, "CUMMERBUND_" + side, PrimitiveType.Cube,
                        new Vector3(side * 0.17f, -0.015f, -0.005f), new Vector3(0.075f, 0.24f, 0.12f), cloth);
                    AddEquipmentPart(chest, "SIDE_MOLLE_" + side, PrimitiveType.Cube,
                        new Vector3(side * 0.19f, -0.015f, 0.06f), new Vector3(0.045f, 0.19f, 0.025f), straps);
                }
                for (int i = 0; i < 3; i++)
                {
                    float x = (i - 1) * 0.092f;
                    AddEquipmentPart(chest, "RIFLE_MAG_POUCH_" + i, PrimitiveType.Cube,
                        new Vector3(x, -0.105f, 0.145f), new Vector3(0.078f, 0.125f, 0.075f), straps);
                    AddEquipmentPart(chest, "MAG_POUCH_FLAP_" + i, PrimitiveType.Cube,
                        new Vector3(x, -0.045f, 0.185f), new Vector3(0.078f, 0.035f, 0.012f), cloth);
                }
                AddEquipmentPart(chest, "ADMIN_CHEST_POUCH", PrimitiveType.Cube,
                    new Vector3(-0.13f, 0.105f, 0.145f), new Vector3(0.095f, 0.075f, 0.065f), straps);
                AddEquipmentPart(chest, "RADIO_POUCH", PrimitiveType.Cube,
                    new Vector3(0.19f, 0.105f, 0.055f), new Vector3(0.075f, 0.15f, 0.09f), straps);
                AddEquipmentPart(chest, "RADIO_ANTENNA", PrimitiveType.Cylinder,
                    new Vector3(0.205f, 0.21f, 0.025f), new Vector3(0.009f, 0.11f, 0.009f), polymer);
                AddEquipmentPart(chest, "CARRIER_DRAG_HANDLE", PrimitiveType.Cube,
                    new Vector3(0f, 0.19f, -0.045f), new Vector3(0.11f, 0.025f, 0.025f), hard);
            }

            // Assault pack, lid, compression straps and side utility pockets.
            if (pelvis != null)
            {
                AddEquipmentPart(pelvis, "ASSAULT_BACKPACK", PrimitiveType.Cube,
                    new Vector3(0f, 0.14f, -0.145f), new Vector3(0.30f, 0.34f, 0.17f), cloth);
                AddEquipmentPart(pelvis, "BACKPACK_TOP_LID", PrimitiveType.Sphere,
                    new Vector3(0f, 0.30f, -0.145f), new Vector3(0.30f, 0.105f, 0.18f), straps);
                for (int side = -1; side <= 1; side += 2)
                {
                    AddEquipmentPart(pelvis, "BACKPACK_SIDE_POUCH_" + side, PrimitiveType.Capsule,
                        new Vector3(side * 0.16f, 0.12f, -0.145f), new Vector3(0.07f, 0.18f, 0.075f), straps);
                    AddEquipmentPart(pelvis, "BACKPACK_COMPRESSION_STRAP_" + side, PrimitiveType.Cube,
                        new Vector3(side * 0.105f, 0.13f, -0.045f), new Vector3(0.025f, 0.27f, 0.018f), hardware);
                }
                AddEquipmentPart(pelvis, "FIELD_BELT", PrimitiveType.Cylinder,
                    new Vector3(0f, -0.045f, 0.005f), new Vector3(0.31f, 0.025f, 0.20f), straps);
                AddEquipmentPart(pelvis, "BELT_BUCKLE", PrimitiveType.Cube,
                    new Vector3(0f, -0.045f, 0.11f), new Vector3(0.065f, 0.045f, 0.025f), hardware);
                AddEquipmentPart(pelvis, "UTILITY_POUCH_LEFT", PrimitiveType.Cube,
                    new Vector3(-0.20f, -0.035f, 0.035f), new Vector3(0.10f, 0.13f, 0.09f), straps);
                AddEquipmentPart(pelvis, "IFAK_POUCH_RIGHT", PrimitiveType.Cube,
                    new Vector3(0.20f, -0.035f, 0.035f), new Vector3(0.10f, 0.13f, 0.09f), straps);
            }

            // Arm-mounted radio/medical details and knee protection with securing straps.
            if (leftUpperArm != null)
            {
                // A stitched faction identifier patch sits on the upper sleeve;
                // it is separate from the colored recognition tape around the arm.
                Material patchBacking = GetEquipmentMaterial(new Color(0.055f, 0.065f, 0.055f));
                Material patchPrimary = GetEquipmentMaterial(zsu
                    ? new Color(0.035f, 0.22f, 0.62f) : new Color(0.72f, 0.055f, 0.045f));
                Material patchSecondary = GetEquipmentMaterial(zsu
                    ? new Color(0.95f, 0.76f, 0.08f) : new Color(0.88f, 0.88f, 0.82f));
                AddEquipmentPart(leftUpperArm, "FACTION_SLEEVE_PATCH_BACKING", PrimitiveType.Cube,
                    new Vector3(0f, 0.015f, 0.091f), new Vector3(0.105f, 0.075f, 0.014f), patchBacking);
                AddEquipmentPart(leftUpperArm, "FACTION_SLEEVE_PATCH_PRIMARY", PrimitiveType.Cube,
                    new Vector3(0f, 0.034f, 0.100f), new Vector3(0.091f, 0.027f, 0.006f), patchPrimary);
                AddEquipmentPart(leftUpperArm, "FACTION_SLEEVE_PATCH_SECONDARY", PrimitiveType.Cube,
                    new Vector3(0f, -0.004f, 0.100f), new Vector3(0.091f, 0.027f, 0.006f), patchSecondary);

                AddEquipmentPart(leftUpperArm, "SHOULDER_RADIO_HOUSING", PrimitiveType.Cube,
                    new Vector3(0f, 0.015f, 0.065f), new Vector3(0.085f, 0.14f, 0.065f), polymer);
                AddEquipmentPart(leftUpperArm, "SHOULDER_RADIO_SCREEN", PrimitiveType.Cube,
                    new Vector3(0f, 0.02f, 0.101f), new Vector3(0.05f, 0.055f, 0.008f), hardware);
            }
            if (leftLowerArm != null)
                AddEquipmentPart(leftLowerArm, "WRIST_COMPASS", PrimitiveType.Cube,
                    new Vector3(0f, -0.015f, 0.045f), new Vector3(0.075f, 0.055f, 0.035f), polymer);
            if (leftThigh != null)
                AddEquipmentPart(leftThigh, "DROP_LEG_POUCH", PrimitiveType.Cube,
                    new Vector3(-0.105f, -0.12f, 0.075f), new Vector3(0.105f, 0.17f, 0.075f), straps);
            AddKneeProtection(leftCalf, "LEFT");
            AddKneeProtection(rightCalf, "RIGHT");

            // Gloves and reinforced combat boots follow the animated hand/foot bones.
            AddHandProtection(leftHand, "LEFT");
            AddHandProtection(rightHand, "RIGHT");
            AddBootProtection(leftFoot, "LEFT");
            AddBootProtection(rightFoot, "RIGHT");

            // Collapse the many small kit pieces into a few skinned-to-bone static
            // renderers per material. This keeps the detailed silhouette affordable
            // when dozens of network soldiers are visible on Android.
            CombineEquipmentMeshes();
        }

        private void CombineEquipmentMeshes()
        {
            var groups = new System.Collections.Generic.Dictionary<Transform,
                System.Collections.Generic.Dictionary<Material, System.Collections.Generic.List<CombineInstance>>>();

            for (int i = 0; i < equipmentVisuals.Count; i++)
            {
                GameObject part = equipmentVisuals[i];
                if (part == null) continue;
                Transform bone = part.transform.parent;
                MeshFilter filter = part.GetComponent<MeshFilter>();
                Renderer sourceRenderer = part.GetComponent<Renderer>();
                if (bone == null || filter == null || filter.sharedMesh == null ||
                    sourceRenderer == null || sourceRenderer.sharedMaterial == null) continue;

                if (!groups.TryGetValue(bone, out var byMaterial))
                {
                    byMaterial = new System.Collections.Generic.Dictionary<Material,
                        System.Collections.Generic.List<CombineInstance>>();
                    groups.Add(bone, byMaterial);
                }

                Material material = sourceRenderer.sharedMaterial;
                if (!byMaterial.TryGetValue(material, out var instances))
                {
                    instances = new System.Collections.Generic.List<CombineInstance>();
                    byMaterial.Add(material, instances);
                }

                instances.Add(new CombineInstance
                {
                    mesh = filter.sharedMesh,
                    transform = bone.worldToLocalMatrix * part.transform.localToWorldMatrix
                });
            }

            for (int i = 0; i < equipmentVisuals.Count; i++)
                if (equipmentVisuals[i] != null) Destroy(equipmentVisuals[i]);
            equipmentVisuals.Clear();

            foreach (var boneGroup in groups)
            {
                foreach (var materialGroup in boneGroup.Value)
                {
                    if (materialGroup.Value.Count == 0) continue;
                    // Equipment uses the same local attachment layout on every soldier.
                    // Cache the combined bone-local mesh by bone and shared faction material,
                    // so spawning another player does not rebuild identical kit geometry.
                    string cacheKey = boneGroup.Key.name + "|" + materialGroup.Key.GetInstanceID();
                    if (!combinedEquipmentMeshes.TryGetValue(cacheKey, out Mesh combined) || combined == null)
                    {
                        combined = new Mesh
                        {
                            name = "Shared_Combined_FieldKit_" + boneGroup.Key.name + "_" + materialGroup.Key.name
                        };
                        combined.CombineMeshes(materialGroup.Value.ToArray(), true, true, false);
                        combinedEquipmentMeshes[cacheKey] = combined;
                    }
                    GameObject meshObject = new GameObject(combined.name);
                    meshObject.transform.SetParent(boneGroup.Key, false);
                    meshObject.transform.localPosition = Vector3.zero;
                    meshObject.transform.localRotation = Quaternion.identity;
                    meshObject.transform.localScale = Vector3.one;
                    meshObject.AddComponent<MeshFilter>().sharedMesh = combined;
                    MeshRenderer meshRenderer = meshObject.AddComponent<MeshRenderer>();
                    meshRenderer.sharedMaterial = materialGroup.Key;
                    meshRenderer.shadowCastingMode = castEquipmentShadows
                        ? UnityEngine.Rendering.ShadowCastingMode.On
                        : UnityEngine.Rendering.ShadowCastingMode.Off;
                    meshRenderer.receiveShadows = castEquipmentShadows;
                    equipmentVisuals.Add(meshObject);
                }
            }
        }

        private void AddHandProtection(Transform hand, string side)
        {
            if (hand == null) return;
            Material glove = GetEquipmentMaterial(new Color(0.095f, 0.105f, 0.09f));
            Material cuff = GetEquipmentMaterial(new Color(0.18f, 0.19f, 0.15f));
            AddEquipmentPart(hand, side + "_TACTICAL_GLOVE", PrimitiveType.Sphere,
                new Vector3(0f, 0f, 0.018f), new Vector3(0.105f, 0.07f, 0.12f), glove);
            AddEquipmentPart(hand, side + "_GLOVE_WRIST_CUFF", PrimitiveType.Cylinder,
                new Vector3(0f, -0.025f, -0.015f), new Vector3(0.052f, 0.022f, 0.052f), cuff);
        }

        private void AddBootProtection(Transform foot, string side)
        {
            if (foot == null) return;
            Material boot = GetEquipmentMaterial(new Color(0.095f, 0.105f, 0.085f));
            Material sole = GetEquipmentMaterial(new Color(0.045f, 0.05f, 0.045f));
            AddEquipmentPart(foot, side + "_COMBAT_BOOT_UPPER", PrimitiveType.Cube,
                new Vector3(0f, 0.005f, 0.015f), new Vector3(0.13f, 0.13f, 0.23f), boot);
            AddEquipmentPart(foot, side + "_COMBAT_BOOT_SOLE", PrimitiveType.Cube,
                new Vector3(0f, -0.065f, 0.025f), new Vector3(0.135f, 0.025f, 0.24f), sole);
            AddEquipmentPart(foot, side + "_BOOT_ANKLE_COLLAR", PrimitiveType.Cylinder,
                new Vector3(0f, 0.055f, -0.015f), new Vector3(0.058f, 0.045f, 0.058f), boot);
        }

        private void AddKneeProtection(Transform leg, string side)
        {
            if (leg == null) return;
            Material pad = GetEquipmentMaterial(new Color(0.085f, 0.095f, 0.085f));
            Material strap = GetEquipmentMaterial(new Color(0.16f, 0.17f, 0.14f));
            AddEquipmentPart(leg, side + "_KNEE_PAD_SHELL", PrimitiveType.Sphere,
                new Vector3(0f, 0.02f, 0.075f), new Vector3(0.15f, 0.16f, 0.055f), pad);
            AddEquipmentPart(leg, side + "_KNEE_PAD_UPPER_STRAP", PrimitiveType.Cube,
                new Vector3(0f, 0.075f, 0.035f), new Vector3(0.16f, 0.025f, 0.025f), strap);
            AddEquipmentPart(leg, side + "_KNEE_PAD_LOWER_STRAP", PrimitiveType.Cube,
                new Vector3(0f, -0.055f, 0.035f), new Vector3(0.16f, 0.025f, 0.025f), strap);
        }

        private void ClearEquipmentVisuals()
        {
            for (int i = 0; i < equipmentVisuals.Count; i++)
            {
                GameObject visual = equipmentVisuals[i];
                if (visual == null) continue;
                MeshFilter filter = visual.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null &&
                    filter.sharedMesh.name.StartsWith("Combined_FieldKit_"))
                    Destroy(filter.sharedMesh);
                Destroy(visual);
            }
            equipmentVisuals.Clear();
        }

        private void AddEquipmentPart(Transform bone, string partName, PrimitiveType shape,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = CreateCustomVisualPart(bone, partName, localPosition,
                localScale, material);
            equipmentVisuals.Add(part);
        }

        private static GameObject CreateCustomVisualPart(Transform parent, string partName,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            if (parent == null) return null;
            GameObject part = new GameObject(partName);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;
            Mesh mesh = partName.Contains("TAPE") ? BuildVisualBandMesh() :
                partName.Contains("HELMET") ? BuildVisualHelmetMesh() : BuildVisualRoundedMesh();
            mesh.name = partName + "_CUSTOM_MESH";
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return part;
        }

        private static Mesh BuildVisualRoundedMesh()
        {
            const int divisions = 5;
            const float half = 0.5f;
            const float bevel = 0.13f;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            AddFace(Vector3.right, Vector3.up, Vector3.forward);
            AddFace(Vector3.left, Vector3.forward, Vector3.up);
            AddFace(Vector3.up, Vector3.forward, Vector3.right);
            AddFace(Vector3.down, Vector3.right, Vector3.forward);
            AddFace(Vector3.forward, Vector3.right, Vector3.up);
            AddFace(Vector3.back, Vector3.up, Vector3.right);
            Mesh mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            void AddFace(Vector3 normal, Vector3 axisU, Vector3 axisV)
            {
                int start = vertices.Count;
                for (int y = 0; y <= divisions; y++)
                for (int x = 0; x <= divisions; x++)
                {
                    Vector3 p = normal * half + axisU * (-half + x / (float)divisions) +
                        axisV * (-half + y / (float)divisions);
                    Vector3 inner = new Vector3(Mathf.Clamp(p.x, -half + bevel, half - bevel),
                        Mathf.Clamp(p.y, -half + bevel, half - bevel),
                        Mathf.Clamp(p.z, -half + bevel, half - bevel));
                    Vector3 delta = p - inner;
                    vertices.Add(inner + (delta.sqrMagnitude > 0.000001f ? delta.normalized * bevel : Vector3.zero));
                }
                for (int y = 0; y < divisions; y++)
                for (int x = 0; x < divisions; x++)
                {
                    int a = start + y * (divisions + 1) + x;
                    int b = a + 1, d = a + divisions + 1, e = d + 1;
                    triangles.Add(a); triangles.Add(b); triangles.Add(d);
                    triangles.Add(b); triangles.Add(e); triangles.Add(d);
                }
            }
        }

        private static Mesh BuildVisualHelmetMesh()
        {
            const int segments = 24, rings = 7;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int ring = 0; ring <= rings; ring++)
            {
                float angle = ring / (float)rings * Mathf.PI * 0.5f;
                float radius = Mathf.Cos(angle) * 0.5f;
                float height = Mathf.Sin(angle) * 0.5f;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius));
                }
            }
            for (int ring = 0; ring < rings; ring++)
            for (int i = 0; i < segments; i++)
            {
                int a = ring * (segments + 1) + i, b = a + 1;
                int d = a + segments + 1, e = d + 1;
                triangles.Add(a); triangles.Add(d); triangles.Add(b);
                triangles.Add(b); triangles.Add(d); triangles.Add(e);
            }
            Mesh mesh = new Mesh();
            mesh.name = "SHAPED_BALLISTIC_HELMET_SHELL";
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildVisualBandMesh()
        {
            const int segments = 24;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int ring = 0; ring < 4; ring++)
            {
                float radius = ring < 2 ? 0.5f : 0.43f;
                float y = ring == 0 || ring == 3 ? 0.5f : -0.5f;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                }
            }
            int stride = segments + 1;
            for (int i = 0; i < segments; i++)
            {
                int ot = i, otN = i + 1;
                int ob = stride + i, obN = ob + 1;
                int ib = 2 * stride + i, ibN = ib + 1;
                int it = 3 * stride + i, itN = it + 1;

                // Outside, inside, top and bottom surfaces have correct outward normals.
                triangles.Add(ot); triangles.Add(otN); triangles.Add(ob);
                triangles.Add(otN); triangles.Add(obN); triangles.Add(ob);

                triangles.Add(ib); triangles.Add(it); triangles.Add(ibN);
                triangles.Add(it); triangles.Add(itN); triangles.Add(ibN);

                triangles.Add(ot); triangles.Add(it); triangles.Add(otN);
                triangles.Add(it); triangles.Add(itN); triangles.Add(otN);

                triangles.Add(ob); triangles.Add(obN); triangles.Add(ib);
                triangles.Add(obN); triangles.Add(ibN); triangles.Add(ib);
            }
            Mesh mesh = new Mesh();
            mesh.name = "TAILORED_FACTION_ARM_BAND";
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material GetFactionFabricMaterial(bool zsu, bool webbing, bool multicam = false)
        {
            string pattern = multicam ? "MULTICAM" : (zsu ? "MM14_PIXEL" : "FIELD");
            string key = (zsu ? "ZSU_" : "OPFOR_") + pattern + (webbing ? "_WEBBING" : "_CLOTH");
            if (factionFabricMaterials.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Texture2D texture;
            if (!factionFabricTextures.TryGetValue(key, out texture) || texture == null)
            {
                const int size = 64;
                const int cell = 8;
                texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
                {
                    name = "Runtime_" + key + "_FabricPattern",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Point,
                    anisoLevel = 1
                };

                Color[] palette = zsu && !multicam
                    ? new[] {
                        new Color(0.20f, 0.27f, 0.16f), new Color(0.34f, 0.37f, 0.22f),
                        new Color(0.11f, 0.17f, 0.12f), new Color(0.43f, 0.40f, 0.27f),
                        new Color(0.16f, 0.22f, 0.20f)
                    }
                    : zsu
                        ? new[] {
                            new Color(0.27f, 0.31f, 0.20f), new Color(0.39f, 0.35f, 0.23f),
                            new Color(0.16f, 0.20f, 0.14f), new Color(0.48f, 0.43f, 0.30f),
                            new Color(0.22f, 0.26f, 0.20f)
                        }
                        : multicam
                            ? new[] {
                                new Color(0.28f, 0.29f, 0.20f), new Color(0.42f, 0.34f, 0.23f),
                                new Color(0.17f, 0.20f, 0.15f), new Color(0.50f, 0.42f, 0.29f),
                                new Color(0.23f, 0.25f, 0.18f)
                            }
                            : new[] {
                                new Color(0.24f, 0.25f, 0.17f), new Color(0.36f, 0.31f, 0.20f),
                                new Color(0.13f, 0.16f, 0.12f), new Color(0.43f, 0.37f, 0.25f),
                                new Color(0.20f, 0.22f, 0.16f)
                            };

                Color[] pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int gx = x / cell;
                        int gy = y / cell;
                        int hash = ((gx * 73856093) ^ (gy * 19349663) ^ (zsu ? 83492791 : 297121507)) & 0x7fffffff;
                        int index;
                        if (zsu && !multicam)
                        {
                            // Small, hard-edged pixel blocks approximate MM-14 fabric scale.
                            index = ((hash ^ ((x / 2) * 83492791) ^ ((y / 2) * 297121507)) & 0x7fffffff) % palette.Length;
                        }
                        else
                        {
                            // Larger irregular patches produce the woodland/multicam family.
                            int patchScale = webbing ? 17 : 13;
                            int patchX = (x + ((gy * 5 + gx * 3) % 11)) / patchScale;
                            int patchY = (y + ((gx * 7 + gy * 2) % 9)) / patchScale;
                            index = ((hash ^ (patchX * 15485863) ^ (patchY * 32452843)) & 0x7fffffff) % palette.Length;
                        }
                        pixels[y * size + x] = palette[index];
                    }
                }
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                factionFabricTextures[key] = texture;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader)
            {
                name = "Faction_Fabric_" + key,
                color = Color.white,
                mainTexture = texture,
                mainTextureScale = multicam
                    ? (webbing ? new Vector2(0.45f, 0.45f) : new Vector2(0.8f, 0.8f))
                    : (webbing ? new Vector2(0.22f, 0.22f) : new Vector2(0.45f, 0.45f)),
                enableInstancing = true
            };
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.12f);
            factionFabricMaterials[key] = material;
            return material;
        }

        private static Material GetEquipmentMaterial(Color color)
        {
            string key = ColorUtility.ToHtmlStringRGB(color);
            if (!equipmentMaterials.TryGetValue(key, out Material material) || material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader) { name = "FieldKit_" + key, color = color,
                    enableInstancing = true };
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.08f);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.16f);
                equipmentMaterials[key] = material;
            }
            return material;
        }

        public void PlayWeaponMechanismShot()
        {
            if (activeWeapon == null) return;
            WeaponMechanismAnimator mechanism = activeWeapon.GetComponent<WeaponMechanismAnimator>();
            if (mechanism != null) mechanism.PlayShot();

            // CasingEjector is attached when the selected weapon model is equipped.
            // Trigger it on the same replicated shot event as the mechanism animation;
            // the component itself handles local-camera distance and pooled physics.
            WeaponCasingEjector casingEjector = activeWeapon.GetComponent<WeaponCasingEjector>();
            if (casingEjector != null) casingEjector.Eject();
        }

        public void PlayWeaponMechanismReload()
        {
            if (activeWeapon == null) return;
            WeaponMechanismAnimator mechanism = activeWeapon.GetComponent<WeaponMechanismAnimator>();
            if (mechanism != null) mechanism.PlayReload();
        }

        private void AttachWeapon()
        {
            if (activeWeapon != null) Destroy(activeWeapon);
            activeWeapon = null;
            muzzleFlashVisual = null;
            if (activeVisual == null) return;
            InfantryWeaponClass selected = weapon != null
                ? weapon.SelectedWeapon : InfantryWeaponClass.AssaultRifle;
            GameObject selectedModel = selected == InfantryWeaponClass.Marksman ? marksmanModel :
                selected == InfantryWeaponClass.Shotgun ? shotgunModel :
                selected == InfantryWeaponClass.MakarovPM ? pistolModel : rifleModel;
            if (selectedModel == null) return;
            Transform socket = FindWeaponSocket(activeVisual.transform);
            if (socket == null)
            {
                Debug.LogWarning("No right-hand bone found on soldier model; rifle visual was not attached.", activeVisual);
                return;
            }

            activeWeapon = Instantiate(selectedModel, socket, false);
            activeWeapon.name = selected + "_VISUAL";
            WeaponMechanismAnimator mechanism = activeWeapon.GetComponent<WeaponMechanismAnimator>();
            if (mechanism == null) mechanism = activeWeapon.AddComponent<WeaponMechanismAnimator>();
            mechanism.Configure(selected);
            weaponRecoilOffset = Vector3.zero;
            weaponRecoilRotation = Quaternion.identity;
            activeWeapon.transform.localPosition = weaponLocalPosition;
            activeWeapon.transform.localRotation = Quaternion.Euler(weaponLocalEulerAngles);
            activeWeapon.transform.localScale = weaponLocalScale;
            Transform muzzleSocket = CreateWeaponMuzzleSocket(activeWeapon.transform);
            if (IsServer && weapon != null && muzzleSocket != null)
                weapon.SetServerMuzzle(muzzleSocket);
            AttachWeaponSight(activeWeapon.transform, selected);
            activeWeapon.AddComponent<WeaponCasingEjector>();
        }

        private static Transform CreateWeaponMuzzleSocket(Transform weaponRoot)
        {
            if (weaponRoot == null) return null;

            // Prefer an authored muzzle node when the imported weapon provides one.
            // The assault-rifle and shotgun GLBs include this socket explicitly.
            foreach (Transform child in weaponRoot.GetComponentsInChildren<Transform>(true))
            {
                if (child == weaponRoot) continue;
                string nodeName = child.name.Replace("_", "").Replace("-", "")
                    .Replace(" ", "").ToLowerInvariant();
                if (nodeName == "muzzle" || nodeName == "muzzlepoint" ||
                    nodeName == "muzzleflash" || nodeName == "barrelend")
                    return child;
            }

            Bounds localBounds = new Bounds(Vector3.zero, new Vector3(0.12f, 0.12f, 0.55f));
            bool hasBounds = false;
            Renderer[] renderers = weaponRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                Bounds world = renderer.bounds;
                Vector3 center = world.center;
                Vector3 extents = world.extents;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = center + new Vector3(
                        (corner & 1) == 0 ? -extents.x : extents.x,
                        (corner & 2) == 0 ? -extents.y : extents.y,
                        (corner & 4) == 0 ? -extents.z : extents.z);
                    Vector3 local = weaponRoot.InverseTransformPoint(point);
                    if (!hasBounds)
                    {
                        localBounds = new Bounds(local, Vector3.zero);
                        hasBounds = true;
                    }
                    else localBounds.Encapsulate(local);
                }
            }

            // Imported weapon meshes in this project use local +Z as the barrel
            // direction. Keep a conservative fallback for assets with no renderers.
            Vector3 muzzlePosition = hasBounds
                ? new Vector3(localBounds.center.x, localBounds.center.y, localBounds.max.z + 0.035f)
                : new Vector3(0f, 0f, 0.42f);
            GameObject socket = new GameObject("SERVER_WEAPON_MUZZLE");
            socket.transform.SetParent(weaponRoot, false);
            socket.transform.localPosition = muzzlePosition;
            socket.transform.localRotation = Quaternion.identity;
            return socket.transform;
        }

        private void AttachWeaponSight(Transform weaponRoot, InfantryWeaponClass weaponClass)
        {
            if (weaponRoot == null) return;

            // Derive the optic position from the imported weapon mesh bounds so the
            // sight follows different rifle/marksman/shotgun models without fixed asset offsets.
            Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            Renderer[] renderers = weaponRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer source = renderers[i];
                if (source == null) continue;
                Bounds world = source.bounds;
                Vector3 c = world.center;
                Vector3 e = world.extents;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = c + new Vector3(
                        (corner & 1) == 0 ? -e.x : e.x,
                        (corner & 2) == 0 ? -e.y : e.y,
                        (corner & 4) == 0 ? -e.z : e.z);
                    Vector3 local = weaponRoot.InverseTransformPoint(point);
                    if (!hasBounds) { bounds = new Bounds(local, Vector3.zero); hasBounds = true; }
                    else bounds.Encapsulate(local);
                }
            }

            float width = hasBounds ? Mathf.Max(0.08f, bounds.size.x) : 0.18f;
            float length = hasBounds ? Mathf.Max(0.25f, bounds.size.z) : 0.75f;
            float top = hasBounds ? bounds.max.y : 0.08f;
            float centerZ = hasBounds ? bounds.center.z : 0f;
            float opticZ = centerZ + length * (weaponClass == InfantryWeaponClass.Marksman ? 0.04f : 0.12f);
            float scale = Mathf.Clamp(width / 0.22f, 0.65f, 1.35f);

            Material rail = GetWeaponDetailMaterial(new Color(0.055f, 0.062f, 0.055f), 0.32f);
            Material housing = GetWeaponDetailMaterial(new Color(0.09f, 0.105f, 0.09f), 0.48f);
            Material glass = GetWeaponDetailMaterial(new Color(0.12f, 0.28f, 0.31f, 0.78f), 0.82f);
            Material emitter = GetWeaponDetailMaterial(new Color(0.68f, 0.12f, 0.08f), 0.24f);

            AddWeaponSightPart(weaponRoot, "OPTIC_PICATINNY_RAIL", PrimitiveType.Cube,
                new Vector3(0f, top + 0.012f * scale, opticZ),
                new Vector3(width * 0.34f, 0.024f * scale, length * 0.20f), rail);

            if (weaponClass == InfantryWeaponClass.Marksman)
            {
                float tubeRadius = 0.043f * scale;
                float tubeLength = Mathf.Clamp(length * 0.20f, 0.13f, 0.23f);
                float sightY = top + 0.075f * scale;
                AddWeaponSightPart(weaponRoot, "MARKSMAN_SCOPE_TUBE", PrimitiveType.Cylinder,
                    new Vector3(0f, sightY, opticZ), new Vector3(tubeRadius, tubeLength * 0.5f, tubeRadius),
                    housing, Quaternion.Euler(90f, 0f, 0f));
                AddWeaponSightPart(weaponRoot, "SCOPE_OBJECTIVE_LENS", PrimitiveType.Cylinder,
                    new Vector3(0f, sightY, opticZ + tubeLength * 0.48f),
                    new Vector3(tubeRadius * 0.82f, 0.008f, tubeRadius * 0.82f), glass,
                    Quaternion.Euler(90f, 0f, 0f));
                AddWeaponSightPart(weaponRoot, "SCOPE_EYPIECE_LENS", PrimitiveType.Cylinder,
                    new Vector3(0f, sightY, opticZ - tubeLength * 0.48f),
                    new Vector3(tubeRadius * 0.72f, 0.008f, tubeRadius * 0.72f), glass,
                    Quaternion.Euler(90f, 0f, 0f));
                AddWeaponSightPart(weaponRoot, "SCOPE_TURRET", PrimitiveType.Cylinder,
                    new Vector3(0f, sightY + tubeRadius, opticZ),
                    new Vector3(tubeRadius * 0.42f, 0.018f, tubeRadius * 0.42f), rail);
            }
            else if (weaponClass == InfantryWeaponClass.MakarovPM)
            {
                // Compact iron sights are modeled as front and rear posts on the slide.
                float sightY = top + 0.025f * scale;
                AddWeaponSightPart(weaponRoot, "PISTOL_REAR_SIGHT", PrimitiveType.Cube,
                    new Vector3(0f, sightY, opticZ - length * 0.10f),
                    new Vector3(0.055f * scale, 0.025f * scale, 0.025f * scale), rail);
                AddWeaponSightPart(weaponRoot, "PISTOL_FRONT_SIGHT", PrimitiveType.Cube,
                    new Vector3(0f, sightY, opticZ + length * 0.13f),
                    new Vector3(0.025f * scale, 0.035f * scale, 0.025f * scale), emitter);
            }
            else if (weaponClass == InfantryWeaponClass.Shotgun)
            {
                float sightY = top + 0.055f * scale;
                AddWeaponSightPart(weaponRoot, "SHOTGUN_GHOST_RING_BASE", PrimitiveType.Cube,
                    new Vector3(0f, sightY - 0.02f * scale, opticZ),
                    new Vector3(0.045f * scale, 0.035f * scale, 0.055f * scale), rail);
                AddWeaponSightPart(weaponRoot, "SHOTGUN_GHOST_RING", PrimitiveType.Cylinder,
                    new Vector3(0f, sightY + 0.012f * scale, opticZ),
                    new Vector3(0.035f * scale, 0.008f * scale, 0.035f * scale), housing);
                AddWeaponSightPart(weaponRoot, "SHOTGUN_FRONT_BEAD", PrimitiveType.Sphere,
                    new Vector3(0f, top + 0.025f * scale, opticZ + length * 0.28f),
                    Vector3.one * (0.018f * scale), emitter);
            }
            else
            {
                float sightY = top + 0.065f * scale;
                AddWeaponSightPart(weaponRoot, "RED_DOT_SIGHT_HOUSING", PrimitiveType.Cube,
                    new Vector3(0f, sightY, opticZ),
                    new Vector3(0.105f * scale, 0.075f * scale, 0.12f * scale), housing);
                AddWeaponSightPart(weaponRoot, "RED_DOT_FRONT_LENS", PrimitiveType.Cube,
                    new Vector3(0f, sightY, opticZ + 0.062f * scale),
                    new Vector3(0.075f * scale, 0.048f * scale, 0.006f * scale), glass);
                AddWeaponSightPart(weaponRoot, "RED_DOT_REAR_LENS", PrimitiveType.Cube,
                    new Vector3(0f, sightY, opticZ - 0.062f * scale),
                    new Vector3(0.075f * scale, 0.048f * scale, 0.006f * scale), glass);
                AddWeaponSightPart(weaponRoot, "RED_DOT_EMITTER", PrimitiveType.Sphere,
                    new Vector3(0f, sightY, opticZ - 0.02f * scale),
                    Vector3.one * (0.008f * scale), emitter);
            }
        }

        private static void AddWeaponSightPart(Transform parent, string name, PrimitiveType shape,
            Vector3 localPosition, Vector3 localScale, Material material, Quaternion? rotation = null)
        {
            GameObject part = CreateCustomVisualPart(parent, name, localPosition, localScale, material);
            if (part != null && rotation.HasValue) part.transform.localRotation = rotation.Value;
            MeshRenderer renderer = part != null ? part.GetComponent<MeshRenderer>() : null;
            if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Material GetWeaponDetailMaterial(Color color, float smoothness)
        {
            string key = ColorUtility.ToHtmlStringRGBA(color) + "_" + smoothness.ToString("0.00");
            if (!weaponDetailMaterials.TryGetValue(key, out Material material) || material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader)
                {
                    name = "WeaponDetail_" + key,
                    color = color,
                    enableInstancing = true
                };
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.28f);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
                if (material.HasProperty("_Surface") && color.a < 0.99f)
                {
                    material.SetFloat("_Surface", 1f);
                    material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_ZWrite", 0);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                weaponDetailMaterials[key] = material;
            }
            return material;
        }

        private static Transform FindWeaponSocket(Transform root)
        {
            string[] accepted =
            {
                "righthand", "right_hand", "hand_r", "hand.r", "handr",
                "mixamorig:righthand", "mixamorig_right hand", "rightwrist", "wrist_r"
            };
            foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.Replace(" ", "").ToLowerInvariant();
                foreach (string candidate in accepted)
                    if (name.Contains(candidate.Replace(" ", ""))) return bone;
            }
            return null;
        }

        public void PlayWeaponMuzzleFlash()
        {
            if (activeWeapon == null) return;

            InfantryWeaponClass selected = weapon != null
                ? weapon.SelectedWeapon : InfantryWeaponClass.AssaultRifle;
            float recoilDistance = selected == InfantryWeaponClass.Marksman ? 0.095f :
                selected == InfantryWeaponClass.Shotgun ? 0.105f :
                selected == InfantryWeaponClass.MakarovPM ? 0.045f : 0.065f;
            float recoilAngle = selected == InfantryWeaponClass.Marksman ? 5.2f :
                selected == InfantryWeaponClass.Shotgun ? 6.2f :
                selected == InfantryWeaponClass.MakarovPM ? 2.8f : 3.6f;
            weaponRecoilOffset += Quaternion.Euler(weaponLocalEulerAngles) *
                (Vector3.back * recoilDistance);
            weaponRecoilOffset = Vector3.ClampMagnitude(weaponRecoilOffset, recoilDistance * 1.65f);
            weaponRecoilRotation *= Quaternion.Euler(-recoilAngle, 0f, 0f);

            WeaponCasingEjector casingEjector = activeWeapon.GetComponent<WeaponCasingEjector>();
            if (casingEjector != null) casingEjector.Eject();
            if (muzzleFlashVisual == null)
            {
                // Resolve the muzzle offset once per weapon model. Recomputing all
                // renderer bounds on every automatic-fire tick is needless CPU work.
                Renderer[] renderers = activeWeapon.GetComponentsInChildren<Renderer>(true);
                Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
                bool hasBounds = false;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    Bounds world = renderers[i].bounds;
                    Vector3 center = world.center;
                    Vector3 extents = world.extents;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 point = center + new Vector3(
                            (corner & 1) == 0 ? -extents.x : extents.x,
                            (corner & 2) == 0 ? -extents.y : extents.y,
                            (corner & 4) == 0 ? -extents.z : extents.z);
                        Vector3 local = activeWeapon.transform.InverseTransformPoint(point);
                        if (!hasBounds) { bounds = new Bounds(local, Vector3.zero); hasBounds = true; }
                        else bounds.Encapsulate(local);
                    }
                }
                muzzleFlashVisual = CreateCustomVisualPart(activeWeapon.transform, "WEAPON_MUZZLE_FLASH",
                    new Vector3(0f, hasBounds ? bounds.center.y : 0.04f,
                        hasBounds ? bounds.max.z + 0.045f : 0.42f),
                    new Vector3(0.055f, 0.055f, 0.14f), GetWeaponDetailMaterial(new Color(1f, 0.55f, 0.08f), 0.1f));
            }
            Renderer renderer = muzzleFlashVisual.GetComponent<Renderer>();
            if (muzzleFlashMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    muzzleFlashMaterial = new Material(shader)
                    {
                        name = "Shared_Weapon_MuzzleFlash",
                        color = new Color(1f, 0.55f, 0.16f, 1f),
                        enableInstancing = true
                    };
                }
            }
            if (muzzleFlashMaterial != null)
                renderer.sharedMaterial = muzzleFlashMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            muzzleFlashVisual.SetActive(true);
            CancelInvoke(nameof(HideMuzzleFlash));
            Invoke(nameof(HideMuzzleFlash), 0.055f);
        }

        private void HideMuzzleFlash()
        {
            if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
        }

        private void ApplyReplicatedAnimation()
        {
            // A host is both server and client and must animate its locally rendered soldier.
            // Dedicated headless servers skip Animator work to avoid unnecessary presentation cost.
            if (activeAnimator == null || (IsServer && !IsClient)) return;
            activeAnimator.SetFloat("MoveSpeed", replicatedMoveSpeed.Value, 0.12f, Time.deltaTime);
            activeAnimator.SetBool("Grounded", replicatedGrounded.Value);
            activeAnimator.SetInteger("Stance", replicatedStance.Value);
        }

        public void SetFirstPersonView(bool enabled)
        {
            firstPersonView = enabled;
            if (activeVisual == null) return;
            Renderer[] renderers = activeVisual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                bool weaponPart = activeWeapon != null &&
                    (renderer.transform == activeWeapon.transform || renderer.transform.IsChildOf(activeWeapon.transform));
                bool firstPersonArm = enabled && IsFirstPersonArmRenderer(renderer);
                renderer.enabled = enabled ? (weaponPart || firstPersonArm) : true;
            }
        }

        private static bool IsFirstPersonArmRenderer(Renderer renderer)
        {
            if (renderer == null) return false;
            string objectName = renderer.name.ToLowerInvariant();
            if (objectName.Contains("arm") || objectName.Contains("hand") ||
                objectName.Contains("glove") || objectName.Contains("forearm"))
                return true;

            Transform current = renderer.transform;
            int depth = 0;
            while (current != null && depth++ < 8)
            {
                string boneName = current.name.ToLowerInvariant().Replace(" ", "").Replace("_", "");
                bool left = boneName.Contains("left") || boneName.EndsWith("l");
                bool right = boneName.Contains("right") || boneName.EndsWith("r");
                bool arm = boneName.Contains("arm") || boneName.Contains("hand") ||
                    boneName.Contains("wrist") || boneName.Contains("elbow");
                if ((left || right) && arm) return true;
                current = current.parent;
            }
            return false;
        }

        private void RefreshVisual()
        {
            if (!IsSpawned || factionIdentity == null) return;

            GameObject[] roster = factionIdentity.Faction == CombatFaction.ZSU ? zsuVariants : occupierVariants;
            GameObject prefab;
            if (BodyType == SoldierBodyType.Female)
            {
                // Keep dedicated female body models until matching expanded female
                // roster variants are available; do not substitute a male rig.
                prefab = factionIdentity.Faction == CombatFaction.ZSU ? zsuFemale : occupierFemale;
            }
            else
            {
                prefab = roster != null && roster.Length > 0 &&
                    appearanceVariant.Value < roster.Length ? roster[appearanceVariant.Value] :
                    (factionIdentity.Faction == CombatFaction.ZSU ? zsuMale : occupierMale);
            }

            if (activeVisual != null) Destroy(activeVisual);
            activeVisual = null;
            activeWeapon = null;
            activeAnimator = null;

            if (prefab == null)
            {
                Debug.LogWarning("Soldier visual is not assigned for " + factionIdentity.Faction +
                    " / " + BodyType + ". Import and assign a licensed rigged soldier model; no capsule fallback is used.", this);
                return;
            }

            activeVisual = Instantiate(prefab, visualRoot, false);
            activeVisual.name = "SoldierVisual_" + factionIdentity.Faction + "_" + BodyType;
            camouflageVisual = activeVisual.GetComponent<CamouflageSuitVisual>();
            if (camouflageVisual == null) camouflageVisual = activeVisual.AddComponent<CamouflageSuitVisual>();
            if (accountCosmetics != null && accountCosmetics.IsProfileLoaded)
                camouflageVisual.SetSuit(accountCosmetics.EquippedCamouflageSuit);
            else if (camouflageShop != null)
                camouflageVisual.SetSuit((byte)camouflageShop.EquippedSuit);
            activeVisual.transform.localPosition = localPosition;
            activeVisual.transform.localRotation = Quaternion.Euler(localEulerAngles);
            displayedLean = 0f;
            activeVisual.transform.localScale = localScale;
            activeAnimator = activeVisual.GetComponentInChildren<Animator>(true);
            ApplyFactionUniformMaterial();
            AttachFactionTape();
            AttachFieldEquipment();
            AttachBranchInsignia();
            ApplyFacialHair(accountCosmetics != null ? (byte)accountCosmetics.EquippedHair : 0);
            AttachWeapon();
            if (firstPersonView) SetFirstPersonView(true);
            if (activeAnimator != null)
            {
                activeAnimator.applyRootMotion = false;
                if (soldierAnimatorController != null)
                    activeAnimator.runtimeAnimatorController = soldierAnimatorController;
            }

            ThirdPersonMotor motor = GetComponent<ThirdPersonMotor>();
            if (motor != null) motor.SetAnimator(activeAnimator);

            if (activeAnimator == null)
                Debug.LogError("Assigned soldier model has no Animator: " + prefab.name, prefab);
            else
                ApplyReplicatedAnimation();
        }
    }
}
