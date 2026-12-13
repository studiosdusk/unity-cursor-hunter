using System;
using CursorHunter.Data;
using CursorHunter.Audio;
using DG.Tweening;
using UnityEngine;

namespace CursorHunter.Progression
{
    /// <summary>Flips the prepared cards below this object one after another, left to right.</summary>
    [DisallowMultipleComponent]
    public sealed class TraitCardFlipGroup : MonoBehaviour
    {
        [Tooltip("다음 카드가 뒤집히기 시작하기까지의 간격입니다.")]
        [SerializeField, Min(0)] private float cardRevealInterval = .12f;

        private Sequence revealSequence;

        public bool IsRevealing { get; private set; }
        /// <summary>Raised after a reveal played to its end. A cancelled reveal does not raise it.</summary>
        public event Action RevealFinished;

        /// <summary>Plays every card on which PrepareReveal was called.</summary>
        /// <returns>False when already playing or when there is no prepared card.</returns>
        public bool PlayReveal()
        {
            if (IsRevealing || !isActiveAndEnabled) return false;
            Sequence sequence = null;
            float startTime = 0f;
            foreach (var card in GetComponentsInChildren<TraitCardFlipView>())
            {
                if (!card.IsRevealPending) continue;
                // Unscaled time: the reveal must run even while the game is paused.
                if (sequence == null) sequence = DOTween.Sequence().SetUpdate(true).SetEase(Ease.Linear).Pause();
                Sequence cardSequence = card.CreateRevealSequence(this);
                float duration = cardSequence.Duration(false);
                sequence.Insert(startTime, cardSequence);
                // A diamond gets the stage until its slower flip and flash are complete.
                startTime += card.RevealRank == TraitCardRank.Diamond
                    ? duration + cardRevealInterval : cardRevealInterval;
            }
            if (sequence == null) return false;
            IsRevealing = true;
            revealSequence = sequence.OnComplete(Finish);
            revealSequence.Play();
            return true;
        }

        /// <summary>Stops the timeline and snaps every card to its final state.</summary>
        public void CancelReveal()
        {
            revealSequence?.Kill();
            revealSequence = null;
            SoundEffects.StopOwner(this);
            CompleteCards();
            IsRevealing = false;
        }

        public void SetPresentationPaused(bool paused)
        {
            if (revealSequence == null) return;
            if (paused) revealSequence.Pause();
            else revealSequence.Play();
        }

        private void Finish()
        {
            revealSequence = null;
            CompleteCards();
            IsRevealing = false;
            RevealFinished?.Invoke();
        }

        private void CompleteCards()
        {
            foreach (var card in GetComponentsInChildren<TraitCardFlipView>(true)) card.CompleteReveal();
        }

        private void OnDisable() => CancelReveal();
    }
}
