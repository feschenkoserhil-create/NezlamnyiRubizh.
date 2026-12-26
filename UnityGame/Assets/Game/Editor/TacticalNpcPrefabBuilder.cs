#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine.AI;
using NezlamnyiRubizh.AI;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Builds two server-driven armed NPC prefabs from the licensed rigged soldier model.</summary>
    public static class TacticalNpcPrefabBuilder
    {
        private const string Folder = "Assets/Game/Prefabs/TacticalNPCs";

        public static GameObject[] BuildAll()
        {
            EnsureFolder("Assets/Game/Prefabs");
            EnsureFolder(Folder);
            GameObject soldier = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Models/Soldiers/InfantrySoldier.glb");
            if (soldier == null)
                throw new System.InvalidOperationException("Missing rigged InfantrySoldier.glb for tactical NPCs.");
            GameObject rifle = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Models/Weapons/AssaultRifle.glb");
            if (rifle == null)
                throw new System.InvalidOperationException("Missing AssaultRifle.glb for armed tactical NPCs.");

            RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/Game/Animations/SoldierLocomotion.controller");
            if (controller == null)
                throw new System.InvalidOperationException("The player prefab builder must create the shared SoldierLocomotion.controller first.");

            return new[]
            {
                BuildOne(soldier, rifle, controller, CombatFaction.ZSU, "ZSU"),
                BuildOne(soldier, rifle, controller, CombatFaction.Occupier, "OCCUPIER")
            };
        }

        private static GameObject BuildOne(GameObject modelAsset, GameObject rifleAsset,
            RuntimeAnimatorController controller, CombatFaction faction, string label)
        {
            string path = Folder + "/TacticalNPC_" + label + ".prefab";
            GameObject root = new GameObject("TacticalNPC_" + label);
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = 1.82f;
            capsule.radius = 0.36f;
            capsule.center = new Vector3(0f, 0.91f, 0f);

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.height = 1.82f;
            agent.radius = 0.36f;
            agent.speed = 3.25f;
            agent.acceleration = 12f;
            agent.angularSpeed = 540f;
            agent.stoppingDistance = 1.6f;

            FactionIdentity identity = root.AddComponent<FactionIdentity>();
            identity.Configure(faction, faction == CombatFaction.ZSU ? "ЗСУ-NPC" : "ОКУПАНТ-NPC");
            CombatHealth health = root.AddComponent<CombatHealth>();
            var healthSettings = new SerializedObject(health);
            SerializedProperty destroyOnDeath = healthSettings.FindProperty("destroyOnDeath");
            if (destroyOnDeath == null)
                throw new System.InvalidOperationException("CombatHealth.destroyOnDeath field was not found.");
            destroyOnDeath.boolValue = true;
            healthSettings.ApplyModifiedPropertiesWithoutUndo();

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.name = "RIGGED_SOLDIER_VISUAL";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            Animator animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = model.AddComponent<Animator>();
            if (controller != null)
            {
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
            }

            Transform rightHand = animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.RightHand)
                : FindNamedBone(model.transform, "hand_r", "righthand", "hand.r", "mixamorig:righthand");
            if (rightHand == null)
                throw new System.InvalidOperationException("The imported soldier rig has no right-hand weapon socket.");

            GameObject rifleVisual = (GameObject)PrefabUtility.InstantiatePrefab(rifleAsset);
            rifleVisual.name = "RIFLE_VISUAL";
            rifleVisual.transform.SetParent(rightHand, false);
            rifleVisual.transform.localPosition = new Vector3(0.025f, -0.015f, 0.035f);
            rifleVisual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            rifleVisual.transform.localScale = Vector3.one * 0.72f;

            Transform authoredMuzzle = FindNamedBone(rifleVisual.transform,
                "muzzle", "muzzlepoint", "muzzleflash", "barrelend");
            if (authoredMuzzle == null)
            {
                var fallbackMuzzle = new GameObject("SERVER_NPC_MUZZLE");
                fallbackMuzzle.transform.SetParent(rifleVisual.transform, false);
                fallbackMuzzle.transform.localPosition = new Vector3(0f, 0f, 0.52f);
                authoredMuzzle = fallbackMuzzle.transform;
            }
            NetworkInfantryWeapon weapon = root.AddComponent<NetworkInfantryWeapon>();
            var weaponSettings = new SerializedObject(weapon);
            SerializedProperty muzzleProperty = weaponSettings.FindProperty("serverMuzzle");
            if (muzzleProperty == null)
                throw new System.InvalidOperationException("NetworkInfantryWeapon.serverMuzzle field was not found.");
            muzzleProperty.objectReferenceValue = authoredMuzzle;
            weaponSettings.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<NetworkTacticalNpcBrain>();
            root.AddComponent<SoldierFootstepAudio>();
            root.AddComponent<SoldierCombatAnimationEvents>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (saved == null)
                throw new System.InvalidOperationException("Failed to save tactical NPC prefab: " + path);
            return saved;
        }

        private static Transform FindNamedBone(Transform root, params string[] acceptedNames)
        {
            foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
            {
                string candidateName = candidate.name.Replace("_", "").Replace(".", "")
                    .Replace(" ", "").ToLowerInvariant();
                foreach (string accepted in acceptedNames)
                {
                    string acceptedName = accepted.Replace("_", "").Replace(".", "")
                        .Replace(" ", "").ToLowerInvariant();
                    if (candidateName == acceptedName) return candidate;
                }
            }
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
            string name = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
