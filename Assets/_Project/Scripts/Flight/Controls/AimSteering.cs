using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// The maths of the easy controls, with nothing of the scene in it: which stick turns the plane
    /// towards a direction, where to shoot at a moving target, and headings and climb angles.
    /// </summary>
    public static class AimSteering
    {
        /// <summary>Lift, in g, below which the plane pushes its nose down with level wings instead of rolling over.</summary>
        private const float LeastLiftToBank = 0.3f;

        /// <summary>The direction with a compass heading and a climb angle, in degrees.</summary>
        public static Vector3 Direction(float heading, float climb)
        {
            return Quaternion.Euler(-climb, heading, 0f) * Vector3.forward;
        }

        /// <summary>Compass heading of a direction, in degrees.</summary>
        public static float Heading(Vector3 direction)
        {
            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }

        /// <summary>Climb angle of a direction, in degrees: positive going up.</summary>
        public static float Climb(Vector3 direction)
        {
            return Mathf.Asin(Mathf.Clamp(direction.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>The same heading, with the climb angle inside the limits.</summary>
        public static Vector3 LimitClimb(Vector3 direction, float lowest, float highest)
        {
            float climb = Climb(direction);
            float limited = Mathf.Clamp(climb, lowest, Mathf.Max(lowest, highest));
            return Mathf.Approximately(climb, limited) ? direction.normalized : Direction(Heading(direction), limited);
        }

        /// <summary>
        /// Where to point the gun to hit a target that keeps its speed. The rounds carry the speed of the
        /// plane that fires them, so only the speed of one against the other counts.
        /// </summary>
        public static Vector3 LeadDirection(Vector3 toTarget, Vector3 relativeVelocity, float bulletSpeed)
        {
            float time = toTarget.magnitude / bulletSpeed;
            for (int i = 0; i < 3; i++)
            {
                time = (toTarget + relativeVelocity * time).magnitude / bulletSpeed;
            }

            return (toTarget + relativeVelocity * time).normalized;
        }

        /// <summary>
        /// The stick (x roll, y pitch) that brings <paramref name="pointing"/>, the nose or the flight path,
        /// to <paramref name="wanted"/>. It works out the lift that bends the path that way and also holds
        /// the plane up, banks until the wings pull along it, and asks for as many g as it takes. So it turns
        /// like a pilot: it leans into the turn, the harder the more, and comes back to level wings.
        /// </summary>
        public static Vector2 Stick(Airframe airframe, AimSettings settings, Quaternion attitude, Vector3 velocity,
            Vector3 pointing, Vector3 wanted, float gravity)
        {
            float speed = velocity.magnitude;
            if (speed < 1f)
            {
                return Vector2.zero;
            }

            Vector3 path = velocity / speed;
            Vector3 wingsUp = attitude * Vector3.up;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, path);
            float climbCosine = up.magnitude;
            up = climbCosine > 0.01f ? up / climbCosine : wingsUp;
            Vector3 right = Vector3.Cross(up, path);

            // The turn, as an acceleration across the path: the angle left, in the direction it is left in.
            float angle = Vector3.Angle(pointing, wanted) * Mathf.Deg2Rad;
            Vector3 across = Vector3.ProjectOnPlane(wanted, pointing).normalized;
            Vector3 turn = Vector3.ClampMagnitude(across * (angle * settings.TurnGain * speed), settings.MaxTurnLoad * gravity);

            Vector3 lift = Vector3.ProjectOnPlane(turn, path) + up * (gravity * climbCosine);
            float bank = Mathf.Atan2(Vector3.Dot(lift, right), Mathf.Max(Vector3.Dot(lift, up), LeastLiftToBank * gravity)) * Mathf.Rad2Deg;
            float bankNow = Mathf.Atan2(-(attitude * Vector3.right).y, wingsUp.y) * Mathf.Rad2Deg;
            float roll = Mathf.Clamp(Mathf.DeltaAngle(bankNow, bank) * settings.RollGain / airframe.MaxRollRate, -1f, 1f);

            // The flight computer reads the stick as g, from what holds the path straight to the limits.
            float load = Mathf.Max(Vector3.Dot(lift, wingsUp) / gravity, settings.MinLoad);
            float hold = Aerodynamics.HoldLoadFactor(Mathf.Cos(bankNow * Mathf.Deg2Rad), climbCosine);
            float pitch = load >= hold
                ? (load - hold) / Mathf.Max(airframe.MaxLoadFactor - hold, 0.1f)
                : (load - hold) / Mathf.Max(hold - airframe.MinLoadFactor, 0.1f);
            return new Vector2(roll, Mathf.Clamp(pitch, -1f, 1f));
        }
    }
}
