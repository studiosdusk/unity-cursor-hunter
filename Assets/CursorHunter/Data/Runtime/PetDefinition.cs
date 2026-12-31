using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using Spine.Unity;
using UnityEngine;

namespace CursorHunter.Data
{
    [CreateAssetMenu(menuName = "Cursor Hunter/Pet")]
    public sealed class PetDefinition : ScriptableObject
    {
        public const string DragonId = "pet.baby_dragon";
        public const string Folder = "Pets";
        public static readonly IReadOnlyList<string> Currencies = Array.AsReadOnly(new[]
            { "gem.garnet", "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon" });

        public string stableId;
        [Min(1)] public int order;
        public string koreanName, englishName;
        public Sprite portrait;
        [Tooltip("펫 메뉴의 미리보기와 영입 연출에 사용할 스파인 데이터입니다.")]
        public SkeletonDataAsset skeleton;

        [Header("전투 외형")]
        [Tooltip("전투 중 생성할 펫 외형입니다. 프리팹 루트에 SkeletonAnimation이 필요합니다.")]
        public GameObject combatVisualPrefab;

        [Header("전투 능력치")]
        [Min(1), Tooltip("월드와 유물 등의 보정을 적용하기 전, 한 대상에게 주는 기본 피해입니다.")]
        public int damage;
        [Min(.4f), Tooltip("공격을 시작한 뒤 다음 공격을 시작할 수 있을 때까지의 시간입니다. 단위는 초입니다.")]
        public float attackInterval;
        [Min(1f), Tooltip("일반 전투 전용 공격 속도 배율입니다. 보스전과 알에는 적용되지 않습니다.")]
        public float normalFieldSpeedMultiplier = 1f;
        [Min(1f), Tooltip("일반 전투 전용 공격 반경 배율입니다.")]
        public float normalFieldRangeMultiplier = 1f;
        [Min(1), Tooltip("한 번의 공격으로 타격할 수 있는 서로 다른 대상의 최대 수입니다.")]
        public int targetCount = 1;
        [Min(.01f), Tooltip("보정 전 초당 이동 거리입니다. 순간이동하는 펫은 이동 속도로 접근하지 않습니다.")]
        public float moveSpeed = 4f;
        [Tooltip("대상에게 걸어가는 대신 근접 공격 위치로 순간이동합니다.")]
        public bool teleports;

        [Header("탐지와 공격 거리")]
        [Min(.01f), Tooltip("공격을 시작할 수 있는 기본 거리입니다. 월드 단위로 설정합니다.")]
        public float attackRange = 1.5f;
        [Min(.01f), Tooltip("주변에서 공격 대상을 찾는 기본 반경입니다. 월드 단위로 설정합니다.")]
        public float detectionRadius = 24f;
        [Min(1f), Tooltip("공격 시작 때 정한 주 대상에게만 적용하는 타격 거리 배율입니다. 1.3이면 기본 사거리의 130%까지 맞고, 추가 대상은 기본 사거리 안에서만 맞습니다.")]
        public float hitRangeMultiplier = 1.3f;
        [Range(.01f, 1f), Tooltip("다음 공격을 기다리는 동안 유지할 거리입니다. 0.8이면 기본 사거리의 80%까지 접근합니다. 공격이 준비되면 기본 사거리에서 바로 공격합니다.")]
        public float approachRatio = .8f;

        [Header("공격 타이밍")]
        [Min(0f), Tooltip("공격 시작부터 피해 판정까지의 시간입니다. 공격 동작 시간 이내이며 공격 간격보다 짧아야 합니다. 단위는 초입니다.")]
        public float impactDelay = .167f;
        [Min(0f), Tooltip("공격 동작의 기본 지속 시간입니다. 단위는 초입니다.")]
        public float attackDuration = .5f;

        [Header("영입")]
        [Tooltip("가넷, 토파즈, 자수정, 사파이어, 다이아몬드, 드래곤 스톤 순서")]
        public long[] price = Array.Empty<long>();
        public Sprite eggIcon;

        [NonSerialized] private string nameKey;
        public string DisplayName => LocalizationCatalog.Get(nameKey ??= stableId + ".name", koreanName);
        public bool IsDragon => stableId == DragonId;

        public float NormalFieldAttackInterval => attackInterval / normalFieldSpeedMultiplier;

        public PetCombatSnapshot CreateCombatSnapshot(bool normalField = false)
        {
            float speed = normalField ? normalFieldSpeedMultiplier : 1f;
            float range = normalField ? attackRange * normalFieldRangeMultiplier : attackRange;
            return new PetCombatSnapshot(stableId, damage, attackInterval / speed, targetCount, moveSpeed,
                range, detectionRadius, hitRangeMultiplier, approachRatio,
                impactDelay / speed, attackDuration / speed, teleports);
        }

        private static PetDefinition[] catalog;
        public static IReadOnlyList<PetDefinition> Catalog
        {
            get
            {
                if (catalog == null)
                {
                    catalog = Resources.LoadAll<PetDefinition>(Folder);
                    Array.Sort(catalog, (a, b) => a.order.CompareTo(b.order));
                }
                return catalog;
            }
        }

        public static PetDefinition Find(string id)
        {
            foreach (var pet in Catalog)
                if (pet.stableId == id) return pet;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCatalog() => catalog = null;
    }
}
