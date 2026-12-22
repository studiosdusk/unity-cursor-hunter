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
        public IEnumerator PiggyBankResetsEveryRunAndStopsAtTen()
        {
            var saved = new PiggyBankProgressSnapshot(0);
            foreach ((int kills, int expected) in new[] { (99, 0), (100, 1), (123, 1), (77, 0), (250, 2), (500, 5), (250, 1), (100, 0) })
            {
                var root = new GameObject("Piggy run");
                try
                {
                    var combat = root.AddComponent<CombatRunController>();
                    var run = RunId.Create();
                    var request = new RunRequest(run, 1, 1, RunMode.NormalField, "", 1, 15);
                    Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                    var coins = new[] { new ResourceRewardSnapshot("gem.garnet", 1200) };
                    Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                        new PiggyBankTraitSnapshot("bank", saved, 100, coins) }), Is.True);
                    Assert.That(combat.CommitStart(), Is.True);
                    int paid = 0;
                    combat.PiggyBankPaid += (_, _) => paid++;
                    for (int i = 0; i < kills; i++)
                    {
                        var obj = new GameObject("Counted kill");
                        obj.transform.SetParent(root.transform);
                        var target = obj.AddComponent<MonsterCombatTarget>();
                        target.Initialize(new SpawnSnapshot("monster.10", "test", 1, 1, 1, 1, 0, "gem.dragon", 1, 100), run);
                        Assert.That(combat.TryApplySkillDamage(run, target, 10), Is.True);
                    }
                    Assert.That(paid, Is.EqualTo(expected));
                    Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out var result), Is.True);
                    Assert.That(result.GarnetEarned, Is.EqualTo(expected * 1200L));
                    // Pandora's 1.2x reward now also receives the 30% late-monster bonus.
                    Assert.That(result.Rewards, Has.Some.Matches<ResourceRewardSnapshot>(
                        r => r.CurrencyId == "gem.dragon" && r.Amount == kills * 156L / 100));
                    Assert.That(result.PiggyBankProgress.PaidCount, Is.EqualTo(saved.PaidCount + expected));
                    saved = result.PiggyBankProgress;
                }
                finally { Object.Destroy(root); }
                yield return null;
            }
            Assert.That(saved.Remaining, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PiggyBankLimitsProfilePaymentsAndDiscardDoesNotSaveProgress()
        {
            var root = new GameObject("PiggyRepeatCombat");
            var targets = new List<GameObject>();
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 15);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                var saved = new PiggyBankProgressSnapshot(8);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new PiggyBankTraitSnapshot("trait.piggy", saved, 4, new[] { new ResourceRewardSnapshot("gem.garnet", 1200) }) }), Is.True);
                var payouts = new List<long>();
                combat.PiggyBankPaid += (_, rewards) => payouts.Add(rewards[0].Amount);
                Assert.That(combat.CommitStart(), Is.True);
                for (int i = 0; i < 11; i++)
                {
                    var obj = new GameObject("PiggyRepeatTarget");
                    targets.Add(obj);
                    obj.transform.position = new Vector3(0f, 500f, 0f);
                    obj.AddComponent<BoxCollider2D>();
                    var target = obj.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.piggy", "test", 1, 1, 1, 1, 1), request.RunId);
                    Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                }
                Assert.That(payouts, Is.EqualTo(new long[] { 1200, 1200 }));
                Assert.That(combat.TryCompleteRun(RunEndReason.UserExit, RunSettlementPolicy.Discard, out var discarded), Is.True);
                Assert.That(discarded.PiggyBankProgress, Is.Null);
            }
            finally
            {
                foreach (var obj in targets) if (obj != null) Object.Destroy(obj);
                Object.Destroy(root);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PiggyBankPaysBaseDropsOnceAndExcludesOtherRewardMultipliers()
        {
            var root = new GameObject("PiggyCombat");
            var targets = new List<GameObject>();
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 15);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                var saved = new PiggyBankProgressSnapshot(9);
                var payout = new[] {
                    new ResourceRewardSnapshot("gem.garnet", 100), new ResourceRewardSnapshot("gem.topaz", 20) };
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new PiggyBankTraitSnapshot("trait.piggy", saved, 1, payout),
                    new FeverTimeTraitSnapshot("trait.fever", 5, 2),
                    new BattleRewardTraitSnapshot("trait.dice", 1, 1, 5) }), Is.True);
                int paidCount = 0;
                combat.PiggyBankPaid += (_, rewards) => {
                    paidCount++;
                    Assert.That(rewards, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.garnet" && r.Amount == 100));
                    Assert.That(rewards, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.topaz" && r.Amount == 20));
                };
                Assert.That(combat.CommitStart(), Is.True);
                combat.AdvanceTime(10f);
                for (int i = 0; i < 2; i++)
                {
                    var obj = new GameObject("PiggyTarget");
                    targets.Add(obj);
                    obj.transform.position = new Vector3(0f, 500f, 0f);
                    obj.AddComponent<BoxCollider2D>();
                    var target = obj.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.piggy", "test", 1, 1, 1, 1, 7,
                        "gem.topaz", 3, 100), request.RunId);
                    Assert.That(combat.TryApplySkillDamage(request.RunId, target, 100), Is.True);
                }
                Assert.That(paidCount, Is.EqualTo(1));
                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(result.GarnetEarned, Is.EqualTo(128));
                Assert.That(result.Rewards, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.topaz" && r.Amount == 32));
                Assert.That(result.PiggyBankProgress.PaidCount, Is.EqualTo(10));
            }
            finally
            {
                foreach (var obj in targets) if (obj != null) Object.Destroy(obj);
                Object.Destroy(root);
            }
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
