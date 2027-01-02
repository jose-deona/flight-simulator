using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Flight from lift, drag and thrust, through a fly-by-wire flight computer. The maths is in
    /// <see cref="Aerodynamics"/>; this class only reads the Rigidbody and applies what it returns.
    /// </summary>
    public class AerodynamicFlightModel : IFlightModel
    {
        private readonly PlaneController plane;
        private readonly Rigidbody body;
        private readonly PlaneStats stats;

        // The rearmost of the lowest points of the plane's colliders, in the plane's axes: what touches the runway when the nose lifts.
        private readonly Vector3 tailContact;

        private float enginePower;
        private bool engineRunning;
        private float airBrake;

        // What the flight computer carries from one step to the next.
        private bool flying;
        private float heldClimb;
        private float heldBank;
        private float rollRate;
        private Vector3 crossRotation;

        public AerodynamicFlightModel(PlaneController plane, Rigidbody body, PlaneStats stats)
        {
            this.plane = plane;
            this.body = body;
            this.stats = stats;
            tailContact = FindTailContact(plane.transform);
        }

        public float StallSpeed => Aerodynamics.StallSpeed(stats.Airframe, stats.Mass, Physics.gravity.magnitude);

        /// <summary>
        /// True in the air when the plane is too slow for the wings to hold it up, or when the airflow has
        /// broken away from them (past the stall angle, which the flight computer only lets happen at low speed).
        /// </summary>
        public bool IsStalled => !plane.IsGrounded
            && (plane.ForwardSpeed < StallSpeed || Mathf.Abs(plane.AngleOfAttack) > stats.Airframe.StallAngle);

        public void Fly(float deltaTime)
        {
            // The engine starts at the throttle it is first given (a plane launched in the air is already at power).
            if (!engineRunning)
            {
                enginePower = plane.Input.Throttle;
                engineRunning = true;
            }

            Transform frame = plane.transform;
            AirframeState state = new AirframeState
            {
                LocalVelocity = frame.InverseTransformDirection(body.linearVelocity),
                LocalAngularVelocity = frame.InverseTransformDirection(body.angularVelocity),
                LocalGravity = frame.InverseTransformDirection(Physics.gravity),
                Altitude = frame.position.y,
                EnginePower = enginePower,
                AirBrake = airBrake,
                Grounded = plane.IsGrounded,
                GroundPivot = tailContact - body.centerOfMass,
                Flying = flying,
                HeldClimb = heldClimb,
                HeldBank = heldBank,
                RollRate = rollRate,
                CrossRotation = crossRotation
            };

            AirframeResponse response = Aerodynamics.Step(stats.Airframe, body.mass, stats.MaxThrust, state, plane.Input, deltaTime);

            enginePower = response.EnginePower;
            airBrake = response.AirBrake;
            heldClimb = response.HeldClimb;
            heldBank = response.HeldBank;
            rollRate = response.RollRate;
            crossRotation = response.CrossRotation;

            // On the runway the flight computer is off; the first step in the air starts it from the plane as it is.
            flying = !state.Grounded;

            body.AddForce(frame.TransformDirection(response.LocalForce), ForceMode.Force);

            // On its wheels, the landing gear is what turns the plane.
            if (plane.HasWheelsOnGround)
            {
                return;
            }

            body.angularVelocity = frame.TransformDirection(response.LocalAngularVelocity);
            if (response.PivotVelocity != Vector3.zero)
            {
                body.linearVelocity += frame.TransformDirection(response.PivotVelocity);
            }
        }

        public void Reset()
        {
            engineRunning = false;
            airBrake = 0f;
            flying = false;
        }

        /// <summary>
        /// The point the plane would sit on with its nose up: among the corners of its box colliders, the lowest ones,
        /// and of those the one furthest back, on the centre line. The planes are built from boxes; with none, the origin.
        /// </summary>
        private static Vector3 FindTailContact(Transform frame)
        {
            const float sameHeight = 0.05f;
            bool found = false;
            Vector3 contact = Vector3.zero;
            foreach (BoxCollider box in frame.GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger)
                {
                    continue;
                }

                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 sign = new Vector3((corner & 1) == 0 ? -0.5f : 0.5f, (corner & 2) == 0 ? -0.5f : 0.5f, (corner & 4) == 0 ? -0.5f : 0.5f);
                    Vector3 point = frame.InverseTransformPoint(box.transform.TransformPoint(box.center + Vector3.Scale(box.size, sign)));
                    bool lower = point.y < contact.y - sameHeight;
                    bool asLowFurtherBack = point.y < contact.y + sameHeight && point.z < contact.z;
                    if (!found || lower || asLowFurtherBack)
                    {
                        contact = point;
                        found = true;
                    }
                }
            }

            contact.x = 0f;
            return contact;
        }
    }
}
