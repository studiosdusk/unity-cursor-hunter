using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class StarWipePlayModeTests
    {
        private const string Main = "Assets/CursorHunter/App/Scenes/Main.unity";

        [UnityTest]
        public IEnumerator TabsAndCombatReuseOneWipeAndSkipOverlays()
        {
            using var profile = new VisitedTabProfile();
            yield return SceneManager.LoadSceneAsync(Main, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath(Main);
            float scale = Time.timeScale;
            try
            {
                yield return null;
                var roots = scene.GetRootGameObjects();
                var app = roots.SelectMany(root => root.GetComponentsInChildren<AppUiRootController>(true)).Single();
                var canvas = roots.Single(root => root.name == "UICanvas");
                var menu = canvas.GetComponent<ProgressionTopMenu>();
                var wipe = roots.SelectMany(root => root.GetComponentsInChildren<StarWipe>(true)).Single();
                Assert.That(wipe.enabled, Is.False);
                Assert.That(wipe.raycastTarget, Is.False);
                Assert.That(wipe.GetComponentInParent<GraphicRaycaster>(), Is.Null);
                Assert.That(wipe.material.shader.name, Is.EqualTo("CursorHunter/UI/StarWipe"));
                app.ShowSettings();
                app.CloseSettings();
                Assert.That(wipe.enabled, Is.False);
                Time.timeScale = 0f;
                app.ShowTrait();
                Assert.That(wipe.enabled, Is.True);
                float deadline = Time.realtimeSinceStartup + wipe.Duration + .2f;
                while (wipe.enabled && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(wipe.enabled, Is.False);
                menu.ShowResearch();
                Assert.That(wipe.enabled, Is.False);
                canvas.transform.Find("TopMenu/Menus/Contents_Info").GetComponent<Button>().onClick.Invoke();
                Assert.That(wipe.enabled, Is.False);
                foreach (var select in new System.Action[] { menu.ShowRelics, menu.ShowTalents, menu.ShowPets,
                    menu.ShowWorld, menu.LeaveWorld, menu.ShowResearch, app.EnterCombat, app.EnterCombat, app.ShowTrait })
                {
                    select();
                    Assert.That(wipe.enabled, Is.True, select.Method.Name);
                    app.ShowSettings();
                    Assert.That(wipe.enabled, Is.False);
                    app.CloseSettings();
                    Assert.That(wipe.enabled, Is.False);
                }
            }
            finally
            {
                Time.timeScale = scale;
                if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator BothStylesUsePreassignedMaterialsOnTheSameWave()
        {
            yield return SceneManager.LoadSceneAsync(Main, LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByPath(Main);
            try
            {
                var wipe = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StarWipe>(true)).Single();
                using var inspector = new UnityEditor.SerializedObject(wipe);
                var style = inspector.FindProperty("style");
                style.enumValueIndex = 0;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                var casual = wipe.materialForRendering;
                Assert.That(casual.IsKeywordEnabled("SIMPLE_CASUAL"), Is.True);
                Assert.That(casual.shader.isSupported, Is.True);
                foreach (string property in new[] { "_StarTex", "_SparkleTex", "_RhombusTex" })
                {
                    var texture = casual.GetTexture(property);
                    Assert.That(texture, Is.Not.Null, property);
                    Assert.That(UnityEditor.AssetDatabase.GetAssetPath(texture),
                        Does.StartWith("Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/"), property);
                }

                style.enumValueIndex = 1;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                var original = wipe.materialForRendering;
                Assert.That(original.shader, Is.SameAs(casual.shader));
                Assert.That(original.IsKeywordEnabled("SIMPLE_CASUAL"), Is.False);
                style.enumValueIndex = 0;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(wipe.materialForRendering, Is.SameAs(casual));
            }
            finally
            {
                if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator PointerReleaseRevealsTheNextPageFromTheClick()
        {
            if (Application.isBatchMode) Assert.Ignore("Needs a rendered Game view for the outgoing frame.");
            using var profile = new VisitedTabProfile();
            var background = InputSystem.settings.backgroundBehavior;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = InputSystem.AddDevice<Mouse>();
            Scene scene = default;
            try
            {
                yield return SceneManager.LoadSceneAsync(Main, LoadSceneMode.Additive);
                scene = SceneManager.GetSceneByPath(Main);
                yield return null;
                var roots = scene.GetRootGameObjects();
                var canvas = roots.Single(root => root.name == "UICanvas").transform;
                var wipe = roots.SelectMany(root => root.GetComponentsInChildren<StarWipe>(true)).Single();
                var play = canvas.Find("Title_Canvas/Content/Menu/Play");
                var tabs = canvas.Find("TopMenu/Menus/Button_MainMenu");
                var actions = canvas.Find("ButtomMenu/Menus/Button_MainMenu");
                var hunt = roots.SelectMany(root => root.GetComponentsInChildren<HuntManager>(true)).Single();
                var inspector = new UnityEditor.SerializedObject(hunt);
                inspector.FindProperty("connectTraitScreenToCombat").boolValue = false;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                var balance = hunt.CaptureCombatBalanceSettings();
                balance.UsePlayerProgression = false;
                Assert.That(hunt.TrySetCombatBalanceSettings(balance, out var error), Is.True, error);
                Texture previous = null;
                var world = tabs.Find("Button_World");
                var battle = actions.Find("Button_Battle");
                foreach (var target in new[] { play, tabs.Find("Button_Artifact"), world, battle, actions.Find("Button_Boss") })
                {
                    // Menu layouts become active after the previous click's end-of-frame capture.
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    Assert.That(target.gameObject.activeInHierarchy, Is.True, target.name);
                    var point = RectTransformUtility.WorldToScreenPoint(null, target.position) + Vector2.right * 7f;
                    var state = new MouseState { position = point };
                    InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left));
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                    yield return null;
                    yield return null;
                    Assert.That(wipe.enabled, Is.True, target.name);
                    Assert.That(wipe.Origin.x, Is.EqualTo(point.x / Screen.width).Within(.002f));
                    Assert.That(wipe.Origin.y, Is.EqualTo(point.y / Screen.height).Within(.002f));
                    Assert.That(wipe.mainTexture, Is.InstanceOf<RenderTexture>());
                    Assert.That(wipe.mainTexture.width, Is.EqualTo(Screen.width));
                    Assert.That(wipe.mainTexture.height, Is.EqualTo(Screen.height));
                    if (previous != null) Assert.That(wipe.mainTexture, Is.SameAs(previous));
                    previous = wipe.mainTexture;
                    if (target == world) Assert.That(canvas.Find("World_Canvas").gameObject.activeInHierarchy, Is.True);
                    if (target == battle)
                    {
                        Assert.That(hunt.IsCombatRunActive, Is.True);
                        hunt.ReturnToResearch();
                    }
                }
                Assert.That(hunt.IsBossCombatActive, Is.True);
                hunt.ResetPrototypeRun();
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            }
        }
#endif
    }
}
