using CursorHunter.Data;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CursorHunter.Progression
{
    /// <summary>Animates an owned card icon and routes its hover events to the canvas.</summary>
    [DisallowMultipleComponent]
    public sealed class TraitCardOwnedIcon : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField, Min(1f)] private float hoverScale = 1.08f;
        [SerializeField, Min(.01f)] private float hoverDuration = .14f;
        [Header("골드 등급")]
        [SerializeField] private Image[] frames;
        [SerializeField] private Sprite goldFrame;

        private TraitCardCanvas owner;
        private Vector3 baseScale;
        private Tween scaleTween;
        public string CardId { get; private set; }

        private void Awake() => baseScale = transform.localScale;

        /// <summary>Each instantiated icon keeps one card, so the authored frame only changes for gold.</summary>
        public void Bind(TraitCardCanvas canvas, string cardId, TraitCardRank rank)
        {
            owner = canvas;
            CardId = cardId;
            if (rank != TraitCardRank.Gold || goldFrame == null || frames == null) return;
            foreach (var frame in frames)
                if (frame != null) frame.sprite = goldFrame;
        }

        public void OnPointerEnter(PointerEventData eventData) { if (owner != null) owner.HoverOwnedIcon(this, true); }
        public void OnPointerExit(PointerEventData eventData) { if (owner != null) owner.HoverOwnedIcon(this, false); }

        internal void SetHovered(bool hovered)
        {
            if (!isActiveAndEnabled) return;
            scaleTween?.Kill();
            scaleTween = transform.DOScale(baseScale * (hovered ? hoverScale : 1f), hoverDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetRecyclable(false);
        }

        private void OnDisable()
        {
            scaleTween?.Kill();
            scaleTween = null;
            transform.localScale = baseScale;
            if (owner != null) owner.HoverOwnedIcon(this, false);
        }
    }
}
