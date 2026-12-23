#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CursorHunter.Audio;
using CursorHunter.Data;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class SettingsPanelPlayModeTests
    {
        private static readonly string[] DisplayKeys = { "CursorHunter.Settings.ResolutionWidth",
            "CursorHunter.Settings.ResolutionHeight", "CursorHunter.Settings.Fullscreen" };
        private System.Collections.Generic.Dictionary<string, int> _savedDisplay;
        private GameSettingsStore.DisplaySettings _originalScreen;

        [SetUp]
        public void CaptureDisplaySettings()
        {
            _savedDisplay = DisplayKeys.Where(PlayerPrefs.HasKey).ToDictionary(key => key, key => PlayerPrefs.GetInt(key));
            _originalScreen = new GameSettingsStore.DisplaySettings(Screen.width, Screen.height, Screen.fullScreen);
        }

        [TearDown]
        public void RestoreDisplaySettings()
        {
            bool changed = DisplayKeys.Any(key => PlayerPrefs.HasKey(key) != _savedDisplay.ContainsKey(key) ||
                (_savedDisplay.TryGetValue(key, out int value) && PlayerPrefs.GetInt(key) != value));
            if (!changed) return;
            foreach (string key in DisplayKeys)
                if (_savedDisplay.TryGetValue(key, out int value)) PlayerPrefs.SetInt(key, value);
                else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            if (_originalScreen.Width > 0 && _originalScreen.Height > 0)
                GameSettingsStore.ApplyDisplaySettings(_originalScreen);
        }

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
        public IEnumerator DisplayChangesApplyImmediatelyAndPersistAcrossReopen()
        {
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
                var picker = root.Find("Dropdown");
                var options = picker.Find("List/Viewport/Options");
                var prompt = root.Find("ConfirmationRoot");
                var choose = menu.Find("ResolutionRow/ResolutionField").GetComponent<Button>();
                var mode = menu.Find("FullscreenRow").GetComponent<Toggle>();
                var back = menu.Find("CloseButton");
                var value = choose.GetComponentInChildren<TMP_Text>();
                yield return WaitForLanguageField(menu.Find("LanguageRow"));
                Assert.That(menu.Find("ApplyButton"), Is.Null);
                Assert.That(menu.Find("QuitButton"), Is.Null);
                Assert.That(((RectTransform)back).anchoredPosition.x, Is.Zero.Within(.01f));
                Assert.That(root.Find("Menu/ResetButton"), Is.Not.Null,
                    "The separate data-reset action remains available.");

                mode.isOn = false;
                var current = GameSettingsStore.ReadDisplaySettings();
                Assert.That(current.Fullscreen, Is.False, "Changing the checkbox saves the new mode immediately.");
                Assert.That(current.Size, Is.EqualTo(new Vector2Int(1920, 1080)));
                Assert.That(prompt.gameObject.activeSelf, Is.False);

                choose.onClick.Invoke();
                Assert.That(picker.gameObject.activeInHierarchy, Is.True);
                var buttons = options.GetComponentsInChildren<Button>();
                Assert.That(buttons.Length, Is.GreaterThanOrEqualTo(2));
                var selected = buttons.Single(b => b.transform.Find("Selected").gameObject.activeSelf);
                Assert.That(selected.transform.Find("OptionCurrent").GetComponent<TMP_Text>().text, Is.Not.Empty);
                var other = buttons.First(b => b != selected);
                string chosenSize = other.transform.Find("OptionSize").GetComponent<TMP_Text>().text;
                other.onClick.Invoke();
                Assert.That(picker.gameObject.activeSelf, Is.False);
                current = GameSettingsStore.ReadDisplaySettings();
                Assert.That($"{current.Width} × {current.Height}", Is.EqualTo(chosenSize));
                Assert.That(current.Fullscreen, Is.False, "Changing resolution must preserve the mode.");
                Assert.That(value.text, Is.EqualTo(chosenSize));
                Assert.That(prompt.gameObject.activeSelf, Is.False);
                Assert.That(menu.parent.GetComponent<CanvasGroup>().interactable, Is.True);

                // Successive changes in one frame must keep both choices while Unity resizes the window.
                mode.isOn = true;
                var afterToggle = GameSettingsStore.ReadDisplaySettings();
                Assert.That(afterToggle.Fullscreen, Is.True);
                Assert.That(afterToggle.Size, Is.EqualTo(current.Size));
                panel.SetActive(false);
                panel.SetActive(true);
                Assert.That(mode.isOn, Is.True);
                Assert.That(value.text, Is.EqualTo(chosenSize));
                yield return null;
                panel.SetActive(false);
                panel.SetActive(true);
                Assert.That(mode.isOn, Is.True);
                Assert.That(value.text, Is.EqualTo(chosenSize));

                choose.onClick.Invoke();
                buttons = options.GetComponentsInChildren<Button>();
                selected = buttons.Single(b => b.transform.Find("Selected").gameObject.activeSelf);
                Assert.That(selected.transform.Find("OptionSize").GetComponent<TMP_Text>().text, Is.EqualTo(chosenSize));
                Assert.That(selected.transform.Find("OptionCurrent").GetComponent<TMP_Text>().text, Is.Not.Empty);
                selected.onClick.Invoke();
                Assert.That(picker.gameObject.activeSelf, Is.False);
                Assert.That(GameSettingsStore.ReadDisplaySettings().Size, Is.EqualTo(current.Size));
                Assert.That(prompt.gameObject.activeSelf, Is.False);
            }
            finally
            {
                canvas.SetActive(false);
                Object.Destroy(canvas);
                LocalizationCatalog.SetLanguage(previous);
            }
        }

        internal static IEnumerator WaitForLanguageField(Transform row)
        {
            var control = row.GetComponent<SettingsMenuRow>().Control;
            for (int i = 0; i < 120 && !control.IsInteractable(); i++) yield return null;
            Assert.That(control.IsInteractable(), Is.True);
        }

        internal static void ChooseLanguage(Transform row, string code)
        {
            var picker = row.GetComponentInParent<SettingsPanelController>().GetComponentInChildren<SettingsDropdown>(true);
            ((Button)row.GetComponent<SettingsMenuRow>().Control).onClick.Invoke();
            Assert.That(picker.Owner, Is.SameAs(row.GetComponent<SettingsMenuRow>()));
            var options = picker.GetComponentInChildren<ScrollRect>().content.GetComponentsInChildren<Button>();
            var codes = GameLanguages.ReadSupported();
            Assert.That(options.Length, Is.EqualTo(codes.Length));
            var theme = LocalizedTypography.Settings;
            for (int i = 0; i < codes.Length; i++)
            {
                var name = options[i].transform.Find("OptionLanguage").GetComponent<TMP_Text>();
                Assert.That(name.text, Is.EqualTo(Translation(codes[i], "settings.language.name." + codes[i])));
                var source = theme.GetSourceFont(codes[i]);
                Assert.That(name.font, Is.SameAs(source == theme.sourceFont
                    ? theme.koreanUiFont : LocalizedTypography.GetFont(source)), codes[i]);
            }
            options[System.Array.IndexOf(codes, code)].onClick.Invoke();
            Assert.That(picker.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator LanguageDropdownPersistsAndRestoresTheUnityLocale()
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
                yield return WaitForLanguageField(row);
                var mode = row.parent.Find("FullscreenRow").GetComponent<Toggle>();
                var chosenFullscreen = !mode.isOn;
                mode.isOn = chosenFullscreen;
                Assert.That(GameSettingsStore.ReadDisplaySettings().Fullscreen, Is.EqualTo(chosenFullscreen));
                ChooseLanguage(row, "en");
                ChooseLanguage(row, "ko");
                ChooseLanguage(row, "en");
                yield return WaitFor("en");
                Assert.That(mode.isOn, Is.EqualTo(chosenFullscreen));
                Assert.That(GameSettingsStore.ReadDisplaySettings().Fullscreen, Is.EqualTo(chosenFullscreen));
                panel.SetActive(false);
                panel.SetActive(true);
                yield return WaitFor("en");
                var originalFont = title.font;
                var originalMaterial = title.fontSharedMaterial;
                foreach (string code in GameLanguages.ReadSupported().Skip(2))
                {
                    ChooseLanguage(row, code);
                    yield return WaitFor(code);
                    Assert.That(title.font, Is.SameAs(LocalizedTypography.GetFont(null)), code);
                    Assert.That(label.font, Is.SameAs(title.font), code);
                    Assert.That(title.fontSharedMaterial.mainTexture, Is.SameAs(title.font.atlasTexture), code);
                    // Query without generating new glyphs. The switch should have warmed up the full locale.
                    var characters = new System.Collections.Generic.HashSet<char>();
                    foreach (string tableName in new[] { "Settings", "Common", "Pet", "Combat", "Info", "BossNames",
                                 "ResultUI", "Research", "WorldStage", "Tutorial", "TraitCard", "Relic" })
                    {
                        var table = LocalizationSettings.StringDatabase.GetTable(tableName);
                        Assert.That(table.LocaleIdentifier.Code, Is.EqualTo(code), tableName);
                        foreach (var entry in table.Values) characters.UnionWith(entry.Value);
                    }
                    var missing = characters.Where(c => !char.IsControl(c) && !title.font.HasCharacter(c, true, false));
                    Assert.That(new string(missing.ToArray()), Is.Empty, code);
                }
                // Reopening must keep the last, scrolled-off choice and show its checkmark.
                panel.SetActive(false);
                panel.SetActive(true);
                yield return WaitFor("ru");
                ((Button)row.GetComponent<SettingsMenuRow>().Control).onClick.Invoke();
                var scroll = panel.GetComponentInChildren<SettingsDropdown>().GetComponentInChildren<ScrollRect>();
                var last = scroll.content.GetComponentsInChildren<Button>().Last();
                Assert.That(last.transform.Find("Selected").gameObject.activeSelf, Is.True);
                Assert.That(scroll.content.anchoredPosition.y, Is.GreaterThan(0f));
                last.onClick.Invoke();
                ChooseLanguage(row, "ko");
                yield return WaitFor("ko");
                Assert.That(title.font, Is.SameAs(originalFont));
                Assert.That(title.fontSharedMaterial, Is.SameAs(originalMaterial));
                ChooseLanguage(row, "en");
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
        public IEnumerator DropdownStaysBelowItsFieldBlocksClicksAndReturnsFocus()
        {
            var canvas = new GameObject("Dropdown test", typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var ownedEvents = EventSystem.current == null ? new GameObject("Events", typeof(EventSystem)) : null;
            try
            {
                yield return LocalizationSettings.InitializationOperation;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab");
                var panel = Object.Instantiate(prefab, canvas.transform);
                var card = panel.transform.Find("Menu/SettingsCard");
                var dropdown = panel.GetComponentInChildren<SettingsDropdown>(true);
                var list = (RectTransform)dropdown.transform.Find("List");
                var mode = card.Find("FullscreenRow").GetComponent<Toggle>();
                var language = card.Find("LanguageRow").GetComponent<SettingsMenuRow>();
                var resolution = card.Find("ResolutionRow").GetComponent<SettingsMenuRow>();
                var back = card.Find("CloseButton").GetComponent<Button>();
                yield return WaitForLanguageField(language.transform);
                Canvas.ForceUpdateCanvases();

                GameObject Hit(RectTransform target)
                {
                    var e = new PointerEventData(EventSystem.current)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center))
                    };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    canvas.GetComponent<GraphicRaycaster>().Raycast(e, hits);
                    Assert.That(hits, Is.Not.Empty);
                    return ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                }

                bool initial = mode.isOn;
                foreach (var target in new[] { mode.GetComponent<SettingsMenuRow>().Label.rectTransform, mode.graphic.rectTransform })
                {
                    var hit = Hit(target);
                    Assert.That(hit, Is.SameAs(mode.gameObject));
                    ExecuteEvents.Execute(hit, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
                    Assert.That(GameSettingsStore.ReadDisplaySettings().Fullscreen, Is.EqualTo(mode.isOn));
                    if (target != mode.graphic.rectTransform) Assert.That(mode.isOn, Is.Not.EqualTo(initial));
                }
                Assert.That(mode.isOn, Is.EqualTo(initial));
                foreach (var row in new[] { resolution, language, resolution })
                {
                    Assert.That(Hit(row.Value.rectTransform), Is.SameAs(row.Control.gameObject));
                    ((Button)row.Control).onClick.Invoke();
                    yield return null; // Let the new rows receive a canvas draw order before raycasting.
                    Canvas.ForceUpdateCanvases();
                    var field = row.ControlBounds;
                    Assert.That(list.rect.width, Is.EqualTo(field.rect.width));
                    var anchor = field.InverseTransformPoint(list.position);
                    Assert.That(anchor.x, Is.EqualTo(field.rect.xMin).Within(.1f));
                    Assert.That(anchor.y, Is.EqualTo(field.rect.yMin - 6f).Within(.1f));
                    var footer = (RectTransform)back.transform;
                    Assert.That(footer.InverseTransformPoint(list.TransformPoint(list.rect.min)).y,
                        Is.GreaterThan(footer.rect.yMax));
                    Assert.That(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(list), Is.True);
                    var scroll = dropdown.GetComponentInChildren<ScrollRect>();
                    var items = scroll.content.GetComponentsInChildren<Button>();
                    int visible = Mathf.Min(4, items.Length);
                    if (row == language) Assert.That(visible, Is.EqualTo(4));
                    Assert.That(scroll.viewport.rect.height, Is.EqualTo(visible * 60f).Within(.1f));
                    int firstVisible = Mathf.RoundToInt(scroll.content.anchoredPosition.y / 60f);
                    for (int i = firstVisible; i < firstVisible + visible; i++)
                    {
                        var option = (RectTransform)items[i].transform;
                        Assert.That(Hit(option), Is.SameAs(items[i].gameObject), row.name + " option " + i);
                    }
                    items.Last().Select();
                    yield return null;
                    Assert.That(scroll.verticalScrollbar.gameObject.activeSelf, Is.EqualTo(items.Length > visible));
                    Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo((items.Length - visible) * 60f).Within(.5f));
                    Assert.That(Hit((RectTransform)items.Last().transform), Is.SameAs(items.Last().gameObject));
                    var outside = Hit((RectTransform)back.transform);
                    Assert.That(outside, Is.SameAs(dropdown.transform.Find("Backdrop").gameObject));
                    outside.GetComponent<Button>().onClick.Invoke();
                    Assert.That(dropdown.gameObject.activeSelf, Is.False);
                    Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(row.Control.gameObject));
                    Assert.That(panel.activeSelf, Is.True);
                    Assert.That(panel.transform.Find("ConfirmationRoot").gameObject.activeSelf, Is.False);
                }
            }
            finally
            {
                canvas.SetActive(false);
                Object.Destroy(canvas);
                if (ownedEvents != null) Object.Destroy(ownedEvents);
            }
        }

        [UnityTest]
        public IEnumerator KeyboardNavigatesEachRowAndEscapeOnlyClosesTheList()
        {
            var background = InputSystem.settings.backgroundBehavior;
            var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var canvas = new GameObject("Settings keyboard test", typeof(Canvas));
            var events = EventSystem.current == null ?
                new GameObject("Events", typeof(EventSystem), typeof(InputSystemUIInputModule)) : null;
            IEnumerator Press(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            try
            {
                yield return LocalizationSettings.InitializationOperation;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab");
                var root = Object.Instantiate(prefab, canvas.transform);
                var card = root.transform.Find("Menu/SettingsCard");
                var toggle = card.Find("FullscreenRow").GetComponent<Toggle>();
                var resolution = card.Find("ResolutionRow").GetComponent<SettingsMenuRow>();
                var language = card.Find("LanguageRow").GetComponent<SettingsMenuRow>();
                var dropdown = root.GetComponentInChildren<SettingsDropdown>(true);
                yield return WaitForLanguageField(language.transform);
                yield return null;
                card.Find("SoundRow").GetComponent<SettingsMenuRow>().Control.Select();
                Assert.That(card.Find("SoundRow").GetComponent<SettingsMenuRow>().Control.FindSelectableOnDown(), Is.SameAs(toggle));
                yield return Press(Key.DownArrow);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(toggle.gameObject));
                bool initial = toggle.isOn;
                yield return Press(Key.Space);
                Assert.That(toggle.isOn, Is.Not.EqualTo(initial));
                yield return Press(Key.DownArrow);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(resolution.Control.gameObject));
                yield return Press(Key.Enter);
                Assert.That(dropdown.Owner, Is.SameAs(resolution));
                string original = resolution.Value.text;
                var selected = EventSystem.current.currentSelectedGameObject;
                yield return Press(Key.DownArrow);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.Not.SameAs(selected));
                yield return Press(Key.Escape);
                Assert.That(dropdown.Owner, Is.Null);
                Assert.That(resolution.Value.text, Is.EqualTo(original));
                Assert.That(toggle.isOn, Is.Not.EqualTo(initial));
                Assert.That(root.activeSelf, Is.True);
                yield return Press(Key.DownArrow);
                yield return Press(Key.Space);
                Assert.That(dropdown.Owner, Is.SameAs(language));
                yield return Press(Key.Escape);
                Assert.That(dropdown.Owner, Is.Null);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(language.Control.gameObject));
                yield return Press(Key.Escape);
                Assert.That(root.activeSelf, Is.False);
            }
            finally
            {
                canvas.SetActive(false);
                Object.Destroy(canvas);
                if (events != null) Object.Destroy(events);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
                InputSystem.settings.backgroundBehavior = background;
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
                yield return WaitForLanguageField(language.transform);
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
