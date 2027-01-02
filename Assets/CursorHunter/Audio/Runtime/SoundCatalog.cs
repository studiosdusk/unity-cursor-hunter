using System;
using UnityEngine;

namespace CursorHunter.Audio
{
    // Values are serialized in SoundCatalog.asset; append new cues without renumbering.
    public enum SoundCue
    {
        MonsterHit01, MonsterHit02, MonsterHit03, MonsterHit04, MonsterHit05,
        MonsterHit06, MonsterHit07, MonsterHit08, MonsterHit09, MonsterHit10,
        MonsterDeath01, MonsterDeath02, MonsterDeath03, MonsterDeath04, MonsterDeath05,
        MonsterDeath06, MonsterDeath07, MonsterDeath08, MonsterDeath09, MonsterDeath10,
        Headshot, Thunder, FlameExhaust, MagicBall, Laser, Pet,
        TornadoCast, TornadoWind, UiClick, Upgrade, RelicReveal,
        GemCommon, GemBonus, RewardCount,
        TraitCardFlip, TraitCardGold, TraitCardDiamond, TraitCardSelect,
        TraitCardReroll, TraitCardError,
        CombatHit, CombatCritical, CombatDeath, CombatBossDeath,
        UiHover, PetAcquired, CursorHit, TornadoHit
    }

    [CreateAssetMenu(menuName = "Cursor Hunter/Audio/Sound Catalog")]
    public sealed class SoundCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public SoundCue cue;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("숫자가 작을수록 중요합니다. 풀이 가득 차면 더 낮은 우선순위의 단발음만 교체합니다.")]
            [Range(0, 256)] public int priority = 128;

            [InspectorName("최대 동시 재생 수"), Range(1, SoundEffects.VoiceCount)]
            public int maxConcurrentVoices = SoundEffects.VoiceCount;
            [InspectorName("최소 재생 간격 (초)"), Min(0f)]
            [Tooltip("0이면 같은 프레임에도 여러 번 재생할 수 있습니다.")]
            public float minPlayInterval;
            [InspectorName("동시 재생 그룹")]
            [Tooltip("그룹을 지정하면 개별 한도와 간격 대신 그룹 에셋의 두 설정을 함께 사용합니다.")]
            public SoundConcurrencyGroup concurrencyGroup;

            internal int Limit => Mathf.Clamp(concurrencyGroup != null
                ? concurrencyGroup.maxConcurrentVoices : maxConcurrentVoices, 1, SoundEffects.VoiceCount);
            internal float Interval => Mathf.Max(0f, concurrencyGroup != null
                ? concurrencyGroup.minPlayInterval : minPlayInterval);
            internal object WindowKey => concurrencyGroup != null ? (object)concurrencyGroup : this;
        }

        [Header("효과음 목록")]
        public Entry[] entries = Array.Empty<Entry>();
    }
}
