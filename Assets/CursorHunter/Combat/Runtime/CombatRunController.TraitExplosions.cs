using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// Pooled trait explosions set off by a kill, either by chance or by a marked monster. They are
    /// resolved on the combat clock, and their own kills never roll another chance explosion.
    /// </summary>
    public sealed partial class CombatRunController
    {
        private struct PendingExplosion
        {
            public Vector3 Position;
            public float DueAt;
            /// <summary>The broken bomb burning its fuse here, removed when it explodes.</summary>
            public MonsterCombatTarget Bomb;
        }

        private sealed class ExplosionLane
        {
            public int EffectIndex;
            public KillExplosionTraitSnapshot Snapshot;
            public GameObject Prefab;
            /// <summary>Set for bomb mark cards; null for cards that explode by chance.</summary>
            public BombMarkState Mark;
            /// <summary>Monster id of the bombs this lane explodes; null for every other card.</summary>
            public string BombMonsterId;
            public readonly Stack<KillExplosionEffect> Free = new Stack<KillExplosionEffect>();
            public readonly List<KillExplosionEffect> Active = new List<KillExplosionEffect>();
            public readonly Queue<PendingExplosion> Pending = new Queue<PendingExplosion>();
        }

        private readonly List<ExplosionLane> _explosionLanes = new List<ExplosionLane>();
        private readonly Dictionary<GameObject, Stack<KillExplosionEffect>> _idleExplosionEffects =
            new Dictionary<GameObject, Stack<KillExplosionEffect>>();
        private readonly List<Collider2D> _explosionOverlaps = new List<Collider2D>(128);
        private readonly List<MonsterCombatTarget> _explosionTargets = new List<MonsterCombatTarget>(128);
        private readonly HashSet<MonsterCombatTarget> _uniqueExplosionTargets =
            new HashSet<MonsterCombatTarget>();
        private SeededRandom _explosionVisualRandom;
        private int _explosionGeneration;
        private bool _explosionsPaused;

        /// <summary>Captured cards that need an explosion prefab bound before the run starts.</summary>
        public IReadOnlyList<string> TraitExplosionCardIds
        {
            get
            {
                var result = new List<string>();
                if (_traitEffects == null) return result;
                for (int i = 0; i < _traitEffects.KillExplosionCount; i++)
                    result.Add(_traitEffects.KillExplosionAt(i).CardId);
                foreach (BombMarkTraitSnapshot bomb in _traitEffects.BombMarks) result.Add(bomb.CardId);
                foreach (BombFieldTraitEffect field in _traitEffects.BombFields) result.Add(field.Snapshot.CardId);
                return result;
            }
        }

        public int ActiveTraitExplosionCount
        {
            get
            {
                int count = 0;
                foreach (ExplosionLane lane in _explosionLanes) count += lane.Active.Count;
                return count;
            }
        }

        public int PooledTraitExplosionCount
        {
            get
            {
                int count = 0;
                foreach (ExplosionLane lane in _explosionLanes) count += lane.Active.Count + lane.Free.Count;
                return count;
            }
        }

        /// <summary>
        /// Binds the pooled prefab of one captured explosion card before the run starts.
        /// Bomb mark cards also need the sprite shown above the marked monster.
        /// </summary>
        public bool ConfigureTraitExplosionVisual(string cardId, GameObject prefab, Sprite markSprite = null)
        {
            if (!_isPrepared || _isRunning || _traitEffects == null || prefab == null) return false;
            KillExplosionEffect template = prefab.GetComponent<KillExplosionEffect>();
            if (template == null || template.VariantCount == 0 || prefab.GetComponent<BoxCollider2D>() == null)
                return false;
            foreach (ExplosionLane existing in _explosionLanes)
                if (existing.Snapshot.CardId == cardId) return false;

            for (int index = 0; index < _traitEffects.KillExplosionCount; index++)
            {
                KillExplosionTraitSnapshot snapshot = _traitEffects.KillExplosionAt(index);
                if (snapshot.CardId != cardId) continue;
                AddExplosionLane(index, snapshot, prefab, template);
                return true;
            }
            foreach (BombMarkTraitSnapshot bomb in _traitEffects.BombMarks)
            {
                if (bomb.CardId != cardId || markSprite == null) continue;
                AddExplosionLane(-1, bomb.Explosion, prefab, template).Mark = CreateBombMark(bomb, markSprite);
                return true;
            }
            foreach (BombFieldTraitEffect field in _traitEffects.BombFields)
            {
                if (field.Snapshot.CardId != cardId) continue;
                AddExplosionLane(-1, field.Snapshot.Explosion, prefab, template).BombMonsterId =
                    field.Snapshot.Bomb.MonsterId;
                return true;
            }
            return false;
        }

        private ExplosionLane AddExplosionLane(int effectIndex, KillExplosionTraitSnapshot snapshot,
            GameObject prefab, KillExplosionEffect template)
        {
            var lane = new ExplosionLane { EffectIndex = effectIndex, Snapshot = snapshot, Prefab = prefab };
            if (!_idleExplosionEffects.TryGetValue(prefab, out Stack<KillExplosionEffect> idle))
                _idleExplosionEffects.Add(prefab, idle = new Stack<KillExplosionEffect>());
            while (lane.Free.Count < snapshot.PoolSize)
            {
                KillExplosionEffect effect = null;
                while (effect == null && idle.Count > 0) effect = idle.Pop();
                if (effect == null) effect = Instantiate(template, transform);
                effect.ReturnToPool();
                lane.Free.Push(effect);
            }
            _explosionLanes.Add(lane);
            if (_explosionVisualRandom == null)
                _explosionVisualRandom = new SeededRandom(_runRequest.Seed ^ 0x4558504C4F4445UL);
            return lane;
        }

        private Vector3 ResolveTraitExplosionPosition(ICombatTarget target)
        {
            if (_explosionLanes.Count == 0) return default;
            // Sampled before damage: death can hide the body collider.
            if (target is IHitEffectAnchor anchor && anchor.TryGetHitEffectBounds(out Bounds bounds))
                return bounds.center;
            return target is Component component ? component.transform.position : default;
        }

        private void QueueTraitExplosions(Vector3 position)
        {
            for (int i = 0; i < _explosionLanes.Count; i++)
            {
                ExplosionLane lane = _explosionLanes[i];
                if (lane.Mark != null || lane.BombMonsterId != null ||
                    !_traitEffects.TryRollKillExplosion(lane.EffectIndex)) continue;
                EnqueueExplosion(lane, position);
            }
        }

        private void EnqueueExplosion(ExplosionLane lane, Vector3 position) =>
            lane.Pending.Enqueue(new PendingExplosion
            {
                Position = position,
                DueAt = _elapsedSeconds + lane.Snapshot.DelaySeconds
            });

        private void TickTraitExplosions()
        {
            int generation = _explosionGeneration;
            for (int i = 0; i < _explosionLanes.Count; i++)
            {
                ExplosionLane lane = _explosionLanes[i];
                for (int a = lane.Active.Count - 1; a >= 0; a--)
                {
                    KillExplosionEffect finished = lane.Active[a];
                    if (_elapsedSeconds < finished.ReturnAt) continue;
                    lane.Active.RemoveAt(a);
                    finished.ReturnToPool();
                    lane.Free.Push(finished);
                }

                while (lane.Pending.Count > 0 && lane.Free.Count > 0 &&
                       lane.Pending.Peek().DueAt <= _elapsedSeconds)
                {
                    PendingExplosion due = lane.Pending.Dequeue();
                    if (due.Bomb != null) RemoveTraitBomb(due.Bomb);
                    Detonate(lane, due.Position);
                    // A hit can synchronously finish the run and release every lane.
                    if (generation != _explosionGeneration || !IsRunning) return;
                }
            }
        }

        private void Detonate(ExplosionLane lane, Vector3 position)
        {
            KillExplosionTraitSnapshot snapshot = lane.Snapshot;
            KillExplosionEffect effect = lane.Free.Pop();
            lane.Active.Add(effect);
            int variant = (int)(_explosionVisualRandom.NextUInt64() % (ulong)effect.VariantCount);
            float scale = SpatialSkillScale;
            effect.Activate(position, new Vector2(snapshot.AreaWidth, snapshot.AreaHeight) * scale,
                snapshot.EffectScale * scale, snapshot.SortingOrder, variant,
                _elapsedSeconds + snapshot.EffectDurationSeconds);

            ContactFilter2D filter = new ContactFilter2D { useLayerMask = true, useTriggers = true };
            filter.SetLayerMask(enemyLayers);
            effect.CollectOverlaps(filter, _explosionOverlaps);

            _explosionTargets.Clear();
            _uniqueExplosionTargets.Clear();
            for (int i = 0; i < _explosionOverlaps.Count; i++)
            {
                Collider2D hit = _explosionOverlaps[i];
                MonsterCombatTarget target = hit == null ? null : hit.GetComponentInParent<MonsterCombatTarget>();
                // Bombs never set each other off.
                if (target != null && target.RunId == _runRequest.RunId && target.IsActive &&
                    target.IsRegistered && (lane.BombMonsterId == null || !target.IsTraitBomb) &&
                    _uniqueExplosionTargets.Add(target))
                    _explosionTargets.Add(target);
            }

            double raw = playerCombatStatsRuntime.AttackPower * (double)snapshot.AttackDamageMultiplier;
            long damage = raw >= long.MaxValue
                ? long.MaxValue
                : Math.Max(1L, (long)Math.Round(raw, MidpointRounding.AwayFromZero));
            int generation = _explosionGeneration;
            for (int i = 0; i < _explosionTargets.Count; i++)
            {
                if (generation != _explosionGeneration || !IsRunning) return;
                MonsterCombatTarget target = _explosionTargets[i];
                if (target == null || !target.IsActive || !target.IsRegistered) continue;
                ApplyBundle(target, damage, CombatDamageSource.Skill, false, false);
            }
        }

        private void SyncTraitExplosionPause()
        {
            if (_explosionsPaused == IsPaused) return;
            _explosionsPaused = IsPaused;
            foreach (ExplosionLane lane in _explosionLanes)
                foreach (KillExplosionEffect effect in lane.Active)
                    effect.SetVisualPaused(_explosionsPaused);
        }

        private void ClearTraitExplosions()
        {
            _explosionGeneration++;
            foreach (ExplosionLane lane in _explosionLanes)
            {
                Stack<KillExplosionEffect> idle = _idleExplosionEffects[lane.Prefab];
                foreach (KillExplosionEffect effect in lane.Active) Release(effect, idle);
                while (lane.Free.Count > 0) Release(lane.Free.Pop(), idle);
                lane.Active.Clear();
                lane.Pending.Clear();
                if (lane.Mark != null) DestroyBombMark(lane.Mark);
            }
            _explosionLanes.Clear();
            _explosionVisualRandom = null;
            _bombMarkRandom = null;
            _explosionsPaused = false;
        }

        private static void Release(KillExplosionEffect effect, Stack<KillExplosionEffect> idle)
        {
            if (effect == null) return;
            effect.ReturnToPool();
            idle.Push(effect);
        }
    }
}
