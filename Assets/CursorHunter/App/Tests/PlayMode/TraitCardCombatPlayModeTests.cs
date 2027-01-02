using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CursorHunter.App.Tests
{
    public sealed class TraitCardCombatPlayModeTests
    {
        private const string Key = "cursor_hunter.progression.v1";
        private static readonly string[] Owned = { "trait_card.lucky_settlement", "trait_card.treasure_chest",
            "trait_card.expanding_focus", "trait_card.hunting_wisdom" };

        [UnityTest]
        public IEnumerator TraitHudFollowsLiveKillsAndHoverAcrossLanguageChangesAndReplay()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            var ids = new List<string> { "trait_card.piggy_bank", "trait_card.expanding_focus", "trait_card.fever_time",
                "trait_card.bomb_mark", "trait_card.triple_seven", "trait_card.farsight", "trait_card.boss_slayer" };
            string language = LocalizationCatalog.Language;
            Scene scene = default;
            HuntManager hunt = null;
            GameObject victim = null;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData { ownedIds = ids }), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                var progression = Find<TraitScreenController>(scene);
                Assert.That(progression.GrantRunRewards(null,
                    new[] { RelicInformation.AdventurersBagId, RelicInformation.LuckyDiceId }), Is.True);
                hunt = Find<HuntManager>(scene);
                SetField(hunt, "playEntranceSequence", false);
                SetField(hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
                hunt.BeginPrototypeRun();
                var combat = Find<CombatRunController>(scene);
                var hud = Find<PrototypeRunHud>(scene);
                var timer = ((TMP_Text)Field(hud, "timerText")).transform.parent;
                var row = timer.Find("RunEffects");
                Assert.That(row != null && row.gameObject.activeInHierarchy, Is.True);
                Assert.That(row.Find(ids[6]), Is.Null, "Boss Slayer does not apply in the normal field.");
                var bank = row.Find(ids[0]);
                var counter = bank.Find("Badge/Counter").GetComponent<TMP_Text>();
                var tooltip = (RectTransform)row.Find("EffectTooltip");
                Assert.That(tooltip.childCount, Is.EqualTo(2), "Only the title and description belong in the tooltip.");
                var title = tooltip.Find("Title").GetComponent<TMP_Text>();
                var description = tooltip.Find("Description").GetComponent<TMP_Text>();
                var threshold = progression.GetTraitCard(ids[0]).gameplay.piggyBank.killThreshold;
                Assert.That(counter.text, Is.EqualTo(threshold.ToString()));
                Assert.That(tooltip.gameObject.activeSelf, Is.False);
                yield return null;

                Canvas.ForceUpdateCanvases();
                var events = Find<EventSystem>(scene);
                var canvas = row.GetComponentInParent<Canvas>().rootCanvas;
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                var pointer = new PointerEventData(events);
                var hits = new List<RaycastResult>();
                foreach (string id in ids.Take(6))
                {
                    var icon = row.Find(id);
                    Assert.That(icon.GetComponent<CursorAttackPassthrough>(), Is.Not.Null);
                    Assert.That(icon.Find("Icon").GetComponent<Image>().sprite, Is.EqualTo(progression.GetTraitCard(id).presentation.icon));
                    pointer.position = RectTransformUtility.WorldToScreenPoint(camera, icon.position);
                    events.RaycastAll(pointer, hits);
                    Assert.That(hits, Is.Not.Empty, $"{id} at {pointer.position} on {Screen.width}×{Screen.height}");
                    Assert.That(hits[0].gameObject, Is.SameAs(icon.gameObject), id);
                }
                var relic = row.Find("LuckyDice");
                float gap = timer.InverseTransformPoint(relic.position).x - timer.InverseTransformPoint(row.Find(ids[5]).position).x;
                Assert.That(gap, Is.EqualTo(68f).Within(.1f));
                var bag = (RectTransform)row.Find("AdventurersBag");
                Assert.That(bag.sizeDelta, Is.EqualTo(((RectTransform)bank).sizeDelta));
                Assert.That(bag.anchoredPosition.x + bag.rect.width / 2, Is.LessThanOrEqualTo(((RectTransform)timer).rect.width));
                Assert.That(bag.GetComponent<Image>().color, Is.Not.EqualTo(bank.GetComponent<Image>().color));

                ExecuteEvents.Execute(bank.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Assert.That(tooltip.gameObject.activeInHierarchy, Is.True);
                Assert.That(tooltip.GetComponentsInChildren<Graphic>().Any(graphic => graphic.raycastTarget), Is.False);
                LocalizationCatalog.SetLanguage("ko");
                Assert.That(title.text, Is.EqualTo("돼지 저금통"));
                Assert.That(description.text, Does.Contain(threshold.ToString()).And.Not.Contain("{"));

                victim = new GameObject("HUD test victim");
                var target = victim.AddComponent<MonsterCombatTarget>();
                void KillMonster()
                {
                    target.Initialize(new SpawnSnapshot("monster.piggy", "test", 1, 1, 1, 1, 1), combat.CurrentRunId);
                    Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, target, 100), Is.True);
                }
                KillMonster();
                yield return null;
                Assert.That(tooltip.gameObject.activeInHierarchy, Is.True);
                int left = threshold - combat.DefeatedCount;
                Assert.That(counter.text, Is.EqualTo(left.ToString()));

                foreach (string code in GameLanguages.ReadSupported())
                {
                    LocalizationCatalog.SetLanguage(code);
                    foreach (string id in ids.Take(6).Concat(new[] { "AdventurersBag", "LuckyDice" }))
                    {
                        var cell = row.Find(id);
                        ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(title.text, Is.Not.Empty, $"{code} {id}");
                        Assert.That(description.text, Is.Not.Empty, $"{code} {id}");
                        float padding = tooltip.rect.height + description.rectTransform.anchoredPosition.y
                            - description.rectTransform.rect.height;
                        Assert.That(padding, Is.InRange(0f, 18f), $"Unexpected space under {code} {id}");
                        if (id is "trait_card.expanding_focus" or "trait_card.fever_time" or "trait_card.bomb_mark")
                        {
                            Assert.That(cell.Find("Badge").gameObject.activeSelf, Is.False, id);
                            if (code == "ko") Assert.That(description.text, Does.Not.Contain("초"), id);
                        }
                        foreach (var text in tooltip.GetComponentsInChildren<TMP_Text>())
                        {
                            text.ForceMeshUpdate();
                            Assert.That(text.isTextOverflowing, Is.False, $"{code} {id} {text.name} {text.text}");
                            Assert.That(text.text, Does.Not.Contain("{"));
                        }
                    }
                }
                ExecuteEvents.Execute(bank.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                LocalizationCatalog.SetLanguage("en");
                Assert.That(title.text, Is.EqualTo("Piggy Bank"));
                Assert.That(counter.text, Is.EqualTo(left.ToString()));

                for (int i = combat.DefeatedCount; i < threshold; i++) KillMonster();
                yield return null;
                Assert.That(tooltip.gameObject.activeInHierarchy, Is.True);
                Assert.That(bank.Find("Completed").gameObject.activeInHierarchy, Is.True);
                Assert.That(counter.gameObject.activeInHierarchy, Is.False);
                ExecuteEvents.Execute(bank.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                Assert.That(tooltip.gameObject.activeSelf, Is.False);

                var fever = row.Find("trait_card.fever_time");
                ExecuteEvents.Execute(fever.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                LocalizationCatalog.SetLanguage("ko");
                var waitingFrame = fever.GetComponent<Image>().color;
                string feverDescription = description.text;
                combat.AdvanceTime(combat.RemainingSeconds - 2.5f);
                yield return null;
                LocalizationCatalog.SetLanguage("ko");
                Assert.That(fever.GetComponent<Image>().color, Is.Not.EqualTo(waitingFrame));
                Assert.That(description.text, Is.EqualTo(feverDescription));
                Assert.That(description.text, Does.Contain("배").And.Not.Contain("초"));
                Assert.That(fever.Find("Badge").gameObject.activeSelf, Is.False);
                Assert.That(fever.Find("Badge/Counter").GetComponent<TMP_Text>().text, Is.Empty);

                hunt.ResetPrototypeRun();
                Assert.That(row.gameObject.activeSelf, Is.False);
                hunt.BeginPrototypeRun();
                Assert.That(row.gameObject.activeInHierarchy, Is.True);
                Assert.That(tooltip.gameObject.activeSelf, Is.False);
                Assert.That(counter.text, Is.EqualTo(threshold.ToString()));
                Assert.That(bag.Find("Badge").gameObject.activeSelf, Is.False);
                hunt.ResetPrototypeRun();
                hunt.BeginBossStage(1);
                Assert.That(combat.IsBossRun, Is.True);
                Assert.That(row.Find(ids[6]).gameObject.activeInHierarchy, Is.True);
                Assert.That(bag.gameObject.activeInHierarchy || relic.gameObject.activeInHierarchy, Is.False);
                hunt.EndPrototypeRun();
                Assert.That(row.gameObject.activeSelf, Is.False);
            }
            finally
            {
                if (hunt != null) hunt.ResetPrototypeRun();
                if (victim != null) Object.Destroy(victim);
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                LocalizationCatalog.SetLanguage(language);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator FarsightIsCapturedAtRunStartAndStacksWithEagleEye()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default;
            GameObject root = null;
            HuntManager hunt = null;
            TraitCardDefinition farsight = null, eagle = null;
            float originalBonus = 0, originalChance = 0;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData { ownedIds = new List<string> {
                        "trait_card.farsight", "trait_card.expanding_focus" } }), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                var progression = Find<TraitScreenController>(scene);
                farsight = progression.GetTraitCard("trait_card.farsight");
                eagle = progression.GetTraitCard("trait_card.expanding_focus");
                originalBonus = farsight.gameplay.permanentCursorRange.rangeIncreasePercent;
                originalChance = eagle.gameplay.cursorRange.chancePercent;
                eagle.gameplay.cursorRange.chancePercent = 100f;
                var loadout = TraitCardCombatLoadout.Capture(progression);
                Assert.That(loadout.Effects.OfType<PermanentCursorRangeTraitSnapshot>().Single().IncreasePercent, Is.EqualTo(100));

                // Exercise the actual Main run path and cursor hit area as well as the isolated combat controller.
                hunt = Find<HuntManager>(scene);
                SetField(hunt, "playEntranceSequence", false);
                SetField(hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
                hunt.BeginPrototypeRun();
                var mainCombat = Find<CombatRunController>(scene);
                Assert.That(mainCombat.IsRunning, Is.True);
                var stats = mainCombat.PlayerCombatStatsRuntime;
                float mainBaseRadius = (float)Field(stats, "attackRadiusWorldUnits");
                Assert.That(stats.AttackRadiusWorldUnits, Is.EqualTo(mainBaseRadius * 2).Within(.0001f));
                yield return null;
                var cursor = Find<MainCursorController>(scene);
                Assert.That(cursor.RangeMultiplier, Is.EqualTo(stats.AttackRangeMultiplier).Within(.0001f));
                Assert.That(cursor.CursorTransform.GetComponent<CircleCollider2D>(), Is.Not.Null);
                float initialCursorScale = cursor.CursorTransform.localScale.x;
                mainCombat.AdvanceTime(10f);
                yield return null;
                Assert.That(stats.AttackRadiusWorldUnits, Is.EqualTo(mainBaseRadius * 3).Within(.0001f));
                Assert.That(cursor.RangeMultiplier, Is.EqualTo(stats.AttackRangeMultiplier).Within(.0001f));
                Assert.That(cursor.CursorTransform.localScale.x, Is.EqualTo(initialCursorScale * 1.5f).Within(.0001f));
                hunt.ResetPrototypeRun();
                hunt = null;
                farsight.gameplay.permanentCursorRange.rangeIncreasePercent = 200f;

                root = new GameObject("FarsightCombat");
                var combat = root.AddComponent<CombatRunController>();
                foreach (var mode in new[] { RunMode.NormalField, RunMode.Boss })
                {
                    var request = new RunRequest(RunId.Create(), 1, 1, mode,
                        mode == RunMode.Boss ? "boss.test" : string.Empty, 1, 30);
                    Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1.4f, 1, 1)), Is.True);
                    float original = combat.PlayerCombatStatsRuntime.AttackRadiusWorldUnits;
                    Assert.That(combat.ConfigureTraitEffects(loadout.Effects), Is.True);
                    Assert.That(combat.PlayerCombatStatsRuntime.AttackRadiusWorldUnits, Is.EqualTo(original * 2).Within(.0001f));
                    Assert.That(combat.CommitStart(), Is.True);
                    Assert.That(combat.PlayerCombatStatsRuntime.AttackRadiusWorldUnits, Is.EqualTo(original * 2).Within(.0001f));
                    combat.AdvanceTime(10f);
                    Assert.That(combat.PlayerCombatStatsRuntime.AttackRadiusWorldUnits, Is.EqualTo(original * 3).Within(.0001f));
                    combat.AdvanceTime(5f);
                    Assert.That(combat.PlayerCombatStatsRuntime.AttackRadiusWorldUnits, Is.EqualTo(original * 2).Within(.0001f));
                    Assert.That(combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
                    Assert.That(combat.PlayerCombatStatsRuntime.AttackRadiusWorldUnits, Is.EqualTo(original).Within(.0001f));
                }
            }
            finally
            {
                if (hunt != null) hunt.ResetPrototypeRun();
                if (farsight != null) farsight.gameplay.permanentCursorRange.rangeIncreasePercent = originalBonus;
                if (eagle != null) eagle.gameplay.cursorRange.chancePercent = originalChance;
                if (root != null) Object.Destroy(root);
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator PiggyBankAppliesAtAuthoredThresholdBeforeSettlement()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default;
            var objects = new List<GameObject>();
            TraitCardDefinition card = null;
            int originalThreshold = 0;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData { ownedIds = new List<string> { "trait_card.piggy_bank" } }), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                var progression = Find<TraitScreenController>(scene);
                card = progression.GetTraitCard("trait_card.piggy_bank");
                originalThreshold = card.gameplay.piggyBank.killThreshold;
                card.gameplay.piggyBank.killThreshold = 3;
                var loadout = TraitCardCombatLoadout.Capture(progression);
                Assert.That(loadout.Effects.OfType<PiggyBankTraitSnapshot>().Single().KillThreshold, Is.EqualTo(3));
                var root = new GameObject("PiggySoCombat"); objects.Add(root);
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 30);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(loadout.Effects), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                for (int i = 0; i < 3; i++)
                {
                    var victim = new GameObject("PiggySoVictim"); objects.Add(victim);
                    var target = victim.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.piggy", "test", 1, 1, 1, 1, 1), request.RunId);
                    Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                    Assert.That(combat.GarnetEarned, Is.EqualTo(i == 2 ? 4 : i + 1));
                }
                Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(result.GarnetEarned, Is.EqualTo(4));
                Assert.That(result.PiggyBankBonus(result.Rewards.Single()), Is.EqualTo(1));
            }
            finally
            {
                if (card != null) { card.gameplay.piggyBank.killThreshold = originalThreshold; }
                foreach (var obj in objects) if (obj != null) Object.Destroy(obj);
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator OwnedTripleSevenUsesFractionalChanceForActualCombatHits()
        {
#if UNITY_EDITOR
            const string cardId = "trait_card.triple_seven";
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default;
            HuntManager hunt = null;
            var objects = new List<GameObject>();
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData { ownedIds = new List<string> { cardId } }), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                var progression = Find<TraitScreenController>(scene);
                var loadout = TraitCardCombatLoadout.Capture(progression);
                var guarantee = loadout.Effects.OfType<CriticalGuaranteeTraitSnapshot>().Single();
                Assert.That(guarantee.ChancePercent, Is.EqualTo(7.77f));

                hunt = Find<HuntManager>(scene);
                SetField(hunt, "playEntranceSequence", false);
                SetField(hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
                hunt.BeginPrototypeRun();
                var mainCombat = Find<CombatRunController>(scene);
                Assert.That(mainCombat.IsRunning, Is.True);
                var mainRequest = (RunRequest)Field(mainCombat, "_runRequest");
                ulong cardHash = 14695981039346656037UL;
                unchecked { foreach (char c in cardId) cardHash = (cardHash ^ c) * 1099511628211UL; }
                bool mainRoll = new SeededRandom(mainRequest.Seed ^ cardHash).NextFloat(0f, 100f) < 7.77f;
                object mainEffects = Field(mainCombat, "_traitEffects");
                float mainGuarantee = (float)mainEffects.GetType().GetProperty("GuaranteedCriticalChancePercent").GetValue(mainEffects);
                Assert.That(mainGuarantee, Is.EqualTo(mainRoll ? 100f : 0f), "Main combat must use the owned card's run roll.");
                hunt.ResetPrototypeRun();

                // This run's card roll is about 7.27%: 7% would fail, 7.77% succeeds.
                foreach (var test in new[] {
                    (mode: RunMode.NormalField, seed: 16027593385957174359UL, critical: true),
                    (mode: RunMode.Boss, seed: 16027593385957174359UL, critical: false),
                    (mode: RunMode.NormalField, seed: 1UL, critical: false) })
                {
                    var root = new GameObject("TripleSevenCombat"); objects.Add(root);
                    var combat = root.AddComponent<CombatRunController>();
                    var request = new RunRequest(RunId.Create(), 1, 1, test.mode,
                        test.mode == RunMode.Boss ? "boss.test" : string.Empty, test.seed, 30);
                    Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                    Assert.That(combat.ConfigureTraitEffects(loadout.Effects), Is.True);
                    Assert.That(combat.CommitStart(), Is.True);
                    var victim = new GameObject("TripleSevenVictim"); objects.Add(victim);
                    var target = victim.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.seven", "test", 10000, 1, 1, 1, 0), request.RunId);
                    int hits = 0;
                    combat.DamageApplied += hit => { Assert.That(hit.IsCritical, Is.EqualTo(test.critical)); hits++; };
                    for (int i = 0; i < 3; i++)
                        Assert.That(combat.TryApplySkillDamage(request.RunId, target, 10), Is.True);
                    Assert.That(hits, Is.EqualTo(3));
                }
            }
            finally
            {
                foreach (var obj in objects) if (obj != null) Object.Destroy(obj);
                if (hunt != null) hunt.ResetPrototypeRun();
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator NormalExperienceUsesExactConfiguredPercentAndAccumulatesFractions()
        {
            var cases = new[] {
                (count: 1, amount: 100000000L, bonus: 10f, tier: 1, world: 1f, expected: 110000000L),
                (count: 10, amount: 1L, bonus: 30f, tier: 1, world: 1f, expected: 13L),
                (count: 1, amount: 100000000L, bonus: 10f, tier: 2, world: 1f, expected: 115500000L),
                (count: 10, amount: 1L, bonus: 0f, tier: 1, world: .5f, expected: 5L),
                (count: 10, amount: 1L, bonus: 10f, tier: 1, world: 2f, expected: 22L)
            };
            foreach (var item in cases)
            {
                var root = new GameObject("TraitExperienceCombat");
                var targets = new List<GameObject>();
                try
                {
                    var combat = root.AddComponent<CombatRunController>();
                    var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 30,
                        fieldTier: item.tier, worldExperienceMultiplier: item.world);
                    Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                    if (item.bonus > 0f)
                        Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                            new NormalExperienceTraitSnapshot("trait.xp", item.bonus) }), Is.True);
                    Assert.That(combat.CommitStart(), Is.True);
                    for (int i = 0; i < item.count; i++)
                    {
                        var targetObject = new GameObject("TraitExperienceVictim");
                        targets.Add(targetObject);
                        var target = targetObject.AddComponent<MonsterCombatTarget>();
                        target.Initialize(new SpawnSnapshot("monster.xp", "test", 1, 1, 1, 1, 0,
                            string.Empty, 0, 0, experienceReward: item.amount), request.RunId);
                        Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                    }
                    Assert.That(combat.ExperienceEarned, Is.EqualTo(item.expected));
                }
                finally
                {
                    Object.Destroy(root);
                    foreach (var target in targets) Object.Destroy(target);
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator SettlementOverflowDiscardsTheWholeResult()
        {
            var root = new GameObject("TraitOverflowCombat");
            var targetObject = new GameObject("TraitOverflowTarget");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest("trait-overflow-" + Guid.NewGuid(), 30);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new BattleRewardTraitSnapshot("trait.reward", 1, 1, 5) }), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                var target = targetObject.AddComponent<MonsterCombatTarget>();
                target.Initialize(new SpawnSnapshot("monster.overflow", "test", 1, 1, 1, 1, 1, string.Empty, 0, 0,
                    experienceReward: long.MaxValue), request.RunId);
                Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(result.EndReason, Is.EqualTo(RunEndReason.NumericOverflow));
                Assert.That(result.SettlementPolicy, Is.EqualTo(RunSettlementPolicy.Discard));
                Assert.That(result.Rewards, Is.Empty);
                Assert.That(result.GarnetEarned, Is.Zero);
                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Eligible, out _), Is.False);
            }
            finally { Object.Destroy(root); Object.Destroy(targetObject); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator UnownedCardsDoNotAlterCombatOrSpawnAChest()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default; HuntManager hunt = null;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData()), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                hunt = Find<HuntManager>(scene); SetField(hunt, "playEntranceSequence", false);
                SetField(hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
                hunt.BeginPrototypeRun();
                var combat = Find<CombatRunController>(scene);
                Assert.That(combat.IsRunning, Is.True);
                Assert.That(Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                    .Any(t => t.RunId == combat.CurrentRunId && t.IsTraitChest), Is.False);
                float originalRange = combat.PlayerCombatStatsRuntime.AttackRangeMultiplier;
                combat.AdvanceTime(10.1f);
                Assert.That(combat.PlayerCombatStatsRuntime.AttackRangeMultiplier, Is.EqualTo(originalRange));
                var snapshot = new SpawnSnapshot("monster.trait_test", "test", 1, 1, 1, 1, 1,
                    string.Empty, 0, 0, experienceReward: 1);
                for (int i = 0; i < 10; i++)
                {
                    var obj = new GameObject("UnownedTraitVictim");
                    var target = obj.AddComponent<MonsterCombatTarget>(); target.Initialize(snapshot, combat.CurrentRunId);
                    Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, target, 100), Is.True);
                    Object.Destroy(obj);
                }
                Assert.That(combat.ExperienceEarned, Is.EqualTo(10));
                var coordinator = (RunCoordinator)Field(hunt, "_runCoordinator");
                RunResult? result = null; coordinator.Aborted += value => result = value;
                hunt.EndPrototypeRun();
                Assert.That(result.HasValue, Is.True);
                Assert.That(result.Value.GarnetEarned, Is.EqualTo(10));
                Assert.That(result.Value.ExperienceEarned, Is.EqualTo(10));
            }
            finally
            {
                if (hunt != null) hunt.ResetPrototypeRun();
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++) if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator BalanceRunWithPlayerProgressionUsesTraitCardsWithoutSettlingRewards()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default; HuntManager hunt = null; TraitCardDefinition chestCard = null, range = null;
            float oldChestChance = 0f, oldRangeChance = 0f;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData { ownedIds = new List<string> { Owned[1], Owned[2] } }), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                var progression = Find<TraitScreenController>(scene);
                chestCard = progression.GetTraitCard(Owned[1]); range = progression.GetTraitCard(Owned[2]);
                oldChestChance = chestCard.gameplay.treasureChest.chancePercent;
                oldRangeChance = range.gameplay.cursorRange.chancePercent;
                chestCard.gameplay.treasureChest.chancePercent = 100f;
                range.gameplay.cursorRange.chancePercent = 100f;
                hunt = Find<HuntManager>(scene); SetField(hunt, "playEntranceSequence", false);
                SetField(hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
                CombatBalanceSettings settings = hunt.CaptureCombatBalanceSettings();
                settings.UsePlayerProgression = true;
                Assert.That(hunt.TrySetCombatBalanceSettings(settings, out string error), Is.True, error);
                long initialGarnet = progression.GetResearchGemstoneBalance("gem.garnet");
                hunt.BeginPrototypeRun();
                var combat = Find<CombatRunController>(scene);
                Assert.That(hunt.IsCombatBalanceTestActive, Is.True);
                var chest = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                    .Single(t => t.RunId == combat.CurrentRunId && t.IsTraitChest);
                float baseRadius = combat.PlayerCombatStatsRuntime.AttackRadiusWorldUnits;
                combat.AdvanceTime(range.gameplay.cursorRange.intervalSeconds);
                Assert.That(combat.PlayerCombatStatsRuntime.AttackRadiusWorldUnits,
                    Is.EqualTo(baseRadius * (1f + range.gameplay.cursorRange.rangeIncreasePercent / 100f)).Within(.0001f));
                Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, chest, chest.CurrentHealth), Is.True);
                hunt.EndPrototypeRun();
                Assert.That(progression.GetResearchGemstoneBalance("gem.garnet"), Is.EqualTo(initialGarnet));

                chestCard.gameplay.treasureChest.chancePercent = 0f;
                hunt.BeginPrototypeRun();
                Assert.That(hunt.IsCombatBalanceTestActive, Is.True);
                Assert.That(Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                    .Any(t => t.RunId == combat.CurrentRunId && t.IsTraitChest), Is.False);
            }
            finally
            {
                if (chestCard != null) chestCard.gameplay.treasureChest.chancePercent = oldChestChance;
                if (range != null) range.gameplay.cursorRange.chancePercent = oldRangeChance;
                if (hunt != null) hunt.ResetPrototypeRun();
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++) if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator MainCombatUsesCapturedEffectsAndSettlesChestExperienceAndRewardOnce()
        {
#if UNITY_EDITOR
            // The chest must be the only Dragon Stone source, even after an all-monsters balance preview.
            string[] keys = {
                Key, Key + ".before-v6", Key + ".before-v12",
                "cursor_hunter.balance_patch.game_data.v1", "cursor_hunter.balance_patch.progression.v1"
            };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default;
            HuntManager hunt = null;
            TraitCardDefinition luck = null, chestCard = null, range = null, xp = null;
            float oldLuckMultiplier = 0, oldChestChance = 0, oldInterval = 0, oldRangeChance = 0, oldDuration = 0, oldIncrease = 0, oldXp = 0;
            int oldDiceSides = 0, oldWinningFace = 0;
            int oldCount = 0;
            MonsterBaseStats chestStats = null;
            FieldInfo chestExperienceField = null, chestBonusIdField = null, chestBonusAmountField = null, chestBonusChanceField = null;
            long oldChestExperience = 0;
            string oldChestBonusId = null;
            long oldChestBonusAmount = 0;
            float oldChestBonusChance = 0;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData { ownedIds = new List<string>(Owned) }), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                var progression = Find<TraitScreenController>(scene);
                luck = progression.GetTraitCard(Owned[0]); chestCard = progression.GetTraitCard(Owned[1]);
                range = progression.GetTraitCard(Owned[2]); xp = progression.GetTraitCard(Owned[3]);
                oldDiceSides = luck.gameplay.rewardMultiplier.diceSides; oldWinningFace = luck.gameplay.rewardMultiplier.winningFace; oldLuckMultiplier = luck.gameplay.rewardMultiplier.rewardMultiplier;
                oldChestChance = chestCard.gameplay.treasureChest.chancePercent; oldCount = chestCard.gameplay.treasureChest.spawnCount;
                chestStats = chestCard.gameplay.treasureChest.monsterDefinition.BaseStats;
                chestExperienceField = typeof(MonsterBaseStats).GetField("experienceReward", BindingFlags.Instance | BindingFlags.NonPublic);
                oldChestExperience = (long)chestExperienceField.GetValue(chestStats);
                chestExperienceField.SetValue(chestStats, 7L);
                chestBonusIdField = typeof(MonsterBaseStats).GetField("bonusDropCurrencyId", BindingFlags.Instance | BindingFlags.NonPublic);
                chestBonusAmountField = typeof(MonsterBaseStats).GetField("bonusDropAmount", BindingFlags.Instance | BindingFlags.NonPublic);
                chestBonusChanceField = typeof(MonsterBaseStats).GetField("bonusDropChancePercent", BindingFlags.Instance | BindingFlags.NonPublic);
                oldChestBonusId = (string)chestBonusIdField.GetValue(chestStats);
                oldChestBonusAmount = (long)chestBonusAmountField.GetValue(chestStats);
                oldChestBonusChance = (float)chestBonusChanceField.GetValue(chestStats);
                chestBonusIdField.SetValue(chestStats, "gem.dragon");
                chestBonusAmountField.SetValue(chestStats, 3L);
                chestBonusChanceField.SetValue(chestStats, 100f);
                oldInterval = range.gameplay.cursorRange.intervalSeconds; oldRangeChance = range.gameplay.cursorRange.chancePercent;
                oldDuration = range.gameplay.cursorRange.durationSeconds; oldIncrease = range.gameplay.cursorRange.rangeIncreasePercent;
                oldXp = xp.gameplay.normalMonsterExperience.bonusPercent;
                luck.gameplay.rewardMultiplier.diceSides = 1; luck.gameplay.rewardMultiplier.winningFace = 1; luck.gameplay.rewardMultiplier.rewardMultiplier = 5;
                chestCard.gameplay.treasureChest.chancePercent = 100; chestCard.gameplay.treasureChest.spawnCount = 1;
                range.gameplay.cursorRange.intervalSeconds = 10; range.gameplay.cursorRange.chancePercent = 100;
                range.gameplay.cursorRange.durationSeconds = 3; range.gameplay.cursorRange.rangeIncreasePercent = 50;
                xp.gameplay.normalMonsterExperience.bonusPercent = 10;
                hunt = Find<HuntManager>(scene); SetField(hunt, "playEntranceSequence", false);
                SetField(hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
                hunt.BeginPrototypeRun();
                var combat = Find<CombatRunController>(scene);
                Assert.That(combat.IsRunning, Is.True);
                var coordinator = (RunCoordinator)Field(hunt, "_runCoordinator");
                var cursor = Find<MainCursorController>(scene);
                var stats = combat.PlayerCombatStatsRuntime;
                float baseRange = stats.AttackRangeMultiplier;
                var chest = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                    .Single(t => t.RunId == combat.CurrentRunId && t.IsTraitChest);
                Assert.That(chest.MonsterId, Is.EqualTo(chestCard.gameplay.treasureChest.monsterDefinition.MonsterId));
                Assert.That(chest.CanBeAttackedByPets, Is.False);
                Assert.That(chest.GarnetReward, Is.EqualTo(chestCard.gameplay.treasureChest.monsterDefinition.GarnetReward));
                var spawner = Find<MonsterSpawner>(scene);
                // Only enabled, positive-quantity rolls can supply a HUD currency.
                var suppliers = spawner.CurrentSpawnPlan.Entries.Select(entry => entry.Snapshot)
                    .Where(row => spawner.IsSpeciesEnabled(row.MonsterId) &&
                        row.BonusDropCurrencyId == "gem.dragon" && row.BonusDropAmount > 0 &&
                        row.BonusDropChancePercent > 0).Select(row => row.MonsterId).ToArray();
                Assert.That(suppliers, Is.Empty, "This profile should unlock dragon stones only through its chest.");
                var gemstoneList = Find<CombatGemstoneList>(scene);
                Assert.That(gemstoneList.GetComponentsInChildren<GemstoneIconView>()
                    .Any(icon => icon.GemstoneId == "gem.dragon"), Is.True,
                    "A chest-only drop must be visible in the combat HUD before it is obtained.");

                // Changes made after starting must not change this run's copied values.
                luck.gameplay.rewardMultiplier.rewardMultiplier = 1;
                xp.gameplay.normalMonsterExperience.bonusPercent = 0;
                range.gameplay.cursorRange.chancePercent = 0;
                combat.AdvanceTime(10f);
                Assert.That(stats.AttackRangeMultiplier, Is.EqualTo(baseRange * 1.5f).Within(.0001f));
                yield return null;
                Assert.That(cursor.RangeMultiplier, Is.EqualTo(stats.AttackRangeMultiplier).Within(.0001f));
                Assert.That(coordinator.Pause(), Is.True);
                float pausedAt = combat.ElapsedSeconds;
                combat.AdvanceTime(10f);
                Assert.That(combat.ElapsedSeconds, Is.EqualTo(pausedAt));
                Assert.That(stats.AttackRangeMultiplier, Is.EqualTo(baseRange * 1.5f).Within(.0001f));
                Assert.That(coordinator.Resume(), Is.True);
                combat.AdvanceTime(3.1f);
                Assert.That(stats.AttackRangeMultiplier, Is.EqualTo(baseRange).Within(.0001f));

                var runId = combat.CurrentRunId;
                Assert.That(combat.TryApplySkillDamage(runId, chest, chest.CurrentHealth), Is.True);
                long chestGarnet = chest.GarnetReward;
                Assert.That(combat.DefeatedCount, Is.Zero, "The chest is not a monster kill.");
                Assert.That(combat.GarnetEarned, Is.EqualTo(chestGarnet));
                Assert.That(combat.GetResourceEarned("gem.dragon"), Is.EqualTo(3));
                Assert.That(combat.ExperienceEarned, Is.EqualTo(7), "The chest uses its own monster SO experience without the normal-monster bonus.");
                Assert.That(combat.TryApplySkillDamage(runId, chest, 10), Is.False);
                Assert.That(combat.GarnetEarned, Is.EqualTo(chestGarnet));

                var snapshot = new SpawnSnapshot("monster.trait_test", "test", 1, 1, 1, 1, 1,
                    string.Empty, 0, 0, experienceReward: 1);
                for (int i = 0; i < 10; i++)
                {
                    var obj = new GameObject("TraitXpVictim");
                    var target = obj.AddComponent<MonsterCombatTarget>(); target.Initialize(snapshot, runId);
                    Assert.That(combat.TryApplySkillDamage(runId, target, 100), Is.True);
                    Object.Destroy(obj);
                }
                Assert.That(combat.DefeatedCount, Is.EqualTo(10));
                Assert.That(combat.ExperienceEarned, Is.EqualTo(18), "Fractional 10% bonuses accumulate across normal kills.");
                long before = progression.GetResearchGemstoneBalance("gem.garnet");
                long dragonBefore = progression.GetResearchGemstoneBalance("gem.dragon");
                RunResult? result = null;
                coordinator.Aborted += value => result = value;
                hunt.EndPrototypeRun();
                Assert.That(result.HasValue, Is.True);
                Assert.That(result.Value.SettlementPolicy, Is.EqualTo(RunSettlementPolicy.Eligible));
                Assert.That(result.Value.GarnetEarned, Is.EqualTo(chestGarnet + 10));
                Assert.That(result.Value.Rewards.Single(value => value.CurrencyId == "gem.dragon").Amount, Is.EqualTo(3));
                Assert.That(result.Value.ExperienceEarned, Is.EqualTo(90));
                Assert.That(result.Value.LuckyDiceSucceeded, Is.True);
                Assert.That(progression.ExperiencePoints, Is.EqualTo(90));
                Assert.That(progression.GetResearchGemstoneBalance("gem.garnet"), Is.EqualTo(before + result.Value.GarnetEarned));
                Assert.That(progression.GetResearchGemstoneBalance("gem.dragon"), Is.EqualTo(dragonBefore + 3));
                Assert.That(progression.GrantSettledRun(result.Value), Is.True);
                Assert.That(progression.GetResearchGemstoneBalance("gem.garnet"), Is.EqualTo(before + result.Value.GarnetEarned));
                Assert.That(progression.GetResearchGemstoneBalance("gem.dragon"), Is.EqualTo(dragonBefore + 3));
            }
            finally
            {
                if (luck != null) { luck.gameplay.rewardMultiplier.diceSides = oldDiceSides; luck.gameplay.rewardMultiplier.winningFace = oldWinningFace; luck.gameplay.rewardMultiplier.rewardMultiplier = oldLuckMultiplier; }
                if (chestCard != null) { chestCard.gameplay.treasureChest.chancePercent = oldChestChance; chestCard.gameplay.treasureChest.spawnCount = oldCount; }
                if (range != null) { range.gameplay.cursorRange.intervalSeconds = oldInterval; range.gameplay.cursorRange.chancePercent = oldRangeChance; range.gameplay.cursorRange.durationSeconds = oldDuration; range.gameplay.cursorRange.rangeIncreasePercent = oldIncrease; }
                if (xp != null) xp.gameplay.normalMonsterExperience.bonusPercent = oldXp;
                if (chestStats != null && chestExperienceField != null) chestExperienceField.SetValue(chestStats, oldChestExperience);
                if (chestStats != null && chestBonusIdField != null) chestBonusIdField.SetValue(chestStats, oldChestBonusId);
                if (chestStats != null && chestBonusAmountField != null) chestBonusAmountField.SetValue(chestStats, oldChestBonusAmount);
                if (chestStats != null && chestBonusChanceField != null) chestBonusChanceField.SetValue(chestStats, oldChestBonusChance);
                if (hunt != null) hunt.ResetPrototypeRun();
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++) if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator BossRunSkipsGuaranteedChestAndKeepsBossRewardsAndExperience()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default; HuntManager hunt = null; TraitCardDefinition chestCard = null;
            float originalChance = 0; int originalCount = 0;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData { ownedIds = new List<string> { Owned[1], Owned[3] } }), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                var progression = Find<TraitScreenController>(scene);
                chestCard = progression.GetTraitCard(Owned[1]); originalChance = chestCard.gameplay.treasureChest.chancePercent;
                originalCount = chestCard.gameplay.treasureChest.spawnCount;
                chestCard.gameplay.treasureChest.chancePercent = 100; chestCard.gameplay.treasureChest.spawnCount = 1;
                hunt = Find<HuntManager>(scene); SetField(hunt, "playEntranceSequence", false);
                SetField(hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
                hunt.BeginBossStage(1);
                var combat = Find<CombatRunController>(scene); var spawner = Find<MonsterSpawner>(scene);
                Assert.That(combat.IsRunning && combat.IsBossRun, Is.True);
                var coordinator = (RunCoordinator)Field(hunt, "_runCoordinator");
                RunResult? result = null; coordinator.Completed += value => result = value;
                var boss = spawner.BossTarget;
                Assert.That(combat.TraitChestSpawns, Is.Empty);
                Assert.That(Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                    .Any(t => t.RunId == combat.CurrentRunId && t.IsTraitChest), Is.False);
                Assert.That(boss, Is.Not.Null); Assert.That(boss.IsTraitChest, Is.False);
                Assert.That(boss.CanBeAttackedByPets, Is.True);
                Assert.That(combat.DefeatedCount, Is.Zero);
                Assert.That(combat.GarnetEarned, Is.Zero);
                long bossGarnet = combat.BossClearRewards.Single(r => r.CurrencyId == "gem.garnet").Amount;
                long bossExperience = ((RunRequest)Field(combat, "_runRequest")).BossExperienceReward;
                Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, boss, boss.CurrentHealth), Is.True);
                Assert.That(result.HasValue, Is.True);
                Assert.That(result.Value.BossDefeated, Is.True);
                Assert.That(result.Value.DefeatedCount, Is.EqualTo(1));
                Assert.That(result.Value.ExperienceEarned, Is.EqualTo(bossExperience));
                Assert.That(result.Value.GarnetEarned, Is.EqualTo(bossGarnet));
            }
            finally
            {
                if (chestCard != null) { chestCard.gameplay.treasureChest.chancePercent = originalChance; chestCard.gameplay.treasureChest.spawnCount = originalCount; }
                if (hunt != null) hunt.ResetPrototypeRun();
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++) if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator BombCardPlacesMonsterBombsThatExplodeAfterAFuseWithoutPayingForThemselves()
        {
#if UNITY_EDITOR
            const string bombId = "trait_card.boom";
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default; HuntManager hunt = null; TraitCardDefinition card = null;
            int originalMin = 0, originalMax = 0;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, Array.Empty<string>(), null, null,
                    newTraitCards: new TraitCardProgressData { ownedIds = new List<string> { bombId } }), Is.True);
                scene = LoadMain(); yield return null; yield return null;
                card = Find<TraitScreenController>(scene).GetTraitCard(bombId);
                TraitCardBombFieldEffect field = card.gameplay.bombField;
                originalMin = field.minSpawnCount; originalMax = field.maxSpawnCount;
                field.minSpawnCount = 2; field.maxSpawnCount = 2;
                hunt = Find<HuntManager>(scene); SetField(hunt, "playEntranceSequence", false);
                SetField(hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
                hunt.BeginPrototypeRun();
                var combat = Find<CombatRunController>(scene);
                var runId = combat.CurrentRunId;
                var targets = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                    .Where(t => t.RunId == runId).ToArray();
                var bombs = targets.Where(t => t.IsTraitBomb).ToArray();
                Assert.That(bombs.Length, Is.EqualTo(2));
                Assert.That(Vector2.Distance(bombs[0].transform.position, bombs[1].transform.position),
                    Is.GreaterThanOrEqualTo(field.minSpacing - .001f));
                var first = bombs[0]; var second = bombs[1];
                // The fuse check needs an exact hit to leave 20% HP.
                SetField(combat.PlayerCombatStatsRuntime, "criticalChancePercent", 0f);
                Assert.That(first.MonsterId, Is.EqualTo(field.monsterDefinition.MonsterId));
                long health = (long)Math.Round(combat.PlayerCombatStatsRuntime.AttackPower *
                    (double)field.healthAttackMultiplier, MidpointRounding.AwayFromZero);
                Assert.That(first.MaxHealth, Is.EqualTo(health));

                var feedback = first.GetComponentInChildren<TraitBombFeedback>(true);
                Assert.That(feedback, Is.Not.Null);
                Assert.That(first.CanBeAttackedByPets, Is.False);
                Assert.That(combat.TryApplyPetDamage(runId, first, health), Is.False);
                Assert.That(combat.TryApplySkillDamage(runId, first, health), Is.False);
                Assert.That(first.CurrentHealth, Is.EqualTo(health));
                Assert.That(feedback.IsFuseLit, Is.False);

                // Only the cursor can light the fuse. Keep the other actors outside the test cursor.
                first.transform.position = combat.Battlefield.transform.position;
                foreach (var other in targets)
                    if (other != first) other.transform.position = first.transform.position + Vector3.right * 5f;
                Physics2D.SyncTransforms();
                var cursor = new GameObject("Bomb test cursor").AddComponent<CircleCollider2D>();
                cursor.transform.SetParent(combat.transform);
                cursor.transform.position = first.transform.Find("HitArea").GetComponent<BoxCollider2D>().bounds.center;
                cursor.radius = .05f;
                cursor.isTrigger = true;
                for (int i = 0; i < 4; i++)
                {
                    combat.AdvanceTime(combat.PlayerCombatStatsRuntime.AutoAttackIntervalSeconds);
                    Assert.That(combat.TryAttack(cursor), Is.True);
                    Assert.That(first.CurrentHealth, Is.EqualTo(health - i * combat.PlayerCombatStatsRuntime.AttackPower));
                    Assert.That(feedback.IsFuseLit, Is.False);
                    combat.AdvanceTime(combat.CursorAttackWindupSeconds);
                    Assert.That(first.CurrentHealth, Is.EqualTo(health - (i + 1) * combat.PlayerCombatStatsRuntime.AttackPower));
                    Assert.That(feedback.IsFuseLit, Is.EqualTo(i == 3));
                }
                cursor.enabled = false;

                // One ordinary monster and the other bomb stand inside the blast.
                var victim = targets.First(t => !t.IsTraitObject);
                Assert.That(victim.CanBeAttackedByPets, Is.True);
                victim.transform.position = first.transform.position;
                second.transform.position = first.transform.position;
                Physics2D.SyncTransforms();
                long victimHealth = victim.CurrentHealth;
                long secondHealth = second.CurrentHealth;
                int defeated = combat.DefeatedCount;
                long garnet = combat.GarnetEarned, experience = combat.ExperienceEarned;

                Assert.That(feedback.IsDangerous, Is.True, "A fifth of the health is left.");
                Assert.That(feedback.IsFuseLit, Is.True, "A red bomb explodes without another hit.");
                Assert.That(first.CurrentHealth, Is.GreaterThan(0));
                Assert.That(first.IsRegistered, Is.False);
                Assert.That(combat.TryApplySkillDamage(runId, first, 1), Is.False);
                Assert.That(combat.DefeatedCount, Is.EqualTo(defeated), "A bomb is not a monster kill.");
                Assert.That(combat.GarnetEarned, Is.EqualTo(garnet));
                Assert.That(combat.ExperienceEarned, Is.EqualTo(experience));

                combat.AdvanceTime(field.fuseSeconds * .5f);
                Assert.That(combat.ActiveTraitExplosionCount, Is.Zero, "The fuse is still burning.");
                combat.AdvanceTime(field.fuseSeconds);
                Assert.That(combat.ActiveTraitExplosionCount, Is.EqualTo(1));
                var blast = Object.FindObjectsByType<KillExplosionEffect>(FindObjectsSortMode.None)
                    .Single(effect => effect.ActiveVariantIndex >= 0);
                Assert.That(blast.AreaSize.x, Is.EqualTo(16.2f * combat.SpatialSkillScale).Within(.001f));
                Assert.That(blast.AreaSize.y, Is.EqualTo(16.2f * combat.SpatialSkillScale).Within(.001f));
                Assert.That(first.gameObject.activeSelf, Is.False);
                Assert.That(second.CurrentHealth, Is.EqualTo(secondHealth), "Bombs never set each other off.");
                Assert.That(!victim.IsActive || victim.CurrentHealth < victimHealth, Is.True);

                hunt.EndPrototypeRun(); yield return null;
                Assert.That(Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                    .Any(t => t.IsTraitBomb), Is.False, "Unbroken bombs leave with the battle.");
            }
            finally
            {
                if (card != null && originalMax > 0)
                {
                    card.gameplay.bombField.minSpawnCount = originalMin;
                    card.gameplay.bombField.maxSpawnCount = originalMax;
                }
                if (hunt != null) hunt.ResetPrototypeRun();
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++) if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

#if UNITY_EDITOR
        private static Scene LoadMain() => UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
        private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
        private static object Field(object value, string name) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(value);
        private static void SetField(object value, string name, object data) => value.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(value, data);
#endif
    }
}
