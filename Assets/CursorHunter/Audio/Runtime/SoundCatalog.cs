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
            [Range(0, 256)] public int priority = 128;
        }

        [Header("커서 타격음")]
        [InspectorName("최대 동시 재생 수"), Range(1, SoundEffects.VoiceCount)]
        [Tooltip("커서 타격음이 이 개수만큼 재생 중이면 새 타격음만 생략합니다. 공격 판정과 다른 효과음에는 영향을 주지 않습니다.")]
        public int cursorHitMaxVoices = 8;

        [Header("효과음 목록")]
        public Entry[] entries = Array.Empty<Entry>();
    }
}
