using System.Collections.Generic;
using FlightSimulator.AI;
using FlightSimulator.Combat;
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
    /// Everyone fights everyone, the AIs too. When someone joins, one AI too many is left, and the next one
    /// to go down does not come back. When someone leaves, another AI takes their place.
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

        [Tooltip("Seconds between an AI going down and coming back.")]
        [SerializeField, Min(0f)] private float respawnDelay = 4f;

        private readonly List<Bot> bots = new List<Bot>();
        private ModelAsset brain;

        // The arena has already decided in its Awake whether this is an online game.
        private void Start()
        {
            if (OnlineArena.Current == null || OnlineMatch.Current == null || !OnlineMatch.Current.IsServer)
            {
                enabled = false;
                return;
            }

            brain = brains.BrainFor(GameSettings.Difficulty);
        }

        private void Update()
        {
            // The game may be closing.
            if (OnlineMatch.Current == null || !OnlineMatch.Current.IsSpawned)
            {
                return;
            }

            for (int i = bots.Count - 1; i >= 0; i--)
            {
                BringBack(bots[i]);
            }

            for (int count = OnlinePlane.All.Count; count < planes; count++)
            {
                Add();
            }
        }

        /// <summary>Sends a plane that has been down for long enough back to its start, or takes it out of the game when there are too many.</summary>
        private void BringBack(Bot bot)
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

            bot.DownFor = 0f;
            if (OnlinePlane.All.Count > planes)
            {
                bots.Remove(bot);
                bot.Pilot.NetworkObject.Despawn();
                return;
            }

            bot.Respawn.Respawn();

            // What it remembers of its last flight has nothing to do with this one.
            bot.Agent.EndEpisode();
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

            // Its own side, so it takes the others for rivals, AIs or not.
            agent.gameObject.AddComponent<Team>().Number = pilot.Number;
            agent.gameObject.AddComponent<TargetPicker>();

            var bot = new Bot
            {
                Pilot = pilot,
                Agent = agent,
                Crash = agent.GetComponent<PlaneCrash>(),
                Respawn = agent.gameObject.AddComponent<PlaneRespawn>(),
            };
            bots.Add(bot);
            pilot.Fly(agent.GetComponent<PlaneController>());
        }
    }
}
