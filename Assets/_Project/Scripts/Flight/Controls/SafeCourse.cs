using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Keeps the easy controls from flying into the ground or a building by accident: given where the
    /// player wants to go, it returns the closest direction the plane can take safely. It allows a dive only
    /// as steep as the height left to pull out of it, a climb only as steep as the speed allows, and when a
    /// building is in the way it looks around the wanted direction for the nearest way past it.
    /// </summary>
    public sealed class SafeCourse
    {
        /// <summary>Turn, in g, it counts on to pull out of a dive: well under what the plane can do.</summary>
        private const float PullOutLoad = 3f;

        /// <summary>Seconds the plane takes to start pulling out.</summary>
        private const float ReactionTime = 0.6f;

        /// <summary>Climb, in degrees, for each metre under the minimum height, and its limit.</summary>
        private const float RecoveryClimbPerMetre = 1f;
        private const float MaxRecoveryClimb = 25f;

        /// <summary>
        /// Diving this many degrees steeper than is safe, it starts to leave the turn for later, and from the
        /// second on it only pulls up: the wings cannot do both at once.
        /// </summary>
        private const float LateDive = 2f;
        private const float TooLateDive = 7f;

        /// <summary>Speeds, as multiples of the stall speed, from which it can climb at all and as steeply as asked.</summary>
        private const float ClimbSpeedRatio = 1.6f;
        private const float FullClimbSpeedRatio = 3f;

        /// <summary>Angles from the wanted direction, in degrees, at which it looks for a way past a building.</summary>
        private static readonly float[] DetourAngles = { 10f, 20f, 32f, 45f, 60f, 80f };
        private const int DetourSides = 12;

        /// <summary>How much a detour close to the one it was taking is preferred, so it does not hesitate between two.</summary>
        private const float SteadyDetour = 0.4f;

        /// <summary>Flight ahead is checked along the curve the plane would fly, in straight pieces of this many seconds.</summary>
        private const float PieceTime = 0.35f;

        /// <summary>Share of the hardest turn it counts on to get past a building.</summary>
        private const float TurnShare = 0.8f;

        /// <summary>The city stands on flat ground at height 0. Its own rule keeps the plane off it.</summary>
        private const float GroundTop = 1f;

        private readonly AimSettings settings;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private Vector3 detour;

        public SafeCourse(AimSettings settings)
        {
            this.settings = settings;
        }

        /// <summary>True while a building is in the way and it is taking the plane around it.</summary>
        public bool IsDetouring { get; private set; }

        public void Reset()
        {
            IsDetouring = false;
        }

        /// <summary>The safe direction closest to <paramref name="wanted"/>.</summary>
        public Vector3 Find(Vector3 position, Vector3 velocity, Vector3 wanted, float stallSpeed, float gravity)
        {
            float lowest = LowestClimb(position.y, velocity, gravity);
            Vector3 way = AroundBuildings(position, velocity, wanted, lowest, stallSpeed, gravity);
            float late = Mathf.InverseLerp(LateDive, TooLateDive, lowest - AimSteering.Climb(velocity));
            if (late <= 0f)
            {
                return way;
            }

            float heading = AimSteering.Heading(velocity);
            float turn = Mathf.DeltaAngle(heading, AimSteering.Heading(way));
            return AimSteering.Direction(heading + turn * (1f - late), AimSteering.Climb(way));
        }

        private Vector3 AroundBuildings(Vector3 position, Vector3 velocity, Vector3 wanted, float lowest, float stallSpeed, float gravity)
        {
            float speed = velocity.magnitude;
            if (speed < 1f)
            {
                // Almost stopped there is no course to check.
                IsDetouring = false;
                return wanted;
            }

            float highest = settings.MaxClimbAngle * Mathf.InverseLerp(stallSpeed * ClimbSpeedRatio, stallSpeed * FullClimbSpeedRatio, speed);
            wanted = AimSteering.LimitClimb(wanted, lowest, highest);

            float clear = ClearTime(position, velocity, wanted, gravity);
            if (clear >= settings.LookAheadTime)
            {
                IsDetouring = false;
                return wanted;
            }

            Vector3 steady = IsDetouring ? detour : velocity / Mathf.Max(speed, 1f);
            Vector3 best = wanted;
            float bestCost = float.PositiveInfinity;
            Vector3 longest = wanted;
            Quaternion facing = Quaternion.LookRotation(wanted);
            foreach (float angle in DetourAngles)
            {
                for (int side = 0; side < DetourSides; side++)
                {
                    Vector3 candidate = facing * Quaternion.Euler(0f, 0f, side * 360f / DetourSides) * Quaternion.Euler(-angle, 0f, 0f) * Vector3.forward;
                    float climb = AimSteering.Climb(candidate);
                    float cost = angle + SteadyDetour * Vector3.Angle(candidate, steady);
                    if (climb < lowest || climb > highest || cost >= bestCost)
                    {
                        continue;
                    }

                    float time = ClearTime(position, velocity, candidate, gravity);
                    if (time >= settings.LookAheadTime)
                    {
                        best = candidate;
                        bestCost = cost;
                    }
                    else if (time > clear)
                    {
                        longest = candidate;
                        clear = time;
                    }
                }
            }

            // Buildings all around: the way with the most room.
            detour = float.IsPositiveInfinity(bestCost) ? longest : best;
            IsDetouring = true;
            return detour;
        }

        /// <summary>
        /// Steepest dive (a negative climb, in degrees) from which the plane still levels off above the
        /// minimum height. Pulling out of a dive of angle a on a circle of radius R loses R(1 - cos a).
        /// Under that height it is a climb.
        /// </summary>
        public float LowestClimb(float height, Vector3 velocity, float gravity)
        {
            float room = height + Mathf.Min(velocity.y, 0f) * ReactionTime - settings.MinimumHeight;
            if (room <= 0f)
            {
                return Mathf.Min(-room * RecoveryClimbPerMetre, MaxRecoveryClimb);
            }

            float radius = Mathf.Max(velocity.sqrMagnitude, 1f) / (PullOutLoad * gravity);
            return -Mathf.Acos(Mathf.Clamp(1f - room / radius, 0f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Seconds the plane can fly before it hits something if it turns to <paramref name="direction"/> from now
        /// on, up to the time it looks ahead. It follows the curve of the turn: a way out can be free and the turn
        /// towards it not.
        /// </summary>
        private float ClearTime(Vector3 position, Vector3 velocity, Vector3 direction, float gravity)
        {
            float speed = Mathf.Max(velocity.magnitude, 1f);
            float turnPerPiece = TurnShare * settings.MaxTurnLoad * gravity / speed * PieceTime;
            float length = speed * PieceTime;
            Vector3 heading = velocity / speed;
            for (float time = 0f; time < settings.LookAheadTime; time += PieceTime)
            {
                // The first piece goes straight on: the plane has to lean before it turns.
                if (time > 0f)
                {
                    heading = Vector3.RotateTowards(heading, direction, turnPerPiece, 0f);
                }

                float clear = ClearDistance(position, heading, length);
                if (clear < length)
                {
                    return time + clear / speed;
                }

                position += heading * length;
            }

            return settings.LookAheadTime;
        }

        /// <summary>
        /// Metres free in a straight line, up to <paramref name="range"/>. Only what does not move counts: planes,
        /// missiles and debris have a Rigidbody, and the player may well want to fly at them.
        /// </summary>
        private float ClearDistance(Vector3 position, Vector3 direction, float range)
        {
            int count = Physics.SphereCastNonAlloc(position, settings.Clearance, direction, hits, range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float clear = range;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.rigidbody != null)
                {
                    continue;
                }

                // Already closer than the room it leaves: flying along a wall is fine, flying into it is not.
                if (hit.distance <= 0f && !hit.collider.Raycast(new Ray(position, direction), out hit, range))
                {
                    continue;
                }

                if (hit.point.y > GroundTop)
                {
                    clear = Mathf.Min(clear, hit.distance);
                }
            }

            return clear;
        }
    }
}
