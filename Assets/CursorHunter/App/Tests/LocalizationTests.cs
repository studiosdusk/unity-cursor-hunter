using System;
using CursorHunter.Data;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CursorHunter.App.Tests
{
    public sealed class LocalizationTests
    {
        private string _language;
        [SetUp] public void Setup() { _language = LocalizationCatalog.Language; }
        [TearDown] public void Cleanup() { LocalizationCatalog.SetLanguage(_language); }

        [TestCase("ko", "공격 간격 <color=#89ff66>1.5</color> 초 감소", "공격 간격 <color=#89ff66>1.5</color>\u00a0초 감소")]
        [TestCase("en", "Every 15 seconds\n+10 % damage", "Every 15\u00a0seconds\n+10\u00a0% damage")]
        [TestCase("fr", "Durée 3 secondes", "Durée 3\u00a0secondes")]
        [TestCase("ja", "敵を倒すと、攻撃力が上がる。", "敵を倒すと、攻撃力が上がる。")]
        [TestCase("zh-Hans", "击败怪物，获得奖励。", "击败怪物，获得奖励。")]
        public void LocalizedWrappingKeepsUnitsAndPreservesAuthorText(string locale, string source, string display)
        {
            LocalizationCatalog.SetLanguage(locale);
            var go = new GameObject("localized", typeof(TextMeshProUGUI));
            try
            {
                var label = go.GetComponent<TextMeshProUGUI>();
                LocalizedTypography.ApplyLineBreaks(label);
                label.text = source;
                Assert.That(label.textPreprocessor.PreprocessText(source), Is.EqualTo(display));
                Assert.That(label.text, Is.EqualTo(source));
                Assert.That(TMP_Settings.useModernHangulLineBreakingRules, Is.True);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("ko", "몬스터의", "공격력이")]
        [TestCase("en", "Defeat", "monsters")]
        [TestCase("en", "Wait for", "5 seconds")]
        [TestCase("ko", "대기 시간", "10 초마다")]
        public void RenderedLineMovesWholeWordOrUnitToNextLine(string locale, string first, string next)
        {
            LocalizationCatalog.SetLanguage(locale);
            var canvas = new GameObject("Canvas", typeof(Canvas));
            try
            {
                var label = new GameObject("Body", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.transform.SetParent(canvas.transform, false);
                label.font = LocalizedTypography.GetFont(null);
                label.fontSize = 24f;
                label.textWrappingMode = TextWrappingModes.Normal;
                LocalizedTypography.ApplyLineBreaks(label);
                float width = Mathf.Max(label.GetPreferredValues(first + " " + next.Substring(0, 2)).x,
                    label.GetPreferredValues(next).x) + 1f;
                label.rectTransform.sizeDelta = new Vector2(width, 200);
                label.text = first + " " + next;
                label.ForceMeshUpdate(true);
                Assert.That(label.textInfo.lineCount, Is.EqualTo(2));
                Assert.That(label.textInfo.lineInfo[1].firstCharacterIndex, Is.EqualTo(first.Length + 1));
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void NewLanguagesNormalizeAndNotifyOnlyWhenChanged()
        {
            LocalizationCatalog.SetLanguage("ko");
            int calls = 0;
            Action handler = () => calls++;
            LocalizationCatalog.Changed += handler;
            try
            {
                LocalizationCatalog.SetLanguage(" zh_Hans_CN ");
                Assert.That(LocalizationCatalog.Language, Is.EqualTo("zh-hans-cn"));
                LocalizationCatalog.SetLanguage("ZH-hans-CN");
                Assert.That(calls, Is.EqualTo(1));
                Assert.Throws<ArgumentException>(() => LocalizationCatalog.SetLanguage("bad locale"));
                Assert.That(LocalizationCatalog.Language, Is.EqualTo("zh-hans-cn"));
            }
            finally { LocalizationCatalog.Changed -= handler; }
        }

        [Test]
        public void ExistingEnglishAndKoreanUiEntriesKeepTheirFallbacks()
        {
            LocalizationCatalog.SetLanguage("en");
            string english = LocalizationCatalog.Get("ui.attack", "missing");
            Assert.That(english, Is.Not.EqualTo("missing"));
            LocalizationCatalog.SetLanguage("en-US");
            Assert.That(LocalizationCatalog.Get("ui.attack", "missing"), Is.EqualTo(english));
            LocalizationCatalog.SetLanguage("ko");
            string korean = LocalizationCatalog.Get("ui.attack", "missing");
            LocalizationCatalog.SetLanguage("ja-JP");
            Assert.That(LocalizationCatalog.Get("ui.attack", "missing"), Is.EqualTo("攻撃力"));
            LocalizationCatalog.SetLanguage("nl");
            Assert.That(LocalizationCatalog.Get("ui.attack", "missing"), Is.EqualTo(korean));
            Assert.That(LocalizationCatalog.Get("missing.key", "fallback"), Is.EqualTo("fallback"));
        }

        [Test]
        public void AdditionalUiTranslationsCanBeAddedAsData()
        {
            var codes = new[] { "ko", "en", "ja" };
            var translations = new[] { new LocalizedText { locale = "ja", text = "攻撃力" } };
            Assert.That(GameLanguages.Resolve("ja-jp", codes), Is.EqualTo("ja"));
            Assert.That(LocalizedText.Find(translations, "ja-jp"), Is.EqualTo("攻撃力"));
            Assert.That(GameLanguages.Resolve("fr", codes), Is.EqualTo("ko"));
        }

        [Test]
        public void LocaleFontsUseRegionalParentThenDefaultFont()
        {
            var settings = ScriptableObject.CreateInstance<GameTypographySettings>();
            var fallback = new Font();
            var japanese = new Font();
            try
            {
                settings.sourceFont = fallback;
                settings.localeFonts = new[] { new GameTypographySettings.LocaleFont { locale = "ja", sourceFont = japanese } };
                Assert.That(settings.GetSourceFont("ja-JP"), Is.SameAs(japanese));
                Assert.That(settings.GetSourceFont("fr"), Is.SameAs(fallback));
            }
            finally { Object.DestroyImmediate(settings); Object.DestroyImmediate(fallback); Object.DestroyImmediate(japanese); }
        }

        [Test]
        public void PublishedLocaleFontsRenderNativeNamesAndSharedGameplaySymbols()
        {
            var settings = LocalizedTypography.Settings;
            var fallback = LocalizedTypography.GetDefaultUiFont();
            foreach (string code in GameLanguages.ReadSupported())
            {
                if (code == "ko" || code == "en") continue;
                LocalizationCatalog.SetLanguage(code);
                var primary = LocalizedTypography.GetFont(null);
                Assert.That(primary.sourceFontFile, Is.SameAs(settings.GetSourceFont(code)), code);
                Assert.That(primary, Is.Not.SameAs(fallback), code);
                Assert.That(primary.fallbackFontAssetTable, Does.Contain(fallback), code);
                var settingsTable = AssetDatabase.LoadAssetAtPath<UnityEngine.Localization.Tables.StringTable>(
                    $"Assets/CursorHunter/App/Localization/Settings_{code}.asset");
                string nativeName = settingsTable.GetEntry("settings.language.name." + code).Value;
                foreach (char c in nativeName)
                    Assert.That(primary.HasCharacter(c, false, true), Is.True, code + " " + c);
                foreach (char c in "ⅠⅡⅢⅣⅤ−×%공격력")
                    Assert.That(primary.HasCharacter(c, true, true), Is.True, code + " " + c);
            }
        }

        [Test]
        public void KoreanUiUsesNanumWithItsOriginalUnoutlinedMaterial()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/CursorHunter/UI/font/NanumSquareRound-Bold SDF.asset");
            Assert.That(font, Is.Not.Null);
            Assert.That(LocalizedTypography.Settings.koreanUiFont, Is.SameAs(font));
            LocalizationCatalog.SetLanguage("ko");
            Assert.That(LocalizedTypography.GetFont(null), Is.SameAs(font));
            LocalizationCatalog.SetLanguage("ko-KR");
            Assert.That(LocalizedTypography.GetFont(null), Is.SameAs(font));
            var material = font.material;
            Assert.That(material.IsKeywordEnabled("OUTLINE_ON"), Is.False);
            Assert.That(material.GetFloat(ShaderUtilities.ID_FaceDilate), Is.Zero);
            Assert.That(material.GetFloat(ShaderUtilities.ID_OutlineWidth), Is.Zero);

            void Check(TMP_Text text)
            {
                Assert.That(text.font, Is.SameAs(font), text.name);
                // Opening a preview scene can create a second managed wrapper for the same native asset.
                Assert.That(text.fontSharedMaterial.GetInstanceID(), Is.EqualTo(material.GetInstanceID()), text.name);
                Assert.That(text.fontStyle, Is.EqualTo(FontStyles.Normal), text.name);
                Assert.That(text.fontWeight, Is.EqualTo(FontWeight.Regular), text.name);
                Assert.That(text.extraPadding, Is.False, text.name);
            }
            foreach (var name in new[] { "SettingsPanel", "Title_Canvas" })
            {
                var panel = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/CursorHunter/App/Prefabs/{name}.prefab");
                var labels = panel.GetComponentsInChildren<TMP_Text>(true);
                Assert.That(labels, Is.Not.Empty);
                foreach (var label in labels) Check(label);
            }

            var go = new GameObject("Korean Theme", typeof(RectTransform), typeof(TextMeshProUGUI));
            try
            {
                var label = go.GetComponent<TextMeshProUGUI>();
                label.color = Color.yellow;
                label.fontSize = 46;
                label.fontStyle = FontStyles.Bold;
                label.extraPadding = true;
                LocalizedTypography.ApplyKoreanTheme(label);
                LocalizedTypography.ApplyKoreanTheme(label);
                LocalizedTypography.ApplyOutline(label);
                Check(label);
                Assert.That(label.color, Is.EqualTo(Color.yellow));
                Assert.That(label.fontSize, Is.EqualTo(46f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void DynamicAndNumericFontsKeepTheirOutlinesWithoutMutatingAssets()
        {
            var font = LocalizedTypography.GetDefaultUiFont();
            Assert.That(AssetDatabase.GetAssetPath(font.sourceFontFile), Is.EqualTo("Assets/CursorHunter/Progression/Runtime/Fonts/NotoSansKR-Bold.otf"));
            Assert.That(font.material.GetFloat(ShaderUtilities.ID_OutlineWidth), Is.EqualTo(.18f).Within(.001f));
            Assert.That(font.material.GetColor(ShaderUtilities.ID_OutlineColor).a, Is.EqualTo(1f).Within(.001f));
            Assert.That(font.material.GetColor(ShaderUtilities.ID_OutlineColor).r, Is.EqualTo(14f / 255f).Within(.001f));
            var authored = LocalizedTypography.GetNumericFont();
            float originalWidth = authored.material.GetFloat(ShaderUtilities.ID_OutlineWidth);
            var go = new GameObject("Typography Test", typeof(RectTransform), typeof(TextMeshProUGUI));
            try
            {
                var label = go.GetComponent<TextMeshProUGUI>();
                label.font = authored;
                LocalizedTypography.ApplyOutline(label);
                var outlined = label.fontSharedMaterial;
                Assert.That(outlined, Is.Not.SameAs(authored.material));
                Assert.That(outlined.GetFloat(ShaderUtilities.ID_OutlineWidth), Is.EqualTo(.18f).Within(.001f));
                Assert.That(authored.material.GetFloat(ShaderUtilities.ID_OutlineWidth), Is.EqualTo(originalWidth));
                Assert.That(label.extraPadding, Is.True);
                LocalizedTypography.ApplyOutline(label);
                Assert.That(label.fontSharedMaterial, Is.SameAs(outlined));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void LocalizedLabelUpdatesTextWithoutReplacingItsFontOrStyle()
        {
            var go = new GameObject("Localized Font Test", typeof(RectTransform), typeof(TextMeshProUGUI));
            try
            {
                var label = go.GetComponent<TextMeshProUGUI>();
                var authoredFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                label.font = authoredFont;
                label.fontStyle = FontStyles.Italic;
                var localized = go.AddComponent<LocalizedTmpLabel>();
                LocalizationCatalog.SetLanguage("ko");
                localized.Bind("ui.attack", "공격력");
                Assert.That(label.text, Is.EqualTo(LocalizationCatalog.Get("ui.attack", "공격력")));
                LocalizationCatalog.SetLanguage("en");
                localized.Bind("ui.attack", "공격력");
                Assert.That(label.text, Is.EqualTo(LocalizationCatalog.Get("ui.attack", "공격력")));
                Assert.That(label.font, Is.SameAs(authoredFont));
                Assert.That(label.fontStyle, Is.EqualTo(FontStyles.Italic));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NotoFallbackSupportsKoreanAndLatinCharacters()
        {
            LocalizationCatalog.SetLanguage("ko");
            var settings = Resources.Load<GameTypographySettings>("GameData/TypographySettings");
            var dynamicFont = LocalizedTypography.GetDefaultUiFont();
            Assert.That(dynamicFont.sourceFontFile, Is.SameAs(settings.sourceFont));
            Assert.That(dynamicFont.fallbackFontAssetTable, Does.Contain(LocalizedTypography.GetFont(settings.fallbackFont)));
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/CursorHunter/Data/Resources/GameData/KoreanNotoBold.asset");
            Assert.That(font, Is.Not.Null);
            Assert.That(font.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Dynamic));
            Assert.That(font.fallbackFontAssetTable, Is.Not.Empty);
            Assert.That(font.material.GetFloat(ShaderUtilities.ID_OutlineWidth), Is.EqualTo(.18f).Within(.001f));
            foreach (char c in "초급 공격력 연구 0123456789%")
                Assert.That(font.HasCharacter(c, true, true), Is.True, "Missing " + c);
            foreach (char c in "Research")
                Assert.That(font.HasCharacter(c, true, true), Is.True, "Missing fallback " + c);
        }

        [Test]
        public void LocalePrimaryFontRetainsKoreanFontForUntranslatedNames()
        {
            var settings = Resources.Load<GameTypographySettings>("GameData/TypographySettings");
            var original = settings.localeFonts;
            try
            {
                Font latin = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
                Assert.That(latin, Is.Not.Null);
                settings.localeFonts = new[] { new GameTypographySettings.LocaleFont { locale = "fr", sourceFont = latin } };
                LocalizationCatalog.SetLanguage("fr-CA");
                var primary = LocalizedTypography.GetFont(null);
                Assert.That(primary.sourceFontFile, Is.SameAs(latin));
                Assert.That(LocalizedTypography.GetDefaultUiFont().sourceFontFile, Is.SameAs(settings.sourceFont));
                Assert.That(primary.fallbackFontAssetTable, Does.Contain(LocalizedTypography.GetFont(settings.sourceFont)));
                Assert.That(LocalizedTypography.GetFont(null), Is.SameAs(primary), "Repeated selection reuses the cached font.");
            }
            finally { settings.localeFonts = original; }
        }
    }
}
