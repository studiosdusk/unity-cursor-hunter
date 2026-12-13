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
        private int _remainingSeconds;
        public const string TableName = "Settings";

        private readonly struct ResolutionOption
        {
            public ResolutionOption(int width, int height) { Width = width; Height = height; }
            public int Width { get; }
            public int Height { get; }
        }

        private readonly List<ResolutionOption> _availableResolutions = new List<ResolutionOption>();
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
            resolution.BindChoice(StepResolution);
            fullscreen.BindChoice(_ => BeginDisplayPreview(new GameSettingsStore.DisplaySettings(
                _committedDisplay.Width, _committedDisplay.Height, !_committedDisplay.Fullscreen)));
            language.BindChoice(StepLanguage);
            closeButton.onClick.AddListener(CloseSettings);
            quitButton.onClick.AddListener(() => ShowConfirmation(ConfirmationAction.Quit));
            resetButton.onClick.AddListener(() => ShowConfirmation(ConfirmationAction.ResetProgress));
            confirmationConfirmButton.onClick.AddListener(ConfirmAction);
            confirmationCancelButton.onClick.AddListener(CancelConfirmation);
        }

        private void StepLanguage(int step)
        {
            if (_selector == null)
            {
                _selector = LanguageSelectorController.EnsureRuntime();
                _selector.ChangeFailed += ShowLanguageError;
            }
            _selector.Step(step);
        }

        private void ShowLanguageError()
        {
            if (_confirmationAction == ConfirmationAction.None)
                ShowConfirmation(ConfirmationAction.LanguageFailed);
        }

        private void OnEnable()
        {
            _openedFrame = Time.frameCount;
            LocalizationCatalog.Changed += ReloadText;
            GameSettingsStore.ApplyAudioPreferences();
            music.ShowVolume(GameSettingsStore.MusicVolume);
            sound.ShowVolume(GameSettingsStore.SoundVolume);
            _committedDisplay = GameSettingsStore.ReadDisplaySettings();
            BuildResolutionOptions();
            menu.interactable = true;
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
            float fit = Mathf.Min(1f, Mathf.Min(bounds.width / 1040f, bounds.height / 910f));
            settingsCard.DOKill();
            settingsCard.localScale = Vector3.one * fit;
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
                else CloseSettings();
                return;
            }

            GameObject selected = EventSystem.current?.currentSelectedGameObject;
            if (selected == _lastSelected) return;
            _lastSelected = selected;
            if (selected != null && selected.transform.IsChildOf(settingsCard))
            {
                var row = selected.GetComponentInParent<SettingsMenuRow>();
                if (row != null) Highlight(row);
            }
        }

        private void BuildResolutionOptions()
        {
            _availableResolutions.Clear();
            var unique = new HashSet<long>();
            Resolution[] systemModes = Screen.resolutions;
            if (systemModes != null)
            {
                foreach (Resolution mode in systemModes)
                {
                    if (mode.width < 640 || mode.height < 360) continue;
                    long key = ((long)mode.width << 32) | (uint)mode.height;
                    if (unique.Add(key)) _availableResolutions.Add(new ResolutionOption(mode.width, mode.height));
                }
            }

            AddResolutionIfMissing(_committedDisplay.Width, _committedDisplay.Height, unique);
            _availableResolutions.Sort((left, right) =>
            {
                int widthOrder = right.Width.CompareTo(left.Width);
                return widthOrder != 0 ? widthOrder : right.Height.CompareTo(left.Height);
            });
        }

        private void AddResolutionIfMissing(int width, int height, HashSet<long> unique)
        {
            if (width < 640 || height < 360) return;
            long key = ((long)width << 32) | (uint)height;
            if (!unique.Add(key)) return;
            _availableResolutions.Add(new ResolutionOption(width, height));
        }

        private void StepResolution(int step)
        {
            int count = _availableResolutions.Count;
            if (count < 2) return;
            int index = _availableResolutions.FindIndex(option =>
                option.Width == _committedDisplay.Width && option.Height == _committedDisplay.Height);
            ResolutionOption next = _availableResolutions[(index + step + count) % count];
            BeginDisplayPreview(new GameSettingsStore.DisplaySettings(
                next.Width, next.Height, _committedDisplay.Fullscreen));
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
            if (_confirmationAction != ConfirmationAction.None) RefreshConfirmationText();
        }

        // The editor uses these bindings to measure the same labels with every published language.
        public IEnumerable<(TMP_Text label, string key)> MenuLabels(string code)
        {
            yield return (titleText, "settings.title");
            yield return (music.Label, "settings.music");
            yield return (sound.Label, "settings.sound");
            yield return (resolution.Label, "settings.resolution");
            yield return (fullscreen.Label, "settings.fullscreen");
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

        private void RefreshDisplayControls()
        {
            var current = _displayPreviewActive ? _pendingDisplay : _committedDisplay;
            resolution.Value.text = current.Width + " × " + current.Height;
            fullscreen.Value.text = current.Fullscreen ? T("settings.on") : T("settings.off");
            fullscreen.Value.color = current.Fullscreen
                ? new Color32(184, 245, 138, 255) : new Color32(255, 139, 117, 255);
        }

        private void BeginDisplayPreview(GameSettingsStore.DisplaySettings target)
        {
            if (confirmationRoot.activeSelf) return;
            _pendingDisplay = target;
            _displayPreviewActive = true;
            GameSettingsStore.ApplyDisplaySettings(target);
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
                    confirmationBodyText.text = T("settings.display.confirm_body");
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
                    BuildResolutionOptions();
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
            RefreshDisplayControls();
            EventSystem.current?.SetSelectedGameObject(_selectionBeforePrompt);
        }

        private void RevertDisplayPreview()
        {
            GameSettingsStore.ApplyDisplaySettings(_committedDisplay);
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
