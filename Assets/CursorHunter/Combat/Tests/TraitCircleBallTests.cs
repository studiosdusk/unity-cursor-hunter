using CursorHunter.Contracts;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CursorHunter.Combat.Tests
{
    public sealed class TraitCircleBallTests
    {
        [Test]
        public void SnapshotRejectsInvalidValues()
        {
            Assert.That(new CircleBallTraitSnapshot("a", 3, 1f, 180f, 1f, .5f, .6f).IsValid, Is.True);
            Assert.That(new CircleBallTraitSnapshot("a", 0, 1f, 180f, 1f, .5f, .6f).IsValid, Is.False);
            Assert.That(new CircleBallTraitSnapshot("a", 9, 1f, 180f, 1f, .5f, .6f).IsValid, Is.False);
            Assert.That(new CircleBallTraitSnapshot("a", 3, 1f, float.NaN, 1f, .5f, .6f).IsValid, Is.False);
            Assert.That(new CircleBallTraitSnapshot("a", 3, 1f, 180f, 1f, 0f, .6f).IsValid, Is.False);
            Assert.That(new CircleBallTraitSnapshot("a", 3, 1f, 180f, 1f, .5f, 0f).IsValid, Is.False);
            Assert.That(new CircleBallTraitSnapshot("", 3, 1f, 180f, 1f, .5f, .6f).IsValid, Is.False);
        }

        [Test]
        public void SnapshotRejectsInvalidVisualSettings()
        {
            Assert.That(new CircleBallTraitSnapshot("a", 3, 1f, 180f, 1f, .5f, .6f,
                glowPulsePeriod: 0f).IsValid, Is.False);
            Assert.That(new CircleBallTraitSnapshot("a", 3, 1f, 180f, 1f, .5f, .6f,
                glowPulseAlpha: 1.1f).IsValid, Is.False);
            Assert.That(new CircleBallTraitSnapshot("a", 3, 1f, 180f, 1f, .5f, .6f,
                hitPunchScale: .9f).IsValid, Is.False);
            Assert.That(new CircleBallTraitSnapshot("a", 3, 1f, 180f, 1f, .5f, .6f,
                fadeSeconds: float.NaN).IsValid, Is.False);
        }

        [Test]
        public void VisualAnimationUsesCombatTimeAndDoesNotMoveTheCollisionRoot()
        {
            var parent = new GameObject("CircleBallVisualTest");
            try
            {
                var snapshot = new CircleBallTraitSnapshot("a", 1, 1f, 0f, 1f, .5f, .5f);
                var visual = new CircleBallVisual(parent.transform, snapshot, null);
                visual.Root.position = new Vector3(4f, 0f, 0f);
                visual.Update(true, Vector2.zero, 0f);
                visual.Update(true, Vector2.zero, .3f);
                var trail = visual.Root.Find("TrailCore").GetComponent<LineRenderer>();
                Assert.That(trail.sharedMaterial, Is.Not.Null);
                Assert.That(trail.sortingOrder, Is.EqualTo(snapshot.SortingOrder - 1));
                Assert.That(trail.positionCount, Is.GreaterThan(6));
                Assert.That(trail.GetPosition(0).x, Is.EqualTo(4f).Within(.001f));
                var body = visual.Root.Find("Body");
                Assert.That(visual.Root.position.x, Is.EqualTo(4f));
                Assert.That(body.localPosition.x, Is.EqualTo(0f).Within(.001f));
                float baseline = body.localScale.x;
                visual.Hit(.3f);
                visual.Update(true, Vector2.zero, .35f);
                Assert.That(body.localScale.x, Is.EqualTo(baseline * 1.25f).Within(.001f));
                visual.Update(true, Vector2.zero, .35f);
                Assert.That(body.localScale.x, Is.EqualTo(baseline * 1.25f).Within(.001f));
                visual.Update(false, Vector2.zero, .4f);
                Assert.That(visual.Root.gameObject.activeSelf, Is.True);
                visual.Update(false, Vector2.zero, .6f);
                Assert.That(visual.Root.gameObject.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void RoundBallSpritesAreDrawnInCodeOneUnitAcross()
        {
            Assert.That(TraitCircleBallSprites.Body, Is.Not.Null);
            Assert.That(TraitCircleBallSprites.Body.bounds.size.x, Is.EqualTo(1f).Within(.001f));
            Assert.That(TraitCircleBallSprites.Glow, Is.Not.Null);
        }

        [Test]
        public void SnapshotsCaptureThroughCombatEffects()
        {
            var snapshots = new ITraitCombatEffectSnapshot[] {
                new CircleBallTraitSnapshot("trait.circle", 3, 1f, 180f, 1f, .5f, .6f) };
            Assert.That(TraitCombatEffects.TryCreate(snapshots, 1UL, out var effects), Is.True);
            Assert.That(effects.CircleBalls.Count, Is.EqualTo(1));
            Assert.That(effects.CircleBalls[0].Count, Is.EqualTo(3));
        }
    }
}
