#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using NezlamnyiRubizh.Vehicles;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Builds a drivable helicopter prefab from the licensed, detailed CC0 GLB source model.</summary>
    public static class NetworkHelicopterPrefabBuilder
    {
        private const string SourcePath = "Assets/Game/Models/Vehicles/LightHelicopter_LOD0.glb";
        private const string Folder = "Assets/Game/Prefabs";

        public static GameObject Build(string faction)
        {
            if (!File.Exists(SourcePath))
                throw new FileNotFoundException("Detailed CC0 helicopter model is missing: " + SourcePath, SourcePath);
            AssetDatabase.ImportAsset(SourcePath, ImportAssetOptions.ForceSynchronousImport);
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            if (source == null)
                throw new System.InvalidOperationException("Unity glTFast could not import the detailed helicopter GLB: " + SourcePath);

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game", "Prefabs");
            string path = Folder + "/NetworkHelicopter_" + faction + ".prefab";
            GameObject root = new GameObject("NetworkHelicopter_" + faction);
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 3200f;
            rb.drag = 0.16f;
            rb.angularDrag = 1.65f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass = new Vector3(0f, -0.35f, 0f);

            BoxCollider hull = root.AddComponent<BoxCollider>();
            hull.center = new Vector3(0f, 0.15f, 0f);
            hull.size = new Vector3(2.2f, 2.15f, 5.7f);

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.name = "DETAILED_CC0_HELICOPTER_MODEL";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            // Keep the original PBR maps and roughness; faction paint is applied as a material tint.
            Color factionPaint = faction == "ZSU"
                ? new Color(0.48f, 0.57f, 0.38f, 1f)
                : new Color(0.66f, 0.58f, 0.43f, 1f);
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.materials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null) continue;
                    if (material.HasProperty("_BaseColor"))
                        material.SetColor("_BaseColor", material.GetColor("_BaseColor") * factionPaint);
                    else if (material.HasProperty("_Color"))
                        material.SetColor("_Color", material.GetColor("_Color") * factionPaint);
                }
                renderer.materials = materials;
            }

            Transform mainRotor = FindPart(model.transform, "main_rotor_blades", "main_rotor");
            Transform tailRotor = FindPart(model.transform, "tail_rotor_blades", "tail_rotor");
            if (mainRotor == null || tailRotor == null)
                throw new System.InvalidOperationException("Detailed helicopter GLB is missing named main_rotor_blades or tail_rotor_blades pivots.");

            Transform pilotSeat = FindPart(model.transform, "cockpit", "pilot");
            GameObject seat = new GameObject("PILOT_SEAT");
            seat.transform.SetParent(root.transform, false);
            seat.transform.localPosition = pilotSeat != null ? pilotSeat.localPosition : new Vector3(0f, 0.55f, 1.2f);
            seat.transform.localRotation = pilotSeat != null ? pilotSeat.localRotation : Quaternion.identity;

            GameObject exit = new GameObject("PILOT_EXIT");
            exit.transform.SetParent(root.transform, false);
            exit.transform.localPosition = new Vector3(2.5f, -0.7f, 0f);

            NetworkHelicopterController controller = root.AddComponent<NetworkHelicopterController>();
            root.AddComponent<HelicopterInputBridge>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("pilotSeat").objectReferenceValue = seat.transform;
            so.FindProperty("exitPoint").objectReferenceValue = exit.transform;
            so.FindProperty("mainRotor").objectReferenceValue = mainRotor;
            so.FindProperty("tailRotor").objectReferenceValue = tailRotor;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Transform FindPart(Transform root, params string[] fragments)
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                string name = item.name.ToLowerInvariant().Replace("-", "_").Replace(" ", "_");
                foreach (string fragment in fragments)
                    if (name.Contains(fragment)) return item;
            }
            return null;
        }
    }
}
#endif
