using System.Collections;
using System.Text.RegularExpressions;
using CursorHunter.Data;
using CursorHunter.Progression;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Displays one selected content definition in the authored tutorial popup.</summary>
    public sealed class ContentTutorialPopup : MonoBehaviour
    {
        private const string NumberColor = "8CE63C";
        private static readonly Regex NumberWords = new Regex(@"\b(?:one|two|three|four|five|six|seven|eight|nine|ten)\b", RegexOptions.IgnoreCase);
        private GameObject popup;
        private Image icon;
        private TMP_Text title, description;
        private Button close;
        private TutorialContentDefinition current;
        private Coroutine textLoad;
        private RectTransform panel;
        private Vector3 panelScale, closeScale;
        private Sequence openTween;

        public void Configure(GameObject root)
        {
            popup = root;
            panel = root.transform.Find("Popup") as RectTransform;
            icon = root.transform.Find("Popup/TopFrame02/Icon_PopupTitle")?.GetComponent<Image>();
            title = root.transform.Find("Popup/TopFrame02/Text_Title")?.GetComponent<TMP_Text>();
            description = root.transform.Find("Popup/Text_Info")?.GetComponent<TMP_Text>();
            close = root.transform.Find("Button_OK")?.GetComponent<Button>();
            StyleLabel(title, 54f);
            StyleLabel(description, 32f);
            if (close != null) StyleLabel(close.GetComponentInChildren<TMP_Text>(true), 42f);
            if (panel != null && title != null && description != null)
            {
                // Reserve the header and center the whole paragraph in the remaining space.
                // Every guide uses the same type scale and the workbook's explicit line breaks.
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1160f);
                var body = description.rectTransform;
                var header = (RectTransform)title.transform.parent;
                body.offsetMin = new Vector2(44f, 18f);
                body.offsetMax = new Vector2(-44f, -header.rect.height - 18f);
                description.richText = true;
                description.overrideColorTags = false;
            }
            if (panel != null) panelScale = panel.localScale;
            if (close != null) closeScale = close.transform.localScale;
            var previous = root.transform.Find("Button_Prev");
            if (previous != null) previous.gameObject.SetActive(false);
            if (close != null) close.onClick.AddListener(Hide);
            popup.SetActive(false);
        }

        private static void StyleLabel(TMP_Text label, float size)
        {
            if (label == null) return;
            LocalizedTypography.ApplyKoreanTheme(label);
            LocalizedUiFont.Bind(label);
            LocalizedTypography.ApplyLineBreaks(label);
            label.color = Color.white;
            label.enableAutoSizing = false;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.margin = Vector4.zero;
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        public bool TryShow(TutorialContentDefinition content)
        {
            if (popup == null || panel == null || icon == null || title == null || description == null || close == null ||
                content == null || !content.TryValidate(out _)) return false;
            Hide();
            current = content;
            icon.sprite = content.icon;
            icon.preserveAspect = true;
            popup.transform.SetAsLastSibling();
            popup.SetActive(true);
            panel.localScale = panelScale * 0.8f;
            close.transform.localScale = closeScale * 0.8f;
            openTween = DOTween.Sequence().SetUpdate(true).SetRecyclable(false)
                .Join(panel.DOScale(panelScale, 0.28f).SetEase(Ease.OutBack))
                .Join(close.transform.DOScale(closeScale, 0.28f).SetEase(Ease.OutBack));
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            RefreshText();
            return popup.activeInHierarchy;
        }

        public void Hide()
        {
            openTween?.Kill();
            openTween = null;
            if (panel != null) panel.localScale = panelScale;
            if (close != null) close.transform.localScale = closeScale;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            if (textLoad != null) StopCoroutine(textLoad);
            textLoad = null;
            current = null;
            if (popup != null) popup.SetActive(false);
        }

        private void OnLocaleChanged(Locale locale) => RefreshText();

        private void RefreshText()
        {
            if (current == null) return;
            if (textLoad != null) StopCoroutine(textLoad);
            title.text = description.text = string.Empty;
            textLoad = StartCoroutine(LoadText(current));
        }

        private IEnumerator LoadText(TutorialContentDefinition content)
        {
            var request = LocalizationSettings.StringDatabase.GetTableAsync(TutorialContentDefinition.TextTable);
            if (!request.IsDone) yield return request;
            if (current != content) yield break;
            if (request.IsValid() && request.Status == AsyncOperationStatus.Succeeded && request.Result != null)
            {
                // Reading entries directly keeps intentionally empty descriptions blank instead of
                // showing Unity Localization's missing-translation message.
                title.text = request.Result.GetEntry(content.titleKey)?.Value ?? string.Empty;
                string text = request.Result.GetEntry(content.descriptionKey)?.Value ?? string.Empty;
                text = TraitCardTextFormatter.HighlightNumbers(text, NumberColor);
                description.text = NumberWords.Replace(text, "<color=#" + NumberColor + ">$0</color>");
            }
            textLoad = null;
        }

        private void OnDisable() => Hide();
        private void OnDestroy()
        {
            Hide();
            if (close != null) close.onClick.RemoveListener(Hide);
        }
    }
}
