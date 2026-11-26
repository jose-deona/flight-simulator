using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// Rewards of the plane agent in a <see cref="TrainingArena"/>. The arena only runs episodes
    /// and the agent only flies; this class follows each episode through the arena's events and
    /// the planes' own events (lock, damage, missiles) and turns them into rewards, so what the
    /// agent is taught can change without touching either of them.
    ///
    /// The same rewards apply in every lesson; what changes from lesson to lesson is who the
    /// agent flies against (see <see cref="ArenaLesson"/> and the curriculum in
    /// Training/PlaneAgent.yaml). All values are in the Inspector for tuning.
    /// </summary>
    [RequireComponent(typeof(TrainingArena))]
    public class AgentRewards : MonoBehaviour
    {
        [Header("Flying (per second)")]
        [Tooltip("For every second in the air: staying alive is the first thing to learn.")]
        [SerializeField] private float aliveReward = 0.01f;

        [Tooltip("Below this height (m) the agent is flying too low.")]
        [SerializeField, Min(0f)] private float lowAltitude = 50f;

        [Tooltip("For every second below the low altitude.")]
        [SerializeField] private float lowAltitudePenalty = -0.02f;

        [Tooltip("For every second stalled.")]
        [SerializeField] private float stallPenalty = -0.02f;

        [Header("Chasing (per second)")]
        [Tooltip("For every second with the target dead ahead and close; less the further off the nose and the further away.")]
        [SerializeField] private float aimReward = 0.02f;

        [Tooltip("Within this distance (m) the aim reward is full; it fades to nothing at twice this distance.")]
        [SerializeField, Min(1f)] private float closeDistance = 800f;

        [Header("Fighting (once)")]
        [Tooltip("When the agent locks on to a target.")]
        [SerializeField] private float lockReward = 0.05f;

        [Tooltip("Per 100 points of damage the agent deals to an opponent.")]
        [SerializeField] private float damageDealtReward = 0.5f;

        [Tooltip("For every opponent the agent brings down.")]
        [SerializeField] private float killReward = 1f;

        [Tooltip("Extra when every opponent of the episode is down.")]
        [SerializeField] private float allDownReward = 1f;

        [Tooltip("Per 100 points of damage the agent takes.")]
        [SerializeField] private float damageTakenPenalty = -0.5f;

        [Tooltip("For a missile fired with no target locked.")]
        [SerializeField] private float wastedMissilePenalty = -0.05f;

        [Header("Episode end")]
        [Tooltip("When the agent crashes, is shot down or leaves the arena.")]
        [SerializeField] private float crashPenalty = -1f;

        private TrainingArena arena;
        private PlaneAgent agent;
        private PlaneController plane;
        private GameObject agentObject;

        private void Awake()
        {
            arena = GetComponent<TrainingArena>();
        }

        private void OnEnable()
        {
            arena.EpisodeStarted += OnEpisodeStarted;
            arena.EpisodeEnding += OnEpisodeEnding;
        }

        private void OnDisable()
        {
            arena.EpisodeStarted -= OnEpisodeStarted;
            arena.EpisodeEnding -= OnEpisodeEnding;
        }

        /// <summary>Hooks into the fresh agent and opponents of a new episode.</summary>
        private void OnEpisodeStarted(TrainingArena startedArena, PlaneAgent startedAgent)
        {
            agent = startedAgent;
            agentObject = agent.gameObject;
            plane = agent.GetComponent<PlaneController>();

            // The planes are destroyed at the end of every episode, and their events with them,
            // so there is nothing to unsubscribe from.
            TargetLock targetLock = agent.GetComponent<TargetLock>();
            if (targetLock != null)
            {
                targetLock.Locked += _ => agent.AddReward(lockReward);
            }

            MissileLauncher launcher = agent.GetComponent<MissileLauncher>();
            if (launcher != null)
            {
                launcher.Fired += missile =>
                {
                    if (missile.Target == null)
                    {
                        agent.AddReward(wastedMissilePenalty);
                    }
                };
            }

            Health ownHealth = agent.GetComponent<Health>();
            if (ownHealth != null)
            {
                ownHealth.Damaged += (_, taken) => agent.AddReward(damageTakenPenalty * taken / 100f);
            }

            foreach (Health opponent in arena.Opponents)
            {
                opponent.Damaged += OnOpponentDamaged;
                opponent.Died += OnOpponentDied;
            }
        }

        /// <summary>Rewards hits by the agent; damage from crashes or other planes does not count.</summary>
        private void OnOpponentDamaged(Health opponent, float taken)
        {
            if (agent != null && opponent.LastDamageSource == agentObject)
            {
                agent.AddReward(damageDealtReward * taken / 100f);
            }
        }

        private void OnOpponentDied(Health opponent)
        {
            if (agent != null && opponent.LastDamageSource == agentObject)
            {
                agent.AddReward(killReward);
            }
        }

        private void OnEpisodeEnding(TrainingArena endingArena, PlaneAgent endingAgent, EpisodeEnd reason)
        {
            switch (reason)
            {
                case EpisodeEnd.Crashed:
                case EpisodeEnd.OutOfBounds:
                    endingAgent.AddReward(crashPenalty);
                    break;
                case EpisodeEnd.OpponentsDown:
                    endingAgent.AddReward(allDownReward);
                    break;
            }

            agent = null;
            plane = null;
        }

        // In step with the physics, where the flight model and the agent's decisions run.
        private void FixedUpdate()
        {
            if (agent == null || plane == null || !plane.enabled)
            {
                return;
            }

            float deltaTime = Time.fixedDeltaTime;
            float reward = aliveReward;

            if (plane.Altitude < lowAltitude)
            {
                reward += lowAltitudePenalty;
            }

            if (plane.IsStalled)
            {
                reward += stallPenalty;
            }

            reward += aimReward * AimQuality();
            agent.AddReward(reward * deltaTime);
        }

        /// <summary>
        /// From 0 to 1: how well the nose points at the target (1 dead ahead, 0 at 90 degrees or
        /// more) times how close it is (1 within the close distance, 0 at twice that).
        /// </summary>
        private float AimQuality()
        {
            Transform target = agent.Target;
            if (target == null)
            {
                return 0f;
            }

            Vector3 toTarget = target.position - agent.transform.position;
            float alignment = Mathf.Max(0f, Vector3.Dot(agent.transform.forward, toTarget.normalized));
            float closeness = 1f - Mathf.Clamp01((toTarget.magnitude - closeDistance) / closeDistance);
            return alignment * closeness;
        }
    }
}
