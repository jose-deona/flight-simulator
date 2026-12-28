using FlightSimulator.Cameras;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace FlightSimulator.XR
{
    /// <summary>
    /// The menus and the HUD inside a VR headset, where what is drawn flat over the monitor is not seen.
    /// All of them share one panel, so instead of on the monitor it is drawn on a texture, and that on a
    /// screen in the world in front of the player. The screens themselves know nothing about it; the
    /// style sheets move what would not fit with the <c>headset</c> class, which is on the whole panel
    /// while this exists.
    ///
    /// It always takes up the same part of the view. How far it is only changes how the two eyes see it:
    /// the marks over the planes have to be as far as they are, and a menu is read better up close.
    /// </summary>
    public class VrScreen : MonoBehaviour
    {
        /// <summary>Class on the root of the panel, used by the style sheets.</summary>
        private const string HeadsetClass = "headset";

        /// <summary>Degrees the screen takes up from side to side. Wider would leave its corners out of the view.</summary>
        private const float Width = 70f;

        /// <summary>The size the panel is designed for.</summary>
        private static readonly Vector2Int Pixels = new Vector2Int(1920, 1080);

        private static readonly int DepthScale = Shader.PropertyToID("_DepthScale");

        private PanelSettings panel;
        private bool panelClears;
        private VisualElement root;
        private RenderTexture texture;
        private Material material;
        private Transform screen;

        /// <summary>Opens the screen in front of <paramref name="eyes"/>, where the player's are, and moves the panel to it.</summary>
        public static VrScreen Open(Transform eyes, PanelSettings panel, Shader shader)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Headset Screen";
            DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(eyes, false);

            var created = quad.AddComponent<VrScreen>();
            created.screen = quad.transform;
            created.texture = new RenderTexture(Pixels.x, Pixels.y, 24)
            {
                name = "Headset Screen",
                useMipMap = true,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            created.material = new Material(shader) { name = "Headset Screen", mainTexture = created.texture };

            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = created.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            created.MakeEye(eyes);
            created.Take(panel);
            return created;
        }

        /// <summary>
        /// Puts the screen at <paramref name="distance"/> metres. What is nearer than
        /// <paramref name="hiddenFrom"/> metres hides it, and nothing beyond does: far away, the cockpit
        /// is in front of it but not a building the plane flies past.
        /// </summary>
        public void Place(float distance, float hiddenFrom)
        {
            float width = 2f * distance * Mathf.Tan(Width * 0.5f * Mathf.Deg2Rad);
            screen.localPosition = Vector3.forward * distance;
            screen.localScale = new Vector3(width, width * Pixels.y / Pixels.x, 1f);
            material.SetFloat(DepthScale, Mathf.Min(1f, hiddenFrom / distance));
        }

        private void OnDestroy()
        {
            if (panel != null && panel.targetTexture == texture)
            {
                panel.targetTexture = null;
                panel.clearColor = panelClears;
                // The mouse points at the monitor again. Null is not taken as "none": it breaks the mouse.
                panel.SetScreenToPanelSpaceFunction(point => point);
            }

            root?.RemoveFromClassList(HeadsetClass);
            Destroy(material);
            texture.Release();
            Destroy(texture);
        }

        /// <summary>The eye the marks of the HUD are measured from: a camera that sees just what the screen covers and draws nothing.</summary>
        private void MakeEye(Transform eyes)
        {
            var eye = new GameObject("Headset Screen Eye").AddComponent<Camera>();
            eye.enabled = false;
            eye.stereoTargetEye = StereoTargetEyeMask.None;
            eye.transform.SetParent(eyes, false);
            eye.aspect = (float)Pixels.x / Pixels.y;
            eye.fieldOfView = Camera.HorizontalToVerticalFieldOfView(Width, eye.aspect);
            HudView.Eye = eye;
        }

        private void Take(PanelSettings settings)
        {
            panel = settings;
            panelClears = panel.clearColor;
            panel.targetTexture = texture;
            panel.colorClearValue = Color.clear;
            panel.clearColor = true;

            // The mouse moves over the monitor, where there is no panel to point at.
            panel.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN));

            foreach (UIDocument document in FindObjectsByType<UIDocument>())
            {
                if (document.panelSettings == panel && document.rootVisualElement?.panel != null)
                {
                    root = document.rootVisualElement.panel.visualTree;
                    root.AddToClassList(HeadsetClass);
                    break;
                }
            }
        }
    }
}
