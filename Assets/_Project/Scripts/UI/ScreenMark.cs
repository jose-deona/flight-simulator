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
        public static bool Place(VisualElement element, Vector3 worldPoint, Camera view, float size)
        {
            if (view.WorldToViewportPoint(worldPoint).z <= 0f || element.panel == null)
            {
                return false;
            }

            MoveTo(element, RuntimePanelUtils.CameraTransformWorldToPanel(element.panel, worldPoint, view), size);
            return true;
        }

        /// <summary>The same, but a point off the screen stays at its edge, <paramref name="margin"/> pixels in.</summary>
        public static bool PlaceInside(VisualElement element, Vector3 worldPoint, Camera view, float size, float margin)
        {
            if (view.WorldToViewportPoint(worldPoint).z <= 0f || element.panel == null)
            {
                return false;
            }

            Vector2 point = RuntimePanelUtils.CameraTransformWorldToPanel(element.panel, worldPoint, view);
            Rect screen = element.panel.visualTree.layout;
            point.x = Mathf.Clamp(point.x, margin, Mathf.Max(margin, screen.width - margin));
            point.y = Mathf.Clamp(point.y, margin, Mathf.Max(margin, screen.height - margin));
            MoveTo(element, point, size);
            return true;
        }

        private static void MoveTo(VisualElement element, Vector2 centre, float size)
        {
            element.style.left = centre.x - size / 2f;
            element.style.top = centre.y - size / 2f;
        }
    }
}
