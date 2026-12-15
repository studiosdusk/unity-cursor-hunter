using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using UnityEngine;

namespace CursorHunter.App
{
    /// <summary>Copies only acquired card data and binds trait visuals at the App boundary.</summary>
    public sealed class TraitCardCombatLoadout
    {
        private readonly IReadOnlyList<ITraitCombatEffectSnapshot> effects;
        private readonly Dictionary<string, GameObject> chestVisuals;
        private readonly Dictionary<string, GameObject> explosionVisuals;
        private readonly Dictionary<string, Sprite> markSprites;
        private readonly Dictionary<string, GameObject> flameZoneVisuals;
        private TraitCardCombatLoadout(List<ITraitCombatEffectSnapshot> effects, Dictionary<string, GameObject> visuals,
            Dictionary<string, GameObject> explosions, Dictionary<string, Sprite> marks,
            Dictionary<string, GameObject> flameZones)
        { this.effects = Array.AsReadOnly(effects.ToArray()); chestVisuals = visuals; explosionVisuals = explosions;
          markSprites = marks; flameZoneVisuals = flameZones; }
        public IReadOnlyList<ITraitCombatEffectSnapshot> Effects => effects;
        public bool TryGetChestVisual(string cardId, out GameObject visual) => chestVisuals.TryGetValue(cardId, out visual);
        public bool TryGetBombVisual(string cardId, out GameObject visual) => chestVisuals.TryGetValue(cardId, out visual);
        public bool TryGetExplosionVisual(string cardId, out GameObject visual) =>
            explosionVisuals.TryGetValue(cardId, out visual);
        public bool TryGetMarkSprite(string cardId, out Sprite sprite) => markSprites.TryGetValue(cardId, out sprite);
        /// <summary>The optional ball image of a circle ball card (shares the card-keyed sprite map).</summary>
        public bool TryGetCircleBallSprite(string cardId, out Sprite sprite) => markSprites.TryGetValue(cardId, out sprite);
        public bool TryGetFlameZoneVisual(string cardId, out GameObject visual) =>
            flameZoneVisuals.TryGetValue(cardId, out visual);

        public static TraitCardCombatLoadout Capture(TraitScreenController progression)
        {
            var effects = new List<ITraitCombatEffectSnapshot>();
            var visuals = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var explosions = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var marks = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            var flameZones = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            if (progression == null || !progression.UsesNewTraitCardSystem)
                return new TraitCardCombatLoadout(effects, visuals, explosions, marks, flameZones);

            foreach (string id in progression.TraitCards.OwnedIds)
            {
                TraitCardDefinition card = progression.GetTraitCard(id);
                if (card == null) throw new InvalidOperationException("Missing acquired trait card: " + id);
                if (!card.TryValidate(out string error))
                    throw new InvalidOperationException("Invalid acquired trait card " + id + ": " + error);
                TraitCardGameplayDefinition gameplay = card.gameplay;
                ITraitCombatEffectSnapshot effect;
                switch (gameplay.effectKind)
                {
                    case TraitCardEffectKind.PiggyBank:
                        int stage = Math.Max(1, progression.HighestBossStageCleared);
                        var boss = Array.Find(Resources.LoadAll<BossDefinition>("BossDefinitions"),
                            item => item != null && item.Stage == stage);
                        if (boss == null) throw new InvalidOperationException($"Missing boss reward table {stage}");
                        effect = new PiggyBankTraitSnapshot(id, progression.PiggyBankProgress,
                            gameplay.piggyBank.killThreshold, boss.CreateClearRewards(progression.CanHarvestGemstone));
                        break;
                    case TraitCardEffectKind.BattleRewardMultiplier:
                        effect = new BattleRewardTraitSnapshot(id, gameplay.rewardMultiplier.diceSides,
                            gameplay.rewardMultiplier.winningFace,
                            gameplay.rewardMultiplier.rewardMultiplier);
                        break;
                    case TraitCardEffectKind.TreasureChestAtBattleStart:
                        var chest = gameplay.treasureChest;
                        effect = new TreasureChestTraitSnapshot(id, chest.chancePercent, chest.spawnCount,
                            chest.monsterDefinition.CreateSnapshot(chest.spawnCount, chest.spawnCount));
                        visuals.Add(id, chest.monsterDefinition.VisualPrefab);
                        break;
                    case TraitCardEffectKind.PeriodicCursorRangeBoost:
                        var range = gameplay.cursorRange;
                        effect = new CursorRangeTraitSnapshot(id, range.intervalSeconds, range.chancePercent,
                            range.durationSeconds, range.rangeIncreasePercent);
                        break;
                    case TraitCardEffectKind.PermanentCursorRangeBonus:
                        effect = new PermanentCursorRangeTraitSnapshot(id, gameplay.permanentCursorRange.rangeIncreasePercent);
                        break;
                    case TraitCardEffectKind.NormalMonsterExperienceBonus:
                        effect = new NormalExperienceTraitSnapshot(id, gameplay.normalMonsterExperience.bonusPercent);
                        break;
                    case TraitCardEffectKind.NormalMonsterKillExplosion:
                        var explosion = gameplay.killExplosion;
                        effect = new KillExplosionTraitSnapshot(id, explosion.chancePercent,
                            explosion.attackDamageMultiplier, explosion.areaSize.x, explosion.areaSize.y,
                            explosion.delaySeconds, explosion.effectScale, explosion.effectDurationSeconds,
                            explosion.sortingOrder, explosion.poolSize);
                        explosions.Add(id, explosion.effectPrefab);
                        break;
                    case TraitCardEffectKind.PeriodicMonsterBombMark:
                        var bomb = gameplay.bombMark;
                        effect = new BombMarkTraitSnapshot(bomb.intervalSeconds,
                            new KillExplosionTraitSnapshot(id, 100f, bomb.attackDamageMultiplier,
                                bomb.areaSize.x, bomb.areaSize.y, bomb.delaySeconds, bomb.effectScale,
                                bomb.effectDurationSeconds, bomb.sortingOrder, bomb.poolSize),
                            bomb.markScale, bomb.markHeightOffset, bomb.markPulseAmount, bomb.markPulseSpeed,
                            bomb.markBobHeight, bomb.markBobSpeed, bomb.markSortingOrder);
                        explosions.Add(id, bomb.effectPrefab);
                        marks.Add(id, bomb.markSprite);
                        break;
                    case TraitCardEffectKind.CriticalHitDamageBurst:
                        var burst = gameplay.criticalBurst;
                        effect = new CriticalBurstTraitSnapshot(id, burst.chancePercent, burst.damageMultiplier,
                            burst.damageTextScale);
                        break;
                    case TraitCardEffectKind.BossCriticalMultiplierBonus:
                        effect = new BossCriticalBonusTraitSnapshot(id,
                            gameplay.bossCriticalBonus.criticalMultiplierBonus);
                        break;
                    case TraitCardEffectKind.BattleCriticalGuarantee:
                        var guarantee = gameplay.criticalGuarantee;
                        effect = new CriticalGuaranteeTraitSnapshot(id, guarantee.chancePercent,
                            guarantee.criticalChancePercent);
                        break;
                    case TraitCardEffectKind.FinalSecondsRewardBonus:
                        effect = new FeverTimeTraitSnapshot(id, gameplay.feverTime.durationSeconds,
                            gameplay.feverTime.rewardMultiplier);
                        break;
                    case TraitCardEffectKind.BattleStartFlameZone:
                        var flame = gameplay.flameZone;
                        effect = new FlameZoneTraitSnapshot(id, flame.spawnCount, flame.radius,
                            flame.tickIntervalSeconds, flame.attackDamageMultiplier, flame.effectScale,
                            flame.effectHeightOffset, flame.sortingOrder);
                        flameZones.Add(id, flame.effectPrefab);
                        break;
                    case TraitCardEffectKind.BattleStartBombField:
                        var field = gameplay.bombField;
                        effect = new BombFieldTraitSnapshot(field.minSpawnCount, field.maxSpawnCount,
                            field.minSpacing, field.healthAttackMultiplier,
                            field.monsterDefinition.CreateSnapshot(field.maxSpawnCount, field.maxSpawnCount),
                            new KillExplosionTraitSnapshot(id, 100f, field.attackDamageMultiplier,
                                field.areaSize.x, field.areaSize.y, field.fuseSeconds, field.effectScale,
                                field.effectDurationSeconds, field.sortingOrder, field.maxSpawnCount));
                        visuals.Add(id, field.monsterDefinition.VisualPrefab);
                        explosions.Add(id, field.effectPrefab);
                        break;
                    case TraitCardEffectKind.BattleStartCircleBalls:
                        var ball = gameplay.circleBall;
                        effect = new CircleBallTraitSnapshot(id, ball.ballCount, ball.orbitRadiusMultiplier,
                            ball.rotationDegreesPerSecond, ball.attackDamageMultiplier, ball.hitIntervalSeconds,
                            ball.ballRadius, ball.ballColor.r, ball.ballColor.g, ball.ballColor.b, ball.ballColor.a,
                            ball.sortingOrder, ball.visualScale, ball.glowPulsePeriod, ball.glowPulseAlpha,
                            ball.glowPulseScale, ball.trailSeconds, ball.hitPunchScale, ball.hitPunchSeconds,
                            ball.sparkSeconds, ball.sparkScale, ball.appearSeconds, ball.fadeSeconds,
                            ball.glowScale, ball.glowOpacity, ball.trailOpacity, ball.trailWidth);
                        if (ball.ballSprite != null) marks.Add(id, ball.ballSprite);
                        break;
                    default:
                        throw new InvalidOperationException("Unsupported trait effect: " + gameplay.effectKind);
                }
                if (!effect.IsValid) throw new InvalidOperationException("Invalid trait combat snapshot: " + id);
                effects.Add(effect);
            }
            return new TraitCardCombatLoadout(effects, visuals, explosions, marks, flameZones);
        }
    }
}
