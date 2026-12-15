using System.Linq;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    /// <summary>For scenarios that start after the player presses Play, including save reloads.</summary>
    public abstract class ResearchStartFixture
    {
        [OneTimeSetUp]
        public void StartAtResearch() => SceneManager.sceneLoaded += Play;

        [OneTimeTearDown]
        public void StopFollowingSceneLoads() => SceneManager.sceneLoaded -= Play;

        private static void Play(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != "Assets/CursorHunter/App/Scenes/Main.unity") return;
            var roots = scene.GetRootGameObjects();
            var app = roots.SelectMany(root => root.GetComponentsInChildren<AppUiRootController>(true)).Single();
            if (app.CurrentScreen == UiScreenId.ProfileLoadError) return;
            var canvas = roots.Single(root => root.name == "UICanvas");
            var play = canvas.transform.Find("Title_Canvas/Content/Menu/Play").GetComponent<Button>();
            Assert.That(play.isActiveAndEnabled && play.IsInteractable(), Is.True);
            play.onClick.Invoke();
        }
    }
}
