using System;
using System.Collections.Generic;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using UnityEngine;

namespace CursorHunter.App
{
    /// <summary>
    /// App-side composition boundary for one Combat/Spawner run. It is the
    /// only owner of the cross-module lifecycle; Combat only reports terminal
    /// requests and provides immutable facts.
    /// </summary>
    public sealed class RunCoordinator : IDisposable
    {
        private readonly CombatRunController _combatRunController;
        private readonly MonsterSpawner _monsterSpawner;
        private readonly Func<string, bool> _profileOwnsRelic;
        private readonly RunIdRegistry _runIdRegistry = new RunIdRegistry();
        private RunSession _session;
        private bool _disposed;
        private bool _discardRewards;

        public RunCoordinator(
            CombatRunController combatRunController,
            MonsterSpawner monsterSpawner,
            Func<string, bool> profileOwnsRelic = null)
        {
            _combatRunController = combatRunController ??
                throw new ArgumentNullException(nameof(combatRunController));
            _monsterSpawner = monsterSpawner ??
                throw new ArgumentNullException(nameof(monsterSpawner));
            _profileOwnsRelic = profileOwnsRelic;

            _combatRunController.CompletionRequested +=
                HandleCombatCompletionRequested;
            _combatRunController.AbortRequested += HandleCombatAbortRequested;
        }

        public event Action<RunResult> Completed;
        public event Action<RunResult> Aborted;

        public RunState State => _session != null
            ? _session.State
            : RunState.Idle;

        public bool IsActive => _session != null && _session.IsActive;

        public RunSession Session => _session;
        public bool DeferCombatStart { get; set; }

        public bool MarkAsBalanceTest()
        {
            if (!IsActive) return false;
            _discardRewards = true;
            return true;
        }

        public bool StartBalanceTest(RunRequest request, CombatSnapshot combatSnapshot,
            SpawnPlan spawnPlan, IReadOnlyList<string> enabledMonsterIds,
            out string failureReason)
        {
            return StartInternal(request, combatSnapshot, null, null, null,
                default, spawnPlan, out failureReason, enabledMonsterIds, true);
        }

        public bool StartBalanceTest(RunRequest request, ProgressionCombatSnapshot progression,
            SpawnPlan spawnPlan, IReadOnlyList<string> enabledMonsterIds, out string failureReason)
        {
            return StartBalanceTest(request, progression, spawnPlan, enabledMonsterIds, null, out failureReason);
        }

        public bool StartBalanceTest(RunRequest request, ProgressionCombatSnapshot progression,
            SpawnPlan spawnPlan, IReadOnlyList<string> enabledMonsterIds, TraitCardCombatLoadout traits,
            out string failureReason)
        {
            if (progression == null || !progression.IsValid)
            {
                failureReason = "유효한 플레이어 특성 스냅샷이 필요합니다.";
                return false;
            }
            return StartInternal(request, progression.Combat, null, progression.Skills,
                progression.Relics, progression.RelicDropRules, spawnPlan, out failureReason,
                enabledMonsterIds, discardRewards: true, requireExactSkillMapping: true, traitLoadout: traits);
        }

        public bool Start(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            SpawnPlan spawnPlan,
            out string failureReason)
        {
            return StartInternal(
                request,
                combatSnapshot,
                null,
                null,
                null,
                default,
                spawnPlan,
                out failureReason);
        }

        public bool Start(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            IReadOnlyList<SkillCombatSnapshot> skills,
            SpawnPlan spawnPlan,
            out string failureReason)
        {
            return StartInternal(request, combatSnapshot, null, skills,
                null, default, spawnPlan, out failureReason);
        }

        public bool Start(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            CursorCombatStatBonusesSnapshot cursorStatBonuses,
            SpawnPlan spawnPlan,
            out string failureReason)
        {
            return StartInternal(
                request,
                combatSnapshot,
                cursorStatBonuses,
                null,
                null,
                default,
                spawnPlan,
                out failureReason);
        }

        public bool Start(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            CursorCombatStatBonusesSnapshot cursorStatBonuses,
            IReadOnlyList<SkillCombatSnapshot> skills,
            SpawnPlan spawnPlan,
            out string failureReason)
        {
            return StartInternal(request, combatSnapshot, cursorStatBonuses,
                skills, null, default, spawnPlan, out failureReason);
        }

        public bool Start(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            CursorCombatStatBonusesSnapshot cursorStatBonuses,
            IReadOnlyList<SkillCombatSnapshot> skills,
            IReadOnlyList<RelicCombatSnapshot> relics,
            RelicDropRulesCombatSnapshot relicDropRules,
            SpawnPlan spawnPlan,
            out string failureReason)
        {
            return StartInternal(request, combatSnapshot, cursorStatBonuses,
                skills, relics, relicDropRules, spawnPlan, out failureReason);
        }

        /// <summary>
        /// Starts from a fully resolved progression snapshot. Combat stats
        /// already include the purchased trait deltas, so App must pass that
        /// value directly instead of applying a second, parallel bonus path.
        /// </summary>
        public bool Start(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            IReadOnlyList<SkillCombatSnapshot> skills,
            IReadOnlyList<RelicCombatSnapshot> relics,
            RelicDropRulesCombatSnapshot relicDropRules,
            SpawnPlan spawnPlan,
            out string failureReason)
        {
            return StartInternal(request, combatSnapshot, null, skills,
                relics, relicDropRules, spawnPlan, out failureReason,
                requireExactSkillMapping: true);
        }

        public bool Start(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            IReadOnlyList<SkillCombatSnapshot> skills,
            IReadOnlyList<RelicCombatSnapshot> relics,
            RelicDropRulesCombatSnapshot relicDropRules,
            SpawnPlan spawnPlan,
            TraitCardCombatLoadout traits,
            out string failureReason)
        {
            return StartInternal(request, combatSnapshot, null, skills,
                relics, relicDropRules, spawnPlan, out failureReason,
                requireExactSkillMapping: true, traitLoadout: traits);
        }

        private bool StartInternal(
            RunRequest request,
            CombatSnapshot combatSnapshot,
            CursorCombatStatBonusesSnapshot? cursorStatBonuses,
            IReadOnlyList<SkillCombatSnapshot> skills,
            IReadOnlyList<RelicCombatSnapshot> relics,
            RelicDropRulesCombatSnapshot relicDropRules,
            SpawnPlan spawnPlan,
            out string failureReason,
            IReadOnlyList<string> enabledMonsterIds = null,
            bool discardRewards = false,
            bool requireExactSkillMapping = false,
            TraitCardCombatLoadout traitLoadout = null)
        {
            failureReason = string.Empty;

            if (_disposed)
            {
                failureReason = "RunCoordinator has been disposed.";
                return false;
            }

            if (IsActive)
            {
                failureReason = "A run is already active.";
                return false;
            }

            if (!request.IsValid)
            {
                failureReason = "RunRequest is invalid.";
                return false;
            }

            if (!_runIdRegistry.TryClaim(request.RunId))
            {
                failureReason =
                    $"RunId '{request.RunId}' has already been used. " +
                    "Create a new run for a new combat attempt.";
                return false;
            }

            RunSession session = new RunSession();
            _session = session;
            _discardRewards = discardRewards;

            if (!session.Start(request))
            {
                return FailStart(
                    session,
                    "RunSession rejected the start request.",
                    false,
                    false,
                    false,
                    out failureReason);
            }

            bool combatPrepared = false;
            bool combatStarted = false;
            try
            {
                if (request.IsDragonEggRun)
                {
                    // The shell takes research cursor and companion hits without random run modifiers.
                    relics = null;
                    relicDropRules = default;
                    traitLoadout = null;
                }
                RelicCombatModifiers relicModifiers =
                    RelicCombatModifiers.From(relics);
                combatSnapshot = relicModifiers.ApplyTo(combatSnapshot);
                bool prepared = cursorStatBonuses.HasValue
                    ? _combatRunController.PrepareRun(
                        request,
                        combatSnapshot,
                        cursorStatBonuses.Value)
                    : _combatRunController.PrepareRun(request, combatSnapshot);
                if (!prepared)
                {
                    return FailStart(
                        session,
                        "CombatRunController rejected run preparation.",
                        false,
                        false,
                        false,
                        out failureReason);
                }

                combatPrepared = true;

                if (!_combatRunController.ConfigureRelics(relics, relicDropRules, ResolveRelicIcon, _profileOwnsRelic))
                {
                    return FailStart(session,
                        "CombatRunController rejected relic preparation.",
                        true, false, false, out failureReason);
                }

                if (!_combatRunController.ConfigureTraitEffects(traitLoadout?.Effects))
                    return FailStart(session, "CombatRunController rejected trait card effects.",
                        true, false, false, out failureReason);

                foreach (string cardId in _combatRunController.TraitExplosionCardIds)
                {
                    // Only bomb mark cards have a mark sprite.
                    UnityEngine.Sprite markSprite = null;
                    traitLoadout?.TryGetMarkSprite(cardId, out markSprite);
                    if (traitLoadout == null || !traitLoadout.TryGetExplosionVisual(cardId, out var visual) ||
                        !_combatRunController.ConfigureTraitExplosionVisual(cardId, visual, markSprite))
                        return FailStart(session, "Trait explosion effect could not be prepared.",
                            true, false, false, out failureReason);
                }

                foreach (string cardId in _combatRunController.TraitFlameZoneCardIds)
                {
                    if (traitLoadout == null || !traitLoadout.TryGetFlameZoneVisual(cardId, out var visual) ||
                        !_combatRunController.ConfigureTraitFlameZoneVisual(cardId, visual))
                        return FailStart(session, "Trait flame zone could not be prepared.",
                            true, false, false, out failureReason);
                }

                foreach (string cardId in _combatRunController.TraitCircleBallCardIds)
                {
                    // The ball image is optional; without one the controller draws a round ball.
                    UnityEngine.Sprite ballSprite = null;
                    traitLoadout?.TryGetCircleBallSprite(cardId, out ballSprite);
                    if (!_combatRunController.ConfigureTraitCircleBallVisual(cardId, ballSprite))
                        return FailStart(session, "Trait circle balls could not be prepared.",
                            true, false, false, out failureReason);
                }

                // Skill controllers capture the run's relic modifiers while
                // preparing their runtime stats, so relics must be configured
                // before they are enabled.
                if (!request.IsDragonEggRun && !_combatRunController.ConfigureSkills(skills,
                    requireExactSkillMapping))
                {
                    return FailStart(session,
                        "CombatRunController rejected skill preparation.",
                        true, false, false, out failureReason);
                }

                if (!request.IsDragonEggRun)
                {
                    SpawnStartResult spawnStartResult =
                        _monsterSpawner.StartRun(request, spawnPlan, enabledMonsterIds, DeferCombatStart);
                    if (!spawnStartResult.Succeeded)
                    {
                        return FailStart(
                            session,
                            spawnStartResult.Message,
                            combatPrepared,
                            false,
                            spawnStartResult.Status !=
                            SpawnStartStatus.AlreadyRunning,
                            out failureReason);
                    }
                }

                var chestSpawns = _combatRunController.TraitChestSpawns;
                for (int i = 0; i < chestSpawns.Count; i++)
                {
                    var chest = chestSpawns[i];
                    if (traitLoadout == null || !traitLoadout.TryGetChestVisual(chest.CardId, out var visual) ||
                        !_monsterSpawner.SpawnTraitChests(new SpawnPlanEntry(chest.Chest, visual), chest.Count,
                            request.Seed ^ (0x4348455354UL + (ulong)i)))
                        return FailStart(session, "Trait treasure chest could not be spawned.",
                            combatPrepared, false, true, out failureReason);
                }

                var bombSpawns = _combatRunController.TraitBombSpawns;
                for (int i = 0; i < bombSpawns.Count; i++)
                {
                    var bomb = bombSpawns[i];
                    if (traitLoadout == null || !traitLoadout.TryGetBombVisual(bomb.CardId, out var visual) ||
                        !_monsterSpawner.SpawnTraitBombs(new SpawnPlanEntry(bomb.Bomb, visual), bomb.Count,
                            bomb.MinSpacing, request.Seed ^ (0x424F4D4253UL + (ulong)i)))
                        return FailStart(session, "Trait bomb could not be spawned.",
                            combatPrepared, false, true, out failureReason);
                }

                if (!_combatRunController.CommitStart(DeferCombatStart))
                {
                    return FailStart(
                        session,
                        "CombatRunController could not commit the start.",
                        combatPrepared,
                        false,
                        true,
                        out failureReason);
                }

                combatPrepared = false;
                combatStarted = true;
                if (request.IsDragonEggRun)
                {
                    var dragon = PetDefinition.Find(PetDefinition.DragonId);
                    if (dragon == null || !_combatRunController.PlaceDragonEgg(request.RunId, dragon.eggIcon))
                        return FailStart(session, "Dragon egg could not be placed.", false, true, false, out failureReason);
                }

                if (!DeferCombatStart && !session.CommitStart())
                {
                    return FailStart(
                        session,
                        "RunSession could not commit the start.",
                        combatPrepared,
                        combatStarted,
                        true,
                        out failureReason);
                }

                return true;
            }
            catch (Exception exception)
            {
                return FailStart(
                    session,
                    $"Run start threw {exception.GetType().Name}: {exception.Message}",
                    combatPrepared,
                    combatStarted,
                    combatPrepared || combatStarted,
                    out failureReason);
            }
        }

        private static Sprite ResolveRelicIcon(string id) =>
            Resources.Load<RelicDefinition>(RelicDefinitionResources.ResourcePath + "/" + id)?.presentation?.icon;

        public bool Complete(
            RunEndReason endReason,
            RunSettlementPolicy settlementPolicy)
        {
            if (_discardRewards) settlementPolicy = RunSettlementPolicy.Discard;
            if (_disposed || _session == null || !_session.IsActive || _session.State == RunState.Starting)
            {
                return false;
            }

            if (!_combatRunController.TryCompleteRun(
                    endReason,
                    settlementPolicy,
                    out RunResult result))
            {
                return false;
            }

            if (!_session.Complete(result.EndReason, result.SettlementPolicy))
            {
                return false;
            }

            _monsterSpawner.StopRun(finishBossDeathAnimation: result.BossDefeated);
            Completed?.Invoke(result);
            return true;
        }

        public bool FinishEntrance()
        {
            if (_disposed || _session == null || _session.State != RunState.Starting ||
                !_monsterSpawner.IsInitialEntranceComplete ||
                !_combatRunController.FinishEntrance()) return false;
            return _session.CommitStart();
        }

        public bool Pause()
        {
            if (_disposed || _session == null || !_session.IsRunning)
            {
                return false;
            }

            if (!_combatRunController.PauseRun())
            {
                return false;
            }

            if (!_session.Pause())
            {
                _combatRunController.ResumeRun();
                return false;
            }

            return true;
        }

        public bool Resume()
        {
            if (_disposed || _session == null || _session.State != RunState.Paused)
            {
                return false;
            }

            if (!_combatRunController.ResumeRun())
            {
                return false;
            }

            if (!_session.Resume())
            {
                _combatRunController.PauseRun();
                return false;
            }

            return true;
        }

        public bool Abort(
            RunEndReason endReason,
            RunSettlementPolicy settlementPolicy)
        {
            if (_discardRewards) settlementPolicy = RunSettlementPolicy.Discard;
            if (_disposed || _session == null || !_session.IsActive)
            {
                return false;
            }

            if (!_combatRunController.TryAbortRun(
                    endReason,
                    settlementPolicy,
                    out RunResult result))
            {
                return false;
            }

            if (!_session.Abort(result.EndReason, result.SettlementPolicy))
            {
                return false;
            }

            _monsterSpawner.StopRun();
            Aborted?.Invoke(result);
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _combatRunController.CompletionRequested -=
                HandleCombatCompletionRequested;
            _combatRunController.AbortRequested -= HandleCombatAbortRequested;
            _disposed = true;
        }

        private bool FailStart(
            RunSession session,
            string reason,
            bool combatPrepared,
            bool combatStarted,
            bool cleanupSpawner,
            out string failureReason)
        {
            failureReason = reason;

            if (cleanupSpawner)
            {
                _monsterSpawner.StopRun();
            }

            if (combatStarted)
            {
                _combatRunController.TryAbortRun(
                    RunEndReason.StartFailed,
                    RunSettlementPolicy.Discard,
                    out _);
            }
            else if (combatPrepared)
            {
                _combatRunController.CancelPreparedRun();
            }

            session.Abort(
                RunEndReason.StartFailed,
                RunSettlementPolicy.Discard);
            return false;
        }

        private void HandleCombatCompletionRequested(RunEndReason endReason)
        {
            Complete(endReason, RunSettlementPolicy.Eligible);
        }

        private void HandleCombatAbortRequested(RunEndReason endReason)
        {
            Abort(endReason, RunSettlementPolicy.Discard);
        }
    }
}
