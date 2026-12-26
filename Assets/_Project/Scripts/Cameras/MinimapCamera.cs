using System.Collections.Generic;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// Orthographic camera high above a plane, looking straight down and turned with the plane's
    /// heading, that draws the city around it into a small RenderTexture for the minimap.
    /// To stay cheap it renders a few times a second, at low resolution, without shadows or
    /// post-processing, and only the layers in its culling mask.
    ///
    /// It also remembers where and how it was pointing the last time it rendered, so whoever
    /// draws on top of the image (compass, markers) lines up with it exactly.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class MinimapCamera : MonoBehaviour
    {
        [Tooltip("Height (m) the camera never goes below, so the tallest buildings are always under it.")]
        [SerializeField, Min(1f)] private float minHeight = 600f;

        [Tooltip("Height (m) kept above the plane when it flies higher than the minimum.")]
        [SerializeField, Min(1f)] private float heightAbovePlane = 50f;

        [Tooltip("Colour where there is nothing to draw.")]
        [SerializeField] private Color backgroundColour = new Color(0.04f, 0.07f, 0.1f);

        private static readonly List<MinimapCamera> active = new List<MinimapCamera>();

        private Camera view;
        private float updateInterval;
        private float timeSinceRender;

        /// <summary>What the camera draws: square, of the resolution it was created with.</summary>
        public RenderTexture Texture { get; private set; }

        /// <summary>Plane the minimap is centred on. Nothing is rendered without one.</summary>
        public PlaneController Target { get; set; }

        /// <summary>Distance (m) from the centre of the map to its edge.</summary>
        public float Range { get; set; } = 1000f;

        /// <summary>True once the texture holds a picture.</summary>
        public bool HasRendered { get; private set; }

        /// <summary>World position at the centre of the last picture.</summary>
        public Vector3 RenderedCentre { get; private set; }

        /// <summary>Heading (degrees) at the top of the last picture.</summary>
        public float RenderedHeading { get; private set; }

        /// <summary>
        /// The minimap camera centred on <paramref name="plane"/>, or null if there is none, so a
        /// second screen (the cockpit's) can show the same picture without rendering it twice.
        /// </summary>
        public static MinimapCamera FindFor(PlaneController plane)
        {
            if (plane == null)
            {
                return null;
            }

            foreach (MinimapCamera minimap in active)
            {
                if (minimap.Target == plane)
                {
                    return minimap;
                }
            }

            return null;
        }

        /// <summary>
        /// Creates a minimap camera on a new GameObject.
        /// </summary>
        /// <param name="resolution">Width and height of the texture, in pixels.</param>
        /// <param name="cullingMask">Layers drawn on the map.</param>
        /// <param name="updatesPerSecond">How many times a second the picture is redrawn.</param>
        public static MinimapCamera Create(int resolution, LayerMask cullingMask, float updatesPerSecond)
        {
            var go = new GameObject("MinimapCamera");
            var minimap = go.AddComponent<MinimapCamera>();
            minimap.Setup(Mathf.Max(16, resolution), cullingMask, updatesPerSecond);
            return minimap;
        }

        private void Setup(int resolution, LayerMask cullingMask, float updatesPerSecond)
        {
            Texture = new RenderTexture(resolution, resolution, 16) { name = "Minimap" };
            Texture.Create();

            view = GetComponent<Camera>();
            view.orthographic = true;
            view.cullingMask = cullingMask;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = backgroundColour;
            view.targetTexture = Texture;
            view.nearClipPlane = 1f;
            view.enabled = false;

            // Nothing on the map needs shadows, post effects or the extra textures some effects read.
            UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;

            // The map is a flat picture, the same for both eyes of a VR headset.
            data.allowXRRendering = false;

            updateInterval = 1f / Mathf.Max(1f, updatesPerSecond);
            timeSinceRender = updateInterval;
        }

        private void OnEnable()
        {
            active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            active.Clear();
        }

        // LateUpdate, after the plane has moved this frame and before the cameras render.
        private void LateUpdate()
        {
            if (view == null)
            {
                return;
            }

            timeSinceRender += Time.unscaledDeltaTime;
            bool due = Target != null && timeSinceRender >= updateInterval;

            // The camera only renders on the frames it is enabled.
            view.enabled = due;
            if (!due)
            {
                return;
            }

            timeSinceRender = Mathf.Min(timeSinceRender - updateInterval, updateInterval);
            PointAt(Target);
        }

        private void PointAt(PlaneController plane)
        {
            Vector3 centre = plane.transform.position;
            float heading = plane.Heading;
            float height = Mathf.Max(minHeight, centre.y + heightAbovePlane);

            // Looking straight down, turned so the plane's heading is at the top of the picture.
            transform.SetPositionAndRotation(new Vector3(centre.x, height, centre.z), Quaternion.Euler(90f, heading, 0f));
            view.orthographicSize = Mathf.Max(1f, Range);

            // Down to a little below the ground at height 0.
            view.farClipPlane = height + 50f;

            RenderedCentre = centre;
            RenderedHeading = heading;
            HasRendered = true;
        }

        private void OnDestroy()
        {
            if (Texture != null)
            {
                if (view != null)
                {
                    view.targetTexture = null;
                }

                Texture.Release();
                Destroy(Texture);
            }
        }
    }
}
