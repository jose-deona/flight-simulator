using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Simple, forgiving flight: the plane turns at the rates in the stats and its velocity is turned towards
    /// where the nose points. The enemy agents were trained on it, so it stays until they are trained again.
    /// </summary>
    public class ArcadeFlightModel : IFlightModel
    {
        /// <summary>Fraction of the normal lift the wings still produce while stalled.</summary>
        private const float StalledLiftFraction = 0.3f;

        /// <summary>How fast the nose falls towards the direction of travel when stalled, in degrees per second.</summary>
        private const float StallNoseDropRate = 90f;

        private readonly PlaneController plane;
        private readonly Rigidbody body;
        private readonly PlaneStats stats;

        public ArcadeFlightModel(PlaneController plane, Rigidbody body, PlaneStats stats)
        {
            this.plane = plane;
            this.body = body;
            this.stats = stats;
        }

        public float StallSpeed => stats.StallSpeed;

        /// <summary>
        /// True when flying slower than the stall speed: the wings no longer hold the plane up.
        /// Never true on the ground, where being slow is normal (before take-off or after landing).
        /// </summary>
        public bool IsStalled => !plane.IsGrounded && plane.ForwardSpeed < stats.StallSpeed;

        /// <summary>
        /// How much the control surfaces bite, from 0 (stopped) to 1 (at or above the stall speed).
        /// </summary>
        private float ControlAuthority => Mathf.Clamp01(plane.ForwardSpeed / stats.StallSpeed);

        private Transform Transform => plane.transform;

        private PlaneInput Input => plane.Input;

        public void Fly(float deltaTime)
        {
            ApplyThrust();
            ApplyLift();
            ApplyDrag();
            ApplyRotation();
            AlignVelocityWithNose(deltaTime);
        }

        public void Reset()
        {
        }

        /// <summary>Engine force along the nose, proportional to the throttle.</summary>
        private void ApplyThrust()
        {
            float thrust = Input.Throttle * stats.MaxThrust;
            body.AddForce(Transform.forward * thrust, ForceMode.Force);
        }

        /// <summary>
        /// Upward force from the wings, along the plane's up axis.
        /// Grows with forward speed squared and with the angle of attack
        /// (nose above the direction of travel gives more lift, below gives less).
        /// </summary>
        private void ApplyLift()
        {
            float speed = plane.ForwardSpeed;
            if (speed <= 0f)
            {
                return;
            }

            float lift = stats.LiftCoefficient * speed * speed * AngleOfAttackFactor();
            if (IsStalled)
            {
                lift *= StalledLiftFraction;
            }

            body.AddForce(Transform.up * lift, ForceMode.Force);
        }

        /// <summary>
        /// 1 when flying exactly where the nose points, up to 2 with the nose
        /// raised 10 degrees above the direction of travel, 0 when 10 degrees below.
        /// </summary>
        private float AngleOfAttackFactor()
        {
            return Mathf.Clamp(1f + plane.AngleOfAttack / 10f, 0f, 2f);
        }

        /// <summary>Air resistance against the direction of travel, grows with speed squared.</summary>
        private void ApplyDrag()
        {
            Vector3 velocity = body.linearVelocity;
            float speedSquared = velocity.sqrMagnitude;
            if (speedSquared < 0.0001f)
            {
                return;
            }

            float drag = (stats.DragCoefficient + stats.AirBrakeDragCoefficient * Input.AirBrake) * speedSquared;
            body.AddForce(-velocity.normalized * drag, ForceMode.Force);
        }

        /// <summary>
        /// Turns the plane at the rates in the stats, scaled by the stick and by the
        /// control authority (controls go soft below the stall speed).
        /// Arcade style: the angular velocity is set directly, so the plane
        /// stops rotating as soon as the stick is released.
        /// </summary>
        private void ApplyRotation()
        {
            // Unity axes in the plane's local space:
            // X = pitch (positive is nose down), Y = yaw (positive is nose right),
            // Z = roll (positive is left wing down).
            Vector3 localRates = new Vector3(
                -Input.Pitch * stats.PitchRate,
                Input.Yaw * stats.YawRate,
                -Input.Roll * stats.RollRate) * ControlAuthority;

            Vector3 localAngularVelocity = localRates * Mathf.Deg2Rad;
            localAngularVelocity.y += TailFinYawRate();

            Vector3 angularVelocity = Transform.TransformDirection(localAngularVelocity);
            if (IsStalled)
            {
                angularVelocity += StallNoseDrop();
            }

            body.angularVelocity = angularVelocity;
        }

        /// <summary>
        /// Turns the direction of travel towards where the nose points, keeping the speed.
        /// The controls turn the nose much faster than lift alone can bend the flight path,
        /// so without this the nose spins while the plane keeps going the same way.
        /// The gap closes exponentially at <see cref="PlaneStats.VelocityAlignment"/> per second.
        /// It only works while the wings are flying: not on the ground, where pulling up
        /// would lift the plane off below the stall speed, and not while stalled, so a
        /// stalled plane still falls.
        /// </summary>
        private void AlignVelocityWithNose(float deltaTime)
        {
            if (plane.IsGrounded || IsStalled)
            {
                return;
            }

            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 1f)
            {
                return;
            }

            float gap = Vector3.Angle(velocity, Transform.forward) * Mathf.Deg2Rad;
            float turn = gap * (1f - Mathf.Exp(-stats.VelocityAlignment * ControlAuthority * deltaTime));
            body.linearVelocity = Vector3.RotateTowards(velocity, Transform.forward * speed, turn, 0f);
        }

        /// <summary>
        /// Tail fin effect, in radians per second around the plane's up axis.
        /// When the plane slips sideways (for example because banking tilted the lift
        /// to one side), the fin swings the nose towards the direction of travel.
        /// Without it a banked plane keeps pointing the same way and barely turns.
        /// Like the other controls, it fades out below the stall speed.
        /// </summary>
        private float TailFinYawRate()
        {
            Vector3 localVelocity = Transform.InverseTransformDirection(body.linearVelocity);
            if (localVelocity.z <= 1f)
            {
                return 0f;
            }

            // Angle between the nose and the direction of travel seen from above; positive when slipping right.
            float sideslip = Mathf.Atan2(localVelocity.x, localVelocity.z);
            return sideslip * stats.YawStability * ControlAuthority;
        }

        /// <summary>
        /// While stalled the nose falls towards the direction the plane is actually moving
        /// (downwards when it loses height), stronger the slower it goes.
        /// </summary>
        private Vector3 StallNoseDrop()
        {
            Vector3 velocity = body.linearVelocity;
            if (velocity.sqrMagnitude < 1f)
            {
                return Vector3.zero;
            }

            // Axis that turns the nose towards the velocity; its length grows with the angle between them.
            Vector3 axis = Vector3.Cross(Transform.forward, velocity.normalized);
            return axis * (1f - ControlAuthority) * StallNoseDropRate * Mathf.Deg2Rad;
        }
    }
}
