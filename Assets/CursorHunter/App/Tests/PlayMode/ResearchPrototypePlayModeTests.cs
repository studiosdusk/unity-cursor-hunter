using System.Collections;
using System.Linq;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CursorHunter.App.Tests
{
    public sealed class ResearchPrototypePlayModeTests
    {
        // The current tooltip renders both totals and the arrow in one rich-text line.
        private static void AssertPreview(ResearchTestMap map, string expected)
        {
            map.beforeValue.ForceMeshUpdate();
            Assert.That(map.beforeValue.GetParsedText(), Is.EqualTo(expected));
            Assert.That(map.beforeValue.rectTransform.anchoredPosition.x, Is.EqualTo(0f).Within(.01f));
            Assert.That(map.beforeValue.isTextTruncated, Is.False);
            Assert.That(map.beforeValue.textInfo.lineCount, Is.EqualTo(1));
            Assert.That(map.afterValue.gameObject.activeSelf, Is.False);
            Assert.That(map.arrow.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator CenterNodeRevealsBranchesAndTooltipOnlyWhileHovered()
        {
#if UNITY_EDITOR
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            Assert.That(map.nodes.Count(n => n.gameObject.activeSelf), Is.EqualTo(1));
            var rootNode = map.nodes[0];
            Assert.That(((RectTransform)rootNode.transform).anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(map.tooltipRoot.activeSelf, Is.False);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            rootNode.OnPointerEnter(pointer);
            Assert.That(map.tooltipRoot.activeSelf, Is.True);
            for (int frame = 0; frame < 120 && string.IsNullOrEmpty(map.effectDescription.text); frame++) yield return null;
            Assert.That(map.effectDescription.text, Is.EqualTo("기본 공격 피해 증가 :"));
            Assert.That(map.costLabel.gameObject.activeSelf, Is.True);
            AssertPreview(map, "2 → 4");
            Assert.That(map.tooltipRoot.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(rootNode.transform.localScale.x, Is.EqualTo(1.1f).Within(.01f));
            rootNode.OnPointerClick(pointer);
            Assert.That(rootNode.rank, Is.EqualTo(1));
            Assert.That(map.nodes.Count(n => n.gameObject.activeSelf), Is.EqualTo(7));
            AssertPreview(map, "4 → 6");
            Assert.That(map.nodes[7].gameObject.activeSelf, Is.False);
            // The click compresses the node before overshooting the hovered scale.
            float minimum = 1.1f, maximum = 1.1f;
            float until = Time.realtimeSinceStartup + .5f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                minimum = Mathf.Min(minimum, rootNode.transform.localScale.x);
                maximum = Mathf.Max(maximum, rootNode.transform.localScale.x);
            }
            Assert.That(minimum, Is.LessThan(1.1f));
            Assert.That(maximum, Is.GreaterThan(1.1f));
            Assert.That(rootNode.transform.localScale.x, Is.EqualTo(1.1f).Within(.01f));
            Assert.That(map.nodes[1].transform.localScale.x, Is.EqualTo(1f).Within(.001f));
            rootNode.OnPointerExit(pointer);
            Assert.That(map.tooltipRoot.activeSelf, Is.False);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(rootNode.transform.localScale.x, Is.EqualTo(1f).Within(.01f));
            rootNode.OnPointerEnter(pointer);
            yield return null;
            rootNode.OnPointerExit(pointer);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(rootNode.transform.localScale.x, Is.EqualTo(1f).Within(.01f));
            rootNode.OnPointerEnter(pointer);
            yield return null;
            rootNode.gameObject.SetActive(false);
            Assert.That(rootNode.transform.localScale.x, Is.EqualTo(1f).Within(.01f));
            Assert.That(map.tooltipRoot.activeSelf, Is.False);
            yield return SceneManager.UnloadSceneAsync(scene);
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator SparklesOnlyRunAtMaximumRankAndStopWhenHidden()
        {
#if UNITY_EDITOR
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var node = map.nodes[0];
            Assert.That(node.maxSparkles, Is.Not.Null);
            Assert.That(node.maxSparkles.visualRoot.activeSelf, Is.False);
            Assert.That(node.maxSparkles.sparkles.All(s => s.sprite != null && !s.raycastTarget), Is.True);
            for (int i = 0; i < node.definition.ranks.Length - 1; i++) map.Purchase(node);
            Assert.That(node.maxSparkles.visualRoot.activeSelf, Is.False);
            map.Purchase(node);
            Assert.That(node.rank, Is.EqualTo(node.definition.ranks.Length));
            Assert.That(node.maxSparkles.visualRoot.activeSelf, Is.True);
            for (int frame = 0; frame < 120 && map.costValue.text != "최대 강화"; frame++) yield return null;
            Assert.That(map.effectDescription.text, Is.EqualTo("기본 공격 피해 증가 :"));
            Assert.That(map.beforeValue.text, Is.EqualTo("16"));
            Assert.That(map.beforeValue.rectTransform.anchoredPosition.x, Is.EqualTo(0f).Within(.01f));
            Assert.That(map.afterValue.gameObject.activeSelf, Is.False);
            Assert.That(map.arrow.activeSelf, Is.False);
            Assert.That(map.gemIcon.activeSelf, Is.False);
            Assert.That(map.costLabel.gameObject.activeSelf, Is.False);
            Assert.That(map.costValue.text, Is.EqualTo("최대 강화"));
            Assert.That(map.costValue.rectTransform.anchoredPosition.x, Is.EqualTo(0f).Within(.01f));
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(node.maxSparkles.sparkles[0].color.a, Is.GreaterThan(.05f));
            var pointer = new PointerEventData(EventSystem.current);
            node.OnPointerEnter(pointer);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(node.maxSparkles.visualRoot.activeSelf, Is.True);
            node.OnPointerExit(pointer);
            node.gameObject.SetActive(false);
            Assert.That(node.maxSparkles.visualRoot.activeSelf, Is.False);
            node.gameObject.SetActive(true);
            node.Refresh();
            Assert.That(node.maxSparkles.visualRoot.activeSelf, Is.True);
            node.rank--;
            node.Refresh();
            map.Select(node);
            Assert.That(node.maxSparkles.visualRoot.activeSelf, Is.False);
            AssertPreview(map, "12 → 16");
            Assert.That(map.costLabel.gameObject.activeSelf, Is.True);
            yield return SceneManager.UnloadSceneAsync(scene);
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator TooltipUsesLanguageIndependentNumbersAndRoundedFrames()
        {
#if UNITY_EDITOR
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            map.Purchase(map.nodes[0]);
            map.Select(map.nodes[1]);
            AssertPreview(map, "0.99 → 1.04");
            map.Purchase(map.nodes[1]);
            AssertPreview(map, "1.04 → 1.1");
            map.Select(map.nodes[2]);
            AssertPreview(map, "0.8 → 0.72");
            map.Select(map.nodes[3]);
            AssertPreview(map, "5.00% → 10.00%");
            map.Select(map.nodes[4]);
            AssertPreview(map, "1.5 → 1.6");
            map.Select(map.nodes[5]);
            AssertPreview(map, "100.00% → 101.00%");
            map.Purchase(map.nodes[5]);
            AssertPreview(map, "101.00% → 125.00%");
            map.Select(map.nodes[11]);
            // A second placement starts from the total that includes the previous purchase.
            AssertPreview(map, "101.00% → 102.00%");
            var band=map.tooltipPanel.Find("EffectBand").GetComponent<UnityEngine.UI.Image>();
            var header=map.tooltipPanel.Find("TopFrame_Dark").GetComponent<UnityEngine.UI.Image>();
            Assert.That(band.sprite.name, Is.EqualTo("BasicFrame_Rectangle02_s_Navy"));
            Assert.That(header.enabled, Is.False);
            Assert.That(map.title.gameObject.activeInHierarchy, Is.True);
            Assert.That(header.sprite, Is.EqualTo(band.sprite));
            Assert.That(band.sprite.border.y, Is.GreaterThan(0));
            Assert.That(band.sprite.border.w, Is.EqualTo(band.sprite.border.y));
            Assert.That(((RectTransform)header.transform).sizeDelta.x, Is.EqualTo(-48));
            yield return SceneManager.UnloadSceneAsync(scene);
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator EffectBandRendersRoundedCorners()
        {
#if UNITY_EDITOR
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("A graphics device is required to verify rendered corners.");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            map.Purchase(map.nodes[0]);
            map.Select(map.nodes[1]);
            var cameraObject = new GameObject("TooltipRenderTestCamera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            var canvas = map.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            var band = (RectTransform)map.tooltipPanel.Find("EffectBand");
            var corners = new Vector3[4];
            band.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            camera.Render();
            var oldTarget = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            float Sample(float x, float y) => image.GetPixel(
                Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(min.x, max.x, x)), 0, image.width - 1),
                Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(min.y, max.y, y)), 0, image.height - 1)).grayscale;
            float centerTop = Sample(.5f, .98f);
            float centerBottom = Sample(.5f, .02f);
            Assert.That(Sample(.01f, .98f), Is.GreaterThan(centerTop + .015f), "upper-left corner");
            Assert.That(Sample(.99f, .98f), Is.GreaterThan(centerTop + .015f), "upper-right corner");
            Assert.That(Sample(.01f, .02f), Is.GreaterThan(centerBottom + .015f), "lower-left corner");
            Assert.That(Sample(.99f, .02f), Is.GreaterThan(centerBottom + .015f), "lower-right corner");
            RenderTexture.active = oldTarget;
            camera.targetTexture = null;
            Object.Destroy(image);
            Object.Destroy(target);
            Object.Destroy(cameraObject);
            yield return SceneManager.UnloadSceneAsync(scene);
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator TooltipSwaysOnOpeningAndSuccessfulUpgrade()
        {
#if UNITY_EDITOR
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var node = map.nodes[0];
            var initialRotation = map.tooltipPanel.localRotation;
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            node.OnPointerEnter(pointer);
            Assert.That(map.tooltipRoot.activeSelf, Is.True);
            yield return new WaitForSecondsRealtime(.05f);
            Assert.That(Quaternion.Angle(map.tooltipPanel.localRotation, initialRotation), Is.GreaterThan(.1f));
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(Quaternion.Angle(map.tooltipPanel.localRotation, initialRotation), Is.LessThan(.01f));
            node.OnPointerClick(pointer);
            Assert.That(node.rank, Is.EqualTo(1));
            AssertPreview(map, "4 → 6");
            yield return new WaitForSecondsRealtime(.05f);
            Assert.That(Quaternion.Angle(map.tooltipPanel.localRotation, initialRotation), Is.GreaterThan(.1f));
            node.OnPointerExit(pointer);
            Assert.That(map.tooltipRoot.activeSelf, Is.False);
            Assert.That(Quaternion.Angle(map.tooltipPanel.localRotation, initialRotation), Is.LessThan(.01f));
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(Quaternion.Angle(map.tooltipPanel.localRotation, initialRotation), Is.LessThan(.01f));
            yield return SceneManager.UnloadSceneAsync(scene);
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator BoardDragsWithoutBuyingAndZoomsAroundPointer()
        {
#if UNITY_EDITOR
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var nav = map.navigation;
            Assert.That(nav, Is.Not.Null);
            Assert.That(ExecuteEvents.GetEventHandler<IDragHandler>(map.nodes[0].gameObject), Is.EqualTo(nav.gameObject));
            Assert.That(map.transform.Find("Background").GetComponent<UnityEngine.UI.Image>().raycastTarget, Is.True);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, pointerId = -1 };
            Vector2 ScreenAt(Vector2 p) => RectTransformUtility.WorldToScreenPoint(null, nav.viewport.TransformPoint(p));
            pointer.position = ScreenAt(Vector2.zero);
            map.nodes[0].OnPointerEnter(pointer);
            Assert.That(map.tooltipRoot.activeSelf, Is.True);
            nav.OnBeginDrag(pointer);
            Assert.That(nav.IsDragging, Is.True);
            Assert.That(map.tooltipRoot.activeSelf, Is.False);
            pointer.position = ScreenAt(new Vector2(100f, 60f));
            nav.OnDrag(pointer);
            Assert.That(nav.board.localPosition.x, Is.EqualTo(100f).Within(.1f));
            Assert.That(nav.board.localPosition.y, Is.EqualTo(60f).Within(.1f));
            map.nodes[0].OnPointerClick(pointer);
            Assert.That(map.nodes[0].rank, Is.Zero);
            nav.OnEndDrag(pointer);
            Assert.That(nav.IsDragging, Is.False);
            pointer.position = ScreenAt(new Vector2(130f, 75f));
            Assert.That(RectTransformUtility.ScreenPointToLocalPointInRectangle(nav.board, pointer.position, null, out Vector2 before), Is.True);
            pointer.scrollDelta = Vector2.up;
            nav.OnScroll(pointer);
            Assert.That(nav.Zoom, Is.EqualTo(1.12f).Within(.001f));
            Assert.That(RectTransformUtility.ScreenPointToLocalPointInRectangle(nav.board, pointer.position, null, out Vector2 after), Is.True);
            Assert.That(Vector2.Distance(before, after), Is.LessThan(.01f));
            pointer.scrollDelta = Vector2.down;
            nav.OnScroll(pointer);
            Assert.That(nav.Zoom, Is.EqualTo(1f).Within(.001f));
            for (int i = 0; i < 50; i++) { pointer.scrollDelta = Vector2.up; nav.OnScroll(pointer); }
            Assert.That(nav.Zoom, Is.EqualTo(1.8f).Within(.001f));
            for (int i = 0; i < 50; i++) { pointer.scrollDelta = Vector2.down; nav.OnScroll(pointer); }
            Assert.That(nav.Zoom, Is.EqualTo(.6f).Within(.001f));
            pointer.position = ScreenAt(Vector2.zero);
            nav.OnBeginDrag(pointer);
            pointer.position = ScreenAt(new Vector2(50000f, 50000f));
            nav.OnDrag(pointer);
            Assert.That(nav.board.localPosition.x, Is.LessThan(nav.viewport.rect.xMax + nav.board.rect.width * nav.Zoom));
            Assert.That(nav.board.localPosition.y, Is.LessThan(nav.viewport.rect.yMax + nav.board.rect.height * nav.Zoom));
            nav.OnEndDrag(pointer);
            yield return SceneManager.UnloadSceneAsync(scene);
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator ResearchMapPreservesAuthoredTextFontAndStyle()
        {
#if UNITY_EDITOR
            var root = new GameObject("Font Preservation Test", typeof(RectTransform));
            root.SetActive(false);
            var map = root.AddComponent<ResearchTestMap>();
            TMPro.TextMeshProUGUI Label(string name)
            {
                var child = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                child.transform.SetParent(root.transform, false);
                return child.GetComponent<TMPro.TextMeshProUGUI>();
            }
            map.tooltipPanel = root.GetComponent<RectTransform>();
            map.nodes = System.Array.Empty<ResearchTestNode>();
            map.title = Label("title");
            map.beforeValue = Label("before");
            map.afterValue = Label("after");
            map.costValue = Label("cost");
            map.costLabel = Label("cost label");
            map.rankInfo = Label("rank");
            map.effectDescription = Label("description");
            var authoredFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            Assert.That(authoredFont, Is.Not.Null);
            map.title.font = authoredFont;
            map.title.fontStyle = TMPro.FontStyles.Italic;
            root.SetActive(true);
            yield return null;
            Assert.That(map.title.font, Is.SameAs(authoredFont));
            Assert.That(map.title.fontStyle, Is.EqualTo(TMPro.FontStyles.Italic));
            Object.Destroy(root);
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator TooltipExpandsForLargePricesWithoutOverlappingGemIcon()
        {
#if UNITY_EDITOR
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var node = map.nodes[0];
            var original = node.definition;
            var definition = Object.Instantiate(original);
            definition.ranks = (ResearchRank[])original.ranks.Clone();
            node.definition = definition;
            float initialWidth = map.tooltipPanel.rect.width;
            void AssertCenteredPrice()
            {
                var label = map.costLabel.rectTransform;
                var value = map.costValue.rectTransform;
                var icon = (RectTransform)map.gemIcon.transform;
                float Left(RectTransform item) => item.anchoredPosition.x - item.rect.width * .5f;
                float Right(RectTransform item) => item.anchoredPosition.x + item.rect.width * .5f;
                Assert.That(Left(value) - Right(label), Is.EqualTo(8f).Within(.01f));
                Assert.That(Left(icon) - Right(value), Is.EqualTo(8f).Within(.01f));
                Assert.That(Left(label) + Right(icon), Is.EqualTo(0f).Within(.01f));
                Assert.That(Right(icon), Is.LessThanOrEqualTo(map.tooltipPanel.rect.width * .5f - 23.99f));
            }
            try
            {
                foreach (long price in new long[] { 1000L, 100000000L, long.MaxValue })
                {
                    definition.ranks[0].garnetCost = price;
                    map.Select(node);
                    Canvas.ForceUpdateCanvases();
                    map.costValue.ForceMeshUpdate();
                    AssertCenteredPrice();
                    Assert.That(map.costValue.text, Is.EqualTo(CursorHunter.Contracts.CompactAmount.Format(price)));
                    Assert.That(map.costValue.isTextTruncated, Is.False);
                }
                // The compact price and the balance would both read 9.22Qi. Show the exact price in this case.
                map.testGarnet = long.MaxValue - 1;
                map.Select(node);
                Canvas.ForceUpdateCanvases();
                map.costValue.ForceMeshUpdate();
                AssertCenteredPrice();
                Assert.That(map.costValue.text, Is.EqualTo(long.MaxValue.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)));
                Assert.That(map.costValue.isTextTruncated, Is.False);
                Assert.That(map.tooltipPanel.rect.width, Is.GreaterThan(initialWidth));
                definition.ranks[0].garnetCost = 100;
                // Number abbreviates large totals. Use unabridged percentages to force a wide comparison.
                definition.presentation.valueDisplay = ResearchValueDisplay.PercentPoints;
                for (int i = 0; i < definition.ranks.Length; i++) definition.ranks[i].levelDelta = 1234567890123456f;
                node.rank = 1;
                map.Select(node);
                Canvas.ForceUpdateCanvases();
                map.beforeValue.ForceMeshUpdate();
                Assert.That(map.beforeValue.GetParsedText(), Does.Contain(" → "));
                Assert.That(map.beforeValue.textInfo.lineCount, Is.EqualTo(1));
                Assert.That(map.beforeValue.isTextTruncated, Is.False);
                Assert.That(map.tooltipPanel.rect.width, Is.GreaterThan(initialWidth));
                AssertCenteredPrice();
                definition.presentation.valueDisplay = original.presentation.valueDisplay;
                for (int i = 0; i < definition.ranks.Length; i++) definition.ranks[i].levelDelta = original.ranks[i].levelDelta;
                node.rank = definition.ranks.Length;
                map.Select(node);
                Canvas.ForceUpdateCanvases();
                map.costValue.ForceMeshUpdate();
                Assert.That(map.costValue.isTextTruncated, Is.False);
                Assert.That(map.tooltipPanel.rect.width, Is.EqualTo(initialWidth).Within(.01f));
            }
            finally
            {
                node.definition = original;
                Object.Destroy(definition);
            }
            yield return SceneManager.UnloadSceneAsync(scene);
#else
            yield return null;
#endif
        }
        [UnityTest]
        public IEnumerator FramesAndUpgradeIndicatorsFollowPurchaseAvailability()
        {
#if UNITY_EDITOR
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/Progression/Scenes/ResearchPrototype.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            yield return null;
            var map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            Assert.That(map.nodes.All(node => node.icon != null && node.icon.sprite == node.definition.icon), Is.True);
            Assert.That(map.nodes.All(node => node.border != null && node.border.sprite.name == "ItemFrame01_White2" && !node.border.raycastTarget), Is.True);
            Assert.That(map.nodes.All(node => node.upgradeIndicator != null &&
                node.upgradeIndicator.GetComponent<UnityEngine.UI.Image>().sprite.name == "UI_Symbol_Plus_02_Green" &&
                !node.upgradeIndicator.GetComponent<UnityEngine.UI.Image>().raycastTarget), Is.True);
            var first = map.nodes[0];
            var originalDefinition = first.definition;
            first.definition = map.nodes[1].definition;
            first.Refresh();
            Assert.That(first.icon.sprite, Is.EqualTo(first.definition.icon), "The definition selects the icon.");
            first.definition = originalDefinition;
            first.Refresh();
            Assert.That(first.upgradeIndicator.activeSelf, Is.True, "An affordable rank-zero node shows the plus icon.");
            Assert.That(first.frame.color, Is.EqualTo(map.unpurchasedColor));
            Assert.That(first.border.color, Is.EqualTo(new Color(.12f, .18f, .27f)));
            Assert.That(map.nodes.Skip(1).All(node => !node.gameObject.activeInHierarchy && !node.upgradeIndicator.activeSelf), Is.True);
            map.testGarnet = 100;
            map.RefreshNodes();
            map.Purchase(first);
            Assert.That(map.testGarnet, Is.Zero);
            Assert.That(map.nodes.Where(node => node.gameObject.activeInHierarchy).All(node => !node.upgradeIndicator.activeSelf), Is.True);
            map.testGarnet = 10000;
            map.RefreshNodes();
            Assert.That(first.upgradeIndicator.activeSelf, Is.True);
            Assert.That(map.nodes.Where(node => node.gameObject.activeInHierarchy).All(node => node.upgradeIndicator.activeSelf == map.CanPurchase(node)), Is.True);
            Assert.That(first.frame.color, Is.EqualTo(map.unpurchasedColor), "Partially upgraded nodes remain blue.");
            while (first.rank < first.definition.ranks.Length) map.Purchase(first);
            Assert.That(first.upgradeIndicator.activeSelf, Is.False);
            Assert.That(first.frame.color, Is.EqualTo(map.completedColor));
            Assert.That(first.border.color, Is.EqualTo(new Color(.48f, .27f, .07f)));
            Assert.That(map.nodes[1].upgradeIndicator.activeSelf, Is.EqualTo(map.CanPurchase(map.nodes[1])));
            Assert.That(map.nodes.Where(node => node.incomingLine != null).All(node => ((RectTransform)node.incomingLine.transform).sizeDelta.x == 10f), Is.True);
            map.Purchase(map.nodes[1]);
            Assert.That(map.nodes[1].upgradeIndicator.activeSelf, Is.True);
            yield return SceneManager.UnloadSceneAsync(scene);
#else
            yield return null;
#endif
        }
    }
}
