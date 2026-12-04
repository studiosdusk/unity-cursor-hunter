using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// Normal-field spawner. It receives an immutable SpawnPlan rather than
    /// reading Data assets, then composes the shared root with each species visual.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MonsterSpawner : MonoBehaviour
    {
        [SerializeField] private CombatRunController combatRunController;
        [SerializeField] private Transform spawnedEnemyRoot;
        [SerializeField] private Camera worldCamera;
        [SerializeField, Tooltip("Shared combat root used by every monster species.")]
        private GameObject monsterRootPrefab;
        [SerializeField] private GameObject bossRootPrefab;
        private GameObject _runRootPrefab;
        private bool _bossRun;
        private MonsterCombatTarget _bossDeathVisual;
        public MonsterCombatTarget BossTarget
        {
            get
            {
                if (!_bossRun) return null;
                foreach (var target in _spawnedTargets)
                    if (target != null && !target.IsTraitObject) return target;
                return null;
            }
        }
        public bool IsBossDeathPlaying => _bossDeathVisual != null && _bossDeathVisual.gameObject.activeInHierarchy;
        [SerializeField] private float spawnPlaneZ;
        [SerializeField, Min(0f)] private float horizontalPadding = 0.02f;
        [SerializeField, Min(0f)] private float bottomPadding = 0.09f;
        [SerializeField, Min(0f)] private float topPadding = 0.15f;
        [SerializeField, Min(0.5f)] private float initialEntranceSeconds = 1f;
        private readonly List<MonsterSpawnPresentation> _initialPresentations = new List<MonsterSpawnPresentation>();
        private bool _preparingEntrance;
        private float _entranceClock;
        public bool IsInitialEntranceComplete => !_preparingEntrance;

        private readonly List<MonsterCombatTarget> _spawnedTargets =
            new List<MonsterCombatTarget>();

        private RunId _runId;
        private SpawnSnapshot _spawnSnapshot;
        private GameObject _spawnVisualPrefab;
        private SeededRandom _random;
        private SeededRandom _packRoundingRandom;
        private decimal _productionMultiplier;
        private readonly Dictionary<string, decimal> _packRemainders = new();
        private readonly Dictionary<string, int> _livingBySpecies = new();
        private readonly List<(string Id, double Rate, int Target, int Wave)> _spawnReserves = new();
        private bool _shareMonsterCapacity;
        private int _fairShareLimit;
        private bool _boostedWavesFit;
        private IReadOnlyList<SpawnPlanEntry> _entries;
        private float[] _nextSpawnTimes;
        private bool[] _enabledSpecies;
        private SpawnPlan _currentSpawnPlan;
        [SerializeField, Min(1)] private int globalAliveLimit = 80;
        private const int SpacedSpawnAttempts = 128;
        private bool _isSpawning;
        private bool _spawnFailureLogged;

        public SpawnPlan CurrentSpawnPlan => _currentSpawnPlan;

        public bool IsSpeciesEnabled(string monsterId)
        {
            if (_entries == null || _enabledSpecies == null) return false;
            for (int index = 0; index < _entries.Count; index++)
                if (_entries[index].Snapshot.MonsterId == monsterId) return _enabledSpecies[index];
            return false;
        }

        public int ActiveSpawnedCount { get; private set; }

        private void Awake()
        {
            if (combatRunController == null)
            {
                combatRunController = GetComponent<CombatRunController>();
            }

            if (combatRunController == null)
            {
                combatRunController = FindFirstObjectByType<CombatRunController>(
                    FindObjectsInactive.Include);
            }

            if (worldCamera == null)
            {
                worldCamera = Camera.main;
            }

            if (spawnedEnemyRoot == null)
            {
                Transform configuredRoot = transform.Find("SpawnedEnemies");
                spawnedEnemyRoot = configuredRoot != null
                    ? configuredRoot
                    : transform;
            }

            horizontalPadding = Mathf.Clamp01(horizontalPadding);
            bottomPadding = Mathf.Clamp01(bottomPadding);
            topPadding = Mathf.Clamp01(topPadding);
        }

        private void Update()
        {
            if (!_isSpawning || combatRunController == null)
            {
                return;
            }

            if (_preparingEntrance) return;

            if (!combatRunController.IsRunActive)
            {
                _isSpawning = false;
                return;
            }

            if (combatRunController.IsPaused)
            {
                return;
            }

            if (_bossRun) return; // One boss per attempt, never respawn it.
            float elapsedSeconds = combatRunController.ElapsedSeconds;
            bool hadSpawnOpportunity = false;
            // Bounded work: at most one spawn opportunity per species per frame.
            for (int i = 0; i < _entries.Count; i++)
            {
                if (!_enabledSpecies[i]) continue;
                if (elapsedSeconds < _nextSpawnTimes[i]) continue;
                hadSpawnOpportunity = true;
                _spawnSnapshot = _entries[i].Snapshot;
                _spawnVisualPrefab = _entries[i].VisualPrefab;
                if (ActiveSpawnedCount < globalAliveLimit && !SpawnPack(out _))
                {
                    _isSpawning = false;
                    return;
                }
                _nextSpawnTimes[i] = elapsedSeconds + _spawnSnapshot.SpawnIntervalSeconds;
            }
            if (hadSpawnOpportunity && _spawnedTargets.Count > ActiveSpawnedCount)
                _spawnedTargets.RemoveAll(target => target == null);
        }

        public SpawnStartResult StartRun(
            RunRequest request,
            SpawnPlan spawnPlan)
        {
            return StartRun(request, spawnPlan, null);
        }

        public SpawnStartResult StartRun(
            RunRequest request,
            SpawnPlan spawnPlan,
            IReadOnlyList<string> enabledMonsterIds,
            bool prepareEntrance = false)
        {
            if (_isSpawning || _spawnedTargets.Count > 0)
            {
                Debug.LogWarning(
                    "MonsterSpawner cannot start while a previous spawn set is active.",
                    this);
                return new SpawnStartResult(
                    SpawnStartStatus.AlreadyRunning,
                    "MonsterSpawner already owns an active spawn set.");
            }

            if (!request.IsValid ||
                spawnPlan == null ||
                !spawnPlan.HasEntries ||
                !spawnPlan.Entries[0].HasValidSnapshot)
            {
                return new SpawnStartResult(
                    SpawnStartStatus.InvalidRequest,
                    "RunRequest or SpawnPlan is invalid.");
            }

            _bossRun = request.Mode == RunMode.Boss;
            _runRootPrefab = _bossRun && bossRootPrefab != null ? bossRootPrefab : monsterRootPrefab;
            if (_bossRun && (spawnPlan.Entries.Count != 1 || spawnPlan.Entries[0].Snapshot.PackSize != 1 ||
                spawnPlan.Entries[0].Snapshot.MonsterId != request.BossId))
                return new SpawnStartResult(SpawnStartStatus.InvalidRequest, "Boss runs require exactly one matching boss.");
            if (!HasValidMonsterRootPrefab(out string rootError))
            {
                return new SpawnStartResult(
                    monsterRootPrefab == null
                        ? SpawnStartStatus.MissingPrefab
                        : SpawnStartStatus.InvalidRequest,
                    rootError);
            }

            if (!TryValidatePlan(spawnPlan, enabledMonsterIds,
                    out bool[] enabledSpecies, out string planError))
            {
                SpawnStartStatus status = SpawnStartStatus.InvalidRequest;
                foreach (SpawnPlanEntry entry in spawnPlan.Entries)
                    if (!entry.HasVisualPrefab) status = SpawnStartStatus.MissingPrefab;
                return new SpawnStartResult(status, planError);
            }
            bool anyEnabled = false;
            for (int index = 0; index < enabledSpecies.Length; index++)
                anyEnabled |= enabledSpecies[index];
            if (!anyEnabled)
            {
                return new SpawnStartResult(SpawnStartStatus.InvalidRequest,
                    "At least one monster species must be enabled to start a run.");
            }

            if (combatRunController == null)
            {
                Debug.LogWarning("MonsterSpawner requires a CombatRunController.", this);
                return new SpawnStartResult(
                    SpawnStartStatus.InvalidRequest,
                    "MonsterSpawner requires a CombatRunController.");
            }

            ClearBossDeathVisual();
            _runId = request.RunId;
            globalAliveLimit = spawnPlan.GlobalAliveLimit;
            _entries = spawnPlan.Entries;
            _currentSpawnPlan = spawnPlan;
            _enabledSpecies = enabledSpecies;
            _nextSpawnTimes = new float[_entries.Count];
            _random = new SeededRandom(request.Seed);
            _productionMultiplier = System.Math.Min((decimal)request.WorldMonsterProductionMultiplier, int.MaxValue);
            _shareMonsterCapacity = request.ShareMonsterCapacity;
            _packRemainders.Clear();
            _packRoundingRandom = new SeededRandom(request.Seed ^ 0x5041434BUL);
            RefreshSpawnLimits();
            _spawnFailureLogged = false;
            _isSpawning = true;
            _preparingEntrance = prepareEntrance;
            _entranceClock = 0f;
            _initialPresentations.Clear();
            for (int i = 0; i < _entries.Count; i++)
            {
                _nextSpawnTimes[i] = _entries[i].Snapshot.SpawnIntervalSeconds;
                if (!_enabledSpecies[i]) continue;
                _spawnSnapshot = _entries[i].Snapshot;
                _spawnVisualPrefab = _entries[i].VisualPrefab;
                if (!SpawnPack(out SpawnStartStatus failureStatus))
                {
                    StopRun();
                    return new SpawnStartResult(failureStatus, "Initial monster pack failed.");
                }
                _nextSpawnTimes[i] = _spawnSnapshot.SpawnIntervalSeconds;
            }
            if (prepareEntrance)
            {
                // Presentation order uses a separate stream so gameplay positions and behavior seeds stay unchanged.
                var order = new SeededRandom(request.Seed ^ 0x535041574EUL);
                for (int i = _initialPresentations.Count - 1; i > 0; i--)
                {
                    int other = (int)(order.NextUInt64() % (ulong)(i + 1));
                    MonsterSpawnPresentation swap = _initialPresentations[i];
                    _initialPresentations[i] = _initialPresentations[other];
                    _initialPresentations[other] = swap;
                }
                float spread = Mathf.Max(0f, initialEntranceSeconds - 0.1f - MonsterSpawnPresentation.PopupSeconds);
                for (int i = 0; i < _initialPresentations.Count; i++)
                    _initialPresentations[i].ScheduleInitial(0.1f +
                        (_initialPresentations.Count > 1 ? spread * i / (_initialPresentations.Count - 1) : 0f));
            }
            return new SpawnStartResult(SpawnStartStatus.Started, "All monster packs prepared.");
        }

        /// <summary>Spawns non-respawning trait chests with the shared monster root and authored monster data.</summary>
        public bool SpawnTraitChests(SpawnPlanEntry entry, int count, ulong seed) =>
            SpawnTraitObjects(entry, count, seed, 0f, false);

        /// <summary>
        /// Spawns non-respawning trait bombs at random spots at least the given distance apart.
        /// A bomb with no such spot left is skipped.
        /// </summary>
        public bool SpawnTraitBombs(SpawnPlanEntry entry, int count, float minSpacing, ulong seed) =>
            SpawnTraitObjects(entry, count, seed, minSpacing, true);

        private bool SpawnTraitObjects(SpawnPlanEntry entry, int count, ulong seed, float minSpacing, bool bombs)
        {
            if (!_isSpawning || !_runId.IsValid || !entry.HasValidSnapshot || !entry.HasVisualPrefab ||
                monsterRootPrefab == null || count < 1 || count > TreasureChestTraitSnapshot.MaximumChestCount) return false;
            foreach (var existing in _entries)
                if (existing.Snapshot.MonsterId == entry.Snapshot.MonsterId) return false;

            SpawnSnapshot previousSnapshot = _spawnSnapshot;
            GameObject previousVisual = _spawnVisualPrefab, previousRoot = _runRootPrefab;
            SeededRandom previousRandom = _random;
            int first = _spawnedTargets.Count;
            bool success = false;
            try
            {
                _spawnSnapshot = entry.Snapshot;
                _spawnVisualPrefab = entry.VisualPrefab;
                _runRootPrefab = monsterRootPrefab;
                _random = new SeededRandom(seed);
                for (int i = 0; i < count; i++)
                {
                    if (!TryGetSpawnPosition(out Vector3 position)) return false;
                    if (minSpacing > 0f)
                    {
                        for (int attempt = 1; attempt < SpacedSpawnAttempts && !IsApart(position, first, minSpacing); attempt++)
                            if (!TryGetSpawnPosition(out position)) return false;
                        if (!IsApart(position, first, minSpacing)) continue;
                    }
                    if (!TryInstantiateSpawnPrefab(position, out GameObject instance))
                        return false;
                    if (!TryInitializeTarget(instance, out MonsterCombatTarget target, isTraitChest: true))
                    {
                        if (target != null) target.Unregister();
                        if (instance != null) Destroy(instance);
                        return false;
                    }
                    if (bombs) target.MarkAsTraitBomb();
                    else target.MarkAsTraitChest();
                    Transform pivot = target.transform.Find("VisualRoot/SpawnPopup");
                    var presentation = target.gameObject.AddComponent<MonsterSpawnPresentation>();
                    presentation.Play(pivot, target, combatRunController, _preparingEntrance, _preparingEntrance ? .1f : 0f);
                    if (_preparingEntrance) _initialPresentations.Add(presentation);
                    _spawnedTargets.Add(target);
                }
                success = true;
                return true;
            }
            finally
            {
                if (!success) RollbackPack(first);
                _spawnSnapshot = previousSnapshot;
                _spawnVisualPrefab = previousVisual;
                _runRootPrefab = previousRoot;
                _random = previousRandom;
            }
        }

        private bool IsApart(Vector3 position, int firstTargetIndex, float spacing)
        {
            for (int i = firstTargetIndex; i < _spawnedTargets.Count; i++)
                if (_spawnedTargets[i] != null &&
                    ((Vector2)(_spawnedTargets[i].transform.position - position)).sqrMagnitude < spacing * spacing)
                    return false;
            return true;
        }

        public void AdvanceInitialEntrance(float seconds)
        {
            if (!_preparingEntrance || seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            _entranceClock += seconds;
            foreach (MonsterSpawnPresentation presentation in _initialPresentations)
                if (presentation != null) presentation.Advance(seconds);
            if (_entranceClock < initialEntranceSeconds) return;
            // Clamp the last popup to its exact authored scale even at a floating-point boundary.
            foreach (MonsterSpawnPresentation presentation in _initialPresentations)
                if (presentation != null && !presentation.IsFinished) presentation.Advance(MonsterSpawnPresentation.PopupSeconds);
            _initialPresentations.Clear();
            _preparingEntrance = false;
        }

        /// <summary>Applies the complete candidate plan without restarting or reseeding this run.</summary>
        public bool TryApplyBalance(
            SpawnPlan plan,
            IReadOnlyList<string> enabledMonsterIds,
            out string error)
        {
            if (!TryPrepareBalance(plan, enabledMonsterIds, out bool[] enabledSpecies,
                    out Dictionary<string, int> candidateIndices, out Bounds[] bounds, out error))
                return false;

            float elapsed = combatRunController.ElapsedSeconds;
            var nextSpawnTimes = new float[plan.Entries.Count];
            for (int index = 0; index < plan.Entries.Count; index++)
                nextSpawnTimes[index] = elapsed + plan.Entries[index].Snapshot.SpawnIntervalSeconds;
            for (int previousIndex = 0; previousIndex < _entries.Count; previousIndex++)
            {
                int candidateIndex = candidateIndices[_entries[previousIndex].Snapshot.MonsterId];
                if (!_enabledSpecies[previousIndex] || !enabledSpecies[candidateIndex]) continue;
                float remainingRatio = Mathf.Clamp01(
                    (_nextSpawnTimes[previousIndex] - elapsed) /
                    _entries[previousIndex].Snapshot.SpawnIntervalSeconds);
                nextSpawnTimes[candidateIndex] = elapsed + remainingRatio *
                    plan.Entries[candidateIndex].Snapshot.SpawnIntervalSeconds;
            }

            // Validation has finished for every entry and body before any combat state changes.
            foreach (MonsterCombatTarget target in _spawnedTargets)
            {
                if (target == null || target.IsDead || target.IsTraitObject) continue;
                int index = candidateIndices[target.MonsterId];
                target.TryApplyBalance(combatRunController.ApplyRelicMonsterHealth(plan.Entries[index].Snapshot), bounds[index], out _);
            }
            globalAliveLimit = plan.GlobalAliveLimit;
            _currentSpawnPlan = plan;
            _entries = plan.Entries;
            _enabledSpecies = enabledSpecies;
            _nextSpawnTimes = nextSpawnTimes;
            RefreshSpawnLimits();
            error = string.Empty;
            return true;
        }

        public bool CanApplyBalance(
            SpawnPlan plan,
            IReadOnlyList<string> enabledMonsterIds,
            out string error)
        {
            return TryPrepareBalance(plan, enabledMonsterIds, out _, out _, out _, out error);
        }

        private bool TryPrepareBalance(
            SpawnPlan plan,
            IReadOnlyList<string> enabledMonsterIds,
            out bool[] enabledSpecies,
            out Dictionary<string, int> candidateIndices,
            out Bounds[] bounds,
            out string error)
        {
            enabledSpecies = null;
            candidateIndices = null;
            bounds = null;
            if (!_isSpawning || _entries == null || combatRunController == null ||
                !combatRunController.IsRunActive)
            {
                error = "실행 중인 몬스터 전투가 없습니다.";
                return false;
            }
            if (!TryValidatePlan(plan, enabledMonsterIds, out enabledSpecies, out error))
                return false;
            if (_bossRun && (plan.Entries.Count != 1 || plan.GlobalAliveLimit != 1 ||
                plan.Entries[0].Snapshot.MonsterId != _entries[0].Snapshot.MonsterId ||
                plan.Entries[0].Snapshot.PackSize != 1 || plan.Entries[0].Snapshot.AliveLimit != 1 ||
                !enabledSpecies[0]))
            {
                error = "보스 전투는 현재 보스 한 마리를 유지해야 합니다.";
                return false;
            }

            candidateIndices = new Dictionary<string, int>(System.StringComparer.Ordinal);
            bounds = new Bounds[plan.Entries.Count];
            for (int index = 0; index < plan.Entries.Count; index++)
            {
                SpawnSnapshot snapshot = plan.Entries[index].Snapshot;
                candidateIndices.Add(snapshot.MonsterId, index);
                if (!TryGetMovementBounds(snapshot, out bounds[index]))
                {
                    error = snapshot.MonsterId + ": 피격 영역이 전투 필드보다 크거나 카메라가 없습니다.";
                    return false;
                }
            }
            foreach (SpawnPlanEntry previousEntry in _entries)
            {
                if (!candidateIndices.ContainsKey(previousEntry.Snapshot.MonsterId))
                {
                    error = "기존 종을 삭제하지 말고 생성 사용 여부를 꺼 주세요.";
                    return false;
                }
            }
            foreach (MonsterCombatTarget target in _spawnedTargets)
            {
                if (target == null || target.IsDead || target.IsTraitObject) continue;
                if (!candidateIndices.TryGetValue(target.MonsterId, out int candidateIndex))
                {
                    error = target.MonsterId + ": 현재 개체의 종이 생성 계획에 없습니다.";
                    return false;
                }
                if (!target.CanApplyBalance(plan.Entries[candidateIndex].Snapshot, out error)) return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool TryValidatePlan(
            SpawnPlan plan,
            IReadOnlyList<string> enabledMonsterIds,
            out bool[] enabledSpecies,
            out string error)
        {
            enabledSpecies = null;
            error = string.Empty;
            if (plan == null || !plan.HasEntries)
            {
                error = "몬스터 생성 계획이 없습니다.";
                return false;
            }
            var knownIds = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (SpawnPlanEntry entry in plan.Entries)
            {
                if (!entry.HasValidSnapshot || !entry.HasVisualPrefab ||
                    !knownIds.Add(entry.Snapshot.MonsterId))
                {
                    error = "각 몬스터에는 고유 ID, 유효한 전투값과 외형 프리팹이 필요합니다.";
                    return false;
                }
            }
            HashSet<string> enabledIds = null;
            if (enabledMonsterIds != null)
            {
                enabledIds = new HashSet<string>(System.StringComparer.Ordinal);
                foreach (string id in enabledMonsterIds)
                {
                    if (string.IsNullOrWhiteSpace(id) || !knownIds.Contains(id) || !enabledIds.Add(id))
                    {
                        error = "생성 사용 목록에 알 수 없거나 중복된 몬스터 ID가 있습니다.";
                        return false;
                    }
                }
            }
            enabledSpecies = new bool[plan.Entries.Count];
            for (int index = 0; index < plan.Entries.Count; index++)
                enabledSpecies[index] = enabledIds == null ||
                    enabledIds.Contains(plan.Entries[index].Snapshot.MonsterId);
            return true;
        }

        private bool HasValidMonsterRootPrefab(out string error)
        {
            error = string.Empty;
            if ((_runRootPrefab != null ? _runRootPrefab : monsterRootPrefab) == null)
            {
                error = "MonsterSpawner requires the shared MonsterRoot prefab.";
                return false;
            }

            Transform root = (_runRootPrefab != null ? _runRootPrefab : monsterRootPrefab).transform;
            Transform hitArea = root.Find("HitArea");
            Transform healthBarAnchor = root.Find("HealthBarAnchor");
            if (root.GetComponent<MonsterCombatTarget>() == null ||
                root.GetComponent<MonsterBehaviorController>() == null ||
                root.Find("VisualRoot") == null ||
                hitArea == null || hitArea.GetComponent<BoxCollider2D>() == null ||
                healthBarAnchor == null ||
                healthBarAnchor.GetComponent<MonsterHealthBarView>() == null)
            {
                error = "MonsterRoot must contain MonsterCombatTarget, " +
                        "MonsterBehaviorController, HitArea/BoxCollider2D, " +
                        "HealthBarAnchor/MonsterHealthBarView, " +
                        "and VisualRoot direct children.";
                return false;
            }

            return true;
        }

        public void StopRun() => StopRun(false);

        public void StopRun(bool finishBossDeathAnimation)
        {
            _isSpawning = false;
            _preparingEntrance = false;
            _initialPresentations.Clear();
            ClearBossDeathVisual();

            for (int index = _spawnedTargets.Count - 1; index >= 0; index--)
            {
                MonsterCombatTarget target = _spawnedTargets[index];
                if (target == null)
                {
                    continue;
                }

                if (finishBossDeathAnimation && _bossRun && !target.IsTraitObject && target.TryContinueDeathAfterRun(_runId))
                {
                    _bossDeathVisual = target;
                    continue;
                }
                target.Unregister();
                Destroy(target.gameObject);
            }

            _spawnedTargets.Clear();
            _livingBySpecies.Clear();
            ActiveSpawnedCount = 0;
            _spawnReserves.Clear();
            _packRemainders.Clear();
            _runId = default;
            _spawnVisualPrefab = null;
            _entries = null;
            _nextSpawnTimes = null;
            _enabledSpecies = null;
            _currentSpawnPlan = null;
        }

        private void ClearBossDeathVisual()
        {
            if (_bossDeathVisual == null) return;
            _bossDeathVisual.Unregister();
            Destroy(_bossDeathVisual.gameObject);
            _bossDeathVisual = null;
        }

        private int GetWaveSize(SpawnSnapshot species, int capacity)
        {
            if (_productionMultiplier == 1m) return Mathf.Min(species.PackSize, capacity);
            decimal quota = species.PackSize * _productionMultiplier;
            if (quota != decimal.Truncate(quota))
            {
                // A seeded starting fraction gives short hunts their share of bonus spawns.
                // Carry it per species so research or a different spawn order cannot discard it.
                if (!_packRemainders.TryGetValue(species.MonsterId, out decimal remainder))
                    remainder = (_packRoundingRandom.NextUInt64() % 1000000UL) / 1000000m;
                quota += remainder;
                _packRemainders[species.MonsterId] = quota - decimal.Floor(quota);
            }
            return (int)System.Math.Min(quota, capacity);
        }

        private bool SpawnPack(out SpawnStartStatus failureStatus)
        {
            failureStatus = SpawnStartStatus.Started;

            int waveSize = GetWaveSize(_spawnSnapshot, _spawnSnapshot.AliveLimit);
            int spawnCount = Mathf.Min(waveSize, AvailableSpawnSlots(_spawnSnapshot, waveSize));
            int firstNewTargetIndex = _spawnedTargets.Count;

            for (int index = 0; index < spawnCount; index++)
            {
                if (!TryGetSpawnPosition(out Vector3 spawnPosition))
                {
                    LogSpawnFailure(
                        "MonsterSpawner could not find a valid spawn position.");
                    failureStatus = SpawnStartStatus.NoSpawnPosition;
                    RollbackPack(firstNewTargetIndex);
                    return false;
                }

                if (!TryInstantiateSpawnPrefab(
                        spawnPosition,
                        out GameObject instance))
                {
                    failureStatus = SpawnStartStatus.InitialSpawnFailed;
                    RollbackPack(firstNewTargetIndex);
                    return false;
                }

                if (!TryInitializeTarget(
                        instance,
                        out MonsterCombatTarget target))
                {
                    failureStatus = SpawnStartStatus.InitialSpawnFailed;
                    if (target != null)
                    {
                        target.Unregister();
                    }

                    if (instance != null)
                    {
                        Destroy(instance);
                    }

                    RollbackPack(firstNewTargetIndex);
                    return false;
                }

                combatRunController.AssignSpawnRelic(target);
                Transform pivot = target.transform.Find("VisualRoot/SpawnPopup");
                MonsterSpawnPresentation presentation = target.gameObject.AddComponent<MonsterSpawnPresentation>();
                presentation.Play(pivot, target, combatRunController, _preparingEntrance,
                    _preparingEntrance ? 0.1f : 0f);
                if (_preparingEntrance) _initialPresentations.Add(presentation);
                _spawnedTargets.Add(target);
                target.SpawnOwner = this;
                AddLivingMonster(target.MonsterId);
            }

            return spawnCount == 0 ||
                   _spawnedTargets.Count - firstNewTargetIndex == spawnCount;
        }

        private void RefreshSpawnLimits()
        {
            _spawnReserves.Clear();
            int count = 0;
            long oneWaveOfEach = 0;
            double totalRate = 0;
            for (int index = 0; index < _enabledSpecies.Length; index++)
            {
                if (!_enabledSpecies[index]) continue;
                count++;
                var species = _entries[index].Snapshot;
                totalRate += species.PackSize / (double)species.SpawnIntervalSeconds;
                decimal wave = decimal.Ceiling(species.PackSize * _productionMultiplier);
                oneWaveOfEach += (int)System.Math.Min(wave, species.AliveLimit);
            }
            _fairShareLimit = Mathf.CeilToInt(globalAliveLimit / (float)Mathf.Max(1, count));
            // Allow one whole boosted pack when the field can fit a wave of every species.
            _boostedWavesFit = _productionMultiplier > 1m && oneWaveOfEach <= globalAliveLimit;
            if (!_shareMonsterCapacity || count == 0) return;

            int minimum = globalAliveLimit >= count ? 1 : 0;
            int remaining = globalAliveLimit - minimum * count;
            for (int index = 0; index < _entries.Count; index++)
            {
                if (!_enabledSpecies[index]) continue;
                var species = _entries[index].Snapshot;
                double rate = species.PackSize / (double)species.SpawnIntervalSeconds;
                int target = Mathf.Min(species.AliveLimit, minimum + (int)(remaining * rate / totalRate));
                int wave = (int)System.Math.Min(species.AliveLimit, decimal.Ceiling(species.PackSize * _productionMultiplier));
                _spawnReserves.Add((species.MonsterId, rate, target, wave));
            }
            // When only a few slots are left, serve the least frequently produced species first.
            _spawnReserves.Sort((a, b) => a.Rate == b.Rate
                ? string.CompareOrdinal(a.Id, b.Id) : a.Rate.CompareTo(b.Rate));
        }

        private int AvailableSpawnSlots(SpawnSnapshot species, int waveSize)
        {
            int free = globalAliveLimit - ActiveSpawnedCount;
            if (free <= 0) return 0;
            int speciesLimit = species.AliveLimit;
            if (_shareMonsterCapacity)
            {
                // Protect at most the next pack of each underrepresented species.
                // Everything else is available to whichever species is due now.
                int reservedForThisSpecies = 0;
                foreach (var reserve in _spawnReserves)
                {
                    int deficit = Mathf.Max(0, reserve.Target - LivingCount(reserve.Id));
                    int held = System.Math.Min(free, System.Math.Min(reserve.Wave, deficit));
                    free -= held;
                    if (reserve.Id == species.MonsterId) reservedForThisSpecies = held;
                    if (free == 0) break;
                }
                free += reservedForThisSpecies;
            }
            else
            {
                int share = _boostedWavesFit ? Mathf.Max(_fairShareLimit, waveSize) : _fairShareLimit;
                speciesLimit = Mathf.Min(speciesLimit, share);
            }
            return Mathf.Min(free, Mathf.Max(0, speciesLimit - LivingCount(species.MonsterId)));
        }

        private int LivingCount(string monsterId) =>
            _livingBySpecies.TryGetValue(monsterId, out int count) ? count : 0;

        private void AddLivingMonster(string monsterId)
        {
            _livingBySpecies[monsterId] = LivingCount(monsterId) + 1;
            ActiveSpawnedCount++;
        }

        internal void ReleaseLivingMonster(RunId runId, string monsterId)
        {
            if (runId != _runId) return;
            _livingBySpecies[monsterId]--;
            ActiveSpawnedCount--;
        }

        internal bool TryReserveRevival(RunId runId, string monsterId)
        {
            if (!_isSpawning || runId != _runId || ActiveSpawnedCount >= globalAliveLimit) return false;
            for (int i = 0; i < _entries.Count; i++)
            {
                var species = _entries[i].Snapshot;
                if (species.MonsterId != monsterId || !_enabledSpecies[i]) continue;
                if (AvailableSpawnSlots(species, 1) == 0) return false;
                AddLivingMonster(monsterId);
                return true;
            }
            return false;
        }

        private bool TryInitializeTarget(
            GameObject instance,
            out MonsterCombatTarget target,
            bool isTraitChest = false)
        {
            target = null;

            try
            {
                target = instance.GetComponent<MonsterCombatTarget>();
                if (target == null)
                {
                    target = instance.AddComponent<MonsterCombatTarget>();
                }

                SpawnSnapshot snapshot = isTraitChest ? _spawnSnapshot : combatRunController.ApplyRelicMonsterHealth(_spawnSnapshot);
                target.SetBattlefield(combatRunController.Battlefield);
                target.Initialize(snapshot, _runId);
                if (!target.IsActive)
                {
                    return false;
                }

                target.ConfigureVisualSorting(worldCamera);

                if (target.EnsureCombatCollider() == null ||
                    !TryGetMovementBounds(out Bounds movementBounds))
                {
                    return false;
                }

                return target.ConfigureMovement(
                    snapshot,
                    combatRunController,
                    movementBounds,
                    _random.NextUInt64());
            }
            catch (System.Exception exception)
            {
                LogSpawnFailure(
                    $"MonsterSpawner failed to initialize a spawned target. " +
                    $"{exception.GetType().Name}: {exception.Message}");
                return false;
            }
        }

        private void RollbackPack(int firstNewTargetIndex)
        {
            for (int index = _spawnedTargets.Count - 1;
                 index >= firstNewTargetIndex;
                 index--)
            {
                MonsterCombatTarget target = _spawnedTargets[index];
                if (target == null)
                {
                    _spawnedTargets.RemoveAt(index);
                    continue;
                }

                target.Unregister();
                Destroy(target.gameObject);

                _spawnedTargets.RemoveAt(index);
            }
        }

        private bool TryInstantiateSpawnPrefab(
            Vector3 spawnPosition,
            out GameObject instance)
        {
            instance = null;

            if (_runRootPrefab == null || _spawnVisualPrefab == null)
            {
                LogSpawnFailure(
                    "MonsterSpawner requires both the shared MonsterRoot and a species visual prefab.");
                return false;
            }

            try
            {
                Transform cloneTransform = UnityEngine.Object.Instantiate(
                    _runRootPrefab.transform,
                    spawnPosition,
                    Quaternion.identity,
                    spawnedEnemyRoot);
                instance = cloneTransform != null
                    ? cloneTransform.gameObject
                    : null;

                if (instance == null)
                {
                    LogSpawnFailure(
                        "MonsterSpawner could not resolve the shared MonsterRoot clone.");
                    return false;
                }

                Transform visualRoot = instance.transform.Find("VisualRoot");
                if (visualRoot == null)
                {
                    LogSpawnFailure(
                        "The shared MonsterRoot prefab must contain a direct child named VisualRoot.");
                    Destroy(instance);
                    instance = null;
                    return false;
                }

                Transform spawnPivot = new GameObject("SpawnPopup").transform;
                spawnPivot.SetParent(visualRoot, false);
                Transform visualClone = UnityEngine.Object.Instantiate(
                    _spawnVisualPrefab.transform,
                    spawnPivot,
                    false);
                if (visualClone == null)
                {
                    LogSpawnFailure(
                        $"MonsterSpawner could not create visual '{_spawnVisualPrefab.name}'.");
                    Destroy(instance);
                    instance = null;
                    return false;
                }

                visualClone.name = _spawnVisualPrefab.name;
                visualClone.localPosition = Vector3.zero;
                visualClone.localRotation = Quaternion.identity;
                visualClone.localScale = _spawnVisualPrefab.transform.localScale;
                visualClone.gameObject.SetActive(true);

                // Supplier prefabs are visual-only under the shared root.
                // Hit testing belongs to MonsterRoot/HitArea so vendor collider
                // shapes cannot change combat reach from one species to another.
                Collider2D[] visualColliders =
                    visualClone.GetComponentsInChildren<Collider2D>(true);
                foreach (Collider2D visualCollider in visualColliders)
                {
                    if (visualCollider != null)
                    {
                        visualCollider.enabled = false;
                    }
                }
            }
            catch (System.Exception exception)
            {
                LogSpawnFailure(
                    $"MonsterSpawner failed to instantiate the shared MonsterRoot or " +
                    $"visual '{_spawnVisualPrefab.name}'. " +
                    $"{exception.GetType().Name}: {exception.Message}");
                if (instance != null)
                {
                    Destroy(instance);
                    instance = null;
                }
                return false;
            }

            instance.SetActive(true);
            return true;
        }

        private void LogSpawnFailure(string message)
        {
            if (_spawnFailureLogged)
            {
                return;
            }

            _spawnFailureLogged = true;
            Debug.LogError(message, this);
        }

        private bool TryGetSpawnPosition(out Vector3 spawnPosition)
        {
            BattlefieldArea field = combatRunController != null ? combatRunController.Battlefield : null;
            if (field != null)
            {
                float inset = field.MonsterInset(_spawnSnapshot);
                Vector2 point = field.Sample(_random.NextFloat(0f, 1f), _random.NextFloat(0f, 1f), inset);
                spawnPosition = new Vector3(point.x, point.y, spawnPlaneZ);
                return field.Fits(inset);
            }
            if (worldCamera == null)
            {
                spawnPosition = Vector3.zero;
                return false;
            }

            float minX = Mathf.Clamp01(horizontalPadding);
            float maxX = Mathf.Clamp01(1f - horizontalPadding);
            float minY = Mathf.Clamp01(bottomPadding);
            float maxY = Mathf.Clamp01(1f - topPadding);

            if (minX >= maxX || minY >= maxY)
            {
                spawnPosition = Vector3.zero;
                return false;
            }

            float cameraDistance = Mathf.Abs(
                spawnPlaneZ - worldCamera.transform.position.z);
            Vector3 viewportPosition = new Vector3(
                _random.NextFloat(minX, maxX),
                _random.NextFloat(minY, maxY),
                cameraDistance);

            spawnPosition = worldCamera.ViewportToWorldPoint(viewportPosition);
            spawnPosition.z = spawnPlaneZ;
            return true;
        }

        private bool TryGetMovementBounds(out Bounds movementBounds)
        {
            return TryGetMovementBounds(_spawnSnapshot, out movementBounds);
        }

        private bool TryGetMovementBounds(SpawnSnapshot snapshot, out Bounds movementBounds)
        {
            movementBounds = default;
            BattlefieldArea field = combatRunController != null ? combatRunController.Battlefield : null;
            if (field != null)
            {
                Rect area = field.WorldBounds;
                movementBounds = new Bounds(new Vector3(area.center.x, area.center.y, spawnPlaneZ),
                    new Vector3(area.width, area.height, 0f));
                return field.Fits(field.MonsterInset(snapshot));
            }
            if (worldCamera == null)
            {
                return false;
            }

            float minX = Mathf.Clamp01(horizontalPadding);
            float maxX = Mathf.Clamp01(1f - horizontalPadding);
            float minY = Mathf.Clamp01(bottomPadding);
            float maxY = Mathf.Clamp01(1f - topPadding);
            if (minX >= maxX || minY >= maxY)
            {
                return false;
            }

            float cameraDistance = Mathf.Abs(
                spawnPlaneZ - worldCamera.transform.position.z);
            Vector3 bottomLeft = worldCamera.ViewportToWorldPoint(
                new Vector3(minX, minY, cameraDistance));
            Vector3 topRight = worldCamera.ViewportToWorldPoint(
                new Vector3(maxX, maxY, cameraDistance));
            float worldMinX = Mathf.Min(bottomLeft.x, topRight.x);
            float worldMaxX = Mathf.Max(bottomLeft.x, topRight.x);
            float worldMinY = Mathf.Min(bottomLeft.y, topRight.y);
            float worldMaxY = Mathf.Max(bottomLeft.y, topRight.y);
            worldMinX += snapshot.HitAreaWidth * 0.5f;
            worldMaxX -= snapshot.HitAreaWidth * 0.5f;
            worldMinY += snapshot.HitAreaHeight * 0.5f;
            worldMaxY -= snapshot.HitAreaHeight * 0.5f;
            if (worldMaxX <= worldMinX || worldMaxY <= worldMinY)
            {
                return false;
            }

            movementBounds = new Bounds(
                new Vector3(
                    (worldMinX + worldMaxX) * 0.5f,
                    (worldMinY + worldMaxY) * 0.5f,
                    spawnPlaneZ),
                new Vector3(
                    worldMaxX - worldMinX,
                    worldMaxY - worldMinY,
                    0f));
            return worldMaxX > worldMinX && worldMaxY > worldMinY;
        }

        private void OnDisable()
        {
            StopRun();
        }
    }
}
