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
            new Placement("SteelWarehouse", "OCCUPIER_REGION_4_WAREHOUSE", 850, -900, 0),

            // Additional low-rise residential streets and service buildings to fill the gaps between landmarks.
            new Placement("VillageHouse", "KYIV_OUTSKIRTS_HOUSE_01", -690, 360, 180),
            new Placement("CornerShopBlock", "KYIV_LOCAL_MARKET", -390, 390, 90),
            new Placement("VillageHouse", "LVIV_OUTSKIRTS_HOUSE_02", -940, 430, 270),
            new Placement("VillageHouse", "LVIV_GARDEN_HOUSE", -760, 690, 90),
            new Placement("VillageHouse", "KHARKIV_OUTSKIRTS_HOUSE_01", 520, 690, 180),
            new Placement("CornerShopBlock", "KHARKIV_LOCAL_SHOP", 790, 450, 270),
            new Placement("SteelWarehouse", "DNIPRO_SERVICE_DEPOT", 120, 40, 180),
            new Placement("VillageHouse", "DNIPRO_RIVER_SUBURB", 80, 250, 90),
            new Placement("VillageHouse", "ZAPORIZHZHIA_SUBURB_HOUSE", 300, -180, 270),
            new Placement("CornerShopBlock", "ZAPORIZHZHIA_LOCAL_SHOP", 560, -110, 180),
            new Placement("VillageHouse", "HULIAIPOLE_GARDEN_HOUSE", 500, -470, 90),
            new Placement("AbandonedWarehouse", "HULIAIPOLE_SERVICE_DEPOT", 700, -410, 180),
            new Placement("VillageHouse", "BERDIANSK_COASTAL_HOUSE", 700, -760, 0),
            new Placement("CornerShopBlock", "BERDIANSK_PORT_SHOP", 930, -650, 90),
            new Placement("VillageHouse", "DONETSK_SUBURB_HOUSE", 650, 60, 180),
            new Placement("SteelWarehouse", "DONETSK_WORKSHOP", 900, 180, 90),
            new Placement("VillageHouse", "LUHANSK_SUBURB_HOUSE", 780, 510, 270),
            new Placement("CornerShopBlock", "LUHANSK_LOCAL_SHOP", 970, 270, 0),

            // Additional playable street blocks: more density in each of the nine cities.
            new Placement("VillageHouse", "KYIV_NORTH_RESIDENTIAL_HOUSE", -730, 550, 90),
            new Placement("ApartmentBlock", "KYIV_RIVER_APARTMENT_BLOCK", -330, 650, 180),
            new Placement("CornerShopBlock", "KYIV_WESTERN_LOCAL_SHOP", -480, 200, 270),

            new Placement("VillageHouse", "LVIV_NORTHERN_GARDEN_HOUSE", -970, 720, 0),
            new Placement("ApartmentBlock", "LVIV_EASTERN_RESIDENTIAL_BLOCK", -650, 580, 90),
            new Placement("CornerShopBlock", "LVIV_SOUTHERN_MARKET", -850, 270, 180),

            new Placement("VillageHouse", "KHARKIV_NORTH_SUBURBAN_HOUSE", 600, 760, 90),
            new Placement("ApartmentBlock", "KHARKIV_EASTERN_RESIDENTIAL_BLOCK", 850, 680, 270),
            new Placement("CornerShopBlock", "KHARKIV_SOUTHERN_MARKET", 480, 500, 0),

            new Placement("VillageHouse", "DNIPRO_RIVERSIDE_HOUSE_02", 220, 340, 180),
            new Placement("SteelWarehouse", "DNIPRO_EASTERN_DEPOT", 470, 180, 90),
            new Placement("CornerShopBlock", "DNIPRO_SOUTHERN_SHOP", 220, -70, 270),

            new Placement("VillageHouse", "ZAPORIZHZHIA_NORTH_HOUSE", 420, 70, 0),
            new Placement("SteelWarehouse", "ZAPORIZHZHIA_EASTERN_DEPOT", 650, -230, 90),
            new Placement("CornerShopBlock", "ZAPORIZHZHIA_SOUTH_SHOP", 320, -310, 180),

            new Placement("VillageHouse", "HULIAIPOLE_WESTERN_HOUSE", 400, -540, 90),
            new Placement("AbandonedWarehouse", "HULIAIPOLE_EASTERN_DAMAGED_DEPOT", 760, -350, 0),
            new Placement("CornerShopBlock", "HULIAIPOLE_CENTRAL_SHOP", 570, -230, 270),

            new Placement("VillageHouse", "BERDIANSK_NORTH_COASTAL_HOUSE", 650, -520, 180),
            new Placement("SteelWarehouse", "BERDIANSK_EASTERN_PORT_DEPOT", 980, -700, 90),
            new Placement("CornerShopBlock", "BERDIANSK_SOUTHERN_PORT_SHOP", 820, -850, 0),

            new Placement("VillageHouse", "DONETSK_NORTH_SUBURBAN_HOUSE", 600, 300, 90),
            new Placement("SteelWarehouse", "DONETSK_EASTERN_WORKSHOP", 960, 80, 180),
            new Placement("CornerShopBlock", "DONETSK_SOUTHERN_LOCAL_SHOP", 760, -50, 270),

            new Placement("VillageHouse", "LUHANSK_NORTH_GARDEN_HOUSE", 750, 600, 0),
            new Placement("ApartmentBlock", "LUHANSK_CENTRAL_RESIDENTIAL_BLOCK", 870, 320, 90),
            new Placement("CornerShopBlock", "LUHANSK_EASTERN_LOCAL_SHOP", 980, 560, 180)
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
                Vector2 mapOffset = GetMapOffset(placement.Name);
                float mapX = placement.X + mapOffset.x;
                float mapZ = placement.Z + mapOffset.y;
                float height = terrain.SampleHeight(mapX, mapZ);
                instance.transform.position = terrain.transform.TransformPoint(
                    new Vector3(mapX, height, mapZ));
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

                // Replace opaque imported-mesh collision with a walkable, furnished interior shell.
                foreach (MeshCollider meshCollider in instance.GetComponentsInChildren<MeshCollider>(true))
                    UnityEngine.Object.DestroyImmediate(meshCollider);
                Bounds buildingBounds = highDetailRenderers[0].bounds;
                foreach (Renderer buildingRenderer in highDetailRenderers)
                    buildingBounds.Encapsulate(buildingRenderer.bounds);
                Vector3 localCenter = instance.transform.InverseTransformPoint(buildingBounds.center);
                float floorY = instance.transform.InverseTransformPoint(
                    new Vector3(buildingBounds.center.x, buildingBounds.min.y, buildingBounds.center.z)).y + 0.12f;
                float roomWidth = Mathf.Clamp(buildingBounds.size.x * 0.34f, 4.5f, 8f);
                float roomDepth = Mathf.Clamp(buildingBounds.size.z * 0.34f, 4.5f, 8f);
                BuildWalkableInterior(instance.transform, localCenter.x, floorY,
                    localCenter.z, roomWidth, roomDepth);
                BuildingEntryPoint entryPoint = instance.AddComponent<BuildingEntryPoint>();
                entryPoint.Configure(
                    new Vector3(localCenter.x, floorY + 1.0f, localCenter.z),
                    new Vector3(localCenter.x, floorY + 0.2f, localCenter.z - roomDepth * 0.5f - 4f),
                    new Vector3(localCenter.x, floorY + 1.1f, localCenter.z - roomDepth * 0.5f - 1.25f),
                    new Vector3(2.8f, 2.4f, 2.8f));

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

        private static Vector2 GetMapOffset(string placementName)
        {
            // Imported landmark buildings move with their matching settlement districts.
            if (placementName.StartsWith("KYIV_")) return new Vector2(20f, 680f);
            if (placementName.StartsWith("ZAPORIZHZHIA_")) return new Vector2(130f, -340f);
            if (placementName.StartsWith("KHARKIV_")) return new Vector2(550f, 530f);
            if (placementName.StartsWith("DNIPRO_")) return new Vector2(-260f, -20f);
            if (placementName.StartsWith("LVIV_")) return new Vector2(-680f, -70f);
            if (placementName.StartsWith("HULIAIPOLE_")) return new Vector2(410f, -560f);
            if (placementName.StartsWith("BERDIANSK_")) return new Vector2(580f, -760f);
            if (placementName.StartsWith("DONETSK_")) return new Vector2(720f, -230f);
            if (placementName.StartsWith("LUHANSK_")) return new Vector2(850f, 290f);

            // Four fictional occupier regions form a separated eastern border belt.
            if (placementName.StartsWith("OCCUPIER_REGION_1_")) return new Vector2(1090f, 725f);
            if (placementName.StartsWith("OCCUPIER_REGION_2_")) return new Vector2(930f, -445f);
            if (placementName.StartsWith("OCCUPIER_REGION_3_")) return new Vector2(960f, -250f);
            if (placementName.StartsWith("OCCUPIER_REGION_4_")) return new Vector2(1100f, -740f);
            return Vector2.zero;
        }

        private static void BuildWalkableInterior(Transform parent, float centerX, float floorY,
            float centerZ, float width, float depth)
        {
            Material floorMaterial = GetInteriorMaterial("Interior_Floor", new Color(0.27f, 0.27f, 0.24f));
            Material wallMaterial = GetInteriorMaterial("Interior_Wall", new Color(0.48f, 0.46f, 0.40f));
            Material trimMaterial = GetInteriorMaterial("Interior_Trim", new Color(0.20f, 0.22f, 0.19f));
            float wallHeight = 2.8f;
            float wallThickness = 0.18f;
            CreateInteriorCube(parent, "INTERIOR_FLOOR", new Vector3(centerX, floorY, centerZ),
                new Vector3(width, 0.22f, depth), floorMaterial);
            CreateInteriorCube(parent, "INTERIOR_BACK_WALL",
                new Vector3(centerX, floorY + wallHeight * 0.5f, centerZ + depth * 0.5f),
                new Vector3(width, wallHeight, wallThickness), wallMaterial);
            CreateInteriorCube(parent, "INTERIOR_LEFT_WALL",
                new Vector3(centerX - width * 0.5f, floorY + wallHeight * 0.5f, centerZ),
                new Vector3(wallThickness, wallHeight, depth), wallMaterial);
            CreateInteriorCube(parent, "INTERIOR_RIGHT_WALL",
                new Vector3(centerX + width * 0.5f, floorY + wallHeight * 0.5f, centerZ),
                new Vector3(wallThickness, wallHeight, depth), wallMaterial);
            float sideWidth = (width - 1.5f) * 0.5f;
            CreateInteriorCube(parent, "INTERIOR_FRONT_LEFT",
                new Vector3(centerX - (width + 1.5f) * 0.25f, floorY + wallHeight * 0.5f,
                    centerZ - depth * 0.5f),
                new Vector3(sideWidth, wallHeight, wallThickness), wallMaterial);
            CreateInteriorCube(parent, "INTERIOR_FRONT_RIGHT",
                new Vector3(centerX + (width + 1.5f) * 0.25f, floorY + wallHeight * 0.5f,
                    centerZ - depth * 0.5f),
                new Vector3(sideWidth, wallHeight, wallThickness), wallMaterial);
            CreateInteriorCube(parent, "INTERIOR_DOOR_FRAME",
                new Vector3(centerX, floorY + wallHeight - 0.12f, centerZ - depth * 0.5f),
                new Vector3(1.55f, 0.24f, 0.28f), trimMaterial);

            // Furnish the walkable room so entering a building does not reveal an empty greybox.
            Material furniture = GetInteriorMaterial("Interior_Furniture_Wood", new Color(0.25f, 0.20f, 0.14f));
            Material metal = GetInteriorMaterial("Interior_Furniture_Metal", new Color(0.20f, 0.22f, 0.21f));
            Material fabric = GetInteriorMaterial("Interior_Fabric_Olive", new Color(0.28f, 0.31f, 0.23f));

            // Compact table with four legs.
            CreateInteriorCube(parent, "INTERIOR_TABLE_TOP",
                new Vector3(centerX, floorY + 0.82f, centerZ + depth * 0.12f),
                new Vector3(width * 0.42f, 0.10f, 0.58f), furniture);
            for (int leg = 0; leg < 4; leg++)
            {
                float lx = (leg % 2 == 0 ? -1f : 1f) * width * 0.18f;
                float lz = (leg < 2 ? -1f : 1f) * 0.21f;
                CreateInteriorCube(parent, "INTERIOR_TABLE_LEG",
                    new Vector3(centerX + lx, floorY + 0.40f, centerZ + depth * 0.12f + lz),
                    new Vector3(0.07f, 0.78f, 0.07f), metal);
            }

            // Storage shelf, field locker and a simple bench along the side wall.
            CreateInteriorCube(parent, "INTERIOR_STORAGE_SHELF",
                new Vector3(centerX - width * 0.36f, floorY + 1.05f, centerZ + depth * 0.12f),
                new Vector3(0.34f, 2.05f, 0.72f), furniture);
            CreateInteriorCube(parent, "INTERIOR_FIELD_LOCKER",
                new Vector3(centerX + width * 0.34f, floorY + 0.62f, centerZ + depth * 0.20f),
                new Vector3(0.58f, 1.20f, 0.66f), metal);
            CreateInteriorCube(parent, "INTERIOR_BENCH",
                new Vector3(centerX, floorY + 0.48f, centerZ - depth * 0.18f),
                new Vector3(1.45f, 0.12f, 0.42f), fabric);
        }

        private static void CreateInteriorCube(Transform parent, string name, Vector3 position,
            Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Material GetInteriorMaterial(string name, Color color)
        {
            const string folder = "Assets/Game/GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder("Assets/Game"))
                AssetDatabase.CreateFolder("Assets", "Game");
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Game", "GeneratedMaterials");
            string path = folder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
#endif
