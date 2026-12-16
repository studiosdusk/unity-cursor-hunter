using System;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Data;
using CursorHunter.Data.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CursorHunter.App.Editor
{
    /// <summary>Measure translations on a disposable prefab preview without switching the player's locale.</summary>
    public static class SettingsLocalizationValidator
    {
        [MenuItem("Tools/Cursor Hunter/Localization/Validate Settings UI")]
        public static void Validate()
        {
            var issues = Inspect(SettingsTextWorkbook.ReadValidated(SettingsTextWorkbook.Path));
            if (issues.Count == 0) Debug.Log("설정창 공개 언어의 글꼴, 줄 수, 크기와 여백을 확인했습니다.");
            else Debug.LogError(string.Join("\n", issues));
        }

        [MenuItem("Tools/Cursor Hunter/Localization/Stress Settings UI (+40%)")]
        public static void Stress()
        {
            var issues = Inspect(SettingsTextWorkbook.ReadValidated(SettingsTextWorkbook.Path), true);
            Debug.Log($"설정창 가상 길이 검사 (+40%) · 확인할 문구 {issues.Count}개\n" + string.Join("\n", issues));
        }

        public static List<string> Inspect(LocalizationWorkbook.Row[] rows, bool expand = false)
        {
            var issues = new List<string>();
            var source = rows.ToDictionary(r => r.Key, StringComparer.Ordinal);
            var root = PrefabUtility.LoadPrefabContents(SettingsPanelPrefabBuilder.PrefabPath);
            try
            {
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)root.transform).sizeDelta = new Vector2(1920, 1080);
                root.transform.Find("ConfirmationRoot").gameObject.SetActive(true);
                var dropdown = root.GetComponentInChildren<SettingsDropdown>(true);
                if (dropdown == null)
                {
                    issues.Add("SettingsPanel에 드롭다운이 없습니다. Build Settings Screen으로 프리팹을 다시 생성하세요.");
                    return issues;
                }
                dropdown.gameObject.SetActive(true);
                var panel = root.GetComponent<SettingsPanelController>();
                var labels = root.GetComponentsInChildren<TMP_Text>(true).ToDictionary(t => t.name);
                var typography = LocalizedTypography.Settings;
                var styles = labels.Values.ToDictionary(t => t, t => (t.font, t.fontSharedMaterial));
                foreach (string code in GameLanguages.ReadSupported())
                {
                    var font = typography != null && typography.GetSourceFont(code) != typography.sourceFont
                        ? LocalizedTypography.GetFont(typography.GetSourceFont(code)) : null;

                    void Check(TMP_Text text, string key, string sample = null)
                    {
                        string value = sample ?? source[key].Values[code];
                        if (key == "settings.confirm.keep") value = string.Format(value, 15);
                        if (expand && sample == null) value += new string('W', Mathf.CeilToInt(value.Length * .4f));
                        text.font = font != null ? font : styles[text].font;
                        if (font != null) LocalizedTypography.ApplyOutline(text);
                        else text.fontSharedMaterial = styles[text].fontSharedMaterial;
                        text.text = value;
                        bool body = text.name == "ConfirmationBody";
                        if (body) SettingsPanelController.FitConfirmation(text);
                        text.ForceMeshUpdate(true, true);
                        var rect = text.rectTransform;
                        var bounds = text.textBounds;
                        var reasons = new List<string>();
                        if (text.isTextTruncated || text.isTextOverflowing ||
                            bounds.size.x > rect.rect.width + 1 || bounds.size.y > rect.rect.height + 1)
                            reasons.Add("영역 초과 또는 말줄임");
                        if (text.textInfo.lineCount > (body ? 5 : 1)) reasons.Add("줄 수 초과");
                        if (text.fontSize < text.fontSizeMax * .9f - .05f) reasons.Add("10% 초과 축소");
                        foreach (char c in value.Distinct())
                            if (!char.IsWhiteSpace(c) && !text.font.HasCharacter(c, true, true))
                                reasons.Add($"누락 문자 {c}");
                        var row = text.GetComponentInParent<SettingsMenuRow>();
                        if (row != null && text == row.Label)
                        {
                            var control = row.ControlBounds;
                            float gap = control.anchoredPosition.x + control.rect.xMin -
                                (rect.anchoredPosition.x + bounds.max.x * SettingsMenuRow.SelectedScale);
                            if (gap < 8f) reasons.Add($"선택 시 조작부 여백 {gap:0.#}");
                        }
                        if (text.name == "Title" && bounds.max.x + 132f > 500f)
                            reasons.Add("제목 옆 버섯이 메뉴 폭을 벗어남");
                        if (reasons.Count > 0)
                            issues.Add($"Settings [{code}] {key} ({text.name}, {text.fontSize:0.#}) {string.Join(", ", reasons)}");
                    }

                    foreach (var (label, key) in panel.MenuLabels(code)) Check(label, key);
                    Check(labels["OptionLanguage"], "settings.language.name." + code);
                    Check(labels["OptionAspect"], "resolution.aspect", "1.99:1");
                    Check(labels["OptionCurrent"], "settings.resolution.current");
                    Check(labels["OptionRecommended"], "settings.resolution.recommended");
                    Check(labels["OptionSize"], "resolution.size", "15360 × 8640");
                    Check(labels["ConfirmationCancelButton"], "settings.display.revert");
                    var preview = SettingsPanelController.FormatDisplayPreview(
                        new GameSettingsStore.DisplaySettings(15360, 8640, true),
                        new GameSettingsStore.DisplaySettings(1920, 1080, false),
                        source["settings.fullscreen"].Values[code], source["settings.display.windowed"].Values[code],
                        source["settings.display.confirm_body"].Values[code]);
                    Check(labels["ConfirmationBody"], "settings.display.confirm_body", preview);
                    foreach (string kind in new[] { "quit.confirm", "reset.confirm", "display.confirm", "reset.failed" })
                    {
                        Check(labels["ConfirmationTitle"], $"settings.{kind}_title");
                        Check(labels["ConfirmationBody"], $"settings.{kind}_body");
                    }
                    foreach (string action in new[] { "quit", "reset", "keep", "ok", "cancel" })
                        Check(labels[action == "cancel" ? "ConfirmationCancelButton" : "ConfirmationConfirmButton"],
                            "settings.confirm." + action);
                    Check(labels["MusicValue"], "music.percent", "100%");
                    Check(labels["SoundValue"], "sound.percent", "100%");
                    Check(labels["ResolutionValue"], "resolution", "15360 × 8640");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return issues;
        }
    }
}
