using CursorHunter.Audio;

namespace CursorHunter.Progression
{
    public static class TraitAudioFeedback
    {
        public static void PlayClick() => SoundEffects.Play(SoundCue.UiClick, 0.16f);
        public static void PlayUpgrade() => SoundEffects.Play(SoundCue.Upgrade, 0.26f);
        public static void PlayRelicReveal() => SoundEffects.Play(SoundCue.RelicReveal, 0.34f);
    }
}
