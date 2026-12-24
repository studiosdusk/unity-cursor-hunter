using System;
using System.IO;
using System.Linq;
using CursorHunter.Data;
using CursorHunter.Progression.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace CursorHunter.App.Tests
{
    public sealed class TutorialContentTests
    {
        [Test]
        public void DefinitionsUseMenuIconsAndLocalizedWorkbookKeys()
        {
            const string iconFolder = "Assets/DownLoadAssets/IconPack/2D Minimal-IconPack/Icons/128/";
            var expected = new[]
            {
                ("battle", "전투", "Battle", "UI_ETC_Target_02_Blue.png"),
                ("relic", "유물", "Relics", "Item_Dice_01_Gold.png"),
                ("research", "연구", "Research", "Item_Book_03_Blue.png"),
                ("trait", "특성", "Traits", "Item_Book_01_Purple.png"),
                ("pet", "펫", "Pets", null),
                ("stage", "월드", "World", "UI_Play_Map_01.png")
            };
            var definitions = Resources.LoadAll<TutorialContentDefinition>(TutorialContentDefinition.ResourceFolder);
            Assert.That(definitions.Length, Is.EqualTo(expected.Length));
            var rows = TutorialTextWorkbook.ReadValidated(TutorialTextWorkbook.Path).ToDictionary(row => row.Key);
            Assert.That(rows.Count, Is.EqualTo(expected.Length * 2));
            TutorialTextWorkbook.Apply();
            var collection = LocalizationEditorSettings.GetStringTableCollection(TutorialContentDefinition.TextTable);
            Assert.That(collection, Is.Not.Null);
            var ko = (StringTable)collection.GetTable(new LocaleIdentifier("ko"));
            var en = (StringTable)collection.GetTable(new LocaleIdentifier("en"));
            foreach (var (id, korean, english, iconName) in expected)
            {
                var definition = definitions.Single(item => item.name == "tutorial." + id);
                Assert.That(definition.TryValidate(out string error), Is.True, error);
                if (id == "pet")
                    Assert.That(definition.icon, Is.SameAs(PetDefinition.Find("pet.bunny").portrait));
                else
                    Assert.That(AssetDatabase.GetAssetPath(definition.icon), Is.EqualTo(iconFolder + iconName));
                foreach (var locale in rows[definition.titleKey].Values.Keys)
                {
                    string[] lines = rows[definition.descriptionKey].Values[locale].Split('\n');
                    Assert.That(lines.Length, Is.InRange(2, 3), id + " " + locale);
                    Assert.That(lines.Any(string.IsNullOrWhiteSpace), Is.False, id + " " + locale);
                    var table = (StringTable)collection.GetTable(new LocaleIdentifier(locale));
                    foreach (var key in new[] { definition.titleKey, definition.descriptionKey })
                    {
                        Assert.That(rows[key].Values[locale], Is.Not.Empty, key + " " + locale);
                        Assert.That(table.GetEntry(key).Value, Is.EqualTo(rows[key].Values[locale]), key + " " + locale);
                    }
                }
                Assert.That(definition.titleKey, Is.EqualTo("tutorial." + id + ".title"));
                Assert.That(definition.descriptionKey, Is.EqualTo("tutorial." + id + ".description"));
                Assert.That(rows[definition.titleKey].Values["ko"], Is.EqualTo(korean));
                Assert.That(rows[definition.titleKey].Values["en"], Is.EqualTo(english));
                Assert.That(ko.GetEntry(definition.titleKey).Value, Is.EqualTo(korean));
                Assert.That(en.GetEntry(definition.titleKey).Value, Is.EqualTo(english));
                Assert.That(ko.GetEntry(definition.descriptionKey), Is.Not.Null);
                Assert.That(en.GetEntry(definition.descriptionKey), Is.Not.Null);
                Assert.That(rows[definition.descriptionKey].Values["ko"], Is.Not.Empty);
                Assert.That(rows[definition.descriptionKey].Values["en"], Is.Not.Empty);
                Assert.That(ko.GetEntry(definition.descriptionKey).Value, Is.EqualTo(rows[definition.descriptionKey].Values["ko"]));
                Assert.That(en.GetEntry(definition.descriptionKey).Value, Is.EqualTo(rows[definition.descriptionKey].Values["en"]));
            }
        }

        [Test]
        public void DescriptionsCanBeFilledButMissingTitlesAreRejected()
        {
            string temp = Path.GetTempFileName();
            try
            {
                File.Copy(TutorialTextWorkbook.Path, temp, true);
                ResearchTextWorkbookTests.Rewrite(temp, "B3", "전투 설명");
                var rows = TutorialTextWorkbook.ReadValidated(temp);
                Assert.That(rows.Single(row => row.Key == "tutorial.battle.description").Values["ko"], Is.EqualTo("전투 설명"));
                ResearchTextWorkbookTests.Rewrite(temp, "B2", "");
                Assert.Throws<InvalidDataException>(() => TutorialTextWorkbook.ReadValidated(temp));
            }
            finally { File.Delete(temp); }
        }
    }
}
