#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Creates a complete network player prefab wiring the existing gameplay scripts.
    /// Soldier mesh slots are deliberately left empty until licensed rigged assets are imported.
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
            // Preserve imported/licensed model references when the scene generator is rerun.
            if (existingPrefab != null)
            {
                NetworkSoldierVisuals oldVisuals = existingPrefab.GetComponent<NetworkSoldierVisuals>();
                if (oldVisuals != null)
                {
                    var oldSerialized = new SerializedObject(oldVisuals);
                    foreach (string slot in new[] { "zsuMale", "zsuFemale", "occupierMale", "occupierFemale" })
                        SetObject(visuals, slot, oldSerialized.FindProperty(slot).objectReferenceValue);
                    SetObject(visuals, "visualRoot", modelRoot.transform);
                    var newSerialized = new SerializedObject(visuals);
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

            Debug.Log("[Nezlamnyi Rubizh] Network player prefab created. Add four licensed soldier models to NetworkSoldierVisuals before expecting visible character meshes.");
            return prefab;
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
