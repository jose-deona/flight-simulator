using FlightSimulator.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Enemies part of the HUD: how many enemies are still flying out of how many the match started
    /// with, from the <see cref="MatchManager"/> in the scene. Scenes without a match (the test scenes)
    /// show "-". Like <see cref="LivesHud"/> it only rebuilds the label when the number changes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class EnemiesHud : MonoBehaviour
    {
        private Label enemiesValue;
        private MatchManager match;

        // Shown value, so the label is only rebuilt when it changes.
        private int shownLeft = int.MinValue;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            enemiesValue = root?.Q<Label>("enemies-value");

            // Fail fast, like the other HUD parts: a renamed element would otherwise throw every frame.
            if (enemiesValue == null)
            {
                Debug.LogError($"{name}: EnemiesHud needs the enemies-value label in the UXML.", this);
                enabled = false;
                return;
            }

            // The HUD is a prefab and cannot point at the scene's match, so it looks for it.
            match = FindAnyObjectByType<MatchManager>();
            shownLeft = int.MinValue;
        }

        private void LateUpdate()
        {
            int left = match != null && match.EnemyCount > 0 ? match.EnemiesLeft : -1;
            if (left == shownLeft)
            {
                return;
            }

            shownLeft = left;
            enemiesValue.text = left >= 0 ? $"{left}/{match.EnemyCount}" : "-";
        }
    }
}
