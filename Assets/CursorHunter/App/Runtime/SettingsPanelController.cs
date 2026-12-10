using System;
using System.Collections;
using System.Collections.Generic;
using CursorHunter.Audio;
using CursorHunter.Data;
using CursorHunter.Progression;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CursorHunter.App
{
    [Serializable]
    public sealed class SettingsLanguageOption
    {
        public string code;
        public string displayName;
        public string displayNameKey;
        public bool hasTranslation;
    }

    /// <summary>Controls the scene-placed settings prefab and its live display previews.</summary>
    public sealed class SettingsPanelController : MonoBehaviour
    {
        [Header("Audio")]
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private TMP_Text musicVolumeText;
        [SerializeField] private Slider soundVolumeSlider;
        [SerializeField] private TMP_Text soundVolumeText;

        [Header("Display")]
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private TMP_Text fullscreenToggleText;
        [SerializeField] private GameObject fullscreenIconOn;
        [SerializeField] private GameObject fullscreenIconOff;

        [Header("Language")]
        [SerializeField] private TMP_Dropdown languageDropdown;
        [SerializeField] private TMP_Text languageHintText;
        private SettingsLanguageOption[] languageOptions = Array.Empty<SettingsLanguageOption>();

        [Header("Text")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text audioHeadingText;
        [SerializeField] private TMP_Text musicLabelText;
        [SerializeField] private TMP_Text soundLabelText;
        [SerializeField] private TMP_Text displayHeadingText;
        [SerializeField] private TMP_Text resolutionLabelText;
        [SerializeField] private TMP_Text fullscreenLabelText;
        [SerializeField] private TMP_Text languageHeadingText;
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
        [SerializeField] private TMP_Text confirmationConfirmText;
        [SerializeField] private TMP_Text confirmationCancelText;
        [SerializeField] private Button confirmationConfirmButton;
        [SerializeField] private Button confirmationCancelButton;

        private enum ConfirmationAction { None, Quit, ResetProgress, DisplayPreview }

        private readonly struct ResolutionOption
        {
            public ResolutionOption(int width, int height) { Width = width; Height = height; }
            public int Width { get; }
            public int Height { get; }
        }

        private readonly List<ResolutionOption> _availableResolutions = new List<ResolutionOption>();
        private bool _suppressEvents;
        private ConfirmationAction _confirmationAction;
        private GameSettingsStore.DisplaySettings _committedDisplay;
        private GameSettingsStore.DisplaySettings _pendingDisplay;
        private Coroutine _displayConfirmationRoutine;
        private bool _displayPreviewActive;
        private RectTransform _settingsCard;
        private Vector3 _settingsCardBaseScale = Vector3.one;

        private const int DisplayConfirmationSeconds = 15;
        private void Awake()
        {
            _settingsCard = transform.Find("SettingsCard") as RectTransform;
            if (_settingsCard != null) _settingsCardBaseScale = _settingsCard.localScale;
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
            if (soundVolumeSlider != null) soundVolumeSlider.onValueChanged.AddListener(OnSoundVolumeChanged);
            if (resolutionDropdown != null) resolutionDropdown.onValueChanged.AddListener(SelectResolutionIndex);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
            if (languageDropdown != null) languageDropdown.onValueChanged.AddListener(SelectLanguageIndex);
            if (closeButton != null) closeButton.onClick.AddListener(CloseSettings);
            if (quitButton != null) quitButton.onClick.AddListener(() => ShowConfirmation(ConfirmationAction.Quit));
            if (resetButton != null) resetButton.onClick.AddListener(() => ShowConfirmation(ConfirmationAction.ResetProgress));
            if (confirmationConfirmButton != null) confirmationConfirmButton.onClick.AddListener(ConfirmAction);
            if (confirmationCancelButton != null) confirmationCancelButton.onClick.AddListener(CancelConfirmation);
        }

        private void OnEnable()
        {
            LanguageSelectorController.SelectionChanged += OnLanguageSelectionChanged;
            GameSettingsStore.ApplyAudioPreferences();
            _committedDisplay = GameSettingsStore.ReadDisplaySettings();
            _pendingDisplay = _committedDisplay;

            _suppressEvents = true;
            if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(GameSettingsStore.MusicVolume);
            if (soundVolumeSlider != null) soundVolumeSlider.SetValueWithoutNotify(GameSettingsStore.SoundVolume);
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(_committedDisplay.Fullscreen);
            HideDropdowns();
            if (confirmationRoot != null) confirmationRoot.SetActive(false);
            BuildResolutionOptions();
            BuildLanguageOptions();
            RefreshLocalizedContent();
            RefreshDisplayControls();
            RefreshAudioValues();
            _suppressEvents = false;
            PlayPopupScale();
        }

        private void OnDisable()
        {
            LanguageSelectorController.SelectionChanged -= OnLanguageSelectionChanged;
            GameSettingsStore.SaveAudioPreferences();
            if (_settingsCard != null)
            {
                _settingsCard.DOKill();
                _settingsCard.localScale = _settingsCardBaseScale;
            }
            if (_displayConfirmationRoutine != null)
            {
                StopCoroutine(_displayConfirmationRoutine);
                _displayConfirmationRoutine = null;
            }
            if (_displayPreviewActive) RevertDisplayPreview();
        }

        private void PlayPopupScale()
        {
            if (_settingsCard == null) return;
            _settingsCard.DOKill();
            _settingsCard.localScale = _settingsCardBaseScale * 0.86f;
            _settingsCard.DOScale(_settingsCardBaseScale, 0.3f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(_settingsCard.gameObject, LinkBehaviour.KillOnDisable);
        }

        private void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (confirmationRoot != null && confirmationRoot.activeSelf)
                CancelConfirmation();
            else if ((resolutionDropdown != null && resolutionDropdown.IsExpanded) ||
                (languageDropdown != null && languageDropdown.IsExpanded))
                HideDropdowns();
            else
                CloseSettings();
        }

        private void OnMusicVolumeChanged(float value)
        {
            if (_suppressEvents) return;
            GameSettingsStore.SetMusicVolume(value);
            RefreshAudioValues();
        }

        private void OnSoundVolumeChanged(float value)
        {
            if (_suppressEvents) return;
            GameSettingsStore.SetSoundVolume(value);
            RefreshAudioValues();
        }

        private void RefreshAudioValues()
        {
            if (musicVolumeText != null)
                musicVolumeText.text = Mathf.RoundToInt(GameSettingsStore.MusicVolume * 100f) + "%";
            if (soundVolumeText != null)
                soundVolumeText.text = Mathf.RoundToInt(GameSettingsStore.SoundVolume * 100f) + "%";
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

            if (resolutionDropdown == null) return;
            var options = new List<TMP_Dropdown.OptionData>(_availableResolutions.Count);
            foreach (ResolutionOption option in _availableResolutions)
                options.Add(new TMP_Dropdown.OptionData(FormatResolution(option.Width, option.Height)));
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(options);
            RefreshResolutionDropdownValue();
        }

        private void AddResolutionIfMissing(int width, int height, HashSet<long> unique)
        {
            if (width < 640 || height < 360) return;
            long key = ((long)width << 32) | (uint)height;
            if (!unique.Add(key)) return;
            _availableResolutions.Add(new ResolutionOption(width, height));
        }

        private void BuildLanguageOptions()
        {
            languageOptions = LoadLanguageOptions();
            if (languageDropdown == null) return;
            var options = new List<TMP_Dropdown.OptionData>();
            if (languageOptions != null)
                foreach (SettingsLanguageOption option in languageOptions)
                {
                    if (option == null || string.IsNullOrWhiteSpace(option.code) ||
                        string.IsNullOrWhiteSpace(option.displayName)) continue;
                    options.Add(new TMP_Dropdown.OptionData(
                        LocalizationCatalog.Get(option.displayNameKey, option.displayName)));
                }
            languageDropdown.ClearOptions();
            languageDropdown.AddOptions(options);
            RefreshLanguageDropdownValue();
        }

        private static string FormatResolution(Resolution resolution) =>
            resolution.width + " × " + resolution.height;

        private void HideDropdowns()
        {
            if (resolutionDropdown != null) resolutionDropdown.Hide();
            if (languageDropdown != null) languageDropdown.Hide();
        }

        private void SelectResolutionIndex(int index)
        {
            if (_suppressEvents || index < 0 || index >= _availableResolutions.Count) return;
            ResolutionOption option = _availableResolutions[index];
            BeginDisplayPreview(new GameSettingsStore.DisplaySettings(
                option.Width, option.Height, _committedDisplay.Fullscreen));
        }

        private void RefreshResolutionDropdownValue()
        {
            if (resolutionDropdown == null || _availableResolutions.Count == 0) return;
            int selectedIndex = _availableResolutions.FindIndex(option =>
                option.Width == (_displayPreviewActive ? _pendingDisplay.Width : _committedDisplay.Width) &&
                option.Height == (_displayPreviewActive ? _pendingDisplay.Height : _committedDisplay.Height));
            if (selectedIndex < 0) selectedIndex = 0;
            resolutionDropdown.SetValueWithoutNotify(selectedIndex);
            resolutionDropdown.RefreshShownValue();
        }

        private void SelectLanguageIndex(int index)
        {
            if (_suppressEvents || languageOptions == null || index < 0 || index >= languageOptions.Length) return;
            SettingsLanguageOption option = languageOptions[index];
            if (option == null) return;
            LanguageSelectorController.SelectLanguage(option.code, option.hasTranslation);
        }

        private void RefreshLanguageDropdownValue()
        {
            if (languageDropdown == null || languageOptions == null) return;
            int selectedIndex = Array.FindIndex(languageOptions, option => option != null &&
                string.Equals(option.code, LanguageSelectorController.SelectedLanguageCode,
                    StringComparison.OrdinalIgnoreCase));
            if (selectedIndex < 0) selectedIndex = 0;
            if (languageDropdown.options.Count == 0) return;
            languageDropdown.SetValueWithoutNotify(Mathf.Clamp(selectedIndex, 0, languageDropdown.options.Count - 1));
            languageDropdown.RefreshShownValue();
        }

        private void OnFullscreenChanged(bool fullscreen)
        {
            if (_suppressEvents) return;
            BeginDisplayPreview(new GameSettingsStore.DisplaySettings(
                _committedDisplay.Width, _committedDisplay.Height, fullscreen));
        }

        private void BeginDisplayPreview(GameSettingsStore.DisplaySettings target)
        {
            if (target.Width == _committedDisplay.Width && target.Height == _committedDisplay.Height &&
                target.Fullscreen == _committedDisplay.Fullscreen)
            {
                RefreshDisplayControls();
                return;
            }

            if (_displayConfirmationRoutine != null)
            {
                StopCoroutine(_displayConfirmationRoutine);
                _displayConfirmationRoutine = null;
            }
            _pendingDisplay = target;
            _displayPreviewActive = true;
            GameSettingsStore.ApplyDisplaySettings(target);
            _suppressEvents = true;
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(target.Fullscreen);
            _suppressEvents = false;
            RefreshDisplayControls();
            ShowConfirmation(ConfirmationAction.DisplayPreview);
            _displayConfirmationRoutine = StartCoroutine(DisplayConfirmationCountdown());
        }

        private IEnumerator DisplayConfirmationCountdown()
        {
            int remaining = DisplayConfirmationSeconds;
            while (remaining > 0 && _confirmationAction == ConfirmationAction.DisplayPreview)
            {
                if (confirmationBodyText != null)
                    confirmationBodyText.text = T("settings.display.confirm_body", "Keep these display settings?") +
                        "\n" + remaining;
                if (confirmationConfirmText != null)
                    confirmationConfirmText.text = T("settings.confirm.keep", "Keep") + " (" + remaining + ")";
                yield return new WaitForSecondsRealtime(1f);
                remaining--;
            }
            _displayConfirmationRoutine = null;
            if (_confirmationAction == ConfirmationAction.DisplayPreview) CancelConfirmation();
        }

        private void OnLanguageSelectionChanged()
        {
            BuildLanguageOptions();
            RefreshLocalizedContent();
        }

        private void RefreshLocalizedContent()
        {
            SetText(titleText, "settings.title", "설정");
            SetText(audioHeadingText, "settings.audio", "사운드");
            SetText(musicLabelText, "settings.music", "배경 음악");
            SetText(soundLabelText, "settings.sound", "효과음");
            SetText(displayHeadingText, "settings.display", "화면");
            SetText(resolutionLabelText, "settings.resolution", "해상도");
            SetText(fullscreenLabelText, "settings.fullscreen", "전체 화면");
            SetText(languageHeadingText, "settings.language", "언어");
            SetText(closeButtonText, "ui.close", "닫기");
            SetText(quitButtonText, "settings.quit", "게임 종료");
            SetText(resetButtonText, "settings.reset", "데이터 초기화");
            SetText(languageHintText, "settings.language.fallback",
                "한국어·영어 외 언어는 한국어로 표시됩니다.");
            SetText(fullscreenToggleText, _committedDisplay.Fullscreen ? "settings.on" : "settings.off",
                _committedDisplay.Fullscreen ? "ON" : "OFF");
            RefreshDisplayControls();
            if (_confirmationAction != ConfirmationAction.None) RefreshConfirmationText();
            ApplyRuntimeFont();
        }

        private void RefreshDisplayControls()
        {
            RefreshResolutionDropdownValue();
            if (fullscreenToggleText != null)
            {
                bool fullscreen = _displayPreviewActive ? _pendingDisplay.Fullscreen : _committedDisplay.Fullscreen;
                fullscreenToggleText.text = T(fullscreen ? "settings.on" : "settings.off", fullscreen ? "ON" : "OFF");
            }
            if (fullscreenIconOn != null) fullscreenIconOn.SetActive(_displayPreviewActive ? _pendingDisplay.Fullscreen : _committedDisplay.Fullscreen);
            if (fullscreenIconOff != null) fullscreenIconOff.SetActive(!(_displayPreviewActive ? _pendingDisplay.Fullscreen : _committedDisplay.Fullscreen));
            RefreshLanguageDropdownValue();
        }

        private static SettingsLanguageOption[] LoadLanguageOptions()
        {
            const string prefix = "settings.language.name.";
            string[] keys = LocalizationCatalog.KeysWithPrefix(prefix);
            if (keys.Length == 0)
            {
                return new[]
                {
                    new SettingsLanguageOption { code = "ko", displayName = "한국어", displayNameKey = prefix + "ko", hasTranslation = true },
                    new SettingsLanguageOption { code = "en", displayName = "English", displayNameKey = prefix + "en", hasTranslation = true }
                };
            }

            var options = new List<SettingsLanguageOption>(keys.Length);
            foreach (string key in keys)
            {
                string code = key.Substring(prefix.Length);
                if (!LocaleCode.TryNormalize(code, out code)) continue;
                options.Add(new SettingsLanguageOption
                {
                    code = code,
                    displayNameKey = key,
                    displayName = LocalizationCatalog.Get(key, code),
                    hasTranslation = code == "ko" || code == "en"
                });
            }
            options.Sort((left, right) =>
            {
                string leftName = LocalizationCatalog.Get(left.displayNameKey, left.displayName);
                string rightName = LocalizationCatalog.Get(right.displayNameKey, right.displayName);
                int nameOrder = string.Compare(leftName, rightName, StringComparison.CurrentCultureIgnoreCase);
                return nameOrder != 0 ? nameOrder : string.Compare(left.code, right.code, StringComparison.Ordinal);
            });
            return options.ToArray();
        }

        private static string FormatResolution(int width, int height) => width + " × " + height;

        private void ApplyRuntimeFont()
        {
            TMP_FontAsset font = LocalizedTypography.GetFont(null);
            if (font == null) return;
            foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
            {
                if (text == null) continue;
                text.font = font;
                text.fontWeight = FontWeight.Bold;
                LocalizedTypography.ApplyOutline(text);
            }
        }

        private static void SetText(TMP_Text target, string key, string fallback)
        {
            if (target != null) target.text = LocalizationCatalog.Get(key, fallback);
        }

        private static string T(string key, string fallback) => LocalizationCatalog.Get(key, fallback);

        private void ShowConfirmation(ConfirmationAction action)
        {
            _confirmationAction = action;
            HideDropdowns();
            if (confirmationCancelButton != null) confirmationCancelButton.gameObject.SetActive(true);
            if (confirmationWarningIcon != null)
                confirmationWarningIcon.SetActive(action == ConfirmationAction.ResetProgress);
            if (confirmationRoot != null) confirmationRoot.SetActive(true);
            RefreshConfirmationText();
            if (confirmationRoot != null) confirmationRoot.transform.SetAsLastSibling();
        }

        private void RefreshConfirmationText()
        {
            switch (_confirmationAction)
            {
                case ConfirmationAction.Quit:
                    SetText(confirmationTitleText, "settings.quit.confirm_title", "게임 종료");
                    SetText(confirmationBodyText, "settings.quit.confirm_body", "게임을 종료할까요?");
                    SetText(confirmationConfirmText, "settings.confirm.quit", "종료");
                    break;
                case ConfirmationAction.ResetProgress:
                    SetText(confirmationTitleText, "settings.reset.confirm_title", "데이터 초기화");
                    SetText(confirmationBodyText, "settings.reset.confirm_body",
                        "모든 게임 진행도를 초기화할까요? 이 작업은 되돌릴 수 없습니다.");
                    SetText(confirmationConfirmText, "settings.confirm.reset", "초기화");
                    break;
                case ConfirmationAction.DisplayPreview:
                    SetText(confirmationTitleText, "settings.display.confirm_title", "화면 설정");
                    if (confirmationBodyText != null)
                        confirmationBodyText.text = T("settings.display.confirm_body", "Keep these display settings?") +
                            "\n" + DisplayConfirmationSeconds;
                    if (confirmationConfirmText != null)
                        confirmationConfirmText.text = T("settings.confirm.keep", "유지") +
                            " (" + DisplayConfirmationSeconds + ")";
                    break;
                default:
                    break;
            }
            SetText(confirmationCancelText, "settings.confirm.cancel", "취소");
            ApplyRuntimeFont();
        }

        private void ConfirmAction()
        {
            switch (_confirmationAction)
            {
                case ConfirmationAction.None:
                    if (confirmationRoot != null) confirmationRoot.SetActive(false);
                    if (confirmationCancelButton != null) confirmationCancelButton.gameObject.SetActive(true);
                    break;
                case ConfirmationAction.Quit:
                    GameSettingsStore.SaveAudioPreferences();
                    _confirmationAction = ConfirmationAction.None;
                    Application.Quit();
                    break;
                case ConfirmationAction.ResetProgress:
                    ResetProgressAndRestart();
                    break;
                case ConfirmationAction.DisplayPreview:
                    if (_displayConfirmationRoutine != null)
                    {
                        StopCoroutine(_displayConfirmationRoutine);
                        _displayConfirmationRoutine = null;
                    }
                    _committedDisplay = _pendingDisplay;
                    _displayPreviewActive = false;
                    GameSettingsStore.SaveDisplaySettings(_committedDisplay);
                    _confirmationAction = ConfirmationAction.None;
                    if (confirmationRoot != null) confirmationRoot.SetActive(false);
                    BuildResolutionOptions();
                    RefreshDisplayControls();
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
            _confirmationAction = ConfirmationAction.None;
            if (confirmationWarningIcon != null) confirmationWarningIcon.SetActive(false);
            SetText(confirmationTitleText, "settings.reset.failed_title", "초기화 실패");
            SetText(confirmationBodyText, "settings.reset.failed_body", "진행도를 초기화하지 못했습니다. 저장 상태를 확인해 주세요.");
            SetText(confirmationConfirmText, "settings.confirm.ok", "확인");
            SetText(confirmationCancelText, "settings.confirm.cancel", "닫기");
            if (confirmationCancelButton != null) confirmationCancelButton.gameObject.SetActive(false);
            if (confirmationRoot != null) confirmationRoot.SetActive(true);
        }

        private void CancelConfirmation()
        {
            if (_displayConfirmationRoutine != null)
            {
                StopCoroutine(_displayConfirmationRoutine);
                _displayConfirmationRoutine = null;
            }
            if (_displayPreviewActive) RevertDisplayPreview();
            _confirmationAction = ConfirmationAction.None;
            if (confirmationWarningIcon != null) confirmationWarningIcon.SetActive(false);
            if (confirmationRoot != null) confirmationRoot.SetActive(false);
            if (confirmationCancelButton != null) confirmationCancelButton.gameObject.SetActive(true);
            RefreshDisplayControls();
        }

        private void RevertDisplayPreview()
        {
            GameSettingsStore.ApplyDisplaySettings(_committedDisplay);
            _displayPreviewActive = false;
            _pendingDisplay = _committedDisplay;
            _suppressEvents = true;
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(_committedDisplay.Fullscreen);
            _suppressEvents = false;
        }

        private void CloseSettings()
        {
            if (_displayPreviewActive) CancelConfirmation();
            GameSettingsStore.SaveAudioPreferences();
            AppUiRootController root = FindFirstObjectByType<AppUiRootController>();
            if (root != null) root.CloseSettings();
            else gameObject.SetActive(false);
        }
    }
}
