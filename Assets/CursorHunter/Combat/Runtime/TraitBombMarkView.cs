using CursorHunter.Contracts;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>The sprite bobbing and pulsing above a marked monster, animated on the combat clock.</summary>
    [DisallowMultipleComponent]
    public sealed class TraitBombMarkView : MonoBehaviour
    {
        private CombatRunController _combat;
        private SpriteRenderer _renderer;
        private BombMarkTraitSnapshot _settings;
        private MonsterCombatTarget _target;
        private float _headOffset;
        private float _shownAt;

        internal void Setup(CombatRunController combat, Sprite sprite, BombMarkTraitSnapshot settings)
        {
            _combat = combat;
            _settings = settings;
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sprite = sprite;
            _renderer.sortingOrder = settings.MarkSortingOrder;
            Hide();
        }

        internal void Show(MonsterCombatTarget target)
        {
            _target = target;
            _shownAt = _combat.ElapsedSeconds;
            // Measured once so that animation frames of the monster do not shake the mark.
            _headOffset = target.TryGetHitEffectBounds(out Bounds bounds)
                ? bounds.max.y - target.transform.position.y : 1f;
            gameObject.SetActive(true);
            Refresh();
        }

        internal void Hide()
        {
            _target = null;
            gameObject.SetActive(false);
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            // The controller releases the mark on its next tick; never draw it over a corpse.
            bool visible = _target != null && _target.IsActive;
            _renderer.enabled = visible;
            if (!visible) return;

            float time = _combat.ElapsedSeconds - _shownAt;
            float scale = _combat.SpatialSkillScale;
            float bob = Mathf.Sin(time * _settings.MarkBobSpeed * Mathf.PI * 2f) * _settings.MarkBobHeight;
            float pulse = 1f + Mathf.Sin(time * _settings.MarkPulseSpeed * Mathf.PI * 2f) * _settings.MarkPulseAmount;
            float height = _headOffset + (_settings.MarkHeightOffset + bob) * scale;
            transform.position = _target.transform.position + new Vector3(0f, height, 0f);
            transform.localScale = Vector3.one * (_settings.MarkScale * scale * pulse);
        }
    }
}
