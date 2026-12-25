#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Places licensed, textured CC0 architecture in the tactical map.
    /// The procedural houses remain as distant background; these authored buildings
    /// provide readable city blocks, industrial landmarks and village structures.
    /// </summary>
    public static class TacticalBuildingAssetBuilder
    {
        private const string ModelFolder = "Assets/Game/Models/Buildings";
        private const string RootName = "AUTHORED URBAN AND INDUSTRIAL BUILDINGS";

        private struct Placement
        {
            public string Model;
            public string Name;
            public float X;
            public float Z;
            public float Yaw;

            public Placement(string model, string name, float x, float z, float yaw)
            {
                Model = model;
                Name = name;
                X = x;
                Z = z;
                Yaw = yaw;
            }
        }

        private static readonly Placement[] Placements =
        {
            // Kyiv
            new Placement("PublicHousingSlab", "KYIV_PANEL_BLOCK", -620, 480, 90),
            new Placement("ApartmentBlock", "KYIV_APARTMENT_BLOCK", -430, 500, 270),
            new Placement("CornerShopBlock", "KYIV_CORNER_SHOP", -540, 300, 0),

            // Lviv
            new Placement("PublicHousingSlab", "LVIV_RESIDENTIAL_BLOCK", -900, 600, 90),
            new Placement("CornerShopBlock", "LVIV_SHOP_BLOCK", -730, 450, 180),
            new Placement("VillageHouse", "LVIV_SUBURBAN_HOUSE", -830, 390, 0),

            // Kharkiv
            new Placement("PublicHousingSlab", "KHARKIV_PANEL_BLOCK", 570, 590, 90),
            new Placement("ApartmentBlock", "KHARKIV_APARTMENT_BLOCK", 740, 580, 270),
            new Placement("CornerShopBlock", "KHARKIV_CORNER_SHOP", 670, 410, 0),

            // Dnipro industrial and residential districts
            new Placement("ApartmentBlock", "DNIPRO_APARTMENT_BLOCK", 170, 180, 90),
            new Placement("FactoryHall", "DNIPRO_FACTORY_HALL", 350, 160, 0),
            new Placement("SteelWarehouse", "DNIPRO_STEEL_WAREHOUSE", 340, 20, 90),

            // Zaporizhzhia
            new Placement("ApartmentBlock", "ZAPORIZHZHIA_APARTMENT_BLOCK", 360, -70, 90),
            new Placement("FactoryHall", "ZAPORIZHZHIA_FACTORY_HALL", 500, -220, 0),
            new Placement("SteelWarehouse", "ZAPORIZHZHIA_WAREHOUSE", 510, -70, 90),

            // Huliaipole: lower-rise houses and a damaged industrial site
            new Placement("VillageHouse", "HULIAIPOLE_HOUSE_01", 460, -320, 0),
            new Placement("VillageHouse", "HULIAIPOLE_HOUSE_02", 620, -460, 180),
            new Placement("AbandonedWarehouse", "HULIAIPOLE_DAMAGED_WAREHOUSE", 660, -330, 90),

            // Berdiansk
            new Placement("ApartmentBlock", "BERDIANSK_APARTMENT_BLOCK", 760, -620, 90),
            new Placement("SteelWarehouse", "BERDIANSK_PORT_WAREHOUSE", 900, -760, 0),
            new Placement("VillageHouse", "BERDIANSK_SUBURBAN_HOUSE", 850, -560, 180),

            // Donetsk
            new Placement("PublicHousingSlab", "DONETSK_PANEL_BLOCK", 710, 200, 90),
            new Placement("FactoryHall", "DONETSK_FACTORY_HALL", 860, 40, 0),
            new Placement("CornerShopBlock", "DONETSK_CORNER_SHOP", 850, 130, 180),

            // Luhansk
            new Placement("PublicHousingSlab", "LUHANSK_PANEL_BLOCK", 840, 430, 90),
            new Placement("ApartmentBlock", "LUHANSK_APARTMENT_BLOCK", 960, 360, 270),
            new Placement("SteelWarehouse", "LUHANSK_WAREHOUSE", 940, 470, 0),

            // Four fictional occupier-side regions
            new Placement("VillageHouse", "OCCUPIER_REGION_1_HOUSE", 700, 850, 90),
            new Placement("SteelWarehouse", "OCCUPIER_REGION_1_WAREHOUSE", 820, 900, 0),
            new Placement("PublicHousingSlab", "OCCUPIER_REGION_2_PANEL_BLOCK", 960, 600, 90),
            new Placement("CornerShopBlock", "OCCUPIER_REGION_2_SHOP", 880, 690, 180),
            new Placement("AbandonedWarehouse", "OCCUPIER_REGION_3_DAMAGED_WAREHOUSE", 940, -350, 90),
            new Placement("VillageHouse", "OCCUPIER_REGION_3_HOUSE", 840, -450, 0),
            new Placement("VillageHouse", "OCCUPIER_REGION_4_HOUSE", 650, -920, 90),
            new Placement("SteelWarehouse", "OCCUPIER_REGION_4_WAREHOUSE", 850, -900, 0)
        };

        public static void Build(TacticalWorldGenerator terrain)
        {
            if (terrain == null) throw new ArgumentNullException(nameof(terrain));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var models = new System.Collections.Generic.Dictionary<string, GameObject>();
            var lowDetailModels = new System.Collections.Generic.Dictionary<string, GameObject>();
            foreach (Placement placement in Placements)
            {
                if (models.ContainsKey(placement.Model)) continue;
                string path = ModelFolder + "/" + placement.Model + ".glb";
                string lowPath = ModelFolder + "/" + placement.Model + "_LOD2.glb";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(lowPath, ImportAssetOptions.ForceSynchronousImport);
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                GameObject lowModel = AssetDatabase.LoadAssetAtPath<GameObject>(lowPath);
                if (model == null)
                    throw new InvalidOperationException("Required CC0 building model did not import: " + path);
                if (lowModel == null)
                    throw new InvalidOperationException("Required CC0 building LOD2 model did not import: " + lowPath);
                models.Add(placement.Model, model);
                lowDetailModels.Add(placement.Model, lowModel);
            }

            GameObject previous = GameObject.Find(RootName);
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);

            var root = new GameObject(RootName);
            int colliderCount = 0;
            foreach (Placement placement in Placements)
            {
                GameObject instance = PrefabUtility.InstantiatePrefab(models[placement.Model]) as GameObject;
                if (instance == null)
                    throw new InvalidOperationException("Could not instantiate building model: " + placement.Model);

                instance.name = placement.Name;
                instance.transform.SetParent(root.transform, false);
                float height = terrain.SampleHeight(placement.X, placement.Z);
                instance.transform.position = terrain.transform.TransformPoint(
                    new Vector3(placement.X, height, placement.Z));
                instance.transform.rotation = terrain.transform.rotation *
                    Quaternion.Euler(0f, placement.Yaw, 0f);

                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
                    MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = filter.sharedMesh;
                    colliderCount++;
                }

                Renderer[] highDetailRenderers = instance.GetComponentsInChildren<Renderer>(true);
                GameObject lowDetailInstance =
                    PrefabUtility.InstantiatePrefab(lowDetailModels[placement.Model]) as GameObject;
                if (lowDetailInstance == null)
                    throw new InvalidOperationException("Could not instantiate building LOD2: " + placement.Model);
                lowDetailInstance.name = "LOD2";
                lowDetailInstance.transform.SetParent(instance.transform, false);
                lowDetailInstance.transform.localPosition = Vector3.zero;
                lowDetailInstance.transform.localRotation = Quaternion.identity;
                lowDetailInstance.transform.localScale = Vector3.one;
                Renderer[] lowDetailRenderers = lowDetailInstance.GetComponentsInChildren<Renderer>(true);
                if (highDetailRenderers.Length == 0 || lowDetailRenderers.Length == 0)
                    throw new InvalidOperationException("Building model has no renderers for LOD setup: " + placement.Model);

                LODGroup lodGroup = instance.AddComponent<LODGroup>();
                lodGroup.fadeMode = LODFadeMode.CrossFade;
                lodGroup.animateCrossFading = true;
                lodGroup.SetLODs(new[]
                {
                    new LOD(0.20f, highDetailRenderers),
                    new LOD(0.04f, lowDetailRenderers)
                });
                lodGroup.RecalculateBounds();

                foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject,
                        StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Nezlamnyi Rubizh] Imported " + models.Count +
                " CC0 building models with LOD1/LOD2 and placed " + Placements.Length +
                " city/industrial buildings with " + colliderCount +
                " mesh colliders and distance-based LODGroups.");
        }
    }
}
#endif
