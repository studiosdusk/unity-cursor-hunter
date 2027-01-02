using CursorHunter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Short-lived reward and execution cues, projected once at the kill position.</summary>
    internal sealed class RelicProcFeedback
    {
        // A burst of doubled rewards should never displace an execution cue.
        private readonly Popup[] _clovers = new Popup[8];
        private readonly Popup[] _krakens = new Popup[8];
        private readonly RectTransform _layer;
        private readonly Canvas _canvas;
        private readonly TMP_FontAsset _font;
        private Camera _worldCamera;

        public RelicProcFeedback(RectTransform parent, TMP_FontAsset font)
        {
            _font = font;
            _layer = CreateRect("RelicProcFeedback", parent);
            _layer.anchorMin = Vector2.zero;
            _layer.anchorMax = Vector2.one;
            _layer.offsetMin = _layer.offsetMax = Vector2.zero;
            _layer.SetAsFirstSibling();
            _canvas = _layer.gameObject.AddComponent<Canvas>().rootCanvas;
        }

        public void ShowClover(Vector3 worldPosition, Sprite icon) => Show(_clovers, worldPosition, icon);
        public void ShowKraken(Vector3 worldPosition, Sprite icon) => Show(_krakens, worldPosition, icon);

        private void Show(Popup[] pool, Vector3 worldPosition, Sprite icon)
        {
            if (icon == null || _layer == null || _canvas == null) return;
            if (_worldCamera == null || !_worldCamera.isActiveAndEnabled) _worldCamera = Camera.main;
            if (_worldCamera == null) return;
            Vector3 screen = _worldCamera.WorldToScreenPoint(worldPosition);
            Camera uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (screen.z <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _layer, screen, uiCamera, out Vector2 point) || !_layer.rect.Contains(point)) return;

            int index = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null || !pool[i].Active) { index = i; break; }
                if (pool[i].Age > pool[index].Age) index = i;
            }
            pool[index] ??= new Popup(_layer, _font, pool == _clovers);
            pool[index].Play(point, _layer.rect, icon);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            foreach (var popup in _clovers) popup?.Advance(deltaTime);
            foreach (var popup in _krakens) popup?.Advance(deltaTime);
        }

        public void Clear()
        {
            foreach (var popup in _clovers) popup?.Hide();
            foreach (var popup in _krakens) popup?.Hide();
        }

        private static RectTransform CreateRect(string name, RectTransform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private sealed class Popup
        {
            private readonly RectTransform _root, _badge, _slash;
            private readonly CanvasGroup _group;
            private readonly Image _icon;
            private readonly bool _clover;
            private Vector2 _offset;
            public bool Active { get; private set; }
            public float Age { get; private set; }

            public Popup(RectTransform parent, TMP_FontAsset font, bool clover)
            {
                _clover = clover;
                _root = CreateRect(clover ? "CloverProc" : "KrakenProc", parent);
                _group = _root.gameObject.AddComponent<CanvasGroup>();
                _group.blocksRaycasts = _group.interactable = false;
                if (!clover)
                {
                    _slash = CreateRect("Slash", _root);
                    _slash.localRotation = Quaternion.Euler(0f, 0f, 42f);
                    AddDiamond(_slash, 1f, new Color32(249, 72, 39, 220));
                    AddDiamond(_slash, .72f, new Color32(255, 242, 185, 255));
                }
                _badge = CreateRect("Badge", _root);
                _icon = CreateRect("Icon", _badge).gameObject.AddComponent<Image>();
                _icon.raycastTarget = false;
                _icon.preserveAspect = true;
                _icon.rectTransform.sizeDelta = Vector2.one * 44f;
                if (!clover) return;

                _icon.rectTransform.anchoredPosition = new Vector2(-18f, 0f);
                var label = CreateRect("Multiplier", _badge).gameObject.AddComponent<TextMeshProUGUI>();
                label.raycastTarget = false;
                label.rectTransform.anchoredPosition = new Vector2(18f, 0f);
                if (font != null) label.font = font;
                label.fontSize = 27f;
                label.fontStyle = FontStyles.Bold;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color32(238, 255, 157, 255);
                label.text = "×2";
                LocalizedTypography.ApplyOutline(label);
            }

            // Stretch two rotated squares together for a tapered slash without a runtime texture.
            private static void AddDiamond(RectTransform parent, float size, Color color)
            {
                var image = CreateRect("Streak", parent).gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                image.color = color;
                image.rectTransform.sizeDelta = Vector2.one * size;
                image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            public void Play(Vector2 point, Rect bounds, Sprite sprite)
            {
                _icon.sprite = sprite;
                _root.anchoredPosition = point;
                // Damage numbers rise above the target. Keep the two badges on opposite sides.
                float margin = _clover ? 46f : 25f;
                float x = Mathf.Clamp(point.x + (_clover ? 53f : -41f), bounds.xMin + margin, bounds.xMax - margin);
                float y = Mathf.Clamp(point.y - (_clover ? 36f : 12f), bounds.yMin + 26f, bounds.yMax - 52f);
                _offset = new Vector2(x, y) - point;
                Active = true;
                Age = 0f;
                _root.gameObject.SetActive(true);
                Advance(0f);
            }

            public void Advance(float dt)
            {
                if (!Active) return;
                Age += dt;
                float t = Age / (_clover ? .65f : .45f);
                if (t >= 1f) { Hide(); return; }

                float pop = Mathf.Clamp01(Age / .18f) - 1f;
                float scale = 1f + pop * pop * (1.6f + 2.2f * pop);
                float rise = (2f - t) * t * (_clover ? 24f : 12f);
                _group.alpha = 1f - Mathf.SmoothStep(0f, 1f, (t - .6f) / .4f);
                _badge.anchoredPosition = _offset + Vector2.up * rise;
                _badge.localScale = Vector3.one * scale;
                if (_clover)
                {
                    _icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, pop * 28f);
                    return;
                }
                float cut = Mathf.Clamp01(Age / .18f);
                _slash.localScale = new Vector3(10f + 62f * (2f - cut) * cut, 8f * (1f - cut), 1f);
                _icon.rectTransform.localScale = new Vector3(1f, Mathf.SmoothStep(.2f, 1f, Age / .09f), 1f);
            }

            public void Hide()
            {
                if (!Active) return;
                Active = false;
                _root.gameObject.SetActive(false);
            }
        }
    }
}
