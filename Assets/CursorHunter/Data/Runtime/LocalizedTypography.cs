using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace CursorHunter.Data
{
    public static class LocalizedTypography
    {
        private const float OutlineWidth = 0.18f;
        private static readonly Color OutlineColor = new Color32(14, 16, 21, 255);
        private static readonly Dictionary<Material, Material> OutlinedMaterials = new Dictionary<Material, Material>();
        private static readonly Dictionary<Font, TMP_FontAsset> Fonts = new Dictionary<Font, TMP_FontAsset>();
        private static GameTypographySettings _settings;

        public static bool UsesKoreanTheme => LocalizationCatalog.Language == "ko" ||
            LocalizationCatalog.Language.StartsWith("ko-", StringComparison.Ordinal);

        public static GameTypographySettings Settings
        {
            get
            {
                if (_settings == null) _settings = Resources.Load<GameTypographySettings>("GameData/TypographySettings");
                return _settings;
            }
        }

        // Apply once when authoring or creating a label. Layout, alignment and state colors belong to the screen.
        public static void ApplyKoreanTheme(TMP_Text text)
        {
            if (text == null) return;
            var font = Settings != null ? Settings.koreanUiFont : null;
            if (font == null || font.material == null)
                throw new InvalidOperationException("TypographySettings의 한국어 UI 폰트와 기본 머티리얼을 확인하세요.");

            if (text.font != font) text.font = font;
            if (text.fontSharedMaterial != font.material) text.fontSharedMaterial = font.material;
            if (text.fontStyle != FontStyles.Normal) text.fontStyle = FontStyles.Normal;
            if (text.fontWeight != FontWeight.Regular) text.fontWeight = FontWeight.Regular;
            if (text.extraPadding) text.extraPadding = false;
        }

        // Leave words and CJK punctuation to TMP. Keep amounts with their units even
        // when the number is highlighted. Process the display string, never the catalog.
        private sealed class LineBreaks : ITextPreprocessor
        {
            internal static readonly LineBreaks Instance = new LineBreaks();
            private static readonly Regex Units = new Regex(
                @"<[^>\r\n]+>|(?<amount>\d(?:</(?:color|b|i|size)>)*)(?: )(?=(?:%|초|분|시간|개|마리|장|배|단계|레벨|秒|分|個|[sS]\b|(?:seconds?|secs?|minutes?|min|ms|times?|points?|secondes?|secondi|segundos?|Sekunden?|секунд(?:ы|у)?|сек)\b))",
                RegexOptions.CultureInvariant);

            public string PreprocessText(string text)
            {
                if (string.IsNullOrEmpty(text) || !text.Contains(' ')) return text;
                return Units.Replace(text, match => match.Groups["amount"].Success
                    ? match.Groups["amount"].Value + "\u00a0" : match.Value);
            }
        }

        public static void ApplyLineBreaks(TMP_Text label)
        {
            if (label == null || label.textPreprocessor != null) return;
            label.textPreprocessor = LineBreaks.Instance;
        }

        public static TMP_FontAsset GetNumericFont()
        {
            var settings = Settings;
            return settings != null && settings.numericFont != null ? settings.numericFont : GetFont(null);
        }

        // Establish the base appearance even when a screen is first created in a locale with its own font.
        public static TMP_FontAsset GetDefaultUiFont() => ResolveFont(null, false);

        public static TMP_FontAsset GetFont(Font source) => ResolveFont(source, true);

        private static TMP_FontAsset ResolveFont(Font source, bool useLocale)
        {
            Font fallbackSource = null;
            Font supportSource = null;
            if (source == null)
            {
                var settings = Settings;
                if (settings != null)
                {
                    if (useLocale && UsesKoreanTheme && settings.koreanUiFont != null) return settings.koreanUiFont;
                    source = useLocale ? settings.GetSourceFont(LocalizationCatalog.Language) : settings.sourceFont;
                    if (source != settings.sourceFont) fallbackSource = settings.sourceFont;
                    if (source != settings.fallbackFont) supportSource = settings.fallbackFont;
                }
            }
            if (source == null) return TMP_Settings.defaultFontAsset;
            if (!Fonts.TryGetValue(source, out var font) || font == null)
            {
                font = TMP_FontAsset.CreateFontAsset(source);
                font.name = source.name + " Dynamic SDF";
                ConfigureOutline(font.material);
                font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                font.isMultiAtlasTexturesEnabled = true;
                Fonts[source] = font;
            }
            // Untranslated Korean names must still render with a locale-specific primary font.
            if (fallbackSource != null)
            {
                TMP_FontAsset fallback = GetFont(fallbackSource);
                font.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!font.fallbackFontAssetTable.Contains(fallback)) font.fallbackFontAssetTable.Add(fallback);
            }
            if (supportSource != null)
            {
                TMP_FontAsset support = GetFont(supportSource);
                font.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!font.fallbackFontAssetTable.Contains(support)) font.fallbackFontAssetTable.Add(support);
            }
            return font;
        }

        // Preserve authored font assets and share one outlined material per source material.
        public static void ApplyOutline(TMP_Text text)
        {
            if (text == null || text.fontSharedMaterial == null) return;
            ApplyLineBreaks(text);
            Material source = text.fontSharedMaterial;
            // Keep Nanum's native weight and material even when a shared HUD helper requests an outline.
            if (Settings != null && text.font == Settings.koreanUiFont) return;
            if (!source.HasProperty(ShaderUtilities.ID_OutlineWidth) || !source.HasProperty(ShaderUtilities.ID_OutlineColor)) return;
            if (!OutlinedMaterials.TryGetValue(source, out var outlined) || outlined == null)
            {
                outlined = new Material(source) { name = source.name + " UI Outline" };
                ConfigureOutline(outlined);
                OutlinedMaterials[source] = outlined;
                // Reapplying the style must not generate a chain of material copies.
                OutlinedMaterials[outlined] = outlined;
            }
            text.fontSharedMaterial = outlined;
            text.extraPadding = true;
        }

        private static void ConfigureOutline(Material material)
        {
            if (material == null || !material.HasProperty(ShaderUtilities.ID_OutlineWidth) ||
                !material.HasProperty(ShaderUtilities.ID_OutlineColor)) return;
            material.SetColor(ShaderUtilities.ID_OutlineColor, OutlineColor);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, OutlineWidth);
            material.EnableKeyword("OUTLINE_ON");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _settings = null;
            foreach (var material in new HashSet<Material>(OutlinedMaterials.Values))
                if (material != null) UnityEngine.Object.Destroy(material);
            OutlinedMaterials.Clear();
            foreach (var font in Fonts.Values)
            {
                if (font == null) continue;
                if (font.atlasTextures != null)
                    foreach (var atlas in font.atlasTextures) if (atlas != null) UnityEngine.Object.Destroy(atlas);
                if (font.material != null) UnityEngine.Object.Destroy(font.material);
                UnityEngine.Object.Destroy(font);
            }
            Fonts.Clear();
            LocalizationCatalog.Reset();
        }

        public static TextAlignmentOptions Alignment(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleCenter: return TextAlignmentOptions.Center;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                default: return TextAlignmentOptions.BottomRight;
            }
        }
    }
}
