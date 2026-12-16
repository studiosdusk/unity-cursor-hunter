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
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Controls the scene-placed settings menu and its live display previews.</summary>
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
        [SerializeField] private Button applyButton;
        [SerializeField] private TMP_Text applyButtonText;
        [SerializeField] private SettingsMenuRow language;
        [SerializeField] private TMP_Text closeButtonText;
        [SerializeField] private TMP_Text quitButtonText;
        [SerializeField] private TMP_Text resetButtonText;
        [Header("Actions and confirmation")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private GameObject confirmationWarningIcon;
        [SerializeField] private GameObject confirmationRoot;
        [SerializeField] private TMP_Text confirmationTitleText;
        [SerializeField] private TMP_Text confirmationBodyText;
        [SerializeField] private TMP_Text confirmationConfirmButtonText;
        [SerializeField] private TMP_Text confirmationCancelButtonText;
        [SerializeField] private Button confirmationConfirmButton;
        [SerializeField] private Button confirmationCancelButton;

        private enum ConfirmationAction { None, Quit, ResetProgress, DisplayPreview, ResetFailed, LanguageFailed }
        private StringTable _currentStrings;
        private StringTable _koreanStrings;
        private Coroutine _loadingStrings;
        private LanguageSelectorController _selector;
        private string[] _languages;
        private string[] _nativeNames;
        private int _remainingSeconds;
        public const string TableName = "Settings";

        private const int DisplayConfirmationSeconds = 15;

        private ConfirmationAction _confirmationAction;
        private GameSettingsStore.DisplaySettings _committedDisplay;
        private GameSettingsStore.DisplaySettings _pendingDisplay;
        private Coroutine _displayConfirmationRoutine;
        private bool _displayPreviewActive;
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
                _pendingDisplay = new GameSettingsStore.DisplaySettings(
                    _pendingDisplay.Width, _pendingDisplay.Height, isFullscreen);
                RefreshDisplayControls();
            });
            applyButton.onClick.AddListener(BeginDisplayPreview);
            closeButton.onClick.AddListener(CloseSettings);
            quitButton.onClick.AddListener(() => ShowConfirmation(ConfirmationAction.Quit));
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
            LocalizationCatalog.Changed += ReloadText;
            GameSettingsStore.ApplyAudioPreferences();
            music.ShowVolume(GameSettingsStore.MusicVolume);
            sound.ShowVolume(GameSettingsStore.SoundVolume);
            _committedDisplay = GameSettingsStore.CurrentDisplaySettings();
            _pendingDisplay = _committedDisplay;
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
            settingsCard.DOScale(rest, 0.24f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && settingsCard != null) FitMenu();
        }

        private void FitMenu()
        {
            Rect bounds = ((RectTransform)transform).rect;
            if (bounds.width < 1f || bounds.height < 1f) return;
            float fit = Mathf.Min(1f, Mathf.Min(bounds.width / 1040f, bounds.height / 1000f));
            settingsCard.DOKill();
            settingsCard.localScale = Vector3.one * fit;
            dropdown.Fit();
        }

        private void OnDisable()
        {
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
            StopCountdown();
            if (_displayPreviewActive) RevertDisplayPreview();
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
                dropdown.ShowResolutions(row, _committedDisplay.Size, _pendingDisplay.Size,
                    T("settings.resolution.current"), T("settings.resolution.recommended"), ChooseResolution);
            else
                dropdown.ShowLanguages(row, _languages, _nativeNames,
                    GameLanguages.Resolve(LocalizationCatalog.Language, _languages), ChooseLanguage);
        }

        private void ChooseResolution(Vector2Int size)
        {
            _pendingDisplay = new GameSettingsStore.DisplaySettings(size.x, size.y, _pendingDisplay.Fullscreen);
            CloseDropdown();
            RefreshDisplayControls();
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
            titleText.ForceMeshUpdate();
            mushroom.anchoredPosition = new Vector2(titleText.textBounds.max.x + 72f, 8f);
            RefreshDisplayControls();
            if (dropdown.Owner != null) ShowOptions(dropdown.Owner);
            if (_confirmationAction != ConfirmationAction.None) RefreshConfirmationText();

            if (_nativeNames == null)
            {
                // Cache each language's own name, independently of the current display locale.
                var names = new string[_languages.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    string languageCode = _languages[i];
                    string key = "settings.language.name." + languageCode;
                    var locale = locales.GetLocale(languageCode);
                    if (locale != null)
                    {
                        var table = db.GetTableAsync(TableName, locale);
                        if (!table.IsDone) yield return table;
                        if (table.IsValid()) names[i] = table.Result?.GetEntry(key)?.Value;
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
            yield return (applyButtonText, "settings.display.apply");
            yield return (language.Label, "settings.language");
            yield return (language.Value, "settings.language.name." + code);
            yield return (closeButtonText, "settings.back");
            yield return (quitButtonText, "settings.quit");
            yield return (resetButtonText, "settings.reset");
        }

        private string T(string key)
        {
            var text = _currentStrings?.GetEntry(key)?.Value;
            return string.IsNullOrWhiteSpace(text) ? _koreanStrings?.GetEntry(key)?.Value ?? key : text;
        }

        private string Mode(bool full) => T(full ? "settings.fullscreen" : "settings.display.windowed");

        private void RefreshDisplayControls()
        {
            bool sizeChanged = _pendingDisplay.Size != _committedDisplay.Size;
            bool modeChanged = _pendingDisplay.Fullscreen != _committedDisplay.Fullscreen;
            Color pending = new Color32(255, 194, 82, 255);
            resolution.Value.text = $"{_pendingDisplay.Width} × {_pendingDisplay.Height}";
            resolution.Value.color = sizeChanged ? pending : Color.white;
            fullscreen.ShowToggle(_pendingDisplay.Fullscreen, modeChanged);
            applyButton.interactable = sizeChanged || modeChanged;
            applyButtonText.color = applyButton.interactable
                ? new Color32(184, 245, 138, 255) : new Color32(147, 168, 192, 255);
        }

        private void BeginDisplayPreview()
        {
            if (!applyButton.interactable || !menu.interactable) return;
            _displayPreviewActive = true;
            GameSettingsStore.ApplyDisplaySettings(_pendingDisplay);
            RefreshDisplayControls();
            _remainingSeconds = DisplayConfirmationSeconds;
            ShowConfirmation(ConfirmationAction.DisplayPreview);
            _displayConfirmationRoutine = StartCoroutine(DisplayConfirmationCountdown());
        }

        private IEnumerator DisplayConfirmationCountdown()
        {
            while (_remainingSeconds > 0)
            {
                yield return new WaitForSecondsRealtime(1f);
                if (--_remainingSeconds > 0) UpdateCountdownText();
            }
            _displayConfirmationRoutine = null;
            CancelConfirmation();
        }

        private void StopCountdown()
        {
            if (_displayConfirmationRoutine == null) return;
            StopCoroutine(_displayConfirmationRoutine);
            _displayConfirmationRoutine = null;
        }

        private void UpdateCountdownText() =>
            confirmationConfirmButtonText.text = string.Format(T("settings.confirm.keep"), _remainingSeconds);

        private void ShowConfirmation(ConfirmationAction action)
        {
            _selectionBeforePrompt = EventSystem.current?.currentSelectedGameObject;
            menu.interactable = false;
            if (action == ConfirmationAction.DisplayPreview) menu.alpha = 0f;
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
                case ConfirmationAction.Quit:
                    confirmationTitleText.text = T("settings.quit.confirm_title");
                    confirmationBodyText.text = T("settings.quit.confirm_body");
                    confirmationConfirmButtonText.text = T("settings.confirm.quit");
                    break;
                case ConfirmationAction.ResetProgress:
                    confirmationTitleText.text = T("settings.reset.confirm_title");
                    confirmationBodyText.text = T("settings.reset.confirm_body");
                    confirmationConfirmButtonText.text = T("settings.confirm.reset");
                    break;
                case ConfirmationAction.DisplayPreview:
                    confirmationTitleText.text = T("settings.display.confirm_title");
                    confirmationBodyText.text = FormatDisplayPreview(_committedDisplay, _pendingDisplay,
                        Mode(_committedDisplay.Fullscreen), Mode(_pendingDisplay.Fullscreen), T("settings.display.confirm_body"));
                    UpdateCountdownText();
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
            confirmationCancelButtonText.text = T(_displayPreviewActive ? "settings.display.revert" : "settings.confirm.cancel");
            FitConfirmation(confirmationBodyText);
        }

        public static string FormatDisplayPreview(GameSettingsStore.DisplaySettings before,
            GameSettingsStore.DisplaySettings after, string previousMode, string newMode, string notice)
        {
            string size = $"{after.Width} × {after.Height}";
            if (before.Size != after.Size) size = $"{before.Width} × {before.Height}  →  " + size;
            string mode = before.Fullscreen == after.Fullscreen ? newMode : $"{previousMode}  →  {newMode}";
            return $"{size}\n{mode}\n<size=85%><color=#C5D7EC>{notice}</color></size>";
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
                case ConfirmationAction.Quit:
                    GameSettingsStore.SaveAudioPreferences();
                    DismissConfirmation();
                    Application.Quit();
                    break;
                case ConfirmationAction.ResetProgress:
                    ResetProgressAndRestart();
                    break;
                case ConfirmationAction.DisplayPreview:
                    StopCountdown();
                    _committedDisplay = _pendingDisplay;
                    _displayPreviewActive = false;
                    GameSettingsStore.SaveDisplaySettings(_committedDisplay);
                    DismissConfirmation();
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
            StopCountdown();
            if (_displayPreviewActive) RevertDisplayPreview();
            DismissConfirmation();
        }

        private void DismissConfirmation()
        {
            _confirmationAction = ConfirmationAction.None;
            confirmationRoot.SetActive(false);
            menu.interactable = true;
            menu.alpha = 1f;
            RefreshDisplayControls();
            EventSystem.current?.SetSelectedGameObject(_selectionBeforePrompt == applyButton.gameObject
                ? resolution.Control.gameObject : _selectionBeforePrompt);
        }

        private void RevertDisplayPreview()
        {
            GameSettingsStore.ApplyDisplaySettings(_committedDisplay);
            _pendingDisplay = _committedDisplay;
            _displayPreviewActive = false;
        }

        private void CloseSettings()
        {
            AppUiRootController root = FindFirstObjectByType<AppUiRootController>();
            if (root != null) root.CloseSettings();
            else gameObject.SetActive(false);
        }
    }
}
