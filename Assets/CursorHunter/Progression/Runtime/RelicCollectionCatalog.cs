using System;
using System.Collections.Generic;
using System.Globalization;
using CursorHunter.Contracts;
using CursorHunter.Data;
using UnityEngine;

namespace CursorHunter.Progression
{
    public readonly struct RelicViewState
    {
        public RelicCollectionCatalogEntry Presentation { get; }
        public bool IsOwned { get; }
        public bool IsNew { get; }

        public RelicViewState(RelicCollectionCatalogEntry presentation, bool isOwned, bool isNew)
        {
            Presentation = presentation;
            IsOwned = isOwned;
            IsNew = isNew;
        }
    }

    [Serializable]
    public sealed class RelicCollectionCatalogEntry
    {
        [SerializeField] private RelicDefinition definition;

        public RelicDefinition Definition => definition;
        public string Id => definition != null ? definition.stableId : string.Empty;
        public string TextKey => definition != null ? definition.presentation?.textKey : string.Empty;
        // Compatibility for existing diagnostics; this is a key, never display text.
        public string Title => TextKey;
        public Sprite Icon => definition != null ? definition.presentation?.icon : null;
        public int DisplayOrder => definition != null ? definition.presentation?.displayOrder ?? int.MaxValue : int.MaxValue;

        public RelicCollectionCatalogEntry() { }
        public RelicCollectionCatalogEntry(RelicDefinition value) => definition = value;
    }

    /// <summary>Ordered presentation index over the individual relic definition assets.</summary>
    public sealed class RelicCollectionCatalog : ScriptableObject
    {
        [SerializeField] private List<RelicCollectionCatalogEntry> entries =
            new List<RelicCollectionCatalogEntry>();

        public IReadOnlyList<RelicCollectionCatalogEntry> Entries => entries;

        public RelicCollectionCatalogEntry FindById(string relicId)
        {
            if (string.IsNullOrWhiteSpace(relicId) || entries == null)
                return null;

            for (int i = 0; i < entries.Count; i++)
            {
                RelicCollectionCatalogEntry entry = entries[i];
                if (entry != null && string.Equals(entry.Id, relicId, StringComparison.Ordinal))
                    return entry;
            }

            return null;
        }

        public RelicCollectionCatalogEntry FindLegacyEntry(string titleOrKey, Sprite icon)
        {
            if (entries == null)
                return null;

            for (int i = 0; i < entries.Count; i++)
            {
                RelicCollectionCatalogEntry entry = entries[i];
                if (entry == null)
                    continue;

                if ((!string.IsNullOrWhiteSpace(titleOrKey) &&
                     string.Equals(entry.TextKey, titleOrKey, StringComparison.Ordinal)) ||
                    (icon != null && entry.Icon == icon))
                    return entry;
            }

            return null;
        }
    }

    /// <summary>Legacy debug formatter. Player-facing relic text comes from RelicText.xlsx.</summary>
    public static class RelicEffectDescription
    {
        public static string Format(RelicInformation relic)
        {
            if (relic == null) return string.Empty;
            string percent = relic.effectValue.ToString("0.00", CultureInfo.InvariantCulture) + "%";
            string value = relic.effectValue.ToString("0.###", CultureInfo.InvariantCulture);
            string secondary = relic.effectValue2.ToString("0.##", CultureInfo.InvariantCulture);
            switch (relic.effectId)
            {
                case "cursorAttackDamagePercent": return "커서 기본 공격 피해 +" + percent;
                case "skillDamagePercent": return "모든 스킬 피해 +" + percent;
                case "experienceGainPercent": return "경험치 획득량 +" + percent;
                case "petMoveSpeedPercent": return "펫 이동 속도 +" + percent;
                case "damageAgainstLowMaxHealthPercent": return $"최대 체력 {secondary} 미만 몬스터에게 피해 +{percent}";
                case "normalFieldDurationBonusSeconds": return "일반 필드 시간 +" + value + "초 (최대 30초)";
                case "areaSkillRadiusPercent": return "범위형 스킬 반경 +" + percent;
                case "criticalDamageMultiplierBonus": return "치명타 피해 배율 +" + value + "배";
                case "randomNormalRunEffect": return $"일반 전투마다 경험치 +{percent} 또는 몬스터 체력 −{secondary}%";
                case "lowHealthExecuteChancePercent": return $"남은 체력 {secondary}% 이하인 일반 몬스터 타격 시 {percent} 확률로 처형";
                case "doubleGemRewardChancePercent": return $"몬스터와 보스 처치 시 {percent} 확률로 젬스톤 2배";
                case "researchCostReductionPercent": return "연구 비용 −" + percent;
                case "traitPointsPerFiveLevels": return $"5레벨마다 특성 포인트 +{value}";
                case "fieldRewardBonusPercent": return "필드 경험치·젬스톤 배율 +" + percent;
                case "monsterSpawnIntervalReductionPercent": return "일반 몬스터 생성 간격 -" + percent;
                case "relicDropChanceBonusPercent": return "각 유물 획득 확률 +" + value + "%p";
                case "fullHealthFirstHitDamagePercent": return "최대 체력 대상 첫 타격 피해 +" + percent;
                case "criticalChancePerAcquiredLevel": return $"획득 시와 레벨업마다 치명타 확률 +{value}%p (최대 +{secondary}%p)";
                case "bossDamageMultiplierBonus": return "보스 피해 배율 +" + value + "배";
                case "monsterKillRewardPercent": return "일반 몬스터 처치 보상 +" + percent;
                default: return string.Empty;
            }
        }
    }
}
