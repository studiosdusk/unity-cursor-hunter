using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.App
{
    /// <summary>Collect the display candidates independently of the dropdown presentation.</summary>
    public static class ResolutionPicker
    {
        // Borderless and windowed modes also support common sizes on displays reporting just one mode.
        private static readonly Vector2Int[] Presets =
        {
            new(3840, 2160), new(2560, 1600), new(2560, 1440), new(1920, 1200),
            new(1920, 1080), new(1680, 1050), new(1600, 900), new(1440, 900),
            new(1366, 768), new(1280, 800), new(1280, 720)
        };

        public static string Aspect(Vector2Int size)
        {
            float ratio = size.x / (float)size.y;
            if (Mathf.Abs(ratio - 16f / 9) < .01f) return "16:9";
            if (Mathf.Abs(ratio - 1.6f) < .01f) return "16:10";
            if (Mathf.Abs(ratio - 4f / 3) < .01f) return "4:3";
            if (Mathf.Abs(ratio - 1.25f) < .01f) return "5:4";
            if (Mathf.Abs(ratio - 21f / 9) < .07f) return "21:9";
            if (Mathf.Abs(ratio - 32f / 9) < .01f) return "32:9";
            return ratio.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ":1";
        }

        // FullScreenWindow scales the entire rendered image, including Overlay canvases,
        // to the desktop. Only request exact 16:9 sizes, even on e.g. 1366 x 768 panels.
        public static Vector2Int FullscreenSize(Vector2Int monitor, Vector2Int preferred = default)
        {
            int units = Mathf.Min(monitor.x / 16, monitor.y / 9);
            if (units < 1) return new Vector2Int(1920, 1080);
            return FitsFullscreen(preferred, monitor) ? preferred : new Vector2Int(units * 16, units * 9);
        }

        private static bool FitsFullscreen(Vector2Int size, Vector2Int monitor) =>
            size.x >= 1280 && size.y >= 720 && size.x <= monitor.x && size.y <= monitor.y &&
            size.x * 9L == size.y * 16L;

        public static void CollectSizes(List<Vector2Int> result, Resolution[] modes, Vector2Int monitor,
            Vector2Int current, bool fixedAspect = false)
        {
            result.Clear();
            if (monitor.x < 1 || monitor.y < 1) monitor = current;
            if (fixedAspect)
            {
                current = FullscreenSize(monitor, current);
                monitor = FullscreenSize(monitor);
            }
            var unique = new HashSet<Vector2Int> { current, monitor };
            void Add(Vector2Int size)
            {
                if (!fixedAspect || FitsFullscreen(size, monitor)) unique.Add(size);
            }
            foreach (var mode in modes)
                if (mode.width >= 1280 && mode.height >= 720) Add(new Vector2Int(mode.width, mode.height));
            foreach (var size in Presets)
                if (size.x <= monitor.x && size.y <= monitor.y) Add(size);

            result.AddRange(unique);
            // Keep both reference sizes visible on first open. Group the rest by aspect, then width.
            int Ratio(Vector2Int s) => Mathf.RoundToInt(100f * s.x / s.y);
            int Group(Vector2Int s)
            {
                if (s == monitor) return 0;
                if (s == current) return 1;
                int ratio = Ratio(s);
                if (ratio == Ratio(monitor)) return 2;
                if (ratio == 178) return 3;
                return 4 + ratio;
            }
            result.Sort((a, b) =>
            {
                int order = Group(a).CompareTo(Group(b));
                if (order != 0) return order;
                int width = b.x.CompareTo(a.x);
                return width != 0 ? width : b.y.CompareTo(a.y);
            });
        }

        public static Vector2Int MonitorSize()
        {
            var desktop = Screen.mainWindowDisplayInfo;
            if (desktop.width > 0 && desktop.height > 0) return new Vector2Int(desktop.width, desktop.height);
            var native = Screen.currentResolution;
            return new Vector2Int(native.width, native.height);
        }
    }
}
