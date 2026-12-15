using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CursorHunter.Data.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace CursorHunter.App.Editor
{
    // ResultUIText.xlsx is authoritative; the table assets are generated build inputs.
    [InitializeOnLoad]
    public static class ResultUiTextWorkbook
    {
        public const string Path = "Assets/CursorHunter/Data/Authoring/ResultUIText.xlsx";
        private const string Folder = "Assets/CursorHunter/App/Localization";
        private const string TableName = "ResultUI";
        private static readonly string[] RequiredKeys =
        {
            "ui.result.retired", "ui.result.boss.clear", "ui.result.boss.failed", "ui.result.timeout", "ui.result.hunt.over",
            "ui.result.boss.retired.title", "ui.result.boss.clear.title", "ui.result.boss.failed.title", "ui.result.retired.title", "ui.result.title",
            "ui.result.boss.retired.subtitle", "ui.result.boss.failed.subtitle", "ui.result.test.no.reward",
            "ui.result.action.upgrade", "ui.result.action.lobby", "ui.result.action.boss.next", "ui.result.action.boss.field", "ui.result.action.boss.retry", "ui.result.action.retry",
            "ui.result.rewards.heading", "ui.result.experience",
            "ui.result.gem.garnet", "ui.result.gem.topaz", "ui.result.gem.amethyst", "ui.result.gem.sapphire", "ui.result.gem.diamond", "ui.result.gem.dragon",
            "ui.result.hint", "ui.result.empty.gems", "ui.result.confirm", "ui.result.action.retry.failed",
            "ui.result.relic.discovery", "ui.result.boss.point",
            "ui.result.action.dragon", "ui.egg.hatch", "ui.egg.dragon", "ui.egg.equipped", "ui.egg.retry"
        };
        private static readonly HashSet<string> FormattedKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "ui.result.boss.retired.title", "ui.result.boss.clear.title", "ui.result.boss.failed.title"
        };
        private static bool pending;
        static ResultUiTextWorkbook()
        {
            EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.EnteredEditMode && pending) Queue(); };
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
            catch (Exception e) { Debug.LogError("결과창 텍스트 엑셀 적용 실패: " + e.Message); }
        }
        [MenuItem("Tools/Cursor Hunter/Result UI Text/Open Excel")]
        private static void Open() => EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath(Path));
        [MenuItem("Tools/Cursor Hunter/Result UI Text/Apply Excel")]
        public static void Apply()
        {
            var rows = ReadRows(Path);
            var keys = new HashSet<string>(rows.Select(x => x.Key), StringComparer.Ordinal);
            var missing = RequiredKeys.Where(key => !keys.Contains(key)).ToArray();
            if (missing.Length != 0)
                throw new InvalidDataException("필수 결과창 키가 없습니다: " + string.Join(", ", missing));
            foreach (var row in rows)
            {
                if (!FormattedKeys.Contains(row.Key)) continue;
                foreach (var translation in row.Values.Where(x => !string.IsNullOrEmpty(x.Value)))
                {
                    try
                    {
                        string rendered = string.Format(CultureInfo.InvariantCulture, translation.Value, "RESULT_STAGE");
                        if (!rendered.Contains("RESULT_STAGE")) throw new FormatException();
                    }
                    catch (FormatException)
                    {
                        throw new InvalidDataException($"{row.Key}의 {translation.Key} 문구에는 보스 단계 {{0}}이 필요합니다.");
                    }
                }
            }
            LocalizationWorkbook.WriteTables(TableName, Folder, rows);
        }

        public static LocalizationWorkbook.Row[] ReadRows(string path) =>
            LocalizationWorkbook.ReadRows(path, "결과창 표시 정보");
    }

    internal sealed class ResultUiTextPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Contains(ResultUiTextWorkbook.Path) || moved.Contains(ResultUiTextWorkbook.Path) ||
                deleted.Contains(ResultUiTextWorkbook.Path) || movedFrom.Contains(ResultUiTextWorkbook.Path)) ResultUiTextWorkbook.Queue();
        }
    }
    internal sealed class ResultUiTextBuildCheck : BuildPlayerProcessor
    {
        public override int callbackOrder => -1000;
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            try { ResultUiTextWorkbook.Apply(); }
            catch (Exception e) { throw new BuildFailedException("결과창 텍스트 엑셀을 적용할 수 없습니다: " + e.Message); }
        }
    }
}
