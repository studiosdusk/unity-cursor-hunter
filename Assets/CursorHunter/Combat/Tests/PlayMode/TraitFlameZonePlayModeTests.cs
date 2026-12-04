using System.Collections;
using System.Collections.Generic;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitFlameZonePlayModeTests
    {
        [UnityTest]
        public IEnumerator FlameZoneHitsTouchingMonstersAtOnceAndThenOncePerInterval()
        {
            var objects = new List<GameObject>();
            try
            {
                var prefab = new GameObject("FlameTemplate");
                objects.Add(prefab);
                prefab.AddComponent<ParticleSystem>();

                var root = new GameObject("FlameCombat");
                objects.Add(root);
                // Without a battlefield the zone is placed on the combat controller.
                root.transform.position = new Vector3(0f, 500f, 0f);
                var combat = root.AddComponent<CombatRunController>();
                combat.enabled = false; // The test advances the combat clock itself.
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 30);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new FlameZoneTraitSnapshot("trait.flame", 1, 3, 1, 1) }), Is.True);
                Assert.That(combat.ConfigureTraitFlameZoneVisual("trait.flame", prefab), Is.True);
                Assert.That(combat.ConfigureTraitFlameZoneVisual("trait.flame", prefab), Is.False);
                Assert.That(combat.ActiveTraitFlameZoneCount, Is.EqualTo(1));
                Assert.That(combat.CommitStart(), Is.True);

                MonsterCombatTarget Spawn(float x)
                {
                    var obj = new GameObject("FlameTarget");
                    objects.Add(obj);
                    obj.transform.position = new Vector3(x, 500f, 0f);
                    obj.AddComponent<BoxCollider2D>().size = Vector2.one;
                    var target = obj.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.flame", "test", 1000, 1, 1, 1, 1),
                        request.RunId);
                    return target;
                }

                IEnumerator Physics()
                {
                    yield return new WaitForFixedUpdate();
                    yield return new WaitForFixedUpdate();
                }

                var inside = Spawn(0f);
                var touching = Spawn(3.4f); // Only the left side of its collider reaches the circle.
                var outside = Spawn(6f);
                yield return Physics();

                combat.AdvanceTime(.1f);
                Assert.That(inside.CurrentHealth, Is.EqualTo(990), "Contact hits at once.");
                Assert.That(touching.CurrentHealth, Is.EqualTo(990));
                Assert.That(outside.CurrentHealth, Is.EqualTo(1000));
                combat.AdvanceTime(.5f);
                Assert.That(inside.CurrentHealth, Is.EqualTo(990));
                combat.AdvanceTime(.6f);
                Assert.That(inside.CurrentHealth, Is.EqualTo(980));

                inside.transform.position = new Vector3(20f, 500f, 0f);
                yield return Physics();
                inside.transform.position = new Vector3(0f, 500f, 0f);
                yield return Physics();
                combat.AdvanceTime(.1f);
                Assert.That(inside.CurrentHealth, Is.EqualTo(980), "Re-entering adds no extra hit.");

                inside.transform.position = new Vector3(20f, 500f, 0f);
                yield return Physics();
                combat.AdvanceTime(1.5f);
                Assert.That(inside.CurrentHealth, Is.EqualTo(980), "Leaving stops the damage.");
                Assert.That(touching.CurrentHealth, Is.EqualTo(970));

                Assert.That(combat.PauseRun(), Is.True);
                combat.AdvanceTime(2f);
                Assert.That(touching.CurrentHealth, Is.EqualTo(970));
                Assert.That(combat.ResumeRun(), Is.True);
                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Discard, out _),
                    Is.True);
                Assert.That(combat.ActiveTraitFlameZoneCount, Is.Zero);
            }
            finally
            {
                foreach (var obj in objects) if (obj != null) Object.Destroy(obj);
            }
            yield return null;
        }
    }
}
