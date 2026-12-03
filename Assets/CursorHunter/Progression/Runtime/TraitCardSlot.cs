using System;
using System.Collections;
using System.Text.RegularExpressions;
using CursorHunter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;

namespace CursorHunter.Progression
{
    /// <summary>Presentation only; the canvas commits a clicked card before animating it.</summary>
    [DisallowMultipleComponent]
    public sealed class TraitCardSlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private TextMeshProUGUI title;
        [SerializeField] private TextMeshProUGUI description;
        [SerializeField] private ImageReferences visuals;
        [SerializeField, Tooltip("설명 문구 속 수치(숫자와 % 기호)의 글자 색.")]
        private Color numberColor = new Color32(140, 230, 60, 255);
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TraitCardFlipView flip;
        [SerializeField] private UnityEngine.UI.Image revealGlow;
        [Tooltip("카드를 선택하는 순간에 재생하는 섬광입니다.")]
        [SerializeField] private UnityEngine.UI.RawImage revealBurst;
        [SerializeField] private Vector2Int burstGrid = new Vector2Int(6, 4);
        [SerializeField, Min(1)] private int burstFrames = 24;
        [SerializeField, Min(1)] private float hoverScale = 1.06f;
        [SerializeField, Min(.01f)] private float hoverSeconds = .14f;
        [Header("골드 등급 (일반 카드는 프리팹의 원래 모습을 그대로 사용)")]
        [SerializeField] private UnityEngine.UI.Image cardFrame;
        [SerializeField] private GoldStyle gold = new GoldStyle();

        [Serializable]
        public sealed class GoldStyle
        {
            public Sprite frame;
            public Color titleColor = new Color32(86, 52, 12, 255);
            public Color descriptionColor = new Color32(104, 66, 18, 255);
            [Tooltip("골드 카드 설명 문구 속 수치(숫자와 % 기호)의 글자 색. 밝은 황금 배경에서 읽히도록 다홍색입니다.")]
            public Color numberColor = new Color32(230, 45, 20, 255);
            [Tooltip("뒤집혀 앞면이 보이는 순간의 빛 색상입니다.")]
            public Color revealGlowColor = new Color32(255, 205, 80, 255);
            [Tooltip("골드 카드를 선택하는 순간의 섬광입니다.")]
            public Texture revealBurst;
            [Tooltip("공개된 골드 카드에만 켜는 장식입니다.")]
            public GameObject decoration;
        }

        [Serializable]
        public sealed class ImageReferences
        {
            public UnityEngine.UI.Image icon;
        }

        private LocalizedString titleString, descriptionString;
        private TraitCardDefinition definition;
        private Action<TraitCardSlot> select;
        private bool selectable, hoverable;
        private Vector3 restingScale;
        private bool hasRestingScale;
        private Coroutine hoverAnimation;
        private bool hasNormalStyle;
        private Sprite normalFrame;
        private Color normalTitleColor, normalDescriptionColor, normalGlowColor;
        private Texture normalBurst;
        private static readonly Regex Words = new Regex(@"\S+");
        public string CardId => definition == null ? null : definition.stableId;
        public UnityEngine.UI.Image Icon => visuals.icon;
        public bool IsSelectable => selectable;
        public bool IsLocked => definition != null && flip != null && flip.IsShowingBack;
        /// <summary>False for a locked card. While flipping, the gold front stays hidden until the face swap.</summary>
        public bool ShowsGold { get; private set; }
        public string DisplayedTitle => title.text;
        public string DisplayedDescription => description.text;

        public void Bind(Action<TraitCardSlot> onSelect)
        {
            select = onSelect;
            RememberScale();
            flip.RevealCompleted -= HandleRevealCompleted;
            flip.RevealCompleted += HandleRevealCompleted;
        }

        public void Display(TraitCardDefinition card, bool revealed, bool allowSelection)
        {
            Unsubscribe();
            definition = card;
            selectable = card != null && revealed && allowSelection;
            hoverable = card != null && (!revealed || allowSelection);
            group.alpha = card == null ? 0 : 1;
            group.blocksRaycasts = card != null;
            group.interactable = selectable;
            title.text = description.text = string.Empty;
            visuals.icon.sprite = card == null ? null : card.presentation.icon;
            visuals.icon.enabled = true;
            visuals.icon.preserveAspect = true;
            title.raycastTarget = description.raycastTarget = visuals.icon.raycastTarget = false;
            flip.Present(card != null && revealed);
            ResetHover();
            ApplyRank(card != null && revealed && card.rank == TraitCardRank.Gold);
            SetBurst(1);
            if (card == null || !revealed) return;
            titleString = new LocalizedString("TraitCard", card.presentation.textKey + ".title");
            descriptionString = new LocalizedString("TraitCard", card.presentation.textKey + ".description");
            titleString.StringChanged += SetTitle;
            descriptionString.StringChanged += SetDescription;
        }

        /// <summary>Turns the card face down so a flip can bring the front back.</summary>
        public void BeginReveal()
        {
            flip.PrepareReveal();
            Display(definition, true, false);
        }

        public void CompleteReveal() => flip.CompleteReveal();

        private void HandleRevealCompleted(bool revealed)
        {
            if (!isActiveAndEnabled) return;
            selectable = hoverable = revealed && definition != null;
            group.interactable = selectable;
        }

        public void SelectionFrame(float progress, bool selected)
        {
            selectable = false;
            hoverable = false;
            group.interactable = false;
            group.alpha = selected ? 1 : 1 - Mathf.SmoothStep(0, 1, progress);
            ResetHover();
            SetBurst(selected ? Mathf.Clamp01(progress / .65f) : 1);
        }

        private void SetBurst(float progress)
        {
            if (revealBurst == null || revealBurst.texture == null) return;
            revealBurst.enabled = progress > 0 && progress < 1;
            if (!revealBurst.enabled) return;
            int columns = Mathf.Max(1, burstGrid.x), rows = Mathf.Max(1, burstGrid.y);
            int count = Mathf.Clamp(burstFrames, 1, columns * rows);
            int frame = Mathf.Min(count - 1, Mathf.FloorToInt(progress * count));
            // Half-texel inset keeps adjacent atlas frames out of bilinear filtering.
            float xInset = .5f / revealBurst.texture.width, yInset = .5f / revealBurst.texture.height;
            revealBurst.uvRect = new Rect((float)(frame % columns) / columns + xInset,
                1f - (float)(frame / columns + 1) / rows + yInset,
                1f / columns - xInset * 2, 1f / rows - yInset * 2);
        }

        // Slots are reused, so every Display writes the complete style for either rank.
        private void ApplyRank(bool showGold)
        {
            if (!hasNormalStyle)
            {
                if (cardFrame != null) normalFrame = cardFrame.sprite;
                normalTitleColor = title.color;
                normalDescriptionColor = description.color;
                if (revealBurst != null) normalBurst = revealBurst.texture;
                if (revealGlow != null) normalGlowColor = revealGlow.color;
                hasNormalStyle = true;
            }
            ShowsGold = showGold;
            if (cardFrame != null) cardFrame.sprite = showGold && gold.frame != null ? gold.frame : normalFrame;
            title.color = showGold ? gold.titleColor : normalTitleColor;
            description.color = showGold ? gold.descriptionColor : normalDescriptionColor;
            if (revealBurst != null)
                revealBurst.texture = showGold && gold.revealBurst != null ? gold.revealBurst : normalBurst;
            if (revealGlow != null) revealGlow.color = showGold ? gold.revealGlowColor : normalGlowColor;
            if (gold.decoration != null) gold.decoration.SetActive(showGold);
        }

        private void RememberScale()
        {
            if (hasRestingScale) return;
            restingScale = transform.localScale;
            hasRestingScale = true;
        }

        private void ResetHover()
        {
            RememberScale();
            if (hoverAnimation != null) StopCoroutine(hoverAnimation);
            hoverAnimation = null;
            transform.localScale = restingScale;
        }

        private void Hover(bool entered)
        {
            if (!hoverable || flip.IsRevealPending) return;
            RememberScale();
            if (hoverAnimation != null) StopCoroutine(hoverAnimation);
            hoverAnimation = StartCoroutine(ScaleTo(restingScale * (entered ? hoverScale : 1)));
        }

        private IEnumerator ScaleTo(Vector3 destination)
        {
            Vector3 start = transform.localScale;
            float elapsed = 0;
            while (elapsed < hoverSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / hoverSeconds);
                transform.localScale = Vector3.LerpUnclamped(start, destination, 1 - Mathf.Pow(1 - t, 3));
                yield return null;
            }
            transform.localScale = destination;
            hoverAnimation = null;
        }

        private void SetTitle(string text) { if (title != null) title.text = text; }
        private void SetDescription(string text)
        {
            if (description != null && definition != null)
                // Preserve whole Korean words locally, without changing the project's TMP settings.
                description.text = Words.Replace(TraitCardTextFormatter.HighlightNumbers(
                    TraitCardTextFormatter.Format(text, definition.gameplay), ColorUtility.ToHtmlStringRGB(ShowsGold ? gold.numberColor : numberColor)),
                    "<nobr>$0</nobr>");
        }
        private void Unsubscribe()
        {
            if (titleString != null) titleString.StringChanged -= SetTitle;
            if (descriptionString != null) descriptionString.StringChanged -= SetDescription;
            titleString = descriptionString = null;
        }
        private void OnDisable() { Unsubscribe(); selectable = hoverable = false; ResetHover(); SetBurst(1); }
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && selectable && !flip.IsRevealPending) select?.Invoke(this);
        }
        public void OnPointerEnter(PointerEventData e) => Hover(true);
        public void OnPointerExit(PointerEventData e) => Hover(false);
    }
}
