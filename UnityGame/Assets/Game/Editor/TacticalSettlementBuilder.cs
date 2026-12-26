#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Deterministic editor-time environment pass for the compact tactical map.
    /// Produces roads, district layouts and simple authored building meshes; it is
    /// a greybox-to-art foundation, not a claim of photoreal city assets.
    /// </summary>
    public static class TacticalSettlementBuilder
    {
        private static readonly Color Asphalt = new Color(0.105f, 0.115f, 0.11f);
        private static readonly Color RoadEdge = new Color(0.24f, 0.25f, 0.22f);
        private static readonly Color Concrete = new Color(0.43f, 0.42f, 0.37f);
        private static readonly Color Brick = new Color(0.39f, 0.25f, 0.19f);
        private static readonly Color Roof = new Color(0.19f, 0.20f, 0.19f);
        private static readonly Color Window = new Color(0.12f, 0.19f, 0.21f);
        private static readonly Color Glass = new Color(0.20f, 0.34f, 0.38f);
        // Unique paths prevent similarly named buildings in different districts
        // from deleting or replacing one another's generated mesh assets.
        private static int meshAssetSequence;

        public static void Build(TacticalWorldGenerator terrain)
        {
            meshAssetSequence = 0;
            GameObject root = GameObject.Find("UKRAINE SETTLEMENTS AND ROADS");
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            root = new GameObject("UKRAINE SETTLEMENTS AND ROADS");

            EnsureFolder("Assets/Game/GeneratedMaterials");
            EnsureFolder("Assets/Game/GeneratedMeshes");
            Material road = MakeMaterial("Road_Asphalt", Asphalt);
            Material edge = MakeMaterial("Road_GravelShoulder", RoadEdge);
            ApplyRoadPbr(road, "Asphalt016", new Vector2(12f, 133f));
            ApplyRoadPbr(edge, "Ground002", new Vector2(11f, 101f));
            Material concrete = MakeMaterial("Building_Concrete", Concrete);
            Material concreteAlt1 = MakeMaterial("Building_Concrete_Weathered", Concrete * 0.92f);
            Material concreteAlt2 = MakeMaterial("Building_Concrete_Damaged", Concrete * 0.84f);
            Material concreteAlt3 = MakeMaterial("Building_Concrete_Pale", Concrete * 1.08f);
            Material brick = MakeMaterial("Building_Brick", Brick);
            Material brickAlt = MakeMaterial("Building_Brick_Old", Brick * 0.88f);
            Material roof = MakeMaterial("Building_Roof", Roof);
            Material roofAlt = MakeMaterial("Building_Roof_Weathered", Roof * 0.82f);
            Material glass = MakeMaterial("Window_Glass", Glass);

            // Thirty distinct 4K CC0 PBR sets are bound to visible world surfaces:
            // two road/shoulder materials, eighteen wall finishes and ten roof finishes.
            ApplyHDWorldPbr(road, "Asphalt016", new Vector2(12f, 133f));
            ApplyHDWorldPbr(edge, "Ground107", new Vector2(11f, 101f));
            ApplyHDWorldPbr(concrete, "Concrete049", new Vector2(2.4f, 2.4f));
            ApplyHDWorldPbr(concreteAlt1, "Concrete004", new Vector2(2.4f, 2.4f));
            ApplyHDWorldPbr(concreteAlt2, "Concrete011", new Vector2(2.4f, 2.4f));
            ApplyHDWorldPbr(concreteAlt3, "Concrete022", new Vector2(2.4f, 2.4f));
            ApplyHDWorldPbr(brick, "Bricks004", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(brickAlt, "Bricks010", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(roof, "PavingStones102", new Vector2(2.2f, 2.2f));
            ApplyHDWorldPbr(roofAlt, "PavingStones143", new Vector2(2.2f, 2.2f));

            Material concreteRibbed = MakeMaterial("Building_Concrete_Ribbed", Concrete);
            Material concretePanel = MakeMaterial("Building_Concrete_Panel", Concrete * 0.96f);
            Material concreteExposed = MakeMaterial("Building_Concrete_Exposed", Concrete * 0.88f);
            Material brickRed = MakeMaterial("Building_Brick_Red", Brick);
            Material brickPale = MakeMaterial("Building_Brick_Pale", Brick * 1.08f);
            Material brickDark = MakeMaterial("Building_Brick_Dark", Brick * 0.78f);
            Material brickIndustrial = MakeMaterial("Building_Brick_Industrial", Brick * 0.9f);
            Material brickWeathered = MakeMaterial("Building_Brick_Weathered", Brick * 0.82f);
            Material metalCladding = MakeMaterial("Building_Metal_Cladding", new Color(0.38f, 0.42f, 0.40f));
            Material timberCladding = MakeMaterial("Building_Timber_Cladding", new Color(0.38f, 0.29f, 0.19f));
            Material timberWeathered = MakeMaterial("Building_Timber_Weathered", new Color(0.31f, 0.27f, 0.20f));
            Material timberDark = MakeMaterial("Building_Timber_Dark", new Color(0.24f, 0.20f, 0.15f));
            ApplyHDWorldPbr(concreteRibbed, "Concrete023", new Vector2(2.4f, 2.4f));
            ApplyHDWorldPbr(concretePanel, "Concrete040", new Vector2(2.4f, 2.4f));
            ApplyHDWorldPbr(concreteExposed, "Concrete047A", new Vector2(2.4f, 2.4f));
            ApplyHDWorldPbr(brickRed, "Bricks101", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(brickPale, "Bricks106B", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(brickDark, "Bricks108A", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(brickIndustrial, "Bricks031", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(brickWeathered, "Bricks105", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(metalCladding, "Metal001", new Vector2(2.4f, 2.4f));
            ApplyHDWorldPbr(timberCladding, "Wood001", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(timberWeathered, "Wood075", new Vector2(2.1f, 2.1f));
            ApplyHDWorldPbr(timberDark, "Wood092", new Vector2(2.1f, 2.1f));

            Material tileRoof = MakeMaterial("Building_Roof_Tile", Roof);
            Material tileRoofDark = MakeMaterial("Building_Roof_Tile_Dark", Roof * 0.82f);
            Material tileRoofPale = MakeMaterial("Building_Roof_Tile_Pale", Roof * 1.06f);
            Material roofPaving = MakeMaterial("Building_Roof_Paving", Roof * 0.94f);
            Material roofSlate = MakeMaterial("Building_Roof_Slate", Roof * 0.72f);
            Material roofTimber = MakeMaterial("Building_Roof_Timber", new Color(0.30f, 0.25f, 0.18f));
            Material roofTimberWeathered = MakeMaterial("Building_Roof_Timber_Weathered", new Color(0.35f, 0.30f, 0.23f));
            Material roofTimberDark = MakeMaterial("Building_Roof_Timber_Dark", new Color(0.22f, 0.19f, 0.15f));
            ApplyHDWorldPbr(tileRoof, "Road001", new Vector2(2.2f, 2.2f));
            ApplyHDWorldPbr(tileRoofDark, "PavingStones146", new Vector2(2.2f, 2.2f));
            ApplyHDWorldPbr(tileRoofPale, "Tiles001", new Vector2(2.2f, 2.2f));
            ApplyHDWorldPbr(roofPaving, "Tiles140", new Vector2(2.2f, 2.2f));
            ApplyHDWorldPbr(roofSlate, "Tiles143", new Vector2(2.2f, 2.2f));
            ApplyHDWorldPbr(roofTimber, "PavingStones010", new Vector2(2.2f, 2.2f));
            ApplyHDWorldPbr(roofTimberWeathered, "Wood093", new Vector2(2.2f, 2.2f));
            ApplyHDWorldPbr(roofTimberDark, "Wood003", new Vector2(2.2f, 2.2f));

            Material[] wallVariants = {
                concrete, concreteAlt1, concreteAlt2, concreteAlt3, brick, brickAlt,
                concreteRibbed, concretePanel, concreteExposed, brickRed, brickPale,
                brickDark, brickIndustrial, brickWeathered, metalCladding,
                timberCladding, timberWeathered, timberDark
            };
            Material[] roofVariants = {
                roof, roofAlt, tileRoof, tileRoofDark, tileRoofPale,
                roofPaving, roofSlate, roofTimber, roofTimberWeathered, roofTimberDark
            };

            // Main arterial roads connect the map's major strategic regions.
            AddRoad(root.transform, terrain, road, edge, new Vector2(-930, -720), new Vector2(920, 700), 15f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-900, 520), new Vector2(880, 420), 11f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-820, -650), new Vector2(820, -700), 10f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-520, 900), new Vector2(-520, -900), 9f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(520, 900), new Vector2(520, -900), 9f);
            // Long-distance connectors carry the road network beyond the original city cluster
            // into the expanded 4 km operational area.
            AddRoad(root.transform, terrain, road, edge, new Vector2(-1850, -1450), new Vector2(1850, 1450), 12f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-1850, 1320), new Vector2(1850, 1320), 8f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-1750, -1320), new Vector2(1750, -1320), 8f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-1450, 1850), new Vector2(-1450, -1850), 7f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(1450, 1850), new Vector2(1450, -1850), 7f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-1850, 1700), new Vector2(1850, 1700), 6f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-1850, -1700), new Vector2(1850, -1700), 6f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(-1700, 1850), new Vector2(-1700, -1850), 6f);
            AddRoad(root.transform, terrain, road, edge, new Vector2(1700, 1850), new Vector2(1700, -1850), 6f);

            // Each settlement is a playable visual landmark. Coordinates are local
            // game-world metres, intentionally not real-world GPS positions.
            District(root.transform, terrain, wallVariants, roofVariants, glass, "КИЇВ", -500, 1100, 13, 1.0f, 0);
            District(root.transform, terrain, wallVariants, roofVariants, glass, "ЗАПОРІЖЖЯ", 550, -500, 12, 0.95f, 1);
            District(root.transform, terrain, wallVariants, roofVariants, glass, "ХАРКІВ", 1200, 1050, 12, 0.95f, 2);
            District(root.transform, terrain, wallVariants, roofVariants, glass, "ДНІПРО", 0, 100, 12, 0.95f, 3);
            District(root.transform, terrain, wallVariants, roofVariants, glass, "ЛЬВІВ", -1500, 450, 10, 0.9f, 4);
            District(root.transform, terrain, wallVariants, roofVariants, glass, "ГУЛЯЙПОЛЕ", 950, -950, 9, 0.85f, 5);
            District(root.transform, terrain, wallVariants, roofVariants, glass, "БЕРДЯНСЬК", 1400, -1450, 8, 0.85f, 6);
            District(root.transform, terrain, wallVariants, roofVariants, glass, "ДОНЕЦЬК", 1500, -100, 9, 0.9f, 7);
            District(root.transform, terrain, wallVariants, roofVariants, glass, "ЛУГАНСЬК", 1750, 650, 8, 0.9f, 8);

            // A few rural clusters between city hubs stop the terrain from reading as empty.
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВНІЧ", -80, 760, 1);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ЗАХІД", -720, -250, 2);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВДЕНЬ", 120, -820, 3);
            // Outlying villages make the larger terrain playable instead of leaving
            // the expanded map as empty decorative acreage.
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВНІЧНИЙ_РУБІЖ", -1450, 1480, 11);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_СХІДНИЙ_РУБІЖ", 1510, 1040, 12);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВДЕННО_СХІДНЕ", 1850, -1250, 13);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ЗАХІДНИЙ_РУБІЖ", -1510, -1080, 14);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВНІЧНО_ЗАХІДНЕ", -1650, 1550, 15);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВНІЧНЕ_2", -350, 1710, 16);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВНІЧНО_СХІДНЕ", 1640, 1580, 17);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_СХІДНЕ_2", 1850, 1050, 18);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВДЕННО_СХІДНЕ_2", 1850, -850, 19);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВДЕННЕ_2", 250, -1730, 20);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ПІВДЕННО_ЗАХІДНЕ", -1640, -1560, 21);
            Hamlet(root.transform, terrain, wallVariants, roofVariants, glass, "СЕЛО_ЗАХІДНЕ_2", -1730, -350, 22);
            AssetDatabase.SaveAssets();
        }

        private static void ApplyHDWorldPbr(Material material, string materialSet, Vector2 tiling)
        {
            string folder = "Assets/Game/Textures/HDWorld/" + materialSet + "/";
            if (!AssetDatabase.IsValidFolder(folder.TrimEnd('/')))
                throw new System.InvalidOperationException("Missing required 4K PBR material folder: " + folder);
            string[] colorFiles = System.IO.Directory.GetFiles(folder, "*_4K-JPG_Color.jpg");
            string[] normalFiles = System.IO.Directory.GetFiles(folder, "*_4K-JPG_NormalGL.jpg");
            if (colorFiles.Length == 0 || normalFiles.Length == 0)
                throw new System.InvalidOperationException("Incomplete 4K PBR color/normal maps for " + materialSet);
            string colorPath = colorFiles[0].Replace("\\", "/");
            string normalPath = normalFiles[0].Replace("\\", "/");
            Texture2D color = LoadRoadTexture(colorPath, false);
            Texture2D normal = LoadRoadTexture(normalPath, true);
            if (color == null || normal == null)
                throw new System.InvalidOperationException("Could not import 4K PBR maps for " + materialSet);
            material.SetTexture("_BaseMap", color);
            material.SetTexture("_MainTex", color);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTextureScale("_MainTex", tiling);
            material.SetColor("_BaseColor", Color.white);
            material.color = Color.white;
            material.SetTexture("_BumpMap", normal);
            material.SetTextureScale("_BumpMap", tiling);
            material.SetFloat("_BumpScale", 0.72f);
            material.SetFloat("_Smoothness", 0.28f);
            material.EnableKeyword("_NORMALMAP");
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        private static void ApplyRoadPbr(Material material, string textureSet, Vector2 tiling)
        {
            string folder = "Assets/Game/Textures/Ground/" + textureSet + "/";
            string albedoPath = folder + textureSet + "_1K-JPG_Color.jpg";
            string normalPath = folder + textureSet + "_1K-JPG_NormalGL.jpg";
            Texture2D albedo = LoadRoadTexture(albedoPath, false);
            Texture2D normal = LoadRoadTexture(normalPath, true);

            if (albedo != null)
            {
                material.SetTexture("_BaseMap", albedo);
                material.SetTexture("_MainTex", albedo);
                material.SetTextureScale("_BaseMap", tiling);
                material.SetTextureScale("_MainTex", tiling);
                material.color = Color.white;
                material.SetColor("_BaseColor", Color.white);
            }
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetTextureScale("_BumpMap", tiling);
                material.SetFloat("_BumpScale", 0.65f);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Smoothness", 0.2f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        private static Texture2D LoadRoadTexture(string path, bool normalMap)
        {
            if (!System.IO.File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                TextureImporterType desired = normalMap
                    ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool changed = false;
                if (importer.textureType != desired)
                {
                    importer.textureType = desired;
                    changed = true;
                }
                if (importer.sRGBTexture == normalMap)
                {
                    importer.sRGBTexture = !normalMap;
                    changed = true;
                }
                if (importer.wrapMode != TextureWrapMode.Repeat)
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                    changed = true;
                }
                if (importer.filterMode != FilterMode.Trilinear)
                {
                    importer.filterMode = FilterMode.Trilinear;
                    changed = true;
                }
                if (importer.anisoLevel != 8)
                {
                    importer.anisoLevel = 8;
                    changed = true;
                }
                // Keep the 4K source maps for desktop-quality authoring, but ship
                // a mobile-specific Android override. ASTC 6x6 at 2K cuts texture
                // memory and APK payload dramatically versus uncompressed 4K RGBA.
                if (importer.maxTextureSize != 4096)
                {
                    importer.maxTextureSize = 4096;
                    changed = true;
                }

                TextureImporterPlatformSettings androidSettings =
                    importer.GetPlatformTextureSettings("Android");
                if (!androidSettings.overridden ||
                    androidSettings.maxTextureSize != 2048 ||
                    androidSettings.format != TextureImporterFormat.ASTC_6x6 ||
                    androidSettings.compressionQuality != 50)
                {
                    androidSettings.name = "Android";
                    androidSettings.overridden = true;
                    androidSettings.maxTextureSize = 2048;
                    androidSettings.format = TextureImporterFormat.ASTC_6x6;
                    androidSettings.compressionQuality = 50;
                    androidSettings.crunchedCompression = false;
                    importer.SetPlatformTextureSettings(androidSettings);
                    changed = true;
                }
                if (changed) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material MakeMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            string path = "Assets/Game/GeneratedMaterials/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.color = color;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void AddRoad(Transform root, TacticalWorldGenerator terrain,
            Material asphalt, Material shoulder, Vector2 a, Vector2 b, float width)
        {
            // Conform both asphalt and gravel shoulder to the terrain instead of
            // placing one long flat box at the road midpoint (which floated over hills).
            AddRoadStrip(root, terrain, "ROAD_SHOULDER", shoulder, a, b, width + 3.5f, 0.045f);
            AddRoadStrip(root, terrain, "ROAD_ASPHALT", asphalt, a, b, width, 0.10f);
            AddRoadMarkings(root, terrain, a, b, width);
        }

        private static void AddRoadMarkings(Transform root, TacticalWorldGenerator terrain,
            Vector2 start, Vector2 end, float roadWidth)
        {
            Material edgeLine = MakeMaterial("Road_Marking_White", new Color(0.78f, 0.77f, 0.67f));
            Material centreLine = MakeMaterial("Road_Marking_Yellow", new Color(0.78f, 0.61f, 0.19f));
            Vector2 direction = (end - start).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x);
            AddRoadLine(root, terrain, edgeLine, start, end, side * (roadWidth * 0.43f), 0.16f,
                "ROAD_EDGE_LINE");
            AddRoadLine(root, terrain, edgeLine, start, end, side * (-roadWidth * 0.43f), 0.16f,
                "ROAD_EDGE_LINE");

            // Broken centre marking: short dashes with generous gaps, suitable for
            // the rural two-way roads on this compact tactical map.
            float total = Vector2.Distance(start, end);
            const float dashLength = 10f;
            const float dashGap = 9f;
            int dashCount = Mathf.FloorToInt(total / (dashLength + dashGap));
            for (int i = 0; i < dashCount; i++)
            {
                float from = i * (dashLength + dashGap) / total;
                float to = Mathf.Min(1f, (i * (dashLength + dashGap) + dashLength) / total);
                Vector2 a = Vector2.Lerp(start, end, from);
                Vector2 b = Vector2.Lerp(start, end, to);
                AddRoadLine(root, terrain, centreLine, a, b, Vector2.zero, 0.20f,
                    "ROAD_CENTRE_DASH");
            }

            // Small reflector posts make road edges legible at night without costly lights.
            for (int i = 1; i < 12; i++)
            {
                float t = i / 12f;
                Vector2 p = Vector2.Lerp(start, end, t);
                for (int sideIndex = -1; sideIndex <= 1; sideIndex += 2)
                {
                    Vector2 q = p + side * (roadWidth * 0.62f * sideIndex);
                    float y = terrain.SampleHeight(q.x, q.y);
                    GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    post.name = "ROAD_REFLECTOR_POST";
                    post.transform.SetParent(root, false);
                    post.transform.position = new Vector3(q.x, y + 0.42f, q.y);
                    post.transform.localScale = new Vector3(0.10f, 0.42f, 0.10f);
                    post.GetComponent<Renderer>().sharedMaterial = edgeLine;
                    Collider postCollider = post.GetComponent<Collider>();
                    if (postCollider != null) UnityEngine.Object.DestroyImmediate(postCollider);
                    GameObjectUtility.SetStaticEditorFlags(post,
                        StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                }
            }
        }

        private static void AddRoadLine(Transform root, TacticalWorldGenerator terrain,
            Material material, Vector2 start, Vector2 end, Vector2 lateralOffset,
            float lineWidth, string objectName)
        {
            Vector2 a = start + lateralOffset;
            Vector2 b = end + lateralOffset;
            Vector2 direction = (b - a).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * (lineWidth * 0.5f);
            Vector3[] vertices =
            {
                new Vector3((a + side).x, terrain.SampleHeight((a + side).x, (a + side).y) + 0.145f, (a + side).y),
                new Vector3((a - side).x, terrain.SampleHeight((a - side).x, (a - side).y) + 0.145f, (a - side).y),
                new Vector3((b + side).x, terrain.SampleHeight((b + side).x, (b + side).y) + 0.145f, (b + side).y),
                new Vector3((b - side).x, terrain.SampleHeight((b - side).x, (b - side).y) + 0.145f, (b - side).y)
            };
            Mesh mesh = new Mesh { name = objectName + "_" + meshAssetSequence };
            mesh.vertices = vertices;
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = SaveMeshAsset(mesh, objectName + "_" + meshAssetSequence++);
            GameObject line = new GameObject(objectName);
            line.transform.SetParent(root, false);
            line.AddComponent<MeshFilter>().sharedMesh = mesh;
            line.AddComponent<MeshRenderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(line,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static void AddRoadStrip(Transform parent, TacticalWorldGenerator terrain,
            string objectName, Material material, Vector2 start, Vector2 end,
            float roadWidth, float heightOffset)
        {
            const int segments = 48;
            Vector2 direction = (end - start).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * (roadWidth * 0.5f);
            var vertices = new Vector3[(segments + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector2 center = Vector2.Lerp(start, end, t);
                Vector2 left = center + side;
                Vector2 right = center - side;
                int index = i * 2;
                vertices[index] = new Vector3(left.x,
                    terrain.SampleHeight(left.x, left.y) + heightOffset, left.y);
                vertices[index + 1] = new Vector3(right.x,
                    terrain.SampleHeight(right.x, right.y) + heightOffset, right.y);
                uv[index] = new Vector2(0f, t * 12f);
                uv[index + 1] = new Vector2(1f, t * 12f);
            }

            int triangle = 0;
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                triangles[triangle++] = a;
                triangles[triangle++] = c;
                triangles[triangle++] = b;
                triangles[triangle++] = b;
                triangles[triangle++] = c;
                triangles[triangle++] = d;
            }

            var mesh = new Mesh { name = objectName + "_" + meshAssetSequence };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = SaveMeshAsset(mesh, objectName + "_" + meshAssetSequence++);
            var road = new GameObject(objectName);
            road.transform.SetParent(parent, false);
            road.AddComponent<MeshFilter>().sharedMesh = mesh;
            road.AddComponent<MeshRenderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(road,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static void District(Transform root, TacticalWorldGenerator terrain,
            Material[] wallVariants, Material[] roofVariants, Material glass,
            string name, float cx, float cz, int count, float scale, int seed)
        {
            var district = new GameObject("DISTRICT_" + name);
            district.transform.SetParent(root, false);
            district.transform.position = new Vector3(cx, terrain.SampleHeight(cx, cz), cz);
            var rng = new System.Random(24122026 + seed * 137);
            Material localRoad = MakeMaterial("LocalRoad_" + name, Asphalt);
            Material localShoulder = MakeMaterial("LocalShoulder_" + name, RoadEdge);
            ApplyRoadPbr(localRoad, "Asphalt016", new Vector2(4.4f, 15f));
            ApplyRoadPbr(localShoulder, "Ground002", new Vector2(5.5f, 13.3f));

            // A repeatable six-by-six street district replaces the sparse ring of
            // isolated houses. Roads run between plots, leaving collision-safe
            // building footprints and navigable vehicle lanes through every city.
            const int plotsPerAxis = 6;
            const float plotSpacing = 30f;
            const float firstPlotOffset = -75f;
            int buildingIndex = 0;
            for (int zIndex = 0; zIndex < plotsPerAxis; zIndex++)
            for (int xIndex = 0; xIndex < plotsPerAxis; xIndex++)
            {
                float x = cx + firstPlotOffset + xIndex * plotSpacing +
                          ((float)rng.NextDouble() - 0.5f) * 3f;
                float z = cz + firstPlotOffset + zIndex * plotSpacing +
                          ((float)rng.NextDouble() - 0.5f) * 3f;
                float w = (9f + (float)rng.NextDouble() * 5.5f) * scale;
                float depth = (8f + (float)rng.NextDouble() * 5.5f) * scale;
                float h = (5f + (float)rng.NextDouble() * 10f) * scale;
                float yaw = Mathf.Round((float)rng.NextDouble() * 3f) * 90f;
                Vector3 pos = new Vector3(x, terrain.SampleHeight(x, z), z);
                bool rural = (buildingIndex + seed) % 5 == 0;
                Material wall = wallVariants[(buildingIndex + seed) % wallVariants.Length];
                Material selectedRoof = roofVariants[(buildingIndex * 3 + seed) % roofVariants.Length];
                BuildHouse(district.transform, "BUILDING_" + buildingIndex, pos, w, depth, h, yaw,
                    wall, selectedRoof, glass, rural);
                buildingIndex++;
            }

            // Perpendicular local streets connect each block to the district's
            // arterial road; the same terrain-conforming mesh is used by vehicles.
            for (int lane = 0; lane < plotsPerAxis - 1; lane++)
            {
                float offset = firstPlotOffset + (lane + 1) * plotSpacing - plotSpacing * 0.5f;
                AddRoadStrip(district.transform, terrain, "CITY_STREET_EW", localShoulder,
                    new Vector2(cx - 112f, cz + offset), new Vector2(cx + 112f, cz + offset),
                    9f, 0.045f);
                AddRoadStrip(district.transform, terrain, "CITY_STREET_EW_ASPHALT", localRoad,
                    new Vector2(cx - 112f, cz + offset), new Vector2(cx + 112f, cz + offset),
                    5.5f, 0.10f);
                AddRoadStrip(district.transform, terrain, "CITY_STREET_NS", localShoulder,
                    new Vector2(cx + offset, cz - 112f), new Vector2(cx + offset, cz + 112f),
                    9f, 0.045f);
                AddRoadStrip(district.transform, terrain, "CITY_STREET_NS_ASPHALT", localRoad,
                    new Vector2(cx + offset, cz - 112f), new Vector2(cx + offset, cz + 112f),
                    5.5f, 0.10f);
            }

            // Mark every internal junction with one combined zebra-crossing mesh
            // per intersection, keeping draw calls and generated asset count low.
            for (int zLane = 0; zLane < plotsPerAxis - 1; zLane++)
            for (int xLane = 0; xLane < plotsPerAxis - 1; xLane++)
            {
                float x = cx + firstPlotOffset + (xLane + 1) * plotSpacing - plotSpacing * 0.5f;
                float z = cz + firstPlotOffset + (zLane + 1) * plotSpacing - plotSpacing * 0.5f;
                AddCityCrosswalk(district.transform, terrain, x, z);
            }

            AddRoad(district.transform, terrain, localRoad, localShoulder,
                new Vector2(cx - 110f, cz), new Vector2(cx + 110f, cz), 5.5f);
            BuildStreetLights(district.transform, terrain, cx, cz, name);
        }

        private static void AddCityCrosswalk(Transform parent, TacticalWorldGenerator terrain,
            float centerX, float centerZ)
        {
            const int stripesPerDirection = 5;
            const float stripeWidth = 0.52f;
            const float stripeLength = 5.4f;
            const float spacing = 0.92f;
            const float surfaceOffset = 0.155f;
            var vertices = new Vector3[stripesPerDirection * 2 * 4];
            var triangles = new int[stripesPerDirection * 2 * 6];
            int vertex = 0;
            int triangle = 0;

            // Two perpendicular zebra crossings share one mesh and one material.
            for (int direction = 0; direction < 2; direction++)
            for (int stripe = 0; stripe < stripesPerDirection; stripe++)
            {
                float lateral = (stripe - (stripesPerDirection - 1) * 0.5f) * spacing;
                Vector2 a, b;
                if (direction == 0)
                {
                    a = new Vector2(centerX + lateral - stripeWidth * 0.5f,
                        centerZ - stripeLength * 0.5f);
                    b = new Vector2(centerX + lateral + stripeWidth * 0.5f,
                        centerZ + stripeLength * 0.5f);
                }
                else
                {
                    a = new Vector2(centerX - stripeLength * 0.5f,
                        centerZ + lateral - stripeWidth * 0.5f);
                    b = new Vector2(centerX + stripeLength * 0.5f,
                        centerZ + lateral + stripeWidth * 0.5f);
                }

                vertices[vertex] = new Vector3(a.x, terrain.SampleHeight(a.x, a.y) + surfaceOffset, a.y);
                vertices[vertex + 1] = new Vector3(b.x, terrain.SampleHeight(b.x, b.y) + surfaceOffset, b.y);
                vertices[vertex + 2] = new Vector3(a.x, terrain.SampleHeight(a.x, a.y) + surfaceOffset, b.y);
                vertices[vertex + 3] = new Vector3(b.x, terrain.SampleHeight(b.x, b.y) + surfaceOffset, a.y);
                triangles[triangle++] = vertex;
                triangles[triangle++] = vertex + 2;
                triangles[triangle++] = vertex + 1;
                triangles[triangle++] = vertex + 1;
                triangles[triangle++] = vertex + 2;
                triangles[triangle++] = vertex + 3;
                vertex += 4;
            }

            Material paint = MakeMaterial("City_Crosswalk_Paint", new Color(0.88f, 0.87f, 0.80f));
            Mesh mesh = new Mesh { name = "CITY_CROSSWALK_" + meshAssetSequence };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = SaveMeshAsset(mesh, "CITY_CROSSWALK_" + meshAssetSequence++);
            GameObject crossing = new GameObject("ZEBRA_CROSSING");
            crossing.transform.SetParent(parent, false);
            crossing.AddComponent<MeshFilter>().sharedMesh = mesh;
            crossing.AddComponent<MeshRenderer>().sharedMaterial = paint;
            GameObjectUtility.SetStaticEditorFlags(crossing,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static void BuildStreetLights(Transform parent, TacticalWorldGenerator terrain,
            float centerX, float centerZ, string districtName)
        {
            Material poleMaterial = MakeMaterial("StreetLight_Pole", new Color(0.16f, 0.17f, 0.16f));
            Material lampMaterial = MakeMaterial("StreetLight_Emitter", new Color(1f, 0.78f, 0.42f));
            if (lampMaterial.HasProperty("_EmissionColor"))
            {
                lampMaterial.EnableKeyword("_EMISSION");
                lampMaterial.SetColor("_EmissionColor", new Color(1f, 0.48f, 0.12f) * 1.8f);
                EditorUtility.SetDirty(lampMaterial);
            }

            for (int i = 0; i < 5; i++)
            {
                float x = centerX - 92f + i * 46f;
                float z = centerZ + 5.2f;
                float ground = terrain.SampleHeight(x, z);
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = "STREET_LIGHT_POLE_" + districtName + "_" + i;
                pole.transform.SetParent(parent, false);
                pole.transform.position = new Vector3(x, ground + 4.1f, z);
                pole.transform.localScale = new Vector3(0.12f, 4.1f, 0.12f);
                pole.GetComponent<Renderer>().sharedMaterial = poleMaterial;
                Collider poleCollider = pole.GetComponent<Collider>();
                if (poleCollider != null) UnityEngine.Object.DestroyImmediate(poleCollider);

                GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                arm.name = "STREET_LIGHT_ARM";
                arm.transform.SetParent(parent, false);
                arm.transform.position = new Vector3(x, ground + 7.78f, z - 0.45f);
                arm.transform.localScale = new Vector3(0.10f, 0.10f, 0.85f);
                arm.GetComponent<Renderer>().sharedMaterial = poleMaterial;
                Collider armCollider = arm.GetComponent<Collider>();
                if (armCollider != null) UnityEngine.Object.DestroyImmediate(armCollider);

                GameObject emitter = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                emitter.name = "STREET_LIGHT_EMITTER";
                emitter.transform.SetParent(parent, false);
                emitter.transform.position = new Vector3(x, ground + 7.62f, z - 0.86f);
                emitter.transform.localScale = new Vector3(0.22f, 0.10f, 0.28f);
                emitter.GetComponent<Renderer>().sharedMaterial = lampMaterial;
                Collider emitterCollider = emitter.GetComponent<Collider>();
                if (emitterCollider != null) UnityEngine.Object.DestroyImmediate(emitterCollider);
            }
        }

        private static void Hamlet(Transform root, TacticalWorldGenerator terrain,
            Material[] wallVariants, Material[] roofVariants, Material glass,
            string name, float cx, float cz, int seed)
        {
            var group = new GameObject(name);
            group.transform.SetParent(root, false);
            var rng = new System.Random(seed * 909 + 88);
            for (int i = 0; i < 6; i++)
            {
                float x = cx + (float)(rng.NextDouble() - 0.5) * 105f;
                float z = cz + (float)(rng.NextDouble() - 0.5) * 105f;
                Vector3 pos = new Vector3(x, terrain.SampleHeight(x, z), z);
                Material wall = wallVariants[(i + seed) % wallVariants.Length];
                Material selectedRoof = roofVariants[(i + seed) % roofVariants.Length];
                BuildHouse(group.transform, "HOUSE_" + i, pos, 8f, 7f, 4.2f,
                    rng.Next(0, 4) * 90f, wall, selectedRoof, glass, true);
            }
        }

        private static void BuildHouse(Transform parent, string name, Vector3 position,
            float width, float depth, float height, float yaw,
            Material wallMaterial, Material roofMaterial, Material glassMaterial, bool rural)
        {
            var house = new GameObject(name);
            house.transform.SetParent(parent, false);
            house.transform.position = position;
            house.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Wall body, roof gable and roof planes are real mesh geometry, not visible capsules.
            float halfW = width * 0.5f, halfD = depth * 0.5f;
            float wallH = height * 0.78f, ridgeH = height;
            string meshKey = name + "_" + meshAssetSequence++;
            Mesh walls = new Mesh { name = meshKey + "_Walls" };
            walls.vertices = new[] {
                new Vector3(-halfW,0,-halfD), new Vector3(halfW,0,-halfD),
                new Vector3(halfW,wallH,-halfD), new Vector3(-halfW,wallH,-halfD),
                new Vector3(-halfW,0,halfD), new Vector3(halfW,0,halfD),
                new Vector3(halfW,wallH,halfD), new Vector3(-halfW,wallH,halfD),
                new Vector3(0,ridgeH,-halfD), new Vector3(0,ridgeH,halfD)
            };
            walls.triangles = new[] {
                0,2,1, 0,3,2, 4,5,6, 4,6,7,
                0,1,5, 0,5,4, 1,2,6, 1,6,5,
                2,3,8, 2,8,6, 6,8,9, 6,9,7,
                3,0,4, 3,4,7
            };
            walls.RecalculateNormals();
            walls = SaveMeshAsset(walls, meshKey + "_Walls");
            var wallObject = new GameObject("WALLS");
            wallObject.transform.SetParent(house.transform, false);
            wallObject.AddComponent<MeshFilter>().sharedMesh = walls;
            wallObject.AddComponent<MeshRenderer>().sharedMaterial = wallMaterial;
            wallObject.AddComponent<MeshCollider>().sharedMesh = walls;

            Mesh roof = new Mesh { name = meshKey + "_Roof" };
            roof.vertices = new[] {
                new Vector3(-halfW-0.45f,wallH,-halfD-0.45f),
                new Vector3(0,ridgeH+0.2f,-halfD-0.45f),
                new Vector3(-halfW-0.45f,wallH,halfD+0.45f),
                new Vector3(0,ridgeH+0.2f,halfD+0.45f),
                new Vector3(halfW+0.45f,wallH,-halfD-0.45f),
                new Vector3(halfW+0.45f,wallH,halfD+0.45f)
            };
            roof.triangles = new[] { 0,1,2, 2,1,3, 1,4,3, 3,4,5 };
            roof.RecalculateNormals();
            roof = SaveMeshAsset(roof, meshKey + "_Roof");
            var roofObject = new GameObject("GABLED_ROOF");
            roofObject.transform.SetParent(house.transform, false);
            roofObject.AddComponent<MeshFilter>().sharedMesh = roof;
            roofObject.AddComponent<MeshRenderer>().sharedMaterial = roofMaterial;

            // Simple dark window apertures on front/back facades; collision stays on wall mesh.
            int windowCount = rural ? 2 : 3;
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < windowCount; i++)
            {
                float wx = (i - (windowCount - 1) * 0.5f) * width * 0.26f;
                var window = GameObject.CreatePrimitive(PrimitiveType.Quad);
                window.name = "WINDOW";
                window.transform.SetParent(house.transform, false);
                window.transform.localPosition = new Vector3(wx, wallH * 0.56f, side * (halfD + 0.012f));
                window.transform.localRotation = Quaternion.Euler(0f, side == 1 ? 180f : 0f, 0f);
                window.transform.localScale = new Vector3(width * 0.12f, height * 0.18f, 1f);
                window.GetComponent<Renderer>().sharedMaterial = glassMaterial;
                UnityEngine.Object.DestroyImmediate(window.GetComponent<Collider>());
            }

            // Every authored settlement building is enterable. The doorway trigger
            // sits outside the front wall; the server moves the owner into this
            // furnished interior and back outside through the same portal.
            CreateInteriorBox(house.transform, "INTERIOR_FLOOR",
                new Vector3(0f, 0.045f, 0f),
                new Vector3(Mathf.Max(3f, width - 0.45f), 0.09f, Mathf.Max(3f, depth - 0.45f)),
                roofMaterial, true);
            CreateInteriorBox(house.transform, "INTERIOR_PARTITION",
                new Vector3(width * 0.12f, wallH * 0.30f, depth * 0.12f),
                new Vector3(0.12f, wallH * 0.60f, depth * 0.34f), wallMaterial, true);
            CreateInteriorBox(house.transform, "INTERIOR_TABLE",
                new Vector3(-width * 0.18f, 0.48f, depth * 0.12f),
                new Vector3(Mathf.Min(1.8f, width * 0.28f), 0.12f, 0.85f), wallMaterial, true);
            CreateInteriorBox(house.transform, "INTERIOR_STORAGE",
                new Vector3(width * 0.30f, 0.55f, depth * 0.28f),
                new Vector3(0.75f, 1.1f, 0.65f), roofMaterial, true);

            var entry = house.AddComponent<BuildingEntryPoint>();
            entry.Configure(
                new Vector3(0f, 0.12f, 0f),
                new Vector3(0f, 0f, -halfD - 2.8f),
                new Vector3(0f, 1.05f, -halfD - 1.0f),
                new Vector3(2.4f, 2.2f, 1.9f));
            CreateInteriorBox(house.transform, "FRONT_DOOR",
                new Vector3(0f, 1.02f, -halfD - 0.035f),
                new Vector3(1.05f, 2.02f, 0.09f), roofMaterial, false);
        }



        private static void CreateInteriorBox(Transform parent, string objectName,
            Vector3 localPosition, Vector3 localScale, Material material, bool collider)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = objectName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
            {
                Collider shape = part.GetComponent<Collider>();
                if (shape != null) UnityEngine.Object.DestroyImmediate(shape);
            }
            GameObjectUtility.SetStaticEditorFlags(part,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = PathParent(path);
            string leaf = path.Substring(parent.Length + 1);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static string PathParent(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash > 0 ? path.Substring(0, slash) : "Assets";
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string name)
        {
            string safe = name.Replace("/", "_").Replace("\\\\", "_").Replace(" ", "_");
            string path = "Assets/Game/GeneratedMeshes/" + safe + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        private static void MakeBox(Transform parent, string name, Vector3 position,
            Vector3 scale, float yaw, Material material, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }
    }
}
#endif
