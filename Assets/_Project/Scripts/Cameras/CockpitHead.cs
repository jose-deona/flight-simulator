using FlightSimulator.Combat;
using FlightSimulator.Flight;
using FlightSimulator.Model;
using FlightSimulator.Settings;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// The pilot's head in the cockpit view. The cockpit camera follows a head transform on the
    /// plane, at the pilot's eyes, and this script moves it:
    /// <list type="bullet">
    /// <item>Look around: the right stick (or the arrow keys) turns the head, far enough to check
    /// the six over the shoulder, and it comes back to the front when released. Holding the right
    /// mouse button and moving the mouse does the same, unless the mouse flies the plane (easy controls).</item>
    /// <item>Padlock: R3 (or C) keeps the eyes on the plane the target lock is on, wherever it goes,
    /// until it is pressed again or the target is gone.</item>
    /// <item>The head feels the flight: the acceleration the pilot feels pushes it (down when
    /// pulling g, sideways in a skid, back when the engine pushes), it lags behind a quick roll,
    /// and it shakes with the buffet near the stall and with every gun round.</item>
    /// </list>
    /// The cockpit camera must have no follow offset and rotate with its target
    /// (CinemachineFollow with a zero offset and CinemachineRotateWithFollowTarget): the head is
    /// where the eyes are. The plane is the camera's Tracking Target when the scene starts, set by
    /// <see cref="CameraViewSwitcher"/>; the head is then put on it in its place.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public class CockpitHead : MonoBehaviour
    {
        private const string CameraMapName = "Camera";

        [Tooltip("Actions asset with a \"Camera\" map (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset actions;

        [Header("Look around")]
        [Tooltip("How far the head turns left or right with the stick fully pushed, in degrees.")]
        [SerializeField, Range(0f, 180f)] private float maxYawAngle = 160f;

        [Tooltip("How far the head can look up, in degrees.")]
        [SerializeField, Range(0f, 90f)] private float maxUpAngle = 80f;

        [Tooltip("How far the head can look down, in degrees.")]
        [SerializeField, Range(0f, 90f)] private float maxDownAngle = 45f;

        [Tooltip("How quickly the head follows the stick and comes back to the front.")]
        [SerializeField, Min(0.1f)] private float lookSharpness = 8f;

        [Tooltip("Degrees the head turns for each pixel the mouse moves, with the right button held.")]
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.15f;

        [Tooltip("How quickly the head follows the padlocked plane.")]
        [SerializeField, Min(0.1f)] private float padlockSharpness = 6f;

        [Header("Feeling the flight")]
        [Tooltip("Metres the head moves for each m/s² the pilot feels beyond level flight.")]
        [SerializeField, Min(0f)] private float headCompliance = 0.0008f;

        [Tooltip("Farthest the head moves from its place, in metres.")]
        [SerializeField, Min(0f)] private float maxHeadOffset = 0.07f;

        [Tooltip("Seconds the head takes to settle where the acceleration pushes it.")]
        [SerializeField, Min(0.01f)] private float headSmoothTime = 0.06f;

        [Tooltip("Degrees the head nods down for each g beyond 1.")]
        [SerializeField, Min(0f)] private float gNod = 0.3f;

        [Tooltip("Degrees the head lags behind the roll, for each degree per second of roll rate.")]
        [SerializeField, Min(0f)] private float rollLag = 0.03f;

        [Tooltip("Largest lag behind the roll, in degrees.")]
        [SerializeField, Min(0f)] private float maxRollLag = 8f;

        [Tooltip("Speed, as a multiple of the stall speed, below which the head starts to shake (as the controller's buffet).")]
        [SerializeField, Min(1f)] private float buffetSpeedRatio = 1.3f;

        [Tooltip("Shake of the head in a full stall, in degrees.")]
        [SerializeField, Min(0f)] private float buffetShake = 1f;

        [Tooltip("Kick of the head for every gun round, in degrees.")]
        [SerializeField, Min(0f)] private float gunKick = 0.3f;

        [Tooltip("How fast the head shakes, in shakes per second.")]
        [SerializeField, Min(1f)] private float shakeFrequency = 18f;

        // Seconds the gun's kick takes to fade to about a third.
        private const float GunKickFade = 0.05f;

        // A crash can measure thousands of g in one step; the pilot's head does not need to know.
        private const float MaxFeltAcceleration = 15f * 9.81f;

        // Seconds over which the measured g is smoothed: the step-to-step change in velocity is noisy.
        private const float LoadFactorSmoothing = 0.1f;

        private CinemachineCamera cinemachineCamera;
        private InputAction look;
        private InputAction mouseLook;
        private InputAction mouseLookHold;
        private InputAction padlock;

        private PlaneController plane;
        private Rigidbody body;
        private TargetLock targetLock;
        private MachineGun gun;
        private Transform head;

        // x = yaw (positive to the right), y = pitch (positive up), in degrees.
        private Vector2 lookAngles;
        private Vector2 mouseAngles;
        private Health padlocked;

        private Vector3 lastVelocity;
        private bool hasLastVelocity;
        private Vector3 felt;
        private Vector3 headOffset;
        private Vector3 headOffsetVelocity;
        private float roll;
        private float gunShake;

        /// <summary>The g the pilot feels along the plane's up axis, smoothed: 1 in level flight.</summary>
        public float LoadFactor { get; private set; } = 1f;

        /// <summary>The plane the eyes are kept on, or null when the padlock is off.</summary>
        public Health Padlocked => padlocked;

        /// <summary>
        /// True when the player wears the head, with a VR headset. It then stays still at the pilot's eyes:
        /// they look around with their own neck, and there is no padlock, sway or shake.
        /// </summary>
        public bool IsWorn { get; set; }

        /// <summary>True while the cockpit camera is on screen (or blending in).</summary>
        public bool IsLive => cinemachineCamera != null && cinemachineCamera.IsLive;

        private void Awake()
        {
            cinemachineCamera = GetComponent<CinemachineCamera>();

            if (actions == null)
            {
                Debug.LogError($"{name}: CockpitHead has no actions asset assigned.", this);
                enabled = false;
                return;
            }

            InputActionMap cameraMap = actions.FindActionMap(CameraMapName, throwIfNotFound: true);
            look = cameraMap.FindAction("Look", throwIfNotFound: true);
            mouseLook = cameraMap.FindAction("MouseLook", throwIfNotFound: true);
            mouseLookHold = cameraMap.FindAction("MouseLookHold", throwIfNotFound: true);
            padlock = cameraMap.FindAction("Padlock", throwIfNotFound: true);
        }

        private void Start()
        {
            Transform target = cinemachineCamera.Target.TrackingTarget;
            plane = target != null ? target.GetComponentInParent<PlaneController>() : null;
            if (plane == null)
            {
                Debug.LogError($"{name}: CockpitHead needs the plane as the cockpit camera's Tracking Target.", this);
                enabled = false;
                return;
            }

            body = plane.GetComponent<Rigidbody>();
            targetLock = plane.GetComponent<TargetLock>();
            gun = plane.GetComponent<MachineGun>();
            if (gun != null)
            {
                gun.Fired += OnGunFired;
            }

            head = new GameObject("Pilot Head").transform;
            head.SetParent(plane.transform, false);
            head.localPosition = PlaneMeshBuilder.EyePosition;
            cinemachineCamera.Target.TrackingTarget = head;
        }

        private void OnEnable()
        {
            // Only this component's actions: the Camera map is shared with CameraLook and
            // CameraViewSwitcher, and enabling or disabling the whole map would switch theirs too.
            look?.Enable();
            mouseLook?.Enable();
            mouseLookHold?.Enable();
            padlock?.Enable();
        }

        private void OnDisable()
        {
            mouseLook?.Disable();
            mouseLookHold?.Disable();
            padlock?.Disable();

            // Look is also CameraLook's: leave it on for the chase camera.
        }

        // The acceleration the pilot feels, measured once per physics step.
        private void FixedUpdate()
        {
            if (body == null)
            {
                return;
            }

            Vector3 velocity = body.linearVelocity;
            if (!hasLastVelocity)
            {
                lastVelocity = velocity;
                hasLastVelocity = true;
                return;
            }

            // What the seat pushes the pilot with: the acceleration minus gravity, in the plane's axes.
            Vector3 acceleration = (velocity - lastVelocity) / Time.fixedDeltaTime;
            lastVelocity = velocity;
            Vector3 specificForce = Vector3.ClampMagnitude(acceleration - Physics.gravity, MaxFeltAcceleration);
            Vector3 local = plane.transform.InverseTransformDirection(specificForce);

            float blend = 1f - Mathf.Exp(-Time.fixedDeltaTime / LoadFactorSmoothing);
            felt = Vector3.Lerp(felt, local, blend);
            LoadFactor = felt.y / Physics.gravity.magnitude;
        }

        // Update rather than LateUpdate, so the head is already placed when Cinemachine moves the
        // camera in LateUpdate.
        private void Update()
        {
            if (head == null || Time.deltaTime <= 0f)
            {
                return;
            }

            if (IsWorn)
            {
                padlocked = null;
                head.SetLocalPositionAndRotation(PlaneMeshBuilder.EyePosition, Quaternion.identity);
                return;
            }

            UpdatePadlock();
            Vector2 wanted = padlocked != null ? AnglesTo(padlocked.transform.position) : LookInput();
            float sharpness = padlocked != null ? padlockSharpness : lookSharpness;
            lookAngles = Vector2.Lerp(lookAngles, wanted, 1f - Mathf.Exp(-sharpness * Time.deltaTime));

            head.localPosition = PlaneMeshBuilder.EyePosition + HeadOffset();
            Quaternion lookRotation = Quaternion.Euler(-lookAngles.y, lookAngles.x, 0f);
            head.localRotation = lookRotation * FlightRotation();
        }

        /// <summary>Turns the padlock on or off with its button, and off when the target is gone.</summary>
        private void UpdatePadlock()
        {
            if (padlocked != null && (padlocked.IsDead || !padlocked.isActiveAndEnabled))
            {
                padlocked = null;
            }

            if (!IsLive)
            {
                padlocked = null;
                return;
            }

            if (padlock.WasPressedThisFrame())
            {
                padlocked = padlocked == null && targetLock != null ? targetLock.Candidate : null;
            }
        }

        /// <summary>Where the stick and the mouse point the head, within its limits.</summary>
        private Vector2 LookInput()
        {
            if (!IsLive)
            {
                mouseAngles = Vector2.zero;
                return Vector2.zero;
            }

            if (mouseLookHold.IsPressed() && !GameSettings.EasyControls)
            {
                mouseAngles = Clamp(mouseAngles + mouseLook.ReadValue<Vector2>() * mouseSensitivity);
            }
            else
            {
                mouseAngles = Vector2.zero;
            }

            Vector2 stick = look.ReadValue<Vector2>();
            return Clamp(new Vector2(stick.x * maxYawAngle, stick.y * (stick.y >= 0f ? maxUpAngle : maxDownAngle)) + mouseAngles);
        }

        /// <summary>Yaw and pitch, in the plane's axes, that point the eyes at <paramref name="position"/>.</summary>
        private Vector2 AnglesTo(Vector3 position)
        {
            Vector3 local = plane.transform.InverseTransformDirection(position - head.position);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            return Clamp(new Vector2(yaw, pitch));
        }

        private Vector2 Clamp(Vector2 angles)
        {
            return new Vector2(Mathf.Clamp(angles.x, -maxYawAngle, maxYawAngle), Mathf.Clamp(angles.y, -maxDownAngle, maxUpAngle));
        }

        /// <summary>
        /// Where the felt acceleration pushes the head: against it, by what it adds to level flight.
        /// Pulling g sinks the head, a skid pushes it sideways and the engine pushes it back.
        /// </summary>
        private Vector3 HeadOffset()
        {
            Vector3 beyondLevel = felt - Vector3.up * Physics.gravity.magnitude;
            Vector3 wanted = Vector3.ClampMagnitude(-beyondLevel * headCompliance, maxHeadOffset);
            headOffset = Vector3.SmoothDamp(headOffset, wanted, ref headOffsetVelocity, headSmoothTime);
            return headOffset;
        }

        /// <summary>The nod with g, the lag behind a roll and the shake, as a rotation of the head.</summary>
        private Quaternion FlightRotation()
        {
            float nod = Mathf.Clamp((LoadFactor - 1f) * gNod, -3f, 6f);

            // The plane rolls under the head, which follows a moment later.
            float rollRate = plane.transform.InverseTransformDirection(body.angularVelocity).z * Mathf.Rad2Deg;
            float wantedRoll = Mathf.Clamp(-rollRate * rollLag, -maxRollLag, maxRollLag);
            roll = Mathf.Lerp(roll, wantedRoll, 1f - Mathf.Exp(-10f * Time.deltaTime));

            gunShake *= Mathf.Exp(-Time.deltaTime / GunKickFade);
            float shake = Buffet() * buffetShake + gunShake * gunKick;
            float t = Time.time * shakeFrequency;
            float shakePitch = (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * shake;
            float shakeYaw = (Mathf.PerlinNoise(t, 1.7f) - 0.5f) * 1.2f * shake;
            float shakeRoll = (Mathf.PerlinNoise(t, 3.1f) - 0.5f) * 1.2f * shake;

            return Quaternion.Euler(nod + shakePitch, shakeYaw, roll + shakeRoll);
        }

        /// <summary>
        /// From 0 to 1: how hard the airframe shakes as the plane slows towards the stall, 1 once
        /// stalled. The same rule as the controller's rumble, so what the pilot sees and feels agree.
        /// </summary>
        private float Buffet()
        {
            if (!plane.enabled || plane.IsGrounded)
            {
                return 0f;
            }

            if (plane.IsStalled)
            {
                return 1f;
            }

            float stallSpeed = plane.StallSpeed;
            return stallSpeed > 0f ? Mathf.InverseLerp(stallSpeed * buffetSpeedRatio, stallSpeed, plane.ForwardSpeed) : 0f;
        }

        private void OnGunFired(MachineGun firing)
        {
            gunShake = 1f;
        }

        private void OnDestroy()
        {
            if (gun != null)
            {
                gun.Fired -= OnGunFired;
            }

            if (head != null)
            {
                Destroy(head.gameObject);
            }
        }
    }
}
