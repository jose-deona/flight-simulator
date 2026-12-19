using Unity.MLAgents;
using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>What the agent flies against in a training arena.</summary>
    public enum OpponentType
    {
        /// <summary>Nobody: the agent only learns to fly.</summary>
        None = 0,

        /// <summary>Target drones that fly a circuit and do not fight back.</summary>
        TargetDrone = 1,

        /// <summary>Armed drones that lock on, fire missiles and use the gun.</summary>
        EnemyDrone = 2,

        /// <summary>
        /// Another agent with the same brain, on the other team (self-play): the only opponent that
        /// flies the same plane and learns as fast. Needs the self-play trainer, Training/PlaneAgentSelfPlay.yaml.
        /// </summary>
        Rival = 3,
    }

    /// <summary>
    /// Settings of one curriculum lesson for a training arena: who the agent faces, how many,
    /// and how big the arena is. Read from the ML-Agents environment parameters at the start of
    /// every episode, so the trainer can move to the next lesson while training runs; without a
    /// trainer (pressing Play on its own) the arena's defaults are used.
    /// </summary>
    public readonly struct ArenaLesson
    {
        /// <summary>Environment parameter for <see cref="Opponents"/> (0 none, 1 target drones, 2 enemy drones).</summary>
        public const string OpponentTypeParameter = "opponent_type";

        /// <summary>Environment parameter for <see cref="OpponentCount"/>.</summary>
        public const string OpponentCountParameter = "opponent_count";

        /// <summary>Environment parameter for <see cref="SizeScale"/> (1 is the arena's normal size).</summary>
        public const string ArenaSizeParameter = "arena_size";

        public ArenaLesson(OpponentType opponents, int opponentCount, float sizeScale)
        {
            Opponents = opponents;
            // A duel is one against one, whatever the trainer asks for.
            OpponentCount = opponents == OpponentType.None ? 0
                : opponents == OpponentType.Rival ? 1
                : Mathf.Max(0, opponentCount);
            SizeScale = Mathf.Max(0.1f, sizeScale);
        }

        public OpponentType Opponents { get; }

        public int OpponentCount { get; }

        /// <summary>Scale of the arena's bounds and circuit: 1 normal, below 1 smaller, above 1 bigger.</summary>
        public float SizeScale { get; }

        /// <summary>The current lesson from the trainer, or <paramref name="defaults"/> for anything it does not set.</summary>
        public static ArenaLesson FromEnvironment(ArenaLesson defaults)
        {
            EnvironmentParameters parameters = Academy.Instance.EnvironmentParameters;
            float type = parameters.GetWithDefault(OpponentTypeParameter, (float)defaults.Opponents);
            float count = parameters.GetWithDefault(OpponentCountParameter, defaults.OpponentCount);
            float size = parameters.GetWithDefault(ArenaSizeParameter, defaults.SizeScale);

            var opponents = (OpponentType)Mathf.Clamp(Mathf.RoundToInt(type), (int)OpponentType.None, (int)OpponentType.Rival);
            return new ArenaLesson(opponents, Mathf.RoundToInt(count), size);
        }

        public override string ToString()
        {
            return $"{OpponentCount} x {Opponents}, size {SizeScale:0.##}";
        }
    }
}
