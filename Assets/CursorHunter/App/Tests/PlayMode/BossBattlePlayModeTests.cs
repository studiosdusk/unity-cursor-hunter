using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CursorHunter.Audio;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CursorHunter.App.Tests
{
    public sealed class BossBattlePlayModeTests : ResearchStartFixture
    {
        private Scene _scene;
        private HuntManager _hunt;
        private CombatRunController _combat;
        private MonsterSpawner _spawner;
        private BattleResultPresentation _result;
        private string _profile;
        private bool _hadProfile;
        private string _language;
        private const string ProfileKey = "cursor_hunter.progression.v1";

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _language = LocalizationCatalog.Language;
            LocalizationCatalog.SetLanguage("ko");
            _hadProfile = PlayerPrefs.HasKey(ProfileKey);
            _profile = PlayerPrefs.GetString(ProfileKey);
            PlayerPrefs.DeleteKey(ProfileKey);
#if UNITY_EDITOR
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            yield return null;
            yield return null;
            _hunt = Object.FindFirstObjectByType<HuntManager>();
            Set(_hunt, "playEntranceSequence", false); // Entrance timing has its own real-scene fixture.
            _combat = Object.FindFirstObjectByType<CombatRunController>();
            _spawner = Object.FindFirstObjectByType<MonsterSpawner>();
            _result = Object.FindFirstObjectByType<BattleResultPresentation>();
            Set(_hunt, "connectTraitScreenToCombat", false);
        }

        [UnityTearDown]
        public IEnumerator Teardown()
        {
            if (_hunt != null) _hunt.ResetPrototypeRun();
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            LocalizationCatalog.SetLanguage(_language);
            if (_hadProfile) PlayerPrefs.SetString(ProfileKey, _profile); else PlayerPrefs.DeleteKey(ProfileKey);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator ConfiguredMusicSwitchesBetweenBossAndUpgradeScreens()
        {
            var catalog = Resources.Load<MusicCatalog>("Audio/MusicCatalog");
            Assert.That(catalog.upgrade, Is.Not.Null);
            Assert.That(catalog.normalCombat, Is.Not.Null);
            Assert.That(catalog.bossCombat, Is.SameAs(catalog.normalCombat));
            float listenerVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            try
            {
                BackgroundMusic.Stop();
                BackgroundMusic.SetMasterVolume(1f);
                BackgroundMusic.SetCue(MusicCue.Upgrade);
                var source = GameObject.Find("CursorHunter_BackgroundMusic").GetComponent<AudioSource>();
                IEnumerator WaitForPlayback(AudioClip clip)
                {
                    float until = Time.realtimeSinceStartup + 10f;
                    while ((source.clip != clip || !source.isPlaying) && Time.realtimeSinceStartup < until)
                    {
                        BackgroundMusic.Tick(Time.unscaledDeltaTime);
                        yield return null;
                    }
                    Assert.That(source.clip, Is.SameAs(clip));
                    Assert.That(source.isPlaying, Is.True, "Streaming music did not start.");
                }
                yield return WaitForPlayback(catalog.upgrade);
                BackgroundMusic.Tick(10f);
                Assert.That(source.clip, Is.SameAs(catalog.upgrade));
                _hunt.BeginBossRun();
                Assert.That(_combat.IsBossRun, Is.True);
                BackgroundMusic.Tick(10f);
                yield return WaitForPlayback(catalog.bossCombat);
                Assert.That(source.clip, Is.SameAs(catalog.bossCombat));
                _hunt.ReturnToMainMenu();
                BackgroundMusic.Tick(10f);
                yield return WaitForPlayback(catalog.upgrade);
                Assert.That(source.clip, Is.SameAs(catalog.upgrade));
                yield return null;
            }
            finally
            {
                BackgroundMusic.Stop();
                GameSettingsStore.ApplyAudioPreferences();
                AudioListener.volume = listenerVolume;
            }
        }

        [UnityTest]
        public IEnumerator MusicRoutesBetweenUpgradeNormalAndBossRuns()
        {
            var catalog = Resources.Load<MusicCatalog>("Audio/MusicCatalog");
            var oldUpgrade = catalog.upgrade;
            var oldNormal = catalog.normalCombat;
            var oldBoss = catalog.bossCombat;
            var upgrade = AudioClip.Create("upgrade-routing-test", 441000, 1, 44100, false);
            var normal = AudioClip.Create("normal-routing-test", 441000, 1, 44100, false);
            var boss = AudioClip.Create("boss-routing-test", 441000, 1, 44100, false);
            try
            {
                catalog.upgrade = upgrade;
                catalog.normalCombat = normal;
                catalog.bossCombat = boss;
                BackgroundMusic.SetCue(MusicCue.Upgrade);
                BackgroundMusic.Tick(10f);
                var source = GameObject.Find("CursorHunter_BackgroundMusic").GetComponent<AudioSource>();
                Assert.That(source.clip, Is.SameAs(upgrade));

                _hunt.BeginBossRun();
                Assert.That(_combat.IsBossRun, Is.True);
                BackgroundMusic.Tick(10f);
                Assert.That(source.clip, Is.SameAs(boss));
                _hunt.ReturnToMainMenu();
                BackgroundMusic.Tick(10f);
                Assert.That(source.clip, Is.SameAs(upgrade));

                CombatBalanceSettings settings = _hunt.CaptureCombatBalanceSettings();
                settings.UsePlayerProgression = false;
                foreach (var monster in settings.Monsters) monster.Enabled = monster.MonsterId == "monster.01";
                Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out string error), Is.True, error);
                _hunt.BeginPrototypeRun();
                Assert.That(_combat.IsRunActive && !_combat.IsBossRun, Is.True);
                BackgroundMusic.Tick(10f);
                Assert.That(source.clip, Is.SameAs(normal));
                yield return null;
            }
            finally
            {
                BackgroundMusic.Stop();
                catalog.upgrade = oldUpgrade;
                catalog.normalCombat = oldNormal;
                catalog.bossCombat = oldBoss;
                Object.Destroy(upgrade);
                Object.Destroy(normal);
                Object.Destroy(boss);
            }
        }

        [UnityTest]
        public IEnumerator ActiveBossTitleRefreshesWhenLanguageChangesAndFallsBackForMissingTranslation()
        {
            BossDefinition boss = Resources.Load<BossDefinition>("BossDefinitions/Boss01");
            string original = JsonUtility.ToJson(boss);
            try
            {
                // A draft translation lives only on the definition. Published names come from BossNames.
                string japanese = boss.GetDisplayName("ja");
                JsonUtility.FromJsonOverwrite("{\"localizedNames\":[{\"locale\":\"nl\",\"text\":\"Boswachter\"}]}", boss);
                _hunt.BeginBossRun();
                TMP_Text title = Slider().GetComponentsInChildren<TMP_Text>(true).Single(x => x.name == "Text_Title");
                Assert.That(title.text, Is.EqualTo(boss.DefaultDisplayName));
                Assert.That(title.fontSharedMaterial, Is.SameAs(LocalizedTypography.Settings.koreanUiFont.material));
                LocalizationCatalog.SetLanguage("nl-BE");
                Assert.That(title.text, Is.EqualTo("Boswachter"));
                LocalizationCatalog.SetLanguage("ja");
                Assert.That(japanese, Is.Not.EqualTo(boss.DefaultDisplayName));
                Assert.That(title.text, Is.EqualTo(japanese));
                Assert.That(title.font, Is.SameAs(LocalizedTypography.GetFont(null)));
                LocalizationCatalog.SetLanguage("sv");
                Assert.That(title.text, Is.EqualTo(boss.DefaultDisplayName));
                LocalizationCatalog.SetLanguage("ko");
                Assert.That(title.text, Is.EqualTo(boss.DefaultDisplayName));
                Assert.That(title.fontSharedMaterial, Is.SameAs(LocalizedTypography.Settings.koreanUiFont.material));
                _hunt.ResetPrototypeRun();
                LocalizationCatalog.SetLanguage("nl");
                _hunt.BeginBossRun();
                Assert.That(title.text, Is.EqualTo("Boswachter"));
                yield return null;
                LogAssert.NoUnexpectedReceived();
            }
            finally { JsonUtility.FromJsonOverwrite(original, boss); }
        }

        [UnityTest]
        public IEnumerator HealthTextPopsOnDamageSettlesWhilePausedAndResetsForANewRun()
        {
            foreach (MonoBehaviour skill in _combat.GetComponentsInChildren<MonoBehaviour>(true))
                if (skill is IRunSkillController) skill.enabled = false;
            var presenter = Object.FindFirstObjectByType<BossHealthPresenter>();
            TMP_Text value = Slider().GetComponentsInChildren<TMP_Text>(true).Single(x => x.name == "Text_Value");
            Vector3 baseScale = value.rectTransform.localScale;
            float peak = Get<float>(presenter, "healthHitScale");
            float duration = Get<float>(presenter, "healthHitDuration");
            float timeScale = Time.timeScale;
            try
            {
                _hunt.BeginBossRun();
                _combat.PauseRun();
                yield return null;
                Assert.That(value.rectTransform.localScale, Is.EqualTo(baseScale), "Showing full HP must not pop.");
                if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_HUD_CAPTURE") == "1")
                    yield return Capture("/tmp/cursor-hunter-boss-hud-rest.png");

                Time.timeScale = 0f;
                for (int hit = 0; hit < 3; hit++)
                {
                    _combat.ResumeRun();
                    Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, _spawner.BossTarget, 10), Is.True);
                    _combat.PauseRun();
                    yield return null;
                    Assert.That(value.rectTransform.localScale.x, Is.GreaterThan(baseScale.x));
                    Assert.That(value.rectTransform.localScale.x, Is.LessThanOrEqualTo(baseScale.x * peak + .0001f),
                        "Repeated hits must not accumulate scale.");
                }
                if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_HUD_CAPTURE") == "1")
                    yield return Capture("/tmp/cursor-hunter-boss-hud-hit.png");
                yield return new WaitForSecondsRealtime(duration + .05f);
                Assert.That(value.rectTransform.localScale, Is.EqualTo(baseScale), "The pop must settle with game time paused.");
                yield return null;
                Assert.That(value.rectTransform.localScale, Is.EqualTo(baseScale), "Unchanged HP must not retrigger it.");

                _combat.ResumeRun();
                Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, _spawner.BossTarget, 10), Is.True);
                _combat.PauseRun();
                yield return null;
                Assert.That(value.rectTransform.localScale.x, Is.GreaterThan(baseScale.x));
                _hunt.ResetPrototypeRun();
                Assert.That(value.rectTransform.localScale, Is.EqualTo(baseScale));
                _hunt.BeginBossRun();
                Assert.That(value.rectTransform.localScale, Is.EqualTo(baseScale));
                LogAssert.NoUnexpectedReceived();
            }
            finally { Time.timeScale = timeScale; }
        }

        [UnityTest]
        public IEnumerator BossButtonUsesAuthoredSliderAndFailureRetriesSameStageThenReturnsToLobbyInManualMode()
        {
            Slider slider = Slider();
            Assert.That(slider.gameObject.activeSelf, Is.False);
            Button challenge = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(x => x.name == "Button_BOSSHUNT");
            Assert.That(challenge.onClick.GetPersistentEventCount(), Is.EqualTo(1));
            Assert.That(challenge.onClick.GetPersistentMethodName(0), Is.EqualTo("BeginBossRun"));
            challenge.onClick.Invoke();
            Assert.That(_combat.IsBossRun, Is.True);
            Assert.That(_combat.RemainingSeconds, Is.EqualTo(30).Within(.02));
            Assert.That(_spawner.ActiveSpawnedCount, Is.EqualTo(1));
            Assert.That(slider.gameObject.activeInHierarchy, Is.True);
            Assert.That(slider.interactable, Is.False);
            Assert.That(slider.value, Is.EqualTo(1));
            RunId first = _combat.CurrentRunId;
            Assert.That(_combat.TryApplySkillDamage(first, _spawner.BossTarget, 100), Is.True);
            yield return null;
            Assert.That(slider.value, Is.InRange(.01f, .99f));
            if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_CAPTURE") == "1")
                yield return Capture("/tmp/cursor-hunter-boss-combat.png");
            _combat.ResumeRun();
            _combat.AdvanceTime(30);
            Assert.That(_combat.IsRunActive, Is.False);
            Assert.That(slider.gameObject.activeSelf, Is.False);
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(Get<TMP_Text>(_result, "title").text, Does.Contain("토벌 실패"));
            Assert.That(Get<TMP_Text>(_result, "subtitle").gameObject.activeSelf, Is.True);
            Assert.That(Object.FindFirstObjectByType<GemstoneCollectionController>().ActiveCount, Is.Zero,
                "Failed boss attempts must not launch a clear-reward burst.");
            yield return Ready();
            Assert.That(Get<TMP_Text>(_result, "emptyRewards").gameObject.activeSelf, Is.True);
            Get<Button>(_result, "retryButton").onClick.Invoke();
            Assert.That(_combat.CurrentRunId, Is.Not.EqualTo(first));
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.01"));
            Assert.That(slider.value, Is.EqualTo(1));
            _combat.AdvanceTime(30);
            yield return Ready();
            Get<Button>(_result, "upgradeButton").onClick.Invoke();
            Assert.That(Object.FindFirstObjectByType<AppUiRootController>().CurrentScreen, Is.EqualTo(UiScreenId.Trait));
        }

        [UnityTest]
        public IEnumerator AllTwentyBossDeathsAnimateAlongsideLootAndDespawnEvenWithGameTimeStopped()
        {
            float timeScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                var collection = Object.FindFirstObjectByType<GemstoneCollectionController>();
                for (int stage = 1; stage <= 20; stage++)
                {
                    _hunt.BeginBossStage(stage);
                    MonsterCombatTarget boss = _spawner.BossTarget;
                    boss.transform.position = Vector3.zero;
                    Animator animator = boss.GetComponentInChildren<Animator>();
                    RunId run = _combat.CurrentRunId;
                    KillBoss();
                    Assert.That(_combat.IsRunActive, Is.False, $"Stage {stage}: combat must end immediately.");
                    Assert.That(_spawner.ActiveSpawnedCount, Is.Zero);
                    Assert.That(boss.IsDead, Is.True);
                    Assert.That(boss.IsRegistered, Is.False);
                    Assert.That(boss.gameObject.activeInHierarchy, Is.True);
                    Assert.That(_hunt.IsBossDeathPlaying, Is.True);
                    Assert.That(boss.transform.Find("HitArea").GetComponent<Collider2D>().enabled, Is.False);
                    Assert.That(_combat.TryApplySkillDamage(run, boss, 1), Is.False);
                    Assert.That(collection.ActiveCount, Is.InRange(100, 128), "Loot must start with the death visual.");
                    if (stage != 20) Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Dead"), Is.True, $"Stage {stage}");
                    float elapsed = _combat.ElapsedSeconds;
                    yield return new WaitForSecondsRealtime(.1f);
                    Assert.That(boss != null, Is.True, $"Stage {stage}: death cannot disappear on the next frame.");
                    if (stage == 20) Assert.That(boss.GetComponentInChildren<DragonRaidVisual>().DeathProgress, Is.InRange(.01f, .99f));
                    else Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.InRange(.01f, .99f));
                    Assert.That(_combat.ElapsedSeconds, Is.EqualTo(elapsed));
                    Assert.That(_result.IsVisible, Is.False);
                    if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_DEATH_CAPTURE") == "1" &&
                        (stage == 1 || stage == 13))
                        yield return Capture($"/tmp/cursor-hunter-boss-death-loot-{stage:00}.png");
                    float until = Time.realtimeSinceStartup + 3f;
                    while (boss != null && Time.realtimeSinceStartup < until)
                    {
                        Assert.That(_result.IsVisible, Is.False, "The result must not cover an unfinished death animation.");
                        yield return null;
                    }
                    Assert.That(boss == null, Is.True, $"Stage {stage}: remove after the clip, not the normal revival grace period.");
                    Assert.That(_hunt.IsBossDeathPlaying, Is.False);
                    if (stage == 16) CompleteInterveningField();
                }
                yield return Ready();
                LogAssert.NoUnexpectedReceived();
            }
            finally { Time.timeScale = timeScale; }
        }

        [UnityTest]
        public IEnumerator NextAttemptMenuResetAndTimeoutClearBossDeathVisuals()
        {
            _hunt.BeginBossRun();
            MonsterCombatTarget first = _spawner.BossTarget;
            KillBoss();
            _hunt.ContinueFromResult();
            _combat.PauseRun();
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.02"));
            Assert.That(_hunt.IsBossDeathPlaying, Is.False);
            yield return null;
            Assert.That(first == null, Is.True, "Starting a new attempt must clear the previous death visual.");

            MonsterCombatTarget second = _spawner.BossTarget;
            KillBoss();
            _hunt.ReturnToMainMenu();
            yield return null;
            Assert.That(second == null, Is.True);
            Assert.That(_hunt.IsBossDeathPlaying, Is.False);
            Assert.That(Object.FindFirstObjectByType<GemstoneCollectionController>().ActiveCount, Is.Zero);

            _hunt.BeginBossRun();
            MonsterCombatTarget timedOut = _spawner.BossTarget;
            _combat.ResumeRun();
            _combat.AdvanceTime(30f);
            Assert.That(_hunt.IsBossDeathPlaying, Is.False, "A living timed-out boss must not get a death animation.");
            yield return null;
            Assert.That(timedOut == null, Is.True);

            _hunt.BeginBossRun();
            MonsterCombatTarget reset = _spawner.BossTarget;
            KillBoss();
            _hunt.ResetBossProgress();
            yield return null;
            Assert.That(reset == null, Is.True);
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(_hunt.IsBossDeathPlaying, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ResultWaitsForDeathAfterLootFinishesAndMissingAnimatorHasBoundedCleanup()
        {
            _hunt.BeginBossRun();
            MonsterCombatTarget boss = _spawner.BossTarget;
            KillBoss();
            var collection = Object.FindFirstObjectByType<GemstoneCollectionController>();
            collection.AdvancePresentation(10f);
            Assert.That(collection.IsFinishing, Is.False);
            yield return null;
            Assert.That(_hunt.IsBossDeathPlaying, Is.True);
            Assert.That(_result.IsVisible, Is.False);
            yield return Ready();
            Assert.That(boss == null, Is.True);
            _hunt.ContinueFromResult();
            MonsterCombatTarget missingAnimator = _spawner.BossTarget;
            Object.DestroyImmediate(missingAnimator.GetComponentInChildren<Animator>());
            KillBoss();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(missingAnimator == null, Is.True);
            Assert.That(_hunt.IsBossDeathPlaying, Is.False);
            yield return Ready();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ClearBurstsTogetherPaysOnceAndNextButtonEntersStageTwo()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            _hunt.BeginBossRun();
            object progression = Get<object>(_hunt, "progressionController");
            long[] previousBalances = (long[])Get<long[]>(progression, "_gemstoneBalances").Clone();
            RunResult completed = default;
            Get<RunCoordinator>(_hunt, "_runCoordinator").Completed += value => completed = value;
            KillBoss();
            Assert.That(completed.BossDefeated, Is.True);
            Assert.That(completed.Rewards.Single().Amount, Is.EqualTo(900));
            Assert.That(completed.Rewards.Single().CurrencyId, Is.EqualTo("gem.garnet"));
            long[] balances = Get<long[]>(progression, "_gemstoneBalances");
            Assert.That(balances[0], Is.EqualTo(previousBalances[0] + 900));
            Assert.That(balances.Skip(1), Is.EqualTo(previousBalances.Skip(1)));
            Assert.That(((TraitScreenController)progression).BossPoints, Is.EqualTo(1));
            Assert.That(_hunt.HighestBossStageCleared, Is.EqualTo(1));
            string saved = PlayerPrefs.GetString(ProfileKey);
            Assert.That(saved, Does.Contain("highestBossStageCleared\":1"));
            Assert.That(saved, Does.Contain("unlockedBossTier\":1"));
            Assert.That(progression.GetType().GetMethod("GrantBossClear").Invoke(progression, new object[] { completed }), Is.True);
            Assert.That(PlayerPrefs.GetString(ProfileKey), Is.EqualTo(saved), "Replaying the same receipt cannot pay twice.");
            var collection = Object.FindFirstObjectByType<GemstoneCollectionController>();
            Assert.That(collection.ActiveCount, Is.GreaterThanOrEqualTo(100), "Burst is simultaneous, not queued one gem per frame.");
            Assert.That(collection.ActiveCount, Is.LessThanOrEqualTo(128));
            Assert.That(_result.IsVisible, Is.False, "The result must not cover the burst.");
            if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_CAPTURE") == "1")
            {
                yield return new WaitForSecondsRealtime(.25f);
                yield return Capture("/tmp/cursor-hunter-boss-loot.png");
            }
            yield return Ready();
            Assert.That(collection.Shown("gem.garnet"), Is.EqualTo(completed.GarnetEarned));
            foreach (ResourceRewardSnapshot reward in completed.Rewards)
                Assert.That(collection.Shown(reward.CurrencyId), Is.EqualTo(reward.Amount));
            Assert.That(Get<Button>(_result, "retryButton").GetComponentInChildren<TMP_Text>().text, Is.EqualTo("다음 단계 도전"));
            if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_CAPTURE") == "1")
                yield return Capture("/tmp/cursor-hunter-boss-success.png");
            Get<Button>(_result, "retryButton").onClick.Invoke();
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.02"));
            Assert.That(_combat.RemainingSeconds, Is.EqualTo(30));
            Assert.That(collection.ActiveCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FinalBossRecoilsWithoutMovingItsHitboxAndTeleportsOnCooldown()
        {
            // Keep the manually stepped clock and cursor independent of the Editor window.
#if UNITY_EDITOR
            Set(_hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
#endif
            Object.FindFirstObjectByType<CursorAttackController>().enabled = false;
            var settings = _hunt.CaptureCombatBalanceSettings();
            settings.UsePlayerProgression = false;
            foreach (var skill in settings.Skills) skill.Enabled = false;
            Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out string error), Is.True, error);
            _hunt.BeginBossStage(20);
            var boss = _spawner.BossTarget;
            var body = boss.GetComponentInChildren<DragonRaidVisual>().transform.GetChild(0);
            var restScale = body.localScale;
            var origin = boss.transform.position;
            Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, boss, 2L), Is.True);
            Assert.That(body.localScale.y, Is.LessThan(restScale.y));
            Assert.That(boss.transform.position, Is.EqualTo(origin));
            _combat.AdvanceTime(.3f);
            yield return null;
            Assert.That(body.localScale.y, Is.EqualTo(restScale.y).Within(.001f));
            _combat.AdvanceTime(4f);
            yield return null;
            yield return null;
            Assert.That(boss.transform.position, Is.Not.EqualTo(origin));

            // The final boss uses a Spine rig instead of SpriteRenderers.
            var skeleton = body.GetComponent<Spine.Unity.SkeletonRenderer>().Skeleton;
            var idleColor = skeleton.GetColor();
            var cursor = new GameObject("Boss test cursor").AddComponent<CircleCollider2D>();
            cursor.transform.SetParent(_combat.transform);
            Physics2D.SyncTransforms();
            cursor.transform.position = boss.transform.Find("HitArea").GetComponent<Collider2D>().bounds.center;
            long before = boss.CurrentHealth;
            _combat.AdvanceTime(_combat.PlayerCombatStatsRuntime.AutoAttackIntervalSeconds);
            Assert.That(_combat.TryAttack(cursor), Is.True);
            Assert.That(boss.CurrentHealth, Is.EqualTo(before));
            Assert.That(skeleton.GetColor(), Is.Not.EqualTo(idleColor));
            cursor.transform.position += Vector3.right * 100f;
            _combat.AdvanceTime(_combat.CursorAttackWindupSeconds);
            Assert.That(boss.CurrentHealth, Is.LessThan(before));
            _combat.AdvanceTime(.3f);
            yield return null;
            Assert.That(skeleton.GetColor(), Is.EqualTo(idleColor));
        }

        [UnityTest]
        public IEnumerator TwentyClearsStopAtTwentyAndNormalRunHidesBossHealth()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            _hunt.BeginBossStage(2);
            Assert.That(_combat.IsRunActive, Is.False, "Locked stages cannot be entered.");
            _hunt.BeginBossRun();
            MasterResearchInMemory();
            for (int stage = 1; stage <= 20; stage++)
            {
                Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo($"boss.{stage:00}"));
                Assert.That(_spawner.ActiveSpawnedCount, Is.EqualTo(1));
                KillBoss();
                Assert.That(_hunt.HighestBossStageCleared, Is.EqualTo(stage));
                bool needsField = stage == 16;
                Assert.That(_hunt.RequiresFieldBeforeBoss, Is.EqualTo(needsField), $"After raid {stage}");
                if (needsField)
                {
                    _hunt.BeginBossStage(stage + 1);
                    Assert.That(_combat.IsRunActive, Is.False);
                    yield return Ready();
                    var retry = Get<Button>(_result, "retryButton");
                    Assert.That(retry.GetComponentInChildren<TMP_Text>(true).text,
                        Is.EqualTo(LocalizationCatalog.Get("ui.result.action.boss.field", "일반 전투")));
                    retry.onClick.Invoke();
                    FinishField();
                    _hunt.BeginBossRun();
                    continue;
                }
                if (stage == 20)
                    foreach (string id in new[] { "garnet", "topaz", "amethyst", "sapphire", "diamond", "dragon" })
                        Assert.That(_combat.GetResourceEarned("gem." + id), Is.EqualTo(499_500L));
                if (stage == 19)
                    Assert.That(Get<TraitScreenController>(_hunt, "progressionController").OwnsPet(PetDefinition.DragonId), Is.False);
                if (stage < 20) _hunt.ContinueFromResult();
            }
            if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_CAPTURE") == "1")
            {
                yield return new WaitForSecondsRealtime(.2f);
                yield return Capture("/tmp/cursor-hunter-boss-six-gems.png");
            }
            yield return Ready();
            var collection = Object.FindFirstObjectByType<GemstoneCollectionController>();
            foreach (string id in new[] { "garnet", "topaz", "amethyst", "sapphire", "diamond", "dragon" })
                Assert.That(collection.Shown("gem." + id), Is.EqualTo(_combat.GetResourceEarned("gem." + id)));
            Assert.That(Get<Button>(_result, "retryButton").GetComponentInChildren<TMP_Text>(true).text,
                Is.EqualTo(LocalizationCatalog.Get("ui.result.action.boss.field", "일반 전투")));
            _hunt.BeginBossRun();
            Assert.That(_combat.IsRunActive, Is.False, "The last boss cannot be repeated.");
            _hunt.ContinueFromResult();
            Assert.That(_combat.IsRunActive, Is.True);
            Assert.That(_combat.IsBossRun, Is.False);
            Assert.That(Slider().gameObject.activeSelf, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ResetBossProgressPreservesPurchasesWalletAndReceiptsAndRestartsAtStageOneAfterReload()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            var progression = Get<TraitScreenController>(_hunt, "progressionController");
            var map = Get<ResearchTestMap>(progression, "researchMap");
            var tornado = map.nodes.Single(node => node.definition.IsLiveSkillUnlock &&
                node.definition.gameplay.targetId == TornadoSkillController.SkillId);
            string tornadoPlacement = tornado.placementId;
            Assert.That(progression.TryChangeCurrenciesForTesting(1000000, false), Is.True);
            // Follow the current map from its root, paying each placement's full multi-gem price.
            void PurchasePath(ResearchTestNode node)
            {
                if (node.rank > 0) return;
                foreach (var prerequisite in node.prerequisites)
                {
                    if (node.IsUnlocked) break;
                    PurchasePath(prerequisite);
                }
                Assert.That(map.CanPurchase(node), Is.True, node.placementId);
                map.Purchase(node);
                Assert.That(progression.GetResearchRank(node.placementId), Is.EqualTo(1), node.placementId);
            }
            PurchasePath(tornado);
            _hunt.BeginBossRun();
            Assert.That(_combat.CaptureSkillBalanceSettings().Single(x => x.SkillId == TornadoSkillController.SkillId).Enabled, Is.True);
            RunResult firstClear = default;
            Get<RunCoordinator>(_hunt, "_runCoordinator").Completed += value =>
            {
                if (value.BossStage == 1) firstClear = value;
            };
            KillBoss();
            _hunt.ContinueFromResult();
            KillBoss();
            Assert.That(_hunt.HighestBossStageCleared, Is.EqualTo(2));
            string saved = PlayerPrefs.GetString(ProfileKey);
            _hunt.ResetBossProgress();
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(Get<int>(_hunt, "_sessionHighestBossStage"), Is.Zero);
            Assert.That(_result.IsVisible, Is.False);
            Assert.That(Slider().gameObject.activeSelf, Is.False);
            Assert.That(Object.FindFirstObjectByType<GemstoneCollectionController>().ActiveCount, Is.Zero);
            Assert.That(Object.FindFirstObjectByType<AppUiRootController>().CurrentScreen, Is.EqualTo(UiScreenId.Trait));
            string reset = PlayerPrefs.GetString(ProfileKey);
            Assert.That(reset, Is.EqualTo(saved.Replace("\"highestBossStageCleared\":2", "\"highestBossStageCleared\":0")),
                "Reset must change only boss progress, not wallet, purchases, or paid receipts.");
            Assert.That(progression.GrantBossClear(firstClear), Is.True);
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero, "An old paid result must not restore progress.");
            Assert.That(PlayerPrefs.GetString(ProfileKey), Is.EqualTo(reset));
            _hunt.ResetBossProgress();
            Assert.That(PlayerPrefs.GetString(ProfileKey), Is.EqualTo(reset), "Repeated resets are safe.");

            yield return SceneManager.UnloadSceneAsync(_scene);
#if UNITY_EDITOR
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            yield return null;
            yield return null;
            _hunt = Object.FindFirstObjectByType<HuntManager>();
            Set(_hunt, "playEntranceSequence", false);
            _combat = Object.FindFirstObjectByType<CombatRunController>();
            _spawner = Object.FindFirstObjectByType<MonsterSpawner>();
            _result = Object.FindFirstObjectByType<BattleResultPresentation>();
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            _hunt.BeginBossStage(2);
            Assert.That(_combat.IsRunActive, Is.False);
            _hunt.BeginBossRun();
            _combat.PauseRun();
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.01"));
            var restored = Get<TraitScreenController>(_hunt, "progressionController");
            Assert.That(restored.GetResearchRank(tornadoPlacement), Is.EqualTo(1));
            Assert.That(_combat.CaptureSkillBalanceSettings().Single(x => x.SkillId == TornadoSkillController.SkillId).Enabled, Is.True);
            // Reloading the scene can emit Unity's informational no-audio-listener log.
            // The test runner still rejects unexpected errors and exceptions.
        }

        [UnityTest]
        public IEnumerator ResetBossProgressKeepsActiveAttemptOnSaveFailureAndAbortsItAfterSuccessfulRetry()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            _hunt.BeginBossRun();
            KillBoss();
            _hunt.ContinueFromResult();
            _combat.PauseRun();
            RunId run = _combat.CurrentRunId;
            string saved = PlayerPrefs.GetString(ProfileKey);
            PlayerPrefs.SetString(ProfileKey, "{\"version\":999}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            LogAssert.Expect(LogType.Warning, "보스 진행도 초기화를 저장하지 못했습니다. 다시 시도해 주세요.");
            _hunt.ResetBossProgress();
            Assert.That(_hunt.HighestBossStageCleared, Is.EqualTo(1));
            Assert.That(Get<int>(_hunt, "_sessionHighestBossStage"), Is.EqualTo(1));
            Assert.That(_combat.IsRunActive, Is.True);
            Assert.That(_combat.CurrentRunId, Is.EqualTo(run));
            Assert.That(PlayerPrefs.GetString(ProfileKey), Is.EqualTo("{\"version\":999}"));
            PlayerPrefs.SetString(ProfileKey, saved);
            _hunt.ResetBossProgress();
            Assert.That(_combat.IsRunActive, Is.False);
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(_spawner.ActiveSpawnedCount, Is.Zero);
            Assert.That(Get<int>(_hunt, "_lastBossStage"), Is.Zero);
            Assert.That(Get<bool>(_hunt, "_lastRunWasBoss"), Is.False);
            Assert.That(PlayerPrefs.GetString(ProfileKey), Is.EqualTo(saved.Replace("\"highestBossStageCleared\":1", "\"highestBossStageCleared\":0")));
            _hunt.BeginBossRun();
            _combat.PauseRun();
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.01"));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ResetBossProgressSettlesPendingEarnedRewardsBeforeClearingTheStage()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            _hunt.BeginBossRun();
            object progression = Get<object>(_hunt, "progressionController");
            long garnet = Get<long>(progression, "_garnetBalance");
            PlayerPrefs.SetString(ProfileKey, "{\"version\":999}");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            LogAssert.Expect(LogType.Warning, $"Run '{_combat.CurrentRunId}' produced rewards, but progression settlement could not be saved.");
            KillBoss();
            RunResult pending = Get<RunResult>(_hunt, "_pendingRunSettlement");
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            LogAssert.Expect(LogType.Warning, $"Run '{pending.RunId}' produced rewards, but progression settlement could not be saved.");
            LogAssert.Expect(LogType.Warning, "보스 진행도 초기화를 저장하지 못했습니다. 다시 시도해 주세요.");
            _hunt.ResetBossProgress();
            Assert.That(Get<RunResult>(_hunt, "_pendingRunSettlement").RunId, Is.EqualTo(pending.RunId));
            Assert.That(Get<long>(progression, "_garnetBalance"), Is.EqualTo(garnet));
            PlayerPrefs.DeleteKey(ProfileKey);
            _hunt.ResetBossProgress();
            Assert.That(Get<RunResult>(_hunt, "_pendingRunSettlement").RunId.IsValid, Is.False);
            Assert.That(Get<long>(progression, "_garnetBalance"), Is.EqualTo(garnet + pending.GarnetEarned));
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Contain("\"highestBossStageCleared\":0"));
            _hunt.BeginBossRun();
            _combat.PauseRun();
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.01"));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator VictoryCannotRestartOrPayForAnAlreadyClearedStage()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            _hunt.BeginBossRun();
            KillBoss();
            yield return Ready();
            var progress = Get<TraitScreenController>(_hunt, "progressionController");
            Assert.That(_result.GetComponentsInChildren<Button>(true).Any(b => b.name == "RepeatBoss"), Is.False);
            var medalRow = Get<RectTransform>(_result, "rewardRows").Find("Reward_boss_point");
            Assert.That(medalRow.gameObject.activeInHierarchy, Is.True);
            Assert.That(medalRow.GetSiblingIndex(), Is.Zero);
            Assert.That(medalRow.Find("Amount").GetComponent<TMP_Text>().text, Is.EqualTo("+1"));
            Assert.That(medalRow.GetComponentInChildren<Image>().sprite.name, Is.EqualTo("UI_Rewards_Badge_01_Gold"));
            Assert.That(medalRow.GetComponentsInChildren<TMP_Text>().Select(t => t.text), Does.Contain("보스 포인트"));
            long wallet = progress.GetResearchGemstoneBalance(0);
            _hunt.ReplayLastRun();
            _hunt.BeginBossStage(1);
            Assert.That(_combat.IsRunActive, Is.False);
            var request = new RunRequest(RunId.Create(), 1, 1, RunMode.Boss, "boss.01", 42, 30, 1);
            var duplicate = new RunResult(request, RunEndReason.BossDefeated, RunSettlementPolicy.Eligible, 10, 1, 100, 1);
            Assert.That(progress.GrantBossClear(duplicate), Is.False);
            Assert.That(progress.GetResearchGemstoneBalance(0), Is.EqualTo(wallet));
            Assert.That(progress.BossPoints, Is.EqualTo(1));
            Assert.That(_hunt.HighestBossStageCleared, Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Contain("\"unlockedBossTier\":1"));

            _hunt.ResetBossProgress();
            _hunt.BeginBossRun();
            KillBoss();
            yield return Ready();
            Assert.That(progress.BossPoints, Is.EqualTo(1));
            Assert.That(progress.GetResearchGemstoneBalance(0), Is.EqualTo(wallet));
            Assert.That(medalRow.gameObject.activeInHierarchy, Is.False);
        }

        [UnityTest]
        public IEnumerator SaveFailureRollsBackPayoutAndNextActionRetriesTheSameReceipt()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            _hunt.BeginBossRun();
            long initialGarnet = Get<long>(Get<object>(_hunt, "progressionController"), "_garnetBalance");
            PlayerPrefs.SetString(ProfileKey, "{\"version\":999}");
            KillBoss();
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(Get<int>(Get<object>(_hunt, "progressionController"), "unlockedBossTier"), Is.Zero);
            _hunt.ReturnToResearch();
            Assert.That(Object.FindFirstObjectByType<AppUiRootController>().CurrentScreen, Is.EqualTo(UiScreenId.Combat),
                "Navigation must wait for the pending payout to be saved.");
            Assert.That(PlayerPrefs.GetString(ProfileKey), Is.EqualTo("{\"version\":999}"));
            PlayerPrefs.DeleteKey(ProfileKey);
            _hunt.ContinueFromResult();
            Assert.That(_hunt.HighestBossStageCleared, Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Contain("\"unlockedBossTier\":1"));
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.02"));
            Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Contain("\"garnetBalance\":" + (initialGarnet + 900)));
            yield return null;
        }

        [UnityTest]
        public IEnumerator FlameFinishesStageTwoAndResultCanStartStageThree()
        {
            Set(_combat.PlayerCombatStatsRuntime.GetComponent<PlayerCombatStatsDefaults>(), "criticalChancePercent", 0f);
            var flame = _combat.GetComponentInChildren<FlameExhaustSkillController>(true);
            foreach (MonoBehaviour skill in _combat.GetComponentsInChildren<MonoBehaviour>(true))
                if (skill is IRunSkillController)
                {
                    skill.enabled = skill == flame;
                    Set(skill, "editorSkillAcquired", skill == flame);
                }
            Set(_hunt, "_sessionHighestBossStage", 1);
            _hunt.BeginBossStage(2);
            _combat.ResumeRun();
            MonsterCombatTarget boss = _spawner.BossTarget;
            RunId runId = _combat.CurrentRunId;
            Assert.That(_combat.TryApplySkillDamage(runId, boss, boss.CurrentHealth - 1), Is.True);
            Assert.That(boss.CurrentHealth, Is.EqualTo(1));
            Physics2D.SyncTransforms();
            CircleCollider2D cursor = Get<CircleCollider2D>(flame, "sourceCursorHitArea");
            Assert.That(boss.TryGetHitEffectBounds(out Bounds bounds), Is.True);
            // The editor pointer can start outside the field. Cast at the boss's real spawn position.
            cursor.transform.position += bounds.center - cursor.bounds.center;
            Assert.That(_combat.Battlefield.Contains(cursor.transform.position), Is.True);
            _combat.AdvanceTime(2f);
            Physics2D.SyncTransforms();
            typeof(FlameExhaustSkillController).GetMethod("LateUpdate",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(flame, null);
            Assert.That(_combat.IsRunActive, Is.False);
            Assert.That(_hunt.HighestBossStageCleared, Is.EqualTo(2));
            Assert.That(flame.ActiveProjectileCount, Is.Zero);
            Assert.That(flame.ActiveHitEffectCount, Is.Zero);
            yield return Ready();
            Assert.That(Get<TMP_Text>(_result, "title").text, Does.Contain("토벌 성공"));
            Get<Button>(_result, "retryButton").onClick.Invoke();
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.03"));
            Assert.That(_combat.IsRunActive, Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        private void KillBoss()
        {
            _combat.ResumeRun();
            MonsterCombatTarget boss = _spawner.BossTarget;
            Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, boss, boss.MaxHealth), Is.True);
        }

        private void CompleteInterveningField()
        {
            Assert.That(_hunt.RequiresFieldBeforeBoss, Is.True);
#if UNITY_EDITOR
            // These visual tests disconnect the player roster. Supply an authored field instead.
            var stage = UnityEditor.AssetDatabase.LoadAssetAtPath<CombatStageDefinition>(
                "Assets/CursorHunter/App/Stages/Stage01.asset");
            Assert.That(stage, Is.Not.Null);
            Set(_hunt, "defaultStage", stage);
#endif
            _hunt.ContinueFromResult();
            FinishField();
        }

        private void FinishField()
        {
            Assert.That(_combat.IsRunActive, Is.True);
            Assert.That(_combat.IsBossRun, Is.False);
            _combat.ResumeRun();
            _combat.AdvanceTime(30f);
            Assert.That(_combat.IsRunActive, Is.False);
            Assert.That(_hunt.RequiresFieldBeforeBoss, Is.False);
        }

        [UnityTest]
        public IEnumerator PurchasedPlayerStatsAndAcquiredSkillsMatchBetweenNormalAndBossCombat()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            ProgressionCombatSnapshot before = PlayerSnapshot();
            MasterResearchInMemory();
            foreach (MonoBehaviour skill in _combat.GetComponentsInChildren<MonoBehaviour>(true))
                if (skill is IRunSkillController) Set(skill, "editorSkillAcquired", false);
            _hunt.BeginPrototypeRun();
            _combat.PauseRun();
            CombatSnapshot normal = _combat.CombatSnapshot;
            Assert.That(normal.AttackPower, Is.GreaterThan(before.Combat.AttackPower));
            Assert.That(normal.RangeMultiplier, Is.GreaterThan(before.Combat.RangeMultiplier));
            Assert.That(normal.BossDamageMultiplier, Is.GreaterThan(before.Combat.BossDamageMultiplier));
            string[] skills = CapturePurchasedSkills();
            _hunt.ReturnToMainMenu();
            _hunt.BeginBossRun();
            _combat.PauseRun();
            Assert.That(_combat.IsBossRun, Is.True);
            Assert.That(_combat.DurationSeconds, Is.EqualTo(30));
            Assert.That(_combat.CombatSnapshot, Is.EqualTo(normal));
            Assert.That(CapturePurchasedSkills(), Is.EqualTo(skills), "Purchased skill upgrades must match normal combat.");
            Assert.That(_hunt.IsCombatBalanceTestActive, Is.False);
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BossBalanceUsesFreshPurchasesAndLiveEnemyEditsKeepPlayerSkillsAndDiscardRewards()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            CombatBalanceSettings settings = _hunt.CaptureCombatBalanceSettings();
            Assert.That(settings.UsePlayerProgression, Is.True, "Enemy tuning must preserve purchases by default.");
            settings.AttackPower = 1;
            foreach (var skill in settings.Skills) skill.Enabled = true;
            settings.Bosses.Find(value => value.BossId == "boss.20").MaxHealth = 10000000;
            Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out string error), Is.True, error);
            ProgressionCombatSnapshot locked = PlayerSnapshot();
            _hunt.BeginBossStage(20);
            _combat.PauseRun();
            foreach (SkillBalanceSettings skill in _combat.CaptureSkillBalanceSettings())
                Assert.That(skill.Enabled, Is.EqualTo(locked.Skills.Single(value => value.SkillId == skill.SkillId).Unlocked),
                    "The balance window must not unlock unpurchased skills: " + skill.SkillId);
            _hunt.ReturnToMainMenu();

            // The retained editor draft predates these purchases and must not freeze player values.
            MasterResearchInMemory();
            ProgressionCombatSnapshot purchased = PlayerSnapshot();
            foreach (var skill in settings.Skills) skill.Enabled = false;
            Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out error), Is.True, error);
            string profile = PlayerPrefs.GetString(ProfileKey, "missing");
            _hunt.BeginBossStage(20);
            _combat.PauseRun();
            Assert.That(_combat.CombatSnapshot, Is.EqualTo(purchased.Combat));
            Assert.That(_combat.DurationSeconds, Is.EqualTo(30));
            Assert.That(_hunt.IsCombatBalanceTestActive, Is.True);
            string[] skillValues = CapturePurchasedSkills();
            RunId run = _combat.CurrentRunId;
            float elapsed = _combat.ElapsedSeconds;
            MonsterCombatTarget boss = _spawner.BossTarget;
            settings.Bosses.Find(value => value.BossId == "boss.20").MaxHealth = 20000000;
            Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out error), Is.True, error);
            Assert.That(_spawner.BossTarget, Is.SameAs(boss));
            Assert.That(boss.MaxHealth, Is.EqualTo(20000000));
            Assert.That(_combat.CurrentRunId, Is.EqualTo(run));
            Assert.That(_combat.ElapsedSeconds, Is.EqualTo(elapsed));
            Assert.That(_combat.CombatSnapshot, Is.EqualTo(purchased.Combat));
            Assert.That(CapturePurchasedSkills(), Is.EqualTo(skillValues));

            RunResult completed = default;
            Get<RunCoordinator>(_hunt, "_runCoordinator").Completed += value => completed = value;
            KillBoss();
            Assert.That(completed.BossDefeated, Is.True);
            Assert.That(completed.SettlementPolicy, Is.EqualTo(RunSettlementPolicy.Discard));
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(PlayerPrefs.GetString(ProfileKey, "missing"), Is.EqualTo(profile));
            yield return Ready();
            Assert.That(PlayerPrefs.GetString(ProfileKey, "missing"), Is.EqualTo(profile));
            LogAssert.NoUnexpectedReceived();
        }

        private ProgressionCombatSnapshot PlayerSnapshot()
        {
            object progression = Get<object>(_hunt, "progressionController");
            progression.GetType().GetMethod("SetCursorCombatStatDefaults").Invoke(progression,
                new object[] { _combat.PlayerCombatStatsRuntime.Defaults });
            return (ProgressionCombatSnapshot)progression.GetType().GetMethod("CreateCombatSnapshot").Invoke(progression, null);
        }

        private void MasterResearchInMemory()
        {
            PlayerSnapshot();
            var progression = Get<TraitScreenController>(_hunt, "progressionController");
            var map = Get<ResearchTestMap>(progression, "researchMap");
            var ranks = Get<Dictionary<string, int>>(progression, "_researchRanks");
            foreach (var node in map.nodes)
                ranks[node.placementId] = node.rank = node.definition.MaxRank;
            Assert.That(ranks.Count, Is.EqualTo(map.nodes.Length));
            Assert.That(PlayerSnapshot().Skills.Count(skill => skill.Unlocked), Is.EqualTo(6));
        }

        private string[] CapturePurchasedSkills()
        {
            var skills = _combat.CaptureSkillBalanceSettings();
            Assert.That(skills.Count, Is.EqualTo(6));
            foreach (SkillBalanceSettings skill in skills)
                Assert.That(skill.Enabled, Is.True, "Mastered research must enable " + skill.SkillId);
            return skills.Select(JsonUtility.ToJson).ToArray();
        }

        [UnityTest]
        public IEnumerator LiveBossBalancePreservesRunAndHealthRatioWithoutUnlockingOrPaying()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            var normalRoster = _hunt.CaptureCombatBalanceSettings().Monsters
                .Where(value => value.Enabled).Select(value => value.MonsterId).ToArray();
            _hunt.BeginBossRun();
            _combat.PauseRun();
            string profile = PlayerPrefs.GetString(ProfileKey, "missing");
            MonsterCombatTarget boss = _spawner.BossTarget;
            RunId run = _combat.CurrentRunId;
            float elapsed = _combat.ElapsedSeconds;
            CombatBalanceSettings settings = _hunt.CaptureCombatBalanceSettings();
            settings.UsePlayerProgression = false;
            Assert.That(settings.Monsters.Where(value => value.Enabled).Select(value => value.MonsterId),
                Is.EquivalentTo(normalRoster), "Entering a boss battle must preserve the normal roster.");
            settings.AttackPower = 123;
            settings.CriticalChancePercent = 0;
            settings.BossDamageMultiplier = 2;
            settings.DurationSeconds = 17;
            foreach (var skill in settings.Skills) skill.Enabled = false;
            settings.Bosses.Find(value => value.BossId == "boss.01").MaxHealth = 1000;
            settings.Bosses.Find(value => value.BossId == "boss.02").MaxHealth = 4000;
            Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out string error), Is.True, error);
            Assert.That(_hunt.IsCombatBalanceTestActive, Is.True);
            Assert.That(_combat.DurationSeconds, Is.EqualTo(30));
            Assert.That(_combat.CurrentRunId, Is.EqualTo(run));
            Assert.That(_combat.ElapsedSeconds, Is.EqualTo(elapsed));
            Assert.That(_combat.CombatSnapshot.AttackPower, Is.EqualTo(123));
            Assert.That(_combat.CombatSnapshot.BossDamageMultiplier, Is.EqualTo(2));
            Assert.That(boss.MaxHealth, Is.EqualTo(1000));
            _combat.ResumeRun();
            Assert.That(_combat.TryApplySkillDamage(run, boss, 100), Is.True);
            _combat.PauseRun();
            long remaining = boss.CurrentHealth;
            settings.Bosses[0].MaxHealth = 2000;
            settings.Bosses[0].MoveSpeed = 1.25f;
            Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out error), Is.True, error);
            Assert.That(_spawner.BossTarget, Is.SameAs(boss));
            Assert.That(boss.CurrentHealth, Is.EqualTo(remaining * 2));
            Assert.That(_spawner.CurrentSpawnPlan.Entries[0].Snapshot.MoveSpeed, Is.EqualTo(1.25f));
            Assert.That(_spawner.CurrentSpawnPlan.GlobalAliveLimit, Is.EqualTo(1));
            Assert.That(_spawner.ActiveSpawnedCount, Is.EqualTo(1));
            CombatBalanceSettings invalid = settings.Clone();
            invalid.AttackPower = 999;
            invalid.Bosses[19].MaxHealth = 0;
            Assert.That(_hunt.TrySetCombatBalanceSettings(invalid, out _), Is.False);
            Assert.That(_combat.CombatSnapshot.AttackPower, Is.EqualTo(123));
            Assert.That(boss.CurrentHealth, Is.EqualTo(remaining * 2));
            yield return null;
            Assert.That(Slider().value, Is.EqualTo((float)remaining / 1000).Within(.001));
            Assert.That(Slider().GetComponentsInChildren<TMP_Text>(true).Single(x => x.name == "Text_Value").text,
                Does.EndWith(" / 2k"));

            RunResult completed = default;
            Get<RunCoordinator>(_hunt, "_runCoordinator").Completed += value => completed = value;
            KillBoss();
            Assert.That(completed.BossDefeated, Is.True);
            Assert.That(completed.SettlementPolicy, Is.EqualTo(RunSettlementPolicy.Discard));
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(Get<int>(_hunt, "_sessionHighestBossStage"), Is.Zero);
            Assert.That(PlayerPrefs.GetString(ProfileKey, "missing"), Is.EqualTo(profile));
            var collection = Object.FindFirstObjectByType<GemstoneCollectionController>();
            Assert.That(collection.ActiveCount, Is.InRange(100, 128), "Balance tests must show the boss loot burst without paying it.");
            Assert.That(collection.IsFinishing, Is.True);
            Assert.That(_result.IsVisible, Is.False, "The result must wait until the test loot is collected.");
            if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_BALANCE_CAPTURE") == "1")
            {
                yield return new WaitForSecondsRealtime(.25f);
                yield return Capture("/tmp/cursor-hunter-boss-balance-loot.png");
            }
            yield return Ready();
            foreach (ResourceRewardSnapshot reward in completed.Rewards)
                Assert.That(collection.Shown(reward.CurrencyId), Is.EqualTo(reward.Amount));
            Assert.That(PlayerPrefs.GetString(ProfileKey, "missing"), Is.EqualTo(profile));
            Get<Button>(_result, "retryButton").onClick.Invoke();
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.02"));
            Assert.That(_spawner.BossTarget.MaxHealth, Is.EqualTo(4000));
            Assert.That(_combat.CombatSnapshot.AttackPower, Is.EqualTo(123));
            Assert.That(_hunt.IsCombatBalanceTestActive, Is.True);
            _hunt.ClearCombatBalanceSettings();
            Assert.That(_combat.IsRunActive, Is.False);
            Assert.That(Slider().gameObject.activeSelf, Is.False);
            Assert.That(PlayerPrefs.GetString(ProfileKey, "missing"), Is.EqualTo(profile));
        }

        [UnityTest]
        public IEnumerator PreparedBalanceCanTestAnyBossAndRetainsNormalSettingsWithProgressionConnected()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            CombatBalanceSettings settings = _hunt.CaptureCombatBalanceSettings();
            settings.UsePlayerProgression = false;
            settings.AttackPower = 77;
            settings.DurationSeconds = 17;
            settings.GlobalAliveLimit = 33;
            settings.PerMonsterAliveLimit = 7;
            foreach (var skill in settings.Skills) skill.Enabled = false;
            foreach (var monster in settings.Monsters) monster.Enabled = monster.MonsterId == "monster.01";
            settings.Monsters.Find(value => value.MonsterId == "monster.01").MaxHealth = 99;
            settings.Bosses.Find(value => value.BossId == "boss.20").MaxHealth = 9999;
            Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out string error), Is.True, error);
            _hunt.BeginBossStage(20);
            Assert.That(_hunt.IsCombatBalanceTestActive, Is.True);
            Assert.That(_spawner.BossTarget.MaxHealth, Is.EqualTo(9999));
            Assert.That(_combat.DurationSeconds, Is.EqualTo(30));
            Assert.That(_combat.CombatSnapshot.AttackPower, Is.EqualTo(77));
            CombatBalanceSettings captured = _hunt.AppliedCombatBalanceSettings;
            Assert.That(captured.DurationSeconds, Is.EqualTo(17));
            Assert.That(captured.GlobalAliveLimit, Is.EqualTo(33));
            Assert.That(captured.PerMonsterAliveLimit, Is.EqualTo(7));
            Assert.That(captured.Monsters.Find(value => value.MonsterId == "monster.01").MaxHealth, Is.EqualTo(99));
            _hunt.ReturnToMainMenu();
            _hunt.BeginPrototypeRun();
            Assert.That(_hunt.IsCombatBalanceTestActive, Is.True);
            Assert.That(_combat.IsBossRun, Is.False);
            Assert.That(_combat.DurationSeconds, Is.EqualTo(17));
            Assert.That(_combat.CombatSnapshot.AttackPower, Is.EqualTo(77));
            Assert.That(_spawner.CurrentSpawnPlan.GlobalAliveLimit, Is.EqualTo(33));
            Assert.That(_spawner.CurrentSpawnPlan.Entries.First(value => value.Snapshot.MonsterId == "monster.01").Snapshot.MaxHealth,
                Is.EqualTo(99));
            Assert.That(_hunt.AppliedCombatBalanceSettings.Bosses.Find(value => value.BossId == "boss.20").MaxHealth,
                Is.EqualTo(9999));
            _hunt.ClearCombatBalanceSettings();
            _hunt.BeginBossStage(20);
            Assert.That(_combat.IsRunActive, Is.False, "Clearing test overrides restores the actual boss lock.");
            _hunt.BeginBossRun();
            Assert.That(_hunt.IsCombatBalanceTestActive, Is.False);
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.01"));
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AllTwentyBossVisualsSpawnShowTheirTitlesAnimateAndTakeDamage()
        {
            foreach (MonoBehaviour skill in _combat.GetComponentsInChildren<MonoBehaviour>(true))
                if (skill is IRunSkillController) skill.enabled = false;
            for (int stage = 1; stage <= 20; stage++)
            {
                _hunt.BeginBossStage(stage);
                _combat.ResumeRun();
                MonsterCombatTarget target = _spawner.BossTarget;
                BossDefinition boss = Resources.Load<BossDefinition>($"BossDefinitions/Boss{stage:00}");
                Assert.That(target, Is.Not.Null, $"Stage {stage}");
                Assert.That(target.MonsterId, Is.EqualTo($"boss.{stage:00}"));
                target.GetComponent<MonsterSpawnPresentation>().Advance(MonsterSpawnPresentation.PopupSeconds);
                var visual = target.transform.Find("VisualRoot/SpawnPopup").GetChild(0);
                Assert.That(visual.name, Is.EqualTo(boss.VisualPrefab.name));
                var animator = visual.GetComponentInChildren<Animator>();
                if (stage == 20) Assert.That(visual.GetComponent<DragonRaidVisual>(), Is.Not.Null);
                else foreach (string state in new[] { "Idle", "Walk", "Hit", "Dead" })
                    Assert.That(animator.HasState(0, Animator.StringToHash(state)), Is.True, $"{stage}: {state}");
                yield return null;
                Assert.That(target.TryGetHitEffectBounds(out Bounds bounds), Is.True);
                Assert.That(bounds.size.x, Is.GreaterThan(0.1f));
                Assert.That(bounds.size.y, Is.GreaterThan(0.1f));
                if (stage == 20) Assert.That(visual.GetComponentInChildren<MeshRenderer>().bounds.size.x, Is.GreaterThan(.1f));
                else Assert.That(visual.GetComponentsInChildren<SpriteRenderer>().Any(x => x.enabled && x.sprite != null), Is.True);
                TMP_Text title = Slider().GetComponentsInChildren<TMP_Text>(true).Single(x => x.name == "Text_Title");
                Assert.That(title.text, Is.EqualTo(boss.DefaultDisplayName));
                if (Environment.GetEnvironmentVariable("CURSOR_HUNTER_BOSS_ROSTER_CAPTURE") == "1")
                {
                    target.transform.position = Vector3.zero;
                    _combat.PauseRun();
                    yield return Capture($"/tmp/cursor-hunter-boss-stage-{stage:00}.png");
                }
                _combat.ResumeRun();
                long health = target.CurrentHealth;
                Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, target, 1), Is.True);
                Assert.That(target.CurrentHealth, Is.LessThan(health), "Critical hits may increase the requested damage.");
                KillBoss();
                Assert.That(_hunt.HighestBossStageCleared, Is.EqualTo(stage));
                Assert.That(_combat.IsRunActive, Is.False);
                if (stage == 16) CompleteInterveningField();
            }
            yield return Ready();
            LogAssert.NoUnexpectedReceived();
        }
        [UnityTest]
        public IEnumerator RetireButtonKeepsNormalCurrencyRelicAndUncollectedLootExactlyOnce()
        {
            Button retire = RetireButton();
            Assert.That(retire.interactable, Is.False);
            BeginPlayerNormalRunWithRelicDrop();
            RunId run = _combat.CurrentRunId;
            long earned = _combat.GarnetEarned;
            object progression = Get<object>(_hunt, "progressionController");
            long before = Get<long>(progression, "_garnetBalance");
            int terminals = 0;
            Get<RunCoordinator>(_hunt, "_runCoordinator").Aborted += value => terminals++;
            retire.onClick.Invoke();
            retire.onClick.Invoke();
            _hunt.EndPrototypeRun();
            RunResult result = Get<RunResult>(_result, "_currentResult");
            Assert.That(terminals, Is.EqualTo(1));
            Assert.That(result.RunId, Is.EqualTo(run));
            Assert.That(result.EndReason, Is.EqualTo(RunEndReason.UserExit));
            Assert.That(result.SettlementPolicy, Is.EqualTo(RunSettlementPolicy.Eligible));
            Assert.That(result.GarnetEarned, Is.EqualTo(earned).And.GreaterThan(0));
            CollectionAssert.Contains(result.RelicAwards, "relic.red_potion");
            Assert.That(Get<long>(progression, "_garnetBalance"), Is.EqualTo(before + earned));
            Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Contain("relic.red_potion"));
            Assert.That(_combat.IsRunActive, Is.False);
            Assert.That(_spawner.ActiveSpawnedCount, Is.Zero);
            Assert.That(retire.interactable, Is.False);
            Assert.That(Get<TMP_Text>(_result, "timeOutTitle").text, Is.EqualTo("중도 포기"));
            Assert.That(Object.FindFirstObjectByType<AppUiRootController>().CurrentScreen, Is.EqualTo(UiScreenId.Combat));
            yield return ConfirmRelicDiscovery();
            yield return Ready();
            var collection = Object.FindFirstObjectByType<GemstoneCollectionController>();
            foreach (ResourceRewardSnapshot reward in result.Rewards)
                Assert.That(collection.Shown(reward.CurrencyId), Is.EqualTo(reward.Amount));
            Assert.That(Get<TMP_Text>(_result, "title").text, Is.EqualTo("사냥 중도 포기"));
            Assert.That(collection.IsFinishing, Is.False);
            Assert.That(Get<long>(progression, "_garnetBalance"), Is.EqualTo(before + earned));
            Get<Button>(_result, "retryButton").onClick.Invoke();
            Assert.That(_combat.IsRunActive, Is.True);
            Assert.That(_combat.CurrentRunId, Is.Not.EqualTo(run));
            Assert.That(retire.interactable, Is.True);
            Assert.That(_result.IsVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator MasteredResearchAndLuckyDiceSpawnNoPetAfterReloadInNormalAndBossBattles()
        {
            var progress = Get<TraitScreenController>(_hunt, "progressionController");
            PlayerSnapshot();
            var map = Get<ResearchTestMap>(progress, "researchMap");
            var ranks = Get<Dictionary<string, int>>(progress, "_researchRanks");
            foreach (var node in map.nodes)
                ranks[node.placementId] = node.rank = node.definition.MaxRank;
            Get<HashSet<string>>(progress, "_purchased").Add(SkillStatUpgrade.LegacyPetId);
            Assert.That(progress.GrantRunRewards(null, new[] { RelicInformation.LuckyDiceId }), Is.True);
            Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Contain(SkillStatUpgrade.LegacyPetId));

#if UNITY_EDITOR
            yield return SceneManager.UnloadSceneAsync(_scene);
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            _hunt = Object.FindFirstObjectByType<HuntManager>();
            _combat = Object.FindFirstObjectByType<CombatRunController>();
#endif
            Set(_hunt, "connectTraitScreenToCombat", true);
            Set(_hunt, "playEntranceSequence", false);
            var snapshot = PlayerSnapshot();
            Assert.That(snapshot.Skills.Count, Is.EqualTo(6));
            Assert.That(snapshot.Skills.All(skill => skill.Unlocked), Is.True);
            foreach (bool boss in new[] { false, true })
            {
                if (boss) _hunt.BeginBossRun(); else _hunt.BeginPrototypeRun();
                Assert.That(_combat.IsRunning, Is.True);
                Assert.That(_combat.IsBossRun, Is.EqualTo(boss));
                Assert.That(_combat.RelicSnapshots.Any(relic => relic.RelicId == RelicInformation.LuckyDiceId && relic.Owned), Is.True);
                if (boss) Assert.That(_combat.RolledLuckyDiceEffect, Is.EqualTo(LuckyDiceEffect.None));
                else CollectionAssert.Contains(new[] { LuckyDiceEffect.Experience, LuckyDiceEffect.MonsterHealth }, _combat.RolledLuckyDiceEffect);
                yield return null;
                var controllers = _combat.GetComponentsInChildren<MonoBehaviour>(true).OfType<IRunSkillController>().ToArray();
                Assert.That(controllers.Select(skill => skill.Id), Is.EquivalentTo(snapshot.Skills.Select(skill => skill.SkillId)));
                foreach (var skill in controllers) Assert.That(Get<bool>(skill, "_configured"), Is.True, skill.Id);
                Assert.That(Object.FindFirstObjectByType<PetSkillController>(), Is.Null);
                Assert.That(_combat.GetComponentsInChildren<PetSkillController>(true), Is.Empty);
                _hunt.ReturnToMainMenu();
            }
        }

        [UnityTest]
        public IEnumerator ResearchHiveSpawnsWithTheSameArtworkInEveryCombatPose()
        {
            var progress = Get<TraitScreenController>(_hunt, "progressionController");
            var hiveNodes = Get<ResearchTestMap>(progress, "researchMap").nodes
                .Where(node => node.definition.gameplay.targetId == "monster.07").ToArray();
            var unlock = hiveNodes.Single(node => node.definition.gameplay.IsDedicatedMonsterUnlock);
            var sprite = unlock.definition.icon;
            Assert.That(sprite.name, Is.EqualTo("Beehive"));
            foreach (var node in hiveNodes)
            {
                Assert.That(node.definition.icon, Is.SameAs(sprite));
                Assert.That(node.icon.sprite, Is.SameAs(sprite));
            }

            Get<Dictionary<string, int>>(progress, "_researchRanks")[unlock.placementId] = 1;
            Set(_hunt, "connectTraitScreenToCombat", true);
            _hunt.BeginPrototypeRun();
            var hive = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .First(target => target.IsActive && target.MonsterId == "monster.07");
            var animator = hive.GetComponentInChildren<Animator>();
            foreach (string state in new[] { "Idle", "Walk", "Attack", "Hit", "Dead" })
            {
                int hash = Animator.StringToHash("Base Layer." + state);
                Assert.That(animator.HasState(0, hash), Is.True, state);
                animator.Play(hash, 0, 0.35f);
                animator.Update(0f);
                var visible = animator.GetComponentsInChildren<SpriteRenderer>()
                    .Where(renderer => renderer.enabled && renderer.name != "Shadow").ToArray();
                Assert.That(visible, Is.Not.Empty, state);
                Assert.That(visible.All(renderer => renderer.sprite == sprite), Is.True, state);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PreviouslyAcquiredRelicSkipsDiscoveryAndAllOwnedStaysEmptyAfterReload()
        {
            BeginPlayerNormalRunWithRelicDrop();
            var progress = Get<TraitScreenController>(_hunt, "progressionController");
            // The carrier has been killed, but another award reaches the profile before settlement.
            var allIds = progress.RelicCatalog.Entries.Select(entry => entry.Id).ToArray();
            Assert.That(progress.GrantRunRewards(null, allIds), Is.True);
            Assert.That(progress.MarkRelicSeen("relic.red_potion"), Is.True);
            _hunt.EndPrototypeRun();
            Assert.That(Get<RunResult>(_result, "_currentResult").RelicAwards, Does.Contain("relic.red_potion"));
            yield return Ready();
            Assert.That(Get<GameObject>(_result, "_relicDiscoveryOverlay"), Is.Null);
            Assert.That(progress.TryGetRelicView("relic.red_potion", out var red) && !red.IsNew, Is.True);
            Assert.That(TraitProgressionStore.TryLoad(out var saved), Is.True);
            CollectionAssert.AreEquivalent(allIds, saved.ownedRelicIds);

#if UNITY_EDITOR
            yield return SceneManager.UnloadSceneAsync(_scene);
            _scene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
            _hunt = Object.FindFirstObjectByType<HuntManager>();
            _combat = Object.FindFirstObjectByType<CombatRunController>();
            Set(_hunt, "playEntranceSequence", false);
#endif
            foreach (bool boss in new[] { false, true })
            {
                if (boss) _hunt.BeginBossRun(); else _hunt.BeginPrototypeRun();
                Assert.That(_combat.RelicSnapshots.Count(relic => relic.Owned), Is.EqualTo(20));
                // Force a stale guaranteed red-potion roll without changing the actual profile.
                var stale = _combat.RelicSnapshots.Select(relic => new RelicCombatSnapshot(
                    relic.RelicId, false, relic.RelicId == "relic.red_potion" ? 100f : float.Epsilon,
                    relic.EffectId, relic.EffectValue, relic.EffectValue2)).ToArray();
                Assert.That(_combat.ConfigureRelics(stale, _combat.RelicDropRules), Is.True);
                var target = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                    .First(t => t.RunId == _combat.CurrentRunId && t.IsActive);
                AssignSpawnRelic(target);
                Assert.That(target.CarriedRelicId, Is.Null);
                Assert.That(target.GetComponentsInChildren<SpriteRenderer>().Any(r => r.name == "CarriedRelic"), Is.False);
                _hunt.ReturnToMainMenu();
            }
        }

        [UnityTest]
        public IEnumerator NormalRunSettlesOnlyTheFirstRelicAfterAnotherGuaranteedDrop()
        {
            BeginPlayerNormalRunWithRelicDrop();
            RunId run = _combat.CurrentRunId;
            RelicCombatSnapshot[] relics = _combat.RelicSnapshots.Select(relic => new RelicCombatSnapshot(
                relic.RelicId, false,
                relic.RelicId == "relic.blue_potion" ? 100f : float.Epsilon,
                relic.EffectId, relic.EffectValue, relic.EffectValue2)).ToArray();
            Assert.That(_combat.ConfigureRelics(relics, new RelicDropRulesCombatSnapshot(
                1, "unownedOnly", "sumFixedChanceThenWeightedPick", true)), Is.True);

            var monsterObject = new GameObject("Guaranteed second relic monster");
            try
            {
                var target = monsterObject.AddComponent<MonsterCombatTarget>();
                target.Initialize(new SpawnSnapshot("monster.second_relic", "test.visual",
                    1L, 1f, 1, 10, 7L), run);
                AssignSpawnRelic(target);
                Assert.That(target.CarriedRelicId, Is.Null);
                long previousGarnet = _combat.GarnetEarned;
                Assert.That(_combat.TryApplySkillDamage(run, target, 1L), Is.True);
                Assert.That(_combat.GarnetEarned, Is.EqualTo(previousGarnet + 7L));

                _hunt.EndPrototypeRun();
                RunResult result = Get<RunResult>(_result, "_currentResult");
                Assert.That(result.RunId, Is.EqualTo(run));
                CollectionAssert.AreEqual(new[] { "relic.red_potion" }, result.RelicAwards);
                Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Contain("relic.red_potion"));
                Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Not.Contain("relic.blue_potion"));
            }
            finally
            {
                Object.Destroy(monsterObject);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator RetireButtonFromPausedBossShowsEmptyRetiredResultAndRetriesSameStage()
        {
            _hunt.BeginBossRun();
            RunId run = _combat.CurrentRunId;
            Assert.That(Get<RunCoordinator>(_hunt, "_runCoordinator").Pause(), Is.True);
            RetireButton().onClick.Invoke();
            RunResult result = Get<RunResult>(_result, "_currentResult");
            Assert.That(result.EndReason, Is.EqualTo(RunEndReason.UserExit));
            Assert.That(result.BossDefeated, Is.False);
            Assert.That(result.Rewards, Is.Empty);
            Assert.That(_hunt.HighestBossStageCleared, Is.Zero);
            Assert.That(_spawner.ActiveSpawnedCount, Is.Zero);
            Assert.That(_hunt.IsBossDeathPlaying, Is.False);
            yield return Ready();
            Assert.That(Get<TMP_Text>(_result, "emptyRewards").gameObject.activeSelf, Is.True);
            Assert.That(Get<TMP_Text>(_result, "title").text, Is.EqualTo("보스 1단계 · 중도 포기"));
            TMP_Text subtitle = Get<TMP_Text>(_result, "subtitle");
            Assert.That(subtitle.gameObject.activeSelf, Is.False);
            Assert.That(subtitle.text, Is.Empty);
            LocalizationCatalog.SetLanguage("en");
            Assert.That(Get<TMP_Text>(_result, "title").text, Is.EqualTo("Boss Stage 1 · Retired"));
            Assert.That(subtitle.gameObject.activeSelf, Is.False);
            Assert.That(subtitle.text, Is.Empty);
            LocalizationCatalog.SetLanguage("ko");
            Button retry = Get<Button>(_result, "retryButton");
            Assert.That(retry.GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo("같은 단계 재도전"));
            retry.onClick.Invoke();
            Assert.That(_combat.IsRunActive, Is.True);
            Assert.That(_combat.CurrentRunId, Is.Not.EqualTo(run));
            Assert.That(_spawner.BossTarget.MonsterId, Is.EqualTo("boss.01"));
            Assert.That(RetireButton().interactable, Is.True);
        }

        [UnityTest]
        public IEnumerator RetiredNormalPayoutSaveFailureKeepsResultAndRetriesCurrencyAndRelicTogether()
        {
            BeginPlayerNormalRunWithRelicDrop();
            RunId run = _combat.CurrentRunId;
            object progression = Get<object>(_hunt, "progressionController");
            long before = Get<long>(progression, "_garnetBalance");
            long earned = _combat.GarnetEarned;
            PlayerPrefs.SetString(ProfileKey, "{\"version\":999}");
            ExpectSettlementFailure(run);
            RetireButton().onClick.Invoke();
            Assert.That(Get<RunResult>(_hunt, "_pendingRunSettlement").RunId, Is.EqualTo(run));
            Assert.That(Get<long>(progression, "_garnetBalance"), Is.EqualTo(before));
            yield return ConfirmRelicDiscovery();
            yield return Ready();
            ExpectSettlementFailure(run);
            Get<Button>(_result, "upgradeButton").onClick.Invoke();
            Assert.That(_result.IsReady, Is.True);
            Assert.That(_result.IsVisible, Is.True);
            Assert.That(Get<TMP_Text>(_result, "subtitle").text, Does.Contain("재시도"));
            Assert.That(Get<CanvasGroup>(_result, "actions").interactable, Is.True);
            PlayerPrefs.DeleteKey(ProfileKey);
            Get<Button>(_result, "upgradeButton").onClick.Invoke();
            Assert.That(Get<RunResult>(_hunt, "_pendingRunSettlement").RunId.IsValid, Is.False);
            Assert.That(Get<long>(progression, "_garnetBalance"), Is.EqualTo(before + earned));
            Assert.That(PlayerPrefs.GetString(ProfileKey), Does.Contain("relic.red_potion"));
            Assert.That(Object.FindFirstObjectByType<AppUiRootController>().CurrentScreen, Is.EqualTo(UiScreenId.Trait));
            Assert.That(_hunt.TrySavePendingRunRewards(), Is.True);
            Assert.That(Get<long>(progression, "_garnetBalance"), Is.EqualTo(before + earned));
        }

        [UnityTest]
        public IEnumerator RetiredNormalBalanceTestStillRevealsEarnedAmountsWithoutSaving()
        {
            CombatBalanceSettings settings = _hunt.CaptureCombatBalanceSettings();
            settings.UsePlayerProgression = false;
            settings.AttackPower = 1;
            settings.CriticalChancePercent = 0;
            foreach (SkillBalanceSettings skill in settings.Skills) skill.Enabled = false;
            foreach (MonsterBalanceSettings monster in settings.Monsters)
            {
                monster.Enabled = monster.MonsterId == "monster.01";
                monster.MaxHealth = 10000;
                monster.GarnetReward = 43;
                monster.BonusDropCurrencyId = "gem.dragon";
                monster.BonusDropAmount = 48;
                monster.BonusDropChancePercent = 100;
            }
            Assert.That(_hunt.TrySetCombatBalanceSettings(settings, out string error), Is.True, error);
            _hunt.BeginPrototypeRun();
            Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId,
                Object.FindFirstObjectByType<MonsterCombatTarget>(), 1000000), Is.True);
            string saved = PlayerPrefs.GetString(ProfileKey);
            RetireButton().onClick.Invoke();
            RunResult result = Get<RunResult>(_result, "_currentResult");
            Assert.That(result.SettlementPolicy, Is.EqualTo(RunSettlementPolicy.Discard));
            Assert.That(BattleResultPresentation.GetEarned(result, "gem.garnet"), Is.EqualTo(43));
            Assert.That(BattleResultPresentation.GetEarned(result, "gem.dragon"), Is.EqualTo(48));
            yield return Ready();
            Assert.That(_result.IsVisible, Is.True);
            Assert.That(PlayerPrefs.GetString(ProfileKey), Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator RetirementAfterBossClearOrTimeoutDoesNotReplaceTheTerminalResult()
        {
            _hunt.BeginBossRun();
            KillBoss();
            RetireButton().onClick.Invoke();
            Assert.That(Get<RunResult>(_result, "_currentResult").EndReason, Is.EqualTo(RunEndReason.BossDefeated));
            _hunt.ResetPrototypeRun();
            BeginPlayerNormalRunWithRelicDrop();
            _combat.AdvanceTime(100);
            RetireButton().onClick.Invoke();
            Assert.That(Get<RunResult>(_result, "_currentResult").EndReason, Is.EqualTo(RunEndReason.TimeExpired));
            Assert.That(RetireButton().interactable, Is.False);
            yield return ConfirmRelicDiscovery();
            yield return Ready();
            Assert.That(Get<RunResult>(_result, "_currentResult").EndReason, Is.EqualTo(RunEndReason.TimeExpired));
        }

        private Button RetireButton()
        {
            Button button = Get<Button>(_hunt, "retireButton");
            Assert.That(button, Is.Not.Null, "RetireButton must be assigned in Main, without a runtime lookup.");
            Assert.That(button.name, Is.EqualTo("RetireButton"));
            Assert.That(button.onClick.GetPersistentEventCount(), Is.EqualTo(1));
            Assert.That(button.onClick.GetPersistentTarget(0), Is.EqualTo(_hunt));
            Assert.That(button.onClick.GetPersistentMethodName(0), Is.EqualTo(nameof(HuntManager.EndPrototypeRun)));
            return button;
        }

        private void BeginPlayerNormalRunWithRelicDrop()
        {
            Set(_hunt, "connectTraitScreenToCombat", true);
            Set(_hunt, "_ignoreFocusPauseForAutomatedPlayModeTest", true);
            PlayerSnapshot();
            object progression = Get<object>(_hunt, "progressionController");
            var purchased = Get<HashSet<string>>(progression, "_purchased");
            purchased.UnionWith(new[] { "stat.attack.01", "stat.radius.01", "stat.cooldown.01",
                "stat.critical.01", "stat.fieldDuration.01", "monster.01" });
            _hunt.BeginPrototypeRun();
            Assert.That(_combat.IsRunActive, Is.True);
            MonsterCombatTarget target = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .First(value => value.IsActive && value.RunId == _combat.CurrentRunId &&
                    (value.GarnetReward > 0 || value.BonusDropCurrencyId == "gem.garnet"));
            RelicCombatSnapshot[] relics = _combat.RelicSnapshots.Select(relic => new RelicCombatSnapshot(
                relic.RelicId, false, relic.RelicId == "relic.red_potion" ? 100f : float.Epsilon,
                relic.EffectId, relic.EffectValue, relic.EffectValue2)).ToArray();
            Assert.That(_combat.ConfigureRelics(relics, new RelicDropRulesCombatSnapshot(
                1, "unownedOnly", "sumFixedChanceThenWeightedPick", true)), Is.True);
            Set(_combat, "_relicCarrier", null);
            AssignSpawnRelic(target);
            Assert.That(target.CarriedRelicId, Is.EqualTo("relic.red_potion"));
            SpriteRenderer held = target.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(renderer => renderer.gameObject.name == "CarriedRelic");
            Assert.That(held.gameObject.activeInHierarchy && held.sprite != null, Is.True);
            Assert.That(_combat.TryApplySkillDamage(_combat.CurrentRunId, target, 1000000000), Is.True);
            Assert.That(RetireButton().interactable, Is.True);
        }

        private void AssignSpawnRelic(MonsterCombatTarget target)
        {
            // A 100% candidate weight still goes through the world's drop-rate multiplier.
            Set(_combat, "_relicRandom", new SeededRandom(1UL));
            typeof(CombatRunController).GetMethod("AssignSpawnRelic", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_combat, new object[] { target });
        }

        private static void ExpectSettlementFailure(RunId run)
        {
            LogAssert.Expect(LogType.Warning, "Trait progression changed in memory but could not be saved.");
            LogAssert.Expect(LogType.Warning, $"Run '{run}' produced rewards, but progression settlement could not be saved.");
        }

        private IEnumerator Ready()
        {
            float until = Time.realtimeSinceStartup + 6;
            while (!_result.IsReady && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(_result.IsReady, Is.True);
        }
        private IEnumerator ConfirmRelicDiscovery()
        {
            GameObject overlay = Get<GameObject>(_result, "overlay");
            float until = Time.realtimeSinceStartup + 6;
            Transform confirm = null;
            while (confirm == null && Time.realtimeSinceStartup < until)
            {
                confirm = overlay.transform.Find(
                    "RelicDiscoveryCelebration/RelicDiscoveryPanel/RelicDiscoveryConfirm");
                if (confirm == null) yield return null;
            }
            Assert.That(confirm, Is.Not.Null, "The relic discovery must appear before it can be confirmed.");
            confirm.GetComponent<Button>().onClick.Invoke();
        }
        private static IEnumerator Capture(string path)
        {
            Camera camera = Camera.main;
            Canvas canvas = Object.FindFirstObjectByType<PrototypeRunHud>().GetComponent<Canvas>();
            if (canvas == null) canvas = GameObject.Find("UICanvas").GetComponent<Canvas>();
            RenderMode mode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float distance = canvas.planeDistance;
            RenderTexture previous = camera.targetTexture;
            var target = new RenderTexture(1920, 1080, 24);
            try
            {
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
                camera.Render();
                RenderTexture oldActive = RenderTexture.active;
                RenderTexture.active = target;
                var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); image.Apply();
                RenderTexture.active = oldActive;
                System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
                Object.Destroy(image);
            }
            finally
            {
                camera.targetTexture = previous;
                canvas.renderMode = mode; canvas.worldCamera = oldCamera; canvas.planeDistance = distance;
                target.Release(); Object.Destroy(target);
            }
        }
        private static Slider Slider() => Object.FindObjectsByType<Slider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(x => x.name == "BossSlider");
        private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
