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
        [UnityTest]
        public IEnumerator PiggyBankRepeatsEveryTenForTestingAndDiscardDoesNotSaveProgress()
        {
            var root = new GameObject("PiggyRepeatCombat");
            var targets = new List<GameObject>();
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 15);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                var saved = new PiggyBankProgressSnapshot(9, new[] { new ResourceRewardSnapshot("gem.garnet", 100) });
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new PiggyBankTraitSnapshot("trait.piggy", saved, 10, 10) }), Is.True);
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
                Assert.That(payouts, Is.EqualTo(new long[] { 1010, 100 }));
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
                var saved = new PiggyBankProgressSnapshot(99, new[] {
                    new ResourceRewardSnapshot("gem.garnet", 100), new ResourceRewardSnapshot("gem.topaz", 20) });
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new PiggyBankTraitSnapshot("trait.piggy", saved, 10, 10),
                    new FeverTimeTraitSnapshot("trait.fever", 5, 2),
                    new BattleRewardTraitSnapshot("trait.dice", 1, 1, 5) }), Is.True);
                int paidCount = 0;
                combat.PiggyBankPaid += (_, rewards) => {
                    paidCount++;
                    Assert.That(rewards, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.garnet" && r.Amount == 1070));
                    Assert.That(rewards, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.topaz" && r.Amount == 230));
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
                Assert.That(result.GarnetEarned, Is.EqualTo(1098));
                Assert.That(result.Rewards, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.topaz" && r.Amount == 242));
                Assert.That(result.PiggyBankProgress.Kills, Is.EqualTo(1));
                Assert.That(result.PiggyBankProgress.Savings, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.garnet" && r.Amount == 7));
                Assert.That(result.PiggyBankProgress.Savings, Has.Some.Matches<ResourceRewardSnapshot>(r => r.CurrencyId == "gem.topaz" && r.Amount == 3));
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
