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
        public IEnumerator LimitsVoicesAndCooldownAndPreservesOwnerPauseAndStop()
        {
            _clip = AudioClip.Create("test-only", 441000, 1, 44100, false);
            _catalog.entries = new[] {
                new SoundCatalog.Entry { cue = SoundCue.Thunder, clip = _clip, minimumInterval = 0f, maxVoices = 2 },
                new SoundCatalog.Entry { cue = SoundCue.UiClick, clip = _clip, minimumInterval = 10f, maxVoices = 2 },
                new SoundCatalog.Entry { cue = SoundCue.TornadoWind, clip = _clip, minimumInterval = 0f, maxVoices = 1 }
            };
            ResetRuntime();
            Assert.That(Application.isPlaying, Is.True);
            Assert.That(Resources.Load<SoundCatalog>("Audio/SoundCatalog"), Is.SameAs(_catalog));
            Assert.That(_clip, Is.Not.Null);
            Assert.That(_catalog.entries[0].clip, Is.SameAs(_clip));
            Assert.That(_catalog.entries[0].volume, Is.GreaterThan(0f));
            int first = SoundEffects.Play(SoundCue.Thunder, owner: _owner);
            Assert.That(GameObject.Find("CursorHunter_SoundEffects"), Is.Not.Null, "The first request must reach pool creation.");
            int second = SoundEffects.Play(SoundCue.Thunder, owner: _owner);
            Assert.That(first, Is.Not.Zero, $"first={first}, second={second}, next={typeof(SoundEffects).GetField("_nextToken", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)}, sources={GameObject.Find("CursorHunter_SoundEffects").GetComponents<AudioSource>().Length}, entryVolume={_catalog.entries[0].volume}");
            Assert.That(second, Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.Thunder), Is.Zero);
            Assert.That(SoundEffects.Play(SoundCue.UiClick), Is.Not.Zero);
            Assert.That(SoundEffects.Play(SoundCue.UiClick), Is.Zero);
            int loop = SoundEffects.Play(SoundCue.TornadoWind, owner: _owner, loop: true);
            Assert.That(loop, Is.Not.Zero);
            Assert.That(GameObject.Find("CursorHunter_SoundEffects").GetComponents<AudioSource>().Length, Is.EqualTo(24));
            SoundEffects.PauseOwner(_owner, true);
            Assert.That(SoundEffects.IsPlaying(loop), Is.True, "A paused voice must remain reserved.");
            SoundEffects.PauseOwner(_owner, false);
            Assert.That(SoundEffects.IsPlaying(loop), Is.True);
            SoundEffects.StopOwner(_owner);
            Assert.That(SoundEffects.IsPlaying(first), Is.False);
            Assert.That(SoundEffects.IsPlaying(loop), Is.False);
            int replacement = SoundEffects.Play(SoundCue.TornadoWind, owner: _owner, loop: true);
            Assert.That(replacement, Is.Not.Zero);
            SoundEffects.Stop(loop);
            Assert.That(SoundEffects.IsPlaying(replacement), Is.True, "Old handles cannot stop a reused voice.");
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
