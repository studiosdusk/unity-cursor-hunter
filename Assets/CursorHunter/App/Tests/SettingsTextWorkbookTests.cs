using System.IO;
using System.Linq;
using CursorHunter.App.Editor;
using CursorHunter.Data;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace CursorHunter.App.Tests
{
    public sealed class SettingsTextWorkbookTests
    {
        [Test]
        public void ReleasedSettingsMatchWorkbookAndFitAtNormalAndHoverScale()
        {
            var rows = SettingsTextWorkbook.ReadValidated(SettingsTextWorkbook.Path);
            var collection = LocalizationEditorSettings.GetStringTableCollection(SettingsPanelController.TableName);
            foreach (var code in GameLanguages.ReadSupported())
            {
                var table = collection.GetTable(new LocaleIdentifier(code)) as StringTable;
                Assert.That(table, Is.Not.Null, code);
                foreach (var row in rows)
                    Assert.That(table.GetEntry(row.Key)?.Value, Is.EqualTo(row.Values[code]), code + " " + row.Key);
            }
            var issues = SettingsLocalizationValidator.Inspect(rows);
            Assert.That(issues, Is.Empty, string.Join("\n", issues));
            var music = rows.Single(row => row.Key == "settings.music");
            music.Values["en"] = "Music Volume";
            Assert.That(SettingsLocalizationValidator.Inspect(rows, true).Any(i => i.Contains("[en] settings.music")), Is.True);
            Assert.That(music.Values["en"], Is.EqualTo("Music Volume"));
            music.Values["en"] = "Background Music Volume";
            Assert.That(SettingsLocalizationValidator.Inspect(rows).Any(i => i.Contains("[en] settings.music")), Is.True);
        }

        [Test]
        public void IncompleteColumnsStayInDraftAndMalformedEditsFailBeforeWriting()
        {
            string copy = Path.GetTempFileName();
            try
            {
                File.Copy(SettingsTextWorkbook.Path, copy, true);
                ResearchTextWorkbookTests.Rewrite(copy, "AA1", "nl");
                ResearchTextWorkbookTests.Rewrite(copy, "AA2", "Instellingen");
                var rows = SettingsTextWorkbook.ReadValidated(copy);
                Assert.That(rows.Single(r => r.Key == "settings.title").Values["nl"], Is.EqualTo("Instellingen"));
                var published = GameLanguages.ReadSupported();
                Assert.That(GameLanguages.Resolve("EN_us", published), Is.EqualTo("en"));
                Assert.That(GameLanguages.Resolve("ja-JP", published), Is.EqualTo("ja"));
                Assert.That(GameLanguages.Resolve("nl", published), Is.EqualTo("ko"));
                foreach (var (cell, value) in new[] { ("A3", "settings.title"), ("C2", ""), ("D2", ""), ("C23", "Keep"),
                             ("C23", "Keep {1}"), ("C23", "{0}{0}"), ("D1", "EN"), ("C4", "Music\nVolume") })
                {
                    File.Copy(SettingsTextWorkbook.Path, copy, true);
                    ResearchTextWorkbookTests.Rewrite(copy, cell, value);
                    Assert.Throws<InvalidDataException>(() => SettingsTextWorkbook.ReadValidated(copy), cell + " " + value);
                }
            }
            finally { File.Delete(copy); }
        }
    }
}
