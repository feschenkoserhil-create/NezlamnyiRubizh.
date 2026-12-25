#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Adds free CC0 heavy military vehicles and support equipment as static,
    /// collidable world assets. They are deliberately not presented as drivable
    /// until a dedicated tracked/aircraft controller has been implemented.
    /// </summary>
    public static class TacticalMilitaryAssetBuilder
    {
        private const string VehicleFolder = "Assets/Game/Models/Vehicles";

        public static void Build(TacticalWorldGenerator terrain)
        {
            Add(terrain, "MainBattleTank_LOD1.glb", "ZSU_MAIN_BATTLE_TANK", -590f, -500f, 28f, 1f);
            Add(terrain, "MainBattleTank_LOD1.glb", "OCCUPIER_MAIN_BATTLE_TANK", 650f, 520f, 208f, 1f);
            Add(terrain, "TrackedInfantryFightingVehicle_LOD1.glb", "ZSU_TRACKED_IFV", -485f, -565f, 18f, 1f);
            Add(terrain, "TrackedInfantryFightingVehicle_LOD1.glb", "OCCUPIER_TRACKED_IFV", 735f, 585f, 198f, 1f);
            Add(terrain, "TowedHowitzer_LOD1.glb", "ZSU_FIELD_HOWITZER", -650f, -455f, 35f, 1f);
            Add(terrain, "TowedHowitzer_LOD1.glb", "OCCUPIER_FIELD_HOWITZER", 790f, 475f, 215f, 1f);
            Add(terrain, "ArmouredScrapTruck_LOD1.glb", "ZSU_ARMOURED_SUPPORT_TRUCK", -700f, -590f, 30f, 1f);
            Add(terrain, "ArmouredScrapTruck_LOD1.glb", "OCCUPIER_ARMOURED_SUPPORT_TRUCK", 820f, 630f, 210f, 1f);
            Add(terrain, "MilitaryTransportPlane_LOD1.glb", "STATIC_MILITARY_TRANSPORT_AIRCRAFT", -100f, -850f, 90f, 1f);
            Debug.Log("[Nezlamnyi Rubizh] Added balanced static heavy-asset set: 4 ZSU vehicles, 4 opposing vehicles, 1 transport aircraft. Static colliders are enabled where mesh data is available; tracked and aircraft driving are not claimed.");
        }

        private static void Add(TacticalWorldGenerator terrain, string fileName,
            string objectName, float x, float z, float yaw, float scale)
        {
            string path = VehicleFolder + "/" + fileName;
            if (!File.Exists(path))
                throw new FileNotFoundException("Required free CC0 military asset is missing: " + path, path);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null)
                throw new System.InvalidOperationException("Unity could not import military GLB: " + path);

            var root = new GameObject(objectName);
            root.transform.position = new Vector3(x, terrain.SampleHeight(x, z), z);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * scale;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.name = "MODEL_" + objectName;
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            // These are fixed world props, so non-convex mesh colliders are safe.
            // Skip any mesh Unity did not import as readable instead of failing the scene.
            int colliderCount = 0;
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                if (filter.GetComponent<MeshCollider>() != null) continue;
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                colliderCount++;
            }

            if (colliderCount == 0)
                Debug.LogWarning("Military asset has no readable mesh for collision: " + fileName, root);
        }
    }
}
#endif
