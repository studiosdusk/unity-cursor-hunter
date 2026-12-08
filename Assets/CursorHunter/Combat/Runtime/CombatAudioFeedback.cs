using CursorHunter.Audio;

namespace CursorHunter.Combat
{
    internal static class CombatAudioFeedback
    {
        public static void PlayMonsterHit(bool critical, UnityEngine.Object owner) =>
            SoundEffects.Play(critical ? SoundCue.CombatCritical : SoundCue.CombatHit,
                critical ? 0.4f : 0.32f, owner: owner);

        public static void PlayMonsterDeath(bool boss, UnityEngine.Object owner)
        {
            if (boss) SoundEffects.Play(SoundCue.CombatBossDeath, 0.4f, owner: owner);
        }

        public static void PlaySkill(string skillId, UnityEngine.Object owner = null)
        {
            switch (skillId)
            {
                case HeadshotSkillController.SkillId: SoundEffects.Play(SoundCue.Headshot, 0.22f); break;
                case ThunderSkillController.SkillId: SoundEffects.Play(SoundCue.Thunder, 0.2f, owner: owner); break;
                case FlameExhaustSkillController.SkillId: SoundEffects.Play(SoundCue.FlameExhaust, 0.22f); break;
                case MagicBallSkillController.SkillId: SoundEffects.Play(SoundCue.MagicBall, 0.22f); break;
                case LaserSkillController.SkillId: SoundEffects.Play(SoundCue.Laser, 0.32f, owner: owner); break;
                case PetSkillController.SkillId: SoundEffects.Play(SoundCue.Pet, 0.22f); break;
            }
        }

    }
}
