using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;
using UnityEngine.Rendering;

namespace CursorHunter.Combat
{
    public sealed partial class PetSkillController
    {
        private const int GroundRingSortingOrder = -1;
        private const int PetSortingOrder = 290; // Match PetRoot, below damage numbers on UI (300).
        private readonly List<ImpactEffect> _activeEffects =
            new List<ImpactEffect>(8);
        private readonly Stack<ImpactEffect> _freeEffects =
            new Stack<ImpactEffect>(8);

        private SkeletonAnimation _animation;
        private ParticleSystem _ringParticles;
        private Camera _sortingCamera;
        private bool _visualsPaused;
        private BlinkFlash _blink;
        private string _currentAnimation;

        private void ShowPet()
        {
            petRoot.position = _spawnPosition;
            petRoot.gameObject.SetActive(true);
            _visible = true;
            _currentAnimation = null;
            if (_animation != null) _animation.timeScale = 1f;
            PlayAnimation("Idle", true);
        }

        private void ConfigureVisualSorting()
        {
            _sortingCamera = worldCamera != null ? worldCamera : Camera.main;
            if (_activeModel != null)
            {
                // The prefab owns both sorting groups. Cache just the ring emitter for pause/resume.
                var ring = _activeModel.GetComponentInChildren<SortingGroup>(true);
                if (ring != null) _ringParticles = ring.GetComponentInChildren<ParticleSystem>(true);
                return;
            }

            // The combat sandbox supplies its own model and optional ground marker.
            if (petRoot.TryGetComponent<SortingGroup>(out var group))
            {
                group.sortAtRoot = true;
                group.sortingLayerName = "UI";
                group.sortingOrder = PetSortingOrder;
            }
            if (groundRing == null || groundRing == petRoot || !groundRing.IsChildOf(petRoot) ||
                !groundRing.TryGetComponent<SortingGroup>(out var marker)) return;
            marker.sortAtRoot = true;
            marker.sortingLayerID = 0;
            marker.sortingOrder = GroundRingSortingOrder;
            _ringParticles = groundRing.GetComponentInChildren<ParticleSystem>(true);
        }

        private void Face(Vector2 destination)
        {
            if (_animation == null || _animation.Skeleton == null) return;
            float difference = destination.x - petRoot.position.x;
            if (Mathf.Abs(difference) < 0.01f) return;
            float magnitude = Mathf.Abs(_animation.Skeleton.ScaleX);
            _animation.Skeleton.ScaleX = magnitude * (difference < 0f ? -1f : 1f);
        }

        private TrackEntry PlayAnimation(string name, bool loop)
        {
            if (_animation == null || loop && _currentAnimation == name) return null;
            TrackEntry entry = _animation.AnimationState.SetAnimation(0, name, loop);
            // Attack is a stationary action: neither the walk pose on entry nor
            // the completed attack on exit should blend into a moving root.
            if (name == "Attack" || entry.MixingFrom != null &&
                entry.MixingFrom.Animation.Name == "Attack")
                entry.MixDuration = 0f;
            _currentAnimation = name;
            return entry;
        }

        private void PlayImpactEffect(Vector3 position, float now)
        {
            if (_freeEffects.Count == 0) return;
            ImpactEffect effect = _freeEffects.Pop();
            effect.Play(position, now, effectEmissionSeconds,
                effectMaximumSeconds, SpatialScale);
            _activeEffects.Add(effect);
        }

        private void UpdateEffects(float now)
        {
            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                ImpactEffect effect = _activeEffects[i];
                if (effect.Tick(now)) continue;
                _activeEffects.RemoveAt(i);
                effect.ReturnToPool();
                _freeEffects.Push(effect);
            }
        }

        private void SetVisualPaused(bool paused)
        {
            if (_visualsPaused == paused) return;
            _visualsPaused = paused;
            if (_animation != null) _animation.timeScale = paused ? 0f : 1f;
            if (_ringParticles != null)
            {
                if (paused) _ringParticles.Pause(false);
                else _ringParticles.Play(false);
            }
            for (int i = 0; i < _activeEffects.Count; i++)
                _activeEffects[i].SetPaused(paused);
        }

        // Two reusable mint starbursts, driven by the combat clock (also freezes
        // on pause). Repeated teleports restart them without spawning objects.
        private sealed class BlinkFlash
        {
            private const float Lifetime = .23f;
            private const int Spokes = 6;
            internal const int SparkCount = Spokes * 2;
            private readonly Transform root;
            private readonly SpriteRenderer[] sparks = new SpriteRenderer[SparkCount];
            private readonly Vector3[] origins = new Vector3[2];
            private float startedAt;
            private float size;
            private bool playing;

            internal BlinkFlash(Transform parent)
            {
                root = parent;
                for (int i = 0; i < sparks.Length; i++)
                {
                    var spark = root.GetChild(i).GetComponent<SpriteRenderer>();
                    spark.transform.localRotation = Quaternion.Euler(0f, 0f, i * 360f / Spokes);
                    spark.sprite = TraitCircleBallSprites.Glow;
                    sparks[i] = spark;
                }
            }

            internal void Play(Vector2 from, Vector2 to, float now, float scale)
            {
                startedAt = now;
                size = scale;
                playing = true;
                Vector2 lift = Vector2.up * (.55f * size);
                origins[0] = root.InverseTransformPoint(from + lift);
                origins[1] = root.InverseTransformPoint(to + lift);
                Tick(now);
                root.gameObject.SetActive(true);
            }

            internal void Tick(float now)
            {
                if (!playing) return;
                float t = (now - startedAt) / Lifetime;
                if (t >= 1f) { Hide(); return; }
                for (int i = 0; i < sparks.Length; i++)
                {
                    var spark = sparks[i];
                    float length = (i < Spokes ? 1f - t : 1f - (1f - t) * (1f - t));
                    spark.transform.localScale = new Vector3(.35f, 1.35f, 1f) * (size * (1f - .4f * t));
                    spark.color = new Color(.49f, 1f, .94f, 1f - t);
                    spark.transform.localPosition = origins[i < Spokes ? 0 : 1] +
                        spark.transform.localRotation * Vector3.up * (size * (.33f + length));
                }
            }

            internal void Hide()
            {
                playing = false;
                root.gameObject.SetActive(false);
            }
        }

        private sealed class ImpactEffect
        {
            private readonly GameObject _root;
            private readonly Vector3 _baseScale;
            private readonly ParticleSystem[] _particles;
            private float _stopEmissionAt;
            private float _endBy;
            private bool _emitting;

            internal ImpactEffect(GameObject root)
            {
                _root = root;
                _baseScale = root.transform.localScale;
                _particles = root.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < _particles.Length; i++)
                {
                    ParticleSystem.MainModule main = _particles[i].main;
                    main.loop = false;
                    main.playOnAwake = false;
                }
                ReturnToPool();
            }

            internal void Play(Vector3 position, float now,
                float emissionSeconds, float maximumSeconds, float spatialScale)
            {
                _root.transform.position = position;
                _root.transform.localScale = _baseScale * spatialScale;
                _root.SetActive(true);
                _stopEmissionAt = now + Mathf.Max(0.01f, emissionSeconds);
                _endBy = now + Mathf.Max(maximumSeconds, emissionSeconds);
                _emitting = true;
                for (int i = 0; i < _particles.Length; i++)
                {
                    _particles[i].Stop(false,
                        ParticleSystemStopBehavior.StopEmittingAndClear);
                    _particles[i].Play(false);
                }
            }

            internal bool Tick(float now)
            {
                if (now >= _endBy) return false;
                if (_emitting && now >= _stopEmissionAt)
                {
                    _emitting = false;
                    for (int i = 0; i < _particles.Length; i++)
                        _particles[i].Stop(false,
                            ParticleSystemStopBehavior.StopEmitting);
                }
                for (int i = 0; i < _particles.Length; i++)
                    if (_particles[i].IsAlive(false)) return true;
                return false;
            }

            internal void SetPaused(bool paused)
            {
                for (int i = 0; i < _particles.Length; i++)
                {
                    if (paused) _particles[i].Pause(false);
                    else
                    {
                        _particles[i].Play(false);
                        if (!_emitting)
                            _particles[i].Stop(false,
                                ParticleSystemStopBehavior.StopEmitting);
                    }
                }
            }

            internal void ReturnToPool()
            {
                for (int i = 0; i < _particles.Length; i++)
                    _particles[i].Stop(false,
                        ParticleSystemStopBehavior.StopEmittingAndClear);
                _root.SetActive(false);
                _emitting = false;
            }
        }
    }
}
