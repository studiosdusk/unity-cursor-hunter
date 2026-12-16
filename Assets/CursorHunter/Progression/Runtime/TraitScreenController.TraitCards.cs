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
        private PiggyBankProgressSnapshot _piggyBankProgress = new PiggyBankProgressSnapshot(0);
        public PiggyBankProgressSnapshot PiggyBankProgress
        {
            get { EnsureProgressionState(); return _piggyBankProgress; }
        }

        private static PiggyBankProgressSnapshot ReadPiggyBank(TraitProgressionStore.PiggyBankSaveData data)
        {
            return new PiggyBankProgressSnapshot(data?.paidCount ?? 0);
        }

        private TraitProgressionStore.PiggyBankSaveData CapturePiggyBank() =>
            new TraitProgressionStore.PiggyBankSaveData { paidCount = _piggyBankProgress.PaidCount };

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
        public bool RerollTraitCard(int index)
        {
            var cards = TraitCards;
            if (!cards.CanReroll(index)) return false;
            if (!_guaranteeDiamondOnNextReroll) return NotifyTraitCardChange(cards.Reroll(index));

            var eligible = _newTraitDefinitions.Where(card => card.rank == TraitCardRank.Diamond &&
                !cards.OwnedIds.Contains(card.stableId) && !cards.CandidateIds.Contains(card.stableId)).ToArray();
            // Keep the reservation when all remaining diamonds are already visible.
            if (eligible.Length == 0)
            {
                if (!HasUnownedDiamondTraitCardForTesting()) _guaranteeDiamondOnNextReroll = false;
                return NotifyTraitCardChange(cards.Reroll(index));
            }
            string guaranteed = eligible[UnityEngine.Random.Range(0, eligible.Length)].stableId;
            bool saved = cards.Reroll(index, guaranteed);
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
            if (!CanPersistProfile() || !useNewTraitCardSystem || !HasUnownedDiamondTraitCardForTesting()) return false;
            _guaranteeDiamondOnNextReroll = true;
            return true;
        }

        public bool TryGrantGoldTraitCardsForTesting()
        {
            EnsureProgressionState();
            if (!CanPersistProfile() || !useNewTraitCardSystem) return false;
            var cards = TraitCards;
            if (!cards.GrantCardsForTesting(_newTraitDefinitions
                    .Where(card => card.rank == TraitCardRank.Gold).Select(card => card.stableId))) return false;
            TraitCardProgressReset?.Invoke();
            TraitCardStateChanged?.Invoke();
            return true;
        }

        /// <summary>Saves fresh cards, zero trait points, and level-one XP as one profile update.</summary>
        public bool TryResetTraitCardProgress(bool resetStages = false)
        {
            var cards = TraitCards;
            long previousExperience = _experiencePoints;
            _experiencePoints = 0;
            bool saved = false;
            try { saved = cards.Reset(resetStages); }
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
            if (result.IsDragonEggRun)
            {
                if (!result.DragonEggHatched) return true;
                _settledBossRunIds.Add(result.RunId.Value);
                if (TryHatchDragonEgg()) return true;
                _settledBossRunIds.Remove(result.RunId.Value);
                return false;
            }
            if (result.BossDefeated) return TrySettleBossClear(result, discoveries);
            if (result.PiggyBankProgress != null && (!result.PiggyBankProgress.IsValid ||
                result.PiggyBankProgress.PaidCount < _piggyBankProgress.PaidCount)) return false;
            var previousPiggy = _piggyBankProgress;
            if (result.PiggyBankProgress != null) _piggyBankProgress = result.PiggyBankProgress;
            int previousCount = _completedIntroFields;
            if (result.Mode == RunMode.NormalField && result.EndReason == RunEndReason.TimeExpired && previousCount < 3)
                _completedIntroFields++;
            _settledBossRunIds.Add(result.RunId.Value);
            if (GrantRunRewards(result.Rewards, result.RelicAwards, result.ExperienceEarned,
                    result.Mode == RunMode.Boss, discoveries)) return true;
            _settledBossRunIds.Remove(result.RunId.Value);
            _completedIntroFields = previousCount;
            _piggyBankProgress = previousPiggy;
            return false;
        }
    }
}
