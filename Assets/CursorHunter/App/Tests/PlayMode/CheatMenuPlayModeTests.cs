#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CursorHunter.App.Tests
{
    public sealed class CheatMenuPlayModeTests : ResearchStartFixture
    {
        private const string Key = "cursor_hunter.progression.v1";
        private readonly string[] keys = { Key, Key + ".before-v6" };
        private string[] previous;
        private string researchPlacement;
        private string firstLaunchGameInformation;
        private int firstLaunchCandidateCount;
        private Scene scene;
        private CheatMenuController menu;
        private TraitScreenController progression;
        private ResearchTestMap map;
        private GameObject root;
        private Keyboard keyboard;
        private InputSettings.BackgroundBehavior oldBackground;
        private InputSettings.EditorInputBehaviorInPlayMode oldEditorBehavior;
        private float timeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            foreach (var key in keys) PlayerPrefs.DeleteKey(key);
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            timeScale = Time.timeScale;
            yield return LoadMain();
            firstLaunchGameInformation = progression.CreateGameInformationJson();
            firstLaunchCandidateCount = progression.TraitCards.CandidateIds.Count;
            researchPlacement = map.nodes.First(n => n != null).placementId;
            Assert.That(map.TryGetLayoutFingerprint(out string layout), Is.True);
            yield return SceneManager.UnloadSceneAsync(scene);
            Assert.That(TraitProgressionStore.Save(25, new long[] { 25, 2, 3, 4, 5, 6 },
                new string[0], null, null, ownedRelicIds: new[] { "relic.red_potion", "relic.blue_potion" },
                unseenRelicIds: new[] { "relic.red_potion" }, highestBossStageCleared: 2,
                settledBossRunIds: new[] { "old-run" }, experiencePoints: ProgressionLevelCurve.TotalExperienceForLevel(5),
                ownedTraitCardIds: new[] { "talent.might" },
                researchRanks: new Dictionary<string, int> { [researchPlacement] = 1, ["other-map.node"] = 3 },
                researchLayoutFingerprint: layout,
                newTraitCards: new TraitCardProgressData
                {
                    points = 4, selectedStageId = "desert", purchasedStageIds = new List<string> { "desert" }
                }), Is.True);
            yield return LoadMain();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = timeScale;
            if (scene.IsValid() && scene.isLoaded)
            {
                if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Cheat test teardown");
                yield return SceneManager.UnloadSceneAsync(scene);
            }
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorBehavior;
            for (int i = 0; i < keys.Length; i++)
                if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator SpaceTogglesOnlyTheTestPanel()
        {
            var panel = root.transform.parent.Find("TestPanel").gameObject;
            Assert.That(panel.activeSelf, Is.False);
            yield return PressKey(UnityEngine.InputSystem.Key.Space);
            Assert.That(panel.activeSelf, Is.True);
            Assert.That(root.activeSelf, Is.False);
            yield return PressKey(UnityEngine.InputSystem.Key.Space);
            Assert.That(panel.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator EqualsKeyOpensButtonsAndAllCheatsPersistTheirIntendedChanges()
        {
            Assert.That(root.activeSelf, Is.False);
            var authoredButtons = root.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Cheat_")).ToArray();
            Assert.That(authoredButtons.Length, Is.GreaterThanOrEqualTo(6), "Cheat buttons exist in the scene before opening.");
            var requiredLabels = new Dictionary<string, string> {
                ["reset_trait_cards"] = "카드·레벨·스테이지 초기화", ["reset_research"] = "연구 진행 상황 초기화",
                ["reset_relics"] = "유물 진행 상황 초기화", ["grant_currencies"] = "모든 재화 999,999 지급",
                ["clear_currencies"] = "모든 재화 0으로", ["increase_user_level"] = "유저 레벨 1 올리기",
                ["reset_all_progress"] = "모든 진행도 초기화",
                ["master_all_research"] = "모든 연구 활성", ["clear_all_bosses"] = "모든 보스 처치",
                ["unlock_all_worlds"] = "모든 월드맵 해금",
                ["grant_gold_trait_cards"] = "모든 황금 특성 카드 획득",
                ["guarantee_diamond_next_reroll"] = "다음 특성카드 재설정 시 다이아 카드 등장!" };
            foreach (var entry in requiredLabels)
                Assert.That(authoredButtons.Single(b => b.name == "Cheat_" + entry.Key)
                    .GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo(entry.Value));
            int authoredObjectCount = root.GetComponentsInChildren<Transform>(true).Length;
            var authoredParents = authoredButtons.Select(button => button.transform.parent).ToArray();
            Assert.That(progression.PrepareTraitCards(), Is.True);
            Assert.That(progression.RevealTraitCards(), Is.True);
            Assert.That(progression.SelectTraitCard(progression.TraitCards.CandidateIds[0]), Is.True);
            Assert.That(progression.TraitCards.Level, Is.EqualTo(1));
            Assert.That(map.nodes.Single(n => n.placementId == researchPlacement).rank, Is.EqualTo(1));
            Assert.That(progression.TryGetRelicView("relic.red_potion", out var relic), Is.True);
            Assert.That(relic.IsOwned, Is.True);

            Time.timeScale = 0;
            yield return PressEquals();
            Assert.That(root.activeSelf, Is.True);
            Assert.That(root.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(authoredObjectCount),
                "Opening the cheat menu must not create UI objects.");
            var buttons = root.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Cheat_")).ToArray();
            Assert.That(buttons, Is.EqualTo(authoredButtons.Where(button => button.gameObject.activeSelf)));
            Assert.That(authoredButtons.Select(button => button.transform.parent), Is.EqualTo(authoredParents));
            Canvas.ForceUpdateCanvases();
            var eventSystem = Find<EventSystem>();
            foreach (Button button in buttons.Take(9))
            {
                var pointer = new PointerEventData(eventSystem) {
                    position = RectTransformUtility.WorldToScreenPoint(null, button.transform.position),
                    button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                eventSystem.RaycastAll(pointer, hits);
                Assert.That(hits, Is.Not.Empty, button.name);
                Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(button.gameObject), button.name);
            }

            Click("grant_currencies");
            for (int i = 0; i < 6; i++)
                Assert.That(progression.GetResearchGemstoneBalance(i), Is.EqualTo(new long[] { 25, 2, 3, 4, 5, 6 }[i] + 999999));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(1000002));
            Click("grant_currencies");
            Assert.That(progression.GetResearchGemstoneBalance(0), Is.EqualTo(2000023));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(2000001));

            Click("reset_research");
            Assert.That(map.nodes.All(n => n == null || n.rank == 0), Is.True);
            Assert.That(progression.GetResearchRank(researchPlacement), Is.Zero);
            Assert.That(progression.GetResearchRank("other-map.node"), Is.EqualTo(3));
            Assert.That(progression.GetResearchGemstoneBalance(0), Is.EqualTo(2000023));
            Assert.That(progression.TryGetRelicView("relic.red_potion", out relic) && relic.IsOwned, Is.True);

            Find<ProgressionTopMenu>().ShowRelics();
            Click("reset_relics");
            Assert.That(progression.TryGetRelicView("relic.red_potion", out relic), Is.True);
            Assert.That(relic.IsOwned || relic.IsNew, Is.False);
            var relicCanvas = Find<ArtifactCollectionCanvas>();
            var relicCount = (TMP_Text)typeof(ArtifactCollectionCanvas).GetField("collectionCount",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(relicCanvas);
            Assert.That(relicCount.text, Does.Contain("00 /"));
            Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
            Assert.That(saved.ownedRelicIds, Is.Empty);
            Assert.That(saved.unseenRelicIds, Is.Empty);
            Assert.That(saved.highestBossStageCleared, Is.EqualTo(2));
            Assert.That(saved.settledBossRunIds, Does.Contain("old-run"));
            Assert.That(saved.ownedTraitCardIds, Does.Contain("talent.might"));

            Click("clear_currencies");
            Assert.That(progression.BossPoints, Is.Zero);
            Assert.That(Enumerable.Range(0, 6).Select(progression.GetResearchGemstoneBalance), Is.All.EqualTo(0));
            Assert.That(progression.TraitCards.Points, Is.Zero);
            Click("grant_currencies");
            Assert.That(progression.SelectedWorldStage.stableId, Is.EqualTo("desert"));
            Assert.That(progression.BossPoints, Is.EqualTo(999999));
            Click("reset_trait_cards");
            Assert.That(progression.BossPoints, Is.EqualTo(999999));
            Assert.That(progression.SelectedWorldStage.stableId, Is.EqualTo("forest"));
            Assert.That(progression.WorldStages.Count(progression.IsStageUnlocked), Is.EqualTo(1));
            Assert.That(progression.TraitCards.Level, Is.Zero);
            Assert.That(progression.TraitCards.Points, Is.Zero);
            Assert.That(progression.ExperiencePoints, Is.Zero);
            Assert.That(progression.TraitCards.CandidateIds.Count, Is.EqualTo(3));
            Assert.That(progression.GetResearchGemstoneBalance(0), Is.EqualTo(999999));
            Click("clear_currencies");
            Assert.That(progression.BossPoints, Is.Zero);
            Assert.That(Enumerable.Range(0, 6).Select(progression.GetResearchGemstoneBalance), Is.All.EqualTo(0));
            Assert.That(progression.TraitCards.Points, Is.Zero);

            yield return PressEquals();
            Assert.That(root.activeSelf, Is.False);
            yield return PressEquals();
            Assert.That(root.activeSelf, Is.True);
            Assert.That(root.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Cheat_")), Is.EqualTo(buttons.Length));
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return LoadMain();
            Assert.That(progression.ExperiencePoints, Is.Zero);
            Assert.That(progression.TraitCards.Points, Is.Zero);
            Assert.That(progression.GetResearchRank("other-map.node"), Is.EqualTo(3));
            Assert.That(Enumerable.Range(0, 6).Select(progression.GetResearchGemstoneBalance), Is.All.EqualTo(0));
            Assert.That(progression.TryGetRelicView("relic.red_potion", out relic) && !relic.IsOwned, Is.True);
        }

        [UnityTest]
        public IEnumerator GrantGoldCardsPreservesPaidDraftAndPersistsWithoutDuplicates()
        {
            Assert.That(TraitCardDefinitionResources.TryLoad(out var definitions, out var error), Is.True, error);
            var gold = definitions.Where(card => card.rank == TraitCardRank.Gold).Select(card => card.stableId).ToArray();
            var normal = definitions.Where(card => card.rank == TraitCardRank.Normal).Select(card => card.stableId).ToArray();
            Assert.That(gold, Is.Not.Empty);
            Assert.That(normal.Length, Is.GreaterThanOrEqualTo(3));
            var draft = progression.TraitCards.Capture();
            draft.revealed = true;
            draft.candidateIds = new List<string> { gold[0], normal[0], normal[1] };
            progression.TraitCards.Restore(draft);
            menu.Toggle();
            Click("grant_gold_trait_cards");
            Assert.That(root.transform.Find("CheatStatusSuccess").gameObject.activeSelf, Is.True);
            Assert.That(progression.TraitCards.OwnedIds, Is.EquivalentTo(gold));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(draft.points));
            Assert.That(progression.TraitCards.Revealed, Is.True);
            Assert.That(progression.TraitCards.CandidateIds, Does.Contain(normal[0]));
            Assert.That(progression.TraitCards.CandidateIds, Does.Contain(normal[1]));
            Assert.That(progression.TraitCards.CandidateIds.Count, Is.EqualTo(3));
            Assert.That(progression.TraitCards.CandidateIds.Intersect(gold), Is.Empty);
            Click("grant_gold_trait_cards");
            Assert.That(progression.TraitCards.OwnedIds, Is.EquivalentTo(gold));
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return LoadMain();
            Assert.That(progression.TraitCards.OwnedIds, Is.EquivalentTo(gold));
            Assert.That(progression.TraitCards.Revealed, Is.True);
            Assert.That(progression.TraitCards.CandidateIds.Intersect(gold), Is.Empty);
        }

        [UnityTest]
        public IEnumerator DiamondCheatOnlyAffectsTheNextSuccessfulReroll()
        {
            const string diamond = "trait_card.farsight";
            Assert.That(TraitCardDefinitionResources.TryLoad(out var definitions, out string error), Is.True, error);
            var draft = progression.TraitCards.Capture();
            draft.revealed = false;
            draft.candidateIds = definitions.Where(card => card.rank == TraitCardRank.Normal)
                .Take(3).Select(card => card.stableId).ToList();
            progression.TraitCards.Restore(draft);
            Find<ProgressionTopMenu>().ShowTalents(); yield return null;
            var canvas = Find<TraitCardCanvas>();
            string stateBefore = JsonUtility.ToJson(progression.TraitCards.Capture());
            string saveBefore = PlayerPrefs.GetString(Key);
            var randomState = UnityEngine.Random.state;
            try
            {
                menu.Toggle();
                var scroll = root.GetComponentInChildren<ScrollRect>();
                scroll.verticalNormalizedPosition = 0;
                yield return null;
                Canvas.ForceUpdateCanvases();
                var button = root.transform.Find("CheatViewport/Group/Cheat_guarantee_diamond_next_reroll").GetComponent<Button>();
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.ForceMeshUpdate();
                Assert.That(label.isTextOverflowing, Is.False);
                var events = Find<EventSystem>();
                var pointer = new PointerEventData(events) {
                    position = RectTransformUtility.WorldToScreenPoint(null, button.transform.TransformPoint(((RectTransform)button.transform).rect.center)),
                    button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                events.RaycastAll(pointer, hits);
                Assert.That(hits, Is.Not.Empty);
                Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(button.gameObject));
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
                Click("guarantee_diamond_next_reroll"); // Pressing twice reserves only one reroll.
                Assert.That(root.transform.Find("CheatStatusSuccess").gameObject.activeSelf, Is.True);
                Assert.That(JsonUtility.ToJson(progression.TraitCards.Capture()), Is.EqualTo(stateBefore));
                Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(saveBefore));
                menu.Toggle();

                Assert.That(progression.RerollTraitCard(1), Is.False, "An unrevealed draft cannot consume the reservation.");
                canvas.RevealCards();
                Assert.That(progression.TraitCards.CandidateIds, Is.EqualTo(draft.candidateIds),
                    "The first reveal must not replace the saved candidates.");
                float revealDeadline = Time.realtimeSinceStartup + 5f;
                while (canvas.IsAnimating && Time.realtimeSinceStartup < revealDeadline) yield return null;
                Assert.That(canvas.IsAnimating, Is.False);
                stateBefore = JsonUtility.ToJson(progression.TraitCards.Capture());
                saveBefore = PlayerPrefs.GetString(Key);

                PlayerPrefs.SetString(Key, "{\"version\":999}");
                LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
                var buttons = canvas.GetComponentsInChildren<TraitCardRerollButton>();
                buttons[1].Button.onClick.Invoke();
                Assert.That(buttons[1].Button.interactable, Is.True);
                Assert.That(JsonUtility.ToJson(progression.TraitCards.Capture()), Is.EqualTo(stateBefore));
                PlayerPrefs.SetString(Key, saveBefore);

                buttons[1].Button.onClick.Invoke();
                Assert.That(progression.TraitCards.CandidateIds[1], Is.EqualTo(diamond));
                Assert.That(progression.TraitCards.CandidateIds.Count(id => id == diamond), Is.EqualTo(1));
                Assert.That(progression.TraitCards.CandidateIds.Distinct().Count(), Is.EqualTo(3));
                Assert.That(progression.TraitCards.OwnedIds, Is.EqualTo(draft.ownedIds));
                Assert.That(progression.TraitCards.CanReroll(1), Is.False);
                Assert.That(progression.TraitCards.Points, Is.EqualTo(draft.points - 1));
                Assert.That(progression.TraitCards.Revealed, Is.True);
                Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
                Assert.That(saved.newTraitCards.candidateIds, Is.EqualTo(progression.TraitCards.CandidateIds));
                revealDeadline = Time.realtimeSinceStartup + 5f;
                while (canvas.IsAnimating && Time.realtimeSinceStartup < revealDeadline) yield return null;
                Assert.That(canvas.IsAnimating, Is.False);

                UnityEngine.Random.InitState(13579);
                buttons[0].Button.onClick.Invoke();
                Assert.That(progression.TraitCards.CandidateIds[1], Is.EqualTo(diamond));
                Assert.That(progression.TraitCards.Capture().rerolledSlots, Is.EqualTo(3));
                Assert.That(progression.TraitCards.CanReroll(2), Is.True);
                var finalCandidates = progression.TraitCards.CandidateIds.ToArray();
                yield return SceneManager.UnloadSceneAsync(scene);
                yield return LoadMain();
                Assert.That(progression.TraitCards.CandidateIds, Is.EqualTo(finalCandidates));
                Assert.That(progression.TraitCards.Capture().rerolledSlots, Is.EqualTo(3));
                Assert.That(progression.TraitCards.CanReroll(2), Is.True);
                Assert.That(progression.TraitCards.Revealed, Is.True);
            }
            finally { UnityEngine.Random.state = randomState; }
        }

        [UnityTest]
        public IEnumerator DiamondCheatDefersWhileTheDiamondIsAlreadyVisible()
        {
            const string diamond = "trait_card.farsight";
            var draft = progression.TraitCards.Capture();
            draft.revealed = true;
            draft.candidateIds = new List<string> { diamond, "trait_card.expanding_focus", "trait_card.hunting_wisdom" };
            progression.TraitCards.Restore(draft);
            Assert.That(progression.TryGuaranteeDiamondTraitCardOnNextRerollForTesting(), Is.True);
            Assert.That(progression.RerollTraitCard(0), Is.True);
            Assert.That(progression.TraitCards.CandidateIds, Does.Not.Contain(diamond));
            Assert.That(progression.RerollTraitCard(1), Is.True);
            Assert.That(progression.TraitCards.CandidateIds[1], Is.EqualTo(diamond));
            Assert.That(progression.TraitCards.CandidateIds[2], Is.EqualTo(draft.candidateIds[2]));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DiamondCheatHandlesAlreadyOwnedOrNewlyAcquiredDiamond()
        {
            const string diamond = "trait_card.farsight";
            var draft = progression.TraitCards.Capture();
            draft.points = 10;
            draft.revealed = true;
            draft.candidateIds = new List<string> { diamond, "trait_card.expanding_focus", "trait_card.hunting_wisdom" };
            progression.TraitCards.Restore(draft);
            menu.Toggle();
            Click("guarantee_diamond_next_reroll");
            Assert.That(root.transform.Find("CheatStatusSuccess").gameObject.activeSelf, Is.True);
            Assert.That(progression.SelectTraitCard(diamond), Is.True);
            Assert.That(progression.RevealTraitCards(), Is.True);
            Assert.That(progression.RerollTraitCard(1), Is.True,
                "Acquiring the diamond before the scheduled reroll must not block ordinary rerolls.");
            Assert.That(progression.TraitCards.CandidateIds, Does.Not.Contain(diamond));
            string stateBefore = JsonUtility.ToJson(progression.TraitCards.Capture());
            Click("guarantee_diamond_next_reroll");
            Assert.That(root.transform.Find("CheatStatusNoDiamond").gameObject.activeSelf, Is.True);
            Assert.That(JsonUtility.ToJson(progression.TraitCards.Capture()), Is.EqualTo(stateBefore));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CompleteResearchAndBossesPersistWithoutSpendingOrDuplicateRewards()
        {
            long expectedPoints = progression.BossPoints + RunRequest.FinalBossStage - 2;
            long experience = progression.ExperiencePoints;
            var wallet = Enumerable.Range(0, 6).Select(progression.GetResearchGemstoneBalance).ToArray();
            yield return PressEquals();
            Click("master_all_research");
            Assert.That(progression.AllResearchMastered, Is.True);
            Assert.That(map.nodes.All(n => n.rank == n.definition.MaxRank && n.gameObject.activeSelf), Is.True);
            Assert.That(progression.HighestBossStageCleared, Is.EqualTo(2));
            Click("clear_all_bosses");
            Assert.That(Find<HuntManager>().AllBossesCleared, Is.True);
            Assert.That(progression.BossPoints, Is.EqualTo(expectedPoints));
            Click("clear_all_bosses");
            Click("master_all_research");
            Assert.That(root.transform.Find("CheatStatusSuccess").gameObject.activeSelf, Is.True);

            yield return SceneManager.UnloadSceneAsync(scene);
            yield return LoadMain();
            Assert.That(progression.AllResearchMastered, Is.True);
            Assert.That(progression.EggResearched, Is.False);
            Assert.That(progression.GetResearchRank("other-map.node"), Is.EqualTo(3));
            Assert.That(progression.HighestBossStageCleared, Is.EqualTo(RunRequest.FinalBossStage));
            Assert.That(progression.BossPoints, Is.EqualTo(expectedPoints));
            Assert.That(progression.ExperiencePoints, Is.EqualTo(experience));
            Assert.That(Enumerable.Range(0, 6).Select(progression.GetResearchGemstoneBalance), Is.EqualTo(wallet));
            Assert.That(progression.TraitCards.Capture().purchasedStageIds, Is.EquivalentTo(new[] { "desert" }));
            Find<HuntManager>().ResetBossProgress();
            menu.Toggle();
            Click("clear_all_bosses");
            Assert.That(progression.BossPoints, Is.EqualTo(expectedPoints));
            Click("reset_research");
            Assert.That(progression.AllResearchMastered, Is.False);
        }

        [UnityTest]
        public IEnumerator UnlockAllWorldsPreservesSelectionAndBossProgressAcrossReload()
        {
            Find<ProgressionTopMenu>().ShowWorld();
            var screen = Find<WorldStageScreen>();
            screen.GetComponentInChildren<WorldStageScroll>().StopMovement();
            var space = screen.GetComponentsInChildren<WorldStageCard>().Single(card => card.Stage.stableId == "space");
            var lockIcon = space.InfoAnchor.GetComponent<Image>().sprite;
            Assert.That(progression.CanUnlockStage(space.Stage), Is.False);
            Assert.That(progression.BossPoints, Is.Zero);
            Assert.That(progression.SelectedWorldStage.stableId, Is.EqualTo("desert"));
            var expected = progression.TraitCards.Capture();
            expected.purchasedStageIds = progression.WorldStages.Where(s => !s.initiallyUnlocked)
                .Select(s => s.stableId).ToList();

            yield return PressEquals();
            Click("unlock_all_worlds");
            Assert.That(root.transform.Find("CheatStatusSuccess").gameObject.activeSelf, Is.True);
            Assert.That(progression.WorldStages.All(progression.IsStageUnlocked), Is.True);
            Assert.That(space.InfoAnchor.GetComponent<Image>().sprite, Is.Not.EqualTo(lockIcon));
            Assert.That(progression.SelectedWorldStage.stableId, Is.EqualTo("desert"));
            string saved = PlayerPrefs.GetString(Key);
            Click("unlock_all_worlds");
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(saved));
            Assert.That(JsonUtility.ToJson(progression.TraitCards.Capture()), Is.EqualTo(JsonUtility.ToJson(expected)));

            yield return SceneManager.UnloadSceneAsync(scene);
            yield return LoadMain();
            Assert.That(progression.WorldStages.All(progression.IsStageUnlocked), Is.True);
            Assert.That(progression.SelectedWorldStage.stableId, Is.EqualTo("desert"));
            Assert.That(progression.BossPoints, Is.Zero);
            Assert.That(progression.HighestBossStageCleared, Is.EqualTo(2));
            Assert.That(progression.TryChooseStage(progression.WorldStages.Single(s => s.stableId == "space"), false), Is.True);
        }

        [UnityTest]
        public IEnumerator ClearAllBossesCannotOverrideAnActiveRaid()
        {
            var hunt = Find<HuntManager>();
            hunt.BeginBossRun();
            yield return PressEquals();
            Assert.That(hunt.IsBossCombatActive, Is.True);
            var button = root.transform.Find("CheatViewport/Group/Cheat_clear_all_bosses").GetComponent<Button>();
            Assert.That(button.interactable, Is.False);
            button.onClick.Invoke();
            Assert.That(progression.HighestBossStageCleared, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator FailedSavesRollBackCheatsAndShowFailureUntilRetry()
        {
            menu.Toggle();
            string saved = PlayerPrefs.GetString(Key);
            string beforeCards = JsonUtility.ToJson(progression.TraitCards.Capture());
            long beforePoints = progression.BossPoints;
            long experience = progression.ExperiencePoints;
            PlayerPrefs.SetString(Key, "{\"version\":999}");
            foreach (string id in new[] { "grant_currencies", "clear_currencies", "reset_research", "reset_relics", "reset_trait_cards", "increase_user_level", "grant_gold_trait_cards",
                "master_all_research", "clear_all_bosses", "unlock_all_worlds" })
            {
                LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
                if (id == "reset_trait_cards")
                    LogAssert.Expect(LogType.Warning, "특성 카드와 유저 경험치 초기화를 저장하지 못했습니다. 다시 시도해 주세요.");
                Click(id);
                Assert.That(root.transform.Find("CheatStatusFailure").gameObject.activeSelf, Is.True);
                Assert.That(progression.GetResearchGemstoneBalance(0), Is.EqualTo(25));
                Assert.That(progression.GetResearchRank(researchPlacement), Is.EqualTo(1));
                Assert.That(progression.TryGetRelicView("relic.red_potion", out var relic) && relic.IsOwned && relic.IsNew, Is.True);
                Assert.That(progression.ExperiencePoints, Is.EqualTo(experience));
                Assert.That(JsonUtility.ToJson(progression.TraitCards.Capture()), Is.EqualTo(beforeCards));
                Assert.That(progression.AllResearchMastered, Is.False);
                Assert.That(progression.HighestBossStageCleared, Is.EqualTo(2));
                Assert.That(progression.BossPoints, Is.EqualTo(beforePoints));
            }
            PlayerPrefs.SetString(Key, saved);
            Click("grant_currencies");
            Assert.That(progression.GetResearchGemstoneBalance(0), Is.EqualTo(1000024));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(1000003));
            Assert.That(root.transform.Find("CheatStatusSuccess").gameObject.activeSelf, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator FullResetRestartsMainWithFirstLaunchProgressAndPreservesSettings()
        {
            var hunt = Find<HuntManager>();
            var combat = Find<CombatRunController>();
            Assert.That(progression.PrepareTraitCards() && progression.RevealTraitCards(), Is.True);
            Assert.That(progression.SelectTraitCard(progression.TraitCards.CandidateIds[0]), Is.True);
            Find<ProgressionTopMenu>().ShowWorld();
            hunt.BeginBossRun();
            Assert.That(combat.IsBossRun, Is.True);
            Assert.That(progression.SelectedWorldStage.stableId, Is.EqualTo("desert"));
            string path = scene.path;
            Scene oldScene = scene;
            string beforeReset = PlayerPrefs.GetString(Key);
            PlayerPrefs.SetString(Key + ".before-v6", "old migration backup");
            string setting = "CheatMenuPlayModeTests." + System.Guid.NewGuid();
            PlayerPrefs.SetInt(setting, 42);
            try
            {
                yield return PressEquals();
                var persist = typeof(TraitScreenController).GetField("loadSavedProgress", BindingFlags.Instance | BindingFlags.NonPublic);
                persist.SetValue(progression, false);
                Click("reset_all_progress");
                Assert.That(root.transform.Find("CheatStatusFailure").gameObject.activeInHierarchy, Is.True);
                Assert.That(combat.IsBossRun, Is.True);
                Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(beforeReset));
                Assert.That(PlayerPrefs.GetString(Key + ".before-v6"), Is.EqualTo("old migration backup"));
                persist.SetValue(progression, true);

                Canvas.ForceUpdateCanvases();
                root.GetComponentInChildren<ScrollRect>().verticalNormalizedPosition = 0;
                yield return null;
                Canvas.ForceUpdateCanvases();
                var reset = root.transform.Find("CheatViewport/Group/Cheat_reset_all_progress").GetComponent<Button>();
                var eventSystem = Find<EventSystem>();
                var pointer = new PointerEventData(eventSystem) {
                    position = RectTransformUtility.WorldToScreenPoint(null, reset.transform.TransformPoint(((RectTransform)reset.transform).rect.center)),
                    button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                eventSystem.RaycastAll(pointer, hits);
                Assert.That(hits, Is.Not.Empty);
                Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(reset.gameObject));
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
                float deadline = Time.realtimeSinceStartup + 10f;
                while (oldScene.isLoaded && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(oldScene.isLoaded, Is.False, "Reset should leave the old combat and restart Main.");
                scene = SceneManager.GetSceneByPath(path);
                Assert.That(scene.isLoaded, Is.True);
                yield return BindMain();

                void AssertFirstLaunch()
                {
                    Assert.That(root.activeSelf, Is.False);
                    Assert.That(Find<AppUiRootController>().CurrentScreen, Is.EqualTo(UiScreenId.Trait));
                    Assert.That(map.gameObject.activeInHierarchy, Is.True);
                    Assert.That(map.nodes.All(n => n == null || n.rank == 0), Is.True);
                    Assert.That(Enumerable.Range(0, 6).Select(progression.GetResearchGemstoneBalance), Is.All.EqualTo(0));
                    Assert.That(progression.GetResearchRank("other-map.node"), Is.Zero);
                    Assert.That(progression.PlayerLevel, Is.EqualTo(1));
                    Assert.That(progression.ExperiencePoints, Is.Zero);
                    Assert.That(progression.TraitCards.Points, Is.Zero);
                    Assert.That(progression.TraitCards.OwnedIds, Is.Empty);
                    Assert.That(progression.TraitCards.Revealed, Is.False);
                    Assert.That(progression.TraitCards.CandidateIds.Count, Is.EqualTo(firstLaunchCandidateCount));
                    Assert.That(progression.WorldStages.Where(progression.IsStageUnlocked).Select(s => s.stableId),
                        Is.EqualTo(new[] { "forest" }));
                    Assert.That(progression.SelectedWorldStage.stableId, Is.EqualTo("forest"));
                    Assert.That(progression.BossPoints, Is.Zero);
                    Assert.That(Find<HuntManager>().NextBossStage, Is.EqualTo(1));
                    Assert.That(Find<CombatRunController>().IsRunActive, Is.False);
                    Assert.That(progression.CreateGameInformationJson(), Is.EqualTo(firstLaunchGameInformation),
                        "Wallet, relic effects, monsters, and combat stats should match an actual first launch.");
                    Assert.That(PlayerPrefs.HasKey(Key + ".before-v6"), Is.False);
                    Assert.That(PlayerPrefs.GetInt(setting), Is.EqualTo(42));
                }

                AssertFirstLaunch();
                // Persist the freshly initialized model and inspect historical fields that have no UI.
                Assert.That(progression.TryChangeCurrenciesForTesting(0, false), Is.True);
                Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
                Assert.That(saved.ownedTraitCardIds, Is.Empty);
                Assert.That(saved.purchasedNodeIds, Is.Empty);
                Assert.That(saved.researchRanks, Is.Empty);
                Assert.That(saved.spentCostEntries, Is.Empty);
                Assert.That(saved.unseenRelicIds, Is.Empty);
                Assert.That(saved.ownedRelicIds, Is.Empty);
                Assert.That(saved.settledBossRunIds, Is.Empty);
                yield return SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
                scene = SceneManager.GetSceneByPath(path);
                yield return BindMain();
                AssertFirstLaunch();
            }
            finally { PlayerPrefs.DeleteKey(setting); }
        }

        [UnityTest]
        public IEnumerator LevelCheatAdvancesOneLevelAwardsPointAndStopsAtTheMaximum()
        {
            Assert.That(progression.GrantRunRewards(null, null, 37), Is.True);
            var presenter = Find<PlayerExperiencePresenter>();
            presenter.gameObject.SetActive(true);
            long initialPoints = progression.TraitCards.Points;
            Assert.That(ProgressionLevelCurve.GetLevel(progression.ExperiencePoints), Is.EqualTo(5));
            menu.Toggle();
            Click("increase_user_level");
            Assert.That(progression.ExperiencePoints, Is.EqualTo(ProgressionLevelCurve.TotalExperienceForLevel(6)));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(initialPoints + 1));
            Assert.That(presenter.DisplayedLevel, Is.EqualTo(6));
            var slider = (Slider)typeof(PlayerExperiencePresenter).GetField("experienceSlider",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(presenter);
            Assert.That(slider.value, Is.Zero);
            Assert.That(root.transform.Find("CheatStatusSuccess").gameObject.activeSelf, Is.True);
            Click("increase_user_level");
            Assert.That(progression.ExperiencePoints, Is.EqualTo(ProgressionLevelCurve.TotalExperienceForLevel(7)));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(initialPoints + 2));
            Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
            Assert.That(saved.experiencePoints, Is.EqualTo(progression.ExperiencePoints));
            Assert.That(saved.newTraitCards.points, Is.EqualTo(initialPoints + 2));

            yield return SceneManager.UnloadSceneAsync(scene);
            yield return LoadMain();
            Assert.That(ProgressionLevelCurve.GetLevel(progression.ExperiencePoints), Is.EqualTo(7));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(initialPoints + 2));
            long maxXp = ProgressionLevelCurve.TotalExperienceForLevel(ProgressionLevelCurve.MaximumLevel);
            long nearMaximum = ProgressionLevelCurve.TotalExperienceForLevel(ProgressionLevelCurve.MaximumLevel - 1) + 13;
            Assert.That(progression.GrantRunRewards(null, null, nearMaximum - progression.ExperiencePoints), Is.True);
            menu.Toggle();
            long beforeLastLevel = progression.TraitCards.Points;
            Click("increase_user_level");
            Assert.That(progression.ExperiencePoints, Is.EqualTo(maxXp));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(beforeLastLevel + 1));
            string previousSave = PlayerPrefs.GetString(Key);
            long pointsAtMaximum = progression.TraitCards.Points;
            Click("increase_user_level");
            Assert.That(progression.ExperiencePoints, Is.EqualTo(maxXp));
            Assert.That(progression.TraitCards.Points, Is.EqualTo(pointsAtMaximum));
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(previousSave));
            Assert.That(root.transform.Find("CheatStatusMaxLevel").gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator LevelCheatKeepsLiveRunExperienceAndSettlementFromBeingCountedTwice()
        {
            GameObject combatObject = new GameObject("LevelCheatTestCombat");
            GameObject targetObject = new GameObject("LevelCheatTestTarget", typeof(BoxCollider2D));
            try
            {
                var presenter = Find<PlayerExperiencePresenter>();
                var hud = Find<PrototypeRunHud>();
                presenter.gameObject.SetActive(true);
                var combat = combatObject.AddComponent<CombatRunController>();
                var request = new RunRequest("level-cheat-live-" + System.Guid.NewGuid(), 60);
                Assert.That(combat.StartRun(request, new CombatSnapshot(1, 1, 1, 1, 0, 1, true, 1)), Is.True);
                hud.ShowRunning(combat, null);
                var target = targetObject.AddComponent<MonsterCombatTarget>();
                target.Initialize(new SpawnSnapshot("level-cheat-monster", "test-prefab", 2, 1, 1, 1, 0,
                    string.Empty, 0, 0, experienceReward: 50), request.RunId);
                Assert.That(combat.TryApplySkillDamage(request.RunId, target, 2), Is.True);
                long startExperience = progression.ExperiencePoints;
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(startExperience + 50));
                menu.Toggle();
                Click("increase_user_level");
                long leveledExperience = ProgressionLevelCurve.TotalExperienceForLevel(6);
                Assert.That(progression.ExperiencePoints, Is.EqualTo(leveledExperience));
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(leveledExperience + 50));
                Assert.That(progression.TraitCards.Points, Is.EqualTo(5));
                Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(progression.GrantSettledRun(result), Is.True);
                hud.ShowResult(result);
                Assert.That(progression.ExperiencePoints, Is.EqualTo(leveledExperience + 50));
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(leveledExperience + 50));
                Assert.That(progression.TraitCards.Points, Is.EqualTo(5));
                hud.Reset();
                yield return null;
            }
            finally { Object.Destroy(combatObject); Object.Destroy(targetObject); }
        }

        [UnityTest]
        public IEnumerator TableControlsActionsAndAmountsWithoutGeneratingOrReplacingSceneLabels()
        {
            var asset = Object.Instantiate(Resources.Load<CheatTable>("CheatTable"));
            try
            {
                var entries = (List<CheatRow>)typeof(CheatTable).GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(asset);
                entries.Reverse();
                entries.Single(r => r.action == CheatAction.ClearAllCurrencies).enabled = false;
                entries.Single(r => r.action == CheatAction.AddAllCurrencies).amount = 123;
                entries.Add(new CheatRow { id = "unplaced", action = CheatAction.AddAllCurrencies, amount = 1, enabled = true });
                typeof(CheatMenuController).GetField("table", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(menu, asset);
                var authored = root.GetComponentsInChildren<Button>(true).Single(b => b.name == "Cheat_grant_currencies");
                var label = authored.GetComponentInChildren<TMP_Text>(true);
                label.text = "씬에서 직접 지정한 문구";
                var bindings = (List<CheatButtonBinding>)typeof(CheatMenuController)
                    .GetField("buttonBindings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(menu);
                var group = root.transform.Find("CheatViewport/Group");
                // Simulate extra authored scene buttons before the menu is opened.
                for (int i = 0; i < 21; i++)
                {
                    string id = "extra_" + i;
                    var extra = Object.Instantiate(authored, group, false);
                    extra.name = "Cheat_" + id;
                    entries.Add(new CheatRow { id = id, action = CheatAction.AddAllCurrencies, amount = 1, enabled = true });
                    bindings.Add(new CheatButtonBinding { id = id, button = extra });
                }
                int count = root.GetComponentsInChildren<Transform>(true).Length;
                LogAssert.Expect(LogType.Warning, "Cheat table row has no scene button: unplaced");
                menu.Toggle();
                var buttons = root.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Cheat_")).ToArray();
                Assert.That(buttons.Length, Is.EqualTo(entries.Count(row => row.enabled) - 1));
                Assert.That(root.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(count));
                Assert.That(label.text, Is.EqualTo("씬에서 직접 지정한 문구"));
                Assert.That(buttons.Any(b => b.name == "Cheat_clear_currencies"), Is.False);
                Click("grant_currencies");
                Assert.That(progression.GetResearchGemstoneBalance(0), Is.EqualTo(148));
                Assert.That(progression.TraitCards.Points, Is.EqualTo(127));
                Assert.That(progression.TryChangeCurrenciesForTesting(long.MaxValue, false), Is.True);
                Assert.That(progression.TryChangeCurrenciesForTesting(1, false), Is.True);
                Assert.That(progression.TraitCards.Points, Is.EqualTo(long.MaxValue));
                Assert.That(Enumerable.Range(0, 6).Select(progression.GetResearchGemstoneBalance), Is.All.EqualTo(long.MaxValue));
                var scroll = root.GetComponentInChildren<ScrollRect>();
                Assert.That(scroll, Is.Not.Null);
                Canvas.ForceUpdateCanvases();
                yield return null;
                Assert.That(scroll.content.GetComponent<ContentSizeFitter>(), Is.Not.Null);
                Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
                scroll.verticalNormalizedPosition = 0;
                yield return null;
                Assert.That(scroll.verticalNormalizedPosition, Is.LessThan(.01f));
            }
            finally { Object.Destroy(asset); }
        }

        private void Click(string id)
        {
            var button = root.GetComponentsInChildren<Button>().Single(b => b.name == "Cheat_" + id);
            button.onClick.Invoke();
        }

        private IEnumerator PressEquals() => PressKey(UnityEngine.InputSystem.Key.Equals);

        private IEnumerator PressKey(UnityEngine.InputSystem.Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private IEnumerator LoadMain()
        {
            scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return BindMain();
        }

        private IEnumerator BindMain()
        {
            yield return null;
            yield return null;
            menu = Find<CheatMenuController>();
            progression = Find<TraitScreenController>();
            map = Find<ResearchTestMap>();
            root = Find<ProgressionTopMenu>().transform.Find("Cheat_Canvas").gameObject;
            yield return null;
        }

        private T Find<T>() where T : Component => scene.GetRootGameObjects()
            .SelectMany(obj => obj.GetComponentsInChildren<T>(true)).Single();
    }
}
#endif
