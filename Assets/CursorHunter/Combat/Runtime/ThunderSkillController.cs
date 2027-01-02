using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    [Serializable]
    internal sealed class ThunderVisualSettings
    {
        [Header("번개 줄기")]
        [Range(0.5f, 3f), InspectorName("가로 두께 배율")] public float boltWidth = 1.8f;
        [Range(0f, 20f), InspectorName("동시 낙뢰 최대 기울기 (도)")] public float boltSpread = 9f;
        [Min(0.01f), InspectorName("줄기 지속 시간 (초)"), Tooltip("발동부터 계산하며 최소 타격 시점까지 표시합니다.")]
        public float boltSeconds = 0.45f;
        [InspectorName("중심색")] public Color coreColor = Color.white;
        [InspectorName("외곽색")] public Color edgeColor = new Color(0.04f, 0.68f, 1f);

        [Header("타격 섬광")]
        [Range(0f, 2f), InspectorName("섬광 크기 배율")] public float flashScale = 1.15f;
        [Min(0.01f), InspectorName("섬광 지속 시간 (초)")] public float flashSeconds = 0.25f;

        [Header("지면 충격파")]
        [Range(0f, 2f), InspectorName("충격파 반경 배율"), Tooltip("1이면 실제 광역 피해 반경까지 퍼집니다. 피해 판정에는 영향을 주지 않습니다.")]
        public float waveScale = 1f;
        [Min(0.01f), InspectorName("확산 시간 (초)")] public float waveSeconds = 0.3f;
        [InspectorName("충격파 색상")] public Color waveColor = new Color(0.22f, 0.78f, 1f, 0.9f);

        [Header("잔류 전류")]
        [Range(0f, 2f), InspectorName("전류 크기 배율")] public float arcScale = 1f;
        [Min(0f), InspectorName("타격 후 지연 (초)")] public float arcDelay = 0.3f;
        [Min(0.01f), InspectorName("전류 지속 시간 (초)")] public float arcSeconds = 0.35f;
        [InspectorName("전류 색상")] public Color arcColor = new Color(0.42f, 0.85f, 1f);
    }

    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    public sealed class ThunderSkillController : MonoBehaviour, IRunSkillController, ISkillBalanceController
    {
        public const string SkillId = "skill.thunder";

        string IRunSkillController.Id => SkillId;
        bool IRunSkillController.IsAcquiredForRun(bool savedAcquired) =>
            IsAcquiredForRun(savedAcquired);
        bool IRunSkillController.ConfigureForRun(CombatRunController combat,
            RunId runId, ulong seed, SkillCombatSnapshot skill) =>
            ConfigureForRun(combat, runId, seed, skill);
        void IRunSkillController.StopSkill() => StopSkill();

        [Header("Editor Play Mode test")]
        [SerializeField, InspectorName("Skill Acquired"),
         Tooltip("Treat Thunder as acquired in Editor Play Mode without changing saved progress.")]
        private bool editorSkillAcquired;

        [Header("Effect")]
        [SerializeField] private ThunderEffect effectPrefab;
        [SerializeField, InspectorName("벼락 연출"), Tooltip("다음 발동부터 적용됩니다. 전체 재생 시간은 Base Stat의 Effect Duration Seconds로 제한됩니다.")]
        private ThunderVisualSettings visuals = new ThunderVisualSettings();

        [Header("Base balance")]
        [SerializeField] private ThunderBaseStat baseStat = new ThunderBaseStat
        {
            CooldownSeconds = 2f,
            FirstCastDelaySeconds = 0f,
            ImpactDelaySeconds = 0.1f,
            EffectDurationSeconds = 0.75f,
            DamageMultiplier = 30f,
            RadiusWorldUnits = 1.5f,
            RadiusMultiplier = 1f
        };

        [Header("Pool")]
        [SerializeField, Min(1)] private int maximumPooledEffects = 8;

        private readonly List<MonsterCombatTarget> _eligibleTargets =
            new List<MonsterCombatTarget>(80);
        private readonly HashSet<MonsterCombatTarget> _uniqueSplashTargets =
            new HashSet<MonsterCombatTarget>();
        private readonly List<ThunderEffect> _active = new List<ThunderEffect>(2);
        private readonly Stack<ThunderEffect> _free = new Stack<ThunderEffect>(2);

        private CombatRunController _combat;
        internal float SpatialScale => _combat != null ? _combat.SpatialSkillScale : 1f;
        internal float ImpactRadius => _runtime.RadiusWorldUnits * SpatialScale * _combat.AreaSkillRadiusMultiplier;

        private SeededRandom _random;
        private RunId _runId;
        private float _nextCastAt;
        private ThunderRuntimeStat _runtime;
        private int _castCount = 1;
        private bool _configured;
        private SkillBalanceSettings _balance;
        private SeededRandom _balanceRandom;
        private RunId _balanceRandomRun;
        private bool _hasCast;
        private bool _visualsPaused;
        private bool _poolWarningLogged;

        public int ActiveEffectCount => _active.Count;
        public int PooledEffectCount => _active.Count + _free.Count;

        internal bool IsAcquiredForRun(bool savedAcquired) =>
            _balance != null ? _balance.Enabled :
            savedAcquired || Application.isEditor && editorSkillAcquired;

        internal bool ConfigureForRun(CombatRunController combat, RunId runId,
            ulong seed, SkillCombatSnapshot skill = default)
        {
            StopSkill();
            if (combat == null || !runId.IsValid || effectPrefab == null)
                return false;
            if (!string.IsNullOrEmpty(skill.SkillId) &&
                (skill.SkillId != SkillId || !skill.IsValid)) return false;

            _combat = combat;
            _runId = runId;
            _random = new SeededRandom(seed ^ 0x5448554E444552UL);
            if (_balance != null) skill = default;
            _runtime = new ThunderRuntimeStat(BalanceBasis, skill);
            _castCount = Mathf.Min(5, SkillStatMath.AddCount(1, skill, "count"));
            _hasCast = false;
            _nextCastAt = combat.ElapsedSeconds + _runtime.FirstCastDelaySeconds;
            _configured = true;
            _visualsPaused = false;
            _poolWarningLogged = false;

            int needed = SkillBalanceMath.PoolNeed(_runtime.EffectDurationSeconds,
                _runtime.CooldownSeconds, maximumPooledEffects, _castCount);
            while (PooledEffectCount < needed)
            {
                ThunderEffect instance = Instantiate(effectPrefab, transform);
                instance.ReturnToPool();
                _free.Push(instance);
            }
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

            if (_combat.IsPaused)
            {
                if (!_visualsPaused)
                {
                    _visualsPaused = true;
                    for (int i = 0; i < _active.Count; i++)
                        _active[i].SetVisualPaused(true);
                }
                return;
            }
            if (!_combat.IsRunning) return;

            if (_visualsPaused)
            {
                _visualsPaused = false;
                for (int i = 0; i < _active.Count; i++)
                    _active[i].SetVisualPaused(false);
            }

            RunId runId = _runId;
            float now = _combat.ElapsedSeconds;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ThunderEffect effect = _active[i];
                bool alive = effect != null && effect.Tick(now);
                // A hit can synchronously finish the run and clear this list.
                if (!IsCurrentRun(runId)) return;
                if (alive) continue;
                _active.RemoveAt(i);
                if (effect != null)
                {
                    effect.ReturnToPool();
                    _free.Push(effect);
                }
            }

            if (now < _nextCastAt) return;
            MonsterCombatTarget.CollectActiveForRun(_runId, _eligibleTargets);
            if (_eligibleTargets.Count == 0) return;
            if (_free.Count == 0)
            {
                if (!_poolWarningLogged)
                {
                    _poolWarningLogged = true;
                    Debug.LogWarning("Thunder effect pool exhausted; waiting for an effect to return.", this);
                }
                return;
            }

            for (int i = 0; i < _castCount && _free.Count > 0 && _eligibleTargets.Count > 0; i++)
            {
                int index = (int)(_random.NextUInt64() % (ulong)_eligibleTargets.Count);
                MonsterCombatTarget target = _eligibleTargets[index];
                _eligibleTargets.RemoveAt(index);
                ThunderEffect next = _free.Pop();
                // Vary simultaneous bolts around their own hit points without consuming combat RNG.
                float tilt = (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * visuals.boltSpread * 0.5f;
                next.Activate(this, _runId, target, now,
                    _runtime.ImpactDelaySeconds,
                    _runtime.EffectDurationSeconds, visuals, tilt);
                _active.Add(next);
            }
            _nextCastAt = now + _combat.ResolveAutoSkillCooldown(
                _runtime.CooldownSeconds);
            _hasCast = true;
        }

        internal bool IsCurrentRun(RunId runId) =>
            _configured && _combat != null && _combat.IsRunning &&
            _combat.CurrentRunId == runId && _runId == runId;

        internal void Strike(RunId runId, MonsterCombatTarget target)
        {
            if (!IsCurrentRun(runId) || target == null ||
                !target.gameObject.activeInHierarchy || target.RunId != runId ||
                !target.IsActive || !target.IsRegistered)
                return;

            CombatAudioFeedback.PlaySkill(SkillId, _combat);
            _combat.TryApplySkillDamage(runId, target, _runtime.Damage);
            if (_runtime.RadiusWorldUnits <= 0f || !IsCurrentRun(runId)) return;

            Vector2 center = target.transform.position;
            float radius = ImpactRadius;
            float radiusSquared = radius * radius;
            MonsterCombatTarget.CollectActiveForRun(_runId, _eligibleTargets);
            _uniqueSplashTargets.Clear();
            for (int index = 0; index < _eligibleTargets.Count; index++)
            {
                MonsterCombatTarget candidate = _eligibleTargets[index];
                if (candidate == null || candidate == target || !candidate.IsVulnerable)
                    continue;
                Vector2 hitPoint = candidate.GetClosestHitPoint(center);
                if ((hitPoint - center).sqrMagnitude <= radiusSquared)
                    _uniqueSplashTargets.Add(candidate);
            }

            foreach (MonsterCombatTarget candidate in _uniqueSplashTargets)
            {
                if (!IsCurrentRun(runId)) break;
                _combat.TryApplySkillDamage(runId, candidate, _runtime.Damage);
            }
        }

        private ThunderBaseStat BalanceBasis
        {
            get
            {
                ThunderBaseStat basis = _balance == null ? baseStat :
                    SkillBalanceMath.Read<ThunderBaseStat>(_balance);
                if (basis.RadiusWorldUnits <= 0f) basis.RadiusWorldUnits = 1.5f;
                if (basis.RadiusMultiplier <= 0f) basis.RadiusMultiplier = 1f;
                return basis;
            }
        }

        public SkillBalanceSettings CaptureBalanceSettings() =>
            SkillBalanceMath.Capture(SkillId, _balance != null ? _balance.Enabled :
                _configured || Application.isEditor && editorSkillAcquired,
                BalanceBasis, _runtime, _configured);

        public bool ValidateBalanceSettings(SkillBalanceSettings settings, out string error)
        {
            if (!SkillBalanceMath.Validate(settings, CaptureBalanceSettings(), out error))
                return false;
            ThunderBaseStat value = SkillBalanceMath.Read<ThunderBaseStat>(settings);
            if (value.EffectDurationSeconds < value.ImpactDelaySeconds + 0.01f)
            {
                error = "효과 지속 시간은 낙뢰 대기 시간보다 0.01초 이상 길어야 합니다.";
                return false;
            }
            if (settings.Enabled && (effectPrefab == null))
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
                if (_configured && _runId == runId)
                {
                    _balanceRandom = _random;
                    _balanceRandomRun = runId;
                }
                StopSkill();
                _balance = next;
                return true;
            }
            if (!_configured || _combat != combat || _runId != runId)
            {
                SkillBalanceSettings previousSettings = _balance;
                _balance = next;
                if (ConfigureForRun(combat, runId, seed))
                {
                    if (_balanceRandomRun == runId && _balanceRandom != null)
                        _random = _balanceRandom;
                    return true;
                }
                _balance = previousSettings;
                return false;
            }

            ThunderRuntimeStat previous = _runtime;
            _balance = next;
            _runtime = new ThunderRuntimeStat(BalanceBasis, default);
            float now = combat.ElapsedSeconds;
            _nextCastAt = SkillBalanceMath.Retime(_nextCastAt, now,
                _hasCast ? previous.CooldownSeconds : previous.FirstCastDelaySeconds,
                _hasCast ? _runtime.CooldownSeconds : _runtime.FirstCastDelaySeconds);
            for (int i = 0; i < _active.Count; i++)
                if (_active[i] != null) _active[i].RefreshBalance(now, previous, _runtime);
            int needed = SkillBalanceMath.PoolNeed(_runtime.EffectDurationSeconds,
                _runtime.CooldownSeconds, maximumPooledEffects, _castCount);
            while (PooledEffectCount < needed)
            {
                ThunderEffect instance = Instantiate(effectPrefab, transform);
                instance.ReturnToPool();
                _free.Push(instance);
            }
            return true;
        }

        public void ClearBalanceSettings()
        {
            _balance = null;
            _balanceRandom = null;
            _balanceRandomRun = default;
        }

        internal void StopSkill()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                ThunderEffect effect = _active[i];
                if (effect == null) continue;
                effect.ReturnToPool();
                _free.Push(effect);
            }
            _active.Clear();
            _eligibleTargets.Clear();
            _combat = null;
            _random = null;
            _runId = default;
            _runtime = default;
            _configured = false;
            _visualsPaused = false;
        }

        private void OnDisable() => StopSkill();

    }
}
