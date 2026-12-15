using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CursorHunter.Data;
using CursorHunter.Data.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace CursorHunter.App.Editor
{
    [InitializeOnLoad]
    public sealed class GameTextWorkbooks : AssetPostprocessor
    {
        private const string Input = "Assets/CursorHunter/Data/Authoring/";
        private const string Output = "Assets/CursorHunter/App/Localization";
        private static readonly (string table, string sheet)[] Sources =
        {
            ("Common", "공통 표시 정보"), ("Pet", "펫 표시 정보"),
            ("Combat", "전투 표시 정보"), ("Info", "정보 표시 항목")
        };
        private static bool pending;
        static GameTextWorkbooks()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode && pending) Queue();
            };
            Queue();
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported.Concat(deleted).Concat(moved).Concat(movedFrom))
            {
                if (path != "Assets/CursorHunter/Data/Resources/GameData/SupportedLanguages.json" &&
                    (!path.StartsWith(Input, StringComparison.Ordinal) ||
                     !Sources.Any(source => path == Input + source.table + "Text.xlsx"))) continue;
                Queue();
                break;
            }
        }

        private static void Queue()
        {
            pending = true;
            EditorApplication.delayCall -= Import;
            EditorApplication.delayCall += Import;
        }
        private static void Import()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Queue(); return; }
            pending = false;
            try { Apply(); }
            catch (Exception ex) { Debug.LogError("게임 문구 적용 실패: " + ex.Message); }
        }

        [MenuItem("Tools/Cursor Hunter/Localization/Apply Common, Pet, Combat and Info")]
        public static void Apply()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var tables = new Dictionary<string, LocalizationWorkbook.Row[]>();
            foreach (var (table, sheet) in Sources)
            {
                string path = Input + table + "Text.xlsx";
                try
                {
                    var rows = LocalizationWorkbook.ReadRows(path, sheet);
                    LocalizationWorkbook.ValidateTranslations(rows);
                    foreach (var row in rows)
                        if (!keys.Add(row.Key)) throw new InvalidDataException("중복 키 " + row.Key);
                    tables.Add(table, rows);
                }
                catch (Exception ex) { throw new InvalidDataException(path + " · " + ex.Message, ex); }
            }

            foreach (var pet in PetDefinition.Catalog)
                if (!keys.Contains(pet.stableId + ".name"))
                    throw new InvalidDataException("펫 이름 누락 " + pet.stableId);
            foreach (var (table, rows) in tables)
                LocalizationWorkbook.WriteTables(table, Output, rows);
        }
    }

    internal sealed class GameTextBuildCheck : BuildPlayerProcessor
    {
        public override int callbackOrder => -1000;
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            try
            {
                GameTextWorkbooks.Apply();
                BossNameWorkbook.ValidateForBuild();
            }
            catch (Exception ex) { throw new BuildFailedException(ex.Message); }
        }
    }
}
