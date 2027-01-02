using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>One pooled strike. Only the controller resolves damage.</summary>
    [DisallowMultipleComponent]
    public sealed class ThunderEffect : MonoBehaviour
    {
        [Header("Cast")]
        [SerializeField] private ParticleSystem bolt;
        [SerializeField] private ParticleSystem halo;
        [Header("Impact")]
        [SerializeField] private ParticleSystem flare;
        [SerializeField] private ParticleSystem glow;
        [SerializeField] private ParticleSystem wave;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private ParticleSystem debris;
        [SerializeField] private ParticleSystem points;
        [SerializeField] private ParticleSystem arcs;

        private static readonly int CoreId = Shader.PropertyToID("_CoreColor");
        private static readonly int EdgeId = Shader.PropertyToID("_EdgeColor");
        private static readonly int ImpactFractionId = Shader.PropertyToID("_ImpactFraction");
        private static readonly List<ParticleSystemVertexStream> BoltStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent
        };
        private MaterialPropertyBlock _colors;
        private ParticleSystemRenderer _boltRenderer;
        private float _boltWidth, _haloWidth;
        private ParticleSystem.MinMaxCurve _flareSize, _glowSize;
        private Vector3 _ground;
        private float _waveScale, _arcScale, _arcDelay, _arcAt;
        private bool _arcsPending;
        private ParticleSystem[] _particles;
        private bool[] _resumeParticles;
        private Transform _hitPoint;
        private ThunderSkillController _owner;
        private MonsterCombatTarget _target;
        private RunId _runId;
        private float _impactAt;
        private float _returnAt;
        private bool _struck;
        private bool _active;
        private Vector3 _baseScale;

        public bool IsActive => _active;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _hitPoint = transform.Find("Visual_FX_Cartoon_Thunder/Particle System/HitPoint");
            _particles = GetComponentsInChildren<ParticleSystem>(true);
            _resumeParticles = new bool[_particles.Length];
            foreach (ParticleSystem particle in _particles)
            {
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particle.main;
                main.loop = false;
                main.playOnAwake = false;
                // Keep the authored bursts, without the vendor's continuous emission.
                var emission = particle.emission;
                emission.rateOverTime = 0f;
            }

            _boltRenderer = bolt.GetComponent<ParticleSystemRenderer>();
            _boltRenderer.SetActiveVertexStreams(BoltStreams);
            _colors = new MaterialPropertyBlock();
            _boltWidth = bolt.main.startSizeXMultiplier;
            _haloWidth = halo.main.startSizeXMultiplier;
            _flareSize = flare.main.startSize;
            _glowSize = glow.main.startSize;

            // The ring repurposes the secondary glow emitter. Its texture covers 75% of the quad.
            var expansion = wave.sizeOverLifetime;
            expansion.enabled = true;
            expansion.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.12f, 0f, 2.2f), new Keyframe(1f, 1f, 0f, 0f)));
            SetFade(wave, 0.45f);
            SetFade(arcs, 0.25f);
        }

        private static void SetFade(ParticleSystem particle, float fadeStart)
        {
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fadeStart), new GradientAlphaKey(0f, 1f) });
            var colors = particle.colorOverLifetime;
            colors.enabled = true;
            colors.color = fade;
        }

        internal void Activate(ThunderSkillController owner, RunId runId,
            MonsterCombatTarget target, float now, float impactDelay, float duration, ThunderVisualSettings visuals, float tilt)
        {
            _owner = owner;
            transform.localScale = _baseScale * owner.SpatialScale;
            transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            _runId = runId;
            _target = target;
            _impactAt = now + impactDelay;
            _returnAt = now + duration;
            _struck = false;
            _active = true;
            PlaceHitPointAtTargetCenter(target);
            _waveScale = visuals.waveScale;
            _arcScale = visuals.arcScale;
            _arcDelay = visuals.arcDelay;
            float boltLifetime = Mathf.Max(impactDelay + 0.01f, visuals.boltSeconds);
            _colors.SetColor(CoreId, visuals.coreColor);
            _colors.SetColor(EdgeId, visuals.edgeColor);
            _colors.SetFloat(ImpactFractionId, impactDelay / boltLifetime);
            _boltRenderer.SetPropertyBlock(_colors);
            ConfigureBolt(bolt, _boltWidth * visuals.boltWidth, boltLifetime);
            ConfigureBolt(halo, _haloWidth * visuals.boltWidth, boltLifetime);
            ConfigureFlash(flare, _flareSize, visuals);
            ConfigureFlash(glow, _glowSize, visuals);
            var ring = wave.main;
            ring.startColor = visuals.waveColor;
            ring.startLifetime = visuals.waveSeconds;
            var current = arcs.main;
            current.startColor = visuals.arcColor;
            current.startLifetime = visuals.arcSeconds;

            gameObject.SetActive(true);
            bolt.Play(false);
            halo.Play(false);
        }

        private static void ConfigureBolt(ParticleSystem particle, float width, float seconds)
        {
            var main = particle.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSizeXMultiplier = width;
            main.startLifetime = seconds;
        }

        private static void ConfigureFlash(ParticleSystem particle, ParticleSystem.MinMaxCurve size, ThunderVisualSettings visuals)
        {
            var main = particle.main;
            size.constantMin *= visuals.flashScale;
            size.constantMax *= visuals.flashScale;
            main.startSize = size;
            main.startLifetime = visuals.flashSeconds;
        }

        private void PlayImpact()
        {
            if (flare.main.startSize.constantMax > 0f)
            {
                flare.Play(false);
                glow.Play(false);
            }
            sparks.Play(false);
            debris.Play(false);
            points.Play(false);

            // The sprite center and the damage center differ on tall enemies.
            float diameter = 2f * _owner.ImpactRadius;
            SetFootprint(wave, diameter * _waveScale / 0.75f);
            SetFootprint(arcs, diameter * _arcScale);
            if (_waveScale > 0f) wave.Play(false);
            _arcAt = _impactAt + _arcDelay;
            _arcsPending = _arcScale > 0f && _arcAt < _returnAt;
        }

        private void SetFootprint(ParticleSystem particle, float worldSize)
        {
            particle.transform.position = _ground;
            var main = particle.main;
            main.startSize = worldSize / Mathf.Max(0.001f, particle.transform.lossyScale.x);
        }

        internal bool Tick(float now)
        {
            if (!_active || _owner == null || !_owner.IsCurrentRun(_runId))
                return false;

            if (!_struck && _target != null && _target.gameObject.activeInHierarchy &&
                _target.IsActive && _target.RunId == _runId)
                PlaceHitPointAtTargetCenter(_target);

            if (!_struck && now >= _impactAt)
            {
                _struck = true;
                PlayImpact();
                _owner.Strike(_runId, _target);
                _target = null;
            }

            // Strike can synchronously finish a boss run and return this instance.
            if (!_active || now >= _returnAt) return false;
            if (_arcsPending && now >= _arcAt)
            {
                _arcsPending = false;
                arcs.Play(false);
            }
            return true;
        }

        private void PlaceHitPointAtTargetCenter(MonsterCombatTarget target)
        {
            _ground = target.transform.position;
            Vector3 center = target.TryGetHitEffectBounds(out Bounds bounds)
                ? bounds.center
                : target.transform.position;
            transform.position += center - (_hitPoint != null
                ? _hitPoint.position
                : transform.position);
        }

        internal void SetVisualPaused(bool paused)
        {
            if (_particles == null) return;
            for (int i = 0; i < _particles.Length; i++)
            {
                ParticleSystem particle = _particles[i];
                if (particle == null) continue;
                if (paused)
                {
                    _resumeParticles[i] = particle.isPlaying;
                    if (_resumeParticles[i]) particle.Pause(false);
                }
                else if (_resumeParticles[i] && particle.isPaused)
                {
                    particle.Play(false);
                    _resumeParticles[i] = false;
                }
            }
        }

        internal void RefreshBalance(float now, ThunderRuntimeStat previous,
            ThunderRuntimeStat next)
        {
            if (!_active) return;
            if (!_struck)
                _impactAt = SkillBalanceMath.Retime(_impactAt, now,
                    previous.ImpactDelaySeconds, next.ImpactDelaySeconds);
            _returnAt = SkillBalanceMath.Retime(_returnAt, now,
                previous.EffectDurationSeconds, next.EffectDurationSeconds);
            if (!_struck) _returnAt = Mathf.Max(_returnAt, _impactAt + 0.01f);
        }

        internal void ReturnToPool()
        {
            _active = false;
            _arcsPending = false;
            _owner = null;
            _target = null;
            _runId = default;
            _struck = false;
            transform.localScale = _baseScale;
            if (_particles != null)
            {
                for (int i = 0; i < _particles.Length; i++)
                {
                    _resumeParticles[i] = false;
                    if (_particles[i] != null)
                        _particles[i].Stop(false,
                            ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            gameObject.SetActive(false);
        }
    }
}
