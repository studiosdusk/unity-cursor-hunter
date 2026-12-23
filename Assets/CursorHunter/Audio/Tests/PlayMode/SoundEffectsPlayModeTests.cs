using System.Collections;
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
        private int _originalCursorHitMaxVoices;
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
            _originalCursorHitMaxVoices = _catalog.cursorHitMaxVoices;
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
            _catalog.cursorHitMaxVoices = _originalCursorHitMaxVoices;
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
        public IEnumerator OnlyCursorHitsRespectTheLiveCatalogLimit()
        {
            _clip = AudioClip.Create("test-only", 441000, 1, 44100, false);
            _catalog.entries = new[] {
                new SoundCatalog.Entry { cue = SoundCue.CursorHit, clip = _clip },
                new SoundCatalog.Entry { cue = SoundCue.CombatHit, clip = _clip }
            };
            _catalog.cursorHitMaxVoices = 8;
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

            _catalog.cursorHitMaxVoices = 9;
            Assert.That(SoundEffects.Play(SoundCue.CursorHit, owner: _owner), Is.Not.Zero);
            _catalog.cursorHitMaxVoices = 1;
            Assert.That(SoundEffects.Play(SoundCue.CursorHit), Is.Zero);
            Assert.That(SoundEffects.IsPlaying(hits[1]), Is.True);
            for (int i = 0; i < 15; i++)
                Assert.That(SoundEffects.Play(SoundCue.CombatHit), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.CombatHit), Is.Zero);
            SoundEffects.StopOwner(_owner);
            Assert.That(SoundEffects.Play(SoundCue.CursorHit), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.CursorHit), Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SameCueCanFillTheSharedPoolInOneFrameAndReuseFreedVoices()
        {
            _clip = AudioClip.Create("test-only", 441000, 1, 44100, false);
            _catalog.entries = new[] { new SoundCatalog.Entry { cue = SoundCue.Thunder, clip = _clip } };
            ResetRuntime();

            var tokens = new int[24];
            for (int i = 0; i < tokens.Length; i++)
            {
                tokens[i] = SoundEffects.Play(SoundCue.Thunder, owner: _owner);
                Assert.That(tokens[i], Is.Not.Zero, $"Request {i + 1} should take a free voice.");
            }
            Assert.That(tokens, Is.Unique);
            Assert.That(SoundEffects.Play(SoundCue.Thunder), Is.Zero, "The shared pool is full.");
            var sources = GameObject.Find("CursorHunter_SoundEffects").GetComponents<AudioSource>();
            Assert.That(sources, Has.Length.EqualTo(24));
            foreach (var source in sources) Assert.That(source.isPlaying, Is.True);

            SoundEffects.SetMasterVolume(0.5f);
            foreach (var source in sources) Assert.That(source.volume, Is.EqualTo(0.5f).Within(0.001f));
            SoundEffects.SetVolume(tokens[0], 0.25f);
            Assert.That(sources[0].volume, Is.EqualTo(0.125f).Within(0.001f));
            Assert.That(sources[1].volume, Is.EqualTo(0.5f).Within(0.001f));

            SoundEffects.Stop(tokens[0]);
            int replacement = SoundEffects.Play(SoundCue.Thunder, owner: _owner);
            Assert.That(replacement, Is.Not.Zero);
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
