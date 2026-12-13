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
    // TraitCardText.xlsx is authoritative; the table assets are generated build inputs.
    [InitializeOnLoad]
    public static class TraitCardTextWorkbook
    {
        public const string Path = "Assets/CursorHunter/Data/Authoring/TraitCardText.xlsx";
        private const string Folder = "Assets/CursorHunter/Progression/ResearchPrototype/Localization";
        private const string TableName = "TraitCard";
        private static bool pending;

        static TraitCardTextWorkbook()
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
            catch (Exception e) { Debug.LogError("특성 카드 텍스트 엑셀 적용 실패: " + e.Message); }
        }
        [MenuItem("Tools/Cursor Hunter/Trait Card Text/Open Excel")]
        private static void Open() => EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath(Path));
        [MenuItem("Tools/Cursor Hunter/Trait Card Text/Apply Excel")]
        public static void Apply()
        {
            var rows = ReadRows(Path);
            var keys = new HashSet<string>(rows.Select(x => x.Key), StringComparer.Ordinal);
            string[] definitionGuids = AssetDatabase.FindAssets("t:TraitCardDefinition");
            if (definitionGuids.Length == 0)
                throw new InvalidDataException("특성 카드 SO가 없습니다.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var orders = new HashSet<int>();
            foreach (string guid in definitionGuids)
            {
                var definition = AssetDatabase.LoadAssetAtPath<TraitCardDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition == null) throw new InvalidDataException("특성 카드 SO를 읽을 수 없습니다.");
                if (!definition.TryValidate(out string error))
                    throw new InvalidDataException($"특성 카드 SO '{definition.name}'이 올바르지 않습니다: {error}");
                string key = definition.presentation.textKey;
                if (!ids.Add(definition.stableId) || !orders.Add(definition.presentation.displayOrder) ||
                    !keys.Contains(key + ".title") || !keys.Contains(key + ".description"))
                    throw new InvalidDataException($"특성 카드 SO '{definition.name}'의 ID, 순서 또는 제목/설명 키를 확인하세요: {key}");
                Row description = rows.Single(x => x.Key == key + ".description");
                foreach (var value in description.Values)
                {
                    if (!string.IsNullOrWhiteSpace(value.Value) &&
                        !TraitCardTextFormatter.TryValidateTemplate(value.Value, definition.gameplay.effectKind, out error))
                        throw new InvalidDataException($"{key}.description ({value.Key}): {error}");
                }
            }
            LocalizationWorkbook.WriteTables(TableName, Folder, rows);
        }

        public static Row[] ReadRows(string path) =>
            LocalizationWorkbook.ReadRows(path, "특성 카드 표시 정보");
    }

    internal sealed class TraitCardTextPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Contains(TraitCardTextWorkbook.Path) || moved.Contains(TraitCardTextWorkbook.Path) ||
                deleted.Contains(TraitCardTextWorkbook.Path) || movedFrom.Contains(TraitCardTextWorkbook.Path)) TraitCardTextWorkbook.Queue();
        }
    }
    internal sealed class TraitCardTextBuildCheck : BuildPlayerProcessor
    {
        public override int callbackOrder => -1000;
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            try { TraitCardTextWorkbook.Apply(); }
            catch (Exception e) { throw new BuildFailedException("특성 카드 텍스트 엑셀을 적용할 수 없습니다: " + e.Message); }
        }
    }
}
