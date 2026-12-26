#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor.Animations;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Items;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Creates a complete network player prefab wiring the existing gameplay scripts.
    /// Imports the four free rigged GLB variants supplied by the CI asset step and assigns them to the visual slots.
    /// The prefab generator fails validation later if any model or locomotion clips are unavailable.
    /// </summary>
    public static class NetworkPlayerPrefabBuilder
    {
        private const string Folder = "Assets/Game/Prefabs";
        private const string Path = Folder + "/NetworkSoldierPlayer.prefab";

        public static GameObject BuildOrUpdate()
        {
            ConfigureCombatAudioImports();
            if (!AssetDatabase.IsValidFolder("Assets/Game"))
                AssetDatabase.CreateFolder("Assets", "Game");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Game", "Prefabs");

            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            GameObject zsuMaleModel = LoadModel("InfantrySoldier.glb");
            GameObject zsuFemaleModel = LoadModel("CombatMedic.glb");
            GameObject occupierMaleModel = LoadModel("RadioOperator.glb");
            GameObject occupierFemaleModel = LoadModel("JungleScout.glb");
            string[] rosterFiles =
            {
                "InfantrySoldier.glb", "WinterSoldier.glb", "DesertSoldier.glb",
                "CombatMedic.glb", "TankCrewman.glb", "MilitaryPilot.glb",
                "RadioOperator.glb", "FieldOfficer.glb", "Paratrooper.glb",
                "JungleScout.glb", "NavySailor.glb", "CombatEngineer.glb"
            };
            GameObject[] rosterModels = rosterFiles.Select(LoadModel).ToArray();
            Material[] factionUniforms = FactionUniformMaterialBuilder.BuildAll();
            GameObject rifleModel = LoadModel("Weapons/AssaultRifle.glb");
            GameObject marksmanModel = LoadModel("Weapons/DesignatedMarksmanRifle.glb");
            GameObject shotgunModel = LoadModel("Weapons/PumpShotgun.glb");
            GameObject pistolModel = BuildMakarovPMModel();
            RuntimeAnimatorController animatorController =
                BuildSoldierAnimatorController("InfantrySoldier.glb");
            var root = new GameObject("NetworkSoldierPlayer");
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();

            var character = root.AddComponent<CharacterController>();
            character.height = 1.82f;
            character.radius = 0.38f;
            character.center = new Vector3(0f, 0.91f, 0f);
            character.slopeLimit = 48f;
            character.stepOffset = 0.32f;
            character.skinWidth = 0.035f;

            root.AddComponent<FactionIdentity>();
            CombatHealth health = root.AddComponent<CombatHealth>();
            SetBool(health, "destroyOnDeath", false);

            ThirdPersonMotor motor = root.AddComponent<ThirdPersonMotor>();
            root.AddComponent<GroundImprintTrail>();
            var modelRoot = new GameObject("MODEL_ROOT");
            modelRoot.transform.SetParent(root.transform, false);
            modelRoot.transform.localPosition = Vector3.zero;

            NetworkSoldierVisuals visuals = root.AddComponent<NetworkSoldierVisuals>();
            root.AddComponent<SoldierFootstepAudio>();
            SetObject(visuals, "visualRoot", modelRoot.transform);
            SetObject(visuals, "zsuMale", zsuMaleModel);
            SetObject(visuals, "zsuFemale", zsuFemaleModel);
            SetObject(visuals, "occupierMale", occupierMaleModel);
            SetObject(visuals, "occupierFemale", occupierFemaleModel);
            SetObjects(visuals, "zsuVariants", rosterModels);
            SetObjects(visuals, "occupierVariants", rosterModels);
            SetObject(visuals, "zsuPixelMaterial", factionUniforms[0]);
            SetObject(visuals, "zsuMulticamMaterial", factionUniforms[1]);
            SetObject(visuals, "occupierFieldMaterial", factionUniforms[2]);
            SetObject(visuals, "occupierMulticamMaterial", factionUniforms[3]);
            SetObject(visuals, "soldierAnimatorController", animatorController);
            SetObject(visuals, "rifleModel", rifleModel);
            SetObject(visuals, "marksmanModel", marksmanModel);
            SetObject(visuals, "shotgunModel", shotgunModel);
            SetObject(visuals, "pistolModel", pistolModel);

            // Preserve user-assigned models and offsets when the scene generator is rerun.
            if (existingPrefab != null)
            {
                NetworkSoldierVisuals oldVisuals = existingPrefab.GetComponent<NetworkSoldierVisuals>();
                if (oldVisuals != null)
                {
                    var oldSerialized = new SerializedObject(oldVisuals);
                    var newSerialized = new SerializedObject(visuals);
                    foreach (string slot in new[] { "zsuMale", "zsuFemale", "occupierMale", "occupierFemale" })
                    {
                        Object oldModel = oldSerialized.FindProperty(slot).objectReferenceValue;
                        if (oldModel != null) newSerialized.FindProperty(slot).objectReferenceValue = oldModel;
                    }
                    Object oldController = oldSerialized.FindProperty("soldierAnimatorController").objectReferenceValue;
                    if (oldController != null)
                        newSerialized.FindProperty("soldierAnimatorController").objectReferenceValue = oldController;
                    Object oldRifle = oldSerialized.FindProperty("rifleModel").objectReferenceValue;
                    if (oldRifle != null)
                        newSerialized.FindProperty("rifleModel").objectReferenceValue = oldRifle;
                    Object oldMarksman = oldSerialized.FindProperty("marksmanModel").objectReferenceValue;
                    if (oldMarksman != null)
                        newSerialized.FindProperty("marksmanModel").objectReferenceValue = oldMarksman;
                    Object oldShotgun = oldSerialized.FindProperty("shotgunModel").objectReferenceValue;
                    if (oldShotgun != null)
                        newSerialized.FindProperty("shotgunModel").objectReferenceValue = oldShotgun;
                    Object oldPistol = oldSerialized.FindProperty("pistolModel").objectReferenceValue;
                    if (oldPistol != null)
                        newSerialized.FindProperty("pistolModel").objectReferenceValue = oldPistol;
                    newSerialized.FindProperty("localPosition").vector3Value =
                        oldSerialized.FindProperty("localPosition").vector3Value;
                    newSerialized.FindProperty("localEulerAngles").vector3Value =
                        oldSerialized.FindProperty("localEulerAngles").vector3Value;
                    newSerialized.FindProperty("localScale").vector3Value =
                        oldSerialized.FindProperty("localScale").vector3Value;
                    newSerialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            var muzzle = new GameObject("SERVER_RIFLE_MUZZLE");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0.28f, 1.28f, 0.36f);
            NetworkInfantryWeapon weapon = root.AddComponent<NetworkInfantryWeapon>();
            SetObject(weapon, "serverMuzzle", muzzle.transform);
            root.AddComponent<WeaponInputBridge>();
            root.AddComponent<NetworkFactionSelection>();
            root.AddComponent<NetworkPlayerRespawn>();
            root.AddComponent<NetworkRadioTransmitter>();
            root.AddComponent<NetworkRadioVoiceTransport>();
            root.AddComponent<NetworkCamouflageShop>();
            root.AddComponent<NetworkAccountCosmetics>();
            root.AddComponent<NetworkBuildingInterior>();
            root.AddComponent<NetworkConsumableSystem>();
            root.AddComponent<NetworkTacticalHud>();
            NetworkThirdPersonInputRelay relay = root.AddComponent<NetworkThirdPersonInputRelay>();

            var cameraObject = new GameObject("OWNER_THIRD_PERSON_CAMERA");
            cameraObject.transform.SetParent(root.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            cameraData.dithering = true;
            ThermalVisionToggle thermal = cameraObject.AddComponent<ThermalVisionToggle>();
            SetObject(thermal, "thermalShader", Shader.Find("NezlamnyiRubizh/ThermalVision"));
            cameraObject.tag = "MainCamera";
            camera.fieldOfView = 72f;
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 1200f;
            camera.depth = 0f;
            cameraObject.AddComponent<AudioListener>();
            ThirdPersonCameraRig cameraRig = cameraObject.AddComponent<ThirdPersonCameraRig>();

            SetObject(motor, "cameraBasis", cameraObject.transform);
            SetObject(relay, "localCamera", cameraObject.transform);

            NetworkPlayerSetup setup = root.AddComponent<NetworkPlayerSetup>();
            var setupSerialized = new SerializedObject(setup);
            var behaviours = setupSerialized.FindProperty("ownerOnlyBehaviours");
            behaviours.arraySize = 2;
            behaviours.GetArrayElementAtIndex(0).objectReferenceValue = cameraRig;
            behaviours.GetArrayElementAtIndex(1).objectReferenceValue = thermal;
            setupSerialized.FindProperty("playerCamera").objectReferenceValue = camera;
            setupSerialized.FindProperty("audioListener").objectReferenceValue =
                cameraObject.GetComponent<AudioListener>();
            setupSerialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Path);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (prefab == null)
                throw new System.InvalidOperationException("Could not save NetworkSoldierPlayer prefab.");

            Debug.Log("[Nezlamnyi Rubizh] Network player prefab generated. Model slots populated: " +
                (zsuMaleModel != null) + ", " + (zsuFemaleModel != null) + ", " +
                (occupierMaleModel != null) + ", " + (occupierFemaleModel != null) +
                ". Expanded faction roster models loaded: " + rosterModels.Count(model => model != null) +
                "/12. Faction camo materials: " + factionUniforms.Count(material => material != null) +
                "/4. Animator controller: " + (animatorController != null) +
                ". Rifle/DMR/shotgun models: " + (rifleModel != null) + "/" +
                (marksmanModel != null) + "/" + (shotgunModel != null) + "/" + (pistolModel != null) + ".");
            return prefab;
        }


        private static void ConfigureCombatAudioImports()
        {
            const string folder = "Assets/Game/Audio/Resources/CombatAudio";
            if (!AssetDatabase.IsValidFolder(folder)) return;

            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool changed = false;
                if (settings.loadType != AudioClipLoadType.CompressedInMemory)
                {
                    settings.loadType = AudioClipLoadType.CompressedInMemory;
                    changed = true;
                }
                if (settings.compressionFormat != AudioCompressionFormat.Vorbis)
                {
                    settings.compressionFormat = AudioCompressionFormat.Vorbis;
                    changed = true;
                }
                if (Mathf.Abs(settings.quality - 0.65f) > 0.001f)
                {
                    settings.quality = 0.65f;
                    changed = true;
                }
                if (settings.sampleRateSetting != AudioSampleRateSetting.OptimizeSampleRate)
                {
                    settings.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
                    changed = true;
                }
                if (!importer.forceToMono)
                {
                    importer.forceToMono = true;
                    changed = true;
                }
                if (changed)
                {
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }
            }
        }

        private static GameObject BuildMakarovPMModel()
        {
            const string folder = "Assets/Game/Models/Weapons";
            const string path = folder + "/MakarovPM.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var root = new GameObject("Makarov_PM_Visual");
            Material dark = new Material(Shader.Find("Universal Render Pipeline/Lit") ??
                Shader.Find("Standard")) { name = "PM_Blackened_Steel", color = new Color(0.075f, 0.085f, 0.09f) };
            Material grip = new Material(Shader.Find("Universal Render Pipeline/Lit") ??
                Shader.Find("Standard")) { name = "PM_Dark_Grip", color = new Color(0.12f, 0.105f, 0.085f) };
            AddPart(root.transform, "Slide", new Vector3(0f, 0.035f, 0.055f),
                new Vector3(0.105f, 0.065f, 0.31f), dark);
            AddPart(root.transform, "Frame", new Vector3(0f, -0.015f, 0.045f),
                new Vector3(0.095f, 0.045f, 0.25f), dark);
            AddPart(root.transform, "Barrel", new Vector3(0f, 0.027f, 0.205f),
                new Vector3(0.035f, 0.035f, 0.12f), dark);
            AddPart(root.transform, "Grip", new Vector3(0f, -0.115f, -0.035f),
                new Vector3(0.085f, 0.19f, 0.105f), grip, new Vector3(-12f, 0f, 0f));
            AddPart(root.transform, "FrontSight", new Vector3(0f, 0.075f, 0.18f),
                new Vector3(0.025f, 0.018f, 0.025f), dark);
            AddPart(root.transform, "RearSight", new Vector3(0f, 0.075f, -0.085f),
                new Vector3(0.04f, 0.018f, 0.025f), dark);
            AddPart(root.transform, "TriggerGuard", new Vector3(0f, -0.055f, 0.045f),
                new Vector3(0.07f, 0.012f, 0.095f), dark);
            AddPart(root.transform, "Trigger", new Vector3(0f, -0.06f, 0.055f),
                new Vector3(0.018f, 0.045f, 0.018f), dark, new Vector3(12f, 0f, 0f));
            AddPart(root.transform, "Hammer", new Vector3(0f, 0.06f, -0.105f),
                new Vector3(0.032f, 0.042f, 0.022f), dark, new Vector3(0f, 0f, -18f));
            AddPart(root.transform, "SafetyLever", new Vector3(0.054f, 0.057f, -0.105f),
                new Vector3(0.018f, 0.012f, 0.042f), dark, new Vector3(0f, 0f, 18f));
            AddPart(root.transform, "Magazine", new Vector3(0f, -0.178f, -0.035f),
                new Vector3(0.064f, 0.105f, 0.078f), dark, new Vector3(8f, 0f, 0f));
            AddPart(root.transform, "MagazineFloorPlate", new Vector3(0f, -0.232f, -0.035f),
                new Vector3(0.07f, 0.012f, 0.082f), grip);
            AddPart(root.transform, "SlideSerrations_Front", new Vector3(0f, 0.069f, 0.145f),
                new Vector3(0.108f, 0.008f, 0.055f), grip);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab;
        }

        // Weapon sub-parts use authored bevelled meshes instead of cube primitives.
        private static void AddPart(Transform parent, string partName, Vector3 position,
            Vector3 scale, Material material, Vector3 rotation = default)
        {
            GameObject part = new GameObject(partName);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(rotation);
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = BuildWeaponPartMesh();
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Mesh BuildWeaponPartMesh()
        {
            const int divisions = 5;
            const float half = 0.5f, bevel = 0.13f;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            AddFace(Vector3.right, Vector3.up, Vector3.forward);
            AddFace(Vector3.left, Vector3.forward, Vector3.up);
            AddFace(Vector3.up, Vector3.forward, Vector3.right);
            AddFace(Vector3.down, Vector3.right, Vector3.forward);
            AddFace(Vector3.forward, Vector3.right, Vector3.up);
            AddFace(Vector3.back, Vector3.up, Vector3.right);
            Mesh mesh = new Mesh { name = "BEVELLED_WEAPON_COMPONENT" };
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

        private static GameObject LoadModel(string fileName)
        {
            string path = fileName.Contains("/")
                ? "Assets/Game/Models/" + fileName
                : "Assets/Game/Models/Soldiers/" + fileName;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
                Debug.LogWarning("Rigged soldier GLB not imported as a GameObject: " + path);
            return model;
        }

        private static RuntimeAnimatorController BuildSoldierAnimatorController(string modelFile)
        {
            string modelPath = "Assets/Game/Models/Soldiers/" + modelFile;
            if (!System.IO.File.Exists(modelPath)) return null;

            GameObject soldierModel = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            Animator modelAnimator = soldierModel != null
                ? soldierModel.GetComponentInChildren<Animator>(true) : null;
            Avatar soldierAvatar = modelAnimator != null ? modelAnimator.avatar : null;
            if (soldierAvatar == null || !soldierAvatar.isValid || !soldierAvatar.isHuman)
                throw new System.InvalidOperationException(
                    "The base soldier model must import with a valid Humanoid Avatar before locomotion clips can be retargeted: " + modelPath);

            ConfigureAnimationImports(soldierAvatar);
            AnimationClip[] clips = FindAvailableAnimationClips(modelPath);
            AnimationClip idle = FindLocomotionClip(clips,
                new[] { "idle_relaxed", "idle_standing", "idle_neutral", "idle" },
                new[] { "crouch", "lying", "sit", "sword", "zombie", "fight", "talk",
                    "phone", "torch", "water", "folded", "hands", "holding", "leaning" });
            AnimationClip walk = FindLocomotionClip(clips,
                new[] { "walk_forward", "walk" },
                new[] { "crouch", "backward", "sideways", "zombie", "drunk", "robot" });
            if (walk == null)
                walk = FindClip(clips, "walk_carrying");
            AnimationClip run = FindLocomotionClip(clips,
                new[] { "run_sprint", "run_forward", "run" },
                new[] { "crouch", "backward", "sideways", "zombie", "drunk", "robot",
                    "fighting_stance" });
            if (idle == null || walk == null || run == null)
                throw new System.InvalidOperationException(
                    "A standing Idle, forward Walk and Run animation are required; crouched clips cannot substitute. Found: " +
                    string.Join(", ", clips.Select(clip => clip.name)));

            AnimationClip kneel = FindClip(clips, "kneel", "kneeling");
            AnimationClip crouchIdle = FindClip(clips, "idle_crouching", "crouch_idle");
            AnimationClip crouchWalk = FindClip(clips, "walk_crouched_forwards", "crouch_walk");
            if (crouchIdle == null || crouchWalk == null)
                throw new System.InvalidOperationException(
                    "Both a crouched idle and forward crouched walk animation are required; crouched movement cannot silently fall back to standing or an incomplete stance. Found: " +
                    string.Join(", ", clips.Select(clip => clip.name)));
            AnimationClip crouch = crouchIdle;
            AnimationClip prone = FindClip(clips, "prone_idle", "lying_idle", "lie_idle");
            const string folder = "Assets/Game/Animations";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Game", "Animations");
            const string controllerPath = folder + "/SoldierLocomotion.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
                AssetDatabase.DeleteAsset(controllerPath);

            AnimatorController controller =
                AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Stance", AnimatorControllerParameterType.Int);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Revive", AnimatorControllerParameterType.Trigger);

            var blend = new BlendTree
            {
                name = "Soldier_Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MoveSpeed",
                useAutomaticThresholds = false
            };
            blend.AddChild(idle, 0f);
            blend.AddChild(walk, 1f);
            blend.AddChild(run, 1.5f);
            AssetDatabase.AddObjectToAsset(blend, controllerPath);

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState locomotion = stateMachine.AddState("Locomotion");
            locomotion.motion = blend;
            stateMachine.defaultState = locomotion;

            AddStanceState(stateMachine, locomotion, "Kneeling", kneel, (int)SoldierStance.Kneeling);
            Motion crouchMotion = crouch;
            if (crouchIdle != null && crouchWalk != null)
            {
                var crouchBlend = new BlendTree
                {
                    name = "Soldier_Crouch_Locomotion",
                    blendType = BlendTreeType.Simple1D,
                    blendParameter = "MoveSpeed",
                    useAutomaticThresholds = false
                };
                crouchBlend.AddChild(crouchIdle, 0f);
                crouchBlend.AddChild(crouchWalk, 0.6f);
                AssetDatabase.AddObjectToAsset(crouchBlend, controllerPath);
                crouchMotion = crouchBlend;
            }
            AddStanceState(stateMachine, locomotion, "Crouching", crouchMotion, (int)SoldierStance.Crouching);
            AddStanceState(stateMachine, locomotion, "Prone", prone, (int)SoldierStance.Prone);

            AnimationClip hitReaction = FindClip(clips, "hit_to_the_chest", "hit_knockback", "hit_to_the_head");
            AnimationClip deathFall = FindClip(clips, "death_fall_backwards", "death");
            AddHitReactionState(stateMachine, locomotion, hitReaction);
            AddDeathState(stateMachine, locomotion, deathFall);

            Debug.Log("[Nezlamnyi Rubizh] Stance animation clips: kneel=" + (kneel != null) +
                ", crouchIdle=" + (crouchIdle != null) + ", crouchWalk=" + (crouchWalk != null) +
                ", proneIdle=" + (prone != null) +
                ". Missing clips are not replaced with fake poses.");
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void ConfigureAnimationImports(Avatar sourceAvatar)
        {
            const string animationFolder = "Assets/Game/Animations/CC0";
            if (!AssetDatabase.IsValidFolder(animationFolder))
                throw new System.IO.DirectoryNotFoundException(
                    "The licensed CC0 animation package is missing: " + animationFolder);

            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { animationFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                bool changed = false;
                if (!importer.importAnimation)
                {
                    importer.importAnimation = true;
                    changed = true;
                }
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    changed = true;
                }
                if (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther)
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    changed = true;
                }
                if (importer.sourceAvatar != sourceAvatar)
                {
                    importer.sourceAvatar = sourceAvatar;
                    changed = true;
                }

                if (changed)
                    importer.SaveAndReimport();
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static AnimationClip[] FindAvailableAnimationClips(string soldierModelPath)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var found = new System.Collections.Generic.List<AnimationClip>();
            found.AddRange(AssetDatabase.LoadAllAssetsAtPath(soldierModelPath).OfType<AnimationClip>());
            const string animationFolder = "Assets/Game/Animations/CC0";
            if (AssetDatabase.IsValidFolder(animationFolder))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { animationFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    found.AddRange(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>());
                }
            }
            return found.Where(clip => clip != null && !clip.name.StartsWith("__preview__"))
                .GroupBy(clip => clip.name).Select(group => group.First()).ToArray();
        }

        private static AnimationClip FindLocomotionClip(AnimationClip[] clips,
            string[] preferredTerms, string[] excludedTerms)
        {
            foreach (string term in preferredTerms)
            {
                AnimationClip match = clips.FirstOrDefault(clip =>
                {
                    string name = clip.name.ToLowerInvariant();
                    return name.Contains(term) &&
                        !excludedTerms.Any(excluded => name.Contains(excluded));
                });
                if (match != null) return match;
            }
            return null;
        }

        private static AnimationClip FindClip(AnimationClip[] clips, params string[] terms)
        {
            foreach (string term in terms)
            {
                AnimationClip match = clips.FirstOrDefault(clip =>
                    clip.name.IndexOf(term, System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (match != null) return match;
            }
            return null;
        }

        private static void AddStanceState(AnimatorStateMachine machine, AnimatorState locomotion,
            string stateName, Motion motion, int stanceValue)
        {
            if (motion == null)
            {
                Debug.LogWarning("No licensed animation clip found for stance: " + stateName);
                return;
            }
            AnimatorState state = machine.AddState(stateName);
            state.motion = motion;
            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.hasExitTime = false;
            enter.duration = 0.16f;
            enter.AddCondition(AnimatorConditionMode.Equals, stanceValue, "Stance");

            AnimatorStateTransition leave = state.AddTransition(locomotion);
            leave.hasExitTime = false;
            leave.duration = 0.16f;
            leave.AddCondition(AnimatorConditionMode.Equals, (int)SoldierStance.Standing, "Stance");
        }

        private static void AddHitReactionState(AnimatorStateMachine machine,
            AnimatorState locomotion, AnimationClip hitClip)
        {
            if (hitClip == null)
            {
                Debug.LogWarning("No licensed hit-reaction animation clip was found.");
                return;
            }

            AnimatorState hit = machine.AddState("Hit_Reaction");
            hit.motion = hitClip;
            AnimatorStateTransition enter = machine.AddAnyStateTransition(hit);
            enter.hasExitTime = false;
            enter.duration = 0.08f;
            enter.AddCondition(AnimatorConditionMode.If, 0f, "Hit");

            AnimatorStateTransition leave = hit.AddTransition(locomotion);
            leave.hasExitTime = true;
            leave.exitTime = 0.92f;
            leave.duration = 0.12f;
        }

        private static void AddDeathState(AnimatorStateMachine machine,
            AnimatorState locomotion, AnimationClip deathClip)
        {
            if (deathClip == null)
            {
                Debug.LogWarning("No licensed soldier death animation clip was found.");
                return;
            }

            AnimatorState death = machine.AddState("Death_Fall_Backwards");
            death.motion = deathClip;
            AnimatorStateTransition enter = machine.AddAnyStateTransition(death);
            enter.hasExitTime = false;
            enter.duration = 0.1f;
            enter.AddCondition(AnimatorConditionMode.If, 0f, "Death");

            // Death remains visible until the server restores the soldier after respawn.
            AnimatorStateTransition revive = death.AddTransition(locomotion);
            revive.hasExitTime = false;
            revive.duration = 0.18f;
            revive.AddCondition(AnimatorConditionMode.If, 0f, "Revive");
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjects(Object target, string property, Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty array = serialized.FindProperty(property);
            array.arraySize = values != null ? values.Length : 0;
            for (int i = 0; i < array.arraySize; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string property, bool value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
