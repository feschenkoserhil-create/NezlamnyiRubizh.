#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace NezlamnyiRubizh.World.Editor
{
    /// <summary>
    /// Creates the initial, editable region data assets for the fictional tactical map.
    /// Coordinates are local metres on the 2 km terrain foundation, not real-world GPS.
    /// Re-running the command updates the same assets instead of making duplicates.
    /// </summary>
    public static class TacticalRegionAssetBuilder
    {
        private const string OutputFolder = "Assets/Game/Data/Regions";

        private struct Entry
        {
            public string Sector;
            public string Name;
            public string Description;
            public Vector2 Position;
            public float Radius;
            public bool UkraineAtStart;

            public Entry(string sector, string name, string description, float x, float z,
                float radius, bool ukraineAtStart)
            {
                Sector = sector;
                Name = name;
                Description = description;
                Position = new Vector2(x, z);
                Radius = radius;
                UkraineAtStart = ukraineAtStart;
            }
        }

        private static readonly Entry[] Entries =
        {
            new Entry("Kyiv", "Київ", "Столичний сектор та навколишні транспортні вузли.", -360, 610, 520, true),
            new Entry("Zaporizhzhia", "Запоріжжя", "Міський та промисловий сектор на Дніпрі.", 420, -170, 460, true),
            new Entry("Kharkiv", "Харків", "Великий східний міський сектор.", 760, 360, 460, true),
            new Entry("Dnipro", "Дніпро", "Центральний промисловий і річковий вузол.", 250, 90, 440, true),
            new Entry("Lviv", "Львів", "Західний логістичний сектор.", -850, 260, 420, true),
            new Entry("Huliaipole", "Гуляйполе", "Окремий міський сектор; місцевість має бути відтворена як повноцінна локація.", 650, -430, 300, true),
            new Entry("Berdiansk", "Бердянськ", "Приазовський портовий сектор.", 880, -760, 360, true),
            new Entry("Donetsk", "Донецьк", "Східний міський сектор.", 960, -120, 460, false),
            new Entry("Luhansk", "Луганськ", "Східний міський сектор.", 1010, 300, 420, false),
            new Entry("BorderNorth", "Північний кордон", "Прикордонний сектор північного напрямку.", 360, 950, 260, true),
            new Entry("BorderEast", "Східний кордон", "Прикордонний сектор східного напрямку.", 980, 600, 260, true),
            new Entry("BorderSouth", "Південний кордон", "Прикордонний сектор південного напрямку.", 560, -950, 260, true),
            new Entry("OccupierRegionOne", "Північний край", "Вигаданий регіон на стороні окупантів.", 720, 850, 360, false),
            new Entry("OccupierRegionTwo", "Східний край", "Вигаданий регіон на стороні окупантів.", 980, 430, 360, false),
            new Entry("OccupierRegionThree", "Промисловий край", "Вигаданий регіон на стороні окупантів.", 940, -350, 360, false),
            new Entry("OccupierRegionFour", "Південний край", "Вигаданий регіон на стороні окупантів.", 720, -850, 360, false)
        };

        [MenuItem("Nezlamnyi Rubizh/Build initial region assets")]
        public static void Build()
        {
            EnsureFolder("Assets/Game", "Data");
            EnsureFolder("Assets/Game/Data", "Regions");

            int created = 0;
            int updated = 0;
            foreach (Entry entry in Entries)
            {
                string path = OutputFolder + "/" + entry.Sector + ".asset";
                TacticalRegion asset = AssetDatabase.LoadAssetAtPath<TacticalRegion>(path);
                bool isNew = asset == null;
                if (isNew)
                {
                    asset = ScriptableObject.CreateInstance<TacticalRegion>();
                    AssetDatabase.CreateAsset(asset, path);
                    created++;
                }
                else updated++;

                var serialized = new SerializedObject(asset);
                serialized.FindProperty("sector").enumValueIndex =
                    Array.FindIndex(Enum.GetNames(typeof(TacticalSector)), n => n == entry.Sector);
                serialized.FindProperty("displayName").stringValue = entry.Name;
                serialized.FindProperty("description").stringValue = entry.Description;
                serialized.FindProperty("mapCoordinates").vector2Value = entry.Position;
                serialized.FindProperty("captureRadius").floatValue = entry.Radius;
                serialized.FindProperty("isUkrainianControlledAtStart").boolValue = entry.UkraineAtStart;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Nezlamnyi Rubizh: region data ready. Created " + created +
                      ", updated " + updated + ". Total regions: " + Entries.Length + ".");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
#endif
