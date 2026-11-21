using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Arrowhead pointing up, drawn with vector shapes so it needs no texture. It marks the
    /// player's plane in the centre of the minimap, which always points the way the plane flies.
    /// Its size comes from the style sheet and its colour from the style's text colour.
    /// </summary>
    public class MinimapPlaneIcon : VisualElement
    {
        public MinimapPlaneIcon()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            float width = contentRect.width;
            float height = contentRect.height;
            if (width <= 0f || height <= 0f)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            painter.fillColor = resolvedStyle.color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(width * 0.5f, 0f));
            painter.LineTo(new Vector2(width, height));
            painter.LineTo(new Vector2(width * 0.5f, height * 0.7f));
            painter.LineTo(new Vector2(0f, height));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
