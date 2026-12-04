using System;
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

        private Vector3 visualScale, glowScale;
        private Quaternion visualRotation, lockedImageRotation;
        private bool faceRevealed;

        /// <summary>True from PrepareReveal until CompleteReveal; hover and clicks are ignored meanwhile.</summary>
        public bool IsRevealPending { get; private set; }
        public bool IsShowingBack => lockedView != null && lockedView.activeSelf;
        /// <summary>Raised after the card reached its final state, with the face it ended on.</summary>
        public event Action<bool> RevealCompleted;

        /// <summary>Sets the face that matches the data. A pending flip keeps the back until its swap.</summary>
        public void Present(bool revealed)
        {
            faceRevealed = revealed;
            if (!IsRevealPending) ShowFace(revealed);
        }

        public void PrepareReveal()
        {
            if (IsRevealPending) RestoreTransforms();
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
        public Sequence CreateRevealSequence()
        {
            if (!IsRevealPending) PrepareReveal();
            // The project default ease is OutQuad, which would distort the timeline of a sequence.
            Sequence sequence = DOTween.Sequence().SetEase(Ease.Linear).Pause();

            float tilt = 0;
            sequence.Append(DOTween.To(() => tilt, value => { tilt = value; Tilt(value); }, 1f, anticipationSeconds)
                .SetEase(Ease.Linear));

            float turnOut = 0;
            sequence.Append(DOTween.To(() => turnOut, value => { turnOut = value; Turn(value); }, -90f, turnOutSeconds)
                .SetEase(Ease.InQuad));
            sequence.Join(visual.DOScale(visualScale * windUpScale, turnOutSeconds).SetEase(Ease.InQuad));

            sequence.AppendCallback(() =>
            {
                ShowFace(faceRevealed);
                Turn(90);
            });
            float faceTime = sequence.Duration(false);

            float turnIn = 90;
            sequence.Append(DOTween.To(() => turnIn, value => { turnIn = value; Turn(value); }, 0f, turnInSeconds)
                .SetEase(Ease.OutCubic));
            sequence.Join(visual.DOScale(visualScale * revealScale, turnInSeconds).SetEase(Ease.OutCubic));
            sequence.Append(visual.DOScale(visualScale, settleSeconds).SetEase(Ease.OutQuad));

            float rise = 0, fall = glowOpacity;
            sequence.Insert(faceTime, DOTween.To(() => rise, value => { rise = value; revealGlow.alpha = value; },
                glowOpacity, GlowRiseSeconds).SetEase(Ease.OutQuad));
            sequence.Insert(faceTime + GlowRiseSeconds, DOTween.To(() => fall,
                value => { fall = value; revealGlow.alpha = value; }, 0f, glowSeconds).SetEase(Ease.OutQuad));
            sequence.Insert(faceTime, revealGlow.transform.DOScale(glowScale * GlowEndScale,
                GlowRiseSeconds + glowSeconds).SetEase(Ease.OutQuad));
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

        private void OnDisable() => CompleteReveal();
    }
}
