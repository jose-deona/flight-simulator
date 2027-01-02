using FlightSimulator.Cameras;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// The head-up display of the cockpit, made like a real one: its symbols are focused at
    /// infinity and seen only through the glass on the glare shield.
    ///
    /// <see cref="HudSymbology"/> draws them with UI Toolkit into a texture, and a quad far ahead of
    /// the plane carries that texture with the HudProjection shader, which keeps only what the eye
    /// sees through the glass. So the horizon line stays on the horizon and the target box on the
    /// target whichever way the head moves, and in VR each eye sees them where they should be.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class HeadUpDisplay : MonoBehaviour
    {
        private const float MetresPerSecondToKmPerHour = 3.6f;
        private const float SpeedOfSoundMps = 340f;

        private PlaneController plane;
        private Rigidbody body;
        private HudSymbology symbology;
        private PanelSettings settings;
        private RenderTexture texture;
        private GameObject projector;
        private Mesh mesh;
        private Material material;
        private bool shown;

        // Components of the plane, found once.
        private TargetLock targetLock;
        private MissileLauncher missiles;
        private FlareDispenser flares;
        private ThreatWarning threats;
        private MachineGun gun;
        private CockpitHead head;

        /// <summary>
        /// Creates the head-up display of <paramref name="plane"/>, seen through <paramref name="glass"/>
        /// (a quad of the cockpit).
        /// </summary>
        /// <param name="projectionMaterial">Material with the HudProjection shader; copied, not changed.</param>
        /// <param name="theme">Runtime theme, which gives the numbers their font.</param>
        /// <param name="resolution">Width and height of the symbols' texture, in pixels.</param>
        /// <param name="halfFieldOfView">Degrees from the nose to an edge of the symbols' texture.</param>
        /// <param name="distance">How far ahead the symbols are drawn, in metres: far enough to be at infinity.</param>
        public static HeadUpDisplay Create(PlaneController plane, Transform glass, Material projectionMaterial, ThemeStyleSheet theme,
            int resolution, float halfFieldOfView, float distance)
        {
            // Mipmaps keep the thin lines smooth when the texture is seen smaller than it is.
            var texture = new RenderTexture(resolution, resolution, 24)
            {
                name = "HUD Symbols",
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
            };
            texture.Create();

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "HUD Symbols";
            settings.themeStyleSheet = theme;
            settings.targetTexture = texture;
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = 1f;
            settings.clearColor = true;
            settings.colorClearValue = Color.clear;

            // Created inactive so the document joins the panel with its settings already set.
            var go = new GameObject("Head-Up Display");
            go.SetActive(false);
            go.transform.SetParent(plane.transform, false);
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = settings;

            var hud = go.AddComponent<HeadUpDisplay>();
            hud.plane = plane;
            hud.settings = settings;
            hud.texture = texture;
            go.SetActive(true);

            hud.symbology = new HudSymbology(resolution, halfFieldOfView);
            VisualElement root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.Add(hud.symbology);

            hud.BuildProjector(glass, projectionMaterial, halfFieldOfView, distance);
            hud.Show(false);
            return hud;
        }

        /// <summary>Shows or hides the display; it is only drawn and updated while shown.</summary>
        public void Show(bool show)
        {
            shown = show;
            if (projector != null)
            {
                projector.SetActive(show);
            }

            if (symbology != null)
            {
                symbology.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>
        /// The quad far ahead that carries the symbols. Its object space is the plane's, so the
        /// glass, given to the shader in the same space, never has to be updated.
        /// </summary>
        private void BuildProjector(Transform glass, Material projectionMaterial, float halfFieldOfView, float distance)
        {
            Vector3 eye = CockpitModel.EyePosition;
            float half = distance * Mathf.Tan(halfFieldOfView * Mathf.Deg2Rad);
            Vector3 centre = eye + Vector3.forward * distance;

            mesh = new Mesh { name = "HUD Projector" };
            mesh.vertices = new[]
            {
                centre + new Vector3(-half, -half, 0f),
                centre + new Vector3(half, -half, 0f),
                centre + new Vector3(-half, half, 0f),
                centre + new Vector3(half, half, 0f),
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();

            projector = new GameObject("HUD Projector");
            projector.transform.SetParent(plane.transform, false);
            projector.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = projector.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // The glass quad spans -0.5..0.5 on its own x and y.
            Transform planeTransform = plane.transform;
            material = new Material(projectionMaterial) { name = "HUD Projection", mainTexture = texture };
            material.SetVector("_GlassCentre", planeTransform.InverseTransformPoint(glass.position));
            material.SetVector("_GlassRight", planeTransform.InverseTransformVector(glass.TransformVector(Vector3.right * 0.5f)));
            material.SetVector("_GlassUp", planeTransform.InverseTransformVector(glass.TransformVector(Vector3.up * 0.5f)));
            renderer.sharedMaterial = material;
        }

        private void Start()
        {
            body = plane.GetComponent<Rigidbody>();
            targetLock = plane.GetComponent<TargetLock>();
            missiles = plane.GetComponent<MissileLauncher>();
            flares = plane.GetComponent<FlareDispenser>();
            threats = plane.GetComponent<ThreatWarning>();
            gun = plane.GetComponent<MachineGun>();

            // The pilot's head, with the cameras, works out the g the pilot feels.
            head = FindAnyObjectByType<CockpitHead>();
        }

        // Late, after the flight model has moved the plane this frame.
        private void LateUpdate()
        {
            if (!shown || plane == null)
            {
                return;
            }

            // A crashed plane's HUD goes dark.
            bool flying = plane.enabled;
            symbology.style.display = flying ? DisplayStyle.Flex : DisplayStyle.None;
            if (flying)
            {
                symbology.Refresh(Gather());
            }
        }

        private HudData Gather()
        {
            Vector3 velocity = body != null ? body.linearVelocity : plane.transform.forward * plane.ForwardSpeed;
            var data = new HudData
            {
                Attitude = plane.transform.rotation,
                Velocity = velocity,
                SpeedKmh = plane.ForwardSpeed * MetresPerSecondToKmPerHour,
                Altitude = plane.Altitude,
                Heading = plane.Heading,
                AngleOfAttack = plane.IsGrounded ? 0f : plane.AngleOfAttack,
                LoadFactor = head != null ? head.LoadFactor : 1f,
                Mach = velocity.magnitude / SpeedOfSoundMps,
                Throttle = plane.Input.Throttle,
                Stalled = plane.IsStalled,
            };

            if (missiles != null && missiles.isActiveAndEnabled)
            {
                data.HasMissiles = true;
                data.Missiles = missiles.Ammo;
            }

            if (flares != null && flares.isActiveAndEnabled)
            {
                data.HasFlares = true;
                data.Flares = flares.Count;
            }

            if (gun != null && gun.isActiveAndEnabled)
            {
                data.HasGun = true;
                data.GunHeat = gun.Heat;
                data.GunOverheated = gun.IsOverheated;
            }

            if (threats != null)
            {
                data.BeingLocked = threats.IsBeingLocked;
                data.LockedOnto = threats.IsLocked;
                data.MissileIncoming = threats.IncomingMissiles > 0;
            }

            Health candidate = targetLock != null ? targetLock.Candidate : null;
            if (candidate != null)
            {
                Vector3 toTarget = candidate.transform.position - plane.transform.position;
                data.HasTarget = true;
                data.TargetDirection = plane.transform.InverseTransformDirection(toTarget);
                data.TargetDistance = toTarget.magnitude;
                data.LockProgress = targetLock.LockProgress;
                data.TargetLocked = targetLock.IsLocked;
            }

            return data;
        }

        private void OnDestroy()
        {
            if (projector != null)
            {
                Destroy(projector);
            }

            if (mesh != null)
            {
                Destroy(mesh);
            }

            if (material != null)
            {
                Destroy(material);
            }

            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }

            if (settings != null)
            {
                Destroy(settings);
            }
        }
    }
}
