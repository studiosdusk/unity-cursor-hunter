using UnityEngine;
using DisplaySettings = CursorHunter.App.GameSettingsStore.DisplaySettings;

namespace CursorHunter.App
{
    /// <summary>Reconcile OS fullscreen switches and display moves outside the settings menu.</summary>
    internal sealed class WindowsDisplayController : MonoBehaviour
    {
        internal static event System.Action<DisplaySettings> DisplayChanged;
        public DisplaySettings Current { get; private set; }
        private Vector2Int _monitor;
        private Vector2Int _preferredSize;
        private Vector2Int _observedSize;
        private FullScreenMode _observedMode;
        private int _requestFrame;
        private float _nextMonitorCheck;

        internal DisplaySettings Apply(DisplaySettings requested)
        {
            _monitor = ResolutionPicker.MonitorSize();
            if (requested.Fullscreen) RememberPreference(requested.Size, _monitor);
            Current = requested.ForWindowsMonitor(_monitor);
            _observedSize = Current.Size;
            _observedMode = Current.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            RequestResolution();
            return Current;
        }

        private void RememberPreference(Vector2Int size, Vector2Int monitor)
        {
            // A lower selection must survive a trip through a monitor where it happens
            // to be the maximum. Only the original recommendation follows the desktop.
            _preferredSize = size == ResolutionPicker.FullscreenSize(monitor) ? default : size;
        }

        private void RequestResolution()
        {
            _requestFrame = Time.frameCount;
            // Unity letterboxes the final image, so UI, world and pointer keep one coordinate space.
            Screen.SetResolution(Current.Width, Current.Height,
                Current.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        private void Update()
        {
            // SetResolution is deferred. Ignore the old back buffer and minimized windows.
            if (Time.frameCount <= _requestFrame || !Application.isFocused) return;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size.x <= 0 || size.y <= 0) return;
            var mode = Screen.fullScreenMode;
            bool fullscreen = mode == FullScreenMode.FullScreenWindow || mode == FullScreenMode.ExclusiveFullScreen;
            bool changed = size != _observedSize || mode != _observedMode;
            if (!changed && Time.unscaledTime < _nextMonitorCheck) return;

            // Reading display info also marshals the monitor name. Avoid doing that per frame.
            var monitor = _monitor;
            if (mode != _observedMode || Time.unscaledTime >= _nextMonitorCheck)
            {
                _nextMonitorCheck = Time.unscaledTime + 0.5f;
                monitor = ResolutionPicker.MonitorSize();
            }
            if (!changed && monitor == _monitor) return;

            // Remember the actual result, even if the driver declined the request. Never
            // issue SetResolution every frame for an unchanged, unsupported display mode.
            _observedSize = size;
            _observedMode = mode;
            bool switched = fullscreen != Current.Fullscreen;
            if (fullscreen)
            {
                var target = ResolutionPicker.FullscreenSize(monitor, _preferredSize);
                Current = new DisplaySettings(target.x, target.y, true);
                if (size != target || mode != FullScreenMode.FullScreenWindow) RequestResolution();
            }
            else
            {
                Current = new DisplaySettings(size.x, size.y, false);
            }
            _monitor = monitor;
            if (switched) GameSettingsStore.SaveDisplaySettings(Current);
            DisplayChanged?.Invoke(Current);
        }
    }
}
