using System.Collections;
using System.Linq;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CursorHunter.App.Tests
{
    public class ResearchLocalizationPlayModeTests
    {
        [UnityTest]
        public IEnumerator TooltipUsesEnglishWhenEnglishTranslationIsAvailable()
        {
#if UNITY_EDITOR
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return LocalizationSettings.InitializationOperation;
            var map = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var original = LocalizationSettings.SelectedLocale;
            AsyncOperation unload;
            try
            {
                var korean = LocalizationSettings.AvailableLocales.GetLocale("ko");
                Assert.That(korean, Is.Not.Null);
                LocalizationSettings.SelectedLocale = korean;
                yield return LocalizationSettings.InitializationOperation;
                map.Select(map.nodes[0]);
                // In batch mode 120 frames can elapse before an asynchronous table load finishes.
                var deadline = Time.realtimeSinceStartup + 5f;
                while (map.title.text != "초급 공격력 연구" && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(map.title.text, Is.EqualTo("초급 공격력 연구"));
                var english = LocalizationSettings.AvailableLocales.GetLocale("en");
                Assert.That(english, Is.Not.Null);
                LocalizationSettings.SelectedLocale = english;
                yield return LocalizationSettings.InitializationOperation;
                deadline = Time.realtimeSinceStartup + 5f;
                while ((map.title.text != "Basic Attack Power Research" ||
                        map.effectDescription.text != "Increase basic attack damage :") &&
                       Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(LocalizationSettings.SelectedLocale, Is.EqualTo(english));
                Assert.That(map.title.text, Is.EqualTo("Basic Attack Power Research"));
                Assert.That(map.effectDescription.text, Is.EqualTo("Increase basic attack damage :"));
            }
            finally
            {
                LocalizationSettings.SelectedLocale = original;
                unload = SceneManager.UnloadSceneAsync(scene);
            }
            yield return unload;
            yield return LocalizationSettings.InitializationOperation;
#else
            yield return null;
#endif
        }
    }
}
