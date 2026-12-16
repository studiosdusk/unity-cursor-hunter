using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CursorHunter.Audio;
using CursorHunter.Data;
using CursorHunter.Progression;
using DG.Tweening;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace CursorHunter.App.Tests
{
    public sealed class TraitCardAudioPlayModeTests : ResearchStartFixture
    {
        [UnityTest]
        public IEnumerator CardAudioFollowsTheFlipAndStopsWhenCancelled()
        {
#if UNITY_EDITOR
            var catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            Assert.That(catalog, Is.Not.Null);
            var flipClip = catalog.entries.Single(e => e.cue == SoundCue.TraitCardFlip).clip;
            var goldClip = catalog.entries.Single(e => e.cue == SoundCue.TraitCardGold).clip;
            var diamondClip = catalog.entries.Single(e => e.cue == SoundCue.TraitCardDiamond).clip;
            Assert.That(flipClip, Is.Not.Null);
            Assert.That(goldClip, Is.Not.Null);
            Assert.That(diamondClip, Is.Not.Null);
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CursorHunter/App/Prefabs/List.prefab");
            Assert.That(prefab, Is.Not.Null);
            var owner = new GameObject("TraitCardAudioTest", typeof(RectTransform), typeof(TraitCardFlipGroup));
            var group = owner.GetComponent<TraitCardFlipGroup>();
            var card = Object.Instantiate(prefab, owner.transform).GetComponent<TraitCardFlipView>();
            float previousVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            try
            {
                card.PrepareReveal(TraitCardRank.Gold);
                card.Present(true);
                Assert.That(group.PlayReveal(), Is.True);
                var sequence = (Sequence)typeof(TraitCardFlipGroup).GetField("revealSequence", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(group);
                sequence.GotoWithCallbacks(.20f);
                Assert.That(IsPlaying(flipClip), Is.True, "The card flick begins with the animation.");
                Assert.That(IsPlaying(goldClip), Is.False, "The rank sound must not reveal a hidden card.");
                sequence.GotoWithCallbacks(.31f);
                Assert.That(IsPlaying(goldClip), Is.True, "The gold sound starts when the front appears.");
                group.CancelReveal();
                Assert.That(IsPlaying(flipClip) || IsPlaying(goldClip), Is.False, "Closing or cancelling stops owned sounds.");

                card.PrepareReveal(TraitCardRank.Diamond);
                card.Present(true);
                Assert.That(group.PlayReveal(), Is.True);
                sequence = (Sequence)typeof(TraitCardFlipGroup).GetField("revealSequence", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(group);
                sequence.GotoWithCallbacks(.99f);
                Assert.That(IsPlaying(diamondClip), Is.False);
                sequence.GotoWithCallbacks(1.01f);
                Assert.That(IsPlaying(diamondClip), Is.True, "The diamond sound starts at its later face swap.");
                group.CancelReveal();
                Assert.That(IsPlaying(diamondClip), Is.False);
            }
            finally
            {
                group.CancelReveal();
                Object.Destroy(owner);
                AudioListener.volume = previousVolume;
            }
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator RerollAndSelectionUseTheirSoundsAndStopOnExit()
        {
#if UNITY_EDITOR
            string key = "cursor_hunter.progression.v1";
            string[] keys = { key, key + ".before-v6", key + ".before-v12" };
            var previous = keys.Select(item => PlayerPrefs.HasKey(item) ? PlayerPrefs.GetString(item) : null).ToArray();
            var catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            var rerollClip = catalog.entries.Single(e => e.cue == SoundCue.TraitCardReroll).clip;
            var selectClip = catalog.entries.Single(e => e.cue == SoundCue.TraitCardSelect).clip;
            Assert.That(rerollClip, Is.Not.Null);
            Assert.That(selectClip, Is.Not.Null);
            float previousVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            Scene scene = default;
            try
            {
                foreach (string item in keys) PlayerPrefs.DeleteKey(item);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, new string[0], null, null,
                    newTraitCards: new TraitCardProgressData { points = 1, revealed = true,
                        candidateIds = new List<string> { "trait_card.hunting_wisdom", "trait_card.treasure_chest", "trait_card.expanding_focus" } }), Is.True);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                var menu = ui.GetComponent<ProgressionTopMenu>();
                menu.ShowTalents();
                yield return null;
                var canvas = ui.GetComponentInChildren<TraitCardCanvas>(true);
                canvas.GetComponentsInChildren<TraitCardRerollButton>()[1].Button.onClick.Invoke();
                Assert.That(IsPlaying(rerollClip), Is.True, "Successful rerolls play their own feedback.");
                float deadline = Time.realtimeSinceStartup + 8f;
                while (canvas.IsAnimating && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(canvas.IsAnimating, Is.False);
                var slot = canvas.GetComponentsInChildren<TraitCardSlot>(true).First(item => item.IsSelectable);
                slot.OnPointerClick(new PointerEventData(EventSystem.current));
                Assert.That(IsPlaying(selectClip), Is.True, "A saved selection plays the confirmation.");
                menu.ShowResearch();
                Assert.That(IsPlaying(selectClip), Is.False, "Leaving the screen stops the confirmation.");
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
                AudioListener.volume = previousVolume;
            }
#endif
            yield return null;
        }

        private static bool IsPlaying(AudioClip clip)
        {
            var root = GameObject.Find("CursorHunter_SoundEffects");
            return root != null && root.GetComponents<AudioSource>().Any(source => source.clip == clip && source.isPlaying);
        }
    }
}
