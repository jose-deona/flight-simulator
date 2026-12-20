using System;
using System.Collections.Generic;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using Unity.MLAgents.Policies;
using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>Why a training episode ended.</summary>
    public enum EpisodeEnd
    {
        /// <summary>The agent crashed or was shot down.</summary>
        Crashed,

        /// <summary>The agent left the arena's bounds (too far or too high).</summary>
        OutOfBounds,

        /// <summary>Every opponent was brought down.</summary>
        OpponentsDown,

        /// <summary>The episode ran out of time with the agent still flying.</summary>
        TimeUp,
    }

    /// <summary>
    /// One training arena: a square of ground with a few obstacles where a <see cref="PlaneAgent"/>
    /// trains against the opponents of the current <see cref="ArenaLesson"/>.
    ///
    /// Every episode it spawns a fresh agent and fresh opponents at random places and headings
    /// inside its bounds, and ends the episode when the agent crashes, leaves the bounds, brings
    /// every opponent down or runs out of time. Crashed planes break into pieces for good, so at
    /// the end of each episode the planes, missiles and flares of the arena are removed and new
    /// ones are spawned. The episode is closed in ML-Agents first, so removing the agent never
    /// counts as an extra episode.
    ///
    /// In a duel (<see cref="OpponentType.Rival"/>) the opponent is a second agent with the same
    /// brain on the other team, for self-play: each is the other's target, and the episode ends for
    /// both as soon as either goes down. The one still flying has won.
    ///
    /// Rewards are not given here: <see cref="EpisodeStarted"/> and <see cref="EpisodeEnding"/> let
    /// the reward code (#57) follow each episode, and it can read the agent and opponents.
    /// </summary>
    public class TrainingArena : MonoBehaviour
    {
        [Header("Planes")]
        [Tooltip("Prefab of the plane the agent flies (AgentPlane, with a PlaneAgent).")]
        [SerializeField] private GameObject agentPrefab;

        [Tooltip("Opponent for lessons with target drones (TargetDrone, with a WaypointPilot).")]
        [SerializeField] private GameObject targetDronePrefab;

        [Tooltip("Opponent for lessons with armed drones (EnemyDrone, with a WaypointPilot).")]
        [SerializeField] private GameObject enemyDronePrefab;

        [Header("Arena")]
        [Tooltip("Half the side of the square the planes fly in, in metres, at arena size 1.")]
        [SerializeField, Min(200f)] private float halfSize = 1500f;

        [Tooltip("Height (m) above which the agent is out of bounds.")]
        [SerializeField, Min(100f)] private float ceiling = 1500f;

        [Tooltip("Largest arena size a lesson may ask for; the ground is built for it.")]
        [SerializeField, Min(1f)] private float maxSizeScale = 1.5f;

        [Tooltip("Blocks scattered on the ground for the agent to avoid.")]
        [SerializeField, Min(0)] private int obstacleCount = 16;

        [Tooltip("Lowest and highest block, in metres. The tallest are as tall as the city's skyscrapers.")]
        [SerializeField] private Vector2 obstacleHeight = new Vector2(40f, 280f);

        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material obstacleMaterial;

        [Tooltip("Seed for the layout of the blocks. 0 picks a different layout every run.")]
        [SerializeField] private int seed;

        [Header("Spawning")]
        [Tooltip("Lowest and highest altitude at which planes appear, in metres.")]
        [SerializeField] private Vector2 spawnAltitude = new Vector2(150f, 400f);

        [Tooltip("Planes appear inside this fraction of the half size, away from the edge.")]
        [SerializeField, Range(0.1f, 1f)] private float spawnArea = 0.7f;

        [Tooltip("Smallest distance (m) between the agent and an opponent when they appear.")]
        [SerializeField, Min(0f)] private float minSeparation = 400f;

        [Tooltip("Radius of the drones' circuit, as a fraction of the half size.")]
        [SerializeField, Range(0.1f, 1f)] private float circuitRadius = 0.55f;

        [Tooltip("Lower and upper height of the drones' circuit, in metres: above the tallest block, since the drones do not avoid them.")]
        [SerializeField] private Vector2 circuitAltitude = new Vector2(320f, 400f);

        [Header("Episodes")]
        [Tooltip("Seconds of flight before an episode is cut short.")]
        [SerializeField, Min(5f)] private float maxEpisodeSeconds = 120f;

        [Tooltip("Lesson used when no trainer sets one (pressing Play on its own).")]
        [SerializeField] private OpponentType defaultOpponents = OpponentType.TargetDrone;

        [SerializeField, Min(0)] private int defaultOpponentCount = 1;
        [SerializeField, Min(0.1f)] private float defaultSizeScale = 1f;

        private readonly List<Health> opponents = new List<Health>();
        private Transform spawnHolder;
        private WaypointCircuit circuit;
        private PlaneCrash agentCrash;
        private PlaneCrash rivalCrash;
        private float episodeTime;
        private bool running;

        // Self-play teams: ML-Agents trains one while the other flies an older copy of the brain.
        private const int AgentTeam = 0;
        private const int RivalTeam = 1;

        /// <summary>Raised when an episode has started, once for each fresh agent (two in a duel).</summary>
        public event Action<TrainingArena, PlaneAgent> EpisodeStarted;

        /// <summary>
        /// Raised just before an episode ends, while the agent and the opponents still exist, so
        /// rewards for how it ended can be added before ML-Agents closes the episode. Once for each
        /// agent, with how it ended for that agent: in a duel the winner gets
        /// <see cref="EpisodeEnd.OpponentsDown"/> and the loser how it went down.
        /// </summary>
        public event Action<TrainingArena, PlaneAgent, EpisodeEnd> EpisodeEnding;

        /// <summary>The agent of the current episode.</summary>
        public PlaneAgent Agent { get; private set; }

        /// <summary>The other agent of a duel, or null when the lesson is not a duel.</summary>
        public PlaneAgent Rival { get; private set; }

        /// <summary>True when the current lesson is a duel between two agents (self-play).</summary>
        public bool IsDuel => Lesson.Opponents == OpponentType.Rival;

        /// <summary>The opponents of the current episode, alive or not.</summary>
        public IReadOnlyList<Health> Opponents => opponents;

        public ArenaLesson Lesson { get; private set; }

        /// <summary>Seconds since the current episode started.</summary>
        public float EpisodeTime => episodeTime;

        /// <summary>Half the side of the area the agent may fly in, for the current lesson.</summary>
        public float CurrentHalfSize => halfSize * Mathf.Min(Lesson.SizeScale, maxSizeScale);

        private void Awake()
        {
            if (agentPrefab == null || agentPrefab.GetComponent<PlaneAgent>() == null)
            {
                Debug.LogError($"{name}: TrainingArena needs an agent prefab with a PlaneAgent.", this);
                enabled = false;
                return;
            }

            // Planes are spawned under this inactive object, set up, and only then moved into the
            // arena, so their Awake already sees their target or circuit.
            spawnHolder = new GameObject("Spawn Holder").transform;
            spawnHolder.SetParent(transform, false);
            spawnHolder.gameObject.SetActive(false);

            var random = new System.Random(seed != 0 ? seed : UnityEngine.Random.Range(1, int.MaxValue));
            float groundHalfSize = halfSize * maxSizeScale * 1.2f;
            ArenaLayout.BuildGround(transform, groundHalfSize, groundMaterial);
            ArenaLayout.BuildObstacles(transform, obstacleCount, halfSize, obstacleHeight, obstacleMaterial, random);
            circuit = ArenaLayout.BuildCircuit(transform, 8);
        }

        private void Start()
        {
            StartEpisode();
        }

        // After the physics step, so a crash or a kill of this step is already known.
        private void FixedUpdate()
        {
            if (!running)
            {
                return;
            }

            episodeTime += Time.fixedDeltaTime;

            if (Agent == null || (IsDuel && Rival == null))
            {
                // Removed from outside: nothing to close in ML-Agents, just start again.
                ClearPlanes();
                StartEpisode();
                return;
            }

            UpdateAgentTarget();

            EpisodeEnd? agentDown = HowItWentDown(Agent, agentCrash);
            if (IsDuel)
            {
                EpisodeEnd? rivalDown = HowItWentDown(Rival, rivalCrash);
                if (agentDown.HasValue || rivalDown.HasValue)
                {
                    // Whoever is still flying has won: its only opponent is down.
                    EndEpisode(agentDown ?? EpisodeEnd.OpponentsDown, rivalDown ?? EpisodeEnd.OpponentsDown);
                }
                else if (episodeTime >= maxEpisodeSeconds)
                {
                    EndEpisode(EpisodeEnd.TimeUp, EpisodeEnd.TimeUp);
                }

                return;
            }

            if (agentDown.HasValue)
            {
                EndEpisode(agentDown.Value);
            }
            else if (opponents.Count > 0 && LivingOpponentCount() == 0)
            {
                EndEpisode(EpisodeEnd.OpponentsDown);
            }
            else if (episodeTime >= maxEpisodeSeconds)
            {
                EndEpisode(EpisodeEnd.TimeUp);
            }
        }

        /// <summary>Spawns a fresh agent and fresh opponents for the current lesson.</summary>
        private void StartEpisode()
        {
            Lesson = ArenaLesson.FromEnvironment(new ArenaLesson(defaultOpponents, defaultOpponentCount, defaultSizeScale));
            float area = CurrentHalfSize;
            ArenaLayout.PlaceCircuit(circuit, area * circuitRadius, circuitAltitude);

            Vector3 agentPosition = RandomSpawnPoint(area);
            GameObject agentPlane = Spawn(agentPrefab, agentPosition, RandomHeading(), "Agent", null, AgentTeam);
            Agent = agentPlane.GetComponent<PlaneAgent>();
            agentCrash = agentPlane.GetComponent<PlaneCrash>();

            if (IsDuel)
            {
                GameObject rivalPlane = Spawn(agentPrefab, RandomSpawnPoint(area, agentPosition), RandomHeading(), "Rival", null, RivalTeam);
                Rival = rivalPlane.GetComponent<PlaneAgent>();
                rivalCrash = rivalPlane.GetComponent<PlaneCrash>();
                Rival.Target = Agent.transform;
                Health rivalHealth = rivalPlane.GetComponent<Health>();
                if (rivalHealth != null)
                {
                    opponents.Add(rivalHealth);
                }
            }

            GameObject opponentPrefab = OpponentPrefab(Lesson.Opponents);
            for (int i = 0; opponentPrefab != null && i < Lesson.OpponentCount; i++)
            {
                Vector3 position = RandomSpawnPoint(area, agentPosition);
                GameObject drone = Spawn(opponentPrefab, position, RandomHeading(), $"Opponent {i + 1}", circuit);
                Health health = drone.GetComponent<Health>();
                if (health != null)
                {
                    opponents.Add(health);
                }
            }

            UpdateAgentTarget();
            episodeTime = 0f;
            running = true;
            EpisodeStarted?.Invoke(this, Agent);
            if (Rival != null)
            {
                EpisodeStarted?.Invoke(this, Rival);
            }
        }

        /// <summary>
        /// Lets the reward code react, closes the episode in ML-Agents (a timeout as interrupted,
        /// anything else as finished), removes the planes and starts the next episode.
        /// <paramref name="rivalReason"/> is how it ended for the rival, in a duel.
        /// </summary>
        private void EndEpisode(EpisodeEnd reason, EpisodeEnd rivalReason = EpisodeEnd.TimeUp)
        {
            running = false;
            EpisodeEnding?.Invoke(this, Agent, reason);
            if (Rival != null)
            {
                EpisodeEnding?.Invoke(this, Rival, rivalReason);
            }

            // Closed before the agents are destroyed, so their removal is not sent as another episode.
            Close(Agent, reason);
            if (Rival != null)
            {
                Close(Rival, rivalReason);
            }

            ClearPlanes();
            StartEpisode();
        }

        /// <summary>
        /// Closes one agent's episode. A timeout is interrupted, not finished: the agent did nothing
        /// wrong, and self-play does not count it as a win or a loss for the ELO rating.
        /// </summary>
        private static void Close(PlaneAgent agent, EpisodeEnd reason)
        {
            if (reason == EpisodeEnd.TimeUp)
            {
                agent.EpisodeInterrupted();
            }
            else
            {
                agent.EndEpisode();
            }
        }

        /// <summary>Crashed (or shot down), out of bounds, or null while it is still flying.</summary>
        private EpisodeEnd? HowItWentDown(PlaneAgent agent, PlaneCrash crash)
        {
            if (crash != null && crash.HasCrashed)
            {
                return EpisodeEnd.Crashed;
            }

            return IsOutOfBounds(agent.transform.position) ? EpisodeEnd.OutOfBounds : (EpisodeEnd?)null;
        }

        /// <summary>Removes the planes, missiles and flares of this arena.</summary>
        private void ClearPlanes()
        {
            if (Agent != null)
            {
                Destroy(Agent.gameObject);
            }

            // Also among the opponents when it has a Health; destroying it twice does no harm.
            if (Rival != null)
            {
                Destroy(Rival.gameObject);
            }

            foreach (Health opponent in opponents)
            {
                if (opponent != null)
                {
                    Destroy(opponent.gameObject);
                }
            }

            opponents.Clear();
            Agent = null;
            agentCrash = null;
            Rival = null;
            rivalCrash = null;

            // Leftovers would hit the next episode's planes. The registries are global, so only
            // what is inside this arena goes. Both are walked through a copy: they change while a
            // missile or a flare leaves the scene, which would break a foreach over the registry.
            foreach (Missile missile in new List<Missile>(Missile.InFlight))
            {
                if (missile != null && IsInsideArenaSpace(missile.transform.position))
                {
                    Destroy(missile.gameObject);
                }
            }

            foreach (IDecoy decoy in new List<IDecoy>(Decoys.Active))
            {
                if (decoy?.Lure != null && IsInsideArenaSpace(decoy.Lure.position))
                {
                    Destroy(decoy.Lure.gameObject);
                }
            }
        }

        /// <summary>Points the agent at the closest living opponent, or at nothing if there is none.</summary>
        private void UpdateAgentTarget()
        {
            Transform current = Agent.Target;
            Health currentHealth = current != null ? current.GetComponent<Health>() : null;
            if (current != null && currentHealth != null && !currentHealth.IsDead)
            {
                return;
            }

            Transform closest = null;
            float closestDistance = float.PositiveInfinity;
            foreach (Health opponent in opponents)
            {
                if (opponent == null || opponent.IsDead)
                {
                    continue;
                }

                float distance = (opponent.transform.position - Agent.transform.position).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closest = opponent.transform;
                    closestDistance = distance;
                }
            }

            Agent.Target = closest;
        }

        private int LivingOpponentCount()
        {
            int living = 0;
            foreach (Health opponent in opponents)
            {
                if (opponent != null && !opponent.IsDead)
                {
                    living++;
                }
            }

            return living;
        }

        /// <summary>
        /// Instantiates a plane under the inactive holder, sets it up and then lets it wake up in the arena.
        /// An agent's team and home are set here, before the agent wakes up and tells ML-Agents which team it is on.
        /// </summary>
        private GameObject Spawn(GameObject prefab, Vector3 localPosition, Quaternion localRotation, string planeName,
            WaypointCircuit route, int team = AgentTeam)
        {
            GameObject plane = Instantiate(prefab, spawnHolder);
            plane.name = planeName;
            plane.transform.SetLocalPositionAndRotation(localPosition, localRotation);

            BehaviorParameters behavior = plane.GetComponent<BehaviorParameters>();
            if (behavior != null)
            {
                behavior.TeamId = team;
            }

            // The agent sees which way the centre of the arena is, so the edge is not a wall it cannot see.
            PlaneAgent agent = plane.GetComponent<PlaneAgent>();
            if (agent != null)
            {
                agent.Home = transform;
            }

            WaypointPilot pilot = plane.GetComponent<WaypointPilot>();
            if (pilot != null)
            {
                pilot.Circuit = route;
            }

            plane.transform.SetParent(transform, worldPositionStays: true);
            return plane;
        }

        private GameObject OpponentPrefab(OpponentType type)
        {
            switch (type)
            {
                case OpponentType.TargetDrone:
                    return targetDronePrefab;
                case OpponentType.EnemyDrone:
                    return enemyDronePrefab;
                default:
                    return null;
            }
        }

        /// <summary>A random point in the spawn area at a random spawn altitude, in the arena's local space.</summary>
        private Vector3 RandomSpawnPoint(float area)
        {
            float reach = area * spawnArea;
            return new Vector3(
                UnityEngine.Random.Range(-reach, reach),
                UnityEngine.Random.Range(spawnAltitude.x, spawnAltitude.y),
                UnityEngine.Random.Range(-reach, reach));
        }

        /// <summary>Like <see cref="RandomSpawnPoint(float)"/>, but at least the minimum separation from <paramref name="awayFrom"/> when it can.</summary>
        private Vector3 RandomSpawnPoint(float area, Vector3 awayFrom)
        {
            Vector3 point = RandomSpawnPoint(area);
            for (int attempt = 0; attempt < 10 && (point - awayFrom).sqrMagnitude < minSeparation * minSeparation; attempt++)
            {
                point = RandomSpawnPoint(area);
            }

            return point;
        }

        private static Quaternion RandomHeading()
        {
            return Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        }

        /// <summary>True when a world position is too far from the centre or too high for the current lesson.</summary>
        private bool IsOutOfBounds(Vector3 worldPosition)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            float area = CurrentHalfSize;
            return Mathf.Abs(local.x) > area || Mathf.Abs(local.z) > area || local.y > ceiling;
        }

        /// <summary>True when a world position is over this arena's ground, at any height.</summary>
        private bool IsInsideArenaSpace(Vector3 worldPosition)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            float groundHalfSize = halfSize * maxSizeScale * 1.2f;
            return Mathf.Abs(local.x) <= groundHalfSize && Mathf.Abs(local.z) <= groundHalfSize;
        }

        private void OnDrawGizmosSelected()
        {
            // The flying bounds at the default size, and the ceiling.
            float area = halfSize * defaultSizeScale;
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, ceiling * 0.5f, 0f), new Vector3(area * 2f, ceiling, area * 2f));
        }
    }
}
