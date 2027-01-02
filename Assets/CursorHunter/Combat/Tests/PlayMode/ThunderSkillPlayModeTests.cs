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
    public sealed class ThunderSkillPlayModeTests
    {
        private Scene _sandboxScene;

        [UnityTearDown]
        public IEnumerator UnloadSandbox()
        {
            if (_sandboxScene.IsValid() && _sandboxScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_sandboxScene);
        }

        [UnityTest]
        public IEnumerator ThunderSoundStartsAtImpact()
        {
#if UNITY_EDITOR
            yield return LoadSandbox();
            var sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            var combat = sandbox.GetComponent<CombatRunController>();
            var controller = sandbox.GetComponentInChildren<ThunderSkillController>(true);
            SetField(sandbox, "_autoHit", false);
            SetField(controller, "editorSkillAcquired", true);
            SetBaseStat(controller, "ImpactDelaySeconds", 0.5f);
            SetBaseStat(controller, "EffectDurationSeconds", 0.8f);
            var audioRoot = GameObject.Find("CursorHunter_SoundEffects");
            if (audioRoot != null) Object.DestroyImmediate(audioRoot);
            typeof(SoundEffects).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            var catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            var clip = System.Array.Find(catalog.entries, entry => entry.cue == SoundCue.Thunder).clip;
            Assert.That(clip, Is.Not.Null);
            bool ThunderPlaying()
            {
                var root = GameObject.Find("CursorHunter_SoundEffects");
                return root != null && System.Array.Exists(root.GetComponents<AudioSource>(),
                    source => source.isPlaying && source.clip == clip);
            }

            combat.ConfigureSkills(null);
            combat.AdvanceTime(0.01f);
            yield return null;
            Assert.That(controller.ActiveEffectCount, Is.EqualTo(1));
            Assert.That(ThunderPlaying(), Is.False);
            combat.AdvanceTime(0.2f);
            yield return null;
            Assert.That(ThunderPlaying(), Is.False);
            combat.AdvanceTime(0.35f);
            yield return null;
            Assert.That(ThunderPlaying(), Is.True);
            var thunderSource = System.Array.Find(GameObject.Find("CursorHunter_SoundEffects").GetComponents<AudioSource>(),
                source => source.isPlaying && source.clip == clip);
            Assert.That(thunderSource.volume, Is.EqualTo(0.2f).Within(0.001f));
            combat.TryAbortRun(RunEndReason.UserExit, default, out _);
#else
            Assert.Ignore("The sandbox scene is loaded through the Editor PlayMode runner.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator TracksOneTargetAndStrikesOnceAfterPause()
        {
#if UNITY_EDITOR
            yield return LoadSandbox();
            CursorHitEffectSandbox sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            CombatRunController combat = sandbox.GetComponent<CombatRunController>();
            ThunderSkillController controller =
                sandbox.GetComponentInChildren<ThunderSkillController>(true);
            Assert.That(controller, Is.Not.Null);
            SetField(sandbox, "_autoHit", false);
            SetField(controller, "editorSkillAcquired", true);
            SetBaseStat(controller, "ImpactDelaySeconds", 0.5f);
            SetBaseStat(controller, "EffectDurationSeconds", 0.8f);
            combat.ConfigureSkills(null);

            combat.AdvanceTime(0.01f);
            yield return null;
            Assert.That(controller.ActiveEffectCount, Is.EqualTo(1));
            ThunderEffect effect = ActiveEffect(controller);
            MonsterCombatTarget primary = TargetOf(effect);
            Assert.That(primary, Is.Not.Null);
            Transform hitPoint = effect.transform.Find(
                "Visual_FX_Cartoon_Thunder/Particle System/HitPoint");
            Assert.That(hitPoint, Is.Not.Null);
            AssertHitPointAtVisualCenter(primary, hitPoint);
            MonsterCombatTarget secondary = null;
            foreach (MonsterCombatTarget candidate in sandbox.GetComponentsInChildren<MonsterCombatTarget>())
                if (candidate != primary) { secondary = candidate; break; }
            Assert.That(secondary, Is.Not.Null);
            primary.enabled = false;
            secondary.enabled = false;
            primary.transform.position = new Vector3(2f, 0f, 0f);
            secondary.transform.position = new Vector3(10f, 0f, 0f);

            int primaryHits = 0;
            int secondaryHits = 0;
            combat.DamageApplied += hit =>
            {
                if (hit.Source != CombatDamageSource.Skill) return;
                if (ReferenceEquals(hit.Target, primary)) primaryHits++;
                if (ReferenceEquals(hit.Target, secondary)) secondaryHits++;
            };
            combat.AdvanceTime(0.2f);
            yield return null;
            Assert.That(effect.transform.position.x, Is.EqualTo(2f).Within(0.01f));
            AssertHitPointAtVisualCenter(primary, hitPoint);
            Assert.That(combat.PauseRun(), Is.True);
            combat.AdvanceTime(5f);
            yield return null;
            Assert.That(primaryHits + secondaryHits, Is.Zero);
            Assert.That(combat.ResumeRun(), Is.True);
            combat.AdvanceTime(0.35f);
            yield return null;
            Assert.That(primaryHits, Is.EqualTo(1));
            Assert.That(secondaryHits, Is.Zero);

            combat.AdvanceTime(0.3f);
            yield return null;
            Assert.That(controller.ActiveEffectCount, Is.Zero);
            Assert.That(combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
            Assert.That(primaryHits, Is.EqualTo(1));
#else
            Assert.Ignore("The sandbox scene is loaded through the Editor PlayMode runner.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator DeadTargetLeavesVisualAtLastPositionWithoutSplash()
        {
#if UNITY_EDITOR
            yield return LoadSandbox();
            CursorHitEffectSandbox sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            CombatRunController combat = sandbox.GetComponent<CombatRunController>();
            ThunderSkillController controller =
                sandbox.GetComponentInChildren<ThunderSkillController>(true);
            SetField(sandbox, "_autoHit", false);
            SetField(controller, "editorSkillAcquired", true);
            SetBaseStat(controller, "ImpactDelaySeconds", 0.5f);
            combat.ConfigureSkills(null);
            combat.AdvanceTime(0.01f);
            yield return null;

            ThunderEffect effect = ActiveEffect(controller);
            MonsterCombatTarget primary = TargetOf(effect);
            MonsterCombatTarget secondary = null;
            foreach (MonsterCombatTarget candidate in sandbox.GetComponentsInChildren<MonsterCombatTarget>())
                if (candidate != primary) { secondary = candidate; break; }
            Assert.That(secondary, Is.Not.Null);
            primary.enabled = false;
            secondary.enabled = false;
            primary.transform.position = new Vector3(2f, 0f, 0f);
            secondary.transform.position = new Vector3(2f, 0f, 0f);
            combat.AdvanceTime(0.2f);
            yield return null;
            Assert.That(effect.transform.position.x, Is.EqualTo(2f).Within(0.01f));

            int skillHits = 0;
            combat.DamageApplied += hit =>
            {
                if (hit.Source == CombatDamageSource.Skill) skillHits++;
            };
            Assert.That(primary.ApplyDamage(primary.RunId, long.MaxValue,
                out _, out bool killed), Is.True);
            Assert.That(killed, Is.True);
            primary.transform.position = new Vector3(4f, 0f, 0f);
            combat.AdvanceTime(0.35f);
            yield return null;
            Assert.That(effect.transform.position.x, Is.EqualTo(2f).Within(0.01f));
            Assert.That(skillHits, Is.Zero);
            combat.TryAbortRun(RunEndReason.UserExit, default, out _);
#else
            Assert.Ignore("The sandbox scene is loaded through the Editor PlayMode runner.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator ReadySkillWaitsWithoutSpendingCooldownWhenNoEnemyExists()
        {
#if UNITY_EDITOR
            yield return LoadSandbox();
            CursorHitEffectSandbox sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            CombatRunController combat = sandbox.GetComponent<CombatRunController>();
            ThunderSkillController controller =
                sandbox.GetComponentInChildren<ThunderSkillController>(true);
            SetField(sandbox, "_autoHit", false);
            MonsterCombatTarget[] targets = sandbox.GetComponentsInChildren<MonsterCombatTarget>();
            Assert.That(targets.Length, Is.GreaterThan(0));
            for (int i = 0; i < targets.Length; i++)
                targets[i].gameObject.SetActive(false);
            SetField(controller, "editorSkillAcquired", true);
            combat.ConfigureSkills(null);

            combat.AdvanceTime(1f);
            yield return null;
            Assert.That(controller.ActiveEffectCount, Is.Zero);
            targets[0].gameObject.SetActive(true);
            combat.AdvanceTime(0.01f);
            yield return null;
            Assert.That(controller.ActiveEffectCount, Is.EqualTo(1));
            combat.TryAbortRun(RunEndReason.UserExit, default, out _);
#else
            Assert.Ignore("The sandbox scene is loaded through the Editor PlayMode runner.");
            yield break;
#endif
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator FiveBoltsSeparateImpactAndAfterglowAndResetOnReuse()
        {
            yield return LoadSandbox();
            var sandbox = Object.FindFirstObjectByType<CursorHitEffectSandbox>();
            var combat = sandbox.GetComponent<CombatRunController>();
            var controller = sandbox.GetComponentInChildren<ThunderSkillController>(true);
            sandbox.enabled = false;
            combat.enabled = false;
            Assert.That(combat.ConfigureSkills(new[]
            {
                new SkillCombatSnapshot(ThunderSkillController.SkillId, true, new[]
                {
                    new SkillStatUpgrade("count", 4f), new SkillStatUpgrade("radius", 0.5f)
                })
            }), Is.True);

            // Advance the real controller without tying assertions to the editor's frame rate.
            var tick = typeof(ThunderSkillController).GetMethod("LateUpdate",
                BindingFlags.Instance | BindingFlags.NonPublic);
            void Step(float seconds)
            {
                combat.AdvanceTime(seconds);
                tick.Invoke(controller, null);
            }
            Step(0.01f);
            int poolCount = controller.PooledEffectCount;
            var effects = controller.GetComponentsInChildren<ThunderEffect>();
            Assert.That(effects.Length, Is.EqualTo(5));
            foreach (var effect in effects)
            {
                var bolt = Emitter(effect, "bolt");
                Assert.That(bolt.isPlaying, Is.True);
                Assert.That(bolt.main.startSizeXMultiplier, Is.EqualTo(11.35f * 1.8f).Within(0.001f));
                Assert.That(bolt.main.startLifetime.constant, Is.EqualTo(0.45f).Within(0.001f));
                var renderer = bolt.GetComponent<ParticleSystemRenderer>();
                Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("CursorHunter/ThunderBolt"));
                Assert.That(renderer.sharedMaterial.mainTexture.name, Is.EqualTo("Electricity_Cycle_2_SpriteSheet"));
                Assert.That(renderer.mesh.name, Is.EqualTo("Quad"));
                Assert.That(bolt.textureSheetAnimation.enabled, Is.False);
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                Assert.That(properties.GetFloat("_ImpactFraction"), Is.EqualTo(0.1f / 0.45f).Within(0.001f));
                Assert.That(Emitter(effect, "wave").isPlaying, Is.False);
                Assert.That(Emitter(effect, "flare").isPlaying, Is.False);
                Assert.That(Emitter(effect, "arcs").isPlaying, Is.False);
            }

            var ground = TargetOf(effects[0]).transform.position;
            var wave = Emitter(effects[0], "wave");
            var arcs = Emitter(effects[0], "arcs");
            Step(0.11f);
            Assert.That(wave.isPlaying, Is.True);
            Assert.That(Vector3.Distance(wave.transform.position, ground), Is.LessThan(0.001f));
            Assert.That(wave.main.startSize.constant * wave.transform.lossyScale.x * 0.75f,
                Is.EqualTo(2f * 1.5f * 1.5f * combat.SpatialSkillScale).Within(0.001f));
            Assert.That(Emitter(effects[0], "flare").isPlaying, Is.True);
            Assert.That(combat.PauseRun(), Is.True);
            Step(2f);
            Assert.That(wave.isPaused, Is.True);
            Assert.That(arcs.isPlaying, Is.False);
            Assert.That(combat.ResumeRun(), Is.True);
            Step(0.28f);
            Assert.That(wave.isPlaying, Is.True);
            Assert.That(arcs.isPlaying, Is.False);
            Step(0.02f);
            Assert.That(arcs.isPlaying, Is.True);
            Step(0.35f);
            Assert.That(controller.ActiveEffectCount, Is.Zero);
            Assert.That(arcs.particleCount, Is.Zero);

            using (var settings = new UnityEditor.SerializedObject(controller))
            {
                settings.FindProperty("visuals.boltWidth").floatValue = 1.25f;
                settings.FindProperty("visuals.boltSeconds").floatValue = 0.6f;
                settings.FindProperty("visuals.edgeColor").colorValue = Color.cyan;
                settings.FindProperty("visuals.waveScale").floatValue = 0f;
                settings.FindProperty("visuals.flashScale").floatValue = 0f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            Step(1.25f);
            Assert.That(controller.ActiveEffectCount, Is.EqualTo(5));
            Assert.That(controller.PooledEffectCount, Is.EqualTo(poolCount));
            var reused = Emitter(effects[0], "bolt");
            Assert.That(reused.main.startSizeXMultiplier, Is.EqualTo(11.35f * 1.25f).Within(0.001f));
            var updated = new MaterialPropertyBlock();
            reused.GetComponent<ParticleSystemRenderer>().GetPropertyBlock(updated);
            Assert.That(updated.GetFloat("_ImpactFraction"), Is.EqualTo(0.1f / 0.6f).Within(0.001f));
            Assert.That(updated.GetColor("_EdgeColor"), Is.EqualTo(Color.cyan));
            Assert.That(arcs.isPlaying, Is.False);
            Step(0.11f);
            Assert.That(wave.isPlaying, Is.False);
            Assert.That(Emitter(effects[0], "flare").isPlaying, Is.False);
            Assert.That(combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
            Assert.That(controller.ActiveEffectCount, Is.Zero);
        }

        private static ParticleSystem Emitter(ThunderEffect effect, string field)
        {
            var particle = (ParticleSystem)typeof(ThunderEffect).GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(effect);
            Assert.That(particle, Is.Not.Null, field);
            return particle;
        }

        private IEnumerator LoadSandbox()
        {
            _sandboxScene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Combat/Scenes/CombatSandbox.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
        }

        private static ThunderEffect ActiveEffect(ThunderSkillController controller)
        {
            foreach (ThunderEffect candidate in controller.GetComponentsInChildren<ThunderEffect>(true))
                if (candidate.IsActive) return candidate;
            Assert.Fail("No active ThunderEffect was found.");
            return null;
        }

        private static MonsterCombatTarget TargetOf(ThunderEffect effect)
        {
            FieldInfo field = typeof(ThunderEffect).GetField("_target",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null);
            return (MonsterCombatTarget)field.GetValue(effect);
        }

        private static void AssertHitPointAtVisualCenter(
            MonsterCombatTarget target, Transform hitPoint)
        {
            Assert.That(target.TryGetHitEffectBounds(out Bounds bounds), Is.True);
            Assert.That(Vector3.Distance(bounds.center, target.transform.position),
                Is.GreaterThan(0.1f));
            Assert.That(Vector3.Distance(hitPoint.position, bounds.center),
                Is.LessThan(0.01f));
        }

        private static void SetBaseStat(object instance, string name, object value)
        {
            FieldInfo field = instance.GetType().GetField("baseStat",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null);
            object basis = field.GetValue(instance);
            FieldInfo statField = basis.GetType().GetField(name,
                BindingFlags.Public | BindingFlags.Instance);
            Assert.That(statField, Is.Not.Null, name);
            statField.SetValue(basis, value);
            field.SetValue(instance, basis);
        }

        private static void SetField(object instance, string name, object value)
        {
            FieldInfo field = instance.GetType().GetField(name,
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(instance, value);
        }
#endif
    }
}
