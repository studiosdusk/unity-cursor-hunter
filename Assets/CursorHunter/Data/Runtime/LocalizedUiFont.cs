using TMPro;
using UnityEngine;

namespace CursorHunter.Data
{
    /// <summary>Opt-in UI typography, independent of which component supplies the string.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class LocalizedUiFont : MonoBehaviour
    {
        // Wallet rows and cost labels can be cloned after a language has already been applied.
        // Unity must copy the original appearance as well as the currently visible one.
        [SerializeField, HideInInspector] private TMP_FontAsset originalFont;
        [SerializeField, HideInInspector] private Material originalMaterial;
        [SerializeField, HideInInspector] private FontStyles originalStyle;
        [SerializeField, HideInInspector] private FontWeight originalWeight;
        [SerializeField, HideInInspector] private bool originalPadding;
        private TMP_Text label;
        private string appliedLanguage;

        public static void Bind(TMP_Text text)
        {
            if (text is TextMeshProUGUI && !text.TryGetComponent<LocalizedUiFont>(out _))
                text.gameObject.AddComponent<LocalizedUiFont>();
        }

        // Only inspect the authored controls of this screen at construction time.
        // Dedicated numeric faces and unrelated decorative labels keep their own styling.
        public static void BindScreen(GameObject root)
        {
            if (root == null) return;
            var font = LocalizedTypography.Settings.koreanUiFont;
            foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
                if (text.font == font) Bind(text);
        }

        private void OnEnable()
        {
            if (label == null) label = GetComponent<TMP_Text>();
            if (originalFont == null)
            {
                originalFont = label.font;
                originalMaterial = label.fontSharedMaterial;
                originalStyle = label.fontStyle;
                originalWeight = label.fontWeight;
                originalPadding = label.extraPadding;
            }
            LocalizationCatalog.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => LocalizationCatalog.Changed -= Refresh;

        private void Refresh()
        {
            string language = LocalizationCatalog.Language;
            if (appliedLanguage == language) return;
            appliedLanguage = language;
            if (LocalizedTypography.UsesKoreanTheme)
            {
                LocalizedTypography.ApplyKoreanTheme(label);
                return;
            }

            var settings = LocalizedTypography.Settings;
            bool useLocaleFont = settings.GetSourceFont(language) != settings.sourceFont;
            var font = useLocaleFont ? LocalizedTypography.GetFont(null) : originalFont;
            if (label.font != font) label.font = font;
            if (label.fontStyle != originalStyle) label.fontStyle = originalStyle;
            if (label.fontWeight != originalWeight) label.fontWeight = originalWeight;
            if (useLocaleFont)
                LocalizedTypography.ApplyOutline(label);
            else
            {
                if (label.fontSharedMaterial != originalMaterial) label.fontSharedMaterial = originalMaterial;
                if (label.extraPadding != originalPadding) label.extraPadding = originalPadding;
            }
        }
    }
}
