using System;
using System.Collections.Generic;
using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// "Circle ball" trait cards: balls circle the cursor's attack range for the whole battle. A ball
    /// that touches a monster, boss or treasure chest hits it, then that target waits for the interval
    /// however many balls of the same card touch it. Rotation follows the combat clock, so a pause
    /// freezes the balls.
    /// </summary>
    public sealed partial class CombatRunController
    {
        private sealed class CircleBallLane
        {
            public CircleBallTraitSnapshot Snapshot;
            public readonly List<CircleBallVisual> Balls = new List<CircleBallVisual>();
            public readonly Dictionary<MonsterCombatTarget, float> NextHitAt =
                new Dictionary<MonsterCombatTarget, float>();
        }

        private readonly List<CircleBallLane> _circleBallLanes = new List<CircleBallLane>();
        private readonly List<Collider2D> _circleBallOverlaps = new List<Collider2D>(64);
        private readonly List<MonsterCombatTarget> _circleBallTargets = new List<MonsterCombatTarget>(64);
        private readonly List<CircleBallVisual> _circleBallTargetBalls = new List<CircleBallVisual>(64);
        private readonly List<MonsterCombatTarget> _circleBallGone = new List<MonsterCombatTarget>(64);
        private int _circleBallGeneration;
        private bool _circleBallCursorShown;
        private Vector2 _circleBallCursorCenter;
        private float _circleBallCursorRadius;

        /// <summary>Captured cards that need their balls created before the run starts.</summary>
        public IReadOnlyList<string> TraitCircleBallCardIds
        {
            get
            {
                var result = new List<string>();
                if (_traitEffects == null) return result;
                foreach (CircleBallTraitSnapshot ball in _traitEffects.CircleBalls) result.Add(ball.CardId);
                return result;
            }
        }

        /// <summary>Balls that exist for the run, shown or hidden.</summary>
        public int TraitCircleBallCount
        {
            get
            {
                int count = 0;
                foreach (CircleBallLane lane in _circleBallLanes) count += lane.Balls.Count;
                return count;
            }
        }

        /// <summary>Balls currently eligible to deal damage; a visual fade may outlast this state.</summary>
        public int VisibleTraitCircleBallCount
        {
            get
            {
                int count = 0;
                foreach (CircleBallLane lane in _circleBallLanes)
                    foreach (CircleBallVisual ball in lane.Balls)
                        if (ball.Root != null && CircleBallsVisible && !IsPaused) count++;
                return count;
            }
        }

        /// <summary>Creates the hidden balls of one captured card. A null sprite draws a round ball.</summary>
        public bool ConfigureTraitCircleBallVisual(string cardId, Sprite sprite)
        {
            if (!_isPrepared || _isRunning || _traitEffects == null) return false;
            foreach (CircleBallLane existing in _circleBallLanes)
                if (existing.Snapshot.CardId == cardId) return false;

            foreach (CircleBallTraitSnapshot snapshot in _traitEffects.CircleBalls)
            {
                if (snapshot.CardId != cardId) continue;
                var lane = new CircleBallLane { Snapshot = snapshot };
                for (int i = 0; i < snapshot.Count; i++) lane.Balls.Add(CreateCircleBall(snapshot, sprite));
                _circleBallLanes.Add(lane);
                return true;
            }
            return false;
        }

        private CircleBallVisual CreateCircleBall(CircleBallTraitSnapshot snapshot, Sprite sprite)
        {
            return new CircleBallVisual(transform, snapshot, sprite);
        }

        /// <summary>
        /// Moves the balls with the cursor's attack range. Hidden when the cursor is not attacking or
        /// is outside the battlefield.
        /// </summary>
        public void UpdateTraitCircleBallCursor(Collider2D cursorCollider, bool shown)
        {
            if (_circleBallLanes.Count == 0) return;
            if (!shown || cursorCollider == null || !cursorCollider.enabled ||
                !cursorCollider.gameObject.activeInHierarchy)
            {
                SetTraitCircleBallCursor(Vector2.zero, 0f, false);
                return;
            }
            Bounds bounds = cursorCollider.bounds;
            SetTraitCircleBallCursor(bounds.center, Mathf.Max(bounds.extents.x, bounds.extents.y), true);
        }

        /// <summary>Places the balls around a cursor circle of the given center and radius.</summary>
        public void SetTraitCircleBallCursor(Vector2 center, float radius, bool shown)
        {
            _circleBallCursorCenter = center;
            _circleBallCursorRadius = radius;
            _circleBallCursorShown = shown && radius > 0f && !float.IsNaN(radius) && !float.IsInfinity(radius);
            PlaceTraitCircleBalls();
        }

        private bool CircleBallsVisible =>
            _circleBallCursorShown && IsRunActive &&
            (battlefield == null || battlefield.Contains(_circleBallCursorCenter));

        private void PlaceTraitCircleBalls()
        {
            bool visible = CircleBallsVisible && !IsPaused;
            foreach (CircleBallLane lane in _circleBallLanes)
            {
                CircleBallTraitSnapshot snapshot = lane.Snapshot;
                float orbit = _circleBallCursorRadius * snapshot.OrbitRadiusMultiplier;
                for (int i = 0; i < lane.Balls.Count; i++)
                {
                    CircleBallVisual ball = lane.Balls[i];
                    if (ball.Root == null) continue;
                    if (visible)
                    {
                        // The root is the unchanged collision position; only its children animate.
                        float degrees = 360f * i / lane.Balls.Count -
                            snapshot.RotationDegreesPerSecond * _elapsedSeconds;
                        float radians = degrees * Mathf.Deg2Rad;
                        ball.Root.position = new Vector3(
                            _circleBallCursorCenter.x + Mathf.Cos(radians) * orbit,
                            _circleBallCursorCenter.y + Mathf.Sin(radians) * orbit,
                            ball.Root.position.z);
                    }
                    ball.Update(visible, _circleBallCursorCenter, _elapsedSeconds);
                }
            }
        }

        private void TickTraitCircleBalls()
        {
            if (_circleBallLanes.Count == 0) return;
            PlaceTraitCircleBalls();
            if (!CircleBallsVisible || !IsRunning) return;

            Physics2D.SyncTransforms();
            var filter = new ContactFilter2D { useLayerMask = true, useTriggers = true };
            filter.SetLayerMask(enemyLayers);
            int generation = _circleBallGeneration;
            for (int i = 0; i < _circleBallLanes.Count; i++)
            {
                CircleBallLane lane = _circleBallLanes[i];
                // Copied first: a kill disables its collider and changes the overlaps immediately.
                _circleBallTargets.Clear();
                _circleBallTargetBalls.Clear();
                foreach (CircleBallVisual ball in lane.Balls)
                {
                    if (ball.Root == null) continue;
                    _circleBallOverlaps.Clear();
                    Physics2D.OverlapCircle(ball.Root.position, lane.Snapshot.BallRadius, filter, _circleBallOverlaps);
                    foreach (Collider2D hit in _circleBallOverlaps)
                    {
                        MonsterCombatTarget target = hit == null ? null : hit.GetComponentInParent<MonsterCombatTarget>();
                        if (target != null && !target.IsTraitBomb && !_circleBallTargets.Contains(target))
                        {
                            _circleBallTargets.Add(target);
                            _circleBallTargetBalls.Add(ball);
                        }
                    }
                }

                if (lane.NextHitAt.Count > 64) PruneCircleBallCooldowns(lane);
                for (int t = 0; t < _circleBallTargets.Count; t++)
                {
                    MonsterCombatTarget target = _circleBallTargets[t];
                    if (target == null || target.RunId != _runRequest.RunId || !target.IsActive ||
                        !target.IsRegistered)
                        continue;
                    if (lane.NextHitAt.TryGetValue(target, out float nextHitAt) && _elapsedSeconds < nextHitAt)
                        continue;
                    lane.NextHitAt[target] = _elapsedSeconds + lane.Snapshot.HitIntervalSeconds;

                    double raw = playerCombatStatsRuntime.AttackPower *
                        (double)lane.Snapshot.AttackDamageMultiplier;
                    long damage = raw >= long.MaxValue ? long.MaxValue
                        : Math.Max(1L, (long)Math.Round(raw, MidpointRounding.AwayFromZero));
                    bool applied = ApplyBundle(target, damage, CombatDamageSource.Skill);
                    // A hit can synchronously finish the run and remove every ball.
                    if (generation != _circleBallGeneration || !IsRunning ||
                        _completionRequested || _abortRequested) return;
                    if (applied) _circleBallTargetBalls[t].Hit(_elapsedSeconds);
                }
            }
        }

        private void PruneCircleBallCooldowns(CircleBallLane lane)
        {
            _circleBallGone.Clear();
            foreach (MonsterCombatTarget target in lane.NextHitAt.Keys)
                if (target == null || !target.IsActive) _circleBallGone.Add(target);
            foreach (MonsterCombatTarget target in _circleBallGone) lane.NextHitAt.Remove(target);
        }

        private void HideTraitCircleBallsForPause()
        {
            foreach (CircleBallLane lane in _circleBallLanes)
                foreach (CircleBallVisual ball in lane.Balls) ball.HideForPause();
        }

        private void ClearTraitCircleBalls()
        {
            _circleBallGeneration++;
            foreach (CircleBallLane lane in _circleBallLanes)
                foreach (CircleBallVisual ball in lane.Balls)
                {
                    if (ball.Root == null) continue;
                    ball.Root.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(ball.Root.gameObject);
                    else DestroyImmediate(ball.Root.gameObject);
                }
            _circleBallLanes.Clear();
            _circleBallCursorShown = false;
        }
    }

    /// <summary>Preallocated presentation driven only by the combat clock.</summary>
    internal sealed class CircleBallVisual
    {
        private const int TrailPoints = 25;
        private const int HistoryCount = 128;
        internal readonly Transform Root;
        private readonly Transform _body;
        private readonly Transform _glow;
        private readonly SpriteRenderer _bodyRenderer;
        private readonly SpriteRenderer _glowRenderer;
        private readonly SpriteRenderer _highlightRenderer;
        private readonly LineRenderer _trailHalo;
        private readonly LineRenderer _trailCore;
        private readonly Vector3[] _trailPositions = new Vector3[TrailPoints];
        private readonly MaterialPropertyBlock _trailProperties = new MaterialPropertyBlock();
        private static readonly int TrailColorId = Shader.PropertyToID("_Color");
        private readonly SpriteRenderer[] _sparks = new SpriteRenderer[4];
        private readonly Vector3[] _historyPositions = new Vector3[HistoryCount];
        private readonly float[] _historyTimes = new float[HistoryCount];
        private readonly CircleBallTraitSnapshot _settings;
        private readonly Color _color;
        private readonly float _bodyScale;
        private readonly float _diameter;
        private int _historyHead, _historySize;
        private bool _shown;
        private float _opacity, _appearAt, _hitAt = float.NegativeInfinity, _lastTime;

        internal CircleBallVisual(Transform parent, CircleBallTraitSnapshot settings, Sprite sprite)
        {
            _settings = settings;
            _color = new Color(settings.ColorR, settings.ColorG, settings.ColorB, settings.ColorA);
            _diameter = settings.BallRadius * 2f * settings.VisualScale;
            Root = new GameObject("TraitCircleBall").transform;
            Root.SetParent(parent, false);
            _glowRenderer = CreateRenderer("Glow", TraitCircleBallSprites.Glow, settings.SortingOrder - 2);
            _glow = _glowRenderer.transform;
            _bodyRenderer = CreateRenderer("Body", sprite != null ? sprite : TraitCircleBallSprites.Body, settings.SortingOrder);
            _body = _bodyRenderer.transform;
            _highlightRenderer = CreateRenderer("Highlight", TraitCircleBallSprites.Highlight, settings.SortingOrder);
            Vector3 size = _bodyRenderer.sprite.bounds.size;
            float largest = Mathf.Max(size.x, size.y);
            _bodyScale = largest > 0f ? _diameter / largest : _diameter;
            _trailHalo = CreateTrail("TrailHalo", 1.65f, 0.35f);
            _trailCore = CreateTrail("TrailCore", 0.78f, 0.7f);
            for (int i = 0; i < _sparks.Length; i++)
                _sparks[i] = CreateRenderer("Spark", TraitCircleBallSprites.Glow, settings.SortingOrder - 1);
            Root.gameObject.SetActive(false);
        }

        private SpriteRenderer CreateRenderer(string name, Sprite sprite, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(Root, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private LineRenderer CreateTrail(string name, float width, float opacity)
        {
            var child = new GameObject(name);
            child.transform.SetParent(Root, false);
            var line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = _bodyRenderer.sharedMaterial;
            line.sortingOrder = _settings.SortingOrder - 1;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.positionCount = TrailPoints;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.widthMultiplier = _diameter * width * _settings.TrailWidth;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.8f),
                new Keyframe(0.35f, 0.65f), new Keyframe(1f, 0f));
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(_color, 0f), new GradientColorKey(_color, 1f) },
                new[] { new GradientAlphaKey(_color.a * _settings.TrailOpacity * opacity, 0f),
                    new GradientAlphaKey(_color.a * _settings.TrailOpacity * opacity * 0.55f, 0.4f),
                    new GradientAlphaKey(0f, 1f) });
            line.colorGradient = gradient;
            return line;
        }

        internal void Hit(float time) { _hitAt = time; }

        internal void HideForPause()
        {
            _shown = false;
            _opacity = 0f;
            _historySize = 0;
            if (Root != null) Root.gameObject.SetActive(false);
        }

        internal void Update(bool visible, Vector2 center, float time)
        {
            float dt = Mathf.Max(0f, time - _lastTime);
            _lastTime = time;
            if (visible && !_shown)
            {
                _appearAt = time;
                _historySize = 0;
                Root.gameObject.SetActive(true);
            }
            _shown = visible;
            _opacity = Mathf.MoveTowards(_opacity, visible ? 1f : 0f, dt / _settings.FadeSeconds);
            if (!visible && _opacity <= 0f)
            {
                if (Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
                return;
            }
            if (!Root.gameObject.activeSelf) return;

            float appear = Mathf.Clamp01((time - _appearAt) / _settings.AppearSeconds);
            appear = 1f - (1f - appear) * (1f - appear);
            Vector3 offset = visible ? ((Vector3)center - Root.position) * (1f - appear) : _body.localPosition;
            _body.localPosition = offset;
            _glow.localPosition = offset;
            float hitProgress = (time - _hitAt) / _settings.HitPunchSeconds;
            float punch = hitProgress >= 0f && hitProgress < 1f
                ? Mathf.Sin(hitProgress * Mathf.PI) * (_settings.HitPunchScale - 1f) : 0f;
            _body.localScale = Vector3.one * (_bodyScale * (1f + punch));
            _highlightRenderer.transform.localPosition = offset;
            _highlightRenderer.transform.localScale = Vector3.one * (_diameter * (1f + punch));
            Color highlightColor = Color.Lerp(_color, Color.white, 0.8f);
            highlightColor.a = _color.a * _opacity;
            _highlightRenderer.color = highlightColor;
            float pulse = Mathf.Sin(time * (2f * Mathf.PI / _settings.GlowPulsePeriod));
            _glow.localScale = Vector3.one * (_diameter * _settings.GlowScale * (1f + pulse * _settings.GlowPulseScale));
            _bodyRenderer.color = new Color(_color.r, _color.g, _color.b, _color.a * _opacity);
            _glowRenderer.color = new Color(_color.r, _color.g, _color.b,
                _color.a * _opacity * _settings.GlowOpacity * (1f + pulse * _settings.GlowPulseAlpha));

            if (visible && (dt > 0f || _historySize == 0))
            {
                _historyHead = (_historyHead + 1) % HistoryCount;
                _historyPositions[_historyHead] = Root.position + offset;
                _historyTimes[_historyHead] = time;
                if (_historySize < HistoryCount) _historySize++;
            }
            // Both ribbons use the same recorded path; absent older samples collapse to the
            // oldest available point; the history is cleared when a ball reappears.
            Vector3 last = Root.position + offset;
            _trailPositions[0] = last;
            for (int i = 1; i < TrailPoints; i++)
            {
                float fraction = (float)i / (TrailPoints - 1);
                if (TryHistory(time - fraction * _settings.TrailSeconds, out Vector3 position))
                    last = position;
                _trailPositions[i] = last;
            }
            _trailHalo.SetPositions(_trailPositions);
            _trailCore.SetPositions(_trailPositions);
            _trailProperties.SetColor(TrailColorId, new Color(1f, 1f, 1f, _opacity));
            _trailHalo.SetPropertyBlock(_trailProperties);
            _trailCore.SetPropertyBlock(_trailProperties);
            float sparkProgress = (time - _hitAt) / _settings.SparkSeconds;
            bool sparking = sparkProgress >= 0f && sparkProgress < 1f;
            for (int i = 0; i < _sparks.Length; i++)
            {
                float angle = (i * 90f + 45f) * Mathf.Deg2Rad;
                float distance = _diameter * (0.35f + (sparking ? sparkProgress : 0f) * 0.55f);
                Transform spark = _sparks[i].transform;
                spark.localPosition = offset + new Vector3(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance, 0f);
                spark.localScale = Vector3.one * (_diameter * _settings.SparkScale);
                _sparks[i].color = new Color(1f, 1f, 1f, sparking ? _opacity * (1f - sparkProgress) : 0f);
            }
        }

        private bool TryHistory(float time, out Vector3 position)
        {
            position = Root.position;
            for (int i = 0; i < _historySize; i++)
            {
                int index = (_historyHead - i + HistoryCount) % HistoryCount;
                if (_historyTimes[index] > time) continue;
                position = _historyPositions[index];
                if (i > 0)
                {
                    int newer = (index + 1) % HistoryCount;
                    float span = _historyTimes[newer] - _historyTimes[index];
                    if (span > 0f) position = Vector3.Lerp(position, _historyPositions[newer],
                        (time - _historyTimes[index]) / span);
                }
                return true;
            }
            return false;
        }
    }

    /// <summary>Round ball and soft glow sprites drawn in code, shared by every circle ball.</summary>
    internal static class TraitCircleBallSprites
    {
        private const int Size = 128;
        private static Sprite _body;
        private static Sprite _glow;
        private static Sprite _highlight;

        /// <summary>White shaded ball with a highlight; tinted by the card color.</summary>
        internal static Sprite Body => _body != null ? _body : _body = Create(true);
        /// <summary>White soft disc; tinted and made translucent by the card color.</summary>
        internal static Sprite Glow => _glow != null ? _glow : _glow = Create(false);
        internal static Sprite Highlight => _highlight != null ? _highlight : _highlight = CreateHighlight();

        private static Sprite CreateHighlight()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "TraitCircleBallHighlight", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[Size * Size];
            float half = Size * 0.5f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = (x + 0.5f - half) / half + 0.34f;
                    float dy = (y + 0.5f - half) / half - 0.38f;
                    float alpha = Mathf.Exp(-(dx * dx / 0.025f + dy * dy / 0.018f));
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 220f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite result = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
            result.hideFlags = HideFlags.HideAndDontSave;
            return result;
        }

        private static Sprite Create(bool ball)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = ball ? "TraitCircleBallBody" : "TraitCircleBallGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[Size * Size];
            float half = Size * 0.5f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha, shade;
                    if (ball)
                    {
                        alpha = Mathf.Clamp01((1f - distance) * half * 0.5f);
                        // Rounded volume, upper-left specular, lower reflected light and rim.
                        float lx = dx + 0.34f, ly = dy - 0.38f;
                        float highlight = Mathf.Exp(-(lx * lx / 0.035f + ly * ly / 0.025f));
                        float broad = Mathf.Exp(-(lx * lx + ly * ly) * 2.2f);
                        float reflected = Mathf.Exp(-((dx - 0.28f) * (dx - 0.28f) / 0.25f +
                            (dy + 0.62f) * (dy + 0.62f) / 0.035f));
                        float rim = Mathf.Pow(Mathf.Clamp01(distance), 5f);
                        shade = Mathf.Clamp01(0.40f + 0.32f * broad + 0.22f * rim +
                            0.16f * reflected + 0.42f * highlight);
                    }
                    else
                    {
                        float falloff = Mathf.Clamp01(1f - distance);
                        alpha = falloff * falloff;
                        shade = 1f;
                    }
                    byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(shade) * 255f);
                    pixels[y * Size + x] = new Color32(v, v, v, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            // One world unit across, so a ball's scale is its diameter.
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
