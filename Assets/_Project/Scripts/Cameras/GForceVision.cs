using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// What high g does to the pilot's eyes, in the cockpit view only. Holding high positive g for a
    /// while drains the blood from the head: the colours fade, the view closes into a tunnel and
    /// then goes black (blackout). Negative g pushes blood into it and the view turns red (redout).
    /// Both build up over seconds, not at once, and clear when the g goes away, as the blood comes
    /// back.
    ///
    /// The g comes from <see cref="CockpitHead.LoadFactor"/> on the same camera. The effect is a URP
    /// post-processing volume made here (vignette and colour adjustments), so the main camera must
    /// render post-processing.
    /// </summary>
    [RequireComponent(typeof(CockpitHead))]
    public class GForceVision : MonoBehaviour
    {
        [Header("Positive g (blackout)")]
        [Tooltip("g the pilot holds without effects, with a g-suit.")]
        [SerializeField, Min(1f)] private float positiveTolerance = 5.5f;

        [Tooltip("g at which the view goes black in the time below.")]
        [SerializeField, Min(1f)] private float blackoutG = 9f;

        [Tooltip("Seconds at the blackout g before the view is black.")]
        [SerializeField, Min(0.1f)] private float blackoutTime = 3f;

        [Header("Negative g (redout)")]
        [Tooltip("Negative g the pilot holds without effects (a positive number).")]
        [SerializeField, Min(0f)] private float negativeTolerance = 1.5f;

        [Tooltip("Negative g at which the view goes fully red in the time below (a positive number).")]
        [SerializeField, Min(0.1f)] private float redoutG = 3f;

        [Tooltip("Seconds at the redout g before the view is fully red.")]
        [SerializeField, Min(0.1f)] private float redoutTime = 3f;

        [Header("Recovery")]
        [Tooltip("Seconds to recover from a full blackout or redout once the g is gone.")]
        [SerializeField, Min(0.1f)] private float recoveryTime = 3f;

        private static readonly Color Red = new Color(0.55f, 0f, 0f);

        private CockpitHead head;
        private Volume volume;
        private VolumeProfile profile;
        private Vignette vignette;
        private ColorAdjustments colours;

        /// <summary>From 0 (fine) to 1 (blacked out): blood drained from the head by positive g.</summary>
        public float Blackout { get; private set; }

        /// <summary>From 0 (fine) to 1 (fully red): blood pushed into the head by negative g.</summary>
        public float Redout { get; private set; }

        private void Awake()
        {
            head = GetComponent<CockpitHead>();

            // A global volume above any other, with the effects off until the g builds up.
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "G Force Vision";
            vignette = profile.Add<Vignette>(true);
            vignette.color.Override(Color.black);
            vignette.center.Override(new Vector2(0.5f, 0.5f));
            vignette.intensity.Override(0f);
            vignette.smoothness.Override(1f);
            vignette.rounded.Override(true);
            colours = profile.Add<ColorAdjustments>(true);
            colours.postExposure.Override(0f);
            colours.saturation.Override(0f);
            colours.colorFilter.Override(Color.white);

            var go = new GameObject("G Force Vision");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.sharedProfile = profile;
            volume.weight = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float g = head.LoadFactor;
            Blackout = Build(Blackout, g - positiveTolerance, blackoutG - positiveTolerance, blackoutTime, dt);
            Redout = Build(Redout, -g - negativeTolerance, redoutG - negativeTolerance, redoutTime, dt);

            // Only the pilot's eyes: from behind the plane the view stays clear.
            volume.weight = head.IsLive ? 1f : 0f;

            // Colours fade first, then the tunnel closes, and only near the end does it all go dark.
            float grey = Smooth(0f, 0.5f, Blackout);
            float tunnel = Smooth(0.15f, 0.85f, Blackout);
            float black = Smooth(0.7f, 1f, Blackout);
            float red = Smooth(0f, 1f, Redout);

            bool redder = Redout > Blackout;
            vignette.color.value = redder ? Red : Color.black;
            vignette.intensity.value = redder ? red * 0.6f : tunnel * 0.75f;
            colours.saturation.value = -100f * grey;
            colours.postExposure.value = -8f * black - 1.5f * red;
            colours.colorFilter.value = Color.Lerp(Color.white, new Color(1f, 0.25f, 0.2f), red);
        }

        /// <summary>
        /// Builds up while <paramref name="beyond"/> (g past the tolerance) is positive, reaching 1 in
        /// <paramref name="time"/> seconds at <paramref name="full"/> g past it, and wears off in
        /// the recovery time once it is not.
        /// </summary>
        private float Build(float level, float beyond, float full, float time, float dt)
        {
            if (beyond > 0f)
            {
                return Mathf.Clamp01(level + beyond / full / time * dt);
            }

            return Mathf.Clamp01(level - dt / recoveryTime);
        }

        private static float Smooth(float from, float to, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
        }

        private void OnDestroy()
        {
            if (profile != null)
            {
                Destroy(profile);
            }
        }
    }
}
