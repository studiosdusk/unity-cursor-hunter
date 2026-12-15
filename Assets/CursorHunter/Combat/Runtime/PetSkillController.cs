using System.Collections.Generic;
using CursorHunter.Audio;
using CursorHunter.Contracts;
using Spine;
using Spine.Unity;
using UnityEngine;
using UnityEngine.Rendering;

namespace CursorHunter.Combat
{
    /// <summary>
    /// Melee companion movement and attacks, also used by the original combat sandbox.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    public sealed class PetSkillController : MonoBehaviour, IRunSkillController, ISkillBalanceController
    {
        public const string SkillId = SkillStatUpgrade.LegacyPetId;
        private const int GroundRingSortingOrder = -1;
        private const float ScanIntervalSeconds = 0.1f;

        string IRunSkillController.Id => SkillId;
        bool IRunSkillController.IsAcquiredForRun(bool savedAcquired) =>
            IsAcquiredForRun(savedAcquired);
        bool IRunSkillController.ConfigureForRun(CombatRunController combat,
            RunId runId, ulong seed, SkillCombatSnapshot skill) =>
            ConfigureForRun(combat, runId, seed, skill);
        void IRunSkillController.StopSkill() => StopSkill();

        [Header("Editor Play Mode test")]
        [SerializeField, InspectorName("Skill Acquired"),
         Tooltip("Treat BabyDragon as acquired in Editor Play Mode without changing saved progress.")]
        private bool editorSkillAcquired;

        [Header("Scene references")]
        [SerializeField] private Transform petRoot;
        [SerializeField] private Transform groundRing;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private GameObject attackEffectPrefab;

        [Header("Spawn area (viewport)")]
        [SerializeField] private Vector2 spawnViewportMin = new Vector2(0.08f, 0.15f);
        [SerializeField] private Vector2 spawnViewportMax = new Vector2(0.92f, 0.8f);

        [Header("Base balance")]
        [SerializeField] private PetBaseStat baseStat = new PetBaseStat
        {
            SimultaneousHits = 1,
            DamageMultiplier = 3f,
            AttackIntervalSeconds = 1.2f,
            MoveSpeedWorldUnitsPerSecond = 4f,
            DetectionRadiusWorldUnits = 8f,
            AttackRangeWorldUnits = 1.5f
        };

        [Header("Attack presentation")]
        [SerializeField, Min(0f)] private float impactDelaySeconds = 0.167f;
        [SerializeField, Min(0.1f)] private float attackAnimationSeconds = 0.5f;
        [SerializeField, Min(0.01f)] private float effectEmissionSeconds = 0.3f;
        [SerializeField, Min(0.1f)] private float effectMaximumSeconds = 4f;
        [SerializeField, Min(1)] private int maximumPooledEffects = 8;

        private readonly List<MonsterCombatTarget> _eligibleTargets =
            new List<MonsterCombatTarget>(80);
        private readonly List<MonsterCombatTarget> _attackTargets =
            new List<MonsterCombatTarget>(8);
        private readonly List<ImpactEffect> _activeEffects =
            new List<ImpactEffect>(4);
        private readonly Stack<ImpactEffect> _freeEffects =
            new Stack<ImpactEffect>(4);

        private CombatRunController _combat;
        private SkeletonAnimation _animation;
        private SortingGroup _visualSortingGroup;
        private SortingGroup _groundRingSortingGroup;
        private Camera _sortingCamera;
        private MonsterCombatTarget _target;
        private RunId _runId;
        private PetRuntimeStat _runtime;
        private float _lastElapsedSeconds;
        private float _nextScanAt;
        private float _nextAttackAt;
        private float _impactAt;
        private float _attackEndsAt;
        private bool _configured;
        private SkillBalanceSettings _balance;
        private bool _visible;
        private bool _attackPending;
        private TrackEntry _attackTrack;
        private bool _impactResolved;
        private bool _visualsPaused;
        private bool _teleports;
        private BlinkFlash _blink;
        private Vector3 _spawnPosition;
        private Vector3 _authoredPosition;
        private bool _hasAuthoredPosition;
        private Vector3 _authoredScale;
        private BattlefieldArea Battlefield => _combat != null ? _combat.Battlefield : null;
        private float SpatialScale => _combat != null ? _combat.SpatialSkillScale : 1f;
        private float AttackRange => _runtime.AttackRangeWorldUnits * SpatialScale;
        private float DetectionRadius => _runtime.DetectionRadiusWorldUnits * SpatialScale;
        private float MoveSpeed => _runtime.MoveSpeedWorldUnitsPerSecond *
            (_combat != null ? _combat.SpatialMotionScale : 1f);
        private float GroundInset => Battlefield != null ? Battlefield.GroundMargin + Battlefield.PetScale : 0f;
        private string _currentAnimation;

        public bool IsPetVisible => _visible && petRoot != null &&
            petRoot.gameObject.activeInHierarchy;
        public int ActiveEffectCount => _activeEffects.Count;
        internal PetRuntimeStat RuntimeStat => _runtime;
        internal MonsterCombatTarget CurrentTarget => _target;

        private void Awake()
        {
            if (petRoot != null)
            {
                _animation = petRoot.GetComponent<SkeletonAnimation>();
                petRoot.gameObject.SetActive(false);
            }
        }

        internal bool IsAcquiredForRun(bool savedAcquired) =>
            _balance != null ? _balance.Enabled :
            savedAcquired || Application.isEditor && editorSkillAcquired;

        internal bool ConfigureForRun(CombatRunController combat, RunId runId,
            ulong seed, SkillCombatSnapshot skill = default)
        {
            StopSkill();
            if (combat == null || !runId.IsValid || petRoot == null ||
                attackEffectPrefab == null)
                return false;
            if (!string.IsNullOrEmpty(skill.SkillId) &&
                (skill.SkillId != SkillId || !skill.IsValid)) return false;

            // Keep the scene position only as a fallback for camera-less sandboxes.
            if (!_hasAuthoredPosition)
            {
                _authoredPosition = petRoot.position;
                _authoredScale = petRoot.localScale;
                _hasAuthoredPosition = true;
            }
            _combat = combat;
            _runId = runId;
            petRoot.localScale = _authoredScale * (Battlefield != null ? Battlefield.PetScale : 1f);
            if (_balance != null) skill = default;
            _runtime = new PetRuntimeStat(BalanceBasis, skill,
                combat.RelicModifiers);
            _animation = petRoot.GetComponent<SkeletonAnimation>();
            ConfigureVisualSorting();
            _spawnPosition = ChooseSpawnPosition(seed);
            _lastElapsedSeconds = combat.ElapsedSeconds;
            _nextScanAt = combat.ElapsedSeconds;
            _nextAttackAt = combat.ElapsedSeconds;
            _configured = true;
            _visualsPaused = false;
            while (_activeEffects.Count + _freeEffects.Count <
                Mathf.Max(1, maximumPooledEffects))
            {
                GameObject instance = Instantiate(attackEffectPrefab, transform);
                _freeEffects.Push(new ImpactEffect(instance));
            }
            return true;
        }

        public bool StartCompanion(CombatRunController combat, RunId run, ulong seed,
            SkeletonDataAsset species, int damage, float interval, int targets, float moveSpeed,
            bool teleports = false)
        {
            if (species == null || combat == null || !run.IsValid || damage <= 0 || interval < .4f ||
                targets < 1 || !(moveSpeed > 0f)) return false;
            var model = SkeletonAnimation.NewSkeletonAnimationGameObject(species);
            petRoot = model.skeletonRenderer.transform;
            petRoot.SetParent(transform, false);
            var setup = species.GetSkeletonData(false);
            petRoot.localScale = Vector3.one * (1.6f / Mathf.Max(.1f, setup.Height * species.scale));
            baseStat.SimultaneousHits = targets;
            baseStat.MoveSpeedWorldUnitsPerSecond = moveSpeed;
            baseStat.DamageMultiplier = damage;
            baseStat.AttackIntervalSeconds = interval;
            petRoot.gameObject.SetActive(false);
            if (!ConfigureForRun(combat, run, seed)) return false;
            _teleports = teleports;
            if (_teleports) _blink ??= new BlinkFlash(transform);
            return true;
        }

        private void LateUpdate()
        {
            if (!_configured) return;
            if (_combat == null || !_combat.IsRunActive ||
                _combat.CurrentRunId != _runId)
            {
                StopSkill();
                return;
            }

            if (!_visible) ShowPet();
            if (_combat.IsPaused)
            {
                SetVisualPaused(true);
                return;
            }
            if (!_combat.IsRunning) return;
            SetVisualPaused(false);

            float now = _combat.ElapsedSeconds;
            float delta = Mathf.Max(0f, now - _lastElapsedSeconds);
            _lastElapsedSeconds = now;
            UpdateEffects(now);
            if (_teleports)
            {
                _blink?.Tick(now);
                TrackBlinkTarget(now);
            }

            if (_attackPending)
            {
                if (!_impactResolved && now >= _impactAt)
                {
                    _impactResolved = true;
                    ResolveImpact(now);
                    if (!_configured || !_combat.IsRunning) return;
                    if (_teleports && !IsValidTarget(_target))
                    {
                        // Arrive at the next enemy on the killing frame. Its attack
                        // still has to wait for the existing cooldown.
                        TrackBlinkTarget(now);
                        return;
                    }
                }
                // Combat time and Spine playback can advance at different rates.
                // Keep locomotion locked until the actual attack finishes as well.
                if (now < _attackEndsAt ||
                    _attackTrack != null && !_attackTrack.IsComplete) return;
                _attackPending = false;
                _attackTrack = null;
                PlayAnimation("Idle", true);
                // Let the renderer replace the attack pose before moving the root.
                return;
            }

            Vector2 petPosition = petRoot.position;
            if (!IsValidTarget(_target)) _target = null;
            // Walking pets only scan while idle, at most ten times a second.
            if (!_teleports && _target == null && now >= _nextScanAt)
            {
                SelectNearestTarget(petPosition);
                _nextScanAt = now + ScanIntervalSeconds;
            }

            if (_target != null)
            {
                Vector2 hitPoint = _target.GetClosestHitPoint(petPosition);
                float distanceSquared = (hitPoint - petPosition).sqrMagnitude;
                if (distanceSquared > AttackRange *
                    AttackRange)
                {
                    if (_teleports) return;
                    float distance = Mathf.Sqrt(distanceSquared);
                    float step = Mathf.Min(delta * MoveSpeed,
                        distance - AttackRange * 0.9f);
                    MoveTowards(hitPoint, step);
                    PlayAnimation("Walk", true);
                    return;
                }
                Face(hitPoint);
                if (now >= _nextAttackAt && TryStartAttack(now)) return;
                PlayAnimation("Idle", true);
                return;
            }

            PlayAnimation("Idle", true);
        }

        private Vector3 ChooseSpawnPosition(ulong seed)
        {
            if (Battlefield != null)
            {
                var fieldRandom = new SeededRandom(seed ^ 0x504554535041574EUL);
                Vector2 p = Battlefield.Sample(fieldRandom.NextFloat(0f, 1f), fieldRandom.NextFloat(0f, 1f), GroundInset);
                return new Vector3(p.x, p.y, _authoredPosition.z);
            }
            if (_sortingCamera == null) return _authoredPosition;

            float minX = Mathf.Clamp01(spawnViewportMin.x);
            float minY = Mathf.Clamp01(spawnViewportMin.y);
            float maxX = Mathf.Clamp01(spawnViewportMax.x);
            float maxY = Mathf.Clamp01(spawnViewportMax.y);
            if (minX >= maxX || minY >= maxY) return _authoredPosition;

            // Use an independent stream so pet placement never changes combat rolls.
            var random = new SeededRandom(seed ^ 0x504554535041574EUL);
            float distance = Mathf.Abs(
                _authoredPosition.z - _sortingCamera.transform.position.z);
            Vector3 position = _sortingCamera.ViewportToWorldPoint(new Vector3(
                random.NextFloat(minX, maxX), random.NextFloat(minY, maxY), distance));
            position.z = _authoredPosition.z;
            return position;
        }

        private void ShowPet()
        {
            petRoot.position = _spawnPosition;
            petRoot.gameObject.SetActive(true);
            _visible = true;
            _currentAnimation = null;
            if (_animation != null) _animation.timeScale = 1f;
            PlayAnimation("Idle", true);
        }

        private bool IsValidTarget(MonsterCombatTarget target)
        {
            return target != null && target.gameObject.activeInHierarchy &&
                target.RunId == _runId && target.IsActive &&
                target.IsRegistered && target.IsVulnerable;
        }

        private void SelectNearestTarget(Vector2 petPosition)
        {
            MonsterCombatTarget.CollectActiveForRun(_runId, _eligibleTargets);
            if (_eligibleTargets.Count == 0) return;
            Physics2D.SyncTransforms();
            float bestDistanceSquared = _teleports ? float.PositiveInfinity : DetectionRadius * DetectionRadius;
            for (int i = 0; i < _eligibleTargets.Count; i++)
            {
                MonsterCombatTarget candidate = _eligibleTargets[i];
                // A lone objective may spawn across the arena. Track it immediately,
                // but still require melee range at both wind-up and impact.
                if (_combat.IsBossTarget(candidate.MonsterId) || candidate == _combat.DragonEgg)
                {
                    _target = candidate;
                    return;
                }
                Vector2 point = candidate.GetClosestHitPoint(petPosition);
                float distanceSquared = (point - petPosition).sqrMagnitude;
                if (distanceSquared > bestDistanceSquared) continue;
                bestDistanceSquared = distanceSquared;
                _target = candidate;
            }
        }

        private void TrackBlinkTarget(float now)
        {
            Vector2 start = petRoot.position;
            bool acquire = !IsValidTarget(_target);
            if (acquire)
            {
                _target = null;
                // A target killed by another skill must never transfer a pending hit.
                if (_attackPending)
                {
                    _attackPending = false;
                    _attackTrack = null;
                    PlayAnimation("Idle", true);
                }
                SelectNearestTarget(start);
                if (_target == null) return;
            }

            Vector2 edge = _target.GetClosestHitPoint(start);
            if (!acquire && (edge - start).sqrMagnitude <= AttackRange * AttackRange) return;
            // Approach from the side, including on large raid hitboxes. Snap back
            // inside the field near a wall without losing melee contact.
            Vector2 center = _target.transform.position;
            if (_target.TryGetHitEffectBounds(out Bounds body)) center = body.center;
            float side = start.x < center.x ? -1f : 1f;
            Vector2 outward = Vector2.right * side;
            edge = _target.GetClosestHitPoint(center + outward * (body.extents.x + AttackRange));
            Vector2 destination = edge + outward * (AttackRange * .62f);
            if (Battlefield != null)
            {
                destination = Battlefield.Clamp(destination, GroundInset);
                if ((_target.GetClosestHitPoint(destination) - destination).sqrMagnitude > AttackRange * AttackRange)
                    destination = Battlefield.Clamp(edge, Battlefield.GroundMargin);
            }

            petRoot.position = new Vector3(destination.x, destination.y, petRoot.position.z);
            Face(center);
            if ((destination - start).sqrMagnitude > .01f)
                _blink?.Play(start, destination, now, SpatialScale);
        }

        private void MoveTowards(Vector2 destination, float distance)
        {
            if (distance <= 0f) return;
            Vector2 start = petRoot.position;
            Vector2 end = Vector2.MoveTowards(start, destination, distance);
            if (Battlefield != null) end = Battlefield.Clamp(end, GroundInset);
            Face(end);
            Vector3 position = petRoot.position;
            petRoot.position = new Vector3(end.x, end.y, position.z);
        }

        private void ConfigureVisualSorting()
        {
            _sortingCamera = worldCamera != null ? worldCamera : Camera.main;
            if (_visualSortingGroup == null)
            {
                _visualSortingGroup = petRoot.GetComponent<SortingGroup>();
                if (_visualSortingGroup == null)
                    _visualSortingGroup =
                        petRoot.gameObject.AddComponent<SortingGroup>();
            }
            // Skill and some projectile renderers sort above the default world
            // layer. Keep the whole rig together, below the screen-space HUD.
            _visualSortingGroup.sortAtRoot = true;
            _visualSortingGroup.sortingLayerName = "UI";
            _visualSortingGroup.sortingOrder = short.MaxValue;

            ConfigureGroundRingSorting();
        }

        private void ConfigureGroundRingSorting()
        {
            Transform ring = groundRing != null
                ? groundRing : petRoot.Find("MagicCircle1_Green");
            if (ring == null || ring == petRoot || !ring.IsChildOf(petRoot))
                return;

            if (_groundRingSortingGroup == null ||
                _groundRingSortingGroup.transform != ring)
            {
                _groundRingSortingGroup = ring.GetComponent<SortingGroup>();
                if (_groundRingSortingGroup == null)
                    _groundRingSortingGroup =
                        ring.gameObject.AddComponent<SortingGroup>();
            }

            // A nested group normally inherits the pet's foreground order.
            // Sort at root keeps the child ring behind every monster group.
            if (!_groundRingSortingGroup.sortAtRoot)
                _groundRingSortingGroup.sortAtRoot = true;
            if (_groundRingSortingGroup.sortingLayerID != 0)
                _groundRingSortingGroup.sortingLayerID = 0;
            if (_groundRingSortingGroup.sortingOrder != GroundRingSortingOrder)
                _groundRingSortingGroup.sortingOrder = GroundRingSortingOrder;
        }

        private void Face(Vector2 destination)
        {
            if (_animation == null || _animation.Skeleton == null) return;
            float difference = destination.x - petRoot.position.x;
            if (Mathf.Abs(difference) < 0.01f) return;
            float magnitude = Mathf.Abs(_animation.Skeleton.ScaleX);
            _animation.Skeleton.ScaleX = magnitude * (difference < 0f ? -1f : 1f);
        }

        private bool TryStartAttack(float now)
        {
            // Enemy transforms can move after the last physics step. Synchronize
            // only when an attack is ready, not on every pursuit frame.
            Physics2D.SyncTransforms();
            Vector2 petPosition = petRoot.position;
            Vector2 hitPoint = _target.GetClosestHitPoint(petPosition);
            if ((hitPoint - petPosition).sqrMagnitude >
                AttackRange * AttackRange)
                return false;
            Face(hitPoint);
            _attackPending = true;
            _impactResolved = false;
            _impactAt = now + Mathf.Max(0f, impactDelaySeconds);
            float animationWindow = Mathf.Min(attackAnimationSeconds, _runtime.AttackIntervalSeconds * .9f);
            _attackEndsAt = now + Mathf.Max(animationWindow, impactDelaySeconds);
            _nextAttackAt = now + _runtime.AttackIntervalSeconds;
            _attackTrack = PlayAnimation("Attack", false);
            if (_attackTrack != null && animationWindow > 0f && _runtime.AttackIntervalSeconds < .5f)
                _attackTrack.TimeScale = Mathf.Max(1f, _attackTrack.Animation.Duration / animationWindow);
            return true;
        }

        private void ResolveImpact(float now)
        {
            if (!IsValidTarget(_target))
                return;
            Physics2D.SyncTransforms();
            Vector2 petPosition = petRoot.position;
            Vector2 nearestPoint = _target.GetClosestHitPoint(petPosition);
            if ((nearestPoint - petPosition).sqrMagnitude >
                AttackRange *
                AttackRange)
                return;

            Vector3 effectPosition = _target.TryGetHitEffectBounds(out Bounds bounds)
                ? bounds.center : (Vector3)nearestPoint;
            _attackTargets.Clear();
            _attackTargets.Add(_target);
            MonsterCombatTarget.CollectActiveForRun(_runId, _eligibleTargets);
            float rangeSquared = AttackRange *
                AttackRange;
            while (_attackTargets.Count < _runtime.SimultaneousHits)
            {
                MonsterCombatTarget nearest = null;
                float nearestDistanceSquared = rangeSquared;
                for (int index = 0; index < _eligibleTargets.Count; index++)
                {
                    MonsterCombatTarget candidate = _eligibleTargets[index];
                    if (!IsValidTarget(candidate) || _attackTargets.Contains(candidate))
                        continue;
                    Vector2 point = candidate.GetClosestHitPoint(petPosition);
                    float distanceSquared = (point - petPosition).sqrMagnitude;
                    if (distanceSquared > nearestDistanceSquared) continue;
                    nearestDistanceSquared = distanceSquared;
                    nearest = candidate;
                }

                if (nearest == null) break;
                _attackTargets.Add(nearest);
            }

            for (int index = 0; index < _attackTargets.Count; index++)
            {
                MonsterCombatTarget candidate = _attackTargets[index];
                if (!IsValidTarget(candidate)) continue;
                Vector3 candidateEffectPosition = candidate.TryGetHitEffectBounds(
                    out Bounds candidateBounds)
                    ? candidateBounds.center
                    : (Vector3)candidate.GetClosestHitPoint(petPosition);
                if (_combat.TryApplyPetDamageWithHitSound(_runId, candidate, _runtime.Damage, SoundCue.Pet))
                    PlayImpactEffect(index == 0 ? effectPosition : candidateEffectPosition, now);
            }
        }

        private TrackEntry PlayAnimation(string name, bool loop)
        {
            if (_animation == null || loop && _currentAnimation == name) return null;
            TrackEntry entry = _animation.AnimationState.SetAnimation(0, name, loop);
            // Attack is a stationary action: neither the walk pose on entry nor
            // the completed attack on exit should blend into a moving root.
            if (name == "Attack" || entry.MixingFrom != null &&
                entry.MixingFrom.Animation.Name == "Attack")
                entry.MixDuration = 0f;
            _currentAnimation = name;
            return entry;
        }

        private void PlayImpactEffect(Vector3 position, float now)
        {
            if (_freeEffects.Count == 0) return;
            ImpactEffect effect = _freeEffects.Pop();
            effect.Play(position, now, effectEmissionSeconds,
                effectMaximumSeconds, SpatialScale);
            _activeEffects.Add(effect);
        }

        private void UpdateEffects(float now)
        {
            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                ImpactEffect effect = _activeEffects[i];
                if (effect.Tick(now)) continue;
                _activeEffects.RemoveAt(i);
                effect.ReturnToPool();
                _freeEffects.Push(effect);
            }
        }

        private void SetVisualPaused(bool paused)
        {
            if (_visualsPaused == paused) return;
            _visualsPaused = paused;
            if (_animation != null) _animation.timeScale = paused ? 0f : 1f;
            for (int i = 0; i < _activeEffects.Count; i++)
                _activeEffects[i].SetPaused(paused);
        }

        private PetBaseStat BalanceBasis => _balance == null ? baseStat :
            SkillBalanceMath.Read<PetBaseStat>(_balance);

        public SkillBalanceSettings CaptureBalanceSettings() =>
            SkillBalanceMath.Capture(SkillId, _balance != null ? _balance.Enabled :
                _configured || Application.isEditor && editorSkillAcquired,
                BalanceBasis, _runtime, _configured);

        public bool ValidateBalanceSettings(SkillBalanceSettings settings, out string error)
        {
            if (!SkillBalanceMath.Validate(settings, CaptureBalanceSettings(), out error))
                return false;
            if (settings.Enabled && (petRoot == null || attackEffectPrefab == null))
            {
                error = "스킬 프리팹·카메라·전투 참조를 확인하세요.";
                return false;
            }
            return true;
        }

        public bool ApplyBalanceSettings(CombatRunController combat, RunId runId,
            ulong seed, SkillBalanceSettings settings)
        {
            if (combat == null || !runId.IsValid ||
                !ValidateBalanceSettings(settings, out _)) return false;
            SkillBalanceSettings next = settings.Clone();
            if (!next.Enabled)
            {
                StopSkill();
                _balance = next;
                return true;
            }
            if (!_configured || _combat != combat || _runId != runId)
            {
                SkillBalanceSettings previousSettings = _balance;
                _balance = next;
                if (ConfigureForRun(combat, runId, seed)) return true;
                _balance = previousSettings;
                return false;
            }

            PetRuntimeStat previous = _runtime;
            _balance = next;
            _runtime = new PetRuntimeStat(BalanceBasis, default,
                combat.RelicModifiers);
            float now = combat.ElapsedSeconds;
            _nextAttackAt = SkillBalanceMath.Retime(_nextAttackAt, now,
                previous.AttackIntervalSeconds, _runtime.AttackIntervalSeconds);
            return true;
        }

        public void ClearBalanceSettings() => _balance = null;

        internal void StopSkill()
        {
            for (int i = 0; i < _activeEffects.Count; i++)
            {
                ImpactEffect effect = _activeEffects[i];
                effect.ReturnToPool();
                _freeEffects.Push(effect);
            }
            _activeEffects.Clear();
            _eligibleTargets.Clear();
            _teleports = false;
            _blink?.Hide();
            _target = null;
            _combat = null;
            _runId = default;
            _runtime = default;
            _configured = false;
            _visible = false;
            _attackPending = false;
            _attackTrack = null;
            _impactResolved = false;
            _visualsPaused = false;
            _currentAnimation = null;
            if (_animation != null) _animation.timeScale = 1f;
            if (petRoot != null)
            {
                if (_hasAuthoredPosition) petRoot.localScale = _authoredScale;
                petRoot.gameObject.SetActive(false);
            }
        }

        private void OnDisable() => StopSkill();

        // Two reusable mint starbursts, driven by the combat clock (also freezes
        // on pause). Repeated teleports restart them without spawning objects.
        private sealed class BlinkFlash
        {
            private const float Lifetime = .23f;
            private const int Spokes = 6;
            private readonly SpriteRenderer[] sparks = new SpriteRenderer[Spokes * 2];
            private readonly Vector3[] origins = new Vector3[2];
            private float startedAt;
            private float size;
            private bool playing;

            internal BlinkFlash(Transform parent)
            {
                for (int i = 0; i < sparks.Length; i++)
                {
                    var spark = new GameObject("Pet blink", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                    spark.transform.SetParent(parent, false);
                    spark.transform.localRotation = Quaternion.Euler(0f, 0f, i * 360f / Spokes);
                    spark.sprite = TraitCircleBallSprites.Glow;
                    spark.sortingLayerName = "UI";
                    spark.sortingOrder = short.MaxValue - 1;
                    sparks[i] = spark;
                }
                Hide();
            }

            internal void Play(Vector2 from, Vector2 to, float now, float scale)
            {
                startedAt = now;
                size = scale;
                playing = true;
                for (int i = 0; i < sparks.Length; i++)
                {
                    var spark = sparks[i];
                    spark.enabled = true;
                    if (i == 0 || i == Spokes)
                        origins[i / Spokes] = spark.transform.parent.InverseTransformPoint(
                            (i == 0 ? from : to) + Vector2.up * (.55f * size));
                }
                Tick(now);
            }

            internal void Tick(float now)
            {
                if (!playing) return;
                float t = (now - startedAt) / Lifetime;
                if (t >= 1f) { Hide(); return; }
                for (int i = 0; i < sparks.Length; i++)
                {
                    var spark = sparks[i];
                    float length = (i < Spokes ? 1f - t : 1f - (1f - t) * (1f - t));
                    spark.transform.localScale = new Vector3(.35f, 1.35f, 1f) * (size * (1f - .4f * t));
                    spark.color = new Color(.49f, 1f, .94f, 1f - t);
                    spark.transform.localPosition = origins[i < Spokes ? 0 : 1] +
                        spark.transform.localRotation * Vector3.up * (size * (.33f + length));
                }
            }

            internal void Hide()
            {
                playing = false;
                foreach (var spark in sparks) spark.enabled = false;
            }
        }

        private sealed class ImpactEffect
        {
            private readonly GameObject _root;
            private readonly Vector3 _baseScale;
            private readonly ParticleSystem[] _particles;
            private float _stopEmissionAt;
            private float _endBy;
            private bool _emitting;

            internal ImpactEffect(GameObject root)
            {
                _root = root;
                _baseScale = root.transform.localScale;
                _particles = root.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < _particles.Length; i++)
                {
                    ParticleSystem.MainModule main = _particles[i].main;
                    main.loop = false;
                    main.playOnAwake = false;
                }
                ReturnToPool();
            }

            internal void Play(Vector3 position, float now,
                float emissionSeconds, float maximumSeconds, float spatialScale)
            {
                _root.transform.position = position;
                _root.transform.localScale = _baseScale * spatialScale;
                _root.SetActive(true);
                _stopEmissionAt = now + Mathf.Max(0.01f, emissionSeconds);
                _endBy = now + Mathf.Max(maximumSeconds, emissionSeconds);
                _emitting = true;
                for (int i = 0; i < _particles.Length; i++)
                {
                    _particles[i].Stop(false,
                        ParticleSystemStopBehavior.StopEmittingAndClear);
                    _particles[i].Play(false);
                }
            }

            internal bool Tick(float now)
            {
                if (now >= _endBy) return false;
                if (_emitting && now >= _stopEmissionAt)
                {
                    _emitting = false;
                    for (int i = 0; i < _particles.Length; i++)
                        _particles[i].Stop(false,
                            ParticleSystemStopBehavior.StopEmitting);
                }
                for (int i = 0; i < _particles.Length; i++)
                    if (_particles[i].IsAlive(false)) return true;
                return false;
            }

            internal void SetPaused(bool paused)
            {
                for (int i = 0; i < _particles.Length; i++)
                {
                    if (paused) _particles[i].Pause(false);
                    else
                    {
                        _particles[i].Play(false);
                        if (!_emitting)
                            _particles[i].Stop(false,
                                ParticleSystemStopBehavior.StopEmitting);
                    }
                }
            }

            internal void ReturnToPool()
            {
                for (int i = 0; i < _particles.Length; i++)
                    _particles[i].Stop(false,
                        ParticleSystemStopBehavior.StopEmittingAndClear);
                _root.SetActive(false);
                _emitting = false;
            }
        }
    }
}
