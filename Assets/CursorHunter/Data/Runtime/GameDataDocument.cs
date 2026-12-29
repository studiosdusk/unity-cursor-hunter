using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Data
{
    /// <summary>
    /// Loads combat information and growth configuration. Main-scene cursor
    /// defaults can override the file's cursor core values before upgrades resolve.
    /// </summary>
    [Serializable]
    public sealed class GameDataDocument
    {
        public int documentVersion;
        public string locale;
        public string description;
        [NonSerialized] public GameInformation information;
        public ProgressionDefinition progression;
        public EntityTextDefinition[] entities;

        public const string RuntimeResourcePath = "GameData/game-data.en";
        public const string ProgressionResourcePath = "GameData/progression-config.en";

        private static readonly Dictionary<string, long> Version5MonsterHealth = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            { "monster.02", 15 },
            { "monster.03", 20 },
            { "monster.04", 30 },
            { "monster.05", 45 },
            { "monster.06", 60 },
            { "monster.07", 85 },
            { "monster.08", 100 },
            { "monster.09", 120 },
            { "monster.10", 180 }
        };

        private static readonly Dictionary<string, long> Version6MonsterHealth = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            { "monster.02", 23 }, { "monster.03", 30 }, { "monster.04", 45 },
            { "monster.05", 68 }, { "monster.06", 90 }, { "monster.07", 128 },
            { "monster.08", 150 }, { "monster.09", 180 }, { "monster.10", 270 }
        };

        private static readonly Dictionary<string, long> Version7MonsterHealth = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            { "monster.04", 52 }, { "monster.05", 78 }, { "monster.06", 99 }, { "monster.07", 150 },
            { "monster.08", 165 }, { "monster.09", 198 }, { "monster.10", 297 }
        };

        private static readonly Dictionary<string, long> Version8MonsterHealth = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            { "monster.06", 149 }, { "monster.07", 225 }, { "monster.08", 248 },
            { "monster.09", 297 }, { "monster.10", 446 }
        };

        private static readonly Dictionary<string, long> Version9MonsterHealth = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            { "monster.06", 149 }, { "monster.07", 293 }, { "monster.08", 323 },
            { "monster.09", 387 }, { "monster.10", 580 }
        };

        public static GameDataDocument Load()
        {
            var asset = Resources.Load<TextAsset>(RuntimeResourcePath);
            if (asset == null) throw new InvalidOperationException("Missing English runtime game data.");
            var config = Resources.Load<TextAsset>(ProgressionResourcePath);
            if (config == null) throw new InvalidOperationException("Missing progression configuration.");
            if (!TryParse(asset.text, config.text, out var document, out var error)) throw new InvalidOperationException(error);
            return document;
        }

        // Older balance patches stored the whole document, including values the player never edited.
        public bool UpgradeResearchBalanceOverride(GameInformation saved)
        {
            const int tieredResearchVersion = 5;
            const int monsterHealthVersion = 10;
            const int restoredRadiusVersion = 12;
            int targetVersion = Math.Min(information.balanceVersion, restoredRadiusVersion);
            if (targetVersion < tieredResearchVersion || saved.balanceVersion >= targetVersion)
                return false;

            if (saved.balanceVersion < tieredResearchVersion)
                ApplyTieredResearchDefaults(saved);
            else if (saved.balanceVersion < monsterHealthVersion)
            {
                var defaults = saved.balanceVersion switch
                {
                    5 => Version5MonsterHealth,
                    6 => Version6MonsterHealth,
                    7 => Version7MonsterHealth,
                    8 => Version8MonsterHealth,
                    _ => Version9MonsterHealth
                };
                foreach (var monster in saved.monsters)
                {
                    if (!defaults.TryGetValue(monster.id, out long previous) || monster.hitPoints != previous)
                        continue;
                    var basis = Array.Find(information.monsters, item => item.id == monster.id);
                    if (basis != null) monster.hitPoints = basis.hitPoints;
                }
            }

            // Only v11 wrote the display level into the combat default.
            if (targetVersion >= restoredRadiusVersion && saved.balanceVersion == 11 &&
                saved.stats.attackRadiusWorldUnits == 1f)
                saved.stats.attackRadiusWorldUnits = information.stats.attackRadiusWorldUnits;
            saved.balanceVersion = targetVersion;
            return true;
        }

        private void ApplyTieredResearchDefaults(GameInformation saved)
        {
            saved.stats.attackPower = information.stats.attackPower;
            saved.stats.attackRadiusWorldUnits = information.stats.attackRadiusWorldUnits;
            saved.stats.attackCooldownSeconds = information.stats.attackCooldownSeconds;
            saved.stats.criticalChancePercent = information.stats.criticalChancePercent;
            saved.stats.bossDamageMultiplier = information.stats.bossDamageMultiplier;
            saved.stats.normalFieldDurationSeconds = information.stats.normalFieldDurationSeconds;
            saved.rules.criticalDamageMultiplier = information.rules.criticalDamageMultiplier;
            foreach (var monster in saved.monsters)
            {
                var basis = Array.Find(information.monsters, item => item.id == monster.id);
                if (basis == null) continue;
                monster.hitPoints = basis.hitPoints;
                monster.productionCount = basis.productionCount;
                monster.spawnIntervalSeconds = basis.spawnIntervalSeconds;
                monster.garnetReward = basis.garnetReward;
                monster.gemstoneId = basis.gemstoneId;
                monster.gemstoneAmount = basis.gemstoneAmount;
                monster.gemstoneChancePercent = basis.gemstoneChancePercent;
            }
            foreach (var skill in saved.skills)
            {
                if (skill.id == "skill.pet_baby_dragon" || skill.upgrades == null) continue;
                skill.upgrades = Array.FindAll(skill.upgrades, item => item.statId != "damage" &&
                    item.statId != "damageMultiplier" && item.statId != "splashDamageMultiplier" &&
                    item.statId != "count" && (skill.id != "skill.headshot" || item.statId != "bossDamageMultiplier"));
            }
        }

        public static bool TryParse(string informationJson, string configurationJson, out GameDataDocument document, out string error)
        {
            document = null;
            error = "";
            if (string.IsNullOrWhiteSpace(configurationJson) || configurationJson.Length > 4 * 1024 * 1024)
            { error = "Empty/oversized game data document."; return false; }
            try
            {
                if (!GameInformationJson.TryDeserialize(informationJson, out var information, out error)) return false;
                var candidate = JsonUtility.FromJson<GameDataDocument>(configurationJson);
                if (candidate == null) { error = "Missing progression configuration."; return false; }
                candidate.information = information;
                candidate.progression?.RemoveLegacyPetResearch();
                if (!candidate.TryValidate(out error)) return false;
                document = candidate;
                return true;
            }
            catch (Exception exception) { error = exception.Message; return false; }
        }

        public EntityTextDefinition FindEntity(string id)
        {
            if (entities != null) foreach (var entity in entities) if (entity != null && entity.id == id) return entity;
            return null;
        }

        public bool TryValidate(out string error)
        {
            error = "";
            if (documentVersion != 2 || locale != "en" || information == null ||
                progression == null || entities == null)
                return Fail("Missing game document sections/version/locale.", out error);
            if (!information.TryValidate(out error)) return false;
            if (progression.categories == null)
                return Fail("Missing progression categories.", out error);
            if (progression.categories.Length != 22)
                return Fail("Expected 22 progression categories, found " + progression.categories.Length + ".", out error);
            if (progression.bossRewards == null || progression.bossRewards.Length != 5 ||
                (progression.savedProgressPolicy != "overlay" && progression.savedProgressPolicy != "fileOnly"))
                return Fail("Invalid progression rewards or save settings.", out error);
            var entityIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entity in entities)
                if (entity == null || string.IsNullOrWhiteSpace(entity.id) || string.IsNullOrWhiteSpace(entity.displayName) ||
                    !entityIds.Add(entity.id)) return Fail("Invalid/duplicate entity text.", out error);
            var categories = new HashSet<string>(StringComparer.Ordinal);
            var nodes = new Dictionary<string, UpgradeNodeData>(StringComparer.Ordinal);
            var currencies = new HashSet<string>(StringComparer.Ordinal);
            foreach (var gem in information.gemstones) currencies.Add(gem.id);
            foreach (var category in progression.categories)
            {
                if (category == null || string.IsNullOrWhiteSpace(category.id) || !categories.Add(category.id) ||
                    !entityIds.Contains(category.id) || category.nodes == null || category.nodes.Length == 0 ||
                    (category.tab != "stats" && category.tab != "skills" && category.tab != "monsters"))
                    return Fail("Invalid category.", out error);
                foreach (var node in category.nodes)
                {
                    if (node == null || string.IsNullOrWhiteSpace(node.id) || nodes.ContainsKey(node.id) ||
                        string.IsNullOrWhiteSpace(node.displayName) || node.cost < 0 || !currencies.Contains(node.currencyId) ||
                        !ValidNodeCosts(node, currencies) || !ValidEffect(category, node))
                        return Fail("Invalid node/effect in " + category.id, out error);
                    if (!string.IsNullOrEmpty(node.prerequisiteNodeId) && !nodes.ContainsKey(node.prerequisiteNodeId))
                        return Fail("Nodes must follow prerequisite order: " + node.id, out error);
                    nodes.Add(node.id, node);
                }
            }
            string[] statIds = { "stat.attack", "stat.radius", "stat.cooldown", "stat.critical", "stat.fieldDuration", "stat.boss" };
            foreach (var id in statIds)
                if (!categories.Contains(id)) return Fail("Missing stat category: " + id, out error);
            foreach (var category in progression.categories)
            {
                string expectedTab = Array.IndexOf(statIds, category.id) >= 0 ? "stats" :
                    category.id.StartsWith("skill.", StringComparison.Ordinal) ? "skills" :
                    category.id.StartsWith("monster.", StringComparison.Ordinal) ? "monsters" : string.Empty;
                if (category.tab != expectedTab) return Fail("Category in wrong tab.", out error);
            }
            if (nodes.Count > 1000) return Fail("Node budget exceeded.", out error);
            foreach (var node in nodes.Values)
            {
                var visited = new HashSet<string>(StringComparer.Ordinal) { node.id };
                string prerequisite = node.prerequisiteNodeId;
                while (!string.IsNullOrEmpty(prerequisite))
                {
                    if (!visited.Add(prerequisite) || !nodes.TryGetValue(prerequisite, out var parent))
                        return Fail("Missing/cyclic prerequisite: " + node.id, out error);
                    prerequisite = parent.prerequisiteNodeId;
                }
            }
            foreach (var gem in information.gemstones)
                if (!entityIds.Contains(gem.id)) return Fail("Missing gemstone text.", out error);
            foreach (var monster in information.monsters)
                if (!categories.Contains(monster.id) || FindEntity(monster.id) == null ||
                    string.IsNullOrWhiteSpace(FindEntity(monster.id).prefabKey))
                    return Fail("Missing monster/category/visual key.", out error);
            string[] purchasableSkills =
            {
                "skill.tornado", "skill.thunder", "skill.headshot",
                "skill.flame_exhaust", "skill.magic_ball", "skill.laser"
            };
            for (int i = 0; i < purchasableSkills.Length; i++)
            {
                string skillId = purchasableSkills[i];
                if (!categories.Contains(skillId))
                    return Fail("Missing skill category: " + skillId, out error);
                if (!nodes.ContainsKey(skillId))
                    return Fail("Missing skill unlock node: " + skillId, out error);
            }
            for (int i = 0; i < progression.bossRewards.Length; i++)
            {
                var boss = progression.bossRewards[i];
                if (boss == null || boss.tier != i + 1 || boss.id != "boss.v" + (i + 1) ||
                    boss.garnetReward < 0 || boss.gemstoneAmount < 0 || !currencies.Contains(boss.gemstoneId))
                    return Fail("Invalid boss rewards.", out error);
            }
            return true;
        }

        private static bool ValidEffect(UpgradeCategoryData category, UpgradeNodeData node)
        {
            if (!Finite(node.value, -1000000000000d, 1000000000000d)) return false;
            if (node.bonusCastCount < 0 || node.bonusCastCount > 4 ||
                (node.bonusCastCount > 0 && (category.tab != "skills" || node.operation != "add" ||
                    !SkillStatUpgrade.IsAllowed(category.id, "count")))) return false;
            switch (category.tab)
            {
                case "stats":
                    // Baseline nodes can be gated research choices. The flag
                    // controls whether a node begins purchased; it does not
                    // determine whether its authored baseline effect is valid.
                    if (node.operation == "baseline") return node.cost == 0;
                    switch (category.id)
                    {
                        case "stat.attack":
                            return node.operation == "add" && node.value >= 0 &&
                                   node.value == Math.Floor(node.value);
                        case "stat.radius":
                            return node.operation == "add" && node.value > 0;
                        case "stat.cooldown":
                            return node.operation == "add" && node.value < 0;
                        case "stat.critical":
                            return node.operation == "add" && node.value >= 0;
                        case "stat.fieldDuration":
                            return node.operation == "set" && node.value >= 15 &&
                                   node.value <= 30;
                        case "stat.boss":
                            return node.operation == "add" && node.value >= 0;
                        default: return false;
                    }
                case "skills":
                    if (!SkillStatUpgrade.IsKnownSkill(category.id)) return false;
                    if (node.id == category.id && node.operation == "enable")
                        return true;
                    return node.operation == "add" &&
                        node.id.StartsWith(category.id + ".", StringComparison.Ordinal) &&
                        SkillStatUpgrade.IsAllowed(category.id, node.statId) &&
                        ((node.statId != "count" && node.statId != "simultaneousHits") ||
                         node.value == Math.Floor(node.value));
                case "monsters":
                    return (node.id == category.id && node.operation == "enable") ||
                        (node.id.StartsWith(category.id + ".production.", StringComparison.Ordinal) && node.operation == "set" &&
                         node.value >= 1 && node.value <= 16 && node.value == Math.Floor(node.value));
                default: return false;
            }
        }

        private static bool ValidNodeCosts(UpgradeNodeData node, HashSet<string> currencies)
        {
            if (node.costs == null || node.costs.Length == 0) return true;
            if (node.costs.Length > 5) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (UpgradeNodeCostData cost in node.costs)
                if (cost == null || string.IsNullOrWhiteSpace(cost.currencyId) ||
                    cost.amount <= 0 || !currencies.Contains(cost.currencyId) ||
                    !seen.Add(cost.currencyId)) return false;
            return true;
        }

        private static bool Finite(double value, double min, double max) =>
            !double.IsNaN(value) && !double.IsInfinity(value) && value >= min && value <= max;
        private static bool Fail(string message, out string error) { error = message; return false; }
    }

    [Serializable] public sealed class ProgressionDefinition
    {
        // Older balance patches store the entire tree, including prerequisites on pet research.
        public void RemoveLegacyPetResearch()
        {
            if (categories == null) return;
            var pet = Array.Find(categories, category => category?.id == SkillStatUpgrade.LegacyPetId);
            if (pet?.nodes == null) return;
            var oldIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in pet.nodes)
                if (node?.id != null) oldIds.Add(node.id);
            string prerequisite = Array.Find(pet.nodes, node => node?.id == pet.id)?.prerequisiteNodeId;
            categories = Array.FindAll(categories, category => category != pet);
            foreach (var category in categories)
            {
                if (category?.nodes == null) continue;
                foreach (var node in category.nodes)
                    if (node != null && oldIds.Contains(node.prerequisiteNodeId))
                        node.prerequisiteNodeId = prerequisite;
            }
        }

        public string savedProgressPolicy;
        public UpgradeCategoryData[] categories;
        public BossRewardData[] bossRewards;
    }
    [Serializable] public sealed class UpgradeCategoryData
    {
        public string id;
        public string tab;
        public UpgradeNodeData[] nodes;
    }
    [Serializable] public sealed class UpgradeNodeData
    {
        public string id;
        public string displayName;
        public string description;
        public string valueLabel;
        public int cost;
        public string currencyId;
        public UpgradeNodeCostData[] costs;
        public string prerequisiteNodeId;
        public bool startsUnlocked;
        public string operation;
        public string statId;
        public int bonusCastCount;
        public double value;
    }
    [Serializable] public sealed class UpgradeNodeCostData
    {
        public string currencyId;
        public int amount;
    }
    [Serializable] public sealed class BossRewardData
    {
        public string id;
        public int tier;
        public long garnetReward;
        public string gemstoneId;
        public long gemstoneAmount;
    }
    [Serializable] public sealed class EntityTextDefinition
    {
        public string id;
        public string displayName;
        public string description;
        public string prefabKey;
    }
}
