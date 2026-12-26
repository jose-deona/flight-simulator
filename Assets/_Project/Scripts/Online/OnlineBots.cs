using System.Collections.Generic;
using FlightSimulator.AI;
using FlightSimulator.Flight;
using FlightSimulator.Settings;
using Unity.InferenceEngine;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Fills an online game up with AI pilots, so there is always someone to fight. They all fly on the
    /// host's computer, with the brain of the difficulty the host has chosen, and each one is an
    /// <see cref="OnlinePlane"/> like those of the players: to the other computers, and to the weapons and
    /// the score, there is no difference.
    ///
    /// Who they fight is up to the <see cref="OnlineRules"/>. In a free for all and in the teams they fill the
    /// planes the players leave free: when someone joins, one AI too many is left, and the next one to go down
    /// does not come back, and when someone leaves, another AI takes their place. Against the players they
    /// are all there from the start, a few more than the players, and nobody replaces them.
    /// </summary>
    public class OnlineBots : MonoBehaviour
    {
        /// <summary>Degrees the AIs start turned away from the middle of the city, or they would all meet there.</summary>
        private const float StartTurn = 25f;

        /// <summary>Metres between the heights of one AI and the next, for the same reason. It starts again every few.</summary>
        private const float HeightStep = 40f;
        private const int Heights = 3;

        /// <summary>One AI on the host's computer.</summary>
        private sealed class Bot
        {
            public OnlinePlane Pilot;
            public PlaneAgent Agent;
            public PlaneCrash Crash;
            public PlaneRespawn Respawn;
            public float DownFor;
        }

        [Tooltip("What the players share about one AI pilot (OnlineBot prefab).")]
        [SerializeField] private OnlinePlane pilotPrefab;

        [Tooltip("Plane flown by a trained pilot (AgentPlane prefab).")]
        [SerializeField] private PlaneAgent planePrefab;

        [Tooltip("The brains of each difficulty. The component can be off: it is only asked for them.")]
        [SerializeField] private EnemyBrains brains;

        [Tooltip("Planes in the game, players and AIs. There are as many AIs as players are missing. 0 for no AIs.")]
        [SerializeField, Range(0, 10)] private int planes = 6;

        [Tooltip("When the players fight together against the AIs, how many more AIs than players there are.")]
        [SerializeField, Min(0)] private int extraRivals = 2;

        [Tooltip("The most AIs in that mode: the host's computer flies them all.")]
        [SerializeField, Range(1, 8)] private int mostRivals = 8;

        [Tooltip("Seconds between an AI going down and coming back.")]
        [SerializeField, Min(0f)] private float respawnDelay = 4f;

        private readonly List<Bot> bots = new List<Bot>();
        private ModelAsset brain;
        private bool rivalsAreIn;

        /// <summary>Planes that are not to be filled again: those of players who left when they had no lives.</summary>
        private int closedPlaces;

        private int Places => planes - closedPlaces;

        // The arena has already decided in its Awake whether this is an online game.
        private void Start()
        {
            if (OnlineArena.Current == null || OnlineMatch.Current == null || !OnlineMatch.Current.IsServer)
            {
                enabled = false;
                return;
            }

            brain = brains.BrainFor(GameSettings.Difficulty);
            OnlinePlane.Left += OnLeft;
        }

        private void OnDestroy()
        {
            OnlinePlane.Left -= OnLeft;
        }

        // Another AI in their place would bring them back to life.
        private void OnLeft(OnlinePlane pilot)
        {
            if (!pilot.IsBot && OnlineRules.Current != null && OnlineRules.Current.IsOut(pilot))
            {
                closedPlaces++;
            }
        }

        private void Update()
        {
            // The game may be closing.
            OnlineRules rules = OnlineRules.Current;
            if (OnlineMatch.Current == null || !OnlineMatch.Current.IsSpawned || rules == null || rules.IsOver)
            {
                return;
            }

            for (int i = bots.Count - 1; i >= 0; i--)
            {
                BringBack(bots[i], rules);
            }

            int missing = Places - OnlinePlane.All.Count;
            if (rules.Mode == OnlineMode.PlayersAgainstAI)
            {
                missing = rivalsAreIn ? 0 : Mathf.Min(OnlinePlane.PlayerCount + extraRivals, mostRivals);
                rivalsAreIn = true;
            }

            for (int i = 0; i < missing; i++)
            {
                Add();
            }
        }

        /// <summary>
        /// Sends a plane that has been down for long enough back to its start, if it has lives left, or takes it
        /// out of the game when there are too many.
        /// </summary>
        private void BringBack(Bot bot, OnlineRules rules)
        {
            if (!bot.Crash.HasCrashed)
            {
                return;
            }

            bot.DownFor += Time.deltaTime;
            if (bot.DownFor < respawnDelay)
            {
                return;
            }

            if (IsOneTooMany(bot.Pilot, rules))
            {
                bots.Remove(bot);
                bot.Pilot.NetworkObject.Despawn();
                return;
            }

            if (rules.IsOut(bot.Pilot))
            {
                return;
            }

            bot.DownFor = 0f;

            bot.Respawn.Respawn();

            // What it remembers of its last flight has nothing to do with this one.
            bot.Agent.EndEpisode();
        }

        /// <summary>True when there are more planes than places and this AI can leave without making its team the smaller one.</summary>
        private bool IsOneTooMany(OnlinePlane pilot, OnlineRules rules)
        {
            if (rules.Mode == OnlineMode.PlayersAgainstAI || OnlinePlane.All.Count <= Places)
            {
                return false;
            }

            if (rules.Mode == OnlineMode.FreeForAll || rules.IsOut(pilot))
            {
                return true;
            }

            int difference = 0;
            foreach (OnlinePlane other in OnlinePlane.All)
            {
                if (!rules.IsOut(other))
                {
                    difference += rules.SideOf(other) == rules.SideOf(pilot) ? 1 : -1;
                }
            }

            return difference > 0;
        }

        private void Add()
        {
            OnlinePlane pilot = Instantiate(pilotPrefab);
            pilot.GetComponent<NetworkObject>().Spawn();

            OnlineArena arena = OnlineArena.Current;
            Pose start = arena.StartOf(pilot.Number);
            start.position += Vector3.up * (HeightStep * (pilot.Number % Heights));
            start.rotation = Quaternion.AngleAxis(StartTurn, Vector3.up) * start.rotation;

            PlaneAgent agent = Instantiate(planePrefab, start.position, start.rotation);
            agent.name = pilot.Name;
            agent.Home = arena.CityCentre;
            if (brain != null)
            {
                agent.SetModel(PlaneAgent.BehaviorName, brain);
            }

            agent.gameObject.AddComponent<TargetPicker>();

            var bot = new Bot
            {
                Pilot = pilot,
                Agent = agent,
                Crash = agent.GetComponent<PlaneCrash>(),
                Respawn = agent.gameObject.AddComponent<PlaneRespawn>(),
            };
            bots.Add(bot);

            // This also puts it on its side, before it looks for someone to fight.
            pilot.Fly(agent.GetComponent<PlaneController>());
        }
    }
}
