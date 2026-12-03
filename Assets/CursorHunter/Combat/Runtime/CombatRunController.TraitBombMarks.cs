using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// "Bomb mark" trait cards: one normal monster at a time carries a mark, and defeating it by any
    /// means sets off that card's pooled explosion. The next mark appears one interval later.
    /// </summary>
    public sealed partial class CombatRunController
    {
        private sealed class BombMarkState
        {
            public BombMarkTraitSnapshot Snapshot;
            public TraitBombMarkView View;
            public MonsterCombatTarget Target;
            public float NextMarkAt;
        }

        private readonly List<MonsterCombatTarget> _bombMarkCandidates = new List<MonsterCombatTarget>(128);
        private SeededRandom _bombMarkRandom;

        /// <summary>The first monster currently carrying a bomb mark, or null.</summary>
        public MonsterCombatTarget MarkedMonster
        {
            get
            {
                foreach (ExplosionLane lane in _explosionLanes)
                    if (lane.Mark != null && lane.Mark.Target != null) return lane.Mark.Target;
                return null;
            }
        }

        private BombMarkState CreateBombMark(BombMarkTraitSnapshot snapshot, Sprite sprite)
        {
            var view = new GameObject("TraitBombMark").AddComponent<TraitBombMarkView>();
            view.transform.SetParent(transform, false);
            view.Setup(this, sprite, snapshot);
            if (_bombMarkRandom == null)
                _bombMarkRandom = new SeededRandom(_runRequest.Seed ^ 0x424F4D424D41524BUL);
            return new BombMarkState { Snapshot = snapshot, View = view, NextMarkAt = snapshot.IntervalSeconds };
        }

        private void TickBombMarks()
        {
            if (!IsRunning || _runRequest.Mode != RunMode.NormalField) return;
            foreach (ExplosionLane lane in _explosionLanes)
            {
                BombMarkState mark = lane.Mark;
                if (mark == null) continue;
                if (!ReferenceEquals(mark.Target, null))
                {
                    // Removed without being defeated: drop the mark and wait one full interval.
                    if (mark.Target == null || !mark.Target.IsActive || mark.Target.RunId != _runRequest.RunId)
                        ReleaseBombMark(mark);
                    continue;
                }
                if (_elapsedSeconds < mark.NextMarkAt) continue;

                MonsterCombatTarget.CollectActiveForRun(_runRequest.RunId, _bombMarkCandidates);
                for (int i = _bombMarkCandidates.Count - 1; i >= 0; i--)
                    if (_bombMarkCandidates[i].IsTraitObject) _bombMarkCandidates.RemoveAt(i);
                // With nothing to mark, try again on the next tick.
                if (_bombMarkCandidates.Count == 0) continue;
                int pick = (int)(_bombMarkRandom.NextUInt64() % (ulong)_bombMarkCandidates.Count);
                mark.Target = _bombMarkCandidates[pick];
                mark.View.Show(mark.Target);
            }
        }

        private void TriggerBombMarks(MonsterCombatTarget defeated, Vector3 position)
        {
            foreach (ExplosionLane lane in _explosionLanes)
            {
                if (lane.Mark == null || lane.Mark.Target != defeated) continue;
                ReleaseBombMark(lane.Mark);
                EnqueueExplosion(lane, position);
            }
        }

        private void ReleaseBombMark(BombMarkState mark)
        {
            mark.Target = null;
            mark.NextMarkAt = _elapsedSeconds + mark.Snapshot.IntervalSeconds;
            if (mark.View != null) mark.View.Hide();
        }

        private static void DestroyBombMark(BombMarkState mark)
        {
            mark.Target = null;
            if (mark.View == null) return;
            mark.View.Hide();
            if (Application.isPlaying) Destroy(mark.View.gameObject);
            else DestroyImmediate(mark.View.gameObject);
        }
    }
}
