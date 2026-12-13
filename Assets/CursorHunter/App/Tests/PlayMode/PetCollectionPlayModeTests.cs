using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class PetCollectionPlayModeTests : ResearchStartFixture
    {
        private const string Main = "Assets/CursorHunter/App/Scenes/Main.unity";
        private const string Key = "cursor_hunter.progression.v1";
        private readonly Dictionary<string, string> backups = new Dictionary<string, string>();
        private Scene scene;

        [SetUp]
        public void Isolate()
        {
            foreach (string key in new[] { Key, Key + ".before-v6" })
            {
                backups[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
                PlayerPrefs.DeleteKey(key);
            }
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            yield return Close();
            foreach (var entry in backups)
                if (entry.Value == null) PlayerPrefs.DeleteKey(entry.Key); else PlayerPrefs.SetString(entry.Key, entry.Value);
            PlayerPrefs.Save();
        }

        private IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(Main, LoadSceneMode.Additive);
            scene = SceneManager.GetSceneByPath(Main);
            yield return null;
#if UNITY_EDITOR
            typeof(HuntManager).GetField("_ignoreFocusPauseForAutomatedPlayModeTest", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(Find<HuntManager>(), true);
#endif
        }

        private IEnumerator Close()
        {
            if (!scene.IsValid() || !scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Pet test teardown");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private T Find<T>() where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        [UnityTest]
        public IEnumerator PreviewFloatsAboveAStationaryShadow()
        {
            yield return Load();
            Find<ProgressionTopMenu>().ShowPets();
            yield return null;
            var gallery = Find<PetCollectionScreen>().transform.Find("Pet gallery");
            var nameRow = (RectTransform)gallery.Find("Name");
            var preview = (RectTransform)gallery.Find("Preview");
            Assert.That(nameRow.anchorMin.y, Is.GreaterThan(preview.anchorMax.y));
            Assert.That(preview.childCount, Is.EqualTo(1));
            var pet = (RectTransform)preview.GetChild(0);
            var rig = pet.GetComponent<Spine.Unity.SkeletonGraphic>();
            Assert.That(rig.material.shader.name, Is.EqualTo("CursorHunter/UI/Pet Preview"));
            Assert.That(rig.material.shader.isSupported, Is.True);
            // A setup-pose reset used to bring back a second shadow attached to the floating pet.
            rig.Skeleton.SetupPose();
            var shadow = gallery.Find("Ground shadow").GetComponent<Image>();
            Assert.That(shadow.sprite, Is.Not.Null);
            var ground = shadow.rectTransform.anchoredPosition;
            float low = float.MaxValue, high = float.MinValue;
            float lowWidth = 0f, highWidth = 0f;
            float end = Time.unscaledTime + 2.5f;
            while (Time.unscaledTime < end)
            {
                yield return null;
                float y = pet.anchoredPosition.y;
                var mesh = rig.GetCurrentMesh();
                if (mesh != null && mesh.vertexCount > 0)
                {
                    Vector3 top = pet.TransformPoint(Vector3.up * mesh.bounds.max.y);
                    Assert.That(nameRow.InverseTransformPoint(top).y, Is.LessThan(nameRow.rect.yMin));
                }
                Assert.That(rig.Skeleton.FindSlot("Shadow").AppliedPose.Attachment, Is.Null);
                Assert.That(shadow.rectTransform.anchoredPosition, Is.EqualTo(ground));
                if (y < low)
                {
                    low = y;
                    lowWidth = shadow.transform.localScale.x;
                }
                if (y > high)
                {
                    high = y;
                    highWidth = shadow.transform.localScale.x;
                }
            }
            Assert.That(high - low, Is.GreaterThan(preview.rect.height * .08f));
            Assert.That(highWidth, Is.LessThan(lowWidth));
        }

        [UnityTest]
        public IEnumerator ShopPaysAllGemTypesAndTakesBrowsedOwnedPetToCombat()
        {
            yield return Load();
            var state = Find<TraitScreenController>();
            var menu = Find<ProgressionTopMenu>();
            var screen = Find<PetCollectionScreen>();
            var pets = PetDefinition.Catalog;
            Assert.That(pets.Count, Is.EqualTo(7));
            Assert.That(pets.Select(p => p.price.Length), Is.EqualTo(new[] {1, 2, 3, 4, 5, 6, 0}));
            Assert.That(state.EquippedPet, Is.Null);
            Assert.That(state.TryPurchasePet(pets[6]), Is.False);
            Assert.That(state.TryResearchDragonEgg(), Is.False);
            var petTab = menu.transform.Find("TopMenu/Menus/Button_MainMenu/Button_Pets").GetComponent<Button>();
            Assert.That(petTab.isActiveAndEnabled, Is.True);
            ClickAt(petTab, (RectTransform)petTab.transform);
            yield return null;
            Assert.That(screen.isActiveAndEnabled, Is.True);
            var gallery = screen.transform.Find("Pet gallery");
            Assert.That(gallery.GetComponent<Graphic>(), Is.Null);
            var preview = gallery.Find("Preview");

            Assert.That(state.TryChangeCurrenciesForTesting(0, true), Is.True);
            var next = gallery.Find("Next pet").GetComponent<Button>();
            var previous = gallery.Find("Previous pet").GetComponent<Button>();
            var details = screen.transform.Find("Pet details");
            var action = details.Find("Pet action").GetComponent<Button>();
            var padlock = details.Find("Icon_Lock").GetComponent<Image>();
            var name = gallery.Find("Name").GetComponent<TMP_Text>();
            Assert.That(name.text, Is.EqualTo(pets[0].DisplayName));
            var relicSlot = Object.FindFirstObjectByType<ArtifactRelicSlot>(FindObjectsInactive.Include);
            Assert.That(padlock.sprite, Is.Not.Null);
            Assert.That(padlock.sprite, Is.SameAs(relicSlot.transform.Find("Icon_Lock").GetComponent<Image>().sprite));
            Assert.That(padlock.isActiveAndEnabled, Is.False, "Insufficient gems do not hide the next offer.");
            foreach (var button in new[] { previous, next })
                Assert.That(button.GetComponent<Image>().color.a, Is.Zero, button.name);
            Assert.That(action.image.sprite, Is.Not.Null);
            Assert.That(action.image.color.a, Is.EqualTo(1f));
            Assert.That(action.image.rectTransform.anchorMax.y, Is.LessThan(.5f));
            Assert.That(action.interactable, Is.False);
            var firstPrice = action.GetComponentsInChildren<TextMeshProUGUI>().Single();
            Assert.That(firstPrice.name, Is.EqualTo("Amount"));
            Assert.That(firstPrice.color, Is.EqualTo(new Color(1f, .71f, .64f)), "Missing gems stay coral.");
            ClickAt(action, firstPrice.rectTransform);
            Assert.That(state.OwnsPet(pets[0].stableId), Is.False);
            Assert.That(menu.transform.Find("PetDiscoveryCelebration"), Is.Null);
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black));
            Assert.That(state.TryChangeCurrenciesForTesting(10000, false), Is.True);
            ClickAt(next, (RectTransform)next.transform);
            Assert.That(state.EquippedPet, Is.Null);
            Assert.That(action.interactable, Is.False);
            Assert.That(padlock.isActiveAndEnabled, Is.True);
            Assert.That(name.text, Is.EqualTo("XXX"));
            Assert.That(details.GetComponentsInChildren<TMP_Text>(), Is.Empty);
            Assert.That(details.GetComponentsInChildren<Button>(), Is.Empty);
            Assert.That(previous.interactable, Is.True);
            ClickAt(previous, (RectTransform)previous.transform);
            var gems = GemstoneIconCatalog.LoadDefault();
            for (int i = 0; i < 6; i++)
            {
                if (i > 0)
                {
                    next.onClick.Invoke();
                    Assert.That(state.EquippedPet, Is.SameAs(pets[i - 1]));
                }
                // Allow the reactivated purchase row to register for pointer hits.
                yield return null;
                Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black), pets[i].name);
                long[] before = Enumerable.Range(0, 6).Select(index => state.GetResearchGemstoneBalance(index)).ToArray();
                Assert.That(padlock.isActiveAndEnabled, Is.False);
                Assert.That(name.text, Is.EqualTo(pets[i].DisplayName));
                Assert.That(action.isActiveAndEnabled, Is.True);
                Assert.That(action.interactable, Is.True, pets[i].name);
                var prices = action.GetComponentsInChildren<TextMeshProUGUI>();
                Assert.That(prices.All(label => label.name == "Amount"), Is.True);
                Assert.That(prices.Length, Is.EqualTo(pets[i].price.Length));
                Canvas.ForceUpdateCanvases();
                foreach (var price in prices)
                {
                    price.ForceMeshUpdate();
                    Assert.That(price.isTextOverflowing || price.isTextTruncated, Is.False, price.text);
                    Assert.That(price.color, Is.EqualTo(new Color(.08f, .16f, .25f, .96f)), price.text);
                    if (LocalizedTypography.UsesKoreanTheme)
                        Assert.That(price.fontSharedMaterial, Is.SameAs(LocalizedTypography.Settings.koreanUiFont.material));
                }
                for (int gem = 0; gem < prices.Length; gem++)
                {
                    Assert.That(prices[gem].text, Is.EqualTo(pets[i].price[gem].ToString("N0", CultureInfo.InvariantCulture)));
                    Assert.That(prices[gem].transform.parent.Find("Gem").GetComponent<Image>().sprite,
                        Is.SameAs(gems.GetIcon(PetDefinition.Currencies[gem])));
                }
                ClickAt(action, prices[prices.Length - 1].rectTransform);
                var popup = menu.transform.Find("PetDiscoveryCelebration");
                Assert.That(popup, Is.Not.Null, pets[i].name);
                Assert.That(gallery.gameObject.activeSelf, Is.False);
                var panel = popup.Find("PetDiscoveryPanel");
                Assert.That(panel.Find("Name").GetComponent<TMP_Text>().text, Is.EqualTo(pets[i].DisplayName));
                Assert.That(panel.Find("PetHalo").GetComponent<Image>().sprite, Is.Not.Null);
                var award = panel.Find("PetAward").GetComponentInChildren<Spine.Unity.SkeletonGraphic>();
                Assert.That(award.SkeletonDataAsset, Is.SameAs(pets[i].skeleton));
                Assert.That(award.color, Is.EqualTo(Color.white));
                var confirm = panel.Find("PetDiscoveryConfirm").GetComponent<Button>();
                Assert.That(confirm.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(LocalizationCatalog.Get("ui.result.confirm", "확인")));
                // Let Unity register the new graphics before clicking during the intro.
                yield return new WaitForSecondsRealtime(i == 0 ? .6f : .08f);
                var awardName = (RectTransform)panel.Find("Name");
                Vector3 top = award.rectTransform.TransformPoint(Vector3.up * award.GetCurrentMesh().bounds.max.y);
                Assert.That(awardName.InverseTransformPoint(top).y, Is.LessThan(awardName.rect.yMin), pets[i].name);
                if (i == 0)
                {
                    Assert.That(popup.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
                    Assert.That(panel.Find("PetDiscoveryRays").localEulerAngles.z, Is.GreaterThan(0f));
                    Assert.That(award.Skeleton.FindSlot("Shadow").AppliedPose.Attachment, Is.Null);
                    Assert.That(HitAt((RectTransform)petTab.transform), Is.SameAs(popup.gameObject));
                    Assert.That(HitAt((RectTransform)action.transform), Is.SameAs(popup.gameObject));
                }
                Assert.That(state.EquippedPet, Is.SameAs(pets[i]));
                ClickAt(confirm, (RectTransform)confirm.transform);
                Assert.That(popup.gameObject.activeSelf, Is.False);
                Assert.That(screen.isActiveAndEnabled && gallery.gameObject.activeInHierarchy, Is.True);
                yield return null;
                Assert.That(menu.transform.Find("PetDiscoveryCelebration"), Is.Null);
                Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white), pets[i].name);
                AssertStatsOnly(details);
                Assert.That(state.EquippedPet, Is.SameAs(pets[i]));
                Assert.That(state.TryPurchasePet(pets[i]), Is.False);
                for (int gem = 0; gem < 6; gem++)
                    Assert.That(state.GetResearchGemstoneBalance(gem), Is.EqualTo(before[gem] - (gem <= i ? pets[i].price[gem] : 0)));
            }
            next.onClick.Invoke();
            Assert.That(state.EquippedPet, Is.SameAs(pets[5]));
            Assert.That(name.text, Is.EqualTo(pets[6].DisplayName));
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black), "Unhatched dragon");
            Assert.That(action.GetComponentsInChildren<TextMeshProUGUI>().Any(label => label.name == "Amount"), Is.False);
            for (int i = 0; i < 6; i++) previous.onClick.Invoke();
            Assert.That(menu.transform.Find("PetDiscoveryCelebration"), Is.Null);
            Assert.That(state.EquippedPet, Is.SameAs(pets[0]));
            Assert.That(name.text, Is.EqualTo(pets[0].DisplayName));
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white));
            AssertStatsOnly(details);
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.EquippedPet.stableId, Is.EqualTo("pet.bunny"));
            var combat = Find<CombatRunController>();
            long petDamage = 0;
            combat.DamageApplied += hit => { if (hit.Source == CombatDamageSource.Skill) petDamage += hit.EffectiveDamage; };
            Find<HuntManager>().BeginPrototypeRun();
            yield return null;
            Assert.That(combat.IsRunActive, Is.True);
            var companion = Object.FindFirstObjectByType<PetSkillController>();
            Assert.That(companion.name, Is.EqualTo("pet.bunny"));
            float deadline = Time.realtimeSinceStartup + 22f;
            while (petDamage == 0 && combat.IsRunActive && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(petDamage, Is.GreaterThan(0), "The equipped melee companion hit a field target.");
        }

        private static void AssertStatsOnly(Transform details)
        {
            Assert.That(details.GetComponentsInChildren<TMP_Text>().Select(t => t.name),
                Is.EquivalentTo(new[] { "Stats heading", "Attack label", "Attack", "Speed label", "Attack speed" }));
            Assert.That(details.GetComponentsInChildren<Button>(), Is.Empty);
            Assert.That(details.Find("Icon_Lock").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator MasteryRequiresLastRankAndOneBreakHatchesTheDragon()
        {
            yield return Load();
            var map = Find<ResearchTestMap>();
            Assert.That(map.TryGetLayoutFingerprint(out var layout), Is.True);
            var ranks = map.nodes.ToDictionary(n => n.placementId, n => n.definition.MaxRank);
            string final = map.nodes.First(n => n.definition.MaxRank > 1).placementId;
            ranks[final]--;
            yield return Close();
            var funds = Enumerable.Repeat(100000000L, 6).ToArray();
            Assert.That(TraitProgressionStore.Save(funds[0], funds, null, null, null,
                researchRanks: ranks, researchLayoutFingerprint: layout), Is.True);
            yield return Load();
            map = Find<ResearchTestMap>();
            var state = Find<TraitScreenController>();
            Assert.That(state.AllResearchMastered, Is.False);
            Assert.That(map.GetComponentInChildren<DragonEggResearchNode>(), Is.Null);
            map.Purchase(map.nodes.Single(n => n.placementId == final));
            Assert.That(state.AllResearchMastered, Is.True);
            var eggNode = map.GetComponentInChildren<DragonEggResearchNode>(true);
            Assert.That(eggNode, Is.Not.Null);
            var rightmostAttack = map.nodes.Where(n => n.definition.gameplay.kind == ResearchEffectKind.CursorStat &&
                n.definition.gameplay.target == ResearchStat.Attack).OrderByDescending(n => n.transform.localPosition.x).First();
            var attackRect = (RectTransform)rightmostAttack.transform;
            var nodeRect = (RectTransform)eggNode.transform;
            Assert.That(eggNode.GetComponent<Image>().sprite, Is.SameAs(rightmostAttack.frame.sprite));
            Assert.That(nodeRect.rect.size, Is.EqualTo(attackRect.rect.size * 3));
            Assert.That(nodeRect.anchoredPosition.y, Is.EqualTo(attackRect.anchoredPosition.y));
            Assert.That(nodeRect.anchoredPosition.x - attackRect.anchoredPosition.x,
                Is.GreaterThan((nodeRect.rect.width + attackRect.rect.width) * .5f));
            var icon = eggNode.transform.Find("Egg").GetComponent<Image>();
            var eggButton = eggNode.GetComponent<Button>();
            var line = nodeRect.Find("Attack link").GetComponent<Image>();
            Assert.That(line.isActiveAndEnabled, Is.True);
            Assert.That(line.raycastTarget, Is.False);
            var lineRect = line.rectTransform;
            Vector3 start = lineRect.TransformPoint(lineRect.rect.xMin, lineRect.rect.center.y, 0f);
            Vector3 end = lineRect.TransformPoint(lineRect.rect.xMax, lineRect.rect.center.y, 0f);
            Assert.That(Vector3.Distance(start, attackRect.TransformPoint(attackRect.rect.xMax, attackRect.rect.center.y, 0f)), Is.LessThan(.1f));
            Assert.That(Vector3.Distance(end, nodeRect.TransformPoint(nodeRect.rect.xMin, nodeRect.rect.center.y, 0f)), Is.LessThan(.1f));
            Assert.That(icon.sprite, Is.SameAs(PetDefinition.Find(PetDefinition.DragonId).eggIcon));
            foreach (var pet in PetDefinition.Catalog.Where(p => !p.IsDragon))
            {
                Assert.That(icon.color, Is.EqualTo(Color.black));
                Assert.That(nodeRect.Find("Name").gameObject.activeSelf, Is.False);
                Assert.That(eggButton.interactable, Is.False);
                Assert.That(state.TryResearchDragonEgg(), Is.False);
                Assert.That(state.TryHatchDragonEgg(), Is.False);
                Assert.That(state.HasFieldEgg, Is.False);
                Assert.That(state.TryPurchasePet(pet), Is.True, pet.name);
            }
            Assert.That(icon.color, Is.EqualTo(Color.white));
            Assert.That(nodeRect.Find("Name").gameObject.activeSelf, Is.True);
            Assert.That(eggButton.interactable, Is.True);
            var menu = Find<ProgressionTopMenu>();
            menu.ShowPets();
            var pets = Find<PetCollectionScreen>();
            var next = pets.transform.Find("Pet gallery/Next pet").GetComponent<Button>();
            for (int i = 1; i < PetDefinition.Catalog.Count; i++) next.onClick.Invoke();
            var showEgg = pets.transform.Find("Pet details/Pet action").GetComponent<Button>();
            Assert.That(showEgg.interactable, Is.True);
            showEgg.onClick.Invoke();
            yield return null;
            Assert.That(eggNode.isActiveAndEnabled, Is.True);
            var viewport = map.GetComponentInChildren<ResearchMapNavigation>().viewport;
            Vector2 eggCenter = viewport.InverseTransformPoint(nodeRect.TransformPoint(nodeRect.rect.center));
            Assert.That(Vector2.Distance(eggCenter, viewport.rect.center), Is.LessThan(1f));
            ClickAt(eggButton, nodeRect);
            Assert.That(state.HasFieldEgg, Is.True);
            Assert.That(state.TryResearchDragonEgg(), Is.False);
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.HasFieldEgg, Is.True);
            var hunt = Find<HuntManager>();
            var combat = Find<CombatRunController>();
            hunt.BeginBossRun();
            Assert.That(combat.IsRunActive, Is.True);
            Assert.That(FindEgg(), Is.Null);
            hunt.ResetPrototypeRun();
            hunt.BeginPrototypeRun();
            Assert.That(combat.IsRunActive, Is.True);
            var egg = FindEgg();
            Assert.That(egg, Is.Not.Null);
            combat.PlaceDragonEgg(combat.CurrentRunId, PetDefinition.Find(PetDefinition.DragonId).eggIcon);
            Assert.That(FindEgg(), Is.SameAs(egg));
            hunt.ResetPrototypeRun();
            Assert.That(state.HasFieldEgg, Is.True);
            hunt.BeginPrototypeRun();
            float deadline = Time.realtimeSinceStartup + 12f;
            while (combat.IsEntering && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(combat.IsRunning, Is.True, "The field entrance must finish before striking the egg.");
            if (state.HasFieldEgg)
            {
                egg = FindEgg();
                Assert.That(egg, Is.Not.Null);
                Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, egg, 1), Is.True);
            }
            yield return null;
            Assert.That(state.EquippedPet.stableId, Is.EqualTo(PetDefinition.DragonId));
            Assert.That(state.HasFieldEgg, Is.False);
            Assert.That(Object.FindFirstObjectByType<PetSkillController>().name, Is.EqualTo(PetDefinition.DragonId));
            hunt.ResetPrototypeRun();
            yield return Close();
            yield return Load();
            state = Find<TraitScreenController>();
            Assert.That(state.EquippedPet.stableId, Is.EqualTo(PetDefinition.DragonId));
            Find<ProgressionTopMenu>().ShowPets();
            var dragonPreview = Find<PetCollectionScreen>().transform.Find("Pet gallery/Preview");
            AssertStatsOnly(Find<PetCollectionScreen>().transform.Find("Pet details"));
            Assert.That(dragonPreview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white));
            Find<HuntManager>().BeginPrototypeRun();
            Assert.That(FindEgg(), Is.Null);
            yield return null;
            Assert.That(Object.FindFirstObjectByType<PetSkillController>().name, Is.EqualTo(PetDefinition.DragonId));
        }

        private GameObject HitAt(RectTransform area)
        {
            Canvas.ForceUpdateCanvases();
            var events = Find<EventSystem>();
            var pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center))
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, area.name);
            return hits[0].gameObject;
        }

        private void ClickAt(Button expected, RectTransform area)
        {
            var hit = HitAt(area);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit), Is.SameAs(expected.gameObject), hit.name);
            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(Find<EventSystem>()), ExecuteEvents.pointerClickHandler);
        }

        private static MonsterCombatTarget FindEgg() =>
            Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .SingleOrDefault(target => target.MonsterId == "pet.dragon_egg" && target.IsActive);
    }
}
