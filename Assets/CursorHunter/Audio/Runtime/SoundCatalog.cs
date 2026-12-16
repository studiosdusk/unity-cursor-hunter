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
            [Min(0f)] public float minimumInterval = 0.05f;
            [Range(1, 24)] public int maxVoices = 2;
            [Range(0, 256)] public int priority = 128;
        }

        public Entry[] entries = Array.Empty<Entry>();
    }
}
