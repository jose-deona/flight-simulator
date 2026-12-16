using FlightSimulator.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Score part of the HUD, from the <see cref="ScoreManager"/> in the scene. Scenes without a score
    /// (the test scenes) show "-". Like <see cref="EnemiesHud"/> it only rebuilds the label when the
    /// number changes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ScoreHud : MonoBehaviour
    {
        private Label scoreValue;
        private ScoreManager score;

        // Shown value, so the label is only rebuilt when it changes.
        private int shownScore = int.MinValue;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            scoreValue = root?.Q<Label>("score-value");

            // Fail fast, like the other HUD parts: a renamed element would otherwise throw every frame.
            if (scoreValue == null)
            {
                Debug.LogError($"{name}: ScoreHud needs the score-value label in the UXML.", this);
                enabled = false;
                return;
            }

            // The HUD is a prefab and cannot point at the scene's score, so it looks for it.
            score = FindAnyObjectByType<ScoreManager>();
            shownScore = int.MinValue;
        }

        private void LateUpdate()
        {
            int value = score != null ? score.Score : -1;
            if (value == shownScore)
            {
                return;
            }

            shownScore = value;
            scoreValue.text = value >= 0 ? value.ToString() : "-";
        }
    }
}
