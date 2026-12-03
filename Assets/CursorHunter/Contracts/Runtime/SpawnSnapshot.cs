using System;

namespace CursorHunter.Contracts
{
    /// <summary>
    /// Read-only spawn values copied from a monster definition at run start.
    /// </summary>
    public readonly struct SpawnSnapshot
    {
        public SpawnSnapshot(
            string monsterId,
            string prefabKey,
            long maxHealth,
            float spawnIntervalSeconds,
            int packSize,
            int aliveLimit,
            long garnetReward)
            : this(
                monsterId,
                prefabKey,
                maxHealth,
                spawnIntervalSeconds,
                packSize,
                aliveLimit,
                garnetReward,
                string.Empty,
                0L,
                0f)
        {
        }

        public SpawnSnapshot(
            string monsterId,
            string prefabKey,
            long maxHealth,
            float spawnIntervalSeconds,
            int packSize,
            int aliveLimit,
            long garnetReward,
            string bonusDropCurrencyId,
            long bonusDropAmount,
            float bonusDropChancePercent,
            MonsterBehaviorType behaviorType = MonsterBehaviorType.None,
            MonsterMovementMode movementMode = MonsterMovementMode.BoundedWander,
            float moveSpeed = 0.45f,
            float visualScale = 1f,
            float hitAreaWidth = 1f,
            float hitAreaHeight = 1.2f,
            float orbitRadius = 0.65f,
            float orbitAngularSpeedDegrees = 90f,
            MonsterSpecialAbility specialAbility = MonsterSpecialAbility.None,
            float specialAbilityIntervalSeconds = 4f,
            float specialAbilityDurationSeconds = 1f,
            float specialAbilityRadius = 3f,
            float specialAbilityStrength = 0.3f,
            long experienceReward = 0L)
        {
            MonsterId = monsterId ?? string.Empty;
            PrefabKey = prefabKey ?? string.Empty;
            MaxHealth = maxHealth > 0 ? maxHealth : 1;
            SpawnIntervalSeconds = spawnIntervalSeconds > 0f ? spawnIntervalSeconds : 1f;
            PackSize = packSize > 0 ? packSize : 1;
            AliveLimit = aliveLimit > 0 ? aliveLimit : 1;
            GarnetReward = garnetReward >= 0 ? garnetReward : 0;
            BonusDropCurrencyId = bonusDropCurrencyId ?? string.Empty;
            BonusDropAmount = bonusDropAmount > 0L ? bonusDropAmount : 0L;
            BonusDropChancePercent = SanitizePercent(bonusDropChancePercent);
            BehaviorType = behaviorType;
            MovementMode = movementMode;
            MoveSpeed = IsFinitePositive(moveSpeed) ? moveSpeed : 0.45f;
            VisualScale = IsFinitePositive(visualScale) ? visualScale : 1f;
            HitAreaWidth = IsFinitePositive(hitAreaWidth) ? hitAreaWidth : 1f;
            HitAreaHeight = IsFinitePositive(hitAreaHeight) ? hitAreaHeight : 1.2f;
            OrbitRadius = IsFinitePositive(orbitRadius) ? orbitRadius : 0.65f;
            OrbitAngularSpeedDegrees = IsFinitePositive(orbitAngularSpeedDegrees)
                ? orbitAngularSpeedDegrees
                : 90f;
            SpecialAbility = specialAbility;
            SpecialAbilityIntervalSeconds = IsFinitePositive(specialAbilityIntervalSeconds)
                ? specialAbilityIntervalSeconds
                : 4f;
            SpecialAbilityDurationSeconds = IsFiniteNonNegative(specialAbilityDurationSeconds)
                ? specialAbilityDurationSeconds
                : 1f;
            SpecialAbilityRadius = IsFinitePositive(specialAbilityRadius)
                ? specialAbilityRadius
                : 3f;
            SpecialAbilityStrength = SanitizeUnit(specialAbilityStrength);
            ExperienceReward = Math.Max(0L, experienceReward);
        }

        public string MonsterId { get; }
        public string PrefabKey { get; }
        public long MaxHealth { get; }
        public float SpawnIntervalSeconds { get; }
        public int PackSize { get; }
        public int AliveLimit { get; }
        public long GarnetReward { get; }
        public string BonusDropCurrencyId { get; }
        public long BonusDropAmount { get; }
        public float BonusDropChancePercent { get; }
        public MonsterBehaviorType BehaviorType { get; }
        public MonsterMovementMode MovementMode { get; }
        public float MoveSpeed { get; }
        public float VisualScale { get; }
        public float HitAreaWidth { get; }
        public float HitAreaHeight { get; }
        public float OrbitRadius { get; }
        public float OrbitAngularSpeedDegrees { get; }
        public MonsterSpecialAbility SpecialAbility { get; }
        public float SpecialAbilityIntervalSeconds { get; }
        public float SpecialAbilityDurationSeconds { get; }
        public float SpecialAbilityRadius { get; }
        public float SpecialAbilityStrength { get; }
        public long ExperienceReward { get; }

        /// <summary>Applies resolved research balance while preserving the species' presentation and abilities.</summary>
        public SpawnSnapshot WithCombatBalance(MonsterCombatSnapshot balance)
        {
            float chance = balance.BonusDropChancePercent;
            return new SpawnSnapshot(
                MonsterId, PrefabKey, balance.HitPoints, balance.SpawnIntervalSeconds,
                balance.ProductionCount, AliveLimit, balance.GarnetReward,
                balance.BonusDropCurrencyId, chance > 0f ? balance.BonusDropAmount : 0L,
                chance, BehaviorType, MovementMode, MoveSpeed, VisualScale, HitAreaWidth,
                HitAreaHeight, OrbitRadius, OrbitAngularSpeedDegrees, SpecialAbility,
                SpecialAbilityIntervalSeconds, SpecialAbilityDurationSeconds,
                SpecialAbilityRadius, SpecialAbilityStrength, ExperienceReward);
        }

        public SpawnSnapshot WithMaxHealth(long maxHealth)
        {
            return new SpawnSnapshot(
                MonsterId, PrefabKey, maxHealth, SpawnIntervalSeconds, PackSize,
                AliveLimit, GarnetReward, BonusDropCurrencyId, BonusDropAmount,
                BonusDropChancePercent, BehaviorType, MovementMode, MoveSpeed,
                VisualScale, HitAreaWidth, HitAreaHeight, OrbitRadius,
                OrbitAngularSpeedDegrees, SpecialAbility,
                SpecialAbilityIntervalSeconds, SpecialAbilityDurationSeconds,
                SpecialAbilityRadius, SpecialAbilityStrength, ExperienceReward);
        }

        public SpawnSnapshot WithSpawnInterval(float spawnIntervalSeconds)
        {
            return new SpawnSnapshot(
                MonsterId, PrefabKey, MaxHealth, spawnIntervalSeconds, PackSize,
                AliveLimit, GarnetReward, BonusDropCurrencyId, BonusDropAmount,
                BonusDropChancePercent, BehaviorType, MovementMode, MoveSpeed,
                VisualScale, HitAreaWidth, HitAreaHeight, OrbitRadius,
                OrbitAngularSpeedDegrees, SpecialAbility,
                SpecialAbilityIntervalSeconds, SpecialAbilityDurationSeconds,
                SpecialAbilityRadius, SpecialAbilityStrength, ExperienceReward);
        }

        public bool IsValid =>
            !string.IsNullOrWhiteSpace(MonsterId) &&
            !string.IsNullOrWhiteSpace(PrefabKey) &&
            MaxHealth > 0L &&
            SpawnIntervalSeconds > 0f &&
            !float.IsNaN(SpawnIntervalSeconds) &&
            !float.IsInfinity(SpawnIntervalSeconds) &&
            PackSize > 0 &&
            AliveLimit > 0 &&
            GarnetReward >= 0L &&
            ExperienceReward >= 0L &&
            BonusDropAmount >= 0L &&
            (BonusDropAmount == 0L ||
             (!string.IsNullOrWhiteSpace(BonusDropCurrencyId) &&
              BonusDropChancePercent > 0f)) &&
            Enum.IsDefined(typeof(MonsterMovementMode), MovementMode) &&
            IsFinitePositive(MoveSpeed) &&
            IsFinitePositive(VisualScale) &&
            IsFinitePositive(HitAreaWidth) &&
            IsFinitePositive(HitAreaHeight) &&
            IsFinitePositive(OrbitRadius) &&
            IsFinitePositive(OrbitAngularSpeedDegrees) &&
            Enum.IsDefined(typeof(MonsterSpecialAbility), SpecialAbility) &&
            IsFinitePositive(SpecialAbilityIntervalSeconds) &&
            IsFiniteNonNegative(SpecialAbilityDurationSeconds) &&
            IsFinitePositive(SpecialAbilityRadius) &&
            SpecialAbilityStrength >= 0f && SpecialAbilityStrength <= 1f &&
            !float.IsNaN(SpecialAbilityStrength) &&
            !float.IsInfinity(SpecialAbilityStrength) &&
            BehaviorType == MonsterBehaviorType.None;

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFiniteNonNegative(float value)
        {
            return value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float SanitizePercent(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return 0f;
            }

            return value < 0f ? 0f : value > 100f ? 100f : value;
        }

        private static float SanitizeUnit(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? 0f
                : value < 0f ? 0f : value > 1f ? 1f : value;
        }
    }
}
