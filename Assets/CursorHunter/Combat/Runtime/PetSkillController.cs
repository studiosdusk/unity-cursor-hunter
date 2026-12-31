using System.Collections.Generic;
using CursorHunter.Contracts;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace CursorHunter.Combat
{
    public enum PetActionState { Idle, Chase, Windup, Recovery }

    /// <summary>
    /// Melee companion movement and attacks, also used by the original combat sandbox.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    public sealed partial class PetSkillController : MonoBehaviour, IRunSkillController, ISkillBalanceController
    {
        public const string SkillId = SkillStatUpgrade.LegacyPetId;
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

        [System.Serializable]
        private struct CompanionModel
        {
            public GameObject prefab;
            public GameObject instance;
        }

        [Header("Scene references")]
        [SerializeField] private Transform petRoot;
        [SerializeField] private Transform groundRing;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private CompanionModel[] companionModels;
        [SerializeField] private Transform impactPool;
        [SerializeField] private Transform blinkRoot;
        [SerializeField] private Texture2D blinkSheet;

        [Header("Spawn area (viewport)")]
        [SerializeField] private Vector2 spawnViewportMin = new Vector2(0.08f, 0.15f);
        [SerializeField] private Vector2 spawnViewportMax = new Vector2(0.92f, 0.8f);

        [Header("Sandbox balance (Main uses PetDefinition)")]
        [SerializeField] private PetBaseStat baseStat = new PetBaseStat
        {
            SimultaneousHits = 1,
            DamageMultiplier = 3f,
            AttackIntervalSeconds = 1.2f,
            MoveSpeedWorldUnitsPerSecond = 4f,
            DetectionRadiusWorldUnits = 8f,
            AttackRangeWorldUnits = 1.5f
        };

        [Header("Sandbox attack timing")]
        [SerializeField, Min(0f)] private float impactDelaySeconds = 0.167f;
        [SerializeField, Min(0.1f)] private float attackAnimationSeconds = 0.5f;
        [Header("Hit effects")]
        [SerializeField, Min(0.01f)] private float effectEmissionSeconds = 0.3f;
        [SerializeField, Min(0.1f)] private float effectMaximumSeconds = 4f;

        private readonly List<MonsterCombatTarget> _eligibleTargets =
            new List<MonsterCombatTarget>(80);
        private CombatRunController _combat;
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
        private MonsterCombatTarget _lockedTarget;
        public PetActionState State { get; private set; }
        private TrackEntry _attackTrack;
        private float _hitRangeMultiplier = 1.3f;
        private float _approachRatio = 0.8f;
        private bool _teleports;
        private GameObject _activeModel;
        private Vector3 _spawnPosition;
        private Vector3 _authoredPosition;
        private bool _hasAuthoredPosition;
        private BattlefieldArea Battlefield => _combat != null ? _combat.Battlefield : null;
        private float SpatialScale => _combat != null ? _combat.SpatialSkillScale : 1f;
        private float AttackRange => _runtime.AttackRangeWorldUnits * SpatialScale;
        private float DetectionRadius => _runtime.DetectionRadiusWorldUnits * SpatialScale;
        private float MoveSpeed => _runtime.MoveSpeedWorldUnitsPerSecond *
            (_combat != null ? _combat.SpatialMotionScale : 1f);
        private float GroundInset => Battlefield != null ? Battlefield.PetInset : 0f;
        public bool IsPetVisible => _visible && petRoot != null &&
            petRoot.gameObject.activeInHierarchy;
        public int ActiveEffectCount => _activeEffects.Count;
        internal PetRuntimeStat RuntimeStat => _runtime;
        internal MonsterCombatTarget CurrentTarget => _target;

        private void Awake()
        {
            if (petRoot != null)
            {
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
                impactPool == null || impactPool.childCount == 0)
                return false;
            if (!string.IsNullOrEmpty(skill.SkillId) &&
                (skill.SkillId != SkillId || !skill.IsValid)) return false;

            if (_balance != null) skill = default;
            _runtime = new PetRuntimeStat(BalanceBasis, skill, combat.RelicModifiers);
            InitializeRun(combat, runId, seed);
            return true;
        }

        private GameObject FindCompanionModel(GameObject prefab)
        {
            if (prefab == null || companionModels == null) return null;
            foreach (var model in companionModels)
                if (model.prefab == prefab) return model.instance;
            return null;
        }

        public bool CanStartCompanion(PetCombatSnapshot pet, GameObject visualPrefab)
        {
            GameObject model = FindCompanionModel(visualPrefab);
            return pet.IsValid && petRoot != null && impactPool != null && impactPool.childCount > 0 &&
                (!pet.Teleports || blinkRoot != null && blinkSheet != null && blinkRoot.childCount >= 2) &&
                model != null && model.transform.parent == petRoot &&
                model.TryGetComponent<SkeletonAnimation>(out var animation) && animation.enabled &&
                model.TryGetComponent<SkeletonRenderer>(out var renderer) && renderer.SkeletonDataAsset != null;
        }

        public bool StartCompanion(CombatRunController combat, RunId run, ulong seed,
            PetCombatSnapshot pet, GameObject visualPrefab)
        {
            if (combat == null || !run.IsValid || combat.CurrentRunId != run ||
                !CanStartCompanion(pet, visualPrefab)) return false;

            // Only the selected model and its nested ring will wake when ShowPet enables the anchor.
            StopSkill();
            _activeModel = FindCompanionModel(visualPrefab);
            _activeModel.SetActive(true);
            _runtime = new PetRuntimeStat(pet, combat.RelicModifiers);
            _hitRangeMultiplier = pet.HitRangeMultiplier;
            _approachRatio = pet.ApproachRatio;
            impactDelaySeconds = pet.ImpactDelay;
            attackAnimationSeconds = pet.AttackDuration;
            _teleports = pet.Teleports;
            if (_teleports) _blink ??= new BlinkFlash(blinkRoot, blinkSheet);
            InitializeRun(combat, run, seed);
            return true;
        }

        private void InitializeRun(CombatRunController combat, RunId runId, ulong seed)
        {
            // Keep the scene position only as a fallback for camera-less sandboxes.
            if (!_hasAuthoredPosition)
            {
                _authoredPosition = petRoot.position;
                _hasAuthoredPosition = true;
            }
            _combat = combat;
            _runId = runId;
            _animation = _activeModel != null ? _activeModel.GetComponent<SkeletonAnimation>() :
                petRoot.GetComponentInChildren<SkeletonAnimation>(true);
            ConfigureVisualSorting();
            _spawnPosition = ChooseSpawnPosition(seed);
            _lastElapsedSeconds = combat.ElapsedSeconds;
            _nextScanAt = combat.ElapsedSeconds;
            _nextAttackAt = combat.ElapsedSeconds;
            _configured = true;
            _visualsPaused = false;
            if (_freeEffects.Count == 0)
                for (int i = 0; i < impactPool.childCount; i++)
                    _freeEffects.Push(new ImpactEffect(impactPool.GetChild(i).gameObject));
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
            _blink?.Tick(now);
            if (State == PetActionState.Windup || State == PetActionState.Recovery)
            {
                AdvanceAttack(now);
                return;
            }

            PursueTarget(now, delta);
        }

        private void PursueTarget(float now, float delta)
        {
            if (_teleports)
                TrackBlinkTarget(now);
            else if (!IsValidTarget(_target))
            {
                _target = null;
                if (now >= _nextScanAt)
                {
                    SelectNearestTarget(petRoot.position);
                    _nextScanAt = now + ScanIntervalSeconds;
                }
            }

            if (_target != null)
            {
                Vector2 position = petRoot.position;
                Vector2 hitPoint = _target.GetClosestHitPoint(position);
                float distance = Vector2.Distance(hitPoint, position);
                if (distance <= AttackRange && now >= _nextAttackAt && TryStartAttack(now))
                    return;

                // Close the remaining gap during cooldown, without requiring a deeper
                // approach for an attack that is already in reach near a wall.
                float remaining = distance - AttackRange * _approachRatio;
                if (!_teleports && remaining > .001f && MoveTowards(hitPoint, Mathf.Min(delta * MoveSpeed, remaining)))
                {
                    State = PetActionState.Chase;
                    PlayAnimation("Walk", true);
                    return;
                }
                Face(hitPoint);
            }
            State = PetActionState.Idle;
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

        private bool IsValidTarget(MonsterCombatTarget target)
        {
            return target != null && target.CanBeAttackedByPets && target.gameObject.activeInHierarchy &&
                target.RunId == _runId && target.IsActive &&
                target.IsRegistered && target.IsVulnerable && !target.IsTraitBomb;
        }

        private void SelectNearestTarget(Vector2 petPosition)
        {
            MonsterCombatTarget.CollectActiveForRun(_runId, _eligibleTargets, petTargetsOnly: true);
            if (_eligibleTargets.Count == 0) return;
            Physics2D.SyncTransforms();
            float bestDistanceSquared = _teleports ? float.PositiveInfinity : DetectionRadius * DetectionRadius;
            for (int i = 0; i < _eligibleTargets.Count; i++)
            {
                MonsterCombatTarget candidate = _eligibleTargets[i];
                if (!IsValidTarget(candidate)) continue;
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

        private bool MoveTowards(Vector2 destination, float distance)
        {
            if (distance <= 0f) return false;
            Vector2 start = petRoot.position;
            Vector2 end = Vector2.MoveTowards(start, destination, distance);
            if (Battlefield != null) end = Battlefield.Clamp(end, GroundInset);
            if ((end - start).sqrMagnitude < .00000001f) return false;
            Face(end);
            Vector3 position = petRoot.position;
            petRoot.position = new Vector3(end.x, end.y, position.z);
            return true;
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
            if (settings.Enabled && (petRoot == null || impactPool == null || impactPool.childCount == 0))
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
            State = PetActionState.Idle;
            _lockedTarget = null;
            _attackTrack = null;
            _secondaryTargets.Clear();
            _visualsPaused = false;
            _currentAnimation = null;
            if (_animation != null) _animation.timeScale = 1f;
            if (petRoot != null) petRoot.gameObject.SetActive(false);
            if (_activeModel != null) _activeModel.SetActive(false);
            _activeModel = null;
            _animation = null;
            _ringParticles = null;
        }

        private void OnDisable() => StopSkill();
        private void OnDestroy() => _blink?.Release();
    }
}
