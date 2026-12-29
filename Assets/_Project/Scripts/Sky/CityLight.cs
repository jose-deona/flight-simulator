using FlightSimulator.City;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlightSimulator.Sky
{
    /// <summary>
    /// Makes the city match the time of day of <see cref="TimeOfDay"/>: how much the light of the windows
    /// shows, and what the glass reflects. The reflection is one picture of the sky and the city taken
    /// from above the centre when the match starts, so it costs nothing while flying.
    /// </summary>
    [RequireComponent(typeof(TimeOfDay))]
    public class CityLight : MonoBehaviour
    {
        [SerializeField] private CityGenerator city;

        [Header("Reflections")]
        [Tooltip("Height the picture is taken from, in metres, above the centre of the city.")]
        [SerializeField, Min(1f)] private float height = 210f;

        [Tooltip("Side of the space where things reflect that picture, in metres.")]
        [SerializeField, Min(100f)] private float reach = 9000f;

        [Tooltip("Pixels along each side of the six faces of the picture.")]
        [SerializeField] private int resolution = 256;

        /// <summary>In Start, once the city and the sky, which are made in Awake, are there.</summary>
        private void Start()
        {
            if (city == null)
            {
                Debug.LogError($"{name}: CityLight needs the city.", this);
                return;
            }

            city.WindowLight = GetComponent<TimeOfDay>().Look.windowLight;
            TakeReflection();
        }

        private void TakeReflection()
        {
            var probe = new GameObject("City Reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(transform, false);
            probe.transform.position = city.transform.position + Vector3.up * height;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = resolution;
            probe.size = Vector3.one * reach;
            probe.farClipPlane = reach;
            probe.hdr = true;
            probe.RenderProbe();
        }
    }
}
