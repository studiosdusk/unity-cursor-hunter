using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using CursorHunter.Data;
using CursorHunter.Progression;
using UnityEngine;

namespace CursorHunter.App
{
    /// <summary>Copies only acquired card data and binds chest visuals at the App boundary.</summary>
    public sealed class TraitCardCombatLoadout
    {
        private readonly IReadOnlyList<ITraitCombatEffectSnapshot> effects;
        private readonly Dictionary<string, GameObject> chestVisuals;
        private readonly Dictionary<string, GameObject> explosionVisuals;
        private readonly Dictionary<string, Sprite> markSprites;
        private TraitCardCombatLoadout(List<ITraitCombatEffectSnapshot> effects, Dictionary<string, GameObject> visuals,
            Dictionary<string, GameObject> explosions, Dictionary<string, Sprite> marks)
        { this.effects = Array.AsReadOnly(effects.ToArray()); chestVisuals = visuals; explosionVisuals = explosions;
          markSprites = marks; }
        public IReadOnlyList<ITraitCombatEffectSnapshot> Effects => effects;
        public bool TryGetChestVisual(string cardId, out GameObject visual) => chestVisuals.TryGetValue(cardId, out visual);
        public bool TryGetExplosionVisual(string cardId, out GameObject visual) =>
            explosionVisuals.TryGetValue(cardId, out visual);
        public bool TryGetMarkSprite(string cardId, out Sprite sprite) => markSprites.TryGetValue(cardId, out sprite);

        public static TraitCardCombatLoadout Capture(TraitScreenController progression)
        {
            var effects = new List<ITraitCombatEffectSnapshot>();
            var visuals = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var explosions = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var marks = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            if (progression == null || !progression.UsesNewTraitCardSystem)
                return new TraitCardCombatLoadout(effects, visuals, explosions, marks);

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
                    case TraitCardEffectKind.BattleRewardMultiplier:
                        effect = new BattleRewardTraitSnapshot(id, gameplay.rewardMultiplier.chancePercent,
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
                    default:
                        throw new InvalidOperationException("Unsupported trait effect: " + gameplay.effectKind);
                }
                if (!effect.IsValid) throw new InvalidOperationException("Invalid trait combat snapshot: " + id);
                effects.Add(effect);
            }
            return new TraitCardCombatLoadout(effects, visuals, explosions, marks);
        }
    }
}
