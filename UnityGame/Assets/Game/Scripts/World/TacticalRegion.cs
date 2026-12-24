using UnityEngine;

namespace NezlamnyiRubizh.World
{
    public enum TacticalSector : byte
    {
        Kyiv, Zaporizhzhia, Kharkiv, Dnipro, Lviv,
        Huliaipole, Berdiansk, Donetsk, Luhansk,
        BorderNorth, BorderEast, BorderSouth,
        OccupierRegionOne, OccupierRegionTwo, OccupierRegionThree, OccupierRegionFour
    }

    [CreateAssetMenu(fileName = "TacticalRegion", menuName = "Nezlamnyi Rubizh/World/Tactical Region")]
    public sealed class TacticalRegion : ScriptableObject
    {
        [SerializeField] private TacticalSector sector;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private Vector2 mapCoordinates;
        [SerializeField, Min(50f)] private float captureRadius = 450f;
        [SerializeField] private bool isUkrainianControlledAtStart = true;

        public TacticalSector Sector => sector;
        public string DisplayName => displayName;
        public string Description => description;
        public Vector2 MapCoordinates => mapCoordinates;
        public float CaptureRadius => captureRadius;
        public bool IsUkrainianControlledAtStart => isUkrainianControlledAtStart;
    }
}
