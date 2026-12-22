using System.Collections.Generic;
using CursorHunter.Audio;
using UnityEngine;

namespace CursorHunter.Combat
{
    public sealed partial class PetSkillController
    {
        // Only the primary owns a reserved hit. Other slots are filled at impact.
        private readonly List<(MonsterCombatTarget Target, float DistanceSquared)> _secondaryTargets =
            new List<(MonsterCombatTarget, float)>(6);

        private bool TryStartAttack(float now)
        {
            Physics2D.SyncTransforms();
            Vector2 position = petRoot.position;
            Vector2 point = _target.GetClosestHitPoint(position);
            if ((point - position).sqrMagnitude > AttackRange * AttackRange) return false;

            Face(point);
            _lockedTarget = _target;
            State = PetActionState.Windup;
            _impactAt = now + impactDelaySeconds;
            _nextAttackAt = now + _runtime.AttackIntervalSeconds;
            float window = Mathf.Min(attackAnimationSeconds, _runtime.AttackIntervalSeconds * .9f);
            _attackEndsAt = now + Mathf.Max(window, impactDelaySeconds);
            _attackTrack = PlayAnimation("Attack", false);
            if (_attackTrack != null && window > 0f)
                _attackTrack.TimeScale = Mathf.Max(1f, _attackTrack.Animation.Duration / window);
            return true;
        }

        private void AdvanceAttack(float now)
        {
            if (State == PetActionState.Windup)
            {
                if (!IsValidTarget(_lockedTarget) && _runtime.SimultaneousHits == 1)
                {
                    FinishAttack();
                    return;
                }
                if (now < _impactAt) return;

                // Apply damage once, even when a hit ends the run synchronously.
                State = PetActionState.Recovery;
                ResolveImpact(_lockedTarget, now);
                if (!_configured || !_combat.IsRunning) return;
            }

            bool lostTarget = !IsValidTarget(_lockedTarget);
            if (!lostTarget && (now < _attackEndsAt ||
                _attackTrack != null && !_attackTrack.IsComplete)) return;
            FinishAttack();
            if (_teleports && lostTarget) TrackBlinkTarget(now);
        }

        private void FinishAttack()
        {
            State = PetActionState.Idle;
            _lockedTarget = null;
            _attackTrack = null;
            PlayAnimation("Idle", true);
            // Keep _nextAttackAt even when a windup loses its target.
            if (!IsValidTarget(_target))
            {
                _target = null;
                _nextScanAt = 0f;
            }
        }

        private void ResolveImpact(MonsterCombatTarget primary, float now)
        {
            Physics2D.SyncTransforms();
            Vector2 position = petRoot.position;
            float range = AttackRange;
            float primaryRange = range * _hitRangeMultiplier;
            bool hitPrimary = IsValidTarget(primary) &&
                (primary.GetClosestHitPoint(position) - position).sqrMagnitude <= primaryRange * primaryRange;

            // A miss spends the reserved slot. It cannot enlarge the splash radius
            // or give the original strike to an unrelated enemy.
            SelectSecondaryTargets(primary, position, range, _runtime.SimultaneousHits - 1);
            if (hitPrimary) HitTarget(primary, position, now);
            for (int i = 0; i < _secondaryTargets.Count && _configured && _combat.IsRunning; i++)
            {
                MonsterCombatTarget target = _secondaryTargets[i].Target;
                if (IsValidTarget(target)) HitTarget(target, position, now);
            }
        }

        private void SelectSecondaryTargets(MonsterCombatTarget primary, Vector2 position, float range, int count)
        {
            _secondaryTargets.Clear();
            if (count <= 0) return;
            MonsterCombatTarget.CollectActiveForRun(_runId, _eligibleTargets, petTargetsOnly: true);
            foreach (MonsterCombatTarget candidate in _eligibleTargets)
            {
                if (candidate == primary || !IsValidTarget(candidate)) continue;
                float distance = (candidate.GetClosestHitPoint(position) - position).sqrMagnitude;
                if (distance > range * range) continue;

                // The run registry contains each active target once. Keep the nearest
                // few in one pass and preserve the previous last-in tie break.
                int index = _secondaryTargets.Count;
                while (index > 0 && _secondaryTargets[index - 1].DistanceSquared >= distance) index--;
                if (index >= count) continue;
                if (_secondaryTargets.Count == count) _secondaryTargets.RemoveAt(count - 1);
                _secondaryTargets.Insert(index, (candidate, distance));
            }
        }

        private void HitTarget(MonsterCombatTarget target, Vector2 position, float now)
        {
            Vector3 effectPosition = target.TryGetHitEffectBounds(out Bounds bounds)
                ? bounds.center : (Vector3)target.GetClosestHitPoint(position);
            if (_combat.TryApplyPetDamageWithHitSound(_runId, target, _runtime.Damage, SoundCue.Pet) && _configured)
                PlayImpactEffect(effectPosition, now);
        }
    }
}
