using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Lists sizes without changing the window. Rows are reused between visits.</summary>
    public sealed class ResolutionPicker : MonoBehaviour
    {
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private Button itemTemplate;
        [SerializeField] private Button back;
        [SerializeField] private Button backdrop;
        [SerializeField] private RectTransform panel;

        // Borderless and windowed modes also support common sizes on displays reporting just one mode.
        private static readonly Vector2Int[] Presets =
        {
            new(3840, 2160), new(2560, 1600), new(2560, 1440), new(1920, 1200),
            new(1920, 1080), new(1680, 1050), new(1600, 900), new(1440, 900),
            new(1366, 768), new(1280, 800), new(1280, 720)
        };

        private readonly List<Vector2Int> sizes = new();
        private readonly List<Button> rows = new();
        private Action<Vector2Int> select;
        private GameObject focused;
        private float Step => ((RectTransform)itemTemplate.transform).rect.height + 6f;

        public void Bind(Action<Vector2Int> choose, Action cancel)
        {
            select = choose;
            back.onClick.AddListener(cancel.Invoke);
            backdrop.onClick.AddListener(cancel.Invoke);
        }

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

        public void Show(Vector2Int current, Vector2Int selected, string currentLabel, string recommendedLabel)
        {
            var desktop = Screen.mainWindowDisplayInfo;
            var monitor = new Vector2Int(desktop.width, desktop.height);
            if (monitor.x <= 0 || monitor.y <= 0)
                monitor = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            CollectSizes(sizes, Screen.resolutions, monitor, current);
            gameObject.SetActive(true);
            Fit();
            int selectedIndex = sizes.IndexOf(selected);
            if (selectedIndex < 0) selectedIndex = sizes.IndexOf(current);
            float step = Step;
            while (rows.Count < sizes.Count)
            {
                int index = rows.Count;
                var button = Instantiate(itemTemplate, scroll.content);
                button.onClick.AddListener(() => select(sizes[index]));
                var rect = (RectTransform)button.transform;
                rect.anchoredPosition = new Vector2(0, -(index + .5f) * step);
                rows.Add(button);
            }

            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < sizes.Count);
                if (i >= sizes.Count) continue;
                var size = sizes[i];
                bool chosen = i == selectedIndex;
                var label = row.transform.Find("OptionSize").GetComponent<TMP_Text>();
                label.text = $"{size.x} × {size.y}";
                label.color = chosen ? (Color)new Color32(255, 194, 82, 255) : Color.white;
                row.transform.Find("OptionAspect").GetComponent<TMP_Text>().text = Aspect(size);
                row.transform.Find("OptionCurrent").GetComponent<TMP_Text>().text = size == current ? currentLabel : "";
                row.transform.Find("OptionRecommended").GetComponent<TMP_Text>().text = size == monitor ? recommendedLabel : "";
                row.transform.Find("Selected").gameObject.SetActive(chosen);
                var nav = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = i == 0 ? back : rows[i - 1],
                    selectOnDown = i + 1 == sizes.Count ? back : rows[i + 1] };
                row.navigation = nav;
            }
            back.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnUp = rows[sizes.Count - 1], selectOnDown = rows[0] };
            scroll.content.sizeDelta = new Vector2(0, sizes.Count * step);
            scroll.StopMovement();
            scroll.verticalScrollbar.gameObject.SetActive(scroll.content.rect.height > scroll.viewport.rect.height);
            scroll.content.anchoredPosition = Vector2.zero;
            focused = null;
            rows[selectedIndex].Select();
            Reveal(selectedIndex);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && panel != null) Fit();
        }

        private void Fit()
        {
            var bounds = ((RectTransform)transform).rect;
            panel.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(bounds.width / 1000f, bounds.height / 800f));
        }

        private void LateUpdate()
        {
            var selection = EventSystem.current?.currentSelectedGameObject;
            if (focused == selection) return;
            focused = selection;
            if (selection == null || selection.transform.parent != scroll.content) return;
            int index = rows.IndexOf(selection.GetComponent<Button>());
            if (index >= 0) Reveal(index);
        }

        private void Reveal(int index)
        {
            float step = Step;
            float y = scroll.content.anchoredPosition.y;
            float available = scroll.viewport.rect.height;
            float next = Mathf.Clamp(y, (index + 1) * step - available, index * step);
            if (Mathf.Approximately(y, next)) return;
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(0, next);
        }
    }
}
