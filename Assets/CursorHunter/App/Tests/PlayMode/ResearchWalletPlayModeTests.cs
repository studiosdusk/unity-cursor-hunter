using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Contracts;
using CursorHunter.Progression;
using CursorHunter.Data;
using UnityEngine.UI;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CursorHunter.App.Tests
{
    public sealed class ResearchWalletPlayModeTests : ResearchStartFixture
    {
        private const string Key = "cursor_hunter.progression.v1";
        private const string BackupKey = Key + ".before-v6";
        private const string MainPath = "Assets/CursorHunter/App/Scenes/Main.unity";
        private Scene scene;
        private string previousProfile, previousBackup;

        [SetUp]
        public void IsolateProfile()
        {
            previousProfile = PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetString(Key) : null;
            previousBackup = PlayerPrefs.HasKey(BackupKey) ? PlayerPrefs.GetString(BackupKey) : null;
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey(BackupKey);
        }

        [UnityTearDown]
        public IEnumerator RestoreProfile()
        {
            if (scene.IsValid() && scene.isLoaded)
            {
                if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Research test teardown");
                yield return SceneManager.UnloadSceneAsync(scene);
            }
            if (previousProfile == null) PlayerPrefs.DeleteKey(Key); else PlayerPrefs.SetString(Key, previousProfile);
            if (previousBackup == null) PlayerPrefs.DeleteKey(BackupKey); else PlayerPrefs.SetString(BackupKey, previousBackup);
            PlayerPrefs.Save();
        }

        private IEnumerator LoadMain()
        {
            yield return SceneManager.LoadSceneAsync(MainPath, LoadSceneMode.Additive);
            scene = SceneManager.GetSceneByPath(MainPath);
            Assert.That(scene.isLoaded, Is.True);
            yield return null;
        }

        private static ResearchTestNode StartingAttack(ResearchTestMap map) =>
            map.nodes.Single(node => node.definition.gameplay.kind == ResearchEffectKind.CursorStat &&
                node.definition.gameplay.target == ResearchStat.Attack && node.requiredPrerequisites == 0);

        [UnityTest]
        public IEnumerator FreshWalletIgnoresOldBalancePatchAndKeepsEarnedGarnetOnReload()
        {
            const string patchKey = "cursor_hunter.balance_patch.game_data.v1";
            string previous = PlayerPrefs.HasKey(patchKey) ? PlayerPrefs.GetString(patchKey) : null;
            try
            {
                var patch = GameDataDocument.Load().information;
                patch.gemstones[0].amount = 245;
                PlayerPrefs.SetString(patchKey, GameInformationJson.Serialize(patch));
                yield return LoadMain();
                TraitScreenController Progression() => scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<TraitScreenController>(true)).Single();
                var progression = Progression();
                foreach (var gem in patch.gemstones)
                    Assert.That(progression.GetResearchGemstoneBalance(gem.id), Is.Zero, gem.id);
                var stump = progression.CreateCombatSnapshot().Monsters.Single(m => m.MonsterId == ResearchGameplay.StartingMonsterId);
                Assert.That(stump.Unlocked && stump.ProductionCount > 0 && stump.GarnetReward > 0, Is.True);
                Assert.That(progression.GrantResourceRewards(
                    new[] { new ResourceRewardSnapshot("gem.garnet", stump.GarnetReward) }), Is.True);
                yield return SceneManager.UnloadSceneAsync(scene);
                yield return LoadMain();
                Assert.That(Progression().GetResearchGemstoneBalance(0), Is.EqualTo(stump.GarnetReward));
            }
            finally
            {
                if (previous == null) PlayerPrefs.DeleteKey(patchKey); else PlayerPrefs.SetString(patchKey, previous);
            }
        }

        private static void AssertMoreExpensive(ResearchTestNode previous, int rank, ResearchPrice next, string id)
        {
            Assert.That(previous.TryGetPrice(rank, out var price), Is.True);
            var difference = new Dictionary<string, long>();
            for (int i = 0; i < next.Count; i++)
                difference.Add(next[i].currencyId, next[i].amount);
            for (int i = 0; i < price.Count; i++)
            {
                string gem = price[i].currencyId;
                Assert.That(difference.ContainsKey(gem), Is.True, id + " " + gem);
                difference[gem] -= price[i].amount;
            }
            Assert.That(difference.Values, Is.All.GreaterThanOrEqualTo(0L), id);
            Assert.That(difference.Values.Sum(), Is.Positive, id);
        }

        [UnityTest]
        public IEnumerator LiveBoardUsesAllSixRebalancedCurrenciesIncludingSecondaryCosts()
        {
            yield return LoadMain();
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var totals = new Dictionary<string, long>();
            int garnetRanks = 0;
            int topazRanks = 0;
            int sapphireRanks = 0;
            var stump = new Dictionary<string, (long garnet, long topaz)>();
            foreach (var node in map.nodes)
            for (int rank = 0; rank < node.definition.MaxRank; rank++)
            {
                Assert.That(node.TryGetPrice(rank, out var price), Is.True, node.placementId);
                if (rank > 0)
                    AssertMoreExpensive(node, rank - 1, price, node.placementId);
                else
                    foreach (var parent in node.prerequisites)
                        AssertMoreExpensive(parent, parent.definition.MaxRank - 1, price, node.placementId);
                long garnet = 0, topaz = 0;
                for (int i = 0; i < price.Count; ++i)
                {
                    totals.TryGetValue(price[i].currencyId, out var previous);
                    totals[price[i].currencyId] = previous + price[i].amount;
                    if (price[i].currencyId == "gem.garnet") garnet += price[i].amount;
                    if (price[i].currencyId == "gem.topaz") topaz += price[i].amount;
                    if (price[i].currencyId == "gem.sapphire")
                    {
                        ++sapphireRanks;
                        if (node.definition.stableId == "template.cursor.radius.04")
                            Assert.That(price[i].amount, Is.EqualTo(1150L));
                    }
                }
                if (topaz > 0) ++topazRanks;
                if (garnet > 0) ++garnetRanks;
                if (node.definition.stableId == "monster.04.unlock")
                    Assert.That((garnet, topaz), Is.EqualTo((3600L, 750L)));
                if (node.definition.stableId == "monster.05.unlock")
                    Assert.That((garnet, topaz), Is.EqualTo((4000L, 850L)));
                if (node.definition.stableId == "template.skill.tornado.unlock")
                    Assert.That((garnet, topaz), Is.EqualTo((4200L, 950L)));
                if (node.definition.stableId == "template.cursor.radius.03") Assert.That((garnet, topaz), Is.EqualTo((6500L, 2700L)));
                if (node.definition.stableId == "template.skill.thunder.unlock") Assert.That((garnet, topaz), Is.EqualTo((12500L, 6600L)));
                if (node.definition.stableId.StartsWith("template.monster.01."))
                    stump.Add(node.definition.stableId, (garnet, topaz));
            }
            Assert.That(garnetRanks, Is.EqualTo(176));
            Assert.That(totals["gem.garnet"], Is.EqualTo(6_372_785L));
            Assert.That(topazRanks, Is.EqualTo(157));
            Assert.That(totals["gem.topaz"], Is.EqualTo(4_663_978L));
            Assert.That(totals["gem.amethyst"], Is.EqualTo(1_491_740L));
            Assert.That(sapphireRanks, Is.EqualTo(88));
            Assert.That(totals["gem.sapphire"], Is.EqualTo(956_800L));
            Assert.That(totals["gem.diamond"], Is.EqualTo(416_830L));
            Assert.That(totals["gem.dragon"], Is.EqualTo(119_235L));
            Assert.That(stump["template.monster.01.spawn.01"], Is.EqualTo((120L, 0L)));
            Assert.That(stump["template.monster.01.value.01"], Is.EqualTo((150L, 0L)));
            Assert.That(stump["template.monster.01.spawn.02"], Is.EqualTo((200L, 0L)));
            Assert.That(stump["template.monster.01.value.02"], Is.EqualTo((240L, 0L)));
            Assert.That(stump["template.monster.01.spawn.03"], Is.EqualTo((540L, 100L)));
            Assert.That(stump["template.monster.01.value.03"], Is.EqualTo((600L, 140L)));
        }

        [UnityTest]
        public IEnumerator TornadoUnlockChargesTheDisplayedPriceAtTheNewGarnetThreshold()
        {
            yield return LoadMain();
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var tornado = map.nodes.Single(n => n.definition.stableId == "template.skill.tornado.unlock");
            var path = new Stack<ResearchTestNode>();
            var funds = new Dictionary<string, long>
            {
                ["gem.garnet"] = 4199, ["gem.topaz"] = 950, ["gem.amethyst"] = 80
            };
            for (var n = tornado; n.requiredPrerequisites > 0;)
            {
                n = n.prerequisites.Single();
                path.Push(n);
                Assert.That(n.TryGetPrice(0, out var price), Is.True);
                for (int i = 0; i < price.Count; ++i)
                    funds[price[i].currencyId] += price[i].amount;
            }
            Assert.That(map.progression.GrantResourceRewards(funds.Select(
                pair => new ResourceRewardSnapshot(pair.Key, pair.Value)).ToArray()), Is.True);
            foreach (var prerequisite in path) map.Purchase(prerequisite);

            Assert.That(tornado.IsUnlocked, Is.True);
            map.Purchase(tornado);
            Assert.That(tornado.rank, Is.Zero);
            Assert.That(map.progression.GetResearchGemstoneBalance(0), Is.EqualTo(4199));
            Assert.That(map.progression.GetResearchGemstoneBalance(1), Is.EqualTo(950));
            Assert.That(map.progression.GetResearchGemstoneBalance(2), Is.EqualTo(80));
            Assert.That(map.progression.GrantResourceRewards(
                new[] { new ResourceRewardSnapshot("gem.garnet", 1) }), Is.True);
            map.Select(tornado);
            var labels = map.tooltipPanel.GetComponentsInChildren<TMPro.TextMeshProUGUI>()
                .Where(t => t.name == "CostAmount").Select(t => t.text);
            Assert.That(labels, Is.EquivalentTo(new[] { CompactAmount.Price(4200, 4200),
                CompactAmount.Price(950, 950), CompactAmount.Price(80, 80) }));
            map.Purchase(tornado);
            Assert.That(tornado.rank, Is.EqualTo(1));
            foreach (var gem in funds.Keys) Assert.That(map.progression.GetResearchGemstoneBalance(gem), Is.Zero, gem);
        }

        [UnityTest]
        public IEnumerator TooltipKeepsMultiGemPricesClearAndPreviewsTheNextPurchase()
        {
            var funds = Enumerable.Repeat(1000000L, 6).ToArray();
            Assert.That(TraitProgressionStore.Save(funds[0], funds, null, null, null), Is.True);
            yield return LoadMain();
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var attack = map.nodes.First(n => n.definition.gameplay.kind == ResearchEffectKind.CursorStat &&
                n.definition.gameplay.target == ResearchStat.Attack && n.IsUnlocked && n.definition.MaxRank > 1);
            var start = map.progression.CreateCombatSnapshot().Combat.AttackPower;
            map.Select(attack);
            Assert.That(map.tooltipPanel.Find("Separator"), Is.Null);
            float initialHeight = map.tooltipPanel.rect.height;
            map.beforeValue.ForceMeshUpdate();
            string preview = map.beforeValue.GetParsedText();
            map.Purchase(attack);
            var upgraded = map.progression.CreateCombatSnapshot().Combat.AttackPower;
            Assert.That(upgraded, Is.GreaterThan(start));
            Assert.That(preview, Is.EqualTo($"{start} → {upgraded}"));
            map.beforeValue.ForceMeshUpdate();
            Assert.That(map.beforeValue.GetParsedText(), Does.StartWith(upgraded + " → "));

            // Vary the placement price without modifying any shared definition or buying another rank.
            for (int count = 6; count >= 1; count--)
            {
                var costs = PetDefinition.Currencies.Take(count).Select((id, i) =>
                    new ResearchCost { currencyId = id, amount = 123456 - i }).ToArray();
                attack.usePlacementCosts = true;
                attack.placementCosts = Enumerable.Repeat(costs[0], attack.definition.MaxRank).ToArray();
                attack.placementExtraCosts = new ResearchRankExtraCosts[attack.definition.MaxRank];
                attack.placementExtraCosts[attack.rank].items = costs.Skip(1).ToArray();
                map.Select(attack);
                Canvas.ForceUpdateCanvases();
                var amounts = map.tooltipPanel.GetComponentsInChildren<TMPro.TextMeshProUGUI>()
                    .Where(t => t.name == "CostAmount").ToArray();
                Assert.That(amounts.Length, Is.EqualTo(count > 1 ? count : 0));
                var footer = map.rankInfo.rectTransform;
                foreach (var amount in amounts)
                {
                    var rect = amount.rectTransform;
                    Assert.That(rect.anchoredPosition.y + rect.rect.yMin, Is.GreaterThan(footer.anchoredPosition.y + footer.rect.yMax));
                    Assert.That(amount.isTextOverflowing, Is.False, amount.text);
                }
            }
            Assert.That(map.tooltipPanel.rect.height, Is.EqualTo(initialHeight));
            Assert.That(attack.rank, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RangeLevelsOnlyChangePresentationWhileCombatUsesTheOriginalRadii()
        {
            yield return LoadMain();
            ResearchTestMap Board() => scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var map = Board();
            Assert.That(map.TryGetLayoutFingerprint(out var layout), Is.True);
            var otherRanks = map.nodes.Where(n => !n.definition.gameplay.IsRangeTier)
                .ToDictionary(n => n.placementId, n => n.definition.MaxRank);
            yield return SceneManager.UnloadSceneAsync(scene);
            var funds = Enumerable.Repeat(10000000L, 6).ToArray();
            Assert.That(TraitProgressionStore.Save(funds[0], funds, null, null, null,
                researchRanks: otherRanks, researchLayoutFingerprint: layout), Is.True);
            yield return LoadMain();
            map = Board();
            var tiers = map.nodes.Where(n => n.definition.gameplay.IsRangeTier)
                .OrderBy(n => n.definition.gameplay.templateTier).ToArray();
            float[] radii = { 1.7f, 2f, 2.5f, 3f, 3.5f, 4f };
            Assert.That(tiers.Length, Is.EqualTo(radii.Length - 1));
            float WorldRadius() => map.progression.CreateCombatSnapshot().Combat.RangeMultiplier *
                GameInformation.BaseAttackRadiusWorldUnits;
            Assert.That(WorldRadius(), Is.EqualTo(radii[0]).Within(.0001f));
            for (int i = 0; i < tiers.Length; i++)
            {
                map.Select(tiers[i]);
                map.beforeValue.ForceMeshUpdate();
                Assert.That(map.beforeValue.GetParsedText(), Is.EqualTo($"{i + 1} → {i + 2}"));
                map.Purchase(tiers[i]);
                map.beforeValue.ForceMeshUpdate();
                Assert.That(map.beforeValue.GetParsedText(), Is.EqualTo((i + 2).ToString()));
                Assert.That(WorldRadius(), Is.EqualTo(radii[i + 1]).Within(.0001f));
            }
        }

        [UnityTest]
        public IEnumerator SavedLiveResearchChangesOnlyThePurchasedCombatStats()
        {
#if UNITY_EDITOR
            Assert.That(TraitProgressionStore.Save(1500, new long[] { 1500, 0, 0, 0, 0, 0 },
                new[] { "stat.attack.01", "stat.attack.02" }, null, null), Is.True);
            yield return LoadMain();
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            map.gameObject.SetActive(true);
            yield return null;
            Assert.That(map.TryGetLayoutFingerprint(out string fingerprint), Is.True);
            var attack = StartingAttack(map);
            var radius = map.nodes.First(node => node.definition.gameplay.kind == ResearchEffectKind.CursorStat &&
                node.definition.gameplay.target == ResearchStat.Radius && node.prerequisites.Contains(attack));
            string attackId = attack.placementId, radiusId = radius.placementId;
            long attackDelta = (long)(attack.definition.ranks[0].levelDelta + attack.definition.ranks[1].levelDelta);
            float radiusDelta = radius.definition.ranks[0].levelDelta;
            Assert.That(attackDelta, Is.GreaterThan(0));
            Assert.That(radiusDelta, Is.GreaterThan(0));
            map.Purchase(attack);
            map.Purchase(attack);
            map.Select(radius);
            map.beforeValue.ForceMeshUpdate();
            Assert.That(map.beforeValue.GetParsedText(), Is.EqualTo("1 → 2"));
            map.Purchase(radius);
            Assert.That(attack.rank, Is.EqualTo(2));
            Assert.That(radius.rank, Is.EqualTo(1));
            Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
            Assert.That(saved.researchLayoutFingerprint, Is.EqualTo(fingerprint));
            Assert.That(saved.purchasedNodeIds, Does.Contain("stat.attack.02"));
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return LoadMain();
            var progression = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TraitScreenController>(true)).Single();
            Assert.That(progression.GetResearchRank(attackId), Is.EqualTo(2));
            Assert.That(progression.GetResearchRank(radiusId), Is.EqualTo(1));
            var bonuses = progression.CreateCursorCombatStatBonusesSnapshot();
            Assert.That(bonuses.AttackPowerDelta, Is.EqualTo(attackDelta));
            Assert.That(bonuses.AttackRadiusWorldUnitsDelta, Is.EqualTo(radiusDelta).Within(.0001f));
            Assert.That(bonuses.AttackCooldownSecondsDelta, Is.Zero);
            Assert.That(bonuses.CriticalChancePercentDelta, Is.Zero);
            Assert.That(bonuses.CriticalDamageMultiplierDelta, Is.Zero);
            Assert.That(bonuses.BossDamageMultiplierDelta, Is.Zero);
            var combatStats = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CursorHunter.Combat.PlayerCombatStatsRuntime>(true)).Single();
            var defaults = combatStats.Defaults;
            var hunt = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HuntManager>(true)).Single();
            hunt.BeginPrototypeRun();
            yield return null;
            Assert.That(combatStats.HasRunSnapshot, Is.True);
            Assert.That(combatStats.AttackPower, Is.EqualTo(defaults.AttackPower + attackDelta));
            Assert.That(defaults.AttackRadiusWorldUnits, Is.EqualTo(1.7f));
            Assert.That(combatStats.AttackRadiusWorldUnits, Is.EqualTo(2f));
            Assert.That(combatStats.AttackRadiusWorldUnits, Is.EqualTo(defaults.AttackRadiusWorldUnits + radiusDelta).Within(.0001f));
            Assert.That(combatStats.AttackCooldownSeconds, Is.EqualTo(defaults.AttackCooldownSeconds).Within(.0001f));
            Assert.That(combatStats.CriticalChancePercent, Is.EqualTo(defaults.CriticalChancePercent).Within(.0001f));
            Assert.That(combatStats.CriticalDamageMultiplier, Is.EqualTo(defaults.CriticalDamageMultiplier).Within(.0001f));
            Assert.That(combatStats.BossDamageMultiplier, Is.EqualTo(defaults.BossDamageMultiplier).Within(.0001f));
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator ResearchCostUsesConfiguredGemstoneAndPersistsRank()
        {
#if UNITY_EDITOR
            Assert.That(TraitProgressionStore.Save(1500, new long[] { 1500, 42, 3, 4, 5, 6 },
                new string[0], new Dictionary<string, int>(), new Dictionary<string, string>()), Is.True);
            yield return LoadMain();
            ResearchDefinition modified = null;
            try
            {
                yield return null;
                var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
                map.gameObject.SetActive(true);
                yield return null;
                var node = map.nodes[0];
                modified = Object.Instantiate(node.definition);
                modified.ranks = (ResearchRank[])node.definition.ranks.Clone();
                modified.ranks[0].cost = new ResearchCost { currencyId = "gem.topaz", amount = 7 };
                modified.ranks[1].cost = new ResearchCost { currencyId = "gem.topaz", amount = 7 };
                node.definition = modified;
                node.usePlacementCosts = true;
                node.placementCosts = modified.ranks.Select(rank => rank.cost).ToArray();
                node.placementCosts[0] = new ResearchCost { currencyId = "gem.garnet", amount = 7 };
                map.Select(node);
                Assert.That(map.gemIcon.GetComponent<Image>().sprite, Is.EqualTo(GemstoneIconCatalog.LoadDefault().GetIcon("gem.garnet")));
                node.placementCosts[0] = new ResearchCost { currencyId = "gem.topaz", amount = 7 };
                map.Select(node);
                Assert.That(map.progression.TryPurchaseResearchRank(node.placementId, 0, "gem.garnet", 0), Is.False,
                    "A caller cannot override the placement's configured currency or cost.");
                Assert.That(map.gemIcon.GetComponent<Image>().sprite, Is.EqualTo(GemstoneIconCatalog.LoadDefault().GetIcon("gem.topaz")));
                map.Purchase(node);
                Assert.That(node.rank, Is.EqualTo(1));
                Assert.That(map.progression.GetResearchGemstoneBalance(0), Is.EqualTo(1500));
                Assert.That(map.progression.GetResearchGemstoneBalance(1), Is.EqualTo(35));
                Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
                Assert.That(saved.gemstoneBalances[1], Is.EqualTo(35));
                Assert.That(saved.researchRanks.Single(entry => entry.placementId == node.placementId).rank, Is.EqualTo(1));
                Assert.That(map.progression.TryPurchaseResearchRank("bogus", 0, "gem.fake", 0), Is.False);
                string json = PlayerPrefs.GetString(Key);
                PlayerPrefs.SetString(Key, "{invalid}");
                LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
                map.Purchase(node);
                Assert.That(node.rank, Is.EqualTo(1));
                Assert.That(map.progression.GetResearchGemstoneBalance(1), Is.EqualTo(35));
                PlayerPrefs.SetString(Key, json);
            }
            finally
            {
                if (modified != null) Object.Destroy(modified);
            }
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator MainWalletPurchasesPersistWithoutReplacingLegacyData()
        {
#if UNITY_EDITOR
            const string currentCardId = "trait_card.hunting_wisdom";
            Assert.That(TraitProgressionStore.Save(1500, new long[] { 1500, 42, 3, 4, 5, 6 },
                new[] { "stat.attack.01", "stat.attack.02", "skill.retired.legacy" },
                new Dictionary<string, int> { ["skill.retired.legacy"] = 125 },
                new Dictionary<string, string> { ["skill.retired.legacy"] = "gem.garnet" },
                settledBossRunIds: new[] { "preserved-run" }, ownedTraitCardIds: new[] { "talent.might" },
                newTraitCards: new TraitCardProgressData { points = 3, ownedIds = new List<string> { currentCardId } }), Is.True);
            yield return LoadMain();
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            map.gameObject.SetActive(true);
            yield return null;
            Assert.That(map.progression, Is.Not.Null);
            Assert.That(map.gemstoneValues.Length, Is.EqualTo(6));
            var layout = map.transform.Find("CurrenctLayout");
            Assert.That(layout.childCount, Is.EqualTo(6));
            Assert.That(map.transform.Find("GemstonePanel").gameObject.activeSelf, Is.False);
            string[] ids = { "gem.garnet", "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon" };
            string[] balances = { "1.5k", "42", "3", "4", "5", "6" };
            for (int i = 0; i < ids.Length; i++)
            {
                var row = layout.GetChild(i);
                Assert.That(row.Find("Icon").GetComponent<Image>().sprite,
                    Is.EqualTo(GemstoneIconCatalog.LoadDefault().GetIcon(ids[i])));
                Assert.That(map.gemstoneValues[i].transform.parent, Is.EqualTo(row));
                Assert.That(map.gemstoneValues[i].text, Is.EqualTo(balances[i]));
            }
            Assert.That(map.gemstoneValues[0].text, Is.EqualTo("1.5k"));
            Assert.That(map.gemstoneValues[1].text, Is.EqualTo("42"));
            var first = StartingAttack(map);
            string attackId = first.placementId;
            long firstAttackDelta = (long)first.definition.ranks[0].levelDelta;
            Assert.That(firstAttackDelta, Is.GreaterThan(0));
            var combatStats = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CursorHunter.Combat.PlayerCombatStatsRuntime>(true)).Single();
            long baseAttack = combatStats.Defaults.AttackPower;
            Assert.That(first.rank, Is.Zero);
            Assert.That(map.progression.CreateCursorCombatStatBonusesSnapshot().AttackPowerDelta, Is.Zero,
                "Archived research and talent.might do not grant attack in the current card system.");
            Assert.That(first.TryGetCost(0, out var initialCost), Is.True);
            Assert.That(initialCost.currencyId, Is.EqualTo("gem.garnet"));
            long cost = initialCost.amount;
            map.Select(first);
            Assert.That(map.costValue.text, Is.EqualTo(CursorHunter.Contracts.CompactAmount.Format(cost)));
            map.Purchase(first);
            Assert.That(first.rank, Is.EqualTo(1));
            Assert.That(map.progression.CreateCursorCombatStatBonusesSnapshot().AttackPowerDelta, Is.EqualTo(firstAttackDelta));
            Assert.That(map.progression.CreateCombatSnapshot().Combat.AttackPower, Is.EqualTo(baseAttack + firstAttackDelta));
            Assert.That(map.progression.GetResearchGemstoneBalance(0), Is.EqualTo(1500 - cost));
            Assert.That(map.gemstoneValues[0].text, Is.EqualTo(CursorHunter.Contracts.CompactAmount.Format(1500 - cost)));
            Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
            Assert.That(saved.garnetBalance, Is.EqualTo(1500 - cost));
            Assert.That(saved.researchRanks.Single(x => x.placementId == first.placementId).rank, Is.EqualTo(1));
            Assert.That(saved.purchasedNodeIds, Does.Contain("stat.attack.01"));
            Assert.That(saved.purchasedNodeIds, Does.Contain("stat.attack.02"));
            Assert.That(saved.purchasedNodeIds, Does.Contain("skill.retired.legacy"));
            int retiredIndex = saved.purchasedNodeIds.IndexOf("skill.retired.legacy");
            Assert.That(saved.spentCosts[retiredIndex], Is.EqualTo(125));
            Assert.That(saved.spentCurrencyIds[retiredIndex], Is.EqualTo("gem.garnet"));
            Assert.That(saved.settledBossRunIds, Does.Contain("preserved-run"));
            Assert.That(saved.ownedTraitCardIds, Does.Contain("talent.might"));
            Assert.That(saved.newTraitCards.ownedIds, Is.EqualTo(new[] { currentCardId }));
            Assert.That(saved.newTraitCards.points, Is.EqualTo(3));
            Assert.That(map.TryGetLayoutFingerprint(out string fingerprint), Is.True);
            Assert.That(saved.researchLayoutFingerprint, Is.EqualTo(fingerprint));
            Assert.That(saved.gemstoneBalances[1], Is.EqualTo(42));
            Assert.That(map.progression.TryPurchaseResearchRank(first.placementId, 0, cost), Is.False);
            Assert.That(map.progression.GetResearchGemstoneBalance(0), Is.EqualTo(1500 - cost));
            string savedJson = PlayerPrefs.GetString(Key);
            PlayerPrefs.SetString(Key, "{invalid}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            map.Purchase(first);
            Assert.That(first.rank, Is.EqualTo(1), "A failed save must not advance the rank.");
            Assert.That(map.progression.GetResearchGemstoneBalance(0), Is.EqualTo(1500 - cost));
            PlayerPrefs.SetString(Key, savedJson);
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return LoadMain();
            yield return null;
            map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            map.gameObject.SetActive(true);
            yield return null;
            Assert.That(map.nodes.Single(node => node.placementId == attackId).rank, Is.EqualTo(1));
            Assert.That(map.progression.CreateCursorCombatStatBonusesSnapshot().AttackPowerDelta, Is.EqualTo(firstAttackDelta));
            Assert.That(map.progression.TraitCards.Points, Is.EqualTo(3));
            var effect = TraitCardCombatLoadout.Capture(map.progression).Effects.OfType<NormalExperienceTraitSnapshot>().Single();
            Assert.That(effect.CardId, Is.EqualTo(currentCardId));
            Assert.That(effect.BonusPercent, Is.EqualTo(map.progression.GetTraitCard(currentCardId).gameplay.normalMonsterExperience.bonusPercent));
            combatStats = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CursorHunter.Combat.PlayerCombatStatsRuntime>(true)).Single();
            var hunt = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CursorHunter.App.HuntManager>(true)).Single();
            hunt.BeginPrototypeRun();
            yield return null;
            Assert.That(combatStats.HasRunSnapshot, Is.True);
            Assert.That(combatStats.AttackPower, Is.EqualTo(baseAttack + firstAttackDelta), "The purchased live rank changes the real combat stat exactly once.");
            Assert.That(map.gemstoneValues[0].text, Is.EqualTo(CursorHunter.Contracts.CompactAmount.Format(1500 - cost)));
#else
            yield return null;
#endif
        }
    }
}
