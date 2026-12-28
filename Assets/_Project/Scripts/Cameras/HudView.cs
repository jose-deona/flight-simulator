using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// Where the marks of the HUD over things in the world (the planes' names, the target box) go on its
    /// panel. On a monitor the panel covers what the main camera sees. In a VR headset it is a screen in
    /// front of the pilot, which stays there as they look around, so it needs an eye of its own.
    /// </summary>
    public static class HudView
    {
        private static Camera ownEye;

        /// <summary>The camera that sees exactly what is behind the HUD.</summary>
        public static Camera Eye
        {
            get => ownEye != null ? ownEye : Camera.main;
            set => ownEye = value;
        }

        /// <summary>
        /// The place on <paramref name="panel"/>, in its pixels, that covers a point of the world. False
        /// when the point is behind the player, where it has none.
        /// </summary>
        public static bool TryGetPoint(IPanel panel, Vector3 worldPoint, out Vector2 point)
        {
            point = Vector2.zero;
            Camera eye = Eye;
            if (panel == null || eye == null)
            {
                return false;
            }

            Vector3 seen = eye.WorldToViewportPoint(worldPoint);
            Rect all = panel.visualTree.layout;
            point = new Vector2(seen.x * all.width, (1f - seen.y) * all.height);
            return seen.z > 0f;
        }
    }
}
