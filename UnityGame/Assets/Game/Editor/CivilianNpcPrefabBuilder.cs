#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine.AI;
using UnityEditor.Animations;
using NezlamnyiRubizh.AI;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Builds four rigged civilian visual variants from the licensed humanoid model pack.
    /// Tactical equipment meshes are hidden where their imported node names identify them;
    /// clothing materials receive civilian streetwear palettes. Final authored civilian outfits
    /// can replace these source visuals without changing the network population system.
    /// </summary>
    public static class CivilianNpcPrefabBuilder
    {
        private const string PrefabFolder = "Assets/Game/Prefabs/Civilians";
        private const string MaterialFolder = "Assets/Game/GeneratedMaterials/Civilians";

        private static readonly string[] ModelFiles =
        {
            "InfantrySoldier.glb",
            "CombatMedic.glb",
            "FieldOfficer.glb",
            "JungleScout.glb"
        };

        private static readonly Color[] OutfitColors =
        {
            new Color(0.24f, 0.30f, 0.25f),
            new Color(0.34f, 0.29f, 0.22f),
            new Color(0.22f, 0.25f, 0.31f),
            new Color(0.42f, 0.38f, 0.31f)
        };

        public static GameObject[] BuildAll()
        {
            EnsureFolder("Assets/Game/Prefabs");
            EnsureFolder(PrefabFolder);
            EnsureFolder("Assets/Game/GeneratedMaterials");
            EnsureFolder(MaterialFolder);

            var result = new GameObject[ModelFiles.Length];
            for (int i = 0; i < ModelFiles.Length; i++)
                result[i] = BuildOne(i);
            return result;
        }

        private static GameObject BuildOne(int index)
        {
            string modelPath = "Assets/Game/Models/Soldiers/" + ModelFiles[index];
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset == null)
                throw new InvalidOperationException("Required rigged civilian source model is missing: " + modelPath);

            string prefabPath = PrefabFolder + "/Civilian_" + (index + 1).ToString("00") + ".prefab";
            GameObject root = new GameObject("NetworkCivilian_" + (index + 1).ToString("00"));
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = 1.72f;
            capsule.radius = 0.31f;
            capsule.center = new Vector3(0f, 0.86f, 0f);

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.32f;
            agent.height = 1.72f;
            agent.speed = 1.35f;
            agent.acceleration = 8f;
            agent.angularSpeed = 420f;
            agent.stoppingDistance = 0.7f;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.name = "CIVILIAN_RIGGED_VISUAL";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            Animator animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = model.AddComponent<Animator>();
            RuntimeAnimatorController locomotion = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/Game/Animations/SoldierLocomotion.controller");
            if (locomotion != null)
            {
                animator.runtimeAnimatorController = locomotion;
                animator.applyRootMotion = false;
            }
            if (animator.avatar == null)
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();

            RemoveObviousMilitaryEquipment(model.transform);
            ApplyCivilianPalette(model.transform, index);

            root.AddComponent<NetworkCivilianNpcBrain>();
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (saved == null)
                throw new InvalidOperationException("Could not save civilian prefab: " + prefabPath);
            return saved;
        }

        private static void RemoveObviousMilitaryEquipment(Transform root)
        {
            string[] tokens =
            {
                "weapon", "rifle", "pistol", "gun", "helmet", "backpack",
                "magazine", "holster", "radio", "grenade", "ammo", "pouch"
            };
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                string path = HierarchyName(renderer.transform).ToLowerInvariant();
                for (int i = 0; i < tokens.Length; i++)
                {
                    if (path.Contains(tokens[i]))
                    {
                        renderer.enabled = false;
                        break;
                    }
                }
            }
        }

        private static string HierarchyName(Transform node)
        {
            string value = node.name;
            while (node.parent != null)
            {
                node = node.parent;
                value = node.name + "/" + value;
            }
            return value;
        }

        private static void ApplyCivilianPalette(Transform root, int variant)
        {
            Color[] palette =
            {
                OutfitColors[variant],
                Color.Lerp(OutfitColors[variant], new Color(0.13f, 0.15f, 0.17f), 0.48f),
                new Color(0.16f, 0.15f, 0.13f),
                new Color(0.43f, 0.34f, 0.25f)
            };
            int rendererIndex = 0;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled) continue;
                string n = renderer.name.ToLowerInvariant();
                if (n.Contains("skin") || n.Contains("face") || n.Contains("head") ||
                    n.Contains("hair") || n.Contains("eye"))
                    continue;

                Material[] source = renderer.sharedMaterials;
                var replacement = new Material[source.Length];
                for (int slot = 0; slot < source.Length; slot++)
                {
                    Material original = source[slot];
                    Shader shader = original != null ? original.shader :
                        Shader.Find("Universal Render Pipeline/Lit");
                    Material material = new Material(shader);
                    if (original != null) material.CopyPropertiesFromMaterial(original);
                    Color tint = palette[(rendererIndex + slot) % palette.Length];
                    material.name = "Civilian_" + variant + "_" + rendererIndex + "_" + slot;
                    if (material.HasProperty("_BaseColor"))
                        material.SetColor("_BaseColor", tint);
                    if (material.HasProperty("_Color"))
                        material.SetColor("_Color", tint);
                    string safeName = material.name.Replace("/", "_");
                    string materialPath = MaterialFolder + "/" + safeName + ".mat";
                    Material existing = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                    if (existing == null) AssetDatabase.CreateAsset(material, materialPath);
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(material);
                        material = existing;
                    }
                    replacement[slot] = material;
                }
                renderer.sharedMaterials = replacement;
                rendererIndex++;
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
            string name = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
