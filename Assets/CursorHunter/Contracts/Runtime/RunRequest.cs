using System;
using System.Collections.Generic;

namespace CursorHunter.Contracts
{
    /// <summary>
    /// Immutable input captured before one run starts. The request is the
    /// identity and balance-version boundary for Combat.
    /// </summary>
    public readonly struct RunRequest
    {
        public const int FinalBossStage = 20;

        public RunRequest(
            RunId runId,
            int schemaVersion,
            int balanceVersion,
            RunMode mode,
            string bossId,
            ulong seed,
            float durationSeconds,
            int bossStage = 0,
            ResourceRewardSnapshot[] bossClearRewards = null,
            long bossExperienceReward = 0L,
            int fieldTier = 1,
            float worldExperienceMultiplier = 1f,
            float worldMonsterProductionMultiplier = 1f,
            float worldGemstoneMultiplier = 1f,
            float worldPetDamageMultiplier = 1f,
            float worldSkillDamageMultiplier = 1f,
            bool shareMonsterCapacity = false,
            bool isDragonEggRun = false,
            bool guaranteeUnownedRelic = false,
            bool bossRewardsClaimed = false,
            float relicDropMultiplier = 1f)
        {
            if (!runId.IsValid)
            {
                throw new System.ArgumentException("RunRequest requires a valid RunId.", nameof(runId));
            }

            if (schemaVersion <= 0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(schemaVersion));
            }

            if (balanceVersion <= 0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(balanceVersion));
            }

            if (mode == RunMode.Boss && string.IsNullOrWhiteSpace(bossId))
            {
                throw new System.ArgumentException(
                    "Boss runs require a bossId.",
                    nameof(bossId));
            }

            if (durationSeconds <= 0f ||
                float.IsNaN(durationSeconds) ||
                float.IsInfinity(durationSeconds))
            {
                throw new System.ArgumentOutOfRangeException(nameof(durationSeconds));
            }

            if (isDragonEggRun && mode != RunMode.NormalField)
                throw new ArgumentException("An egg encounter requires a normal field.", nameof(isDragonEggRun));
            IsDragonEggRun = isDragonEggRun;
            if (!(relicDropMultiplier >= 0 && relicDropMultiplier <= 1))
                throw new ArgumentOutOfRangeException(nameof(relicDropMultiplier));
            RelicDropMultiplier = relicDropMultiplier;
            BossRewardsClaimed = mode == RunMode.Boss && bossRewardsClaimed;
            GuaranteeUnownedRelic = guaranteeUnownedRelic && mode == RunMode.NormalField && !isDragonEggRun;
            RunId = runId;
            SchemaVersion = schemaVersion;
            BalanceVersion = balanceVersion;
            Mode = mode;
            BossId = bossId ?? string.Empty;
            BossStage = mode == RunMode.Boss ? bossStage : 0;
            if (bossExperienceReward < 0L)
                throw new ArgumentOutOfRangeException(nameof(bossExperienceReward));
            BossExperienceReward = mode == RunMode.Boss ? bossExperienceReward : 0L;
            ShareMonsterCapacity = mode == RunMode.NormalField && shareMonsterCapacity;
            WorldExperienceMultiplier = mode == RunMode.Boss ? 1f : WorldMultiplier(worldExperienceMultiplier, nameof(worldExperienceMultiplier));
            WorldMonsterProductionMultiplier = mode == RunMode.Boss ? 1f : WorldMultiplier(worldMonsterProductionMultiplier, nameof(worldMonsterProductionMultiplier));
            WorldGemstoneMultiplier = WorldMultiplier(worldGemstoneMultiplier, nameof(worldGemstoneMultiplier));
            WorldPetDamageMultiplier = WorldMultiplier(worldPetDamageMultiplier, nameof(worldPetDamageMultiplier));
            WorldSkillDamageMultiplier = WorldMultiplier(worldSkillDamageMultiplier, nameof(worldSkillDamageMultiplier));
            FieldTier = Math.Max(1, Math.Min(5, fieldTier));
            if (bossClearRewards != null && bossClearRewards.Length > 0)
            {
                if (mode != RunMode.Boss) throw new ArgumentException("Only boss runs have clear rewards.", nameof(bossClearRewards));
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (ResourceRewardSnapshot reward in bossClearRewards)
                    if (!reward.IsValid || !ids.Add(reward.CurrencyId))
                        throw new ArgumentException("Boss clear rewards require unique IDs and positive amounts.", nameof(bossClearRewards));
                _bossClearRewards = Array.AsReadOnly((ResourceRewardSnapshot[])bossClearRewards.Clone());
            }
            else _bossClearRewards = null;
            Seed = seed;
            DurationSeconds = mode == RunMode.NormalField ? System.Math.Min(30f, durationSeconds) : durationSeconds;
        }

        /// <summary>
        /// Compatibility constructor for the old prototype call site. New
        /// production code must use the versioned constructor above.
        /// </summary>
        public RunRequest(string runId, float durationSeconds)
            : this(
                new RunId(runId),
                1,
                1,
                RunMode.NormalField,
                string.Empty,
                0UL,
                durationSeconds)
        {
        }

        private static float WorldMultiplier(float value, string parameter)
        {
            if (!(value > 0f) || (double)value >= (double)decimal.MaxValue)
                throw new ArgumentOutOfRangeException(parameter);
            return value;
        }

        public RunId RunId { get; }
        public int SchemaVersion { get; }
        public int BalanceVersion { get; }
        public RunMode Mode { get; }
        public string BossId { get; }
        public int BossStage { get; }
        public long BossExperienceReward { get; }
        public int FieldTier { get; }
        public float WorldExperienceMultiplier { get; }
        public float WorldMonsterProductionMultiplier { get; }
        public bool IsDragonEggRun { get; }
        public bool GuaranteeUnownedRelic { get; }
        public bool BossRewardsClaimed { get; }
        public float RelicDropMultiplier { get; }
        public bool ShareMonsterCapacity { get; }
        public float WorldGemstoneMultiplier { get; }
        public float WorldPetDamageMultiplier { get; }
        public float WorldSkillDamageMultiplier { get; }
        public float FieldGemstoneRewardMultiplier => FieldTier switch
        {
            2 => 1.10f,
            3 => 1.20f,
            4 => 1.35f,
            5 => 1.50f,
            _ => 1f
        };
        public float FieldExperienceMultiplier => FieldTier switch
        {
            2 => 1.05f,
            3 => 1.10f,
            4 => 1.20f,
            5 => 1.30f,
            _ => 1f
        };
        private readonly IReadOnlyList<ResourceRewardSnapshot> _bossClearRewards;
        public IReadOnlyList<ResourceRewardSnapshot> BossClearRewards =>
            _bossClearRewards ?? Array.Empty<ResourceRewardSnapshot>();
        public ulong Seed { get; }
        public float DurationSeconds { get; }

        public bool IsValid =>
            RunId.IsValid &&
            SchemaVersion > 0 &&
            BalanceVersion > 0 &&
            FieldTier >= 1 && FieldTier <= 5 &&
            DurationSeconds > 0f &&
            (Mode != RunMode.NormalField || DurationSeconds <= 30f) &&
            !float.IsNaN(DurationSeconds) &&
            !float.IsInfinity(DurationSeconds) &&
            (Mode != RunMode.Boss || !string.IsNullOrEmpty(BossId));
    }
}
