using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Short point light that lights up what is around an explosion and fades out, then
    /// removes itself. Its own component, so it does not need whoever spawned the explosion
    /// to keep running a coroutine (a missile is gone by the time the light fades).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class ExplosionFlash : MonoBehaviour
    {
        private Light flash;
        private float intensity;
        private float duration;
        private float elapsed;

        public void Play(Color colour, float startIntensity, float fadeDuration, float range)
        {
            flash = GetComponent<Light>();
            flash.type = LightType.Point;
            flash.color = colour;
            flash.range = range;
            flash.intensity = startIntensity;

            intensity = startIntensity;
            duration = Mathf.Max(0.01f, fadeDuration);
            elapsed = 0f;
        }

        private void Update()
        {
            if (flash == null)
            {
                return;
            }

            elapsed += Time.deltaTime;
            flash.intensity = intensity * Mathf.Clamp01(1f - elapsed / duration);
            if (elapsed >= duration)
            {
                Destroy(gameObject);
            }
        }
    }
}
