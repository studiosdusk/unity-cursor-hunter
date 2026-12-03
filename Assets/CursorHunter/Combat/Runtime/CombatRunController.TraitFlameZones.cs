using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// Flame zones placed for the whole battle. Each touching monster, boss or treasure chest is
    /// hit at once and then once per interval, however many zones of the same card overlap it.
    /// </summary>
    public sealed partial class CombatRunController
    {
        private const float FlameZoneAuthoredRadius = 3f;

        private sealed class FlameZoneLane
        {
            public FlameZoneTraitSnapshot Snapshot;
            public readonly List<TraitFlameZone> Zones = new List<TraitFlameZone>();
            public readonly Dictionary<MonsterCombatTarget, float> NextHitAt =
                new Dictionary<MonsterCombatTarget, float>();
        }

        private readonly List<FlameZoneLane> _flameZoneLanes = new List<FlameZoneLane>();
        private readonly List<MonsterCombatTarget> _flameZoneTargets = new List<MonsterCombatTarget>(128);
        private SeededRandom _flameZoneRandom;
        private int _flameZoneGeneration;
        private bool _flameZonesPaused;

        /// <summary>Captured cards that need a flame prefab bound before the run starts.</summary>
        public IReadOnlyList<string> TraitFlameZoneCardIds
        {
            get
            {
                var result = new List<string>();
                if (_traitEffects == null) return result;
                foreach (FlameZoneTraitSnapshot zone in _traitEffects.FlameZones) result.Add(zone.CardId);
                return result;
            }
        }

        public int ActiveTraitFlameZoneCount
        {
            get
            {
                int count = 0;
                foreach (FlameZoneLane lane in _flameZoneLanes) count += lane.Zones.Count;
                return count;
            }
        }

        /// <summary>Places the zones of one captured flame zone card before the run starts.</summary>
        public bool ConfigureTraitFlameZoneVisual(string cardId, GameObject prefab)
        {
            if (!_isPrepared || _isRunning || _traitEffects == null || prefab == null ||
                prefab.GetComponentInChildren<ParticleSystem>(true) == null)
                return false;
            foreach (FlameZoneLane existing in _flameZoneLanes)
                if (existing.Snapshot.CardId == cardId) return false;

            foreach (FlameZoneTraitSnapshot snapshot in _traitEffects.FlameZones)
            {
                if (snapshot.CardId != cardId) continue;
                if (_flameZoneRandom == null)
                    _flameZoneRandom = new SeededRandom(_runRequest.Seed ^ 0x464C414D455AUL);
                var lane = new FlameZoneLane { Snapshot = snapshot };
                for (int i = 0; i < snapshot.Count; i++) lane.Zones.Add(CreateFlameZone(snapshot, prefab));
                _flameZoneLanes.Add(lane);
                return true;
            }
            return false;
        }

        private TraitFlameZone CreateFlameZone(FlameZoneTraitSnapshot snapshot, GameObject prefab)
        {
            var root = new GameObject("TraitFlameZone");
            root.transform.SetParent(transform, false);
            // The whole circle stays inside the battlefield.
            float u = _flameZoneRandom.NextFloat(0f, 1f);
            float v = _flameZoneRandom.NextFloat(0f, 1f);
            root.transform.position = battlefield != null
                ? (Vector3)battlefield.Sample(u, v, snapshot.Radius)
                : transform.position;
            TraitFlameZone zone = root.AddComponent<TraitFlameZone>();
            zone.Setup(snapshot.Radius, enemyLayers);

            AddFlame(root.transform, prefab, snapshot);
            return zone;
        }

        private static void AddFlame(Transform zone, GameObject prefab, FlameZoneTraitSnapshot snapshot)
        {
            float scale = snapshot.EffectScale * (snapshot.Radius / FlameZoneAuthoredRadius);
            GameObject flame = Instantiate(prefab, zone);
            flame.transform.localPosition = new Vector3(0f, snapshot.EffectHeightOffset * scale, 0f);
            flame.transform.localScale = prefab.transform.localScale * scale;
            foreach (ParticleSystem particles in flame.GetComponentsInChildren<ParticleSystem>(true))
            {
                // The vendor children ignore their parent's scale unless it follows the hierarchy.
                ParticleSystem.MainModule main = particles.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                particles.GetComponent<ParticleSystemRenderer>().sortingOrder = snapshot.SortingOrder;
            }
        }

        private void TickTraitFlameZones()
        {
            int generation = _flameZoneGeneration;
            for (int i = 0; i < _flameZoneLanes.Count; i++)
            {
                if (!IsRunning || _completionRequested || _abortRequested) return;
                FlameZoneLane lane = _flameZoneLanes[i];
                // Copied first: a kill disables its collider and changes the contacts immediately.
                _flameZoneTargets.Clear();
                foreach (TraitFlameZone zone in lane.Zones) zone.CollectTargets(_flameZoneTargets);

                for (int t = 0; t < _flameZoneTargets.Count; t++)
                {
                    MonsterCombatTarget target = _flameZoneTargets[t];
                    if (target == null || target.RunId != _runRequest.RunId || !target.IsActive ||
                        !target.IsRegistered)
                        continue;
                    if (lane.NextHitAt.TryGetValue(target, out float nextHitAt) && _elapsedSeconds < nextHitAt)
                        continue;
                    lane.NextHitAt[target] = _elapsedSeconds + lane.Snapshot.TickIntervalSeconds;

                    double raw = playerCombatStatsRuntime.AttackPower *
                        (double)lane.Snapshot.AttackDamageMultiplier;
                    long damage = raw >= long.MaxValue ? long.MaxValue
                        : Math.Max(1L, (long)Math.Round(raw, MidpointRounding.AwayFromZero));
                    ApplyBundle(target, damage, CombatDamageSource.Skill);
                    // A hit can synchronously finish the run and remove every zone.
                    if (generation != _flameZoneGeneration || !IsRunning ||
                        _completionRequested || _abortRequested) return;
                }
            }
        }

        private void SyncTraitFlameZonePause()
        {
            // Only a real pause freezes the flames; they keep burning during the entrance.
            if (_flameZonesPaused == _isPaused) return;
            _flameZonesPaused = _isPaused;
            foreach (FlameZoneLane lane in _flameZoneLanes)
                foreach (TraitFlameZone zone in lane.Zones)
                    foreach (ParticleSystem particles in zone.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        if (_flameZonesPaused) particles.Pause(false);
                        else particles.Play(false);
                    }
        }

        private void ClearTraitFlameZones()
        {
            _flameZoneGeneration++;
            foreach (FlameZoneLane lane in _flameZoneLanes)
                foreach (TraitFlameZone zone in lane.Zones)
                {
                    if (zone == null) continue;
                    zone.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(zone.gameObject);
                    else DestroyImmediate(zone.gameObject);
                }
            _flameZoneLanes.Clear();
            _flameZoneRandom = null;
            _flameZonesPaused = false;
        }
    }
}
