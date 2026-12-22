using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using CursorHunter.Audio;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// Owns one normal-field run's combat clock, per-target attack cooldowns,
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

        private Collider2D[] _overlapBuffer;
        private readonly HashSet<ICombatTarget> _uniqueTargets =
            new HashSet<ICombatTarget>();
        private readonly Dictionary<ICombatTarget, float> _lastBasicHitAt =
            new Dictionary<ICombatTarget, float>();
        private readonly List<RaycastHit2D> _sweepHits =
            new List<RaycastHit2D>(128);
        private readonly List<Collider2D> _attackOverlaps =
            new List<Collider2D>(128);
        private readonly List<ICombatTarget> _attackTargets =
            new List<ICombatTarget>(128);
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
        private SeededRandom _cloverRandom;
        private TraitCombatEffects _traitEffects;
        private SeededRandom _random;
        private SeededRandom _relicRandom;
        private SeededRandom _chestRewardRandom;
        private float _elapsedSeconds;
        private float _durationSeconds;
        private Vector2 _previousAttackCenter;
        private float _previousAttackRadius;
        private bool _hasPreviousAttackCenter;
        private int _defeatedCount;
        private long _garnetEarned;
        private long _experienceEarned;
        private long _effectiveDamage;
        private long _rewardSequence;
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
        public event Action<RunId, IReadOnlyList<ResourceRewardSnapshot>> PiggyBankPaid;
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
        // A chest would add gems to the final raid's fixed award. Do not spawn a chest
        // whose contents would have to be discarded at settlement.
        public IReadOnlyList<TreasureChestTraitSnapshot> TraitChestSpawns =>
            _traitEffects != null && !HasFixedRaidPayout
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
            overlapBufferCapacity = Mathf.Max(512, overlapBufferCapacity);
            _overlapBuffer = new Collider2D[overlapBufferCapacity];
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
                CompletionRequested?.Invoke(RunEndReason.TimeExpired);
                return;
            }

            // Outside any damage call, so an explosion kill cannot re-enter the hit that caused it.
            TickTraitExplosions();
            TickBombMarks();
            TickTraitFlameZones();
            TickTraitCircleBalls();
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
            _lastBasicHitAt.Clear();
            ResetAttackPath();
            _defeatedCount = 0;
            _garnetEarned = 0;
            _experienceEarned = 0;
            _effectiveDamage = 0;
            _rewardSequence = 0;
#if UNITY_EDITOR
            _growthBase = null;
#endif
            _resourceRewards.Clear();
            _piggyPayments = 0;
            _piggyPaid.Clear();
            _piggyKills = 0;
            _fractionalRewardRemainders.Clear();
            _fractionalExperience = 0m;
            _relicAwards.Clear();
            _relicCarrier = null;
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
            ResetAttackPath();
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
            _lastBasicHitAt.Clear();
            ResetAttackPath();
            _relicSnapshots = Array.Empty<RelicCombatSnapshot>();
            _relicSnapshotView = Array.AsReadOnly(_relicSnapshots);
            _relicDropRules = default;
            _relicModifiers = default;
            _relicCarrier = null;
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
            ResetAttackPath();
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

        /// <summary>
        /// Drops the cursor's previous position when input cannot attack. The
        /// next valid sample then checks its endpoint without bridging the gap.
        /// </summary>
        public void ResetAttackPath()
        {
            _hasPreviousAttackCenter = false;
        }

        /// <summary>
        /// Resolves basic attacks along the cursor's movement since its last
        /// valid sample. Each target uses its own last successful hit time.
        /// </summary>
        public bool TryAttack(Collider2D attackCollider, bool includeMovementPath = true)
        {
            if (!IsRunning || attackCollider == null || !attackCollider.enabled ||
                !attackCollider.gameObject.activeInHierarchy)
            {
                ResetAttackPath();
                return false;
            }

            if (_elapsedSeconds >= _durationSeconds)
            {
                ResetAttackPath();
                return false;
            }

            Physics2D.SyncTransforms();

            if (battlefield != null && !battlefield.Contains(attackCollider.bounds.center))
            {
                ResetAttackPath();
                if (_runRequest.IsDragonEggRun || attackCollider is not CircleCollider2D)
                    return false;

                // The cursor can reach a monster across the edge. Check this circle only,
                // without sweeping to it or using it as the origin of the next sweep.
                includeMovementPath = false;
            }

            ContactFilter2D contactFilter = new ContactFilter2D
            {
                useLayerMask = true,
                useTriggers = true
            };
            contactFilter.SetLayerMask(enemyLayers);

            _uniqueTargets.Clear();
            _attackTargets.Clear();

            if (_runRequest.IsDragonEggRun)
            {
                // Holding the cursor on the shell is required, even for a fully upgraded attack radius.
                ResetAttackPath();
                if (DragonEgg != null && eggShell.OverlapPoint(attackCollider.bounds.center))
                    _attackTargets.Add(DragonEgg);
            }
            else if (attackCollider is CircleCollider2D)
            {
                Bounds bounds = attackCollider.bounds;
                Vector2 center = bounds.center;
                float radius = Mathf.Max(bounds.extents.x, bounds.extents.y);
                if (radius <= 0f)
                {
                    ResetAttackPath();
                    return false;
                }

                _sweepHits.Clear();
                Vector2 movement = center - _previousAttackCenter;
                if (includeMovementPath && _hasPreviousAttackCenter &&
                    Mathf.Approximately(radius, _previousAttackRadius) &&
                    movement.sqrMagnitude > 0f)
                {
                    float distance = movement.magnitude;
                    Physics2D.CircleCast(
                        _previousAttackCenter,
                        radius,
                        movement / distance,
                        contactFilter,
                        _sweepHits,
                        distance);
                    for (int index = 0; index < _sweepHits.Count; index++)
                    {
                        AddAttackTarget(_sweepHits[index].collider);
                    }
                }

                _attackOverlaps.Clear();
                Physics2D.OverlapCircle(center, radius, contactFilter, _attackOverlaps);
                for (int index = 0; index < _attackOverlaps.Count; index++)
                {
                    AddAttackTarget(_attackOverlaps[index]);
                }

                _previousAttackCenter = center;
                _previousAttackRadius = radius;
                _hasPreviousAttackCenter = includeMovementPath;
            }
            else
            {
                // Other collider shapes retain point-only overlap behavior.
                ResetAttackPath();
                int overlapCount = attackCollider.Overlap(contactFilter, _overlapBuffer);
                for (int index = 0; index < overlapCount; index++)
                {
                    AddAttackTarget(_overlapBuffer[index]);
                }
            }

            float cooldown = playerCombatStatsRuntime.AutoAttackIntervalSeconds;
            for (int index = 0; index < _attackTargets.Count; index++)
            {
                if (!IsRunning)
                {
                    break;
                }

                ICombatTarget target = _attackTargets[index];
                if (!target.IsActive || !target.IsRegistered ||
                    target.RunId != _runRequest.RunId ||
                    (_lastBasicHitAt.TryGetValue(target, out float lastHitAt) &&
                     _elapsedSeconds - lastHitAt < cooldown))
                {
                    continue;
                }

                if (ApplyBundle(target) && target.IsActive && IsRunning)
                {
                    _lastBasicHitAt[target] = _elapsedSeconds;
                }
            }

            return true;
        }

        private void AddAttackTarget(Collider2D collider)
        {
            if (collider == null)
            {
                return;
            }

            MonsterCombatTarget targetAdapter =
                collider.GetComponentInParent<MonsterCombatTarget>();
            if (targetAdapter != null &&
                targetAdapter is ICombatTarget target &&
                target.RunId == _runRequest.RunId &&
                target.IsActive &&
                target.IsRegistered &&
                _uniqueTargets.Add(target))
            {
                _attackTargets.Add(target);
            }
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
            if (!_isPrepared || _isRunning || !TraitCombatEffects.TryCreate(snapshots, _runRequest.Seed, out var effects))
                return false;
            ClearTraitExplosions();
            ClearTraitFlameZones();
            ClearTraitCircleBalls();
            _traitEffects = effects;
            // Apply run-long range bonuses before the first combat frame or entrance preview.
            playerCombatStatsRuntime.SetTraitRangeMultiplier(effects.CursorRangeMultiplier);
            _piggyPayments = 0;
            _piggyPaid.Clear();
            _piggyKills = 0;
            _piggyPayments = effects.PiggyBank?.Progress.PaidCount ?? 0;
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

        public bool TryApplyPetDamage(RunId runId, ICombatTarget target, long rawDamage)
            => TryApplyAbilityDamage(runId, target, rawDamage, petAttack: true);

        internal bool TryApplySkillDamageWithHitSound(RunId runId, ICombatTarget target, long rawDamage, SoundCue cue)
            => TryApplyAbilityDamage(runId, target, rawDamage, petAttack: false, hitSound: cue);

        internal bool TryApplyPetDamageWithHitSound(RunId runId, ICombatTarget target, long rawDamage, SoundCue cue)
            => TryApplyAbilityDamage(runId, target, rawDamage, petAttack: true, hitSound: cue);

        private bool TryApplyAbilityDamage(RunId runId, ICombatTarget target, long rawDamage,
            bool petAttack, SoundCue? hitSound = null)
        {
            return IsRunning && _elapsedSeconds < _durationSeconds &&
                   runId == _runRequest.RunId && target != null &&
                   target.RunId == runId && target.IsActive && target.IsRegistered &&
                   rawDamage > 0L &&
                   ApplyBundleWithHitSound(target, rawDamage, CombatDamageSource.Skill, petAttack, true, hitSound);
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
            _lastBasicHitAt.Clear();
            ResetAttackPath();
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
            _lastBasicHitAt.Clear();
            ResetAttackPath();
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
            if (_runRequest.Mode == RunMode.Boss && endReason != RunEndReason.BossDefeated)
            {
                settlementPolicy = RunSettlementPolicy.Discard;
                _garnetEarned = 0L;
                _experienceEarned = 0L;
                _resourceRewards.Clear();
                _relicAwards.Clear();
            }
            ResourceRewardSnapshot[] rewards = CreateResourceRewardsWithoutPiggy();
            long garnet = _garnetEarned;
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
                else if (!TryMergePiggyRewards(rewards, out rewards))
                {
                    endReason = RunEndReason.NumericOverflow;
                    settlementPolicy = RunSettlementPolicy.Discard;
                    rewards = Array.Empty<ResourceRewardSnapshot>();
                    garnet = 0L;
                    _experienceEarned = 0L;
                }
                else
                {
                    garnet = 0L;
                    foreach (var reward in rewards)
                        if (reward.CurrencyId == "gem.garnet") { garnet = reward.Amount; break; }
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
                settlementPolicy == RunSettlementPolicy.Eligible && _traitEffects?.PiggyBank != null
                    ? new PiggyBankProgressSnapshot(_piggyPayments) : null,
                luckyDiceRoll, settlementPolicy == RunSettlementPolicy.Eligible && luckyDiceSucceeded, luckyDiceMultiplier);
        }

        private bool ApplyBundle(ICombatTarget target, long skillDamage = 0L,
            CombatDamageSource source = CombatDamageSource.CursorAttack,
            bool isPetDamage = false,
            bool canTriggerKillExplosion = true)
            => ApplyBundleWithHitSound(target, skillDamage, source, isPetDamage, canTriggerKillExplosion, null);

        private bool ApplyBundleWithHitSound(ICombatTarget target, long skillDamage,
            CombatDamageSource source, bool isPetDamage, bool canTriggerKillExplosion, SoundCue? hitSound)
        {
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
            if (RewardResolved != null)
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

            if (killed)
            {
                _lastBasicHitAt.Remove(target);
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
                CompletionRequested?.Invoke(RunEndReason.DragonEggHatched);
                return true;
            }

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
            if (garnetReward > 0L || bonusAmount > 0L || !string.IsNullOrEmpty(carriedRelic) || experienceReward > 0L)
                NotifyKillReward(rewardPosition, hasRewardPosition, garnetReward, bonusId, bonusAmount, carriedRelic, experienceReward);
            if (normalMonsterKill && _traitEffects.PiggyBank.HasValue &&
                !TryAccumulatePiggyBank())
            {
                RequestAbort(RunEndReason.NumericOverflow);
                return true;
            }
            if (normalMonsterKill && canTriggerKillExplosion)
                QueueTraitExplosions(explosionPosition);
            RequestBossCompletion();
            return true;
        }

        private void CommitBossClearRewards(Vector3 position, bool hasPosition, string relic, bool doubleGems)
        {
            long garnet = 0;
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

        private void NotifyKillReward(Vector3 position, bool hasPosition, long garnet, string bonusId,
            long bonus, string relicAwardId = null, long experience = 0L)
        {
            try
            {
                RewardResolved?.Invoke(new CombatRewardResolved(_runRequest.RunId,
                    ++_rewardSequence, position, hasPosition, garnet, bonusId, bonus,
                    relicAwardId, experience));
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
                target.RunId != _runRequest.RunId || target.IsTraitChest ||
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
                if (selected != null)
                {
                    _relicCarrier = target;
                    target.CarryRelic(selected, _resolveRelicIcon?.Invoke(selected));
                }
                return;
            }

            float bonus = _relicModifiers.RelicDropChanceBonusPercent;
            float totalChance = SumEligibleRelicDropChance(_relicSnapshots, bonus);
            if (totalChance <= 0f || !PassesRelicDropRoll(_relicRandom.NextFloat(0f, 100f), Math.Min(100f, totalChance * _runRequest.RelicDropMultiplier)))
                return;
            string relic = SelectRelicDropCandidate(_relicSnapshots, _relicRandom.NextFloat(0f, totalChance), bonus);
            // A profile change during this run must not redistribute a removed relic's chance to the others.
            if (string.IsNullOrEmpty(relic) || _profileOwnsRelic?.Invoke(relic) == true) return;
            _relicCarrier = target;
            target.CarryRelic(relic, _resolveRelicIcon?.Invoke(relic));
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
                if (execute) scaled = monster.MaxHealth;
                else
                {
                    if (monster.MaxHealth < _relicModifiers.LowMaxHealthThreshold)
                        scaled *= 1d + _relicModifiers.LowMaxHealthDamagePercent / 100d;
                    if (_runRequest.Mode == RunMode.NormalField && !monster.HasTakenDamage &&
                        monster.CurrentHealth == monster.MaxHealth)
                        scaled *= 1d + _relicModifiers.FullHealthFirstHitDamagePercent / 100d;
                }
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
            if (_runRequest.Mode != RunMode.NormalField ||
                !(target is MonsterCombatTarget monster) ||
                monster.IsTraitChest ||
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

        private bool TryResolveGemReward(string currencyId, long amount,
            bool normalMonsterKill, bool doubleGems, out long resolvedAmount, string species = null)
        {
            resolvedAmount = amount;
            if (amount <= 0L || currencyId == null || !currencyId.StartsWith("gem.", StringComparison.Ordinal))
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
        public void ReadGrowthSample(string currency, out long raw, out long world, out long bank)
        {
            decimal value = 0;
            _growthBase?.TryGetValue(currency, out value);
            raw = (long)Math.Min(value, long.MaxValue);
            long adjusted = (long)Math.Min(value * (decimal)_runRequest.WorldGemstoneMultiplier, long.MaxValue);
            world = adjusted - raw;
            _piggyPaid.TryGetValue(currency, out bank);
        }
#endif
        private readonly Dictionary<string, long> _piggyPaid = new Dictionary<string, long>(StringComparer.Ordinal);
        private int _piggyKills;
        private int _piggyPayments;

        private bool TryAccumulatePiggyBank()
        {
            var bank = _traitEffects.PiggyBank.Value;
            if (_piggyPayments >= PiggyBankProgressSnapshot.Limit || ++_piggyKills < bank.KillThreshold) return true;
            foreach (var reward in bank.Rewards)
            {
                string id = reward.CurrencyId;
                if (!TryAddNonNegative(GetResourceEarned(id), reward.Amount, out _) ||
                    (id == "gem.garnet" && !TryAddNonNegative(_garnetEarned, reward.Amount, out _))) return false;
            }
            foreach (var reward in bank.Rewards)
            {
                TryRecordReward(reward.CurrencyId, reward.Amount);
                _piggyPaid[reward.CurrencyId] = (_piggyPaid.TryGetValue(reward.CurrencyId, out long old) ? old : 0L) + reward.Amount;
                if (reward.CurrencyId == "gem.garnet") _garnetEarned += reward.Amount;
            }
            _piggyKills = 0;
            ++_piggyPayments;
            PiggyBankPaid?.Invoke(_runRequest.RunId, bank.Rewards);
            return true;
        }

        private ResourceRewardSnapshot[] CreateResourceRewardsWithoutPiggy()
        {
            var rewards = new List<ResourceRewardSnapshot>(_resourceRewards.Count);
            foreach (var entry in _resourceRewards)
            {
                long amount = entry.Value - (_piggyPaid.TryGetValue(entry.Key, out long paid) ? paid : 0L);
                if (amount > 0) rewards.Add(new ResourceRewardSnapshot(entry.Key, amount));
            }
            return rewards.ToArray();
        }

        private bool TryMergePiggyRewards(ResourceRewardSnapshot[] original, out ResourceRewardSnapshot[] result)
        {
            var combined = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var item in original) combined.Add(item.CurrencyId, item.Amount);
            foreach (var item in _piggyPaid)
            {
                if (!TryAddNonNegative(combined.TryGetValue(item.Key, out long current) ? current : 0L, item.Value, out long total))
                { result = null; return false; }
                combined[item.Key] = total;
            }
            result = new ResourceRewardSnapshot[combined.Count];
            int i = 0;
            foreach (var entry in combined) result[i++] = new ResourceRewardSnapshot(entry.Key, entry.Value);
            return true;
        }

        private void RequestAbort(RunEndReason reason)
        {
            if (_abortRequested || !_isRunning)
            {
                return;
            }

            _abortRequested = true;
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
