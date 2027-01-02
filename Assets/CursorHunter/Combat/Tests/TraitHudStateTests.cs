using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitHudStateTests
    {
        private CombatRunController combat;
        private readonly List<TraitHudState> states = new List<TraitHudState>(8);

        [SetUp]
        public void SetUp() => combat = new GameObject("Trait HUD").AddComponent<CombatRunController>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(combat.gameObject);

        private void Prepare(RunRequest request, params ITraitCombatEffectSnapshot[] effects)
        {
            Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
            Assert.That(combat.ConfigureTraitEffects(effects), Is.True);
            combat.GetTraitHudStates(states);
            Assert.That(states, Is.Empty);
        }

        private MonsterCombatTarget Spawn()
        {
            var target = new GameObject("HUD target").AddComponent<MonsterCombatTarget>();
            target.transform.SetParent(combat.transform);
            target.Initialize(new SpawnSnapshot("monster", "test", 1, 1, 1, 1, 2), combat.CurrentRunId);
            return target;
        }

        private void Check(int index, string id, TraitHudPhase phase, int current = 0, int target = 0)
        {
            combat.GetTraitHudStates(states);
            var state = states[index];
            Assert.That(state.CardId, Is.EqualTo(id));
            Assert.That(state.Phase, Is.EqualTo(phase));
            Assert.That(state.CurrentCount, Is.EqualTo(current));
            Assert.That(state.TargetCount, Is.EqualTo(target));
        }

        [Test]
        public void PiggyBankCountsMonsterKillsAndCompletesOnlyOncePerRun()
        {
            var bank = new PiggyBankTraitSnapshot("bank", 2, 50);
            Prepare(new RunRequest("first", 15), bank);
            Assert.That(combat.CommitStart(), Is.True);
            var chest = Spawn();
            chest.MarkAsTraitChest();
            Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, chest, 10), Is.True);
            Check(0, "bank", TraitHudPhase.Waiting, current: 0, target: 2);
            Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, Spawn(), 10), Is.True);
            Check(0, "bank", TraitHudPhase.Waiting, current: 1, target: 2);
            Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, Spawn(), 10), Is.True);
            Check(0, "bank", TraitHudPhase.Completed, current: 2, target: 2);
            Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, Spawn(), 10), Is.True);
            Check(0, "bank", TraitHudPhase.Completed, current: 2, target: 2);
            Assert.That(combat.TryAbortRun(RunEndReason.UserExit, RunSettlementPolicy.Discard, out _), Is.True);
            combat.GetTraitHudStates(states);
            Assert.That(states, Is.Empty);
            Prepare(new RunRequest("second", 15), bank);
            Assert.That(combat.CommitStart(), Is.True);
            Check(0, "bank", TraitHudPhase.Waiting, current: 0, target: 2);
        }

        [Test]
        public void PhasesFollowCombatPauseAndExcludeTriggersAtTheEndBoundary()
        {
            Prepare(new RunRequest("clock", 20),
                new CursorRangeTraitSnapshot("range", 10, 100, 5, 100),
                new FeverTimeTraitSnapshot("fever", 5, 2),
                new CursorRangeTraitSnapshot("late", 18, 100, 10, 50));
            Assert.That(combat.CommitStart(waitForEntrance: true), Is.True);
            combat.AdvanceTime(3);
            Check(0, "range", TraitHudPhase.Waiting);
            Assert.That(combat.FinishEntrance(), Is.True);
            combat.AdvanceTime(9);
            Check(0, "range", TraitHudPhase.Waiting);
            combat.AdvanceTime(1);
            Check(0, "range", TraitHudPhase.Active);
            Assert.That(combat.PauseRun(), Is.True);
            combat.AdvanceTime(10);
            Check(0, "range", TraitHudPhase.Active);
            Check(1, "fever", TraitHudPhase.Waiting);
            Assert.That(combat.ResumeRun(), Is.True);
            combat.AdvanceTime(4);
            Check(0, "range", TraitHudPhase.Active);
            Check(1, "fever", TraitHudPhase.Waiting);
            combat.AdvanceTime(1);
            Check(0, "range", TraitHudPhase.NoMoreTriggers);
            Check(1, "fever", TraitHudPhase.Active);
            combat.AdvanceTime(4);
            Check(2, "late", TraitHudPhase.Active);
            combat.AdvanceTime(1);
            combat.GetTraitHudStates(states);
            Assert.That(states, Is.Empty);
        }

        [Test]
        public void PerCardRollsAreStableAndRepeatedReadsDoNotAllocate()
        {
            Prepare(new RunRequest("rolls", 15),
                new CriticalGuaranteeTraitSnapshot("win", 100, 100),
                new BossCriticalBonusTraitSnapshot("boss", .5f),
                new PermanentCursorRangeTraitSnapshot("permanent", 100),
                new NormalExperienceTraitSnapshot("experience", 10),
                new CriticalGuaranteeTraitSnapshot("miss", 0, 100),
                new CursorRangeTraitSnapshot("chance", 5, 50, 2, 100));
            Assert.That(combat.CommitStart(), Is.True);
            Check(0, "win", TraitHudPhase.Active);
            Check(1, "permanent", TraitHudPhase.Active);
            Check(2, "miss", TraitHudPhase.Inactive);
            Check(3, "chance", TraitHudPhase.Waiting);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 128; ++i) combat.GetTraitHudStates(states);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero);
            Assert.That(states.Count, Is.EqualTo(4));
            Check(0, "win", TraitHudPhase.Active);
            Check(2, "miss", TraitHudPhase.Inactive);
            Check(3, "chance", TraitHudPhase.Waiting);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BossRunsKeepOnlyApplicableTraitsAndEggRunsHaveNone(bool egg)
        {
            Prepare(new RunRequest(RunId.Create(), 1, 1, egg ? RunMode.NormalField : RunMode.Boss,
                    egg ? "" : "boss.01", 1, 20, isDragonEggRun: egg),
                new PiggyBankTraitSnapshot("bank", 2, 50),
                new CriticalGuaranteeTraitSnapshot("seven", 100, 100),
                new BossCriticalBonusTraitSnapshot("boss", .5f),
                new FeverTimeTraitSnapshot("fever", 5, 2),
                new PermanentCursorRangeTraitSnapshot("permanent", 100),
                new CursorRangeTraitSnapshot("range", 10, 100, 5, 100));
            Assert.That(combat.CommitStart(), Is.True);
            combat.GetTraitHudStates(states);
            Assert.That(states.Count, Is.EqualTo(egg ? 0 : 3));
            if (egg) return;
            Check(0, "boss", TraitHudPhase.Active);
            Check(1, "permanent", TraitHudPhase.Active);
            Check(2, "range", TraitHudPhase.Waiting);
        }

        [Test]
        public void BombMarkWaitsForATargetAndRestartsOnlyOnRelease()
        {
            Prepare(new RunRequest("mark", 15),
                new BombMarkTraitSnapshot(5,
                    new KillExplosionTraitSnapshot("mark", 100, 5, 8, 8, .1f, 1, 1, 210, 1),
                    .5f, .4f, .2f, 2, .15f, 1.2f, 260));
            var template = new GameObject("Explosion", typeof(BoxCollider2D), typeof(KillExplosionEffect));
            template.transform.SetParent(combat.transform);
            new GameObject("Visual").transform.SetParent(template.transform);
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
            try
            {
                Assert.That(combat.ConfigureTraitExplosionVisual("mark", template, sprite), Is.True);
                Assert.That(combat.CommitStart(), Is.True);
                Check(0, "mark", TraitHudPhase.Waiting);
                combat.AdvanceTime(5);
                Check(0, "mark", TraitHudPhase.WaitingForTarget);
                var target = Spawn();
                combat.AdvanceTime(1);
                Check(0, "mark", TraitHudPhase.Active);
                Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, target, 10), Is.True);
                Check(0, "mark", TraitHudPhase.Waiting);
                combat.AdvanceTime(4);
                target = Spawn();
                Check(0, "mark", TraitHudPhase.Waiting);
                combat.AdvanceTime(1);
                Check(0, "mark", TraitHudPhase.Active);
                Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, target, 10), Is.True);
                Check(0, "mark", TraitHudPhase.NoMoreTriggers);
            }
            finally { Object.DestroyImmediate(sprite); }
        }
    }
}
