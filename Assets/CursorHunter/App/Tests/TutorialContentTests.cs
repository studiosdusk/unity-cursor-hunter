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
            Assert.That(rows["tutorial.relic.description"].Values["ko"],
                Is.EqualTo("유물을 들고 있는 몬스터를 처치하면 해당 유물을 획득합니다.\n\n유물을 모아 강해지세요!"));
            Assert.That(rows["tutorial.trait.description"].Values["ko"],
                Is.EqualTo("레벨업하면 특성 포인트를 얻습니다.\n포인트로 카드를 개봉하여 3장 중 한장을 선택하세요.\n각 카드별로 리롤 가능합니다.\n황금,다이아 카드를 뽑아 강력해지세요!"));
            Assert.That(rows["tutorial.pet.description"].Values["ko"],
                Is.EqualTo("젬스톤으로 펫을 영입할 수 있습니다.\n함께 싸울 펫을 영입하여\n동료를 만들어보세요."));
            Assert.That(rows["tutorial.stage.description"].Values["ko"],
                Is.EqualTo("보스를 처치하면 보스 포인트를 얻습니다.\n포인트로 다음 월드를 개방할 수 있습니다.\n월드별로 효과가 적용됩니다."));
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
                    if (id == "trait" || id == "pet" || id == "stage")
                        Assert.That(lines.Length, Is.EqualTo(id == "trait" ? 4 : 3), id + " " + locale);
                    else Assert.That(lines.Length, Is.InRange(2, 3), id + " " + locale);
                    if (id == "relic")
                    {
                        Assert.That(lines.Length, Is.EqualTo(3), locale);
                        Assert.That(lines[1], Is.Empty, locale);
                        Assert.That(lines.Count(string.IsNullOrWhiteSpace), Is.EqualTo(1), locale);
                    }
                    else Assert.That(lines.Any(string.IsNullOrWhiteSpace), Is.False, id + " " + locale);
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
