using TMPro;
using UnityEngine;

namespace CursorHunter.Data
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class LocalizedTmpLabel : MonoBehaviour
    {
        [SerializeField] private string key;
        [SerializeField] private string fallback;
        private TMP_Text _text;
        private object[] _formatArguments;

        private bool pending;
        private TMP_FontAsset authoredFont;
        private Material authoredMaterial;
        private bool authoredPadding;

        public static void Attach(TMP_Text text, string localizationKey, string fallbackText)
        {
            if (text == null) return;
            if (!text.TryGetComponent<LocalizedTmpLabel>(out var label))
                label = text.gameObject.AddComponent<LocalizedTmpLabel>();
            label.Bind(localizationKey, fallbackText);
        }

        internal void BindPending(string fallbackText)
        {
            Unbind();
            fallback = fallbackText;
            pending = true;
        }

        public void Bind(string localizationKey, string fallbackText)
        {
            pending = false;
            key = localizationKey;
            fallback = fallbackText;
            _formatArguments = null;
            Refresh();
        }

        public void BindFormat(
            string localizationKey,
            string fallbackFormat,
            params object[] arguments)
        {
            pending = false;
            key = localizationKey;
            fallback = fallbackFormat;
            _formatArguments = arguments;
            Refresh();
        }

        public void Unbind()
        {
            RestoreFont();
            pending = false;
            key = string.Empty;
            fallback = string.Empty;
            _formatArguments = null;
        }

        private void OnEnable() { LocalizationCatalog.Changed += Refresh; Refresh(); }
        private void OnDisable() { LocalizationCatalog.Changed -= Refresh; }
        private void Refresh()
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            if (pending && LocalizationCatalog.TryFindLabel(fallback, out key)) pending = false;
            if (_text == null || string.IsNullOrEmpty(key)) return;
            LocalizedTypography.ApplyLineBreaks(_text);
            if (!TryGetComponent<LocalizedUiFont>(out _)) ApplyLocaleFont();
            _text.text = _formatArguments == null
                ? LocalizationCatalog.Get(key, fallback)
                : LocalizationCatalog.Format(key, fallback, _formatArguments);
        }

        private void ApplyLocaleFont()
        {
            var settings = LocalizedTypography.Settings;
            if (settings != null && settings.GetSourceFont(LocalizationCatalog.Language) != settings.sourceFont)
            {
                var font = LocalizedTypography.GetFont(null);
                if (font == null || _text.font == font) return;
                if (authoredFont == null)
                {
                    authoredFont = _text.font;
                    authoredMaterial = _text.fontSharedMaterial;
                    authoredPadding = _text.extraPadding;
                }
                _text.font = font;
                LocalizedTypography.ApplyOutline(_text);
            }
            else RestoreFont();
        }

        private void RestoreFont()
        {
            if (authoredFont != null && _text != null)
            {
                _text.font = authoredFont;
                _text.fontSharedMaterial = authoredMaterial;
                _text.extraPadding = authoredPadding;
                authoredFont = null;
                authoredMaterial = null;
            }
        }
    }
}
