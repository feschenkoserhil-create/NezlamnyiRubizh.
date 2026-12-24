#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Netcode;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.World.Editor
{
    /// <summary>
    /// Places one networked capture object for every authored TacticalRegion asset.
    /// Requires a TacticalWorldGenerator in the active scene and generated region assets.
    /// </summary>
    public static class TacticalSectorSceneBuilder
    {
        private const string RegionFolder = "Assets/Game/Data/Regions";
        private const string RootName = "TacticalSectors_Generated";

        [MenuItem("Nezlamnyi Rubizh/Build sector capture points in active scene")]
        public static void Build()
        {
            TacticalWorldGenerator terrain = Object.FindFirstObjectByType<TacticalWorldGenerator>();
            if (terrain == null)
            {
                Debug.LogError("Add TacticalWorldGenerator to the active scene before building sector points.");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:TacticalRegion", new[] { RegionFolder });
            if (guids.Length == 0)
            {
                Debug.LogError("No TacticalRegion assets found. Run Build initial region assets first.");
                return;
            }

            Transform oldRoot = GameObject.Find(RootName)?.transform;
            if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot.gameObject);

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build tactical sector capture points");
            int created = 0;

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                TacticalRegion region = AssetDatabase.LoadAssetAtPath<TacticalRegion>(assetPath);
                if (region == null) continue;

                Vector2 coordinates = region.MapCoordinates;
                float height = terrain.SampleHeight(coordinates.x, coordinates.y);
                Vector3 worldPosition = terrain.transform.TransformPoint(
                    new Vector3(coordinates.x, height + 0.15f, coordinates.y));

                GameObject point = new GameObject("Sector_" + region.Sector + "_" + region.DisplayName);
                Undo.RegisterCreatedObjectUndo(point, "Create sector capture point");
                point.transform.SetParent(root.transform, true);
                point.transform.position = worldPosition;

                point.AddComponent<NetworkObject>();
                SectorCapturePoint capture = point.AddComponent<SectorCapturePoint>();
                SerializedObject serialized = new SerializedObject(capture);
                serialized.FindProperty("region").objectReferenceValue = region;
                serialized.FindProperty("radius").floatValue = region.CaptureRadius;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                created++;
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("Tactical sector build complete. Created " + created +
                      " networked capture points. Save the active scene to keep them.");
        }
    }
}
#endif
