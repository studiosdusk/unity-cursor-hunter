using System;
using System.Collections.Generic;
using CursorHunter.Audio;
using CursorHunter.Data;
using CursorHunter.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CursorHunter.App
{
    [Serializable]
    public sealed class UiScreenBinding
    {
        [SerializeField] private UiScreenId screenId;
        [SerializeField] private GameObject root;
        [Tooltip("World roots sharing visibility with this screen.")]
        [SerializeField] private GameObject[] additionalRoots = Array.Empty<GameObject>();
        public UiScreenId ScreenId => screenId;
        public GameObject Root => root;
        public bool IsValid => root != null;
        public void SetVisible(bool visible)
        {
            if (root != null && root.activeSelf != visible) root.SetActive(visible);
            if (additionalRoots == null) return;
            foreach (GameObject item in additionalRoots)
                if (item != null && item.activeSelf != visible) item.SetActive(visible);
        }
    }

    /// <summary>Owns mutually exclusive application screens.</summary>
    [DisallowMultipleComponent]
    public sealed class AppUiRootController : MonoBehaviour
    {
        [SerializeField] private UiScreenBinding[] screenBindings = Array.Empty<UiScreenBinding>();
        [SerializeField] private UiScreenId initialScreen = UiScreenId.Trait;
        [SerializeField] private TraitScreenController progression;
        [SerializeField] private LocalizedTmpLabel profileErrorMessage;
        [SerializeField] private StarWipe screenWipe;
        private readonly Dictionary<UiScreenId, UiScreenBinding> _bindings =
            new Dictionary<UiScreenId, UiScreenBinding>();
        private UiScreenId _currentScreen = UiScreenId.Trait;
        private UiScreenId _screenBeforeSettings = UiScreenId.Trait;
        private bool _hasCurrentScreen;
        private bool _hasScreenBeforeSettings;
        private bool _bindingsInitialized;
        private TitleScreen _title;
        public event Action<UiScreenId, UiScreenId> ScreenChanged;
        public UiScreenId CurrentScreen => _hasCurrentScreen ? _currentScreen : initialScreen;

        private void Awake()
        {
            InitializeBindings();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
                    if (label.textWrappingMode != TextWrappingModes.NoWrap && label.GetComponentInParent<TMP_InputField>(true) == null)
                        LocalizedTypography.ApplyLineBreaks(label);
            LanguageSelectorController.EnsureRuntime();
            UiButtonAudioFeedback.Install(gameObject);
            if (_bindings.TryGetValue(UiScreenId.ProfileLoadError, out var profile))
                LocalizedUiFont.BindScreen(profile.Root);
            if (_bindings.TryGetValue(UiScreenId.Title, out var title))
            {
                _title = title.Root.GetComponent<TitleScreen>();
                _title.Bind(this);
            }
            BindSceneLabels();
            if (!_bindings.ContainsKey(initialScreen) || !_bindings[initialScreen].IsValid)
                initialScreen = UiScreenId.Trait;
            ShowScreen(progression != null && progression.IsProfileLoadBlocked
                ? UiScreenId.ProfileLoadError : initialScreen);
        }

        private void BindSceneLabels()
        {
            if (!_bindings.TryGetValue(UiScreenId.Settings, out var settings)) return;
            var canvas = settings.Root.transform.parent;
            if (canvas == null) return;
            void Bind(string path, string key, string fallback)
            {
                var target = canvas.Find(path);
                if (target == null || !target.TryGetComponent<TMPro.TMP_Text>(out var label)) return;
                // These older buttons were authored with a Latin-only font.
                LocalizedTypography.ApplyKoreanTheme(label);
                LocalizedTmpLabel.Attach(label, key, fallback);
            }

            Bind("InGameObjects/RetireButton/Text (TMP)", "ui.combat.retire", "중도 포기");
            Bind("Group_Buttons/List/Menu_Field", "ui.menu.field", "필드");
            Bind("Group_Buttons/List (1)/Menu_Field", "ui.menu.boss", "보스");
            Bind("Group_Buttons/List (2)/Menu_Field", "ui.menu.trait", "특성");
            Bind("Group_Buttons/List (3)/Menu_Field", "ui.menu.settings", "설정");
            Bind("FieldPanel_Root/Label_Oval02_Demo/Text", "ui.menu.field", "필드");
            Bind("FieldPanel_Root/Button_RunStart/Text", "ui.menu.start", "사냥 시작");
            Bind("FieldPanel_Root/Button_BOSSHUNT/Text", "ui.menu.raid", "레이드");
            Bind("FieldPanel_Root/Button_BOSSRESET/Text", "ui.menu.reset_boss", "보스 진행 초기화");
            Bind("BossPanel_Root/Label_Oval02_Demo/Text", "ui.menu.boss", "보스");
            Bind("TraitPanel_Root/Label_Oval02_Demo/Text", "ui.menu.trait", "특성");
        }

        private void OnEnable()
        {
            if (_hasCurrentScreen) SetMusicForScreen(_currentScreen);
        }

        private void Update()
        {
            BackgroundMusic.Tick(Time.unscaledDeltaTime);
            if (CurrentScreen == UiScreenId.Settings || Keyboard.current == null ||
                !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (CurrentScreen == UiScreenId.Title) _title.Back();
            else ShowSettings();
        }
        private void OnDisable()
        {
            if (screenWipe != null) screenWipe.Cancel();
            BackgroundMusic.Stop();
        }

        internal void Navigate(Action navigate)
        {
            if (screenWipe != null) screenWipe.Navigate(navigate);
            else navigate();
        }

        internal void PlayScreenWipe()
        {
            if (screenWipe != null) screenWipe.Play();
        }

        // Kept as compatibility entry points for older scene buttons. The menu is no longer a destination.
        public void ShowMainMenu() => ShowTrait();
        public void ShowTrait() => ShowScreen(UiScreenId.Trait);
        public void ShowFieldSelect() => ShowScreen(UiScreenId.FieldSelect);
        public void ShowBossSelect() => ShowScreen(UiScreenId.BossSelect);
        public void ShowSettings() => ShowScreen(UiScreenId.Settings);
        public void EnterCombat() => ShowScreen(UiScreenId.Combat);
        public void CloseFieldSelect() => ShowTrait();
        public void CloseBossSelect() => ShowTrait();
        public void CloseTrait() => ShowTrait();
        public void CloseSettings()
        {
            UiScreenId returnScreen = _hasScreenBeforeSettings ? _screenBeforeSettings : UiScreenId.Trait;
            _hasScreenBeforeSettings = false;
            ShowScreen(returnScreen);
        }

        // Retry through the same startup and migration path after an update or save restoration.
        public void RetryProfileLoad()
        {
            if (CurrentScreen == UiScreenId.ProfileLoadError)
                SceneManager.LoadScene(gameObject.scene.buildIndex, LoadSceneMode.Single);
        }

        public bool ShowScreen(UiScreenId screenId)
        {
            InitializeBindings();
            bool blocked = progression != null && progression.IsProfileLoadBlocked;
            if (blocked != (screenId == UiScreenId.ProfileLoadError))
                return false;
            if (screenId == UiScreenId.MainMenu) screenId = UiScreenId.Trait;
            if (!_bindings.TryGetValue(screenId, out UiScreenBinding target) || !target.IsValid)
            {
                InitializeBindings(true);
                if (!_bindings.TryGetValue(screenId, out target) || !target.IsValid)
                {
                    Debug.LogError("AppUiRootController has no valid binding for screen '" + screenId + "'.", this);
                    return false;
                }
            }
            UiScreenId previous = CurrentScreen;
            bool settingsOverlay = previous == UiScreenId.Settings || screenId == UiScreenId.Settings;
            if (settingsOverlay && screenWipe != null) screenWipe.Cancel();
            if (screenId == UiScreenId.Settings && previous != UiScreenId.Settings)
            {
                _screenBeforeSettings = previous;
                _hasScreenBeforeSettings = true;
                target.Root.transform.SetAsLastSibling();
            }
            // The full-screen settings shade consumes pointer input. Keep the underlying
            // screen alive so closing settings cannot re-enter a run or rebuild a selection.
            if (screenId != UiScreenId.Settings)
            {
                _hasScreenBeforeSettings = false;
                foreach (UiScreenBinding binding in _bindings.Values)
                    if (binding != target) binding.SetVisible(false);
            }
            if (screenId == UiScreenId.ProfileLoadError && profileErrorMessage != null)
                profileErrorMessage.Bind(progression.ProfileLoadStatus switch
                {
                    ProgressionLoadStatus.Unsupported => "ui.profile.unsupported",
                    ProgressionLoadStatus.ResetFailed => "ui.profile.reset_failed",
                    _ => "ui.profile.corrupt"
                }, string.Empty);
            target.SetVisible(true);
            if (previous == UiScreenId.Title && screenId == UiScreenId.Settings)
                _title.SetSettingsOpen(true);
            if (previous == UiScreenId.Settings && screenId == UiScreenId.Title)
                _title.SetSettingsOpen(false);
            if (screenId != UiScreenId.Settings) SetMusicForScreen(screenId);
            UiButtonAudioFeedback.Install(target.Root);
            bool changed = !_hasCurrentScreen || previous != screenId;
            // Retry and next boss enter another run without changing the screen id.
            if (_hasCurrentScreen && !settingsOverlay && (changed || screenId == UiScreenId.Combat))
                PlayScreenWipe();
            _currentScreen = screenId;
            _hasCurrentScreen = true;
            if (changed) ScreenChanged?.Invoke(previous, screenId);
            return true;
        }

        public bool IsVisible(UiScreenId screenId)
        {
            InitializeBindings();
            return _bindings.TryGetValue(screenId, out UiScreenBinding binding) &&
                binding.IsValid && binding.Root.activeSelf;
        }

        private static void SetMusicForScreen(UiScreenId screenId)
        {
            if (screenId != UiScreenId.Combat)
            {
                BackgroundMusic.SetCue(MusicCue.Upgrade);
                return;
            }
            var hunt = FindFirstObjectByType<HuntManager>(FindObjectsInactive.Include);
            BackgroundMusic.SetCue(hunt != null && hunt.IsBossCombatActive
                ? MusicCue.BossCombat : MusicCue.NormalCombat);
        }

        private void InitializeBindings(bool force = false)
        {
            if (_bindingsInitialized && !force) return;
            _bindings.Clear();
            if (screenBindings != null)
            {
                foreach (UiScreenBinding binding in screenBindings)
                {
                    if (binding == null || !binding.IsValid) continue;
                    if (_bindings.ContainsKey(binding.ScreenId))
                    {
                        Debug.LogError("AppUiRootController contains duplicate screen binding '" + binding.ScreenId + "'.", this);
                        continue;
                    }
                    _bindings.Add(binding.ScreenId, binding);
                }
            }
            _bindingsInitialized = true;
        }

    }

}
