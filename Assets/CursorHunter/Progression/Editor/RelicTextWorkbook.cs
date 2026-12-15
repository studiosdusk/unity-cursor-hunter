using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CursorHunter.Data;
using CursorHunter.Data.Editor;
using Row = CursorHunter.Data.Editor.LocalizationWorkbook.Row;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace CursorHunter.Progression.Editor
{
    // RelicText.xlsx is authoritative; the table assets are generated build inputs.
    [InitializeOnLoad]
    public static class RelicTextWorkbook
    {
        public const string Path = "Assets/CursorHunter/Data/Authoring/RelicText.xlsx";
        private const string Folder = "Assets/CursorHunter/Progression/ResearchPrototype/Localization";
        private const string TableName = "Relic";
        private static bool pending;

        static RelicTextWorkbook()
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
            catch (Exception e) { Debug.LogError("유물 텍스트 엑셀 적용 실패: " + e.Message); }
        }
        [MenuItem("Tools/Cursor Hunter/Relic Text/Open Excel")]
        private static void Open() => EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath(Path));
        [MenuItem("Tools/Cursor Hunter/Relic Text/Apply Excel")]
        public static void Apply()
        {
            var rows = ReadRows(Path);
            var keys = new HashSet<string>(rows.Select(x => x.Key), StringComparer.Ordinal);
            string[] definitionGuids = AssetDatabase.FindAssets("t:RelicDefinition");
            if (definitionGuids.Length != RelicDefinitionResources.ExpectedCount)
                throw new InvalidDataException("유물 SO가 20개 있어야 합니다.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in definitionGuids)
            {
                var definition = AssetDatabase.LoadAssetAtPath<RelicDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                string key = definition != null ? definition.presentation?.textKey : null;
                if (definition == null || string.IsNullOrWhiteSpace(definition.stableId) ||
                    !ids.Add(definition.stableId) || string.IsNullOrWhiteSpace(key) ||
                    !keys.Contains(key + ".title") || !keys.Contains(key + ".description"))
                    throw new InvalidDataException($"유물 SO '{definition?.name}'의 ID 또는 제목/설명 키가 엑셀에 없습니다: {key}");
            }
            LocalizationWorkbook.WriteTables(TableName, Folder, rows);
        }

        public static Row[] ReadRows(string path) =>
            LocalizationWorkbook.ReadRows(path, "유물 표시 정보");
    }

    internal sealed class RelicTextPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Contains(RelicTextWorkbook.Path) || moved.Contains(RelicTextWorkbook.Path) ||
                deleted.Contains(RelicTextWorkbook.Path) || movedFrom.Contains(RelicTextWorkbook.Path)) RelicTextWorkbook.Queue();
        }
    }
    internal sealed class RelicTextBuildCheck : BuildPlayerProcessor
    {
        public override int callbackOrder => -1000;
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            try { RelicTextWorkbook.Apply(); }
            catch (Exception e) { throw new BuildFailedException("유물 텍스트 엑셀을 적용할 수 없습니다: " + e.Message); }
        }
    }
}
