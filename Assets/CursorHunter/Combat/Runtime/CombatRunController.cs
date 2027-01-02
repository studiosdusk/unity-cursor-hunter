using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using CursorHunter.Audio;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// Owns one normal-field run's combat clock, shared cursor attack cadence,
    /// collider resolution, damage accounting, and result creation. Cross-module
    /// lifecycle transitions are coordinated by App.RunCoordinator.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed partial class CombatRunController : MonoBehaviour
    {
        private const int MaxIdleShieldEffectsPerPrefab = 80;

        [SerializeField] private LayerMask enemyLayers = -1;
        [SerializeField, Min(32)] private int overlapBufferCapacity = 256;
        [Tooltip("커서가 대상을 확정한 뒤 피해를 주기까지의 시간입니다. 공격 간격의 절반을 넘지 않습니다.")]
        [SerializeField, Min(0f)] private float cursorAttackWindupSeconds = 0.12f;
        [SerializeField] private PlayerCombatStatsRuntime playerCombatStatsRuntime;
        [SerializeField] private BattlefieldArea battlefield;

        public BattlefieldArea Battlefield => battlefield;

        public void SetBattlefield(BattlefieldArea area)
        {
            if (IsRunActive || area == null) throw new InvalidOperationException("A battlefield must be bound before combat.");
            battlefield = area;
        }
        public float SpatialSkillScale => battlefield != null ? battlefield.SkillScale : 1f;
        public float SpatialMotionScale => battlefield != null ? battlefield.MotionScale : 1f;

        private readonly List<Collider2D> _attackOverlaps = new List<Collider2D>();
        private readonly List<MonsterCombatTarget> _lockedTargets = new List<MonsterCombatTarget>(128);
        private double _cursorAttackProgress;
        private bool _cursorAttackDue;
        private float _windupRemaining;
        private readonly Dictionary<string, long> _resourceRewards =
            new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, decimal> _fractionalRewardRemainders =
            new Dictionary<string, decimal>(StringComparer.Ordinal);
        private decimal _fractionalExperience;
        private readonly List<string> _relicAwards = new List<string>(1);
        private readonly Dictionary<ParticleSystem, Stack<ParticleSystem>> _idleShieldEffects =
            new Dictionary<ParticleSystem, Stack<ParticleSystem>>();

        private RunRequest _runRequest;
        private readonly List<IRunSkillController> _skillControllers =
            new List<IRunSkillController>(7);
        private readonly Dictionary<string, IRunSkillController> _skillControllersById =
            new Dictionary<string, IRunSkillController>(StringComparer.Ordinal);
        private RelicCombatSnapshot[] _relicSnapshots = Array.Empty<RelicCombatSnapshot>();
        private IReadOnlyList<RelicCombatSnapshot> _relicSnapshotView =
            Array.AsReadOnly(Array.Empty<RelicCombatSnapshot>());
        private RelicDropRulesCombatSnapshot _relicDropRules;
        private RelicCombatModifiers _relicModifiers;
        private Func<string, Sprite> _resolveRelicIcon;
        private Func<string, bool> _profileOwnsRelic;
        private MonsterCombatTarget _relicCarrier;
        private bool _relicCarrierSpawned;
        private SeededRandom _cloverRandom;
        private TraitCombatEffects _traitEffects;
        private SeededRandom _random;
        private SeededRandom _relicRandom;
        private SeededRandom _chestRewardRandom;
        private float _elapsedSeconds;
        private float _durationSeconds;
        private int _defeatedCount;
        private long _garnetEarned;
        private long _experienceEarned;
        private long _effectiveDamage;
        private long _rewardSequence;
        private PiggyBankPayout _piggyBankPayout;
        private bool _isPrepared;
        private bool _isRunning;
        private bool _isPaused;
        private bool _isEntering;
        private bool _completionRequested;
        private bool _abortRequested;
        private bool _hasInvalidSkillControllerSet;

        public event Action<RunEndReason> CompletionRequested;
        public event Action<RunEndReason> AbortRequested;
        /// <summary>
        /// Retained for non-text critical feedback consumers.
        /// </summary>
        public event Action<long> CriticalHit;
        public event Action<CombatDamageApplied> DamageApplied;
        public event Action<CombatRewardResolved> RewardResolved;
        public event Action<Vector3> KrakenEyeTriggered;
        public event Action<Vector3> CloverTriggered;
        public event Action PresentationReset;

        public RunId CurrentRunId => _isRunning ? _runRequest.RunId : default;

        public bool IsRunning =>
            _isRunning && !IsPaused && !_completionRequested && !_abortRequested;
        public bool IsRunActive =>
            _isRunning && !_completionRequested && !_abortRequested;
        public bool IsPaused => _isPaused || _isEntering;
        public bool IsEntering => _isRunning && _isEntering;
        public float ElapsedSeconds => _elapsedSeconds;
        public float RemainingSeconds =>
            _isRunning
                ? Mathf.Max(0f, _durationSeconds - _elapsedSeconds)
                : 0f;
        /// <summary>True while a trait card raises normal monster rewards; the HUD colours the timer.</summary>
        public bool IsTraitFeverActive => IsRunActive && TraitFeverMultiplier > 1f;
        private float TraitFeverMultiplier =>
            _traitEffects != null && _runRequest.Mode == RunMode.NormalField
                ? _traitEffects.FeverRewardMultiplier(RemainingSeconds) : 1f;
        public int DefeatedCount => _defeatedCount;
        public long GarnetEarned => _garnetEarned;
        public long ExperienceEarned => _experienceEarned;
        /// <summary>Current run earnings only; does not read or mutate the permanent wallet.</summary>
        public long GetResourceEarned(string currencyId)
        {
            return currencyId != null && _resourceRewards.TryGetValue(currencyId, out long amount)
                ? amount : 0L;
        }

        public long EffectiveDamage => _effectiveDamage;
        public LayerMask EnemyLayers => enemyLayers;
        public bool IsBossRun => _isRunning && _runRequest.Mode == RunMode.Boss;
        internal bool IsBossTarget(string monsterId) => IsBossRun &&
            !string.IsNullOrEmpty(monsterId) && monsterId == _runRequest.BossId;
        public IReadOnlyList<ResourceRewardSnapshot> BossClearRewards => _runRequest.BossClearRewards;
        public CombatSnapshot CombatSnapshot => playerCombatStatsRuntime != null
            ? playerCombatStatsRuntime.Snapshot
            : default;
        public IReadOnlyList<RelicCombatSnapshot> RelicSnapshots => _relicSnapshotView;
        public RelicDropRulesCombatSnapshot RelicDropRules => _relicDropRules;
        public RelicCombatModifiers RelicModifiers => _relicModifiers;
        public LuckyDiceEffect RolledLuckyDiceEffect { get; private set; }
        // The spawner reads this before CommitStart, when IsBossRun is still false.
        public IReadOnlyList<TreasureChestTraitSnapshot> TraitChestSpawns =>
            _traitEffects != null && _runRequest.Mode == RunMode.NormalField && !_runRequest.IsDragonEggRun
                ? _traitEffects.Chests : Array.Empty<TreasureChestTraitSnapshot>();
        private bool HasFixedRaidPayout => _runRequest.Mode == RunMode.Boss &&
            _runRequest.BossStage == RunRequest.FinalBossStage;
        public float AreaSkillRadiusMultiplier =>
            _relicModifiers.AreaSkillRadiusMultiplier;

        public float ResolveAutoSkillCooldown(float baseCooldownSeconds)
        {
            return Mathf.Max(0.1f, baseCooldownSeconds);
        }
        public PlayerCombatStatsRuntime PlayerCombatStatsRuntime
        {
            get
            {
                ResolvePlayerCombatStatsRuntime();
                return playerCombatStatsRuntime;
            }
        }

        private void Awake()
        {
            _attackOverlaps.Capacity = Mathf.Max(512, overlapBufferCapacity);
            ResolvePlayerCombatStatsRuntime();
            RefreshSkillControllers();
        }

        private void ResolvePlayerCombatStatsRuntime()
        {
            if (playerCombatStatsRuntime == null)
            {
                playerCombatStatsRuntime = GetComponentInChildren<PlayerCombatStatsRuntime>(true);
            }

            if (playerCombatStatsRuntime == null)
            {
                playerCombatStatsRuntime = gameObject.AddComponent<PlayerCombatStatsRuntime>();
            }
        }

        private void Update()
        {
            SyncTraitExplosionPause();
            SyncTraitFlameZonePause();
            AdvanceTime(Time.deltaTime);
        }

        internal ParticleSystem RentShieldEffect(ParticleSystem prefab, Transform parent)
        {
            if (_idleShieldEffects.TryGetValue(prefab, out Stack<ParticleSystem> idle))
            {
                while (idle.TryPop(out ParticleSystem effect))
                {
                    if (effect == null) continue;
                    effect.transform.SetParent(parent, false);
                    return effect;
                }
            }

            return Instantiate(prefab, parent);
        }

        internal void ReturnShieldEffect(ParticleSystem prefab, ParticleSystem effect)
        {
            if (!_idleShieldEffects.TryGetValue(prefab, out Stack<ParticleSystem> idle))
            {
                idle = new Stack<ParticleSystem>();
                _idleShieldEffects.Add(prefab, idle);
            }

            if (idle.Count >= MaxIdleShieldEffectsPerPrefab)
            {
                Destroy(effect.gameObject);
                return;
            }

            effect.transform.SetParent(transform, false);
            idle.Push(effect);
        }

        /// <summary>
        /// Advances the combat clock. Keeping this small seam public makes the
        /// duration boundary deterministic in tests without changing the
        /// production Update loop.
        /// </summary>
        public void AdvanceTime(float deltaSeconds)
        {
            _cursorAttackDue = false;
            if (!_isRunning || IsPaused || _completionRequested || _abortRequested ||
                deltaSeconds <= 0f || float.IsNaN(deltaSeconds) ||
                float.IsInfinity(deltaSeconds))
            {
                return;
            }

            if (DragonEgg != null) FitEgg();
            _elapsedSeconds += deltaSeconds;
            _traitEffects?.Advance(Mathf.Min(_elapsedSeconds, _durationSeconds), _durationSeconds);
            if (_traitEffects != null)
                playerCombatStatsRuntime.SetTraitRangeMultiplier(_traitEffects.CursorRangeMultiplier);

            if (_elapsedSeconds >= _durationSeconds)
            {
                _elapsedSeconds = Mathf.Max(_elapsedSeconds - deltaSeconds, _durationSeconds);
                _completionRequested = true;
                ResetCursorAttack();
                CompletionRequested?.Invoke(RunEndReason.TimeExpired);
                return;
            }

            // Outside any damage call, so an explosion kill cannot re-enter the hit that caused it.
            TickTraitExplosions();
            TickBombMarks();
            TickTraitFlameZones();
            TickTraitCircleBalls();
            if (IsRunning) AdvanceCursorAttack(deltaSeconds);
        }

        public bool StartRun(
            RunRequest request,
            CombatSnapshot combatSnapshot)
        {
            if (!PrepareRun(request, combatSnapshot))
            {
                return false;
            }

            if (CommitStart())
            {
                return true;
            }

            CancelPreparedRun();
            return false;
        }

        /// <summary>
        /// Captures the immutable run data without opening the attack clock.
        /// RunCoordinator commits this only after the initial spawn pack is
        /// ready, so a spawn failure cannot expose a half-started combat run.
        /// </summary>
        public bool PrepareRun(
            RunRequest request,
            CombatSnapshot combatSnapshot)
        {
            return PrepareRun(request, combatSnapshot, null);
        }

        public bool PrepareRun(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            CursorCombatStatBonusesSnapshot bonuses)
        {
            return PrepareRun(request, combatSnapshot, (CursorCombatStatBonusesSnapshot?)bonuses);
        }

        private bool PrepareRun(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            CursorCombatStatBonusesSnapshot? bonuses)
        {
            ResolvePlayerCombatStatsRuntime();
            if (_isPrepared || _isRunning ||
                !request.IsValid || !combatSnapshot.IsValid)
            {
                return false;
            }

            bool capturedStats = bonuses.HasValue
                ? playerCombatStatsRuntime.TryCaptureSnapshot(bonuses.Value)
                : playerCombatStatsRuntime.TryCaptureSnapshot(combatSnapshot);
            if (!capturedStats)
            {
                return false;
            }

            _runRequest = request;
            SoundEffects.StopOwner(this);
            _durationSeconds = request.DurationSeconds;
            StopAllSkills();
            ClearTraitExplosions();
            ClearTraitFlameZones();
            ClearTraitCircleBalls();
            _random = new SeededRandom(request.Seed ^ 0xC17C17UL);
            _relicRandom = new SeededRandom(request.Seed ^ 0xA71FAC73UL);
            _cloverRandom = new SeededRandom(request.Seed ^ 0x434C4F564552UL);
            _chestRewardRandom = new SeededRandom(request.Seed ^ 0x434845535452UL);
            _elapsedSeconds = 0f;
            ResetCursorAttack();
            _defeatedCount = 0;
            _garnetEarned = 0;
            _experienceEarned = 0;
            _effectiveDamage = 0;
            _rewardSequence = 0;
            _piggyBankPayout = null;
#if UNITY_EDITOR
            _growthBase = null;
#endif
            _resourceRewards.Clear();
            _fractionalRewardRemainders.Clear();
            _fractionalExperience = 0m;
            _relicAwards.Clear();
            _relicCarrier = null;
            _relicCarrierSpawned = false;
            _resolveRelicIcon = null;
            _profileOwnsRelic = null;
            RolledLuckyDiceEffect = LuckyDiceEffect.None;
            _relicSnapshots = Array.Empty<RelicCombatSnapshot>();
            _relicSnapshotView = Array.AsReadOnly(_relicSnapshots);
            _relicDropRules = default;
            _relicModifiers = default;
            TraitCombatEffects.TryCreate(null, request.Seed, out _traitEffects);
            playerCombatStatsRuntime.SetTraitRangeMultiplier(1f);
            _isPrepared = true;
            _isRunning = false;
            _isPaused = false;
            _isEntering = false;
            _completionRequested = false;
            _abortRequested = false;
            return true;
        }

        /// <summary>
        /// Opens the combat clock after all other run participants prepared.
        /// </summary>
        public bool CommitStart(bool waitForEntrance = false)
        {
            if (!_isPrepared || _isRunning)
            {
                return false;
            }

            _isPrepared = false;
            _isRunning = true;
            _isEntering = waitForEntrance;
            playerCombatStatsRuntime.SetRunActive(true);
            PresentationReset?.Invoke();
            return true;
        }

        public bool FinishEntrance()
        {
            if (!IsEntering || _completionRequested || _abortRequested) return false;
            _isEntering = false;
            return true;
        }

        /// <summary>
        /// Clears a prepared-but-not-committed run during start rollback.
        /// </summary>
        public bool CancelPreparedRun()
        {
            if (!_isPrepared || _isRunning)
            {
                return false;
            }

            _isPrepared = false;
            _isPaused = false;
            _isEntering = false;
            _completionRequested = false;
            _abortRequested = false;
            ResetCursorAttack();
            _relicSnapshots = Array.Empty<RelicCombatSnapshot>();
            _relicSnapshotView = Array.AsReadOnly(_relicSnapshots);
            _relicDropRules = default;
            _relicModifiers = default;
            _relicCarrier = null;
            _relicCarrierSpawned = false;
            _resolveRelicIcon = null;
            _profileOwnsRelic = null;
            RolledLuckyDiceEffect = LuckyDiceEffect.None;
            playerCombatStatsRuntime.SetRunActive(false);
            StopAllSkills();
            ClearTraitExplosions();
            ClearTraitFlameZones();
            ClearTraitCircleBalls();
            PresentationReset?.Invoke();
            return true;
        }

        public bool PauseRun()
        {
            if (!_isRunning || IsPaused || _completionRequested || _abortRequested)
            {
                return false;
            }

            _isPaused = true;
            SoundEffects.PauseOwner(this, true);
            HideTraitCircleBallsForPause();
            _cursorAttackDue = false;
            return true;
        }

        public bool ResumeRun()
        {
            if (!_isRunning || !_isPaused || _completionRequested || _abortRequested)
            {
                return false;
            }

            _isPaused = false;
            SoundEffects.PauseOwner(this, false);
            return true;
        }

        private float CursorAttackInterval => Mathf.Max(CursorCombatStatLimits.MinimumAttackCooldownSeconds,
            PlayerCombatStatsRuntime.AutoAttackIntervalSeconds);

        public float CursorAttackWindupSeconds => Mathf.Clamp(cursorAttackWindupSeconds, 0f, CursorAttackInterval * 0.5f);

        private void AdvanceCursorAttack(float deltaSeconds)
        {
            // Store fractions of a cycle so live speed changes preserve the current progress.
            // Only this frame's cursor can consume a tick, even after a long frame or a UI interruption.
            _cursorAttackProgress += (double)deltaSeconds / CursorAttackInterval;
            double cycles = Math.Floor(_cursorAttackProgress + 1e-7);
            _cursorAttackDue = cycles >= 1d;
            _cursorAttackProgress = Math.Max(0d, _cursorAttackProgress - cycles);

            if (_lockedTargets.Count == 0) return;
            _windupRemaining -= deltaSeconds;
            // Finish the previous swing before selecting again if the interval suddenly shrinks.
            if (_windupRemaining <= 1e-6f || _cursorAttackDue) ResolveCursorAttack();
        }

        /// <summary>Samples the current area once on an attack tick, even when the area is empty.</summary>
        public bool TryAttack(Collider2D attackCollider)
        {
            if (!_cursorAttackDue) return false;
            return BeginCursorAttack(attackCollider);
        }

        /// <summary>The prototype and sandbox buttons can trigger one swing between ticks.</summary>
        public bool TryTestAttack(Collider2D attackCollider) => BeginCursorAttack(attackCollider);

        private bool BeginCursorAttack(Collider2D attackCollider)
        {
            _cursorAttackDue = false;
            if (!IsRunning || _elapsedSeconds >= _durationSeconds || _lockedTargets.Count != 0 || attackCollider == null ||
                !attackCollider.isActiveAndEnabled) return false;

            Physics2D.SyncTransforms();
            Bounds bounds = attackCollider.bounds;
            bool circle = attackCollider is CircleCollider2D;
            // A circle may reach across the field edge. Egg runs always require the center on the shell.
            if ((_runRequest.IsDragonEggRun || !circle) && battlefield != null &&
                !battlefield.Contains(bounds.center)) return false;

            if (_runRequest.IsDragonEggRun)
            {
                if (DragonEgg != null && eggShell.OverlapPoint(bounds.center))
                    LockCursorTarget(DragonEgg);
            }
            else
            {
                var filter = new ContactFilter2D { useTriggers = true };
                filter.SetLayerMask(enemyLayers);
                if (circle)
                {
                    float radius = Mathf.Max(bounds.extents.x, bounds.extents.y);
                    if (radius <= 0f) return false;
                    Physics2D.OverlapCircle(bounds.center, radius, filter, _attackOverlaps);
                }
                else
                {
                    attackCollider.Overlap(filter, _attackOverlaps);
                }

                for (int i = 0; i < _attackOverlaps.Count; i++)
                    LockCursorTarget(_attackOverlaps[i].GetComponentInParent<MonsterCombatTarget>());
                _attackOverlaps.Clear();
            }

            _windupRemaining = CursorAttackWindupSeconds;
            if (_windupRemaining <= 0f) ResolveCursorAttack();
            return true;
        }

        private void LockCursorTarget(MonsterCombatTarget target)
        {
            if (target == null || target.CursorAttackPending || target.RunId != _runRequest.RunId ||
                !target.IsActive || !target.IsVulnerable || !target.gameObject.activeInHierarchy) return;

            // The marker also deduplicates monsters with multiple colliders.
            target.SetCursorAttackPending(true);
            _lockedTargets.Add(target);
        }

        private void ResolveCursorAttack()
        {
            // A lethal hit can synchronously end the run and clear the remaining targets.
            for (int i = 0; i < _lockedTargets.Count; i++)
            {
                MonsterCombatTarget target = _lockedTargets[i];
                if (target == null || !target.CursorAttackPending) continue;
                target.SetCursorAttackPending(false);
                if (IsRunning && target.RunId == _runRequest.RunId && target.IsActive &&
                    target.IsVulnerable && target.gameObject.activeInHierarchy)
                    ApplyBundle(target);
            }
            _lockedTargets.Clear();
        }

        private void ResetCursorAttack()
        {
            _cursorAttackProgress = 0d;
            _cursorAttackDue = false;
            _windupRemaining = 0f;
            foreach (MonsterCombatTarget target in _lockedTargets)
                if (target != null) target.SetCursorAttackPending(false);
            _lockedTargets.Clear();
        }

        public bool ConfigureSkills(IReadOnlyList<SkillCombatSnapshot> skills)
        {
            return ConfigureSkills(skills, false);
        }

        /// <summary>
        /// Configures skills from an immutable run snapshot. Main's Trait path
        /// requires every skill ID and every unlocked controller to match; it
        /// must not silently substitute editor toggles or omit broken skills.
        /// </summary>
        public bool ConfigureSkills(
            IReadOnlyList<SkillCombatSnapshot> skills,
            bool requireExactSnapshotMapping)
        {
            StopAllSkills();
            if (!_isPrepared && !_isRunning) return false;
            bool validControllerSet = RefreshSkillControllers();
            if (requireExactSnapshotMapping && !validControllerSet)
            {
                Debug.LogError(
                    "Trait skill mapping is incomplete: Main must have one valid controller per skill ID.",
                    this);
                return false;
            }

            if (requireExactSnapshotMapping && skills == null)
            {
                Debug.LogError("Trait skill snapshot is missing.", this);
                return false;
            }

            var snapshots = new Dictionary<string, SkillCombatSnapshot>(
                StringComparer.Ordinal);
            if (skills != null)
            {
                for (int i = 0; i < skills.Count; i++)
                {
                    SkillCombatSnapshot skill = skills[i];
                    // A v4 input can still contain the retired companion even when the scene has only the six combat skills.
                    if (skill.SkillId == SkillStatUpgrade.LegacyPetId && !_skillControllersById.ContainsKey(skill.SkillId))
                        continue;
                    if (!skill.IsValid)
                    {
                        if (requireExactSnapshotMapping)
                        {
                            Debug.LogError(
                                "Trait skill snapshot is invalid for '" + skill.SkillId + "'.",
                                this);
                            return false;
                        }
                        Debug.LogWarning(
                            "Ignoring invalid skill snapshot '" + skill.SkillId +
                            "'; other skills and the run will continue.", this);
                        continue;
                    }
                    if (snapshots.ContainsKey(skill.SkillId))
                    {
                        if (requireExactSnapshotMapping)
                        {
                            Debug.LogError(
                                "Trait skill snapshot contains duplicate ID '" + skill.SkillId + "'.",
                                this);
                            return false;
                        }
                        Debug.LogWarning(
                            "Ignoring duplicate skill snapshot '" + skill.SkillId +
                            "'; the first valid snapshot will be used.", this);
                        continue;
                    }
                    snapshots.Add(skill.SkillId, skill);
                }
            }
            if (requireExactSnapshotMapping && snapshots.Count != _skillControllersById.Count)
            {
                Debug.LogError(
                    "Trait skill mapping mismatch: snapshot and Main controller IDs must match exactly.",
                    this);
                return false;
            }

            if (requireExactSnapshotMapping)
            {
                foreach (string skillId in snapshots.Keys)
                {
                    if (_skillControllersById.ContainsKey(skillId)) continue;
                    Debug.LogError(
                        "Trait skill '" + skillId + "' has no Main scene controller.",
                        this);
                    return false;
                }
                if (_skillBalanceOverrides != null)
                    ClearSkillBalanceOverrides();
            }

            foreach (SkillCombatSnapshot skill in snapshots.Values)
            {
                if (skill.Unlocked && !_skillControllersById.ContainsKey(skill.SkillId))
                {
                    if (requireExactSnapshotMapping)
                    {
                        Debug.LogError(
                            "Unlocked Trait skill '" + skill.SkillId + "' has no scene controller.",
                            this);
                        return false;
                    }
                    Debug.LogWarning(
                        "Unlocked skill '" + skill.SkillId +
                        "' has no scene controller; continuing without it.", this);
                }
            }

            for (int i = 0; i < _skillControllers.Count; i++)
            {
                IRunSkillController controller = _skillControllers[i];
                SkillBalanceSettings balance = FindSkillBalance(controller.Id);
                if (balance != null && controller is ISkillBalanceController liveController)
                {
                    if (liveController.ApplyBalanceSettings(this, _runRequest.RunId,
                        _runRequest.Seed, balance)) continue;
                    StopAllSkills();
                    return false;
                }
                if (!snapshots.TryGetValue(controller.Id, out SkillCombatSnapshot skill))
                    skill = new SkillCombatSnapshot(controller.Id, false);
                bool acquired = requireExactSnapshotMapping
                    ? skill.Unlocked
                    : controller.IsAcquiredForRun(skill.Unlocked);
                if (!acquired) continue;

                MonoBehaviour component = (MonoBehaviour)controller;
                if (requireExactSnapshotMapping &&
                    (component == null || !component.isActiveAndEnabled))
                {
                    Debug.LogError(
                        "Unlocked Trait skill '" + controller.Id + "' has an inactive controller.",
                        this);
                    StopAllSkills();
                    return false;
                }
                try
                {
                    if (component.isActiveAndEnabled &&
                        controller.ConfigureForRun(this, _runRequest.RunId, _runRequest.Seed, skill)) continue;
                }
                catch (Exception exception)
                {
                    Debug.LogError(
                        "Skill '" + controller.Id +
                        "' threw during preparation. " +
                        exception, component);
                }
                if (requireExactSnapshotMapping)
                {
                    Debug.LogError(
                        "Unlocked Trait skill '" + controller.Id +
                        "' could not be prepared; refusing to start a mismatched run.",
                        component);
                    StopAllSkills();
                    return false;
                }
                Debug.LogWarning(
                    "Skill '" + controller.Id +
                    "' could not be prepared; continuing the run without it.",
                    component);
                StopSkillSafely(controller);
            }
            return true;
        }

        /// <summary>
        /// Captures relic definitions and ownership from the run's validated
        /// progression snapshot. Effects and drops are consumed by combat
        /// systems through this read-only view.
        /// </summary>
        public bool ConfigureRelics(
            IReadOnlyList<RelicCombatSnapshot> relics,
            RelicDropRulesCombatSnapshot dropRules,
            Func<string, Sprite> resolveIcon = null,
            Func<string, bool> profileOwnsRelic = null)
        {
            if ((!_isPrepared && !_isRunning) || !dropRules.IsValid)
                return false;

            int count = relics == null ? 0 : relics.Count;
            if (count != 0 && count != 20)
                return false;

            var copied = new RelicCombatSnapshot[count];
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            float totalChance = 0f;
            for (int i = 0; i < count; i++)
            {
                RelicCombatSnapshot relic = relics[i];
                if (!relic.IsValid || !seenIds.Add(relic.RelicId))
                    return false;
                copied[i] = relic;
                totalChance += relic.DropChancePercent;
            }
            if (totalChance > 100f) return false;

            var view = Array.AsReadOnly(copied);
            try
            {
                _relicModifiers = RelicCombatModifiers.From(view);
            }
            catch (ArgumentException exception)
            {
                Debug.LogError("CombatRunController rejected relic effects: " + exception.Message, this);
                return false;
            }
            _relicSnapshots = copied;
            _relicSnapshotView = view;
            _relicDropRules = dropRules;
            _resolveRelicIcon = resolveIcon ?? _resolveRelicIcon;
            _profileOwnsRelic = profileOwnsRelic ?? _profileOwnsRelic;
            RefreshCarriedRelicOwnership();
            if (_isPrepared)
            {
                RolledLuckyDiceEffect = _runRequest.Mode == RunMode.NormalField && _relicModifiers.HasLuckyDice
                    ? (new SeededRandom(_runRequest.Seed ^ 0x44494345524F4C4CUL).NextUInt64() % 2UL == 0
                        ? LuckyDiceEffect.Experience : LuckyDiceEffect.MonsterHealth)
                    : LuckyDiceEffect.None;
            }
            return true;
        }

        /// <summary>Captures acquired trait modules before the run is committed.</summary>
        public bool ConfigureTraitEffects(IReadOnlyList<ITraitCombatEffectSnapshot> snapshots)
        {
            if (!_isPrepared || _isRunning || !TraitCombatEffects.TryCreate(snapshots, _runRequest.Seed, out var effects,
                    _runRequest.Mode == RunMode.NormalField && !_runRequest.IsDragonEggRun))
                return false;
            ClearTraitExplosions();
            ClearTraitFlameZones();
            ClearTraitCircleBalls();
            _traitEffects = effects;
            // Apply run-long range bonuses before the first combat frame or entrance preview.
            playerCombatStatsRuntime.SetTraitRangeMultiplier(effects.CursorRangeMultiplier);
            return true;
        }

        private bool RefreshSkillControllers()
        {
            _skillControllers.Clear();
            _skillControllersById.Clear();
            _hasInvalidSkillControllerSet = false;
            MonoBehaviour[] components = GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < components.Length; i++)
            {
                if (!(components[i] is IRunSkillController controller)) continue;
                if (!SkillStatUpgrade.IsKnownSkill(controller.Id))
                {
                    _hasInvalidSkillControllerSet = true;
                    Debug.LogWarning("Ignoring unknown skill controller: " +
                        controller.Id, components[i]);
                    continue;
                }
                if (_skillControllersById.ContainsKey(controller.Id))
                {
                    _hasInvalidSkillControllerSet = true;
                    Debug.LogWarning("Ignoring duplicate skill controller: " +
                        controller.Id + "; the first controller will be used.",
                        components[i]);
                    continue;
                }
                _skillControllersById.Add(controller.Id, controller);
                _skillControllers.Add(controller);
            }
            return !_hasInvalidSkillControllerSet;
        }

        private void StopAllSkills()
        {
            for (int i = 0; i < _skillControllers.Count; i++)
                StopSkillSafely(_skillControllers[i]);
        }

        private void StopSkillSafely(IRunSkillController controller)
        {
            if (!(controller is MonoBehaviour component) || component == null)
                return;
            try
            {
                controller.StopSkill();
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "Skill '" + controller.Id +
                    "' threw while stopping; continuing run cleanup. " +
                    exception, component);
            }
        }

        public bool TryApplySkillDamage(RunId runId, ICombatTarget target, long rawDamage)
            => TryApplyAbilityDamage(runId, target, rawDamage, petAttack: false);

        internal bool TryApplyHeadshotPrimary(RunId runId, MonsterCombatTarget target, long bossDamage)
            => target != null && TryApplyAbilityDamage(runId, target,
                IsBossRun ? bossDamage : target.CurrentHealth, petAttack: false, fieldHeadshot: !IsBossRun);

        public bool TryApplyPetDamage(RunId runId, ICombatTarget target, long rawDamage)
            => TryApplyAbilityDamage(runId, target, rawDamage, petAttack: true);

        internal bool TryApplySkillDamageWithHitSound(RunId runId, ICombatTarget target, long rawDamage, SoundCue cue)
            => TryApplyAbilityDamage(runId, target, rawDamage, petAttack: false, hitSound: cue);

        internal bool TryApplyPetDamageWithHitSound(RunId runId, ICombatTarget target, long rawDamage, SoundCue cue)
            => TryApplyAbilityDamage(runId, target, rawDamage, petAttack: true, hitSound: cue);

        private bool TryApplyAbilityDamage(RunId runId, ICombatTarget target, long rawDamage,
            bool petAttack, SoundCue? hitSound = null, bool fieldHeadshot = false)
        {
            return IsRunning && _elapsedSeconds < _durationSeconds &&
                   runId == _runRequest.RunId && target != null &&
                   target.RunId == runId && target.IsActive && target.IsRegistered &&
                   rawDamage > 0L &&
                   ApplyBundleWithHitSound(target, rawDamage, CombatDamageSource.Skill, petAttack, true,
                       hitSound, fieldHeadshot);
        }

        public bool TryCompleteRun(
            RunEndReason endReason,
            RunSettlementPolicy settlementPolicy,
            out RunResult result)
        {
            if (!_isRunning || _isEntering || (endReason == RunEndReason.DragonEggHatched &&
                (!_runRequest.IsDragonEggRun || DragonEgg == null || DragonEgg.CurrentHealth > 0)))
            {
                result = default;
                return false;
            }

            _isRunning = false;
            _isPaused = false;
            _isEntering = false;
            _completionRequested = false;
            _abortRequested = false;
            ResetCursorAttack();
            playerCombatStatsRuntime.SetRunActive(false);
            StopAllSkills();
            ClearTraitExplosions();
            ClearTraitFlameZones();
            ClearTraitCircleBalls();

            PresentationReset?.Invoke();
            result = CreateResult(
                endReason,
                settlementPolicy);
            return true;
        }

        public bool TryAbortRun(
            RunEndReason endReason,
            RunSettlementPolicy settlementPolicy,
            out RunResult result)
        {
            if (!_isRunning)
            {
                result = default;
                return false;
            }

            _isRunning = false;
            SoundEffects.StopOwner(this);
            _isPaused = false;
            _isEntering = false;
            _completionRequested = false;
            _abortRequested = false;
            ResetCursorAttack();
            playerCombatStatsRuntime.SetRunActive(false);
            StopAllSkills();
            ClearTraitExplosions();
            ClearTraitFlameZones();
            ClearTraitCircleBalls();

            PresentationReset?.Invoke();
            result = CreateResult(
                endReason,
                settlementPolicy);
            return true;
        }

        private RunResult CreateResult(
            RunEndReason endReason,
            RunSettlementPolicy settlementPolicy)
        {
            if (endReason == RunEndReason.NumericOverflow ||
                (_runRequest.Mode == RunMode.Boss && endReason != RunEndReason.BossDefeated))
            {
                settlementPolicy = RunSettlementPolicy.Discard;
                _garnetEarned = 0L;
                _experienceEarned = 0L;
                _resourceRewards.Clear();
                _piggyBankPayout = null;
                _relicAwards.Clear();
            }
            ResourceRewardSnapshot[] rewards = CreateResourceRewards();
            long garnet = _garnetEarned;
            // Discarded runs can still preview the normal drops, but never a bank payout.
            if (settlementPolicy == RunSettlementPolicy.Discard && _piggyBankPayout != null)
            {
                for (int i = 0; i < rewards.Length; i++)
                {
                    var reward = rewards[i];
                    long bonus = _piggyBankPayout.BonusFor(reward.CurrencyId);
                    rewards[i] = new ResourceRewardSnapshot(reward.CurrencyId, reward.Amount - bonus);
                }
                garnet -= _piggyBankPayout.BonusFor("gem.garnet");
            }
            int luckyDiceRoll = 0;
            bool luckyDiceSucceeded = false;
            float luckyDiceMultiplier = 1f;
            if (settlementPolicy == RunSettlementPolicy.Eligible && _traitEffects != null)
            {
                if (!_traitEffects.TryApplySettlementExperience(_experienceEarned, out _experienceEarned,
                        out luckyDiceRoll, out luckyDiceSucceeded, out luckyDiceMultiplier))
                {
                    endReason = RunEndReason.NumericOverflow;
                    settlementPolicy = RunSettlementPolicy.Discard;
                    rewards = Array.Empty<ResourceRewardSnapshot>();
                    garnet = 0L;
                    _experienceEarned = 0L;
                }
            }
            return new RunResult(
                _runRequest,
                endReason,
                settlementPolicy,
                _elapsedSeconds,
                _defeatedCount,
                garnet,
                _effectiveDamage,
                rewards,
                _relicAwards,
                _experienceEarned,
                _piggyBankPayout,
                luckyDiceRoll, settlementPolicy == RunSettlementPolicy.Eligible && luckyDiceSucceeded, luckyDiceMultiplier,
                relicCarrierSpawned: _relicCarrierSpawned);
        }

        private bool ApplyBundle(ICombatTarget target, long skillDamage = 0L,
            CombatDamageSource source = CombatDamageSource.CursorAttack,
            bool isPetDamage = false,
            bool canTriggerKillExplosion = true)
            => ApplyBundleWithHitSound(target, skillDamage, source, isPetDamage, canTriggerKillExplosion, null);

        private bool ApplyBundleWithHitSound(ICombatTarget target, long skillDamage,
            CombatDamageSource source, bool isPetDamage, bool canTriggerKillExplosion, SoundCue? hitSound,
            bool fieldHeadshot = false)
        {
            // Area effects can reach a bomb without going through skill target selection.
            // Reject them before consuming critical/execute rolls or lighting the fuse.
            if (source != CombatDamageSource.CursorAttack && target is MonsterCombatTarget { IsTraitBomb: true })
                return false;
            if (isPetDamage && target is not MonsterCombatTarget { CanBeAttackedByPets: true })
                return false;
            if (_runRequest.IsDragonEggRun &&
                ((source != CombatDamageSource.CursorAttack && !isPetDamage) || !ReferenceEquals(target, DragonEgg))) return false;
            bool wasCritical = RollCriticalHit();
            bool execute = TryRollLowHealthExecute(target);
            float burstMultiplier = 1f;
            float damageTextScale = 1f;
            if (wasCritical && _traitEffects != null)
                burstMultiplier = _traitEffects.RollCriticalBurst(out damageTextScale);
            if (!TryGetHitDamage(wasCritical, target, source,
                    execute, out long hitDamage, skillDamage, isPetDamage, burstMultiplier))
            {
                RequestAbort(RunEndReason.NumericOverflow);
                return false;
            }

            IDamageTextAnchor anchor = target as IDamageTextAnchor;
            Vector3 hitPosition = DamageApplied != null && anchor != null
                ? anchor.DamageTextPosition : default;
            Bounds hitBounds = default;
            bool hasHitBounds = DamageApplied != null &&
                source == CombatDamageSource.CursorAttack &&
                target is IHitEffectAnchor hitAnchor &&
                hitAnchor.TryGetHitEffectBounds(out hitBounds);
            Vector3 rewardPosition = default;
            bool hasRewardPosition = false;
            // Capture the same world anchor before a lethal hit can hide or recycle the target.
            if (RewardResolved != null || (execute && KrakenEyeTriggered != null) ||
                (CloverTriggered != null && _relicModifiers.DoubleGemRewardChancePercent > 0f))
            {
                if (hasHitBounds)
                {
                    rewardPosition = hitBounds.center;
                    hasRewardPosition = true;
                }
                else if (target is IHitEffectAnchor rewardAnchor &&
                    rewardAnchor.TryGetHitEffectBounds(out Bounds rewardBounds))
                {
                    rewardPosition = rewardBounds.center;
                    hasRewardPosition = true;
                }
                else if (target is Component component)
                {
                    rewardPosition = component.transform.position;
                    hasRewardPosition = true;
                }
            }
            Vector3 explosionPosition = ResolveTraitExplosionPosition(target);
            bool applied;
            long effectiveDamage;
            long displayDamage = hitDamage;
            bool killed;
            if (target is MonsterCombatTarget damageTarget)
            {
                applied = damageTarget.ApplyDamage(
                    _runRequest.RunId, hitDamage, execute, wasCritical,
                    IsBossTarget(damageTarget.MonsterId),
                    source == CombatDamageSource.CursorAttack, this, hitSound,
                    out effectiveDamage, out killed, out displayDamage);
            }
            else
            {
                applied = target.ApplyDamage(
                    _runRequest.RunId,
                    hitDamage,
                    out effectiveDamage,
                    out killed);
            }

            if (!applied)
            {
                return false;
            }

            if (!TryAddNonNegative(
                    _effectiveDamage,
                    effectiveDamage,
                    out long nextEffectiveDamage))
            {
                RequestAbort(RunEndReason.NumericOverflow);
                return true;
            }

            _effectiveDamage = nextEffectiveDamage;

            if (effectiveDamage > 0L)
            {
                // A field headshot starts from the remaining HP. Show what it removed, even
                // when world and critical multipliers raised the raw value above that HP.
                if (fieldHeadshot) displayDamage = effectiveDamage;
                DamageApplied?.Invoke(new CombatDamageApplied(
                    _runRequest.RunId, target, effectiveDamage, wasCritical,
                    hitPosition, anchor != null, source, hitBounds.center, hasHitBounds,
                    Mathf.Max(hitBounds.size.x, hitBounds.size.y), displayDamage, damageTextScale));
            }

            if (wasCritical && effectiveDamage > 0L)
            {
                CriticalHit?.Invoke(effectiveDamage);
            }

            if (!killed)
            {
                // Turning red is the point of no return: the fuse starts without waiting for the last hit.
                if (target is MonsterCombatTarget redBomb && redBomb.IsRegistered && redBomb.IsTraitBombDangerous)
                    LightTraitBombFuse(redBomb);
                return true;
            }

            if (DragonEgg != null && ReferenceEquals(target, DragonEgg))
            {
                _completionRequested = true;
                ResetCursorAttack();
                CompletionRequested?.Invoke(RunEndReason.DragonEggHatched);
                return true;
            }

            // An actual execution can occur again after revival, even without a second payout.
            if (execute && effectiveDamage > 0L && hasRewardPosition)
                NotifyRelicTriggered(KrakenEyeTriggered, rewardPosition);

            // Marked monsters explode even when they cannot be settled again.
            var monsterTarget = target as MonsterCombatTarget;
            if (monsterTarget != null) TriggerBombMarks(monsterTarget, explosionPosition);
            if (monsterTarget != null && !monsterTarget.TryClaimKillSettlement())
            {
                return true;
            }

            if (target is MonsterCombatTarget bombTarget && bombTarget.IsTraitBomb)
            {
                // Pays nothing and counts as no kill: breaking a bomb only lights its fuse.
                LightTraitBombFuse(bombTarget);
                return true;
            }

            if (monsterTarget != null && monsterTarget.IsTraitChest)
            {
                CommitTraitChestReward(monsterTarget, rewardPosition, hasRewardPosition);
                monsterTarget.Unregister();
                if (Application.isPlaying)
                {
                    if (!monsterTarget.PlayTraitChestLethalHit()) Destroy(monsterTarget.gameObject);
                }
                else DestroyImmediate(monsterTarget.gameObject);
                return true;
            }

            string carriedRelic = null;
            if (_relicCarrier != null && monsterTarget == _relicCarrier && _relicAwards.Count == 0)
            {
                RefreshCarriedRelicOwnership();
                carriedRelic = monsterTarget.CarriedRelicId;
                monsterTarget.ClearCarriedRelic();
                _relicCarrier = null;
            }
            bool doubleGems = monsterTarget != null &&
                TraitEffectRoll.Pass(_cloverRandom, _relicModifiers.DoubleGemRewardChancePercent);
            if (_runRequest.Mode == RunMode.Boss && _runRequest.BossClearRewards.Count > 0)
            {
                CommitBossClearRewards(rewardPosition, hasRewardPosition, carriedRelic, doubleGems);
                return true;
            }

            long garnetReward = target.GarnetReward;
            bool normalMonsterKill = _runRequest.Mode == RunMode.NormalField && monsterTarget != null;
            string bonusId = target.BonusDropCurrencyId;
            long bonusAmount = !string.IsNullOrWhiteSpace(bonusId) && target.BonusDropAmount > 0L &&
                TraitEffectRoll.Pass(_random, target.BonusDropChancePercent) ? target.BonusDropAmount : 0L;
            // Normalize a bonus in the base currency before validating or committing anything.
            if (bonusId == "gem.garnet")
            {
                if (!TryAddNonNegative(garnetReward, bonusAmount, out garnetReward))
                {
                    RequestAbort(RunEndReason.NumericOverflow);
                    return true;
                }
                bonusAmount = 0L;
            }
            if (!TryResolveGemReward("gem.garnet", garnetReward, normalMonsterKill, doubleGems, out garnetReward, monsterTarget?.MonsterId) ||
                !TryResolveGemReward(bonusId, bonusAmount, normalMonsterKill, doubleGems, out bonusAmount, monsterTarget?.MonsterId) ||
                (normalMonsterKill && !TryApplyFeverGemstoneReward(bonusId, ref garnetReward, ref bonusAmount)))
            {
                RequestAbort(RunEndReason.NumericOverflow);
                return true;
            }
            long experienceBase = normalMonsterKill ? monsterTarget.ExperienceReward : _runRequest.BossExperienceReward;
            if (!TryScaleExperience(experienceBase, normalMonsterKill, out long experienceReward))
            {
                RequestAbort(RunEndReason.NumericOverflow);
                return true;
            }
            if (_defeatedCount == int.MaxValue ||
                !TryAddNonNegative(_experienceEarned, experienceReward, out long nextExperienceEarned) ||
                !TryAddNonNegative(
                    _garnetEarned,
                    garnetReward,
                    out long nextGarnetEarned) ||
                !TryAddNonNegative(GetResourceEarned("gem.garnet"), garnetReward, out _) ||
                !TryAddNonNegative(GetResourceEarned(bonusId), bonusAmount, out _))
            {
                RequestAbort(RunEndReason.NumericOverflow);
                return true;
            }

            _defeatedCount++;
            _garnetEarned = nextGarnetEarned;
            _experienceEarned = nextExperienceEarned;
            TryRecordReward("gem.garnet", garnetReward);
            TryRecordReward(bonusId, bonusAmount);
            if (!string.IsNullOrEmpty(carriedRelic)) _relicAwards.Add(carriedRelic);
            // Include this kill and all modifiers. Later kills cannot grow or repeat this bonus.
            PiggyBankPayout payout = null;
            if (_piggyBankPayout == null && _traitEffects?.PiggyBank is PiggyBankTraitSnapshot bank &&
                _defeatedCount == bank.KillThreshold)
            {
                if (!PiggyBankPayout.TryCreate(bank, _resourceRewards, out payout))
                {
                    RequestAbort(RunEndReason.NumericOverflow);
                    return true;
                }
                _piggyBankPayout = payout;
                foreach (var extra in payout.Bonuses) TryRecordReward(extra.CurrencyId, extra.Amount);
                _garnetEarned = GetResourceEarned("gem.garnet");
            }
            if (payout != null || garnetReward > 0L || bonusAmount > 0L || !string.IsNullOrEmpty(carriedRelic) || experienceReward > 0L)
                NotifyKillReward(rewardPosition, hasRewardPosition, garnetReward, bonusId, bonusAmount, carriedRelic, experienceReward, payout);
            if (doubleGems && hasRewardPosition && (garnetReward > 0L || IsGemReward(bonusId, bonusAmount)))
                NotifyRelicTriggered(CloverTriggered, rewardPosition);
            if (normalMonsterKill && canTriggerKillExplosion)
                QueueTraitExplosions(explosionPosition);
            RequestBossCompletion();
            return true;
        }

        private void CommitBossClearRewards(Vector3 position, bool hasPosition, string relic, bool doubleGems)
        {
            long garnet = 0;
            bool cloverApplied = false;
            var amounts = new long[_runRequest.BossClearRewards.Count];
            int i = 0;
            foreach (ResourceRewardSnapshot reward in _runRequest.BossClearRewards)
            {
                // The final raid pays the exact six authored amounts regardless of world or clover.
                long amount = reward.Amount;
                if ((!HasFixedRaidPayout &&
                    !TryResolveGemReward(reward.CurrencyId, reward.Amount, false, doubleGems, out amount)) ||
                    !TryAddNonNegative(GetResourceEarned(reward.CurrencyId), amount, out _))
                {
                    RequestAbort(RunEndReason.NumericOverflow);
                    return;
                }
                if (reward.CurrencyId == "gem.garnet") garnet = amount;
                if (doubleGems && !HasFixedRaidPayout && IsGemReward(reward.CurrencyId, amount))
                    cloverApplied = true;
                amounts[i++] = amount;
            }
            if (_defeatedCount == int.MaxValue ||
                !TryScaleExperience(_runRequest.BossExperienceReward, false, out long experienceReward) ||
                !TryAddNonNegative(_garnetEarned, garnet, out long nextGarnet) ||
                !TryAddNonNegative(_experienceEarned, experienceReward, out long nextExperience))
            {
                RequestAbort(RunEndReason.NumericOverflow);
                return;
            }
            // Validate the entire payout before committing any currency.
            _defeatedCount++;
            _garnetEarned = nextGarnet;
            _experienceEarned = nextExperience;
            i = 0;
            foreach (ResourceRewardSnapshot reward in _runRequest.BossClearRewards)
                TryRecordReward(reward.CurrencyId, amounts[i++]);
            if (!string.IsNullOrEmpty(relic)) _relicAwards.Add(relic);
            NotifyKillReward(position, hasPosition, garnet, string.Empty, 0, relic, experienceReward);
            if (cloverApplied && hasPosition)
                NotifyRelicTriggered(CloverTriggered, position);
            RequestBossCompletion();
        }

        private void CommitTraitChestReward(MonsterCombatTarget target, Vector3 position, bool hasPosition)
        {
            long garnet = target.GarnetReward;
            if (!TryScaleExperience(target.ExperienceReward, false, out long experience))
            { RequestAbort(RunEndReason.NumericOverflow); return; }
            string bonusId = target.BonusDropCurrencyId;
            long bonus = !string.IsNullOrWhiteSpace(bonusId) && target.BonusDropAmount > 0 &&
                TraitEffectRoll.Pass(_chestRewardRandom, target.BonusDropChancePercent) ? target.BonusDropAmount : 0L;
            if (bonusId == "gem.garnet")
            {
                if (!TryAddNonNegative(garnet, bonus, out garnet)) { RequestAbort(RunEndReason.NumericOverflow); return; }
                bonus = 0L;
            }
            if (!TryResolveGemReward("gem.garnet", garnet, false, false, out garnet) ||
                !TryResolveGemReward(bonusId, bonus, false, false, out bonus) ||
                !TryAddNonNegative(_garnetEarned, garnet, out long nextGarnet) ||
                !TryAddNonNegative(_experienceEarned, experience, out long nextExperience) ||
                !TryAddNonNegative(GetResourceEarned("gem.garnet"), garnet, out _) ||
                !TryAddNonNegative(GetResourceEarned(bonusId), bonus, out _))
            { RequestAbort(RunEndReason.NumericOverflow); return; }
            _garnetEarned = nextGarnet;
            _experienceEarned = nextExperience;
            TryRecordReward("gem.garnet", garnet);
            TryRecordReward(bonusId, bonus);
            if (garnet > 0L || bonus > 0L || experience > 0L)
                NotifyKillReward(position, hasPosition, garnet, bonusId, bonus, experience: experience);
        }

        private void NotifyRelicTriggered(Action<Vector3> triggered, Vector3 position)
        {
            try { triggered?.Invoke(position); }
            catch (Exception exception) { Debug.LogException(exception, this); }
        }

        private void NotifyKillReward(Vector3 position, bool hasPosition, long garnet, string bonusId,
            long bonus, string relicAwardId = null, long experience = 0L, PiggyBankPayout piggyBank = null)
        {
            try
            {
                RewardResolved?.Invoke(new CombatRewardResolved(_runRequest.RunId,
                    ++_rewardSequence, position, hasPosition, garnet, bonusId, bonus,
                    relicAwardId, experience, piggyBank));
            }
            catch (Exception exception)
            {
                // Presentation cannot roll back a committed reward or interrupt combat.
                Debug.LogException(exception, this);
            }
        }

        private void RequestBossCompletion()
        {
            if (_runRequest.Mode == RunMode.Boss && !_abortRequested && !_completionRequested)
            {
                _completionRequested = true;
                ResetCursorAttack();
                CompletionRequested?.Invoke(RunEndReason.BossDefeated);
            }
        }

        public void RefreshCarriedRelicOwnership()
        {
            if (_relicCarrier == null || string.IsNullOrEmpty(_relicCarrier.CarriedRelicId)) return;
            string id = _relicCarrier.CarriedRelicId;
            foreach (RelicCombatSnapshot relic in _relicSnapshots)
                if (relic.RelicId == id && !relic.Owned && _profileOwnsRelic?.Invoke(id) != true)
                    return;
            _relicCarrier.ClearCarriedRelic();
            _relicCarrier = null;
        }

        internal void AssignSpawnRelic(MonsterCombatTarget target)
        {
            if ((!_isPrepared && !_isRunning) || target == null || !target.IsActive ||
                target.RunId != _runRequest.RunId || target.IsTraitObject ||
                _relicAwards.Count > 0 ||
                (_relicCarrier != null && _relicCarrier.IsActive && !string.IsNullOrEmpty(_relicCarrier.CarriedRelicId)) ||
                _relicRandom == null ||
                !_relicDropRules.IsValid || _relicDropRules.MaxPerKill != 1 ||
                _relicDropRules.CandidatePolicy != "unownedOnly" ||
                _relicDropRules.Resolution != "sumFixedChanceThenWeightedPick")
                return;

            if (_runRequest.GuaranteeUnownedRelic)
            {
                // Reservoir sampling keeps every currently unowned relic equally likely.
                string selected = null;
                int candidates = 0;
                foreach (var entry in _relicSnapshots)
                {
                    if (entry.Owned || _profileOwnsRelic?.Invoke(entry.RelicId) == true) continue;
                    if (_relicRandom.NextFloat(0f, ++candidates) < 1f) selected = entry.RelicId;
                }
                if (selected != null) AssignCarrier(target, selected);
                return;
            }

            float bonus = _relicModifiers.RelicDropChanceBonusPercent;
            float totalChance = SumEligibleRelicDropChance(_relicSnapshots, bonus);
            if (totalChance <= 0f || !PassesRelicDropRoll(_relicRandom.NextFloat(0f, 100f), Math.Min(100f, totalChance * _runRequest.RelicDropMultiplier)))
                return;
            string relic = SelectRelicDropCandidate(_relicSnapshots, _relicRandom.NextFloat(0f, totalChance), bonus);
            // A profile change during this run must not redistribute a removed relic's chance to the others.
            if (string.IsNullOrEmpty(relic) || _profileOwnsRelic?.Invoke(relic) == true) return;
            AssignCarrier(target, relic);
        }

        private void AssignCarrier(MonsterCombatTarget target, string relic)
        {
            _relicCarrierSpawned = true;
            _relicCarrier = target;
            target.CarryRelic(relic, _resolveRelicIcon?.Invoke(relic), _runRequest.Mode == RunMode.NormalField);
        }

        internal SpawnSnapshot ApplyRelicMonsterHealth(SpawnSnapshot snapshot)
        {
            if (RolledLuckyDiceEffect != LuckyDiceEffect.MonsterHealth) return snapshot;
            decimal multiplier = 1m - (decimal)Mathf.Min(100f, _relicModifiers.DiceMonsterHealthReductionPercent) / 100m;
            long health = Math.Max(1L, (long)Math.Floor(snapshot.MaxHealth * multiplier));
            return snapshot.WithMaxHealth(health);
        }

        internal static float SumEligibleRelicDropChance(
            IReadOnlyList<RelicCombatSnapshot> relics, float bonusPercent = 0f)
        {
            float totalChance = 0f;
            for (int i = 0; i < relics.Count; i++)
            {
                if (!relics[i].Owned) totalChance += relics[i].DropChancePercent + bonusPercent;
            }

            return totalChance;
        }

        internal static bool PassesRelicDropRoll(float rollPercent, float totalChance)
        {
            return totalChance > 0f && rollPercent >= 0f && rollPercent < totalChance;
        }

        internal static string SelectRelicDropCandidate(
            IReadOnlyList<RelicCombatSnapshot> relics, float selection, float bonusPercent = 0f)
        {
            if (selection < 0f) return null;

            float cumulativeChance = 0f;
            string lastCandidateId = null;
            for (int i = 0; i < relics.Count; i++)
            {
                RelicCombatSnapshot relic = relics[i];
                if (relic.Owned) continue;
                cumulativeChance += relic.DropChancePercent + bonusPercent;
                lastCandidateId = relic.RelicId;
                if (selection < cumulativeChance)
                    return relic.RelicId;
            }

            // Protect against floating-point rounding at the upper boundary.
            return lastCandidateId;
        }

        private bool RollCriticalHit()
        {
            float chance = playerCombatStatsRuntime.CriticalChancePercent;
            if (_traitEffects != null) chance = _traitEffects.ApplyCriticalGuarantee(chance);
            return chance > 0f && _random != null && (chance >= 100f || _random.NextFloat(0f, 100f) < chance);
        }

        private bool TryGetHitDamage(
            bool critical,
            ICombatTarget target,
            CombatDamageSource source,
            bool execute,
            out long damage,
            long skillDamage,
            bool petAttack,
            float criticalBurstMultiplier)
        {
            double scaled = skillDamage > 0 ? skillDamage : playerCombatStatsRuntime.AttackPower;

            if (source == CombatDamageSource.CursorAttack)
                scaled *= 1d + _relicModifiers.CursorAttackDamagePercent / 100d;
            else if (source == CombatDamageSource.Skill)
            {
                scaled *= petAttack ? _runRequest.WorldPetDamageMultiplier : _runRequest.WorldSkillDamageMultiplier;
                scaled *= 1d + _relicModifiers.SkillDamagePercent / 100d;
            }

            if (target is MonsterCombatTarget monster && !monster.IsTraitChest)
            {
                // Kraken bypasses shields and consumes exactly the health still present.
                if (execute)
                {
                    damage = monster.CurrentHealth;
                    return damage > 0L;
                }
                if (monster.MaxHealth < _relicModifiers.LowMaxHealthThreshold)
                    scaled *= 1d + _relicModifiers.LowMaxHealthDamagePercent / 100d;
                if (_runRequest.Mode == RunMode.NormalField && !monster.HasTakenDamage &&
                    monster.CurrentHealth == monster.MaxHealth)
                    scaled *= 1d + _relicModifiers.FullHealthFirstHitDamagePercent / 100d;
            }

            if (_runRequest.Mode == RunMode.Boss)
            {
                scaled *= playerCombatStatsRuntime.BossDamageMultiplier;
            }

            if (critical)
            {
                double criticalMultiplier = playerCombatStatsRuntime.CriticalDamageMultiplier;
                if (_runRequest.Mode == RunMode.Boss && _traitEffects != null)
                    criticalMultiplier += _traitEffects.BossCriticalMultiplierBonus;
                scaled *= criticalMultiplier * (double)criticalBurstMultiplier;
            }

            if (double.IsNaN(scaled) || double.IsInfinity(scaled) || scaled <= 0d)
            {
                damage = 0L;
                return false;
            }

            if (scaled >= long.MaxValue)
            {
                damage = long.MaxValue;
                return true;
            }

            damage = Math.Max(1L, (long)Math.Round(scaled, MidpointRounding.AwayFromZero));
            return true;
        }

        private bool TryRollLowHealthExecute(ICombatTarget target)
        {
            if (_runRequest.Mode != RunMode.NormalField || _runRequest.IsDragonEggRun ||
                !(target is MonsterCombatTarget monster) ||
                monster.IsTraitObject ||
                monster.MaxHealth <= 0L ||
                monster.CurrentHealth <= 0L ||
                _relicModifiers.LowHealthExecuteChancePercent <= 0f ||
                _relicModifiers.LowHealthExecuteThresholdPercent <= 0f ||
                _random == null)
            {
                return false;
            }

            double healthPercent = monster.CurrentHealth * 100d / monster.MaxHealth;
            return healthPercent <= _relicModifiers.LowHealthExecuteThresholdPercent &&
                   _random.NextFloat(0f, 100f) < Mathf.Clamp(
                       _relicModifiers.LowHealthExecuteChancePercent, 0f, 100f);
        }

        private static bool IsGemReward(string currencyId, long amount) =>
            amount > 0L && currencyId != null && currencyId.StartsWith("gem.", StringComparison.Ordinal);

        private bool TryResolveGemReward(string currencyId, long amount,
            bool normalMonsterKill, bool doubleGems, out long resolvedAmount, string species = null)
        {
            resolvedAmount = amount;
            if (!IsGemReward(currencyId, amount))
                return true;
            try
            {
                decimal multiplier = (decimal)_runRequest.WorldGemstoneMultiplier;
                if (normalMonsterKill)
                    multiplier *= MonsterEconomy.GemMultiplier(species) *
                        (1m + (decimal)_relicModifiers.MonsterKillRewardPercent / 100m) *
                        (decimal)_runRequest.FieldGemstoneRewardMultiplier * (decimal)_relicModifiers.FieldRewardMultiplier;
                if (!TryScaleReward(currencyId, amount, multiplier, out resolvedAmount)) return false;
            }
            catch (OverflowException) { resolvedAmount = 0L; return false; }
#if UNITY_EDITOR
            if (normalMonsterKill && _growthBase != null)
            {
                _growthBase.TryGetValue(currencyId, out var raw);
                _growthBase[currencyId] = raw + amount * MonsterEconomy.GemMultiplier(species);
            }
#endif
            return !doubleGems || TryAddNonNegative(resolvedAmount, resolvedAmount, out resolvedAmount);
        }

        private bool TryScaleReward(
            string currencyId,
            long amount,
            decimal multiplier,
            out long scaledAmount)
        {
            if (amount <= 0L || multiplier == 1m)
            {
                scaledAmount = amount;
                return true;
            }

            decimal result = amount * multiplier;
            if (_fractionalRewardRemainders.TryGetValue(currencyId, out decimal remainder))
                result += remainder;
            if (result < 0m || result > long.MaxValue)
            {
                scaledAmount = 0L;
                return false;
            }

            scaledAmount = (long)decimal.Floor(result);
            decimal nextRemainder = result - scaledAmount;
            if (nextRemainder == 0m)
                _fractionalRewardRemainders.Remove(currencyId);
            else
                _fractionalRewardRemainders[currencyId] = nextRemainder;
            return true;
        }

        private bool TryApplyFeverGemstoneReward(string bonusId, ref long garnet, ref long bonus)
        {
            decimal multiplier = (decimal)TraitFeverMultiplier;
            if (multiplier <= 1m) return true;
            if (!TryScaleReward("fever:gem.garnet", garnet, multiplier, out garnet)) return false;
            return bonusId == null || !bonusId.StartsWith("gem.", StringComparison.Ordinal) ||
                   TryScaleReward("fever:" + bonusId, bonus, multiplier, out bonus);
        }

        private bool TryScaleExperience(long amount, bool normalMonsterKill, out long scaledAmount)
        {
            if (amount <= 0L) { scaledAmount = 0L; return true; }
            decimal bonus = (decimal)_relicModifiers.ExperienceGainPercent;
            if (RolledLuckyDiceEffect == LuckyDiceEffect.Experience)
                bonus += (decimal)_relicModifiers.DiceExperiencePercent;
            try
            {
                decimal multiplier = (1m + bonus / 100m) * (decimal)_runRequest.WorldExperienceMultiplier;
                if (normalMonsterKill)
                    multiplier *= (decimal)_runRequest.FieldExperienceMultiplier * (decimal)_relicModifiers.FieldRewardMultiplier * (decimal)TraitFeverMultiplier;
                return _traitEffects.TryScaleExperience(amount, multiplier, normalMonsterKill,
                    ref _fractionalExperience, out scaledAmount);
            }
            catch (OverflowException) { scaledAmount = 0L; return false; }
        }

        private bool TryRecordReward(string currencyId, long amount)
        {
            if (string.IsNullOrWhiteSpace(currencyId) || amount <= 0L)
            {
                return true;
            }

            if (_resourceRewards.TryGetValue(currencyId, out long current))
            {
                if (!TryAddNonNegative(current, amount, out long next))
                {
                    return false;
                }

                _resourceRewards[currencyId] = next;
                return true;
            }

            _resourceRewards.Add(currencyId, amount);
            return true;
        }

        private ResourceRewardSnapshot[] CreateResourceRewards()
        {
            if (_resourceRewards.Count == 0)
            {
                return Array.Empty<ResourceRewardSnapshot>();
            }

            ResourceRewardSnapshot[] rewards =
                new ResourceRewardSnapshot[_resourceRewards.Count];
            int index = 0;
            foreach (KeyValuePair<string, long> pair in _resourceRewards)
            {
                rewards[index++] = new ResourceRewardSnapshot(pair.Key, pair.Value);
            }

            return rewards;
        }

#if UNITY_EDITOR
        // Observe the ordinary, pre-world economy without advancing any gameplay RNG.
        private Dictionary<string, decimal> _growthBase;
        public void BeginGrowthSample() => _growthBase = new Dictionary<string, decimal>(StringComparer.Ordinal);
        public void ReadGrowthSample(string currency, out long raw, out long world)
        {
            decimal value = 0;
            _growthBase?.TryGetValue(currency, out value);
            raw = (long)Math.Min(value, long.MaxValue);
            long adjusted = (long)Math.Min(value * (decimal)_runRequest.WorldGemstoneMultiplier, long.MaxValue);
            world = adjusted - raw;
        }
#endif

        private void RequestAbort(RunEndReason reason)
        {
            if (_abortRequested || !_isRunning)
            {
                return;
            }

            _abortRequested = true;
            ResetCursorAttack();
            AbortRequested?.Invoke(reason);
        }

        private static bool TryAddNonNegative(
            long current,
            long amount,
            out long result)
        {
            if (current < 0L || amount < 0L || long.MaxValue - current < amount)
            {
                result = 0L;
                return false;
            }

            result = current + amount;
            return true;
        }
    }
}
