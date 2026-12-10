using UnityEngine;

namespace CursorHunter.Audio
{
    public enum MusicCue { Upgrade, NormalCombat, BossCombat }

    [CreateAssetMenu(menuName = "Cursor Hunter/Audio/Music Catalog")]
    public sealed class MusicCatalog : ScriptableObject
    {
        public AudioClip upgrade;
        public AudioClip normalCombat;
        public AudioClip bossCombat;
        [Range(0f, 1f)] public float volume = 0.24f;
        [Min(0.01f)] public float fadeSeconds = 0.75f;

        public AudioClip ClipFor(MusicCue cue) => cue switch
        {
            MusicCue.Upgrade => upgrade,
            MusicCue.NormalCombat => normalCombat,
            MusicCue.BossCombat => bossCombat,
            _ => null
        };
    }
}
