using System;
using System.Collections.Generic;
using CursorHunter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>One anchored list shared by the two settings fields. Only the list scrolls.</summary>
    public sealed class SettingsDropdown : MonoBehaviour
    {
        [SerializeField] private RectTransform panel;
        [SerializeField] private RectTransform footer;
        [SerializeField] private Button backdrop;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private Button itemTemplate;

        private const float Gap = 6f;
        private const float Padding = 6f;
        private const int MaxRows = 4;
        private readonly List<Vector2Int> sizes = new();
        private readonly List<Option> rows = new();
        private Action<int> choose;
        private int focusedIndex;
        private int count;
        private float Step => ((RectTransform)itemTemplate.transform).rect.height;
        public SettingsMenuRow Owner { get; private set; }

        // Cache the child references once per pooled option, including the inactive language label.
        private sealed class Option
        {
            public readonly Button Button;
            public readonly TMP_Text Size, Aspect, Current, Recommended, Language;
            private readonly GameObject check;

            public Option(Button button)
            {
                Button = button;
                TMP_Text Label(string name) => button.transform.Find(name).GetComponent<TMP_Text>();
                Size = Label("OptionSize");
                Aspect = Label("OptionAspect");
                Current = Label("OptionCurrent");
                Recommended = Label("OptionRecommended");
                Language = Label("OptionLanguage");
                check = button.transform.Find("Selected").gameObject;
            }

            public void Configure(bool resolution, bool selected)
            {
                check.SetActive(selected);
                Language.gameObject.SetActive(!resolution);
                Size.gameObject.SetActive(resolution);
                Aspect.gameObject.SetActive(resolution);
                Current.gameObject.SetActive(resolution);
                Recommended.gameObject.SetActive(resolution);
                var label = resolution ? Size : Language;
                label.color = selected ? new Color32(255, 194, 82, 255) : Color.white;
                var colors = Button.colors;
                colors.normalColor = selected ? new Color32(41, 70, 92, 255) : Color.clear;
                Button.colors = colors;
            }
        }

        public void BindCancel(Action cancel) => backdrop.onClick.AddListener(cancel.Invoke);

        public void ShowResolutions(SettingsMenuRow owner, GameSettingsStore.DisplaySettings display,
            string currentLabel, string recommendedLabel, Action<Vector2Int> onChoose)
        {
            var monitor = ResolutionPicker.MonitorSize();
            bool fixedAspect = GameSettingsStore.WindowsPlayer && display.Fullscreen;
            var current = fixedAspect ? display.ForWindowsMonitor(monitor).Size : display.Size;
            ResolutionPicker.CollectSizes(sizes, Screen.resolutions, monitor, current, fixedAspect);
            var recommended = sizes[0];
            Show(owner, true, sizes.Count, sizes.IndexOf(current), i => onChoose(sizes[i]));
            var font = OptionFont(LocalizationCatalog.Language);
            for (int i = 0; i < sizes.Count; i++)
            {
                var size = sizes[i];
                var row = rows[i];
                ApplyFont(row.Size, font);
                ApplyFont(row.Aspect, font);
                ApplyFont(row.Current, font);
                ApplyFont(row.Recommended, font);
                row.Size.text = $"{size.x} × {size.y}";
                row.Aspect.text = ResolutionPicker.Aspect(size);
                bool both = size == current && size == recommended;
                SetMarker(row.Current, size == current ? currentLabel : "", both ? 1 : 0);
                SetMarker(row.Recommended, size == recommended ? recommendedLabel : "", both ? -1 : 0);
            }
        }

        private static void SetMarker(TMP_Text label, string caption, int offset)
        {
            label.text = caption;
            var rect = label.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, offset * rect.rect.height * .5f);
        }

        public void ShowLanguages(SettingsMenuRow owner, string[] codes, string[] names, string selected, Action<string> onChoose)
        {
            Show(owner, false, codes.Length, Array.IndexOf(codes, selected), i => onChoose(codes[i]));
            for (int i = 0; i < codes.Length; i++)
            {
                var label = rows[i].Language;
                label.text = names[i];
                // Native language names must continue to render after switching to another script.
                ApplyFont(label, OptionFont(codes[i]));
            }
        }

        private static TMP_FontAsset OptionFont(string code)
        {
            var theme = LocalizedTypography.Settings;
            var source = theme.GetSourceFont(code);
            return source == theme.sourceFont ? theme.koreanUiFont : LocalizedTypography.GetFont(source);
        }

        private static void ApplyFont(TMP_Text label, TMP_FontAsset font)
        {
            if (font == LocalizedTypography.Settings.koreanUiFont) LocalizedTypography.ApplyKoreanTheme(label);
            else
            {
                label.font = font;
                LocalizedTypography.ApplyOutline(label);
            }
        }

        private void Show(SettingsMenuRow owner, bool resolution, int length, int selectedIndex, Action<int> onChoose)
        {
            Owner = owner;
            owner.SetExpanded(true);
            count = length;
            choose = onChoose;
            gameObject.SetActive(true);
            float step = Step;
            while (rows.Count < count)
            {
                int index = rows.Count;
                var button = Instantiate(itemTemplate, scroll.content);
                button.onClick.AddListener(() => choose(index));
                ((RectTransform)button.transform).anchoredPosition = new Vector2(0, -(index + .5f) * step);
                rows.Add(new Option(button));
            }

            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.Button.gameObject.SetActive(i < count);
                if (i >= count) continue;
                row.Configure(resolution, i == selectedIndex);
                row.Button.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? rows[i - 1].Button : null,
                    selectOnDown = i + 1 < count ? rows[i + 1].Button : null };
            }
            scroll.StopMovement();
            scroll.content.sizeDelta = new Vector2(0f, count * step);
            scroll.content.anchoredPosition = Vector2.zero;
            focusedIndex = selectedIndex;
            Fit();
            rows[focusedIndex].Button.Select();
        }

        public void Hide()
        {
            if (Owner != null) Owner.SetExpanded(false);
            Owner = null;
            choose = null;
            gameObject.SetActive(false);
        }

        public void Fit()
        {
            if (Owner == null) return;
            var field = Owner.ControlBounds;
            panel.localScale = footer.parent.localScale;
            panel.position = field.TransformPoint(new Vector3(field.rect.xMin, field.rect.yMin - Gap));
            float room = -panel.InverseTransformPoint(footer.TransformPoint(new Vector3(0, footer.rect.yMax))).y;
            int visible = Mathf.Clamp(Mathf.FloorToInt((room - Gap - 2f * Padding) / Step), 1, Mathf.Min(count, MaxRows));
            panel.sizeDelta = new Vector2(field.rect.width, 2f * Padding + visible * Step);
            scroll.verticalScrollbar.gameObject.SetActive(count > visible);
            Reveal(focusedIndex);
        }

        private void LateUpdate()
        {
            var selection = EventSystem.current?.currentSelectedGameObject;
            if (selection == null || selection == rows[focusedIndex].Button.gameObject) return;
            for (int i = 0; i < count; i++)
            {
                if (selection != rows[i].Button.gameObject) continue;
                focusedIndex = i;
                Reveal(i);
                return;
            }
        }

        private void Reveal(int index)
        {
            float y = scroll.content.anchoredPosition.y;
            float next = Mathf.Clamp(y, (index + 1) * Step - scroll.viewport.rect.height, index * Step);
            if (Mathf.Approximately(y, next)) return;
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(0f, next);
        }
    }
}
