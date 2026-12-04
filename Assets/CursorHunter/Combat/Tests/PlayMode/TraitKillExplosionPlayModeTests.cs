using System.Collections;
using System.Collections.Generic;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitKillExplosionPlayModeTests
    {
        [UnityTest]
        public IEnumerator KillExplosionDamagesNearbyMonstersOnceWithoutChaining()
        {
            var objects = new List<GameObject>();
            try
            {
                var prefab = new GameObject("ExplosionTemplate");
                objects.Add(prefab);
                prefab.AddComponent<BoxCollider2D>().isTrigger = true;
                prefab.AddComponent<KillExplosionEffect>();
                new GameObject("Visual").transform.SetParent(prefab.transform, false);

                var root = new GameObject("ExplosionCombat");
                objects.Add(root);
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 30);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new KillExplosionTraitSnapshot("trait.explosion", 100, 5, 4, 4, .1f, 1, 1, 210, 2) }), Is.True);
                Assert.That(combat.ConfigureTraitExplosionVisual("trait.explosion", prefab), Is.True);
                Assert.That(combat.PooledTraitExplosionCount, Is.EqualTo(2));
                Assert.That(combat.CommitStart(), Is.True);

                MonsterCombatTarget Spawn(float x, long health)
                {
                    var obj = new GameObject("ExplosionTarget");
                    objects.Add(obj);
                    obj.transform.position = new Vector3(x, 500f, 0f);
                    obj.AddComponent<BoxCollider2D>().size = Vector2.one;
                    var target = obj.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.explosion", "test", health, 1, 1, 1, 1),
                        request.RunId);
                    return target;
                }

                var first = Spawn(0f, 1);
                var weakNeighbour = Spawn(1.5f, 1);
                var sturdyNeighbour = Spawn(-1.5f, 1000);
                // Outside the first area, but inside an area centred on the weak neighbour.
                var chainCandidate = Spawn(3.2f, 1000);

                Assert.That(combat.TryApplySkillDamage(request.RunId, first, 100), Is.True);
                Assert.That(sturdyNeighbour.CurrentHealth, Is.EqualTo(1000),
                    "The explosion waits for the combat clock.");
                combat.AdvanceTime(.2f);
                Assert.That(weakNeighbour.IsActive, Is.False);
                long afterExplosion = sturdyNeighbour.CurrentHealth;
                Assert.That(afterExplosion, Is.LessThan(1000));
                Assert.That(combat.ActiveTraitExplosionCount, Is.EqualTo(1));
                combat.AdvanceTime(.2f);
                combat.AdvanceTime(1f);
                Assert.That(sturdyNeighbour.CurrentHealth, Is.EqualTo(afterExplosion), "One explosion hits once.");
                Assert.That(chainCandidate.CurrentHealth, Is.EqualTo(1000), "Explosion kills never explode again.");
                Assert.That(combat.ActiveTraitExplosionCount, Is.Zero);
                Assert.That(combat.DefeatedCount, Is.EqualTo(2));
                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Discard, out _),
                    Is.True);
                Assert.That(combat.PooledTraitExplosionCount, Is.Zero);
            }
            finally
            {
                foreach (var obj in objects) if (obj != null) Object.Destroy(obj);
            }
            yield return null;
        }
    }
}
