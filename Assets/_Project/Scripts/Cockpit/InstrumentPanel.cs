using System.Collections.Generic;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Draws a row of cockpit instruments with UI Toolkit into a RenderTexture, which the cockpit
    /// shows on the dashboard screen. One panel and one texture for every instrument, so adding
    /// an instrument costs no extra camera or draw call in the 3D scene.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class InstrumentPanel : MonoBehaviour
    {
        private static readonly Color Background = new Color(0.01f, 0.015f, 0.02f);

        private readonly List<ICockpitInstrument> instruments = new List<ICockpitInstrument>();
        private PanelSettings settings;

        /// <summary>What the panel draws, to put on the dashboard screen.</summary>
        public RenderTexture Texture { get; private set; }

        /// <summary>
        /// Creates a panel under <paramref name="parent"/> drawing <paramref name="screens"/> side by side.
        /// </summary>
        /// <param name="theme">Runtime theme, which gives the labels their font.</param>
        public static InstrumentPanel Create(Transform parent, ThemeStyleSheet theme, Vector2Int resolution, IEnumerable<CockpitInstrument> screens)
        {
            // 24 bits of depth include the stencil UI Toolkit needs to clip to rounded corners.
            var texture = new RenderTexture(resolution.x, resolution.y, 24) { name = "Cockpit Instruments" };
            texture.Create();

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "Cockpit Instruments";
            settings.themeStyleSheet = theme;
            settings.targetTexture = texture;
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = 1f;
            settings.clearColor = true;
            settings.colorClearValue = Background;

            // Created inactive so the document joins the panel with its settings already set.
            var go = new GameObject("Instrument Panel");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = settings;

            var panel = go.AddComponent<InstrumentPanel>();
            panel.settings = settings;
            panel.Texture = texture;
            go.SetActive(true);

            VisualElement root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.flexDirection = FlexDirection.Row;
            root.style.justifyContent = Justify.SpaceAround;
            root.style.alignItems = Align.Center;
            root.style.width = resolution.x;
            root.style.height = resolution.y;
            foreach (CockpitInstrument screen in screens)
            {
                root.Add(screen);
                panel.instruments.Add(screen);
            }

            return panel;
        }

        /// <summary>Updates every instrument from the plane.</summary>
        public void Refresh(PlaneController plane)
        {
            foreach (ICockpitInstrument instrument in instruments)
            {
                instrument.Refresh(plane);
            }
        }

        private void OnDestroy()
        {
            if (Texture != null)
            {
                Texture.Release();
                Destroy(Texture);
            }

            if (settings != null)
            {
                Destroy(settings);
            }
        }
    }
}
