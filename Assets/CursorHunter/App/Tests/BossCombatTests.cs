using System;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CursorHunter.App.Tests
{
    public sealed class BossCombatTests
    {
        [TestCase(6)] [TestCase(7)] [TestCase(8)] [TestCase(9)] [TestCase(10)]
        [TestCase(11)] [TestCase(12)] [TestCase(13)] [TestCase(14)] [TestCase(15)]
        [TestCase(16)] [TestCase(17)] [TestCase(18)] [TestCase(19)] [TestCase(20)]
        public void LaterBossesKeepDistinctDedicatedVisualsAndStageAbilities(int stage)
        {
            var bosses = Resources.LoadAll<BossDefinition>("BossDefinitions");
            BossDefinition boss = bosses.Single(x => x.Stage == stage);
            GameObject Original(GameObject prefab) => PrefabUtility.GetCorrespondingObjectFromOriginalSource(prefab) ?? prefab;
            GameObject source = Original(boss.VisualPrefab);
            // Shared research art still uses distinct boss variants for the later stages.
            foreach (BossDefinition other in bosses.Where(x => x.Stage >= 6 && x.Stage != stage))
                Assert.That(source, Is.Not.SameAs(Original(other.VisualPrefab)), other.name);
            Assert.That(AssetDatabase.GetAssetPath(boss.VisualPrefab), Does.StartWith("Assets/CursorHunter/Combat/Prefabs/Monsters/BossVisuals/"));
            SpawnSnapshot snapshot = boss.CreateSnapshot();
            Assert.That(snapshot.SpecialAbility, Is.EqualTo(stage % 5 == 0
                ? MonsterSpecialAbility.Teleport : MonsterSpecialAbility.None));
            Assert.That(snapshot.MovementMode, Is.EqualTo(MonsterMovementMode.BoundedWander));
            Assert.That(snapshot.MoveSpeed, Is.EqualTo(0.6f).Within(0.001));
            if (stage == 20)
            {
                Assert.That(boss.VisualPrefab.GetComponent<DragonRaidVisual>(), Is.Not.Null);
                Assert.That(boss.GetDisplayName("en"), Is.EqualTo("Baby Dragon"));
                return;
            }
            var animator = boss.VisualPrefab.GetComponentInChildren<Animator>(true);
            Assert.That(animator, Is.Not.Null);
            Assert.That(animator.runtimeAnimatorController, Is.Not.Null);
            var death = animator.runtimeAnimatorController.animationClips.Where(x => x.name.Contains("Dead")).ToArray();
            Assert.That(death, Is.Not.Empty);
            Assert.That(death.All(x => !AnimationUtility.GetAnimationClipSettings(x).loopTime), Is.True);
            foreach (Transform child in boss.VisualPrefab.GetComponentsInChildren<Transform>(true))
                Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject), Is.Zero);
        }

        [Test]
        public void BossRosterMatchesResearchNamesAndSourceArtIncludingPrefabVariants()
        {
            GameObject Original(GameObject prefab) => PrefabUtility.GetCorrespondingObjectFromOriginalSource(prefab) ?? prefab;
            var roster = GameDataDocument.Load().information.monsters.Select(m => m.id).ToArray();
            var research = Resources.LoadAll<MonsterDefinition>("MonsterDefinitions")
                .Where(m => roster.Contains(m.MonsterId))
                .ToDictionary(m => Original(m.VisualPrefab));
            Assert.That(research.Count, Is.EqualTo(roster.Length));
            var expected = new Dictionary<int, string>
            {
                [1] = "monster.01", [2] = "monster.03", [3] = "monster.06",
                [4] = "monster.05", [5] = "monster.10", [17] = "monster.08"
            };
            foreach (var boss in Resources.LoadAll<BossDefinition>("BossDefinitions"))
            {
                bool shared = research.TryGetValue(Original(boss.VisualPrefab), out var monster);
                Assert.That(shared, Is.EqualTo(expected.ContainsKey(boss.Stage)), boss.BossId);
                if (!shared) continue;
                Assert.That(monster.MonsterId, Is.EqualTo(expected[boss.Stage]), boss.BossId);
                Assert.That(boss.DefaultDisplayName, Is.EqualTo(monster.DisplayName), boss.BossId);
            }
        }

        [Test]
        public void RaidFloorSumsUnlockedSpeciesAndDoesNotApplyWorldGemBonusTwice()
        {
            var bosses = Resources.LoadAll<BossDefinition>("BossDefinitions");
            var boss = bosses.Single(b => b.Stage == 1);
            var winter = WorldStageDefinition.LoadCatalog().Single(w => w.stableId == "winter");
            var player = new ProgressionCombatSnapshot(default, null, new[]
            {
                new MonsterCombatSnapshot("monster.01", true, 10, .5f, 1f, 24, "", 0, 0, 2),
                new MonsterCombatSnapshot("monster.06", true, 253, 1.25f, 1f, 0, "gem.sapphire", 6, 100),
                new MonsterCombatSnapshot("monster.07", true, 381, 2f, 1f, 0, "gem.sapphire", 2, 100),
                new MonsterCombatSnapshot("monster.08", false, 420, 1f, 1f, 0, "gem.sapphire", 600, 100)
            }, 25f);
            var result = HuntManager.CreateFirstClearRewards(boss, player, winter,
                id => id == "gem.garnet" || id == "gem.sapphire");
            Assert.That(result.Length, Is.EqualTo(2));
            // 50 waves of two, 1.5x production. The 1.2x winter payout is applied later by Combat.
            Assert.That(result.Single(x => x.CurrencyId == "gem.garnet").Amount, Is.EqualTo(5400));
            // 20 and 13 waves. Each species carries fractional production independently.
            decimal sapphire = 30 * 6 * 1.2m * 1.69m + 20 * 2 * 1.34375m * 1.69m;
            Assert.That(result.Single(x => x.CurrencyId == "gem.sapphire").Amount,
                Is.EqualTo((long)decimal.Ceiling(1.5m * sapphire)));
            var last = HuntManager.CreateFirstClearRewards(bosses.Single(b => b.Stage == 20), player, winter, _ => false);
            Assert.That(last.Length, Is.EqualTo(6));
            Assert.That(last.All(x => x.Amount == 499_500L), Is.True);
        }

        [Test]
        public void RaidFloorIncludesDurationSpawnAndRewardRelicsButNotRandomDoubling()
        {
            var player = new ProgressionCombatSnapshot(default, null,
                new[] { new MonsterCombatSnapshot("monster.01", true, 10, .5f, 1f, 24, "", 0, 0, 2) },
                25f, relics: new[]
                {
                    new RelicCombatSnapshot("relic.warrior_armor", true, .01f, "normalFieldDurationBonusSeconds", 5, 0),
                    new RelicCombatSnapshot("relic.megaphone", true, .01f, "monsterSpawnIntervalReductionPercent", 10, 0),
                    new RelicCombatSnapshot("relic.treasure_chest", true, .01f, "monsterKillRewardPercent", 20, 0),
                    new RelicCombatSnapshot("relic.compass", true, .01f, "fieldRewardBonusPercent", 10, 0),
                    new RelicCombatSnapshot("relic.four_leaf_clover", true, .01f, "doubleGemRewardChancePercent", 2, 0)
                });
            var boss = Resources.LoadAll<BossDefinition>("BossDefinitions").Single(b => b.Stage == 1);
            var result = HuntManager.CreateFirstClearRewards(boss, player, null, id => id == "gem.garnet");
            Assert.That(result.Single().Amount, Is.EqualTo((long)decimal.Ceiling(1.5m * 67 * 2 * 24 * 1.2m * 1.1m)));
        }

        [TestCase(39, 900)] // 585 garnets in 15 waves, below the first boss's base after scaling.
        [TestCase(40, 900)]
        [TestCase(41, 923)] // 615 x 1.5 = 922.5, rounded up once.
        public void FirstClearPaysTheHigherOfTheAuthoredRewardAndTheHarvestFloor(int value, long expected)
        {
            var player = new ProgressionCombatSnapshot(default, null,
                new[] { new MonsterCombatSnapshot("monster.01", true, 10, 1f, 1f, value, "", 0, 0, 1) }, 15f);
            var boss = Resources.Load<BossDefinition>("BossDefinitions/Boss01");
            var rewards = HuntManager.CreateFirstClearRewards(boss, player, null, id => id == "gem.garnet");
            Assert.That(rewards.Single().Amount, Is.EqualTo(expected));
        }

        [Test]
        public void RaidHealthTracksWorldUnlocksAndTheFinalPet()
        {
            long[] expected =
            {
                650, 1_950,                                 // Forest
                4_600, 7_350, 12_000,                       // Desert
                17_800, 25_500, 35_000, 46_000,             // Winter
                57_500, 73_500, 85_000, 98_000,             // Beach
                145_000, 170_000, 205_000, 240_000,         // Construction
                745_000, 885_000, 1_400_000_000             // Space
            };
            var health = Resources.LoadAll<BossDefinition>("BossDefinitions")
                .OrderBy(boss => boss.Stage).Select(boss => boss.CreateSnapshot().MaxHealth);
            Assert.That(health, Is.EqualTo(expected));
        }

        [TestCase(15, 35000, 2925, 950, 45)]
        [TestCase(16, 50000, 5720, 1900, 88)]
        [TestCase(17, 70000, 11050, 4000, 250)]
        [TestCase(18, 87500, 16250, 6000, 600)]
        [TestCase(19, 102500, 26000, 10000, 1000)]
        public void LateRaidsFundResearchOnlyWithAvailableCurrencies(int stage, int amethyst,
            int sapphire, int diamond, int dragon)
        {
            var boss = Resources.LoadAll<BossDefinition>("BossDefinitions").Single(b => b.Stage == stage);
            var rewards = boss.CreateClearRewards().ToDictionary(x => x.CurrencyId, x => x.Amount);
            Assert.That(rewards["gem.amethyst"], Is.EqualTo(amethyst));
            Assert.That(rewards["gem.sapphire"], Is.EqualTo(sapphire));
            Assert.That(rewards["gem.diamond"], Is.EqualTo(diamond));
            Assert.That(rewards["gem.dragon"], Is.EqualTo(dragon));
            var beforePandora = boss.CreateClearRewards(id => id != "gem.dragon");
            Assert.That(beforePandora.Any(x => x.CurrencyId == "gem.dragon"), Is.False);
            Assert.That(beforePandora.Single(x => x.CurrencyId == "gem.amethyst").Amount, Is.EqualTo(amethyst));
        }

        [Test]
        public void CatalogHasTwentyUniqueStagesWithOneBossAndExplicitRewards()
        {
            BossDefinition[] bosses = Resources.LoadAll<BossDefinition>("BossDefinitions");
            Assert.That(bosses.Length, Is.EqualTo(20));
            CollectionAssert.AreEquivalent(Enumerable.Range(1, 20), bosses.Select(x => x.Stage));
            Assert.That(bosses.Select(x => x.BossId).Distinct().Count(), Is.EqualTo(20));
            foreach (BossDefinition boss in bosses)
            {
                Assert.That(boss.IsValid, Is.True, boss.name);
                SpawnSnapshot spawn = boss.CreateSnapshot();
                Assert.That(spawn.IsValid, Is.True);
                Assert.That(spawn.PackSize, Is.EqualTo(1));
                Assert.That(spawn.AliveLimit, Is.EqualTo(1));
                Assert.That(spawn.SpecialAbility == MonsterSpecialAbility.Teleport, Is.EqualTo(boss.Stage % 5 == 0));
                Assert.That(spawn.HitAreaWidth, Is.EqualTo(2.7f).Within(.001f));
                Assert.That(spawn.HitAreaHeight, Is.EqualTo(3.15f).Within(.001f));
                float previousScale = 2f + .1f * ((boss.Stage - 1) / 5);
                Assert.That(spawn.VisualScale, Is.EqualTo(previousScale * 1.5f).Within(.001f));
                Assert.That(spawn.BonusDropAmount, Is.Zero);
                Assert.That(spawn.GarnetReward, Is.Zero, "The boss run owns the reward list.");
                var rewards = boss.CreateClearRewards();
                Assert.That(rewards.Length, Is.EqualTo(6));
                if (boss.Stage == BossDefinition.StageCount)
                    Assert.That(rewards.All(x => x.Amount == 499_500L), Is.True);
                Assert.That(rewards.Select(x => x.CurrencyId).Distinct().Count(), Is.EqualTo(rewards.Length));
                Assert.That(rewards.All(x => x.IsValid), Is.True);
                Assert.That(rewards.Single(x => x.CurrencyId == "gem.garnet").Amount, Is.GreaterThanOrEqualTo(400));
                var firstGem = boss.CreateClearRewards(id => id == "gem.garnet");
                Assert.That(firstGem.Length, Is.EqualTo(1));
                Assert.That(firstGem[0].CurrencyId, Is.EqualTo("gem.garnet"));
            }
            Assert.That(HuntManager.GetRunDuration(RunMode.Boss, null), Is.EqualTo(30));
        }

        [TestCase(29.99f, true)]
        [TestCase(30f, false)]
        public void LethalHitBeforeDeadlineWinsOnceAndExactDeadlineFails(float elapsed, bool wins)
        {
            var go = new GameObject("Boss combat test");
            try
            {
                var combat = go.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 4, 1, RunMode.Boss, "boss.01", 1, 30, 1);
                Assert.That(combat.StartRun(request, new CombatSnapshot(10, 1, .5f, 1)), Is.True);
                var target = new Target(request.RunId);
                RunResult result = default;
                int completions = 0;
                combat.CompletionRequested += reason =>
                {
                    completions++;
                    Assert.That(combat.TryCompleteRun(reason, RunSettlementPolicy.Eligible, out result), Is.True);
                };
                combat.AdvanceTime(elapsed);
                Assert.That(combat.TryApplySkillDamage(request.RunId, target, 1000), Is.EqualTo(wins));
                combat.AdvanceTime(10);
                Assert.That(completions, Is.EqualTo(1));
                Assert.That(result.BossStage, Is.EqualTo(1));
                Assert.That(result.BossDefeated, Is.EqualTo(wins));
                Assert.That(result.GarnetEarned, Is.EqualTo(wins ? 1000 : 0));
                Assert.That(result.SettlementPolicy, Is.EqualTo(wins ? RunSettlementPolicy.Eligible : RunSettlementPolicy.Discard));
                Assert.That(combat.TryApplySkillDamage(request.RunId, target, 1000), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void BossReceiptAndProgressRoundTripWithWalletWithoutChangingLegacyFields()
        {
            const string key = "cursor_hunter.progression.v1";
            bool existed = PlayerPrefs.HasKey(key);
            string previous = PlayerPrefs.GetString(key);
            try
            {
                PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(1234, new long[] { 1234, 40 },
                    new[] { "stat.attack.01" }, new Dictionary<string, int>(),
                    new Dictionary<string, string>(), unlockedBossTier: 5,
                    ownedRelicIds: new[] { "relic.red_potion" },
                    highestBossStageCleared: 7,
                    settledBossRunIds: new[] { "boss-receipt" }), Is.True);
                Assert.That(TraitProgressionStore.TryLoad(out var loaded), Is.True);
                Assert.That(loaded.highestBossStageCleared, Is.EqualTo(7));
                Assert.That(loaded.settledBossRunIds, Is.EqualTo(new[] { "boss-receipt" }));
                Assert.That(loaded.garnetBalance, Is.EqualTo(1234));
                Assert.That(loaded.unlockedBossTier, Is.EqualTo(5));
                Assert.That(loaded.ownedRelicIds, Is.EqualTo(new[] { "relic.red_potion" }));
                PlayerPrefs.SetString(key, "{\"version\":4,\"garnetBalance\":99}");
                Assert.That(TraitProgressionStore.TryLoad(out loaded), Is.True);
                Assert.That(loaded.highestBossStageCleared, Is.Zero);
                Assert.That(loaded.settledBossRunIds, Is.Empty);
            }
            finally
            {
                if (existed) PlayerPrefs.SetString(key, previous); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BossRewardListIsCapturedAndOnlyPaidOnVictory(bool wins)
        {
            var go = new GameObject("Multi gemstone boss test");
            try
            {
                string[] ids = { "garnet", "topaz", "amethyst", "sapphire", "diamond", "dragon" };
                var rewards = ids.Select((id, i) => new ResourceRewardSnapshot("gem." + id, 100 + i)).ToArray();
                var request = new RunRequest(RunId.Create(), 4, 1, RunMode.Boss, "boss.20", 1, 30, 20, rewards,
                    worldGemstoneMultiplier: 2f);
                rewards[0] = new ResourceRewardSnapshot("gem.garnet", 9999);
                Assert.That(request.BossClearRewards[0].Amount, Is.EqualTo(100), "Copy at run start.");
                var combat = go.AddComponent<CombatRunController>();
                Assert.That(combat.StartRun(request, new CombatSnapshot(10, 1, .5f, 1)), Is.True);
                var target = new Target(request.RunId);
                RunResult result = default;
                int completed = 0, rewardEvents = 0;
                combat.RewardResolved += _ => rewardEvents++;
                combat.CompletionRequested += reason =>
                {
                    completed++;
                    Assert.That(combat.TryCompleteRun(reason, RunSettlementPolicy.Eligible, out result), Is.True);
                };
                if (wins) Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                else combat.AdvanceTime(30);
                Assert.That(result.BossDefeated, Is.EqualTo(wins));
                Assert.That(result.Rewards.Count, Is.EqualTo(wins ? 6 : 0));
                if (wins)
                    foreach (var reward in request.BossClearRewards)
                        Assert.That(result.Rewards.Single(x => x.CurrencyId == reward.CurrencyId).Amount, Is.EqualTo(reward.Amount));
                Assert.That(result.GarnetEarned, Is.EqualTo(wins ? 100 : 0), "Do not also pay the target's legacy drop.");
                Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.False);
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(rewardEvents, Is.EqualTo(wins ? 1 : 0));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void DuplicateOrInvalidBossRewardsAreRejectedBeforeCombat()
        {
            Assert.Throws<ArgumentException>(() => new RunRequest(RunId.Create(), 4, 1, RunMode.Boss,
                "boss.01", 1, 30, 1, new[] { new ResourceRewardSnapshot("gem.topaz", 5), new ResourceRewardSnapshot("gem.topaz", 10) }));
            Assert.Throws<ArgumentException>(() => new RunRequest(RunId.Create(), 4, 1, RunMode.Boss,
                "boss.01", 1, 30, 1, new[] { new ResourceRewardSnapshot("gem.topaz", 0) }));
        }

        private sealed class Target : ICombatTarget
        {
            public Target(RunId id) { RunId = id; }
            public RunId RunId { get; }
            public bool IsRegistered => true;
            public bool IsActive { get; private set; } = true;
            public long GarnetReward => 1000;
            public string BonusDropCurrencyId => string.Empty;
            public long BonusDropAmount => 0;
            public float BonusDropChancePercent => 0;
            public bool ApplyDamage(RunId id, long amount, out long effective, out bool killed)
            {
                killed = IsActive && id == RunId && amount > 0;
                effective = killed ? 10 : 0;
                if (killed) IsActive = false;
                return killed;
            }
        }
    }
}
