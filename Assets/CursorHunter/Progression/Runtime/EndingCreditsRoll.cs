using CursorHunter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    // Lives on the full-screen blocker. Button presses belong to the buttons, not the roll.
    internal sealed class EndingCreditsRoll : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const float Speed = 82f;
        private const float HoldMultiplier = 4f;
        private static readonly Color Gold = new Color32(255, 207, 116, 255);
        private DiscoveryCelebration ending;
        private RectTransform viewport, content;
        private Vector2 canvasSize;
        private float start, finish;
        private int? heldPointer;

        internal static void Show(DiscoveryCelebration ending, Sprite confirmFrame, Sprite closeFrame, UnityAction close)
        {
            var roll = ending.Panel.parent.gameObject.AddComponent<EndingCreditsRoll>();
            roll.ending = ending;
            roll.GetComponent<Image>().color = new Color32(9, 19, 36, 255);
            roll.viewport = DiscoveryCelebration.Place("Credits", ending.Panel, Vector2.zero, Vector2.zero);
            roll.viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 18);

            var confirm = ending.AddConfirm("EndingConfirm", confirmFrame, "", close);
            LocalizedTmpLabel.Attach(confirm.GetComponentInChildren<TMP_Text>(), "ui.result.confirm", "확인");
            var confirmRect = (RectTransform)confirm.transform;
            confirmRect.anchorMin = confirmRect.anchorMax = new Vector2(.5f, 0f);
            confirmRect.anchoredPosition = Vector2.up * 80f;
            confirm.Select();

            // The purchase popup is capped at 1000 × 720. Only the ending fills the canvas.
            ending.Panel.anchorMin = Vector2.zero;
            ending.Panel.anchorMax = Vector2.one;
            ending.Panel.offsetMin = ending.Panel.offsetMax = Vector2.zero;
            roll.viewport.anchorMin = Vector2.zero;
            roll.viewport.anchorMax = Vector2.one;
            roll.viewport.offsetMin = new Vector2(112f, 144f);
            roll.viewport.offsetMax = new Vector2(-112f, -32f);

            var corner = DiscoveryCelebration.Place("EndingClose", roll.transform, Vector2.zero, Vector2.one * 76f);
            corner.anchorMin = corner.anchorMax = Vector2.one;
            corner.anchoredPosition = new Vector2(-64f, -64f);
            var face = corner.gameObject.AddComponent<Image>();
            face.sprite = closeFrame;
            face.type = Image.Type.Sliced;
            face.pixelsPerUnitMultiplier = 2f;
            var button = corner.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = new Color32(55, 79, 111, 255);
            colors.selectedColor = colors.highlightedColor = new Color32(82, 129, 191, 255);
            colors.pressedColor = new Color32(31, 49, 74, 255);
            button.colors = colors;
            button.onClick.AddListener(close);
            UiButtonAudioFeedback.Attach(button);
            ending.AddText("Label", corner, "X", Vector2.zero, Vector2.one * 64f, 42f);
            roll.Layout();
        }

        private void Layout()
        {
            float progress = content != null ? Mathf.InverseLerp(start, finish, content.anchoredPosition.y) : 0f;
            if (content != null)
            {
                content.gameObject.SetActive(false);
                Destroy(content.gameObject);
            }

            canvasSize = ((RectTransform)transform).rect.size;
            float width = Mathf.Max(1f, viewport.rect.width);
            float height = Mathf.Max(1f, viewport.rect.height);

            content = DiscoveryCelebration.Place("Scroll", viewport, Vector2.zero, Vector2.zero);
            content.anchorMin = content.anchorMax = new Vector2(.5f, 0f);
            content.pivot = new Vector2(.5f, 1f);
            float offset = 0f;
            void Line(string name, string text, float points, Color color, float gap)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                offset += gap;
                var label = ending.AddText(name, content, text, Vector2.zero, new Vector2(width, points), points);
                label.color = color;
                label.enableAutoSizing = false;
                label.overflowMode = TextOverflowModes.Overflow;
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
                rect.anchoredPosition = Vector2.down * offset;
                // Measure the translated, wrapped lines at their actual width, including manual breaks.
                float lines = Mathf.Ceil(label.GetPreferredValues(text, width, Mathf.Infinity).y);
                rect.sizeDelta = new Vector2(width, lines);
                offset += lines;
            }

            Line("Game", EndingCreditsContent.Title, 72f, Color.white, 0f);
            foreach (var section in EndingCreditsContent.Sections())
            {
                Line("Heading", section.heading, 30f, Gold, 48f);
                Line("Body", section.body, 40f, Color.white, string.IsNullOrWhiteSpace(section.heading) ? 48f : 9f);
            }
            float beforeThanks = offset;
            Line("Thanks", EndingCreditsContent.Thanks, 44f, Gold, 80f);
            content.sizeDelta = new Vector2(width, offset);
            start = height * .23f;
            // Land with the last message centered and still readable until the player leaves.
            finish = (beforeThanks + 80f + offset + height) * .5f;
            content.anchoredPosition = Vector2.up * Mathf.Lerp(start, finish, progress);
        }

        // The progression board can force a canvas rebuild during AfterLanguageChanged.
        // Replace the previous script's lines before the new locale's font is rendered.
        private void OnEnable() => LocalizationCatalog.Changed += RefreshLanguage;

        private void RefreshLanguage()
        {
            if (content != null) Layout();
        }

        private void LateUpdate()
        {
            if (canvasSize != ((RectTransform)transform).rect.size) Layout();
            float y = content.anchoredPosition.y;
            if (y >= finish) return;
            float step = Speed * (heldPointer.HasValue ? HoldMultiplier : 1f) * Mathf.Min(Time.unscaledDeltaTime, .1f);
            content.anchoredPosition = Vector2.up * Mathf.Min(y + step, finish);
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) heldPointer ??= data.pointerId;
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (heldPointer == data.pointerId) heldPointer = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) heldPointer = null;
        }

        private void OnDisable()
        {
            LocalizationCatalog.Changed -= RefreshLanguage;
            heldPointer = null;
        }
    }
}
