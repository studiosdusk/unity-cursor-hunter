using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CursorHunter.Audio.Tests
{
    public sealed class BackgroundMusicPlayModeTests
    {
        private MusicCatalog _catalog;
        private AudioClip _upgrade;
        private AudioClip _combat;
        private AudioClip _boss;
        private AudioClip _originalUpgrade;
        private AudioClip _originalCombat;
        private AudioClip _originalBoss;
        private float _listenerVolume;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _listenerVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            ResetRuntime();
            _catalog = Resources.Load<MusicCatalog>("Audio/MusicCatalog");
            Assert.That(_catalog, Is.Not.Null);
            _originalUpgrade = _catalog.upgrade;
            _originalCombat = _catalog.normalCombat;
            _originalBoss = _catalog.bossCombat;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _catalog.upgrade = _originalUpgrade;
            _catalog.normalCombat = _originalCombat;
            _catalog.bossCombat = _originalBoss;
            ResetRuntime();
            if (_upgrade != null) Object.Destroy(_upgrade);
            if (_combat != null) Object.Destroy(_combat);
            if (_boss != null) Object.Destroy(_boss);
            AudioListener.volume = _listenerVolume;
            yield return null;
        }

        [UnityTest]
        public IEnumerator CatalogReferencesSelectedTracks()
        {
            Assert.That(_catalog.upgrade, Is.Not.Null);
            Assert.That(_catalog.upgrade.name, Is.EqualTo("Cursor Hunter - Indie Battle"));
            Assert.That(_catalog.upgrade.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(_catalog.upgrade.loadInBackground, Is.True);
            Assert.That(_catalog.upgrade.preloadAudioData, Is.False);
            Assert.That(_catalog.normalCombat, Is.Not.Null);
            Assert.That(_catalog.normalCombat.name, Is.EqualTo("Cursor Hunter - Field Battle"));
            Assert.That(_catalog.normalCombat.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(_catalog.normalCombat.loadInBackground, Is.True);
            Assert.That(_catalog.normalCombat.preloadAudioData, Is.False);
            Assert.That(_catalog.bossCombat, Is.SameAs(_catalog.normalCombat));
            yield return null;
        }

        [UnityTest]
        public IEnumerator EmptySlotsStaySilentAndDoNotAllocate()
        {
            _catalog.upgrade = null;
            _catalog.normalCombat = null;
            _catalog.bossCombat = null;
            Assert.That(Resources.Load<AudioClip>("Audio/PeacefulFantasyLoop"), Is.Null);
            BackgroundMusic.SetCue(MusicCue.Upgrade);
            BackgroundMusic.SetCue(MusicCue.NormalCombat);
            BackgroundMusic.SetCue(MusicCue.BossCombat);
            BackgroundMusic.Tick(1f);
            Assert.That(GameObject.Find("CursorHunter_BackgroundMusic"), Is.Null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AssignedClipsReuseOneVoiceAndEmptySlotStopsMusic()
        {
            _upgrade = AudioClip.Create("upgrade-test", 441000, 1, 44100, false);
            _combat = AudioClip.Create("combat-test", 441000, 1, 44100, false);
            _boss = AudioClip.Create("boss-test", 441000, 1, 44100, false);
            _catalog.upgrade = _upgrade;
            _catalog.normalCombat = _combat;
            _catalog.bossCombat = _boss;
            BackgroundMusic.SetCue(MusicCue.Upgrade);
            var root = GameObject.Find("CursorHunter_BackgroundMusic");
            Assert.That(root, Is.Not.Null);
            var source = root.GetComponent<AudioSource>();
            Assert.That(source.clip, Is.SameAs(_upgrade));
            Assert.That(source.loop && source.isPlaying, Is.True);
            BackgroundMusic.Tick(10f);
            Assert.That(source.volume, Is.EqualTo(_catalog.volume).Within(.001f));
            BackgroundMusic.SetCue(MusicCue.NormalCombat);
            BackgroundMusic.SetCue(MusicCue.BossCombat);
            BackgroundMusic.Tick(10f);
            Assert.That(source.clip, Is.SameAs(_boss), "The latest requested context wins.");
            Assert.That(root.GetComponents<AudioSource>().Length, Is.EqualTo(1));
            _catalog.upgrade = null;
            BackgroundMusic.SetCue(MusicCue.Upgrade);
            BackgroundMusic.Tick(10f);
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.clip, Is.Null);
            BackgroundMusic.SetCue(MusicCue.NormalCombat);
            Assert.That(source.clip, Is.SameAs(_combat));
            BackgroundMusic.Stop();
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.clip, Is.Null);
            yield return null;
        }

        private static void ResetRuntime()
        {
            var root = GameObject.Find("CursorHunter_BackgroundMusic");
            if (root != null) Object.DestroyImmediate(root);
            typeof(BackgroundMusic).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }
    }
}
