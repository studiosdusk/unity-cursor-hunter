using System;
using System.Collections.Generic;

namespace CursorHunter.Contracts
{
    /// <summary>
    /// Immutable facts produced when a run reaches a terminal state. It does
    /// not perform settlement or mutate a profile.
    /// </summary>
    public readonly struct RunResult
    {
        public RunResult(
            RunRequest request,
            RunEndReason endReason,
            RunSettlementPolicy settlementPolicy,
            float elapsedSeconds,
            int defeatedCount,
            long garnetEarned,
            long effectiveDamage)
            : this(
                request,
                endReason,
                settlementPolicy,
                elapsedSeconds,
                defeatedCount,
                garnetEarned,
                effectiveDamage,
                null,
                null)
        {
        }

        public RunResult(
            RunRequest request,
            RunEndReason endReason,
            RunSettlementPolicy settlementPolicy,
            float elapsedSeconds,
            int defeatedCount,
            long garnetEarned,
            long effectiveDamage,
            IReadOnlyList<ResourceRewardSnapshot> rewards)
            : this(request, endReason, settlementPolicy, elapsedSeconds,
                defeatedCount, garnetEarned, effectiveDamage, rewards, null)
        {
        }

        public RunResult(
            RunRequest request,
            RunEndReason endReason,
            RunSettlementPolicy settlementPolicy,
            float elapsedSeconds,
            int defeatedCount,
            long garnetEarned,
            long effectiveDamage,
            IReadOnlyList<ResourceRewardSnapshot> rewards,
            IReadOnlyList<string> relicAwards,
            long experienceEarned = 0L,
            PiggyBankPayout piggyBank = null,
            int luckyDiceRoll = 0, bool luckyDiceSucceeded = false, float luckyDiceMultiplier = 1f,
            bool relicCarrierSpawned = false)
        {
            if (!request.IsValid)
            {
                throw new System.ArgumentException(
                    "RunResult requires a valid RunRequest.",
                    nameof(request));
            }

            if (elapsedSeconds < 0f ||
                float.IsNaN(elapsedSeconds) ||
                float.IsInfinity(elapsedSeconds))
            {
                throw new System.ArgumentOutOfRangeException(nameof(elapsedSeconds));
            }

            if (defeatedCount < 0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(defeatedCount));
            }

            if (garnetEarned < 0L)
            {
                throw new System.ArgumentOutOfRangeException(nameof(garnetEarned));
            }

            if (effectiveDamage < 0L)
            {
                throw new System.ArgumentOutOfRangeException(nameof(effectiveDamage));
            }
            if (experienceEarned < 0L)
            {
                throw new System.ArgumentOutOfRangeException(nameof(experienceEarned));
            }

            RunId = request.RunId;
            SchemaVersion = request.SchemaVersion;
            BalanceVersion = request.BalanceVersion;
            Mode = request.Mode;
            BossId = request.BossId;
            BossStage = request.BossStage;
            GrantsBossPoint = request.Mode == RunMode.Boss && !request.BossRewardsClaimed &&
                endReason == RunEndReason.BossDefeated && settlementPolicy == RunSettlementPolicy.Eligible;
            IsDragonEggRun = request.IsDragonEggRun;
            EndReason = endReason;
            SettlementPolicy = settlementPolicy;
            ElapsedSeconds = elapsedSeconds;
            DefeatedCount = defeatedCount;
            GarnetEarned = garnetEarned;
            EffectiveDamage = effectiveDamage;
            ExperienceEarned = experienceEarned;
            LuckyDiceRoll = luckyDiceRoll;
            LuckyDiceSucceeded = luckyDiceSucceeded;
            LuckyDiceMultiplier = luckyDiceMultiplier;
            if (request.Mode == RunMode.NormalField && !request.IsDragonEggRun &&
                settlementPolicy == RunSettlementPolicy.Eligible && piggyBank != null && defeatedCount >= piggyBank.Trait.KillThreshold)
                PiggyBank = piggyBank;
            else
                PiggyBank = null;
            Rewards = rewards == null
                ? Array.Empty<ResourceRewardSnapshot>()
                : CopyRewards(rewards);
            RelicAwards = relicAwards == null
                ? Array.Empty<string>()
                : CopyRelicAwards(relicAwards);
            RelicCarrierSpawned = relicCarrierSpawned || RelicAwards.Count > 0;
        }

        public RunId RunId { get; }
        public int SchemaVersion { get; }
        public int BalanceVersion { get; }
        public RunMode Mode { get; }
        public string BossId { get; }
        public int BossStage { get; }
        public bool GrantsBossPoint { get; }
        public bool IsDragonEggRun { get; }
        public bool DragonEggHatched => IsDragonEggRun && EndReason == RunEndReason.DragonEggHatched;
        public bool BossDefeated => Mode == RunMode.Boss && EndReason == RunEndReason.BossDefeated;
        public RunEndReason EndReason { get; }
        public RunSettlementPolicy SettlementPolicy { get; }
        public float ElapsedSeconds { get; }
        public int DefeatedCount { get; }
        public long GarnetEarned { get; }
        public long EffectiveDamage { get; }
        public long ExperienceEarned { get; }
        public int LuckyDiceRoll { get; }
        public bool LuckyDiceSucceeded { get; }
        public float LuckyDiceMultiplier { get; }
        /// <summary>Already included in Rewards. Presentation must never grant a second payout.</summary>
        public PiggyBankPayout PiggyBank { get; }
        public long PiggyBankBonus(ResourceRewardSnapshot reward) => PiggyBank?.BonusFor(reward.CurrencyId) ?? 0L;
        public IReadOnlyList<ResourceRewardSnapshot> Rewards { get; }
        /// <summary>Includes carriers that survived the field. Does not grant an award.</summary>
        public bool RelicCarrierSpawned { get; }
        public IReadOnlyList<string> RelicAwards { get; }

        private static ResourceRewardSnapshot[] CopyRewards(
            IReadOnlyList<ResourceRewardSnapshot> source)
        {
            ResourceRewardSnapshot[] copy = new ResourceRewardSnapshot[source.Count];
            for (int i = 0; i < source.Count; i++)
            {
                copy[i] = source[i];
            }

            return copy;
        }

        private static string[] CopyRelicAwards(IReadOnlyList<string> source)
        {
            var copy = new string[source.Count];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < source.Count; i++)
            {
                string id = source[i];
                if (string.IsNullOrWhiteSpace(id) || !seen.Add(id))
                {
                    throw new ArgumentException(
                        "RunResult relic awards must contain unique, non-empty IDs.",
                        nameof(source));
                }

                copy[i] = id;
            }

            return copy;
        }
    }
}
