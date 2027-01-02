using System.Collections;
using System.Reflection;
using CursorHunter.Audio;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CursorHunter.Combat.Tests
{
    public sealed class TornadoSkillPlayModeTests
    {
        private Scene _sandboxScene;
        private float _listenerVolume;

        [UnitySetUp]
        public IEnumerator SilenceAutomatedPlayback()
        {
            _listenerVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            SkillAudioTestUtil.Reset();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnloadSandbox()
        {
            if (_sandboxScene.IsValid() && _sandboxScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_sandboxScene);
            SkillAudioTestUtil.Reset();
            AudioListener.volume = _listenerVolume;
        }

        [UnityTest]
        public IEnumerator SceneInspectorAcquisitionAndBaseBalanceRunLockedSkill()
        {
#if UNITY_EDITOR
            _sandboxScene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Combat/Scenes/CombatSandbox.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;

            CursorHitEffectSandbox sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            CombatRunController combat = sandbox.GetComponent<CombatRunController>();
            TornadoSkillController controller =
                sandbox.GetComponentInChildren<TornadoSkillController>(true);
            Assert.That(controller, Is.Not.Null);
            typeof(TornadoSkillController).GetField("editorSkillAcquired",
                BindingFlags.NonPublic | BindingFlags.Instance).SetValue(controller, true);
            SetBaseStat(controller, "Count", 3);
            combat.ConfigureSkills(
                new[] { new SkillCombatSnapshot(TornadoSkillController.SkillId, false) });

            combat.AdvanceTime(1.05f);
            yield return null;
            Assert.That(controller.ActiveObjectCount, Is.EqualTo(3));
            Assert.That(SkillAudioTestUtil.PlayingCount(SoundCue.TornadoWind), Is.EqualTo(1),
                "Simultaneous tornadoes must share one wind loop.");
            Assert.That(SoundEffects.HasClip(SoundCue.TornadoCast), Is.False);
            var windRoot = GameObject.Find("CursorHunter_SoundEffects");
            var windClip = System.Array.Find(Resources.Load<SoundCatalog>("Audio/SoundCatalog").entries,
                entry => entry.cue == SoundCue.TornadoWind).clip;
            var wind = System.Array.Find(windRoot.GetComponents<AudioSource>(),
                source => source.clip == windClip && source.isPlaying);
            Assert.That(wind, Is.Not.Null);
            Assert.That(wind.loop, Is.True);
            Assert.That(combat.PauseRun(), Is.True);
            yield return null;
            Assert.That(wind.isPlaying, Is.False);
            Assert.That(combat.ResumeRun(), Is.True);
            yield return null;
            Assert.That(wind.isPlaying, Is.True);
            combat.ConfigureSkills(null);
            combat.AdvanceTime(1.05f);
            yield return null;
            Assert.That(controller.ActiveObjectCount, Is.EqualTo(3),
                "The Inspector acquisition should work without a progression skill list.");
            Assert.That(SkillAudioTestUtil.PlayingCount(SoundCue.TornadoWind), Is.EqualTo(1));
            TornadoObject tornado = null;
            foreach (TornadoObject candidate in controller.GetComponentsInChildren<TornadoObject>(true))
            {
                if (!candidate.IsActive) continue;
                tornado = candidate;
                break;
            }
            Assert.That(tornado, Is.Not.Null);
            float capturedMoveSpeed = CapturedMoveSpeed(controller);
            SetBaseStat(controller, "MoveSpeedWorldUnitsPerSecond", 0f);
            Vector3 before = tornado.transform.position;
            combat.AdvanceTime(0.2f);
            yield return null;
            Assert.That(CapturedMoveSpeed(controller),
                Is.EqualTo(capturedMoveSpeed));
            Assert.That(Vector3.Distance(tornado.transform.position, before),
                Is.GreaterThan(0.01f),
                "An Inspector edit must not change the active run snapshot.");
            SetBaseStat(controller, "MoveSpeedWorldUnitsPerSecond", 2f);
            combat.AdvanceTime(0.2f);
            yield return null;
            Assert.That(CapturedMoveSpeed(controller),
                Is.EqualTo(capturedMoveSpeed));
            combat.AdvanceTime(4.05f);
            yield return null;
            Assert.That(tornado.transform.localScale.x, Is.InRange(0.3f, 0.8f),
                "The tornado should shrink during its final second.");
            typeof(TornadoSkillController).GetField("editorSkillAcquired",
                BindingFlags.NonPublic | BindingFlags.Instance).SetValue(controller, false);
            combat.ConfigureSkills(
                new[] { new SkillCombatSnapshot(TornadoSkillController.SkillId, false) });
            Assert.That(controller.ActiveObjectCount, Is.Zero,
                "A locked skill must stop once the Editor acquisition toggle is off.");
            // After reconfiguration the original source may be playing an unrelated hit.
            Assert.That(SkillAudioTestUtil.PlayingCount(SoundCue.TornadoWind), Is.Zero,
                "Stopping the skill must stop its wind loop.");
            Assert.That(tornado.transform.localScale, Is.EqualTo(Vector3.one),
                "Returning to the pool should restore the prefab scale.");
            combat.TryAbortRun(RunEndReason.UserExit, default, out _);
#else
            Assert.Ignore("Inspector acquisition is available only in the Unity Editor.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator OverlappingTornadoesStackDamageShareImpactAudioAndReturnToPool()
        {
#if UNITY_EDITOR
            _sandboxScene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Combat/Scenes/CombatSandbox.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;

            CursorHitEffectSandbox sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            Assert.That(sandbox, Is.Not.Null);
            CombatRunController combat = sandbox.GetComponent<CombatRunController>();
            sandbox.enabled = false;
            combat.enabled = false;
            MonsterCombatTarget[] targets = sandbox.GetComponentsInChildren<MonsterCombatTarget>();
            foreach (var enemy in targets) enemy.gameObject.SetActive(false);
            TornadoSkillController controller =
                sandbox.GetComponentInChildren<TornadoSkillController>(true);
            Assert.That(controller, Is.Not.Null,
                "The controller must already be placed in the scene.");
            SetBaseStat(controller, "Count", 2);
            SetBaseStat(controller, "MoveSpeedWorldUnitsPerSecond", 0f);
            SetBaseStat(controller, "HitIntervalSeconds", 0.5f);
            combat.ConfigureSkills(
                new[] { new SkillCombatSnapshot(TornadoSkillController.SkillId,
                    true, new[] { new SkillStatUpgrade("count", 1f) }) });
            Assert.That(sandbox.GetComponentsInChildren<TornadoSkillController>(true),
                Has.Length.EqualTo(1), "Starting a run must reuse the scene controller.");

            combat.AdvanceTime(1.05f);
            yield return null;
            Assert.That(controller.ActiveObjectCount, Is.EqualTo(3));
            TornadoObject[] objects = controller.GetComponentsInChildren<TornadoObject>(true);
            MonsterCombatTarget target = targets[0];
            target.gameObject.SetActive(true);
            target.enabled = false;
            BoxCollider2D targetHitbox = target.transform.Find("HitArea").GetComponent<BoxCollider2D>();
            targetHitbox.size = new Vector2(0.1f, 0.1f);
            Physics2D.SyncTransforms();
            int activeCount = 0;
            foreach (TornadoObject tornado in objects)
            {
                if (!tornado.IsActive) continue;
                BoxCollider2D hitbox = tornado.transform.Find("HitArea").GetComponent<BoxCollider2D>();
                Assert.That(hitbox.isTrigger, Is.True);
                Assert.That(hitbox.size, Is.EqualTo(new Vector2(3f, 3f)));
                // Inside the square corner, outside the former radius 1.5 circle.
                tornado.transform.position = targetHitbox.bounds.center -
                    new Vector3(1.3f, 1.3f, 0f);
                activeCount++;
            }
            Assert.That(activeCount, Is.EqualTo(3));
            Physics2D.SyncTransforms();

            SkillAudioTestUtil.Reset();
            var vulnerability = typeof(MonsterCombatTarget).GetMethod("SetVulnerable",
                BindingFlags.Instance | BindingFlags.NonPublic);
            vulnerability.Invoke(target, new object[] { false });
            yield return null;
            Assert.That(SkillAudioTestUtil.WasAssigned(SoundCue.TornadoHit), Is.False,
                "A hit that applies no damage must not request an impact sound.");
            vulnerability.Invoke(target, new object[] { true });

            int skillHits = 0;
            int simultaneousImpacts = 0;
            combat.DamageApplied += hit =>
            {
                if (hit.Source == CombatDamageSource.Skill && ReferenceEquals(hit.Target, target))
                {
                    skillHits++;
                    if (skillHits == activeCount)
                        simultaneousImpacts = SkillAudioTestUtil.PlayingCount(SoundCue.TornadoHit);
                }
            };
            combat.AdvanceTime(0.01f);
            yield return null;
            Assert.That(skillHits, Is.EqualTo(3),
                "Each tornado should hit immediately on the first vulnerable frame.");
            Assert.That(simultaneousImpacts, Is.EqualTo(1),
                "All three tornadoes deal damage, sharing one impact sound on the same frame.");
            combat.AdvanceTime(0.25f);
            yield return null;
            Assert.That(skillHits, Is.EqualTo(3));
            combat.AdvanceTime(0.3f);
            yield return null;
            Assert.That(skillHits, Is.EqualTo(6));

            Assert.That(combat.PauseRun(), Is.True);
            combat.AdvanceTime(2f);
            yield return null;
            Assert.That(skillHits, Is.EqualTo(6));
            Assert.That(combat.ResumeRun(), Is.True);
            combat.AdvanceTime(0.55f);
            yield return null;
            Assert.That(skillHits, Is.EqualTo(9));

            Assert.That(combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
            yield return null;
            Assert.That(controller.ActiveObjectCount, Is.Zero);
            Assert.That(controller.PooledObjectCount, Is.GreaterThanOrEqualTo(3));
            Assert.That(skillHits, Is.EqualTo(9));
#else
            Assert.Ignore("The sandbox scene is loaded through the Editor PlayMode runner.");
            yield break;
#endif
        }

#if UNITY_EDITOR
        private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;

        private IEnumerator LoadManualSandbox()
        {
            _sandboxScene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Combat/Scenes/CombatSandbox.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            sandbox.enabled = false;
            sandbox.GetComponent<CombatRunController>().enabled = false;
        }

        private static MonsterCombatTarget Target(TornadoObject tornado) =>
            (MonsterCombatTarget)typeof(TornadoObject).GetField("_target", InstanceFields).GetValue(tornado);

        private static void SetCourse(TornadoObject tornado, Vector2 position, Vector2 direction)
        {
            tornado.transform.position = position;
            typeof(TornadoObject).GetField("_direction", InstanceFields).SetValue(tornado, direction);
        }

        [UnityTest]
        public IEnumerator ContinuousContactTracksEachEnemyAndNeverPaysMissedTicks()
        {
            yield return LoadManualSandbox();
            var sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            var combat = sandbox.GetComponent<CombatRunController>();
            var skill = sandbox.GetComponentInChildren<TornadoSkillController>();
            var targets = sandbox.GetComponentsInChildren<MonsterCombatTarget>();
            foreach (var target in targets) target.gameObject.SetActive(false);
            SetBaseStat(skill, "FirstCastDelaySeconds", 0f);
            SetBaseStat(skill, "MoveSpeedWorldUnitsPerSecond", 0f);
            Assert.IsTrue(combat.ConfigureSkills(new[] { new SkillCombatSnapshot(TornadoSkillController.SkillId, true) }));
            var tick = typeof(TornadoSkillController).GetMethod("LateUpdate", InstanceFields);
            void Step(float seconds)
            {
                combat.AdvanceTime(seconds);
                Physics2D.SyncTransforms();
                tick.Invoke(skill, null);
            }
            Step(0f);
            var tornado = skill.GetComponentInChildren<TornadoObject>();
            tornado.transform.position = Vector3.zero;
            var hits = new int[2];
            combat.DamageApplied += hit =>
            {
                if (hit.Source != CombatDamageSource.Skill) return;
                for (int i = 0; i < 2; i++)
                    if (ReferenceEquals(hit.Target, targets[i])) hits[i]++;
            };
            foreach (var target in targets) target.transform.position = Vector3.zero;
            targets[0].gameObject.SetActive(true);
            targets[0].transform.Find("HitArea").gameObject.AddComponent<CircleCollider2D>().isTrigger = true;
            Step(.02f);
            targets[1].gameObject.SetActive(true);
            Step(.05f);
            CollectionAssert.AreEqual(new[] { 1, 1 }, hits);
            Step(.05f);
            CollectionAssert.AreEqual(new[] { 2, 1 }, hits);
            targets[0].transform.position = Vector3.right * 20f;
            Step(.05f);
            CollectionAssert.AreEqual(new[] { 2, 2 }, hits);
            Assert.IsTrue(combat.PauseRun());
            Step(1f);
            Assert.IsTrue(combat.ResumeRun());
            Step(.6f);
            CollectionAssert.AreEqual(new[] { 2, 3 }, hits);
            targets[0].transform.position = Vector3.zero;
            Step(.01f);
            CollectionAssert.AreEqual(new[] { 3, 3 }, hits);
            targets[0].transform.position = Vector3.right * 20f;
            Step(.11f);
            targets[0].transform.position = Vector3.zero;
            Step(.08f);
            Assert.That(hits[0], Is.EqualTo(4));
            Step(.02f);
            Assert.That(hits[0], Is.EqualTo(4), "Re-entry starts a fresh interval.");
            Step(.08f);
            Assert.That(hits[0], Is.EqualTo(5));
            Assert.IsTrue(combat.TryAbortRun(RunEndReason.UserExit, default, out _));
            Assert.That((IDictionary)typeof(TornadoObject).GetField("_hits", InstanceFields)
                .GetValue(tornado), Is.Empty);
        }

        [UnityTest]
        public IEnumerator SearchSpreadsAcrossEligibleEnemiesAndResumesAfterLosingTargets()
        {
            yield return LoadManualSandbox();
            var sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            var combat = sandbox.GetComponent<CombatRunController>();
            var skill = sandbox.GetComponentInChildren<TornadoSkillController>();
            var targets = sandbox.GetComponentsInChildren<MonsterCombatTarget>();
            foreach (var target in targets) target.gameObject.SetActive(false);
            SetBaseStat(skill, "Count", 2);
            SetBaseStat(skill, "FirstCastDelaySeconds", 0f);
            Assert.IsTrue(combat.ConfigureSkills(new[] { new SkillCombatSnapshot(TornadoSkillController.SkillId, true) }));
            var tick = typeof(TornadoSkillController).GetMethod("LateUpdate", InstanceFields);
            void Step(float delta)
            {
                combat.AdvanceTime(delta);
                tick.Invoke(skill, null);
            }
            Step(0f);
            var tornadoes = skill.GetComponentsInChildren<TornadoObject>();
            Assert.That(tornadoes.Length, Is.EqualTo(2));
            foreach (var tornado in tornadoes) SetCourse(tornado, Vector2.zero, Vector2.up);
            for (int i = 0; i < 5; i++)
            {
                targets[i].gameObject.SetActive(true);
                targets[i].transform.position = new Vector3(i + 0.5f, -0.5f);
            }
            typeof(MonsterCombatTarget).GetMethod("MarkAsTraitBomb", InstanceFields).Invoke(targets[0], null);
            typeof(MonsterCombatTarget).GetMethod("SetVulnerable", InstanceFields).Invoke(targets[1], new object[] { false });
            Step(0.29f);
            foreach (var tornado in tornadoes)
            {
                Assert.IsNull(Target(tornado));
                Assert.That(tornado.transform.position.y, Is.GreaterThan(0f));
            }
            Step(0.02f);
            CollectionAssert.AreEquivalent(new[] { targets[2], targets[3] },
                new[] { Target(tornadoes[0]), Target(tornadoes[1]) });
            targets[2].Unregister();
            targets[3].gameObject.SetActive(false);
            Step(0.05f);
            foreach (var tornado in tornadoes) Assert.IsNull(Target(tornado));
            Step(0.26f);
            foreach (var tornado in tornadoes) Assert.That(Target(tornado), Is.SameAs(targets[4]));
            targets[4].gameObject.SetActive(false);
            foreach (var tornado in tornadoes) SetCourse(tornado, Vector2.zero, Vector2.right);
            Step(2.95f);
            Vector2 beforeTurn = tornadoes[0].transform.position;
            Step(0.1f);
            Vector2 drift = (Vector2)tornadoes[0].transform.position - beforeTurn;
            Assert.That(drift.magnitude, Is.EqualTo(0.1f).Within(0.001f));
            Assert.That(Vector2.Angle(Vector2.right, drift), Is.LessThanOrEqualTo(24.01f));
            targets[4].gameObject.SetActive(true);
            Step(0.21f);
            foreach (var tornado in tornadoes) Assert.That(Target(tornado), Is.SameAs(targets[4]));
            Assert.IsTrue(combat.TryAbortRun(RunEndReason.UserExit, default, out _));
            foreach (var tornado in tornadoes) Assert.IsNull(Target(tornado));
        }

        [UnityTest]
        public IEnumerator SteeringLimitsTheTurnAndCarriesMomentumThroughTheTarget()
        {
            yield return LoadManualSandbox();
            var sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            var combat = sandbox.GetComponent<CombatRunController>();
            var skill = sandbox.GetComponentInChildren<TornadoSkillController>();
            var targets = sandbox.GetComponentsInChildren<MonsterCombatTarget>();
            for (int i = 1; i < targets.Length; i++) targets[i].gameObject.SetActive(false);
            targets[0].transform.position = new Vector3(0f, 2.5f);
            SetBaseStat(skill, "FirstCastDelaySeconds", 0f);
            SetBaseStat(skill, "MoveSpeedWorldUnitsPerSecond", 4f);
            Assert.IsTrue(combat.ConfigureSkills(new[] { new SkillCombatSnapshot(TornadoSkillController.SkillId, true) }));
            var tick = typeof(TornadoSkillController).GetMethod("LateUpdate", InstanceFields);
            void Step(float delta)
            {
                combat.AdvanceTime(delta);
                tick.Invoke(skill, null);
            }
            Step(0f);
            var tornado = skill.GetComponentInChildren<TornadoObject>();
            Assert.That(Target(tornado), Is.SameAs(targets[0]));
            SetCourse(tornado, Vector2.zero, Vector2.right);
            Step(0.1f);
            Vector2 movement = tornado.transform.position;
            Assert.That(movement.magnitude, Is.EqualTo(0.4f).Within(0.001f));
            Assert.That(Vector2.SignedAngle(Vector2.right, movement), Is.EqualTo(24f).Within(0.01f));

            targets[0].transform.position = new Vector3(0f, -0.5f);
            SetCourse(tornado, Vector2.left * 0.6f, Vector2.right);
            Step(0.1f);
            Assert.IsTrue(combat.PauseRun());
            Vector3 pausedAt = tornado.transform.position;
            Step(1f);
            Assert.That(tornado.transform.position, Is.EqualTo(pausedAt));
            Assert.IsTrue(combat.ResumeRun());
            for (int i = 0; i < 4; i++) Step(0.1f);
            Assert.That(tornado.transform.position.x, Is.EqualTo(1.4f).Within(0.001f));
            Assert.That(tornado.transform.position.y, Is.Zero.Within(0.001f));
            Assert.IsTrue(combat.TryAbortRun(RunEndReason.UserExit, default, out _));
            Assert.That(typeof(TornadoObject).GetField("_coastRemaining", InstanceFields)
                .GetValue(tornado), Is.EqualTo(0f));
        }
#endif

        private static float CapturedMoveSpeed(TornadoSkillController controller)
        {
            PropertyInfo property = typeof(TornadoSkillController).GetProperty(
                "MoveSpeedWorldUnitsPerSecond",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(property, Is.Not.Null);
            return (float)property.GetValue(controller);
        }

        private static void SetBaseStat(TornadoSkillController controller,
            string name, object value)
        {
            FieldInfo field = typeof(TornadoSkillController).GetField("baseStat",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null);
            object basis = field.GetValue(controller);
            FieldInfo statField = basis.GetType().GetField(name,
                BindingFlags.Public | BindingFlags.Instance);
            Assert.That(statField, Is.Not.Null, name);
            statField.SetValue(basis, value);
            field.SetValue(controller, basis);
        }
    }
}
