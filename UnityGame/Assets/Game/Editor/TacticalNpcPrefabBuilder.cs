#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.Rendering;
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

            GameObject[] prefabs =
            {
                BuildOne(soldier, rifle, controller, CombatFaction.ZSU, "ZSU"),
                BuildOne(soldier, rifle, controller, CombatFaction.Occupier, "OCCUPIER")
            };
            AssetDatabase.SaveAssets();
            return prefabs;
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

            Material[] factionUniforms = FactionUniformMaterialBuilder.BuildAll();
            ApplyFactionUniform(model, faction, factionUniforms);
            BuildFactionEquipment(model.transform, animator, faction);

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

        private static void ApplyFactionUniform(GameObject model, CombatFaction faction,
            Material[] factionUniforms)
        {
            if (model == null || factionUniforms == null || factionUniforms.Length < 4) return;
            Material selected = faction == CombatFaction.ZSU ? factionUniforms[0] : factionUniforms[2];
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material original = materials[i];
                    if (original == null) continue;
                    string name = original.name.ToLowerInvariant();
                    bool clothing = name.Contains("cloth") || name.Contains("uniform") ||
                        name.Contains("fabric") || name.Contains("shirt") || name.Contains("pants") ||
                        name.Contains("trouser") || name.Contains("body") || name.Contains("jacket") ||
                        name.Contains("camo") || name.Contains("dress") || name.Contains("snow") ||
                        name.Contains("knit") || name.Contains("scarf") || name.Contains("desert") ||
                        name.Contains("jungle") || name.Contains("tie");
                    bool protectedPart = name.Contains("skin") || name.Contains("face") ||
                        name.Contains("eye") || name.Contains("boot") || name.Contains("shoe") ||
                        name.Contains("metal") || name.Contains("weapon") || name.Contains("helmet") ||
                        name.Contains("vest") || name.Contains("pouch") || name.Contains("gear");
                    if (!clothing || protectedPart) continue;
                    materials[i] = selected;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        private static void BuildFactionEquipment(Transform model, Animator animator, CombatFaction faction)
        {
            if (model == null || animator == null) return;
            Transform head = GetHumanoidBone(model, animator, HumanBodyBones.Head,
                "head", "mixamorig:head");
            Transform chest = GetHumanoidBone(model, animator, HumanBodyBones.Chest,
                "chest", "spine2", "mixamorig:spine2");
            if (chest == null)
                chest = GetHumanoidBone(model, animator, HumanBodyBones.Spine,
                    "spine", "mixamorig:spine");
            Transform spine = GetHumanoidBone(model, animator, HumanBodyBones.Spine,
                "spine", "mixamorig:spine");
            Transform leftArm = GetHumanoidBone(model, animator, HumanBodyBones.LeftUpperArm,
                "upperarm_l", "leftarm", "mixamorig:leftarm");
            Transform rightArm = GetHumanoidBone(model, animator, HumanBodyBones.RightUpperArm,
                "upperarm_r", "rightarm", "mixamorig:rightarm");
            Transform leftHand = GetHumanoidBone(model, animator, HumanBodyBones.LeftHand,
                "hand_l", "lefthand", "mixamorig:lefthand");
            Transform rightHand = GetHumanoidBone(model, animator, HumanBodyBones.RightHand,
                "hand_r", "righthand", "mixamorig:righthand");
            Transform leftLeg = GetHumanoidBone(model, animator, HumanBodyBones.LeftLowerLeg,
                "calf_l", "lowerleg_l", "leftleg");
            Transform rightLeg = GetHumanoidBone(model, animator, HumanBodyBones.RightLowerLeg,
                "calf_r", "lowerleg_r", "rightleg");
            Transform leftFoot = GetHumanoidBone(model, animator, HumanBodyBones.LeftFoot,
                "foot_l", "leftfoot");
            Transform rightFoot = GetHumanoidBone(model, animator, HumanBodyBones.RightFoot,
                "foot_r", "rightfoot");

            Material helmet = EquipmentMaterial("NPC_Helmet_Matte_Olive", new Color(0.105f, 0.135f, 0.105f), 0.12f, 0.32f);
            Material carrier = EquipmentMaterial("NPC_PlateCarrier_RangerGreen", new Color(0.16f, 0.19f, 0.14f), 0.04f, 0.3f);
            Material pouch = EquipmentMaterial("NPC_MagPouch_OliveDrab", new Color(0.22f, 0.24f, 0.17f), 0.02f, 0.27f);
            Material webbing = EquipmentMaterial("NPC_Webbing_DarkOlive", new Color(0.085f, 0.105f, 0.075f), 0.02f, 0.24f);
            Material boot = EquipmentMaterial("NPC_Boot_RubberLeather", new Color(0.045f, 0.052f, 0.044f), 0.08f, 0.28f);
            Material radio = EquipmentMaterial("NPC_Radio_Housing", new Color(0.035f, 0.045f, 0.038f), 0.18f, 0.34f);
            Material patch = EquipmentMaterial("NPC_UnitPatch", faction == CombatFaction.ZSU
                ? new Color(0.07f, 0.19f, 0.13f) : new Color(0.16f, 0.045f, 0.04f), 0.02f, 0.3f);

            AddEquipmentPart(head, "BALLISTIC_HELMET_SHELL", PrimitiveType.Sphere,
                new Vector3(0f, 0.055f, 0f), Vector3.zero, new Vector3(0.235f, 0.16f, 0.26f), helmet);
            AddEquipmentPart(head, "HELMET_FRONT_BRIM", PrimitiveType.Capsule,
                new Vector3(0f, -0.005f, 0.12f), new Vector3(90f, 0f, 0f),
                new Vector3(0.19f, 0.035f, 0.07f), webbing);
            AddEquipmentPart(head, "HELMET_LEFT_EARCUP", PrimitiveType.Sphere,
                new Vector3(-0.205f, -0.01f, 0f), Vector3.zero, new Vector3(0.055f, 0.09f, 0.08f), radio);
            AddEquipmentPart(head, "HELMET_RIGHT_EARCUP", PrimitiveType.Sphere,
                new Vector3(0.205f, -0.01f, 0f), Vector3.zero, new Vector3(0.055f, 0.09f, 0.08f), radio);

            AddEquipmentPart(chest, "PLATE_CARRIER_FRONT", PrimitiveType.Capsule,
                new Vector3(0f, -0.005f, 0.075f), Vector3.zero,
                new Vector3(0.30f, 0.34f, 0.18f), carrier);
            AddEquipmentPart(spine, "ASSAULT_BACKPACK", PrimitiveType.Capsule,
                new Vector3(0f, 0.02f, -0.17f), Vector3.zero,
                new Vector3(0.25f, 0.34f, 0.17f), webbing);
            for (int i = 0; i < 3; i++)
                AddEquipmentPart(chest, "RIFLE_MAG_POUCH_" + (i + 1), PrimitiveType.Capsule,
                    new Vector3(-0.12f + i * 0.12f, -0.055f, 0.17f), Vector3.zero,
                    new Vector3(0.065f, 0.115f, 0.06f), pouch);
            AddEquipmentPart(chest, "RADIO_HOUSING", PrimitiveType.Cube,
                new Vector3(-0.19f, 0.14f, 0.09f), Vector3.zero,
                new Vector3(0.075f, 0.14f, 0.065f), radio);
            AddEquipmentPart(chest, "RADIO_ANTENNA", PrimitiveType.Cylinder,
                new Vector3(-0.2f, 0.25f, 0.09f), new Vector3(0f, 0f, -8f),
                new Vector3(0.008f, 0.095f, 0.008f), webbing);

            AddEquipmentPart(leftArm, "SHOULDER_UNIT_PATCH", PrimitiveType.Cube,
                new Vector3(0f, 0.095f, 0.07f), new Vector3(0f, 0f, -8f),
                new Vector3(0.12f, 0.075f, 0.025f), patch);
            AddEquipmentPart(rightArm, "SHOULDER_PROTECTOR_R", PrimitiveType.Sphere,
                new Vector3(0f, 0.07f, 0f), Vector3.zero,
                new Vector3(0.13f, 0.16f, 0.12f), carrier);
            AddEquipmentPart(leftArm, "SHOULDER_PROTECTOR_L", PrimitiveType.Sphere,
                new Vector3(0f, 0.07f, 0f), Vector3.zero,
                new Vector3(0.13f, 0.16f, 0.12f), carrier);

            if (faction == CombatFaction.ZSU)
            {
                AddFactionBand(leftArm, "ZSU_BLUE_TAPE", new Color(0.035f, 0.18f, 0.62f), 0.015f);
                AddFactionBand(leftArm, "ZSU_YELLOW_TAPE", new Color(0.94f, 0.72f, 0.08f), -0.02f);
                AddFactionBand(leftArm, "ZSU_GREEN_TAPE", new Color(0.12f, 0.36f, 0.18f), -0.055f);
            }
            else
            {
                AddFactionBand(leftArm, "OCCUPIER_RED_TAPE", new Color(0.62f, 0.035f, 0.025f), 0.015f);
                AddFactionBand(leftArm, "OCCUPIER_WHITE_TAPE", new Color(0.82f, 0.82f, 0.76f), -0.025f);
            }

            AddEquipmentPart(leftHand, "TACTICAL_GLOVE_L", PrimitiveType.Capsule,
                Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.055f, 0.105f, 0.055f), webbing);
            AddEquipmentPart(rightHand, "TACTICAL_GLOVE_R", PrimitiveType.Capsule,
                Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.055f, 0.105f, 0.055f), webbing);
            AddEquipmentPart(leftLeg, "KNEE_PAD_L", PrimitiveType.Sphere,
                new Vector3(0f, -0.04f, 0.055f), Vector3.zero, new Vector3(0.13f, 0.15f, 0.075f), carrier);
            AddEquipmentPart(rightLeg, "KNEE_PAD_R", PrimitiveType.Sphere,
                new Vector3(0f, -0.04f, 0.055f), Vector3.zero, new Vector3(0.13f, 0.15f, 0.075f), carrier);
            AddEquipmentPart(leftFoot, "COMBAT_BOOT_L", PrimitiveType.Capsule,
                new Vector3(0f, -0.015f, 0.05f), new Vector3(90f, 0f, 0f),
                new Vector3(0.095f, 0.16f, 0.095f), boot);
            AddEquipmentPart(rightFoot, "COMBAT_BOOT_R", PrimitiveType.Capsule,
                new Vector3(0f, -0.015f, 0.05f), new Vector3(90f, 0f, 0f),
                new Vector3(0.095f, 0.16f, 0.095f), boot);
        }

        private static Transform GetHumanoidBone(Transform root, Animator animator,
            HumanBodyBones humanoidBone, params string[] fallbackNames)
        {
            if (animator != null && animator.isHuman)
            {
                Transform bone = animator.GetBoneTransform(humanoidBone);
                if (bone != null) return bone;
            }
            return FindNamedBone(root, fallbackNames);
        }

        private static Material EquipmentMaterial(string name, Color color, float metallic, float smoothness)
        {
            const string parentFolder = "Assets/Game/GeneratedMaterials";
            const string folder = parentFolder + "/NPCEquipment";
            if (!AssetDatabase.IsValidFolder(parentFolder))
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(parentFolder, "NPCEquipment");

            string safeName = name.Replace("/", "_").Replace("\\", "_").Replace(" ", "_");
            string assetPath = folder + "/" + safeName + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, assetPath);
            }
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Soldier equipment is authored as custom meshes, never Unity primitive
        // cubes, spheres, capsules or cylinders. Rounded panels and a shaped helmet
        // avoid the blocky toy/Roblox silhouette on the actual character.
        private static GameObject AddEquipmentPart(Transform parent, string name, PrimitiveType shape,
            Vector3 localPosition, Vector3 localEuler, Vector3 localScale, Material material)
        {
            if (parent == null) return null;
            GameObject part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = Quaternion.Euler(localEuler);
            part.transform.localScale = localScale;

            Mesh mesh = name.Contains("BALLISTIC_HELMET")
                ? BuildHelmetShellMesh()
                : name.Contains("TAPE")
                    ? BuildArmBandMesh()
                    : BuildRoundedEquipmentMesh();
            mesh.name = name + "_CUSTOM_MESH";
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return part;
        }

        private static Mesh BuildRoundedEquipmentMesh()
        {
            const int divisions = 5;
            const float half = 0.5f;
            const float bevel = 0.13f;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();

            AddRoundedFace(Vector3.right, Vector3.up, Vector3.forward);
            AddRoundedFace(Vector3.left, Vector3.forward, Vector3.up);
            AddRoundedFace(Vector3.up, Vector3.forward, Vector3.right);
            AddRoundedFace(Vector3.down, Vector3.right, Vector3.forward);
            AddRoundedFace(Vector3.forward, Vector3.right, Vector3.up);
            AddRoundedFace(Vector3.back, Vector3.up, Vector3.right);

            Mesh mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            void AddRoundedFace(Vector3 normal, Vector3 axisU, Vector3 axisV)
            {
                int start = vertices.Count;
                for (int y = 0; y <= divisions; y++)
                for (int x = 0; x <= divisions; x++)
                {
                    float u = -half + x / (float)divisions;
                    float v = -half + y / (float)divisions;
                    Vector3 point = normal * half + axisU * u + axisV * v;
                    Vector3 inner = new Vector3(
                        Mathf.Clamp(point.x, -half + bevel, half - bevel),
                        Mathf.Clamp(point.y, -half + bevel, half - bevel),
                        Mathf.Clamp(point.z, -half + bevel, half - bevel));
                    Vector3 offset = point - inner;
                    vertices.Add(inner + (offset.sqrMagnitude > 0.000001f ? offset.normalized * bevel : Vector3.zero));
                }
                for (int y = 0; y < divisions; y++)
                for (int x = 0; x < divisions; x++)
                {
                    int a = start + y * (divisions + 1) + x;
                    int b = a + 1;
                    int d = a + divisions + 1;
                    int e = d + 1;
                    triangles.Add(a); triangles.Add(d); triangles.Add(b);
                    triangles.Add(b); triangles.Add(d); triangles.Add(e);
                }
            }
        }

        private static Mesh BuildHelmetShellMesh()
        {
            const int segments = 24;
            const int rings = 7;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int ring = 0; ring <= rings; ring++)
            {
                float t = ring / (float)rings;
                float angle = t * Mathf.PI * 0.5f;
                float radius = Mathf.Cos(angle) * 0.5f;
                float height = Mathf.Sin(angle) * 0.5f;
                for (int segment = 0; segment <= segments; segment++)
                {
                    float a = segment / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius));
                }
            }
            for (int ring = 0; ring < rings; ring++)
            for (int segment = 0; segment < segments; segment++)
            {
                int a = ring * (segments + 1) + segment;
                int b = a + 1;
                int d = a + segments + 1;
                int e = d + 1;
                triangles.Add(a); triangles.Add(b); triangles.Add(d);
                triangles.Add(b); triangles.Add(e); triangles.Add(d);
            }
            Mesh mesh = new Mesh();
            mesh.name = "SHAPED_BALLISTIC_HELMET_SHELL";
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildArmBandMesh()
        {
            const int segments = 24;
            const float outer = 0.5f;
            const float inner = 0.43f;
            const float halfHeight = 0.5f;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int ring = 0; ring < 4; ring++)
            {
                float radius = ring < 2 ? outer : inner;
                float y = (ring == 0 || ring == 3) ? halfHeight : -halfHeight;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                }
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i, b = i + 1;
                int c0 = segments + 1 + i, d = c0 + 1;
                int e = 2 * (segments + 1) + i, f = e + 1;
                int g = 3 * (segments + 1) + i, h = g + 1;
                triangles.Add(a); triangles.Add(c0); triangles.Add(b);
                triangles.Add(b); triangles.Add(c0); triangles.Add(d);
                triangles.Add(e); triangles.Add(g); triangles.Add(f);
                triangles.Add(f); triangles.Add(g); triangles.Add(h);
                triangles.Add(a); triangles.Add(e); triangles.Add(b);
                triangles.Add(b); triangles.Add(e); triangles.Add(f);
                triangles.Add(c0); triangles.Add(d); triangles.Add(g);
                triangles.Add(d); triangles.Add(h); triangles.Add(g);
            }
            Mesh mesh = new Mesh();
            mesh.name = "TAILORED_FACTION_ARM_BAND";
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddFactionBand(Transform arm, string name, Color color, float localY)
        {
            Material band = EquipmentMaterial(name + "_MATERIAL", color, 0.02f, 0.24f);
            AddEquipmentPart(arm, name, PrimitiveType.Cylinder,
                new Vector3(0f, localY, 0f), Vector3.zero,
                new Vector3(0.092f, 0.018f, 0.092f), band);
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
