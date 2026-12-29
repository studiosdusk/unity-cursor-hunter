using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using CursorHunter.Progression.Editor;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.TestTools;
using UnityEngine;

namespace CursorHunter.App.Tests
{
    public class ResearchTextWorkbookTests
    {
        static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        [Test]
        public void MonsterDescriptionsNameTheirSubjectAndMatchSpawnTiers()
        {
            var rows = ResearchTextWorkbook.ReadRows(ResearchTextWorkbook.Path).ToDictionary(row => row.Key);
            var table = LocalizationEditorSettings.GetStringTableCollection("Research").GetTable(new LocaleIdentifier("ko")) as StringTable;
            Assert.That(table, Is.Not.Null);
            string[] subjects =
            {
                "그루터기가", "여왕벌이", "독버섯이", "가면유령이", "갑옷병사가",
                "눈요정이", "벌집이", "골렘이", "봉오리가", "판도라 상자가"
            };
            void Expect(string key, string expected)
            {
                Assert.That(rows[key].Values["ko"], Is.EqualTo(expected), key);
                Assert.That(table.GetEntry(key)?.Value, Is.EqualTo(expected), key);
            }
            for (int i = 0; i < subjects.Length; i++)
            {
                string monster = $"monster.{i + 1:00}";
                if (i != 0) Expect($"research.{monster}.unlock.description", subjects[i] + " 출현합니다!");
                string spawn = subjects[i] + " 더 자주 등장합니다.";
                Expect($"research.{monster}.spawn_interval_reduction.description", spawn);
                for (int tier = 1; tier <= 3; tier++)
                    Expect($"research.template.{monster}.spawn.{tier:00}.description", spawn);
            }
        }

        [UnityTest]
        public IEnumerator WorkbookUpdatesTableAndRejectsDuplicateWithoutPartialChanges()
        {
            byte[] original = File.ReadAllBytes(ResearchTextWorkbook.Path);
            var table = LocalizationEditorSettings.GetStringTableCollection("Research").GetTable(new LocaleIdentifier("ko")) as StringTable;
            var english = LocalizationEditorSettings.GetStringTableCollection("Research").GetTable(new LocaleIdentifier("en")) as StringTable;
            const string key = "research.cursor.attack.title";
            string originalValue = table.GetEntry(key).Value;
            string originalEnglish = english.GetEntry(key)?.Value;
            var window = ScriptableObject.CreateInstance<ResearchMapEditorWindow>();
            var ensure = typeof(ResearchMapEditorWindow).GetMethod("EnsureCache", BindingFlags.Instance | BindingFlags.NonPublic);
            var nameOf = typeof(ResearchMapEditorWindow).GetMethod("NameOf", BindingFlags.Instance | BindingFlags.NonPublic);
            var definition = AssetDatabase.LoadAssetAtPath<ResearchDefinition>("Assets/CursorHunter/Progression/ResearchPrototype/cursor.attack.asset");
            try
            {
                ensure.Invoke(window, null);
                Rewrite(ResearchTextWorkbook.Path, "B2", "엑셀 변경 테스트");
                Rewrite(ResearchTextWorkbook.Path, "C2", "Attack test");
                AssetDatabase.ImportAsset(ResearchTextWorkbook.Path, ImportAssetOptions.ForceUpdate);
                double deadline = EditorApplication.timeSinceStartup + 10;
                while (table.GetEntry(key).Value != "엑셀 변경 테스트" && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(table.GetEntry(key).Value, Is.EqualTo("엑셀 변경 테스트"));
                Assert.That(english.GetEntry(key).Value, Is.EqualTo("Attack test"));
                ensure.Invoke(window, null);
                Assert.That(nameOf.Invoke(window, new object[] { definition }), Is.EqualTo("엑셀 변경 테스트"));
                Rewrite(ResearchTextWorkbook.Path, "A3", key);
                Assert.Throws<InvalidDataException>(() => ResearchTextWorkbook.Apply());
                Assert.That(table.GetEntry(key).Value, Is.EqualTo("엑셀 변경 테스트"));
            }
            finally
            {
                File.WriteAllBytes(ResearchTextWorkbook.Path, original);
                ResearchTextWorkbook.Apply();
                AssetDatabase.ImportAsset(ResearchTextWorkbook.Path, ImportAssetOptions.ForceUpdate);
                UnityEngine.Object.DestroyImmediate(window);
                Assert.That(table.GetEntry(key).Value, Is.EqualTo(originalValue));
                Assert.That(english.GetEntry(key)?.Value, Is.EqualTo(originalEnglish));
            }
        }
        internal static void Rewrite(string path, string address, string value)
        {
            using var zip = ZipFile.Open(path, ZipArchiveMode.Update);
            var entry = zip.GetEntry("xl/worksheets/sheet1.xml");
            XDocument doc;
            using (var stream = entry.Open()) doc = XDocument.Load(stream);
            var cell = doc.Descendants(Ns + "c").SingleOrDefault(x => (string)x.Attribute("r") == address);
            if (cell == null)
            {
                string number = new string(address.Where(char.IsDigit).ToArray());
                var row = doc.Descendants(Ns + "row").Single(x => (string)x.Attribute("r") == number);
                cell = new XElement(Ns + "c", new XAttribute("r", address));
                row.Add(cell);
            }
            cell.SetAttributeValue("t", "inlineStr");
            cell.ReplaceNodes(new XElement(Ns + "is", new XElement(Ns + "t", value)));
            entry.Delete();
            using var output = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
            doc.Save(output);
        }
    }
}
