#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CursorHunter.Data;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class SettingsPanelPlayModeTests
    {
        private static string Translation(string code, string key)
        {
            var table = AssetDatabase.LoadAssetAtPath<StringTable>(
                $"Assets/CursorHunter/App/Localization/Settings_{code}.asset");
            return table.GetEntry(key).Value;
        }

        [UnityTest]
        public IEnumerator LanguageButtonsPersistAndRestoreTheUnityLocale()
        {
            const string preference = "CursorHunter.Language";
            bool hadCode = PlayerPrefs.HasKey(preference);
            string previous = PlayerPrefs.GetString(preference);
            yield return LocalizationSettings.InitializationOperation;
            var previousLocale = LocalizationSettings.SelectedLocale;
            var previousLanguage = LocalizationCatalog.Language;
            var existing = Object.FindAnyObjectByType<LanguageSelectorController>();
            var canvas = new GameObject("Settings Test", typeof(Canvas));
            var selector = LanguageSelectorController.EnsureRuntime();
            try
            {
                PlayerPrefs.SetString(preference, "not-shipped");
                yield return null;
                yield return null;
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("ko");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab");
                var panel = Object.Instantiate(prefab, canvas.transform);
                var row = panel.transform.Find("Menu/SettingsCard/LanguageRow");
                var label = row.GetComponent<SettingsMenuRow>().Value;
                var title = panel.transform.Find("Menu/SettingsCard/Title").GetComponent<TMP_Text>();
                IEnumerator WaitFor(string code)
                {
                    string caption = Translation(code, "settings.title");
                    for (int i = 0; i < 120; i++)
                    {
                        yield return null;
                        if (title.text == caption && LocalizationCatalog.Language == code) break;
                    }
                    Assert.That(title.text, Is.EqualTo(caption));
                    Assert.That(label.text, Is.EqualTo(Translation(code, "settings.language.name." + code)));
                    Assert.That(LocalizationSettings.SelectedLocale.Identifier.Code, Is.EqualTo(code));
                    Assert.That(LocalizationCatalog.Language, Is.EqualTo(code));
                    Assert.That(PlayerPrefs.GetString(preference), Is.EqualTo(code));
                }
                row.Find("Right").GetComponent<Button>().onClick.Invoke();
                yield return WaitFor("en");
                panel.SetActive(false);
                panel.SetActive(true);
                yield return WaitFor("en");
                row.Find("Left").GetComponent<Button>().onClick.Invoke();
                yield return WaitFor("ko");
                row.Find("LanguageValue").GetComponent<Button>().onClick.Invoke();
                yield return WaitFor("en");
                if (existing == null)
                {
                    Object.Destroy(selector.gameObject);
                    yield return null;
                    LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("ko");
                    yield return LocalizationSettings.InitializationOperation;
                    LocalizationCatalog.SetLanguage("ko");
                    selector = LanguageSelectorController.EnsureRuntime();
                    yield return null;
                    yield return null;
                    yield return WaitFor("en");
                }
            }
            finally
            {
                canvas.SetActive(false);
                Object.Destroy(canvas);
                if (existing == null && selector != null) Object.Destroy(selector.gameObject);
                if (hadCode) PlayerPrefs.SetString(preference, previous);
                else PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
                LocalizationSettings.SelectedLocale = previousLocale;
                LocalizationCatalog.SetLanguage(previousLanguage);
            }
        }

        [UnityTest]
        public IEnumerator MenuRetainsAuthoredFontAndDrawsBothBarsOnReopen()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/CursorHunter/UI/font/NanumSquareRound-Bold SDF.asset");
            var latin = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            var typography = Resources.Load<GameTypographySettings>("GameData/TypographySettings");
            var originalFonts = typography.localeFonts;
            var canvas = new GameObject("Settings Test", typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            yield return LocalizationSettings.InitializationOperation;
            var previous = LocalizationCatalog.Language;
            try
            {
                typography.localeFonts = new[] { new GameTypographySettings.LocaleFont { locale = "en-GB", sourceFont = latin } };
                LocalizationCatalog.SetLanguage("ko");
                canvas.SetActive(false);
                var panel = Object.Instantiate(prefab, canvas.transform);
                var labels = panel.GetComponentsInChildren<TMP_Text>(true);
                var authored = labels.ToDictionary(label => label, label => (label.font, label.fontSharedMaterial, label.extraPadding));
                canvas.SetActive(true);
                var rows = panel.GetComponentsInChildren<SettingsMenuRow>();
                var bars = panel.GetComponentsInChildren<SettingsVolumeBar>();
                Assert.That(rows.Length, Is.EqualTo(5));
                Assert.That(bars.Length, Is.EqualTo(2));
                var language = rows.Single(row => row.name == "LanguageRow");
                Assert.That(language.Control.IsInteractable(), Is.True);
                foreach (string locale in new[] { "ko", "en", "en-GB", "ko" })
                {
                    LocalizationCatalog.SetLanguage(locale);
                    string code = GameLanguages.Resolve(locale, GameLanguages.ReadSupported());
                    string expectedName = Translation(code, "settings.language.name." + code);
                    for (int i = 0; i < 120; i++)
                    {
                        yield return null;
                        if (language.Value.text == expectedName &&
                            (locale != "en-GB" || language.Value.font == LocalizedTypography.GetFont(null))) break;
                    }
                    Canvas.ForceUpdateCanvases();
                    Assert.That(language.Value.text, Is.EqualTo(expectedName), locale);
                    var expectedFont = locale == "en-GB" ? LocalizedTypography.GetFont(null) : font;
                    if (locale == "en-GB") Assert.That(expectedFont.sourceFontFile, Is.SameAs(latin));
                    foreach (var label in labels)
                    {
                        Assert.That(label.font, Is.SameAs(expectedFont), label.name);
                        if (locale != "en-GB")
                        {
                            var original = authored[label];
                            Assert.That(label.font, Is.SameAs(original.font), label.name);
                            Assert.That(label.fontSharedMaterial, Is.SameAs(original.fontSharedMaterial), label.name);
                            Assert.That(label.extraPadding, Is.EqualTo(original.extraPadding), label.name);
                        }
                        Assert.That(label.fontSharedMaterial.mainTexture, Is.SameAs(expectedFont.atlasTexture), label.name);
                        if (label.isActiveAndEnabled) Assert.That(label.isTextTruncated, Is.False, label.name);
                    }
                    foreach (var bar in bars)
                    {
                        Assert.That(bar.GetComponent<Slider>().targetGraphic, Is.SameAs(bar));
                        Assert.That(bar.canvasRenderer.GetMesh().vertexCount, Is.GreaterThanOrEqualTo(80));
                    }
                    panel.SetActive(false);
                    panel.SetActive(true);
                }
            }
            finally
            {
                typography.localeFonts = originalFonts;
                canvas.SetActive(false);
                Object.Destroy(canvas);
                LocalizationCatalog.SetLanguage(previous);
            }
        }
    }
}
#endif
