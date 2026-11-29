using System;
using CursorHunter.Contracts;
using NUnit.Framework;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitCombatEffectTests
    {
        [Test]
        public void RewardEffectOnlyMultipliesSixGemstonesAndRejectsOverflow()
        {
            var values = new[] {
                new ResourceRewardSnapshot("gem.garnet", 2), new ResourceRewardSnapshot("gem.topaz", 3),
                new ResourceRewardSnapshot("gem.amethyst", 4), new ResourceRewardSnapshot("gem.sapphire", 5),
                new ResourceRewardSnapshot("gem.diamond", 6), new ResourceRewardSnapshot("gem.dragon", 7),
                new ResourceRewardSnapshot("other.currency", 8) };
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new BattleRewardTraitSnapshot("trait.reward", 100, 5) }, 42, out var effects), Is.True);
            Assert.That(effects.TryApplySettlementRewards(values, out var result), Is.True);
            for (int i = 0; i < 6; i++) Assert.That(result[i].Amount, Is.EqualTo(values[i].Amount * 5));
            Assert.That(result[6].Amount, Is.EqualTo(8));
            Assert.That(values[0].Amount, Is.EqualTo(2), "The original result remains unchanged.");
            Assert.That(effects.TryApplySettlementRewards(new[] { new ResourceRewardSnapshot("gem.garnet", long.MaxValue) }, out _), Is.False);
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new BattleRewardTraitSnapshot("trait.reward", 0, 5) }, 42, out effects), Is.True);
            Assert.That(effects.TryApplySettlementRewards(values, out result), Is.True);
            Assert.That(result[0].Amount, Is.EqualTo(2));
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
            Assert.That(owned.TryScaleNormalExperience(100L, 1f, ref remainder, out long experience), Is.True);
            Assert.That(experience, Is.EqualTo(110));
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new TreasureChestTraitSnapshot("trait.chest", 0, 1, spawn) }, 1, out owned), Is.True);
            Assert.That(owned.Chests, Is.Empty);
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new NormalExperienceTraitSnapshot("trait.xp", 10), new NormalExperienceTraitSnapshot("trait.xp", 10) }, 1, out _), Is.False);
            Assert.That(TraitCombatEffects.TryCreate(new ITraitCombatEffectSnapshot[] {
                new BattleRewardTraitSnapshot("trait.bad", 101, 5) }, 1, out _), Is.False);
        }
    }
}
