using System.Collections;
using System.Linq;
using System.Reflection;
using CursorHunter.Audio;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CursorHunter.Combat.Tests
{
    public sealed class CombatAudioPlayModeTests
    {
        private GameObject _root;
        private float _listenerVolume;
        private SoundCatalog _catalog;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _listenerVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            ResetAudio();
            _catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            _root = new GameObject("CombatAudioTest");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            ResetAudio();
            AudioListener.volume = _listenerVolume;
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelectedCombatClipsArePresentAndTornadoCastIsSilent()
        {
            var cues = new[] { SoundCue.TornadoWind, SoundCue.TornadoHit, SoundCue.Thunder,
                SoundCue.FlameExhaust, SoundCue.Pet, SoundCue.CombatBossDeath };
            var clips = cues.Select(Clip).ToArray();
            Assert.That(clips.All(clip => clip != null && clip.length > 0f), Is.True);
            Assert.That(clips.Distinct().Count(), Is.EqualTo(6));
            CollectionAssert.AreEqual(new[] { "TornadoWind_PlinkFX_01", "TornadoHit_PlinkFX_03",
                "Thunder_PlinkFX_01", "FlameSlash_PlinkFX_02", "PetPunch_PlinkFX_01",
                "BossDefeat_PlinkFX_01" }, clips.Select(clip => clip.name));
            Assert.That(Clip(SoundCue.TornadoCast), Is.Null);
            Assert.That(Clip(SoundCue.Headshot), Is.Not.Null);
            Assert.That(Clip(SoundCue.MagicBall), Is.Not.Null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CatalogHasDistinctCursorAndCombatClipsAndNoCriticalOrNormalDefeatClip()
        {
            var cues = new[] { SoundCue.CursorHit, SoundCue.CombatHit, SoundCue.CombatBossDeath, SoundCue.GemCommon,
                SoundCue.Thunder, SoundCue.Laser };
            var clips = cues.Select(Clip).ToArray();
            Assert.That(clips.All(clip => clip != null && clip.length > 0f), Is.True);
            Assert.That(clips.Distinct().Count(), Is.EqualTo(6));
            Assert.That(Clip(SoundCue.CombatCritical), Is.Null);
            Assert.That(Clip(SoundCue.CombatDeath), Is.Null);
            Assert.That(Clip(SoundCue.GemBonus), Is.SameAs(Clip(SoundCue.GemCommon)));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SameFrameHitsDamageBothTargetsAndShareOnePausableSound()
        {
            var combat = Start(RunMode.NormalField, "", 0f, out var request);
            var first = Target(request.RunId, "monster.01");
            var second = Target(request.RunId, "monster.02");
            Assert.That(combat.TryApplySkillDamage(request.RunId, first, 1), Is.True);
            Assert.That(combat.TryApplySkillDamage(request.RunId, second, 1), Is.True);
            Assert.That(first.CurrentHealth, Is.LessThan(first.MaxHealth));
            Assert.That(second.CurrentHealth, Is.LessThan(second.MaxHealth));
            Assert.That(Playing(SoundCue.CombatHit), Is.EqualTo(1));
            Assert.That(Playing(SoundCue.CursorHit), Is.Zero);
            Assert.That(Playing(SoundCue.CombatCritical), Is.Zero);
            Assert.That(combat.PauseRun(), Is.True);
            Assert.That(Playing(SoundCue.CombatHit), Is.Zero);
            Assert.That(combat.ResumeRun(), Is.True);
            Assert.That(Playing(SoundCue.CombatHit), Is.EqualTo(1));
            Assert.That(combat.TryAbortRun(RunEndReason.UserExit, default, out _), Is.True);
            Assert.That(Playing(SoundCue.CombatHit), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SameFrameCursorCriticalAndLethalHitsShareOneSound()
        {
            var combat = Start(RunMode.NormalField, "", 100f, out var request);
            var first = Target(request.RunId, "monster.01");
            first.gameObject.AddComponent<BoxCollider2D>().isTrigger = true;
            var lethal = Target(request.RunId, "monster.02", 1L);
            lethal.transform.position = Vector3.right * 5f;
            lethal.gameObject.AddComponent<BoxCollider2D>().isTrigger = true;
            var cursor = CreateCursor();

            AdvanceCursorHit(combat, cursor);
            Assert.That(first.CurrentHealth, Is.LessThan(first.MaxHealth));
            Assert.That(first.IsDead, Is.False);
            Assert.That(Playing(SoundCue.CursorHit), Is.EqualTo(1));
            Assert.That(Playing(SoundCue.CombatHit), Is.Zero);
            Assert.That(Playing(SoundCue.CombatCritical), Is.Zero);
            Assert.That(Clip(SoundCue.CursorHit).name, Is.EqualTo("CursorHit_Claw02"));

            cursor.transform.position = Vector3.right * 5f;
            AdvanceCursorHit(combat, cursor);
            Assert.That(lethal.IsDead, Is.True);
            Assert.That(Playing(SoundCue.CursorHit), Is.EqualTo(1));
            Assert.That(Playing(SoundCue.CombatHit), Is.Zero);
            Assert.That(Playing(SoundCue.CombatCritical), Is.Zero);
            Assert.That(Playing(SoundCue.CombatDeath), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CursorHitsDamageEveryTargetBeyondTheConfiguredSoundLimit()
        {
            var combat = Start(RunMode.NormalField, "", 0f, out var request);
            var entry = _catalog.entries.Single(e => e.cue == SoundCue.CursorHit);
            int limit = entry.maxConcurrentVoices;
            Assert.That(limit, Is.InRange(1, 24));
            var targets = new MonsterCombatTarget[limit + 1];
            for (int i = 0; i < targets.Length; i++)
            {
                targets[i] = Target(request.RunId, "monster.01");
                targets[i].gameObject.AddComponent<BoxCollider2D>().isTrigger = true;
            }

            // Isolate the concurrency cap from the interval that normally combines a whole swing.
            float interval = entry.minPlayInterval;
            try
            {
                entry.minPlayInterval = 0f;
                AdvanceCursorHit(combat, CreateCursor());
                Assert.That(targets.All(target => target.CurrentHealth < target.MaxHealth), Is.True);
                Assert.That(Playing(SoundCue.CursorHit), Is.EqualTo(limit));
                Assert.That(Playing(SoundCue.CombatHit), Is.Zero);
            }
            finally { entry.minPlayInterval = interval; }
            yield return null;
        }

        [UnityTest]
        public IEnumerator CursorBossDefeatPlaysHitAndBossDefeatClips()
        {
            var combat = Start(RunMode.Boss, "boss.20", 0f, out var request);
            var boss = Target(request.RunId, "boss.20", 1L);
            boss.gameObject.AddComponent<BoxCollider2D>().isTrigger = true;

            AdvanceCursorHit(combat, CreateCursor());
            Assert.That(boss.IsDead, Is.True);
            Assert.That(Playing(SoundCue.CursorHit), Is.EqualTo(1));
            Assert.That(Playing(SoundCue.CombatHit), Is.Zero);
            Assert.That(Playing(SoundCue.CombatBossDeath), Is.EqualTo(1));
            Assert.That(Playing(SoundCue.CombatCritical), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SkillCriticalHitsIncludingLethalHitsUseTheNormalHitClip()
        {
            var combat = Start(RunMode.NormalField, "", 100f, out var request);
            var first = Target(request.RunId, "monster.01");
            var second = Target(request.RunId, "monster.02");
            Assert.That(combat.TryApplySkillDamage(request.RunId, first, 1), Is.True);
            Assert.That(Playing(SoundCue.CombatCritical), Is.Zero);
            Assert.That(Playing(SoundCue.CombatHit), Is.EqualTo(1));
            SoundEffects.StopOwner(combat);
            yield return new WaitForSecondsRealtime(_catalog.entries.Single(e => e.cue == SoundCue.CombatHit).minPlayInterval + .01f);
            Assert.That(combat.TryApplySkillDamage(request.RunId, second, 10000), Is.True);
            Assert.That(second.IsDead, Is.True);
            Assert.That(Playing(SoundCue.CombatDeath), Is.Zero);
            Assert.That(Playing(SoundCue.CombatBossDeath), Is.Zero);
            Assert.That(Playing(SoundCue.CombatHit), Is.EqualTo(1), "A later lethal critical hit plays its own sound.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator SameFrameCriticalSkillHitsPlayOneDedicatedAndOneCommonImpact()
        {
            var combat = Start(RunMode.NormalField, "", 100f, out var request);
            var target = Target(request.RunId, "monster.01");
            var method = typeof(CombatRunController).GetMethod("TryApplySkillDamageWithHitSound",
                BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < 2; i++)
                Assert.That(method.Invoke(combat, new object[] { request.RunId, target, 1L, SoundCue.MagicBall }), Is.True);
            Assert.That(Playing(SoundCue.MagicBall), Is.EqualTo(1));
            Assert.That(Playing(SoundCue.CombatHit), Is.EqualTo(1));
            Assert.That(Playing(SoundCue.CursorHit), Is.Zero);
            Assert.That(Playing(SoundCue.CombatCritical), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator NormalDefeatDoesNotRequestSoundEvenIfAClipIsAssigned()
        {
            var entry = _catalog.entries.Single(e => e.cue == SoundCue.CombatDeath);
            var original = entry.clip;
            var sentinel = AudioClip.Create("disabled-normal-death", 44100, 1, 44100, false);
            try
            {
                entry.clip = sentinel;
                ResetAudio();
                var combat = Start(RunMode.NormalField, "", 0f, out var request);
                var target = Target(request.RunId, "monster.01", 1L);
                Assert.That(combat.TryApplySkillDamage(request.RunId, target, 10), Is.True);
                Assert.That(target.IsDead, Is.True);
                Assert.That(Playing(SoundCue.CombatDeath), Is.Zero);
                Assert.That(GameObject.Find("CursorHunter_SoundEffects"), Is.Null);
            }
            finally
            {
                entry.clip = original;
                ResetAudio();
                Object.Destroy(sentinel);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator OnlyTheRequestedBossUsesBossDefeatSound()
        {
            var combat = Start(RunMode.Boss, "boss.20", 0f, out var request);
            var other = Target(request.RunId, "monster.01");
            Assert.That(combat.TryApplySkillDamage(request.RunId, other, 10000), Is.True);
            Assert.That(Playing(SoundCue.CombatDeath), Is.Zero);
            Assert.That(Playing(SoundCue.CombatBossDeath), Is.Zero);
            // A new run avoids treating the other target's defeat as completion of the boss run.
            combat.TryAbortRun(RunEndReason.UserExit, default, out _);
            combat = Start(RunMode.Boss, "boss.20", 0f, out request);
            var boss = Target(request.RunId, "boss.20");
            Assert.That(combat.TryApplySkillDamage(request.RunId, boss, 10000), Is.True);
            Assert.That(Playing(SoundCue.CombatBossDeath), Is.EqualTo(1));
            Assert.That(Playing(SoundCue.CombatDeath), Is.Zero);
            yield return null;
        }

        private CombatRunController Start(RunMode mode, string bossId, float critical, out RunRequest request)
        {
            var combat = new GameObject("Combat").AddComponent<CombatRunController>();
            combat.transform.SetParent(_root.transform);
            request = new RunRequest(RunId.Create(), 1, 1, mode, bossId, 17UL, 20f, mode == RunMode.Boss ? 20 : 0);
            var stats = new CombatSnapshot(10L, 1f, 1f, 1, critical, 1f, false, 0f);
            Assert.That(combat.StartRun(request, stats), Is.True);
            return combat;
        }

        private void AdvanceCursorHit(CombatRunController combat, CircleCollider2D cursor)
        {
            int playingBefore = Playing(SoundCue.CursorHit);
            combat.AdvanceTime(combat.PlayerCombatStatsRuntime.AutoAttackIntervalSeconds);
            Assert.That(combat.TryAttack(cursor), Is.True);
            Assert.That(Playing(SoundCue.CursorHit), Is.EqualTo(playingBefore), "A swing must be silent until impact.");
            combat.AdvanceTime(combat.CursorAttackWindupSeconds);
        }

        private CircleCollider2D CreateCursor()
        {
            var cursor = new GameObject("Cursor").AddComponent<CircleCollider2D>();
            cursor.transform.SetParent(_root.transform);
            cursor.radius = 0.25f;
            return cursor;
        }

        private MonsterCombatTarget Target(RunId id, string monsterId, long health = 100L)
        {
            var target = new GameObject(monsterId).AddComponent<MonsterCombatTarget>();
            target.transform.SetParent(_root.transform);
            target.Initialize(new SpawnSnapshot(monsterId, "test", health, 1f, 1, 1, 0L, "", 0L, 0f), id);
            return target;
        }

        private AudioClip Clip(SoundCue cue) => _catalog.entries.Single(e => e.cue == cue).clip;
        private AudioSource[] Sources() => GameObject.Find("CursorHunter_SoundEffects")?.GetComponents<AudioSource>() ?? new AudioSource[0];
        private int Playing(SoundCue cue)
        {
            var clip = Clip(cue);
            return clip == null ? 0 : Sources().Count(s => s.isPlaying && s.clip == clip);
        }
        private static void ResetAudio()
        {
            var root = GameObject.Find("CursorHunter_SoundEffects");
            if (root != null) Object.DestroyImmediate(root);
            typeof(SoundEffects).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }
    }
}
