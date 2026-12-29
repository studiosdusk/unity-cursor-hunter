using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class PetCollectionPlayModeTests : ResearchStartFixture
    {
        private const string Main = "Assets/CursorHunter/App/Scenes/Main.unity";
        private const string Key = "cursor_hunter.progression.v1";
        private readonly Dictionary<string, string> backups = new Dictionary<string, string>();
        private Scene scene;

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
            yield return Close();
            foreach (var entry in backups)
                if (entry.Value == null) PlayerPrefs.DeleteKey(entry.Key); else PlayerPrefs.SetString(entry.Key, entry.Value);
            PlayerPrefs.Save();
        }

        private IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(Main, LoadSceneMode.Additive);
            scene = SceneManager.GetSceneByPath(Main);
            yield return null;
#if UNITY_EDITOR
            typeof(HuntManager).GetField("_ignoreFocusPauseForAutomatedPlayModeTest", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(Find<HuntManager>(), true);
#endif
        }

        private IEnumerator Close()
        {
            if (!scene.IsValid() || !scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Pet test teardown");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private T Find<T>() where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        [UnityTest]
        public IEnumerator LegacyPiggyLimitIsIgnoredAndSettlementRetriesPayOnce()
        {
            var profile = new TraitProgressionStore.SaveData
            {
                version = 18, highestBossStageCleared = 2, highestBossRewarded = 2, bossPoints = 2,
                hasNewTraitCardProgress = true, newTraitCards = new TraitCardProgressData
                    { ownedIds = new List<string> { "trait_card.piggy_bank" } },
                piggyBank = new TraitProgressionStore.PiggyBankSaveData { paidCount = 10 }
            };
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(profile));
            yield return Load();
            var state = Find<TraitScreenController>();
            var bank = TraitCardCombatLoadout.Capture(state).Effects.OfType<PiggyBankTraitSnapshot>().Single();
            Assert.That(PiggyBankPayout.TryCreate(bank, new Dictionary<string, long> { ["gem.garnet"] = 10 }, out var bonus), Is.True);
            var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, "", 1, 15);
            var payout = new RunResult(request, RunEndReason.TimeExpired, RunSettlementPolicy.Eligible,
                15f, 100, 15L, 100L, new[] { new ResourceRewardSnapshot("gem.garnet", 15) }, null, piggyBank: bonus);
            long before = state.GetResearchGemstoneBalance(0);
            string save = PlayerPrefs.GetString(Key);
            PlayerPrefs.SetString(Key, "{\"version\":999}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            Assert.That(state.GrantSettledRun(payout), Is.False);
            Assert.That(state.GetResearchGemstoneBalance(0), Is.EqualTo(before));
            PlayerPrefs.SetString(Key, save);
            Assert.That(state.GrantSettledRun(payout), Is.True);
            Assert.That(state.GrantSettledRun(payout), Is.True);
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.GrantSettledRun(payout), Is.True);
            Assert.That(state.GetResearchGemstoneBalance(0), Is.EqualTo(before + 15));
            Assert.That(TraitCardCombatLoadout.Capture(state).Effects.OfType<PiggyBankTraitSnapshot>()
                .Single().IsValid, Is.True);
            Assert.That(state.ExperiencePoints, Is.Zero);
            Assert.That(state.BossPoints, Is.EqualTo(2));
            yield return Close();
        }

        [UnityTest]
        public IEnumerator PiggyBankBurstsAtHundredthKillWithoutHoldingResultsOrDoublePaying()
        {
            Assert.That(TraitProgressionStore.Save(123, new long[] { 123 }, null, null, null,
                newTraitCards: new TraitCardProgressData { ownedIds = new List<string> { "trait_card.piggy_bank" } }), Is.True);
            yield return Load();
            var state = Find<TraitScreenController>();
            var hunt = Find<HuntManager>();
            typeof(HuntManager).GetField("playEntranceSequence", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(hunt, false);
            long before = state.GetResearchGemstoneBalance(0);
            var combat = Find<CombatRunController>();
            var result = Find<BattleResultPresentation>();
            var collection = Find<GemstoneCollectionController>();
            hunt.BeginPrototypeRun();
            var target = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .First(t => t.IsActive && t.RunId == combat.CurrentRunId && string.IsNullOrEmpty(t.CarriedRelicId) &&
                    (t.GarnetReward > 0 || t.BonusDropCurrencyId == "gem.garnet"));
            Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, target, target.CurrentHealth), Is.True);
            for (int i = 1; i < 100; i++)
            {
                var victim = new GameObject("Stump");
                victim.transform.SetParent(combat.transform);
                var monster = victim.AddComponent<MonsterCombatTarget>();
                monster.Initialize(new SpawnSnapshot("monster.01", "test", 1, 1, 1, 1, 7), combat.CurrentRunId);
                Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, monster, 10), Is.True);
            }
            Assert.That(combat.DefeatedCount, Is.EqualTo(100));
            long total = combat.GarnetEarned;
            Assert.That(total, Is.Positive);
            var pig = Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(i => i.name == "PiggyBank");
            Assert.That(combat.IsRunning, Is.True);
            Assert.That(pig.gameObject.activeInHierarchy, Is.True);
            Assert.That(collection.WaitingForPiggyBurst, Is.True);
            Assert.That(result.IsVisible, Is.False);
            combat.AdvanceTime(30f);
            Assert.That(state.GetResearchGemstoneBalance(0), Is.EqualTo(before + total));
            Assert.That(result.IsVisible, Is.True, "An active bank must not delay the usual result.");
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((pig.gameObject.activeInHierarchy || collection.IsFinishing) && Time.realtimeSinceStartup < deadline)
                yield return null;
            while (!result.IsReady && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(result.IsReady, Is.True);
            Assert.That(collection.Shown("gem.garnet"), Is.EqualTo(total));
            Assert.That(pig.gameObject.activeInHierarchy, Is.False);
            Assert.That(GameObject.Find("Reward_garnet").transform.Find("Amount").GetComponent<TMP_Text>().text,
                Is.EqualTo("+" + CompactAmount.Format(total)));
            Assert.That(state.GetResearchGemstoneBalance(0), Is.EqualTo(before + total));
        }

        [UnityTest]
        public IEnumerator MenuBulbsTrackOtherTabsWhileResearchIsHidden()
        {
            var rabbit = PetDefinition.Catalog[0];
            long balance = rabbit.price[0];
            var data = new TraitProgressionStore.SaveData
            {
                version = 19, highestBossStageCleared = 2, highestBossRewarded = 2, bossPoints = 2,
                experiencePoints = ProgressionLevelCurve.TotalExperienceForLevel(2),
                garnetBalance = balance, gemstoneBalances = new List<long> { balance, 0, 0, 0, 0, 0 },
                hasNewTraitCardProgress = true, newTraitCards = new TraitCardProgressData { points = 1 },
                ownedRelicIds = new List<string> { RelicInformation.RainbowFeatherId },
                unseenRelicIds = new List<string> { RelicInformation.RainbowFeatherId }
            };
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
            yield return Load();
            var menu = Find<ProgressionTopMenu>();
            var state = Find<TraitScreenController>();
            menu.ShowPets();
            yield return null;
            bool Lit(string field)
            {
                var button = (Button)typeof(ProgressionTopMenu).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(menu);
                var icon = button.transform.Find("Available").GetComponent<Image>();
                return icon.isActiveAndEnabled && icon.sprite != null && !icon.raycastTarget;
            }
            foreach (string tab in new[] { "researchButton", "relicButton", "talentButton", "petButton", "worldButton" })
                Assert.That(Lit(tab), Is.True, tab);
            Assert.That(state.TryPurchasePet(rabbit), Is.True);
            yield return null;
            Assert.That(Lit("researchButton") || Lit("petButton"), Is.False);
            Assert.That(Lit("worldButton") && Lit("relicButton") && Lit("talentButton"), Is.True);
            Assert.That(state.TryChooseStage(state.WorldStages[1], true), Is.True);
            yield return null;
            Assert.That(Lit("worldButton"), Is.False);
            Assert.That(state.MarkRelicSeen(RelicInformation.RainbowFeatherId), Is.True);
            yield return null;
            Assert.That(Lit("relicButton"), Is.False);
            Assert.That(Lit("talentButton"), Is.True);
        }

        [UnityTest]
        public IEnumerator AllFourteenCardsFromLevelPointsAndNotifications()
        {
            yield return Load();
            var state = Find<TraitScreenController>();
            var menu = Find<ProgressionTopMenu>();
            bool Hint(string field)
            {
                var button = (Button)typeof(ProgressionTopMenu).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(menu);
                return button.transform.Find("Available").gameObject.activeSelf;
            }
            Assert.That(state.GrantRunRewards(null, new[] { RelicInformation.RainbowFeatherId },
                ProgressionLevelCurve.TotalExperienceForLevel(106)), Is.True);
            yield return null;
            Assert.That(state.PlayerLevel, Is.EqualTo(106));
            Assert.That(Hint("relicButton") && Hint("talentButton"), Is.True);
            Assert.That(state.MarkRelicSeen(RelicInformation.RainbowFeatherId), Is.True);
            var draft = state.TraitCards;
            Assert.That(draft.Points, Is.EqualTo(105));
            Assert.That(state.PrepareTraitCards(), Is.True);
            for (int i = 1; i <= 14; i++)
            {
                Assert.That(draft.RevealCost, Is.EqualTo(i));
                Assert.That(state.RevealTraitCards(), Is.True);
                Assert.That(draft.CandidateIds.Count, Is.EqualTo(Mathf.Min(3, 15 - i)));
                Assert.That(state.SelectTraitCard(draft.CandidateIds[0]), Is.True);
            }
            Assert.That(draft.Points, Is.Zero);
            Assert.That(draft.Complete, Is.True);
            yield return null;
            Assert.That(Hint("relicButton") || Hint("talentButton"), Is.False);
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.TraitCards.Complete, Is.True);
            Assert.That(state.TraitCards.Points, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ThirdCompletedFieldGuaranteesOneUnownedCarrierAcrossReloads()
        {
            yield return Load();
            var state = Find<TraitScreenController>();
            RunResult Field() => new RunResult(
                new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, "", 42, 15),
                RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, 15, 0, 0, 0);
            Assert.That(state.GrantRunRewards(null, new[] { RelicInformation.RainbowFeatherId }), Is.True);
            var first = Field();
            Assert.That(state.GrantSettledRun(first), Is.True);
            Assert.That(state.GrantSettledRun(first), Is.True);
            var exit = new RunResult(new RunRequest("aborted-field", 15), RunEndReason.UserExit,
                RunSettlementPolicy.Discard, 1, 0, 0, 0);
            Assert.That(state.GrantSettledRun(exit), Is.False);
            Assert.That(state.IsThirdFieldRun, Is.False);
            var second = Field();
            string saved = PlayerPrefs.GetString(Key);
            PlayerPrefs.SetString(Key, "{\"version\":999}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            Assert.That(state.GrantSettledRun(second), Is.False);
            Assert.That(state.IsThirdFieldRun, Is.False);
            PlayerPrefs.SetString(Key, saved);
            Assert.That(state.GrantSettledRun(second), Is.True);
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.IsThirdFieldRun, Is.True);
            var hunt = Find<HuntManager>();
            typeof(HuntManager).GetField("playEntranceSequence", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(hunt, false);
            hunt.BeginPrototypeRun();
            var combat = Find<CombatRunController>();
            MonsterCombatTarget[] Carriers() => Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .Where(t => t.IsActive && t.RunId == combat.CurrentRunId && !string.IsNullOrEmpty(t.CarriedRelicId)).ToArray();
            var carrier = Carriers().Single();
            carrier.GetComponent<MonsterSpawnPresentation>().Advance(MonsterSpawnPresentation.PopupSeconds);
            var icon = carrier.GetComponentsInChildren<SpriteRenderer>(true).Single(s => s.name == "CarriedRelic");
            Assert.That(carrier.TryGetHitEffectBounds(out Bounds body), Is.True);
            float originalSize = Mathf.Clamp(Mathf.Min(body.size.x, body.size.y) * .52f, .26f, .85f);
            float iconSize = Mathf.Max(icon.sprite.bounds.size.x, icon.sprite.bounds.size.y) * Mathf.Abs(icon.transform.lossyScale.x);
            Assert.That(iconSize, Is.EqualTo(originalSize * 1.5f).Within(.001f));
            string id = carrier.CarriedRelicId;
            Assert.That(state.OwnsRelic(id), Is.False);
            Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, carrier, 5000), Is.True);
            combat.AdvanceTime(4f);
            Assert.That(Carriers(), Is.Empty);
            combat.AdvanceTime(15f);
            Assert.That(state.OwnsRelic(id), Is.True);
            Assert.That(state.IsThirdFieldRun, Is.False);
        }

        [UnityTest]
        public IEnumerator EarlyCarriersCancelThirdFieldGuaranteeEvenWhenUnclaimed()
        {
            for (int appeared = 1; appeared <= 2; appeared++)
            {
                PlayerPrefs.DeleteKey(Key);
                yield return Load();
                var state = Find<TraitScreenController>();
                for (int field = 1; field <= 2; field++)
                {
                    var result = new RunResult(
                        new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, "", 42, 15),
                        RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, 15, 0, 0, 0, null,
                        field == appeared && appeared == 2 ? new[] { RelicInformation.RainbowFeatherId } : null,
                        relicCarrierSpawned: field == appeared);
                    Assert.That(state.GrantSettledRun(result), Is.True);
                }
                yield return Close();
                yield return Load();
                state = Find<TraitScreenController>();
                Assert.That(state.IsThirdFieldRun, Is.True);
                Assert.That(state.ShouldGuaranteeIntroRelic, Is.False);
                Assert.That(state.OwnsRelic(RelicInformation.RainbowFeatherId), Is.EqualTo(appeared == 2));
                yield return Close();
            }
        }

        [UnityTest]
        public IEnumerator EmptyFieldResultsCountButFullRelicCollectionHasNoCarrier()
        {
            yield return Load();
            var state = Find<TraitScreenController>();
            var ids = Resources.LoadAll<RelicDefinition>(RelicDefinitionResources.ResourcePath)
                .Select(x => x.stableId).ToArray();
            Assert.That(ids, Has.Length.EqualTo(RelicDefinitionResources.ExpectedCount));
            Assert.That(state.GrantRunRewards(null, ids), Is.True);
            var hunt = Find<HuntManager>();
            var combat = Find<CombatRunController>();
            typeof(HuntManager).GetField("playEntranceSequence", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(hunt, false);
            for (int i = 0; i < 2; i++)
            {
                hunt.BeginPrototypeRun();
                combat.AdvanceTime(combat.RemainingSeconds);
                hunt.ResetPrototypeRun();
            }
            Assert.That(state.IsThirdFieldRun, Is.True);
            hunt.BeginPrototypeRun();
            var active = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .Where(t => t.IsActive && t.RunId == combat.CurrentRunId).ToArray();
            Assert.That(active, Is.Not.Empty);
            Assert.That(active.All(t => string.IsNullOrEmpty(t.CarriedRelicId)), Is.True);
            combat.AdvanceTime(combat.RemainingSeconds);
            Assert.That(state.IsThirdFieldRun, Is.False);
        }

        [UnityTest]
        public IEnumerator PreviewFloatsAboveAStationaryShadow()
        {
            VisitedTabProfile.Seed(ProgressionTab.Pets);
            yield return Load();
            Find<ProgressionTopMenu>().ShowPets();
            yield return null;
            var gallery = Find<PetCollectionScreen>().transform.Find("Pet gallery");
            var nameRow = (RectTransform)gallery.Find("Name");
            var preview = (RectTransform)gallery.Find("Preview");
            Assert.That(nameRow.anchorMin.y, Is.GreaterThan(preview.anchorMax.y));
            Assert.That(preview.childCount, Is.EqualTo(1));
            var pet = (RectTransform)preview.GetChild(0);
            var rig = pet.GetComponent<Spine.Unity.SkeletonGraphic>();
            Assert.That(rig.material.shader.name, Is.EqualTo("CursorHunter/UI/Pet Preview"));
            Assert.That(rig.material.shader.isSupported, Is.True);
            // A setup-pose reset used to bring back a second shadow attached to the floating pet.
            rig.Skeleton.SetupPose();
            var shadow = gallery.Find("Ground shadow").GetComponent<Image>();
            Assert.That(shadow.sprite, Is.Not.Null);
            var ground = shadow.rectTransform.anchoredPosition;
            float low = float.MaxValue, high = float.MinValue;
            float lowWidth = 0f, highWidth = 0f;
            float end = Time.unscaledTime + 2.5f;
            while (Time.unscaledTime < end)
            {
                yield return null;
                float y = pet.anchoredPosition.y;
                var mesh = rig.GetCurrentMesh();
                if (mesh != null && mesh.vertexCount > 0)
                {
                    Vector3 top = pet.TransformPoint(Vector3.up * mesh.bounds.max.y);
                    Assert.That(nameRow.InverseTransformPoint(top).y, Is.LessThan(nameRow.rect.yMin));
                }
                Assert.That(rig.Skeleton.FindSlot("Shadow").AppliedPose.Attachment, Is.Null);
                Assert.That(shadow.rectTransform.anchoredPosition, Is.EqualTo(ground));
                if (y < low)
                {
                    low = y;
                    lowWidth = shadow.transform.localScale.x;
                }
                if (y > high)
                {
                    high = y;
                    highWidth = shadow.transform.localScale.x;
                }
            }
            Assert.That(high - low, Is.GreaterThan(preview.rect.height * .08f));
            Assert.That(highWidth, Is.LessThan(lowWidth));
        }

        [UnityTest]
        public IEnumerator ShopPaysAllGemTypesAndTakesBrowsedOwnedPetToCombat()
        {
            VisitedTabProfile.Seed(ProgressionTab.Pets);
            yield return Load();
            var state = Find<TraitScreenController>();
            var menu = Find<ProgressionTopMenu>();
            var screen = Find<PetCollectionScreen>();
            var pets = PetDefinition.Catalog;
            Assert.That(pets.Count, Is.EqualTo(7));
            Assert.That(pets.Select(p => p.targetCount), Is.EqualTo(Enumerable.Range(1, 7)));
            Assert.That(pets.Select(p => p.damage), Is.EqualTo(new[] {7, 15, 32, 58, 100, 165, 270000}));
            Assert.That(pets.Select(p => p.moveSpeed), Is.EqualTo(new[] {6f, 8.5f, 11.5f, 15.5f, 20f, 26f, 48f}));
            Assert.That(pets.Select(p => p.attackInterval), Is.EqualTo(new[] {1.25f, 1.1f, 1f, .9f, .8f, .7f, .4f}));
            Assert.That(pets.Where(p => p.price.Length >= 4).Select(p => p.price[3]),
                Is.EqualTo(new long[] { 25, 163, 450 }));
            for (int i = 1; i < 6; i++)
                for (int tier = 0; tier < i; tier++)
                    Assert.That(pets[i].price[tier], Is.GreaterThan(pets[i - 1].price[tier]));
            Assert.That(pets.Select(p => p.price.Length), Is.EqualTo(new[] {1, 2, 3, 4, 5, 6, 0}));
            Assert.That(state.EquippedPet, Is.Null);
            Assert.That(state.TryPurchasePet(pets[6]), Is.False);
            Assert.That(state.TryResearchDragonEgg(), Is.False);
            var petTab = menu.transform.Find("TopMenu/Menus/Button_MainMenu/Button_Pets").GetComponent<Button>();
            Assert.That(petTab.isActiveAndEnabled, Is.True);
            var bulbs = menu.transform.Find("TopMenu").GetComponentsInChildren<Image>(true)
                .Where(x => x.name == "Available").ToArray();
            Assert.That(bulbs.Length, Is.EqualTo(5));
            Assert.That(bulbs.All(x => x.sprite != null && !x.raycastTarget), Is.True);
            foreach (var bulb in bulbs)
            {
                var left = (RectTransform)bulb.transform.parent.Find("Icon");
                Assert.That(left, Is.Not.Null, bulb.transform.parent.name);
                var right = bulb.rectTransform;
                Assert.That(Vector2.Scale(right.rect.size, right.localScale),
                    Is.EqualTo(Vector2.Scale(left.rect.size, left.localScale) * .5f));
                Assert.That(right.anchoredPosition, Is.EqualTo(new Vector2(-left.anchoredPosition.x, left.anchoredPosition.y)));
            }
            var petHint = petTab.transform.Find("Available").gameObject;
            ClickAt(petTab, (RectTransform)petTab.transform);
            yield return null;
            Assert.That(screen.isActiveAndEnabled, Is.True);
            var gallery = screen.transform.Find("Pet gallery");
            Assert.That(gallery.GetComponent<Graphic>(), Is.Null);
            var preview = gallery.Find("Preview");

            Assert.That(state.TryChangeCurrenciesForTesting(0, true), Is.True);
            yield return null;
            Assert.That(petHint.activeSelf, Is.False);
            var next = gallery.Find("Next pet").GetComponent<Button>();
            var previous = gallery.Find("Previous pet").GetComponent<Button>();
            var details = screen.transform.Find("Pet details");
            var action = details.Find("Pet action").GetComponent<Button>();
            var padlock = details.Find("Icon_Lock").GetComponent<Image>();
            var name = gallery.Find("Name").GetComponent<TMP_Text>();
            Assert.That(name.text, Is.EqualTo(pets[0].DisplayName));
            var relicSlot = Object.FindFirstObjectByType<ArtifactRelicSlot>(FindObjectsInactive.Include);
            Assert.That(padlock.sprite, Is.Not.Null);
            Assert.That(padlock.sprite, Is.SameAs(relicSlot.transform.Find("Icon_Lock").GetComponent<Image>().sprite));
            Assert.That(padlock.isActiveAndEnabled, Is.False, "Insufficient gems do not hide the next offer.");
            foreach (var button in new[] { previous, next })
                Assert.That(button.GetComponent<Image>().color.a, Is.Zero, button.name);
            Assert.That(action.image.sprite, Is.Not.Null);
            Assert.That(action.image.color.a, Is.EqualTo(1f));
            Assert.That(action.image.rectTransform.anchorMax.y, Is.LessThan(.5f));
            Assert.That(action.interactable, Is.False);
            var firstPrice = action.GetComponentsInChildren<TextMeshProUGUI>().Single();
            Assert.That(firstPrice.name, Is.EqualTo("Amount"));
            Assert.That(firstPrice.color, Is.EqualTo(new Color(1f, .71f, .64f)), "Missing gems stay coral.");
            ClickAt(action, firstPrice.rectTransform);
            Assert.That(state.OwnsPet(pets[0].stableId), Is.False);
            Assert.That(menu.transform.Find("PetDiscoveryCelebration"), Is.Null);
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black));
            Assert.That(state.TryChangeCurrenciesForTesting(1000000, false), Is.True);
            yield return null;
            Assert.That(petHint.activeSelf, Is.True);
            ClickAt(next, (RectTransform)next.transform);
            Assert.That(state.EquippedPet, Is.Null);
            Assert.That(action.interactable, Is.False);
            Assert.That(padlock.isActiveAndEnabled, Is.True);
            Assert.That(name.text, Is.EqualTo("XXX"));
            Assert.That(details.GetComponentsInChildren<TMP_Text>(), Is.Empty);
            Assert.That(details.GetComponentsInChildren<Button>(), Is.Empty);
            Assert.That(previous.interactable, Is.True);
            ClickAt(previous, (RectTransform)previous.transform);
            var gems = GemstoneIconCatalog.LoadDefault();
            for (int i = 0; i < 6; i++)
            {
                if (i > 0)
                {
                    next.onClick.Invoke();
                    Assert.That(state.EquippedPet, Is.SameAs(pets[i - 1]));
                }
                if (i == 1)
                {
                    menu.ShowResearch();
                    yield return null;
                    menu.ShowPets();
                    Assert.That(name.text, Is.EqualTo(pets[1].DisplayName));
                    Assert.That(state.EquippedPet, Is.SameAs(pets[0]));
                }
                // Allow the reactivated purchase row to register for pointer hits.
                yield return null;
                Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black), pets[i].name);
                long[] before = Enumerable.Range(0, 6).Select(index => state.GetResearchGemstoneBalance(index)).ToArray();
                Assert.That(padlock.isActiveAndEnabled, Is.False);
                Assert.That(name.text, Is.EqualTo(pets[i].DisplayName));
                Assert.That(action.isActiveAndEnabled, Is.True);
                Assert.That(action.interactable, Is.True, pets[i].name);
                var prices = action.GetComponentsInChildren<TextMeshProUGUI>();
                Assert.That(prices.All(label => label.name == "Amount"), Is.True);
                Assert.That(prices.Length, Is.EqualTo(pets[i].price.Length));
                Canvas.ForceUpdateCanvases();
                foreach (var price in prices)
                {
                    price.ForceMeshUpdate();
                    Assert.That(price.isTextOverflowing || price.isTextTruncated, Is.False, price.text);
                    Assert.That(price.color, Is.EqualTo(new Color(.08f, .16f, .25f, .96f)), price.text);
                    if (LocalizedTypography.UsesKoreanTheme)
                        Assert.That(price.fontSharedMaterial, Is.SameAs(LocalizedTypography.Settings.koreanUiFont.material));
                }
                for (int gem = 0; gem < prices.Length; gem++)
                {
                    Assert.That(prices[gem].text, Is.EqualTo(CompactAmount.Format(pets[i].price[gem])));
                    Assert.That(prices[gem].transform.parent.Find("Gem").GetComponent<Image>().sprite,
                        Is.SameAs(gems.GetIcon(PetDefinition.Currencies[gem])));
                }
                ClickAt(action, prices[prices.Length - 1].rectTransform);
                var popup = menu.transform.Find("PetDiscoveryCelebration");
                Assert.That(popup, Is.Not.Null, pets[i].name);
                Assert.That(gallery.gameObject.activeSelf, Is.False);
                var panel = popup.Find("PetDiscoveryPanel");
                Assert.That(panel.Find("Name").GetComponent<TMP_Text>().text, Is.EqualTo(pets[i].DisplayName));
                Assert.That(panel.Find("PetHalo").GetComponent<Image>().sprite, Is.Not.Null);
                var award = panel.Find("PetAward").GetComponentInChildren<Spine.Unity.SkeletonGraphic>();
                Assert.That(award.SkeletonDataAsset, Is.SameAs(pets[i].skeleton));
                Assert.That(award.color, Is.EqualTo(Color.white));
                var confirm = panel.Find("PetDiscoveryConfirm").GetComponent<Button>();
                Assert.That(confirm.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(LocalizationCatalog.Get("ui.result.confirm", "확인")));
                // Let Unity register the new graphics before clicking during the intro.
                yield return new WaitForSecondsRealtime(i == 0 ? .6f : .08f);
                var awardName = (RectTransform)panel.Find("Name");
                Vector3 top = award.rectTransform.TransformPoint(Vector3.up * award.GetCurrentMesh().bounds.max.y);
                Assert.That(awardName.InverseTransformPoint(top).y, Is.LessThan(awardName.rect.yMin), pets[i].name);
                if (i == 0)
                {
                    Assert.That(popup.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
                    Assert.That(panel.Find("PetDiscoveryRays").localEulerAngles.z, Is.GreaterThan(0f));
                    Assert.That(award.Skeleton.FindSlot("Shadow").AppliedPose.Attachment, Is.Null);
                    Assert.That(HitAt((RectTransform)petTab.transform), Is.SameAs(popup.gameObject));
                    Assert.That(HitAt((RectTransform)action.transform), Is.SameAs(popup.gameObject));
                }
                Assert.That(state.EquippedPet, Is.SameAs(pets[i]));
                ClickAt(confirm, (RectTransform)confirm.transform);
                Assert.That(popup.gameObject.activeSelf, Is.False);
                Assert.That(screen.isActiveAndEnabled && gallery.gameObject.activeInHierarchy, Is.True);
                yield return null;
                Assert.That(menu.transform.Find("PetDiscoveryCelebration"), Is.Null);
                Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white), pets[i].name);
                AssertStatsOnly(details);
                Assert.That(state.EquippedPet, Is.SameAs(pets[i]));
                Assert.That(state.TryPurchasePet(pets[i]), Is.False);
                for (int gem = 0; gem < 6; gem++)
                    Assert.That(state.GetResearchGemstoneBalance(gem), Is.EqualTo(before[gem] - (gem <= i ? pets[i].price[gem] : 0)));
            }
            next.onClick.Invoke();
            Assert.That(state.EquippedPet, Is.SameAs(pets[5]));
            Assert.That(name.text, Is.EqualTo("XXX"));
            Assert.That(preview.gameObject.activeSelf, Is.True, "Unhatched dragon silhouette");
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black));
            Assert.That(padlock.isActiveAndEnabled, Is.True);
            Assert.That(details.Find("Stats").gameObject.activeSelf, Is.False);
            Assert.That(action.GetComponentsInChildren<TextMeshProUGUI>().Any(label => label.name == "Amount"), Is.False);
            for (int i = 0; i < 6; i++) previous.onClick.Invoke();
            Assert.That(menu.transform.Find("PetDiscoveryCelebration"), Is.Null);
            Assert.That(state.EquippedPet, Is.SameAs(pets[0]));
            Assert.That(name.text, Is.EqualTo(pets[0].DisplayName));
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white));
            AssertStatsOnly(details);
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.EquippedPet.stableId, Is.EqualTo("pet.bunny"));
            var combat = Find<CombatRunController>();
            long petDamage = 0;
            combat.DamageApplied += hit => { if (hit.Source == CombatDamageSource.Skill) petDamage += hit.EffectiveDamage; };
            Find<HuntManager>().BeginPrototypeRun();
            yield return null;
            Assert.That(combat.IsRunActive, Is.True);
            var companion = Object.FindFirstObjectByType<PetSkillController>();
            Assert.That(companion.name, Is.EqualTo("pet.bunny"));
            float deadline = Time.realtimeSinceStartup + 22f;
            while (petDamage == 0 && combat.IsRunActive && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(petDamage, Is.GreaterThan(0), "The equipped melee companion hit a field target.");
        }

        private static void AssertStatsOnly(Transform details)
        {
            Assert.That(details.GetComponentsInChildren<TMP_Text>().Select(t => t.name),
                Is.EquivalentTo(new[] { "Stats heading", "Attack label", "Attack", "Speed label", "Attack speed",
                    "Targets label", "Targets", "Movement label", "Movement" }));
            Assert.That(details.GetComponentsInChildren<Button>(), Is.Empty);
            Assert.That(details.Find("Icon_Lock").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator PetRingPausesWithCombatAndIsReusedOnRestart()
        {
            var bunny = PetDefinition.Catalog[0];
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(new TraitProgressionStore.SaveData
            {
                version = 17, ownedPets = new List<string> { bunny.stableId }, equippedPet = bunny.stableId
            }));
            yield return Load();
            var hunt = Find<HuntManager>();
            var combat = Find<CombatRunController>();
            var companion = Find<PetSkillController>();
            typeof(HuntManager).GetField("playEntranceSequence", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(hunt, false);
            var anchor = companion.transform.Find("PetRoot");
            var rings = anchor.GetComponentsInChildren<ParticleSystem>(true);
            Assert.That(rings.Length, Is.EqualTo(PetDefinition.Catalog.Count));
            Assert.That(rings.Any(r => r.gameObject.activeInHierarchy), Is.False);
            var ring = anchor.Find(bunny.combatVisualPrefab.name).GetComponentInChildren<ParticleSystem>(true);
            for (int run = 0; run < 2; run++)
            {
                hunt.BeginPrototypeRun();
                yield return null;
                yield return null;
                Assert.That(anchor.GetComponentsInChildren<ParticleSystem>().Single(), Is.SameAs(ring));
                Assert.That(ring.isPlaying, Is.True);
                Assert.That(combat.PauseRun(), Is.True);
                yield return null;
                Assert.That(ring.isPaused, Is.True);
                Assert.That(combat.ResumeRun(), Is.True);
                yield return null;
                Assert.That(ring.isPlaying, Is.True);
                hunt.ResetPrototypeRun();
                yield return null;
                Assert.That(rings.Any(r => r.gameObject.activeInHierarchy), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator DragonBlinkLeavesTwoAnimatedPortalsAndClearsThemOnExit()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(new TraitProgressionStore.SaveData
            {
                version = 20, eggBroken = true, eggResearched = true, equippedPet = PetDefinition.DragonId,
                ownedPets = PetDefinition.Catalog.Select(p => p.stableId).ToList()
            }));
            yield return Load();
            var hunt = Find<HuntManager>();
            var combat = Find<CombatRunController>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(HuntManager).GetField("playEntranceSequence", flags).SetValue(hunt, false);
            hunt.BeginPrototypeRun();
            var pet = Find<PetSkillController>();
            var blink = pet.transform.Find("Blink");
            var portals = blink.GetComponentsInChildren<SpriteRenderer>(true);
            var anchor = pet.transform.Find("PetRoot");
            var tick = typeof(PetSkillController).GetMethod("LateUpdate", flags);
            var target = new GameObject("Blink target");
            try
            {
                target.AddComponent<CircleCollider2D>().radius = .1f;
                var monster = target.AddComponent<MonsterCombatTarget>();
                monster.EnsureCombatCollider();
                monster.Initialize(new SpawnSnapshot("test.blink", "test.blink", 50, 1, 1, 1, 0), combat.CurrentRunId);
                var start = new Vector3(40, 40, 0);
                typeof(PetSkillController).GetField("_spawnPosition", flags).SetValue(pet, start);
                tick.Invoke(pet, null);
                var active = portals.Where(p => p.enabled && p.gameObject.activeInHierarchy).ToArray();
                Assert.That(active.Length, Is.EqualTo(2));
                Assert.That(active[0].transform.position, Is.EqualTo(start));
                Assert.That((Vector2)active[1].transform.position, Is.EqualTo((Vector2)anchor.position));
                Assert.That(active[0].sprite.texture.name, Is.EqualTo("Teleport_blue_SpriteSheet"));
                var original = active[0].sprite;
                combat.AdvanceTime(.04f);
                tick.Invoke(pet, null);
                Assert.That(active[0].sprite, Is.Not.SameAs(original));
                Assert.That(combat.PauseRun(), Is.True);
                var paused = active[0].sprite;
                yield return null;
                Assert.That(active[0].sprite, Is.SameAs(paused));
                combat.ResumeRun();
                hunt.ResetPrototypeRun();
                Assert.That(blink.gameObject.activeSelf, Is.False);
            }
            finally
            {
                Object.Destroy(target);
            }
        }

        [UnityTest]
        public IEnumerator CompanionHitsDistinctTargetsInRangeAndUsesPlayerCriticalChance()
        {
            var catalog = PetDefinition.Catalog;
            var save = new TraitProgressionStore.SaveData
            {
                version = 17,
                ownedPets = catalog.Select(p => p.stableId).ToList(),
                equippedPet = catalog[0].stableId,
                ownedRelicIds = new List<string> { "relic.thief_shoes" }
            };
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(save));
            yield return Load();
            var state = Find<TraitScreenController>();
            var hunt = Find<HuntManager>();
            var combat = Find<CombatRunController>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(HuntManager).GetField("playEntranceSequence", flags).SetValue(hunt, false);
            var existingPet = Find<PetSkillController>();
            var existingObjects = existingPet.GetComponentsInChildren<Transform>(true);
            Assert.That(existingPet.gameObject.activeSelf, Is.False);
            foreach (var definition in catalog)
            {
                Assert.That(state.TryEquipPet(definition), Is.True);
                hunt.BeginPrototypeRun();
                var pet = Object.FindFirstObjectByType<PetSkillController>();
                Assert.That(pet, Is.SameAs(existingPet));
                Assert.That(typeof(PetSkillController).GetField("_teleports", flags).GetValue(pet),
                    Is.EqualTo(definition.teleports));
                var runtime = typeof(PetSkillController).GetField("_runtime", flags).GetValue(pet);
                float interval = (float)runtime.GetType().GetProperty("AttackIntervalSeconds", flags).GetValue(runtime);
                Assert.That(interval, Is.EqualTo(definition.NormalFieldAttackInterval));
                float speed = (float)runtime.GetType().GetProperty("MoveSpeedWorldUnitsPerSecond", flags).GetValue(runtime);
                Assert.That(speed, Is.EqualTo(definition.moveSpeed * 1.3f).Within(.001f));
                var root = (Transform)typeof(PetSkillController).GetField("petRoot", flags).GetValue(pet);
                Assert.That(root.localScale, Is.EqualTo(Vector3.one), definition.name);
                var model = root.Cast<Transform>().Single(child => child.gameObject.activeSelf);
                Assert.That(model.name, Is.EqualTo(definition.combatVisualPrefab.name));
                Assert.That(model.localScale, Is.EqualTo(definition.combatVisualPrefab.transform.localScale));
                model.localScale *= 2f;
                root.position = new Vector3(100, 100);
                var targets = new List<MonsterCombatTarget>();
                try
                {
                    for (int i = 0; i < 9; i++)
                    {
                        var go = new GameObject("Companion target");
                        go.transform.position = root.position + Vector3.right * (i == 8 ? 30f : i * .02f);
                        go.AddComponent<CircleCollider2D>().radius = .005f;
                        var target = go.AddComponent<MonsterCombatTarget>();
                        target.EnsureCombatCollider();
                        target.Initialize(new SpawnSnapshot("test.pet", "test.pet", 5000000, 1, 1, 1, 0), combat.CurrentRunId);
                        targets.Add(target);
                    }
                    var impact = typeof(PetSkillController).GetMethod("ResolveImpact", flags);
                    long criticalDamage = (long)System.Math.Round(definition.damage * 1.5d, System.MidpointRounding.AwayFromZero);
                    foreach (float chance in new[] { 0f, 100f })
                    {
                        typeof(PlayerCombatStatsRuntime).GetField("criticalChancePercent", flags)
                            .SetValue(combat.PlayerCombatStatsRuntime, chance);
                        var before = targets.Select(t => t.CurrentHealth).ToArray();
                        impact.Invoke(pet, new object[] { targets[0], 0f });
                        for (int i = 0; i < targets.Count; i++)
                        {
                            long damage = i < definition.targetCount
                                ? (chance == 0 ? definition.damage : criticalDamage) : 0;
                            Assert.That(before[i] - targets[i].CurrentHealth, Is.EqualTo(damage), definition.name + " " + i);
                        }
                    }
                    foreach (var t in targets.Skip(1)) t.Unregister();
                    long remaining = targets[0].CurrentHealth;
                    impact.Invoke(pet, new object[] { targets[0], 1f });
                    Assert.That(remaining - targets[0].CurrentHealth, Is.EqualTo(criticalDamage));
                    // A larger model must not increase the primary hit radius.
                    float reach = definition.CreateCombatSnapshot(normalField: true).AttackRange * combat.SpatialSkillScale * definition.hitRangeMultiplier;
                    targets[0].transform.position = root.position + Vector3.right * (reach * 1.2f);
                    remaining = targets[0].CurrentHealth;
                    impact.Invoke(pet, new object[] { targets[0], 2f });
                    Assert.That(targets[0].CurrentHealth, Is.EqualTo(remaining), definition.name);
                }
                finally
                {
                    model.localScale = definition.combatVisualPrefab.transform.localScale;
                    foreach (var t in targets) { t.Unregister(); Object.Destroy(t.gameObject); }
                    hunt.ResetPrototypeRun();
                }
                yield return null;
                Assert.That(pet.gameObject.activeSelf, Is.False);
                Assert.That(model.gameObject.activeSelf, Is.False);
                CollectionAssert.AreEquivalent(existingObjects, pet.GetComponentsInChildren<Transform>(true));
            }
        }

        [UnityTest]
        public IEnumerator EggPriceRejectsShortWalletAndRollsBackFailureWithBookDiscount()
        {
            yield return Load();
            var map = Find<ResearchTestMap>();
            Assert.That(map.TryGetLayoutFingerprint(out var layout), Is.True);
            long[] costs = { 677040, 664950, 211575, 193440, 82212, 30225 };
            var data = new TraitProgressionStore.SaveData
            {
                version = 17, researchLayoutFingerprint = layout,
                researchRanks = map.nodes.Select(n => new TraitProgressionStore.ResearchRankEntry
                    { placementId = n.placementId, rank = n.definition.MaxRank }).ToList(),
                ownedPets = PetDefinition.Catalog.Take(6).Select(p => p.stableId).ToList(),
                ownedRelicIds = new List<string> { "relic.ancient_book" }
            };
            yield return Close();
            for (int missing = 0; missing <= 6; missing++)
            {
                data.gemstoneBalances = costs.ToList();
                if (missing < 6) data.gemstoneBalances[missing]--;
                data.garnetBalance = data.gemstoneBalances[0];
                PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
                yield return Load();
                var state = Find<TraitScreenController>();
                Assert.That(state.AllResearchMastered && state.AllShopPetsOwned, Is.True);
                if (missing == 6) PlayerPrefs.SetString(Key, "{\"version\":999}");
                Assert.That(state.TryResearchDragonEgg(), Is.False);
                Assert.That(state.HasFieldEgg, Is.False);
                for (int i = 0; i < 6; i++)
                    Assert.That(state.GetResearchGemstoneBalance(i), Is.EqualTo(data.gemstoneBalances[i]));
                if (missing == 6)
                {
                    PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
                    Assert.That(state.TryResearchDragonEgg(), Is.True);
                    for (int i = 0; i < 6; i++) Assert.That(state.GetResearchGemstoneBalance(i), Is.Zero);
                    Assert.That(state.TryResearchDragonEgg(), Is.False);
                }
                yield return Close();
            }
        }

        [UnityTest]
        public IEnumerator PendingDragonCreditsAccelerateWhileHeldAndCloseOnlyAfterSaving()
        {
            var profile = new TraitProgressionStore.SaveData
            {
                version = 20, ownedPets = PetDefinition.Catalog.Select(pet => pet.stableId).ToList(),
                equippedPet = PetDefinition.DragonId, dragonCreditsPending = true,
                unlockedTabs = ProgressionTab.Pets, seenTabGuides = ProgressionTab.Pets
            };
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(profile));
            yield return Load();
            var menu = Find<ProgressionTopMenu>();
            var state = Find<TraitScreenController>();
            menu.ShowPets();
            yield return null;
            var ending = menu.transform.Find("EndingCelebration");
            var viewport = (RectTransform)ending.Find("EndingPanel/Credits");
            Assert.That(ending.GetComponent<Image>().color.a, Is.EqualTo(1f));
            Assert.That(ending.Find("EndingPanel/HoldHint"), Is.Null);
            Assert.That(((RectTransform)viewport.parent).rect.size, Is.EqualTo(((RectTransform)menu.transform).rect.size));
            var scroll = (RectTransform)viewport.Find("Scroll");
            var close = ending.Find("EndingClose").GetComponent<Button>();
            var corner = (RectTransform)close.transform;
            Assert.That(corner.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(scroll.rect.height, Is.GreaterThan(viewport.rect.height));
            var lines = scroll.GetComponentsInChildren<TMP_Text>().Select(label => label.text).ToArray();
            Assert.That(lines, Does.Contain("Cursor Hunter"));
            Assert.That(lines, Does.Contain("Dusk Studios"));
            Assert.That(lines.Count(text => text == "DongJunYoung\nKimSeonggi"), Is.EqualTo(7));
            Assert.That(lines, Does.Contain(LocalizationCatalog.Format("ui.pets.credits_copyright", "", 2026, "Dusk Studios")));
            Assert.That(lines.Last(), Is.EqualTo(LocalizationCatalog.Get("ui.pets.thanks", "")));
            float bottom = 0f;
            foreach (RectTransform line in scroll)
            {
                Assert.That(-line.anchoredPosition.y, Is.GreaterThanOrEqualTo(bottom));
                Assert.That(line.rect.height, Is.Positive);
                bottom = -line.anchoredPosition.y + line.rect.height;
            }

            var target = HitAt(viewport);
            var pointer = new PointerEventData(Find<EventSystem>()) { pointerId = 7 };
            var speeds = new float[3];
            for (int i = 0; i < speeds.Length; i++)
            {
                if (i == 1) ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
                if (i == 2) ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerUpHandler);
                float y = scroll.anchoredPosition.y;
                float seconds = 0f;
                while (seconds < .15f)
                {
                    seconds += Mathf.Min(Time.unscaledDeltaTime, .1f);
                    yield return null;
                }
                speeds[i] = (scroll.anchoredPosition.y - y) / seconds;
            }
            Assert.That(speeds[0], Is.Positive);
            Assert.That(speeds[1] / speeds[0], Is.EqualTo(4f).Within(.1f));
            Assert.That(speeds[2] / speeds[0], Is.EqualTo(1f).Within(.1f));

            var language = LocalizationCatalog.Language;
            try
            {
                foreach (var (code, thanks, design, copyright) in new[]
                {
                    ("ko", "함께해 주셔서 감사합니다", "게임 기획", "모든 권리 보유."),
                    ("en", "Thank you for joining us", "Game Design", "All rights reserved."),
                    ("ja", "一緒に遊んでくれてありがとう", "ゲームデザイン", "すべての権利を留保します。")
                })
                {
                    LocalizationCatalog.SetLanguage(code);
                    var translated = viewport.GetComponentsInChildren<TMP_Text>();
                    var thanksLabel = translated.Single(label => label.name == "Thanks");
                    Assert.That(thanksLabel.text, Is.EqualTo(thanks), code);
                    if (code == "ja") Assert.That(thanksLabel.font, Is.SameAs(LocalizedTypography.GetFont(null)));
                    var rendered = translated.Select(label => label.text);
                    Assert.That(rendered, Does.Contain(design), code);
                    Assert.That(rendered, Does.Contain("© 2026 Dusk Studios. " + copyright), code);
                    yield return null;
                }
            }
            finally { LocalizationCatalog.SetLanguage(language); }
            yield return null;

            string snapshot = PlayerPrefs.GetString(Key);
            PlayerPrefs.SetString(Key, "{\"version\":999}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            ClickAt(close, corner);
            Assert.That(state.DragonCreditsPending && ending.gameObject.activeInHierarchy, Is.True);
            PlayerPrefs.SetString(Key, snapshot);
            ClickAt(close, corner);
            Assert.That(ending.gameObject.activeSelf, Is.False);
            Assert.That(state.DragonCreditsPending, Is.False);
            yield return Close();
            yield return Load();
            Find<ProgressionTopMenu>().ShowPets();
            yield return null;
            Assert.That(Find<ProgressionTopMenu>().transform.Find("EndingCelebration"), Is.Null);
            Assert.That(Find<TraitScreenController>().EquippedPet.stableId, Is.EqualTo(PetDefinition.DragonId));
        }

        [UnityTest]
        public IEnumerator MasteryRequiresLastRankAndOneBreakHatchesTheDragon()
        {
            yield return Load();
            var map = Find<ResearchTestMap>();
            Assert.That(map.TryGetLayoutFingerprint(out var layout), Is.True);
            var ranks = map.nodes.ToDictionary(n => n.placementId, n => n.definition.MaxRank);
            string final = map.nodes.First(n => n.definition.MaxRank > 1).placementId;
            ranks[final]--;
            yield return Close();
            var funds = Enumerable.Repeat(100000000L, 6).ToArray();
            Assert.That(TraitProgressionStore.Save(funds[0], funds, null, null, null,
                researchRanks: ranks, researchLayoutFingerprint: layout), Is.True);
            yield return Load();
            map = Find<ResearchTestMap>();
            var state = Find<TraitScreenController>();
            Assert.That(state.AllResearchMastered, Is.False);
            Assert.That(map.GetComponentInChildren<DragonEggResearchNode>(), Is.Null);
            map.Purchase(map.nodes.Single(n => n.placementId == final));
            Assert.That(state.AllResearchMastered, Is.True);
            var eggNode = map.GetComponentInChildren<DragonEggResearchNode>(true);
            Assert.That(eggNode, Is.Not.Null);
            var rightmostAttack = map.nodes.Where(n => n.definition.gameplay.kind == ResearchEffectKind.CursorStat &&
                n.definition.gameplay.target == ResearchStat.Attack).OrderByDescending(n => n.transform.localPosition.x).First();
            var attackRect = (RectTransform)rightmostAttack.transform;
            var nodeRect = (RectTransform)eggNode.transform;
            Assert.That(eggNode.GetComponent<Image>().sprite, Is.SameAs(rightmostAttack.frame.sprite));
            Assert.That(nodeRect.rect.size, Is.EqualTo(attackRect.rect.size * 3));
            Assert.That(nodeRect.anchoredPosition.y, Is.EqualTo(attackRect.anchoredPosition.y));
            Assert.That(nodeRect.anchoredPosition.x - attackRect.anchoredPosition.x,
                Is.GreaterThan((nodeRect.rect.width + attackRect.rect.width) * .5f));
            var icon = eggNode.transform.Find("Egg").GetComponent<Image>();
            var eggButton = eggNode.GetComponent<Button>();
            var line = nodeRect.Find("Attack link").GetComponent<Image>();
            Assert.That(line.isActiveAndEnabled, Is.True);
            Assert.That(line.raycastTarget, Is.False);
            var lineRect = line.rectTransform;
            Vector3 start = lineRect.TransformPoint(lineRect.rect.xMin, lineRect.rect.center.y, 0f);
            Vector3 end = lineRect.TransformPoint(lineRect.rect.xMax, lineRect.rect.center.y, 0f);
            Assert.That(Vector3.Distance(start, attackRect.TransformPoint(attackRect.rect.xMax, attackRect.rect.center.y, 0f)), Is.LessThan(.1f));
            Assert.That(Vector3.Distance(end, nodeRect.TransformPoint(nodeRect.rect.xMin, nodeRect.rect.center.y, 0f)), Is.LessThan(.1f));
            Assert.That(icon.sprite, Is.SameAs(PetDefinition.Find(PetDefinition.DragonId).eggIcon));
            foreach (var pet in PetDefinition.Catalog.Where(p => !p.IsDragon))
            {
                Assert.That(icon.color, Is.EqualTo(Color.black));
                Assert.That(nodeRect.Find("Name"), Is.Null);
                Assert.That(eggButton.interactable, Is.False);
                Assert.That(state.TryResearchDragonEgg(), Is.False);
                Assert.That(state.OwnsPet(PetDefinition.DragonId), Is.False);
                Assert.That(state.HasFieldEgg, Is.False);
                Assert.That(state.TryPurchasePet(pet), Is.True, pet.name);
            }
            Assert.That(icon.color, Is.EqualTo(Color.white));
            Assert.That(nodeRect.Find("Name"), Is.Null);
            Assert.That(eggButton.interactable, Is.True);
            var menu = Find<ProgressionTopMenu>();
            menu.ShowPets();
            var pets = Find<PetCollectionScreen>();
            var next = pets.transform.Find("Pet gallery/Next pet").GetComponent<Button>();
            for (int i = 1; i < PetDefinition.Catalog.Count; i++) next.onClick.Invoke();
            var showEgg = pets.transform.Find("Pet details/Pet action").GetComponent<Button>();
            Assert.That(showEgg.interactable, Is.True);
            showEgg.onClick.Invoke();
            yield return null;
            Assert.That(eggNode.isActiveAndEnabled, Is.True);
            var viewport = map.GetComponentInChildren<ResearchMapNavigation>().viewport;
            Vector2 eggCenter = viewport.InverseTransformPoint(nodeRect.TransformPoint(nodeRect.rect.center));
            Assert.That(Vector2.Distance(eggCenter, viewport.rect.center), Is.LessThan(1f));
            eggNode.OnPointerEnter(new PointerEventData(Find<EventSystem>()));
            Assert.That(map.tooltipRoot.activeSelf, Is.True);
            Assert.That(map.tooltipRoot.GetComponentsInChildren<TMP_Text>().Count(t => t.name == "CostAmount"), Is.EqualTo(6));
            long[] price = { 728000, 715000, 227500, 208000, 88400, 32500 };
            var balances = Enumerable.Range(0, 6).Select(i => state.GetResearchGemstoneBalance(i)).ToArray();
            ClickAt(eggButton, nodeRect);
            for (int i = 0; i < price.Length; i++)
                Assert.That(state.GetResearchGemstoneBalance(i), Is.EqualTo(balances[i] - price[i]));
            Assert.That(state.HasFieldEgg, Is.True);
            Assert.That(state.TryResearchDragonEgg(), Is.False);
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.HasFieldEgg, Is.True);
            var hunt = Find<HuntManager>();
            var combat = Find<CombatRunController>();
            hunt.BeginBossRun();
            Assert.That(combat.IsRunActive, Is.True);
            Assert.That(FindEgg(), Is.Null);
            hunt.ResetPrototypeRun();
            hunt.BeginPrototypeRun();
            Assert.That(combat.IsRunActive, Is.True);
            var egg = FindEgg();
            Assert.That(egg, Is.Not.Null);
            combat.PlaceDragonEgg(combat.CurrentRunId, PetDefinition.Find(PetDefinition.DragonId).eggIcon);
            Assert.That(FindEgg(), Is.SameAs(egg));
            hunt.ResetPrototypeRun();
            Assert.That(state.HasFieldEgg, Is.True);
            typeof(HuntManager).GetField("playEntranceSequence", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(hunt, false);
            hunt.BeginPrototypeRun();
            combat.AdvanceTime(30f);
            Assert.That(combat.IsRunActive, Is.False);
            Assert.That(state.HasFieldEgg && !state.EggBroken, Is.True);
            hunt.ResetPrototypeRun();
            hunt.BeginPrototypeRun();
            float deadline = Time.realtimeSinceStartup + 12f;
            while (combat.IsEntering && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(combat.IsRunning, Is.True, "The field entrance must finish before striking the egg.");
            egg = FindEgg();
            Assert.That(egg, Is.Not.Null);
            Assert.That(egg.CurrentHealth, Is.EqualTo(CombatRunController.DragonEggHealth));
            AssertEggFitsAtCommonAspectRatios(combat, egg.GetComponent<PolygonCollider2D>());
            Assert.That(combat.DurationSeconds, Is.EqualTo(30f).Within(.01f));
            Assert.That(Find<MonsterSpawner>().ActiveSpawnedCount, Is.Zero);
            Assert.That(Object.FindFirstObjectByType<PetSkillController>(), Is.Not.Null);
            Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, egg, 50000), Is.False);
            Assert.That(combat.TryApplyPetDamage(combat.CurrentRunId, egg, 100), Is.True);
            long afterPet = egg.CurrentHealth;
            string pending = PlayerPrefs.GetString(Key);
            PlayerPrefs.SetString(Key, "{\"version\":999}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            LogAssert.Expect(LogType.Warning, $"Run '{combat.CurrentRunId}' produced rewards, but progression settlement could not be saved.");
            var cursor = new GameObject("Test cursor").AddComponent<CircleCollider2D>();
            try
            {
                cursor.transform.position = egg.transform.position + Vector3.right * 100f;
                combat.TryAttack(cursor);
                Assert.That(egg.CurrentHealth, Is.EqualTo(afterPet));
                var shell = egg.GetComponent<PolygonCollider2D>();
                Assert.That(shell.OverlapPoint(shell.bounds.min), Is.False);
                cursor.transform.position = shell.bounds.center;
                for (int i = 0; combat.IsRunning && i < 98; i++)
                {
                    combat.TryAttack(cursor);
                    // Manual clock stepping does not tick the pet's MonoBehaviour.
                    if (combat.IsRunning && i % 3 == 0)
                        combat.TryApplyPetDamage(combat.CurrentRunId, egg, state.EquippedPet.damage);
                    if (combat.IsRunning) combat.AdvanceTime(.301f);
                }
                Assert.That(combat.IsRunActive, Is.False);
                Assert.That(combat.EffectiveDamage, Is.EqualTo(CombatRunController.DragonEggHealth));
                Assert.That(combat.DefeatedCount, Is.Zero);
            }
            finally
            {
                PlayerPrefs.SetString(Key, pending);
                Object.Destroy(cursor.gameObject);
            }
            Assert.That(state.HasFieldEgg && !state.EggBroken, Is.True);
            Assert.That(hunt.TrySavePendingRunRewards(), Is.True);
            Assert.That(hunt.TrySavePendingRunRewards(), Is.True);
            Assert.That(state.OwnsPet(PetDefinition.DragonId), Is.False);
            Assert.That(state.EggBroken, Is.True);
            Assert.That(state.HasFieldEgg, Is.False);
            Assert.That(state.BossPoints, Is.Zero);
            hunt.ResetPrototypeRun();
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.EggBroken && !state.HasFieldEgg, Is.True);
            menu = Find<ProgressionTopMenu>();
            menu.ShowPets();
            pets = Find<PetCollectionScreen>();
            var arrow = pets.transform.Find("Pet gallery/Next pet").GetComponent<Button>();
            arrow.onClick.Invoke();
            yield return null;
            var free = pets.transform.Find("Pet details/Pet action").GetComponent<Button>();
            Assert.That(free.interactable, Is.True);
            Assert.That(free.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(LocalizationCatalog.Get("ui.pets.tame", "길들이기")));
            Assert.That(pets.transform.Find("Pet gallery/Preview").GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black));
            Assert.That(pets.transform.Find("Pet details/Icon_Lock").gameObject.activeSelf, Is.True);
            Assert.That(pets.transform.Find("Pet details/Stats").gameObject.activeSelf, Is.False);
            Assert.That(state.OwnsPet(PetDefinition.DragonId), Is.False);
            Assert.That(menu.transform.Find("TopMenu/Menus/Button_MainMenu/Button_Pets/Available").gameObject.activeSelf, Is.True);
            var wallet = Enumerable.Range(0, 6).Select(i => state.GetResearchGemstoneBalance(i)).ToArray();
            ClickAt(free, (RectTransform)free.transform);
            Assert.That(state.TryPurchasePet(PetDefinition.Find(PetDefinition.DragonId)), Is.False);
            Assert.That(state.EquippedPet.stableId, Is.EqualTo(PetDefinition.DragonId));
            Assert.That(wallet, Is.EqualTo(Enumerable.Range(0, 6).Select(i => state.GetResearchGemstoneBalance(i))));
            yield return null;
            var obtain = menu.transform.Find("PetDiscoveryCelebration/PetDiscoveryPanel/PetDiscoveryConfirm").GetComponent<Button>();
            ClickAt(obtain, (RectTransform)obtain.transform);
            yield return null;
            var creditsEnd = menu.transform.Find("EndingCelebration/EndingPanel/EndingConfirm").GetComponent<Button>();
            Assert.That(state.DragonCreditsPending, Is.True);
            ClickAt(creditsEnd, (RectTransform)creditsEnd.transform);
            Assert.That(state.DragonCreditsPending, Is.False);
            Assert.That(menu.transform.Find("TopMenu/Menus/Button_MainMenu/Button_Pets/Available").gameObject.activeSelf, Is.False);
            var dragonPreview = Find<PetCollectionScreen>().transform.Find("Pet gallery/Preview");
            AssertStatsOnly(Find<PetCollectionScreen>().transform.Find("Pet details"));
            Assert.That(dragonPreview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white));
            Assert.That(pets.transform.Find("Pet details/Stats/Movement").GetComponent<TMP_Text>().text, Is.EqualTo("∞"));
            Find<HuntManager>().BeginPrototypeRun();
            Assert.That(FindEgg(), Is.Null);
            yield return null;
            Assert.That(Object.FindFirstObjectByType<PetSkillController>().name, Is.EqualTo(PetDefinition.DragonId));
        }

        private GameObject HitAt(RectTransform area)
        {
            Canvas.ForceUpdateCanvases();
            var events = Find<EventSystem>();
            var pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center))
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, area.name);
            return hits[0].gameObject;
        }

        private void ClickAt(Button expected, RectTransform area)
        {
            var hit = HitAt(area);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit), Is.SameAs(expected.gameObject), hit.name);
            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(Find<EventSystem>()), ExecuteEvents.pointerClickHandler);
        }

        private static void AssertEggFitsAtCommonAspectRatios(CombatRunController combat, PolygonCollider2D shell)
        {
            var camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            float original = camera.aspect;
            try
            {
                foreach (float aspect in new[] { 4f / 3, 16f / 10, 16f / 9, 21f / 9 })
                {
                    camera.aspect = aspect;
                    combat.AdvanceTime(.001f);
                    Physics2D.SyncTransforms();
                    var bounds = shell.bounds;
                    var min = camera.WorldToViewportPoint(bounds.min);
                    var max = camera.WorldToViewportPoint(bounds.max);
                    Assert.That(min.x, Is.GreaterThanOrEqualTo(.04f));
                    Assert.That(max.x, Is.LessThanOrEqualTo(.96f));
                    Assert.That(min.y, Is.GreaterThanOrEqualTo(.06f));
                    Assert.That(max.y, Is.LessThanOrEqualTo(.86f));
                    var field = combat.Battlefield.WorldBounds;
                    float bottom = Mathf.Max(field.yMin, camera.ViewportToWorldPoint(new Vector3(0, .06f, 0)).y);
                    float top = Mathf.Min(field.yMax, camera.ViewportToWorldPoint(new Vector3(0, .86f, 0)).y);
                    Assert.That(bounds.size.y / (top - bottom), Is.EqualTo(.75f).Within(.01f));
                    Assert.That(shell.OverlapPoint(bounds.center), Is.True);
                    Assert.That(shell.OverlapPoint(bounds.max), Is.False);
                }
            }
            finally
            {
                camera.aspect = original;
                combat.AdvanceTime(.001f);
                Physics2D.SyncTransforms();
            }
        }

        private static MonsterCombatTarget FindEgg() =>
            Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .SingleOrDefault(target => target.MonsterId == "pet.dragon_egg" && target.IsActive);
    }
}
