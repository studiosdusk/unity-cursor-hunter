using System;
using System.Collections.Generic;
using System.Linq;
using CursorHunter.Contracts;

namespace CursorHunter.Progression.ResearchPrototype
{
    /// <summary>Resolves saved placement ranks into additive combat deltas without reading UI state.</summary>
    public static class ResearchEffectCalculator
    {
        /// <summary>Checks the scene-authored map before purchases or combat snapshots.</summary>
        public static void ValidateMap(ResearchTestNode[] nodes)
        {
            if (nodes == null) throw new InvalidOperationException("Research map is missing.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var members = new HashSet<ResearchTestNode>();
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (ResearchTestNode node in nodes)
            {
                if (node == null || string.IsNullOrWhiteSpace(node.placementId) || !ids.Add(node.placementId))
                    throw new InvalidOperationException("Research map contains a missing or duplicate placement ID.");
                members.Add(node);
                if (node.definition == null) throw new InvalidOperationException("Research placement has no definition: " + node.placementId);
                if (!node.definition.TryValidateGameplay(out string error))
                    throw new InvalidOperationException("Invalid research definition " + node.placementId + ": " + error);
                var game = node.definition.gameplay;
                string key = game.UniquePlacementKey;
                if (key != null && !unique.Add(key))
                    throw new InvalidOperationException("Duplicate unique research effect: " + key);
            }
            foreach (ResearchTestNode node in nodes)
            {
                int count = node.prerequisites == null ? 0 : node.prerequisites.Length;
                if (node.requiredPrerequisites < 0 || node.requiredPrerequisites > count)
                    throw new InvalidOperationException("Research prerequisite count is invalid: " + node.placementId);
                var seen = new HashSet<ResearchTestNode>();
                if (node.prerequisites != null)
                    foreach (ResearchTestNode prerequisite in node.prerequisites)
                        if (prerequisite == null || !members.Contains(prerequisite) || !seen.Add(prerequisite))
                            throw new InvalidOperationException("Research prerequisite is missing or duplicated: " + node.placementId);
            }
            var visiting = new HashSet<ResearchTestNode>();
            var visited = new HashSet<ResearchTestNode>();
            void Visit(ResearchTestNode node)
            {
                if (visited.Contains(node)) return;
                if (!visiting.Add(node)) throw new InvalidOperationException("Research prerequisites contain a cycle: " + node.placementId);
                if (node.prerequisites != null)
                    foreach (ResearchTestNode prerequisite in node.prerequisites) Visit(prerequisite);
                visiting.Remove(node);
                visited.Add(node);
            }
            foreach (ResearchTestNode node in nodes) Visit(node);
        }

        public static CursorCombatStatBonusesSnapshot Calculate(ResearchTestNode[] nodes, Func<string, int> rankByPlacement)
        {
            if (nodes == null || rankByPlacement == null) throw new ArgumentNullException("Research map or rank lookup is missing.");
            ValidateMap(nodes);
            long attack = 0L;
            float radius = 0f, interval = 0f, chance = 0f, criticalDamage = 0f, bossDamage = 0f;
            foreach (ResearchTestNode node in nodes)
            {
                ResearchDefinition definition = node.definition;
                if (definition.gameplay.kind != ResearchEffectKind.CursorStat) continue;
                int rank = Math.Clamp(rankByPlacement(node.placementId), 0, definition.MaxRank);
                if (rank == 0) continue;
                float delta = definition.GetEffectValue(rank);
                switch (definition.gameplay.target)
                {
                    case ResearchStat.Attack:
                        long add = (long)delta;
                        attack = add > long.MaxValue - attack ? long.MaxValue : attack + add;
                        break;
                    case ResearchStat.Radius: radius += delta; break;
                    case ResearchStat.Interval: interval += delta; break;
                    case ResearchStat.CriticalChance: chance += delta; break;
                    case ResearchStat.CriticalDamage: criticalDamage += delta; break;
                    case ResearchStat.BossDamage: bossDamage += delta; break;
                    default: throw new InvalidOperationException("Unsupported research target.");
                }
            }
            var result = new CursorCombatStatBonusesSnapshot(attack, radius, interval, chance, criticalDamage, bossDamage);
            if (!result.IsValid) throw new InvalidOperationException("Research effects exceed supported combat values.");
            return result;
        }

        public static void ApplyAdditional(ResearchTestNode[] nodes, Func<string, int> rankByPlacement, GameInformation information)
        {
            if (nodes == null || rankByPlacement == null || information == null) throw new ArgumentNullException();
            ValidateMap(nodes);
            var startingMonster = information.monsters?.FirstOrDefault(monster => monster?.id == ResearchGameplay.StartingMonsterId);
            if (startingMonster != null) startingMonster.enabled = true;
            var dedicatedUnlockTargets = new HashSet<string>(nodes.Select(node => node.definition.gameplay)
                .Where(game => game.IsDedicatedMonsterUnlock).Select(game => game.targetId), StringComparer.Ordinal);
            float extraFieldSeconds = 0f;
            var spawnTimeReductions = new Dictionary<MonsterInformation, double>();
            foreach (var node in nodes)
            {
                var game = node.definition.gameplay;
                int rank = Math.Clamp(rankByPlacement(node.placementId), 0, node.definition.MaxRank);
                if (rank == 0 || game.kind == ResearchEffectKind.CursorStat) continue;
                if (!RequiredTargetUnlocked(nodes, node.definition, rankByPlacement))
                    throw new InvalidOperationException("Research target is not unlocked: " + game.targetId);
                float value = node.definition.GetEffectValue(rank);
                switch (game.kind)
                {
                    case ResearchEffectKind.SkillUnlock:
                    case ResearchEffectKind.SkillStat:
                        if (game.targetId == SkillStatUpgrade.LegacyPetId) break;
                        var skill = information.skills?.FirstOrDefault(x => x != null && x.id == game.targetId);
                        if (skill == null) throw new InvalidOperationException("Missing skill: " + game.targetId);
                        if (game.kind == ResearchEffectKind.SkillUnlock) skill.enabled = true;
                        else
                        {
                            if (game.templateTier == 0 && game.IsPrimarySkillUpgrade) skill.enabled = true;
                            var upgrades = skill.upgrades?.ToList() ?? new List<SkillStatUpgradeInformation>();
                            var entry = upgrades.FirstOrDefault(x => x != null && x.statId == game.statId);
                            if (entry == null) { entry = new SkillStatUpgradeInformation { statId = game.statId }; upgrades.Add(entry); }
                            entry.delta += value;
                            skill.upgrades = upgrades.ToArray();
                        }
                        break;
                    case ResearchEffectKind.MonsterUnlock:
                    case ResearchEffectKind.MonsterProduction:
                    case ResearchEffectKind.MonsterSpawnIntervalReduction:
                    case ResearchEffectKind.MonsterValue:
                        var monster = information.monsters?.FirstOrDefault(x => x != null && x.id == game.targetId);
                        if (monster == null) throw new InvalidOperationException("Missing monster: " + game.targetId);
                        if (game.UnlocksMonster(dedicatedUnlockTargets.Contains(game.targetId))) monster.enabled = true;
                        if (game.kind == ResearchEffectKind.MonsterSpawnIntervalReduction)
                        {
                            spawnTimeReductions.TryGetValue(monster, out double seconds);
                            spawnTimeReductions[monster] = seconds + value;
                        }
                        else if (game.kind == ResearchEffectKind.MonsterValue)
                        {
                            if (monster.gemstoneId == "gem.garnet") monster.garnetReward = AddReward(monster.garnetReward, (long)value);
                            else monster.gemstoneAmount = AddReward(monster.gemstoneAmount, (long)value);
                        }
                        else if (game.kind == ResearchEffectKind.MonsterProduction)
                            monster.productionCount = Math.Max(monster.productionCount, (int)value);
                        break;
                    case ResearchEffectKind.FieldDuration:
                        if (game.templateTier > 0) extraFieldSeconds += value;
                        else information.stats.normalFieldDurationSeconds = Math.Max(information.stats.normalFieldDurationSeconds, value);
                        break;
                    default: throw new InvalidOperationException("Unsupported research effect.");
                }
            }
            if (extraFieldSeconds > 0f)
                information.stats.normalFieldDurationSeconds = Math.Min(30f, information.stats.normalFieldDurationSeconds + extraFieldSeconds);
            foreach (var pair in spawnTimeReductions)
                pair.Key.spawnIntervalSeconds = ReducedSpawnInterval(pair.Key.spawnIntervalSeconds, pair.Value);
            foreach (var gem in information.gemstones ?? Array.Empty<GemstoneInformation>())
                if (gem != null) gem.enabled = gem.id == "gem.garnet" ||
                    (information.monsters != null && information.monsters.Any(x => x != null && x.enabled && x.gemstoneId == gem.id &&
                        x.gemstoneAmount > 0 && x.gemstoneChancePercent > 0));
        }
        // Preview a single purchase without changing the live ranks, wallet or save.
        internal static (float current, float next) Preview(ResearchTestNode[] nodes, ResearchTestNode selected,
            GameInformation basis, CursorCombatStatDefaultsSnapshot? cursor = null, int extraAttack = 0)
        {
            var definition = selected.definition;
            var effect = definition.gameplay;
            var monster = effect.IsMonster
                ? basis.monsters.FirstOrDefault(item => item.id == effect.targetId) : null;
            float fieldSeconds = basis.stats.normalFieldDurationSeconds;
            float production = monster?.productionCount ?? 0;
            float skillBase = effect.statId == "count" ? 1f : 0f;
            double otherRanks = 0;
            foreach (var node in nodes)
            {
                var game = node?.definition?.gameplay;
                if (game == null || game.kind != effect.kind) continue;
                if (game.kind == ResearchEffectKind.CursorStat && game.target != effect.target) continue;
                if (game.IsMonster && game.targetId != effect.targetId) continue;
                if (game.kind == ResearchEffectKind.SkillStat)
                {
                    if (game.targetId != effect.targetId || game.statId != effect.statId) continue;
                    // Higher tiers store the previous tier's target, not the skill's starting stat.
                    if (game.templateTier == 1) skillBase = game.baselineValue;
                }
                if (node == selected || node.rank <= 0) continue;
                float value = node.definition.GetEffectValue(node.rank);
                if (game.kind == ResearchEffectKind.FieldDuration && game.templateTier == 0)
                    fieldSeconds = Math.Max(fieldSeconds, value);
                else if (game.kind == ResearchEffectKind.MonsterProduction)
                    production = Math.Max(production, value);
                else otherRanks += value;
            }

            float Resolve(int rank)
            {
                float local = definition.GetEffectValue(rank);
                double total = otherRanks + local;
                switch (effect.kind)
                {
                    case ResearchEffectKind.CursorStat:
                        float delta = (float)total;
                        var stats = basis.stats;
                        switch (effect.target)
                        {
                            case ResearchStat.Attack: return (cursor?.AttackPower ?? stats.attackPower) + (float)extraAttack + delta;
                            case ResearchStat.Radius: return (cursor?.AttackRadiusWorldUnits ?? stats.attackRadiusWorldUnits) + delta;
                            case ResearchStat.Interval: return Math.Max(CursorCombatStatLimits.MinimumAttackCooldownSeconds,
                                (cursor?.AttackCooldownSeconds ?? stats.attackCooldownSeconds) + delta);
                            case ResearchStat.CriticalChance: return Math.Clamp((cursor?.CriticalChancePercent ?? stats.criticalChancePercent) + delta,
                                0f, CursorCombatStatLimits.MaximumCriticalChancePercent);
                            case ResearchStat.CriticalDamage: return (cursor?.CriticalDamageMultiplier ?? basis.rules.criticalDamageMultiplier) + delta;
                            case ResearchStat.BossDamage: return (cursor?.BossDamageMultiplier ?? stats.bossDamageMultiplier) + delta;
                        }
                        break;
                    case ResearchEffectKind.MonsterSpawnIntervalReduction:
                        return ReducedSpawnInterval(monster?.spawnIntervalSeconds ?? effect.baselineValue, total);
                    case ResearchEffectKind.MonsterProduction:
                        return Math.Max(production, local);
                    case ResearchEffectKind.MonsterValue:
                        long reward = monster == null ? 0 : monster.gemstoneId == "gem.garnet" ? monster.garnetReward : monster.gemstoneAmount;
                        return (reward + (float)total) * (float)MonsterEconomy.GemMultiplier(effect.targetId);
                    case ResearchEffectKind.FieldDuration:
                        float duration = effect.templateTier == 0 ? Math.Max(fieldSeconds, local) : fieldSeconds;
                        float bonus = (float)(effect.templateTier == 0 ? otherRanks : total);
                        return bonus > 0f ? Math.Min(30f, duration + bonus) : duration;
                    case ResearchEffectKind.SkillStat:
                        var skill = basis.skills.FirstOrDefault(item => item.id == effect.targetId);
                        float upgrade = skill?.upgrades?.FirstOrDefault(item => item.statId == effect.statId)?.delta ?? 0f;
                        float result = skillBase + upgrade + (float)total;
                        return effect.statId == "count" ? Math.Min(5f, result) : result;
                }
                return local;
            }

            float current = Resolve(selected.rank);
            return (current, selected.rank >= definition.MaxRank ? current : Resolve(selected.rank + 1));
        }

        public static float ReducedSpawnInterval(float intervalSeconds, double reductionSeconds) =>
            Math.Max(.1f, (float)(intervalSeconds - reductionSeconds));

        private static long AddReward(long current, long amount) => current > long.MaxValue - amount ? long.MaxValue : current + amount;

        private static bool HasDedicatedMonsterUnlock(ResearchTestNode[] nodes, string monsterId) =>
            nodes.Any(node => node != null && node.definition?.gameplay is ResearchGameplay game &&
                game.targetId == monsterId && game.IsDedicatedMonsterUnlock);

        public static bool IsMonsterUnlocked(ResearchTestNode[] nodes, string monsterId, Func<string, int> rankByPlacement)
        {
            if (monsterId == ResearchGameplay.StartingMonsterId) return true;
            if (nodes == null || rankByPlacement == null) return false;
            bool hasDedicatedUnlock = HasDedicatedMonsterUnlock(nodes, monsterId);
            return nodes.Any(node => node != null && node.definition?.gameplay is ResearchGameplay game &&
                game.targetId == monsterId && game.UnlocksMonster(hasDedicatedUnlock) && rankByPlacement(node.placementId) > 0);
        }

        public static bool RequiredTargetUnlocked(ResearchTestNode[] nodes, ResearchDefinition definition, Func<string, int> rankByPlacement)
        {
            if (nodes == null || definition == null || definition.gameplay == null || rankByPlacement == null) return false;
            var game = definition.gameplay;
            bool hasDedicatedUnlock = game.IsMonster && HasDedicatedMonsterUnlock(nodes, game.targetId);
            if (!game.RequiresUnlock(true, hasDedicatedUnlock)) return true;
            bool hasUnlock = false;
            foreach (var node in nodes)
            {
                if (node == null || node.definition?.gameplay?.IsUnlockFor(game, hasDedicatedUnlock) != true) continue;
                hasUnlock = true;
                if (rankByPlacement(node.placementId) > 0) return true;
            }
            return !game.RequiresUnlock(hasUnlock, hasDedicatedUnlock);
        }
    }
}
