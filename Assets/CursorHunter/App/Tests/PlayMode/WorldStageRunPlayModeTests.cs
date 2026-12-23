using System.Collections;
using System.Collections.Generic;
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
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CursorHunter.App.Tests
{
    public sealed class WorldStageRunPlayModeTests
    {
        private static readonly (string id, float xp, float production, float gems, float hp, float pet, float skill)[] Worlds =
        {
            ("forest", 1f, 1f, 1f, 1f, 1f, 1f),
            ("desert", 1.1f, 1.1f, 1f, 1f, 1f, 1f),
            ("winter", 1.2f, 1.5f, 1.2f, 1f, 1f, 1f),
            ("beach", 1.3f, 2.5f, 1.3f, 1.1f, 1f, 1f),
            ("construction", 1.5f, 6f, 1.5f, 1.3f, 2f, 1f),
            ("space", 2f, 11f, 2f, 2f, 6f, 4f)
        };

        [UnityTest]
        public IEnumerator WorldDamageAndAllSixCurrenciesReachActualHitsAndSettlement()
        {
            var bonusCurrencies = new[] { "gem.topaz", "gem.amethyst", "gem.sapphire", "gem.diamond", "gem.dragon" };
            foreach (var world in Worlds)
            {
                var root = new GameObject("World reward and damage check");
                try
                {
                    var combat = root.AddComponent<CombatRunController>();
                    var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, "", 1, 15,
                        worldExperienceMultiplier: world.xp, worldGemstoneMultiplier: world.gems,
                        worldPetDamageMultiplier: world.pet, worldSkillDamageMultiplier: world.skill);
                    Assert.That(combat.PrepareRun(request, new CombatSnapshot(2, 1, 1, 1)), Is.True);
                    Assert.That(combat.CommitStart(), Is.True);
                    MonsterCombatTarget CreateTarget(SpawnSnapshot snapshot)
                    {
                        var body = new GameObject("World reward target");
                        body.transform.SetParent(root.transform);
                        var target = body.AddComponent<MonsterCombatTarget>();
                        target.Initialize(snapshot, request.RunId);
                        return target;
                    }
                    for (int i = 0; i < 10; i++)
                    {
                        var target = CreateTarget(new SpawnSnapshot("world.test", "test", 200, 2, 1, 10, 1,
                            bonusCurrencies[i % bonusCurrencies.Length], 5, 100, experienceReward: 1));
                        Assert.That(combat.TryApplyPetDamage(request.RunId, target, 5), Is.True);
                        Assert.That(target.CurrentHealth, Is.EqualTo(200 - (int)(5 * world.pet)), world.id);
                        Assert.That(combat.TryApplySkillDamage(request.RunId, target, 5), Is.True);
                        Assert.That(target.CurrentHealth, Is.EqualTo(200 - (int)(5 * world.pet + 5 * world.skill)), world.id);
                        Assert.That(combat.TryApplySkillDamage(request.RunId, target, 200), Is.True);
                    }
                    var chest = CreateTarget(new SpawnSnapshot("world.chest", "test", 1, 2, 1, 1, 10, "gem.dragon", 10, 100,
                        experienceReward: 10));
                    chest.SendMessage("MarkAsTraitChest");
                    Assert.That(combat.TryApplySkillDamage(request.RunId, chest, 2), Is.True);
                    Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Eligible, out var result), Is.True);
                    Assert.That(result.ExperienceEarned, Is.EqualTo(Mathf.RoundToInt(20 * world.xp)), world.id);
                    Assert.That(result.Rewards.Select(r => r.CurrencyId), Is.EquivalentTo(bonusCurrencies.Append("gem.garnet")));
                    foreach (var reward in result.Rewards)
                    {
                        int baseAmount = reward.CurrencyId == "gem.garnet" || reward.CurrencyId == "gem.dragon" ? 20 : 10;
                        Assert.That(reward.Amount, Is.EqualTo(Mathf.RoundToInt(baseAmount * world.gems)), world.id + " " + reward.CurrencyId);
                    }
                }
                finally { Object.Destroy(root); }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PurchasedMapsBindNormalAndBossBattlefieldsAndRestoreAfterReload()
        {
#if UNITY_EDITOR
            const string key = "cursor_hunter.progression.v1";
            const string balanceKey = "cursor_hunter.balance_patch.game_data.v1";
            string[] keys = { key, key + ".before-v6", balanceKey };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            Scene scene = default;
            try
            {
                // A level-unlocked legacy field must not grant purchased maps.
                PlayerPrefs.SetString(key, "{\"version\":12,\"highestBossStageCleared\":17,\"selectedFieldTier\":5,\"garnetBalance\":456,\"hasNewTraitCardProgress\":true,\"newTraitCards\":{\"points\":9}}");
                var defaults = GameDataDocument.Load().information;
                var oldBalance = GameDataDocument.Load().information;
                oldBalance.balanceVersion = 5;
                int[] oldHealth = { 10, 15, 20, 30, 45, 60, 85, 100, 120, 180 };
                for (int i = 0; i < oldBalance.monsters.Length; i++)
                {
                    oldBalance.monsters[i].enabled = true;
                    oldBalance.monsters[i].hitPoints = oldHealth[i];
                }
                PlayerPrefs.SetString(balanceKey, GameInformationJson.Serialize(oldBalance));
                scene = Load(); yield return null; yield return null;
                var progress = Find<TraitScreenController>(scene);
                var hunt = Find<HuntManager>(scene);
                var combat = Find<CombatRunController>(scene);
                var spawner = Find<MonsterSpawner>(scene);
                var app = Find<AppUiRootController>(scene);
                var backdrop = Find<IsometricSkyBackdrop>(scene);
                var expectedTints = new Dictionary<string, (Color sky, Color clouds)>
                {
                    ["forest"] = (new Color(.13f, .28f, .32f, 1f), new Color(.4f, .62f, .66f, .18f)),
                    ["desert"] = (new Color(.34f, .24f, .17f, 1f), new Color(.7f, .58f, .43f, .18f)),
                    ["winter"] = (new Color(.19f, .25f, .32f, 1f), new Color(.58f, .68f, .78f, .18f)),
                    ["beach"] = (new Color(.08f, .3f, .31f, 1f), new Color(.43f, .68f, .67f, .18f)),
                    ["space"] = (new Color(.15f, .1f, .28f, 1f), new Color(.5f, .4f, .68f, .18f)),
                    ["construction"] = (new Color(.23f, .18f, .17f, 1f), new Color(.57f, .53f, .5f, .18f))
                };
                typeof(HuntManager).GetField("playEntranceSequence", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hunt, false);
                var catalog = progress.WorldStages;
                Assert.That(catalog.Count, Is.EqualTo(6));
                Assert.That(catalog.Count(progress.IsStageUnlocked), Is.EqualTo(1));
                Assert.That(progress.SelectedWorldStage.stableId, Is.EqualTo("forest"));
                Assert.That(catalog.Select(s => s.stableId), Is.EqualTo(Worlds.Select(w => w.id)));
                Assert.That(catalog[3].ScaleMonsterHealth(15), Is.EqualTo(17));
                Assert.That(GameInformationJson.TryDeserialize(PlayerPrefs.GetString(balanceKey), out var migrated, out var error), Is.True, error);
                Assert.That(migrated.balanceVersion, Is.EqualTo(defaults.balanceVersion));
                Assert.That(migrated.monsters.Select(m => m.hitPoints), Is.EqualTo(defaults.monsters.Select(m => m.hitPoints)));

                float[] relicRates = { .80f, .72f, .472f, .272f, .112f, .052f };
                int worldIndex = 0;
                foreach (var stage in catalog)
                {
                    var expected = Worlds.Single(w => w.id == stage.stableId);
                    Assert.That(stage.monsterHealthMultiplier, Is.EqualTo(expected.hp));
                    if (!stage.initiallyUnlocked) Assert.That(progress.TryChooseStage(stage, true), Is.True, stage.stableId);
                    Assert.That(progress.RelicDropMultiplier, Is.EqualTo(relicRates[worldIndex++]), stage.stableId);
                    var baseline = progress.CreateCombatSnapshot().Monsters.First(m => m.Unlocked);
                    foreach (bool boss in new[] { false, true })
                    {
                        if (boss) hunt.BeginBossRun(); else hunt.BeginPrototypeRun();
                        Assert.That(app.CurrentScreen, Is.EqualTo(UiScreenId.Combat));
                        Assert.That(combat.Battlefield.name, Is.EqualTo(stage.mapPrefab.name));
                        AssertSky(backdrop, expectedTints[stage.stableId], stage.stableId == "space");
                        if (stage.stableId == "beach")
                            Assert.That(combat.Battlefield.GetComponentsInChildren<Transform>(true)
                                .Select(t => t.name), Has.None.EqualTo("Shallow_Water").And.None.EqualTo("Shore_Foam"));
                        var active = combat.Battlefield.transform.parent.GetComponentsInChildren<BattlefieldArea>(false);
                        Assert.That(active, Is.EqualTo(new[] { combat.Battlefield }));
                        var request = (RunRequest)typeof(CombatRunController).GetField("_runRequest",
                            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(combat);
                        int expectedCap = boss ? 1 : stage.stableId == "space" ? 1200 : 160;
                        Assert.That(spawner.CurrentSpawnPlan.GlobalAliveLimit, Is.EqualTo(expectedCap), stage.stableId);
                        Assert.That(spawner.CurrentSpawnPlan.Entries.All(e => e.Snapshot.AliveLimit == expectedCap), Is.True);
                        Assert.That(request.ShareMonsterCapacity, Is.EqualTo(!boss && stage.stableId == "space"));
                        Assert.That(request.RelicDropMultiplier, Is.EqualTo(progress.RelicDropMultiplier));
                        Assert.That(request.WorldExperienceMultiplier, Is.EqualTo(boss ? 1f : expected.xp));
                        Assert.That(request.WorldMonsterProductionMultiplier, Is.EqualTo(boss ? 1f : expected.production));
                        Assert.That(request.WorldGemstoneMultiplier, Is.EqualTo(expected.gems));
                        Assert.That(request.WorldPetDamageMultiplier, Is.EqualTo(expected.pet));
                        Assert.That(request.WorldSkillDamageMultiplier, Is.EqualTo(expected.skill));
                        Assert.That(request.FieldGemstoneRewardMultiplier, Is.EqualTo(1));
                        if (!boss)
                        {
                            var pack = spawner.CurrentSpawnPlan.Entries.First(e => e.Snapshot.MonsterId == baseline.MonsterId).Snapshot;
                            int WaveCount() => Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                                .Count(m => m.MonsterId == pack.MonsterId && m.RunId == request.RunId && !m.IsDead);
                            Assert.That(pack.MaxHealth, Is.EqualTo(stage.ScaleMonsterHealth(baseline.HitPoints)));
                            var living = Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                                .Where(m => m.RunId == request.RunId && !m.IsDead && !m.IsTraitChest).ToLookup(m => m.MonsterId);
                            foreach (var monster in defaults.monsters)
                            {
                                long expectedHealth = (long)decimal.Ceiling(monster.hitPoints * (decimal)expected.hp);
                                Assert.That(living[monster.id], Is.Not.Empty, stage.stableId + " " + monster.id);
                                Assert.That(living[monster.id].All(m => m.MaxHealth == expectedHealth), Is.True, stage.stableId + " " + monster.id);
                            }
                            float firstWave = pack.PackSize * expected.production;
                            Assert.That(WaveCount(), Is.InRange(Mathf.FloorToInt(firstWave), Mathf.CeilToInt(firstWave)), expected.id);
                            if (expected.id == "desert")
                            {
                                // Five waves of two stumps at +10% produce eleven, regardless of the initial fraction.
                                Assert.That(pack.PackSize, Is.EqualTo(2));
                                for (int wave = 1; wave < 5; wave++)
                                {
                                    combat.AdvanceTime(pack.SpawnIntervalSeconds + .001f);
                                    SpawnerUpdate.Invoke(spawner, null);
                                }
                                Assert.That(WaveCount(), Is.EqualTo(11));
                            }
                            if (expected.id == "space")
                            {
                                Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(121));
                                combat.AdvanceTime(pack.SpawnIntervalSeconds + .001f);
                                SpawnerUpdate.Invoke(spawner, null);
                                Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(242));
                                combat.AdvanceTime(pack.SpawnIntervalSeconds + .001f);
                                SpawnerUpdate.Invoke(spawner, null);
                                Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(363));
                            }
                        }
                        else Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(1));
                        hunt.ResetPrototypeRun(); app.ShowTrait();
                        if (stage.stableId == "desert" || stage.stableId == "space")
                        {
                            Assert.That(progress.TryChooseStage(catalog[0], false), Is.True);
                            hunt.ReplayLastRun();
                            Assert.That(hunt.IsBossCombatActive, Is.EqualTo(boss));
                            Assert.That(combat.Battlefield.name, Is.EqualTo(stage.mapPrefab.name));
                            var replay = (RunRequest)typeof(CombatRunController).GetField("_runRequest",
                                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(combat);
                            Assert.That(replay.WorldMonsterProductionMultiplier, Is.EqualTo(boss ? 1f : expected.production));
                            AssertSky(backdrop, expectedTints[stage.stableId], stage.stableId == "space");
                            hunt.ResetPrototypeRun(); app.ShowTrait();
                            Assert.That(progress.TryChooseStage(stage, false), Is.True);
                        }
                    }
                }
                yield return SceneManager.UnloadSceneAsync(scene);
                scene = Load(); yield return null; yield return null;
                progress = Find<TraitScreenController>(scene);
                Assert.That(progress.SelectedWorldStage.stableId, Is.EqualTo("space"));
                Assert.That(progress.WorldStages.Count(progress.IsStageUnlocked), Is.EqualTo(6));
                Assert.That(progress.TraitCards.Points, Is.EqualTo(9));
                Assert.That(progress.BossPoints, Is.Zero);
                Assert.That(TraitProgressionStore.TryLoad(out var save), Is.True);
                Assert.That(save.garnetBalance, Is.EqualTo(456));
                Assert.That(save.version, Is.EqualTo(20));
                hunt = Find<HuntManager>(scene);
                backdrop = Find<IsometricSkyBackdrop>(scene);
                hunt.BeginPrototypeRun();
                Assert.That(Find<CombatRunController>(scene).Battlefield.name,
                    Is.EqualTo(progress.SelectedWorldStage.mapPrefab.name));
                AssertSky(backdrop, expectedTints["space"], true);
                hunt.ResetPrototypeRun();
                Find<AppUiRootController>(scene).ShowTrait();
                Assert.That(progress.TryChooseStage(progress.WorldStages[0], false), Is.True);
                hunt.BeginPrototypeRun();
                AssertSky(backdrop, expectedTints["forest"], false);
                hunt.ResetPrototypeRun();
                Find<AppUiRootController>(scene).ShowTrait();

                Assert.That(progress.TryChooseStage(progress.WorldStages.Single(s => s.stableId == "space"), false), Is.True);
                Find<ProgressionTopMenu>(scene).ShowFields();
                var screen = Find<WorldStageScreen>(scene);
                screen.GetComponentInChildren<WorldStageScroll>().StopMovement();
                var cards = screen.GetComponentsInChildren<WorldStageCard>();
                screen.ShowInfo(cards.Single(c => c.Stage.stableId == "space"));
                var body = screen.transform.Find("StageTooltip/Details/Stats").GetComponent<TMP_Text>();
                Assert.That(body.gameObject.activeInHierarchy, Is.True);
                Canvas.ForceUpdateCanvases();
                body.ForceMeshUpdate();
                Assert.That(body.textInfo.lineCount, Is.EqualTo(6));
                Assert.That(body.isTextOverflowing, Is.False);
                Assert.That(body.preferredHeight, Is.LessThanOrEqualTo(body.rectTransform.rect.height + 1f));

                var tooltip = (RectTransform)screen.transform.Find("StageTooltip");
                screen.ShowInfo(cards.Single(c => c.Stage.stableId == "forest"));
                Assert.That(tooltip.gameObject.activeInHierarchy, Is.True);
                Assert.That(tooltip.Find("Title").GetComponent<TMP_Text>().text, Is.Not.Empty);
                var noEffectText = LocalizationSettings.StringDatabase.GetTable("WorldStage",
                    LocalizationSettings.AvailableLocales.GetLocale(LocalizationCatalog.Language)).GetEntry("stage.ui.no_effect").Value;
                Assert.That(noEffectText, Is.Not.Empty);
                Assert.That(body.text, Is.EqualTo(noEffectText));
                Assert.That(body.transform.parent.gameObject.activeSelf, Is.True);
                Canvas.ForceUpdateCanvases();
                body.ForceMeshUpdate();
                Assert.That(body.isTextOverflowing, Is.False);
                Assert.That(body.preferredHeight, Is.LessThanOrEqualTo(body.rectTransform.rect.height + 1f));
                float forestHeight = tooltip.rect.height;
                screen.ShowInfo(cards.Single(c => c.Stage.stableId == "desert"));
                Assert.That(body.gameObject.activeInHierarchy, Is.True);
                Assert.That(body.text.Split('\n').Length, Is.EqualTo(2));
                Assert.That(tooltip.rect.height, Is.GreaterThan(forestHeight));

                // Space was previously available before construction. Its stable purchase ID still grants access.
                save.newTraitCards.purchasedStageIds.Remove("construction");
                var map = Find<ResearchTestMap>(scene);
                save.researchRanks = map.nodes.Where(node => node.definition.gameplay.IsMonster)
                    .Select(node => new TraitProgressionStore.ResearchRankEntry
                        { placementId = node.placementId, rank = node.definition.MaxRank }).ToList();
                PlayerPrefs.SetString(key, JsonUtility.ToJson(save));
                yield return SceneManager.UnloadSceneAsync(scene);
                scene = Load(); yield return null; yield return null;
                progress = Find<TraitScreenController>(scene);
                Assert.That(progress.SelectedWorldStage.stableId, Is.EqualTo("space"));
                Assert.That(progress.IsStageUnlocked(progress.WorldStages.Single(s => s.stableId == "construction")), Is.False);
                Assert.That(progress.RelicDropMultiplier, Is.EqualTo(.052f));
                yield return CheckFullyResearchedSpace(scene);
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

#if UNITY_EDITOR
        // The Main scene places the spawner and the combat clock on the same GameObject.
        private static readonly MethodInfo SpawnerUpdate = typeof(MonsterSpawner).GetMethod("Update",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private static IEnumerator CheckFullyResearchedSpace(Scene scene)
        {
            var hunt = Find<HuntManager>(scene);
            var combat = Find<CombatRunController>(scene);
            var spawner = Find<MonsterSpawner>(scene);
            typeof(HuntManager).GetField("playEntranceSequence", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hunt, false);
            hunt.BeginPrototypeRun();
            void AdvanceTicks(int count)
            {
                // The ten intervals are multiples of 50 ms. Cross their float boundaries deterministically.
                for (int tick = 0; tick < count; tick++)
                {
                    combat.AdvanceTime(.05001f);
                    SpawnerUpdate.Invoke(spawner, null);
                    Assert.That(spawner.ActiveSpawnedCount, Is.LessThanOrEqualTo(1200));
                }
            }
            MonsterCombatTarget[] Living() => Object.FindObjectsByType<MonsterCombatTarget>(FindObjectsSortMode.None)
                .Where(m => m.RunId == combat.CurrentRunId && m.IsActive && !m.IsTraitChest).ToArray();

            Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(121));
            AdvanceTicks(100);
            // At 5 seconds the 0.95s fairy and hive intervals each add a sixth wave of 11.
            Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(858));
            Assert.That(Living().Count(m => m.MonsterId == "monster.01"), Is.EqualTo(242));
            AdvanceTicks(100);
            var population = Living();
            Assert.That(population.Length, Is.EqualTo(1200));
            Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(population.Length));
            var pandoras = population.Where(m => m.MonsterId == "monster.10").ToArray();
            Assert.That(pandoras.Length, Is.GreaterThan(11));
            foreach (var target in pandoras.Take(11))
                Assert.That(combat.TryApplySkillDamage(combat.CurrentRunId, target, target.MaxHealth), Is.True);
            Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(1189));
            AdvanceTicks(20);
            Assert.That(spawner.ActiveSpawnedCount, Is.LessThan(1200), "Keep room for Pandora's next 1.4-second wave.");
            AdvanceTicks(8);
            population = Living();
            Assert.That(population.Count(m => m.MonsterId == "monster.10"), Is.GreaterThan(pandoras.Length - 11));
            Assert.That(population.Length, Is.EqualTo(1200));
            Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(population.Length));
            combat.PauseRun();
            Object.Destroy(population[0].gameObject);
            yield return null;
            Assert.That(spawner.ActiveSpawnedCount, Is.EqualTo(1199));
            Assert.That(Living().Length, Is.EqualTo(spawner.ActiveSpawnedCount));
            hunt.ResetPrototypeRun();
        }

        private static Scene Load() => UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            "Assets/CursorHunter/App/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Additive));

        private static void AssertSky(IsometricSkyBackdrop backdrop, (Color sky, Color clouds) expected, bool space)
        {
            var visuals = backdrop.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.That(visuals.Length, Is.EqualTo(5));
            var sky = visuals.Single(visual => visual.name == "Sky_Clouds_Teal");
            Assert.That(sky.color, Is.EqualTo(expected.sky));
            Assert.That(sky.sharedMaterial.name, Is.EqualTo(space ? "IsometricStarfield" : "IsometricSky_Unlit"));
            if (space)
            {
                Assert.That(sky.sharedMaterial.shader.isSupported, Is.True);
                Assert.That(sky.sharedMaterial.GetTexture("_PlanetTex").name, Is.EqualTo("n_planet"));
            }
            foreach (var cloud in visuals.Where(visual => visual != sky))
            {
                Assert.That(cloud.enabled, Is.EqualTo(!space), cloud.name);
                if (!space) Assert.That(cloud.color, Is.EqualTo(expected.clouds), cloud.name);
            }
        }

        private static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
#endif
    }
}
