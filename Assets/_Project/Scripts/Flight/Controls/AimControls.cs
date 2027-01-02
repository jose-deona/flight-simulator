using FlightSimulator.Combat;
using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Easy controls: the player points and the plane flies there. The aim is a direction in the world, moved
    /// by the mouse or set by the stick, which goes back to level flight when let go. The rest is on its own:
    /// the bank and the g (<see cref="AimSteering"/>), staying clear of the ground and the buildings
    /// (<see cref="SafeCourse"/>), the speed, a little help to hit a target close to the aim, and the flares
    /// when a missile gets near. With a <see cref="Runway"/> to land on, it also comes down to it, touches down and
    /// brakes, when the player flies towards it and lets go.
    ///
    /// It writes the same <see cref="PlaneInput"/> as every other pilot, so the plane flies under the same physics.
    /// </summary>
    public sealed class AimControls : IControlScheme
    {
        /// <summary>Stick travel from the centre that counts as let go.</summary>
        private const float StickCentre = 0.05f;

        /// <summary>How far, in degrees, the stick points above or below where the plane is going, so it can turn and climb at once.</summary>
        private const float StickClimbStep = 14f;

        /// <summary>With the stick let go, the heading to keep is the one it has once the bank is under this, in degrees.</summary>
        private const float LevelBank = 10f;

        /// <summary>How fast it changes between flying the path and the nose to the aim, in 1/s.</summary>
        private const float NoseRate = 4f;

        /// <summary>How fast the help carries the aim of the mouse along with the target, in 1/s.</summary>
        private const float CarryRate = 4f;

        /// <summary>Throttle for each m/s under the speed to hold, over the throttle that more or less holds it.</summary>
        private const float ThrottleGain = 0.05f;
        private const float HoldThrottle = 0.35f;

        /// <summary>How far over the slow speed the air brake is closed again, and how fast it opens past that, for each m/s.</summary>
        private const float BrakeMargin = 5f;
        private const float BrakeGain = 0.1f;

        /// <summary>Trigger travel that counts as pressed.</summary>
        private const float SpeedButton = 0.2f;

        /// <summary>Seconds between two salvoes of flares, and how long the button is held for each.</summary>
        private const float FlareInterval = 1.6f;
        private const float FlarePress = 0.2f;

        /// <summary>Landing on its own: how close to the heading of the runway the player has to point, in degrees.</summary>
        private const float LandingAimAngle = 35f;

        /// <summary>Mouse movement in a frame, in pixels, that takes the plane back from the landing, and for how many seconds.</summary>
        private const float TakeOverPixels = 15f;
        private const float TakeOverTime = 3f;

        /// <summary>Height of the wheels, in metres, at which it takes the power off.</summary>
        private const float CutHeight = 5f;

        /// <summary>Steering along the middle of the runway: share of the rudder for each metre and each degree off it.</summary>
        private const float SteerPerMetre = 0.04f;
        private const float SteerPerDegree = 0.06f;
        private const float StoppedSpeed = 0.5f;

        private readonly PlaneController plane;
        private readonly Rigidbody body;
        private readonly FlightActions actions;
        private readonly AimSettings settings;
        private readonly DirectControls onTheGround;
        private readonly SafeCourse course;
        private readonly TargetLock targetLock;
        private readonly MachineGun gun;
        private readonly ThreatWarning threats;

        private bool started;
        private bool stickInUse;
        private bool levelling;
        private bool mouseInUse;
        private Vector2 stick;
        private float noseShare;
        private LandingApproach landing;
        private float nextFlares;
        private float takenOverUntil;

        /// <summary>Where the player points, as a direction in the world. It means something while <see cref="IsPointing"/>.</summary>
        public Vector3 Aim { get; private set; }

        /// <summary>Where to land on its own, or null.</summary>
        public City.Runway Runway { get; set; }

        /// <summary>True from the way down to the runway until the plane stops, while the player does not take over.</summary>
        public bool IsLanding { get; private set; }

        /// <summary>True while the plane flies after the aim: not on the runway, nor crashed.</summary>
        public bool IsPointing => started && plane.enabled;

        /// <param name="onTheGround">The controls until the plane takes off.</param>
        public AimControls(PlaneController plane, FlightActions actions, AimSettings settings, DirectControls onTheGround)
        {
            this.plane = plane;
            this.actions = actions;
            this.settings = settings;
            this.onTheGround = onTheGround;
            course = new SafeCourse(settings);
            body = plane.GetComponent<Rigidbody>();
            targetLock = plane.GetComponent<TargetLock>();
            gun = plane.GetComponent<MachineGun>();
            threats = plane.GetComponent<ThreatWarning>();
        }

        public void Reset()
        {
            IsLanding = false;
            LetGo();
        }

        private void LetGo()
        {
            started = false;
            stickInUse = false;
            levelling = false;
            mouseInUse = false;
            stick = Vector2.zero;
            noseShare = 0f;
            course.Reset();
        }

        public void Fly(PlaneInput input, float deltaTime)
        {
            if (!plane.enabled || plane.IsGrounded)
            {
                LetGo();
                IsLanding &= plane.enabled;
                onTheGround.Fly(input, deltaTime);

                // Up is up here too, so that the same key that climbs takes off.
                input.Pitch = Up;
                if (IsLanding)
                {
                    RollOut(input);
                }

                return;
            }

            // The countdown of an online game: the mouse does not pile up turns for the start.
            if (deltaTime <= 0f)
            {
                return;
            }

            Vector3 velocity = body.linearVelocity;
            Vector3 nose = plane.transform.forward;
            Vector3 path = velocity.sqrMagnitude > 1f ? velocity.normalized : nose;
            if (!started)
            {
                started = true;
                Aim = LevelFlight(path);
            }
            else
            {
                Point(nose, path, deltaTime);
            }

            if (ShouldLand(velocity))
            {
                Land(input, velocity, path);
                return;
            }

            Vector3 wanted = Aim;
            bool helped = HelpAim(velocity, ref wanted, deltaTime);
            input.FireGun = actions.FireGun;
            input.FireMissile = actions.FireMissile;
            input.DropFlares = actions.DropFlares || WantsFlares();
            input.Yaw = actions.Yaw;
            input.Throttle = HoldThrottle + (WantedSpeed() - plane.ForwardSpeed) * ThrottleGain;
            input.AirBrake = IsSlower ? (plane.ForwardSpeed - settings.SlowSpeed - BrakeMargin) * BrakeGain : 0f;

            // The path goes to the aim, so pointing at the horizon is level flight. To shoot it has to be the
            // nose, where the gun is, which flies a few degrees above the path.
            noseShare = Mathf.MoveTowards(noseShare, helped || input.FireGun ? 1f : 0f, NoseRate * deltaTime);
            Vector3 pointing = Vector3.Slerp(path, nose, noseShare);

            float gravity = Physics.gravity.magnitude;
            wanted = course.Find(plane.transform.position, velocity, wanted, plane.StallSpeed, gravity);
            if (course.IsDetouring)
            {
                pointing = path;
            }

            Vector2 steer = AimSteering.Stick(plane.Stats.Airframe, settings, plane.transform.rotation, velocity, pointing, wanted, gravity);
            input.Roll = steer.x;
            input.Pitch = steer.y;
        }

        /// <summary>Moves the aim with the mouse or the stick.</summary>
        private void Point(Vector3 nose, Vector3 path, float deltaTime)
        {
            var pushed = new Vector2(actions.Roll, Up);
            stick = Vector2.MoveTowards(stick, pushed, settings.StickRate * deltaTime);
            if (pushed.magnitude > StickCentre)
            {
                stickInUse = true;
                mouseInUse = false;
                float climb = AimSteering.Climb(path);
                float wantedClimb = Mathf.Clamp(stick.y * settings.StickClimbAngle, climb - StickClimbStep, climb + StickClimbStep);
                Aim = AimSteering.Direction(AimSteering.Heading(path) + stick.x * settings.StickTurnAngle, wantedClimb);
                return;
            }

            if (stickInUse)
            {
                stickInUse = false;
                levelling = true;
            }

            // It comes out of the turn onto the heading it gets to, not back to the one it had.
            if (levelling)
            {
                Aim = LevelFlight(path);
                levelling = Mathf.Abs(plane.Roll) > LevelBank;
            }

            Vector2 moved = actions.Point * (settings.MouseSensitivity * Mathf.Deg2Rad);
            Camera view = Camera.main;
            if (moved == Vector2.zero || view == null)
            {
                return;
            }

            mouseInUse = true;
            levelling = false;

            // Along the screen, whatever way up the camera is.
            Aim = (Aim + view.transform.right * moved.x + view.transform.up * moved.y).normalized;
            Aim = AimSteering.LimitClimb(Aim, -settings.MaxClimbAngle, settings.MaxClimbAngle);
            Aim = Vector3.RotateTowards(nose, Aim, settings.MaxAimAngle * Mathf.Deg2Rad, 0f);
        }

        /// <summary>
        /// With a target near the aim, moves <paramref name="wanted"/> most of the way to where the gun has to
        /// point to hit it, less the further the aim is, so that pointing somewhere else always wins.
        /// </summary>
        private bool HelpAim(Vector3 velocity, ref Vector3 wanted, float deltaTime)
        {
            Health target = targetLock != null ? targetLock.Candidate : null;
            if (target == null || gun == null || gun.Stats == null)
            {
                return false;
            }

            Vector3 toTarget = target.transform.position - plane.transform.position;
            if (toTarget.magnitude > settings.HelpRange)
            {
                return false;
            }

            Vector3 targetVelocity = target.TryGetComponent(out Rigidbody targetBody) ? targetBody.linearVelocity : Vector3.zero;
            Vector3 shot = AimSteering.LeadDirection(toTarget, targetVelocity - velocity, gun.Stats.BulletSpeed);
            float angle = Vector3.Angle(Aim, shot);
            if (angle >= settings.HelpAngle)
            {
                return false;
            }

            // In full over the first half of the angle, then less and less.
            float share = settings.HelpStrength * Mathf.Clamp01(2f - 2f * angle / settings.HelpAngle);
            wanted = Vector3.Slerp(Aim, shot, share);

            // The target flies on while the mouse is still: the aim goes along with it.
            if (mouseInUse)
            {
                Aim = Vector3.Slerp(Aim, wanted, 1f - Mathf.Exp(-CarryRate * deltaTime));
            }

            return true;
        }

        /// <summary>
        /// On the way down to the runway, when the player points more or less along it and is not moving the stick or
        /// the mouse, nor asking for more speed. Once it starts it goes on until the plane stops.
        /// </summary>
        private bool ShouldLand(Vector3 velocity)
        {
            if (Runway == null)
            {
                return false;
            }

            bool isFlying = stickInUse || actions.Throttle > SpeedButton || actions.Point.magnitude > TakeOverPixels;
            if (isFlying)
            {
                takenOverUntil = Time.time + TakeOverTime;
                IsLanding = false;
            }

            if (IsLanding || Time.time < takenOverUntil)
            {
                return IsLanding;
            }

            LandingApproach approach = Runway.ApproachFrom(plane.transform.position);
            IsLanding = approach.IsComingIn(plane.transform.position, velocity)
                && Vector3.Angle(Vector3.ProjectOnPlane(Aim, Vector3.up), approach.Forward) < LandingAimAngle;
            landing = approach;
            return IsLanding;
        }

        /// <summary>Flies the way down, levels off and touches the ground. The aim goes along, to show where it is going.</summary>
        private void Land(PlaneInput input, Vector3 velocity, Vector3 path)
        {
            Vector3 wheels = plane.transform.position + Vector3.down * LandingGear.Height;
            Aim = landing.Guide(wheels, velocity.magnitude);

            bool isTouchingDown = wheels.y - landing.Touchdown.y < CutHeight;
            input.ReleaseControls();
            input.Throttle = isTouchingDown ? 0f : HoldThrottle + (LandingApproach.Speed - plane.ForwardSpeed) * ThrottleGain;
            input.AirBrake = isTouchingDown ? 0f : (plane.ForwardSpeed - LandingApproach.Speed - BrakeMargin) * BrakeGain;

            Vector2 steer = AimSteering.Stick(plane.Stats.Airframe, settings, plane.transform.rotation, velocity, path, Aim, Physics.gravity.magnitude);
            input.Roll = steer.x;
            input.Pitch = steer.y;
        }

        /// <summary>After the touchdown: brakes and keeps to the middle of the runway until the plane stops or the player gives it power.</summary>
        private void RollOut(PlaneInput input)
        {
            if (actions.Throttle > SpeedButton || plane.ForwardSpeed < StoppedSpeed)
            {
                IsLanding = false;
                return;
            }

            float off = Mathf.DeltaAngle(AimSteering.Heading(landing.Forward), plane.Heading);
            input.ReleaseControls();
            input.Throttle = 0f;
            input.AirBrake = 1f;
            input.Yaw = -landing.OffsetOf(plane.transform.position) * SteerPerMetre - off * SteerPerDegree;
        }

        /// <summary>Up is up. Turning Invert pitch on gives the stick of a plane, where back is up.</summary>
        private float Up => GameSettings.InvertPitch ? actions.Pitch : -actions.Pitch;

        private bool IsSlower => actions.Throttle < -SpeedButton;

        private float WantedSpeed()
        {
            return actions.Throttle > SpeedButton ? settings.FastSpeed : IsSlower ? settings.SlowSpeed : settings.CruiseSpeed;
        }

        /// <summary>Presses the flares button for a moment while a missile is close, and again if it is still coming.</summary>
        private bool WantsFlares()
        {
            if (threats != null && threats.ClosestMissileDistance < settings.FlareDistance && Time.time >= nextFlares)
            {
                nextFlares = Time.time + FlareInterval;
            }

            return Time.time < nextFlares - FlareInterval + FlarePress;
        }

        private static Vector3 LevelFlight(Vector3 path)
        {
            return AimSteering.Direction(AimSteering.Heading(path), 0f);
        }
    }
}
