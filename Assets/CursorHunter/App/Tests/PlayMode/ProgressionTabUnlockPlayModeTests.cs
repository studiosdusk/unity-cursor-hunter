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
using UnityEngine.Localization.Settings;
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
        private bool WorldHintVisible => Tab("World").transform.Find("Available").gameObject.activeInHierarchy;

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
        public IEnumerator RelicGuideShowsBothParagraphsOnFirstVisitAndWhenReopened()
        {
            yield return Load();
            yield return LocalizationSettings.InitializationOperation;
            var original = LocalizationSettings.SelectedLocale;
            try
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("ko");
                Assert.That(state.GrantRunRewards(null, new[] { "relic.red_potion" }), Is.True);
                yield return null;
                var description = popup.Find("Popup/Text_Info").GetComponent<TMPro.TMP_Text>();
                foreach (var button in new[] { Tab("Artifact"),
                    menu.transform.Find("TopMenu/Menus/Contents_Info").GetComponent<Button>() })
                {
                    button.onClick.Invoke();
                    Assert.That(popup.gameObject.activeInHierarchy, Is.True);
                    for (int i = 0; i < 120 && string.IsNullOrEmpty(description.text); i++) yield return null;
                    description.ForceMeshUpdate();
                    Assert.That(description.text, Is.EqualTo("유물을 들고 있는 몬스터를 처치하면 해당 유물을 획득합니다.\n\n유물을 모아 강해지세요!"));
                    Assert.That(description.isTextTruncated || description.isTextOverflowing, Is.False);
                    popup.Find("Button_OK").GetComponent<Button>().onClick.Invoke();
                }
            }
            finally { LocalizationSettings.SelectedLocale = original; }
        }

        [UnityTest]
        public IEnumerator CategoryGuidesFitAllSupportedLanguages()
        {
            Assert.That(TraitProgressionStore.Save(0, null, null, null, null), Is.True);
            var profile = JsonUtility.FromJson<TraitProgressionStore.SaveData>(PlayerPrefs.GetString(Key));
            profile.unlockedTabs |= ProgressionTab.Relics | ProgressionTab.Traits | ProgressionTab.Pets | ProgressionTab.World;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(profile));
            yield return Load();
            yield return LocalizationSettings.InitializationOperation;
            var original = LocalizationSettings.SelectedLocale;
            var language = LocalizationCatalog.Language;
            const string preference = "CursorHunter.Language";
            bool hadPreference = PlayerPrefs.HasKey(preference);
            string saved = PlayerPrefs.GetString(preference);
            var selector = LanguageSelectorController.EnsureRuntime();
            var description = popup.Find("Popup/Text_Info").GetComponent<TMPro.TMP_Text>();
            var title = popup.Find("Popup/TopFrame02/Text_Title").GetComponent<TMPro.TMP_Text>();
            var header = (RectTransform)title.transform.parent;
            var panel = (RectTransform)header.parent;
            var info = menu.transform.Find("TopMenu/Menus/Contents_Info").GetComponent<Button>();
            var close = popup.Find("Button_OK").GetComponent<Button>();
            try
            {
                bool firstVisit = true;
                foreach (string code in GameLanguages.ReadSupported())
                {
                    selector.SelectLanguage(code);
                    float deadline = Time.realtimeSinceStartup + 10f;
                    while (Time.realtimeSinceStartup < deadline &&
                        (LocalizationCatalog.Language != code || LocalizationSettings.SelectedLocale.Identifier.Code != code))
                        yield return null;
                    Assert.That(LocalizationCatalog.Language, Is.EqualTo(code));
                    var table = LocalizationSettings.StringDatabase.GetTableAsync(TutorialContentDefinition.TextTable);
                    yield return table;
                    Assert.That(table.Result.LocaleIdentifier.Code, Is.EqualTo(code));
                    foreach (var (tab, id) in new[] { ("Research", "research"), ("Artifact", "relic"),
                        ("TraitCard", "trait"), ("Pets", "pet"), ("World", "stage") })
                    {
                        string context = code + " " + tab;
                        Tab(tab).onClick.Invoke();
                        bool automatic = firstVisit && id != "research";
                        Assert.That(popup.gameObject.activeInHierarchy, Is.EqualTo(automatic), context);
                        if (!automatic) info.onClick.Invoke();
                        yield return null;
                        Assert.That(popup.gameObject.activeInHierarchy, Is.True, context);
                        string value = table.Result.GetEntry("tutorial." + id + ".description").Value;
                        Assert.That(System.Text.RegularExpressions.Regex.Replace(description.text, "<[^>]+>", ""),
                            Is.EqualTo(value), context);
                        description.ForceMeshUpdate();
                        Assert.That(description.font, Is.SameAs(title.font), context);
                        Assert.That(title.fontSize, Is.EqualTo(54f), context);
                        Assert.That(description.fontSize, Is.EqualTo(32f), context);
                        Assert.That(description.alignment, Is.EqualTo(TMPro.TextAlignmentOptions.Center), context);
                        Vector2 expected = panel.rect.center - Vector2.up * (header.rect.height * .5f);
                        Assert.That(Vector2.Distance(description.rectTransform.anchoredPosition, expected), Is.LessThan(.1f), context);
                        Assert.That(description.textInfo.lineCount, Is.EqualTo(value.Split('\n').Length), context);
                        Assert.That(description.isTextTruncated || description.isTextOverflowing, Is.False, context);
                        close.onClick.Invoke();
                        menu.ShowResearch();
                    }
                    firstVisit = false;
                }
            }
            finally
            {
                if (hadPreference) PlayerPrefs.SetString(preference, saved);
                else PlayerPrefs.DeleteKey(preference);
                LocalizationSettings.SelectedLocale = original;
                LocalizationCatalog.SetLanguage(language);
            }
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
                Visible("Pets", "Artifact", "TraitCard", "World");
                Assert.That(WorldHintVisible, Is.EqualTo(stage == 2));
                if (stage == 1)
                {
                    Assert.That(state.TryChooseStage(state.WorldStages[1], true), Is.False);
                    Assert.That(state.BossPoints, Is.EqualTo(1));
                    FirstVisit("World", "stage");
                }
            }
            Assert.That(state.TryChooseStage(state.WorldStages[1], true), Is.True);
            Assert.That(state.BossPoints, Is.Zero);
            yield return null;
            Assert.That(WorldHintVisible, Is.False);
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
        public IEnumerator WorldUsesFirstClearHistoryInsteadOfMedalBalance()
        {
            yield return Load();
            Assert.That(state.TryChangeCurrenciesForTesting(2, false), Is.True);
            yield return null;
            Assert.That(state.CanUnlockAnyStage(), Is.True);
            Visible();

            // A previous save may have the first boss clear but no World flag or spendable points.
            yield return SceneManager.UnloadSceneAsync(scene);
            PlayerPrefs.SetString(Key, "{\"version\":20,\"highestBossStageCleared\":1,\"bossPoints\":0}");
            yield return Load();
            Visible("World");
            Assert.That(WorldHintVisible, Is.False);
            FirstVisit("World", "stage");
            yield return Load();
            menu.ShowWorld();
            Assert.That(popup.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator LateRaidRequiresFreshFieldSettlementAcrossReloadAndReset()
        {
            RunResult Clear(int stage) => new RunResult(
                new RunRequest(RunId.Create(), 1, 1, RunMode.Boss, $"boss.{stage}", 42, 30, stage),
                RunEndReason.BossDefeated, RunSettlementPolicy.Eligible, 10, 1, 0, 1);
            RunResult Field(RunEndReason reason, bool egg = false, RunSettlementPolicy policy = RunSettlementPolicy.Eligible) => new RunResult(
                new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, "", 42, 15, fieldTier: 3, isDragonEggRun: egg),
                reason, policy, 15, 0, 0, 0);

            PlayerPrefs.SetString(Key, "{\"version\":20,\"highestBossStageCleared\":15,\"highestBossRewarded\":15}");
            yield return Load();
            Assert.That(state.GrantBossClear(Clear(16)), Is.True);
            yield return Load();
            var hunt = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HuntManager>(true)).Single();
            var raid = menu.transform.Find("ButtomMenu/Menus/Button_MainMenu/Button_Boss").GetComponent<Button>();
            Assert.That(hunt.RequiresFieldBeforeBoss, Is.True);
            Assert.That(raid.gameObject.activeInHierarchy, Is.True);
            Assert.That(raid.interactable, Is.False);
            var hint = raid.transform.Find("Text (1)").GetComponent<TMPro.TMP_Text>();
            var table = LocalizationSettings.StringDatabase.GetTableAsync("WorldStage");
            yield return table;
            yield return null;
            Assert.That(hint.text, Is.EqualTo(string.Format(table.Result.GetEntry("stage.ui.raid_stage").Value, 17)));
            hint.ForceMeshUpdate();
            Assert.That(hint.isTextOverflowing || hint.isTextTruncated, Is.False);
            hunt.BeginBossStage(17);
            Assert.That(hunt.IsBossCombatActive, Is.False);
            Assert.That(state.GrantBossClear(Clear(17)), Is.False);

            state.GrantSettledRun(Field(RunEndReason.UserExit));
            state.GrantSettledRun(Field(RunEndReason.ManualComplete));
            state.GrantSettledRun(Field(RunEndReason.TimeExpired, egg: true));
            Assert.That(state.GrantSettledRun(Field(RunEndReason.TimeExpired, policy: RunSettlementPolicy.Discard)),
                Is.False, "Balance test runs cannot unlock the next raid.");
            Assert.That(state.RequiresFieldBeforeBoss, Is.True);
            var field = Field(RunEndReason.TimeExpired);
            string saved = PlayerPrefs.GetString(Key);
            PlayerPrefs.SetString(Key, "{\"version\":999}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            Assert.That(state.GrantSettledRun(field), Is.False);
            Assert.That(state.RequiresFieldBeforeBoss, Is.True);
            PlayerPrefs.SetString(Key, saved);
            Assert.That(state.GrantSettledRun(field), Is.True);
            yield return null;
            Assert.That(raid.interactable, Is.True);
            Assert.That(hint.text, Is.EqualTo(string.Format(table.Result.GetEntry("stage.ui.raid_stage").Value, 17)));
            Assert.That(state.GrantBossClear(Clear(17)), Is.True);
            Assert.That(state.GrantSettledRun(field), Is.True);
            Assert.That(state.RequiresFieldBeforeBoss, Is.False);
            yield return Load();
            Assert.That(state.RequiresFieldBeforeBoss, Is.False);
            Assert.That(state.GrantBossClear(Clear(18)), Is.True, "Raid 18 is available immediately after raid 17.");
            Assert.That(state.TryResetBossProgress(), Is.True);
            yield return Load();
            Assert.That(state.HighestBossStageCleared, Is.Zero);
            Assert.That(state.RequiresFieldBeforeBoss, Is.False);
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
