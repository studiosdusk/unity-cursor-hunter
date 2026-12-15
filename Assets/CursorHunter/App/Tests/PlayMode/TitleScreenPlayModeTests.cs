using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class TitleScreenPlayModeTests
    {
        private const string MainPath = "Assets/CursorHunter/App/Scenes/Main.unity";

        [UnityTest]
        public IEnumerator TitleOpensDialogsAndSettingsThenPlayEntersResearch()
        {
            yield return SceneManager.LoadSceneAsync(MainPath, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath(MainPath);
            try
            {
                yield return null;
                var roots = scene.GetRootGameObjects();
                var app = roots.SelectMany(go => go.GetComponentsInChildren<AppUiRootController>(true)).Single();
                var canvas = roots.Single(go => go.name == "UICanvas").transform;
                var title = canvas.Find("Title_Canvas/Content");
                var research = canvas.Find("ResearchPrototype_Canvas");
                void Click(string path)
                {
                    Button button = title.Find(path).GetComponent<Button>();
                    Assert.That(button.isActiveAndEnabled && button.IsInteractable(), Is.True, path);
                    button.onClick.Invoke();
                }

                Assert.That(app.CurrentScreen, Is.EqualTo(UiScreenId.Title));
                Assert.That(research.gameObject.activeInHierarchy, Is.False);
                Assert.That(canvas.Find("TopMenu").gameObject.activeInHierarchy, Is.False);
                Click("Menu/Credits");
                Assert.That(title.Find("CreditsPanel").gameObject.activeInHierarchy, Is.True);
                Assert.That(title.Find("Menu/Play").GetComponent<Button>().IsInteractable(), Is.False);
                Click("CreditsPanel/Back");
                Click("Menu/Quit");
                Assert.That(title.Find("QuitPanel/Confirm").gameObject.activeInHierarchy, Is.True);
                Click("QuitPanel/Cancel");
                Click("Menu/Settings");
                Assert.That(app.CurrentScreen, Is.EqualTo(UiScreenId.Settings));
                Assert.That(title.Find("Menu/Play").GetComponent<Button>().IsInteractable(), Is.False);
                var close = canvas.GetComponentsInChildren<SettingsPanelController>().Single()
                    .GetComponentsInChildren<Button>().Single(button => button.name == "CloseButton");
                close.onClick.Invoke();
                yield return null;
                Assert.That(app.CurrentScreen, Is.EqualTo(UiScreenId.Title));
                Click("Menu/Play");
                yield return null;
                Assert.That(app.CurrentScreen, Is.EqualTo(UiScreenId.Trait));
                Assert.That(title.gameObject.activeInHierarchy, Is.False);
                Assert.That(research.gameObject.activeInHierarchy, Is.True);
                Assert.That(canvas.Find("TopMenu").gameObject.activeInHierarchy, Is.True);
                app.ShowSettings();
                app.CloseSettings();
                Assert.That(app.CurrentScreen, Is.EqualTo(UiScreenId.Trait));
                Assert.That(research.gameObject.activeInHierarchy, Is.True);
            }
            finally
            {
                if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
