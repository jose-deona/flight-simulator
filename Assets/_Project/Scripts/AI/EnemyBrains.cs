using FlightSimulator.Settings;
using Unity.InferenceEngine;
using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// Gives every enemy pilot in the scene the brain of the chosen <see cref="Difficulty"/>. Each
    /// level is an ONNX model exported from a different point of the training: the same network,
    /// stopped earlier or later. It sits on the match of <c>CityScene</c>, not on the agent prefab,
    /// so the training scene keeps training its agents instead of flying a finished brain.
    ///
    /// The difficulty is read once, when the match starts; a change made from the pause menu
    /// counts from the next mission, like the match's own <c>Difficulty</c>.
    /// </summary>
    public class EnemyBrains : MonoBehaviour
    {
        [Tooltip("Brain of the enemy pilots on Easy.")]
        [SerializeField] private ModelAsset easy;

        [Tooltip("Brain of the enemy pilots on Normal.")]
        [SerializeField] private ModelAsset normal;

        [Tooltip("Brain of the enemy pilots on Hard.")]
        [SerializeField] private ModelAsset hard;

        /// <summary>The difficulty whose brain the enemies fly.</summary>
        public Difficulty Difficulty { get; private set; }

        /// <summary>The brain of one difficulty, or null when none is set for it.</summary>
        public ModelAsset BrainFor(Difficulty difficulty)
        {
            return difficulty switch
            {
                Difficulty.Easy => easy,
                Difficulty.Hard => hard,
                _ => normal,
            };
        }

        // After every agent's Awake and OnEnable, so they are all registered with the Academy.
        private void Start()
        {
            Difficulty = GameSettings.Difficulty;
            ModelAsset brain = BrainFor(Difficulty);
            if (brain == null)
            {
                Debug.LogWarning($"{name}: no brain for {Difficulty}; the enemies keep the one on their prefab.", this);
                return;
            }

            foreach (PlaneAgent agent in FindObjectsByType<PlaneAgent>(FindObjectsInactive.Include))
            {
                agent.SetModel(PlaneAgent.BehaviorName, brain);
            }
        }
    }
}
