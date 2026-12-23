using System;
using System.Collections;
using System.Collections.Generic;
using CursorHunter.Data;
using CursorHunter.Progression;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Controls the scene-placed settings menu and applies changes immediately.</summary>
    public sealed class SettingsPanelController : MonoBehaviour
    {
        [Header("Menu")]
        [SerializeField] private CanvasGroup menu;
        [SerializeField] private RectTransform settingsCard;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private RectTransform mushroom;
        [SerializeField] private SettingsMenuRow music;
        [SerializeField] private SettingsMenuRow sound;
        [SerializeField] private SettingsMenuRow resolution;
        [SerializeField] private SettingsMenuRow fullscreen;
        [SerializeField] private SettingsDropdown dropdown;
        [SerializeField] private SettingsMenuRow language;
        [SerializeField] private TMP_Text closeButtonText;
        [SerializeField] private TMP_Text resetButtonText;
        [Header("Actions and confirmation")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private GameObject confirmationWarningIcon;
        [SerializeField] private GameObject confirmationRoot;
        [SerializeField] private TMP_Text confirmationTitleText;
        [SerializeField] private TMP_Text confirmationBodyText;
        [SerializeField] private TMP_Text confirmationConfirmButtonText;
        [SerializeField] private TMP_Text confirmationCancelButtonText;
        [SerializeField] private Button confirmationConfirmButton;
        [SerializeField] private Button confirmationCancelButton;

        private enum ConfirmationAction { None, ResetProgress, ResetFailed, LanguageFailed }
        private StringTable _currentStrings;
        private StringTable _koreanStrings;
        private Coroutine _loadingStrings;
        private LanguageSelectorController _selector;
        private string[] _languages;
        private string[] _nativeNames;
        public const string TableName = "Settings";

        private ConfirmationAction _confirmationAction;
        private GameSettingsStore.DisplaySettings _displaySettings;
        private int _lastDisplayChangeFrame = -1;
        private int _openedFrame;
        private readonly Dictionary<TMP_Text, (TMP_FontAsset font, Material material, bool padding)> _authoredType = new();
        private SettingsMenuRow _activeRow;
        private GameObject _selectionBeforePrompt;
        private GameObject _lastSelected;

        private void Awake()
        {
            foreach (SettingsMenuRow row in menu.GetComponentsInChildren<SettingsMenuRow>(true))
                row.Pointed += Highlight;

            music.BindVolume(GameSettingsStore.SetMusicVolume);
            sound.BindVolume(GameSettingsStore.SetSoundVolume);
            dropdown.BindCancel(CloseDropdown);
            resolution.BindPicker(() => ToggleDropdown(resolution));
            language.BindPicker(() => ToggleDropdown(language));
            fullscreen.BindToggle(isFullscreen =>
            {
                ApplyDisplayChange(new GameSettingsStore.DisplaySettings(
                    _displaySettings.Width, _displaySettings.Height, isFullscreen));
            });
            closeButton.onClick.AddListener(CloseSettings);
            resetButton.onClick.AddListener(() => ShowConfirmation(ConfirmationAction.ResetProgress));
            confirmationConfirmButton.onClick.AddListener(ConfirmAction);
            confirmationCancelButton.onClick.AddListener(CancelConfirmation);
        }

        private void ChooseLanguage(string code)
        {
            CloseDropdown();
            if (_selector == null)
            {
                _selector = LanguageSelectorController.EnsureRuntime();
                _selector.ChangeFailed += ShowLanguageError;
            }
            _selector.SelectLanguage(code);
        }

        private void ShowLanguageError()
        {
            if (_confirmationAction != ConfirmationAction.None) return;
            if (dropdown.Owner != null) CloseDropdown();
            ShowConfirmation(ConfirmationAction.LanguageFailed);
        }

        private void OnEnable()
        {
            _openedFrame = Time.frameCount;
            WindowsDisplayController.DisplayChanged += OnDisplayChanged;
            LocalizationCatalog.Changed += ReloadText;
            GameSettingsStore.ApplyAudioPreferences();
            music.ShowVolume(GameSettingsStore.MusicVolume);
            sound.ShowVolume(GameSettingsStore.SoundVolume);
            // Screen.SetResolution takes effect at the end of the frame; preserve a just-selected value
            // if the panel is closed and reopened before the operating system has applied it.
            if (_lastDisplayChangeFrame != Time.frameCount)
                _displaySettings = GameSettingsStore.CurrentDisplaySettings();
            dropdown.Hide();
            menu.interactable = true;
            menu.alpha = 1f;
            RefreshDisplayControls();
            language.Control.interactable = _nativeNames != null;
            confirmationRoot.SetActive(false);
            ReloadText();
            _activeRow = music;
            _activeRow.Highlight(true, false);
            _lastSelected = music.Control.gameObject;
            EventSystem.current?.SetSelectedGameObject(_lastSelected);
            FitMenu();
            var rest = settingsCard.localScale;
            settingsCard.localScale = rest * 0.92f;
            settingsCard.DOScale(rest, 0.24f).SetEase(Ease.OutBack).SetUpdate(true).OnUpdate(dropdown.Fit);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && settingsCard != null) FitMenu();
        }

        private void FitMenu()
        {
            Rect bounds = ((RectTransform)transform).rect;
            if (bounds.width < 1f || bounds.height < 1f) return;
            float fit = Mathf.Min(1f, Mathf.Min(bounds.width / 1040f, bounds.height / 1080f));
            settingsCard.DOKill();
            settingsCard.localScale = Vector3.one * fit;
            dropdown.Fit();
        }

        private void OnDisable()
        {
            WindowsDisplayController.DisplayChanged -= OnDisplayChanged;
            LocalizationCatalog.Changed -= ReloadText;
            if (_selector != null) _selector.ChangeFailed -= ShowLanguageError;
            _selector = null;
            if (_loadingStrings != null) StopCoroutine(_loadingStrings);
            _loadingStrings = null;
            GameSettingsStore.SaveAudioPreferences();
            settingsCard.DOKill();
            settingsCard.localScale = Vector3.one;
            _activeRow?.Highlight(false, false);
            _activeRow = null;
            dropdown.Hide();
            _confirmationAction = ConfirmationAction.None;
        }

        private void Highlight(SettingsMenuRow row)
        {
            if (_activeRow == row || !menu.interactable) return;
            _activeRow?.Highlight(false, true);
            _activeRow = row;
            _activeRow.Highlight(true, true);
        }

        // The monitor can change while the menu is open, even at the same render size.
        private void OnDisplayChanged(GameSettingsStore.DisplaySettings current)
        {
            _displaySettings = current;
            RefreshDisplayControls();
            if (dropdown.Owner == resolution) ShowOptions(resolution);
        }

        private void LateUpdate()
        {
            // The app opens settings on Escape in Update. Consume it only once per frame.
            if (Time.frameCount != _openedFrame && Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (confirmationRoot.activeSelf) CancelConfirmation();
                else if (dropdown.Owner != null) CloseDropdown();
                else CloseSettings();
                return;
            }

            GameObject selected = EventSystem.current?.currentSelectedGameObject;
            // Main's UI Submit already handles Enter and gamepad confirmation.
            if (selected != null && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame &&
                (selected == fullscreen.Control.gameObject || selected == resolution.Control.gameObject ||
                 selected == language.Control.gameObject || selected.transform.IsChildOf(dropdown.transform)))
            {
                ExecuteEvents.Execute(selected, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                return;
            }
            if (selected == _lastSelected) return;
            _lastSelected = selected;
            if (selected != null && selected.transform.IsChildOf(settingsCard))
            {
                var row = selected.GetComponentInParent<SettingsMenuRow>();
                if (row != null) Highlight(row);
            }
        }

        private void ToggleDropdown(SettingsMenuRow row)
        {
            if (dropdown.Owner != null)
            {
                CloseDropdown();
                return;
            }
            if (!menu.interactable || !row.Control.IsInteractable()) return;
            Highlight(row);
            FitMenu(); // Finish the entrance tween before anchoring the list.
            menu.interactable = false;
            ShowOptions(row);
        }

        private void ShowOptions(SettingsMenuRow row)
        {
            if (row == resolution)
                dropdown.ShowResolutions(row, _displaySettings,
                    T("settings.resolution.current"), T("settings.resolution.recommended"), ChooseResolution);
            else
                dropdown.ShowLanguages(row, _languages, _nativeNames,
                    GameLanguages.Resolve(LocalizationCatalog.Language, _languages), ChooseLanguage);
        }

        private void ChooseResolution(Vector2Int size)
        {
            CloseDropdown();
            ApplyDisplayChange(new GameSettingsStore.DisplaySettings(size.x, size.y, _displaySettings.Fullscreen));
        }

        private void CloseDropdown()
        {
            var owner = dropdown.Owner;
            dropdown.Hide();
            menu.interactable = true;
            owner.Control.Select();
        }

        private void ApplyLocaleFont()
        {
            var typography = LocalizedTypography.Settings;
            if (typography == null || typography.GetSourceFont(LocalizationCatalog.Language) == typography.sourceFont)
            {
                // Ordinary opens leave the prefab untouched. Restore only after a locale override.
                if (_authoredType.Count == 0) return;
                foreach (var (text, original) in _authoredType)
                {
                    text.font = original.font;
                    text.fontSharedMaterial = original.material;
                    text.extraPadding = original.padding;
                }
                _authoredType.Clear();
                return;
            }

            var font = LocalizedTypography.GetFont(null);
            if (_authoredType.Count == 0)
                foreach (var text in GetComponentsInChildren<TMP_Text>(true))
                    _authoredType.Add(text, (text.font, text.fontSharedMaterial, text.extraPadding));
            foreach (var text in _authoredType.Keys)
            {
                if (text.font == font) continue;
                text.font = font;
                LocalizedTypography.ApplyOutline(text);
            }
        }

        private void ReloadText()
        {
            if (_loadingStrings != null) StopCoroutine(_loadingStrings);
            _loadingStrings = StartCoroutine(LoadText());
        }

        private IEnumerator LoadText()
        {
            var ready = LocalizationSettings.InitializationOperation;
            if (!ready.IsDone) yield return ready;

            var locales = LocalizationSettings.AvailableLocales;
            var db = LocalizationSettings.StringDatabase;
            string code = GameLanguages.Resolve(LocalizationCatalog.Language, _languages ??= GameLanguages.ReadSupported());
            var korean = db.GetTableAsync(TableName, locales.GetLocale(GameLanguages.Default));
            if (!korean.IsDone) yield return korean;
            var selected = code == GameLanguages.Default ? korean : db.GetTableAsync(TableName, locales.GetLocale(code));
            if (!selected.IsDone) yield return selected;
            _koreanStrings = korean.IsValid() ? korean.Result : null;
            _currentStrings = selected.IsValid() ? selected.Result : null;

            ApplyLocaleFont();
            foreach (var (label, key) in MenuLabels(code)) label.text = T(key);
            fullscreen.FitToggleLabel();
            titleText.ForceMeshUpdate();
            mushroom.anchoredPosition = new Vector2(titleText.textBounds.max.x + 72f, 8f);
            RefreshDisplayControls();
            if (dropdown.Owner != null) ShowOptions(dropdown.Owner);
            if (_confirmationAction != ConfirmationAction.None) RefreshConfirmationText();

            if (_nativeNames == null)
            {
                // Request the independent name tables together so opening the menu
                // never waits for a chain of one load per supported language.
                var names = new string[_languages.Length];
                var tables = new AsyncOperationHandle<StringTable>[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    var locale = locales.GetLocale(_languages[i]);
                    if (locale != null) tables[i] = db.GetTableAsync(TableName, locale);
                }
                for (int i = 0; i < names.Length; i++)
                {
                    string key = "settings.language.name." + _languages[i];
                    var table = tables[i];
                    if (table.IsValid())
                    {
                        if (!table.IsDone) yield return table;
                        if (table.IsValid() && table.Status == AsyncOperationStatus.Succeeded)
                            names[i] = table.Result?.GetEntry(key)?.Value;
                    }
                    if (string.IsNullOrWhiteSpace(names[i])) names[i] = T(key);
                }
                _nativeNames = names;
                language.Control.interactable = true;
            }
        }

        // The editor uses these bindings to measure the same labels with every published language.
        public IEnumerable<(TMP_Text label, string key)> MenuLabels(string code)
        {
            yield return (titleText, "settings.title");
            yield return (music.Label, "settings.music");
            yield return (sound.Label, "settings.sound");
            yield return (fullscreen.Label, "settings.fullscreen");
            yield return (resolution.Label, "settings.resolution");
            yield return (language.Label, "settings.language");
            yield return (language.Value, "settings.language.name." + code);
            yield return (closeButtonText, "settings.back");
            yield return (resetButtonText, "settings.reset");
        }

        private string T(string key)
        {
            var text = _currentStrings?.GetEntry(key)?.Value;
            return string.IsNullOrWhiteSpace(text) ? _koreanStrings?.GetEntry(key)?.Value ?? key : text;
        }

        private void RefreshDisplayControls()
        {
            resolution.Value.text = $"{_displaySettings.Width} × {_displaySettings.Height}";
            resolution.Value.color = Color.white;
            fullscreen.ShowToggle(_displaySettings.Fullscreen);
        }

        private void ApplyDisplayChange(GameSettingsStore.DisplaySettings next)
        {
            if (next.Size == _displaySettings.Size && next.Fullscreen == _displaySettings.Fullscreen)
                return;
            _lastDisplayChangeFrame = Time.frameCount;
            _displaySettings = GameSettingsStore.ApplyDisplaySettings(next);
            GameSettingsStore.SaveDisplaySettings(_displaySettings);
            RefreshDisplayControls();
        }

        private void ShowConfirmation(ConfirmationAction action)
        {
            _selectionBeforePrompt = EventSystem.current?.currentSelectedGameObject;
            menu.interactable = false;
            _confirmationAction = action;
            confirmationCancelButton.gameObject.SetActive(true);
            confirmationWarningIcon.SetActive(action == ConfirmationAction.ResetProgress);
            confirmationRoot.SetActive(true);
            RefreshConfirmationText();
            EventSystem.current?.SetSelectedGameObject(confirmationCancelButton.gameObject);
        }

        private void RefreshConfirmationText()
        {
            switch (_confirmationAction)
            {
                case ConfirmationAction.ResetProgress:
                    confirmationTitleText.text = T("settings.reset.confirm_title");
                    confirmationBodyText.text = T("settings.reset.confirm_body");
                    confirmationConfirmButtonText.text = T("settings.confirm.reset");
                    break;
                case ConfirmationAction.LanguageFailed:
                    confirmationTitleText.text = T("settings.language");
                    confirmationBodyText.text = LocalizationCatalog.Get("ui.language.failed", "언어를 변경하지 못했습니다. 다시 시도해 주세요.");
                    confirmationConfirmButtonText.text = T("settings.confirm.ok");
                    break;
                case ConfirmationAction.ResetFailed:
                    confirmationTitleText.text = T("settings.reset.failed_title");
                    confirmationBodyText.text = T("settings.reset.failed_body");
                    confirmationConfirmButtonText.text = T("settings.confirm.ok");
                    break;
            }
            confirmationCancelButtonText.text = T("settings.confirm.cancel");
            FitConfirmation(confirmationBodyText);
        }

        public static void FitConfirmation(TMP_Text body)
        {
            var rect = body.rectTransform;
            float preferred = body.GetPreferredValues(body.text, rect.rect.width, Mathf.Infinity).y;
            float height = Mathf.Clamp(Mathf.Ceil(preferred), 140f, 230f);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            var card = (RectTransform)rect.parent;
            card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height + 280f);
        }

        private void ConfirmAction()
        {
            switch (_confirmationAction)
            {
                case ConfirmationAction.ResetProgress:
                    ResetProgressAndRestart();
                    break;
                default:
                    DismissConfirmation();
                    break;
            }
        }

        private void ResetProgressAndRestart()
        {
            int sceneIndex = SceneUtility.GetBuildIndexByScenePath(gameObject.scene.path);
            if (sceneIndex < 0) sceneIndex = gameObject.scene.buildIndex;
            if (sceneIndex < 0)
            {
                ShowResetFailure();
                return;
            }

            TraitScreenController progression = FindFirstObjectByType<TraitScreenController>(FindObjectsInactive.Include);
            if (progression == null || !progression.TryResetAllProgress())
            {
                ShowResetFailure();
                return;
            }

            HuntManager hunt = FindFirstObjectByType<HuntManager>(FindObjectsInactive.Include);
            if (hunt != null) hunt.ResetPrototypeRun();
            SceneManager.LoadScene(sceneIndex, LoadSceneMode.Single);
        }

        private void ShowResetFailure()
        {
            _confirmationAction = ConfirmationAction.ResetFailed;
            confirmationWarningIcon.SetActive(false);
            RefreshConfirmationText();
            confirmationCancelButton.gameObject.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(confirmationConfirmButton.gameObject);
        }

        private void CancelConfirmation()
        {
            DismissConfirmation();
        }

        private void DismissConfirmation()
        {
            _confirmationAction = ConfirmationAction.None;
            confirmationRoot.SetActive(false);
            menu.interactable = true;
            menu.alpha = 1f;
            RefreshDisplayControls();
            EventSystem.current?.SetSelectedGameObject(_selectionBeforePrompt);
        }

        private void CloseSettings()
        {
            AppUiRootController root = FindFirstObjectByType<AppUiRootController>();
            if (root != null) root.CloseSettings();
            else gameObject.SetActive(false);
        }
    }
}
