#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CursorHunter.Audio;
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
        public IEnumerator MusicSliderControlsBothTracksAndRestoresItsSavedValue()
        {
            const string preference = "CursorHunter.Settings.MusicVolume";
            bool hadPreference = PlayerPrefs.HasKey(preference);
            float previousVolume = PlayerPrefs.GetFloat(preference, 1f);
            float listenerVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            var canvas = new GameObject("Music Settings Test", typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            yield return LocalizationSettings.InitializationOperation;
            try
            {
                GameSettingsStore.SetMusicVolume(1f);
                BackgroundMusic.Stop();
                BackgroundMusic.SetCue(MusicCue.Upgrade);
                var catalog = Resources.Load<MusicCatalog>("Audio/MusicCatalog");
                var source = GameObject.Find("CursorHunter_BackgroundMusic").GetComponent<AudioSource>();
                IEnumerator WaitForPlayback(AudioClip clip)
                {
                    float until = Time.realtimeSinceStartup + 10f;
                    while ((source.clip != clip || !source.isPlaying) && Time.realtimeSinceStartup < until)
                    {
                        BackgroundMusic.Tick(Time.unscaledDeltaTime);
                        yield return null;
                    }
                    Assert.That(source.clip, Is.SameAs(clip));
                    Assert.That(source.isPlaying, Is.True, "Streaming music did not start.");
                }
                yield return WaitForPlayback(catalog.upgrade);
                BackgroundMusic.Tick(10f);
                Assert.That(source.clip, Is.SameAs(catalog.upgrade));

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab");
                var panel = Object.Instantiate(prefab, canvas.transform);
                var slider = panel.GetComponentsInChildren<Slider>(true)
                    .Single(value => value.name == "MusicVolumeSlider");
                slider.value = 0.4f;
                BackgroundMusic.Tick(10f);
                Assert.That(GameSettingsStore.MusicVolume, Is.EqualTo(0.4f).Within(0.001f));
                Assert.That(source.volume, Is.EqualTo(catalog.volume * 0.4f).Within(0.001f));

                BackgroundMusic.SetCue(MusicCue.NormalCombat);
                BackgroundMusic.Tick(10f);
                yield return WaitForPlayback(catalog.normalCombat);
                BackgroundMusic.Tick(10f);
                Assert.That(source.clip, Is.SameAs(catalog.normalCombat));
                Assert.That(source.volume, Is.EqualTo(catalog.volume * 0.4f).Within(0.001f));

                slider.value = 0f;
                BackgroundMusic.Tick(10f);
                Assert.That(source.volume, Is.Zero.Within(0.001f));
                panel.SetActive(false);
                panel.SetActive(true);
                Assert.That(slider.value, Is.Zero.Within(0.001f));
                yield return null;
            }
            finally
            {
                canvas.SetActive(false);
                Object.Destroy(canvas);
                BackgroundMusic.Stop();
                if (hadPreference) PlayerPrefs.SetFloat(preference, previousVolume);
                else PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
                GameSettingsStore.ApplyAudioPreferences();
                AudioListener.volume = listenerVolume;
            }
        }

        [Test]
        public void ResolutionListKeepsDesktopAndCurrentFirstAndRemovesDuplicateRefreshRates()
        {
            var sizes = new System.Collections.Generic.List<Vector2Int>();
            var native = new Vector2Int(2560, 1600);
            var current = new Vector2Int(1030, 678);
            Resolution Mode(int width, int height) => new Resolution { width = width, height = height };
            ResolutionPicker.CollectSizes(sizes, new[]
            {
                Mode(1024, 768), Mode(1920, 1080), Mode(1920, 1080), Mode(2048, 1280), Mode(2560, 1600)
            }, native, current);

            Assert.That(sizes.Take(2), Is.EqualTo(new[] { native, current }));
            Assert.That(sizes.Distinct().Count(), Is.EqualTo(sizes.Count));
            Assert.That(sizes.Contains(new Vector2Int(1024, 768)), Is.False);
            Assert.That(sizes[2], Is.EqualTo(new Vector2Int(2048, 1280)));
            Assert.That(ResolutionPicker.Aspect(native), Is.EqualTo("16:10"));
            Assert.That(ResolutionPicker.Aspect(new Vector2Int(1366, 768)), Is.EqualTo("16:9"));
            ResolutionPicker.CollectSizes(sizes, System.Array.Empty<Resolution>(), native, native);
            Assert.That(sizes.Count(s => s == native), Is.EqualTo(1));
            Assert.That(sizes.Contains(new Vector2Int(1280, 720)), Is.True);
            Assert.That(sizes.Contains(current), Is.False);
        }

        [UnityTest]
        public IEnumerator DisplayDraftAppliesTogetherAndOnlyKeepPersists()
        {
            string[] keys = { "CursorHunter.Settings.ResolutionWidth", "CursorHunter.Settings.ResolutionHeight",
                "CursorHunter.Settings.Fullscreen" };
            var saved = keys.Where(PlayerPrefs.HasKey).ToDictionary(k => k, k => PlayerPrefs.GetInt(k));
            var previous = LocalizationCatalog.Language;
            var canvas = new GameObject("Display Settings Test", typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            yield return LocalizationSettings.InitializationOperation;
            try
            {
                GameSettingsStore.SaveDisplaySettings(new GameSettingsStore.DisplaySettings(1920, 1080, true));
                LocalizationCatalog.SetLanguage("ko");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab");
                var panel = Object.Instantiate(prefab, canvas.transform);
                var root = panel.transform;
                var menu = root.Find("Menu/SettingsCard");
                var picker = root.Find("ResolutionPicker");
                var options = picker.Find("ResolutionCard/Viewport/Options");
                var prompt = root.Find("ConfirmationRoot/ConfirmationCard");
                Button ButtonAt(string path) => menu.Find(path).GetComponent<Button>();
                var choose = ButtonAt("ResolutionRow/ResolutionValue");
                var mode = ButtonAt("FullscreenRow/Right");
                var apply = ButtonAt("ApplyButton");
                var value = choose.GetComponent<TMP_Text>();
                void PickAnother()
                {
                    choose.onClick.Invoke();
                    Assert.That(picker.gameObject.activeInHierarchy, Is.True);
                    var buttons = options.GetComponentsInChildren<Button>();
                    Assert.That(buttons.Length, Is.GreaterThanOrEqualTo(2));
                    Assert.That(buttons.Count(b => b.transform.Find("Selected").gameObject.activeSelf), Is.EqualTo(1));
                    Assert.That(buttons.Count(b => b.transform.Find("OptionCurrent").GetComponent<TMP_Text>().text.Length > 0),
                        Is.EqualTo(1));
                    buttons.First(b => b.transform.Find("OptionSize").GetComponent<TMP_Text>().text != "1920 × 1080")
                        .onClick.Invoke();
                    Assert.That(picker.gameObject.activeInHierarchy, Is.False);
                    Assert.That(value.text, Is.Not.EqualTo("1920 × 1080"));
                }

                for (int frame = 0; frame < 120 && apply.GetComponent<TMP_Text>().text != "적용"; frame++) yield return null;
                yield return null;
                Assert.That(apply.interactable, Is.False);
                mode.onClick.Invoke();
                Assert.That(apply.interactable, Is.True);
                Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
                mode.onClick.Invoke();
                Assert.That(apply.interactable, Is.False);
                choose.onClick.Invoke();
                picker.Find("ResolutionCard/ResolutionBack").GetComponent<Button>().onClick.Invoke();
                Assert.That(apply.interactable, Is.False);
                PickAnother();
                string draft = value.text;
                mode.onClick.Invoke();
                Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
                Assert.That(GameSettingsStore.ReadDisplaySettings().Size, Is.EqualTo(new Vector2Int(1920, 1080)));
                Assert.That(GameSettingsStore.ReadDisplaySettings().Fullscreen, Is.True);
                apply.onClick.Invoke();
                Assert.That(prompt.gameObject.activeInHierarchy, Is.True);
                var body = prompt.Find("ConfirmationBody").GetComponent<TMP_Text>();
                Assert.That(body.text, Does.Contain("1920 × 1080").And.Contain(draft).And.Contain("전체 화면").And.Contain("창 모드"));
                prompt.Find("ConfirmationCancelButton").GetComponent<Button>().onClick.Invoke();
                Assert.That(value.text, Is.EqualTo("1920 × 1080"));
                Assert.That(apply.interactable, Is.False);

                // Disabling the panel discards an uncommitted choice.
                PickAnother();
                panel.SetActive(false);
                panel.SetActive(true);
                yield return null;
                Assert.That(value.text, Is.EqualTo("1920 × 1080"));
                mode.onClick.Invoke();
                apply.onClick.Invoke();
                yield return new WaitForSecondsRealtime(16f);
                Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
                Assert.That(apply.interactable, Is.False);
                Assert.That(GameSettingsStore.ReadDisplaySettings().Fullscreen, Is.True);

                PickAnother();
                mode.onClick.Invoke();
                apply.onClick.Invoke();
                prompt.Find("ConfirmationConfirmButton").GetComponent<Button>().onClick.Invoke();
                var kept = GameSettingsStore.ReadDisplaySettings();
                Assert.That(kept.Fullscreen, Is.False);
                Assert.That($"{kept.Width} × {kept.Height}", Is.EqualTo(draft));
                panel.SetActive(false);
                panel.SetActive(true);
                yield return null;
                Assert.That(value.text, Is.EqualTo(draft));
                Assert.That(apply.interactable, Is.False);
            }
            finally
            {
                canvas.SetActive(false);
                Object.Destroy(canvas);
                foreach (string key in keys)
                    if (saved.TryGetValue(key, out int original)) PlayerPrefs.SetInt(key, original);
                    else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                LocalizationCatalog.SetLanguage(previous);
            }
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
