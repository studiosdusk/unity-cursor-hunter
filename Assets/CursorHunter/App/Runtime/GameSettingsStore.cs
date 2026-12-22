using CursorHunter.Audio;
using UnityEngine;

namespace CursorHunter.App
{
    /// <summary>Player preferences that are independent from saved progression.</summary>
    public static class GameSettingsStore
    {
        private const string MusicVolumeKey = "CursorHunter.Settings.MusicVolume";
        private const string SoundVolumeKey = "CursorHunter.Settings.SoundVolume";
        private const string ResolutionWidthKey = "CursorHunter.Settings.ResolutionWidth";
        private const string ResolutionHeightKey = "CursorHunter.Settings.ResolutionHeight";
        private const string FullscreenKey = "CursorHunter.Settings.Fullscreen";
        private static WindowsDisplayController _windowsDisplay;

        internal static bool WindowsPlayer => Application.platform == RuntimePlatform.WindowsPlayer;

        public readonly struct DisplaySettings
        {
            public DisplaySettings(int width, int height, bool fullscreen)
            {
                Width = width;
                Height = height;
                Fullscreen = fullscreen;
            }

            public int Width { get; }
            public int Height { get; }
            public bool Fullscreen { get; }
            public Vector2Int Size => new Vector2Int(Width, Height);

            public DisplaySettings ForWindowsMonitor(Vector2Int monitor)
            {
                if (!Fullscreen) return this;
                var size = ResolutionPicker.FullscreenSize(monitor, Size);
                return new DisplaySettings(size.x, size.y, true);
            }
        }

        public static float MusicVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));
        public static float SoundVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(SoundVolumeKey, 1f));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyPreferencesBeforeSceneLoad() => ApplyAudioPreferences();

        public static void ApplyAudioPreferences()
        {
            BackgroundMusic.SetMasterVolume(MusicVolume);
            SoundEffects.SetMasterVolume(SoundVolume);
        }

        public static void SetMusicVolume(float value)
        {
            float clamped = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicVolumeKey, clamped);
            BackgroundMusic.SetMasterVolume(clamped);
        }

        public static void SetSoundVolume(float value)
        {
            float clamped = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SoundVolumeKey, clamped);
            SoundEffects.SetMasterVolume(clamped);
        }

        // A player may have resized the window since the last save; show its current dimensions.
        public static DisplaySettings CurrentDisplaySettings()
        {
            if (_windowsDisplay != null) return _windowsDisplay.Current;
            if (Application.isEditor || Screen.width <= 0 || Screen.height <= 0) return ReadDisplaySettings();
            return new DisplaySettings(Screen.width, Screen.height, Screen.fullScreen);
        }

        public static DisplaySettings ReadDisplaySettings()
        {
            Resolution nativeResolution = Screen.currentResolution;
            int fallbackWidth = Screen.width >= 640 ? Screen.width : nativeResolution.width;
            int fallbackHeight = Screen.height >= 360 ? Screen.height : nativeResolution.height;
            // The Editor Game view can report its dock/preview dimensions as
            // Screen.width and Screen.height. Use the standalone project's
            // launch size for an unsaved Editor preview instead.
            if (Application.isEditor && !HasSavedDisplaySettings)
            {
                fallbackWidth = 1920;
                fallbackHeight = 1080;
            }
            if (fallbackWidth < 640) fallbackWidth = 1920;
            if (fallbackHeight < 360) fallbackHeight = 1080;
            int width = PlayerPrefs.GetInt(ResolutionWidthKey, fallbackWidth);
            int height = PlayerPrefs.GetInt(ResolutionHeightKey, fallbackHeight);
            bool fullscreen = PlayerPrefs.GetInt(FullscreenKey, 1) != 0;
            if (width < 640 || height < 360)
            {
                width = fallbackWidth;
                height = fallbackHeight;
            }
            return new DisplaySettings(width, height, fullscreen);
        }

        public static bool HasSavedDisplaySettings =>
            PlayerPrefs.HasKey(ResolutionWidthKey) && PlayerPrefs.HasKey(ResolutionHeightKey);

        public static DisplaySettings ApplyDisplaySettings(DisplaySettings settings)
        {
            if (settings.Width <= 0 || settings.Height <= 0) return CurrentDisplaySettings();
            if (WindowsPlayer)
            {
                if (_windowsDisplay == null)
                {
                    var root = new GameObject("CursorHunter Windows Display");
                    Object.DontDestroyOnLoad(root);
                    _windowsDisplay = root.AddComponent<WindowsDisplayController>();
                }
                return _windowsDisplay.Apply(settings);
            }
            Screen.SetResolution(settings.Width, settings.Height,
                settings.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            return settings;
        }

        public static void SaveDisplaySettings(DisplaySettings settings)
        {
            PlayerPrefs.SetInt(ResolutionWidthKey, Mathf.Max(1, settings.Width));
            PlayerPrefs.SetInt(ResolutionHeightKey, Mathf.Max(1, settings.Height));
            PlayerPrefs.SetInt(FullscreenKey, settings.Fullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SaveAudioPreferences() => PlayerPrefs.Save();
    }
}
