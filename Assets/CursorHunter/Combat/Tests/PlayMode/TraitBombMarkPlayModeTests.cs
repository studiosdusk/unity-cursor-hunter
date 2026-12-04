using System.Collections;
using System.Collections.Generic;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitBombMarkPlayModeTests
    {
        [UnityTest]
        public IEnumerator BombMarkExplodesWhenTheMarkedMonsterIsDefeated()
        {
            var objects = new List<GameObject>();
            Sprite sprite = null;
            try
            {
                var prefab = new GameObject("ExplosionTemplate");
                objects.Add(prefab);
                prefab.AddComponent<BoxCollider2D>().isTrigger = true;
                prefab.AddComponent<KillExplosionEffect>();
                new GameObject("Visual").transform.SetParent(prefab.transform, false);
                sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * .5f);

                var root = new GameObject("BombMarkCombat");
                objects.Add(root);
                var combat = root.AddComponent<CombatRunController>();
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 30);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new BombMarkTraitSnapshot(5f,
                        new KillExplosionTraitSnapshot("trait.bomb", 100, 5, 8, 8, .1f, 1, 1, 210, 2),
                        .5f, .4f, .2f, 2, .15f, 1.2f, 260) }), Is.True);
                Assert.That(combat.ConfigureTraitExplosionVisual("trait.bomb", prefab), Is.False,
                    "A bomb mark needs its sprite.");
                Assert.That(combat.ConfigureTraitExplosionVisual("trait.bomb", prefab, sprite), Is.True);
                Assert.That(combat.CommitStart(), Is.True);

                MonsterCombatTarget Spawn(float x)
                {
                    var obj = new GameObject("BombTarget");
                    objects.Add(obj);
                    obj.transform.position = new Vector3(x, 500f, 0f);
                    obj.AddComponent<BoxCollider2D>().size = Vector2.one;
                    var target = obj.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.bomb", "test", 1000, 1, 1, 1, 1),
                        request.RunId);
                    return target;
                }

                var first = Spawn(0f);
                combat.AdvanceTime(4.9f);
                Assert.That(combat.MarkedMonster, Is.Null);
                combat.AdvanceTime(.2f);
                Assert.That(combat.MarkedMonster, Is.SameAs(first));
                Assert.That(root.transform.Find("TraitBombMark").gameObject.activeSelf, Is.True);

                var near = Spawn(3f);
                var far = Spawn(10f);
                Assert.That(combat.TryApplySkillDamage(request.RunId, first, 100000), Is.True);
                Assert.That(combat.MarkedMonster, Is.Null);
                Assert.That(near.CurrentHealth, Is.EqualTo(1000), "The explosion waits for the combat clock.");
                combat.AdvanceTime(.2f);
                Assert.That(near.CurrentHealth, Is.LessThan(1000));
                Assert.That(far.CurrentHealth, Is.EqualTo(1000));
                Assert.That(combat.ActiveTraitExplosionCount, Is.EqualTo(1));

                combat.AdvanceTime(4.6f);
                Assert.That(combat.MarkedMonster, Is.Null);
                combat.AdvanceTime(.3f);
                MonsterCombatTarget second = combat.MarkedMonster;
                Assert.That(second, Is.Not.Null);

                // A mark that disappears without a defeat does not explode.
                MonsterCombatTarget survivor = second == near ? far : near;
                Object.DestroyImmediate(second.gameObject);
                combat.AdvanceTime(.1f);
                Assert.That(combat.ActiveTraitExplosionCount, Is.Zero);
                combat.AdvanceTime(4.8f);
                Assert.That(combat.MarkedMonster, Is.Null);
                combat.AdvanceTime(.3f);
                Assert.That(combat.MarkedMonster, Is.SameAs(survivor));

                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Discard, out _),
                    Is.True);
                Assert.That(combat.MarkedMonster, Is.Null);
                Assert.That(combat.PooledTraitExplosionCount, Is.Zero);
            }
            finally
            {
                foreach (var obj in objects) if (obj != null) Object.Destroy(obj);
                if (sprite != null) Object.Destroy(sprite);
            }
            yield return null;
        }
    }
}
