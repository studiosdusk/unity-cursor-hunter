using CursorHunter.Combat;
using UnityEngine;

namespace CursorHunter.App
{
    /// <summary>Replays the same authored book and +1 for each level crossed.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public sealed class TraitPointPopup : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float duration = 0.95f;
        [SerializeField, Min(0f)] private float riseDistance = 168f;

        private RectTransform rect;
        private CanvasGroup group;
        private CombatRunController combat;
        private int remaining;
        private float elapsed;

        private void Awake()
        {
            rect = (RectTransform)transform;
            group = GetComponent<CanvasGroup>();
        }

        public void Play(int levels, CombatRunController source)
        {
            if (levels <= 0) return;
            combat = source;
            remaining += levels;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void OnEnable() => Render(0f);

        private void OnDisable()
        {
            combat = null;
            remaining = 0;
            elapsed = 0f;
        }

        private void Update()
        {
            if (combat != null && combat.IsPaused) return;
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                if (--remaining <= 0)
                {
                    Hide();
                    return;
                }
                elapsed = 0f;
            }
            Render(elapsed / duration);
        }

        private void Render(float t)
        {
            // Clear the XP label quickly, then slow down while the reward is readable.
            float inverse = 1f - t;
            rect.anchoredPosition = Vector2.up * (riseDistance * (1f - inverse * inverse * inverse));
            float scale = t < 0.16f
                ? Mathf.SmoothStep(0.65f, 1.12f, t / 0.16f)
                : Mathf.SmoothStep(1.12f, 1f, (t - 0.16f) / 0.16f);
            rect.localScale = Vector3.one * scale;
            group.alpha = Mathf.Lerp(0.25f, 1f, t / 0.1f) * Mathf.SmoothStep(1f, 0f, (t - 0.62f) / 0.38f);
        }
    }
}
