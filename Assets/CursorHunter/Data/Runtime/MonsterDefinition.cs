using System;
using System.Globalization;
using CursorHunter.Contracts;
using UnityEngine;
using UnityEngine.Serialization;

namespace CursorHunter.Data
{
    /// <summary>
    /// The authored, species-specific baseline. Runtime combat state and
    /// progression purchases are copied into a SpawnSnapshot at run start.
    /// </summary>
    [Serializable]
    public sealed class MonsterBaseStats
    {
        [SerializeField, Min(1)] private long maxHealth = 20;
        [SerializeField, Min(0.05f)] private float spawnIntervalSeconds = 1.5f;
        [SerializeField, Min(1)] private int packSize = 1;
        [SerializeField, Min(0.01f)] private float moveSpeed = 0.45f;
        [SerializeField, Min(0.01f)] private float visualScale = 1f;
        [SerializeField, Min(0.01f)] private float hitAreaWidth = 1f;
        [SerializeField, Min(0.01f)] private float hitAreaHeight = 1.2f;
        [SerializeField, Min(0)] private long garnetReward = 3;
        [SerializeField, Min(0)] private long experienceReward = 2;
        [SerializeField] private string bonusDropCurrencyId = string.Empty;
        [SerializeField, Min(0)] private long bonusDropAmount;
        [SerializeField, Range(0f, 100f)] private float bonusDropChancePercent;

        public long MaxHealth => Math.Max(1L, maxHealth);
        public float SpawnIntervalSeconds => IsFinitePositive(spawnIntervalSeconds)
            ? spawnIntervalSeconds
            : 1.5f;
        public int PackSize => Math.Max(1, packSize);
        public float MoveSpeed => IsFinitePositive(moveSpeed) ? moveSpeed : 0.45f;
        public float VisualScale => IsFinitePositive(visualScale) ? visualScale : 1f;
        public float HitAreaWidth => IsFinitePositive(hitAreaWidth) ? hitAreaWidth : 1f;
        public float HitAreaHeight => IsFinitePositive(hitAreaHeight) ? hitAreaHeight : 1.2f;
        public long GarnetReward => Math.Max(0L, garnetReward);
        public long ExperienceReward => Math.Max(0L, experienceReward);
        public string BonusDropCurrencyId => bonusDropCurrencyId ?? string.Empty;
        public long BonusDropAmount => Math.Max(0L, bonusDropAmount);
        public float BonusDropChancePercent => SanitizePercent(bonusDropChancePercent);

        internal void Normalize()
        {
            maxHealth = Math.Max(1L, maxHealth);
            spawnIntervalSeconds = IsFinitePositive(spawnIntervalSeconds)
                ? spawnIntervalSeconds
                : 1.5f;
            packSize = Math.Max(1, packSize);
            moveSpeed = IsFinitePositive(moveSpeed) ? moveSpeed : 0.45f;
            visualScale = IsFinitePositive(visualScale) ? visualScale : 1f;
            hitAreaWidth = IsFinitePositive(hitAreaWidth) ? hitAreaWidth : 1f;
            hitAreaHeight = IsFinitePositive(hitAreaHeight) ? hitAreaHeight : 1.2f;
            garnetReward = Math.Max(0L, garnetReward);
            experienceReward = Math.Max(0L, experienceReward);
            bonusDropCurrencyId = string.IsNullOrWhiteSpace(bonusDropCurrencyId)
                ? string.Empty
                : bonusDropCurrencyId.Trim();
            bonusDropAmount = Math.Max(0L, bonusDropAmount);
            bonusDropChancePercent = SanitizePercent(bonusDropChancePercent);

            if (bonusDropAmount == 0L || string.IsNullOrEmpty(bonusDropCurrencyId))
            {
                bonusDropAmount = 0L;
                bonusDropChancePercent = 0f;
            }
        }

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float SanitizePercent(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return 0f;
            }

            return Mathf.Clamp(value, 0f, 100f);
        }
    }

    /// <summary>
    /// Static identity and baseline data for one monster species. Its behavior
    /// profiles are independent contributions composed over BaseStats.
    /// </summary>
    [CreateAssetMenu(
        fileName = "MonsterDefinition",
        menuName = "Cursor Hunter/Data/Monster Definition")]
    public sealed class MonsterDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string monsterId = "monster.slime";
        [SerializeField] private string displayName = "Slime";
        [SerializeField] private string prefabKey = "walker_stump";
        [FormerlySerializedAs("prefab")]
        [SerializeField] private GameObject visualPrefab;
        [SerializeField, InspectorName("펫 공격 가능")]
        [Tooltip("체크하면 펫이 이 대상을 추적하고 공격할 수 있습니다. 커서와 다른 스킬에는 영향을 주지 않습니다.")]
        private bool canBeAttackedByPets = true;

        [Header("Base stats")]
        [SerializeField] private MonsterBaseStats baseStats = new MonsterBaseStats();
        [SerializeField, Tooltip("Base HP, movement speed, visual scale and hit area already contain their final combat values. Behavior profiles still select movement and abilities, but their stat multipliers are not applied again.")]
        private bool baseStatsAreFinalValues;

        [Header("Composable behavior profiles")]
        [SerializeField] private MonsterBehaviorProfile[] behaviorProfiles =
            Array.Empty<MonsterBehaviorProfile>();

        public string MonsterId => monsterId ?? string.Empty;
        public string DisplayName => displayName ?? string.Empty;
        public string PrefabKey => prefabKey ?? string.Empty;
        public GameObject VisualPrefab => visualPrefab;
        public bool CanBeAttackedByPets => canBeAttackedByPets;
        public GameObject Prefab => VisualPrefab;
        public MonsterBaseStats BaseStats => baseStats;
        public bool BaseStatsAreFinalValues => baseStatsAreFinalValues;
        public MonsterBehaviorProfile[] BehaviorProfiles => behaviorProfiles == null
            ? Array.Empty<MonsterBehaviorProfile>()
            : (MonsterBehaviorProfile[])behaviorProfiles.Clone();

        // Compatibility accessors for existing data consumers. These expose
        // the base values; profile-adjusted values live in SpawnSnapshot.
        public long MaxHealth => BaseStats.MaxHealth;
        public float SpawnIntervalSeconds => BaseStats.SpawnIntervalSeconds;
        public int PackSize => BaseStats.PackSize;
        public long GarnetReward => BaseStats.GarnetReward;
        public string BonusDropCurrencyId => BaseStats.BonusDropCurrencyId;
        public long BonusDropAmount => BaseStats.BonusDropAmount;
        public float BonusDropChancePercent => BaseStats.BonusDropChancePercent;
        public MonsterBehaviorType BehaviorType => MonsterBehaviorType.None;

        public SpawnSnapshot CreateSnapshot(int aliveLimit)
        {
            return CreateSnapshot(aliveLimit, BaseStats.PackSize);
        }

        public SpawnSnapshot CreateSnapshotWithProductionBonus(
            int aliveLimit,
            int productionBonusCount)
        {
            long finalPackSize = (long)BaseStats.PackSize +
                                 Math.Max(0, productionBonusCount);
            return CreateSnapshot(
                aliveLimit,
                finalPackSize >= int.MaxValue
                    ? int.MaxValue
                    : (int)finalPackSize);
        }

        /// <summary>
        /// Builds final run stats from authored base values and trait modules.
        /// The final pack size is supplied after App adds Progression's count
        /// increase to this species' BaseStats.PackSize.
        /// </summary>
        public SpawnSnapshot CreateSnapshot(int aliveLimit, int finalPackSize)
        {
            MonsterBaseStats stats = BaseStats;
            float healthMultiplier = 1f;
            float moveSpeedMultiplier = 1f;
            float visualScaleMultiplier = 1f;
            float hitAreaScaleMultiplier = 1f;
            MonsterMovementMode movementMode = MonsterMovementMode.BoundedWander;
            float orbitRadius = 0.65f;
            float orbitAngularSpeedDegrees = 90f;
            MonsterSpecialAbility specialAbility = MonsterSpecialAbility.None;
            float specialAbilityIntervalSeconds = 4f;
            float specialAbilityDurationSeconds = 1f;
            float specialAbilityRadius = 3f;
            float specialAbilityStrength = 0.3f;

            if (behaviorProfiles != null)
            {
                for (int index = 0; index < behaviorProfiles.Length; index++)
                {
                    MonsterBehaviorProfile profile = behaviorProfiles[index];
                    if (profile == null)
                    {
                        continue;
                    }

                    healthMultiplier = MultiplyFinite(
                        healthMultiplier,
                        profile.HealthMultiplier);
                    moveSpeedMultiplier = MultiplyFinite(
                        moveSpeedMultiplier,
                        profile.MoveSpeedMultiplier);
                    visualScaleMultiplier = MultiplyFinite(
                        visualScaleMultiplier,
                        profile.VisualScaleMultiplier);
                    hitAreaScaleMultiplier = MultiplyFinite(
                        hitAreaScaleMultiplier,
                        profile.HitAreaScaleMultiplier);

                    // List order is intentional: if multiple profiles select
                    // a movement strategy, the later profile takes precedence.
                    if (profile.OverridesMovementMode)
                    {
                        movementMode = profile.MovementMode;
                        orbitRadius = profile.OrbitRadius;
                        orbitAngularSpeedDegrees = profile.OrbitAngularSpeedDegrees;
                    }

                    // Species definitions use one explicit ability profile at
                    // most; later non-empty profiles intentionally take precedence.
                    if (profile.SpecialAbility != MonsterSpecialAbility.None)
                    {
                        specialAbility = profile.SpecialAbility;
                        specialAbilityIntervalSeconds =
                            profile.SpecialAbilityIntervalSeconds;
                        specialAbilityDurationSeconds =
                            profile.SpecialAbilityDurationSeconds;
                        specialAbilityRadius = profile.SpecialAbilityRadius;
                        specialAbilityStrength = profile.SpecialAbilityStrength;
                    }
                }
            }

            return new SpawnSnapshot(
                MonsterId,
                PrefabKey,
                baseStatsAreFinalValues
                    ? stats.MaxHealth
                    : ScaleHealth(stats.MaxHealth, healthMultiplier),
                stats.SpawnIntervalSeconds,
                Math.Max(1, finalPackSize),
                aliveLimit,
                stats.GarnetReward,
                stats.BonusDropCurrencyId,
                stats.BonusDropAmount,
                stats.BonusDropChancePercent,
                MonsterBehaviorType.None,
                movementMode,
                baseStatsAreFinalValues ? stats.MoveSpeed : stats.MoveSpeed * moveSpeedMultiplier,
                baseStatsAreFinalValues ? stats.VisualScale : stats.VisualScale * visualScaleMultiplier,
                baseStatsAreFinalValues ? stats.HitAreaWidth : stats.HitAreaWidth * hitAreaScaleMultiplier,
                baseStatsAreFinalValues ? stats.HitAreaHeight : stats.HitAreaHeight * hitAreaScaleMultiplier,
                orbitRadius,
                orbitAngularSpeedDegrees,
                specialAbility,
                specialAbilityIntervalSeconds,
                specialAbilityDurationSeconds,
                specialAbilityRadius,
                specialAbilityStrength,
                stats.ExperienceReward,
                CanBeAttackedByPets);
        }

        /// <summary>
        /// Builds the Korean trait summary from the exact combat snapshot so
        /// tooltip wording cannot drift from the authored behavior profiles.
        /// </summary>
        public string BuildTraitDescription(SpawnSnapshot baseline)
        {
            SpawnSnapshot snapshot = CreateSnapshot(1);
            switch (snapshot.SpecialAbility)
            {
                case MonsterSpecialAbility.Vanish:
                    return LocalizationCatalog.Format(
                        "ui.monster.trait.vanish",
                        "{0}초마다 {1}초 동안 모습을 감춰 공격을 피합니다.",
                        FormatTraitValue(snapshot.SpecialAbilityIntervalSeconds),
                        FormatTraitValue(snapshot.SpecialAbilityDurationSeconds));
                case MonsterSpecialAbility.Shield:
                    return LocalizationCatalog.Format(
                        "ui.monster.trait.shield",
                        "{0}초마다 {1}초 동안 받는 피해가 {2}% 감소합니다.",
                        FormatTraitValue(snapshot.SpecialAbilityIntervalSeconds),
                        FormatTraitValue(snapshot.SpecialAbilityDurationSeconds),
                        Mathf.RoundToInt(snapshot.SpecialAbilityStrength * 100f));
                case MonsterSpecialAbility.Teleport:
                    return LocalizationCatalog.Format(
                        "ui.monster.trait.teleport",
                        "{0}초마다 순간이동해 위치를 바꿉니다.",
                        FormatTraitValue(snapshot.SpecialAbilityIntervalSeconds));
                case MonsterSpecialAbility.HealNearby:
                    return LocalizationCatalog.Format(
                        "ui.monster.trait.heal",
                        "{0}초마다 주변 아군의 체력을 {1}% 회복합니다.",
                        FormatTraitValue(snapshot.SpecialAbilityIntervalSeconds),
                        Mathf.RoundToInt(snapshot.SpecialAbilityStrength * 100f));
                case MonsterSpecialAbility.ReviveNearby:
                    return LocalizationCatalog.Format(
                        "ui.monster.trait.revive",
                        "{0}초마다 주변의 쓰러진 몬스터를 체력 {1}%로 되살립니다.",
                        FormatTraitValue(snapshot.SpecialAbilityIntervalSeconds),
                        Mathf.RoundToInt(snapshot.SpecialAbilityStrength * 100f));
            }

            if (snapshot.VisualScale <= baseline.VisualScale * 0.8f ||
                snapshot.HitAreaWidth <= baseline.HitAreaWidth * 0.8f ||
                snapshot.HitAreaHeight <= baseline.HitAreaHeight * 0.8f)
            {
                return LocalizationCatalog.Get(
                    "ui.monster.trait.small",
                    "몸집과 피격 범위가 작습니다.");
            }

            if (snapshot.VisualScale >= baseline.VisualScale * 1.2f ||
                snapshot.HitAreaWidth >= baseline.HitAreaWidth * 1.2f ||
                snapshot.HitAreaHeight >= baseline.HitAreaHeight * 1.2f)
            {
                return LocalizationCatalog.Get(
                    "ui.monster.trait.large",
                    "몸집이 크고 피격 범위가 넓습니다.");
            }

            if (snapshot.MoveSpeed >= baseline.MoveSpeed * 1.2f)
            {
                return LocalizationCatalog.Get("ui.monster.trait.fast", "빠르게 이동합니다.");
            }

            if (snapshot.MaxHealth >= baseline.MaxHealth * 1.5d)
            {
                return LocalizationCatalog.Get(
                    "ui.monster.trait.high.health",
                    "체력이 높아 오래 버팁니다.");
            }

            return LocalizationCatalog.Get(
                "ui.monster.trait.basic",
                "특별한 능력 없이 기본 방식으로 움직입니다.");
        }

        private static string FormatTraitValue(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void OnValidate()
        {
            monsterId = monsterId == null ? string.Empty : monsterId.Trim();
            displayName = displayName == null ? string.Empty : displayName.Trim();
            prefabKey = prefabKey == null ? string.Empty : prefabKey.Trim();
            if (baseStats == null)
            {
                baseStats = new MonsterBaseStats();
            }
            baseStats.Normalize();
            if (behaviorProfiles == null)
            {
                behaviorProfiles = Array.Empty<MonsterBehaviorProfile>();
            }
        }

        private static float MultiplyFinite(float accumulated, float contribution)
        {
            double result = (double)accumulated * contribution;
            if (double.IsNaN(result) || double.IsInfinity(result) || result <= 0d)
            {
                return accumulated;
            }

            return result >= float.MaxValue ? float.MaxValue : (float)result;
        }

        private static long ScaleHealth(long value, float multiplier)
        {
            double result = Math.Round(value * (double)multiplier);
            if (double.IsNaN(result) || result < 1d)
            {
                return 1L;
            }

            return result >= long.MaxValue ? long.MaxValue : (long)result;
        }
    }
}
