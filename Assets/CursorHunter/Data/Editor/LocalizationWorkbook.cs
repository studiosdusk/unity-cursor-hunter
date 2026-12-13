using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Metadata;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace CursorHunter.Data.Editor
{
    /// <summary>Read an entire feature sheet before updating its Unity String Table collection.</summary>
    public static class LocalizationWorkbook
    {
        private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        public sealed class Row
        {
            public string Key;
            public Dictionary<string, string> Values;
        }

        public static void WriteTables(string tableName, string folder, Row[] rows)
        {
            var keys = new HashSet<string>(rows.Select(x => x.Key), StringComparer.Ordinal);
            Directory.CreateDirectory(folder);
            if (LocalizationEditorSettings.ActiveLocalizationSettings == null)
            {
                var settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(settings, folder + "/LocalizationSettings.asset");
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
                LocalizationSettings.StartupLocaleSelectors.Clear();
                LocalizationSettings.StartupLocaleSelectors.Add(new SpecificLocaleSelector { LocaleId = new LocaleIdentifier("ko") });
                EditorUtility.SetDirty(settings);
            }
            // A blank column reserves a translation slot without publishing an empty table.
            var codes = rows[0].Values.Keys
                .Where(code => rows.Any(row => !string.IsNullOrEmpty(row.Values[code])))
                .OrderBy(code => code, StringComparer.Ordinal);
            Locale ko = EnsureLocale(folder, "ko", null);
            if (LocalizationSettings.ProjectLocale == null) LocalizationSettings.ProjectLocale = ko;
            var locales = new List<Locale> { ko };
            foreach (string code in codes.Where(x => x != "ko"))
                locales.Add(EnsureLocale(folder, code, ko));
            var collection = LocalizationEditorSettings.GetStringTableCollection(tableName) ??
                LocalizationEditorSettings.CreateStringTableCollection(tableName, folder, locales);
            foreach (Locale locale in locales)
            {
                var table = collection.GetTable(locale.Identifier) as StringTable ??
                    (StringTable)collection.AddNewTable(locale.Identifier);
                foreach (var row in rows)
                {
                    string value = row.Values[LocaleCode.Normalize(locale.Identifier.Code)];
                    var entry = table.GetEntry(row.Key);
                    if (string.IsNullOrEmpty(value))
                    {
                        if (entry != null) table.RemoveEntry(entry.KeyId);
                    }
                    else if (entry == null) table.AddEntry(row.Key, value);
                    else if (entry.Value != value) entry.Value = value;
                }
                EditorUtility.SetDirty(table);
                LocalizationEditorSettings.SetPreloadTableFlag(table, true);
            }
            // A removed language column must not leave old translations in generated tables.
            var importedLocales = new HashSet<string>(locales.Select(x => x.Identifier.Code), StringComparer.OrdinalIgnoreCase);
            foreach (var table in collection.StringTables)
            {
                if (table == null || importedLocales.Contains(table.LocaleIdentifier.Code)) continue;
                foreach (var entry in collection.SharedData.Entries.ToArray()) table.RemoveEntry(entry.Id);
                EditorUtility.SetDirty(table);
            }
            foreach (var old in collection.SharedData.Entries.ToArray())
                if (!keys.Contains(old.Key))
                {
                    Debug.LogWarning($"[{tableName}] 원본에서 삭제된 키를 제거합니다. {old.Key}");
                    collection.RemoveEntry(old.Key);
                }
            EditorUtility.SetDirty(collection.SharedData);
            EditorUtility.SetDirty(collection);
            AssetDatabase.SaveAssets();
        }
        private static Locale EnsureLocale(string folder, string code, Locale fallback)
        {
            var locale = LocalizationEditorSettings.GetLocale(new LocaleIdentifier(code));
            if (locale != null) return locale;
            locale = Locale.CreateLocale(code);
            AssetDatabase.CreateAsset(locale, folder + "/Locale-" + code + ".asset");
            if (fallback != null) locale.Metadata.AddMetadata(new FallbackLocale(fallback));
            EditorUtility.SetDirty(locale);
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }

        public static Row[] ReadRows(string path, string sheetName)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);
            var book = Xml(zip, "xl/workbook.xml");
            var sheet = book.Descendants(Ns + "sheet").SingleOrDefault(x => (string)x.Attribute("name") == sheetName);
            if (sheet == null) throw new InvalidDataException("'" + sheetName + "' 시트가 없습니다.");
            XNamespace rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            string id = (string)sheet.Attribute(rel + "id");
            var link = Xml(zip, "xl/_rels/workbook.xml.rels").Root.Elements().SingleOrDefault(x => (string)x.Attribute("Id") == id);
            string target = (string)link?.Attribute("Target");
            if (string.IsNullOrEmpty(target) || (string)link.Attribute("TargetMode") == "External") throw new InvalidDataException("시트 경로가 올바르지 않습니다.");
            string sheetPath = new Uri(new Uri("https://xlsx.local/xl/workbook.xml"), target).AbsolutePath.TrimStart('/');
            if (!sheetPath.StartsWith("xl/", StringComparison.Ordinal)) throw new InvalidDataException("시트 경로가 올바르지 않습니다.");
            string[] shared = zip.GetEntry("xl/sharedStrings.xml") == null ? Array.Empty<string>() :
                Xml(zip, "xl/sharedStrings.xml").Descendants(Ns + "si").Select(Text).ToArray();
            var rows = new List<Row>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, string> columns = null;
            foreach (var row in Xml(zip, sheetPath).Descendants(Ns + "row"))
            {
                var cells = row.Elements(Ns + "c").ToDictionary(x => new string(((string)x.Attribute("r") ?? "").TakeWhile(char.IsLetter).ToArray()));
                string Value(string column)
                {
                    if (!cells.TryGetValue(column, out var cell)) return "";
                    if (cell.Element(Ns + "f") != null || (string)cell.Attribute("t") == "e") throw new InvalidDataException("수식이나 오류 대신 텍스트를 입력하세요.");
                    string value = (string)cell.Attribute("t") == "inlineStr" ? Text(cell) : (string)cell.Element(Ns + "v") ?? "";
                    if ((string)cell.Attribute("t") == "s")
                    {
                        if (!int.TryParse(value, out int i) || i < 0 || i >= shared.Length) throw new InvalidDataException("엑셀 문자열 참조가 잘못되었습니다.");
                        value = shared[i];
                    }
                    return value.Trim();
                }
                if (columns == null)
                {
                    if (Value("A") != "키") continue;
                    columns = new Dictionary<string, string>();
                    var codes = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string col in cells.Keys.Where(x => x != "A"))
                    {
                        string code = Value(col);
                        if (code == "") continue;
                        if (!LocaleCode.TryNormalize(code, out code) || !codes.Add(code))
                            throw new InvalidDataException("언어 코드를 확인하세요. 예: ko, en, ja");
                        columns.Add(col, code);
                    }
                    if (!codes.Contains("ko") || !codes.Contains("en")) throw new InvalidDataException("ko와 en 열이 필요합니다.");
                    continue;
                }
                if (cells.Keys.All(x => Value(x) == "")) continue;
                string key = Value("A");
                if (string.IsNullOrWhiteSpace(key) || !keys.Add(key)) throw new InvalidDataException("키가 비어 있거나 중복됩니다: " + key);
                foreach (string col in cells.Keys)
                    if (col != "A" && !columns.ContainsKey(col) && Value(col) != "")
                        throw new InvalidDataException(col + "열에 언어 코드가 없습니다.");
                var values = columns.ToDictionary(x => x.Value, x => Value(x.Key), StringComparer.Ordinal);
                foreach (string required in new[] { "ko", "en" })
                    if (string.IsNullOrWhiteSpace(values[required]))
                        throw new InvalidDataException($"필수 번역 누락 [{required}] {key}");
                rows.Add(new Row { Key = key, Values = values });
            }
            if (columns == null || rows.Count == 0)
                throw new InvalidDataException("키 / ko / en 열과 문구 행이 필요합니다.");
            return rows.ToArray();
        }
        private static string Text(XElement x) => string.Concat(x.Descendants(Ns + "t").Select(t => t.Value));
        private static XDocument Xml(ZipArchive zip, string path)
        {
            var entry = zip.GetEntry(path);
            if (entry == null || entry.Length > 4 * 1024 * 1024) throw new InvalidDataException("엑셀 구성 파일을 읽을 수 없습니다: " + path);
            using var stream = entry.Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4 * 1024 * 1024 });
            return XDocument.Load(reader);
        }
    }
}
