using System.Collections.Generic;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using NUnit.Framework;
using UnityEngine;

namespace CursorHunter.App.Tests
{
    public sealed class GameDataDocumentTests
    {
        private static GameInformation Build(GameDataDocument document, HashSet<string> purchased = null)
        {
            return GameInformationBuilder.Build(document, purchased ?? new HashSet<string>(),
                id => System.Array.Find(document.information.gemstones, value => value.id == id).amount);
        }

        [Test]
        public void OnlyEnglishRuntimeDocumentIsAccepted()
        {
            var document = GameDataDocument.Load();
            Assert.That(GameDataDocument.RuntimeResourcePath, Is.EqualTo("GameData/game-data.en"));
            Assert.That(document.locale, Is.EqualTo("en"));
            Assert.That(document.progression.categories.Length, Is.EqualTo(22));
            int count = 0;
            foreach (var category in document.progression.categories) count += category.nodes.Length;
            Assert.That(count, Is.EqualTo(107));
            document.locale = "ko";
            Assert.That(document.TryValidate(out _), Is.False);
            Assert.That(GameDataDocument.TryParse("{\"문서안내\":{}}", "{}", out _, out _), Is.False);
        }

        [Test]
        public void SpaceCapacityRoundTripsAndRetainsAnExplicitLowerSpeciesLimit()
        {
            var information = GameDataDocument.Load().information;
            var space = System.Array.Find(WorldStageDefinition.LoadCatalog(), stage => stage.stableId == "space");
            information.rules.perMonsterAliveLimit = 40;
            space.ApplyMonsterAliveLimit(information.rules);
            Assert.That(GameInformationJson.TryDeserialize(GameInformationJson.Serialize(information), out var copy, out string error), Is.True, error);
            var snapshot = copy.ToCombatSnapshot("space");
            Assert.That(snapshot.IsValid, Is.True);
            Assert.That(snapshot.GlobalAliveLimit, Is.EqualTo(1200));
            Assert.That(snapshot.PerMonsterAliveLimit, Is.EqualTo(40));
            copy.rules.globalAliveLimit = 1201;
            Assert.That(copy.TryValidate(out _), Is.False);
        }

        [Test]
        public void CombatJsonAndGrowthConfigurationAreSeparate()
        {
            var infoJson = Resources.Load<TextAsset>(GameDataDocument.RuntimeResourcePath).text;
            var configJson = Resources.Load<TextAsset>(GameDataDocument.ProgressionResourcePath).text;
            Assert.That(GameDataDocument.TryParse(infoJson, configJson, out var document, out var error), Is.True, error);
            Assert.That(infoJson, Does.Not.Contain("\"progression\""));
            Assert.That(infoJson, Does.Contain("\"relics\""));
            Assert.That(Build(document).relics, Has.Length.EqualTo(20));
            Assert.That(configJson, Does.Not.Contain("\"information\""));
            Assert.That(GameDataDocument.TryParse(configJson, infoJson, out _, out _), Is.False);
            Assert.That(GameDataDocument.TryParse(infoJson, null, out _, out _), Is.False);
            Assert.That(GameInformationJson.Serialize(Build(document)), Does.Not.Contain("\"categories\""));
        }

        [Test]
        public void BaselineEditsAreConsumedAndSourceIsNeverMutated()
        {
            var document = GameDataDocument.Load();
            document.information.stats.attackPower = 10;
            document.information.gemstones[0].amount = long.MaxValue;
            document.information.monsters[0].hitPoints = 123;
            document.information.monsters[0].productionCount = 3;
            document.information.skills[0].enabled = true;
            document.information.rules.criticalDamageMultiplier = 3;
            document.information.rules.globalAliveLimit = 40;
            document.information.rules.perMonsterAliveLimit = 20;
            string before = JsonUtility.ToJson(document.information);
            var result = Build(document);
            Assert.That(result.stats.attackPower, Is.EqualTo(10));
            Assert.That(result.skills[0].enabled, Is.True);
            Assert.That(result.monsters[0].hitPoints, Is.EqualTo(123));
            Assert.That(result.monsters[0].productionCount, Is.EqualTo(3));
            Assert.That(result.gemstones[0].amount, Is.EqualTo(long.MaxValue));
            var snapshot = result.ToCombatSnapshot(GameInformationJson.Serialize(result));
            Assert.That(snapshot.Combat.CriticalDamageMultiplier, Is.EqualTo(3));
            Assert.That(snapshot.GlobalAliveLimit, Is.EqualTo(40));
            Assert.That(snapshot.PerMonsterAliveLimit, Is.EqualTo(20));
            Assert.That(JsonUtility.ToJson(document.information), Is.EqualTo(before));
        }

        [Test]
        public void CombatMonsterDefinitionsMatchJsonHealthAndGemstoneRewards()
        {
            GameDataDocument document = GameDataDocument.Load();
            MonsterDefinition[] definitions = Resources.LoadAll<MonsterDefinition>("MonsterDefinitions");
            var definitionsById = new Dictionary<string, MonsterDefinition>();
            foreach (MonsterDefinition definition in definitions)
                definitionsById.Add(definition.MonsterId, definition);
            Assert.That(definitionsById.TryGetValue("monster.01", out MonsterDefinition baselineDefinition),
                Is.True, "Missing baseline monster definition.");
            SpawnSnapshot baselineSnapshot = baselineDefinition.CreateSnapshot(1);

            foreach (MonsterInformation information in document.information.monsters)
            {
                Assert.That(definitionsById.TryGetValue(information.id, out MonsterDefinition definition),
                    Is.True, "Missing combat definition for " + information.id);
                Assert.That(definition.VisualPrefab != null, Is.True,
                    information.id + " needs a valid combat visual prefab reference");
                Assert.That(string.IsNullOrWhiteSpace(definition.DisplayName), Is.False,
                    information.id + " needs its trait-screen display name");
                Assert.That(definition.CreateSnapshot(80).IsValid, Is.True,
                    information.id + " needs a valid combat snapshot for its trait summary");
                Assert.That(string.IsNullOrWhiteSpace(
                    definition.BuildTraitDescription(baselineSnapshot)), Is.False,
                    information.id + " needs a user-facing summary of its combat behavior");
                Assert.That(definition.MaxHealth, Is.EqualTo(information.hitPoints), information.id + " HP");
                Assert.That(definition.SpawnIntervalSeconds,
                    Is.EqualTo(information.spawnIntervalSeconds).Within(0.001f), information.id + " spawn interval");
                Assert.That(definition.GarnetReward, Is.EqualTo(information.garnetReward), information.id + " garnet reward");
                Assert.That(definition.BonusDropAmount, Is.EqualTo(information.gemstoneAmount), information.id + " bonus drop amount");
                Assert.That(definition.BonusDropChancePercent,
                    Is.EqualTo(information.gemstoneChancePercent).Within(0.001f), information.id + " bonus drop chance");
                if (information.gemstoneAmount > 0)
                    Assert.That(definition.BonusDropCurrencyId, Is.EqualTo(information.gemstoneId),
                        information.id + " bonus drop currency");
            }
        }

        [Test]
        public void EveryPurchasedNodeUsesItsJsonEffect()
        {
            var document = GameDataDocument.Load();
            var purchased = new HashSet<string>();
            foreach (var category in document.progression.categories)
                foreach (var node in category.nodes) purchased.Add(node.id);
            var result = Build(document, purchased);
            Assert.That(result.stats.attackPower, Is.EqualTo(37));
            Assert.That(result.stats.bossDamageMultiplier, Is.EqualTo(2f).Within(0.001f));
            Assert.That(result.stats.normalFieldDurationSeconds, Is.EqualTo(30));
            Assert.That(result.skills[0].enabled, Is.True);
            Assert.That(result.skills, Has.Length.EqualTo(6));
            int[] production = { 5, 8, 8, 12, 12, 12, 16, 16, 16, 16 };
            for (int i = 0; i < result.monsters.Length; i++)
            {
                Assert.That(result.monsters[i].enabled, Is.True);
                Assert.That(result.monsters[i].productionCount, Is.EqualTo(production[i]));
            }
        }

        [Test]
        public void TornadoUnlockAndIndependentDamageAndRadiusResearchAreConfigured()
        {
            var document = GameDataDocument.Load();
            UpgradeCategoryData category = System.Array.Find(
                document.progression.categories, value => value.id == "skill.tornado");
            Assert.That(category.nodes, Has.Length.EqualTo(4));
            Assert.That(category.nodes[0].id, Is.EqualTo("skill.tornado"));
            Assert.That(category.nodes[0].operation, Is.EqualTo("enable"));
            Assert.That(category.nodes[1].statId, Is.EqualTo("damage"));
            Assert.That(category.nodes[1].prerequisiteNodeId, Is.EqualTo("skill.tornado"));
            Assert.That(category.nodes[2].statId, Is.EqualTo("radius"));
            Assert.That(category.nodes[2].prerequisiteNodeId,
                Is.EqualTo("skill.tornado.damage.01"));
            Assert.That(category.nodes[3].statId, Is.EqualTo("damage"));
            Assert.That(category.nodes[3].prerequisiteNodeId, Is.EqualTo("skill.tornado.radius.01"));
            Assert.That(Build(document, new HashSet<string> { "skill.tornado" })
                .skills[0].enabled, Is.True);
        }

        [Test]
        public void SkillResearchUsesNodesAndCurrencyWithoutBossStageGates()
        {
            GameDataDocument document = GameDataDocument.Load();
            string[] skillIds =
            {
                "skill.tornado", "skill.thunder", "skill.headshot",
                "skill.flame_exhaust", "skill.magic_ball", "skill.laser"
            };
            foreach (string skillId in skillIds)
            {
                UpgradeCategoryData category = System.Array.Find(
                    document.progression.categories, value => value.id == skillId);
                Assert.That(category, Is.Not.Null, skillId);
                UpgradeNodeData unlock = System.Array.Find(category.nodes,
                    node => node != null && node.operation == "enable");
                Assert.That(unlock, Is.Not.Null, skillId + " must have an unlock node.");
                Assert.That(unlock.id, Is.EqualTo(skillId), skillId);

                UpgradeNodeData damage = System.Array.Find(category.nodes,
                    node => node != null && node.statId == "damage");
                UpgradeNodeData radius = System.Array.Find(category.nodes,
                    node => node != null && node.statId == "radius");
                Assert.That(damage, Is.Not.Null, skillId + " needs independent damage research.");
                Assert.That(radius, Is.Not.Null, skillId + " needs independent radius research.");
                Assert.That(damage.operation, Is.EqualTo("add"), skillId);
                Assert.That(radius.operation, Is.EqualTo("add"), skillId);
                Assert.That(damage.value, Is.GreaterThan(0d), skillId);
                Assert.That(radius.value, Is.GreaterThan(0d), skillId);
            }

            GameInformation headshot = Build(document, new HashSet<string>
            {
                "skill.headshot", "skill.headshot.damage.01", "skill.headshot.radius.01"
            });
            Assert.That(headshot.skills[1].enabled, Is.True);
            var headshotNodes = System.Array.Find(document.progression.categories, category => category.id == "skill.headshot").nodes;
            var damageNode = System.Array.Find(headshotNodes, node => node.id == "skill.headshot.damage.01");
            var radiusNode = System.Array.Find(headshotNodes, node => node.id == "skill.headshot.radius.01");
            var snapshot = headshot.ToCombatSnapshot(GameInformationJson.Serialize(headshot));
            Assert.That(snapshot.Skills[1].SkillId, Is.EqualTo("skill.headshot"));
            Assert.That(snapshot.Skills[1].Unlocked, Is.True);
            Assert.That(snapshot.Skills[1].GetUpgrade("damage"), Is.EqualTo((float)damageNode.value));
            Assert.That(snapshot.Skills[1].GetUpgrade("radius"), Is.EqualTo((float)radiusNode.value));
            Assert.That(snapshot.Skills[1].GetUpgrade("count"), Is.EqualTo(damageNode.bonusCastCount + radiusNode.bonusCastCount));

            Assert.That(System.Array.Exists(document.progression.categories,
                category => category.id == SkillStatUpgrade.LegacyPetId), Is.False);
        }

        [Test]
        public void SavedCompanionUnlockIsIgnoredWhileSixCombatSkillsAndTheirUpgradesSurvive()
        {
            var document = GameDataDocument.Load();
            GameInformation old = Build(document, new HashSet<string>
                { SkillStatUpgrade.LegacyPetId, "skill.magic_ball", "skill.magic_ball.damage.01" });
            System.Array.Resize(ref old.skills, 7);
            old.skills[6] = new SkillInformation { id = SkillStatUpgrade.LegacyPetId, enabled = true };
            string json = GameInformationJson.Serialize(old);
            Assert.That(old.ToCombatSnapshot(json).Skills, Has.Count.EqualTo(6));
            Assert.That(GameInformationJson.TryDeserialize(json, out var current, out string error), Is.True, error);
            Assert.That(current.skills, Has.Length.EqualTo(6));
            var orb = System.Array.Find(current.skills, skill => skill.id == "skill.magic_ball");
            Assert.That(orb.enabled, Is.True);
            Assert.That(orb.upgrades, Is.Not.Empty);
        }

        [Test]
        public void PurchasedSkillDeltasAreSummedAndCaptured()
        {
            var document = GameDataDocument.Load();
            UpgradeCategoryData category = System.Array.Find(
                document.progression.categories,
                value => value.id == "skill.tornado");
            var nodes = new List<UpgradeNodeData>(category.nodes)
            {
                new UpgradeNodeData
                {
                    id = "skill.tornado.testCooldownA",
                    operation = "add", statId = "cooldownSeconds", value = -0.25
                },
                new UpgradeNodeData
                {
                    id = "skill.tornado.testCooldownB",
                    operation = "add", statId = "cooldownSeconds", value = -0.5
                }
            };
            category.nodes = nodes.ToArray();
            var purchased = new HashSet<string>
            {
                "skill.tornado.testCooldownA", "skill.tornado.testCooldownB"
            };
            GameInformation result = Build(document, purchased);
            Assert.That(result.skills[0].upgrades, Has.Length.EqualTo(1));
            Assert.That(result.skills[0].upgrades[0].delta,
                Is.EqualTo(-0.75f));
            var captured = result.ToCombatSnapshot(
                GameInformationJson.Serialize(result));
            result.skills[0].upgrades[0].delta = -99f;
            Assert.That(captured.Skills[0].GetUpgrade("cooldownSeconds"),
                Is.EqualTo(-0.75f));
            Assert.That(document.information.skills[0].upgrades,
                Is.Empty);
        }

        [Test]
        public void MissingTornadoUnlockIsRejected()
        {
            var document = GameDataDocument.Load();
            UpgradeCategoryData category = System.Array.Find(
                document.progression.categories, value => value.id == "skill.tornado");
            category.nodes = System.Array.FindAll(
                category.nodes, value => value.id != "skill.tornado");
            Assert.That(document.TryValidate(out _), Is.False);
        }

        [Test]
        public void LegacyPetPrerequisitesMigrateWithoutDiscardingOtherCustomCosts()
        {
            var document = GameDataDocument.Load();
            var growth = document.progression;
            var orb = System.Array.Find(growth.categories, category => category.id == "skill.magic_ball").nodes[0];
            string oldParent = orb.prerequisiteNodeId;
            orb.cost = 3456;
            orb.prerequisiteNodeId = SkillStatUpgrade.LegacyPetId + ".damage.01";
            var categories = new List<UpgradeCategoryData>(growth.categories);
            categories.Add(new UpgradeCategoryData
            {
                id = SkillStatUpgrade.LegacyPetId,
                nodes = new[] {
                    new UpgradeNodeData { id = SkillStatUpgrade.LegacyPetId, prerequisiteNodeId = oldParent },
                    new UpgradeNodeData { id = orb.prerequisiteNodeId, prerequisiteNodeId = SkillStatUpgrade.LegacyPetId }
                }
            });
            growth.categories = categories.ToArray();
            growth.RemoveLegacyPetResearch();
            Assert.That(document.TryValidate(out string error), Is.True, error);
            Assert.That(orb.prerequisiteNodeId, Is.EqualTo(oldParent));
            Assert.That(orb.cost, Is.EqualTo(3456));
        }

        [Test]
        public void BadReferencesAndCyclesCannotBecomeACombatDocument()
        {
            var document = GameDataDocument.Load();
            document.progression.categories[0].nodes[1].prerequisiteNodeId = "missing";
            Assert.That(document.TryValidate(out _), Is.False);
            document.progression.categories[0].nodes[1].prerequisiteNodeId = document.progression.categories[0].nodes[1].id;
            Assert.That(document.TryValidate(out _), Is.False);
        }

        [Test]
        public void InvalidEffectsPoliciesAndMissingSectionsAreRejected()
        {
            var document = GameDataDocument.Load();
            document.progression.savedProgressPolicy = "eraseSave";
            Assert.That(document.TryValidate(out _), Is.False);
            document = GameDataDocument.Load();
            document.progression.categories[2].nodes[1].value = 1;
            Assert.That(document.TryValidate(out _), Is.False);
            Assert.That(GameDataDocument.TryParse("{}", "{}", out _, out _), Is.False);
            Assert.That(GameDataDocument.TryParse(null, null, out _, out _), Is.False);
        }
    }
}
