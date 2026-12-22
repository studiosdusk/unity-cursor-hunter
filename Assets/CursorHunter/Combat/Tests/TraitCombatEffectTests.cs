using System;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitCombatEffectTests
    {
        [TestCase(3L, false)]
        [TestCase(3L, true)]
        [TestCase(6148914691236517205L, true)]
        [TestCase(6148914691236517206L, true)]
        public void PiggyBankIgnoresChestKillsAndDiscardsOverflow(long topaz, bool killMonster)
        {
            var root = new GameObject("Chest-only field");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest("piggy-chest", 15f);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 0, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new PiggyBankTraitSnapshot("bank", 1, 50) }), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                var chest = new GameObject("Chest").AddComponent<MonsterCombatTarget>();
                chest.transform.SetParent(root.transform);
                chest.Initialize(new SpawnSnapshot("chest", "test", 1, 1, 1, 1, 5,
                    "gem.topaz", topaz, 100, experienceReward: 7), request.RunId);
                if (!killMonster) chest.MarkAsTraitChest();
                RunEndReason? abort = null;
                combat.AbortRequested += reason => abort = reason;
                Assert.That(combat.TryApplySkillDamage(request.RunId, chest, 10), Is.True);
                if (topaz > long.MaxValue - topaz / 2)
                {
                    Assert.That(abort, Is.EqualTo(RunEndReason.NumericOverflow));
                    Assert.That(combat.TryAbortRun(abort.Value, RunSettlementPolicy.Discard, out var discarded), Is.True);
                    Assert.That(discarded.SettlementPolicy, Is.EqualTo(RunSettlementPolicy.Discard));
                    Assert.That(discarded.Rewards, Is.Empty);
                    Assert.That(discarded.GarnetEarned, Is.Zero);
                    Assert.That(discarded.ExperienceEarned, Is.Zero);
                    return;
                }
                Assert.That(abort, Is.Null);
                Assert.That(combat.TryCompleteRun(RunEndReason.UserExit, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(result.DefeatedCount, Is.EqualTo(killMonster ? 1 : 0));
                Assert.That(result.SettlementPolicy, Is.EqualTo(RunSettlementPolicy.Eligible));
                Assert.That(result.PiggyBank != null, Is.EqualTo(killMonster));
                Assert.That(result.GarnetEarned, Is.EqualTo(killMonster ? 7 : 5));
                Assert.That(result.ExperienceEarned, Is.EqualTo(7));
                long bonus = killMonster ? topaz / 2 : 0;
                Assert.That(result.Rewards, Has.Some.Matches<ResourceRewardSnapshot>(
                    r => r.CurrencyId == "gem.topaz" && r.Amount == topaz + bonus && result.PiggyBankBonus(r) == bonus));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void OverflowAfterPiggyBankDiscardsAllGemsIncludingTheEarlierBonus()
        {
            var root = new GameObject("Bank overflow field");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest("bank-overflow", 15f);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 0, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new PiggyBankTraitSnapshot("bank", 1, 50) }), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                RunEndReason? abort = null;
                combat.AbortRequested += reason => abort = reason;
                foreach (long amount in new[] { 10L, long.MaxValue })
                {
                    var monster = new GameObject("Monster").AddComponent<MonsterCombatTarget>();
                    monster.transform.SetParent(root.transform);
                    monster.Initialize(new SpawnSnapshot("monster.test", "test", 1, 1, 1, 1, amount), request.RunId);
                    Assert.That(combat.TryApplySkillDamage(request.RunId, monster, 10), Is.True);
                    if (amount == 10) Assert.That(combat.GarnetEarned, Is.EqualTo(15));
                }
                Assert.That(abort, Is.EqualTo(RunEndReason.NumericOverflow));
                Assert.That(combat.TryAbortRun(abort.Value, RunSettlementPolicy.Discard, out var result), Is.True);
                Assert.That(result.GarnetEarned, Is.Zero);
                Assert.That(result.PiggyBank, Is.Null);
                Assert.That(result.Rewards, Is.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [TestCase("monster.02", 6, 100)]
        [TestCase("monster.03", 6, 101)]
        [TestCase("monster.02", 18, 302)]
        [TestCase("monster.03", 18, 304)]
        public void TopazHarvestIncludesOneThirdIncreaseAndCarriesFractions(string species, int amount, int expected)
        {
            var root = new GameObject("Topaz field");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest("topaz-harvest", 15f);
                Assert.That(combat.StartRun(request, new CombatSnapshot(10, 1, 0, 1)), Is.True);
                for (int i = 0; i < 10; i++)
                {
                    var target = new GameObject(species).AddComponent<MonsterCombatTarget>();
                    target.transform.SetParent(root.transform);
                    target.Initialize(new SpawnSnapshot(species, "test", 1, 1, 1, 1, 0,
                        "gem.topaz", amount, 100), request.RunId);
                    Assert.That(combat.TryApplySkillDamage(request.RunId, target, 10), Is.True);
                }
                Assert.That(combat.GetResourceEarned("gem.topaz"), Is.EqualTo(expected));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void DiceExperienceEffectRollsValidFacesAndRejectsOverflow()
        {
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new BattleRewardTraitSnapshot("trait.reward", 1, 1, 6) }, 42, out var effects), Is.True);
            Assert.That(effects.TryApplySettlementExperience(12, out var result, out int roll, out bool won, out float multiplier), Is.True);
            Assert.That((result, roll, won, multiplier), Is.EqualTo((72L, 1, true, 6f)));
            Assert.That(effects.TryApplySettlementExperience(long.MaxValue, out _, out _, out _, out _), Is.False);
            int hits = 0;
            for (ulong seed = 1; seed <= 1200; seed++)
            {
                Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                    new BattleRewardTraitSnapshot("trait.reward", 6, 6, 6) }, seed, out effects), Is.True);
                Assert.That(effects.TryApplySettlementExperience(12, out result, out roll, out won, out _), Is.True);
                Assert.That(roll, Is.InRange(1, 6));
                Assert.That(result, Is.EqualTo(won ? 72 : 12));
                if (won) hits++;
            }
            Assert.That(hits, Is.InRange(140, 260));
        }

        [Test]
        public void RangeEffectUsesRunTimeBoundariesAndIndependentRolls()
        {
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new CursorRangeTraitSnapshot("trait.range", 10, 100, 3, 50) }, 9, out var effects), Is.True);
            effects.Advance(9.99f, 30); Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(1f));
            effects.Advance(10f, 30); Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(1.5f));
            effects.Advance(12.99f, 30); Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(1.5f));
            effects.Advance(13f, 30); Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(1f));
            effects.Advance(20f, 30); Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(1.5f));
            effects.Advance(30f, 30); Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(1f));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new CursorRangeTraitSnapshot("trait.range", 10, 0, 3, 50) }, 9, out effects), Is.True);
            effects.Advance(25f, 30); Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(1f));
        }

        [Test]
        public void PermanentRangeStacksAdditivelyWithTimedRangeAndRejectsInvalidSnapshots()
        {
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new PermanentCursorRangeTraitSnapshot("trait.farsight", 100),
                new CursorRangeTraitSnapshot("trait.eagle", 10, 100, 5, 100) }, 9, out var effects), Is.True);
            Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(2f));
            effects.Advance(10f, 30f);
            Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(3f));
            effects.Advance(15f, 30f);
            Assert.That(effects.CursorRangeMultiplier, Is.EqualTo(2f));
            Assert.That(new PermanentCursorRangeTraitSnapshot("trait.farsight", -1).IsValid, Is.False);
            Assert.That(new PermanentCursorRangeTraitSnapshot("trait.farsight", float.NaN).IsValid, Is.False);
        }

        [Test]
        public void KillExplosionRollsOnlyWhenOwnedAndRejectsInvalidValues()
        {
            Assert.That(TraitCombatEffects.TryCreate(null, 3, out var effects), Is.True);
            Assert.That(effects.KillExplosionCount, Is.Zero);
            foreach (float chance in new[] { 0f, 100f })
            {
                Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                    Explosion(chance) }, 3, out effects), Is.True);
                Assert.That(effects.KillExplosionCount, Is.EqualTo(1));
                for (int i = 0; i < 20; i++) Assert.That(effects.TryRollKillExplosion(0), Is.EqualTo(chance > 0f));
            }
            Assert.That(Explosion(101f).IsValid, Is.False);
            Assert.That(new KillExplosionTraitSnapshot("trait.explosion", 20, 0, 4, 4, 0, 1, 1, 210, 1).IsValid, Is.False);
            Assert.That(new KillExplosionTraitSnapshot("trait.explosion", 20, 5, 4, 4, 0, 1, 1, 210, 0).IsValid, Is.False);
        }

        private static KillExplosionTraitSnapshot Explosion(float chance) =>
            new KillExplosionTraitSnapshot("trait.explosion", chance, 5, 4, 4, .1f, 1, 1, 210, 2);

        [Test]
        public void BombMarkNeverRollsOnOrdinaryKillsAndRejectsInvalidValues()
        {
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                Bomb(5f, .2f) }, 3, out var effects), Is.True);
            Assert.That(effects.BombMarks.Count, Is.EqualTo(1));
            Assert.That(effects.BombMarks[0].CardId, Is.EqualTo("trait.bomb"));
            Assert.That(effects.KillExplosionCount, Is.Zero);
            Assert.That(Bomb(0f, .2f).IsValid, Is.False);
            Assert.That(Bomb(5f, 1f).IsValid, Is.False);
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                Bomb(5f, .2f), Bomb(5f, .2f) }, 3, out _), Is.False);
        }

        [Test]
        public void CriticalBurstRollsOnlyWhenOwnedAndRejectsInvalidValues()
        {
            Assert.That(TraitCombatEffects.TryCreate(null, 3, out var effects), Is.True);
            Assert.That(effects.RollCriticalBurst(out float scale), Is.EqualTo(1f));
            Assert.That(scale, Is.EqualTo(1f));
            foreach (float chance in new[] { 0f, 100f })
            {
                Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                    new CriticalBurstTraitSnapshot("trait.burst", chance, 3, 1.5f) }, 3, out effects), Is.True);
                for (int i = 0; i < 20; i++)
                {
                    Assert.That(effects.RollCriticalBurst(out scale), Is.EqualTo(chance > 0f ? 3f : 1f));
                    Assert.That(scale, Is.EqualTo(chance > 0f ? 1.5f : 1f));
                }
            }
            Assert.That(new CriticalBurstTraitSnapshot("trait.burst", 101, 3, 1.5f).IsValid, Is.False);
            Assert.That(new CriticalBurstTraitSnapshot("trait.burst", 33, .5f, 1.5f).IsValid, Is.False);
            Assert.That(new CriticalBurstTraitSnapshot("trait.burst", 33, 3, 0).IsValid, Is.False);
        }

        [Test]
        public void FeverTimeMultipliesOnlyInTheFinalSecondsAndRejectsInvalidValues()
        {
            Assert.That(TraitCombatEffects.TryCreate(null, 3, out var effects), Is.True);
            Assert.That(effects.FeverRewardMultiplier(0f), Is.EqualTo(1f));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new FeverTimeTraitSnapshot("trait.fever", 5, 2) }, 3, out effects), Is.True);
            Assert.That(effects.FeverRewardMultiplier(5.01f), Is.EqualTo(1f));
            Assert.That(effects.FeverRewardMultiplier(5f), Is.EqualTo(2f));
            Assert.That(effects.FeverRewardMultiplier(0f), Is.EqualTo(2f));
            Assert.That(new FeverTimeTraitSnapshot("trait.fever", 0, 2).IsValid, Is.False);
            Assert.That(new FeverTimeTraitSnapshot("trait.fever", 5, .5f).IsValid, Is.False);
        }

        [Test]
        public void FlameZonesAreCapturedAndRejectInvalidValues()
        {
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new FlameZoneTraitSnapshot("trait.flame", 1, 3, 1, 1) }, 3, out var effects), Is.True);
            Assert.That(effects.FlameZones.Count, Is.EqualTo(1));
            Assert.That(new FlameZoneTraitSnapshot("trait.flame", 0, 3, 1, 1).IsValid, Is.False);
            Assert.That(new FlameZoneTraitSnapshot("trait.flame", 1, 0, 1, 1).IsValid, Is.False);
            Assert.That(new FlameZoneTraitSnapshot("trait.flame", 1, 3, 0, 1).IsValid, Is.False);
            Assert.That(new FlameZoneTraitSnapshot("trait.flame", 1, 3, 1, 0).IsValid, Is.False);
        }

        [Test]
        public void BombFieldRollsItsCountOncePerRunAndRejectsInvalidValues()
        {
            var bomb = new SpawnSnapshot("monster.trait_bomb", "trait/bomb", 1, 1, 1, 1, 0);
            var explosion = new KillExplosionTraitSnapshot("trait.boom", 100, 10, 12, 12, .6f, .5f, 1.5f, 210, 3);
            var counts = new System.Collections.Generic.HashSet<int>();
            for (ulong seed = 1; seed <= 60; seed++)
            {
                Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                    new BombFieldTraitSnapshot(1, 3, 7, 5, bomb, explosion) }, seed, out var effects), Is.True);
                Assert.That(effects.BombFields.Count, Is.EqualTo(1));
                int count = effects.BombFields[0].Count;
                Assert.That(count, Is.InRange(1, 3));
                counts.Add(count);
                Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                    new BombFieldTraitSnapshot(1, 3, 7, 5, bomb, explosion) }, seed, out var again), Is.True);
                Assert.That(again.BombFields[0].Count, Is.EqualTo(count), "The same run seed repeats the roll.");
            }
            Assert.That(counts, Is.EquivalentTo(new[] { 1, 2, 3 }));
            Assert.That(new BombFieldTraitSnapshot(0, 3, 7, 5, bomb, explosion).IsValid, Is.False);
            Assert.That(new BombFieldTraitSnapshot(3, 2, 7, 5, bomb, explosion).IsValid, Is.False);
            Assert.That(new BombFieldTraitSnapshot(1, 3, 7, 0, bomb, explosion).IsValid, Is.False);
            Assert.That(new BombFieldTraitSnapshot(1, 4, 7, 5, bomb, explosion).IsValid, Is.False,
                "Every bomb needs its own pooled explosion.");
        }

        private static BombMarkTraitSnapshot Bomb(float interval, float pulse) =>
            new BombMarkTraitSnapshot(interval,
                new KillExplosionTraitSnapshot("trait.bomb", 100, 5, 8, 8, .1f, 1, 1, 210, 2),
                .5f, .4f, pulse, 2, .15f, 1.2f, 260);

        [Test]
        public void ChestAndExperienceEffectsValidateSnapshotsAndDoNotChangeUnownedDefaults()
        {
            var spawn = new SpawnSnapshot("monster.chest", "chest", 10, 1, 1, 1, 100);
            Assert.That(TraitCombatEffects.TryCreate(null, 1, out var empty), Is.True);
            Assert.That(empty.Chests, Is.Empty);
            Assert.That(empty.HasNormalExperienceEffect, Is.False);
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new TreasureChestTraitSnapshot("trait.chest", 100, 1, spawn),
                new NormalExperienceTraitSnapshot("trait.xp", 10) }, 1, out var owned), Is.True);
            Assert.That(owned.Chests.Count, Is.EqualTo(1));
            Assert.That(owned.Chests[0].Chest.GarnetReward, Is.EqualTo(100));
            decimal remainder = 0m;
            Assert.That(owned.TryScaleExperience(100L, 1m, true, ref remainder, out long experience), Is.True);
            Assert.That(experience, Is.EqualTo(110));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new TreasureChestTraitSnapshot("trait.chest", 0, 1, spawn) }, 1, out owned), Is.True);
            Assert.That(owned.Chests, Is.Empty);
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new NormalExperienceTraitSnapshot("trait.xp", 10), new NormalExperienceTraitSnapshot("trait.xp", 10) }, 1, out _), Is.False);
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new BattleRewardTraitSnapshot("trait.bad", 6, 7, 6) }, 1, out _), Is.False);
        }

        [Test]
        public void CriticalGuaranteeRollsOncePerRunAndOnlyRaisesTheBaseChance()
        {
            Assert.That(TraitCombatEffects.TryCreate(null, 1, out var none), Is.True);
            Assert.That(none.ApplyCriticalGuarantee(5f), Is.EqualTo(5f));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new CriticalGuaranteeTraitSnapshot("trait.seven", 100f, 100f) }, 1, out var hit), Is.True);
            Assert.That(hit.ApplyCriticalGuarantee(5f), Is.EqualTo(100f));
            Assert.That(hit.ApplyCriticalGuarantee(100f), Is.EqualTo(100f));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new CriticalGuaranteeTraitSnapshot("trait.seven", 0f, 100f) }, 1, out var miss), Is.True);
            Assert.That(miss.ApplyCriticalGuarantee(5f), Is.EqualTo(5f));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new CriticalGuaranteeTraitSnapshot("trait.seven", 100f, 50f) }, 1, out var weak), Is.True);
            Assert.That(weak.ApplyCriticalGuarantee(80f), Is.EqualTo(80f));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new CriticalGuaranteeTraitSnapshot("trait.seven", 101f, 100f) }, 1, out _), Is.False);

            int hits = 0;
            for (ulong seed = 1; seed <= 1000; seed++)
            {
                TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                    new CriticalGuaranteeTraitSnapshot("trait.seven", 7f, 100f) }, unchecked(seed * 11400714819323198485UL), out var roll);
                if (roll.GuaranteedCriticalChancePercent >= 100f) hits++;
            }
            Assert.That(hits, Is.InRange(30, 120));
        }

        [Test]
        public void BossCriticalBonusAddsUpAndRejectsNonPositiveValues()
        {
            Assert.That(TraitCombatEffects.TryCreate(null, 1, out var none), Is.True);
            Assert.That(none.BossCriticalMultiplierBonus, Is.EqualTo(0f));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new BossCriticalBonusTraitSnapshot("trait.boss", .5f) }, 1, out var one), Is.True);
            Assert.That(one.BossCriticalMultiplierBonus, Is.EqualTo(.5f));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new BossCriticalBonusTraitSnapshot("trait.boss", 0f) }, 1, out _), Is.False);
        }
    }
}
