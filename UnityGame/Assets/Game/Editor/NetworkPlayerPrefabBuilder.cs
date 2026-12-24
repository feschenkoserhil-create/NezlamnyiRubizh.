#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor.Animations;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;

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
            if (!AssetDatabase.IsValidFolder("Assets/Game"))
                AssetDatabase.CreateFolder("Assets", "Game");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Game", "Prefabs");

            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            GameObject zsuMaleModel = LoadModel("InfantrySoldier.glb");
            GameObject zsuFemaleModel = LoadModel("CombatMedic.glb");
            GameObject occupierMaleModel = LoadModel("RadioOperator.glb");
            GameObject occupierFemaleModel = LoadModel("JungleScout.glb");
            GameObject rifleModel = LoadModel("Weapons/AssaultRifle.glb");
            GameObject marksmanModel = LoadModel("Weapons/DesignatedMarksmanRifle.glb");
            GameObject shotgunModel = LoadModel("Weapons/PumpShotgun.glb");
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
            var modelRoot = new GameObject("MODEL_ROOT");
            modelRoot.transform.SetParent(root.transform, false);
            modelRoot.transform.localPosition = Vector3.zero;

            NetworkSoldierVisuals visuals = root.AddComponent<NetworkSoldierVisuals>();
            SetObject(visuals, "visualRoot", modelRoot.transform);
            SetObject(visuals, "zsuMale", zsuMaleModel);
            SetObject(visuals, "zsuFemale", zsuFemaleModel);
            SetObject(visuals, "occupierMale", occupierMaleModel);
            SetObject(visuals, "occupierFemale", occupierFemaleModel);
            SetObject(visuals, "soldierAnimatorController", animatorController);
            SetObject(visuals, "rifleModel", rifleModel);
            SetObject(visuals, "marksmanModel", marksmanModel);
            SetObject(visuals, "shotgunModel", shotgunModel);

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
            root.AddComponent<NetworkTacticalHud>();
            NetworkThirdPersonInputRelay relay = root.AddComponent<NetworkThirdPersonInputRelay>();

            var cameraObject = new GameObject("OWNER_THIRD_PERSON_CAMERA");
            cameraObject.transform.SetParent(root.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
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
            behaviours.arraySize = 1;
            behaviours.GetArrayElementAtIndex(0).objectReferenceValue = cameraRig;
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
                ". Animator controller: " + (animatorController != null) +
                ". Rifle/DMR/shotgun models: " + (rifleModel != null) + "/" +
                (marksmanModel != null) + "/" + (shotgunModel != null) + ".");
            return prefab;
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

            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(modelPath)
                .OfType<AnimationClip>()
                .Where(clip => clip != null && !clip.name.StartsWith("__preview__"))
                .ToArray();
            AnimationClip idle = clips.FirstOrDefault(clip => clip.name.ToLowerInvariant().Contains("idle"));
            AnimationClip walk = clips.FirstOrDefault(clip => clip.name.ToLowerInvariant().Contains("walk"));
            AnimationClip run = clips.FirstOrDefault(clip => clip.name.ToLowerInvariant().Contains("run"));
            if (idle == null || walk == null || run == null)
            {
                Debug.LogWarning("Soldier GLB needs Idle, Walk and Run clips. Found: " +
                    string.Join(", ", clips.Select(clip => clip.name)));
                return null;
            }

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
            AnimatorState state = stateMachine.AddState("Locomotion");
            state.motion = blend;
            stateMachine.defaultState = state;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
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
