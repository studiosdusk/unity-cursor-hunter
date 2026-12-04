using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>The bombs one captured card asks the spawner to place at battle start.</summary>
    public readonly struct TraitBombSpawn
    {
        public TraitBombSpawn(string cardId, int count, float minSpacing, SpawnSnapshot bomb)
        { CardId = cardId; Count = count; MinSpacing = minSpacing; Bomb = bomb; }
        public string CardId { get; }
        public int Count { get; }
        public float MinSpacing { get; }
        public SpawnSnapshot Bomb { get; }
    }

    /// <summary>
    /// "Bomb field" trait cards: bombs stand on the field as monsters. Turning one red (or breaking it)
    /// lights its fuse, which sets off that card's pooled explosion. That explosion never sets off other bombs.
    /// </summary>
    public sealed partial class CombatRunController
    {
        /// <summary>Bomb health follows the cursor attack power at the time this is read.</summary>
        public IReadOnlyList<TraitBombSpawn> TraitBombSpawns
        {
            get
            {
                var result = new List<TraitBombSpawn>();
                if (_traitEffects == null) return result;
                foreach (BombFieldTraitEffect field in _traitEffects.BombFields)
                {
                    BombFieldTraitSnapshot snapshot = field.Snapshot;
                    double raw = playerCombatStatsRuntime.AttackPower * (double)snapshot.HealthAttackMultiplier;
                    long health = raw >= long.MaxValue ? long.MaxValue
                        : Math.Max(1L, (long)Math.Round(raw, MidpointRounding.AwayFromZero));
                    result.Add(new TraitBombSpawn(snapshot.CardId, field.Count, snapshot.MinSpacing,
                        snapshot.Bomb.WithMaxHealth(health)));
                }
                return result;
            }
        }

        private void LightTraitBombFuse(MonsterCombatTarget bomb)
        {
            Vector3 position = bomb.TraitBombCenter;
            bomb.Unregister();
            foreach (ExplosionLane lane in _explosionLanes)
            {
                if (lane.BombMonsterId != bomb.MonsterId) continue;
                float fuseSeconds = lane.Snapshot.DelaySeconds;
                bomb.PlayTraitBombFuse(fuseSeconds);
                lane.Pending.Enqueue(new PendingExplosion
                {
                    Position = position,
                    DueAt = _elapsedSeconds + fuseSeconds,
                    Bomb = bomb
                });
                return;
            }
            // No explosion is bound to this bomb, so only the body goes away.
            RemoveTraitBomb(bomb);
        }

        private static void RemoveTraitBomb(MonsterCombatTarget bomb)
        {
            if (bomb == null) return;
            if (Application.isPlaying)
            {
                bomb.gameObject.SetActive(false);
                Destroy(bomb.gameObject);
            }
            else DestroyImmediate(bomb.gameObject);
        }
    }
}
