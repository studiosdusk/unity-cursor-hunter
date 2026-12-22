using System;
using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.Data
{
    /// <summary>Authored per card. A gold card is its own definition, not an upgrade of a normal card.</summary>
    public enum TraitCardRank
    {
        [InspectorName("일반")] Normal = 0,
        [InspectorName("골드")] Gold = 1,
        [InspectorName("다이아")] Diamond = 2
    }

    public enum TraitCardEffectKind
    {
        BattleRewardMultiplier = 0,
        TreasureChestAtBattleStart = 1,
        PeriodicCursorRangeBoost = 2,
        NormalMonsterExperienceBonus = 3,
        NormalMonsterKillExplosion = 4,
        PeriodicMonsterBombMark = 5,
        CriticalHitDamageBurst = 6,
        FinalSecondsRewardBonus = 7,
        BattleStartFlameZone = 8,
        BattleStartBombField = 9,
        BattleStartCircleBalls = 10,
        BattleCriticalGuarantee = 11,
        BossCriticalMultiplierBonus = 12,
        PiggyBank = 13,
        PermanentCursorRangeBonus = 14
    }

    [Serializable]
    public sealed class TraitCardPresentationDefinition
    {
        [Tooltip("TraitCardText.xlsx의 키 접두사. 제목과 설명은 .title과 .description을 사용합니다.")]
        public string textKey;
        public Sprite icon;
        [Min(0)] public int displayOrder;
    }

    [Serializable]
    public sealed class TraitCardRewardMultiplierEffect
    {
        [Min(1), Tooltip("주사위의 면 수입니다. 각 눈은 같은 확률로 나옵니다.")]
        public int diceSides = 6;
        [Min(1), Tooltip("추가 경험치를 획득하는 주사위 눈입니다.")]
        public int winningFace = 6;
        [Min(1f), Tooltip("당첨 시 전투에서 획득한 경험치에 곱하는 배율입니다.")]
        public float rewardMultiplier = 6f;
    }

    [Serializable]
    public sealed class TraitCardTreasureChestEffect
    {
        [Range(0f, 100f), Tooltip("일반 전투 시작 시 보물상자를 생성할 확률 (%).")]
        public float chancePercent = 100f;
        [Min(1), Tooltip("일반 전투 시작 시 생성할 보물상자 수. 재화 종류와 양은 보물상자 설정에서 정합니다.")]
        public int spawnCount = 1;
        [Tooltip("보물상자의 체력, 외형, 보상을 관리하는 몬스터 SO입니다.")]
        public MonsterDefinition monsterDefinition;
    }

    [Serializable]
    public sealed class TraitCardCursorRangeEffect
    {
        [Min(0f)] public float intervalSeconds;
        [Range(0f, 100f)] public float chancePercent;
        [Min(0f)] public float durationSeconds;
        [Min(0f), Tooltip("커서 범위의 증가율입니다. 예: 50은 +50%입니다.")]
        public float rangeIncreasePercent;
    }

    [Serializable]
    public sealed class TraitCardPermanentCursorRangeEffect
    {
        [Min(0f), Tooltip("전투 시작부터 끝까지 커서 공격 반경에 적용할 증가율 (%).")]
        public float rangeIncreasePercent = 100f;
    }

    [Serializable]
    public sealed class TraitCardExperienceEffect
    {
        [Min(0f), Tooltip("일반 몬스터 처치 경험치의 증가율입니다. 예: 10은 +10%입니다.")]
        public float bonusPercent;
    }

    [Serializable]
    public sealed class TraitCardKillExplosionEffect
    {
        [Header("밸런스")]
        [Range(0f, 100f), Tooltip("일반 몬스터를 처치했을 때 폭발할 확률 (%).")]
        public float chancePercent = 20f;
        [Min(0f), Tooltip("폭발 피해 = 커서 공격력 × 이 값.")]
        public float attackDamageMultiplier = 5f;
        [Tooltip("폭발 BoxCollider2D의 가로·세로 크기 (월드 단위). 전장 크기 배율이 함께 적용됩니다.")]
        public Vector2 areaSize = new Vector2(4f, 4f);
        [Min(0f), Tooltip("처치 후 폭발하기까지의 시간 (초).")]
        public float delaySeconds = 0.1f;

        [Header("이펙트")]
        [Tooltip("루트에 BoxCollider2D와 KillExplosionEffect가 있는 폭발 프리팹. 자식 중 하나가 무작위로 재생됩니다.")]
        public GameObject effectPrefab;
        [Min(0.01f), Tooltip("폭발 이펙트의 크기 배율.")]
        public float effectScale = 0.35f;
        [Min(0.05f), Tooltip("폭발 이펙트를 풀로 되돌리기까지의 시간 (초).")]
        public float effectDurationSeconds = 1f;
        [Tooltip("폭발 이펙트의 정렬 순서. 몬스터는 0~199, 체력바는 250입니다.")]
        public int sortingOrder = 210;

        [Header("오브젝트 풀")]
        [Range(1, 64), Tooltip("동시에 재생할 수 있는 폭발 수. 가득 차면 빈자리가 날 때까지 기다립니다.")]
        public int poolSize = 12;
    }

    [Serializable]
    public sealed class TraitCardBombMarkEffect
    {
        [Header("밸런스")]
        [Min(0.1f), Tooltip("전투 시작 또는 표식이 사라진 뒤, 다음 표식을 남기기까지의 시간 (초). 표식은 한 번에 하나입니다.")]
        public float intervalSeconds = 5f;
        [Min(0f), Tooltip("폭발 피해 = 커서 공격력 × 이 값.")]
        public float attackDamageMultiplier = 5f;
        [Tooltip("폭발 BoxCollider2D의 가로·세로 크기 (월드 단위). 전장 크기 배율이 함께 적용됩니다.")]
        public Vector2 areaSize = new Vector2(8f, 8f);
        [Min(0f), Tooltip("표식 몬스터를 처치한 뒤 폭발하기까지의 시간 (초).")]
        public float delaySeconds = 0.1f;

        [Header("폭발 이펙트")]
        [Tooltip("루트에 BoxCollider2D와 KillExplosionEffect가 있는 폭발 프리팹. 자식 중 하나가 무작위로 재생됩니다.")]
        public GameObject effectPrefab;
        [Min(0.01f), Tooltip("폭발 이펙트의 크기 배율.")]
        public float effectScale = 0.7f;
        [Min(0.05f), Tooltip("폭발 이펙트를 풀로 되돌리기까지의 시간 (초).")]
        public float effectDurationSeconds = 1f;
        [Tooltip("폭발 이펙트의 정렬 순서. 몬스터는 0~199, 체력바는 250입니다.")]
        public int sortingOrder = 210;
        [Range(1, 64), Tooltip("동시에 재생할 수 있는 폭발 수. 가득 차면 빈자리가 날 때까지 기다립니다.")]
        public int poolSize = 4;

        [Header("표식")]
        [Tooltip("표식 몬스터의 머리 위에 표시할 이미지.")]
        public Sprite markSprite;
        [Min(0.01f), Tooltip("표식의 크기 배율.")]
        public float markScale = 0.5f;
        [Tooltip("몬스터 외형의 윗부분에서 표식 중심까지의 높이.")]
        public float markHeightOffset = 0.4f;
        [Range(0f, 0.9f), Tooltip("크기가 커졌다 작아지는 정도. 0.2는 ±20%입니다.")]
        public float markPulseAmount = 0.2f;
        [Min(0f), Tooltip("초당 크기 변화 횟수.")]
        public float markPulseSpeed = 2f;
        [Min(0f), Tooltip("위아래로 움직이는 폭.")]
        public float markBobHeight = 0.15f;
        [Min(0f), Tooltip("초당 위아래 왕복 횟수.")]
        public float markBobSpeed = 1.2f;
        [Tooltip("표식의 정렬 순서. 체력바(250)보다 크면 앞에 보입니다.")]
        public int markSortingOrder = 260;
    }

    [Serializable]
    public sealed class TraitCardCriticalBurstEffect
    {
        [Range(0f, 100f), Tooltip("치명타가 발생한 타격마다 추가 피해가 터질 확률 (%).")]
        public float chancePercent = 33f;
        [Min(1f), Tooltip("발동 시 치명타 피해에 곱하는 값. 치명타 2배에 2를 설정하면 총 4배입니다.")]
        public float damageMultiplier = 2f;
        [Min(1f), Tooltip("발동한 타격의 피해 숫자 크기. 일반 치명타 숫자에 곱합니다.")]
        public float damageTextScale = 1.5f;
    }

    [Serializable]
    public sealed class TraitCardCriticalGuaranteeEffect
    {
        [Range(0f, 100f), Tooltip("일반 전투 시작 때 한 번 판정하는 발동 확률 (%).")]
        public float chancePercent = 7.77f;
        [Range(0f, 100f), Tooltip("발동하면 이번 전투 동안 적용하는 치명타 확률 (%). 기존 확률보다 낮으면 기존 확률을 씁니다.")]
        public float criticalChancePercent = 100f;
    }

    [Serializable]
    public sealed class TraitCardBossCriticalBonusEffect
    {
        [Min(0.01f), Tooltip("보스 전투에서 치명타 배율에 더하는 값. 기본 치명타 2배에 0.5를 설정하면 2.5배입니다.")]
        public float criticalMultiplierBonus = 0.5f;
    }

    [Serializable]
    public sealed class TraitCardPiggyBankEffect
    {
        [Min(1), Tooltip("한 판에서 저금통을 열기 위해 필요한 처치 수입니다.")]
        public int killThreshold = 100;
        [Range(1, 100), Tooltip("목표 처치 수에 도달할 때까지 모은 젬스톤에 한 번만 추가하는 비율입니다 (%).")]
        public int bonusPercent = 50;
    }

    [Serializable]
    public sealed class TraitCardFeverTimeEffect
    {
        [Min(0.1f), Tooltip("전투의 남은 시간이 이 값(초) 이하일 때 처치한 일반 몬스터에 적용합니다.")]
        public float durationSeconds = 5f;
        [Min(1f), Tooltip("피버타임에 처치한 일반 몬스터의 젬스톤과 경험치에 곱하는 값.")]
        public float rewardMultiplier = 2f;
    }

    [Serializable]
    public sealed class TraitCardFlameZoneEffect
    {
        [Header("밸런스")]
        [Range(1, 8), Tooltip("전투 시작 시 만드는 화염 지대 수. 위치는 전투마다 무작위입니다.")]
        public int spawnCount = 1;
        [Min(0.1f), Tooltip("화염 지대의 반지름 (월드 단위). 몬스터의 판정 상자가 원에 닿으면 피해를 받습니다.")]
        public float radius = 3f;
        [Min(0.05f), Tooltip("닿아 있는 몬스터 한 마리가 다시 피해를 받기까지의 시간 (초). 처음 닿으면 바로 피해를 줍니다.")]
        public float tickIntervalSeconds = 1f;
        [Min(0.01f), Tooltip("한 번의 피해 = 커서 공격력 × 이 값.")]
        public float attackDamageMultiplier = 1f;

        [Header("이펙트")]
        [Tooltip("화염 지대마다 하나씩 배치하는 불꽃 파티클 프리팹.")]
        public GameObject effectPrefab;
        [Min(0.01f), Tooltip("불꽃의 크기 배율. 반지름 3 기준이며 반지름에 비례합니다.")]
        public float effectScale = 1f;
        [Tooltip("불꽃을 아래로 내려 원의 중심에 맞추는 값. 불꽃 크기 배율을 곱합니다.")]
        public float effectHeightOffset = -3f;
        [Tooltip("불꽃의 정렬 순서. 배경은 -8 이하, 몬스터는 0~199입니다.")]
        public int sortingOrder = -1;
    }

    [Serializable]
    public sealed class TraitCardCircleBallEffect
    {
        [Header("밸런스")]
        [Range(1, 8), Tooltip("커서 주위를 도는 구체의 수. 같은 간격으로 늘어섭니다.")]
        public int ballCount = 3;
        [Min(0.1f), Tooltip("도는 반지름 = 커서 공격 범위의 반지름 × 이 값. 커서 범위가 늘면 함께 커집니다.")]
        public float orbitRadiusMultiplier = 1f;
        [Tooltip("초당 회전 각도. 양수는 시계 방향, 음수는 반시계 방향입니다.")]
        public float rotationDegreesPerSecond = 180f;
        [Min(0.01f), Tooltip("한 번의 피해 = 커서 공격력 × 이 값.")]
        public float attackDamageMultiplier = 1f;
        [Min(0.05f), Tooltip("구체에 닿은 몬스터 한 마리가 다시 피해를 받기까지의 시간 (초). 구체가 여러 개여도 함께 셉니다.")]
        public float hitIntervalSeconds = 0.5f;

        [Header("외형")]
        [Min(0.05f), Tooltip("구체의 피해 판정 반지름 (월드 단위). 외형 크기는 별도 배율로 조절합니다.")]
        public float ballRadius = 0.6f;
        [Tooltip("구체 이미지. 비워 두면 코드로 만든 둥근 구체를 씁니다.")]
        public Sprite ballSprite;
        [Tooltip("구체와 빛 번짐의 색. 이미지를 지정하면 이미지에 곱합니다.")]
        public Color ballColor = new Color(0.35f, 0.75f, 1f, 1f);
        [Tooltip("구체의 정렬 순서. 몬스터는 0~199, 폭발 이펙트는 210, 체력바는 250입니다.")]
        public int sortingOrder = 220;
        [Min(0.01f), Tooltip("판정 반지름과 별개인 몸통 표시 크기 배율.")]
        public float visualScale = 1f;
        [Min(0.01f), Tooltip("몸통 대비 글로우 크기 배율.")]
        public float glowScale = 2.2f;
        [Range(0f, 1f), Tooltip("글로우 기본 불투명도.")]
        public float glowOpacity = 0.35f;
        [Range(0f, 1f), Tooltip("혜성 꼬리의 불투명도.")]
        public float trailOpacity = 0.28f;
        [Min(0.01f), Tooltip("혜성 꼬리의 폭 배율.")]
        public float trailWidth = 1f;
        [Min(0.01f), Tooltip("글로우 맥동 주기 (초).")]
        public float glowPulsePeriod = 1.25f;
        [Range(0f, 1f), Tooltip("글로우 알파 맥동 세기.")]
        public float glowPulseAlpha = 0.25f;
        [Range(0f, 1f), Tooltip("글로우 크기 맥동 세기.")]
        public float glowPulseScale = 0.12f;
        [Min(0.01f), Tooltip("잔상이 남는 시간 (초).")]
        public float trailSeconds = 0.25f;
        [Min(1f), Tooltip("피해 적용 시 몸통 최대 크기 배율.")]
        public float hitPunchScale = 1.25f;
        [Min(0.01f), Tooltip("타격 펀치 시간 (초).")]
        public float hitPunchSeconds = 0.1f;
        [Min(0.01f), Tooltip("타격 스파크 시간 (초).")]
        public float sparkSeconds = 0.18f;
        [Min(0.01f), Tooltip("타격 스파크 크기 배율.")]
        public float sparkScale = 0.14f;
        [Min(0.01f), Tooltip("커서에서 궤도로 펼쳐지는 시간 (초).")]
        public float appearSeconds = 0.3f;
        [Min(0.01f), Tooltip("숨김 페이드 시간 (초).")]
        public float fadeSeconds = 0.15f;
    }

    [Serializable]
    public sealed class TraitCardBombFieldEffect
    {
        [Header("배치")]
        [Tooltip("폭탄의 외형, 크기, 판정 상자를 관리하는 몬스터 SO입니다. 체력은 아래 배율로 정하고 보상은 지급하지 않습니다.")]
        public MonsterDefinition monsterDefinition;
        [Range(1, 8), Tooltip("전투 시작 시 배치하는 폭탄의 최소 수.")]
        public int minSpawnCount = 1;
        [Range(1, 8), Tooltip("전투 시작 시 배치하는 폭탄의 최대 수. 최소와 최대 사이에서 전투마다 무작위로 정합니다.")]
        public int maxSpawnCount = 3;
        [Min(0f), Tooltip("폭탄끼리 유지하는 최소 거리 (월드 단위). 자리가 없으면 적게 배치합니다.")]
        public float minSpacing = 7f;

        [Header("밸런스")]
        [Min(0.01f), Tooltip("폭탄 체력 = 커서 공격력 × 이 값.")]
        public float healthAttackMultiplier = 5f;
        [Min(0.01f), Tooltip("폭발 피해 = 커서 공격력 × 이 값.")]
        public float attackDamageMultiplier = 10f;
        [Tooltip("폭발 BoxCollider2D의 가로·세로 크기 (월드 단위). 전장 크기 배율이 함께 적용됩니다.")]
        public Vector2 areaSize = new Vector2(16.2f, 16.2f);
        [Min(0f), Tooltip("폭탄이 빨개진 뒤 폭발하기까지의 시간 (초). 한 번에 부숴도 같습니다.")]
        public float fuseSeconds = 1f;

        [Header("폭발 이펙트")]
        [Tooltip("루트에 BoxCollider2D와 KillExplosionEffect가 있는 폭발 프리팹. 자식 중 하나가 무작위로 재생됩니다.")]
        public GameObject effectPrefab;
        [Min(0.01f), Tooltip("폭발 이펙트의 크기 배율.")]
        public float effectScale = 1.8f;
        [Min(0.05f), Tooltip("폭발 이펙트를 풀로 되돌리기까지의 시간 (초).")]
        public float effectDurationSeconds = 1.5f;
        [Tooltip("폭발 이펙트의 정렬 순서. 몬스터는 0~199, 체력바는 250입니다.")]
        public int sortingOrder = 210;
    }

    [Serializable]
    public sealed class TraitCardGameplayDefinition
    {
        public TraitCardEffectKind effectKind;
        public TraitCardRewardMultiplierEffect rewardMultiplier = new TraitCardRewardMultiplierEffect();
        public TraitCardTreasureChestEffect treasureChest = new TraitCardTreasureChestEffect();
        public TraitCardCursorRangeEffect cursorRange = new TraitCardCursorRangeEffect();
        public TraitCardPermanentCursorRangeEffect permanentCursorRange = new TraitCardPermanentCursorRangeEffect();
        public TraitCardExperienceEffect normalMonsterExperience = new TraitCardExperienceEffect();
        public TraitCardKillExplosionEffect killExplosion = new TraitCardKillExplosionEffect();
        public TraitCardBombMarkEffect bombMark = new TraitCardBombMarkEffect();
        public TraitCardCriticalBurstEffect criticalBurst = new TraitCardCriticalBurstEffect();
        public TraitCardFeverTimeEffect feverTime = new TraitCardFeverTimeEffect();
        public TraitCardFlameZoneEffect flameZone = new TraitCardFlameZoneEffect();
        public TraitCardBombFieldEffect bombField = new TraitCardBombFieldEffect();
        public TraitCardCircleBallEffect circleBall = new TraitCardCircleBallEffect();
        public TraitCardCriticalGuaranteeEffect criticalGuarantee = new TraitCardCriticalGuaranteeEffect();
        public TraitCardBossCriticalBonusEffect bossCriticalBonus = new TraitCardBossCriticalBonusEffect();
        public TraitCardPiggyBankEffect piggyBank = new TraitCardPiggyBankEffect();
    }

    /// <summary>One independently authored card; visible text belongs to TraitCardText.xlsx.</summary>
    [CreateAssetMenu(menuName = "Cursor Hunter/Trait Cards/Definition")]
    public sealed class TraitCardDefinition : ScriptableObject
    {
        public string stableId;
        [Tooltip("카드 등급입니다. 각 등급의 카드는 승급이 아닌 별도의 카드입니다.")]
        public TraitCardRank rank = TraitCardRank.Normal;
        public TraitCardPresentationDefinition presentation = new TraitCardPresentationDefinition();
        public TraitCardGameplayDefinition gameplay = new TraitCardGameplayDefinition();

        public const int NormalDrawWeight = 16;
        public const int GoldDrawWeight = 4;
        public const int DiamondDrawWeight = 1;
        /// <summary>Per-card candidate weights; normal:gold:diamond is 16:4:1.</summary>
        public int DrawWeight => rank == TraitCardRank.Diamond ? DiamondDrawWeight :
            rank == TraitCardRank.Gold ? GoldDrawWeight : NormalDrawWeight;

        public bool TryValidate(out string error)
        {
            if (string.IsNullOrWhiteSpace(stableId) || !stableId.StartsWith("trait_card.", StringComparison.Ordinal))
            { error = "Trait card ID must start with trait_card."; return false; }
            if (!Enum.IsDefined(typeof(TraitCardRank), rank))
            { error = "Trait card rank is invalid."; return false; }
            if (presentation == null || !string.Equals(presentation.textKey, stableId, StringComparison.Ordinal) ||
                presentation.icon == null || presentation.displayOrder < 0)
            { error = "Trait card presentation needs a matching text key, icon, and non-negative order."; return false; }
            if (gameplay == null || !Enum.IsDefined(typeof(TraitCardEffectKind), gameplay.effectKind))
            { error = "Trait card effect kind is invalid."; return false; }

            switch (gameplay.effectKind)
            {
                case TraitCardEffectKind.PiggyBank:
                    if (gameplay.piggyBank == null || gameplay.piggyBank.killThreshold < 1 ||
                        gameplay.piggyBank.bonusPercent < 1 || gameplay.piggyBank.bonusPercent > 100)
                    { error = "Piggy bank requires a positive kill threshold and a bonus from 1 to 100 percent."; return false; }
                    break;
                case TraitCardEffectKind.BattleRewardMultiplier:
                    var reward = gameplay.rewardMultiplier;
                    if (reward == null || reward.diceSides < 1 || reward.winningFace < 1 ||
                        reward.winningFace > reward.diceSides || !Finite(reward.rewardMultiplier) || reward.rewardMultiplier < 1f)
                    { error = "Battle reward dice or experience multiplier is invalid."; return false; }
                    break;
                case TraitCardEffectKind.TreasureChestAtBattleStart:
                    if (gameplay.treasureChest == null || !IsPercent(gameplay.treasureChest.chancePercent) ||
                        gameplay.treasureChest.spawnCount < 1 ||
                        gameplay.treasureChest.spawnCount > CursorHunter.Contracts.TreasureChestTraitSnapshot.MaximumChestCount ||
                        gameplay.treasureChest.monsterDefinition == null ||
                        gameplay.treasureChest.monsterDefinition.VisualPrefab == null)
                    { error = "Treasure chest chance, count or monster definition is invalid."; return false; }
                    break;
                case TraitCardEffectKind.PeriodicCursorRangeBoost:
                    var range = gameplay.cursorRange;
                    if (range == null || !IsPositive(range.intervalSeconds) || !IsPercent(range.chancePercent) ||
                        !IsPositive(range.durationSeconds) || !IsNonNegative(range.rangeIncreasePercent))
                    { error = "Periodic cursor range effect is invalid."; return false; }
                    break;
                case TraitCardEffectKind.PermanentCursorRangeBonus:
                    if (gameplay.permanentCursorRange == null ||
                        !IsNonNegative(gameplay.permanentCursorRange.rangeIncreasePercent))
                    { error = "Permanent cursor range effect is invalid."; return false; }
                    break;
                case TraitCardEffectKind.NormalMonsterExperienceBonus:
                    if (gameplay.normalMonsterExperience == null || !IsNonNegative(gameplay.normalMonsterExperience.bonusPercent))
                    { error = "Normal monster experience bonus is invalid."; return false; }
                    break;
                case TraitCardEffectKind.NormalMonsterKillExplosion:
                    var explosion = gameplay.killExplosion;
                    if (explosion == null || !IsPercent(explosion.chancePercent) ||
                        !IsPositive(explosion.attackDamageMultiplier) || !IsPositive(explosion.areaSize.x) ||
                        !IsPositive(explosion.areaSize.y) || !IsNonNegative(explosion.delaySeconds) ||
                        !IsPositive(explosion.effectScale) || !IsPositive(explosion.effectDurationSeconds) ||
                        explosion.poolSize < 1 || explosion.poolSize > 64 ||
                        explosion.effectPrefab == null || explosion.effectPrefab.GetComponent<BoxCollider2D>() == null)
                    { error = "Kill explosion values or effect prefab (with BoxCollider2D) are invalid."; return false; }
                    break;
                case TraitCardEffectKind.PeriodicMonsterBombMark:
                    var bomb = gameplay.bombMark;
                    if (bomb == null || !IsPositive(bomb.intervalSeconds) ||
                        !IsPositive(bomb.attackDamageMultiplier) || !IsPositive(bomb.areaSize.x) ||
                        !IsPositive(bomb.areaSize.y) || !IsNonNegative(bomb.delaySeconds) ||
                        !IsPositive(bomb.effectScale) || !IsPositive(bomb.effectDurationSeconds) ||
                        bomb.poolSize < 1 || bomb.poolSize > 64 ||
                        bomb.effectPrefab == null || bomb.effectPrefab.GetComponent<BoxCollider2D>() == null)
                    { error = "Bomb mark explosion values or effect prefab (with BoxCollider2D) are invalid."; return false; }
                    if (bomb.markSprite == null || !IsPositive(bomb.markScale) || !Finite(bomb.markHeightOffset) ||
                        !IsNonNegative(bomb.markPulseAmount) || bomb.markPulseAmount >= 1f ||
                        !IsNonNegative(bomb.markPulseSpeed) || !IsNonNegative(bomb.markBobHeight) ||
                        !IsNonNegative(bomb.markBobSpeed))
                    { error = "Bomb mark sprite or its presentation values are invalid."; return false; }
                    break;
                case TraitCardEffectKind.CriticalHitDamageBurst:
                    var burst = gameplay.criticalBurst;
                    if (burst == null || !IsPercent(burst.chancePercent) ||
                        !Finite(burst.damageMultiplier) || burst.damageMultiplier < 1f ||
                        !Finite(burst.damageTextScale) || burst.damageTextScale < 1f)
                    { error = "Critical burst chance, multiplier or text scale is invalid."; return false; }
                    break;
                case TraitCardEffectKind.FinalSecondsRewardBonus:
                    var fever = gameplay.feverTime;
                    if (fever == null || !IsPositive(fever.durationSeconds) ||
                        !Finite(fever.rewardMultiplier) || fever.rewardMultiplier < 1f)
                    { error = "Fever time duration or reward multiplier is invalid."; return false; }
                    break;
                case TraitCardEffectKind.BattleStartFlameZone:
                    var flame = gameplay.flameZone;
                    if (flame == null || flame.spawnCount < 1 || flame.spawnCount > 8 || !IsPositive(flame.radius) ||
                        !IsPositive(flame.tickIntervalSeconds) || !IsPositive(flame.attackDamageMultiplier) ||
                        !IsPositive(flame.effectScale) || !Finite(flame.effectHeightOffset) ||
                        flame.effectPrefab == null ||
                        flame.effectPrefab.GetComponentInChildren<ParticleSystem>(true) == null)
                    { error = "Flame zone values or effect prefab (with ParticleSystem) are invalid."; return false; }
                    break;
                case TraitCardEffectKind.BattleStartBombField:
                    var field = gameplay.bombField;
                    if (field == null || field.minSpawnCount < 1 || field.maxSpawnCount < field.minSpawnCount ||
                        field.maxSpawnCount > 8 || !IsNonNegative(field.minSpacing) ||
                        field.monsterDefinition == null || field.monsterDefinition.VisualPrefab == null)
                    { error = "Bomb field count, spacing or monster definition is invalid."; return false; }
                    if (!IsPositive(field.healthAttackMultiplier) || !IsPositive(field.attackDamageMultiplier) ||
                        !IsPositive(field.areaSize.x) || !IsPositive(field.areaSize.y) ||
                        !IsNonNegative(field.fuseSeconds) || !IsPositive(field.effectScale) ||
                        !IsPositive(field.effectDurationSeconds) || field.effectPrefab == null ||
                        field.effectPrefab.GetComponent<BoxCollider2D>() == null)
                    { error = "Bomb field explosion values or effect prefab (with BoxCollider2D) are invalid."; return false; }
                    break;
                case TraitCardEffectKind.BossCriticalMultiplierBonus:
                    var bossBonus = gameplay.bossCriticalBonus;
                    if (bossBonus == null || !IsPositive(bossBonus.criticalMultiplierBonus))
                    { error = "Boss critical multiplier bonus is invalid."; return false; }
                    break;
                case TraitCardEffectKind.BattleCriticalGuarantee:
                    var guarantee = gameplay.criticalGuarantee;
                    if (guarantee == null || !IsPercent(guarantee.chancePercent) ||
                        !IsPercent(guarantee.criticalChancePercent))
                    { error = "Critical guarantee chance values are invalid."; return false; }
                    break;
                case TraitCardEffectKind.BattleStartCircleBalls:
                    var ball = gameplay.circleBall;
                    if (ball == null || ball.ballCount < 1 || ball.ballCount > 8 ||
                        !IsPositive(ball.orbitRadiusMultiplier) || !Finite(ball.rotationDegreesPerSecond) ||
                        !IsPositive(ball.attackDamageMultiplier) || !IsPositive(ball.hitIntervalSeconds) ||
                        !IsPositive(ball.ballRadius) || !Finite(ball.ballColor.r) || !Finite(ball.ballColor.g) ||
                        !Finite(ball.ballColor.b) || !IsPositive(ball.ballColor.a))
                    { error = "Circle ball count, orbit, damage, size or color is invalid."; return false; }
                    if (!IsPositive(ball.visualScale) || !IsPositive(ball.glowScale) ||
                        !IsNonNegative(ball.glowOpacity) || ball.glowOpacity > 1f ||
                        !IsNonNegative(ball.trailOpacity) || ball.trailOpacity > 1f || !IsPositive(ball.trailWidth) ||
                        !IsPositive(ball.glowPulsePeriod) ||
                        !IsNonNegative(ball.glowPulseAlpha) || ball.glowPulseAlpha > 1f ||
                        !IsNonNegative(ball.glowPulseScale) || ball.glowPulseScale > 1f ||
                        !IsPositive(ball.trailSeconds) || !Finite(ball.hitPunchScale) || ball.hitPunchScale < 1f ||
                        !IsPositive(ball.hitPunchSeconds) || !IsPositive(ball.sparkSeconds) ||
                        !IsPositive(ball.sparkScale) || !IsPositive(ball.appearSeconds) || !IsPositive(ball.fadeSeconds))
                    { error = "Circle ball visual values are invalid."; return false; }
                    break;
            }
            error = null;
            return true;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool IsNonNegative(float value) => Finite(value) && value >= 0f;
        private static bool IsPositive(float value) => Finite(value) && value > 0f;
        private static bool IsPercent(float value) => IsNonNegative(value) && value <= 100f;
    }

    /// <summary>Loads validated definitions without imposing a fixed card count.</summary>
    public static class TraitCardDefinitionResources
    {
        public const string ResourcePath = "TraitCardDefinitions";

        public static bool TryLoad(out TraitCardDefinition[] definitions, out string error)
        {
            definitions = Resources.LoadAll<TraitCardDefinition>(ResourcePath);
            if (definitions == null || definitions.Length == 0)
            { error = "No trait card definitions found under Resources/" + ResourcePath; return false; }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var orders = new HashSet<int>();
            foreach (var definition in definitions)
            {
                if (definition == null)
                { error = "A trait card definition is missing."; return false; }
                if (!definition.TryValidate(out error)) return false;
                if (!ids.Add(definition.stableId) || !orders.Add(definition.presentation.displayOrder))
                { error = "Trait card IDs and display orders must be unique."; return false; }
            }
            Array.Sort(definitions, (left, right) => left.presentation.displayOrder.CompareTo(right.presentation.displayOrder));
            error = null;
            return true;
        }
    }
}
