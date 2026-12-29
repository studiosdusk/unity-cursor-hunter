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

        // Reuse the scene renderers in pairs. A new jump must not erase a portal
        // still playing at the previous target, even at ten attacks per second.
        private sealed class BlinkFlash
        {
            private const float Lifetime = .24f;
            private readonly Transform root;
            private readonly Sprite[] frames = new Sprite[12];
            private readonly SpriteRenderer[] portals;
            private readonly float[] startedAt;
            private int nextPair;

            internal BlinkFlash(Transform parent, Texture2D sheet)
            {
                root = parent;
                startedAt = new float[root.childCount / 2];
                portals = new SpriteRenderer[startedAt.Length * 2];
                for (int i = 0; i < portals.Length; i++)
                    portals[i] = root.GetChild(i).GetComponent<SpriteRenderer>();
                // Teleport_blue: three rows of a 4x4 sheet, starting at the top left.
                // The ring lies close to the bottom of each cell, at ground level.
                float cell = sheet.width / 4f;
                for (int i = 0; i < frames.Length; i++)
                {
                    var rect = new Rect(i % 4 * cell, (3 - i / 4) * cell, cell, cell);
                    frames[i] = Sprite.Create(sheet, rect, new Vector2(.5f, .11f), cell, 0, SpriteMeshType.FullRect);
                    frames[i].hideFlags = HideFlags.HideAndDontSave;
                }
                Hide();
            }

            internal void Play(Vector2 from, Vector2 to, float now, float scale)
            {
                int slot = nextPair;
                nextPair = (slot + 1) % startedAt.Length;
                startedAt[slot] = now;
                var departure = portals[slot * 2];
                var arrival = portals[slot * 2 + 1];
                departure.transform.position = from;
                arrival.transform.position = to;
                departure.transform.localScale = Vector3.one * (3.5f * scale);
                arrival.transform.localScale = Vector3.one * (4.2f * scale);
                root.gameObject.SetActive(true);
                Tick(now);
            }

            internal void Tick(float now)
            {
                if (!root.gameObject.activeSelf) return;
                bool active = false;
                for (int i = 0; i < startedAt.Length; i++)
                {
                    var departure = portals[i * 2];
                    var arrival = portals[i * 2 + 1];
                    float t = (now - startedAt[i]) / Lifetime;
                    if (t >= 1f)
                    {
                        departure.enabled = arrival.enabled = false;
                        continue;
                    }
                    active = true;
                    departure.enabled = arrival.enabled = true;
                    // A rising burst marks departure. The brighter landing ring
                    // opens immediately, then contracts around the new target.
                    departure.sprite = frames[3 + (int)(t * 8f)];
                    arrival.sprite = frames[7 - (int)(t * 7f)];
                    departure.color = new Color(.8f, 1f, 1f, .85f * (1f - t));
                    arrival.color = new Color(1f, 1f, 1f, 1f - t * t);
                }
                if (!active) root.gameObject.SetActive(false);
            }

            internal void Hide()
            {
                for (int i = 0; i < startedAt.Length; i++) startedAt[i] = float.NegativeInfinity;
                root.gameObject.SetActive(false);
            }

            internal void Release()
            {
                foreach (Sprite frame in frames) Object.Destroy(frame);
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
