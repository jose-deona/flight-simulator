using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Reloads the scene a few seconds after the plane crashes, so testing can go on without
    /// stopping Play. It only listens to <see cref="PlaneCrash.Crashed"/>: the crash code does not
    /// know what happens afterwards, and a proper respawn or game-over screen (Phase 5) can
    /// replace this component without touching it.
    /// </summary>
    [RequireComponent(typeof(PlaneCrash))]
    public class RestartOnCrash : MonoBehaviour
    {
        [Tooltip("Seconds to watch the wreck before the scene reloads.")]
        [SerializeField, Min(0f)] private float delay = 4f;

        private PlaneCrash crash;

        private void Awake()
        {
            crash = GetComponent<PlaneCrash>();
        }

        private void OnEnable()
        {
            crash.Crashed += OnCrashed;
        }

        private void OnDisable()
        {
            crash.Crashed -= OnCrashed;
        }

        private void OnCrashed(PlaneCrash crashedPlane)
        {
            Invoke(nameof(Restart), delay);
        }

        private void Restart()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex < 0)
            {
                Debug.LogWarning($"{name}: cannot reload {scene.name}, it is not in the build settings.", this);
                return;
            }

            SceneManager.LoadScene(scene.buildIndex);
        }
    }
}
