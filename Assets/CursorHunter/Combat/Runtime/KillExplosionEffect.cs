using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// One pooled explosion. The root BoxCollider2D is the damage area and every direct
    /// child is a visual candidate; one of them plays per explosion.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class KillExplosionEffect : MonoBehaviour
    {
        private sealed class Variant
        {
            public GameObject Root;
            public Vector3 BaseScale;
            public ParticleSystem[] Particles;
            public bool[] Resume;
            public ParticleSystemRenderer[] Renderers;
            public int[] BaseOrders;
        }

        private BoxCollider2D _hitbox;
        private Variant[] _variants;
        private Variant _current;

        public int VariantCount => transform.childCount;
        public Vector2 AreaSize => Hitbox.size;
        public int ActiveVariantIndex { get; private set; } = -1;
        internal float ReturnAt { get; private set; }

        private BoxCollider2D Hitbox => _hitbox != null ? _hitbox : _hitbox = GetComponent<BoxCollider2D>();

        private void Cache()
        {
            if (_variants != null) return;
            _variants = new Variant[transform.childCount];
            for (int i = 0; i < _variants.Length; i++)
            {
                Transform child = transform.GetChild(i);
                var variant = new Variant
                {
                    Root = child.gameObject,
                    BaseScale = child.localScale,
                    Particles = child.GetComponentsInChildren<ParticleSystem>(true),
                    Renderers = child.GetComponentsInChildren<ParticleSystemRenderer>(true)
                };
                variant.Resume = new bool[variant.Particles.Length];
                variant.BaseOrders = new int[variant.Renderers.Length];
                for (int r = 0; r < variant.Renderers.Length; r++)
                    variant.BaseOrders[r] = variant.Renderers[r].sortingOrder;
                // Some source effects loop; a pooled explosion plays exactly once.
                foreach (ParticleSystem particle in variant.Particles)
                {
                    ParticleSystem.MainModule main = particle.main;
                    main.loop = false;
                }
                variant.Root.SetActive(false);
                _variants[i] = variant;
            }
        }

        internal void Activate(Vector3 position, Vector2 areaSize, float effectScale,
            int sortingOrder, int variantIndex, float returnAt)
        {
            Cache();
            transform.position = position;
            Hitbox.offset = Vector2.zero;
            Hitbox.size = areaSize;
            Hitbox.isTrigger = true;
            ReturnAt = returnAt;
            ActiveVariantIndex = variantIndex;
            gameObject.SetActive(true);

            _current = _variants[variantIndex];
            _current.Root.transform.localScale = _current.BaseScale * effectScale;
            for (int i = 0; i < _current.Renderers.Length; i++)
                _current.Renderers[i].sortingOrder = sortingOrder + _current.BaseOrders[i];
            _current.Root.SetActive(true);
            for (int i = 0; i < _current.Particles.Length; i++)
            {
                _current.Resume[i] = false;
                _current.Particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                _current.Particles[i].Play(false);
            }
        }

        /// <summary>The collider is enabled only for this query so it never blocks other hit tests.</summary>
        internal void CollectOverlaps(ContactFilter2D filter, List<Collider2D> results)
        {
            results.Clear();
            Hitbox.enabled = true;
            Physics2D.SyncTransforms();
            Hitbox.Overlap(filter, results);
            Hitbox.enabled = false;
        }

        internal void SetVisualPaused(bool paused)
        {
            if (_current == null) return;
            for (int i = 0; i < _current.Particles.Length; i++)
            {
                ParticleSystem particle = _current.Particles[i];
                if (paused)
                {
                    _current.Resume[i] = particle.isPlaying;
                    if (_current.Resume[i]) particle.Pause(false);
                }
                else if (_current.Resume[i])
                {
                    particle.Play(false);
                    _current.Resume[i] = false;
                }
            }
        }

        internal void ReturnToPool()
        {
            Cache();
            if (_current != null)
            {
                foreach (ParticleSystem particle in _current.Particles)
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                _current.Root.SetActive(false);
                _current = null;
            }
            ActiveVariantIndex = -1;
            Hitbox.enabled = false;
            gameObject.SetActive(false);
        }
    }
}
