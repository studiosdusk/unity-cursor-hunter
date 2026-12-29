using System.Linq;
using CursorHunter.Contracts;
using CursorHunter.Data;
using NUnit.Framework;
using Spine.Unity;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CursorHunter.App.Tests
{
    public sealed class PetDefinitionTests
    {
        [Test]
        public void EveryPetCopiesItsAuthoredCombatValuesIntoTheRun()
        {
            Assert.That(PetDefinition.Catalog, Is.Not.Empty);
            foreach (var pet in PetDefinition.Catalog)
                AssertMatches(pet, pet.CreateCombatSnapshot());
        }

        private static void AssertMatches(PetDefinition pet, PetCombatSnapshot snapshot)
        {
            Assert.That(snapshot.IsValid, Is.True, pet.name);
            Assert.That(snapshot.PetId, Is.EqualTo(pet.stableId), pet.name);
            Assert.That(snapshot.Damage, Is.EqualTo(pet.damage), pet.name);
            Assert.That(snapshot.AttackInterval, Is.EqualTo(pet.attackInterval), pet.name);
            Assert.That(snapshot.TargetCount, Is.EqualTo(pet.targetCount), pet.name);
            Assert.That(snapshot.MoveSpeed, Is.EqualTo(pet.moveSpeed), pet.name);
            Assert.That(snapshot.AttackRange, Is.EqualTo(pet.attackRange), pet.name);
            Assert.That(snapshot.DetectionRadius, Is.EqualTo(pet.detectionRadius), pet.name);
            Assert.That(snapshot.HitRangeMultiplier, Is.EqualTo(pet.hitRangeMultiplier), pet.name);
            Assert.That(snapshot.ApproachRatio, Is.EqualTo(pet.approachRatio), pet.name);
            Assert.That(snapshot.ImpactDelay, Is.EqualTo(pet.impactDelay), pet.name);
            Assert.That(snapshot.AttackDuration, Is.EqualTo(pet.attackDuration), pet.name);
            Assert.That(snapshot.Teleports, Is.EqualTo(pet.teleports), pet.name);
        }

        [Test]
        public void ChangesToTheDefinitionOnlyAffectTheNextSnapshot()
        {
            var original = PetDefinition.Catalog[0];
            var copy = Object.Instantiate(original);
            try
            {
                var current = copy.CreateCombatSnapshot();
                copy.damage++;
                copy.attackInterval = 2f;
                copy.targetCount++;
                copy.moveSpeed = 8f;
                copy.attackRange = 3f;
                copy.detectionRadius = 15f;
                copy.hitRangeMultiplier = 1.75f;
                copy.approachRatio = .6f;
                copy.impactDelay = .25f;
                copy.attackDuration = .75f;
                copy.teleports = !original.teleports;

                AssertMatches(original, current);
                AssertMatches(copy, copy.CreateCombatSnapshot());
            }
            finally { Object.DestroyImmediate(copy); }
        }

        [Test]
        public void DragonAcceleratesOnlyOnNormalFields()
        {
            foreach (var pet in PetDefinition.Catalog)
            {
                var normal = pet.CreateCombatSnapshot(normalField: true);
                if (!pet.IsDragon)
                {
                    AssertMatches(pet, normal);
                    continue;
                }
                var raid = pet.CreateCombatSnapshot();
                Assert.That(normal.IsValid && raid.IsValid, Is.True);
                Assert.That(normal.AttackInterval, Is.EqualTo(.1f));
                Assert.That(normal.AttackInterval, Is.EqualTo(pet.NormalFieldAttackInterval));
                Assert.That(raid.AttackInterval, Is.EqualTo(.4f));
                Assert.That(normal.ImpactDelay, Is.EqualTo(raid.ImpactDelay / 4));
                Assert.That(normal.AttackRange, Is.EqualTo(2.4f).Within(.001f));
                Assert.That(raid.AttackRange, Is.EqualTo(1.5f));
            }
        }

        [TestCase(.39f, .1f, .3f)]
        [TestCase(.4f, -.01f, .3f)]
        [TestCase(.4f, .4f, .5f)]
        [TestCase(.8f, .3f, .2f)]
        [TestCase(.8f, .1f, float.PositiveInfinity)]
        public void InvalidAttackTimingIsRejected(float interval, float delay, float duration)
        {
            var snapshot = new PetCombatSnapshot("pet.test", 1, interval, 1, 4f,
                1f, 10f, 1f, .8f, delay, duration, false);
            Assert.That(snapshot.IsValid, Is.False);
        }

        [TestCase(0f, 10f, 1f, .8f)]
        [TestCase(1f, -1f, 1f, .8f)]
        [TestCase(1f, float.PositiveInfinity, 1f, .8f)]
        [TestCase(1f, 10f, .9f, .8f)]
        [TestCase(1f, 10f, 1f, 0f)]
        [TestCase(1f, 10f, 1f, 1.1f)]
        [TestCase(1f, 10f, 1f, float.NaN)]
        public void InvalidCombatDistancesAreRejected(float range, float detection, float multiplier, float approach)
        {
            var snapshot = new PetCombatSnapshot("pet.test", 1, .8f, 1, 4f,
                range, detection, multiplier, approach, .1f, .3f, false);
            Assert.That(snapshot.IsValid, Is.False);
        }

        [Test]
        public void EachCombatModelHasOneLoopingGroundRingBelowTheMonsters()
        {
            foreach (var pet in PetDefinition.Catalog)
            {
                var model = pet.combatVisualPrefab;
                var marker = model.GetComponentsInChildren<SortingGroup>(true).Single();
                Assert.That(marker.transform.parent, Is.SameAs(model.transform), pet.name);
                Assert.That(marker.transform.localPosition, Is.EqualTo(Vector3.zero), pet.name);
                Assert.That(marker.sortAtRoot, Is.True, pet.name);
                Assert.That(marker.sortingLayerID, Is.Zero, pet.name);
                Assert.That(marker.sortingOrder, Is.EqualTo(-1), pet.name);
                var ring = marker.GetComponentsInChildren<ParticleSystem>(true).Single();
                Assert.That(ring.main.loop && ring.main.prewarm && ring.main.playOnAwake, Is.True, pet.name);
                Assert.That(ring.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.Local), pet.name);
                Assert.That(ring.GetComponent<ParticleSystemRenderer>().enabled, Is.True, pet.name);
            }
        }

        [Test]
        public void EveryCombatPrefabHasTheMatchingAnimatedSpineModelAndMaterial()
        {
            Assert.That(PetDefinition.Catalog, Is.Not.Empty);
            foreach (var pet in PetDefinition.Catalog)
            {
                var prefab = pet.combatVisualPrefab;
                Assert.That(prefab, Is.Not.Null, pet.name);
                Assert.That(PrefabUtility.IsPartOfPrefabAsset(prefab), Is.True, pet.name);
                Assert.That(prefab.GetComponent<SkeletonAnimation>(), Is.Not.Null, pet.name);
                var renderer = prefab.GetComponent<SkeletonRenderer>();
                Assert.That(renderer, Is.Not.Null, pet.name);
                Assert.That(pet.skeleton, Is.Not.Null, pet.name);
                Assert.That(renderer.SkeletonDataAsset, Is.SameAs(pet.skeleton), pet.name);
                var data = pet.skeleton.GetSkeletonData(false);
                Assert.That(data, Is.Not.Null, pet.name);
                foreach (var clip in new[] { "Idle", "Walk", "Attack" })
                    Assert.That(data.FindAnimation(clip), Is.Not.Null, pet.name + " " + clip);

                var mesh = prefab.GetComponent<MeshRenderer>();
                Assert.That(mesh, Is.Not.Null, pet.name);
                Assert.That(mesh.sharedMaterial, Is.Not.Null, pet.name);
                Assert.That(pet.skeleton.atlasAssets.SelectMany(atlas => atlas.Materials),
                    Does.Contain(mesh.sharedMaterial), pet.name);

                // Designers can resize each species independently after migration.
                var scale = prefab.transform.localScale;
                Assert.That(scale.x, Is.GreaterThan(0f).And.LessThan(float.PositiveInfinity), pet.name);
                Assert.That(scale.y, Is.GreaterThan(0f).And.LessThan(float.PositiveInfinity), pet.name);
            }
        }
    }
}
