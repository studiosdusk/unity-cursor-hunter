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
        public BattleRewardTraitSnapshot(string cardId, float chancePercent, float multiplier)
        { CardId = cardId ?? string.Empty; ChancePercent = chancePercent; Multiplier = multiplier; }
        public string CardId { get; }
        public float ChancePercent { get; }
        public float Multiplier { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && TraitSnapshotValidation.Percent(ChancePercent) &&
                               TraitSnapshotValidation.Positive(Multiplier);
    }

    public readonly struct TreasureChestTraitSnapshot : ITraitCombatEffectSnapshot
    {
        public TreasureChestTraitSnapshot(string cardId, float chancePercent, int count, SpawnSnapshot chest)
        { CardId = cardId ?? string.Empty; ChancePercent = chancePercent; Count = count; Chest = chest; }
        public string CardId { get; }
        public float ChancePercent { get; }
        public int Count { get; }
        public SpawnSnapshot Chest { get; }
        public bool IsValid => TraitSnapshotValidation.HasId(CardId) && TraitSnapshotValidation.Percent(ChancePercent) &&
                               Count > 0 && Count <= GameInformation.MaximumAliveMonsters && Chest.IsValid;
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

    internal static class TraitSnapshotValidation
    {
        internal static bool HasId(string id) => !string.IsNullOrWhiteSpace(id);
        internal static bool NonNegative(float value) => value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        internal static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        internal static bool Percent(float value) => NonNegative(value) && value <= 100f;
    }
}
