using System;
using System.Linq;
using System.Collections.Generic;
using CursorHunter.Contracts;
using CursorHunter.Data;
using UnityEngine;

namespace CursorHunter.Progression
{
    public sealed partial class TraitScreenController
    {
        [Header("New trait cards")]
        [SerializeField] private bool useNewTraitCardSystem;
        private TraitCardProgressData _newTraitCardData = new TraitCardProgressData();
        private TraitCardProgress _newTraitCards;
        private TraitCardDefinition[] _newTraitDefinitions;
        private bool _guaranteeDiamondOnNextReroll;
        private PiggyBankProgressSnapshot _piggyBankProgress = new PiggyBankProgressSnapshot(0, null);
        public PiggyBankProgressSnapshot PiggyBankProgress
        {
            get { EnsureProgressionState(); return _piggyBankProgress; }
        }

        private static PiggyBankProgressSnapshot ReadPiggyBank(TraitProgressionStore.PiggyBankSaveData data)
        {
            if (data == null) return new PiggyBankProgressSnapshot(0, null);
            var rewards = new List<ResourceRewardSnapshot>();
            foreach (var item in data.savings) rewards.Add(new ResourceRewardSnapshot(item.currencyId, item.amount));
            return new PiggyBankProgressSnapshot(data.kills, rewards);
        }

        private TraitProgressionStore.PiggyBankSaveData CapturePiggyBank()
        {
            var data = new TraitProgressionStore.PiggyBankSaveData { kills = _piggyBankProgress.Kills };
            foreach (var reward in _piggyBankProgress.Savings)
                data.savings.Add(new TraitProgressionStore.PiggyBankSavedReward { currencyId = reward.CurrencyId, amount = reward.Amount });
            return data;
        }
        public event Action TraitCardStateChanged;
        public event Action TraitCardProgressReset;
        public bool UsesNewTraitCardSystem => useNewTraitCardSystem;

        public TraitCardProgress TraitCards
        {
            get
            {
                EnsureProgressionState();
                if (_newTraitCards == null)
                {
                    if (!TraitCardDefinitionResources.TryLoad(out _newTraitDefinitions, out string error))
                        throw new InvalidOperationException(error);
                    _newTraitCards = new TraitCardProgress(_newTraitDefinitions.Select(card => card.stableId),
                        _newTraitCardData, count => UnityEngine.Random.Range(0, count), SaveProgressionState,
                        id => Array.Find(_newTraitDefinitions, card => card.stableId == id).DrawWeight);
                }
                return _newTraitCards;
            }
        }

        public TraitCardDefinition GetTraitCard(string id)
        {
            _ = TraitCards;
            return Array.Find(_newTraitDefinitions, card => card.stableId == id);
        }

        public bool PrepareTraitCards() => NotifyTraitCardChange(TraitCards.Prepare());
        public bool RevealTraitCards() => NotifyTraitCardChange(TraitCards.Reveal());
        public bool RerollTraitCards()
        {
            var cards = TraitCards;
            if (!_guaranteeDiamondOnNextReroll) return NotifyTraitCardChange(cards.Reroll());
            var eligible = _newTraitDefinitions.Where(card => card.rank == TraitCardRank.Diamond &&
                !cards.OwnedIds.Contains(card.stableId)).Select(card => card.stableId).ToArray();
            if (eligible.Length == 0)
            {
                // A diamond may have been acquired after the cheat was scheduled.
                _guaranteeDiamondOnNextReroll = false;
                return NotifyTraitCardChange(cards.Reroll());
            }
            bool saved = cards.RerollWithGuaranteedCandidateForTesting(eligible);
            if (saved) _guaranteeDiamondOnNextReroll = false;
            return NotifyTraitCardChange(saved);
        }
        public bool SelectTraitCard(string id) => NotifyTraitCardChange(TraitCards.Select(id));

        public bool HasUnownedDiamondTraitCardForTesting()
        {
            var cards = TraitCards;
            return _newTraitDefinitions.Any(card => card.rank == TraitCardRank.Diamond &&
                !cards.OwnedIds.Contains(card.stableId));
        }

        /// <summary>Guarantees one unowned diamond on the next successful reroll in this session.</summary>
        public bool TryGuaranteeDiamondTraitCardOnNextRerollForTesting()
        {
            EnsureProgressionState();
            if (!CanPersistTestingChanges() || !useNewTraitCardSystem || !HasUnownedDiamondTraitCardForTesting()) return false;
            _guaranteeDiamondOnNextReroll = true;
            return true;
        }

        public bool TryGrantGoldTraitCardsForTesting()
        {
            EnsureProgressionState();
            if (!CanPersistTestingChanges() || !useNewTraitCardSystem) return false;
            var cards = TraitCards;
            if (!cards.GrantCardsForTesting(_newTraitDefinitions
                    .Where(card => card.rank == TraitCardRank.Gold).Select(card => card.stableId))) return false;
            TraitCardProgressReset?.Invoke();
            TraitCardStateChanged?.Invoke();
            return true;
        }

        /// <summary>Saves fresh cards, zero trait points, and level-one XP as one profile update.</summary>
        public bool TryResetTraitCardProgress()
        {
            var cards = TraitCards;
            long previousExperience = _experiencePoints;
            _experiencePoints = 0;
            bool saved = false;
            try { saved = cards.Reset(); }
            finally
            {
                if (!saved) _experiencePoints = previousExperience;
            }
            if (!saved) return false;

            RefreshAll();
            TraitCardProgressReset?.Invoke();
            TraitCardStateChanged?.Invoke();
            ExperienceChanged?.Invoke();
            return true;
        }

        private bool NotifyTraitCardChange(bool success)
        {
            if (success) TraitCardStateChanged?.Invoke();
            return success;
        }

        /// <summary>Normal runs use the same persisted receipt mechanism as boss rewards.</summary>
        public bool GrantSettledRun(RunResult result, List<string> discoveries = null)
        {
            EnsureProgressionState();
            if (!result.RunId.IsValid || result.SettlementPolicy != RunSettlementPolicy.Eligible) return false;
            if (_settledBossRunIds.Contains(result.RunId.Value)) return true;
            if (result.BossDefeated) return TrySettleBossClear(result, discoveries);
            if (result.PiggyBankProgress != null && !result.PiggyBankProgress.IsValid) return false;
            var previousPiggy = _piggyBankProgress;
            if (result.PiggyBankProgress != null) _piggyBankProgress = result.PiggyBankProgress;
            _settledBossRunIds.Add(result.RunId.Value);
            if (GrantRunRewards(result.Rewards, result.RelicAwards, result.ExperienceEarned,
                    result.Mode == RunMode.Boss, discoveries)) return true;
            _settledBossRunIds.Remove(result.RunId.Value);
            _piggyBankProgress = previousPiggy;
            return false;
        }
    }
}
