using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// Bomb-only presentation: it shakes when hit, then turns to the danger sprite when nearly broken and
    /// shakes and swells while its fuse burns. The ground shadow and combat hitbox stay still.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TraitBombFeedback : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer flashOverlay;

        [Header("피격")]
        [SerializeField, Min(0.01f)] private float hitSeconds = 0.2f;
        [SerializeField, Range(0f, 30f)] private float hitShakeAngle = 8f;
        [SerializeField, Range(0f, 1f)] private float flashOpacity = 0.55f;

        [Header("위험 상태")]
        [SerializeField, Tooltip("위험 상태에서 보여 줄 이미지.")]
        private Sprite dangerSprite;
        [SerializeField, Range(0f, 100f), Tooltip("남은 체력이 이 비율(%) 이하이면 위험 이미지로 바뀌고 도화선이 시작됩니다.")]
        private float dangerHealthPercent = 20f;

        [Header("폭발 직전 (도화선)")]
        [SerializeField, Min(0f), Tooltip("좌우로 떨리는 폭 (외형 프리팹의 로컬 단위).")]
        private float trembleDistance = 0.25f;
        [SerializeField, Range(0f, 45f)] private float fuseShakeAngle = 18f;
        [SerializeField, Min(0f)] private float fuseShakesPerSecond = 22f;
        [SerializeField, Min(1f), Tooltip("폭발 순간까지 커지는 최대 배율.")]
        private float fuseSwellScale = 1.35f;

        private MonsterCombatTarget _owner;
        private CombatRunController _combat;
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private Vector3 _restScale;
        private Sprite _restSprite;
        private float _time;
        private float _hitElapsed = -1f;
        private float _fuseElapsed;
        private float _fuseSeconds;
        private bool _initialized;

        public bool IsDangerous { get; private set; }
        public bool IsFuseLit { get; private set; }
        internal Vector3 Center => body != null ? body.bounds.center : transform.position;

        internal bool Initialize(MonsterCombatTarget owner, CombatRunController combat)
        {
            if (owner == null || body == null || body.sprite == null || flashOverlay == null)
                return false;

            Cancel();
            _owner = owner;
            _combat = combat;
            _restPosition = body.transform.localPosition;
            _restRotation = body.transform.localRotation;
            _restScale = body.transform.localScale;
            _restSprite = body.sprite;
            _time = 0f;
            _initialized = true;
            flashOverlay.sprite = body.sprite;
            flashOverlay.color = new Color(1f, 1f, 1f, 0f);

            // Size comes from the MonsterDefinition snapshot; its center follows the visible bomb.
            Transform hitArea = owner.transform.Find("HitArea");
            BoxCollider2D hitbox = hitArea != null ? hitArea.GetComponent<BoxCollider2D>() : null;
            if (hitbox == null) return false;
            Vector3 center = hitbox.transform.InverseTransformPoint(body.bounds.center);
            hitbox.offset = new Vector2(center.x, center.y);
            return true;
        }

        internal void OnHit()
        {
            if (!_initialized || _owner == null) return;
            _hitElapsed = 0f;
            if (_owner.CurrentHealth * 100d <= _owner.MaxHealth * (double)dangerHealthPercent)
                ShowDanger();
            Render();
        }

        internal void PlayFuse(float seconds)
        {
            if (!_initialized) return;
            IsFuseLit = true;
            _fuseSeconds = seconds;
            _fuseElapsed = 0f;
            _hitElapsed = -1f;
            // One big hit can break it without ever passing through the danger range.
            ShowDanger();
            Render();
        }

        private void Update()
        {
            if (!_initialized || _combat != null && !_combat.IsRunning) return;
            Advance(Time.deltaTime);
        }

        internal void Advance(float seconds)
        {
            if (!_initialized || seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            _time += seconds;
            if (_hitElapsed >= 0f)
            {
                _hitElapsed += seconds;
                if (_hitElapsed >= hitSeconds) _hitElapsed = -1f;
            }
            if (IsFuseLit) _fuseElapsed += seconds;
            Render();
        }

        private void ShowDanger()
        {
            IsDangerous = true;
            if (dangerSprite == null) return;
            body.sprite = dangerSprite;
            flashOverlay.sprite = dangerSprite;
        }

        private void Render()
        {
            if (body == null || flashOverlay == null) return;
            float angle = 0f;
            float offset = 0f;
            float swell = 1f;
            float flash = 0f;
            if (IsFuseLit)
            {
                float progress = _fuseSeconds > 0f ? Mathf.Clamp01(_fuseElapsed / _fuseSeconds) : 1f;
                float strength = Mathf.Lerp(0.5f, 1f, progress);
                float wave = Mathf.Sin(_time * fuseShakesPerSecond * Mathf.PI * 2f);
                angle = wave * fuseShakeAngle * strength;
                offset = wave * trembleDistance * 2f * strength;
                swell = Mathf.Lerp(1f, fuseSwellScale, progress);
            }
            if (_hitElapsed >= 0f)
            {
                float progress = Mathf.Clamp01(_hitElapsed / Mathf.Max(0.01f, hitSeconds));
                float remaining = 1f - progress;
                angle += Mathf.Sin(progress * Mathf.PI * 6f) * hitShakeAngle * remaining;
                flash = flashOpacity * remaining * remaining;
            }
            body.transform.localPosition = _restPosition + new Vector3(offset, 0f, 0f);
            body.transform.localRotation = _restRotation * Quaternion.Euler(0f, 0f, angle);
            body.transform.localScale = _restScale * swell;
            flashOverlay.color = new Color(1f, 1f, 1f, flash);
        }

        internal void Cancel()
        {
            _hitElapsed = -1f;
            IsFuseLit = false;
            IsDangerous = false;
            if (!_initialized || body == null || flashOverlay == null) return;
            body.sprite = _restSprite;
            flashOverlay.sprite = _restSprite;
            body.transform.localPosition = _restPosition;
            body.transform.localRotation = _restRotation;
            body.transform.localScale = _restScale;
            flashOverlay.color = new Color(1f, 1f, 1f, 0f);
        }
    }
}
