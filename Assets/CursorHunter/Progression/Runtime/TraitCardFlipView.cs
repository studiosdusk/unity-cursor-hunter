using System;
using CursorHunter.Data;
using CursorHunter.Audio;
using DG.Tweening;
using UnityEngine;

namespace CursorHunter.Progression
{
    /// <summary>
    /// Flips one card around Y: turns the back edge-on, swaps faces while nothing is visible,
    /// then turns the front in from the opposite side. Presentation only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TraitCardFlipView : MonoBehaviour
    {
        private const float GlowRiseSeconds = .045f;
        private const float GlowStartScale = .95f;
        private const float GlowEndScale = 1.035f;

        [Tooltip("회전·확대 대상입니다. 카드 루트는 클릭 영역과 레이아웃을 위해 움직이지 않습니다.")]
        [SerializeField] private RectTransform visual;
        [SerializeField] private GameObject lockedView;
        [Tooltip("예고 동작에서 흔드는 뒷면 아이콘입니다.")]
        [SerializeField] private RectTransform lockedImage;
        [SerializeField] private GameObject revealedView;
        [SerializeField] private CanvasGroup revealGlow;
        [SerializeField] private TraitDiamondRevealBurst diamondBurst;

        [Header("연출 시간")]
        [SerializeField, Min(.01f)] private float anticipationSeconds = .12f;
        [SerializeField] private float lockTiltDegrees = 3;
        [SerializeField, Min(.01f)] private float turnOutSeconds = .18f;
        [SerializeField, Min(.01f)] private float turnInSeconds = .22f;
        [SerializeField, Min(.01f)] private float settleSeconds = .14f;
        [Header("크기와 빛")]
        [SerializeField, Min(.01f)] private float windUpScale = .985f;
        [SerializeField, Min(.01f)] private float revealScale = 1.025f;
        [SerializeField, Range(0, 1)] private float glowOpacity = .18f;
        [SerializeField, Min(.01f)] private float glowSeconds = .24f;
        [Header("골드 공개")]
        [SerializeField, Range(0, 1)] private float goldGlowOpacity = .46f;
        [SerializeField, Min(.01f)] private float goldGlowSeconds = .38f;
        [SerializeField, Min(.01f)] private float goldFlashSeconds = .65f;
        [SerializeField, Min(1f)] private float goldRevealScale = 1.06f;
        [Header("다이아 공개")]
        [SerializeField, Min(.01f)] private float diamondAnticipationSeconds = .32f;
        [SerializeField, Min(.01f)] private float diamondTurnOutSeconds = .5f;
        [SerializeField, Min(0f)] private float diamondEdgeHoldSeconds = .18f;
        [SerializeField, Min(.01f)] private float diamondTurnInSeconds = .52f;
        [SerializeField, Min(.01f)] private float diamondSettleSeconds = .24f;
        [SerializeField, Range(0, 1)] private float diamondWindupGlow = .3f;
        [SerializeField, Range(0, 1)] private float diamondGlowOpacity = .76f;
        [SerializeField, Min(.01f)] private float diamondGlowSeconds = .7f;
        [SerializeField, Min(.01f)] private float diamondFlashSeconds = 1.05f;
        [SerializeField, Min(.01f)] private float diamondBurstSeconds = .85f;
        [SerializeField, Min(1f)] private float diamondRevealScale = 1.08f;

        private Vector3 visualScale, glowScale;
        private Quaternion visualRotation, lockedImageRotation;
        private bool faceRevealed;
        private TraitCardRank revealRank;
        private Action<float> revealFlash;

        /// <summary>True from PrepareReveal until CompleteReveal; hover and clicks are ignored meanwhile.</summary>
        public bool IsRevealPending { get; private set; }
        public bool IsShowingBack => lockedView != null && lockedView.activeSelf;
        public TraitCardRank RevealRank => revealRank;
        /// <summary>Raised after the card reached its final state, with the face it ended on.</summary>
        public event Action<bool> RevealCompleted;

        /// <summary>Sets the face that matches the data. A pending flip keeps the back until its swap.</summary>
        public void Present(bool revealed)
        {
            faceRevealed = revealed;
            if (!IsRevealPending) ShowFace(revealed);
        }

        public void PrepareReveal(TraitCardRank rank = TraitCardRank.Normal, Action<float> flash = null)
        {
            if (IsRevealPending)
            {
                revealFlash?.Invoke(1f);
                RestoreTransforms();
            }
            revealRank = rank;
            revealFlash = flash;
            if (diamondBurst != null) diamondBurst.SetProgress(0f);
            visualScale = visual.localScale;
            visualRotation = visual.localRotation;
            lockedImageRotation = lockedImage.localRotation;
            glowScale = revealGlow.transform.localScale;
            IsRevealPending = true;
            ShowFace(false);
            revealGlow.alpha = 0;
            revealGlow.transform.localScale = glowScale * GlowStartScale;
            revealGlow.gameObject.SetActive(true);
        }

        /// <summary>Returns a paused sequence so a group can place it on its own timeline.</summary>
        public Sequence CreateRevealSequence(UnityEngine.Object soundOwner = null)
        {
            if (!IsRevealPending) PrepareReveal();
            // The project default ease is OutQuad, which would distort the timeline of a sequence.
            Sequence sequence = DOTween.Sequence().SetEase(Ease.Linear).Pause();
            UnityEngine.Object audioOwner = soundOwner != null ? soundOwner : this;
            bool diamond = revealRank == TraitCardRank.Diamond;
            bool gold = revealRank == TraitCardRank.Gold;
            float anticipation = diamond ? diamondAnticipationSeconds : anticipationSeconds;
            float turnOutDuration = diamond ? diamondTurnOutSeconds : turnOutSeconds;
            float turnInDuration = diamond ? diamondTurnInSeconds : turnInSeconds;
            float settleDuration = diamond ? diamondSettleSeconds : settleSeconds;
            float targetScale = diamond ? diamondRevealScale : gold ? goldRevealScale : revealScale;

            sequence.AppendCallback(() => SoundEffects.Play(SoundCue.TraitCardFlip, 0.4f, owner: audioOwner));
            float tilt = 0;
            sequence.Append(DOTween.To(() => tilt, value => { tilt = value; Tilt(value); }, 1f, anticipation)
                .SetEase(Ease.Linear));

            float turnOut = 0;
            sequence.Append(DOTween.To(() => turnOut, value => { turnOut = value; Turn(value); }, -90f, turnOutDuration)
                .SetEase(Ease.InQuad));
            sequence.Join(visual.DOScale(visualScale * windUpScale, turnOutDuration).SetEase(Ease.InQuad));

            if (diamond) sequence.AppendInterval(diamondEdgeHoldSeconds);

            sequence.AppendCallback(() =>
            {
                ShowFace(faceRevealed);
                Turn(90);
                if (gold) SoundEffects.Play(SoundCue.TraitCardGold, 0.34f, owner: audioOwner);
                else if (diamond) SoundEffects.Play(SoundCue.TraitCardDiamond, 0.38f, owner: audioOwner);
            });
            float faceTime = sequence.Duration(false);

            float turnIn = 90;
            sequence.Append(DOTween.To(() => turnIn, value => { turnIn = value; Turn(value); }, 0f, turnInDuration)
                .SetEase(Ease.OutCubic));
            sequence.Join(visual.DOScale(visualScale * targetScale, turnInDuration).SetEase(Ease.OutCubic));
            sequence.Append(visual.DOScale(visualScale, settleDuration).SetEase(Ease.OutQuad));

            if (diamond)
            {
                // Build suspense on the hidden back, then bloom as the front appears.
                float windupStart = Mathf.Min(.06f, faceTime * .5f);
                sequence.Insert(windupStart, DOTween.To(() => revealGlow.alpha, value => revealGlow.alpha = value,
                    diamondWindupGlow, Mathf.Max(.001f, faceTime - windupStart)).SetEase(Ease.InQuad));
                sequence.Insert(faceTime, DOTween.To(() => revealGlow.alpha, value => revealGlow.alpha = value,
                    diamondGlowOpacity, .08f).SetEase(Ease.OutQuad));
                sequence.Insert(faceTime + .08f, DOTween.To(() => revealGlow.alpha, value => revealGlow.alpha = value,
                    0f, diamondGlowSeconds).SetEase(Ease.OutQuad));
                sequence.Insert(windupStart, revealGlow.transform.DOScale(glowScale * 1.14f,
                    faceTime + diamondGlowSeconds).SetEase(Ease.OutQuad));
            }
            else
            {
                float opacity = gold ? goldGlowOpacity : glowOpacity;
                float duration = gold ? goldGlowSeconds : glowSeconds;
                float rise = 0, fall = opacity;
                sequence.Insert(faceTime, DOTween.To(() => rise, value => { rise = value; revealGlow.alpha = value; },
                    opacity, GlowRiseSeconds).SetEase(Ease.OutQuad));
                sequence.Insert(faceTime + GlowRiseSeconds, DOTween.To(() => fall,
                    value => { fall = value; revealGlow.alpha = value; }, 0f, duration).SetEase(Ease.OutQuad));
                sequence.Insert(faceTime, revealGlow.transform.DOScale(glowScale * (gold ? 1.09f : GlowEndScale),
                    GlowRiseSeconds + duration).SetEase(Ease.OutQuad));
            }

            if ((gold || diamond) && revealFlash != null)
            {
                float progress = 0;
                sequence.Insert(faceTime, DOTween.To(() => progress, value => { progress = value; revealFlash?.Invoke(value); },
                    1f, diamond ? diamondFlashSeconds : goldFlashSeconds).SetEase(Ease.Linear));
            }
            if (diamond && diamondBurst != null)
            {
                float burstProgress = 0f;
                sequence.Insert(faceTime, DOTween.To(() => burstProgress,
                    value => { burstProgress = value; diamondBurst.SetProgress(value); },
                    1f, diamondBurstSeconds).SetEase(Ease.Linear));
            }
            return sequence;
        }

        /// <summary>Ends or aborts the flip and snaps to the final state. Safe to call repeatedly.</summary>
        public void CompleteReveal()
        {
            if (!IsRevealPending) return;
            RestoreTransforms();
            IsRevealPending = false;
            revealGlow.alpha = 0;
            revealGlow.gameObject.SetActive(false);
            revealFlash?.Invoke(1f);
            if (diamondBurst != null) diamondBurst.SetProgress(0f);
            revealFlash = null;
            ShowFace(faceRevealed);
            RevealCompleted?.Invoke(faceRevealed);
        }

        private void ShowFace(bool revealed)
        {
            lockedView.SetActive(!revealed);
            revealedView.SetActive(revealed);
        }

        private void Tilt(float progress) => lockedImage.localRotation = lockedImageRotation *
            Quaternion.Euler(0, 0, Mathf.Sin(progress * Mathf.PI * 2) * lockTiltDegrees * (1 - progress));

        private void Turn(float angle) => visual.localRotation = visualRotation * Quaternion.Euler(0, angle, 0);

        private void RestoreTransforms()
        {
            if (visual != null)
            {
                visual.localScale = visualScale;
                visual.localRotation = visualRotation;
            }
            if (lockedImage != null) lockedImage.localRotation = lockedImageRotation;
            if (revealGlow != null) revealGlow.transform.localScale = glowScale;
        }

        private void OnDisable() { SoundEffects.StopOwner(this); CompleteReveal(); }
    }
}
