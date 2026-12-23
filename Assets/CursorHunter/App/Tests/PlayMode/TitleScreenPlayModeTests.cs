using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class TitleScreenPlayModeTests
    {
        private const string MainPath = "Assets/CursorHunter/App/Scenes/Main.unity";

        [UnityTest]
        public IEnumerator TitleHoverFollowsThePointerAndHandsOffToKeyboardNavigation()
        {
            yield return SceneManager.LoadSceneAsync(MainPath, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath(MainPath);
            try
            {
                yield return null;
                var canvas = scene.GetRootGameObjects().Single(go => go.name == "UICanvas").transform;
                var buttons = canvas.Find("Title_Canvas/Content/Menu").GetComponentsInChildren<Button>();
                Assert.That(buttons.Length, Is.EqualTo(4));
                var events = EventSystem.current;
                var pointer = new PointerEventData(events) { pointerId = -1 };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                void CheckHighlight(Button active)
                {
                    foreach (var button in buttons)
                    {
                        var sprite = button.spriteState.highlightedSprite;
                        Assert.That(sprite, Is.Not.Null, button.name);
                        Assert.That(sprite, Is.Not.SameAs(button.image.sprite));
                        Assert.That(button.image.overrideSprite, Is.SameAs(button == active ? sprite : button.image.sprite), button.name);
                    }
                }

                foreach (var button in buttons)
                {
                    pointer.position = RectTransformUtility.WorldToScreenPoint(canvas.GetComponent<Canvas>().worldCamera,
                        button.transform.position);
                    events.RaycastAll(pointer, hits);
                    Assert.That(hits, Is.Not.Empty, button.name);
                    var target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                    Assert.That(target, Is.SameAs(button.gameObject));
                    ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerEnterHandler);
                    CheckHighlight(button);
                    ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerExitHandler);
                    CheckHighlight(null);
                }

                var settings = buttons.Single(b => b.name == "Settings");
                var credits = buttons.Single(b => b.name == "Credits");
                ExecuteEvents.Execute(settings.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(settings.gameObject, new AxisEventData(events) { moveDir = MoveDirection.Down },
                    ExecuteEvents.moveHandler);
                CheckHighlight(credits);
                pointer.delta = Vector2.right;
                ExecuteEvents.Execute(settings.gameObject, pointer, ExecuteEvents.pointerMoveHandler);
                CheckHighlight(settings);
                ExecuteEvents.Execute(settings.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                CheckHighlight(null);
            }
            finally
            {
                if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            }
        }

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
                var settings = title.Find("Menu/Settings").GetComponent<Button>();
                Assert.That(settings.image.overrideSprite, Is.SameAs(settings.image.sprite));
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
