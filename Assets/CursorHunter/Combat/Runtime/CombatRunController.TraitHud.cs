using System;
using System.Collections.Generic;
using CursorHunter.Contracts;

namespace CursorHunter.Combat
{
    public enum TraitHudPhase
    {
        Waiting,
        Active,
        Completed,
        Inactive,
        WaitingForTarget,
        NoMoreTriggers
    }

    /// <summary>One card's combat status. A zero target means this card has no progress counter.</summary>
    public readonly struct TraitHudState
    {
        public string CardId { get; }
        public TraitHudPhase Phase { get; }
        public int CurrentCount { get; }
        public int TargetCount { get; }

        public TraitHudState(string cardId, TraitHudPhase phase, int currentCount = 0, int targetCount = 0)
        {
            CardId = cardId;
            Phase = phase;
            CurrentCount = currentCount;
            TargetCount = targetCount;
        }
    }

    // Keep acquisition order and the actual per-card result even if several cards affect the same stat.
    internal readonly struct TraitHudSource
    {
        public readonly ITraitCombatEffectSnapshot Snapshot;
        public readonly CursorRangeTraitEffect Range;
        public readonly bool Triggered;

        public TraitHudSource(ITraitCombatEffectSnapshot snapshot, CursorRangeTraitEffect range = null,
            bool triggered = true)
        {
            Snapshot = snapshot;
            Range = range;
            Triggered = triggered;
        }
    }

    public sealed partial class CombatRunController
    {
        /// <summary>Refills a reusable list from this run's combat clock and captured effects, including during pause.</summary>
        public void GetTraitHudStates(List<TraitHudState> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            results.Clear();
            if (!IsRunActive || _runRequest.IsDragonEggRun || _traitEffects == null) return;

            var sources = _traitEffects.HudSources;
            for (int i = 0; i < sources.Count; i++)
            {
                TraitHudSource source = sources[i];
                string id = source.Snapshot.CardId;
                switch (source.Snapshot)
                {
                    case PiggyBankTraitSnapshot bank:
                        results.Add(new TraitHudState(id,
                            _piggyBankPayout == null ? TraitHudPhase.Waiting : TraitHudPhase.Completed,
                            currentCount: Math.Min(_defeatedCount, bank.KillThreshold), targetCount: bank.KillThreshold));
                        break;
                    case CursorRangeTraitSnapshot:
                        results.Add(new TraitHudState(id, source.Range.GetHudPhase(_durationSeconds)));
                        break;
                    case FeverTimeTraitSnapshot fever:
                        results.Add(new TraitHudState(id, RemainingSeconds <= fever.DurationSeconds
                            ? TraitHudPhase.Active : TraitHudPhase.Waiting));
                        break;
                    case BombMarkTraitSnapshot:
                        foreach (ExplosionLane lane in _explosionLanes)
                        {
                            if (lane.Mark == null || lane.Mark.Snapshot.CardId != id) continue;
                            results.Add(new TraitHudState(id, GetBombMarkHudPhase(lane.Mark)));
                            break;
                        }
                        break;
                    case CriticalGuaranteeTraitSnapshot:
                    case PermanentCursorRangeTraitSnapshot:
                    case BossCriticalBonusTraitSnapshot:
                        results.Add(new TraitHudState(id, source.Triggered ? TraitHudPhase.Active : TraitHudPhase.Inactive));
                        break;
                }
            }
        }

        private TraitHudPhase GetBombMarkHudPhase(BombMarkState mark)
        {
            if (mark.Target != null && mark.Target.IsActive && mark.Target.RunId == _runRequest.RunId)
                return TraitHudPhase.Active;
            if (mark.NextMarkAt >= _durationSeconds)
                return TraitHudPhase.NoMoreTriggers;
            return mark.NextMarkAt <= _elapsedSeconds ? TraitHudPhase.WaitingForTarget : TraitHudPhase.Waiting;
        }
    }
}
