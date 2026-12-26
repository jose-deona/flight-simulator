using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>What the aerodynamic model needs to know about the plane for one physics step, in the plane's own axes.</summary>
    public struct AirframeState
    {
        /// <summary>Velocity in the plane's axes (x right, y up, z forward), in m/s.</summary>
        public Vector3 LocalVelocity;

        /// <summary>Angular velocity in the plane's axes, in rad/s (x positive is nose down, y nose right, z left wing down).</summary>
        public Vector3 LocalAngularVelocity;

        /// <summary>Gravity in the plane's axes, in m/s². Tells the flight computer which way is down.</summary>
        public Vector3 LocalGravity;

        /// <summary>Height above sea level, in metres. The air thins as it grows.</summary>
        public float Altitude;

        /// <summary>Engine power, from 0 to 1. Follows the throttle with a lag.</summary>
        public float EnginePower;

        /// <summary>How open the air brake is, from 0 to 1. Follows its control with a lag.</summary>
        public float AirBrake;

        /// <summary>True while the wheels are on the runway: the flight computer is off and the stick moves the plane directly.</summary>
        public bool Grounded;

        /// <summary>
        /// Where the plane touches the runway furthest back, from its centre of mass, in the plane's axes, in metres.
        /// Lifting the nose for take-off turns the plane about this point, as a real plane turns about its main wheels.
        /// </summary>
        public Vector3 GroundPivot;

        /// <summary>
        /// True when the plane was already flying the step before: the held angles and the rotation rates below
        /// carry on from it. False on the first step in the air, which takes them from the plane as it is.
        /// </summary>
        public bool Flying;

        /// <summary>Climb angle, in radians, the flight computer keeps while the stick is centred in pitch.</summary>
        public float HeldClimb;

        /// <summary>Bank angle, in radians (positive with the right wing down), the flight computer keeps while the stick is centred in roll.</summary>
        public float HeldBank;

        /// <summary>Roll rate about the direction of travel, in rad/s, positive with the right wing going down.</summary>
        public float RollRate;

        /// <summary>Pitch and yaw rotation across the direction of travel, in the plane's axes, in rad/s.</summary>
        public Vector3 CrossRotation;
    }

    /// <summary>What the aerodynamic model asks of the plane for one physics step.</summary>
    public struct AirframeResponse
    {
        /// <summary>Lift, drag, side force and thrust together, in the plane's axes, in newtons. Gravity is not included.</summary>
        public Vector3 LocalForce;

        /// <summary>Angular velocity the plane should have after this step, in the plane's axes, in rad/s.</summary>
        public Vector3 LocalAngularVelocity;

        /// <summary>
        /// Velocity to add to the centre of mass this step, in the plane's axes, in m/s, so that the rotation on the
        /// runway turns the plane about <see cref="AirframeState.GroundPivot"/> instead of digging the tail into it.
        /// Zero in the air.
        /// </summary>
        public Vector3 PivotVelocity;

        /// <summary>Engine power after this step, from 0 to 1.</summary>
        public float EnginePower;

        /// <summary>How open the air brake is after this step, from 0 to 1.</summary>
        public float AirBrake;

        /// <summary>Angle of attack, in radians: positive with the nose above the direction of travel.</summary>
        public float AngleOfAttack;

        /// <summary>The g the flight computer is asking for: 1 holds a straight path, 9 is a hard pull.</summary>
        public float CommandedLoadFactor;

        /// <summary>Climb angle to keep from the next step on, in radians.</summary>
        public float HeldClimb;

        /// <summary>Bank angle to keep from the next step on, in radians.</summary>
        public float HeldBank;

        /// <summary>Roll rate to carry to the next step, in rad/s.</summary>
        public float RollRate;

        /// <summary>Rotation across the direction of travel to carry to the next step, in rad/s.</summary>
        public Vector3 CrossRotation;
    }

    /// <summary>
    /// The flight physics of <see cref="AerodynamicFlightModel"/>, kept apart from Unity's objects so it can be checked on its own.
    ///
    /// The forces come from the textbook model of a wing. With the dynamic pressure q = ½ρV², the lift is
    /// L = q·S·CL(α) and the drag D = q·S·(CD0 + k·CL² + wave drag): pulling harder costs speed. The plane goes
    /// where the forces push it; nothing turns the velocity by hand.
    ///
    /// The rotation comes from a fly-by-wire flight computer, as in a modern fighter. The stick asks for g, not
    /// for a rotation: centred, it holds the flight path and the bank (2 g in a 60° bank, 0 g going straight up);
    /// pulled, it asks for up to 9 g. The computer turns that into the angle of attack that gives that lift and moves the
    /// nose to get it, never past the angle-of-attack limit. So at high speed a full pull is limited by g, at low
    /// speed by the wing, and the plane turns fastest at the speed where both meet (the corner speed).
    /// </summary>
    public static class Aerodynamics
    {
        /// <summary>Air density at sea level, in kg/m³.</summary>
        public const float SeaLevelDensity = 1.225f;

        /// <summary>Height over which the air thins to 1/e of its density, in metres.</summary>
        public const float ScaleHeight = 8500f;

        /// <summary>Speed of sound near the ground, in m/s.</summary>
        public const float SpeedOfSound = 340f;

        /// <summary>Range of Mach number over which the wave drag builds up.</summary>
        private const float DragRiseWidth = 0.2f;

        /// <summary>Lift coefficient of a flat plate at 45°, which a stalled wing tends to.</summary>
        private const float FlatPlateLift = 0.9f;

        /// <summary>Drag coefficient of a flat plate across the airflow, which a stalled wing tends to.</summary>
        private const float FlatPlateDrag = 1.2f;

        /// <summary>Angle past the stall over which the lift falls to that of a flat plate, in radians.</summary>
        private const float StallBreakWidth = 10f * Mathf.Deg2Rad;

        /// <summary>Drag coefficient per radian squared of sideslip.</summary>
        private const float SideslipDrag = 0.5f;

        /// <summary>Below this airspeed (m/s) the air gives no usable force and the flight computer leaves the plane alone.</summary>
        private const float MinimumAirspeed = 1f;

        /// <summary>Stick travel, from the centre, under which the flight computer treats the stick as let go.</summary>
        private const float StickCentre = 0.05f;

        /// <summary>Bank, in radians, up to which a centred stick holds the flight path in a turn (2.9 g at 70°).</summary>
        private const float FullBankCompensation = 70f * Mathf.Deg2Rad;

        /// <summary>How fast a centred stick brings the plane back to the held climb angle, in 1/s.</summary>
        private const float ClimbHoldGain = 0.5f;

        /// <summary>Most g the climb-angle hold adds or takes away.</summary>
        private const float ClimbHoldLimit = 2f;

        /// <summary>How fast a centred stick brings the plane back to the held bank, in 1/s.</summary>
        private const float BankHoldGain = 2f;

        /// <summary>Sine of the climb angle above which the bank is not held: going nearly straight up or down, bank means little.</summary>
        private const float BankHoldMaxClimbSine = 0.94f;

        /// <summary>Air density at an altitude, in kg/m³ (exponential atmosphere).</summary>
        public static float AirDensity(float altitude)
        {
            return SeaLevelDensity * Mathf.Exp(-Mathf.Max(0f, altitude) / ScaleHeight);
        }

        /// <summary>
        /// Lift coefficient at an angle of attack in radians: grows in a straight line up to the stall angle,
        /// then falls towards a flat plate's. Odd in the angle, so pushing gives negative lift.
        /// </summary>
        public static float LiftCoefficient(Airframe airframe, float alpha)
        {
            float size = Mathf.Abs(alpha);
            float stall = airframe.StallAngle * Mathf.Deg2Rad;
            float lift = airframe.LiftSlope * Mathf.Min(size, stall);
            if (size > stall)
            {
                float plate = FlatPlateLift * Mathf.Sin(2f * size);
                lift = Mathf.Lerp(lift, plate, Mathf.SmoothStep(0f, 1f, (size - stall) / StallBreakWidth));
            }

            return Mathf.Sign(alpha) * lift;
        }

        /// <summary>
        /// Drag coefficient: the zero-lift drag, the induced drag k·CL², the wave drag near the speed of sound,
        /// the drag of a stalled wing (which tends to a flat plate's) and the drag of flying sideways.
        /// </summary>
        public static float DragCoefficient(Airframe airframe, float lift, float alpha, float sideslip, float mach)
        {
            float wave = airframe.WaveDrag * Mathf.SmoothStep(0f, 1f, (mach - airframe.DragRiseMach) / DragRiseWidth);
            float drag = airframe.ZeroLiftDrag + wave + airframe.InducedDrag * lift * lift + SideslipDrag * sideslip * sideslip;

            float sinAlpha = Mathf.Sin(Mathf.Min(Mathf.Abs(alpha), Mathf.PI * 0.5f));
            float sinStall = Mathf.Sin(airframe.StallAngle * Mathf.Deg2Rad);
            if (sinAlpha > sinStall)
            {
                drag += FlatPlateDrag * (sinAlpha * sinAlpha - sinStall * sinStall);
            }

            return drag;
        }

        /// <summary>Angle of attack (radians) that gives a lift coefficient, on the straight part of the lift curve.</summary>
        public static float AlphaForLift(Airframe airframe, float lift)
        {
            return lift / airframe.LiftSlope;
        }

        /// <summary>
        /// Slowest speed (m/s) at which the wing holds the plane up in level flight at sea level, flying at the
        /// angle-of-attack limit. Below it the plane sinks however hard the pilot pulls.
        /// </summary>
        public static float StallSpeed(Airframe airframe, float mass, float gravity)
        {
            float maxLift = LiftCoefficient(airframe, Mathf.Min(airframe.AlphaLimit, airframe.StallAngle) * Mathf.Deg2Rad);
            return Mathf.Sqrt(2f * mass * gravity / (SeaLevelDensity * airframe.WingArea * maxLift));
        }

        /// <summary>
        /// g the flight computer holds with the stick centred: what keeps the flight path from bending, 1/cos(bank)
        /// in a banked turn (so 2 g at 60°), less going up or down (cos of the climb angle). Past 70° of bank it eases
        /// off to nothing at 90°, so a centred stick never pulls hard on its own, and holds -1 g flying upside down.
        /// </summary>
        public static float HoldLoadFactor(float bankCosine, float climbCosine)
        {
            return climbCosine * BankCompensation(bankCosine);
        }

        /// <summary>1/cos(bank) up to 70° of bank (or from 110° upside down), then down in a straight line to 0 at 90°.</summary>
        private static float BankCompensation(float bankCosine)
        {
            float full = Mathf.Cos(FullBankCompensation);
            return Mathf.Abs(bankCosine) >= full ? 1f / bankCosine : bankCosine / (full * full);
        }

        /// <summary>
        /// The load factor in g along the plane's up axis, from the change in velocity over
        /// <paramref name="deltaTime"/>: what the pilot feels pressing them into the seat. 1 g in level
        /// flight, 0 in free fall. The wing vapour and the AI pilots both read it.
        /// </summary>
        public static float LoadFactor(Vector3 velocityChange, float deltaTime, Vector3 up, Vector3 gravity)
        {
            if (deltaTime <= 0f)
            {
                return 1f;
            }

            Vector3 acceleration = velocityChange / deltaTime;

            // The wings carry everything but gravity: acceleration minus gravity, along the plane's up.
            return Vector3.Dot(acceleration - gravity, up) / gravity.magnitude;
        }

        /// <summary>
        /// One physics step of the plane: the forces on it and the rotation the flight computer gives it.
        /// <paramref name="mass"/> in kg, <paramref name="maxThrust"/> in newtons at sea level, <paramref name="deltaTime"/> in seconds.
        /// </summary>
        public static AirframeResponse Step(Airframe airframe, float mass, float maxThrust, in AirframeState state, PlaneInput input, float deltaTime)
        {
            AirframeResponse response = new AirframeResponse();

            response.EnginePower = Mathf.Lerp(state.EnginePower, input.Throttle, 1f - Mathf.Exp(-deltaTime / airframe.SpoolTime));
            response.AirBrake = Mathf.MoveTowards(state.AirBrake, input.AirBrake, deltaTime / airframe.AirBrakeTime);
            float density = AirDensity(state.Altitude);
            Vector3 force = Vector3.forward * (response.EnginePower * maxThrust * density / SeaLevelDensity);

            Vector3 velocity = state.LocalVelocity;
            float speed = velocity.magnitude;
            response.HeldClimb = state.HeldClimb;
            response.HeldBank = state.HeldBank;
            if (speed < MinimumAirspeed)
            {
                response.LocalForce = force;
                response.LocalAngularVelocity = state.LocalAngularVelocity;
                response.CommandedLoadFactor = 1f;
                return response;
            }

            Vector3 airflow = velocity / speed;
            float alpha = Mathf.Atan2(-velocity.y, velocity.z);
            float sideslip = Mathf.Atan2(velocity.x, velocity.z);
            float pressureArea = 0.5f * density * speed * speed * airframe.WingArea;

            float lift = LiftCoefficient(airframe, alpha);
            float drag = DragCoefficient(airframe, lift, alpha, sideslip, speed / SpeedOfSound) + airframe.AirBrakeDrag * response.AirBrake;
            Vector3 liftDirection = Vector3.ProjectOnPlane(Vector3.up, airflow).normalized;
            Vector3 sideDirection = Vector3.ProjectOnPlane(Vector3.right, airflow).normalized;
            force += pressureArea * (lift * liftDirection - drag * airflow - airframe.SideForceSlope * sideslip * sideDirection);

            response.LocalForce = force;
            response.AngleOfAttack = alpha;
            if (state.Grounded)
            {
                response.LocalAngularVelocity = GroundRotation(airframe, state, input, speed, deltaTime);
                response.PivotVelocity = PivotVelocity(response.LocalAngularVelocity, state.GroundPivot, velocity, state.LocalGravity);
            }
            else
            {
                response.LocalAngularVelocity = FlyByWire(airframe, mass, state, input, force, pressureArea, alpha, sideslip, deltaTime, ref response);
            }

            return response;
        }

        /// <summary>
        /// The upward velocity to add to the centre of mass so that <paramref name="pivot"/> (from the centre of mass, in
        /// the plane's axes) does not sink while the plane turns at <paramref name="angularVelocity"/> and moves at
        /// <paramref name="velocity"/>. Turning about the centre of mass, lifting the nose would push the tail down into the
        /// runway, and the physics engine would cancel the rotation at every step; turning about the pivot raises the
        /// centre of mass a little instead, as a real plane does on its main wheels.
        ///
        /// It only makes up what is missing, so it does not build up from step to step, and never more than the sinking
        /// the rotation itself causes: a plane coming down onto the runway still lands.
        /// </summary>
        public static Vector3 PivotVelocity(Vector3 angularVelocity, Vector3 pivot, Vector3 velocity, Vector3 gravity)
        {
            float gravityMagnitude = gravity.magnitude;
            if (gravityMagnitude <= 0f)
            {
                return Vector3.zero;
            }

            Vector3 up = -gravity / gravityMagnitude;
            float rotationSinking = -Vector3.Dot(Vector3.Cross(angularVelocity, pivot), up);
            if (rotationSinking <= 0f)
            {
                return Vector3.zero;
            }

            float pivotSinking = rotationSinking - Vector3.Dot(velocity, up);
            return Mathf.Clamp(pivotSinking, 0f, rotationSinking) * up;
        }

        /// <summary>
        /// On the runway the stick moves the plane directly, gently: the nose lifts for take-off and the rudder steers.
        /// The pitch rate is set straight away, not smoothed: the runway pushes back on the tail at every step, and a rate
        /// that had to build up from what was left after that push would barely lift the nose.
        /// </summary>
        private static Vector3 GroundRotation(Airframe airframe, in AirframeState state, PlaneInput input, float speed, float deltaTime)
        {
            float authority = Mathf.Clamp01(speed / airframe.ControlSpeed);
            float rollAuthority = Mathf.Clamp01(speed / airframe.FullRollSpeed);
            Vector3 wanted = new Vector3(
                -input.Pitch * airframe.GroundPitchRate * authority,
                input.Yaw * airframe.GroundYawRate * authority,
                -input.Roll * airframe.MaxRollRate * rollAuthority) * Mathf.Deg2Rad;

            Vector3 rotation = Respond(airframe, state.LocalAngularVelocity, wanted, deltaTime);
            rotation.x = wanted.x;
            return rotation;
        }

        /// <summary>
        /// The flight computer. The plane's nose follows its flight path (so the angle of attack holds) and on top of that:
        /// the pitch moves the angle of attack towards the one that gives the g the stick asks for, the yaw turns the
        /// nose into the airflow (or holds a sideslip with the rudder), and the roll turns the plane about its
        /// direction of travel, so rolling never swaps angle of attack for sideslip. With the stick centred it keeps
        /// the climb angle and the bank the plane had when the stick was let go.
        /// </summary>
        private static Vector3 FlyByWire(Airframe airframe, float mass, in AirframeState state, PlaneInput input, Vector3 force,
            float pressureArea, float alpha, float sideslip, float deltaTime, ref AirframeResponse response)
        {
            Vector3 velocity = state.LocalVelocity;
            float speed = velocity.magnitude;
            Vector3 airflow = velocity / speed;
            float gravity = state.LocalGravity.magnitude;
            Vector3 up = gravity > 0f ? -state.LocalGravity / gravity : Vector3.up;

            // Bank and climb angles, from where "up" is in the plane's axes.
            float level = Mathf.Sqrt(up.x * up.x + up.y * up.y);
            float bank = Mathf.Atan2(-up.x, up.y);
            float bankCosine = level > 0.01f ? up.y / level : 1f;
            float climbSine = Mathf.Clamp(Vector3.Dot(airflow, up), -1f, 1f);
            float climb = Mathf.Asin(climbSine);

            // What to hold: the angles of the moment the stick is let go.
            bool pitchCentred = Mathf.Abs(input.Pitch) < StickCentre;
            bool rollCentred = Mathf.Abs(input.Roll) < StickCentre;
            bool bankMeaningful = Mathf.Abs(climbSine) < BankHoldMaxClimbSine;
            response.HeldClimb = state.Flying && pitchCentred ? state.HeldClimb : climb;
            response.HeldBank = state.Flying && rollCentred && bankMeaningful ? state.HeldBank : bank;

            // g asked for: the stick moves it from the hold value towards the limits.
            float hold = HoldLoadFactor(bankCosine, Mathf.Cos(climb));
            if (pitchCentred)
            {
                float climbError = response.HeldClimb - climb;
                hold += Mathf.Clamp(ClimbHoldGain * climbError * speed / gravity, -ClimbHoldLimit, ClimbHoldLimit) * BankCompensation(bankCosine);
            }

            float stick = input.Pitch;
            float loadFactor = stick >= 0f
                ? Mathf.Lerp(hold, airframe.MaxLoadFactor, stick)
                : Mathf.Lerp(hold, airframe.MinLoadFactor, -stick);
            loadFactor = Mathf.Clamp(loadFactor, airframe.MinLoadFactor, airframe.MaxLoadFactor);
            response.CommandedLoadFactor = loadFactor;

            // Angle of attack that gives that lift, inside the limits.
            float alphaLimit = airframe.AlphaLimit * Mathf.Deg2Rad;
            float wantedLift = loadFactor * mass * gravity / pressureArea;
            float wantedAlpha = Mathf.Clamp(AlphaForLift(airframe, wantedLift), -alphaLimit, alphaLimit);

            // A hold the wing cannot give (a climb too steep for the speed left) turns into a recovery: the flight
            // computer aims for level flight instead, so a plane let go at the top of a zoom drops its nose, gathers
            // speed and levels off rather than hanging at the angle-of-attack limit or diving into the ground.
            if (pitchCentred && Mathf.Abs(AlphaForLift(airframe, wantedLift)) >= alphaLimit)
            {
                response.HeldClimb = 0f;
            }

            // How fast the flight path itself is turning (ω = v × a / v²), so the nose can follow it.
            Vector3 acceleration = force / mass + state.LocalGravity;
            Vector3 pathRotation = Vector3.Cross(velocity, acceleration) / (speed * speed);

            float maxPitchRate = airframe.MaxPitchRate * Mathf.Deg2Rad;
            float noseUpRate = Mathf.Clamp(airframe.AlphaResponse * (wantedAlpha - alpha), -maxPitchRate, maxPitchRate);
            float wantedSideslip = -input.Yaw * airframe.RudderSideslip * Mathf.Deg2Rad;
            float noseRightRate = airframe.SideslipResponse * (sideslip - wantedSideslip);

            // Pitch and yaw act across the airflow; the roll acts along it. Each part is smoothed on its own and kept
            // from step to step, so the roll always turns the plane about where it is going now: worked out again from
            // the spin, a fast roll about the airflow of the step before would leak into pitch and yaw.
            Vector3 across = pathRotation + new Vector3(-noseUpRate, noseRightRate, 0f);
            across -= Vector3.Dot(across, airflow) * airflow;

            float rollAuthority = Mathf.Clamp01(speed / airframe.FullRollSpeed);
            float rollRate = rollCentred && bankMeaningful
                ? BankHoldGain * Mathf.DeltaAngle(bank * Mathf.Rad2Deg, response.HeldBank * Mathf.Rad2Deg) * Mathf.Deg2Rad
                : input.Roll * airframe.MaxRollRate * Mathf.Deg2Rad;
            rollRate = Mathf.Clamp(rollRate, -airframe.MaxRollRate * Mathf.Deg2Rad, airframe.MaxRollRate * Mathf.Deg2Rad) * rollAuthority;

            float currentRoll = state.RollRate;
            Vector3 currentAcross = state.CrossRotation;
            if (!state.Flying)
            {
                currentRoll = -Vector3.Dot(state.LocalAngularVelocity, airflow);
                currentAcross = state.LocalAngularVelocity + currentRoll * airflow;
            }

            currentAcross -= Vector3.Dot(currentAcross, airflow) * airflow;

            // The tail only steers with air over it: slower than the control speed it moves the plane less and
            // the plane keeps more of the spin it had.
            float authority = Mathf.Clamp01(speed / airframe.ControlSpeed);
            across = Respond(airframe, currentAcross, Vector3.Lerp(currentAcross, across, authority), deltaTime);
            float roll = Respond(airframe, currentRoll, Mathf.Lerp(currentRoll, rollRate, authority), deltaTime);

            response.RollRate = roll;
            response.CrossRotation = across;
            return across - roll * airflow;
        }

        /// <summary>The airframe takes a moment to reach a new rotation: it closes the gap with the response time.</summary>
        private static Vector3 Respond(Airframe airframe, Vector3 current, Vector3 wanted, float deltaTime)
        {
            return Vector3.Lerp(current, wanted, 1f - Mathf.Exp(-deltaTime / airframe.ResponseTime));
        }

        /// <summary>The same for one rotation rate.</summary>
        private static float Respond(Airframe airframe, float current, float wanted, float deltaTime)
        {
            return Mathf.Lerp(current, wanted, 1f - Mathf.Exp(-deltaTime / airframe.ResponseTime));
        }
    }
}
