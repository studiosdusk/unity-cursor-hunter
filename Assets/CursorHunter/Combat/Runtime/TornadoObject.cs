using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>One pooled tornado. Its visual is separate from its trigger hit area.</summary>
    [DisallowMultipleComponent]
    public sealed class TornadoObject : MonoBehaviour
    {
        private struct HitState
        {
            public double NextAt;
            public double Remainder;
        }

        private readonly Dictionary<MonsterCombatTarget, HitState> _hits =
            new Dictionary<MonsterCombatTarget, HitState>(64);
        [SerializeField] private BoxCollider2D hitbox;
        private ParticleSystem[] _particles;
        private TornadoSkillController _owner;
        private RunId _runId;
        private Vector2 _direction;
        private float _lastUpdateAt;
        private float _expiresAt;
        private float _nextWanderAt;
        private MonsterCombatTarget _target;
        private float _coastRemaining;
        private Vector2 _wanderDirection;
        private float _wanderInterval;
        private float _hitInterval;
        private float _lastOverlapCheckAt;
        private float _shrinkOutSeconds;
        private float _areaRadiusMultiplier = 1f;
        private Vector3 _baseScale;
        private long _damage;
        private bool _isActive;

        public bool IsActive => _isActive;
        internal bool HasHitbox => hitbox != null && hitbox.enabled && hitbox.isTrigger;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _particles = GetComponentsInChildren<ParticleSystem>(true);
            if (hitbox == null) hitbox = GetComponentInChildren<BoxCollider2D>(true);
        }

        internal void Activate(
            TornadoSkillController owner, RunId runId, Vector2 position,
            float now, in TornadoRuntimeStat stats)
        {
            _owner = owner;
            _runId = runId;
            _isActive = true;
            _lastUpdateAt = now;
            _expiresAt = now + stats.DurationSeconds;
            _nextWanderAt = now + stats.DirectionChangeSeconds;
            _wanderInterval = stats.DirectionChangeSeconds;
            _hitInterval = stats.HitIntervalSeconds;
            _lastOverlapCheckAt = now;
            _shrinkOutSeconds = Mathf.Clamp(stats.ShrinkOutSeconds, 0f, stats.DurationSeconds);
            _areaRadiusMultiplier = owner.EffectiveRadiusMultiplier;
            _damage = stats.Damage;
            transform.localScale = _baseScale * _areaRadiusMultiplier;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            _direction = owner.RandomDirection();
            gameObject.SetActive(true);
            KeepInsideField();
            SetVisualPaused(false, true);
        }

        private float FieldInset
        {
            get
            {
                Vector2 scale = hitbox.transform.lossyScale;
                Vector2 half = Vector2.Scale(hitbox.size * 0.5f, scale);
                Vector2 offset = (Vector2)hitbox.transform.TransformPoint(hitbox.offset) - (Vector2)transform.position;
                return half.magnitude + offset.magnitude + _owner.Battlefield.GroundMargin;
            }
        }

        private void KeepInsideField()
        {
            if (_owner.Battlefield == null) return;
            Vector2 p = _owner.Battlefield.Clamp(transform.position, FieldInset);
            transform.position = new Vector3(p.x, p.y, transform.position.z);
        }

        internal bool CanSeek(float now) => _isActive && now < _expiresAt && _coastRemaining <= 0f;

        internal void SetTarget(MonsterCombatTarget target) => _target = target;

        private void Steer(float now, float delta, float travel, Rect bounds, float inset)
        {
            if (_coastRemaining > 0f)
            {
                _coastRemaining = Mathf.Max(0f, _coastRemaining - travel);
                return;
            }

            if (_target == null || !_target.CanBeTargetedInRun(_runId))
            {
                _target = null;
                if (now >= _nextWanderAt)
                {
                    _wanderDirection = _owner.RandomDirection();
                    _nextWanderAt = now + _wanderInterval;
                }
                if (_wanderDirection != Vector2.zero) TurnTowards(_wanderDirection, delta);
                return;
            }

            _wanderDirection = Vector2.zero;
            _nextWanderAt = now + _wanderInterval;
            Vector2 aim = _target.HitAreaCenter;
            // Edge targets may be beyond the area the tornado's center can reach.
            aim = _owner.Battlefield != null
                ? _owner.Battlefield.Clamp(aim, inset)
                : new Vector2(Mathf.Clamp(aim.x, bounds.xMin, bounds.xMax),
                    Mathf.Clamp(aim.y, bounds.yMin, bounds.yMax));
            Vector2 offset = aim - (Vector2)transform.position;
            Vector2 size = Vector2.Scale(hitbox.size, hitbox.transform.lossyScale);
            float halfWidth = Mathf.Min(size.x, size.y) * 0.5f;
            // Commit to the pass instead of turning back as soon as the enemy is behind us.
            if (offset.sqrMagnitude <= halfWidth * halfWidth * 0.25f)
            {
                _target = null;
                _coastRemaining = Mathf.Max(0f, halfWidth - travel);
                return;
            }

            TurnTowards(offset, delta);
        }

        private void TurnTowards(Vector2 offset, float delta)
        {
            float angle = Mathf.Atan2(_direction.x * offset.y - _direction.y * offset.x,
                Vector2.Dot(_direction, offset));
            float limit = _owner.TurnSpeedRadiansPerSecond * delta;
            if (Mathf.Abs(angle) <= limit)
            {
                _direction = offset.normalized;
                return;
            }
            float turn = Mathf.Sign(angle) * limit;
            float sin = Mathf.Sin(turn);
            float cos = Mathf.Cos(turn);
            _direction = new Vector2(_direction.x * cos - _direction.y * sin,
                _direction.x * sin + _direction.y * cos);
        }

        internal bool Tick(float now, Rect fieldBounds)
        {
            if (!_isActive || now >= _expiresAt || !_owner.IsCurrentRun(_runId))
            {
                return false;
            }

            float delta = Mathf.Max(0f, now - _lastUpdateAt);
            _lastUpdateAt = now;
            float moveSpeed = _owner.MoveSpeedWorldUnitsPerSecond;
            if (delta > 0f && moveSpeed > 0f)
            {
                float inset = _owner.Battlefield != null ? FieldInset : 0f;
                Steer(now, delta, moveSpeed * delta, fieldBounds, inset);
                if (_owner.Battlefield != null)
                {
                    if (!_owner.Battlefield.Fits(inset)) return false;
                    Vector2 velocity = _direction * moveSpeed;
                    Vector2 p = _owner.Battlefield.MoveReflected(transform.position, ref velocity, delta, inset);
                    _direction = velocity.normalized;
                    transform.position = new Vector3(p.x, p.y, transform.position.z);
                }
                else
                {
                    Vector2 next = (Vector2)transform.position + _direction * (moveSpeed * delta);
                    if (next.x < fieldBounds.xMin || next.x > fieldBounds.xMax)
                    {
                        _direction.x = -_direction.x;
                    }
                    if (next.y < fieldBounds.yMin || next.y > fieldBounds.yMax)
                    {
                        _direction.y = -_direction.y;
                    }
                    next = (Vector2)transform.position + _direction * (moveSpeed * delta);
                    next.x = Mathf.Clamp(next.x, fieldBounds.xMin, fieldBounds.xMax);
                    next.y = Mathf.Clamp(next.y, fieldBounds.yMin, fieldBounds.yMax);
                    transform.position = new Vector3(next.x, next.y, transform.position.z);
                }
            }

            transform.localScale = _shrinkOutSeconds > 0f
                ? _baseScale * _areaRadiusMultiplier *
                    Mathf.Clamp01((_expiresAt - now) / _shrinkOutSeconds)
                : _baseScale * _areaRadiusMultiplier;

            return true;
        }

        internal void TryHit(float now)
        {
            if (!_isActive || _owner == null) return;
            _owner.HitAt(_runId, hitbox, this, now);
            _lastOverlapCheckAt = now;
        }

        internal long TakeHitDamage(MonsterCombatTarget target, float now)
        {
            // Each contact starts immediately. Keep the cadence through ordinary frame
            // jitter, but never repay missed hits after a hitch or a long absence.
            bool known = _hits.TryGetValue(target, out HitState hit);
            if (known && now + 0.00001 < hit.NextAt) return 0L;
            // A deadline already due at the previous check was missed out of range.
            // Restart from re-entry so the next hit cannot follow a frame later.
            if (!known || hit.NextAt <= _lastOverlapCheckAt || now - hit.NextAt >= _hitInterval)
                hit.NextAt = now;
            hit.NextAt += _hitInterval;

            // Carry fractional damage per enemy so 25 damage/s at 10 Hz alternates 3, 2.
            double amount = _damage * (double)_hitInterval + hit.Remainder;
            long damage = amount >= long.MaxValue ? long.MaxValue : (long)System.Math.Floor(amount + 0.5);
            hit.Remainder = amount >= long.MaxValue ? 0d : amount - damage;
            _hits[target] = hit;
            return damage;
        }

        internal void SetVisualPaused(bool paused, bool restart = false)
        {
            if (_particles == null) return;
            for (int i = 0; i < _particles.Length; i++)
            {
                ParticleSystem particle = _particles[i];
                if (particle == null) continue;
                if (restart)
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (paused) particle.Pause(false);
                else particle.Play(false);
            }
        }

        internal void RefreshBalance(float now, TornadoRuntimeStat previous,
            TornadoRuntimeStat next)
        {
            if (!_isActive) return;
            _expiresAt = SkillBalanceMath.Retime(_expiresAt, now,
                previous.DurationSeconds, next.DurationSeconds);
            _nextWanderAt = SkillBalanceMath.Retime(_nextWanderAt, now,
                _wanderInterval, next.DirectionChangeSeconds);
            if (_hitInterval != next.HitIntervalSeconds || _damage != next.Damage)
            {
                // Only an explicit live balance edit needs a copy of the keys.
                foreach (MonsterCombatTarget target in new List<MonsterCombatTarget>(_hits.Keys))
                {
                    HitState hit = _hits[target];
                    hit.NextAt = SkillBalanceMath.Retime((float)hit.NextAt, now,
                        _hitInterval, next.HitIntervalSeconds);
                    hit.Remainder = 0d;
                    _hits[target] = hit;
                }
            }
            _wanderInterval = next.DirectionChangeSeconds;
            _hitInterval = next.HitIntervalSeconds;
            _shrinkOutSeconds = Mathf.Clamp(next.ShrinkOutSeconds, 0f,
                next.DurationSeconds);
            _damage = next.Damage;
            _areaRadiusMultiplier = _owner.EffectiveRadiusMultiplier;
            transform.localScale = _shrinkOutSeconds > 0f
                ? _baseScale * _areaRadiusMultiplier *
                    Mathf.Clamp01((_expiresAt - now) / _shrinkOutSeconds)
                : _baseScale * _areaRadiusMultiplier;
            KeepInsideField();
        }

        internal void ReturnToPool()
        {
            _isActive = false;
            _hits.Clear();
            _target = null;
            _coastRemaining = 0f;
            _wanderDirection = Vector2.zero;
            _runId = default;
            _owner = null;
            _damage = 0L;
            _areaRadiusMultiplier = 1f;
            transform.localScale = _baseScale;
            if (_particles != null)
            {
                for (int i = 0; i < _particles.Length; i++)
                    if (_particles[i] != null)
                        _particles[i].Stop(false,
                            ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            gameObject.SetActive(false);
        }
    }
}
