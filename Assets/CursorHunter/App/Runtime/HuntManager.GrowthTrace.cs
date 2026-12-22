#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using UnityEditor;
using UnityEngine;

namespace CursorHunter.App
{
    public sealed partial class HuntManager
    {
        private const string TraceMenu = "Tools/Cursor Hunter/Record Growth Runs";
        private string growthFile;
        private GrowthSample pendingSample;
        private long[] previousWallet;
        private double previousEnd;

        [MenuItem(TraceMenu)]
        private static void ToggleTrace()
        {
            bool enabled = !SessionState.GetBool(TraceMenu, false);
            SessionState.SetBool(TraceMenu, enabled);
            Menu.SetChecked(TraceMenu, enabled);
        }

        [MenuItem(TraceMenu, true)]
        private static bool CheckTrace()
        {
            Menu.SetChecked(TraceMenu, SessionState.GetBool(TraceMenu, false));
            return true;
        }

        [Serializable]
        private sealed class GrowthSample
        {
            public double start, menuSeconds, end;
            public float elapsed;
            public string world, pet, reason;
            public int level, cleared, ranks, boss, killed;
            public bool eggPurchased, eggBroken, mastery;
            public string[] cards, relics;
            public long[] before, after, spent, ordinary = new long[6], worldBonus = new long[6],
                piggy = new long[6], bossRewards = new long[6], other = new long[6];
        }

        private long[] CaptureWallet() =>
            PetDefinition.Currencies.Select(id => progressionController.GetResearchGemstoneBalance(id)).ToArray();

        private void StartGrowthSample()
        {
            pendingSample = null;
            if (!_runUsesTraitScreen || !progressionController || !SessionState.GetBool(TraceMenu, false))
            {
                previousWallet = null;
                growthFile = null;
                return;
            }
            try
            {
                TraitProgressionStore.TryLoad(out var save);
                var before = CaptureWallet();
                double start = Time.realtimeSinceStartupAsDouble;
                pendingSample = new GrowthSample
                {
                    start = start,
                    menuSeconds = previousWallet == null ? 0 : start - previousEnd,
                    world = _lastWorld?.stableId,
                    boss = _lastBossStage,
                    level = progressionController.PlayerLevel,
                    pet = progressionController.EquippedPet?.stableId,
                    ranks = save?.researchRanks?.Sum(r => r.rank) ?? 0,
                    cards = progressionController.TraitCards.OwnedIds.ToArray(),
                    relics = save?.ownedRelicIds?.ToArray() ?? Array.Empty<string>(),
                    before = before,
                    spent = (previousWallet ?? before).Zip(before, (a, b) => a - b).ToArray()
                };
                combatRunController.BeginGrowthSample();
            }
            catch (Exception e) { DropGrowthSample(e); }
        }

        private void EndGrowthSample(RunResult result)
        {
            var row = pendingSample;
            pendingSample = null;
            if (row == null || IsBalanceResult(result)) return;
            try
            {
                row.end = Time.realtimeSinceStartupAsDouble;
                row.elapsed = result.ElapsedSeconds;
                row.killed = result.DefeatedCount;
                row.reason = result.EndReason.ToString();
                row.after = CaptureWallet();
                row.eggPurchased = progressionController.EggResearched;
                row.eggBroken = progressionController.EggBroken;
                row.mastery = progressionController.AllResearchMastered;
                row.cleared = progressionController.HighestBossStageCleared;
                for (int i = 0; i < row.after.Length; ++i)
                {
                    long delta = row.after[i] - row.before[i];
                    if (row.boss != 0) row.bossRewards[i] = delta;
                    else if (result.SettlementPolicy == RunSettlementPolicy.Eligible)
                    {
                        string currency = PetDefinition.Currencies[i];
                        combatRunController.ReadGrowthSample(currency, out row.ordinary[i], out row.worldBonus[i]);
                        foreach (var reward in result.Rewards)
                            if (reward.CurrencyId == currency) row.piggy[i] = result.PiggyBankBonus(reward);
                        row.other[i] = delta - row.ordinary[i] - row.worldBonus[i] - row.piggy[i];
                    }
                }
                if (growthFile == null)
                {
                    string path = Path.Combine(Application.dataPath, "../output/local-verification/growth-runs");
                    Directory.CreateDirectory(path);
                    growthFile = Path.Combine(path, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".jsonl");
                }
                File.AppendAllText(growthFile, JsonUtility.ToJson(row) + "\n");
                previousWallet = row.after;
                previousEnd = row.end;
            }
            catch (Exception e) { DropGrowthSample(e); }
        }

        private void DropGrowthSample(Exception error)
        {
            pendingSample = null;
            previousWallet = null;
            Debug.LogWarning("Growth sample skipped: " + error.Message);
        }
    }
}
#endif
