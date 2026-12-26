using FlightSimulator.Combat;
using FlightSimulator.Game;
using Unity.Cinemachine;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Lets a player who has run out of lives watch the others until the game is over. What is left of their
    /// plane, which is not drawn and touches nothing, goes along with someone who still flies, so the
    /// cameras and the minimap that follow it need not know. <see cref="OnlineArena"/> adds it to the player's plane.
    /// </summary>
    [RequireComponent(typeof(PlayerLives), typeof(Rigidbody))]
    public class OnlineSpectator : MonoBehaviour
    {
        /// <summary>Seconds to watch the own wreck, or that of whoever was being watched, before going to someone else.</summary>
        private const float Delay = 3f;

        private PlayerLives lives;
        private Rigidbody body;
        private float changeAt = -1f;

        /// <summary>Who is being watched, or null.</summary>
        public OnlinePlane Watched { get; private set; }

        private void Awake()
        {
            lives = GetComponent<PlayerLives>();
            body = GetComponent<Rigidbody>();
        }

        private void FixedUpdate()
        {
            if (!lives.IsOutOfLives)
            {
                return;
            }

            if (Watched != null && Watched.IsFlying)
            {
                changeAt = -1f;
                Transform plane = Watched.Plane.transform;
                body.MovePosition(plane.position);
                body.MoveRotation(plane.rotation);
                return;
            }

            if (changeAt < 0f)
            {
                changeAt = Time.time + Delay;
            }
            else if (Time.time >= changeAt)
            {
                Watch(Choose());
            }
        }

        private void Watch(OnlinePlane pilot)
        {
            Watched = pilot;
            if (pilot == null)
            {
                return;
            }

            Transform plane = pilot.Plane.transform;
            Vector3 jump = plane.position - transform.position;
            transform.SetPositionAndRotation(plane.position, plane.rotation);
            body.position = plane.position;
            body.rotation = plane.rotation;
            CinemachineCore.OnTargetObjectWarped(transform, jump);
        }

        /// <summary>Someone who is flying: better an ally, and better a player than an AI.</summary>
        private OnlinePlane Choose()
        {
            OnlinePlane best = null;
            int bestScore = -1;
            foreach (OnlinePlane pilot in OnlinePlane.All)
            {
                if (pilot == OnlinePlane.Local || !pilot.IsFlying)
                {
                    continue;
                }

                int score = (Team.AreAllies(this, pilot.Plane.transform) ? 2 : 0) + (pilot.IsBot ? 0 : 1);
                if (score > bestScore)
                {
                    best = pilot;
                    bestScore = score;
                }
            }

            return best;
        }
    }
}
