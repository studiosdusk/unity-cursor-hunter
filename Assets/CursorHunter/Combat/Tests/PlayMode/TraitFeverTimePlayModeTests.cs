using System.Collections;
using System.Collections.Generic;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitFeverTimePlayModeTests
    {
        [Test]
        public void EveryBossStageExcludesGuaranteedTraitChestsBeforeStart(
            [NUnit.Framework.Range(1, RunRequest.FinalBossStage)] int stage)
        {
            var root = new GameObject("Raid chest");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.Boss, "boss." + stage, 1, 30, stage);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                var chest = new SpawnSnapshot("trait.chest", "test", 1, 1, 1, 1, 100);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new TreasureChestTraitSnapshot("chest", 100, 1, chest) }), Is.True);
                Assert.That(combat.TraitChestSpawns, Is.Empty);
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator PiggyBankFreezesFirstHundredKillsOncePerFieldWithNoLifetimeCap()
        {
            var root = new GameObject("Piggy run");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                int paid = 0;
                combat.RewardResolved += reward =>
                {
                    if (reward.PiggyBank != null) ++paid;
                };
                foreach (int kills in new[] { 99, 1, 201, 99, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100 })
                {
                    var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, "", 1, 15);
                    Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                    Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                        new PiggyBankTraitSnapshot("bank", 100, 50) }), Is.True);
                    Assert.That(combat.CommitStart(), Is.True);
                    int paidBefore = paid;
                    for (int i = 0; i < kills; ++i)
                    {
                        var obj = new GameObject("Victim");
                        obj.transform.SetParent(root.transform);
                        var target = obj.AddComponent<MonsterCombatTarget>();
                        target.Initialize(new SpawnSnapshot("monster.piggy", "test", 1, 1, 1, 1, 7,
                            "gem.topaz", 3, 100, experienceReward: 15), request.RunId);
                        Assert.That(combat.TryApplySkillDamage(request.RunId, target, 10), Is.True);
                        Assert.That(paid - paidBefore, Is.EqualTo(i >= 99 ? 1 : 0));
                        if (i == 99)
                        {
                            Assert.That(combat.GarnetEarned, Is.EqualTo(1050));
                            Assert.That(combat.GetResourceEarned("gem.topaz"), Is.EqualTo(450));
                        }
                    }
                    bool eligible = kills >= 100;
                    long total = 7 * kills + (eligible ? 350 : 0);
                    Assert.That(combat.GarnetEarned, Is.EqualTo(total));
                    Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out var result), Is.True);
                    Assert.That(result.PiggyBank != null, Is.EqualTo(eligible));
                    Assert.That(result.GarnetEarned, Is.EqualTo(total));
                    int bonus = eligible ? 150 : 0;
                    Assert.That(result.Rewards, Has.Some.Matches<ResourceRewardSnapshot>(
                        r => r.CurrencyId == "gem.topaz" && r.Amount == 3 * kills + bonus && result.PiggyBankBonus(r) == bonus));
                    Assert.That(result.ExperienceEarned, Is.EqualTo(15 * kills));
                    Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out _), Is.False);
                    Assert.That(paid - paidBefore, Is.EqualTo(eligible ? 1 : 0));
                    yield return null;
                }
                Assert.That(paid, Is.EqualTo(12));
            }
            finally { Object.Destroy(root); }
            yield return null;
        }

        [TestCase(RunMode.NormalField, false, RunSettlementPolicy.Discard)]
        [TestCase(RunMode.NormalField, true, RunSettlementPolicy.Eligible)]
        [TestCase(RunMode.Boss, false, RunSettlementPolicy.Eligible)]
        public void PiggyBankExcludesDiscardEggAndRaid(RunMode mode, bool egg, RunSettlementPolicy policy)
        {
            var root = new GameObject("Excluded piggy run");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                bool boss = mode == RunMode.Boss;
                var request = new RunRequest(RunId.Create(), 1, 1, mode, boss ? "boss.01" : "", 1, 30,
                    boss ? 1 : 0, isDragonEggRun: egg);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new PiggyBankTraitSnapshot("bank", 1, 50) }), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                var obj = new GameObject("Victim");
                obj.transform.SetParent(root.transform);
                var target = obj.AddComponent<MonsterCombatTarget>();
                target.Initialize(new SpawnSnapshot(boss ? "boss.01" : "test", "test", 1, 1, 1, 1, 8), request.RunId);
                combat.TryApplySkillDamage(request.RunId, target, 10);
                var reason = boss ? RunEndReason.BossDefeated : RunEndReason.UserExit;
                Assert.That(combat.TryCompleteRun(reason, policy, out var result), Is.True);
                Assert.That(result.PiggyBank, Is.Null);
                Assert.That(result.GarnetEarned, Is.LessThanOrEqualTo(8));
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator PiggyBankAddsHalfAfterFeverAndLeavesExperienceToDice()
        {
            var root = new GameObject("PiggyCombat");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 15);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new PiggyBankTraitSnapshot("trait.piggy", 2, 50),
                    new FeverTimeTraitSnapshot("trait.fever", 5, 2),
                    new BattleRewardTraitSnapshot("trait.dice", 1, 1, 5) }), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                combat.AdvanceTime(10f);
                for (int i = 0; i < 2; i++)
                {
                    var obj = new GameObject("PiggyTarget");
                    obj.transform.SetParent(root.transform);
                    var target = obj.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.piggy", "test", 1, 1, 1, 1, 7,
                        "gem.topaz", 3, 100, experienceReward: 10), request.RunId);
                    Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                }
                Assert.That(combat.GarnetEarned, Is.EqualTo(42));
                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(result.GarnetEarned, Is.EqualTo(42));
                Assert.That(result.Rewards, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.topaz" && r.Amount == 18));
                Assert.That(result.ExperienceEarned, Is.EqualTo(200));
            }
            finally { Object.Destroy(root); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FeverCombinesWithRelicRewardsAndExperience()
        {
            var root = new GameObject("FeverRelicCombat");
            var victim = new GameObject("FeverRelicVictim");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 15);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                var relics = new RelicCombatSnapshot[20];
                for (int i = 0; i < relics.Length; i++)
                    relics[i] = new RelicCombatSnapshot("filler." + i, false, float.Epsilon, "cursorAttackDamagePercent", 0, 0);
                relics[0] = new RelicCombatSnapshot("reward", true, float.Epsilon, "monsterKillRewardPercent", 100, 0);
                relics[1] = new RelicCombatSnapshot("experience", true, float.Epsilon, "experienceGainPercent", 100, 0);
                var rules = new RelicDropRulesCombatSnapshot(1, "unownedOnly", "sumFixedChanceThenWeightedPick", true);
                Assert.That(combat.ConfigureRelics(relics, rules), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new FeverTimeTraitSnapshot("trait.fever", 5, 2) }), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                combat.AdvanceTime(10);
                victim.AddComponent<BoxCollider2D>();
                var target = victim.AddComponent<MonsterCombatTarget>();
                target.Initialize(new SpawnSnapshot("monster.fever", "test", 1, 1, 1, 1, 10,
                    "gem.topaz", 5, 100, experienceReward: 10), request.RunId);
                Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                Assert.That(combat.GarnetEarned, Is.EqualTo(40));
                Assert.That(combat.GetResourceEarned("gem.topaz"), Is.EqualTo(20));
                Assert.That(combat.ExperienceEarned, Is.EqualTo(40));
            }
            finally
            {
                Object.Destroy(victim);
                Object.Destroy(root);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FeverTimeDoublesGemstonesAndExperienceOnlyInTheFinalSeconds()
        {
            var objects = new List<GameObject>();
            try
            {
                var root = new GameObject("FeverCombat");
                objects.Add(root);
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 15);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new FeverTimeTraitSnapshot("trait.fever", 5, 2) }), Is.True);
                Assert.That(combat.CommitStart(), Is.True);

                void Kill()
                {
                    var obj = new GameObject("FeverTarget");
                    objects.Add(obj);
                    obj.transform.position = new Vector3(0f, 500f, 0f);
                    obj.AddComponent<BoxCollider2D>().size = Vector2.one;
                    var target = obj.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.fever", "test", 1, 1, 1, 1, 7,
                        "gem.topaz", 3, 100, experienceReward: 4), request.RunId);
                    Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                }

                combat.AdvanceTime(9.5f);
                Assert.That(combat.IsTraitFeverActive, Is.False);
                Kill();
                Assert.That(combat.GarnetEarned, Is.EqualTo(7));
                Assert.That(combat.GetResourceEarned("gem.topaz"), Is.EqualTo(3));
                Assert.That(combat.ExperienceEarned, Is.EqualTo(4));

                combat.AdvanceTime(.5f);
                Assert.That(combat.IsTraitFeverActive, Is.True);
                Kill();
                Assert.That(combat.GarnetEarned, Is.EqualTo(7 + 14));
                Assert.That(combat.GetResourceEarned("gem.topaz"), Is.EqualTo(3 + 6));
                Assert.That(combat.ExperienceEarned, Is.EqualTo(4 + 8));
                Assert.That(combat.DefeatedCount, Is.EqualTo(2));
                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Discard, out _),
                    Is.True);
                Assert.That(combat.IsTraitFeverActive, Is.False);
            }
            finally
            {
                foreach (var obj in objects) if (obj != null) Object.Destroy(obj);
            }
            yield return null;
        }
    }
}
