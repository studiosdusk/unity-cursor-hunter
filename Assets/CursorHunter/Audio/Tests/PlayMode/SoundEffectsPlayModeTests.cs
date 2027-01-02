using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CursorHunter.Audio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CursorHunter.Audio.Tests
{
    public sealed class SoundEffectsPlayModeTests
    {
        private SoundCatalog _catalog;
        private SoundCatalog.Entry[] _original;
        private SoundConcurrencyGroup _group;
        private AudioClip _clip;
        private GameObject _owner;
        private float _listenerVolume;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _listenerVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            _catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            Assert.That(_catalog, Is.Not.Null);
            _original = _catalog.entries;
            _owner = new GameObject("SoundTestOwner");
            ResetRuntime();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SoundEffects.StopOwner(_owner);
            ResetRuntime();
            _catalog.entries = _original;
            if (_group != null) Object.Destroy(_group);
            if (_clip != null) Object.Destroy(_clip);
            Object.Destroy(_owner);
            AudioListener.volume = _listenerVolume;
            yield return null;
        }

        [UnityTest]
        public IEnumerator EmptyCatalogIsSilentAndDoesNotAllocatePool()
        {
            _catalog.entries = new[] { new SoundCatalog.Entry { cue = SoundCue.Thunder } };
            ResetRuntime();
            Assert.That(SoundEffects.Play(SoundCue.Thunder), Is.Zero);
            Assert.That(SoundEffects.Play(SoundCue.UiClick), Is.Zero);
            Assert.That(GameObject.Find("CursorHunter_SoundEffects"), Is.Null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CueLimitsAreIndependentAndIncludePausedVoices()
        {
            _clip = AudioClip.Create("test-only", 441000, 1, 44100, false);
            var cursor = new SoundCatalog.Entry { cue = SoundCue.CursorHit, clip = _clip, maxConcurrentVoices = 8 };
            _catalog.entries = new[] {
                cursor,
                new SoundCatalog.Entry { cue = SoundCue.CombatHit, clip = _clip, maxConcurrentVoices = 2 }
            };
            ResetRuntime();

            // A free slot before the cursor voices must not hide them from the count.
            int other = SoundEffects.Play(SoundCue.CombatHit);
            var hits = new int[8];
            for (int i = 0; i < hits.Length; i++)
            {
                hits[i] = SoundEffects.Play(SoundCue.CursorHit, owner: _owner);
                Assert.That(hits[i], Is.Not.Zero);
            }
            SoundEffects.Stop(other);
            Assert.That(SoundEffects.Play(SoundCue.CursorHit), Is.Zero);
            SoundEffects.PauseOwner(_owner, true);
            Assert.That(SoundEffects.Play(SoundCue.CursorHit), Is.Zero);
            SoundEffects.PauseOwner(_owner, false);
            SoundEffects.Stop(hits[0]);
            Assert.That(SoundEffects.Play(SoundCue.CursorHit, owner: _owner), Is.Not.Zero);

            cursor.maxConcurrentVoices = 9;
            Assert.That(SoundEffects.Play(SoundCue.CursorHit, owner: _owner), Is.Not.Zero);
            cursor.maxConcurrentVoices = 1;
            Assert.That(SoundEffects.Play(SoundCue.CursorHit), Is.Zero);
            Assert.That(SoundEffects.IsPlaying(hits[1]), Is.True);
            for (int i = 0; i < 2; i++)
                Assert.That(SoundEffects.Play(SoundCue.CombatHit), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.CombatHit), Is.Zero);
            SoundEffects.StopOwner(_owner);
            Assert.That(SoundEffects.Play(SoundCue.CursorHit), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.CursorHit), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GemCuesShareTheGroupIntervalAndCapAcrossOwners()
        {
            var group = System.Array.Find(_original, e => e.cue == SoundCue.GemCommon).concurrencyGroup;
            Assert.That(group, Is.Not.Null);
            Assert.That(System.Array.Find(_original, e => e.cue == SoundCue.GemBonus).concurrencyGroup, Is.SameAs(group));
            _group = Object.Instantiate(group);
            _group.maxConcurrentVoices = 3;
            _group.minPlayInterval = .04f;
            _clip = AudioClip.Create("test-only", 441000, 1, 44100, false);
            _catalog.entries = new[] {
                new SoundCatalog.Entry { cue = SoundCue.GemCommon, clip = _clip, concurrencyGroup = _group,
                    maxConcurrentVoices = 1, minPlayInterval = 1f },
                new SoundCatalog.Entry { cue = SoundCue.GemBonus, clip = _clip, concurrencyGroup = _group }
            };
            ResetRuntime();

            int first = SoundEffects.Play(SoundCue.GemCommon, owner: _owner);
            Assert.That(first, Is.Not.Zero);
            SoundEffects.Stop(first);
            SoundEffects.StopOwner(_catalog);
            Assert.That(SoundEffects.Play(SoundCue.GemBonus, owner: _catalog), Is.Zero);
            SoundEffects.StopOwner(_owner);
            Assert.That(SoundEffects.Play(SoundCue.GemBonus, owner: _catalog), Is.Not.Zero);
            _group.minPlayInterval = 0f;
            Assert.That(SoundEffects.Play(SoundCue.GemCommon, owner: _owner), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.GemCommon, owner: _owner), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.GemBonus), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator IntervalUsesUnscaledTimeSinceTheLastSuccessfulPlay()
        {
            _clip = AudioClip.Create("test-only", 441000, 1, 44100, false);
            var entry = new SoundCatalog.Entry { cue = SoundCue.Pet, clip = _clip, minPlayInterval = 60f };
            _catalog.entries = new[] { entry };
            ResetRuntime();
            float scale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                yield return null;
                double start = Time.unscaledTimeAsDouble;
                Assert.That(SoundEffects.Play(SoundCue.Pet), Is.Not.Zero);
                yield return new WaitForSecondsRealtime(.03f);
                Assert.That(SoundEffects.Play(SoundCue.Pet), Is.Zero);
                // The rejected request above must not restart the interval.
                entry.minPlayInterval = (float)(Time.unscaledTimeAsDouble - start) * .5f;
                Assert.That(entry.minPlayInterval, Is.Positive);
                Assert.That(SoundEffects.Play(SoundCue.Pet), Is.Not.Zero);
            }
            finally { Time.timeScale = scale; }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator CatalogCoalescesAMixedBurstAndStatisticsResetPreservesPlayback()
        {
            var rows = new List<SoundEffects.CueStatistics>();
            void Burst(SoundCue cue, int count)
            {
                for (int i = 0; i < count; i++) SoundEffects.Play(cue, owner: _owner);
            }
            // 51 requests from overlapping hits and gem arrivals in a single frame.
            Burst(SoundCue.TornadoHit, 20);
            Burst(SoundCue.CombatHit, 10);
            Burst(SoundCue.CursorHit, 8);
            Burst(SoundCue.GemCommon, 5);
            Burst(SoundCue.GemBonus, 5);
            Burst(SoundCue.Pet, 3);
            Assert.That(SoundEffects.GetStatistics(rows), Is.EqualTo(5));
            Assert.That(SoundEffects.PeakVoices, Is.EqualTo(5));
            int requests = 0, played = 0, intervals = 0;
            foreach (var row in rows)
            {
                requests += row.requests;
                played += row.played;
                intervals += row.intervalDrops;
                Assert.That(row.poolDrops + row.limitDrops, Is.Zero);
            }
            Assert.That((requests, played, intervals), Is.EqualTo((51, 5, 46)));
            var gem = rows.Find(r => r.cue == SoundCue.GemBonus);
            Assert.That((gem.active, gem.groupActive, gem.limit), Is.EqualTo((0, 1, 3)));
            Assert.That(gem.minPlayInterval, Is.EqualTo(.04f));
            Assert.That(rows.Find(r => r.cue == SoundCue.CursorHit).priority, Is.LessThan(gem.priority));

            SoundEffects.PauseOwner(_owner, true);
            SoundEffects.ResetStatistics();
            Assert.That(SoundEffects.GetStatistics(rows), Is.EqualTo(5));
            Assert.That(rows.TrueForAll(r => r.requests == 0 && r.played == 0 && r.intervalDrops == 0), Is.True);
            Assert.That(SoundEffects.Play(SoundCue.GemBonus), Is.Zero, "Resetting statistics preserves the interval.");
            SoundEffects.StopOwner(_owner);
            Assert.That(SoundEffects.GetStatistics(rows), Is.Zero);
            Assert.That(SoundEffects.PeakVoices, Is.EqualTo(5));
            yield return null;
        }
#endif

        [UnityTest]
        public IEnumerator ZeroIntervalAllowsFillingThePoolAndReusingFreedVoices()
        {
            _clip = AudioClip.Create("test-only", 441000, 1, 44100, false);
            _catalog.entries = new[] {
                new SoundCatalog.Entry { cue = SoundCue.Thunder, clip = _clip },
                new SoundCatalog.Entry { cue = SoundCue.Laser, clip = _clip, minPlayInterval = 1f }
            };
            ResetRuntime();

            var tokens = new int[24];
            for (int i = 0; i < tokens.Length; i++)
            {
                tokens[i] = SoundEffects.Play(SoundCue.Thunder, owner: _owner);
                Assert.That(tokens[i], Is.Not.Zero, $"Request {i + 1} should take a free voice.");
            }
            Assert.That(tokens, Is.Unique);
            Assert.That(SoundEffects.Play(SoundCue.Laser), Is.Zero, "The shared pool is full.");
            var sources = GameObject.Find("CursorHunter_SoundEffects").GetComponents<AudioSource>();
            Assert.That(sources, Has.Length.EqualTo(24));
            foreach (var source in sources) Assert.That(source.isPlaying, Is.True);

            SoundEffects.SetMasterVolume(0.5f);
            foreach (var source in sources) Assert.That(source.volume, Is.EqualTo(0.5f).Within(0.001f));
            SoundEffects.SetVolume(tokens[0], 0.25f);
            Assert.That(sources[0].volume, Is.EqualTo(0.125f).Within(0.001f));
            Assert.That(sources[1].volume, Is.EqualTo(0.5f).Within(0.001f));

            SoundEffects.Stop(tokens[0]);
            int replacement = SoundEffects.Play(SoundCue.Laser, owner: _owner);
            Assert.That(replacement, Is.Not.Zero, "A request refused by the pool cannot start an interval.");
            SoundEffects.Stop(tokens[0]);
            Assert.That(SoundEffects.IsPlaying(replacement), Is.True, "A stale handle cannot stop a reused voice.");
            SoundEffects.PauseOwner(_owner, true);
            Assert.That(SoundEffects.Play(SoundCue.Thunder), Is.Zero, "Paused voices remain reserved.");
            SoundEffects.PauseOwner(_owner, false);
            foreach (var source in sources) Assert.That(source.isPlaying, Is.True);
            SoundEffects.StopOwner(_owner);
            foreach (var source in sources) Assert.That(source.isPlaying, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HigherPriorityRequestsReplaceOneShotsAndProtectLoops()
        {
            _clip = AudioClip.Create("test-only", 441000, 1, 44100, false);
            _catalog.entries = new[] {
                new SoundCatalog.Entry { cue = SoundCue.TornadoWind, clip = _clip, priority = 220 },
                new SoundCatalog.Entry { cue = SoundCue.Thunder, clip = _clip, priority = 128 },
                new SoundCatalog.Entry { cue = SoundCue.UiClick, clip = _clip, priority = 20 }
            };
            ResetRuntime();
            int loop = SoundEffects.Play(SoundCue.TornadoWind, owner: _owner, loop: true);
            Assert.That(loop, Is.Not.Zero);
            for (int i = 0; i < 23; i++)
                Assert.That(SoundEffects.Play(SoundCue.Thunder), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.Thunder), Is.Zero);
            Assert.That(SoundEffects.Play(SoundCue.UiClick), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.UiClick), Is.Not.Zero);
            Assert.That(SoundEffects.IsPlaying(loop), Is.True);
#if UNITY_EDITOR
            Assert.That(SoundEffects.Play(SoundCue.TornadoWind), Is.Zero);
            _catalog.entries[2].maxConcurrentVoices = 2;
            Assert.That(SoundEffects.Play(SoundCue.UiClick), Is.Zero);
            var rows = new List<SoundEffects.CueStatistics>();
            Assert.That(SoundEffects.GetStatistics(rows), Is.EqualTo(24));
            Assert.That(rows.Find(r => r.cue == SoundCue.TornadoWind).poolDrops, Is.EqualTo(1));
            Assert.That(rows.Find(r => r.cue == SoundCue.Thunder).displaced, Is.EqualTo(2));
            Assert.That(rows.Find(r => r.cue == SoundCue.UiClick).limitDrops, Is.EqualTo(1));
#endif
            SoundEffects.StopOwner(_owner);
            Assert.That(SoundEffects.IsPlaying(loop), Is.False);
            yield return null;
        }

        private static void ResetRuntime()
        {
            GameObject root = GameObject.Find("CursorHunter_SoundEffects");
            if (root != null) Object.DestroyImmediate(root);
            typeof(SoundEffects).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }
    }
}
