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

    /// <summary>Owns mutually exclusive application screens. Progression is the launch screen.</summary>
    [DisallowMultipleComponent]
    public sealed class AppUiRootController : MonoBehaviour
    {
        [SerializeField] private UiScreenBinding[] screenBindings = Array.Empty<UiScreenBinding>();
        [SerializeField] private UiScreenId initialScreen = UiScreenId.Trait;
        [SerializeField] private TraitScreenController progression;
        [SerializeField] private LocalizedTmpLabel profileErrorMessage;
        private readonly Dictionary<UiScreenId, UiScreenBinding> _bindings =
            new Dictionary<UiScreenId, UiScreenBinding>();
        private UiScreenId _currentScreen = UiScreenId.Trait;
        private UiScreenId _screenBeforeSettings = UiScreenId.Trait;
        private bool _hasCurrentScreen;
        private bool _hasScreenBeforeSettings;
        private bool _bindingsInitialized;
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
            if (!_bindings.ContainsKey(initialScreen) || !_bindings[initialScreen].IsValid)
                initialScreen = UiScreenId.Trait;
            ShowScreen(progression != null && progression.IsProfileLoadBlocked
                ? UiScreenId.ProfileLoadError : initialScreen);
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
            ShowSettings();
        }
        private void OnDisable() => BackgroundMusic.Stop();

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
            if (screenId == UiScreenId.Settings && previous != UiScreenId.Settings)
            {
                _screenBeforeSettings = previous;
                _hasScreenBeforeSettings = true;
            }
            foreach (UiScreenBinding binding in _bindings.Values)
                if (binding != target) binding.SetVisible(false);
            if (screenId == UiScreenId.ProfileLoadError && profileErrorMessage != null)
                profileErrorMessage.Bind(progression.ProfileLoadStatus switch
                {
                    ProgressionLoadStatus.Unsupported => "ui.profile.unsupported",
                    ProgressionLoadStatus.ResetFailed => "ui.profile.reset_failed",
                    _ => "ui.profile.corrupt"
                }, string.Empty);
            target.SetVisible(true);
            SetMusicForScreen(screenId);
            if (screenId != UiScreenId.Trait) InstallButtonAudio(target.Root);
            bool changed = !_hasCurrentScreen || previous != screenId;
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

        private static void InstallButtonAudio(GameObject root)
        {
            if (root == null) return;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                if (button != null && button.GetComponent<AppUiButtonClickFeedback>() == null)
                    button.gameObject.AddComponent<AppUiButtonClickFeedback>();
        }
    }

}
