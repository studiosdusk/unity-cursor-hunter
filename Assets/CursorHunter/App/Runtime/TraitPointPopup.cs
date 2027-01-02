using System.Collections.Generic;
using CursorHunter.Combat;
using UnityEngine;
using UnityEngine.UI;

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
        private readonly Queue<Sprite> queuedIcons = new Queue<Sprite>();
        private Image feather;
        private float elapsed;

        private void Awake()
        {
            rect = (RectTransform)transform;
            group = GetComponent<CanvasGroup>();
        }

        public void Play(int levels, CombatRunController source, Sprite featherIcon = null, int featherLevels = 0)
        {
            if (levels <= 0) return;
            combat = source;
            // One entry per +1, including the levels reached after the feather caps.
            for (int i = 0; i < levels; ++i)
                queuedIcons.Enqueue(i < featherLevels ? featherIcon : null);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void OnEnable() => BeginRise();

        private void OnDisable()
        {
            combat = null;
            queuedIcons.Clear();
            if (feather != null) feather.gameObject.SetActive(false);
            elapsed = 0f;
        }

        private void BeginRise()
        {
            Sprite icon = queuedIcons.Count == 0 ? null : queuedIcons.Dequeue();
            if (icon != null && feather == null)
            {
                var child = new GameObject("RainbowFeather", typeof(RectTransform), typeof(Image));
                child.layer = gameObject.layer;
                feather = child.GetComponent<Image>();
                feather.raycastTarget = false;
                feather.preserveAspect = true;
                var slot = feather.rectTransform;
                slot.SetParent(rect, false);
                slot.anchorMin = slot.anchorMax = new Vector2(1f, .5f);
                slot.pivot = new Vector2(0f, .5f);
                slot.sizeDelta = Vector2.one * 64f;
                slot.anchoredPosition = Vector2.right * 8f;
            }
            if (feather != null)
            {
                feather.sprite = icon;
                feather.gameObject.SetActive(icon != null);
            }
            elapsed = 0f;
            Render(0f);
        }

        private void Update()
        {
            if (combat != null && combat.IsPaused) return;
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                if (queuedIcons.Count == 0) Hide();
                else BeginRise();
                return;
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
