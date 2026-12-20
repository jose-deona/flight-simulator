using System.Collections.Generic;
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
    ///
    /// In a duel both agents are followed the same way, each rewarded for hitting the other, so
    /// the game is fair whichever team the self-play trainer is training.
    /// </summary>
    [RequireComponent(typeof(TrainingArena))]
    public class AgentRewards : MonoBehaviour
    {
        [Header("Flying (per second)")]
        [Tooltip("For every second in the air: staying alive is the first thing to learn.")]
        [SerializeField] private float aliveReward = 0.01f;

        [Tooltip("Below this height (m) the agent is flying too low.")]
        [SerializeField, Min(0f)] private float lowAltitude = 100f;

        [Tooltip("For every second below the low altitude.")]
        [SerializeField] private float lowAltitudePenalty = -0.1f;

        [Tooltip("For every second stalled.")]
        [SerializeField] private float stallPenalty = -0.02f;

        [Tooltip("Below this speed (m/s) the agent is too slow to fight: with real aerodynamics it has no energy left to turn or climb.")]
        [SerializeField, Min(0f)] private float combatSpeed = 100f;

        [Tooltip("For every second at stall speed; nothing at the combat speed and less the closer to it.")]
        [SerializeField] private float slowPenalty = -0.04f;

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

        // The agents of the current episode (two in a duel) and every plane whose hits are watched.
        private readonly List<Pilot> pilots = new List<Pilot>();
        private readonly HashSet<Health> watched = new HashSet<Health>();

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

        /// <summary>Hooks into a fresh agent of a new episode and the planes it fights.</summary>
        private void OnEpisodeStarted(TrainingArena startedArena, PlaneAgent agent)
        {
            pilots.Add(new Pilot(agent));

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

            // In a duel the agent itself is the other agent's opponent, so its hits are watched too.
            Watch(ownHealth);
            foreach (Health opponent in arena.Opponents)
            {
                Watch(opponent);
            }
        }

        /// <summary>Follows the hits on a plane, once however many agents fight it.</summary>
        private void Watch(Health planeHealth)
        {
            if (planeHealth != null && watched.Add(planeHealth))
            {
                planeHealth.Damaged += OnPlaneDamaged;
                planeHealth.Died += OnPlaneDied;
            }
        }

        /// <summary>Rewards the agent that made the hit; damage from crashes, drones or itself does not count.</summary>
        private void OnPlaneDamaged(Health victim, float taken)
        {
            Pilot shooter = ShooterOf(victim);
            shooter?.Agent.AddReward(damageDealtReward * taken / 100f);
        }

        private void OnPlaneDied(Health victim)
        {
            Pilot shooter = ShooterOf(victim);
            shooter?.Agent.AddReward(killReward);
        }

        /// <summary>The agent that last hit <paramref name="victim"/>, or null if it was not an agent of this episode.</summary>
        private Pilot ShooterOf(Health victim)
        {
            GameObject source = victim.LastDamageSource;
            if (source == null || source == victim.gameObject)
            {
                return null;
            }

            foreach (Pilot pilot in pilots)
            {
                if (pilot.Agent != null && pilot.Agent.gameObject == source)
                {
                    return pilot;
                }
            }

            return null;
        }

        private void OnEpisodeEnding(TrainingArena endingArena, PlaneAgent endingAgent, EpisodeEnd reason)
        {
            // In a duel these also decide the ELO rating: self-play takes the sign of the last
            // reward as the result, so the loser's must be negative and the winner's positive.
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

            pilots.RemoveAll(pilot => pilot.Agent == endingAgent);
            if (pilots.Count == 0)
            {
                watched.Clear();
            }
        }

        // In step with the physics, where the flight model and the agent's decisions run.
        private void FixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;
            foreach (Pilot pilot in pilots)
            {
                PlaneController plane = pilot.Plane;
                if (pilot.Agent == null || plane == null || !plane.enabled)
                {
                    continue;
                }

                float reward = aliveReward;

                if (plane.Altitude < lowAltitude)
                {
                    reward += lowAltitudePenalty;
                }

                if (plane.IsStalled)
                {
                    reward += stallPenalty;
                }

                reward += slowPenalty * Slowness(plane);

                reward += aimReward * AimQuality(pilot.Agent);
                pilot.Agent.AddReward(reward * deltaTime);
            }
        }

        /// <summary>
        /// From 0 to 1: 0 at the combat speed or faster, 1 at the stall speed or slower. Without it the
        /// agent learns to hang on the angle of attack limit at low speed, which turns tightly but
        /// bleeds energy until the plane sinks into the ground.
        /// </summary>
        private float Slowness(PlaneController plane)
        {
            float range = Mathf.Max(1f, combatSpeed - plane.StallSpeed);
            return Mathf.Clamp01((combatSpeed - plane.ForwardSpeed) / range);
        }

        /// <summary>
        /// From 0 to 1: how well the nose points at the target (1 dead ahead, 0 at 90 degrees or
        /// more) times how close it is (1 within the close distance, 0 at twice that).
        /// </summary>
        private float AimQuality(PlaneAgent agent)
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

        /// <summary>An agent of the current episode and the plane it flies.</summary>
        private sealed class Pilot
        {
            public Pilot(PlaneAgent agent)
            {
                Agent = agent;
                Plane = agent.GetComponent<PlaneController>();
            }

            public PlaneAgent Agent { get; }

            public PlaneController Plane { get; }
        }
    }
}
