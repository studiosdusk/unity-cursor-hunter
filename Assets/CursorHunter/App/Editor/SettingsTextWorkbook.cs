using System;
using System.IO;
using System.Linq;
using CursorHunter.Data;
using CursorHunter.Data.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace CursorHunter.App.Editor
{
    /// <summary>SettingsText.xlsx is authoritative; Unity tables are generated from it.</summary>
    [InitializeOnLoad]
    public static class SettingsTextWorkbook
    {
        public const string Path = "Assets/CursorHunter/Data/Authoring/SettingsText.xlsx";
        private const string SheetName = "설정 표시 정보";
        private const string LocalizationFolder = "Assets/CursorHunter/App/Localization";
        private const string LanguageNamePrefix = "settings.language.name.";
        private static bool pending;

        private static readonly string[] RequiredKeys =
        {
            "settings.title", "settings.back", "settings.audio", "settings.music", "settings.sound",
            "settings.display", "settings.resolution", "settings.fullscreen", "settings.language",
            "settings.resolution.choose", "settings.language.choose", "settings.language.fallback",
            "settings.quit", "settings.reset", "settings.on", "settings.off",
            "settings.quit.confirm_title", "settings.quit.confirm_body",
            "settings.reset.confirm_title", "settings.reset.confirm_body",
            "settings.display.confirm_title", "settings.display.confirm_body",
            "settings.display.mode", "settings.display.windowed", "settings.display.apply", "settings.display.revert",
            "settings.resolution.recommended", "settings.resolution.current",
            "settings.confirm.keep", "settings.confirm.reset", "settings.confirm.quit",
            "settings.confirm.cancel", "settings.confirm.ok",
            "settings.reset.failed_title", "settings.reset.failed_body",
            "settings.language.name.ko", "settings.language.name.en"
        };

        static SettingsTextWorkbook()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode && pending) Queue();
            };
            Queue();
        }

        internal static void Queue()
        {
            pending = true;
            EditorApplication.delayCall -= ImportWhenReady;
            EditorApplication.delayCall += ImportWhenReady;
        }

        private static void ImportWhenReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Queue(); return; }
            pending = false;
            try { Apply(); }
            catch (Exception e) { Debug.LogError("설정 문구 엑셀 적용 실패: " + e.Message); }
        }

        [MenuItem("Tools/Cursor Hunter/Settings Text/Open Excel")]
        private static void Open() => EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath(Path));

        [MenuItem("Tools/Cursor Hunter/Settings Text/Apply Excel")]
        public static void Apply()
        {
            var rows = ReadValidated(Path);
            LocalizationWorkbook.WriteTables(SettingsPanelController.TableName, LocalizationFolder, rows);
            var issues = SettingsLocalizationValidator.Inspect(rows);
            if (issues.Count > 0) Debug.LogWarning(string.Join("\n", issues));
        }

        public static LocalizationWorkbook.Row[] ReadValidated(string path)
        {
            var rows = LocalizationWorkbook.ReadRows(path, SheetName);
            var keys = rows.ToDictionary(row => row.Key, StringComparer.Ordinal);
            foreach (string key in RequiredKeys)
                if (!keys.ContainsKey(key)) throw new InvalidDataException("필수 설정 키 누락 " + key);

            foreach (string code in GameLanguages.ReadSupported())
            {
                if (!keys.ContainsKey(LanguageNamePrefix + code))
                    throw new InvalidDataException("언어 이름 누락 " + code);
                foreach (var row in rows)
                    if (!row.Values.TryGetValue(code, out string text) || string.IsNullOrWhiteSpace(text))
                        throw new InvalidDataException($"설정 번역 누락 [{code}] {row.Key}");
            }
            foreach (var row in rows)
            {
                if (!row.Key.StartsWith("settings.", StringComparison.Ordinal))
                    throw new InvalidDataException("설정 키는 settings.로 시작해야 합니다. " + row.Key);
                foreach (var (code, value) in row.Values)
                {
                    if (string.IsNullOrEmpty(value)) continue;
                    bool countdown = row.Key == "settings.confirm.keep";
                    string rest = value.Replace("{0}", "");
                    if (rest.Contains('{') || rest.Contains('}') || value.Length - rest.Length != (countdown ? 3 : 0))
                        throw new InvalidDataException($"잘못된 자리표시자 [{code}] {row.Key}");
                    if (!row.Key.EndsWith("_body", StringComparison.Ordinal) && value.Contains('\n'))
                        throw new InvalidDataException($"한 줄 문구에 줄바꿈이 있습니다. [{code}] {row.Key}");
                }
            }
            return rows;
        }
    }

    internal sealed class SettingsTextPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(moved).Concat(deleted).Concat(movedFrom).Any(path =>
                path == SettingsTextWorkbook.Path || path == "Assets/CursorHunter/Data/Resources/GameData/SupportedLanguages.json"))
                SettingsTextWorkbook.Queue();
        }
    }

    internal sealed class SettingsTextBuildCheck : BuildPlayerProcessor
    {
        public override int callbackOrder => -1000;
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            try { SettingsTextWorkbook.Apply(); }
            catch (Exception e) { throw new BuildFailedException("설정 문구 엑셀을 적용할 수 없습니다: " + e.Message); }
        }
    }
}
