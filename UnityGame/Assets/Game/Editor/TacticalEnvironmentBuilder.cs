#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Adds low-cost forest belts and destructible-looking tactical cover geometry
    /// to the generated world. This is procedural scene dressing, not final photoreal art.
    /// </summary>
    public static class TacticalEnvironmentBuilder
    {
        private const string RootName = "TACTICAL FORESTS AND COVER";
        private const string MeshPath = "Assets/Game/GeneratedMeshes/LowPolyPineTree.asset";
        private const string Materials = "Assets/Game/GeneratedMaterials";

        public static void Build(TacticalWorldGenerator terrain)
        {
            if (terrain == null) throw new ArgumentNullException(nameof(terrain));
            GameObject old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            EnsureFolder("Assets/Game");
            EnsureFolder("Assets/Game/GeneratedMeshes");
            EnsureFolder(Materials);

            var root = new GameObject(RootName);
            Material treeMaterial = MakeMaterial("Pine_Foliage", new Color(0.13f, 0.24f, 0.16f));
            Material trunkMaterial = MakeMaterial("Pine_Bark", new Color(0.22f, 0.16f, 0.10f));
            Material sandbagMaterial = MakeMaterial("Sandbag_Olive", new Color(0.39f, 0.39f, 0.27f));
            Material barrierMaterial = MakeMaterial("Cover_Concrete", new Color(0.42f, 0.43f, 0.39f));
            Mesh treeMesh = LoadOrCreateTreeMesh();
            Mesh brushMesh = BuildFieldBrushMesh();
            GameObject rockSource = LoadNatureModel("MossyGraniteRocks_LOD1.glb");
            GameObject[] forestSpecies =
            {
                LoadNatureModel("ScotsPine_LOD1.glb"),
                LoadNatureModel("NorwaySpruce_LOD1.glb"),
                LoadNatureModel("LombardyPoplar_LOD1.glb"),
                LoadNatureModel("DeadSpruce_LOD1.glb")
            };

            var forests = new[]
            {
                new Vector3(-790f, 0f, -430f),
                new Vector3(-330f, 0f, 40f),
                new Vector3(40f, 0f, 760f),
                new Vector3(760f, 0f, 790f),
                new Vector3(850f, 0f, -440f),
                new Vector3(-850f, 0f, 850f),
                new Vector3(120f, 0f, -880f),
                // Outer woodland patches extend the playable 4 km battlefield beyond
                // the original central cluster and give the new rural settlements cover.
                new Vector3(-1640f, 0f, 1450f),
                new Vector3(-420f, 0f, 1630f),
                new Vector3(1540f, 0f, 1500f),
                new Vector3(1660f, 0f, 420f),
                new Vector3(1510f, 0f, -1500f),
                new Vector3(320f, 0f, -1620f),
                new Vector3(-1510f, 0f, -1480f),
                new Vector3(-1660f, 0f, -420f)
            };
            var rng = new System.Random(24122526);
            int treeIndex = 0;
            for (int patch = 0; patch < forests.Length; patch++)
            {
                Vector3 center = forests[patch];
                int count = patch == 3 ? 40 : 56;
                for (int i = 0; i < count; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float radius = Mathf.Sqrt((float)rng.NextDouble()) * (patch == 3 ? 95f : 125f);
                    float x = Mathf.Clamp(center.x + Mathf.Cos(angle) * radius, -1980f, 1980f);
                    float z = Mathf.Clamp(center.z + Mathf.Sin(angle) * radius, -1980f, 1980f);
                    Vector3 position = new Vector3(x, terrain.SampleHeight(x, z), z);
                    int speciesSlot = treeIndex % 12;
                    int species = speciesSlot == 0 ? 0 : speciesSlot == 1 ? 1 :
                        speciesSlot == 2 ? 2 : speciesSlot == 11 ? 3 :
                        (speciesSlot % 2 == 0 ? 0 : 1);
                    float scale = species == 3
                        ? 0.48f + (float)rng.NextDouble() * 0.24f
                        : 0.42f + (float)rng.NextDouble() * 0.20f;
                    float yaw = (float)rng.NextDouble() * 360f;
                    GameObject importedSpecies = forestSpecies[species];
                    if (importedSpecies != null)
                        CreateImportedTree(root.transform, importedSpecies, treeMesh,
                            treeMaterial, trunkMaterial, position, scale, yaw, treeIndex);
                    else
                        CreateTree(root.transform, treeMesh, position,
                            0.78f + (float)rng.NextDouble() * 0.52f,
                            yaw, treeMaterial, trunkMaterial, treeIndex);
                    treeIndex++;
                }
            }

            BuildBrushAndRockBelts(root.transform, terrain, rng, brushMesh, rockSource);
            BuildAgriculturalFields(root.transform, terrain);

            SectorCapturePoint[] sectors = UnityEngine.Object.FindObjectsByType<SectorCapturePoint>(
                FindObjectsSortMode.None);
            foreach (SectorCapturePoint sector in sectors)
                if (sector != null) BuildSectorCover(root.transform, sector, sandbagMaterial,
                    barrierMaterial, terrain);

            Debug.Log("[Nezlamnyi Rubizh] Environment dressing generated: " +
                treeIndex + " mixed-species 3D forest trees, denser brush/rock belts and " + sectors.Length + " sector cover sites.");
            AssetDatabase.SaveAssets();
        }


        // Dense low-cost undergrowth and rock outcrops break up the flat ground
        // between forest patches and provide readable visual landmarks at distance.
        private static void BuildBrushAndRockBelts(Transform root, TacticalWorldGenerator terrain,
            System.Random rng, Mesh brushMesh, GameObject rockSource)
        {
            Material brushMaterial = MakeMaterial("Field_Brush_Green", new Color(0.19f, 0.27f, 0.16f));
            Material dryBrushMaterial = MakeMaterial("Field_Brush_Dry", new Color(0.34f, 0.31f, 0.20f));
            Material rockMaterial = MakeMaterial("Field_Rock", new Color(0.31f, 0.33f, 0.32f));
            Vector3[] belts =
            {
                new Vector3(-610f, 0f, -180f), new Vector3(-180f, 0f, 390f),
                new Vector3(260f, 0f, 610f), new Vector3(620f, 0f, 180f),
                new Vector3(410f, 0f, -620f), new Vector3(-420f, 0f, 650f),
                new Vector3(-720f, 0f, 430f), new Vector3(760f, 0f, -520f),
                // Brush and rock belts around the eight outer settlements.
                new Vector3(-1510f, 0f, 1450f), new Vector3(-420f, 0f, 1500f),
                new Vector3(1500f, 0f, 1450f), new Vector3(1550f, 0f, 420f),
                new Vector3(1450f, 0f, -1480f), new Vector3(300f, 0f, -1510f),
                new Vector3(-1480f, 0f, -1450f), new Vector3(-1540f, 0f, -420f)
            };

            int bushCount = 0;
            int rockCount = 0;
            for (int belt = 0; belt < belts.Length; belt++)
            {
                Vector3 center = belts[belt];
                for (int i = 0; i < 34; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float radius = 18f + (float)rng.NextDouble() * 72f;
                    float x = Mathf.Clamp(center.x + Mathf.Cos(angle) * radius, -990f, 990f);
                    float z = Mathf.Clamp(center.z + Mathf.Sin(angle) * radius, -990f, 990f);
                    float y = terrain.SampleHeight(x, z);
                    GameObject bush = new GameObject("FIELD_BRUSH_" + bushCount.ToString("000"));
                    bush.transform.SetParent(root, false);
                    bush.transform.position = new Vector3(x, y + 0.34f, z);
                    bush.transform.rotation = Quaternion.Euler(
                        (float)rng.NextDouble() * 18f, (float)rng.NextDouble() * 360f, 0f);
                    float size = 0.65f + (float)rng.NextDouble() * 0.9f;
                    bush.transform.localScale = new Vector3(size * 1.4f, size, size * 1.2f);
                    bush.AddComponent<MeshFilter>().sharedMesh = brushMesh;
                    MeshRenderer bushRenderer = bush.AddComponent<MeshRenderer>();
                    bushRenderer.sharedMaterial = (i % 4 == 0) ? dryBrushMaterial : brushMaterial;
                    bushRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    bushRenderer.receiveShadows = true;
                    GameObjectUtility.SetStaticEditorFlags(bush,
                        StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    bushCount++;
                }

                for (int i = 0; i < 6; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float radius = 25f + (float)rng.NextDouble() * 62f;
                    float x = Mathf.Clamp(center.x + Mathf.Cos(angle) * radius, -990f, 990f);
                    float z = Mathf.Clamp(center.z + Mathf.Sin(angle) * radius, -990f, 990f);
                    float y = terrain.SampleHeight(x, z);
                    GameObject rock;
                    if (rockSource != null)
                    {
                        rock = PrefabUtility.InstantiatePrefab(rockSource) as GameObject;
                        if (rock == null) rock = UnityEngine.Object.Instantiate(rockSource);
                    }
                    else
                    {
                        rock = new GameObject("ROCK_OUTCROP_" + rockCount.ToString("000"));
                        rock.AddComponent<MeshFilter>().sharedMesh = BuildFieldRockMesh();
                        rock.AddComponent<MeshRenderer>().sharedMaterial = rockMaterial;
                    }
                    rock.name = "ROCK_OUTCROP_" + rockCount.ToString("000");
                    rock.transform.SetParent(root, false);
                    rock.transform.position = new Vector3(x, y + 0.18f, z);
                    rock.transform.rotation = Quaternion.Euler(
                        (float)rng.NextDouble() * 25f, (float)rng.NextDouble() * 360f,
                        (float)rng.NextDouble() * 12f);
                    float sx = 0.8f + (float)rng.NextDouble() * 1.5f;
                    float sy = 0.45f + (float)rng.NextDouble() * 0.8f;
                    float sz = 0.8f + (float)rng.NextDouble() * 1.4f;
                    rock.transform.localScale = new Vector3(sx, sy, sz);
                    foreach (Collider rockCollider in rock.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(rockCollider);
                    GameObjectUtility.SetStaticEditorFlags(rock,
                        StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    rockCount++;
                }
            }

            Debug.Log("[Nezlamnyi Rubizh] Field dressing generated: " + bushCount +
                " brush clusters and " + rockCount + " rock outcrops.");
        }

        // Ukrainian rural landscapes need more than tree clusters: these shared,
        // batched crop-row meshes add broad agricultural fields without thousands of
        // individual GameObjects or per-plant draw calls.
        private static void BuildAgriculturalFields(Transform root, TacticalWorldGenerator terrain)
        {
            Vector3[] centers =
            {
                new Vector3(-1510f, 0f, 930f), new Vector3(-980f, 0f, 1570f),
                new Vector3(-260f, 0f, 1510f), new Vector3(680f, 0f, 1510f),
                new Vector3(1510f, 0f, 1030f), new Vector3(1510f, 0f, -820f),
                new Vector3(520f, 0f, -1510f), new Vector3(-1180f, 0f, -1510f)
            };
            Material greenCrop = MakeMaterial("Field_Winter_Wheat", new Color(0.34f, 0.43f, 0.20f));
            Material dryCrop = MakeMaterial("Field_Dry_Stubble", new Color(0.48f, 0.40f, 0.23f));

            for (int fieldIndex = 0; fieldIndex < centers.Length; fieldIndex++)
            {
                Vector3 center = centers[fieldIndex];
                float rotation = (fieldIndex * 23f + 11f) * Mathf.Deg2Rad;
                float cos = Mathf.Cos(rotation);
                float sin = Mathf.Sin(rotation);
                var vertices = new List<Vector3>(8000);
                var triangles = new List<int>(12000);

                const int rows = 18;
                const int plantsPerRow = 24;
                const float rowSpacing = 3.1f;
                const float plantSpacing = 2.7f;
                for (int row = 0; row < rows; row++)
                {
                    float rowOffset = (row - (rows - 1) * 0.5f) * rowSpacing;
                    for (int plant = 0; plant < plantsPerRow; plant++)
                    {
                        float along = (plant - (plantsPerRow - 1) * 0.5f) * plantSpacing;
                        float jitter = Mathf.Sin((row + 1) * 17.3f + plant * 8.1f) * 0.38f;
                        float localX = rowOffset + jitter;
                        float localZ = along;
                        float worldX = center.x + localX * cos - localZ * sin;
                        float worldZ = center.z + localX * sin + localZ * cos;
                        float ground = terrain.SampleHeight(worldX, worldZ);
                        float height = 0.62f + Mathf.Abs(Mathf.Sin(row * 4.7f + plant * 2.3f)) * 0.34f;
                        float lean = Mathf.Sin(row * 3.1f + plant * 5.7f) * 0.12f;
                        Vector3 basePoint = new Vector3(worldX - center.x, ground, worldZ - center.z);
                        Vector3 forward = new Vector3(cos, 0f, sin);
                        Vector3 side = new Vector3(-sin, 0f, cos);

                        // One narrow stem and three crossed leaves form a compact
                        // wheat clump; each clump is merged into the field mesh.
                        AddCropQuad(vertices, triangles, basePoint,
                            basePoint + Vector3.up * height + forward * lean,
                            side * 0.035f, new Vector3(0f, 0.015f, 0f));
                        Vector3 leafOrigin = basePoint + Vector3.up * (height * 0.48f);
                        AddCropQuad(vertices, triangles, leafOrigin,
                            leafOrigin + Vector3.up * 0.20f + forward * 0.22f,
                            side * 0.045f, forward * 0.035f);
                        AddCropQuad(vertices, triangles, leafOrigin + Vector3.up * 0.08f,
                            leafOrigin + Vector3.up * 0.29f - forward * 0.19f,
                            side * 0.04f, -forward * 0.03f);
                    }
                }

                Mesh fieldMesh = new Mesh { name = "Batched_Wheat_Field_" + fieldIndex };
                fieldMesh.indexFormat = vertices.Count > 65535
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16;
                fieldMesh.SetVertices(vertices);
                fieldMesh.SetTriangles(triangles, 0);
                fieldMesh.RecalculateNormals();
                fieldMesh.RecalculateBounds();

                var field = new GameObject("AGRICULTURAL_FIELD_" + fieldIndex.ToString("00"));
                field.transform.SetParent(root, false);
                field.transform.position = center;
                field.AddComponent<MeshFilter>().sharedMesh = fieldMesh;
                MeshRenderer renderer = field.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = fieldIndex % 3 == 0 ? dryCrop : greenCrop;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
                GameObjectUtility.SetStaticEditorFlags(field,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
        }

        private static void AddCropQuad(List<Vector3> vertices, List<int> triangles,
            Vector3 bottom, Vector3 top, Vector3 halfWidth, Vector3 lean)
        {
            int start = vertices.Count;
            vertices.Add(bottom - halfWidth);
            vertices.Add(bottom + halfWidth);
            vertices.Add(top + lean + halfWidth * 0.35f);
            vertices.Add(top + lean - halfWidth * 0.35f);
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }

        private static void BuildSectorCover(Transform root, SectorCapturePoint sector,
            Material sandbag, Material concrete, TacticalWorldGenerator terrain)
        {
            Vector3 center = sector.transform.position;
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                float x = center.x + Mathf.Cos(angle) * 10.5f;
                float z = center.z + Mathf.Sin(angle) * 10.5f;
                float y = terrain.SampleHeight(x, z);
                var sandbagWall = new GameObject("SANDBAG_WALL_" + sector.name + "_" + i);
                sandbagWall.transform.SetParent(root, false);
                sandbagWall.transform.position = new Vector3(x, y + 0.2f, z);
                sandbagWall.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                for (int bagIndex = 0; bagIndex < 3; bagIndex++)
                {
                    GameObject bag = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    bag.name = "SANDBAG_" + sector.name + "_" + i + "_" + bagIndex;
                    bag.transform.SetParent(sandbagWall.transform, false);
                    bag.transform.localPosition = new Vector3((bagIndex - 1) * 0.8f, 0.22f, 0f);
                    bag.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    bag.transform.localScale = new Vector3(0.42f, 0.52f, 0.42f);
                    bag.GetComponent<Renderer>().sharedMaterial = sandbag;
                }
            }

            for (int i = 0; i < 2; i++)
            {
                float angle = (i == 0 ? 0.5f : 3.5f) * Mathf.PI / 3f;
                float x = center.x + Mathf.Cos(angle) * 17f;
                float z = center.z + Mathf.Sin(angle) * 17f;
                float y = terrain.SampleHeight(x, z);
                GameObject barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                barrier.name = "CONCRETE_BARRIER_" + sector.name + "_" + i;
                barrier.transform.SetParent(root, false);
                barrier.transform.position = new Vector3(x, y + 0.65f, z);
                barrier.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                barrier.transform.localScale = new Vector3(3.6f, 1.3f, 0.9f);
                barrier.GetComponent<Renderer>().sharedMaterial = concrete;
            }

            // Supply crates add recognizable field logistics props at each objective.
            Material crateMaterial = MakeMaterial("Sector_Supply_Crate", new Color(0.24f, 0.28f, 0.20f));
            Material crateBandMaterial = MakeMaterial("Sector_Crate_Straps", new Color(0.12f, 0.14f, 0.12f));
            for (int i = 0; i < 2; i++)
            {
                float angle = (i * 2.0f + 1.0f) * Mathf.PI / 2f;
                float x = center.x + Mathf.Cos(angle) * 7.2f;
                float z = center.z + Mathf.Sin(angle) * 7.2f;
                float y = terrain.SampleHeight(x, z);
                GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "SECTOR_SUPPLY_CRATE_" + sector.name + "_" + i;
                crate.transform.SetParent(root, false);
                crate.transform.position = new Vector3(x, y + 0.48f, z);
                crate.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                crate.transform.localScale = new Vector3(1.15f, 0.92f, 0.88f);
                crate.GetComponent<Renderer>().sharedMaterial = crateMaterial;

                GameObject strap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strap.name = "CRATE_STRAP";
                strap.transform.SetParent(crate.transform, false);
                strap.transform.localPosition = Vector3.zero;
                strap.transform.localScale = new Vector3(0.12f, 1.02f, 1.015f);
                strap.GetComponent<Renderer>().sharedMaterial = crateBandMaterial;
                Collider strapCollider = strap.GetComponent<Collider>();
                if (strapCollider != null) UnityEngine.Object.DestroyImmediate(strapCollider);
            }
        }


        private static Mesh BuildFieldBrushMesh()
        {
            const int segments = 8;
            const int rings = 5;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3[] centers =
            {
                new Vector3(-0.24f, 0.02f, 0f), new Vector3(0.22f, 0.04f, 0.08f),
                new Vector3(0f, 0.12f, -0.20f), new Vector3(0.04f, -0.02f, 0.22f),
                new Vector3(-0.02f, 0.20f, 0.02f)
            };
            Vector3[] scales =
            {
                new Vector3(0.72f, 0.66f, 0.68f), new Vector3(0.68f, 0.62f, 0.72f),
                new Vector3(0.62f, 0.58f, 0.65f), new Vector3(0.62f, 0.55f, 0.62f),
                new Vector3(0.54f, 0.52f, 0.54f)
            };
            for (int lobe = 0; lobe < centers.Length; lobe++)
            {
                int start = vertices.Count;
                for (int ring = 0; ring <= rings; ring++)
                {
                    float theta = Mathf.PI * ring / rings;
                    for (int segment = 0; segment <= segments; segment++)
                    {
                        float phi = 2f * Mathf.PI * segment / segments;
                        Vector3 unit = new Vector3(
                            Mathf.Sin(theta) * Mathf.Cos(phi),
                            Mathf.Cos(theta),
                            Mathf.Sin(theta) * Mathf.Sin(phi));
                        vertices.Add(centers[lobe] + Vector3.Scale(unit, scales[lobe] * 0.5f));
                    }
                }
                for (int ring = 0; ring < rings; ring++)
                for (int segment = 0; segment < segments; segment++)
                {
                    int a = start + ring * (segments + 1) + segment;
                    int b = a + segments + 1;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    triangles.Add(a + 1); triangles.Add(b + 1); triangles.Add(b);
                }
            }
            Mesh mesh = new Mesh { name = "Shared_MultiLobed_FieldBrush" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildFieldRockMesh()
        {
            Vector3[] vertices =
            {
                new Vector3(-0.50f, -0.18f, -0.38f), new Vector3(0.42f, -0.22f, -0.44f),
                new Vector3(0.52f, -0.16f, 0.30f), new Vector3(-0.42f, -0.20f, 0.48f),
                new Vector3(-0.34f, 0.28f, -0.22f), new Vector3(0.24f, 0.42f, -0.16f),
                new Vector3(0.38f, 0.20f, 0.26f), new Vector3(-0.22f, 0.30f, 0.34f),
                new Vector3(0.02f, 0.52f, 0.04f)
            };
            int[] triangles =
            {
                0, 4, 5, 0, 5, 1, 1, 5, 8, 1, 8, 6,
                6, 8, 7, 6, 7, 2, 2, 7, 4, 2, 4, 3,
                3, 4, 0, 4, 7, 8, 4, 8, 5, 7, 3, 8,
                3, 0, 8, 0, 1, 8, 1, 6, 8, 6, 2, 8
            };
            Mesh mesh = new Mesh { name = "Fallback_Irregular_FieldRock" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static GameObject LoadNatureModel(string fileName)
        {
            string path = "Assets/Game/Models/Nature/" + fileName;
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
                Debug.LogWarning("Could not import optional CC0 vegetation model: " + path);
            return model;
        }

        private static void CreateImportedTree(Transform parent, GameObject source,
            Mesh distantTreeMesh, Material foliageMaterial, Material barkMaterial,
            Vector3 position, float scale, float yaw, int index)
        {
            var tree = new GameObject("IMPORTED_TREE_" + index.ToString("000"));
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            tree.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject model = PrefabUtility.InstantiatePrefab(source) as GameObject;
            if (model == null)
                model = UnityEngine.Object.Instantiate(source);
            model.name = "VEGETATION_HIGH_DETAIL";
            model.transform.SetParent(tree.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * scale;

            // Imported CC0 vegetation is used nearby; a shared low-poly tree mesh
            // replaces it at distance so hundreds of trees do not keep full LOD1
            // geometry in the mobile renderer.
            var distant = new GameObject("VEGETATION_DISTANCE_LOD");
            distant.transform.SetParent(tree.transform, false);
            distant.transform.localPosition = Vector3.zero;
            distant.transform.localRotation = Quaternion.identity;
            distant.transform.localScale = Vector3.one * scale;
            MeshFilter distantFilter = distant.AddComponent<MeshFilter>();
            distantFilter.sharedMesh = distantTreeMesh;
            MeshRenderer distantRenderer = distant.AddComponent<MeshRenderer>();
            distantRenderer.sharedMaterials = new[] { barkMaterial, foliageMaterial };

            Renderer[] nearRenderers = model.GetComponentsInChildren<Renderer>(true);
            if (nearRenderers.Length == 0)
                throw new InvalidOperationException("Imported vegetation model has no renderers: " + source.name);
            LODGroup lodGroup = tree.AddComponent<LODGroup>();
            lodGroup.fadeMode = LODFadeMode.CrossFade;
            lodGroup.animateCrossFading = true;
            lodGroup.SetLODs(new[]
            {
                new LOD(0.12f, nearRenderers),
                new LOD(0.025f, new Renderer[] { distantRenderer })
            });
            lodGroup.RecalculateBounds();

            var collider = tree.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 2.0f, 0f);
            collider.radius = 0.32f;
            collider.height = 4.0f;
            GameObjectUtility.SetStaticEditorFlags(tree,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            foreach (Transform child in tree.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(child.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static void CreateTree(Transform parent, Mesh mesh, Vector3 position, float scale,
            float yaw, Material foliage, Material bark, int index)
        {
            var tree = new GameObject("PINE_TREE_" + index.ToString("000"));
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            tree.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            tree.transform.localScale = Vector3.one * scale;
            var filter = tree.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = tree.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { bark, foliage };
            var collider = tree.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 2.1f, 0f);
            collider.radius = 0.28f;
            collider.height = 4.2f;
            GameObjectUtility.SetStaticEditorFlags(tree,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static Mesh LoadOrCreateTreeMesh()
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (existing != null) return existing;

            var vertices = new List<Vector3>();
            var trunkTriangles = new List<int>();
            var leafTriangles = new List<int>();
            AppendCylinder(vertices, trunkTriangles, 0.22f, 4.5f, 10);
            AppendCone(vertices, leafTriangles, 1.55f, 2.7f, 2.1f, 9);
            AppendCone(vertices, leafTriangles, 1.18f, 3.75f, 2.0f, 9);
            AppendCone(vertices, leafTriangles, 0.78f, 4.8f, 1.75f, 9);
            AppendCone(vertices, leafTriangles, 0.48f, 5.65f, 1.35f, 9);

            var mesh = new Mesh { name = "LowPolyPineTree" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(trunkTriangles, 0);
            mesh.SetTriangles(leafTriangles, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, MeshPath);
            return mesh;
        }

        private static void AppendCylinder(List<Vector3> vertices, List<int> triangles,
            float radius, float height, int sides)
        {
            int start = vertices.Count;
            for (int ring = 0; ring < 2; ring++)
            {
                float y = ring == 0 ? 0f : height;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                }
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                triangles.AddRange(new[] { start + i, start + n, start + sides + n,
                    start + i, start + sides + n, start + sides + i });
            }
        }

        private static void AppendCone(List<Vector3> vertices, List<int> triangles,
            float radius, float baseY, float height, int sides)
        {
            int start = vertices.Count;
            vertices.Add(new Vector3(0f, baseY + height, 0f));
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                vertices.Add(new Vector3(Mathf.Cos(a) * radius, baseY,
                    Mathf.Sin(a) * radius));
            }
            for (int i = 0; i < sides; i++)
                triangles.AddRange(new[] { start, start + 1 + i, start + 1 + (i + 1) % sides });
        }

        private static Material MakeMaterial(string name, Color color)
        {
            string path = Materials + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.name = name;
            material.color = color;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            string leaf = path.Substring(slash + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif
