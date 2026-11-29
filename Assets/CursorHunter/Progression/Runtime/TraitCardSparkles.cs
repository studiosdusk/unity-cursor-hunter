using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    /// <summary>Twinkles the authored sparkles of a gold card; runs while the object is active.</summary>
    [DisallowMultipleComponent]
    public sealed class TraitCardSparkles : MonoBehaviour
    {
        [SerializeField] private Graphic[] sparkles;
        [SerializeField, Min(.1f)] private float cycleSeconds = 1.4f;

        private float startedAt;

        private void OnEnable()
        {
            startedAt = Time.unscaledTime;
            Apply(0);
        }

        private void Update() => Apply(Time.unscaledTime - startedAt);

        private void Apply(float seconds)
        {
            if (sparkles == null) return;
            for (int i = 0; i < sparkles.Length; i++)
            {
                if (sparkles[i] == null) continue;
                // An irrational step keeps neighbouring sparkles out of phase for any count.
                float phase = Mathf.Repeat(seconds / cycleSeconds + i * .618f, 1);
                float pulse = Mathf.Sin(phase * Mathf.PI);
                pulse *= pulse;
                sparkles[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(.35f, 1, pulse);
                sparkles[i].canvasRenderer.SetAlpha(pulse);
            }
        }
    }
}
