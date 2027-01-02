using FlightSimulator.Cameras;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>Puts square HUD marks, such as the crosshair, over points of the world.</summary>
    public static class ScreenMark
    {
        /// <summary>
        /// Centres <paramref name="element"/>, a square of <paramref name="size"/> pixels, on the
        /// screen position of a world point. Returns false when the point is behind the camera,
        /// where it cannot be drawn.
        /// </summary>
        public static bool Place(VisualElement element, Vector3 worldPoint, float size)
        {
            if (!HudView.TryGetPoint(element.panel, worldPoint, out Vector2 point))
            {
                return false;
            }

            MoveTo(element, point, size);
            return true;
        }

        /// <summary>
        /// The same, but a point off the screen stays at its edge, <paramref name="margin"/> pixels in, or
        /// <paramref name="bottomMargin"/> at the bottom if there is something else there.
        /// </summary>
        public static bool PlaceInside(VisualElement element, Vector3 worldPoint, float size, float margin, float bottomMargin = 0f)
        {
            if (!HudView.TryGetPoint(element.panel, worldPoint, out Vector2 point))
            {
                return false;
            }

            Rect screen = element.panel.visualTree.layout;
            point.x = Mathf.Clamp(point.x, margin, Mathf.Max(margin, screen.width - margin));
            point.y = Mathf.Clamp(point.y, margin, Mathf.Max(margin, screen.height - Mathf.Max(margin, bottomMargin)));
            MoveTo(element, point, size);
            return true;
        }

        /// <summary>Puts it halfway up one side of the screen, to say that what it marks is behind, on that side.</summary>
        public static void PlaceAtSide(VisualElement element, bool right, float size, float margin)
        {
            Rect screen = element.panel.visualTree.layout;
            MoveTo(element, new Vector2(right ? screen.width - margin : margin, screen.height / 2f), size);
        }

        private static void MoveTo(VisualElement element, Vector2 centre, float size)
        {
            element.style.left = centre.x - size / 2f;
            element.style.top = centre.y - size / 2f;
        }
    }
}
