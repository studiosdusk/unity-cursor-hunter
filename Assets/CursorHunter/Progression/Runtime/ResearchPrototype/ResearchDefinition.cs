using System;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Progression.ResearchPrototype
{
    // These targets describe additive deltas, not copies of the player's base values.
    public enum ResearchStat { Attack = 0, Radius = 1, Interval = 2, CriticalChance = 3, CriticalDamage = 4, BossDamage = 5 }
    public enum ResearchValueDisplay { Number = 0, PercentPoints = 1, FractionPercent = 2, RadiusRatio = 3, RadiusPercent = 4, Seconds = 5 }
    public enum ResearchEffectKind
    {
        CursorStat = 0, SkillUnlock = 1, SkillStat = 2, MonsterUnlock = 3, MonsterProduction = 4,
        FieldDuration = 5, MonsterSpawnIntervalReduction = 6, MonsterValue = 7
    }
    public enum ResearchNodeUsage
    {
        [InspectorName("테스트용 노드")] Test = 0,
        [InspectorName("실사용 노드")] Live = 1
    }

    [Serializable]
    public sealed class ResearchPresentation
    {
        [Tooltip("연구 문자열 키 접두사. 제목과 설명은 각각 .title, .description 키를 사용합니다.")]
        public string textKey;
        public Sprite icon;
        [Tooltip("How the node's cumulative contribution is presented, independent of combat units.")]
        public ResearchValueDisplay valueDisplay;
        public string authoredTitle;
        [TextArea] public string authoredDescription;

        public bool HasAuthoredText => !string.IsNullOrWhiteSpace(authoredTitle) &&
            !string.IsNullOrWhiteSpace(authoredDescription);
    }

    [Serializable]
    public struct ResearchCost
    {
        [Tooltip("Gemstone ID, for example gem.garnet or gem.topaz.")]
        public string currencyId;
        [Min(0)] public long amount;
    }

    // The original single cost per rank stays serialized. This extends only the ranks
    // that have more ingredients and keeps existing assets and scenes readable.
    [Serializable]
    public struct ResearchRankExtraCosts
    {
        public ResearchCost[] items;

        public static ResearchCost[] At(ResearchRankExtraCosts[] ranks, int index) =>
            ranks != null && index >= 0 && index < ranks.Length ? ranks[index].items : null;

        public static ResearchRankExtraCosts[] Copy(ResearchRankExtraCosts[] ranks)
        {
            if (ranks == null || ranks.Length == 0) return Array.Empty<ResearchRankExtraCosts>();
            var result = new ResearchRankExtraCosts[ranks.Length];
            for (int i = 0; i < ranks.Length; i++)
                result[i].items = ranks[i].items == null ? null : (ResearchCost[])ranks[i].items.Clone();
            return result;
        }
    }

    public readonly struct ResearchPrice
    {
        private readonly ResearchCost primary;
        private readonly ResearchCost[] extras;

        public ResearchPrice(ResearchCost primary, ResearchCost[] extras = null)
        {
            this.primary = primary;
            this.extras = extras;
        }

        public int Count => 1 + (extras?.Length ?? 0);
        public ResearchCost this[int index] => index == 0 ? primary : extras[index - 1];

        public bool IsValid
        {
            get
            {
                if (Count > 6) return false;
                for (int i = 0; i < Count; i++)
                {
                    var cost = this[i];
                    if (!ResearchDefinition.IsSupportedCurrency(cost.currencyId) || cost.amount < 0) return false;
                    for (int j = 0; j < i; j++)
                        if (this[j].currencyId == cost.currencyId) return false;
                }
                return true;
            }
        }

        public bool Matches(ResearchPrice other)
        {
            if (Count != other.Count) return false;
            for (int i = 0; i < Count; i++)
                if (this[i].currencyId != other[i].currencyId || this[i].amount != other[i].amount) return false;
            return true;
        }
    }

    [Serializable]
    public struct ResearchRank
    {
        [InspectorName("레벨별 증가량"), Tooltip("이 레벨을 구매할 때 추가되는 효과. 예: 매 레벨 공격력 +3이면 각 레벨에 3을 입력합니다.")]
        public float levelDelta;
        [HideInInspector] public ResearchCost cost; // Legacy scene compatibility; authored costs belong to map placements.
        // Existing test builders use garnet; live data uses cost.currencyId and cost.amount.
        public long garnetCost { get => cost.amount; set { cost.currencyId = "gem.garnet"; cost.amount = value; } }
    }

    [Serializable]
    public sealed class ResearchGameplay
    {
        public const string StartingMonsterId = "monster.01";

        public ResearchEffectKind kind;
        [Tooltip("스킬 또는 몬스터 고유 ID")]
        public string targetId;
        [Tooltip("스킬 강화 스탯 ID")]
        public string statId;
        [Tooltip("Attack: whole points; Radius: world units; Interval: seconds; CriticalChance: percentage points; damage: multiplier delta.")]
        public ResearchStat target;
        [Min(0), Tooltip("단계형 연구의 차수입니다. 기존 자유 형식 정의는 0입니다.")]
        public int templateTier;
        [Tooltip("단계형 연구는 직전 단계 완료 수치, 생산량과 필드 시간은 연구 기준값입니다.")]
        public float baselineValue;
        [Tooltip("단계별 증가량입니다. 기본 스탯은 최대 5단계, 몬스터와 스킬은 1단계입니다.")]
        public ResearchRank[] ranks = Array.Empty<ResearchRank>();

        public int RankLimit => kind == ResearchEffectKind.CursorStat ? 5 : kind == ResearchEffectKind.FieldDuration && templateTier == 0 ? 1000 : 1;
        public string UniquePlacementKey
        {
            get
            {
                switch (kind)
                {
                    case ResearchEffectKind.FieldDuration: return kind + ":" + templateTier;
                    case ResearchEffectKind.SkillUnlock:
                    case ResearchEffectKind.MonsterUnlock:
                    case ResearchEffectKind.MonsterProduction: return kind + ":" + targetId;
                    default: return null;
                }
            }
        }

        public bool IsRangeTier => kind == ResearchEffectKind.CursorStat && target == ResearchStat.Radius && templateTier > 0;
        public bool IsMonster => kind == ResearchEffectKind.MonsterSpawnIntervalReduction || kind == ResearchEffectKind.MonsterUnlock ||
            kind == ResearchEffectKind.MonsterProduction || kind == ResearchEffectKind.MonsterValue;
        public bool IsDedicatedMonsterUnlock => kind == ResearchEffectKind.MonsterUnlock;

        // Maps authored before dedicated unlocks used the first interval upgrade to unlock the species.
        public bool UnlocksMonster(bool hasDedicatedUnlock) => targetId != StartingMonsterId &&
            (IsDedicatedMonsterUnlock ||
                (!hasDedicatedUnlock && kind == ResearchEffectKind.MonsterSpawnIntervalReduction && templateTier <= 1));
        public bool IsPrimarySkillUpgrade => kind == ResearchEffectKind.SkillStat && targetId != "skill.pet_baby_dragon" &&
            (statId == "damage" || statId == "count");

        public bool IsUnlockFor(ResearchGameplay effect, bool hasDedicatedMonsterUnlock) => targetId == effect.targetId &&
            (effect.kind == ResearchEffectKind.SkillStat ? kind == ResearchEffectKind.SkillUnlock :
                effect.IsMonster && UnlocksMonster(hasDedicatedMonsterUnlock));

        public bool RequiresUnlock(bool hasUnlockNode, bool hasDedicatedMonsterUnlock)
        {
            if (kind == ResearchEffectKind.SkillStat) return templateTier > 0 || hasUnlockNode || !IsPrimarySkillUpgrade;
            return IsMonster && targetId != StartingMonsterId && !UnlocksMonster(hasDedicatedMonsterUnlock);
        }
    }

    [CreateAssetMenu(menuName = "Cursor Hunter/Research/Node Definition")]
    public sealed class ResearchDefinition : ScriptableObject
    {
        [Tooltip("Stable definition ID. Each map placement also requires its own stable placement ID.")]
        public string stableId;
        [InspectorName("노드 용도"), Tooltip("실사용 스킬 해금 연구에는 구입 전후의 해금 상태를 표시합니다.")]
        public ResearchNodeUsage usage = ResearchNodeUsage.Test;
        public ResearchPresentation presentation = new ResearchPresentation();
        public ResearchGameplay gameplay = new ResearchGameplay();

        // Compatibility with existing tools; only the two grouped fields are serialized.
        public Sprite icon { get => presentation?.icon; set { presentation ??= new ResearchPresentation(); presentation.icon = value; } }
        public ResearchStat stat { get => gameplay == null ? default : gameplay.target; set { gameplay ??= new ResearchGameplay(); gameplay.target = value; } }
        public ResearchRank[] ranks { get => gameplay?.ranks ?? Array.Empty<ResearchRank>(); set { gameplay ??= new ResearchGameplay(); gameplay.ranks = value; } }
        public int MaxRank => gameplay == null ? 0 : Math.Min(ranks.Length, gameplay.RankLimit);
        // Previously authored maps can have a row for every historical rank.
        public bool HasCostRows(int count) => count == MaxRank || count == ranks.Length;
        public bool IsLiveSkillUnlock => usage == ResearchNodeUsage.Live && gameplay?.kind == ResearchEffectKind.SkillUnlock;
        public bool UsesUnlockPresentation => IsLiveSkillUnlock || gameplay?.IsDedicatedMonsterUnlock == true;

        public static string FormatRadiusPercent(float worldUnits) =>
            (worldUnits / GameInformation.BaseAttackRadiusWorldUnits * 100f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "%";

        // The saved rank is the only state needed; sum its authored increments on demand.
        public float GetEffectValue(int rank)
        {
            if (gameplay == null || gameplay.ranks == null || rank <= 0) return 0f;
            double value = gameplay.kind == ResearchEffectKind.MonsterProduction ||
                (gameplay.kind == ResearchEffectKind.FieldDuration && gameplay.templateTier == 0)
                ? gameplay.baselineValue : 0d;
            for (int i = 0; i < Math.Min(rank, MaxRank); i++) value += gameplay.ranks[i].levelDelta;
            return (float)value;
        }

        // For authored tier previews. Combat still sums only the purchased contributions.
        public float TierTargetAtRank(int rank)
        {
            float delta = GetEffectValue(rank);
            return gameplay.kind == ResearchEffectKind.MonsterSpawnIntervalReduction
                ? gameplay.baselineValue - delta : gameplay.baselineValue + delta;
        }

        public static bool IsSupportedCurrency(string currencyId)
        {
            switch (currencyId)
            {
                case "gem.garnet": case "gem.topaz": case "gem.amethyst":
                case "gem.sapphire": case "gem.diamond": case "gem.dragon": return true;
                default: return false;
            }
        }

        public static bool IsSupportedMonster(string monsterId)
        {
            return monsterId != null && monsterId.Length == 10 &&
                monsterId.StartsWith("monster.", StringComparison.Ordinal) &&
                int.TryParse(monsterId.Substring(8), out int monsterNumber) &&
                monsterNumber >= 1 && monsterNumber <= 10 &&
                monsterId == "monster." + monsterNumber.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        public bool TryValidate(out string error)
        {
            if (!TryValidateGameplay(out error)) return false;
            if (presentation == null || string.IsNullOrWhiteSpace(presentation.textKey) ||
                (string.IsNullOrWhiteSpace(presentation.authoredTitle) != string.IsNullOrWhiteSpace(presentation.authoredDescription)) ||
                !Enum.IsDefined(typeof(ResearchValueDisplay), presentation.valueDisplay))
            { error = "Research presentation or value display is invalid."; return false; }
            return true;
        }

        public bool TryValidateGameplay(out string error)
        {
            if (string.IsNullOrWhiteSpace(stableId)) { error = "Research definition ID is empty."; return false; }
            if (gameplay == null || gameplay.ranks == null || gameplay.ranks.Length == 0)
            { error = "Research gameplay or ranks are missing."; return false; }
            if (!Enum.IsDefined(typeof(ResearchEffectKind), gameplay.kind) ||
                (gameplay.kind == ResearchEffectKind.CursorStat && !Enum.IsDefined(typeof(ResearchStat), gameplay.target)))
            { error = "Research target is invalid."; return false; }
            if ((gameplay.kind == ResearchEffectKind.SkillUnlock || gameplay.kind == ResearchEffectKind.SkillStat) &&
                (!SkillStatUpgrade.IsKnownSkill(gameplay.targetId) ||
                 (gameplay.kind == ResearchEffectKind.SkillStat && !SkillStatUpgrade.IsAllowed(gameplay.targetId, gameplay.statId))))
            { error = "Research skill target is invalid."; return false; }
            if (gameplay.IsMonster &&
                (!IsSupportedMonster(gameplay.targetId) ||
                 (gameplay.kind == ResearchEffectKind.MonsterUnlock && gameplay.targetId == ResearchGameplay.StartingMonsterId)))
            { error = "Research monster target is invalid."; return false; }
            bool unlock = gameplay.kind == ResearchEffectKind.SkillUnlock || gameplay.kind == ResearchEffectKind.MonsterUnlock;
            if (unlock && gameplay.ranks.Length != 1) { error = "Unlock research must have one rank."; return false; }
            if (float.IsNaN(gameplay.baselineValue) || float.IsInfinity(gameplay.baselineValue) ||
                (gameplay.kind == ResearchEffectKind.FieldDuration && (gameplay.baselineValue < 15f || gameplay.baselineValue > 30f)) ||
                (gameplay.kind == ResearchEffectKind.MonsterProduction && (gameplay.baselineValue < 1f || gameplay.baselineValue > 16f || gameplay.baselineValue != Math.Floor(gameplay.baselineValue))))
            { error = "Research baseline is invalid."; return false; }
            if ((gameplay.kind == ResearchEffectKind.MonsterValue || gameplay.kind == ResearchEffectKind.MonsterSpawnIntervalReduction) && gameplay.ranks.Length != 1)
            { error = "Spawn-time and gemstone-value research must have one rank."; return false; }
            for (int i = 0; i < MaxRank; i++)
            {
                ResearchRank rank = gameplay.ranks[i];
                float increment = rank.levelDelta;
                float value = GetEffectValue(i + 1);
                float fieldDuration = gameplay.templateTier > 0 ? gameplay.baselineValue + value : value;
                bool interval = gameplay.kind == ResearchEffectKind.CursorStat && gameplay.target == ResearchStat.Interval;
                if (!IsSupportedCurrency(rank.cost.currencyId) || rank.cost.amount < 0 || float.IsNaN(increment) || float.IsInfinity(increment) || float.IsNaN(value) || float.IsInfinity(value) ||
                    (interval ? increment > 0f : increment < 0f) ||
                    (unlock && value != 1f) ||
                    (gameplay.kind == ResearchEffectKind.FieldDuration && (fieldDuration < 15f || fieldDuration > 30f)) ||
                    (gameplay.kind == ResearchEffectKind.MonsterProduction && (value < 1 || value > 16 || value != Math.Floor(value))) ||
                    (gameplay.kind == ResearchEffectKind.MonsterSpawnIntervalReduction && value <= 0f) ||
                    (gameplay.kind == ResearchEffectKind.MonsterValue && (value < 1f || value != Math.Floor(value) || (double)value >= long.MaxValue)) ||
                    (gameplay.kind == ResearchEffectKind.SkillStat && (gameplay.statId == "simultaneousHits" || gameplay.statId == "count") && value != Math.Floor(value)) ||
                    (gameplay.kind == ResearchEffectKind.CursorStat && gameplay.target == ResearchStat.Attack && (value != Math.Floor(value) || (double)value >= long.MaxValue)))
                { error = "Research ranks contain an invalid cost or cumulative effect."; return false; }
            }
            error = null;
            return true;
        }
    }
}
