using CursorHunter.Data;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    /// <summary>Shared presentation for discoveries. The caller owns the award and the confirm action.</summary>
    public sealed class DiscoveryCelebration
    {
        public RectTransform Panel { get; }
        public Vector2 AwardCenter { get; }
        private readonly GameObject root;
        private readonly Sprite glow;
        private readonly TMP_FontAsset font;
        private readonly Sequence loop;
        private readonly Sequence intro;
        private static readonly Vector2 Center = new Vector2(.5f, .5f);

        public DiscoveryCelebration(RectTransform parent, string prefix, TraitScreenController progression,
            TMP_FontAsset font, bool reduceMotion = false, float awardCenterY = .08f)
        {
            this.font = font != null ? font : LocalizedTypography.GetDefaultUiFont();
            root = new GameObject(prefix + "Celebration", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var blocker = root.GetComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, .72f);
            blocker.raycastTarget = true;

            float width = Mathf.Clamp(parent.rect.width - 56f, 1f, 1000f);
            float height = Mathf.Clamp(parent.rect.height - 48f, 1f, 720f);
            Panel = Place(prefix + "Panel", rect, Vector2.zero, new Vector2(width, height));
            float raySize = Mathf.Min(width * 1.2f, height * 1.8f);
            AwardCenter = Vector2.up * (height * awardCenterY);
            var rays = Place(prefix + "Rays", Panel, AwardCenter, Vector2.one * raySize);
            var graphic = rays.gameObject.AddComponent<RelicDiscoveryRays>();
            graphic.color = new Color(1f, .75f, .28f, .18f);
            graphic.raycastTarget = false;

            if (!reduceMotion)
            {
                var group = root.GetComponent<CanvasGroup>();
                group.alpha = 0f;
                Panel.localScale = Vector3.one * .88f;
                rays.localScale = Vector3.one * .35f;
                intro = DOTween.Sequence().SetUpdate(true).SetRecyclable(false)
                    .Append(DOTween.To(() => group.alpha, alpha => group.alpha = alpha, 1f, .20f))
                    .Join(Panel.DOScale(Vector3.one, .34f).SetEase(Ease.OutCubic))
                    .Join(rays.DOScale(Vector3.one, .5f).SetEase(Ease.OutCubic));
                loop = DOTween.Sequence().SetUpdate(true).SetRecyclable(false)
                    .Join(rays.DOLocalRotate(Vector3.forward * 8f, 3.2f).SetEase(Ease.InOutSine))
                    .SetLoops(-1, LoopType.Yoyo);
            }

            if (progression == null) return;
            progression.GetRelicDiscoveryEffectSprites(out glow, out var sparkle, out _);
            if (sparkle == null) return;
            for (int i = 0; i < 8; i++)
            {
                float angle = (i * 45f + 15f) * Mathf.Deg2Rad;
                var position = AwardCenter + new Vector2(Mathf.Cos(angle) * width * .36f, Mathf.Sin(angle) * height * .34f);
                var star = AddImage("Sparkle_" + i, Panel, sparkle, position, i % 2 == 0 ? 30f : 20f);
                star.color = new Color(1f, .88f, .52f, .4f);
                loop?.Join(DOTween.To(() => star.color.a, alpha =>
                {
                    var tint = star.color;
                    tint.a = alpha;
                    star.color = tint;
                }, .9f, 2.4f).SetTarget(star));
            }
        }

        public void Close()
        {
            loop?.Kill(false);
            intro?.Kill(false);
            if (root == null) return;
            root.SetActive(false);
            Object.Destroy(root);
        }

        public void AddHalo(string name, RectTransform parent, Vector2 position, float size)
        {
            if (glow == null) return;
            var halo = AddImage(name, parent, glow, position, size * 1.55f);
            halo.color = new Color(1f, .66f, .27f, .42f);
            loop?.Join(halo.transform.DOScale(1.08f, 2.4f).SetEase(Ease.InOutSine));
        }

        public static RectTransform Place(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Center;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image AddImage(string name, Transform parent, Sprite sprite, Vector2 position, float size)
        {
            var image = Place(name, parent, position, Vector2.one * size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        public TMP_Text AddText(string name, Transform parent, string value, Vector2 position, Vector2 size,
            float maxSize, float minSize = 20f)
        {
            var label = Place(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = label.fontSizeMax = maxSize;
            label.fontSizeMin = minSize;
            label.enableAutoSizing = true;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = value;
            LocalizedTypography.ApplyOutline(label);
            LocalizedUiFont.Bind(label);
            return label;
        }

        public Button AddConfirm(string name, Sprite frame, string label, UnityAction onConfirm)
        {
            Vector2 panel = Panel.sizeDelta;
            var size = new Vector2(Mathf.Min(480f, panel.x * .72f), Mathf.Min(88f, panel.y * .14f));
            var rect = Place(name, Panel, Vector2.down * (panel.y * .39f), size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = frame;
            image.type = frame != null ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 2f;
            var button = rect.gameObject.AddComponent<Button>();
            UiButtonAudioFeedback.Attach(button);
            button.targetGraphic = image;
            button.onClick.AddListener(onConfirm);
            AddText("Label", rect, label, Vector2.zero, size - new Vector2(22f, 12f), 46f);
            return button;
        }
    }
}
