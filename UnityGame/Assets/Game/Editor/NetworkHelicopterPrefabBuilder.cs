#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;
using NezlamnyiRubizh.Vehicles;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Creates faction-coloured network helicopter prefabs with a complete rotorcraft silhouette.</summary>
    public static class NetworkHelicopterPrefabBuilder
    {
        private const string Folder = "Assets/Game/Prefabs";
        public static GameObject Build(string faction)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game", "Prefabs");
            string path = Folder + "/NetworkHelicopter_" + faction + ".prefab";
            GameObject root = new GameObject("NetworkHelicopter_" + faction);
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 6200f;
            rb.drag = 0.18f;
            rb.angularDrag = 1.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            BoxCollider hull = root.AddComponent<BoxCollider>();
            hull.center = new Vector3(0f, 0.05f, 0f);
            hull.size = new Vector3(2.8f, 2.2f, 8.2f);

            Color paint = faction == "ZSU" ? new Color(0.19f, 0.27f, 0.18f) : new Color(0.28f, 0.25f, 0.19f);
            Material body = MakeMaterial("Rotorcraft_" + faction + "_Body", paint);
            Material glass = MakeMaterial("Rotorcraft_" + faction + "_Glass", new Color(0.08f, 0.18f, 0.22f, 0.72f));
            Material rotor = MakeMaterial("Rotorcraft_" + faction + "_Rotor", new Color(0.075f, 0.08f, 0.07f));
            Part(root.transform, PrimitiveType.Capsule, "FUSELAGE", new Vector3(0,0,0), new Vector3(1.22f,1.12f,3.35f), body, Quaternion.Euler(90,0,0));
            Part(root.transform, PrimitiveType.Sphere, "NOSE_CABIN", new Vector3(0,0.12f,2.35f), new Vector3(1.55f,1.05f,1.65f), body, Quaternion.identity);
            Part(root.transform, PrimitiveType.Sphere, "COCKPIT_GLAZING", new Vector3(0,0.42f,2.82f), new Vector3(1.34f,0.73f,0.88f), glass, Quaternion.identity);
            Part(root.transform, PrimitiveType.Cylinder, "TAIL_BOOM", new Vector3(0,0.22f,-4.1f), new Vector3(0.22f,0.22f,2.8f), body, Quaternion.Euler(90,0,0));
            Part(root.transform, PrimitiveType.Cube, "TAIL_FIN", new Vector3(0,0.8f,-5.35f), new Vector3(0.16f,1.35f,0.72f), body, Quaternion.identity);
            Part(root.transform, PrimitiveType.Cube, "HORIZONTAL_STABILIZER", new Vector3(0,0.25f,-4.85f), new Vector3(2.1f,0.12f,0.52f), body, Quaternion.identity);
            Part(root.transform, PrimitiveType.Cylinder, "MAIN_ROTOR_MAST", new Vector3(0,1.28f,0), new Vector3(0.16f,0.48f,0.16f), rotor, Quaternion.identity);
            GameObject mainRotor = new GameObject("MAIN_ROTOR");
            mainRotor.transform.SetParent(root.transform, false);
            mainRotor.transform.localPosition = new Vector3(0,1.52f,0);
            for (int i=0;i<4;i++)
                Part(mainRotor.transform, PrimitiveType.Cube, "ROTOR_BLADE_"+i,
                    Quaternion.Euler(0,i*90f,0)*new Vector3(0,0,3.9f),
                    new Vector3(0.28f,0.075f,7.2f), rotor, Quaternion.Euler(0,i*90f,0));
            GameObject tailRotor = new GameObject("TAIL_ROTOR");
            tailRotor.transform.SetParent(root.transform, false);
            tailRotor.transform.localPosition = new Vector3(0.22f,0.5f,-5.4f);
            Part(tailRotor.transform, PrimitiveType.Cube, "TAIL_ROTOR_BLADE_A", Vector3.zero,
                new Vector3(0.12f,1.65f,0.12f), rotor, Quaternion.identity);
            Part(tailRotor.transform, PrimitiveType.Cube, "TAIL_ROTOR_BLADE_B", Vector3.zero,
                new Vector3(1.65f,0.12f,0.12f), rotor, Quaternion.identity);
            for (int side=-1;side<=1;side+=2)
            {
                Part(root.transform, PrimitiveType.Cylinder, "LANDING_STRUT_"+side,
                    new Vector3(side*1.08f,-1.0f,0.25f), new Vector3(0.09f,1.05f,0.09f), rotor, Quaternion.identity);
                Part(root.transform, PrimitiveType.Cylinder, "LANDING_SKID_"+side,
                    new Vector3(side*1.08f,-1.48f,0.05f), new Vector3(0.075f,0.075f,2.25f), rotor, Quaternion.Euler(90,0,0));
                Part(root.transform, PrimitiveType.Cube, "SIDE_DOOR_"+side,
                    new Vector3(side*0.66f,0.05f,-0.25f), new Vector3(0.08f,0.85f,1.25f), glass, Quaternion.identity);
            }
            GameObject seat = new GameObject("PILOT_SEAT");
            seat.transform.SetParent(root.transform,false);
            seat.transform.localPosition = new Vector3(0,0.12f,1.72f);
            GameObject exit = new GameObject("PILOT_EXIT");
            exit.transform.SetParent(root.transform,false);
            exit.transform.localPosition = new Vector3(2.3f,-0.7f,0f);
            NetworkHelicopterController controller = root.AddComponent<NetworkHelicopterController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("pilotSeat").objectReferenceValue = seat.transform;
            so.FindProperty("exitPoint").objectReferenceValue = exit.transform;
            so.FindProperty("mainRotor").objectReferenceValue = mainRotor.transform;
            so.FindProperty("tailRotor").objectReferenceValue = tailRotor.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root,path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Material MakeMaterial(string name, Color color)
        {
            string folder = "Assets/Game/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Game","GeneratedMaterials");
            string path = folder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material,path);
            }
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject Part(Transform parent, PrimitiveType type, string name,
            Vector3 position, Vector3 scale, Material material, Quaternion rotation)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent,false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = rotation;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            Renderer renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return part;
        }
    }
}
#endif