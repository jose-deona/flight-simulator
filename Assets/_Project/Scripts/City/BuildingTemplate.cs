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

        [Tooltip("Size of a window, as a fraction of its column and of its floor.")]
        [SerializeField] private Vector2 windowSize = new Vector2(0.6f, 0.6f);

        [Tooltip("Height of the bottom of the window, as a fraction of the floor.")]
        [SerializeField, Range(0.05f, 0.9f)] private float windowSill = 0.3f;

        [Tooltip("Colour of the glass.")]
        [SerializeField] private Color glassColor = new Color(0.2f, 0.24f, 0.27f);

        [Tooltip("How much the glass reflects the sky and the city: 0 a dark window, 1 a mirror.")]
        [SerializeField, Range(0f, 1f)] private float glassReflection = 0.5f;

        [Tooltip("How polished the walls are.")]
        [SerializeField, Range(0f, 1f)] private float wallSmoothness = 0.1f;

        [Tooltip("Draw the courses of bricks.")]
        [SerializeField] private bool isBrick;

        [Tooltip("Half of the columns of windows have balconies.")]
        [SerializeField] private bool hasBalconies;

        [Header("Where it appears")]
        [Tooltip("How likely this template is in the city centre, compared with the other templates.")]
        [SerializeField, Min(0f)] private float weightAtCentre = 1f;

        [Tooltip("How likely this template is at the edge of the city, compared with the other templates.")]
        [SerializeField, Min(0f)] private float weightAtEdge = 1f;

        public float FloorHeight => floorHeight;
        public Color WallColor => wallColor;
        public float BayWidth => bayWidth;
        public Vector2 WindowSize => windowSize;
        public float WindowSill => windowSill;
        public Color GlassColor => glassColor;
        public float GlassReflection => glassReflection;
        public float WallSmoothness => wallSmoothness;
        public bool IsBrick => isBrick;
        public bool HasBalconies => hasBalconies;

        /// <summary>
        /// Relative chance of picking this template at a point of the city,
        /// from <paramref name="closenessToCentre"/> 0 (edge) to 1 (centre).
        /// Giving skyscrapers a high weight at the centre and houses a high weight
        /// at the edge makes a downtown skyline.
        /// </summary>
        public float WeightAt(float closenessToCentre)
        {
            return Mathf.Lerp(weightAtEdge, weightAtCentre, closenessToCentre);
        }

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
            windowSize = new Vector2(Mathf.Clamp(windowSize.x, 0.1f, 1f), Mathf.Clamp(windowSize.y, 0.1f, 1f));
        }
    }
}
