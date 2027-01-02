using System.Collections;
using System.Reflection;
using CursorHunter.Audio;
using CursorHunter.Contracts;
using NUnit.Framework;
using Spine;
using Spine.Unity;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CursorHunter.Combat.Tests
{
    public sealed class PetSkillPlayModeTests
    {
        private Scene _sandboxScene;
        private GameObject _pet;
        private GameObject _effectPrefab;
        private GameObject _combatRoot;
        private CombatRunController _combat;
        private PetSkillController _skill;

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if (_pet != null) Object.Destroy(_pet);
            if (_combatRoot != null) Object.Destroy(_combatRoot);
            if (_effectPrefab != null) Object.Destroy(_effectPrefab);
            if (_sandboxScene.IsValid() && _sandboxScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_sandboxScene);
            yield return null;
        }

        [UnityTest]
        public IEnumerator UnlockShowsExistingPetThenItMovesHitsPausesAndHides()
        {
#if UNITY_EDITOR
            _sandboxScene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Combat/Scenes/CombatSandbox.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;

            CursorHitEffectSandbox sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            CombatRunController combat = sandbox.GetComponent<CombatRunController>();
            SetField(sandbox, "_autoHit", false);
            MonsterCombatTarget[] targets =
                sandbox.GetComponentsInChildren<MonsterCombatTarget>();
            Assert.That(targets.Length, Is.GreaterThan(0));
            for (int i = 1; i < targets.Length; i++)
                targets[i].gameObject.SetActive(false);
            MonsterCombatTarget target = targets[0];
            MonsterBehaviorController behavior =
                target.GetComponent<MonsterBehaviorController>();
            if (behavior != null) behavior.enabled = false;
            target.transform.position = new Vector3(5f, 0f, 0f);

            _pet = new GameObject("TestBabyDragon", typeof(SortingGroup));
            GameObject ring = new GameObject("AllyRing", typeof(SortingGroup));
            ring.transform.SetParent(_pet.transform, false);
            _effectPrefab = new GameObject("TestBlueExplosion");
            _effectPrefab.SetActive(false);
            ParticleSystem particle = _effectPrefab.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particle.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 0.2f;
            main.startLifetime = 0.1f;

            GameObject skillObject = new GameObject("PetSkillTestController");
            skillObject.SetActive(false);
            skillObject.transform.SetParent(combat.transform, false);
            PetSkillController skill = skillObject.AddComponent<PetSkillController>();
            SetField(skill, "petRoot", _pet.transform);
            SetField(skill, "groundRing", ring.transform);
            SetField(skill, "worldCamera", Camera.main);
            SetUpImpactPool(skill);
            skillObject.SetActive(true);

            Assert.That(combat.ConfigureSkills(new[]
            {
                new SkillCombatSnapshot(PetSkillController.SkillId, false)
            }), Is.True);
            combat.AdvanceTime(0.1f);
            yield return null;
            Assert.That(_pet.activeSelf, Is.False);
            Assert.That(ring.activeInHierarchy, Is.False);

            Assert.That(combat.ConfigureSkills(new[]
            {
                new SkillCombatSnapshot(PetSkillController.SkillId, true)
            }), Is.True);
            int hits = 0;
            combat.DamageApplied += applied =>
            {
                if (applied.Source == CombatDamageSource.Skill &&
                    ReferenceEquals(applied.Target, target)) hits++;
            };
            combat.AdvanceTime(0.2f);
            yield return null;
            Assert.That(skill.IsPetVisible, Is.True);
            Assert.That(ring.activeInHierarchy, Is.True);
            target.transform.position = _pet.transform.position + Vector3.right * 4f;
            SortingGroup sortingGroup = _pet.GetComponent<SortingGroup>();
            Assert.That(sortingGroup, Is.Not.Null);
            Assert.That(sortingGroup.sortAtRoot, Is.True);
            Assert.That(sortingGroup.sortingLayerName, Is.EqualTo("UI"));
            Assert.That(sortingGroup.sortingOrder, Is.EqualTo(290));
            SortingGroup ringSortingGroup = ring.GetComponent<SortingGroup>();
            Assert.That(ring.transform.parent, Is.EqualTo(_pet.transform));
            Assert.That(ring.layer, Is.Zero);
            Assert.That(ringSortingGroup, Is.Not.Null);
            Assert.That(ringSortingGroup.sortAtRoot, Is.True);
            Assert.That(ringSortingGroup.sortingLayerID, Is.Zero);
            Assert.That(ringSortingGroup.sortingOrder, Is.EqualTo(-1));

            for (int i = 0; i < 15 && hits == 0; i++)
            {
                combat.AdvanceTime(0.2f);
                yield return null;
            }
            Assert.That(hits, Is.EqualTo(1));
            Assert.That(skill.ActiveEffectCount, Is.EqualTo(1));
            Assert.That(skill.GetComponentInChildren<ParticleSystem>(), Is.SameAs(particle));
            Assert.That(particle.main.loop, Is.False);

            _pet.transform.position += Vector3.down;
            yield return null;
            Assert.That(sortingGroup.sortingOrder, Is.EqualTo(290));
            Assert.That(ringSortingGroup.sortingOrder, Is.EqualTo(-1));

            Assert.That(combat.PauseRun(), Is.True);
            combat.AdvanceTime(2f);
            yield return null;
            Assert.That(hits, Is.EqualTo(1));
            Assert.That(skill.IsPetVisible, Is.True);
            Assert.That(combat.ResumeRun(), Is.True);
            Assert.That(combat.TryAbortRun(RunEndReason.UserExit, default,
                out _), Is.True);
            combat.AdvanceTime(2f);
            yield return null;
            Assert.That(hits, Is.EqualTo(1));
            Assert.That(_pet.activeSelf, Is.False);
            Assert.That(ring.activeInHierarchy, Is.False);
            Assert.That(skill.ActiveEffectCount, Is.Zero);
#else
            Assert.Ignore("The sandbox scene is loaded through the Editor PlayMode runner.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator RaidTargetOutsideFieldDetectionRangeIsPursuedBeforeAnyDamage()
        {
            Vector3 spawn = Vector3.zero;
            CreateIsolatedPet(spawn);
            Assert.That(_combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
            var request = new RunRequest(RunId.Create(), 1, 1, RunMode.Boss, "pet-test", 2, 30, bossStage: 20);
            Assert.That(_combat.PrepareRun(request, new CombatSnapshot(10L, 1f, .2f, 1)), Is.True);
            Assert.That(_combat.ConfigureSkills(new[]
            {
                new SkillCombatSnapshot(PetSkillController.SkillId, true)
            }), Is.True);
            Assert.That(_combat.CommitStart(), Is.True);
            var boss = CreateTarget(Vector3.right * 15f);
            yield return Tick(.05f);
            Assert.That(CurrentTarget, Is.SameAs(boss));
            Assert.That(_pet.transform.position.x, Is.GreaterThan(0f));
            Assert.That(boss.CurrentHealth, Is.EqualTo(boss.MaxHealth));
            for (int i = 0; i < 50 && boss.CurrentHealth == boss.MaxHealth; ++i)
                yield return Tick(.1f);
            Assert.That(boss.CurrentHealth, Is.LessThan(boss.MaxHealth));
        }

        [UnityTest]
        public IEnumerator DragonBlinksToNearestEnemyAndRetargetsOnKillWithoutSkippingCooldown()
        {
            var spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            SetField(_skill, "_teleports", true);
            var far = CreateTarget(spawn + Vector3.right * 32f);
            var near = CreateTarget(spawn + Vector3.right * 12f, health: 1L);
            yield return Tick(.01f);
            Assert.That(CurrentTarget, Is.SameAs(near));
            Assert.That(Vector2.Distance(near.GetClosestHitPoint(_pet.transform.position), _pet.transform.position),
                Is.InRange(.1f, 1.5f));
            yield return Tick(.2f);
            Assert.That(CurrentTarget, Is.SameAs(far));
            Assert.That(Vector2.Distance(far.GetClosestHitPoint(_pet.transform.position), _pet.transform.position),
                Is.InRange(.1f, 1.5f));
            yield return Tick(.3f);
            Assert.That(far.CurrentHealth, Is.EqualTo(far.MaxHealth));
            Assert.That(_combat.PauseRun(), Is.True);
            var before = _pet.transform.position;
            far.transform.position = spawn;
            yield return Tick(1f);
            Assert.That(_pet.transform.position, Is.EqualTo(before));
            Assert.That(_combat.ResumeRun(), Is.True);
            Physics2D.SyncTransforms();
            yield return Tick(1f);
            Assert.That(Vector2.Distance(far.GetClosestHitPoint(_pet.transform.position), _pet.transform.position),
                Is.InRange(.1f, 1.5f));
            yield return Tick(.2f);
            Assert.That(far.CurrentHealth, Is.LessThan(far.MaxHealth));
        }

        [UnityTest]
        public IEnumerator BombIsIgnoredByWalkingBlinkingAndMultiTargetPets()
        {
            var spawn = Vector3.right * 30;
            CreateIsolatedPet(spawn);
            var basis = typeof(PetSkillController).GetField("baseStat", BindingFlags.NonPublic | BindingFlags.Instance);
            object stats = basis.GetValue(_skill);
            stats.GetType().GetField("SimultaneousHits").SetValue(stats, 2);
            basis.SetValue(_skill, stats);
            foreach (bool blink in new[] { false, true })
            {
                Assert.That(_combat.TryAbortRun(RunEndReason.Reset, RunSettlementPolicy.Discard, out _), Is.True);
                StartIsolatedRun("pet-bomb-" + blink);
                SetField(_skill, "_teleports", blink);
                var bomb = CreateTarget(spawn + Vector3.right * .3f);
                SetField(bomb, "_isTraitBomb", true);
                yield return Tick(.05f);
                Assert.That(CurrentTarget, Is.Null);
                var first = CreateTarget(spawn + Vector3.right);
                var second = CreateTarget(spawn + Vector3.right * 1.2f);
                yield return Tick(.3f);
                Assert.That(CurrentTarget, Is.SameAs(first));
                yield return Tick(.2f);
                Assert.That(first.CurrentHealth, Is.LessThan(first.MaxHealth));
                Assert.That(second.CurrentHealth, Is.LessThan(second.MaxHealth));
                Assert.That(bomb.CurrentHealth, Is.EqualTo(bomb.MaxHealth));
            }
        }

        [UnityTest]
        public IEnumerator IdleScansAreThrottledAndChooseNearestHitArea()
        {
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            CreateTarget(spawn + Vector3.right * 10f);
            yield return Tick(0.01f);
            Assert.That(CurrentTarget, Is.Null, "Targets outside detection range are ignored.");
            Assert.That(_pet.transform.position, Is.EqualTo(spawn));

            MonsterCombatTarget nearerCenter = CreateTarget(spawn + Vector3.right * 2f, 0.25f);
            MonsterCombatTarget nearerHitArea = CreateTarget(spawn + Vector3.right * 4f, 3f);
            MonsterCombatTarget invulnerable = CreateTarget(spawn + Vector3.left);
            SetField(invulnerable, "_isVulnerable", false);
            yield return Tick(0.04f);
            Assert.That(CurrentTarget, Is.Null, "Do not rescan every frame while idle.");
            yield return Tick(0.07f);
            Assert.That(CurrentTarget, Is.SameAs(nearerHitArea));

            // A closer newcomer must not interrupt the current attack or cause target churn.
            nearerCenter.transform.position = spawn;
            yield return Tick(0.6f);
            Assert.That(CurrentTarget, Is.SameAs(nearerHitArea));
            nearerHitArea.gameObject.SetActive(false);
            yield return Tick(0.1f);
            Assert.That(CurrentTarget, Is.SameAs(nearerCenter));

            nearerCenter.gameObject.SetActive(false);
            yield return Tick(0.6f);
            Assert.That(CurrentTarget, Is.Null);
            Assert.That(_pet.transform.position, Is.EqualTo(spawn));
        }

        [UnityTest]
        public IEnumerator PetSkipsIneligibleTargetsForBothHitSlotsButCursorStillHitsThem()
        {
            var spawn = Vector3.right * 30f;
            CreateIsolatedPet(spawn);
            SetSimultaneousHits(2);
            var ignored = CreateTarget(spawn + Vector3.up * .75f, canBeAttackedByPets: false);
            var primary = CreateTarget(spawn + Vector3.right);
            var secondary = CreateTarget(spawn + Vector3.left * 1.5f);

            yield return Tick(.01f);
            Assert.That(CurrentTarget, Is.SameAs(primary), "The closest object is reserved for the player.");
            yield return Tick(.2f);
            Assert.That(primary.CurrentHealth, Is.EqualTo(primary.MaxHealth - 3L));
            Assert.That(secondary.CurrentHealth, Is.EqualTo(secondary.MaxHealth - 3L),
                "An ineligible target must not consume a secondary hit.");
            Assert.That(_combat.TryApplyPetDamage(_combat.CurrentRunId, ignored, 1L), Is.False);
            Assert.That(ignored.CurrentHealth, Is.EqualTo(ignored.MaxHealth));

            var cursor = new GameObject("Cursor").AddComponent<CircleCollider2D>();
            cursor.transform.SetParent(_combatRoot.transform, false);
            cursor.transform.position = ignored.transform.position;
            cursor.radius = .1f;
            _combat.AdvanceTime(_combat.PlayerCombatStatsRuntime.AutoAttackIntervalSeconds);
            Assert.That(_combat.TryAttack(cursor), Is.True);
            Assert.That(ignored.CurrentHealth, Is.EqualTo(ignored.MaxHealth));
            _combat.AdvanceTime(_combat.CursorAttackWindupSeconds);
            Assert.That(ignored.CurrentHealth, Is.LessThan(ignored.MaxHealth));
        }

        [UnityTest]
        public IEnumerator ReusedTargetLosesItsPendingPetHitWhenNewDefinitionDisablesPetAttacks()
        {
            var spawn = Vector3.right * 30f;
            CreateIsolatedPet(spawn);
            var target = CreateTarget(spawn + Vector3.right);
            yield return Tick(.01f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Windup));

            target.Initialize(new SpawnSnapshot("reserved", "pet-test", 10L, 1f, 1, 80, 0L,
                string.Empty, 0L, 0f, canBeAttackedByPets: false), _combat.CurrentRunId);
            yield return Tick(.2f);
            yield return Tick(1.2f);
            Assert.That(CurrentTarget, Is.Null);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));

            target.Initialize(new SpawnSnapshot("normal", "pet-test", 10L, 1f, 1, 80, 0L), _combat.CurrentRunId);
            yield return Tick(.12f);
            Assert.That(CurrentTarget, Is.SameAs(target), "A pooled target must use the new definition's default.");
        }

        [UnityTest]
        public IEnumerator WalkingPetStartsInMeleeRangeAndHitsItsOriginalTargetAfterASmallStep()
        {
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            // The target's radius is 0.5, so its edge is just beyond the 1.5 attack range.
            var target = CreateTarget(spawn + Vector3.right * 2.05f);
            yield return Tick(0.01f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Chase),
                "The extra reach at impact must not let an attack start early.");
            Assert.That(_pet.transform.position.x, Is.GreaterThan(spawn.x));

            yield return Tick(0.02f);
            yield return Tick(0.01f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Windup));
            Vector3 attackPosition = _pet.transform.position;
            var nearer = CreateTarget(attackPosition + Vector3.left);
            target.transform.position += Vector3.right * 0.1f;
            yield return Tick(0.1f);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));
            yield return Tick(0.08f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Recovery));
            Assert.That(_pet.transform.position, Is.EqualTo(attackPosition));
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 3L));
            Assert.That(nearer.CurrentHealth, Is.EqualTo(nearer.MaxHealth),
                "A closer enemy cannot take the primary target's pending hit.");
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void RepeatedAttacksHitOncePerSwingWhileAnEnemyKeepsRetreating(int fps)
        {
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            var target = CreateTarget(spawn + Vector3.right * 2.05f);
            var update = (System.Action)typeof(PetSkillController)
                .GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance)
                .CreateDelegate(typeof(System.Action), _skill);
            float step = 1f / fps;
            int swings = 0;
            float lastStart = -2f;
            // The sandbox pet hits for 3 every 1.2s. Keep the target moving
            // throughout windup and recovery, including the first range crossing.
            for (int frame = 0; frame < fps * 4; frame++)
            {
                target.transform.position += Vector3.right * (1.05f * step);
                Physics2D.SyncTransforms();
                _combat.AdvanceTime(step);
                var previous = _skill.State;
                update();
                if (previous == PetActionState.Windup || _skill.State != PetActionState.Windup) continue;
                Assert.That(_combat.ElapsedSeconds - lastStart, Is.GreaterThanOrEqualTo(1.1999f));
                lastStart = _combat.ElapsedSeconds;
                swings++;
            }
            Assert.That(swings, Is.EqualTo(4));
            Assert.That(target.MaxHealth - target.CurrentHealth, Is.EqualTo(3L * swings));
        }

        [UnityTest]
        public IEnumerator PendingHitsStillRejectLargeDodgesAndInvulnerability()
        {
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            MonsterCombatTarget target = CreateTarget(spawn + Vector3.right * 1.95f);
            yield return Tick(0.01f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Windup));
            target.transform.position = spawn + Vector3.right * 2.5f;
            yield return Tick(0.2f);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth),
                "A target whose edge is 2 units away has escaped even the 1.95 impact range.");
            Assert.That(_pet.transform.position, Is.EqualTo(spawn));
            target.transform.position = spawn + Vector3.right * 20f;
            yield return Tick(0.4f);
            yield return Tick(0.01f);
            Assert.That(CurrentTarget, Is.SameAs(target));
            Assert.That(_pet.transform.position.x, Is.GreaterThan(spawn.x),
                "Pursuit is independent of the old cursor leash, even beyond detection range.");

            target.transform.position = _pet.transform.position + Vector3.right;
            Physics2D.SyncTransforms();
            yield return Tick(0.7f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Windup));
            SetField(target, "_isVulnerable", false);
            yield return Tick(0.2f);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));
            yield return Tick(0.4f);
            Assert.That(CurrentTarget, Is.Null);

            SetField(target, "_isVulnerable", true);
            yield return Tick(0.7f);
            yield return Tick(0.2f);
            Assert.That(target.CurrentHealth, Is.LessThan(target.MaxHealth),
                "A nearby valid enemy must be hit without any cursor reference.");
        }

        [UnityTest]
        public IEnumerator DeadPrimaryReleasesThePetToChaseWithoutTransferringTheHitOrResettingCooldown()
        {
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            var primary = CreateTarget(spawn + Vector3.right, health: 1L);
            var next = CreateTarget(spawn + Vector3.right * 3.5f);
            yield return Tick(0.01f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Windup));
            Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, primary, 1L), Is.True);

            yield return Tick(0.09f);
            yield return Tick(0.05f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Chase));
            Assert.That(_pet.transform.position.x, Is.GreaterThan(spawn.x));
            next.transform.position = _pet.transform.position + Vector3.right;
            Physics2D.SyncTransforms();
            yield return Tick(0.06f);
            Assert.That(next.CurrentHealth, Is.EqualTo(next.MaxHealth),
                "The replacement is in range at the old impact time but was never attacked.");
            yield return Tick(0.9f);
            Assert.That(next.CurrentHealth, Is.EqualTo(next.MaxHealth));
            Assert.That(_skill.State, Is.Not.EqualTo(PetActionState.Windup));

            yield return Tick(0.15f);
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Windup));
            yield return Tick(0.2f);
            Assert.That(next.CurrentHealth, Is.EqualTo(next.MaxHealth - 3L));
        }

        [UnityTest]
        public IEnumerator DeadPrimaryLeavesOnlyTheOriginalSecondaryHitBudget()
        {
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            SetSimultaneousHits(2);
            var primary = CreateTarget(spawn + Vector3.right, health: 1L);
            var nearest = CreateTarget(spawn + Vector3.left * 1.2f);
            var other = CreateTarget(spawn + Vector3.right * 1.6f);
            yield return Tick(0.01f);
            Assert.That(CurrentTarget, Is.SameAs(primary));
            Assert.That(_skill.State, Is.EqualTo(PetActionState.Windup));
            Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, primary, 1L), Is.True);
            yield return Tick(0.1f);
            Assert.That(nearest.CurrentHealth, Is.EqualTo(nearest.MaxHealth));
            yield return Tick(0.08f);
            Assert.That(nearest.CurrentHealth, Is.EqualTo(nearest.MaxHealth - 3L));
            Assert.That(other.CurrentHealth, Is.EqualTo(other.MaxHealth),
                "Losing the primary target cannot give a two-target pet two secondary hits.");
        }

        [UnityTest]
        public IEnumerator DodgedPrimaryStillAllowsSecondaryHitsOnlyInOriginalMeleeRange()
        {
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            SetSimultaneousHits(3);
            var primary = CreateTarget(spawn + Vector3.right);
            var nearby = CreateTarget(spawn + Vector3.left * 1.5f);
            var outside = CreateTarget(spawn + Vector3.right * 2.1f);
            yield return Tick(0.01f);
            Assert.That(CurrentTarget, Is.SameAs(primary));
            primary.transform.position += Vector3.right * 5f;
            yield return Tick(0.2f);
            Assert.That(primary.CurrentHealth, Is.EqualTo(primary.MaxHealth));
            Assert.That(nearby.CurrentHealth, Is.EqualTo(nearby.MaxHealth - 3L));
            Assert.That(outside.CurrentHealth, Is.EqualTo(outside.MaxHealth),
                "Only the locked primary target gets extra reach at impact.");
        }

        [UnityTest]
        public IEnumerator AttackLocksPositionUntilSpineCompletesThenClearsAttackPose()
        {
#if UNITY_EDITOR
            SkillAudioTestUtil.Reset();
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn, true);
            MonsterCombatTarget target = CreateTarget(spawn + Vector3.right);
            yield return Tick(0.01f);
            SkeletonAnimation animation = _pet.GetComponent<SkeletonAnimation>();
            TrackEntry attack = animation.AnimationState.GetTrack(0);
            Assert.That(attack.Animation.Name, Is.EqualTo("Attack"));
            animation.timeScale = 0f;
            attack.TrackTime = attack.AnimationEnd - 0.01f;
            target.transform.position = spawn + Vector3.right * 5f;

            // The combat timer has ended, but the actual Spine motion has not.
            yield return Tick(0.6f);
            Assert.That(attack.IsComplete, Is.False);
            Assert.That(SkillAudioTestUtil.WasAssigned(SoundCue.Pet), Is.False,
                "An attack whose target left range must not play impact audio.");
            Assert.That(_pet.transform.position, Is.EqualTo(spawn));
            Assert.That(animation.AnimationState.GetTrack(0), Is.SameAs(attack));

            attack.TrackTime = attack.AnimationEnd;
            yield return Tick(0.01f);
            Assert.That(_pet.transform.position, Is.EqualTo(spawn),
                "The completion frame must clear the attack pose before locomotion resumes.");
            TrackEntry idle = animation.AnimationState.GetTrack(0);
            Assert.That(idle.Animation.Name, Is.EqualTo("Idle"));
            Assert.That(idle.MixDuration, Is.Zero,
                "The source asset's 0.2-second attack crossfade must not follow the moving root.");
            yield return Tick(0.1f);
            Assert.That(_pet.transform.position.x, Is.GreaterThan(spawn.x));
            Assert.That(animation.AnimationState.GetTrack(0).Animation.Name, Is.EqualTo("Walk"));
#else
            Assert.Ignore("Requires the authored BabyDragon Spine prefab.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator FastConsecutiveAttacksRestartSpineAndApplyOneHitEach()
        {
#if UNITY_EDITOR
            SkillAudioTestUtil.Reset();
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn, true);
            SkillBalanceSettings settings = _skill.CaptureBalanceSettings();
            settings.Values.Find(value => value.Id == "attackIntervalSeconds").Value = 0.5f;
            Assert.That(_skill.ApplyBalanceSettings(_combat, _combat.CurrentRunId, 1UL,
                settings), Is.True);
            object runtime = typeof(PetSkillController).GetField("_runtime",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_skill);
            long petDamage = (long)runtime.GetType().GetProperty("Damage",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runtime);
            Assert.That(petDamage, Is.EqualTo(3L),
                "Pet damage is its own authored stat; player attack power must not multiply it.");
            MonsterCombatTarget target = CreateTarget(spawn + Vector3.right);
            yield return Tick(0.01f);
            Assert.That(SkillAudioTestUtil.WasAssigned(SoundCue.Pet), Is.False,
                "Starting the attack animation must not play the impact yet.");
            SkeletonAnimation animation = _pet.GetComponent<SkeletonAnimation>();
            animation.timeScale = 0f;
            TrackEntry first = animation.AnimationState.GetTrack(0);
            first.TrackTime = 0.2f;
            yield return Tick(0.2f);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 3L));
            Assert.That(SkillAudioTestUtil.WasAssigned(SoundCue.Pet), Is.True,
                "A successful pet hit should request its own sound.");
            Assert.That(SkillAudioTestUtil.WasAssigned(SoundCue.CombatHit), Is.False,
                "The pet sound replaces the ordinary noncritical hit sound.");
            first.TrackTime = first.AnimationEnd;
            yield return Tick(0.31f);
            yield return Tick(0.01f);
            TrackEntry second = animation.AnimationState.GetTrack(0);
            Assert.That(second.Animation.Name, Is.EqualTo("Attack"));
            Assert.That(second.TrackTime, Is.Zero, "Each non-looping attack must restart.");
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 3L));
            second.TrackTime = 0.2f;
            yield return Tick(0.2f);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth - 6L));
            Assert.That(_pet.transform.position, Is.EqualTo(spawn));
#else
            Assert.Ignore("Requires the authored BabyDragon Spine prefab.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator StalePhysicsPositionCannotStartAnOutOfRangeAttack()
        {
            Vector3 spawn = new Vector3(30f, 0f, 0f);
            CreateIsolatedPet(spawn);
            MonsterCombatTarget target = CreateTarget(spawn + Vector3.right);
            SetField(_skill, "_target", target);
            Physics2D.SyncTransforms();
            target.transform.position = spawn + Vector3.right * 5f;
            // Invoke in this frame before a physics step can synchronize the collider.
            typeof(PetSkillController).GetMethod("LateUpdate",
                BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_skill, null);
            Assert.That(_skill.State, Is.Not.EqualTo(PetActionState.Windup));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PauseAndRestartPreserveSpawnAndRejectOldRunTargets()
        {
            Vector3 spawn = new Vector3(30f, -2f, 0f);
            CreateIsolatedPet(spawn);
            MonsterCombatTarget target = CreateTarget(spawn + Vector3.right * 5f);
            yield return Tick(0.5f);
            Vector3 chasingPosition = _pet.transform.position;
            Assert.That(chasingPosition.x, Is.GreaterThan(spawn.x));
            Assert.That(_combat.PauseRun(), Is.True);
            yield return Tick(2f);
            Assert.That(_pet.transform.position, Is.EqualTo(chasingPosition));
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));
            Assert.That(_combat.ResumeRun(), Is.True);
            Assert.That(_combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);

            StartIsolatedRun("pet-restart");
            yield return Tick(0.01f);
            Assert.That(_pet.transform.position, Is.EqualTo(spawn));
            Assert.That(CurrentTarget, Is.Null, "An old run's enemy must not be acquired.");
            target = CreateTarget(spawn + Vector3.right);
            yield return Tick(0.11f);
            Assert.That(CurrentTarget, Is.SameAs(target));
            Assert.That(_combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
            yield return Tick(1f);
            Assert.That(target.CurrentHealth, Is.EqualTo(target.MaxHealth));
            Assert.That(_skill.IsPetVisible, Is.False);
            Assert.That(_skill.ActiveEffectCount, Is.Zero);
        }

        private MonsterCombatTarget CurrentTarget => (MonsterCombatTarget)
            typeof(PetSkillController).GetField("_target",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_skill);

        private void CreateIsolatedPet(Vector3 spawn, bool withSpine = false)
        {
            _combatRoot = new GameObject("Pet autonomous combat test");
            _combat = _combatRoot.AddComponent<CombatRunController>();
            _combat.enabled = false; // Advance only the explicit test clock.
#if UNITY_EDITOR
            _pet = withSpine ? Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/DownLoadAssets/2D Characters-PetPack4/Scene/Spine GameObject (BabyDragon) (1).prefab")) :
                new GameObject("IndependentBabyDragon");
#else
            _pet = new GameObject("IndependentBabyDragon");
#endif
            _pet.transform.position = spawn;
            _effectPrefab = new GameObject("TestImpact");
            _effectPrefab.SetActive(false);
            var skillObject = new GameObject("PetController");
            skillObject.SetActive(false);
            skillObject.transform.SetParent(_combatRoot.transform, false);
            _skill = skillObject.AddComponent<PetSkillController>();
            SetField(_skill, "petRoot", _pet.transform);
            SetUpImpactPool(_skill);
            skillObject.SetActive(true);
            StartIsolatedRun("pet-autonomous");
        }

        private void SetUpImpactPool(PetSkillController skill)
        {
            Transform pool = new GameObject("ImpactPool").transform;
            pool.SetParent(skill.transform, false);
            _effectPrefab.transform.SetParent(pool, false);
            SetField(skill, "impactPool", pool);
        }

        private void StartIsolatedRun(string runId)
        {
            Assert.That(_combat.PrepareRun(new RunRequest(runId, 30f),
                new CombatSnapshot(10L, 1f, 0.2f, 1)), Is.True);
            Assert.That(_combat.ConfigureSkills(new[]
            {
                new SkillCombatSnapshot(PetSkillController.SkillId, true)
            }), Is.True);
            Assert.That(_combat.CommitStart(), Is.True);
        }

        private void SetSimultaneousHits(int count)
        {
            Assert.That(_combat.ConfigureSkills(new[]
            {
                new SkillCombatSnapshot(PetSkillController.SkillId, true,
                    new[] { new SkillStatUpgrade("simultaneousHits", count - 1) })
            }), Is.True);
        }

        private MonsterCombatTarget CreateTarget(Vector3 position, float radius = 0.5f, long health = 1000L,
            bool canBeAttackedByPets = true)
        {
            var root = new GameObject("Pet test enemy");
            root.transform.SetParent(_combatRoot.transform, false);
            root.transform.position = position;
            CircleCollider2D hitArea = root.AddComponent<CircleCollider2D>();
            hitArea.radius = radius;
            hitArea.isTrigger = true;
            var target = root.AddComponent<MonsterCombatTarget>();
            target.Initialize(new SpawnSnapshot("pet-test", "pet-test", health,
                1f, 1, 80, 0L, string.Empty, 0L, 0f, canBeAttackedByPets: canBeAttackedByPets), _combat.CurrentRunId);
            return target;
        }

        private IEnumerator Tick(float seconds)
        {
            _combat.AdvanceTime(seconds);
            yield return null;
        }

        private static void SetField(object instance, string name, object value)
        {
            FieldInfo field = instance.GetType().GetField(name,
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(instance, value);
        }
    }
}
