using System;
using System.Collections.Generic;
using CursorHunter.Data;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.App
{
    public sealed partial class HuntManager
    {
        private const decimal FirstClearHarvestMultiplier = 1.5m;

        [Header("Boss challenge")]
        [SerializeField] private BossDefinition[] bosses = Array.Empty<BossDefinition>();
        [SerializeField] private BossHealthPresenter bossHealth;
        private bool _lastRunWasBoss, _lastBossSucceeded;
        private int _lastBossStage, _sessionHighestBossStage;
        private bool _sessionRequiresFieldBeforeBoss;
        public bool IsBossCombatActive => combatRunController != null &&
            combatRunController.IsRunActive && combatRunController.IsBossRun;
        public bool IsBossDeathPlaying => monsterSpawner != null && monsterSpawner.IsBossDeathPlaying;
        public int HighestBossStageCleared => connectTraitScreenToCombat && progressionController != null
            ? progressionController.HighestBossStageCleared : _sessionHighestBossStage;
        public bool AllBossesCleared => HighestBossStageCleared >= BossDefinition.StageCount;
        public bool RequiresFieldBeforeBoss => connectTraitScreenToCombat && progressionController != null
            ? progressionController.RequiresFieldBeforeBoss : _sessionRequiresFieldBeforeBoss;
        public int NextBossStage => Math.Min(BossDefinition.StageCount, HighestBossStageCleared + 1);

        private bool TryGetBossRewards(BossDefinition boss, ProgressionCombatSnapshot player,
            WorldStageDefinition world, out ResourceRewardSnapshot[] rewards)
        {
            rewards = null;
            if (boss == null) return true;
            try
            {
                rewards = player == null ? boss.CreateClearRewards()
                    : CreateFirstClearRewards(boss, player, world, progressionController.CanHarvestGemstone);
                return true;
            }
            catch (OverflowException)
            {
                Debug.LogError("Boss rewards exceed the supported range for " + boss.BossId, this);
                return false;
            }
        }

        // Quote once on entry. Combat applies the world's gem multiplier and any clover proc at settlement.
        public static ResourceRewardSnapshot[] CreateFirstClearRewards(BossDefinition boss,
            ProgressionCombatSnapshot player, WorldStageDefinition world, Predicate<string> canHarvest)
        {
            if (boss.Stage == BossDefinition.StageCount) return boss.CreateClearRewards();
            var rewards = boss.CreateClearRewards(canHarvest);
            var relics = RelicCombatModifiers.From(player.Relics);
            decimal seconds = (decimal)GetRunDuration(RunMode.NormalField, player, relicModifiers: relics);
            decimal production = world != null ? (decimal)world.monsterProductionMultiplier : 1m;
            decimal multiplier = (1m + (decimal)relics.MonsterKillRewardPercent / 100m) *
                                 (decimal)relics.FieldRewardMultiplier;
            var harvest = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var monster in player.Monsters)
            {
                if (!monster.Unlocked) continue;
                // The first wave arrives at t=0. The final instant belongs to the results screen.
                decimal interval = (decimal)ResolveSpawnInterval(monster.SpawnIntervalSeconds, relics);
                decimal waves = decimal.Ceiling(seconds / interval);
                decimal count = decimal.Ceiling(waves * monster.ProductionCount * production);
                decimal units = count * MonsterEconomy.GemMultiplier(monster.MonsterId) * multiplier;
                Add("gem.garnet", monster.GarnetReward, units);
                if (monster.BonusDropChancePercent > 0f)
                    Add(monster.BonusDropCurrencyId, monster.BonusDropAmount, units);
            }

            for (int i = 0; i < rewards.Length; i++)
            {
                var reward = rewards[i];
                if (!harvest.TryGetValue(reward.CurrencyId, out decimal amount)) continue;
                long floor = (long)decimal.Ceiling(FirstClearHarvestMultiplier * amount);
                if (floor > reward.Amount)
                    rewards[i] = new ResourceRewardSnapshot(reward.CurrencyId, floor);
            }
            return rewards;

            void Add(string id, long value, decimal units)
            {
                if (value <= 0) return;
                harvest.TryGetValue(id, out decimal current);
                harvest[id] = current + value * units;
            }
        }

        public void BeginBossRun()
        {
            ResolveReferences();
            BeginBossStage(NextBossStage);
        }

        /// <summary>Button OnClick: reset saved boss progress so the next challenge starts at stage one.</summary>
        public void ResetBossProgress()
        {
            ResolveReferences();
            if (connectTraitScreenToCombat && progressionController == null)
            {
                Debug.LogWarning("보스 진행도를 초기화할 특성 저장 시스템을 찾지 못했습니다.", this);
                return;
            }
            // Finish an already earned payout before resetting its stage record.
            if (!TrySavePendingRunRewards() ||
                progressionController != null && !progressionController.TryResetBossProgress())
            {
                Debug.LogWarning("보스 진행도 초기화를 저장하지 못했습니다. 다시 시도해 주세요.", this);
                return;
            }
            if (_lastRunWasBoss)
            {
                ResetPrototypeRun();
                if (uiRootController != null && uiRootController.CurrentScreen == UiScreenId.Combat)
                    uiRootController.ShowMainMenu();
            }
            _sessionHighestBossStage = 0;
            _sessionRequiresFieldBeforeBoss = false;
            _lastBossStage = 0;
            _lastRunWasBoss = false;
            _lastBossSucceeded = false;
        }

        public void BeginBossStage(int stage) => StartBossStage(stage, null);

        private void StartBossStage(int stage, WorldStageDefinition replayWorld)
        {
            ResolveReferences();
            if (stage < 1 || stage > BossDefinition.StageCount) return;
#if UNITY_EDITOR
            if (!HasCombatBalanceSettings)
#endif
            {
                if (!TrySavePendingRunRewards() || RequiresFieldBeforeBoss || stage != HighestBossStageCleared + 1) return;
            }
            if (bosses == null || bosses.Length == 0) bosses = Resources.LoadAll<BossDefinition>("BossDefinitions");
            foreach (BossDefinition boss in bosses)
                if (boss != null && boss.Stage == stage && boss.IsValid)
                {
                    BeginRun(null, boss, replayWorld);
                    return;
                }
            Debug.LogError($"Boss stage {stage} has no valid definition.", this);
        }

        public void ContinueFromResult()
        {
            if (!TrySavePendingRunRewards()) return;
            if (!_lastRunWasBoss || !_lastBossSucceeded) { ReplayLastRun(); return; }
            if (BossDefinition.CanChainNextStage(_lastBossStage)) BeginBossStage(_lastBossStage + 1);
            else BeginPrototypeRun();
        }

        public void OpenUpgrades()
        {
            if (!TrySavePendingRunRewards()) return;
            ResetPrototypeRun();
            testPanelToggleController?.HideTestPanel();
            uiRootController?.ShowTrait();
        }

        // Preserve the existing public entry point for Inspector/external callers.
        public bool TrySavePendingBossReward() => TrySavePendingRunRewards();
    }
}
