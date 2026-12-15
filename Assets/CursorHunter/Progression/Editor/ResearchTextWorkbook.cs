using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CursorHunter.Data;
using CursorHunter.Data.Editor;
using Row = CursorHunter.Data.Editor.LocalizationWorkbook.Row;
using CursorHunter.Progression.ResearchPrototype;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace CursorHunter.Progression.Editor
{
    // Tables are build inputs generated from the workbook.
    [InitializeOnLoad]
    public static class ResearchTextWorkbook
    {
        public const string Path = "Assets/CursorHunter/Data/Authoring/ResearchText.xlsx";
        private const string Folder = "Assets/CursorHunter/Progression/ResearchPrototype/Localization";
        private const string TableName = "Research";
        private static bool pending;

        static ResearchTextWorkbook()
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
            catch (Exception e) { Debug.LogError("연구 텍스트 엑셀 적용 실패: " + e.Message); }
        }
        [MenuItem("Tools/Cursor Hunter/Research Text/Open Excel")]
        private static void Open() => EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath(Path));
        [MenuItem("Tools/Cursor Hunter/Research Text/Apply Excel")]
        public static void Apply()
        {
            var rows = ReadRows(Path);
            var keys = new HashSet<string>(rows.Select(r => r.Key), StringComparer.Ordinal);
            foreach (var suffix in new[] { "cost", "free", "max", "unlocked" })
                if (!keys.Contains("research.tooltip." + suffix))
                    throw new InvalidDataException("연구 툴팁 키 누락 " + suffix);

            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:ResearchDefinition"))
            {
                var definition = AssetDatabase.LoadAssetAtPath<ResearchDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                string key = definition?.presentation?.textKey;
                if (string.IsNullOrWhiteSpace(key) || !used.Add(key))
                    throw new InvalidDataException("연구 키가 비었거나 중복됩니다. " + key);
                if (!keys.Contains(key + ".title") || !keys.Contains(key + ".description"))
                    throw new InvalidDataException($"ResearchText.xlsx에 연구 제목과 설명이 모두 필요합니다. {key}");
            }
            LocalizationWorkbook.WriteTables(TableName, Folder, rows);
        }

        public static Row[] ReadRows(string path) =>
            LocalizationWorkbook.ReadRows(path, "연구 표시 정보");
    }

    internal sealed class ResearchTextPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Contains(ResearchTextWorkbook.Path) || moved.Contains(ResearchTextWorkbook.Path) ||
                deleted.Contains(ResearchTextWorkbook.Path) || movedFrom.Contains(ResearchTextWorkbook.Path)) ResearchTextWorkbook.Queue();
        }
    }
    internal sealed class ResearchTextBuildCheck : BuildPlayerProcessor
    {
        public override int callbackOrder => -1000;
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            try { ResearchTextWorkbook.Apply(); }
            catch (Exception e) { throw new BuildFailedException("연구 텍스트 엑셀을 적용할 수 없습니다: " + e.Message); }
        }
    }
}
