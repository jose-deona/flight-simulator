using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// A kind of building (house, apartment block, office, skyscraper...).
    /// Stores the ranges a building of this kind can take; the city generator
    /// picks random values inside them, so no two buildings come out the same.
    /// </summary>
    [CreateAssetMenu(fileName = "BuildingTemplate", menuName = "Flight Simulator/Building Template")]
    public class BuildingTemplate : ScriptableObject
    {
        [Header("Footprint")]
        [Tooltip("Width range along the street, in metres. It is also limited by the size of the lot.")]
        [SerializeField, Min(4f)] private float minWidth = 12f;
        [SerializeField, Min(4f)] private float maxWidth = 20f;

        [Tooltip("Depth range, in metres. It is also limited by the size of the lot.")]
        [SerializeField, Min(4f)] private float minDepth = 12f;
        [SerializeField, Min(4f)] private float maxDepth = 20f;

        [Header("Height")]
        [SerializeField, Min(1)] private int minFloors = 3;
        [SerializeField, Min(1)] private int maxFloors = 6;

        [Tooltip("Height of one floor, in metres.")]
        [SerializeField, Min(2f)] private float floorHeight = 3.2f;

        [Header("Look")]
        [Tooltip("Colour of the walls.")]
        [SerializeField] private Color wallColor = Color.white;

        [Tooltip("Width of one column of windows, in metres.")]
        [SerializeField, Min(1f)] private float bayWidth = 4f;

        public float FloorHeight => floorHeight;
        public Color WallColor => wallColor;
        public float BayWidth => bayWidth;

        /// <summary>
        /// Random size for a building of this kind that fits in a lot of the given size.
        /// x is the width, y the height and z the depth, in metres.
        /// </summary>
        public Vector3 PickSize(System.Random random, Vector2 lotSize)
        {
            float width = Mathf.Min(random.Range(minWidth, maxWidth), lotSize.x);
            float depth = Mathf.Min(random.Range(minDepth, maxDepth), lotSize.y);
            int floors = random.RangeInclusive(minFloors, maxFloors);
            return new Vector3(width, floors * floorHeight, depth);
        }

        /// <summary>Keeps every maximum at or above its minimum while editing in the Inspector.</summary>
        private void OnValidate()
        {
            maxWidth = Mathf.Max(maxWidth, minWidth);
            maxDepth = Mathf.Max(maxDepth, minDepth);
            maxFloors = Mathf.Max(maxFloors, minFloors);
        }
    }
}
