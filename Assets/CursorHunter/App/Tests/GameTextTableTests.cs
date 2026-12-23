using System.Collections.Generic;
using System.IO;
using System.Linq;
using CursorHunter.Data;
using CursorHunter.Data.Editor;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace CursorHunter.App.Tests
{
    public sealed class GameTextTableTests
    {
        [Test]
        public void PublishedTablesHaveNoMissingEntriesOrDuplicateKeys()
        {
            var published = GameLanguages.ReadSupported();
            Assert.That(published, Is.EqualTo(new[]
                { "ko", "en", "ja", "zh-hans", "zh-hant", "es", "fr", "de", "pt-br", "it", "ru" }));
            var seen = new HashSet<string>();
            foreach (string feature in new[] { "Settings", "Common", "Pet", "Combat", "Info", "BossNames",
                         "ResultUI", "Research", "WorldStage", "Tutorial", "TraitCard", "Relic" })
            {
                var collection = LocalizationEditorSettings.GetStringTableCollection(feature);
                Assert.That(collection, Is.Not.Null, feature);
                foreach (var row in collection.SharedData.Entries)
                    Assert.That(seen.Add(row.Key), Is.True, row.Key);

                foreach (string code in published)
                {
                    var table = collection.GetTable(new LocaleIdentifier(code)) as StringTable;
                    Assert.That(table, Is.Not.Null, feature + " " + code);
                    Assert.That(LocaleCode.Normalize(table.LocaleIdentifier.Code), Is.EqualTo(code), feature);
                    Assert.That(LocalizationEditorSettings.GetPreloadTableFlag(table), Is.True, feature + " " + code);
                    foreach (var row in collection.SharedData.Entries)
                    {
                        var text = table.GetEntry(row.Id)?.Value;
                        Assert.That(string.IsNullOrWhiteSpace(text), Is.False, row.Key + " " + code);
                        if (code != "ko") Assert.That(text, Does.Not.Match("[가-힣]"), row.Key + " " + code);
                    }
                }
            }
            foreach (var pet in PetDefinition.Catalog)
                Assert.That(seen, Does.Contain(pet.stableId + ".name"));
        }

        [Test]
        public void MissingOrMalformedArgumentsAreRejectedBeforeWriting()
        {
            var row = new LocalizationWorkbook.Row
            {
                Key = "example.cost",
                Values = GameLanguages.ReadSupported().ToDictionary(code => code, _ => "{0} · {1:N0}")
            };
            row.Values["en"] = "{1:N0} · {0}";
            LocalizationWorkbook.ValidateTranslations(new[] { row });
            foreach (var invalid in new[] { "", "{0}", "{0} {2:N0}", "{0} {1:N0", "{0} {1:N0} {0}" })
            {
                row.Values["en"] = invalid;
                Assert.Throws<InvalidDataException>(() => LocalizationWorkbook.ValidateTranslations(new[] { row }));
            }
        }
    }
}
