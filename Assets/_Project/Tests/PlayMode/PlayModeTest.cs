using System.Collections;
using FlightSimulator.AI;
using FlightSimulator.Flight;
using FlightSimulator.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FlightSimulator.Tests
{
    /// <summary>
    /// Base of the tests that need the game running. Each one gets an empty scene, normal settings and a clock
    /// that moves one physics step per frame, however fast the computer is, and the same luck: the tests always
    /// see the same flight and the same bullets, and do not have to wait for them in real time.
    /// </summary>
    public abstract class PlayModeTest
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/";

        private SavedPlayerData saved;
        private Scene scene;

        [SetUp]
        public void PrepareTheGame()
        {
            saved = new SavedPlayerData();
            GameSettings.ResetToDefaults();

            // In silence, and going on when whoever runs them looks at another window meanwhile.
            GameSettings.Volume = 0f;
            GameSettings.PauseOnFocusLoss = false;

            Time.captureDeltaTime = Time.fixedDeltaTime;
            Random.InitState(1);
            scene = SceneManager.CreateScene("Test " + System.Guid.NewGuid());
            SceneManager.SetActiveScene(scene);
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            MatchWorld.Seed = null;
            saved.Restore();

            // A test that loaded a scene of the game has already closed the empty one.
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After " + System.Guid.NewGuid()));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        /// <summary>A plane of the game, in the air and with nobody at the controls: the test moves its <see cref="PlaneController.Input"/>.</summary>
        /// <param name="setUp">What to change before the plane wakes up.</param>
        /// <param name="prefabName">Which plane. The player's unless the test needs another one.</param>
        protected static PlaneController SpawnPlane(Vector3 position, float speed, System.Action<GameObject> setUp = null, string prefabName = "PlayerPlane")
        {
            // Nothing under an inactive object wakes up, so there is time to change the plane.
            GameObject hangar = new GameObject("Hangar");
            hangar.SetActive(false);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + prefabName + ".prefab");
            GameObject plane = Object.Instantiate(prefab, position, Quaternion.identity, hangar.transform);
            if (plane.TryGetComponent(out PlayerPlaneInput player))
            {
                player.enabled = false;
                plane.GetComponent<RestartOnCrash>().enabled = false;
            }

            if (plane.TryGetComponent(out WaypointPilot pilot))
            {
                Object.DestroyImmediate(pilot);
            }

            setUp?.Invoke(plane);

            plane.transform.SetParent(null, true);
            Object.Destroy(hangar);

            PlaneController controller = plane.GetComponent<PlaneController>();
            controller.Input.Throttle = 0.5f;
            plane.GetComponent<Rigidbody>().linearVelocity = plane.transform.forward * speed;
            return controller;
        }

        /// <summary>Lets the game run. Counted in frames, so it also works with the match paused.</summary>
        protected static IEnumerator Seconds(float seconds)
        {
            int frames = Mathf.CeilToInt(seconds / Time.fixedDeltaTime);
            for (int i = 0; i < frames; i++)
            {
                yield return null;
            }
        }

        /// <summary>Opens a scene of the game, instead of the empty one, and lets it start.</summary>
        protected static IEnumerator Open(string sceneName)
        {
            yield return SceneManager.LoadSceneAsync(sceneName);
            yield return null;
        }
    }
}
