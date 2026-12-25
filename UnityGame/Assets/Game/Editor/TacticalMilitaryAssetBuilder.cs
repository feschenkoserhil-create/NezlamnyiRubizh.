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
        private const string BuildingFolder = "Assets/Game/Models/Buildings";
        private const string NatureFolder = "Assets/Game/Models/Nature";
        private const string PropsFolder = "Assets/Game/Models/Props";

        public static void Build(TacticalWorldGenerator terrain)
        {
            GradLauncherWorldBuilder.Build(terrain);
            Add(terrain, "MainBattleTank_LOD1.glb", "ZSU_MAIN_BATTLE_TANK", -590f, -500f, 28f, 1f);
            Add(terrain, "MainBattleTank_LOD1.glb", "OCCUPIER_MAIN_BATTLE_TANK", 650f, 520f, 208f, 1f);
            Add(terrain, "TrackedInfantryFightingVehicle_LOD1.glb", "ZSU_TRACKED_IFV", -485f, -565f, 18f, 1f);
            Add(terrain, "TrackedInfantryFightingVehicle_LOD1.glb", "OCCUPIER_TRACKED_IFV", 735f, 585f, 198f, 1f);
            Add(terrain, "TowedHowitzer_LOD1.glb", "ZSU_FIELD_HOWITZER", -650f, -455f, 35f, 1f);
            Add(terrain, "TowedHowitzer_LOD1.glb", "OCCUPIER_FIELD_HOWITZER", 790f, 475f, 215f, 1f);
            Add(terrain, "ArmouredScrapTruck_LOD1.glb", "ZSU_ARMOURED_SUPPORT_TRUCK", -700f, -590f, 30f, 1f);
            Add(terrain, "ArmouredScrapTruck_LOD1.glb", "OCCUPIER_ARMOURED_SUPPORT_TRUCK", 820f, 630f, 210f, 1f);
            Add(terrain, "MilitaryTransportPlane_LOD1.glb", "STATIC_MILITARY_TRANSPORT_AIRCRAFT", -100f, -850f, 90f, 1f);
            Add(terrain, "MilitaryUtilityVehicle_LOD1.glb", "ZSU_MILITARY_UTILITY_4X4_A", -760f, -630f, 28f, 1f);
            Add(terrain, "MilitaryUtilityVehicle_LOD1.glb", "ZSU_MILITARY_UTILITY_4X4_B", -700f, -660f, 28f, 1f);
            Add(terrain, "MilitaryUtilityVehicle_LOD1.glb", "OCCUPIER_MILITARY_UTILITY_4X4_A", 760f, 630f, 208f, 1f);
            Add(terrain, "MilitaryUtilityVehicle_LOD1.glb", "OCCUPIER_MILITARY_UTILITY_4X4_B", 700f, 660f, 208f, 1f);
            Add(terrain, "LightHelicopter_LOD1.glb", "ZSU_STATIC_LIGHT_HELICOPTER", -640f, -720f, 35f, 1f);
            Add(terrain, "LightHelicopter_LOD1.glb", "OCCUPIER_STATIC_LIGHT_HELICOPTER", 640f, 720f, 215f, 1f);
            Add(terrain, "ReconDrone_LOD1.glb", "ZSU_RECON_DRONE_PROP", -775f, -735f, 35f, 1f);
            Add(terrain, "ReconDrone_LOD1.glb", "OCCUPIER_RECON_DRONE_PROP", 775f, 735f, 215f, 1f);
            Add(terrain, "MilitaryGuardTower_LOD1.glb", "ZSU_CHECKPOINT_GUARD_TOWER", -850f, -650f, 35f, 1f, BuildingFolder);
            Add(terrain, "MilitaryGuardTower_LOD1.glb", "OCCUPIER_CHECKPOINT_GUARD_TOWER", 850f, 650f, 215f, 1f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "ZSU_FIELD_BARRIER_01", -820f, -690f, 0f, 1f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "ZSU_FIELD_BARRIER_02", -818f, -688f, 90f, 1f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "ZSU_FIELD_BARRIER_03", -816f, -686f, 180f, 1f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "OCCUPIER_FIELD_BARRIER_01", 820f, 690f, 180f, 1f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "OCCUPIER_FIELD_BARRIER_02", 818f, 688f, 270f, 1f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "OCCUPIER_FIELD_BARRIER_03", 816f, 686f, 0f, 1f, BuildingFolder);
            Add(terrain, "AircraftHangar_LOD1.glb", "AIRFIELD_HANGAR", -230f, -790f, 0f, 1f, BuildingFolder);
            Add(terrain, "FireStation_LOD1.glb", "CITY_FIRE_STATION", 270f, 115f, 90f, 1f, BuildingFolder);
            Add(terrain, "AbandonedFuelStation_LOD1.glb", "ABANDONED_ROADSIDE_FUEL_STATION", 430f, -235f, 145f, 1f, BuildingFolder);
            Add(terrain, "WoodenCrate_LOD1.glb", "ZSU_SUPPLY_CRATE_01", -785f, -675f, 12f, 1f, PropsFolder);
            Add(terrain, "WoodenCrate_LOD1.glb", "ZSU_SUPPLY_CRATE_02", -780f, -672f, 42f, 1f, PropsFolder);
            Add(terrain, "WoodenCrate_LOD1.glb", "OCCUPIER_SUPPLY_CRATE_01", 785f, 675f, 192f, 1f, PropsFolder);
            Add(terrain, "WoodenCrate_LOD1.glb", "OCCUPIER_SUPPLY_CRATE_02", 780f, 672f, 222f, 1f, PropsFolder);
            // Distributed environment dressing, with LOD1 assets to limit mobile GPU cost.
            Add(terrain, "LombardyPoplar_LOD1.glb", "POPLAR_ROAD_TREE_01", -500f, 300f, 0f, 1f, NatureFolder);
            Add(terrain, "LombardyPoplar_LOD1.glb", "POPLAR_ROAD_TREE_02", -480f, 330f, 12f, 1f, NatureFolder);
            Add(terrain, "LombardyPoplar_LOD1.glb", "POPLAR_ROAD_TREE_03", -460f, 360f, 350f, 1f, NatureFolder);
            Add(terrain, "LombardyPoplar_LOD1.glb", "POPLAR_ROAD_TREE_04", 360f, 180f, 180f, 1f, NatureFolder);
            Add(terrain, "LombardyPoplar_LOD1.glb", "POPLAR_ROAD_TREE_05", 380f, 210f, 190f, 1f, NatureFolder);
            Add(terrain, "CommonJuniper_LOD1.glb", "JUNIPER_COVER_01", -720f, -430f, 20f, 1f, NatureFolder);
            Add(terrain, "CommonJuniper_LOD1.glb", "JUNIPER_COVER_02", -690f, -410f, 120f, 1f, NatureFolder);
            Add(terrain, "CommonJuniper_LOD1.glb", "JUNIPER_COVER_03", 710f, 430f, 220f, 1f, NatureFolder);
            Add(terrain, "CommonJuniper_LOD1.glb", "JUNIPER_COVER_04", 680f, 410f, 320f, 1f, NatureFolder);
            Add(terrain, "MossyGraniteRocks_LOD1.glb", "ROCK_COVER_01", -600f, 260f, 15f, 1f, NatureFolder);
            Add(terrain, "MossyGraniteRocks_LOD1.glb", "ROCK_COVER_02", -560f, 280f, 95f, 1f, NatureFolder);
            Add(terrain, "MossyGraniteRocks_LOD1.glb", "ROCK_COVER_03", 600f, -260f, 180f, 1f, NatureFolder);
            Add(terrain, "MossyGraniteRocks_LOD1.glb", "ROCK_COVER_04", 560f, -280f, 260f, 1f, NatureFolder);

            // Additional forward positions and logistics points. These are static
            // world props with collision, not falsely advertised as usable vehicles.
            Add(terrain, "MilitaryGuardTower_LOD1.glb", "ZSU_FORWARD_OBSERVATION_TOWER", -360f, -610f, 45f, 0.9f, BuildingFolder);
            Add(terrain, "MilitaryGuardTower_LOD1.glb", "OCCUPIER_FORWARD_OBSERVATION_TOWER", 360f, 610f, 225f, 0.9f, BuildingFolder);
            Add(terrain, "MilitaryGuardTower_LOD1.glb", "ZSU_ROAD_CHECKPOINT_TOWER", -860f, 120f, 90f, 0.85f, BuildingFolder);
            Add(terrain, "MilitaryGuardTower_LOD1.glb", "OCCUPIER_ROAD_CHECKPOINT_TOWER", 860f, -120f, 270f, 0.85f, BuildingFolder);

            Add(terrain, "EarthFilledBarrier_LOD1.glb", "ZSU_FORWARD_BARRIER_01", -345f, -625f, 0f, 0.9f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "ZSU_FORWARD_BARRIER_02", -335f, -625f, 0f, 0.9f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "ZSU_FORWARD_BARRIER_03", -325f, -625f, 90f, 0.9f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "OCCUPIER_FORWARD_BARRIER_01", 345f, 625f, 180f, 0.9f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "OCCUPIER_FORWARD_BARRIER_02", 335f, 625f, 180f, 0.9f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "OCCUPIER_FORWARD_BARRIER_03", 325f, 625f, 270f, 0.9f, BuildingFolder);

            Add(terrain, "EarthFilledBarrier_LOD1.glb", "ZSU_HIGHWAY_BLOCK_01", -840f, 145f, 90f, 0.85f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "ZSU_HIGHWAY_BLOCK_02", -840f, 155f, 90f, 0.85f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "OCCUPIER_HIGHWAY_BLOCK_01", 840f, -145f, 270f, 0.85f, BuildingFolder);
            Add(terrain, "EarthFilledBarrier_LOD1.glb", "OCCUPIER_HIGHWAY_BLOCK_02", 840f, -155f, 270f, 0.85f, BuildingFolder);

            Add(terrain, "WoodenCrate_LOD1.glb", "ZSU_FORWARD_SUPPLY_CRATE", -355f, -640f, 18f, 0.9f, PropsFolder);
            Add(terrain, "WoodenCrate_LOD1.glb", "OCCUPIER_FORWARD_SUPPLY_CRATE", 355f, 640f, 198f, 0.9f, PropsFolder);
            Add(terrain, "WoodenCrate_LOD1.glb", "ZSU_HIGHWAY_SUPPLY_CRATE", -820f, 130f, 32f, 0.85f, PropsFolder);
            Add(terrain, "WoodenCrate_LOD1.glb", "OCCUPIER_HIGHWAY_SUPPLY_CRATE", 820f, -130f, 212f, 0.85f, PropsFolder);
            Debug.Log("[Nezlamnyi Rubizh] World dressing added: 3 distinct settlement buildings, 4 supply crates, 5 poplars, 4 juniper shrubs and 4 rock clusters. All use imported CC0 mobile LOD1 models.");
            Debug.Log("[Nezlamnyi Rubizh] Added symmetric static military bases: 4 heavy vehicles, 4 utility 4x4s, 2 helicopters, 2 recon drone props, 2 guard towers and 6 earth-filled barriers across both factions. Helicopters and drones remain static props until network flight controllers are implemented.");
            Debug.Log("[Nezlamnyi Rubizh] Added balanced static heavy-asset set: 4 ZSU vehicles, 4 opposing vehicles, 1 transport aircraft. Static colliders are enabled where mesh data is available; tracked and aircraft driving are not claimed.");
        }

        private static void Add(TacticalWorldGenerator terrain, string fileName,
            string objectName, float x, float z, float yaw, float scale,
            string folder = VehicleFolder)
        {
            string path = folder + "/" + fileName;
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
