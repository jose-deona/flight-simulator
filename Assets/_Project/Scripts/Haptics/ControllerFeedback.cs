using FlightSimulator.Combat;
using FlightSimulator.Flight;
using FlightSimulator.Game;
using FlightSimulator.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR || UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_WSA
using UnityEngine.InputSystem.DualShock;
#endif

namespace FlightSimulator.Haptics
{
    /// <summary>
    /// Lets the player feel the plane through the controller.
    ///
    /// Rumble, on any gamepad with motors: an engine hum that follows the throttle, the wheels on
    /// the runway, buffeting as the plane slows towards the stall and a hard shake once stalled,
    /// a kick for every cannon round, missile and flare, hits scaled by the damage, the crash,
    /// explosions nearby (felt when their sound arrives) and a heartbeat while a missile chases the
    /// player, faster as it closes in.
    ///
    /// Lightbar, on a DualSense or a DualShock 4: the plane's health from green to red, a white flash
    /// on every hit, amber while an enemy locks on, red in time with the heartbeat while a missile is
    /// coming, and a blink while the plane cannot be hurt after a respawn.
    ///
    /// On a DualSense also the adaptive triggers (R2 grows harder towards full throttle and L2
    /// towards idle, like the stops of a throttle lever, and both shake in a stall) and the player
    /// LEDs, which show the lives left.
    ///
    /// Everything stops while time is frozen (pause and end screen) and goes back to normal when the
    /// component is disabled or destroyed, so the controller is never left shaking in the menu.
    /// Only the player's plane needs this component.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class ControllerFeedback : MonoBehaviour
    {
        private const float SpeedOfSound = 343f;
        private const float HitFlashTime = 0.12f;
        private const float KeepAliveInterval = 0.5f;

        /// <summary>Player LEDs lit for 0 to 5 lives, filled from the centre out like on the console.</summary>
        private static readonly int[] LivesLeds = { 0x00, 0x04, 0x0A, 0x15, 0x1B, 0x1F };
        private const int PlayerOneLeds = 0x04;

        [Header("General")]
        [Tooltip("Strength of all the rumble. 0 turns it off.")]
        [SerializeField, Range(0f, 1f)] private float rumbleStrength = 1f;

        [Tooltip("Use the DualSense's adaptive triggers.")]
        [SerializeField] private bool adaptiveTriggers = true;

        [Tooltip("Show the plane's state on the lightbar.")]
        [SerializeField] private bool lightBar = true;

        [Tooltip("Lives shown on the DualSense's player LEDs. Found in the scene when left empty; without it the LEDs show player 1.")]
        [SerializeField] private PlayerLives lives;

        [Tooltip("Shortest time (s) between two messages to the controller.")]
        [SerializeField, Min(0f)] private float sendInterval = 0.025f;

        [Header("Flight")]
        [Tooltip("Heavy motor at full throttle.")]
        [SerializeField, Range(0f, 1f)] private float engineHum = 0.06f;

        [Tooltip("Heavy motor when rolling fast on the runway.")]
        [SerializeField, Range(0f, 1f)] private float runwayRumble = 0.18f;

        [Tooltip("Speed, as a multiple of the stall speed, below which the plane starts to buffet.")]
        [SerializeField, Min(1f)] private float buffetSpeedRatio = 1.3f;

        [SerializeField, Range(0f, 1f)] private float buffetStrength = 0.35f;
        [SerializeField, Range(0f, 1f)] private float stallShake = 0.6f;

        [Header("Combat")]
        [SerializeField, Range(0f, 1f)] private float gunKick = 0.4f;
        [SerializeField, Range(0f, 1f)] private float missileKick = 0.7f;
        [SerializeField, Range(0f, 1f)] private float flareKick = 0.25f;
        [SerializeField, Range(0f, 1f)] private float hitKick = 0.8f;
        [SerializeField, Range(0f, 1f)] private float crashKick = 1f;

        [Tooltip("Explosions closer than this (m) are felt, more the closer and bigger they are.")]
        [SerializeField, Min(1f)] private float explosionRange = 500f;

        [Tooltip("Distance (m) at which a missile chasing the player starts to be felt as a heartbeat.")]
        [SerializeField, Min(1f)] private float missileWarningRange = 1500f;

        [Header("Lightbar")]
        [SerializeField] private Color healthyColor = new Color(0f, 1f, 0.35f);
        [SerializeField] private Color damagedColor = new Color(1f, 0.55f, 0f);
        [SerializeField] private Color criticalColor = new Color(1f, 0f, 0f);
        [SerializeField] private Color hitColor = Color.white;
        [SerializeField] private Color lockColor = new Color(1f, 0.6f, 0f);
        [SerializeField] private Color missileColor = new Color(1f, 0f, 0f);
        [SerializeField] private Color crashedColor = new Color(0.3f, 0f, 0f);

        [Tooltip("Colour left on the controller when the plane goes away, for the menus.")]
        [SerializeField] private Color idleColor = new Color(0f, 0.3f, 1f);

        private readonly Rumble rumble = new Rumble();

        private PlaneController plane;
        private PlaneCrash crash;
        private Health health;
        private ThreatWarning threat;
        private MachineGun gun;
        private MissileLauncher launcher;
        private FlareDispenser flares;

        private Gamepad gamepad;
        private DualSenseOutput dualSense;

        private float buffet;
        private float heartbeat;
        private float lastHitTime = float.NegativeInfinity;

        private bool hasSent;
        private float lastSendTime = float.NegativeInfinity;
        private byte sentLow;
        private byte sentHigh;
        private Color32 sentColor;
        private TriggerEffect sentRight;
        private TriggerEffect sentLeft;
        private int sentLeds;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            crash = GetComponent<PlaneCrash>();
            health = GetComponent<Health>();
            threat = GetComponent<ThreatWarning>();
            gun = GetComponent<MachineGun>();
            launcher = GetComponent<MissileLauncher>();
            flares = GetComponent<FlareDispenser>();

            if (lives == null)
            {
                lives = FindAnyObjectByType<PlayerLives>();
            }
        }

        private void OnEnable()
        {
            if (gun != null)
            {
                gun.Fired += OnGunFired;
            }

            if (launcher != null)
            {
                launcher.Fired += OnMissileFired;
            }

            if (flares != null)
            {
                flares.Dropped += OnFlaresDropped;
            }

            if (health != null)
            {
                health.Damaged += OnDamaged;
            }

            if (crash != null)
            {
                crash.Crashed += OnCrashed;
            }

            ExplosionEffect.Spawned += OnExplosion;
        }

        private void OnDisable()
        {
            if (gun != null)
            {
                gun.Fired -= OnGunFired;
            }

            if (launcher != null)
            {
                launcher.Fired -= OnMissileFired;
            }

            if (flares != null)
            {
                flares.Dropped -= OnFlaresDropped;
            }

            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }

            if (crash != null)
            {
                crash.Crashed -= OnCrashed;
            }

            ExplosionEffect.Spawned -= OnExplosion;

            Release();
            rumble.Clear();
        }

        private void Update()
        {
            // The controller the player touched last; a new one takes over and the old one is let go.
            Gamepad current = Gamepad.current;
            if (current != gamepad)
            {
                Release();
                gamepad = current;
                dualSense = DualSenseOutput.For(current);
            }

            if (gamepad == null)
            {
                return;
            }

            bool frozen = Time.timeScale <= 0f;
            bool down = !plane.enabled || (crash != null && crash.HasCrashed);
            float now = Time.time;

            // Vibration off in the Options: no rumble and no trigger effects, but the lightbar and LEDs stay.
            bool vibration = GameSettings.Vibration;
            float low = 0f;
            float high = 0f;
            if (!frozen && vibration)
            {
                UpdateFlight(now, down);
                UpdateHeartbeat(now, down);
                rumble.Step(now);
                low = rumble.Low * rumbleStrength;
                high = rumble.High * rumbleStrength;
            }

            Color color = lightBar ? LightbarColor(now, frozen, down) : idleColor;
            TriggerEffect right = TriggerEffect.Off;
            TriggerEffect left = TriggerEffect.Off;
            if (adaptiveTriggers && vibration && !frozen && !down)
            {
                Triggers(out right, out left);
            }

            int leds = lives != null ? LivesLeds[Mathf.Clamp(lives.Lives, 0, LivesLeds.Length - 1)] : PlayerOneLeds;
            Send(low, high, color, right, left, leds);
        }

        /// <summary>Steady rumble from the engine, the runway and the airflow.</summary>
        private void UpdateFlight(float now, bool down)
        {
            buffet = 0f;
            if (down)
            {
                rumble.SetSteady(0f, 0f);
                return;
            }

            float speed = plane.ForwardSpeed;
            float stallSpeed = plane.StallSpeed;
            float low = engineHum * plane.Input.Throttle;
            float high = 0f;

            if (plane.IsGrounded)
            {
                // The wheels: a rumble that grows with the speed and wanders like the joints of the runway.
                float rolling = Mathf.InverseLerp(0f, stallSpeed, Mathf.Abs(speed));
                low += runwayRumble * rolling * (0.6f + 0.4f * Mathf.PerlinNoise(now * 11f, 0.2f));
            }
            else if (plane.IsStalled)
            {
                float shake = stallShake * (0.6f + 0.4f * Mathf.PerlinNoise(now * 9f, 0.3f));
                low += shake;
                high += shake * 0.5f;
                buffet = 1f;
            }
            else
            {
                // The airflow starts to break away from the wings before the stall itself.
                buffet = Mathf.InverseLerp(stallSpeed * buffetSpeedRatio, stallSpeed, speed);
                high += buffet * buffetStrength * Mathf.PerlinNoise(now * 14f, 0.7f);
            }

            rumble.SetSteady(low, high);
        }

        /// <summary>A beat for each missile chasing the plane, faster and stronger as it closes in.</summary>
        private void UpdateHeartbeat(float now, bool down)
        {
            if (down || threat == null || threat.IncomingMissiles == 0)
            {
                // Ready to beat at once when the next missile comes.
                heartbeat = 0.99f;
                return;
            }

            float closeness = 1f - Mathf.Clamp01(threat.ClosestMissileDistance / missileWarningRange);
            heartbeat += Time.deltaTime * Mathf.Lerp(1.5f, 7f, closeness);
            if (heartbeat >= 1f)
            {
                heartbeat %= 1f;
                if (closeness > 0f)
                {
                    rumble.Kick(now, Mathf.Lerp(0.15f, 0.55f, closeness), 0.05f, 0.07f);
                }
            }
        }

        private Color LightbarColor(float now, bool frozen, bool down)
        {
            if (down)
            {
                return crashedColor;
            }

            Color healthColor = HealthColor();
            if (frozen)
            {
                return healthColor;
            }

            if (now - lastHitTime < HitFlashTime)
            {
                return hitColor;
            }

            if (threat != null && threat.IncomingMissiles > 0)
            {
                return heartbeat < 0.5f ? missileColor : Color.black;
            }

            if (threat != null && threat.IsLocked)
            {
                return Blink(now, 6f) ? lockColor : Color.black;
            }

            if (threat != null && threat.IsBeingLocked)
            {
                return Blink(now, 2f) ? lockColor : healthColor;
            }

            if (health != null && health.IsInvulnerable)
            {
                return Blink(now, 4f) ? healthColor : healthColor * 0.15f;
            }

            return healthColor;
        }

        /// <summary>Green while healthy, amber at half health, red when about to go down.</summary>
        private Color HealthColor()
        {
            if (health == null || health.MaxHealth <= 0f)
            {
                return healthyColor;
            }

            float left = health.CurrentHealth / health.MaxHealth;
            return left >= 0.5f
                ? Color.Lerp(damagedColor, healthyColor, (left - 0.5f) / 0.5f)
                : Color.Lerp(criticalColor, damagedColor, (left - 0.2f) / 0.3f);
        }

        private static bool Blink(float now, float frequency)
        {
            return Mathf.Repeat(now * frequency, 1f) < 0.5f;
        }

        /// <summary>
        /// The triggers move the throttle lever, so they feel like its stops: R2 grows harder as the
        /// throttle nears full and L2 as it nears idle. A stall or the buffet before it shakes both.
        /// </summary>
        private void Triggers(out TriggerEffect right, out TriggerEffect left)
        {
            if (buffet >= 1f)
            {
                right = TriggerEffect.Vibration(0, 7, 30);
                left = right;
                return;
            }

            if (buffet > 0.3f)
            {
                right = TriggerEffect.Vibration(0, Mathf.CeilToInt(buffet * 4f), 45);
                left = right;
                return;
            }

            float throttle = plane.Input.Throttle;
            right = TriggerEffect.Resistance(2, 1 + Mathf.RoundToInt(throttle * 7f));
            left = TriggerEffect.Resistance(2, 1 + Mathf.RoundToInt((1f - throttle) * 7f));
        }

        /// <summary>Sends the state to the controller when it changed, and now and then anyway in case a message was lost.</summary>
        private void Send(float low, float high, Color color, TriggerEffect right, TriggerEffect left, int leds)
        {
            float now = Time.unscaledTime;
            if (now - lastSendTime < sendInterval)
            {
                return;
            }

            byte lowByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(low) * 255f);
            byte highByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(high) * 255f);
            Color32 color32 = color;
            bool same = hasSent && lowByte == sentLow && highByte == sentHigh && color32.Equals(sentColor)
                        && right == sentRight && left == sentLeft && leds == sentLeds;
            if (same && now - lastSendTime < KeepAliveInterval)
            {
                return;
            }

            Write(gamepad, dualSense, low, high, color, right, left, leds);
            hasSent = true;
            lastSendTime = now;
            sentLow = lowByte;
            sentHigh = highByte;
            sentColor = color32;
            sentRight = right;
            sentLeft = left;
            sentLeds = leds;
        }

        /// <summary>Stops the motors and the triggers and leaves the idle colour on the controller.</summary>
        private void Release()
        {
            if (gamepad != null && gamepad.added)
            {
                Write(gamepad, dualSense, 0f, 0f, idleColor, TriggerEffect.Off, TriggerEffect.Off, PlayerOneLeds);
            }

            gamepad = null;
            dualSense = null;
            hasSent = false;
        }

        private static void Write(Gamepad pad, DualSenseOutput output, float low, float high, Color color,
                                  TriggerEffect right, TriggerEffect left, int leds)
        {
            if (output != null)
            {
                output.Send(low, high, color, right, left, leds);
                return;
            }

#if UNITY_EDITOR || UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_WSA
            // A DualShock 4 needs both in one message, or the second one may be dropped.
            if (pad is DualShock4GamepadHID dualShock)
            {
                dualShock.SetMotorSpeedsAndLightBarColor(low, high, color);
                return;
            }
#endif
            pad.SetMotorSpeeds(low, high);
        }

        private void OnGunFired(MachineGun firedGun)
        {
            rumble.Kick(Time.time, gunKick * 0.35f, gunKick, 0.045f);
        }

        private void OnMissileFired(Missile missile)
        {
            rumble.Kick(Time.time, missileKick, missileKick * 0.5f, 0.25f);
        }

        private void OnFlaresDropped(Combat.Flare flare)
        {
            rumble.Kick(Time.time, flareKick * 0.4f, flareKick, 0.1f);
        }

        private void OnDamaged(Health damaged, float amount)
        {
            // A cannon round (about a tenth of the health) is a firm knock; a missile hits as hard as it gets.
            float strength = Mathf.Clamp(amount / Mathf.Max(1f, damaged.MaxHealth * 0.1f), 0.5f, 1f);
            rumble.Kick(Time.time, hitKick * 0.6f * strength, hitKick * strength, 0.12f);
            lastHitTime = Time.time;
        }

        private void OnCrashed(PlaneCrash crashed)
        {
            rumble.Kick(Time.time, crashKick, crashKick, 0.8f);
        }

        private void OnExplosion(Vector3 position, float scale)
        {
            float distance = Vector3.Distance(position, transform.position);
            if (distance >= explosionRange)
            {
                return;
            }

            // Felt when the blast is heard, like the sound in WorldSounds.
            float nearness = 1f - distance / explosionRange;
            float strength = Mathf.Clamp(scale, 0.5f, 2f) * 0.5f * nearness * nearness;
            rumble.Kick(Time.time, strength, strength * 0.3f, 0.35f, distance / SpeedOfSound);
        }
    }
}
