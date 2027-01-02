using System;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Combat;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression.Editor;
using CursorHunter.Progression.ResearchPrototype;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CursorHunter.App.Tests
{
    public class ResearchExpandedTests
    {
        const string Path = "Assets/CursorHunter/Progression/ResearchPrototype/Maps/ResearchMap_AllNodes_Test.asset";

        [Test]
        public void MainScenePricesAndLinksMatchTheAppliedResearchMap()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ResearchMapEditorService.MainScene);
            bool openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ResearchMapEditorService.MainScene, OpenSceneMode.Additive);
            try
            {
                var map = ResearchMapEditorService.FindMap();
                Assert.That(map.appliedVersion, Is.Not.Null);
                Assert.That(ResearchMapEditorService.Validate(map.appliedVersion), Is.Empty);
                var hash = ResearchMapEditorService.Fingerprint(map);
                Assert.That(hash, Is.EqualTo(map.appliedSceneFingerprint));
                Assert.That(hash, Is.EqualTo(ResearchMapEditorService.FingerprintDefinition(map.appliedVersion)));
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void TierTemplatesMatchTheCombatSkillBasesInMainAndThePrefabs()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ResearchMapEditorService.MainScene);
            bool openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ResearchMapEditorService.MainScene, OpenSceneMode.Additive);
            try
            {
                var components = scene.GetRootGameObjects().SelectMany(obj => obj.GetComponentsInChildren<MonoBehaviour>(true))
                    .OfType<IRunSkillController>().ToDictionary(skill => skill.Id);
                foreach (var entry in new[] { ("magic_ball", 5), ("tornado", 25), ("headshot", 15),
                    ("thunder", 30), ("flame_exhaust", 55), ("laser", 70) })
                {
                    string id = "skill." + entry.Item1;
                    var component = (MonoBehaviour)components[id];
                    var prefab = PrefabUtility.GetCorrespondingObjectFromSource(component);
                    string property = id == "skill.headshot" ? "SplashDamageMultiplier" : "DamageMultiplier";
                    foreach (var source in new[] { component, prefab })
                    {
                        var serialized = new SerializedObject(source);
                        Assert.That(serialized.FindProperty("baseStat." + property).floatValue, Is.EqualTo(entry.Item2), id);
                        if (id == "skill.tornado")
                        {
                            Assert.That(serialized.FindProperty("baseStat.RadiusMultiplier").floatValue, Is.EqualTo(1.4f));
                            Assert.That(serialized.FindProperty("baseStat.CooldownSeconds").floatValue, Is.EqualTo(6f));
                            Assert.That(serialized.FindProperty("baseStat.HitIntervalSeconds").floatValue, Is.EqualTo(0.1f));
                        }
                        if (id == "skill.headshot")
                            Assert.That(serialized.FindProperty("baseStat.BossDamageMultiplier").floatValue, Is.EqualTo(3));
                    }
                }
                var player = scene.GetRootGameObjects().SelectMany(obj => obj.GetComponentsInChildren<PlayerCombatStatsDefaults>(true)).Single().Snapshot;
                Assert.That(player.AttackPower, Is.EqualTo(2));
                Assert.That(player.AttackRadiusWorldUnits, Is.EqualTo(1.7f));
                Assert.That(player.AttackRadiusWorldUnits, Is.EqualTo(GameInformation.DefaultAttackRadiusWorldUnits));
                Assert.That(player.AttackCooldownSeconds, Is.EqualTo(.8f));
                Assert.That(player.CriticalChancePercent, Is.EqualTo(5));
                Assert.That(player.CriticalDamageMultiplier, Is.EqualTo(1.5f));
                Assert.That(player.BossDamageMultiplier, Is.EqualTo(1));
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void TierTemplatesReachAuthoredCombatValuesAndRequireTheFirstUnlock()
        {
            const string folder = "Assets/CursorHunter/Progression/ResearchPrototype/Templates";
            var templates = AssetDatabase.FindAssets("t:ResearchDefinition", new[] { folder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ResearchDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(item => item.stableId, StringComparer.Ordinal).ToArray();
            Assert.That(templates.Length, Is.EqualTo(137));
            var root = new GameObject("Tier template test");
            try
            {
                var nodes = templates.Select(definition =>
                {
                    var obj = new GameObject(definition.name, typeof(RectTransform));
                    obj.transform.SetParent(root.transform);
                    var node = obj.AddComponent<ResearchTestNode>();
                    node.definition = definition;
                    node.placementId = definition.stableId;
                    return node;
                }).ToArray();
                var byId = nodes.ToDictionary(node => node.placementId);
                bool OnlyFirst(string id) => byId[id].definition.gameplay.templateTier == 1;
                foreach (var node in nodes)
                {
                    var game = node.definition.gameplay;
                    bool requiresUnlock = game.kind == ResearchEffectKind.SkillStat ||
                        (game.targetId != ResearchGameplay.StartingMonsterId && (game.kind == ResearchEffectKind.MonsterValue ||
                            (game.kind == ResearchEffectKind.MonsterSpawnIntervalReduction && game.templateTier > 1)));
                    Assert.That(ResearchEffectCalculator.RequiredTargetUnlocked(nodes, node.definition, _ => 0),
                        Is.EqualTo(!requiresUnlock), node.placementId);
                    Assert.That(ResearchEffectCalculator.RequiredTargetUnlocked(new[] { node }, node.definition, _ => 1),
                        Is.EqualTo(!requiresUnlock), node.placementId);
                    if (requiresUnlock)
                        Assert.That(ResearchEffectCalculator.RequiredTargetUnlocked(nodes, node.definition, id => OnlyFirst(id) ? 1 : 0),
                            Is.True, node.placementId);
                }
                var basis = GameDataDocument.Load().information;
                for (int tier = 1; tier <= 5; tier++)
                {
                    int Rank(string id) => byId[id].definition.gameplay.templateTier <= tier ? byId[id].definition.MaxRank : 0;
                    var stats = ResearchEffectCalculator.Calculate(nodes, Rank);
                    int i = tier - 1;
                    Assert.That(basis.stats.attackPower + stats.AttackPowerDelta, Is.EqualTo(new[] { 7,16,31,50,75 }[i]));
                    var radius = byId["template.cursor.radius." + tier.ToString("00")].definition;
                    float[] radii = { 1.7f, 2f, 2.5f, 3f, 3.5f, 4f };
                    Assert.That(radius.gameplay.baselineValue, Is.EqualTo(radii[i]));
                    Assert.That(radius.TierTargetAtRank(1), Is.EqualTo(radii[tier]).Within(.0001f));
                    Assert.That(basis.stats.attackRadiusWorldUnits + stats.AttackRadiusWorldUnitsDelta,
                        Is.EqualTo(radii[tier]).Within(.0001f));
                    Assert.That(basis.stats.attackCooldownSeconds + stats.AttackCooldownSecondsDelta, Is.EqualTo(new[] { .7f,.6f,.5f,.4f,.3f }[i]).Within(.0001));
                    Assert.That(basis.stats.criticalChancePercent + stats.CriticalChancePercentDelta, Is.EqualTo(new[] { 20,35,50,65,80 }[i]));
                    Assert.That(basis.rules.criticalDamageMultiplier + stats.CriticalDamageMultiplierDelta, Is.EqualTo(new[] { 1.6f,1.8f,2f,2.2f,2.5f }[i]).Within(.0001));
                    Assert.That(basis.stats.bossDamageMultiplier + stats.BossDamageMultiplierDelta, Is.EqualTo(new[] { 1.3f,1.6f,2f,2.4f,3f }[i]).Within(.0001));
                    var info = GameDataDocument.Load().information;
                    ResearchEffectCalculator.ApplyAdditional(nodes, Rank, info);
                    Assert.That(info.stats.normalFieldDurationSeconds, Is.EqualTo(new[] { 17,19,21,23,25 }[i]));
                    Assert.That(info.rules.bossFieldDurationSeconds, Is.EqualTo(basis.rules.bossFieldDurationSeconds));
                    var run = info.ToCombatSnapshot("tier");
                    Assert.That(HuntManager.GetRunDuration(RunMode.NormalField, run), Is.EqualTo(15 + 2 * tier));
                    Assert.That(HuntManager.GetRunDuration(RunMode.Boss, run), Is.EqualTo(30));
                    if (tier > 3) continue;
                    foreach (var monster in info.monsters)
                    {
                        string key = "template." + monster.id;
                        var time = byId[key + ".spawn." + tier.ToString("00")].definition;
                        var value = byId[key + ".value." + tier.ToString("00")].definition;
                        Assert.That(monster.enabled, Is.True, key);
                        Assert.That(monster.spawnIntervalSeconds, Is.EqualTo(time.TierTargetAtRank(1)).Within(.0001), key);
                        Assert.That(monster.gemstoneId == "gem.garnet" ? monster.garnetReward : monster.gemstoneAmount,
                            Is.EqualTo(value.TierTargetAtRank(1)), key);
                    }
                    foreach (var skill in info.skills.Where(item => item.id != "skill.pet_baby_dragon"))
                    {
                        string key = "template." + skill.id;
                        var damage = byId[key + ".damage." + tier.ToString("00")].definition;
                        float baseDamage = byId[key + ".damage.01"].definition.gameplay.baselineValue;
                        Assert.That(skill.enabled, Is.True, key);
                        Assert.That(baseDamage + skill.upgrades.Single(item => item.statId == "damage").delta, Is.EqualTo(damage.TierTargetAtRank(1)), key);
                        Assert.That(1 + skill.upgrades.Single(item => item.statId == "count").delta, Is.EqualTo(new[] { 2,3,5 }[i]), key);
                    }
                    Assert.That(info.TryValidate(out string error), Is.True, error);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void UpgradingAnOlderBalancePatchPreservesUnrelatedEditsAndNewVersionOverrides()
        {
            var document = GameDataDocument.Load();
            var old = GameDataDocument.Load().information;
            old.balanceVersion = 4;
            old.monsters[8].hitPoints = 321;
            old.monsters[8].gemstoneId = "gem.dragon";
            old.stats.normalFieldDurationSeconds = 23;
            old.rules.bossFieldDurationSeconds = 41;
            var orb = old.skills.Single(item => item.id == "skill.magic_ball");
            orb.upgrades = new[] { new SkillStatUpgradeInformation { statId = "radius", delta = 1 } };
            Assert.That(document.UpgradeResearchBalanceOverride(old), Is.True);
            Assert.That(old.monsters[8].hitPoints, Is.EqualTo(504));
            Assert.That(old.monsters[8].gemstoneId, Is.EqualTo("gem.diamond"));
            Assert.That(old.stats.normalFieldDurationSeconds, Is.EqualTo(15));
            Assert.That(old.rules.bossFieldDurationSeconds, Is.EqualTo(41));
            Assert.That(orb.upgrades.Single().delta, Is.EqualTo(1));
            old.monsters[8].hitPoints = 456;
            Assert.That(document.UpgradeResearchBalanceOverride(old), Is.False);
            Assert.That(old.monsters[8].hitPoints, Is.EqualTo(456));
        }

        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        public void PreviousBalancePatchUpdatesOnlyUneditedMonsterHealthAndOnlyOnce(int version)
        {
            var document = GameDataDocument.Load();
            var saved = GameDataDocument.Load().information;
            saved.balanceVersion = version;
            long[] previousHealth = version switch
            {
                5 => new long[] { 10, 15, 20, 30, 45, 60, 85, 100, 120, 180 },
                6 => new long[] { 10, 23, 30, 45, 68, 90, 128, 150, 180, 270 },
                7 => new long[] { 10, 26, 34, 52, 78, 99, 150, 165, 198, 297 },
                8 => new long[] { 10, 26, 34, 78, 117, 149, 225, 248, 297, 446 },
                9 => new long[] { 10, 26, 34, 78, 117, 149, 293, 323, 387, 580 },
                _ => throw new ArgumentOutOfRangeException(nameof(version))
            };
            for (int i = 0; i < saved.monsters.Length; i++)
                saved.monsters[i].hitPoints = previousHealth[i];
            saved.monsters[0].hitPoints = 14;
            saved.monsters[7].hitPoints = 207;
            saved.monsters[1].spawnIntervalSeconds = 3;

            Assert.That(document.UpgradeResearchBalanceOverride(saved), Is.True);
            Assert.That(saved.balanceVersion, Is.EqualTo(document.information.balanceVersion));
            Assert.That(GameInformationJson.TryDeserialize(GameInformationJson.Serialize(saved), out var reloaded, out var error), Is.True, error);
            Assert.That(document.UpgradeResearchBalanceOverride(reloaded), Is.False);
            Assert.That(reloaded.monsters.Select(m => m.hitPoints),
                Is.EqualTo(new long[] { 14, 26, 34, 78, 117, 253, 381, 207, 504, 754 }));
            Assert.That(reloaded.monsters.Single(m => m.id == "monster.02").spawnIntervalSeconds, Is.EqualTo(3));
        }

        [TestCase(5, 1.7f, 1.7f)]
        [TestCase(9, 2.2f, 2.2f)]
        [TestCase(10, 1.7f, 1.7f)]
        [TestCase(10, 1f, 1f)]
        [TestCase(11, 1f, 1.7f)]
        [TestCase(11, 2.2f, 2.2f)]
        [TestCase(10, 3f, 3f)]
        public void CursorBalanceMigrationUpdatesOnlyThePreviousDefault(int version, float oldRadius, float expected)
        {
            var document = GameDataDocument.Load();
            var saved = GameDataDocument.Load().information;
            saved.balanceVersion = version;
            saved.stats.attackRadiusWorldUnits = oldRadius;
            // v10 users can intentionally tune a monster back to the v9 default.
            if (version == 10) saved.monsters[5].hitPoints = 149;
            Assert.That(document.UpgradeResearchBalanceOverride(saved), Is.True);
            Assert.That(saved.stats.attackRadiusWorldUnits, Is.EqualTo(expected));
            if (version == 10) Assert.That(saved.monsters[5].hitPoints, Is.EqualTo(149));
            saved.stats.attackRadiusWorldUnits = 1f;
            Assert.That(document.UpgradeResearchBalanceOverride(saved), Is.False);
            Assert.That(saved.stats.attackRadiusWorldUnits, Is.EqualTo(1f));
        }

        [Test]
        public void NodePickerDefaultRewardsAndPackSizesMatchTheCombatDefinitions()
        {
            string[] gems = { "garnet", "topaz", "topaz", "amethyst", "amethyst", "sapphire", "sapphire", "diamond", "diamond", "dragon" };
            int[] amounts = { 8, 6, 6, 4, 4, 2, 2, 2, 2, 1 };
            int[] health = { 10, 26, 34, 78, 117, 253, 381, 420, 504, 754 };
            var snapshot = GameDataDocument.Load().information.ToCombatSnapshot("base");
            Assert.That(snapshot.Monsters.Count, Is.EqualTo(gems.Length));
            for (int i = 0; i < gems.Length; i++)
            {
                var species = Resources.Load<MonsterDefinition>($"MonsterDefinitions/Monster{i + 1:00}");
                var balance = snapshot.Monsters.Single(monster => monster.MonsterId == species.MonsterId);
                var authored = species.CreateSnapshot(80);
                foreach (var spawn in new[] { authored, authored.WithCombatBalance(balance) })
                {
                    Assert.That(spawn.PackSize, Is.EqualTo(i == 0 ? 2 : 1), species.MonsterId);
                    Assert.That(spawn.MaxHealth, Is.EqualTo(health[i]), species.MonsterId);
                    Assert.That(spawn.SpawnIntervalSeconds, Is.EqualTo(2f), species.MonsterId);
                    Assert.That(spawn.GarnetReward, Is.EqualTo(i == 0 ? amounts[i] : 0), species.MonsterId);
                    Assert.That(spawn.BonusDropAmount, Is.EqualTo(i == 0 ? 0 : amounts[i]), species.MonsterId);
                    if (i == 0) continue;
                    Assert.That(spawn.BonusDropCurrencyId, Is.EqualTo("gem." + gems[i]), species.MonsterId);
                    Assert.That(spawn.BonusDropChancePercent, Is.EqualTo(100f), species.MonsterId);
                }
            }
        }

        [Test]
        public void NodePickerBaseRewardsSettleOneKillOfEverySpecies()
        {
            var root = new GameObject("Monster rewards test");
            try
            {
                var combat = root.AddComponent<CombatRunController>();
                var run = new RunRequest("ten-species-rewards", 30f);
                Assert.That(combat.StartRun(run, new CombatSnapshot(1L, 1f, .1f, 1)), Is.True);
                var player = GameDataDocument.Load().information.ToCombatSnapshot("base");
                foreach (var species in player.Monsters)
                {
                    var asset = Resources.Load<MonsterDefinition>("MonsterDefinitions/Monster" + species.MonsterId.Substring(8));
                    var spawn = asset.CreateSnapshot(80).WithCombatBalance(species);
                    var target = new GameObject(species.MonsterId).AddComponent<MonsterCombatTarget>();
                    target.transform.SetParent(root.transform);
                    target.Initialize(spawn, run.RunId);
                    Assert.That(combat.TryApplySkillDamage(run.RunId, target, spawn.MaxHealth), Is.True, species.MonsterId);
                    Assert.That(target.IsDead, Is.True, species.MonsterId);
                }
                Assert.That(combat.TryCompleteRun(RunEndReason.TimeExpired, RunSettlementPolicy.Eligible, out var result), Is.True);
                var earned = result.Rewards.ToDictionary(item => item.CurrencyId, item => item.Amount);
                Assert.That(earned, Is.EqualTo(new Dictionary<string, long> {
                    { "gem.garnet", 8 }, { "gem.topaz", 20 }, { "gem.amethyst", 13 },
                    { "gem.sapphire", 8 }, { "gem.diamond", 6 }, { "gem.dragon", 1 }
                }));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void NodePickerResearchResolvesUnlocksCostsCountsAndRewardsInTheCombatSnapshot()
        {
            const string folder = "Assets/CursorHunter/Progression/ResearchPrototype/";
            var root = new GameObject("Research effects test");
            var board = root.AddComponent<ResearchTestMap>();
            var nodes = new List<ResearchTestNode>();
            ResearchTestNode Add(string definitionId)
            {
                var child = new GameObject(definitionId, typeof(RectTransform));
                child.transform.SetParent(root.transform);
                var node = child.AddComponent<ResearchTestNode>();
                node.definition = AssetDatabase.LoadAssetAtPath<ResearchDefinition>(folder + definitionId + ".asset");
                node.placementId = definitionId + "." + nodes.Count;
                node.usePlacementCosts = true;
                node.placementCosts = Enumerable.Repeat(new ResearchCost { currencyId = "gem.garnet" }, node.definition.MaxRank).ToArray();
                nodes.Add(node);
                return node;
            }
            ResearchMapDefinition capture = null;
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/ResearchEffectsEditModeTest.asset");
            try
            {
                var stumpValue = Add("monster.01.value");
                var stump = Add("monster.01.spawn_interval_reduction");
                var beeValue = Add("monster.02.value");
                var bee = Add("monster.02.spawn_interval_reduction");
                var beeAgain = Add("monster.02.spawn_interval_reduction");
                var attack = Add("cursor.attack");
                string[] spells = { "tornado", "magic_ball", "headshot", "thunder", "flame_exhaust", "laser" };
                foreach (string spell in spells)
                {
                    Add("skill." + spell + ".count");
                    Add("skill." + spell + ".damage");
                }
                board.nodes = nodes.ToArray();
                var initial = GameDataDocument.Load().information;
                ResearchEffectCalculator.ApplyAdditional(board.nodes, _ => 0, initial);
                var initialMonsters = initial.ToCombatSnapshot("research-start").Monsters;
                var startingMonster = initialMonsters.Single(monster => monster.MonsterId == ResearchGameplay.StartingMonsterId);
                Assert.That(initialMonsters.Where(monster => monster.Unlocked).Select(monster => monster.MonsterId),
                    Is.EqualTo(new[] { ResearchGameplay.StartingMonsterId }));
                Assert.That(startingMonster.ProductionCount, Is.EqualTo(2));
                Assert.That(startingMonster.SpawnIntervalSeconds, Is.EqualTo(2f));
                Assert.That(startingMonster.GarnetReward, Is.EqualTo(8));
                Assert.That(board.CanPurchase(stump), Is.True);
                Assert.That(board.CanPurchase(beeValue), Is.False);
                Assert.That(board.CanPurchase(stumpValue), Is.True);
                stumpValue.prerequisites = new[] { attack };
                stumpValue.requiredPrerequisites = 1;
                Assert.That(board.CanPurchase(stumpValue), Is.False);
                attack.rank = 1;
                Assert.That(board.CanPurchase(stumpValue), Is.True);
                Assert.That(stump.rank, Is.Zero);
                Assert.That(board.CanPurchase(nodes.First(node => node.definition.gameplay.statId == "count")), Is.True);
                stump.rank = beeAgain.rank = 1;
                Assert.That(board.CanPurchase(beeValue), Is.True);
                Assert.That(board.CanPurchase(stump), Is.False);
                foreach (var node in nodes)
                {
                    node.rank = node.definition.MaxRank;
                    Assert.That(board.CanPurchase(node), Is.False, node.placementId);
                    Assert.That(node.TryGetPrice(node.rank, out _), Is.False, node.placementId);
                    Assert.That(node.rank, Is.EqualTo(node == attack ? 5 : 1), node.placementId);
                }
                var info = GameDataDocument.Load().information;
                ResearchEffectCalculator.ApplyAdditional(board.nodes, _ => 99, info);
                var combat = info.ToCombatSnapshot("research");
                var beeCombat = combat.Monsters.Single(m => m.MonsterId == "monster.02");
                Assert.That(beeCombat.Unlocked, Is.True);
                Assert.That(beeCombat.ProductionCount, Is.EqualTo(1));
                Assert.That(beeCombat.SpawnIntervalSeconds, Is.EqualTo(1.8f).Within(.0001f));
                Assert.That(ResearchEffectCalculator.ReducedSpawnInterval(1.05f, 2f), Is.EqualTo(.1f));
                Assert.That(beeCombat.BonusDropAmount, Is.EqualTo(7));
                Assert.That(combat.Monsters.Single(m => m.MonsterId == "monster.01").GarnetReward, Is.EqualTo(9));
                Assert.That(info.gemstones.Single(gem => gem.id == "gem.topaz").enabled, Is.True);
                foreach (string spell in spells)
                {
                    var skill = combat.Skills.Single(item => item.SkillId == "skill." + spell);
                    Assert.That(skill.Unlocked, Is.True, spell);
                    Assert.That(skill.GetUpgrade("count"), Is.EqualTo(1f), spell);
                    var damage = nodes.Single(node => node.definition.stableId == skill.SkillId + ".damage");
                    Assert.That(skill.GetUpgrade("damage"), Is.EqualTo(damage.definition.ranks[0].levelDelta), spell);
                }
                Assert.That(combat.Skills.Any(skill => skill.SkillId == SkillStatUpgrade.LegacyPetId), Is.False);
                beeValue.prerequisites = new[] { bee, beeAgain };
                beeValue.requiredPrerequisites = 1;
                capture = ResearchMapEditorService.Capture(board, "effects-test");
                Assert.That(capture.Validate(), Is.Empty);
                AssetDatabase.CreateAsset(capture, path);
                AssetDatabase.SaveAssetIfDirty(capture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var saved = AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>(path);
                Assert.That(saved.Validate(), Is.Empty);
                Assert.That(saved.nodes.Single(node => node.id == beeValue.placementId).prerequisites, Has.Count.EqualTo(2));
                Assert.That(saved.nodes.Single(node => node.id == attack.placementId).costs, Has.Length.EqualTo(5));
            }
            finally
            {
                if (capture != null && !AssetDatabase.Contains(capture)) UnityEngine.Object.DestroyImmediate(capture);
                if (AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>(path) != null) AssetDatabase.DeleteAsset(path);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DedicatedMonsterUnlockKeepsBaseSpawnAndIsRequiredForUpgrades()
        {
            const string folder = "Assets/CursorHunter/Progression/ResearchPrototype/";
            var root = new GameObject("Monster unlock test");
            var board = root.AddComponent<ResearchTestMap>();
            ResearchTestNode Add(string id, string definitionPath)
            {
                var obj = new GameObject(id, typeof(RectTransform));
                obj.transform.SetParent(root.transform);
                var node = obj.AddComponent<ResearchTestNode>();
                node.placementId = id;
                node.definition = AssetDatabase.LoadAssetAtPath<ResearchDefinition>(folder + definitionPath + ".asset");
                return node;
            }

            ResearchMapDefinition captured = null;
            try
            {
                var unlock = Add("unlock", "monster.02.unlock");
                var interval = Add("interval", "Templates/template.monster.02.spawn.01");
                var value = Add("value", "Templates/template.monster.02.value.01");
                board.nodes = new[] { unlock, interval, value };
                int Rank(string id) => board.nodes.Single(node => node.placementId == id).rank;
                MonsterCombatSnapshot BeeInCombat()
                {
                    var information = GameDataDocument.Load().information;
                    ResearchEffectCalculator.ApplyAdditional(board.nodes, Rank, information);
                    return information.ToCombatSnapshot("monster-unlock").Monsters.Single(monster => monster.MonsterId == "monster.02");
                }

                Assert.That(board.CanPurchase(unlock), Is.True);
                Assert.That(board.CanPurchase(interval), Is.False);
                Assert.That(board.CanPurchase(value), Is.False);
                Assert.That(BeeInCombat().Unlocked, Is.False);
                interval.rank = 1;
                Assert.That(ResearchEffectCalculator.IsMonsterUnlocked(board.nodes, "monster.02", Rank), Is.False);
                Assert.Throws<InvalidOperationException>(() => BeeInCombat());
                interval.rank = 0;

                captured = ResearchMapEditorService.Capture(board, "monster-unlock");
                Assert.That(captured.Validate().Count(error => error.Contains("구매하지 않고 도달")), Is.EqualTo(2));
                interval.prerequisites = new[] { unlock };
                interval.requiredPrerequisites = 1;
                value.prerequisites = new[] { interval };
                value.requiredPrerequisites = 1;
                UnityEngine.Object.DestroyImmediate(captured);
                captured = ResearchMapEditorService.Capture(board, "monster-unlock");
                Assert.That(ResearchMapEditorService.Validate(captured), Is.Empty);
                captured.nodes.Add(new ResearchMapPlacement
                {
                    id = "duplicate-unlock",
                    definition = unlock.definition,
                    costs = captured.nodes[0].costs
                });
                Assert.That(captured.Validate().Any(error => error.Contains("중복")), Is.True);

                unlock.rank = 1;
                Assert.That(ResearchEffectCalculator.IsMonsterUnlocked(board.nodes, "monster.02", Rank), Is.True);
                var baseBee = BeeInCombat();
                Assert.That(baseBee.Unlocked, Is.True);
                Assert.That(baseBee.ProductionCount, Is.EqualTo(1));
                Assert.That(baseBee.SpawnIntervalSeconds, Is.EqualTo(2f));
                Assert.That(baseBee.BonusDropAmount, Is.EqualTo(6L));
                Assert.That(board.CanPurchase(interval), Is.True);
                Assert.That(board.CanPurchase(value), Is.False);

                interval.rank = 1;
                Assert.That(board.CanPurchase(value), Is.True);
                value.rank = 1;
                var upgradedBee = BeeInCombat();
                Assert.That(upgradedBee.SpawnIntervalSeconds, Is.EqualTo(1.5f));
                Assert.That(upgradedBee.BonusDropAmount, Is.EqualTo(9L));
            }
            finally
            {
                if (captured != null) UnityEngine.Object.DestroyImmediate(captured);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void UpgradeRequiresItsUnlockAsAnUnavoidablePrerequisite()
        {
            var source = AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>(Path);
            var map = ScriptableObject.CreateInstance<ResearchMapDefinition>();
            try
            {
                map.versionId = "check";
                var unlock = source.nodes.Single(x => x.definition.stableId == "skill.tornado.unlock");
                var damage = source.nodes.Single(x => x.definition.stableId == "skill.tornado.damage");
                var root = source.nodes.Single(x => x.definition.stableId == "cursor.attack");
                map.nodes.Add(new ResearchMapPlacement { id = "root", definition = root.definition, costs = root.costs });
                map.nodes.Add(new ResearchMapPlacement { id = "unlock", definition = unlock.definition, costs = unlock.costs });
                var upgrade = new ResearchMapPlacement { id = "upgrade", definition = damage.definition, costs = damage.costs, requiredPrerequisites = 1 };
                upgrade.prerequisites.Add("root"); upgrade.prerequisites.Add("unlock");
                map.nodes.Add(upgrade);
                Assert.That(map.Validate().Any(x => x.Contains("구매하지 않고 도달")), Is.True);
                upgrade.requiredPrerequisites = 2;
                Assert.That(map.Validate(), Is.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }

        [Test]
        public void AllFiftyDefinitionsProduceExpectedCombatData()
        {
            var map = AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>(Path);
            Assert.That(map, Is.Not.Null);
            Assert.That(map.isolatedTest, Is.True);
            Assert.That(map.nodes.Count, Is.EqualTo(50));
            Assert.That(map.nodes.Select(x => x.definition.stableId).Distinct().Count(), Is.EqualTo(50));
            Assert.That(map.nodes.Count(x => x.prerequisites.Count == 0), Is.EqualTo(1));
            Assert.That(map.nodes.SelectMany(x => x.costs).Any(x => x.amount > 0), Is.True);
            Assert.That(map.nodes.SelectMany(x => x.costs).All(x => x.amount >= 0 && ResearchDefinition.IsSupportedCurrency(x.currencyId)), Is.True);
            Assert.That(ResearchMapEditorService.Validate(map), Is.Empty);
            var objects = new List<GameObject>();
            try
            {
                var byId = new Dictionary<string, ResearchTestNode>();
                foreach (var placement in map.nodes)
                {
                    var go = new GameObject(placement.id); objects.Add(go);
                    var node = go.AddComponent<ResearchTestNode>();
                    node.placementId = placement.id; node.definition = placement.definition;
                    byId.Add(placement.id, node);
                }
                foreach (var placement in map.nodes)
                {
                    var node = byId[placement.id];
                    node.prerequisites = placement.prerequisites.Select(x => byId[x]).ToArray();
                    node.requiredPrerequisites = placement.requiredPrerequisites;
                }
                var nodes = byId.Values.ToArray();
                var info = GameDataDocument.Load().information;
                info.monsters[0].enabled = true;
                ResearchEffectCalculator.ApplyAdditional(nodes, _ => 0, info);
                Assert.That(info.skills.All(x => !x.enabled), Is.True);
                Assert.That(info.monsters.Skip(1).All(x => !x.enabled), Is.True);
                Assert.That(info.stats.normalFieldDurationSeconds, Is.EqualTo(15));
                int Max(string id) => byId[id].definition.ranks.Length;
                var bonuses = ResearchEffectCalculator.Calculate(nodes, Max);
                Assert.That(bonuses.AttackPowerDelta, Is.EqualTo(35));
                Assert.That(bonuses.AttackRadiusWorldUnitsDelta, Is.EqualTo(1.95f).Within(.0001f));
                Assert.That(bonuses.CriticalChancePercentDelta, Is.EqualTo(40));
                ResearchEffectCalculator.ApplyAdditional(nodes, Max, info);
                Assert.That(info.skills.All(x => x.enabled), Is.True);
                Assert.That(info.monsters.All(x => x.enabled), Is.True);
                Assert.That(info.monsters[0].productionCount, Is.EqualTo(3));
                Assert.That(info.monsters[9].productionCount, Is.EqualTo(4));
                Assert.That(info.stats.normalFieldDurationSeconds, Is.EqualTo(30));
                var tornado = info.skills.Single(x => x.id == "skill.tornado");
                Assert.That(tornado.upgrades.Single(x => x.statId == "damage").delta, Is.EqualTo(3));
                Assert.That(tornado.upgrades.Single(x => x.statId == "radius").delta, Is.EqualTo(.2f).Within(.0001f));
                Assert.That(info.skills.Any(skill => skill.id == SkillStatUpgrade.LegacyPetId), Is.False);
                Assert.That(info.TryValidate(out string error), Is.True, error);
                var damageNode = nodes.Single(x => x.definition.stableId == "skill.tornado.damage");
                Assert.That(ResearchEffectCalculator.RequiredTargetUnlocked(nodes, damageNode.definition, _ => 0), Is.False);
                Assert.That(ResearchEffectCalculator.RequiredTargetUnlocked(nodes, damageNode.definition, Max), Is.True);
            }
            finally { foreach (var go in objects) UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void TestMapSwitchRestoresOriginalNodesAndLinks()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ResearchMapEditorService.MainScene);
            var map = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
            var original = ResearchMapEditorService.Capture(map, "restore");
            try
            {
                var originalNode = map.nodes[0];
                var nodeWithLine = map.nodes.First(x => x.incomingLine != null || (x.incomingLines != null && x.incomingLines.Length == 1));
                var originalLine = nodeWithLine.incomingLine != null ? nodeWithLine.incomingLine : nodeWithLine.incomingLines[0];
                var test = AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>(Path);
                Assert.That(ResearchMapEditorService.CheckApply(test, map), Is.Null);
                ResearchMapEditorService.Apply(test, map);
                Assert.That(map.nodes.Length, Is.EqualTo(50));
                Assert.That(originalNode.transform.IsChildOf(map.navigation.board.Find("ResearchMapArchive")), Is.True);
                Assert.That(ResearchMapEditorService.CheckApply(original, map), Is.Null);
                ResearchMapEditorService.Apply(original, map);
                Assert.That(map.nodes.Any(x => x == originalNode), Is.True);
                Assert.That(map.nodes.Any(x => x == nodeWithLine), Is.True);
                Assert.That(nodeWithLine.incomingLines.Single(), Is.SameAs(originalLine));
            }
            finally { UnityEngine.Object.DestroyImmediate(original); EditorSceneManager.ClosePreviewScene(scene); }
        }
        [Test]
        public void SavingTestMapBacksUpAndRestoresAuthoredScene()
        {
            string folderName = "ResearchSwitchTest_" + Guid.NewGuid().ToString("N");
            string folder = "Assets/" + folderName;
            string scenePath = folder + "/TestScene.unity";
            AssetDatabase.CreateFolder("Assets", folderName);
            UnityEngine.SceneManagement.Scene scene = default;
            try
            {
                Assert.That(AssetDatabase.CopyAsset(ResearchMapEditorService.MainScene, scenePath), Is.True);
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                var originalMap = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
                var originalNode = originalMap.nodes[0];
                originalNode.gameObject.name = "사용자 지정 노드";
                ((RectTransform)originalNode.transform).anchoredPosition = new Vector2(24, 36);
                PrefabUtility.RecordPrefabInstancePropertyModifications(originalNode.gameObject);
                PrefabUtility.RecordPrefabInstancePropertyModifications(originalNode.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                Assert.That(EditorSceneManager.SaveScene(scene), Is.True);
                EditorSceneManager.CloseScene(scene, true); scene = default;
                var test = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>(Path));
                test.versionId = folderName;
                AssetDatabase.CreateAsset(test, folder + "/TestMap.asset");
                var errors = ResearchMapEditorService.SaveToScene(test, scenePath);
                Assert.That(errors, Is.Empty, string.Join("\n", errors));
                var backup = AssetDatabase.FindAssets("t:ResearchMapDefinition", new[] { folder })
                    .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ResearchMapDefinition>)
                    .Single(x => x != test);
                Assert.That(backup.nodes[0].position, Is.EqualTo(new Vector2(24, 36)));
                errors = ResearchMapEditorService.SaveToScene(backup, scenePath);
                Assert.That(errors, Is.Empty, string.Join("\n", errors));
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                var restored = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ResearchTestMap>(true)).Single();
                Assert.That(restored.nodes[0].name, Is.EqualTo("사용자 지정 노드"));
                Assert.That(((RectTransform)restored.nodes[0].transform).anchoredPosition, Is.EqualTo(new Vector2(24, 36)));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
