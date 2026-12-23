using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CursorHunter.Contracts;
using CursorHunter.Progression;
using DG.Tweening;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class TraitCardCanvasPlayModeTests : ResearchStartFixture
    {
        private const string Key = "cursor_hunter.progression.v1";

        [UnityTest]
        public IEnumerator DiamondCardStaysHiddenUntilRevealAndRestoresOtherStyles()
        {
#if UNITY_EDITOR
            const string id = "trait_card.farsight";
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
            for (int frame = 0; frame < 180 && LocalizationSettings.AvailableLocales.GetLocale("ko") == null; frame++) yield return null;
            var originalLocale = LocalizationSettings.SelectedLocale;
            Scene scene = default;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, new string[0], null, null,
                    newTraitCards: new TraitCardProgressData { points = 1, candidateIds = new List<string> {
                        id, "trait_card.expanding_focus", "trait_card.hunting_wisdom" } }), Is.True);
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("ko");
                VisitedTabProfile.Seed(ProgressionTab.Traits);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                var progression = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TraitScreenController>(true)).Single();
                ui.GetComponent<ProgressionTopMenu>().ShowTalents(); yield return null;
                var canvas = ui.GetComponentInChildren<TraitCardCanvas>(true);
                var slot = canvas.GetComponentsInChildren<TraitCardSlot>(true).Single(card => card.CardId == id);
                var front = slot.transform.Find("Visual/RevealedView");
                var sparkles = slot.GetComponentInChildren<TraitCardSparkles>(true);
                Assert.That(slot.IsLocked, Is.True);
                Assert.That(slot.ShowsDiamond, Is.False);
                Assert.That(front.gameObject.activeSelf, Is.False);
                canvas.RevealCards();
                Assert.That(front.gameObject.activeSelf, Is.False, "The grade is hidden until the front flips over.");
                yield return WaitForReveal(canvas);
                for (int frame = 0; frame < 180 && slot.DisplayedTitle != "천리안"; frame++) yield return null;
                Assert.That(slot.ShowsDiamond, Is.True);
                Assert.That(slot.DisplayedTitle, Is.EqualTo("천리안"));
                var cardTitle = front.Find("Text_ListTitle").GetComponent<TMP_Text>();
                var body = front.Find("Text_ListDesc").GetComponent<TMP_Text>();
                Assert.That(cardTitle.color, Is.EqualTo((Color)new Color32(10, 48, 66, 255)));
                Assert.That(body.color, Is.EqualTo((Color)new Color32(14, 61, 77, 255)));
                Assert.That(slot.DisplayedDescription, Does.Contain("<color=#006E82>"));
                CursorHunter.Data.LocalizationCatalog.SetLanguage("en");
                Assert.That(cardTitle.color, Is.EqualTo((Color)new Color32(10, 48, 66, 255)));
                Assert.That(slot.DisplayedDescription, Does.Contain("<color=#006E82>"));
                CursorHunter.Data.LocalizationCatalog.SetLanguage("ko");
                Assert.That(slot.DisplayedDescription, Does.Contain("<color=#006E82>"));
                Assert.That(Regex.Replace(slot.DisplayedDescription, "</?(nobr|color[^>]*)>", ""), Is.EqualTo("커서의 공격 범위가 100% 증가합니다."));
                Assert.That(UnityEditor.AssetDatabase.GetAssetPath(front.GetComponent<Image>().sprite), Does.EndWith("ListFrame10_White.png"));
                Assert.That(sparkles.gameObject.activeSelf, Is.True);
                Assert.That(sparkles.GetComponentsInChildren<Image>(true)[0].color, Is.EqualTo((Color)new Color32(41, 210, 226, 255)));
                slot.Display(progression.GetTraitCard("trait_card.expanding_focus"), true, true);
                Assert.That(slot.ShowsGold, Is.True);
                Assert.That(cardTitle.color, Is.EqualTo((Color)new Color32(86, 52, 12, 255)));
                Assert.That(body.color, Is.EqualTo((Color)new Color32(104, 66, 18, 255)));
                Assert.That(slot.ShowsDiamond, Is.False);
                Assert.That(sparkles.GetComponentsInChildren<Image>(true)[0].color, Is.EqualTo(new Color(1f, .96f, .69f, 1f)));
                slot.Display(progression.GetTraitCard("trait_card.hunting_wisdom"), true, true);
                Assert.That(sparkles.gameObject.activeSelf, Is.False);

                slot.Display(progression.GetTraitCard(id), true, true);
                slot.OnPointerClick(new PointerEventData(EventSystem.current));
                Assert.That(progression.TraitCards.OwnedIds, Does.Contain(id));
                yield return new WaitForSecondsRealtime(.7f);
                var owned = canvas.transform.Find("IconLayout/Owned_" + id).GetComponent<TraitCardOwnedIcon>();
                var ownedFrame = owned.transform.Find("Background").GetComponent<Image>();
                Assert.That(UnityEditor.AssetDatabase.GetAssetPath(ownedFrame.sprite), Does.EndWith("ItemFrame07_White1.png"));
                Assert.That(ownedFrame.color, Is.EqualTo((Color)new Color32(151, 237, 246, 255)));
                owned.OnPointerEnter(new PointerEventData(EventSystem.current));
                var tooltip = canvas.transform.Find("TraitOwnedTooltip");
                var tooltipTitle = tooltip.Find("Popup/TopFrame_Dark/ResearchTitle").GetComponent<TMP_Text>();
                var tooltipDescription = tooltip.Find("Popup/EffectDescription").GetComponent<TMP_Text>();
                for (int frame = 0; frame < 180 && (tooltipTitle.text != "천리안" || !tooltipDescription.text.Contains("100%")); frame++) yield return null;
                Assert.That(tooltip.gameObject.activeSelf, Is.True);
                Assert.That(tooltipTitle.text, Is.EqualTo("천리안"));
                Assert.That(tooltipTitle.color, Is.EqualTo((Color)new Color32(123, 239, 249, 255)));
                Assert.That(Regex.Replace(tooltipDescription.text, "</?nobr>", ""), Is.EqualTo("커서의 공격 범위가 100% 증가합니다."));
            }
            finally
            {
                LocalizationSettings.SelectedLocale = originalLocale;
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator RevealedTreasureChestShowsConfiguredChanceInBothLanguages()
        {
#if UNITY_EDITOR
            const string chestId = "trait_card.treasure_chest";
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
            for (int frame = 0; frame < 180 && LocalizationSettings.AvailableLocales.GetLocale("ko") == null; frame++) yield return null;
            var originalLocale = LocalizationSettings.SelectedLocale;
            Scene scene = default;
            CursorHunter.Data.TraitCardDefinition chest = null;
            float originalChance = 0;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, new string[0], null, null,
                    newTraitCards: new TraitCardProgressData { revealed = true,
                        candidateIds = new List<string> { chestId, "trait_card.lucky_settlement", "trait_card.expanding_focus" } }), Is.True);
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("ko");
                yield return LocalizationSettings.InitializationOperation;
                VisitedTabProfile.Seed(ProgressionTab.Traits);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                var progression = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TraitScreenController>(true)).Single();
                chest = progression.GetTraitCard(chestId);
                originalChance = chest.gameplay.treasureChest.chancePercent;
                chest.gameplay.treasureChest.chancePercent = 27.5f;
                ui.GetComponent<ProgressionTopMenu>().ShowTalents(); yield return null;
                var slot = ui.GetComponentInChildren<TraitCardCanvas>(true).GetComponentsInChildren<TraitCardSlot>(true)
                    .Single(card => card.CardId == chestId);
                var koTable = LocalizationSettings.StringDatabase.GetTable("TraitCard", LocalizationSettings.SelectedLocale);
                string koTitle = koTable.GetEntry(chestId + ".title").Value;
                for (int frame = 0; frame < 180 && (slot.DisplayedTitle != koTitle || !slot.DisplayedDescription.Contains("27.50%")); frame++) yield return null;
                Assert.That(slot.DisplayedTitle, Is.EqualTo(koTitle));
                Assert.That(slot.DisplayedDescription, Does.Contain("일반 전투"));
                Assert.That(slot.DisplayedDescription, Does.Contain("27.50%"));
                Assert.That(slot.DisplayedDescription, Does.Not.Contain("{chance}"));
                Assert.That(slot.ShowsGold, Is.False);
                Assert.That(ui.GetComponentInChildren<TraitCardCanvas>(true).GetComponentsInChildren<TraitCardSlot>(true)
                    .Single(card => card.CardId == "trait_card.expanding_focus").ShowsGold, Is.True);

                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("en");
                yield return LocalizationSettings.InitializationOperation;
                var enTable = LocalizationSettings.StringDatabase.GetTable("TraitCard", LocalizationSettings.SelectedLocale);
                string enTitle = enTable.GetEntry(chestId + ".title").Value;
                string enDescription = TraitCardTextFormatter.Format(enTable.GetEntry(chestId + ".description").Value, chest.gameplay);
                for (int frame = 0; frame < 180 && (slot.DisplayedTitle != enTitle ||
                    Regex.Replace(slot.DisplayedDescription, "</?(nobr|color[^>]*)>", "") != enDescription); frame++) yield return null;
                Assert.That(slot.DisplayedTitle, Is.EqualTo(enTitle));
                Assert.That(Regex.Replace(slot.DisplayedDescription, "</?(nobr|color[^>]*)>", ""), Is.EqualTo(enDescription));
                Assert.That(slot.DisplayedDescription, Does.Contain("Normal battles"));
                Assert.That(slot.DisplayedDescription, Does.Contain("<color=#"));
                Assert.That(slot.DisplayedDescription, Does.Contain("27.50%"));
                Assert.That(slot.DisplayedDescription, Does.Not.Contain("{count}"));
            }
            finally
            {
                if (chest != null) chest.gameplay.treasureChest.chancePercent = originalChance;
                LocalizationSettings.SelectedLocale = originalLocale;
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
            // Finish restoring the string tables before the next test loads Main.
            yield return LocalizationSettings.InitializationOperation;
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator LockedCardsRespondToMouseHoverWithoutBeingSelected()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
            var oldBackground = InputSystem.settings.backgroundBehavior;
            var oldEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = InputSystem.AddDevice<Mouse>();
            Scene scene = default;
            float oldTimeScale = Time.timeScale;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, new string[0], null, null,
                    newTraitCards: new TraitCardProgressData { points = 1 }), Is.True);
                VisitedTabProfile.Seed(ProgressionTab.Traits);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                var progression = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TraitScreenController>(true)).Single();
                ui.GetComponent<ProgressionTopMenu>().ShowTalents(); yield return null;
                var canvas = ui.GetComponentInChildren<TraitCardCanvas>(true);
                var slots = canvas.GetComponentsInChildren<TraitCardSlot>(true);
                Time.timeScale = 0;
                Canvas.ForceUpdateCanvases();

                foreach (var slot in slots)
                {
                    Vector3 restingScale = slot.transform.localScale;
                    Vector2 position = RectTransformUtility.WorldToScreenPoint(null, slot.transform.position);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
                    yield return new WaitForSecondsRealtime(.2f);
                    Assert.That(slot.transform.localScale.x, Is.EqualTo(restingScale.x * 1.06f).Within(.001f));
                    Assert.That(slot.IsLocked, Is.True);
                    Assert.That(slot.IsSelectable, Is.False);
                    Assert.That(slot.transform.Find("Visual/RevealedView").gameObject.activeSelf, Is.False);
                    Assert.That(slot.GetComponentInChildren<RawImage>(true).enabled, Is.False,
                        "Hover must not replay the card reveal effect.");
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(0, 0) });
                    yield return new WaitForSecondsRealtime(.2f);
                    Assert.That(Vector3.Distance(slot.transform.localScale, restingScale), Is.LessThan(.001f));
                }

                var hovered = slots[0];
                Vector3 originalScale = hovered.transform.localScale;
                Vector2 hoveredPosition = RectTransformUtility.WorldToScreenPoint(null, hovered.transform.position);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = hoveredPosition });
                yield return new WaitForSecondsRealtime(.2f);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = hoveredPosition, buttons = 1 });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = hoveredPosition });
                yield return null;
                Assert.That(progression.TraitCards.Level, Is.Zero);
                Assert.That(progression.TraitCards.Points, Is.EqualTo(1));
                Assert.That(progression.TraitCards.Revealed, Is.False);
                Assert.That(progression.TraitCards.OwnedIds, Is.Empty);

                canvas.RevealCards();
                Assert.That(canvas.IsAnimating, Is.True);
                Assert.That(Vector3.Distance(hovered.transform.localScale, originalScale), Is.LessThan(.001f));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(0, 0) });
                yield return null; yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = hoveredPosition });
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(Vector3.Distance(hovered.transform.localScale, originalScale), Is.LessThan(.001f),
                    "Hover is disabled while the cards are being revealed.");
                yield return WaitForReveal(canvas);
                Assert.That(slots.All(slot => slot.IsSelectable), Is.True);
            }
            finally
            {
                Time.timeScale = oldTimeScale;
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                if (mouse.added) InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorBehavior;
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator DraftPersistsAndSelectionFliesIntoOwnedListWithoutControlsBeingCreated()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
            foreach (string key in keys) PlayerPrefs.DeleteKey(key);
            VisitedTabProfile.Seed(ProgressionTab.Traits);
            var scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            float oldTimeScale = Time.timeScale;
            try
            {
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                var progression = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TraitScreenController>(true)).Single();
                var canvas = ui.GetComponentInChildren<TraitCardCanvas>(true);
                var menu = ui.GetComponent<ProgressionTopMenu>();
                menu.ShowTalents(); yield return null;
                var slots = canvas.GetComponentsInChildren<TraitCardSlot>(true);
                Assert.That(slots.Length, Is.EqualTo(3));
                Assert.That(slots.All(slot => slot.IsLocked && !slot.IsSelectable), Is.True);
                var revealButton = canvas.transform.Find("TraitCard_OpenButton").GetComponent<Button>();
                var buttonText = revealButton.transform.Find("Text").GetComponent<TMP_Text>();
                var costView = revealButton.transform.Find("RevealCostView").gameObject;
                var costHeading = costView.transform.Find("RevealCostHeading").GetComponent<TMP_Text>();
                var costRow = costView.transform.Find("RevealCostRow");
                var costValue = costRow.Find("RevealCostValue").GetComponent<TMP_Text>();
                var costIcon = costRow.Find("TraitPointIcon").GetComponent<Image>();
                var pointsText = canvas.transform.Find("TraitPointView").GetComponentInChildren<TMP_Text>();
                var levelText = canvas.transform.Find("TraitLevel_Text").GetComponent<TMP_Text>();
                var rerolls = canvas.GetComponentsInChildren<TraitCardRerollButton>(true);
                Assert.That(rerolls.Length, Is.EqualTo(3));
                Assert.That(rerolls.All(b => !b.gameObject.activeSelf), Is.True);
                Assert.That(canvas.GetComponentsInChildren<Button>(true).Length, Is.EqualTo(4));
                Assert.That(revealButton.interactable, Is.False);
                Assert.That(costView.activeSelf, Is.True);
                Assert.That(buttonText.gameObject.activeSelf, Is.False);
                Assert.That(costHeading.text, Is.EqualTo("특성 카드 공개"));
                Assert.That(costValue.text, Is.EqualTo("1"));
                Assert.That((Color32)costHeading.color, Is.EqualTo(new Color32(255, 120, 100, 255)));
                Assert.That((Color32)costValue.color, Is.EqualTo(new Color32(255, 120, 100, 255)));
                Assert.That(costIcon.sprite, Is.EqualTo(UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/DownLoadAssets/IconPack/2D Minimal-IconPack/Icons/128/Item_Book_01_Purple.png")));
                Assert.That(costIcon.raycastTarget, Is.False);
                Assert.That(pointsText.text, Is.EqualTo("0"));
                Assert.That(levelText.text, Is.EqualTo("특성 레벨 : 0"));
                Assert.That(canvas.transform.Find("IconLayout").Cast<Transform>().All(t => !t.gameObject.activeSelf), Is.True);
                canvas.RevealCards(); Assert.That(canvas.IsAnimating, Is.False);

                var request = new RunRequest("trait-card-test-" + Guid.NewGuid(), 20);
                var result = new RunResult(request, RunEndReason.TimeExpired, RunSettlementPolicy.Eligible,
                    20, 10, 0, 0, null, null, ProgressionLevelCurve.TotalExperienceForLevel(22));
                Assert.That(progression.GrantSettledRun(result), Is.True);
                Assert.That(progression.TraitCards.Points, Is.EqualTo(21));
                Assert.That(progression.TraitCards.Capture().remainingRerolls, Is.Zero);
                Assert.That(progression.GrantSettledRun(result), Is.True);
                Assert.That(progression.TraitCards.Points, Is.EqualTo(21), "Duplicate settlement must not grant levels again.");
                Assert.That(progression.TraitCards.Capture().remainingRerolls, Is.Zero);
                Assert.That(pointsText.text, Is.EqualTo("21"));
                Assert.That(revealButton.interactable, Is.True);
                Assert.That((Color32)costHeading.color, Is.EqualTo(new Color32(184, 245, 138, 255)));
                Assert.That((Color32)costValue.color, Is.EqualTo(new Color32(184, 245, 138, 255)));

                Time.timeScale = 0; // UI uses unscaled time.
                var eventSystem = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<EventSystem>(true)).Single();
                Canvas.ForceUpdateCanvases();
                var buttonPointer = new PointerEventData(eventSystem) {
                    position = RectTransformUtility.WorldToScreenPoint(null, revealButton.transform.position) };
                var buttonHits = new List<RaycastResult>();
                eventSystem.RaycastAll(buttonPointer, buttonHits);
                Assert.That(buttonHits, Is.Not.Empty);
                Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(buttonHits[0].gameObject),
                    Is.EqualTo(revealButton.gameObject), "The authored button must receive pointer clicks.");
                revealButton.onClick.Invoke(); revealButton.onClick.Invoke();
                Assert.That(costView.activeSelf, Is.False);
                Assert.That(buttonText.gameObject.activeSelf, Is.True);
                Assert.That(buttonText.text, Is.EqualTo("공개 중…"));
                Assert.That(progression.TraitCards.Points, Is.EqualTo(20));
                Assert.That(pointsText.text, Is.EqualTo("20"));
                Assert.That(revealButton.interactable, Is.False);
                Assert.That(progression.TraitCards.Level, Is.Zero);
                Assert.That(slots.All(slot => !slot.IsSelectable), Is.True);
                Assert.That(slots.All(slot => slot.IsLocked), Is.True, "No front may show before its face swap.");
                Assert.That(slots.All(slot => slot.transform.Find("RevealGlow").gameObject.activeSelf), Is.True);
                Assert.That(slots.All(slot => !slot.GetComponentInChildren<RawImage>(true).enabled), Is.True,
                    "The flash stays hidden until a rare card reaches its reveal moment.");
                string[] draft = progression.TraitCards.CandidateIds.ToArray();
                menu.ShowResearch(); menu.ShowTalents(); yield return null;
                Assert.That(canvas.IsAnimating, Is.False);
                Assert.That(progression.TraitCards.CandidateIds, Is.EqualTo(draft));
                Assert.That(slots.All(slot => !slot.IsLocked && slot.IsSelectable), Is.True);
                foreach (var slot in slots) AssertFlipRestored(slot);
                Assert.That(revealButton.gameObject.activeSelf, Is.False);
                Assert.That(rerolls.All(b => b.Button.IsInteractable() && b.gameObject.activeInHierarchy), Is.True);
                Canvas.ForceUpdateCanvases();
                for (int i = 0; i < 3; i++)
                {
                    var target = rerolls[i];
                    Assert.That(target.GetComponentInChildren<TMP_Text>(true), Is.Null);
                    Assert.That(target.transform.position.x, Is.EqualTo(slots[i].transform.position.x).Within(.1f));
                    Assert.That(target.transform.position.y, Is.LessThan(slots[i].transform.position.y));
                    buttonPointer.position = RectTransformUtility.WorldToScreenPoint(null, target.transform.position);
                    eventSystem.RaycastAll(buttonPointer, buttonHits);
                    Assert.That(buttonHits, Is.Not.Empty);
                    Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(buttonHits[0].gameObject),
                        Is.EqualTo(target.gameObject));
                }
                var middle = rerolls[1];
                buttonPointer.position = RectTransformUtility.WorldToScreenPoint(null, middle.transform.position);
                ExecuteEvents.Execute(middle.gameObject, buttonPointer, ExecuteEvents.pointerClickHandler);
                Assert.That(canvas.IsAnimating, Is.True);
                Assert.That(slots.Select(s => s.IsLocked), Is.EqualTo(new[] { false, true, false }));
                Assert.That(slots.All(s => !s.IsSelectable), Is.True);
                Assert.That(rerolls.All(b => !b.Button.interactable), Is.True);
                rerolls[0].Button.onClick.Invoke();
                middle.Button.onClick.Invoke();
                slots[0].OnPointerClick(buttonPointer);
                Assert.That(progression.TraitCards.Points, Is.EqualTo(20));
                Assert.That(progression.TraitCards.Level, Is.Zero);
                Assert.That(progression.TraitCards.Capture().rerolledSlots, Is.EqualTo(2));
                string replacement = progression.TraitCards.CandidateIds[1];
                Assert.That(draft, Does.Not.Contain(replacement));
                yield return WaitForReveal(canvas);
                menu.ShowResearch(); menu.ShowTalents(); yield return null;
                Assert.That(slots.Select(s => s.CardId), Is.EqualTo(new[] { draft[0], replacement, draft[2] }));
                Assert.That(rerolls.Select(b => b.Button.interactable), Is.EqualTo(new[] { true, false, true }));
                Assert.That((Color32)middle.transform.Find("Face").GetComponent<Image>().color, Is.EqualTo(new Color32(72, 84, 97, 255)));
                Assert.That((Color32)middle.transform.Find("Icon").GetComponent<Image>().color, Is.EqualTo(new Color32(151, 163, 177, 255)));
                eventSystem.RaycastAll(buttonPointer, buttonHits);
                Assert.That(buttonHits[0].gameObject, Is.EqualTo(middle.gameObject));
                ExecuteEvents.Execute(middle.gameObject, buttonPointer, ExecuteEvents.pointerClickHandler);
                ExecuteEvents.Execute(middle.gameObject, buttonPointer, ExecuteEvents.submitHandler);
                Assert.That(canvas.IsAnimating, Is.False);
                Assert.That(middle.GetComponent<MenuButtonHoverScale>().enabled, Is.False);
                Assert.That(progression.TraitCards.CandidateIds[1], Is.EqualTo(replacement));
                Assert.That(slots.All(slot => slot.IsSelectable), Is.True);
                float deadline = Time.realtimeSinceStartup + 5;
                while (slots.Any(slot => string.IsNullOrEmpty(slot.DisplayedTitle)) && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(slots.All(slot => !string.IsNullOrEmpty(slot.DisplayedTitle) && !slot.DisplayedDescription.Contains("{")), Is.True);

                var hovered = slots[0];
                Vector3 originalScale = hovered.transform.localScale;
                hovered.OnPointerEnter(new PointerEventData(eventSystem));
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(hovered.transform.localScale.x, Is.GreaterThan(originalScale.x));
                Assert.That(hovered.GetComponentInChildren<RawImage>(true).enabled, Is.False,
                    "Hover only scales the card; it must not replay the flash.");
                hovered.OnPointerExit(new PointerEventData(eventSystem));
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(Vector3.Distance(hovered.transform.localScale, originalScale), Is.LessThan(.001f));

                var pointer = new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left };
                for (int i = 0; i < 6; i++)
                {
                    if (i > 0)
                    {
                        Assert.That(costView.activeSelf, Is.True);
                        Assert.That(costValue.text, Is.EqualTo((i + 1).ToString()));
                        revealButton.onClick.Invoke();
                        yield return WaitForReveal(canvas);
                    }
                    if (i > 0) Assert.That(rerolls.All(b => b.Button.IsInteractable()), Is.True);
                    var selected = i == 0 ? slots[1] : slots.First(slot => slot.IsSelectable);
                    string id = selected.CardId;
                    Canvas.ForceUpdateCanvases();
                    var rootCanvas = ui.GetComponent<Canvas>();
                    pointer.position = RectTransformUtility.WorldToScreenPoint(
                        rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera,
                        selected.transform.position);
                    var hits = new List<RaycastResult>();
                    eventSystem.RaycastAll(pointer, hits);
                    Assert.That(hits, Is.Not.Empty);
                    Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
                        Is.EqualTo(selected.gameObject), "The authored card must receive a real pointer hit.");
                    ExecuteEvents.Execute(selected.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    ExecuteEvents.Execute(selected.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    Assert.That(progression.TraitCards.Level, Is.EqualTo(i + 1));
                    Assert.That(levelText.text, Is.EqualTo("특성 레벨 : " + (i + 1)));
                    Assert.That(progression.TraitCards.OwnedIds, Does.Contain(id));
                    Assert.That(canvas.transform.Find("IconLayout/Owned_" + id), Is.Not.Null);
                    Assert.That(canvas.transform.Find("TraitIconFlight").gameObject.activeSelf, Is.True);
                    Assert.That(selected.GetComponentInChildren<RawImage>(true).enabled, Is.True,
                        "Selection flashes before the icon travels to the collection.");
                    if (i == 0)
                    {
                        menu.ShowResearch(); menu.ShowTalents(); yield return null;
                        Assert.That(canvas.transform.Find("TraitIconFlight").gameObject.activeSelf, Is.False);
                    }
                    else yield return new WaitForSecondsRealtime(.7f);
                    Assert.That(slots.Count(slot => slot.CardId != null), Is.EqualTo(Math.Min(3, 10 - i)));
                }
                // The level cap pays for six cards, so the other five stay locked.
                Assert.That(progression.TraitCards.Complete, Is.False);
                Assert.That(progression.TraitCards.Points, Is.Zero);
                Assert.That(revealButton.interactable, Is.False);
                Assert.That(costView.activeSelf, Is.True);
                Assert.That(costValue.text, Is.EqualTo("7"));
                Assert.That((Color32)costValue.color, Is.EqualTo(new Color32(255, 120, 100, 255)));
                canvas.RevealCards(); Assert.That(canvas.IsAnimating, Is.False);
                Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
                Assert.That(saved.newTraitCards.ownedIds.Count, Is.EqualTo(6));
                Assert.That(saved.newTraitCards.candidateIds.Count, Is.EqualTo(3));
                Assert.That(saved.newTraitCards.points, Is.Zero);
                Assert.That(saved.settledBossRunIds, Does.Contain(result.RunId.Value), "Run receipt must survive a restart.");
                Assert.That(saved.ownedTraitCardIds, Is.Empty, "New cards must not overwrite legacy card IDs.");
                // Recreate the new service from saved DTO, as on the next launch.
                var reloaded = new TraitCardProgress(
                    saved.newTraitCards.ownedIds.Concat(saved.newTraitCards.candidateIds),
                    saved.newTraitCards, _ => 0, _ => true);
                Assert.That(reloaded.Level, Is.EqualTo(6));
                Assert.That(reloaded.CandidateIds, Is.EqualTo(saved.newTraitCards.candidateIds));
            }
            finally
            {
                Time.timeScale = oldTimeScale;
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator FlipSwapsFacesEdgeOnAndCardsStartInOrder()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
            Scene scene = default;
            float oldTimeScale = Time.timeScale;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, new string[0], null, null,
                    newTraitCards: new TraitCardProgressData { points = 1 }), Is.True);
                VisitedTabProfile.Seed(ProgressionTab.Traits);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                ui.GetComponent<ProgressionTopMenu>().ShowTalents(); yield return null;
                var canvas = ui.GetComponentInChildren<TraitCardCanvas>(true);
                var slots = canvas.GetComponentsInChildren<TraitCardSlot>(true);

                // One card, driven by hand so the timeline is checked without frame timing.
                var card = slots[0].GetComponent<TraitCardFlipView>();
                var visual = card.transform.Find("Visual");
                var front = card.transform.Find("Visual/RevealedView").gameObject;
                var back = card.transform.Find("Visual/LockedView").gameObject;
                var glow = card.transform.Find("RevealGlow").GetComponent<CanvasGroup>();
                card.PrepareReveal();
                card.Present(true);
                Assert.That(front.activeSelf, Is.False, "New data must not uncover the front mid-flip.");
                Sequence sequence = card.CreateRevealSequence();
                Assert.That(sequence.Duration(false), Is.EqualTo(.66f).Within(.001f));
                sequence.GotoWithCallbacks(.29f);
                Assert.That(back.activeSelf, Is.True);
                Assert.That(front.activeSelf, Is.False);
                Assert.That(Quaternion.Angle(visual.localRotation, Quaternion.identity), Is.GreaterThan(70));
                sequence.GotoWithCallbacks(.31f);
                Assert.That(back.activeSelf, Is.False);
                Assert.That(front.activeSelf, Is.True);
                Assert.That(Quaternion.Angle(visual.localRotation, Quaternion.identity), Is.GreaterThan(60));
                sequence.GotoWithCallbacks(.345f);
                Assert.That(glow.alpha, Is.EqualTo(.18f).Within(.002f));
                sequence.GotoWithCallbacks(.66f);
                Assert.That(glow.alpha, Is.Zero.Within(.001f));
                sequence.Kill();
                card.CompleteReveal();
                card.CompleteReveal();
                AssertFlipRestored(slots[0]);
                Assert.That(front.activeSelf, Is.True);

                // Even unusually short Inspector settings must finish the anticipation before the face swap.
                var shortCard = UnityEngine.Object.Instantiate(card.gameObject).GetComponent<TraitCardFlipView>();
                Sequence shortSequence = null;
                try
                {
                    var settings = new UnityEditor.SerializedObject(shortCard);
                    settings.FindProperty("diamondAnticipationSeconds").floatValue = .01f;
                    settings.FindProperty("diamondTurnOutSeconds").floatValue = .01f;
                    settings.FindProperty("diamondEdgeHoldSeconds").floatValue = 0f;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    shortCard.PrepareReveal(CursorHunter.Data.TraitCardRank.Diamond);
                    shortCard.Present(true);
                    shortSequence = shortCard.CreateRevealSequence();
                    var shortGlow = shortCard.transform.Find("RevealGlow").GetComponent<CanvasGroup>();
                    shortSequence.GotoWithCallbacks(.019f);
                    Assert.That(shortCard.IsShowingBack, Is.True);
                    Assert.That(shortGlow.alpha, Is.GreaterThan(.1f));
                    shortSequence.GotoWithCallbacks(.021f);
                    Assert.That(shortCard.IsShowingBack, Is.False);
                    Assert.That(shortGlow.alpha, Is.GreaterThan(.25f));
                    shortCard.CompleteReveal();
                }
                finally { shortSequence?.Kill(); UnityEngine.Object.Destroy(shortCard.gameObject); }

                // The whole row: left to right, unaffected by a paused game.
                canvas.Refresh();
                Time.timeScale = 0;
                canvas.RevealCards();
                var firstSeen = new float[slots.Length];
                float started = Time.realtimeSinceStartup;
                while (canvas.IsAnimating && Time.realtimeSinceStartup - started < 5)
                {
                    for (int i = 0; i < slots.Length; i++)
                        if (firstSeen[i] == 0 && !slots[i].IsLocked) firstSeen[i] = Time.realtimeSinceStartup;
                    yield return null;
                }
                Assert.That(canvas.IsAnimating, Is.False);
                Assert.That(firstSeen[0], Is.GreaterThan(0));
                Assert.That(firstSeen[2] == 0 || firstSeen[0] < firstSeen[2], Is.True);
                foreach (var slot in slots) AssertFlipRestored(slot);
                Assert.That(slots.All(slot => !slot.IsLocked && slot.IsSelectable), Is.True);
            }
            finally
            {
                Time.timeScale = oldTimeScale;
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator DiamondRevealHoldsFollowingCardsAndRareFlashesCleanUp()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
            Scene scene = default;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, new string[0], null, null,
                    newTraitCards: new TraitCardProgressData { points = 1, candidateIds = new List<string> {
                        "trait_card.farsight", "trait_card.expanding_focus", "trait_card.hunting_wisdom" } }), Is.True);
                VisitedTabProfile.Seed(ProgressionTab.Traits);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                var menu = ui.GetComponent<ProgressionTopMenu>();
                menu.ShowTalents(); yield return null;
                var canvas = ui.GetComponentInChildren<TraitCardCanvas>(true);
                var slots = canvas.GetComponentsInChildren<TraitCardSlot>(true);
                Assert.That(slots.Select(slot => slot.CardId), Is.EqualTo(new[] {
                    "trait_card.farsight", "trait_card.expanding_focus", "trait_card.hunting_wisdom" }));
                canvas.RevealCards();
                var flipGroup = canvas.GetComponentInChildren<TraitCardFlipGroup>(true);
                var timeline = (Sequence)typeof(TraitCardFlipGroup).GetField("revealSequence",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(flipGroup);
                timeline.Pause();
                var diamondGlow = slots[0].transform.Find("RevealGlow").GetComponent<CanvasGroup>();
                var diamondFlash = slots[0].GetComponentInChildren<RawImage>(true);
                var goldFlash = slots[1].GetComponentInChildren<RawImage>(true);
                var goldLock = slots[1].transform.Find("Visual/LockedView/LockedImage");
                var bursts = slots.Select(slot => slot.GetComponentInChildren<TraitDiamondRevealBurst>(true)).ToArray();
                Assert.That(bursts.All(burst => burst != null && !burst.enabled && !burst.raycastTarget), Is.True);

                timeline.GotoWithCallbacks(.6f);
                Assert.That(slots[0].IsLocked, Is.True);
                Assert.That(diamondGlow.alpha, Is.GreaterThan(.05f), "Diamond builds light before its face appears.");
                Assert.That(slots[1].IsLocked && slots[2].IsLocked, Is.True);
                Assert.That(Quaternion.Angle(goldLock.localRotation, Quaternion.identity), Is.LessThan(.01f));
                Assert.That(diamondFlash.enabled, Is.False);
                Assert.That(bursts[0].enabled, Is.False, "The outward burst waits for the face swap.");

                timeline.GotoWithCallbacks(1.15f);
                Assert.That(slots[0].IsLocked, Is.False);
                Assert.That(diamondFlash.enabled, Is.True);
                Assert.That(bursts[0].enabled, Is.True);
                Assert.That(bursts[0].Progress, Is.GreaterThan(0f));
                Assert.That(bursts[0].GetComponent<Canvas>().sortingOrder,
                    Is.GreaterThan(ui.GetComponent<Canvas>().sortingOrder), "Rays draw over neighbouring cards.");
                var initialBounds = BurstBounds(bursts[0]);
                timeline.GotoWithCallbacks(1.5f);
                var expandedBounds = BurstBounds(bursts[0]);
                Assert.That(expandedBounds.size.x, Is.GreaterThan(initialBounds.size.x * 1.5f),
                    "The light must expand away from the card center.");
                Assert.That(expandedBounds.size.y, Is.GreaterThan(initialBounds.size.y * 1.5f));
                Assert.That(UnityEditor.AssetDatabase.GetAssetPath(diamondFlash.texture), Does.EndWith("CardFlashBlue.png"));
                Assert.That(slots[1].IsLocked && slots[2].IsLocked, Is.True);
                Assert.That(Quaternion.Angle(goldLock.localRotation, Quaternion.identity), Is.LessThan(.01f));

                timeline.GotoWithCallbacks(2.22f);
                Assert.That(diamondFlash.enabled, Is.False, "The diamond flash finishes before the next card begins.");
                Assert.That(bursts.All(burst => !burst.enabled), Is.True);
                Assert.That(Quaternion.Angle(goldLock.localRotation, Quaternion.identity), Is.GreaterThan(.1f));
                timeline.GotoWithCallbacks(2.6f);
                Assert.That(slots[1].IsLocked, Is.False);
                Assert.That(goldFlash.enabled, Is.True);
                Assert.That(bursts.All(burst => !burst.enabled), Is.True, "Gold must not play the diamond-only burst.");
                Assert.That(UnityEditor.AssetDatabase.GetAssetPath(goldFlash.texture), Does.EndWith("CardFlashGold.png"));

                menu.ShowResearch(); menu.ShowTalents(); yield return null;
                Assert.That(canvas.IsAnimating, Is.False);
                foreach (var slot in slots)
                {
                    AssertFlipRestored(slot);
                    Assert.That(slot.GetComponentInChildren<RawImage>(true).enabled, Is.False);
                    Assert.That(slot.IsSelectable, Is.True);
                }

                // A diamond in the middle must also hold the card to its right.
                var progression = ui.GetComponentInChildren<TraitScreenController>(true);
                var nextDraft = progression.TraitCards.Capture();
                nextDraft.points = 1;
                nextDraft.revealed = false;
                nextDraft.candidateIds = new List<string> {
                    "trait_card.hunting_wisdom", "trait_card.farsight", "trait_card.treasure_chest" };
                progression.TraitCards.Restore(nextDraft);
                canvas.Refresh();
                canvas.RevealCards();
                timeline = (Sequence)typeof(TraitCardFlipGroup).GetField("revealSequence",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(flipGroup);
                timeline.Pause();
                var lastLock = slots[2].transform.Find("Visual/LockedView/LockedImage");
                timeline.GotoWithCallbacks(.8f);
                Assert.That(slots[0].IsLocked, Is.False);
                Assert.That(slots[1].IsLocked && slots[2].IsLocked, Is.True);
                timeline.GotoWithCallbacks(2.22f);
                Assert.That(slots[1].IsLocked, Is.False);
                Assert.That(slots[2].IsLocked, Is.True);
                Assert.That(Quaternion.Angle(lastLock.localRotation, Quaternion.identity), Is.LessThan(.01f));
                timeline.GotoWithCallbacks(2.34f);
                Assert.That(Quaternion.Angle(lastLock.localRotation, Quaternion.identity), Is.GreaterThan(.1f));
                menu.ShowResearch(); menu.ShowTalents(); yield return null;
                foreach (var slot in slots) AssertFlipRestored(slot);

                nextDraft = progression.TraitCards.Capture();
                nextDraft.points = 1;
                nextDraft.revealed = false;
                nextDraft.candidateIds = new List<string> {
                    "trait_card.farsight", "trait_card.expanding_focus", "trait_card.hunting_wisdom" };
                progression.TraitCards.Restore(nextDraft);
                canvas.Refresh(); canvas.RevealCards();
                timeline = (Sequence)typeof(TraitCardFlipGroup).GetField("revealSequence",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(flipGroup);
                timeline.Pause(); timeline.GotoWithCallbacks(1.3f);
                Assert.That(bursts[0].enabled, Is.True);
                menu.ShowResearch();
                Assert.That(bursts[0].enabled, Is.False, "Leaving mid-burst must clear the effect.");
                menu.ShowTalents(); yield return null;
                foreach (var slot in slots) AssertFlipRestored(slot);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#endif
            yield return null;
        }

        private static Bounds BurstBounds(TraitDiamondRevealBurst burst)
        {
            Canvas.ForceUpdateCanvases();
            using var vertices = new VertexHelper();
            typeof(TraitDiamondRevealBurst).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null)
                .Invoke(burst, new object[] { vertices });
            var mesh = new Mesh();
            try { vertices.FillMesh(mesh); return mesh.bounds; }
            finally { UnityEngine.Object.Destroy(mesh); }
        }

        private static IEnumerator WaitForReveal(TraitCardCanvas canvas)
        {
            float deadline = Time.realtimeSinceStartup + 5;
            while (canvas.IsAnimating && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(canvas.IsAnimating, Is.False, "The reveal must finish.");
        }

        private static void AssertFlipRestored(TraitCardSlot slot)
        {
            var visual = slot.transform.Find("Visual");
            Assert.That(Quaternion.Angle(visual.localRotation, Quaternion.identity), Is.LessThan(.01f));
            Assert.That(Vector3.Distance(visual.localScale, Vector3.one), Is.LessThan(.001f));
            Assert.That(slot.transform.Find("RevealGlow").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator LastCardsHaveDisabledButtonsAndEmptySlotsHaveNone()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6", Key + ".before-v12" };
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
            Scene scene = default;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(CursorHunter.Data.TraitCardDefinitionResources.TryLoad(out var cards, out string error), Is.True, error);
                var ids = cards.Select(card => card.stableId).ToList();
                var draft = new TraitCardProgressData { points = 100, revealed = true,
                    candidateIds = ids.Take(3).ToList(), ownedIds = ids.Skip(3).ToList() };
                Assert.That(TraitProgressionStore.Save(0, null, null, null, null, newTraitCards: draft), Is.True);
                VisitedTabProfile.Seed(ProgressionTab.Traits);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                ui.GetComponent<ProgressionTopMenu>().ShowTalents();
                yield return null;
                var canvas = ui.GetComponentInChildren<TraitCardCanvas>();
                var progression = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<TraitScreenController>(true)).Single();
                for (int remaining = 3; remaining > 0; remaining--)
                {
                    var buttons = canvas.GetComponentsInChildren<TraitCardRerollButton>();
                    Assert.That(buttons.Length, Is.EqualTo(remaining));
                    Assert.That(buttons.All(b => !b.Button.IsInteractable()), Is.True);
                    foreach (var button in buttons) button.Button.onClick.Invoke();
                    Assert.That(canvas.IsAnimating, Is.False);
                    Assert.That(progression.TraitCards.Capture().rerolledSlots, Is.Zero);
                    var slots = canvas.GetComponentsInChildren<TraitCardSlot>().Where(s => s.IsSelectable).ToArray();
                    Assert.That(slots.Length, Is.EqualTo(remaining));
                    Assert.That(progression.SelectTraitCard(slots[0].CardId), Is.True);
                    Assert.That(canvas.GetComponentsInChildren<TraitCardRerollButton>(), Is.Empty);
                    if (remaining > 1) Assert.That(progression.RevealTraitCards(), Is.True);
                }
                Assert.That(progression.TraitCards.Complete, Is.True);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator CostAndColorsFollowAffordabilityAfterBuyingACard()
        {
#if UNITY_EDITOR
            string[] keys = { Key, Key + ".before-v6" };
            var previous = keys.Select(key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null).ToArray();
            Scene scene = default;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                Assert.That(TraitProgressionStore.Save(25, new long[] { 25 }, new string[0], null, null,
                    newTraitCards: new TraitCardProgressData { points = 1 }), Is.True);
                VisitedTabProfile.Seed(ProgressionTab.Traits);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                ui.GetComponent<ProgressionTopMenu>().ShowTalents(); yield return null;
                var canvas = ui.GetComponentInChildren<TraitCardCanvas>(true);
                var progression = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TraitScreenController>(true)).Single();
                var button = canvas.transform.Find("TraitCard_OpenButton").GetComponent<Button>();
                var costView = button.transform.Find("RevealCostView");
                var heading = costView.Find("RevealCostHeading").GetComponent<TMP_Text>();
                var value = costView.Find("RevealCostRow/RevealCostValue").GetComponent<TMP_Text>();
                Assert.That(value.text, Is.EqualTo("1"));
                Assert.That(button.interactable, Is.True);
                Assert.That((Color32)heading.color, Is.EqualTo(new Color32(184, 245, 138, 255)));
                Assert.That((Color32)value.color, Is.EqualTo(new Color32(184, 245, 138, 255)));

                button.onClick.Invoke();
                yield return WaitForReveal(canvas);
                Assert.That(costView.gameObject.activeSelf, Is.False);
                Assert.That(button.gameObject.activeSelf, Is.False);
                Assert.That(canvas.GetComponentsInChildren<TraitCardRerollButton>().Length, Is.EqualTo(3));
                Assert.That(button.interactable, Is.False);
                var selected = canvas.GetComponentsInChildren<TraitCardSlot>(true).First(slot => slot.IsSelectable);
                var eventSystem = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<EventSystem>(true)).Single();
                selected.OnPointerClick(new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left });
                yield return new WaitForSecondsRealtime(.7f);
                Assert.That(costView.gameObject.activeSelf, Is.True);
                Assert.That(value.text, Is.EqualTo("2"));
                Assert.That(button.interactable, Is.False);
                Assert.That((Color32)heading.color, Is.EqualTo(new Color32(255, 120, 100, 255)));
                Assert.That((Color32)value.color, Is.EqualTo(new Color32(255, 120, 100, 255)));

                Assert.That(progression.GrantRunRewards(null, null, ProgressionLevelCurve.TotalExperienceForLevel(3)), Is.True);
                Assert.That(progression.TraitCards.Points, Is.EqualTo(2));
                Assert.That(button.interactable, Is.True, "Exactly enough points enables reveal.");
                Assert.That((Color32)heading.color, Is.EqualTo(new Color32(184, 245, 138, 255)));
                Assert.That((Color32)value.color, Is.EqualTo(new Color32(184, 245, 138, 255)));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }
    }
}
