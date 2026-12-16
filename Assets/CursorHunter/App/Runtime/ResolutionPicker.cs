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

        public static void CollectSizes(List<Vector2Int> result, Resolution[] modes, Vector2Int monitor, Vector2Int current)
        {
            result.Clear();
            var unique = new HashSet<Vector2Int> { current };
            if (monitor.x < 1 || monitor.y < 1) monitor = current;
            unique.Add(monitor);
            foreach (var mode in modes)
                if (mode.width >= 1280 && mode.height >= 720) unique.Add(new Vector2Int(mode.width, mode.height));
            foreach (var size in Presets)
                if (size.x <= monitor.x && size.y <= monitor.y) unique.Add(size);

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

        public static Vector2Int CollectDisplaySizes(List<Vector2Int> sizes, Vector2Int current)
        {
            var desktop = Screen.mainWindowDisplayInfo;
            var monitor = new Vector2Int(desktop.width, desktop.height);
            if (monitor.x <= 0 || monitor.y <= 0)
                monitor = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            CollectSizes(sizes, Screen.resolutions, monitor, current);
            return monitor;
        }
    }
}
