using System;
using System.Collections.Generic;
using CursorHunter.Contracts;

namespace CursorHunter.Combat
{
    /// <summary>Run-scoped effect modules built only from immutable trait snapshots.</summary>
    internal sealed class TraitCombatEffects
    {
        private readonly List<BattleRewardTraitEffect> rewards = new List<BattleRewardTraitEffect>();
        private readonly List<CursorRangeTraitEffect> ranges = new List<CursorRangeTraitEffect>();
        private double permanentCursorRangeBonus;
        private readonly List<NormalExperienceTraitEffect> experience = new List<NormalExperienceTraitEffect>();
        private readonly List<TreasureChestTraitSnapshot> chests = new List<TreasureChestTraitSnapshot>();
        private readonly List<KillExplosionTraitEffect> explosions = new List<KillExplosionTraitEffect>();
        private readonly List<BombMarkTraitSnapshot> bombMarks = new List<BombMarkTraitSnapshot>();
        private readonly List<CriticalBurstTraitEffect> criticalBursts = new List<CriticalBurstTraitEffect>();
        private readonly List<FeverTimeTraitSnapshot> fevers = new List<FeverTimeTraitSnapshot>();
        public IReadOnlyList<TreasureChestTraitSnapshot> Chests => chests;
        private readonly List<FlameZoneTraitSnapshot> flameZones = new List<FlameZoneTraitSnapshot>();
        public IReadOnlyList<BombMarkTraitSnapshot> BombMarks => bombMarks;
        public IReadOnlyList<FlameZoneTraitSnapshot> FlameZones => flameZones;
        private readonly List<BombFieldTraitEffect> bombFields = new List<BombFieldTraitEffect>();
        public IReadOnlyList<BombFieldTraitEffect> BombFields => bombFields;
        private readonly List<CircleBallTraitSnapshot> circleBalls = new List<CircleBallTraitSnapshot>();
        public IReadOnlyList<CircleBallTraitSnapshot> CircleBalls => circleBalls;
        private readonly List<TraitHudSource> hudSources = new List<TraitHudSource>();
        public IReadOnlyList<TraitHudSource> HudSources => hudSources;
        public PiggyBankTraitSnapshot? PiggyBank { get; private set; }
        public int KillExplosionCount => explosions.Count;
        public KillExplosionTraitSnapshot KillExplosionAt(int index) => explosions[index].Snapshot;
        /// <summary>Rolls one explosion card once for one normal monster kill.</summary>
        public bool TryRollKillExplosion(int index) => explosions[index].Roll();

        /// <summary>
        /// Rolls every critical burst card once for one critical hit. Returns the extra damage
        /// multiplier, which is 1 when nothing triggers.
        /// </summary>
        public float GuaranteedCriticalChancePercent { get; private set; }

        /// <summary>Total amount added to the critical damage multiplier in boss fights.</summary>
        public float BossCriticalMultiplierBonus { get; private set; }

        /// <summary>Raises a base critical chance to the strongest guarantee rolled for this run.</summary>
        public float ApplyCriticalGuarantee(float baseChancePercent) =>
            Math.Max(baseChancePercent, GuaranteedCriticalChancePercent);

        public float RollCriticalBurst(out float damageTextScale)
        {
            float multiplier = 1f;
            damageTextScale = 1f;
            foreach (var effect in criticalBursts)
            {
                if (!effect.Roll()) continue;
                multiplier *= effect.Snapshot.DamageMultiplier;
                damageTextScale = Math.Max(damageTextScale, effect.Snapshot.DamageTextScale);
            }
            return multiplier;
        }

        /// <summary>Reward multiplier with this much run time left; 1 outside every fever window.</summary>
        public float FeverRewardMultiplier(float remainingSeconds)
        {
            float multiplier = 1f;
            foreach (var fever in fevers)
                if (remainingSeconds <= fever.DurationSeconds) multiplier *= fever.RewardMultiplier;
            return multiplier;
        }

        public static bool TryCreate(IReadOnlyList<ITraitCombatEffectSnapshot> snapshots, ulong seed,
            out TraitCombatEffects effects, bool normalField = true)
        {
            effects = new TraitCombatEffects();
            if (snapshots == null) return true;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var snapshot in snapshots)
            {
                if (snapshot == null || !snapshot.IsValid || !ids.Add(snapshot.CardId)) return false;
                ulong effectSeed = seed ^ StableHash(snapshot.CardId);
                switch (snapshot)
                {
                    case PiggyBankTraitSnapshot piggy:
                        if (!normalField) break;
                        if (effects.PiggyBank.HasValue) return false;
                        effects.PiggyBank = piggy;
                        effects.hudSources.Add(new TraitHudSource(snapshot));
                        break;
                    case BattleRewardTraitSnapshot reward:
                        if (effects.rewards.Count > 0) return false;
                        effects.rewards.Add(new BattleRewardTraitEffect(reward, effectSeed));
                        break;
                    case TreasureChestTraitSnapshot chest:
                        if (new TreasureChestTraitEffect(chest, effectSeed).ShouldSpawn()) effects.chests.Add(chest);
                        break;
                    case CursorRangeTraitSnapshot range:
                        var rangeEffect = new CursorRangeTraitEffect(range, effectSeed);
                        effects.ranges.Add(rangeEffect);
                        effects.hudSources.Add(new TraitHudSource(snapshot, rangeEffect));
                        break;
                    case PermanentCursorRangeTraitSnapshot range:
                        effects.permanentCursorRangeBonus += range.IncreasePercent;
                        effects.hudSources.Add(new TraitHudSource(snapshot));
                        break;
                    case NormalExperienceTraitSnapshot xp:
                        effects.experience.Add(new NormalExperienceTraitEffect(xp));
                        break;
                    case KillExplosionTraitSnapshot explosion:
                        effects.explosions.Add(new KillExplosionTraitEffect(explosion, effectSeed));
                        break;
                    case BombMarkTraitSnapshot bomb:
                        effects.bombMarks.Add(bomb);
                        if (normalField) effects.hudSources.Add(new TraitHudSource(snapshot));
                        break;
                    case CriticalBurstTraitSnapshot burst:
                        effects.criticalBursts.Add(new CriticalBurstTraitEffect(burst, effectSeed));
                        break;
                    case BossCriticalBonusTraitSnapshot bossBonus:
                        effects.BossCriticalMultiplierBonus += bossBonus.CriticalMultiplierBonus;
                        if (!normalField) effects.hudSources.Add(new TraitHudSource(snapshot));
                        break;
                    case CriticalGuaranteeTraitSnapshot guarantee:
                        if (!normalField) break;
                        bool triggered = TraitEffectRoll.Pass(new SeededRandom(effectSeed), guarantee.ChancePercent);
                        if (triggered)
                            effects.GuaranteedCriticalChancePercent = Math.Max(
                                effects.GuaranteedCriticalChancePercent, guarantee.CriticalChancePercent);
                        effects.hudSources.Add(new TraitHudSource(snapshot, triggered: triggered));
                        break;
                    case FeverTimeTraitSnapshot fever:
                        effects.fevers.Add(fever);
                        if (normalField) effects.hudSources.Add(new TraitHudSource(snapshot));
                        break;
                    case FlameZoneTraitSnapshot flame:
                        effects.flameZones.Add(flame);
                        break;
                    case BombFieldTraitSnapshot field:
                        effects.bombFields.Add(new BombFieldTraitEffect(field, effectSeed));
                        break;
                    case CircleBallTraitSnapshot ball:
                        effects.circleBalls.Add(ball);
                        break;
                    default:
                        return false;
                }
            }
            return true;
        }

        public bool HasNormalExperienceEffect => experience.Count > 0;

        public bool TryScaleExperience(long amount, decimal fieldMultiplier, bool includeNormalMonsterTraits,
            ref decimal remainder, out long result)
        {
            result = 0L;
            if (amount <= 0L) return true;
            try
            {
                decimal multiplier = 1m;
                if (includeNormalMonsterTraits)
                    foreach (var effect in experience) multiplier += (decimal)effect.BonusPercent / 100m;
                decimal total = amount * fieldMultiplier * multiplier + remainder;
                if (total < 0m || total > long.MaxValue) return false;
                result = (long)decimal.Floor(total);
                remainder = total - result;
                return true;
            }
            catch (OverflowException) { return false; }
        }

        public float CursorRangeMultiplier
        {
            get
            {
                double bonus = permanentCursorRangeBonus;
                foreach (var effect in ranges) if (effect.IsActive) bonus += effect.IncreasePercent;
                return (float)(1d + bonus / 100d);
            }
        }

        public void Advance(float elapsed, float duration)
        {
            foreach (var effect in ranges) effect.Advance(elapsed, duration);
        }

        public bool TryApplySettlementExperience(long original, out long result, out int diceRoll, out bool success, out float multiplier)
        {
            result = original;
            diceRoll = 0;
            success = false;
            multiplier = 1f;
            foreach (var effect in rewards)
                if (!effect.TryApply(result, out result, out diceRoll, out success, out multiplier)) return false;
            return true;
        }

        private static ulong StableHash(string text)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                foreach (char c in text) { hash ^= c; hash *= 1099511628211UL; }
                return hash;
            }
        }
    }

    internal static class TraitEffectRoll
    {
        public static bool Pass(SeededRandom random, float chancePercent) => chancePercent >= 100f ||
            (chancePercent > 0f && random.NextFloat(0f, 100f) < chancePercent);
    }

    internal sealed class BattleRewardTraitEffect
    {
        private readonly BattleRewardTraitSnapshot snapshot;
        private readonly SeededRandom random;
        public BattleRewardTraitEffect(BattleRewardTraitSnapshot snapshot, ulong seed)
        { this.snapshot = snapshot; random = new SeededRandom(seed); }

        public bool TryApply(long original, out long result, out int diceRoll, out bool success, out float multiplier)
        {
            result = original;
            diceRoll = 1 + (int)(random.NextUInt64() % (ulong)snapshot.DiceSides);
            success = diceRoll == snapshot.WinningFace;
            multiplier = success ? snapshot.Multiplier : 1f;
            if (!success) return true;
            try
            {
                decimal scaled = decimal.Floor(original * (decimal)multiplier);
                if (scaled < 0m || scaled > long.MaxValue) return false;
                result = (long)scaled;
                return true;
            }
            catch (OverflowException) { return false; }
        }
    }

    internal sealed class BombFieldTraitEffect
    {
        public BombFieldTraitEffect(BombFieldTraitSnapshot snapshot, ulong seed)
        {
            Snapshot = snapshot;
            ulong choices = (ulong)(snapshot.MaxCount - snapshot.MinCount + 1);
            Count = snapshot.MinCount + (int)(new SeededRandom(seed).NextUInt64() % choices);
        }

        public BombFieldTraitSnapshot Snapshot { get; }
        /// <summary>How many bombs this run places, rolled once between the minimum and maximum.</summary>
        public int Count { get; }
    }

    internal sealed class TreasureChestTraitEffect
    {
        private readonly TreasureChestTraitSnapshot snapshot;
        private readonly SeededRandom random;
        public TreasureChestTraitEffect(TreasureChestTraitSnapshot snapshot, ulong seed)
        { this.snapshot = snapshot; random = new SeededRandom(seed); }
        public bool ShouldSpawn() => TraitEffectRoll.Pass(random, snapshot.ChancePercent);
    }

    internal sealed class CursorRangeTraitEffect
    {
        private readonly CursorRangeTraitSnapshot snapshot;
        private readonly SeededRandom random;
        private double nextRoll, activeUntil;
        public CursorRangeTraitEffect(CursorRangeTraitSnapshot snapshot, ulong seed)
        { this.snapshot = snapshot; random = new SeededRandom(seed); nextRoll = snapshot.IntervalSeconds; }
        public bool IsActive { get; private set; }
        public float IncreasePercent => snapshot.IncreasePercent;
        public TraitHudPhase GetHudPhase(float runDuration)
        {
            if (IsActive) return TraitHudPhase.Active;
            if (snapshot.ChancePercent <= 0f) return TraitHudPhase.Inactive;
            return nextRoll >= runDuration ? TraitHudPhase.NoMoreTriggers : TraitHudPhase.Waiting;
        }

        public void Advance(float elapsed, float runDuration)
        {
            if (snapshot.ChancePercent <= 0f) return;
            while (nextRoll <= elapsed && nextRoll < runDuration)
            {
                if (TraitEffectRoll.Pass(random, snapshot.ChancePercent))
                    activeUntil = Math.Max(activeUntil, nextRoll + snapshot.DurationSeconds);
                nextRoll += snapshot.IntervalSeconds;
            }
            IsActive = elapsed < activeUntil;
        }
    }

    internal sealed class KillExplosionTraitEffect
    {
        private readonly SeededRandom random;
        public KillExplosionTraitEffect(KillExplosionTraitSnapshot snapshot, ulong seed)
        { Snapshot = snapshot; random = new SeededRandom(seed); }
        public KillExplosionTraitSnapshot Snapshot { get; }
        public bool Roll() => TraitEffectRoll.Pass(random, Snapshot.ChancePercent);
    }

    internal sealed class CriticalBurstTraitEffect
    {
        private readonly SeededRandom random;
        public CriticalBurstTraitEffect(CriticalBurstTraitSnapshot snapshot, ulong seed)
        { Snapshot = snapshot; random = new SeededRandom(seed); }
        public CriticalBurstTraitSnapshot Snapshot { get; }
        public bool Roll() => TraitEffectRoll.Pass(random, Snapshot.ChancePercent);
    }

    internal sealed class NormalExperienceTraitEffect
    {
        private readonly NormalExperienceTraitSnapshot snapshot;
        public NormalExperienceTraitEffect(NormalExperienceTraitSnapshot snapshot) { this.snapshot = snapshot; }
        public float BonusPercent => snapshot.BonusPercent;
    }
}
