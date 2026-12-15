using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Data
{
    [CreateAssetMenu(menuName = "Cursor Hunter/World Stage")]
    public sealed class WorldStageDefinition : ScriptableObject
    {
        public const string ResourceFolder = "WorldStages";
        public string stableId;
        public int displayOrder;
        public string textKey;
        public GameObject mapPrefab;
        public Sprite preview;
        public bool initiallyUnlocked;
        public WorldStageDefinition prerequisite;
        [Min(0)] public int pointCost;
        [Range(0, 20)] public int requiredBossStage;
        public float monsterExperienceMultiplier = 1;
        public float monsterProductionMultiplier = 1;
        [Min(0), Tooltip("일반 몬스터가 공유하는 월드 상한. 0이면 기본 전투 규칙을 사용합니다.")]
        public int sharedMonsterAliveLimit;
        public float gemstoneMultiplier = 1;
        public float monsterHealthMultiplier = 1;
        public float petDamageMultiplier = 1;
        public float skillDamageMultiplier = 1;

        public static WorldStageDefinition[] LoadCatalog()
        {
            var stages = Resources.LoadAll<WorldStageDefinition>(ResourceFolder);
            Array.Sort(stages, (a, b) => a.displayOrder.CompareTo(b.displayOrder));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var maps = new HashSet<GameObject>();
            if (stages.Length == 0) throw new InvalidOperationException("Missing world stages.");
            for (int i = 0; i < stages.Length; i++)
            {
                var s = stages[i];
                var previous = i > 0 ? stages[i - 1] : null;
                if (string.IsNullOrWhiteSpace(s.stableId) || !ids.Add(s.stableId) ||
                    string.IsNullOrWhiteSpace(s.textKey) || !keys.Add(s.textKey) ||
                    s.mapPrefab == null || !maps.Add(s.mapPrefab) || s.preview == null ||
                    s.prerequisite != previous || s.initiallyUnlocked != (i == 0) ||
                    (previous != null && s.displayOrder == previous.displayOrder) ||
                    (i == 0 ? s.pointCost != 0 : s.pointCost <= 0) || s.requiredBossStage < 0 || s.requiredBossStage > 20 ||
                    s.sharedMonsterAliveLimit < 0 || s.sharedMonsterAliveLimit > GameInformation.MaximumAliveMonsters ||
                    !ValidMultiplier(s.monsterExperienceMultiplier) || !ValidMultiplier(s.monsterProductionMultiplier) ||
                    !ValidMultiplier(s.gemstoneMultiplier) || !ValidMultiplier(s.monsterHealthMultiplier) ||
                    !ValidMultiplier(s.petDamageMultiplier) || !ValidMultiplier(s.skillDamageMultiplier))
                    throw new InvalidOperationException("Invalid world stage configuration: " + s.name);
            }
            return stages;
        }

        private static bool ValidMultiplier(float value) =>
            value > 0 && !float.IsInfinity(value) && (double)value < (double)decimal.MaxValue;

        public void ApplyMonsterAliveLimit(CombatRulesInformation rules)
        {
            if (sharedMonsterAliveLimit == 0) return;
            // An explicit, stricter species cap from the balance editor still applies.
            rules.perMonsterAliveLimit = rules.perMonsterAliveLimit == rules.globalAliveLimit
                ? sharedMonsterAliveLimit : Math.Min(rules.perMonsterAliveLimit, sharedMonsterAliveLimit);
            rules.globalAliveLimit = sharedMonsterAliveLimit;
        }

        public long ScaleMonsterHealth(long health)
        {
            decimal scaled = decimal.Ceiling(health * (decimal)monsterHealthMultiplier);
            return Math.Max(1L, checked((long)scaled));
        }
    }
}
