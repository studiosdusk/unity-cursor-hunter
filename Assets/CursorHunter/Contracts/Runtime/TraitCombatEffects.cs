using System.Collections.Generic;
using System;

namespace CursorHunter.Contracts
{
    /// <summary>Immutable combat input for one acquired trait card.</summary>
    public interface ITraitCombatEffectSnapshot
    {
        string CardId { get; }
        bool IsValid { get; }
    }

    public readonly struct BattleRewardTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public BattleRewardTraitSnapshot(string cardId, int diceSides, int winningFace, float multiplier)
        { CardId = cardId ?? string.Empty; DiceSides = diceSides; WinningFace = winningFace; Multiplier = multiplier; }
        public string CardId { get; }
        public int DiceSides { get; }
        public int WinningFace { get; }
        public float Multiplier { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && DiceSides > 0 && WinningFace > 0 &&
                               WinningFace <= DiceSides && TraitSnapshotValidation.Positive(Multiplier) && Multiplier >= 1f;
    }

    public readonly struct TreasureChestTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public const int MaximumChestCount = 160;

        public TreasureChestTraitSnapshot(string cardId, float chancePercent, int count, SpawnSnapshot chest)
        { CardId = cardId ?? string.Empty; ChancePercent = chancePercent; Count = count; Chest = chest; }
        public string CardId { get; }
        public float ChancePercent { get; }
        public int Count { get; }
        public SpawnSnapshot Chest { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && TraitSnapshotValidation.Percent(ChancePercent) &&
                               Count > 0 && Count <= MaximumChestCount && Chest.IsValid;
    }

    public readonly struct CursorRangeTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public CursorRangeTraitSnapshot(string cardId, float intervalSeconds, float chancePercent,
            float durationSeconds, float increasePercent)
        { CardId = cardId ?? string.Empty; IntervalSeconds = intervalSeconds; ChancePercent = chancePercent;
          DurationSeconds = durationSeconds; IncreasePercent = increasePercent; }
        public string CardId { get; }
        public float IntervalSeconds { get; }
        public float ChancePercent { get; }
        public float DurationSeconds { get; }
        public float IncreasePercent { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && TraitSnapshotValidation.Positive(IntervalSeconds) &&
                               TraitSnapshotValidation.Percent(ChancePercent) && TraitSnapshotValidation.Positive(DurationSeconds) &&
                               TraitSnapshotValidation.NonNegative(IncreasePercent);
    }

    /// <summary>Run-long cursor attack radius bonus, additive with other trait range bonuses.</summary>
    public readonly struct PermanentCursorRangeTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public PermanentCursorRangeTraitSnapshot(string cardId, float increasePercent)
        { CardId = cardId ?? string.Empty; IncreasePercent = increasePercent; }
        public string CardId { get; }
        public float IncreasePercent { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) &&
                               TraitSnapshotValidation.NonNegative(IncreasePercent);
    }

    public readonly struct NormalExperienceTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public NormalExperienceTraitSnapshot(string cardId, float bonusPercent)
        { CardId = cardId ?? string.Empty; BonusPercent = bonusPercent; }
        public string CardId { get; }
        public float BonusPercent { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && TraitSnapshotValidation.NonNegative(BonusPercent);
    }

    /// <summary>Chance for a defeated normal monster to explode. Explosion kills never explode again.</summary>
    public readonly struct KillExplosionTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public const int MaximumPoolSize = 64;

        public KillExplosionTraitSnapshot(string cardId, float chancePercent, float attackDamageMultiplier,
            float areaWidth, float areaHeight, float delaySeconds, float effectScale,
            float effectDurationSeconds, int sortingOrder, int poolSize)
        { CardId = cardId ?? string.Empty; ChancePercent = chancePercent; AttackDamageMultiplier = attackDamageMultiplier;
          AreaWidth = areaWidth; AreaHeight = areaHeight; DelaySeconds = delaySeconds; EffectScale = effectScale;
          EffectDurationSeconds = effectDurationSeconds; SortingOrder = sortingOrder; PoolSize = poolSize; }
        public string CardId { get; }
        public float ChancePercent { get; }
        public float AttackDamageMultiplier { get; }
        public float AreaWidth { get; }
        public float AreaHeight { get; }
        public float DelaySeconds { get; }
        public float EffectScale { get; }
        public float EffectDurationSeconds { get; }
        public int SortingOrder { get; }
        public int PoolSize { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && TraitSnapshotValidation.Percent(ChancePercent) &&
                               TraitSnapshotValidation.Positive(AttackDamageMultiplier) &&
                               TraitSnapshotValidation.Positive(AreaWidth) && TraitSnapshotValidation.Positive(AreaHeight) &&
                               TraitSnapshotValidation.NonNegative(DelaySeconds) && TraitSnapshotValidation.Positive(EffectScale) &&
                               TraitSnapshotValidation.Positive(EffectDurationSeconds) &&
                               PoolSize > 0 && PoolSize <= MaximumPoolSize;
    }

    /// <summary>Periodically marks one normal monster; defeating it sets off the explosion.</summary>
    public readonly struct BombMarkTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public BombMarkTraitSnapshot(float intervalSeconds, KillExplosionTraitSnapshot explosion,
            float markScale, float markHeightOffset, float markPulseAmount, float markPulseSpeed,
            float markBobHeight, float markBobSpeed, int markSortingOrder)
        { IntervalSeconds = intervalSeconds; Explosion = explosion; MarkScale = markScale;
          MarkHeightOffset = markHeightOffset; MarkPulseAmount = markPulseAmount; MarkPulseSpeed = markPulseSpeed;
          MarkBobHeight = markBobHeight; MarkBobSpeed = markBobSpeed; MarkSortingOrder = markSortingOrder; }
        public string CardId => Explosion.CardId;
        public float IntervalSeconds { get; }
        /// <summary>Damage, area and effect of the bomb. Its chance is not rolled: a marked kill always explodes.</summary>
        public KillExplosionTraitSnapshot Explosion { get; }
        public float MarkScale { get; }
        public float MarkHeightOffset { get; }
        public float MarkPulseAmount { get; }
        public float MarkPulseSpeed { get; }
        public float MarkBobHeight { get; }
        public float MarkBobSpeed { get; }
        public int MarkSortingOrder { get; }
        public bool IsValid => Explosion.IsValid && TraitSnapshotValidation.Positive(IntervalSeconds) &&
                               TraitSnapshotValidation.Positive(MarkScale) &&
                               !float.IsNaN(MarkHeightOffset) && !float.IsInfinity(MarkHeightOffset) &&
                               TraitSnapshotValidation.NonNegative(MarkPulseAmount) && MarkPulseAmount < 1f &&
                               TraitSnapshotValidation.NonNegative(MarkPulseSpeed) &&
                               TraitSnapshotValidation.NonNegative(MarkBobHeight) &&
                               TraitSnapshotValidation.NonNegative(MarkBobSpeed);
    }

    /// <summary>A critical hit may deal extra damage and show a larger damage number.</summary>
    public readonly struct CriticalBurstTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public CriticalBurstTraitSnapshot(string cardId, float chancePercent, float damageMultiplier,
            float damageTextScale)
        { CardId = cardId ?? string.Empty; ChancePercent = chancePercent; DamageMultiplier = damageMultiplier;
          DamageTextScale = damageTextScale; }
        public string CardId { get; }
        public float ChancePercent { get; }
        public float DamageMultiplier { get; }
        public float DamageTextScale { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && TraitSnapshotValidation.Percent(ChancePercent) &&
                               TraitSnapshotValidation.Positive(DamageMultiplier) && DamageMultiplier >= 1f &&
                               TraitSnapshotValidation.Positive(DamageTextScale) && DamageTextScale >= 1f;
    }

    /// <summary>Rolled once when the run starts; on success the run's critical chance is raised.</summary>
    public readonly struct CriticalGuaranteeTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public CriticalGuaranteeTraitSnapshot(string cardId, float chancePercent, float criticalChancePercent)
        { CardId = cardId ?? string.Empty; ChancePercent = chancePercent; CriticalChancePercent = criticalChancePercent; }
        public string CardId { get; }
        public float ChancePercent { get; }
        public float CriticalChancePercent { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) &&
                               TraitSnapshotValidation.Percent(ChancePercent) &&
                               TraitSnapshotValidation.Percent(CriticalChancePercent);
    }

    /// <summary>Adds to the critical damage multiplier while the run is a boss fight.</summary>
    public readonly struct BossCriticalBonusTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public BossCriticalBonusTraitSnapshot(string cardId, float criticalMultiplierBonus)
        { CardId = cardId ?? string.Empty; CriticalMultiplierBonus = criticalMultiplierBonus; }
        public string CardId { get; }
        public float CriticalMultiplierBonus { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) &&
                               TraitSnapshotValidation.Positive(CriticalMultiplierBonus);
    }

    public readonly struct FeverTimeTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public FeverTimeTraitSnapshot(string cardId, float durationSeconds, float rewardMultiplier)
        { CardId = cardId ?? string.Empty; DurationSeconds = durationSeconds; RewardMultiplier = rewardMultiplier; }
        public string CardId { get; }
        public float DurationSeconds { get; }
        public float RewardMultiplier { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) &&
                               TraitSnapshotValidation.Positive(DurationSeconds) &&
                               TraitSnapshotValidation.Positive(RewardMultiplier) && RewardMultiplier >= 1f;
    }

    public readonly struct FlameZoneTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public FlameZoneTraitSnapshot(string cardId, int count, float radius, float tickIntervalSeconds,
            float attackDamageMultiplier, float effectScale = 1f, float effectHeightOffset = -3f,
            int sortingOrder = -1)
        { CardId = cardId ?? string.Empty; Count = count; Radius = radius; TickIntervalSeconds = tickIntervalSeconds;
          AttackDamageMultiplier = attackDamageMultiplier; EffectScale = effectScale;
          EffectHeightOffset = effectHeightOffset; SortingOrder = sortingOrder; }
        public string CardId { get; }
        public int Count { get; }
        public float Radius { get; }
        public float TickIntervalSeconds { get; }
        public float AttackDamageMultiplier { get; }
        public float EffectScale { get; }
        public float EffectHeightOffset { get; }
        public int SortingOrder { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && Count > 0 && Count <= 8 &&
                               TraitSnapshotValidation.Positive(Radius) &&
                               TraitSnapshotValidation.Positive(TickIntervalSeconds) &&
                               TraitSnapshotValidation.Positive(AttackDamageMultiplier) &&
                               TraitSnapshotValidation.Positive(EffectScale) &&
                               !float.IsNaN(EffectHeightOffset) && !float.IsInfinity(EffectHeightOffset);
    }

    /// <summary>Balls that circle the cursor's attack range for the whole battle.</summary>
    public readonly struct CircleBallTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public CircleBallTraitSnapshot(string cardId, int count, float orbitRadiusMultiplier,
            float rotationDegreesPerSecond, float attackDamageMultiplier, float hitIntervalSeconds,
            float ballRadius, float colorR = 0.35f, float colorG = 0.75f, float colorB = 1f,
            float colorA = 1f, int sortingOrder = 220, float visualScale = 1f,
            float glowPulsePeriod = 1.25f, float glowPulseAlpha = 0.25f, float glowPulseScale = 0.12f,
            float trailSeconds = 0.25f, float hitPunchScale = 1.25f, float hitPunchSeconds = 0.1f,
            float sparkSeconds = 0.18f, float sparkScale = 0.14f, float appearSeconds = 0.3f,
            float fadeSeconds = 0.15f, float glowScale = 2.2f, float glowOpacity = 0.35f,
            float trailOpacity = 0.28f, float trailWidth = 1f)
        { CardId = cardId ?? string.Empty; Count = count; OrbitRadiusMultiplier = orbitRadiusMultiplier;
          RotationDegreesPerSecond = rotationDegreesPerSecond; AttackDamageMultiplier = attackDamageMultiplier;
          HitIntervalSeconds = hitIntervalSeconds; BallRadius = ballRadius;
          ColorR = colorR; ColorG = colorG; ColorB = colorB; ColorA = colorA; SortingOrder = sortingOrder;
          VisualScale = visualScale; GlowPulsePeriod = glowPulsePeriod; GlowPulseAlpha = glowPulseAlpha;
          GlowPulseScale = glowPulseScale; TrailSeconds = trailSeconds; HitPunchScale = hitPunchScale;
          HitPunchSeconds = hitPunchSeconds; SparkSeconds = sparkSeconds; SparkScale = sparkScale;
          AppearSeconds = appearSeconds; FadeSeconds = fadeSeconds; GlowScale = glowScale;
          GlowOpacity = glowOpacity; TrailOpacity = trailOpacity; TrailWidth = trailWidth; }
        public string CardId { get; }
        public int Count { get; }
        public float OrbitRadiusMultiplier { get; }
        public float RotationDegreesPerSecond { get; }
        public float AttackDamageMultiplier { get; }
        public float HitIntervalSeconds { get; }
        public float BallRadius { get; }
        public float ColorR { get; }
        public float ColorG { get; }
        public float ColorB { get; }
        public float ColorA { get; }
        public int SortingOrder { get; }
        public float VisualScale { get; }
        public float GlowScale { get; }
        public float GlowOpacity { get; }
        public float TrailOpacity { get; }
        public float TrailWidth { get; }
        public float GlowPulsePeriod { get; }
        public float GlowPulseAlpha { get; }
        public float GlowPulseScale { get; }
        public float TrailSeconds { get; }
        public float HitPunchScale { get; }
        public float HitPunchSeconds { get; }
        public float SparkSeconds { get; }
        public float SparkScale { get; }
        public float AppearSeconds { get; }
        public float FadeSeconds { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && Count > 0 && Count <= 8 &&
                               TraitSnapshotValidation.Positive(OrbitRadiusMultiplier) &&
                               !float.IsNaN(RotationDegreesPerSecond) && !float.IsInfinity(RotationDegreesPerSecond) &&
                               TraitSnapshotValidation.Positive(AttackDamageMultiplier) &&
                               TraitSnapshotValidation.Positive(HitIntervalSeconds) &&
                               TraitSnapshotValidation.Positive(BallRadius) &&
                               TraitSnapshotValidation.NonNegative(ColorR) && TraitSnapshotValidation.NonNegative(ColorG) &&
                               TraitSnapshotValidation.NonNegative(ColorB) && TraitSnapshotValidation.Positive(ColorA) &&
                               TraitSnapshotValidation.Positive(VisualScale) && TraitSnapshotValidation.Positive(GlowScale) &&
                               TraitSnapshotValidation.NonNegative(GlowOpacity) && GlowOpacity <= 1f &&
                               TraitSnapshotValidation.NonNegative(TrailOpacity) && TrailOpacity <= 1f &&
                               TraitSnapshotValidation.Positive(TrailWidth) &&
                               TraitSnapshotValidation.Positive(GlowPulsePeriod) &&
                               TraitSnapshotValidation.NonNegative(GlowPulseAlpha) && GlowPulseAlpha <= 1f &&
                               TraitSnapshotValidation.NonNegative(GlowPulseScale) && GlowPulseScale <= 1f &&
                               TraitSnapshotValidation.Positive(TrailSeconds) && TraitSnapshotValidation.Positive(HitPunchScale) && HitPunchScale >= 1f &&
                               TraitSnapshotValidation.Positive(HitPunchSeconds) && TraitSnapshotValidation.Positive(SparkSeconds) &&
                               TraitSnapshotValidation.Positive(SparkScale) && TraitSnapshotValidation.Positive(AppearSeconds) &&
                               TraitSnapshotValidation.Positive(FadeSeconds);
    }

    /// <summary>Bombs placed at battle start; each one explodes shortly after it turns red.</summary>
    public readonly struct BombFieldTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public const int MaximumCount = 8;

        public BombFieldTraitSnapshot(int minCount, int maxCount, float minSpacing, float healthAttackMultiplier,
            SpawnSnapshot bomb, KillExplosionTraitSnapshot explosion)
        { MinCount = minCount; MaxCount = maxCount; MinSpacing = minSpacing;
          HealthAttackMultiplier = healthAttackMultiplier; Bomb = bomb; Explosion = explosion; }
        public string CardId => Explosion.CardId;
        public int MinCount { get; }
        public int MaxCount { get; }
        public float MinSpacing { get; }
        public float HealthAttackMultiplier { get; }
        /// <summary>The bomb as a monster. Its health is replaced from the cursor attack power at battle start.</summary>
        public SpawnSnapshot Bomb { get; }
        /// <summary>Damage, area and effect of one bomb. The delay is its fuse; its chance is not rolled.</summary>
        public KillExplosionTraitSnapshot Explosion { get; }
        public bool IsValid => Explosion.IsValid && Bomb.IsValid && MinCount >= 1 && MaxCount >= MinCount &&
                               MaxCount <= MaximumCount && Explosion.PoolSize >= MaxCount &&
                               TraitSnapshotValidation.NonNegative(MinSpacing) &&
                               TraitSnapshotValidation.Positive(HealthAttackMultiplier);
    }

    public readonly struct PiggyBankTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public PiggyBankTraitSnapshot(string cardId, int killThreshold, int bonusPercent)
        {
            CardId = cardId;
            KillThreshold = killThreshold;
            BonusPercent = bonusPercent;
        }

        public string CardId { get; }
        public int KillThreshold { get; }
        public int BonusPercent { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) &&
            KillThreshold > 0 && BonusPercent > 0 && BonusPercent <= 100;
    }

    /// <summary>The additional gems at the threshold kill, frozen before any later rewards.</summary>
    public sealed class PiggyBankPayout
    {
        private PiggyBankPayout(PiggyBankTraitSnapshot trait, List<ResourceRewardSnapshot> bonuses)
        {
            Trait = trait;
            Bonuses = bonuses.AsReadOnly();
        }

        public PiggyBankTraitSnapshot Trait { get; }
        public IReadOnlyList<ResourceRewardSnapshot> Bonuses { get; }

        public long BonusFor(string currencyId)
        {
            for (int i = 0; i < Bonuses.Count; ++i)
                if (Bonuses[i].CurrencyId == currencyId) return Bonuses[i].Amount;
            return 0;
        }

        // Validate every addition before mutating the run, including mixed currencies near Int64.MaxValue.
        public static bool TryCreate(PiggyBankTraitSnapshot trait, IReadOnlyDictionary<string, long> earned,
            out PiggyBankPayout payout)
        {
            payout = null;
            if (!trait.IsValid || earned == null) return false;
            var bonuses = new List<ResourceRewardSnapshot>(earned.Count);
            foreach (var pair in earned)
            {
                if (!pair.Key.StartsWith("gem.", StringComparison.Ordinal)) continue;
                long bonus = (long)(pair.Value * (decimal)trait.BonusPercent / 100m);
                if (pair.Value < 0 || bonus > long.MaxValue - pair.Value) return false;
                if (bonus > 0) bonuses.Add(new ResourceRewardSnapshot(pair.Key, bonus));
            }
            payout = new PiggyBankPayout(trait, bonuses);
            return true;
        }
    }

    internal static class TraitSnapshotValidation
    {
        internal static bool HasId(string id) => !string.IsNullOrWhiteSpace(id);
        internal static bool NonNegative(float value) => value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        internal static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        internal static bool Percent(float value) => NonNegative(value) && value <= 100f;
    }
}
