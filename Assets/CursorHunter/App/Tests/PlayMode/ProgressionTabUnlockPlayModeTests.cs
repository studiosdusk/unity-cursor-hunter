using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class ProgressionTabUnlockPlayModeTests : ResearchStartFixture
    {
        private const string Main = "Assets/CursorHunter/App/Scenes/Main.unity";
        private const string Key = "cursor_hunter.progression.v1";
        private readonly Dictionary<string, string> backups = new Dictionary<string, string>();
        private Scene scene;
        private ProgressionTopMenu menu;
        private TraitScreenController state;
        private Transform popup;
        private Button Tab(string name) => menu.transform.Find("TopMenu/Menus/Button_MainMenu/Button_" + name).GetComponent<Button>();

        [SetUp]
        public void Isolate()
        {
            foreach (string key in new[] { Key, Key + ".before-v6" })
            {
                backups[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
                PlayerPrefs.DeleteKey(key);
            }
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            foreach (var backup in backups)
                if (backup.Value == null) PlayerPrefs.DeleteKey(backup.Key);
                else PlayerPrefs.SetString(backup.Key, backup.Value);
            PlayerPrefs.Save();
        }

        private IEnumerator Load()
        {
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            yield return SceneManager.LoadSceneAsync(Main, LoadSceneMode.Additive);
            scene = SceneManager.GetSceneByPath(Main);
            yield return null;
            var roots = scene.GetRootGameObjects();
            menu = roots.Single(root => root.name == "UICanvas").GetComponent<ProgressionTopMenu>();
            popup = menu.transform.Find("Popup_Tutorial");
            state = roots.SelectMany(root => root.GetComponentsInChildren<TraitScreenController>(true)).Single();
        }

        private void Visible(params string[] tabs)
        {
            Assert.That(Tab("Research").gameObject.activeInHierarchy, Is.True);
            foreach (string name in new[] { "Artifact", "TraitCard", "Pets", "World" })
                Assert.That(Tab(name).gameObject.activeInHierarchy, Is.EqualTo(tabs.Contains(name)), name);
            Assert.That(popup.gameObject.activeSelf, Is.False, "Unlocks alone must not open a popup.");
        }

        private void FirstVisit(string tab, string content)
        {
            var close = popup.Find("Button_OK").GetComponent<Button>();
            var icon = popup.Find("Popup/TopFrame02/Icon_PopupTitle").GetComponent<Image>();
            var expected = Resources.Load<TutorialContentDefinition>("TutorialContents/tutorial." + content);
            Tab(tab).onClick.Invoke();
            Assert.That(popup.gameObject.activeInHierarchy, Is.True, tab);
            Assert.That(icon.sprite, Is.SameAs(expected.icon));
            close.onClick.Invoke();
            menu.ShowResearch();
            Tab(tab).onClick.Invoke();
            Assert.That(popup.gameObject.activeSelf, Is.False, tab);
            menu.transform.Find("TopMenu/Menus/Contents_Info").GetComponent<Button>().onClick.Invoke();
            Assert.That(popup.gameObject.activeInHierarchy, Is.True);
            Assert.That(icon.sprite, Is.SameAs(expected.icon));
            close.onClick.Invoke();
            menu.ShowResearch();
        }

        [UnityTest]
        public IEnumerator UnlockOnSettlementGuideOnFirstVisitAndRememberAfterSpending()
        {
            yield return Load();
            Visible();
            menu.ShowTalents();
            menu.ShowPets();
            menu.ShowRelics();
            menu.ShowFields();
            Assert.That(menu.transform.Find("ResearchPrototype_Canvas").gameObject.activeInHierarchy, Is.True);
            Assert.That(state.GrantResourceRewards(new[] {
                new ResourceRewardSnapshot("gem.garnet", 149), new ResourceRewardSnapshot("gem.topaz", 200) }), Is.True);
            yield return null;
            Visible();
            Assert.That(state.GrantResourceRewards(new[] { new ResourceRewardSnapshot("gem.garnet", 1) }), Is.True);
            yield return null;
            Visible("Pets");
            FirstVisit("Pets", "pet");
            Assert.That(state.TryPurchasePet(PetDefinition.Find("pet.bunny")), Is.True);
            Assert.That(state.GetResearchGemstoneBalance(0), Is.Zero);
            yield return null;
            Visible("Pets");
            Assert.That(state.GrantRunRewards(null, new[] { "relic.red_potion" }), Is.True);
            yield return null;
            Visible("Pets", "Artifact");
            Assert.That(state.TryIncreaseUserLevelForTesting(), Is.True);
            yield return null;
            Visible("Pets", "Artifact", "TraitCard");
            yield return Load();
            Visible("Pets", "Artifact", "TraitCard");
            FirstVisit("TraitCard", "trait");
            FirstVisit("Artifact", "relic");
            for (int stage = 1; stage <= 2; stage++)
            {
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.Boss, "boss.0" + stage, 42, 30, stage);
                var result = new RunResult(request, RunEndReason.BossDefeated, RunSettlementPolicy.Eligible, 10, 1, 0, 1);
                Assert.That(state.GrantBossClear(result), Is.True);
                yield return null;
                Assert.That(Tab("World").gameObject.activeInHierarchy, Is.EqualTo(stage == 2));
            }
            Visible("Pets", "Artifact", "TraitCard", "World");
            FirstVisit("World", "stage");
            Assert.That(state.TryChooseStage(state.WorldStages[1], true), Is.True);
            Assert.That(state.BossPoints, Is.Zero);
            yield return Load();
            Visible("Pets", "Artifact", "TraitCard", "World");
            foreach (string name in new[] { "World", "Artifact", "Pets", "TraitCard" })
            {
                Tab(name).onClick.Invoke();
                Assert.That(popup.gameObject.activeSelf, Is.False, name);
            }
            Assert.That(state.TryResetAllProgress(), Is.True);
            yield return Load();
            Visible();
            Assert.That(state.TryIncreaseUserLevelForTesting(), Is.True);
            yield return null;
            FirstVisit("TraitCard", "trait");
        }

        [UnityTest]
        public IEnumerator ExistingProfileRestoresAccessAfterSpendingBothCurrencies()
        {
            // This v20 save predates the unlock flags. The player already owns a pet and a second world.
            PlayerPrefs.SetString(Key, "{\"version\":20,\"ownedPets\":[\"pet.bunny\"],\"bossPoints\":0," +
                "\"ownedRelicIds\":[\"relic.red_potion\"],\"hasNewTraitCardProgress\":true," +
                "\"newTraitCards\":{\"purchasedStageIds\":[\"desert\"]},\"experiencePoints\":" +
                ProgressionLevelCurve.TotalExperienceForLevel(2) + "}");
            yield return Load();
            Visible("Pets", "Artifact", "TraitCard", "World");
            FirstVisit("World", "stage");
            yield return Load();
            menu.ShowWorld();
            Assert.That(popup.gameObject.activeSelf, Is.False);
            FirstVisit("Pets", "pet");
        }

        [UnityTest]
        public IEnumerator FailedSettlementCannotUnlockTabsAndResearchSpendingDoesNotRelockPets()
        {
            yield return Load();
            string original = PlayerPrefs.GetString(Key);
            PlayerPrefs.SetString(Key, "{\"version\":999}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            var gems = new[] { new ResourceRewardSnapshot("gem.garnet", 150) };
            Assert.That(state.GrantRunRewards(gems, new[] { "relic.red_potion" },
                ProgressionLevelCurve.TotalExperienceForLevel(2)), Is.False);
            if (original.Length == 0) PlayerPrefs.DeleteKey(Key);
            else PlayerPrefs.SetString(Key, original);
            yield return null;
            Visible();
            Assert.That(state.GrantResourceRewards(gems), Is.True);
            var map = menu.GetComponentInChildren<ResearchTestMap>();
            map.Purchase(map.nodes.First(map.CanPurchase));
            Assert.That(state.GetResearchGemstoneBalance(0), Is.LessThan(150));
            yield return Load();
            Visible("Pets");
            FirstVisit("Pets", "pet");
        }
    }
}
