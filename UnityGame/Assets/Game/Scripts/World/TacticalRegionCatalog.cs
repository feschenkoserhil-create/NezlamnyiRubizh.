using System;
using UnityEngine;

namespace NezlamnyiRubizh.World
{
    [Serializable]
    public struct TacticalRegionDefinition
    {
        public TacticalSector sector;
        public string displayName;
        [TextArea] public string description;
        public Vector2 mapCoordinates;
        [Min(50f)] public float captureRadius;
        public bool ukrainianControlledAtStart;
    }

    [CreateAssetMenu(fileName = "TacticalRegionCatalog", menuName = "Nezlamnyi Rubizh/World/Region Catalog")]
    public sealed class TacticalRegionCatalog : ScriptableObject
    {
        [SerializeField] private TacticalRegionDefinition[] regions = Array.Empty<TacticalRegionDefinition>();
        public TacticalRegionDefinition[] Regions => regions;

        public bool TryGet(TacticalSector sector, out TacticalRegionDefinition definition)
        {
            for (int i = 0; i < regions.Length; i++)
            {
                if (regions[i].sector == sector)
                {
                    definition = regions[i];
                    return true;
                }
            }

            definition = default;
            return false;
        }
    }
}
