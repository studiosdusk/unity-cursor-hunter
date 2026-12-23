using System.Collections;
using System.Linq;
using CursorHunter.Audio;
using CursorHunter.Progression;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class UiAudioPlayModeTests : ResearchStartFixture
    {
        [UnityTest]
        public IEnumerator ButtonFeedbackUsesSelectedClipsAndIgnoresTouchHoverAndDisabledButtons()
        {
            var catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            var hover = catalog.entries.Single(entry => entry.cue == SoundCue.UiHover).clip;
            var click = catalog.entries.Single(entry => entry.cue == SoundCue.UiClick).clip;
            Assert.That(hover.name, Is.EqualTo("UiHover"));
            Assert.That(click.name, Is.EqualTo("UiClick"));

            var eventsObject = new GameObject("AudioEvents", typeof(EventSystem));
            var buttonObject = new GameObject("AudioButton", typeof(RectTransform), typeof(Image), typeof(Button));
            var button = buttonObject.GetComponent<Button>();
            var feedback = buttonObject.AddComponent<AppUiButtonClickFeedback>();
            var pointer = new PointerEventData(eventsObject.GetComponent<EventSystem>()) { pointerId = -1 };
            float previousVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            try
            {
                UiButtonAudioFeedback.Install(buttonObject);
                Assert.That(buttonObject.GetComponents<UiButtonAudioFeedback>().Length, Is.EqualTo(1));
                ExecuteEvents.Execute(buttonObject, pointer, ExecuteEvents.pointerEnterHandler);
                Assert.That(IsPlaying(hover), Is.True, "A real pointer event reaches the inherited component.");
                StopSounds();
                yield return new WaitForSecondsRealtime(.12f);

                pointer.pointerId = 1;
                feedback.OnPointerEnter(pointer);
                Assert.That(IsPlaying(hover), Is.False, "Touch does not trigger hover audio.");
                pointer.pointerId = -1;
                pointer.dragging = true;
                feedback.OnPointerEnter(pointer);
                Assert.That(IsPlaying(hover), Is.False, "Dragging across controls is silent.");
                pointer.dragging = false;
                button.interactable = false;
                feedback.OnPointerEnter(pointer);
                feedback.OnPointerDown(pointer);
                Assert.That(IsPlaying(hover) || IsPlaying(click), Is.False, "Disabled buttons are silent.");

                button.interactable = true;
                pointer.button = PointerEventData.InputButton.Right;
                feedback.OnPointerDown(pointer);
                Assert.That(IsPlaying(click), Is.False);
                pointer.button = PointerEventData.InputButton.Left;
                ExecuteEvents.Execute(buttonObject, pointer, ExecuteEvents.pointerDownHandler);
                Assert.That(IsPlaying(click), Is.True, "A left click plays the selected clip.");
            }
            finally
            {
                StopSounds();
                Object.Destroy(buttonObject);
                Object.Destroy(eventsObject);
                AudioListener.volume = previousVolume;
            }
        }

        [UnityTest]
        public IEnumerator ResearchAudioPlaysOnlyAfterAnUpgradeSucceeds()
        {
#if UNITY_EDITOR
            var catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            var upgrade = catalog.entries.Single(entry => entry.cue == SoundCue.Upgrade).clip;
            Assert.That(upgrade.name, Is.EqualTo("ResearchUpgrade"));
            float previousVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            try
            {
                yield return null;
                yield return null;
                var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
                var node = map.nodes[0];
                Assert.That(map.CanPurchase(node), Is.True);
                StopSounds();
                map.Purchase(node);
                Assert.That(node.rank, Is.EqualTo(1));
                Assert.That(IsPlaying(upgrade), Is.True, "The successful purchase plays the research sound.");

                StopSounds();
                yield return new WaitForSecondsRealtime(.12f);
                node.rank = node.definition.MaxRank;
                map.Purchase(node);
                Assert.That(IsPlaying(upgrade), Is.False, "A maxed research node does not play an upgrade sound.");
            }
            finally
            {
                StopSounds();
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                AudioListener.volume = previousVolume;
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator MainSceneAndNewPetButtonsReceiveOneFeedbackComponent()
        {
#if UNITY_EDITOR
            using var profile = new VisitedTabProfile(ProgressionTab.Pets);
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            try
            {
                yield return null;
                yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                var settings = ui.transform.Find("TopMenu/Menus/SettingButton").GetComponent<Button>();
                Assert.That(settings.GetComponents<UiButtonAudioFeedback>().Length, Is.EqualTo(1));
                ui.GetComponent<ProgressionTopMenu>().ShowPets();
                yield return null;
                var action = ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "Pet action");
                Assert.That(action.GetComponents<UiButtonAudioFeedback>().Length, Is.EqualTo(1));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            }
#else
            yield return null;
#endif
        }

        private static bool IsPlaying(AudioClip clip)
        {
            var root = GameObject.Find("CursorHunter_SoundEffects");
            return root != null && root.GetComponents<AudioSource>().Any(source => source.clip == clip && source.isPlaying);
        }

        private static void StopSounds()
        {
            var root = GameObject.Find("CursorHunter_SoundEffects");
            if (root != null) foreach (var source in root.GetComponents<AudioSource>()) source.Stop();
        }
    }
}
