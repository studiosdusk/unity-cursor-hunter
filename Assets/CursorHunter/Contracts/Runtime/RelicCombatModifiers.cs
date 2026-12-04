using System;
using System.Collections.Generic;

namespace CursorHunter.Contracts
{
    public enum LuckyDiceEffect { None, Experience, MonsterHealth }

    /// <summary>Effects from the relics owned at the start of a run.</summary>
    public struct RelicCombatModifiers
    {
        public float CursorAttackDamagePercent { get; private set; }
        public float SkillDamagePercent { get; private set; }
        public float ExperienceGainPercent { get; private set; }
        public float PetMoveSpeedPercent { get; private set; }
        public float LowMaxHealthDamagePercent { get; private set; }
        public float LowMaxHealthThreshold { get; private set; }
        public float NormalFieldDurationBonusSeconds { get; private set; }
        public float AreaSkillRadiusPercent { get; private set; }
        public float CriticalDamageMultiplierBonus { get; private set; }
        public bool HasLuckyDice { get; private set; }
        public float DiceExperiencePercent { get; private set; }
        public float DiceMonsterHealthReductionPercent { get; private set; }
        public float LowHealthExecuteChancePercent { get; private set; }
        public float LowHealthExecuteThresholdPercent { get; private set; }
        public float DoubleGemRewardChancePercent { get; private set; }
        public float FieldRewardBonusPercent { get; private set; }
        public float MonsterSpawnIntervalReductionPercent { get; private set; }
        public float RelicDropChanceBonusPercent { get; private set; }
        public float FullHealthFirstHitDamagePercent { get; private set; }
        public float CriticalChanceBonus { get; private set; }
        public float BossDamageMultiplierBonus { get; private set; }
        public float MonsterKillRewardPercent { get; private set; }

        public float CursorAttackDamageMultiplier => 1f + CursorAttackDamagePercent / 100f;
        public float SkillDamageMultiplier => 1f + SkillDamagePercent / 100f;
        public float PetMoveSpeedMultiplier => 1f + PetMoveSpeedPercent / 100f;
        public float AreaSkillRadiusMultiplier => 1f + AreaSkillRadiusPercent / 100f;
        public float FieldRewardMultiplier => 1f + FieldRewardBonusPercent / 100f;

        public CombatSnapshot ApplyTo(CombatSnapshot value)
        {
            return new CombatSnapshot(
                value.AttackPower,
                value.RangeMultiplier,
                value.AttackCooldownSeconds,
                value.HitsPerBundle,
                value.CriticalChancePercent + CriticalChanceBonus,
                value.BossDamageMultiplier + BossDamageMultiplierBonus,
                value.AutoAttackEnabled,
                value.AutoAttackIntervalSeconds,
                value.CriticalDamageMultiplier + CriticalDamageMultiplierBonus);
        }

        public static RelicCombatModifiers From(IReadOnlyList<RelicCombatSnapshot> relics)
        {
            var result = new RelicCombatModifiers();
            if (relics == null) return result;

            for (int i = 0; i < relics.Count; i++)
            {
                RelicCombatSnapshot relic = relics[i];
                if (!relic.IsValid)
                    throw new ArgumentException("Invalid relic combat snapshot.", nameof(relics));
                if (!relic.Owned) continue;

                switch (relic.EffectId)
                {
                    case "cursorAttackDamagePercent": result.CursorAttackDamagePercent += relic.EffectValue; break;
                    case "skillDamagePercent": result.SkillDamagePercent += relic.EffectValue; break;
                    case "experienceGainPercent": result.ExperienceGainPercent += relic.EffectValue; break;
                    case "petMoveSpeedPercent": result.PetMoveSpeedPercent += relic.EffectValue; break;
                    case "damageAgainstLowMaxHealthPercent":
                        result.LowMaxHealthDamagePercent += relic.EffectValue;
                        result.LowMaxHealthThreshold = relic.EffectValue2;
                        break;
                    case "normalFieldDurationBonusSeconds": result.NormalFieldDurationBonusSeconds += relic.EffectValue; break;
                    case "areaSkillRadiusPercent": result.AreaSkillRadiusPercent += relic.EffectValue; break;
                    case "criticalDamageMultiplierBonus": result.CriticalDamageMultiplierBonus += relic.EffectValue; break;
                    case "randomNormalRunEffect":
                        result.HasLuckyDice = true;
                        result.DiceExperiencePercent = relic.EffectValue;
                        result.DiceMonsterHealthReductionPercent = relic.EffectValue2;
                        break;
                    case "lowHealthExecuteChancePercent":
                        result.LowHealthExecuteChancePercent += relic.EffectValue;
                        result.LowHealthExecuteThresholdPercent = relic.EffectValue2;
                        break;
                    case "doubleGemRewardChancePercent": result.DoubleGemRewardChancePercent += relic.EffectValue; break;
                    case "fieldRewardBonusPercent": result.FieldRewardBonusPercent += relic.EffectValue; break;
                    case "monsterSpawnIntervalReductionPercent": result.MonsterSpawnIntervalReductionPercent += relic.EffectValue; break;
                    case "relicDropChanceBonusPercent": result.RelicDropChanceBonusPercent += relic.EffectValue; break;
                    case "fullHealthFirstHitDamagePercent": result.FullHealthFirstHitDamagePercent += relic.EffectValue; break;
                    case "criticalChancePerAcquiredLevel":
                        result.CriticalChanceBonus += RelicInformation.RainbowFeatherBonus(
                            relic.EffectValue, relic.EffectValue2, relic.AcquiredLevelCount);
                        break;
                    case "bossDamageMultiplierBonus": result.BossDamageMultiplierBonus += relic.EffectValue; break;
                    case "monsterKillRewardPercent": result.MonsterKillRewardPercent += relic.EffectValue; break;
                    // These effects are resolved in progression transactions.
                    case "researchCostReductionPercent":
                    case "traitPointsPerFiveLevels":
                        break;
                    default:
                        throw new ArgumentException("Unknown relic effect: " + relic.EffectId, nameof(relics));
                }
            }
            return result;
        }
    }
}
