using System;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Game
{
    /// <summary>
    /// The lives of a plane. Every crash costs one; while there are lives left the plane respawns a
    /// few seconds later through <see cref="PlaneRespawn"/>, and when they run out
    /// <see cref="OutOfLives"/> is raised for the end of the match to pick up.
    /// The player's plane has a <see cref="PlayerLives"/>, and the AI pilots of the modes with spare lives
    /// get this one. It only listens to <see cref="PlaneCrash.Crashed"/>, so the crash code knows nothing about lives.
    /// </summary>
    [RequireComponent(typeof(PlaneCrash), typeof(PlaneRespawn))]
    public class PlaneLives : MonoBehaviour
    {
        [Tooltip("Lives at the start of the match, counting the plane already flying.")]
        [SerializeField, Min(1)] private int startingLives = 3;

        [Tooltip("Seconds to watch the wreck before the plane respawns.")]
        [SerializeField, Min(0f)] private float respawnDelay = 3f;

        private PlaneCrash crash;
        private PlaneRespawn respawn;

        /// <summary>Time when the plane respawns, or a negative number when it is not waiting to.</summary>
        private float respawnTime = -1f;

        /// <summary>Raised when a life is lost, with the lives left.</summary>
        public event Action<PlaneLives> LivesChanged;

        /// <summary>Raised once, when the last life is lost.</summary>
        public event Action<PlaneLives> OutOfLives;

        /// <summary>
        /// True when crashing costs no lives: the plane always respawns and <see cref="OutOfLives"/> is
        /// never raised. For flying without a mission, such as an online free flight.
        /// </summary>
        public bool IsUnlimited { get; set; }

        /// <summary>Lives left, counting the plane flying now. 0 once the match is lost.</summary>
        public int Lives { get; private set; }

        public int StartingLives => startingLives;

        public bool IsOutOfLives => Lives <= 0;

        /// <summary>True between a crash and the respawn that follows it.</summary>
        public bool IsWaitingToRespawn => respawnTime >= 0f;

        /// <summary>Seconds until the plane respawns, or 0 when it is not waiting to.</summary>
        public float RespawnTimeLeft => IsWaitingToRespawn ? Mathf.Max(0f, respawnTime - Time.time) : 0f;

        private void Awake()
        {
            crash = GetComponent<PlaneCrash>();
            respawn = GetComponent<PlaneRespawn>();
            Lives = startingLives;
        }

        /// <summary>Starts the match with this many lives. For a plane that is set up from code, before it flies.</summary>
        public void StartWith(int lives)
        {
            startingLives = Mathf.Max(1, lives);
            Lives = startingLives;
        }

        private void OnEnable()
        {
            crash.Crashed += OnCrashed;
        }

        private void OnDisable()
        {
            crash.Crashed -= OnCrashed;
        }

        private void Update()
        {
            if (IsWaitingToRespawn && Time.time >= respawnTime)
            {
                respawnTime = -1f;
                respawn.Respawn();
            }
        }

        private void OnCrashed(PlaneCrash crashedPlane)
        {
            if (!IsUnlimited)
            {
                Lives = Mathf.Max(0, Lives - 1);
                LivesChanged?.Invoke(this);

                if (IsOutOfLives)
                {
                    OutOfLives?.Invoke(this);
                    return;
                }
            }

            respawnTime = Time.time + respawnDelay;
        }
    }
}
