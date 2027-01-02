using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Progression;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CursorHunter.App.Tests
{
    public sealed class PlayerExperiencePresenterPlayModeTests
    {
        [UnityTest]
        public IEnumerator AuthoredSliderTracksKillsLevelUpAndSettlementWithoutGrantingTwice()
        {
#if UNITY_EDITOR
            const string key = "cursor_hunter.progression.v1";
            string[] keys = { key, key + ".before-v6" };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            var created = new List<GameObject>();
            Scene scene = default;
            try
            {
                foreach (string k in keys) PlayerPrefs.DeleteKey(k);
                scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield return null; yield return null;
                var ui = scene.GetRootGameObjects().Single(root => root.name == "UICanvas");
                ui.GetComponent<ProgressionTopMenu>().ShowTalents(); yield return null;
                var progression = Find<TraitScreenController>(scene);
                var presenter = Find<PlayerExperiencePresenter>(scene);
                var hud = Find<PrototypeRunHud>(scene);
                Assert.That(presenter.gameObject.name, Is.EqualTo("InGameObjects"));
                var slider = Field<Slider>(presenter, "experienceSlider");
                var level = Field<TMP_Text>(presenter, "levelText");
                var amount = Field<TMP_Text>(presenter, "experienceText");
                Assert.That(slider.name, Is.EqualTo("ExpSlider"));
                Assert.That(level.transform.IsChildOf(slider.transform), Is.True);
                Assert.That(amount.transform.IsChildOf(slider.transform), Is.True);
                var popup = Field<TraitPointPopup>(presenter, "traitPointPopup");
                Assert.That(slider.GetComponentsInChildren<TraitPointPopup>(true).Single(), Is.SameAs(popup));
                var rect = (RectTransform)popup.transform;
                Assert.That(rect.parent, Is.SameAs(slider.transform));
                Assert.That(rect.anchorMin, Is.EqualTo(Vector2.one * .5f));
                Assert.That(rect.anchorMax, Is.EqualTo(rect.anchorMin));
                Assert.That(popup.gameObject.activeSelf, Is.False);
                Assert.That(popup.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                var book = popup.GetComponentsInChildren<Image>(true).Single();
                Assert.That(UnityEditor.AssetDatabase.GetAssetPath(book.sprite), Is.EqualTo(
                    "Assets/DownLoadAssets/IconPack/2D Minimal-IconPack/Icons/128/Item_Book_01_Purple.png"));
                Assert.That(popup.GetComponentsInChildren<TMP_Text>(true).Single().text, Is.EqualTo("+1"));
                presenter.gameObject.SetActive(true);
                Assert.That(progression.GrantRunRewards(null, null, 240), Is.True);
                Assert.That(amount.text, Is.EqualTo("240 / 250"));
                Assert.That(level.text, Is.EqualTo("1"));
                Assert.That(slider.value, Is.EqualTo(.96f).Within(.0001f));
                Assert.That(slider.interactable, Is.False);
                Assert.That(slider.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget), Is.False);

                var combatObject = new GameObject("ExperienceTestCombat");
                created.Add(combatObject);
                var combat = combatObject.AddComponent<CombatRunController>();
                var request = Start(combat);
                hud.ShowRunning(combat, null);
                var first = Target(created, request.RunId, 5);
                Assert.That(combat.TryApplySkillDamage(request.RunId, first, 1), Is.True);
                Assert.That(amount.text, Is.EqualTo("240 / 250"), "A hit without a kill must not grant XP.");
                Assert.That(combat.TryApplySkillDamage(request.RunId, first, 1), Is.True);
                Assert.That(amount.text, Is.EqualTo("245 / 250"), "The kill notification must update immediately.");
                Assert.That(combat.TryApplySkillDamage(request.RunId, first, 2), Is.False);
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(245));
                Assert.That(popup.gameObject.activeSelf, Is.False);

                var second = Target(created, request.RunId, 15);
                Assert.That(combat.TryApplySkillDamage(request.RunId, second, 2), Is.True);
                Assert.That(popup.gameObject.activeInHierarchy, Is.True);
                Assert.That(popup.GetComponentsInChildren<Image>().Single(), Is.SameAs(book));
                Assert.That(rect.anchoredPosition, Is.EqualTo(Vector2.zero));
                Assert.That(amount.text, Is.EqualTo("10 / 320"));
                Assert.That(level.text, Is.EqualTo("2"));
                Assert.That(slider.value, Is.EqualTo(10f / 320f).Within(.0001f));
                Assert.That(progression.ExperiencePoints, Is.EqualTo(240), "Live presentation must not save a second payout.");
                Assert.That(progression.TraitCards.Points, Is.Zero);
                hud.ShowRunning(combat, null);
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(260));
                yield return ObserveOneRise(rect);
                Assert.That(popup.gameObject.activeSelf, Is.False, "Refreshing the HUD must not queue another +1.");

                // Reopening the HUD catches up without duplicating subscriptions or resetting its run baseline.
                presenter.gameObject.SetActive(false);
                var third = Target(created, request.RunId, 20);
                Assert.That(combat.TryApplySkillDamage(request.RunId, third, 2), Is.True);
                presenter.gameObject.SetActive(true);
                Assert.That(amount.text, Is.EqualTo("30 / 320"));
                Assert.That(popup.gameObject.activeSelf, Is.False);
                Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out var result), Is.True);
                Assert.That(progression.GrantSettledRun(result), Is.True);
                hud.ShowResult(result);
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(280));
                Assert.That(progression.ExperiencePoints, Is.EqualTo(280));
                Assert.That(progression.TraitCards.Points, Is.EqualTo(1));
                Assert.That(progression.GrantSettledRun(result), Is.True);
                hud.ShowResult(result);
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(280));
                Assert.That(popup.gameObject.activeSelf, Is.False, "Settlement must not replay a level-up.");

                // The run snapshot has one feather increase left, even though the profile has no feather.
                request = Start(combat);
                var snapshot = progression.CreateCombatSnapshot();
                var relics = snapshot.Relics.Select(relic => relic.RelicId == RelicInformation.RainbowFeatherId
                    ? new RelicCombatSnapshot(relic.RelicId, true, relic.DropChancePercent,
                        relic.EffectId, 1f, 20f, acquiredLevelCount: 19)
                    : relic).ToArray();
                Assert.That(combat.ConfigureRelics(relics, snapshot.RelicDropRules), Is.True);
                hud.ShowRunning(combat, null);
                var fourth = Target(created, request.RunId, 1000);
                Assert.That(combat.TryApplySkillDamage(request.RunId, fourth, 2), Is.True);
                Assert.That(level.text, Is.EqualTo("4"), "One kill may cross multiple levels.");
                Assert.That(amount.text, Is.EqualTo("320 / 460"));
                Assert.That(popup.gameObject.activeInHierarchy, Is.True);
                Assert.That(progression.TryGetRelicIcon(RelicInformation.RainbowFeatherId, out var icon), Is.True);
                var feather = popup.GetComponentsInChildren<Image>().Single(image => image != book);
                Assert.That(feather.sprite, Is.SameAs(icon));
                Assert.That(feather.raycastTarget, Is.False);
                var plusOne = popup.GetComponentInChildren<TMP_Text>().rectTransform;
                Assert.That(feather.rectTransform.localPosition.x + feather.rectTransform.rect.xMin,
                    Is.GreaterThan(plusOne.localPosition.x + plusOne.rect.xMax));
                Assert.That(combat.PauseRun(), Is.True);
                yield return null;
                Assert.That(rect.anchoredPosition, Is.EqualTo(Vector2.zero));
                Assert.That(feather.gameObject.activeInHierarchy, Is.True);
                Assert.That(combat.ResumeRun(), Is.True);
                yield return ObserveOneRise(rect);
                Assert.That(popup.gameObject.activeSelf, Is.True, "The second +1 must reuse the first popup.");
                Assert.That(feather.gameObject.activeSelf, Is.False, "Only the first level raised the feather bonus.");
                Assert.That(slider.GetComponentsInChildren<TraitPointPopup>(true).Single(), Is.SameAs(popup));
                Assert.That(combat.TryCompleteRun(RunEndReason.UserExit, RunSettlementPolicy.Discard, out result), Is.True);
                hud.ShowResult(result);
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(280), "Discarded runs return to the saved total.");
                Assert.That(popup.gameObject.activeSelf, Is.False);
                hud.Reset();
                Assert.That(progression.GrantRunRewards(null, null, long.MaxValue), Is.True);
                Assert.That(level.text, Is.EqualTo("106"));
                Assert.That(amount.text, Is.EqualTo("MAX"));
                Assert.That(slider.value, Is.EqualTo(1));
                request = Start(combat);
                hud.ShowRunning(combat, null);
                var fifth = Target(created, request.RunId, 5);
                Assert.That(combat.TryApplySkillDamage(request.RunId, fifth, 2), Is.True);
                Assert.That(presenter.DisplayedExperience, Is.EqualTo(long.MaxValue));
                Assert.That(amount.text, Is.EqualTo("MAX"));
                Assert.That(popup.gameObject.activeSelf, Is.False);
            }
            finally
            {
                foreach (var go in created) if (go != null) UnityEngine.Object.DestroyImmediate(go);
                if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                for (int i = 0; i < keys.Length; i++)
                    if (previous[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
#else
            yield return null;
#endif
        }

        private static IEnumerator ObserveOneRise(RectTransform rect)
        {
            float deadline = Time.realtimeSinceStartup + 6f;
            float peak = 0f;
            while (rect.gameObject.activeSelf && Time.realtimeSinceStartup < deadline)
            {
                float y = rect.anchoredPosition.y;
                if (y < peak) break; // The next +1 has returned to the slider.
                peak = y;
                yield return null;
            }
            Assert.That(peak, Is.GreaterThan(0f), "The popup must rise above the slider.");
            if (rect.gameObject.activeSelf)
                Assert.That(rect.anchoredPosition, Is.EqualTo(Vector2.zero), "The next +1 must start at the center.");
        }

        private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private static T Field<T>(object target, string name) => (T)target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        private static RunRequest Start(CombatRunController combat)
        {
            var request = new RunRequest("experience-test-" + Guid.NewGuid(), 60);
            Assert.That(combat.StartRun(request, new CombatSnapshot(1, 1, 1, 1, 0, 1, true, 1)), Is.True);
            return request;
        }

        private static MonsterCombatTarget Target(List<GameObject> created, RunId runId, long xp)
        {
            var go = new GameObject("ExperienceTarget", typeof(BoxCollider2D));
            created.Add(go);
            var target = go.AddComponent<MonsterCombatTarget>();
            target.Initialize(new SpawnSnapshot("experience-monster", "test-prefab", 2, 1, 1, 1, 0,
                string.Empty, 0, 0, experienceReward: xp), runId);
            return target;
        }
    }
}
