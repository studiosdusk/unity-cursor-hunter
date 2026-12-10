using System;
using System.Reflection;
using CursorHunter.Audio;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CursorHunter.Combat.Tests
{
    internal static class SkillAudioTestUtil
    {
        public static void Reset()
        {
            var root = GameObject.Find("CursorHunter_SoundEffects");
            if (root != null) Object.DestroyImmediate(root);
            typeof(SoundEffects).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }

        public static bool WasAssigned(SoundCue cue)
        {
            var catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            var entry = Array.Find(catalog.entries, item => item.cue == cue);
            var root = GameObject.Find("CursorHunter_SoundEffects");
            return entry != null && entry.clip != null && root != null &&
                Array.Exists(root.GetComponents<AudioSource>(), source => source.clip == entry.clip);
        }

        public static int PlayingCount(SoundCue cue)
        {
            var catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
            var entry = Array.Find(catalog.entries, item => item.cue == cue);
            var root = GameObject.Find("CursorHunter_SoundEffects");
            if (entry == null || entry.clip == null || root == null) return 0;
            return Array.FindAll(root.GetComponents<AudioSource>(),
                source => source.isPlaying && source.clip == entry.clip).Length;
        }
    }
}
