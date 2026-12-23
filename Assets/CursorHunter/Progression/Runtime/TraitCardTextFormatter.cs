using System;
using System.Globalization;
using System.Text.RegularExpressions;
using CursorHunter.Data;

namespace CursorHunter.Progression
{
    /// <summary>Resolves workbook placeholders from the card's gameplay values.</summary>
    public static class TraitCardTextFormatter
    {
        public static string Format(string template, TraitCardGameplayDefinition gameplay)
        {
            if (string.IsNullOrEmpty(template) || gameplay == null) return template ?? string.Empty;
            switch (gameplay.effectKind)
            {
                case TraitCardEffectKind.PiggyBank when gameplay.piggyBank != null:
                    return template.Replace("{kills}", gameplay.piggyBank.killThreshold.ToString(CultureInfo.InvariantCulture))
                        .Replace("{bonus}", Number(gameplay.piggyBank.bonusPercent));
                case TraitCardEffectKind.BattleRewardMultiplier when gameplay.rewardMultiplier != null:
                    return template.Replace("{face}", gameplay.rewardMultiplier.winningFace.ToString(CultureInfo.InvariantCulture))
                        .Replace("{multiplier}", Number(gameplay.rewardMultiplier.rewardMultiplier));
                case TraitCardEffectKind.TreasureChestAtBattleStart when gameplay.treasureChest != null:
                    return template.Replace("{chance}", Percent(gameplay.treasureChest.chancePercent))
                        .Replace("{count}", gameplay.treasureChest.spawnCount.ToString(CultureInfo.InvariantCulture));
                case TraitCardEffectKind.PeriodicCursorRangeBoost when gameplay.cursorRange != null:
                    return template.Replace("{interval}", Number(gameplay.cursorRange.intervalSeconds))
                        .Replace("{chance}", Percent(gameplay.cursorRange.chancePercent))
                        .Replace("{duration}", Number(gameplay.cursorRange.durationSeconds))
                        .Replace("{bonus}", Percent(gameplay.cursorRange.rangeIncreasePercent));
                case TraitCardEffectKind.PermanentCursorRangeBonus when gameplay.permanentCursorRange != null:
                    return template.Replace("{bonus}", Number(gameplay.permanentCursorRange.rangeIncreasePercent));
                case TraitCardEffectKind.NormalMonsterExperienceBonus when gameplay.normalMonsterExperience != null:
                    return template.Replace("{bonus}", Percent(gameplay.normalMonsterExperience.bonusPercent));
                case TraitCardEffectKind.NormalMonsterKillExplosion when gameplay.killExplosion != null:
                    return template.Replace("{chance}", Percent(gameplay.killExplosion.chancePercent));
                case TraitCardEffectKind.PeriodicMonsterBombMark when gameplay.bombMark != null:
                    return template.Replace("{interval}", Number(gameplay.bombMark.intervalSeconds));
                case TraitCardEffectKind.CriticalHitDamageBurst when gameplay.criticalBurst != null:
                    return template.Replace("{chance}", Percent(gameplay.criticalBurst.chancePercent))
                        .Replace("{multiplier}", Number(gameplay.criticalBurst.damageMultiplier));
                case TraitCardEffectKind.FinalSecondsRewardBonus when gameplay.feverTime != null:
                    return template.Replace("{seconds}", Number(gameplay.feverTime.durationSeconds))
                        .Replace("{multiplier}", Number(gameplay.feverTime.rewardMultiplier));
                case TraitCardEffectKind.BattleStartFlameZone when gameplay.flameZone != null:
                    return template.Replace("{count}",
                        gameplay.flameZone.spawnCount.ToString(CultureInfo.InvariantCulture));
                case TraitCardEffectKind.BattleStartBombField when gameplay.bombField != null:
                    return template.Replace("{count}",
                        gameplay.bombField.maxSpawnCount.ToString(CultureInfo.InvariantCulture));
                case TraitCardEffectKind.BossCriticalMultiplierBonus when gameplay.bossCriticalBonus != null:
                    return template.Replace("{bonus}", Number(gameplay.bossCriticalBonus.criticalMultiplierBonus));
                case TraitCardEffectKind.BattleCriticalGuarantee when gameplay.criticalGuarantee != null:
                    return template.Replace("{chance}", Percent(gameplay.criticalGuarantee.chancePercent))
                        .Replace("{criticalChance}", Number(gameplay.criticalGuarantee.criticalChancePercent));
                case TraitCardEffectKind.BattleStartCircleBalls when gameplay.circleBall != null:
                    return template.Replace("{count}",
                        gameplay.circleBall.ballCount.ToString(CultureInfo.InvariantCulture));
                default:
                    return template;
            }
        }

        public static bool TryValidateTemplate(string template, TraitCardEffectKind kind, out string error)
        {
            string[] required = kind switch
            {
                TraitCardEffectKind.PiggyBank => new[] { "{kills}", "{bonus}" },
                TraitCardEffectKind.BattleRewardMultiplier => new[] { "{face}", "{multiplier}" },
                TraitCardEffectKind.TreasureChestAtBattleStart => new[] { "{chance}", "{count}" },
                TraitCardEffectKind.PeriodicCursorRangeBoost => new[] { "{interval}", "{chance}", "{duration}", "{bonus}" },
                TraitCardEffectKind.PermanentCursorRangeBonus => new[] { "{bonus}" },
                TraitCardEffectKind.NormalMonsterExperienceBonus => new[] { "{bonus}" },
                TraitCardEffectKind.NormalMonsterKillExplosion => new[] { "{chance}" },
                TraitCardEffectKind.PeriodicMonsterBombMark => new[] { "{interval}" },
                TraitCardEffectKind.CriticalHitDamageBurst => new[] { "{chance}", "{multiplier}" },
                TraitCardEffectKind.FinalSecondsRewardBonus => new[] { "{seconds}", "{multiplier}" },
                TraitCardEffectKind.BattleStartFlameZone => new[] { "{count}" },
                TraitCardEffectKind.BattleStartBombField => new[] { "{count}" },
                TraitCardEffectKind.BattleStartCircleBalls => new[] { "{count}" },
                TraitCardEffectKind.BattleCriticalGuarantee => new[] { "{chance}", "{criticalChance}" },
                TraitCardEffectKind.BossCriticalMultiplierBonus => new[] { "{bonus}" },
                _ => null
            };
            if (required == null || string.IsNullOrWhiteSpace(template))
            { error = "Description or effect kind is invalid."; return false; }
            string remainder = template;
            foreach (string token in required)
            {
                if (!remainder.Contains(token))
                { error = "Description is missing " + token; return false; }
                remainder = remainder.Replace(token, string.Empty);
            }
            if (remainder.IndexOf('{') >= 0 || remainder.IndexOf('}') >= 0)
            { error = "Description contains an unknown or malformed placeholder."; return false; }
            error = null;
            return true;
        }

        private static readonly Regex Numbers = new Regex(@"\d+(?:\.\d+)?(?:[ \u00A0\u202F]?%)?");

        /// <summary>Wraps every number (and its trailing percent sign) of an already formatted text in a color tag.</summary>
        public static string HighlightNumbers(string text, string htmlColor)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(htmlColor)) return text ?? string.Empty;
            return Numbers.Replace(text, "<color=#" + htmlColor + ">$0</color>");
        }

        private static string Percent(float value) => value.ToString("0.00", CultureInfo.InvariantCulture);
        private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
