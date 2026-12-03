using System.Collections;
using System.Collections.Generic;
using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitCircleBallPlayModeTests
    {
        [UnityTest]
        public IEnumerator BallsCircleTheCursorRangeAndHitTouchingMonstersOncePerInterval()
        {
            var objects = new List<GameObject>();
            try
            {
                var root = new GameObject("CircleBallCombat");
                objects.Add(root);
                root.transform.position = new Vector3(0f, 500f, 0f);
                var combat = root.AddComponent<CombatRunController>();
                combat.enabled = false; // The test advances the combat clock itself.
                var request = new RunRequest(RunId.Create(), 1, 1, RunMode.NormalField, string.Empty, 1, 30);
                Assert.That(combat.PrepareRun(request, new CombatSnapshot(10, 1, 1, 1)), Is.True);
                // Two balls, orbit radius = cursor radius, 90 degrees per second clockwise.
                Assert.That(combat.ConfigureTraitEffects(new ITraitCombatEffectSnapshot[] {
                    new CircleBallTraitSnapshot("trait.circle", 2, 1f, 90f, 1f, 1f, .5f) }), Is.True);
                Assert.That(combat.TraitCircleBallCardIds, Is.EqualTo(new[] { "trait.circle" }));
                Assert.That(combat.ConfigureTraitCircleBallVisual("trait.circle", null), Is.True);
                Assert.That(combat.ConfigureTraitCircleBallVisual("trait.circle", null), Is.False);
                Assert.That(combat.TraitCircleBallCount, Is.EqualTo(2));
                Assert.That(combat.VisibleTraitCircleBallCount, Is.Zero, "Hidden until the cursor attacks.");
                Assert.That(combat.CommitStart(), Is.True);

                MonsterCombatTarget Spawn(Vector2 position)
                {
                    var obj = new GameObject("BallTarget");
                    objects.Add(obj);
                    obj.transform.position = new Vector3(position.x, position.y, 0f);
                    obj.AddComponent<BoxCollider2D>().size = Vector2.one;
                    var target = obj.AddComponent<MonsterCombatTarget>();
                    target.Initialize(new SpawnSnapshot("monster.ball", "test", 1000, 1, 1, 1, 1),
                        request.RunId);
                    return target;
                }

                IEnumerator Physics()
                {
                    yield return new WaitForFixedUpdate();
                    yield return new WaitForFixedUpdate();
                }

                Vector2 center = new Vector2(0f, 500f);
                // The first ball starts at angle 0 (right of the cursor), the second opposite to it.
                var onBall = Spawn(center + new Vector2(4f, 0f));
                var opposite = Spawn(center + new Vector2(-4f, 0f));
                var offOrbit = Spawn(center + new Vector2(0f, 2f));
                yield return Physics();

                combat.SetTraitCircleBallCursor(center, 4f, true);
                Assert.That(combat.VisibleTraitCircleBallCount, Is.EqualTo(2));
                combat.AdvanceTime(.1f);
                Assert.That(onBall.CurrentHealth, Is.EqualTo(990), "A ball touching a monster hits it at once.");
                Assert.That(opposite.CurrentHealth, Is.EqualTo(990));
                Assert.That(offOrbit.CurrentHealth, Is.EqualTo(1000));
                var body = root.transform.Find("TraitCircleBall/Body");
                Assert.That(body, Is.Not.Null);
                combat.AdvanceTime(.05f);
                Assert.That(body.localScale.x, Is.EqualTo(1.25f).Within(.001f),
                    "Only a successful hit starts the visual punch.");
                combat.AdvanceTime(.05f);
                Assert.That(body.localScale.x, Is.EqualTo(1f).Within(.001f),
                    "Contact during the cooldown must not restart the punch.");

                combat.AdvanceTime(.4f);
                Assert.That(onBall.CurrentHealth, Is.EqualTo(990), "The interval has not passed.");

                // Hidden: no balls and no damage.
                combat.SetTraitCircleBallCursor(center, 4f, false);
                Assert.That(combat.VisibleTraitCircleBallCount, Is.Zero);
                long before = opposite.CurrentHealth;
                combat.AdvanceTime(3f);
                Assert.That(opposite.CurrentHealth, Is.EqualTo(before));

                // A paused run freezes the balls.
                combat.SetTraitCircleBallCursor(center, 4f, true);
                Assert.That(combat.PauseRun(), Is.True);
                Assert.That(combat.VisibleTraitCircleBallCount, Is.Zero);
                long paused = onBall.CurrentHealth;
                combat.AdvanceTime(2f);
                Assert.That(onBall.CurrentHealth, Is.EqualTo(paused));
                Assert.That(combat.ResumeRun(), Is.True);

                Assert.That(combat.TryCompleteRun(RunEndReason.ManualComplete, RunSettlementPolicy.Discard, out _),
                    Is.True);
                Assert.That(combat.TraitCircleBallCount, Is.Zero);
            }
            finally
            {
                foreach (var obj in objects) if (obj != null) Object.Destroy(obj);
            }
            yield return null;
        }
    }
}
