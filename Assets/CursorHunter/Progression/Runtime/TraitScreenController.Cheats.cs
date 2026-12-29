using System;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Contracts;
using CursorHunter.Progression.ResearchPrototype;

namespace CursorHunter.Progression
{
    public sealed partial class TraitScreenController
    {
        private bool _retiredProfile;

        /// <summary>Clear the profile and prevent this scene from saving again while App restarts it.</summary>
        public bool TryResetAllProgress()
        {
            if (_retiredProfile) return true;
            EnsureProgressionState();
            if (!CanPersistProfile() || !TraitProgressionStore.TryClearEntireProfile()) return false;
            _retiredProfile = true;
            _pendingResearchLayoutSave = false;
            return true;
        }

        // Retained for existing editor and play mode tools.
        public bool TryResetAllProgressForTesting() => TryResetAllProgress();

        /// <summary>Advance exactly one player level through the normal XP/trait-point transaction.</summary>
        public bool TryIncreaseUserLevelForTesting()
        {
            EnsureProgressionState();
            if (!CanPersistProfile() || !useNewTraitCardSystem) return false;
            int level = ProgressionLevelCurve.GetLevel(_experiencePoints);
            if (level >= ProgressionLevelCurve.MaximumLevel) return false;
            long required = ProgressionLevelCurve.TotalExperienceForLevel(level + 1) - _experiencePoints;
            return GrantRunRewards(null, null, required);
        }

        /// <summary>Max out the active board in one save. The dragon egg is a separate purchase.</summary>
        public bool TryMasterAllResearchForTesting()
        {
            EnsureProgressionState();
            if (!CanPersistProfile() || !useNewResearchSystem || researchMap == null ||
                researchMap.progression != this || researchMap.nodes == null || researchMap.nodes.Length == 0)
                return false;

            var nodes = researchMap.nodes;
            try { ResearchEffectCalculator.ValidateMap(nodes); }
            catch (InvalidOperationException) { return false; }
            var previous = new Dictionary<string, int>(_researchRanks, StringComparer.Ordinal);
            foreach (var node in nodes) _researchRanks[node.placementId] = node.definition.MaxRank;
            // Validate dependencies against the completed board, independent of its serialized order.
            bool valid = Array.TrueForAll(nodes, node => node.definition.MaxRank > 0 &&
                ResearchEffectCalculator.RequiredTargetUnlocked(nodes, node.definition, GetResearchRank));
            if (!valid || !SaveProgressionState())
            {
                _researchRanks.Clear();
                foreach (var entry in previous) _researchRanks[entry.Key] = entry.Value;
                return false;
            }

            // Views and menu hints must only see the new ranks after the save succeeds.
            foreach (var node in nodes) node.rank = node.definition.MaxRank;
            RefreshAll();
            researchMap.RefreshAfterWalletChange();
            PetStateChanged?.Invoke();
            return true;
        }

        /// <summary>Grant all paid worlds in one save while keeping the selected world and raid progress.</summary>
        public bool TryUnlockAllWorldsForTesting()
        {
            EnsureProgressionState();
            if (!CanPersistProfile() || !useNewTraitCardSystem) return false;
            var ids = WorldStages.Where(stage => !stage.initiallyUnlocked).Select(stage => stage.stableId);
            return NotifyTraitCardChange(TraitCards.GrantStagesForTesting(ids));
        }

        /// <summary>Mark every raid cleared and grant only previously unclaimed first-clear points.</summary>
        public bool TryClearAllBossesForTesting()
        {
            EnsureProgressionState();
            if (!CanPersistProfile()) return false;
            int previousStage = _highestBossStageCleared;
            bool previousRequirement = _requiresFieldBeforeBoss;
            int previousRewarded = _highestBossRewarded;
            int previousTier = unlockedBossTier;
            long previousPoints = _bossPoints;
            // Stage reset retains the reward watermark. Spending points on worlds must also stick.
            _bossPoints = AddSaturating(previousPoints, RunRequest.FinalBossStage - previousRewarded);
            _highestBossStageCleared = _highestBossRewarded = RunRequest.FinalBossStage;
            _requiresFieldBeforeBoss = false;
            unlockedBossTier = 5;
            if (!SaveProgressionState())
            {
                _highestBossStageCleared = previousStage;
                _requiresFieldBeforeBoss = previousRequirement;
                _highestBossRewarded = previousRewarded;
                unlockedBossTier = previousTier;
                _bossPoints = previousPoints;
                return false;
            }
            RefreshAll();
            BossProgressChanged?.Invoke();
            return true;
        }

        /// <summary>Remove owned and unseen relics as one saved change.</summary>
        public bool TryResetRelicsForTesting()
        {
            EnsureProgressionState();
            if (!CanPersistProfile()) return false;
            EnsureRelicEntries();
            int previousFeatherLevels = _rainbowFeatherLevelCount;
            var previousOwned = new bool[relicEntries.Count];
            for (int i = 0; i < relicEntries.Count; i++)
            {
                if (relicEntries[i] == null) continue;
                previousOwned[i] = relicEntries[i].IsObtained;
                relicEntries[i].SetObtained(false);
            }
            var previousUnseen = new HashSet<string>(_unseenRelicIds, StringComparer.Ordinal);
            _unseenRelicIds.Clear();
            _rainbowFeatherLevelCount = 0;
            if (!SaveProgressionState())
            {
                for (int i = 0; i < relicEntries.Count; i++)
                    if (relicEntries[i] != null) relicEntries[i].SetObtained(previousOwned[i]);
                foreach (string id in previousUnseen) _unseenRelicIds.Add(id);
                _rainbowFeatherLevelCount = previousFeatherLevels;
                return false;
            }
            CloseRelicDetail();
            RefreshAll();
            researchMap?.RefreshAfterWalletChange();
            RelicStateChanged?.Invoke();
            return true;
        }

        /// <summary>Add to every gemstone, trait point and boss point balance, or set every balance to zero.</summary>
        public bool TryChangeCurrenciesForTesting(long amount, bool clear)
        {
            EnsureProgressionState();
            if (!CanPersistProfile() || amount < 0) return false;
            EnsureGemstoneBalanceCapacity();
            var cards = TraitCards;
            var previousCards = cards.Capture();
            long previousGarnet = _garnetBalance;
            long previousBossPoints = _bossPoints;
            _bossPoints = clear ? 0 : AddSaturating(_bossPoints, amount);
            var previousGemstones = (long[])_gemstoneBalances.Clone();
            for (int i = 0; i < _gemstoneBalances.Length; i++)
                _gemstoneBalances[i] = clear ? 0 : AddSaturating(_gemstoneBalances[i], amount);
            _garnetBalance = _gemstoneBalances[0];
            cards.SetPointsForTesting(clear ? 0 : AddSaturating(cards.Points, amount));
            if (!SaveProgressionState())
            {
                _gemstoneBalances = previousGemstones;
                _garnetBalance = previousGarnet;
                _bossPoints = previousBossPoints;
                cards.Restore(previousCards);
                return false;
            }
            RefreshAll();
            researchMap?.RefreshAfterWalletChange();
            TraitCardStateChanged?.Invoke();
            return true;
        }

        private bool CanPersistProfile() => !_retiredProfile && loadSavedProgress && _document != null &&
            _document.progression != null && _document.progression.savedProgressPolicy != "fileOnly";
    }
}
