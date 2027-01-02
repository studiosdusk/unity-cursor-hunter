using UnityEngine;

namespace CursorHunter.Audio
{
    /// <summary>Cues referencing the same asset share both their voice budget and their playback interval.</summary>
    [CreateAssetMenu(menuName = "Cursor Hunter/Audio/Sound Concurrency Group")]
    public sealed class SoundConcurrencyGroup : ScriptableObject
    {
        [InspectorName("그룹 최대 동시 재생 수"), Range(1, SoundEffects.VoiceCount)]
        public int maxConcurrentVoices = 3;

        [InspectorName("그룹 최소 재생 간격 (초)"), Min(0f)]
        public float minPlayInterval = 0.04f;
    }
}
