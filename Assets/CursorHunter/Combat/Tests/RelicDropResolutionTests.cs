using System.Collections.Generic;
using System.Reflection;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace CursorHunter.Combat.Tests
{
    public sealed class RelicDropResolutionTests
    {
        private static readonly RelicDropRulesCombatSnapshot Rules =
            new RelicDropRulesCombatSnapshot(1, "unownedOnly", "sumFixedChanceThenWeightedPick", true);

        [Test]
        public void TelescopeBoostsEachUnownedRelicByTenPercentBeforeWorldScaling()
        {
            var relics = new[] { Relic("first", false), Relic("second", false), Relic("owned", true) };
            float baseChance = CombatRunController.SumEligibleRelicDropChance(relics);
            const float bonus = .001f;
            float withTelescope = CombatRunController.SumEligibleRelicDropChance(relics, bonus);
            Assert.That(baseChance, Is.EqualTo(.02f).Within(.00001f));
            Assert.That(withTelescope, Is.EqualTo(1.1f * baseChance).Within(.00001f));
            Assert.That(CombatRunController.PassesRelicDropRoll(withTelescope, withTelescope), Is.False);
            Assert.That(CombatRunController.SelectRelicDropCandidate(relics, .0109f, bonus), Is.EqualTo("first"));
            Assert.That(CombatRunController.SelectRelicDropCandidate(relics, .0111f, bonus), Is.EqualTo("second"));
            relics[0] = Relic("first", true);
            Assert.That(CombatRunController.SumEligibleRelicDropChance(relics, bonus), Is.EqualTo(.011f).Within(.00001f));
        }

        [Test]
        public void SurvivingCarrierCountsAsAnAppearanceWithoutGrantingOwnership()
        {
            var root = new GameObject("Unclaimed carrier test");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = Request(RunMode.NormalField);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10L, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(GuaranteedRelics(), Rules), Is.True);
                Spawn(combat, root.transform, request.RunId, "monster.survivor");
                Assert.That(combat.CommitStart(), Is.True);
                Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(result.RelicCarrierSpawned, Is.True);
                Assert.That(result.RelicAwards, Is.Empty);
                Assert.That(combat.PrepareRun(Request(RunMode.NormalField), new CombatSnapshot(10L, 1f, 0f, 1)), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out result), Is.True);
                Assert.That(result.RelicCarrierSpawned, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(RunMode.NormalField)]
        [TestCase(RunMode.Boss)]
        public void SpawnedCarrierDisplaysOneRelicAndSettlesItOnlyWhenKilled(RunMode mode)
        {
            var root = new GameObject("Relic carrier test");
            var texture = new Texture2D(32, 32);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 32, 32), Vector2.one * .5f, 32);
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = Request(mode);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10L, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(GuaranteedRelics(), Rules, _ => sprite), Is.True);

                var carrier = Spawn(combat, root.transform, request.RunId, "monster.any_species");
                Assert.That(carrier.CarriedRelicId, Is.EqualTo("first"));
                var icon = carrier.transform.Find("CarriedRelic").GetComponent<SpriteRenderer>();
                Assert.That(icon.sprite, Is.SameAs(sprite));
                Assert.That(icon.gameObject.activeInHierarchy, Is.True);
                var other = Spawn(combat, root.transform, request.RunId, "monster.another_species");
                Assert.That(other.CarriedRelicId, Is.Null);
                var rewards = new List<CombatRewardResolved>();
                combat.RewardResolved += rewards.Add;
                Assert.That(rewards, Is.Empty);

                Assert.That(combat.CommitStart(), Is.True);
                if (mode == RunMode.NormalField)
                {
                    Assert.That(combat.TryApplySkillDamage(request.RunId, other, 100L), Is.True);
                    Assert.That(rewards[0].RelicAwardId, Is.Empty);
                }
                Assert.That(combat.TryApplySkillDamage(request.RunId, carrier, 100L), Is.True);
                Assert.That(rewards[^1].RelicAwardId, Is.EqualTo("first"));
                Assert.That(carrier.CarriedRelicId, Is.Null);
                Assert.That(icon.gameObject.activeSelf, Is.False);
                if (mode == RunMode.NormalField)
                {
                    var later = Spawn(combat, root.transform, request.RunId, "monster.later");
                    Assert.That(later.CarriedRelicId, Is.Null);
                }
                var end = mode == RunMode.Boss ? RunEndReason.BossDefeated : RunEndReason.TimeExpired;
                Assert.That(combat.TryCompleteRun(end, RunSettlementPolicy.Eligible, out RunResult result), Is.True);
                CollectionAssert.AreEqual(new[] { "first" }, result.RelicAwards);

                var next = Request(mode);
                Assert.That(combat.PrepareRun(next, new CombatSnapshot(10L, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(GuaranteedRelics("second"), Rules), Is.True);
                Assert.That(Spawn(combat, root.transform, next.RunId, "monster.any_species").CarriedRelicId, Is.EqualTo("second"));
                Assert.That(combat.CommitStart(), Is.True);
                Assert.That(combat.TryCompleteRun(RunEndReason.UserExit, RunSettlementPolicy.Eligible, out var left), Is.True);
                Assert.That(left.RelicAwards, Is.Empty, "Leaving a live carrier does not award its relic.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [TestCase(RunMode.NormalField)]
        [TestCase(RunMode.Boss)]
        public void AcquiringACarriedRelicElsewherePreventsItsKillReward(RunMode mode)
        {
            var root = new GameObject("Live relic ownership test");
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var owned = new HashSet<string>();
                var request = Request(mode);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(GuaranteedRelics(), Rules, _ => sprite, owned.Contains), Is.True);
                var target = Spawn(combat, root.transform, request.RunId, "monster.any");
                var icon = target.GetComponentInChildren<SpriteRenderer>();
                Assert.That(target.CarriedRelicId, Is.EqualTo("first"));
                Assert.That(icon.sprite, Is.SameAs(sprite));
                Assert.That(combat.CommitStart(), Is.True);
                owned.Add("first");
                combat.RefreshCarriedRelicOwnership();
                Assert.That(target.CarriedRelicId, Is.Null);
                Assert.That(icon.gameObject.activeInHierarchy, Is.False);
                Assert.That(Spawn(combat, root.transform, request.RunId, "monster.other").CarriedRelicId, Is.Null);
                var rewards = new List<CombatRewardResolved>();
                combat.RewardResolved += rewards.Add;
                Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                Assert.That(rewards[0].RelicAwardId, Is.Empty);
                var end = mode == RunMode.Boss ? RunEndReason.BossDefeated : RunEndReason.TimeExpired;
                Assert.That(combat.TryCompleteRun(end, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(result.RelicAwards, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [TestCase(RunMode.NormalField, 1, 26L, 12L, 132L, 1)]
        [TestCase(RunMode.Boss, 1, 20L, 10L, 120L, 1)]
        [TestCase(RunMode.Boss, RunRequest.FinalBossStage, 10L, 5L, 120L, 0)]
        public void CloverSignalsOnceForAllDoubledGemsAndSkipsFixedRaidPayout(
            RunMode mode, int stage, long garnet, long topaz, long experience, int expectedSignals)
        {
            var root = new GameObject("Relic reward test");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = Request(mode, bossStage: stage);
                var relics = GuaranteedRelics();
                relics[1] = OwnedRelic("clover", "doubleGemRewardChancePercent", 100f);
                relics[2] = OwnedRelic("meat", "experienceGainPercent", 20f);
                relics[3] = OwnedRelic("compass", "fieldRewardBonusPercent", 10f);
                relics[4] = OwnedRelic("chest", "monsterKillRewardPercent", 20f);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10L, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(relics, Rules), Is.True);
                var monster = Spawn(combat, root.transform, request.RunId, "monster.rewards");
                var signals = new List<Vector3>();
                combat.CloverTriggered += signals.Add;
                var position = new Vector3(-3f, 2f, 0f);
                monster.transform.position = position;
                combat.DamageApplied += _ => monster.transform.position = Vector3.zero;
                Assert.That(combat.CommitStart(), Is.True);
                Assert.That(combat.TryApplySkillDamage(request.RunId, monster, 100L), Is.True);
                Assert.That(signals.Count, Is.EqualTo(expectedSignals));
                if (expectedSignals > 0) Assert.That(signals[0], Is.EqualTo(position));
                Assert.That(combat.GetResourceEarned("gem.garnet"), Is.EqualTo(garnet));
                Assert.That(combat.GetResourceEarned("gem.topaz"), Is.EqualTo(topaz));
                Assert.That(combat.ExperienceEarned, Is.EqualTo(experience));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase("gem.topaz", 5L, 1)]
        [TestCase("gem.topaz", 0L, 0)]
        [TestCase("gem.topaz", long.MaxValue, 0)]
        [TestCase("other", 5L, 0)]
        public void CloverRequiresAPositiveCommittedGemReward(string currency, long amount, int expectedSignals)
        {
            var root = new GameObject("Clover reward test");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = Request(RunMode.NormalField);
                var relics = GuaranteedRelics();
                relics[1] = OwnedRelic("clover", "doubleGemRewardChancePercent", 100f);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(relics, Rules), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                var monster = new GameObject("Monster").AddComponent<MonsterCombatTarget>();
                monster.transform.SetParent(root.transform);
                monster.Initialize(new SpawnSnapshot("monster.test", "test", 1, 1, 1, 1, 0,
                    currency, amount, 100f, experienceReward: 10), request.RunId);
                int signals = 0;
                RunEndReason? abort = null;
                combat.CloverTriggered += _ => signals++;
                combat.AbortRequested += reason => abort = reason;
                Assert.That(combat.TryApplySkillDamage(request.RunId, monster, 10L), Is.True);
                Assert.That(signals, Is.EqualTo(expectedSignals));
                if (amount == long.MaxValue) Assert.That(abort, Is.EqualTo(RunEndReason.NumericOverflow));
                else Assert.That(abort, Is.Null);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void KrakenTriggersOnEachExecutionButRevivedMonsterCannotPayCloverAgain()
        {
            var root = new GameObject("Kraken execution test");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = Request(RunMode.NormalField);
                var relics = GuaranteedRelics();
                relics[1] = OwnedRelic("kraken", "lowHealthExecuteChancePercent", 100f, 30f);
                relics[2] = OwnedRelic("clover", "doubleGemRewardChancePercent", 100f);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(relics, Rules), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                var monster = Spawn(combat, root.transform, request.RunId, "monster.test", 100);
                var position = new Vector3(2f, 3f, 0f);
                monster.transform.position = position;
                var executions = new List<Vector3>();
                var doubles = new List<Vector3>();
                combat.KrakenEyeTriggered += executions.Add;
                combat.CloverTriggered += doubles.Add;
                Assert.That(combat.TryApplySkillDamage(request.RunId, monster, 70), Is.True);
                Assert.That(executions, Is.Empty);
                Assert.That(doubles, Is.Empty);
                Assert.That(combat.TryApplySkillDamage(request.RunId, monster, 1), Is.True);
                Assert.That(monster.IsDead, Is.True);
                Assert.That(combat.TryApplySkillDamage(request.RunId, monster, 1), Is.False);
                CollectionAssert.AreEqual(new[] { position }, executions);
                CollectionAssert.AreEqual(new[] { position }, doubles);

                var source = Spawn(combat, root.transform, request.RunId, "monster.reviver");
                MonsterCombatTarget.ReviveNearbyAllies(source, 10f, .25f);
                Assert.That(monster.IsActive, Is.True);
                Assert.That(combat.TryApplySkillDamage(request.RunId, monster, 1), Is.True);
                Assert.That(monster.IsDead, Is.True);
                CollectionAssert.AreEqual(new[] { position, position }, executions);
                CollectionAssert.AreEqual(new[] { position }, doubles);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(99L, 39L, 33L)]
        [TestCase(100L, 30L, 25L)]
        public void AllSkillDamageIncludesPetAndArcherChecksMaxHpAtTheBoundary(long hp, long first, long second)
        {
            var root = new GameObject("Relic damage test");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = Request(RunMode.NormalField);
                var relics = GuaranteedRelics();
                relics[1] = OwnedRelic("blue", "skillDamagePercent", 25f);
                relics[2] = OwnedRelic("bow", "damageAgainstLowMaxHealthPercent", 30f, 100f);
                relics[3] = OwnedRelic("stone", "fullHealthFirstHitDamagePercent", 20f);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(20L, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(relics, Rules), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                var monster = Spawn(combat, root.transform, request.RunId, "monster.damage", hp);
                Assert.That(combat.TryApplySkillDamage(request.RunId, monster, 20L), Is.True);
                Assert.That(monster.CurrentHealth, Is.EqualTo(hp - first));
                Assert.That(combat.TryApplyPetDamage(request.RunId, monster, 20L), Is.True);
                Assert.That(monster.CurrentHealth, Is.EqualTo(hp - first - second));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void DiceRollsExactlyOneNormalBattleEffectAndNeverRollsForBoss()
        {
            var root = new GameObject("Lucky Dice test");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var relics = GuaranteedRelics();
                relics[1] = OwnedRelic("dice", "randomNormalRunEffect", 10f, 5f);
                var effects = new HashSet<LuckyDiceEffect>();
                for (ulong seed = 0; seed < 24UL; seed++)
                {
                    var request = Request(RunMode.NormalField, seed);
                    Assert.That(combat.PrepareRun(request, new CombatSnapshot(20L, 1f, 0f, 1)), Is.True);
                    Assert.That(combat.ConfigureRelics(relics, Rules), Is.True);
                    var effect = combat.RolledLuckyDiceEffect;
                    effects.Add(effect);
                    var body = new SpawnSnapshot("monster.dice", "visual", 100L, 1f, 1, 10, 0L);
                    Assert.That(combat.ApplyRelicMonsterHealth(body).MaxHealth,
                        Is.EqualTo(effect == LuckyDiceEffect.MonsterHealth ? 95 : 100));
                    Assert.That(combat.ConfigureRelics(relics, Rules), Is.True);
                    Assert.That(combat.RolledLuckyDiceEffect, Is.EqualTo(effect));
                    Assert.That(combat.CancelPreparedRun(), Is.True);
                }
                CollectionAssert.AreEquivalent(new[] { LuckyDiceEffect.Experience, LuckyDiceEffect.MonsterHealth }, effects);
                Assert.That(combat.PrepareRun(Request(RunMode.Boss), new CombatSnapshot(20L, 1f, 0f, 1)), Is.True);
                Assert.That(combat.ConfigureRelics(relics, Rules), Is.True);
                Assert.That(combat.RolledLuckyDiceEffect, Is.EqualTo(LuckyDiceEffect.None));
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static RunRequest Request(RunMode mode, ulong seed = 0UL, int bossStage = 1)
        {
            var rewards = new[] { new ResourceRewardSnapshot("gem.garnet", 10), new ResourceRewardSnapshot("gem.topaz", 5) };
            return new RunRequest(RunId.Create(), 4, 5, mode, mode == RunMode.Boss ? "boss.test" : null, seed, 30f,
                bossStage: bossStage, bossClearRewards: mode == RunMode.Boss ? rewards : null, bossExperienceReward: 100);
        }

        private static MonsterCombatTarget Spawn(CombatRunController combat, Transform parent, RunId runId, string monsterId, long hp = 1L)
        {
            var instance = new GameObject(monsterId);
            instance.transform.SetParent(parent);
            var monster = instance.AddComponent<MonsterCombatTarget>();
            monster.Initialize(new SpawnSnapshot(monsterId, "test.visual", hp, 1f, 1, 10,
                10L, "gem.topaz", 5L, 100f, experienceReward: 100L), runId);
            combat.AssignSpawnRelic(monster);
            return monster;
        }

        private static RelicCombatSnapshot[] GuaranteedRelics(string winner = "first")
        {
            var relics = new RelicCombatSnapshot[20];
            for (int i = 0; i < relics.Length; i++)
                relics[i] = Relic(i == 0 ? winner : "filler." + i, false, i == 0 ? 100f : float.Epsilon);
            return relics;
        }

        private static RelicCombatSnapshot Relic(string id, bool owned,
            float dropChance = .01f, string effect = "cursorAttackDamagePercent", float value = 0f, float other = 0f) =>
            new RelicCombatSnapshot(id, owned, dropChance, effect, value, other);

        private static RelicCombatSnapshot OwnedRelic(string id, string effect, float value, float other = 0f) =>
            Relic(id, true, float.Epsilon, effect, value, other);
    }
}
