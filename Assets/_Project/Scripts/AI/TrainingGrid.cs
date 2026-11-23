using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// Lays out several copies of a <see cref="TrainingArena"/> side by side when the scene starts,
    /// so many agents train at once and ML-Agents collects experience faster. The arenas are far
    /// enough apart that nothing flies from one into another.
    /// </summary>
    public class TrainingGrid : MonoBehaviour
    {
        [Tooltip("Arena prefab to copy.")]
        [SerializeField] private TrainingArena arenaPrefab;

        [Tooltip("How many arenas to run at once.")]
        [SerializeField, Min(1)] private int count = 4;

        [Tooltip("Arenas per row.")]
        [SerializeField, Min(1)] private int columns = 2;

        [Tooltip("Distance (m) between the centres of two arenas. Bigger than an arena plus a missile's range.")]
        [SerializeField, Min(100f)] private float spacing = 8000f;

        private void Awake()
        {
            if (arenaPrefab == null)
            {
                Debug.LogError($"{name}: TrainingGrid has no arena prefab assigned.", this);
                return;
            }

            for (int i = 0; i < count; i++)
            {
                int row = i / columns;
                int column = i % columns;
                var position = new Vector3(column * spacing, 0f, row * spacing);
                TrainingArena arena = Instantiate(arenaPrefab, transform.position + position, Quaternion.identity, transform);
                arena.name = $"Arena {i + 1}";
            }
        }
    }
}
