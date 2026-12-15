using CursorHunter.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace CursorHunter.Progression
{
    public static class TraitAudioFeedback
    {
        public static void PlayHover(PointerEventData eventData)
        {
            if (eventData == null || eventData.dragging || !IsMouseOrPen(eventData)) return;
            SoundEffects.Play(SoundCue.UiHover, 0.12f);
        }

        private static bool IsMouseOrPen(PointerEventData eventData) =>
            eventData is ExtendedPointerEventData pointer
                ? pointer.pointerType == UIPointerType.MouseOrPen
                : eventData.pointerId < 0;

        public static void PlayClick() => SoundEffects.Play(SoundCue.UiClick, 0.16f);
        public static void PlayUpgrade() => SoundEffects.Play(SoundCue.Upgrade, 0.26f);
        public static void PlayRelicReveal() => SoundEffects.Play(SoundCue.RelicReveal, 0.34f);
    }
}
