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
        [Header("골드·다이아 등급")]
        [SerializeField] private Image[] frames;
        [SerializeField] private Sprite goldFrame;
        [SerializeField] private Sprite diamondFrame;
        [SerializeField] private Color diamondFrameColor = new Color32(151, 237, 246, 255);

        private TraitCardCanvas owner;
        private Vector3 baseScale;
        private Tween scaleTween;
        public string CardId { get; private set; }

        private void Awake() => baseScale = transform.localScale;

        /// <summary>Each instantiated icon keeps one card and its corresponding rank frame.</summary>
        public void Bind(TraitCardCanvas canvas, string cardId, TraitCardRank rank)
        {
            owner = canvas;
            CardId = cardId;
            Sprite frameSprite = rank == TraitCardRank.Diamond ? diamondFrame :
                rank == TraitCardRank.Gold ? goldFrame : null;
            if (frameSprite == null || frames == null) return;
            foreach (var frame in frames)
                if (frame != null)
                {
                    frame.sprite = frameSprite;
                    if (rank == TraitCardRank.Diamond) frame.color = diamondFrameColor;
                }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner == null) return;
            TraitAudioFeedback.PlayHover(eventData);
            owner.HoverOwnedIcon(this, true);
        }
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
