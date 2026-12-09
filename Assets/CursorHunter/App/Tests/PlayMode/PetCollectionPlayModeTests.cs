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
    public sealed class PetCollectionPlayModeTests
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
            var preview = (RectTransform)gallery.Find("Preview");
            Assert.That(preview.childCount, Is.EqualTo(1));
            var pet = (RectTransform)preview.GetChild(0);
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
            menu.transform.Find("TopMenu/Menus/Button_MainMenu/Button_Pets").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(screen.isActiveAndEnabled, Is.True);
            var gallery = screen.transform.Find("Pet gallery");
            Assert.That(gallery.GetComponent<Graphic>(), Is.Null);
            var preview = gallery.Find("Preview");

            Assert.That(state.TryChangeCurrenciesForTesting(0, true), Is.True);
            var next = gallery.Find("Next pet").GetComponent<Button>();
            var previous = gallery.Find("Previous pet").GetComponent<Button>();
            var action = screen.transform.Find("Pet details/Pet action").GetComponent<Button>();
            foreach (var button in new[] { previous, next })
                Assert.That(button.GetComponent<Image>().color.a, Is.Zero, button.name);
            Assert.That(action.image.sprite, Is.Not.Null);
            Assert.That(action.image.color.a, Is.EqualTo(1f));
            Assert.That(action.image.rectTransform.anchorMax.y, Is.LessThan(.5f));
            Assert.That(action.interactable, Is.False);
            var firstPrice = action.GetComponentsInChildren<TextMeshProUGUI>().Single();
            Assert.That(firstPrice.name, Is.EqualTo("Amount"));
            ClickAt(action, firstPrice.rectTransform);
            Assert.That(state.OwnsPet(pets[0].stableId), Is.False);
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black));
            Assert.That(state.TryChangeCurrenciesForTesting(10000, false), Is.True);
            ClickAt(next, (RectTransform)next.transform);
            Assert.That(state.EquippedPet, Is.Null);
            Assert.That(action.interactable, Is.False);
            ClickAt(previous, (RectTransform)previous.transform);
            var gems = GemstoneIconCatalog.LoadDefault();
            for (int i = 0; i < 6; i++)
            {
                if (i > 0)
                {
                    next.onClick.Invoke();
                    Assert.That(state.EquippedPet, Is.SameAs(pets[i - 1]));
                }
                Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black), pets[i].name);
                long[] before = Enumerable.Range(0, 6).Select(index => state.GetResearchGemstoneBalance(index)).ToArray();
                Assert.That(action.interactable, Is.True, pets[i].name);
                var prices = action.GetComponentsInChildren<TextMeshProUGUI>();
                Assert.That(prices.All(label => label.name == "Amount"), Is.True);
                Assert.That(prices.Length, Is.EqualTo(pets[i].price.Length));
                for (int gem = 0; gem < prices.Length; gem++)
                {
                    Assert.That(prices[gem].text, Is.EqualTo(pets[i].price[gem].ToString("N0", CultureInfo.InvariantCulture)));
                    Assert.That(prices[gem].transform.parent.Find("Gem").GetComponent<Image>().sprite,
                        Is.SameAs(gems.GetIcon(PetDefinition.Currencies[gem])));
                }
                ClickAt(action, prices[prices.Length - 1].rectTransform);
                Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white), pets[i].name);
                Assert.That(action.GetComponentsInChildren<TextMeshProUGUI>().Any(label => label.name == "Amount"), Is.False);
                Assert.That(state.EquippedPet, Is.SameAs(pets[i]));
                Assert.That(state.TryPurchasePet(pets[i]), Is.False);
                for (int gem = 0; gem < 6; gem++)
                    Assert.That(state.GetResearchGemstoneBalance(gem), Is.EqualTo(before[gem] - (gem <= i ? pets[i].price[gem] : 0)));
            }
            next.onClick.Invoke();
            Assert.That(state.EquippedPet, Is.SameAs(pets[5]));
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.black), "Unhatched dragon");
            Assert.That(action.GetComponentsInChildren<TextMeshProUGUI>().Any(label => label.name == "Amount"), Is.False);
            for (int i = 0; i < 6; i++) previous.onClick.Invoke();
            Assert.That(state.EquippedPet, Is.SameAs(pets[0]));
            Assert.That(preview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white));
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
            map.Purchase(map.nodes.Single(n => n.placementId == final));
            Assert.That(state.AllResearchMastered, Is.True);
            var eggNode = map.GetComponentInChildren<DragonEggResearchNode>(true);
            Assert.That(eggNode, Is.Not.Null);
            Assert.That(eggNode.GetComponent<Image>().sprite, Is.SameAs(PetDefinition.Find(PetDefinition.DragonId).eggIcon));
            Assert.That(((RectTransform)eggNode.transform).rect.size,
                Is.EqualTo(((RectTransform)map.nodes[0].transform).rect.size * 2));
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
            var nodeRect = (RectTransform)eggNode.transform;
            var viewport = map.GetComponentInChildren<ResearchMapNavigation>().viewport;
            Assert.That(viewport.rect.Contains(viewport.InverseTransformPoint(nodeRect.TransformPoint(nodeRect.rect.center))), Is.True);
            eggNode.GetComponent<Button>().onClick.Invoke();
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
            Assert.That(dragonPreview.GetComponentInChildren<Graphic>().color, Is.EqualTo(Color.white));
            Find<HuntManager>().BeginPrototypeRun();
            Assert.That(FindEgg(), Is.Null);
            yield return null;
            Assert.That(Object.FindFirstObjectByType<PetSkillController>().name, Is.EqualTo(PetDefinition.DragonId));
        }

        private void ClickAt(Button expected, RectTransform area)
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
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.SameAs(expected.gameObject));
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static MonsterCombatTarget FindEgg() =>
            Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .SingleOrDefault(target => target.MonsterId == "pet.dragon_egg" && target.IsActive);
    }
}
