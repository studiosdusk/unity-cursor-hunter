using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CursorHunter.Data;
using CursorHunter.Data.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace CursorHunter.Progression.Editor
{
    [InitializeOnLoad]
    public sealed class TutorialTextWorkbook : AssetPostprocessor
    {
        public const string Path = "Assets/CursorHunter/Data/Authoring/TutorialText.xlsx";
        private const string ContentFolder = "Assets/CursorHunter/Data/Resources/TutorialContents";
        private static bool pending;

        static TutorialTextWorkbook()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode && pending) Queue();
            };
            Queue();
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom)
                .Any(path => path == Path || path.StartsWith(ContentFolder + "/", StringComparison.Ordinal))) Queue();
        }

        private static void Queue()
        {
            pending = true;
            EditorApplication.delayCall -= WhenReady;
            EditorApplication.delayCall += WhenReady;
        }

        private static void WhenReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Queue(); return; }
            pending = false;
            try { Apply(); }
            catch (Exception e) { Debug.LogError("튜토리얼 엑셀 적용 실패: " + e.Message); }
        }

        [MenuItem("Tools/Cursor Hunter/Tutorial Text/Open Excel")]
        private static void Open() => EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath(Path));

        [MenuItem("Tools/Cursor Hunter/Tutorial Text/Apply Excel")]
        public static void Apply() => LocalizationWorkbook.WriteTables(TutorialContentDefinition.TextTable,
            "Assets/CursorHunter/Progression/ResearchPrototype/Localization", ReadValidated(Path));

        public static LocalizationWorkbook.Row[] ReadValidated(string path)
        {
            var rows = LocalizationWorkbook.ReadRows(path, "튜토리얼 표시 정보");
            var byKey = rows.ToDictionary(row => row.Key, StringComparer.Ordinal);
            var usedKeys = new HashSet<string>(StringComparer.Ordinal);
            string[] guids = AssetDatabase.FindAssets("t:TutorialContentDefinition", new[] { ContentFolder });
            if (guids.Length == 0) throw new InvalidDataException("튜토리얼 콘텐츠 SO가 없습니다.");
            foreach (string guid in guids)
            {
                var definition = AssetDatabase.LoadAssetAtPath<TutorialContentDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition == null) throw new InvalidDataException("튜토리얼 콘텐츠 SO를 읽을 수 없습니다.");
                if (!definition.TryValidate(out string error)) throw new InvalidDataException(definition.name + ": " + error);
                if (!usedKeys.Add(definition.titleKey) || !usedKeys.Add(definition.descriptionKey) ||
                    !byKey.TryGetValue(definition.titleKey, out var title) ||
                    string.IsNullOrWhiteSpace(title.Values["ko"]) || !byKey.ContainsKey(definition.descriptionKey))
                    throw new InvalidDataException(definition.name + "의 이름·설명 키 또는 한국어 이름을 확인하세요.");
            }
            return rows;
        }
    }

    internal sealed class TutorialTextBuildCheck : BuildPlayerProcessor
    {
        public override int callbackOrder => -1000;
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            try { TutorialTextWorkbook.Apply(); }
            catch (Exception e) { throw new BuildFailedException("Tutorial: " + e.Message); }
        }
    }
}
