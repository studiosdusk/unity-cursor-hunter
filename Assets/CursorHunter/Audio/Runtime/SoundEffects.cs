using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.Audio
{
    /// <summary>Bounded, shared 2D voices. Missing catalog clips are always silent.</summary>
    public static class SoundEffects
    {
        internal const int VoiceCount = 24;
        private const string CatalogPath = "Audio/SoundCatalog";
        private sealed class Voice
        {
            public AudioSource source;
            public SoundCatalog.Entry entry;
            public Object owner;
            public int token;
            public bool paused;
            public float requestedVolume;
            public bool IsBusy => token != 0 && (paused || source.isPlaying);
        }
        private static SoundCatalog _catalog;
        private static Dictionary<SoundCue, SoundCatalog.Entry> _cues;
        private static Voice[] _voices;
        private static GameObject _root;
        private static int _nextToken;
        private static float _masterVolume = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _catalog = null; _cues = null; _voices = null; _root = null; _nextToken = 0; _masterVolume = 1f;
        }

        public static void SetMasterVolume(float volume)
        {
            _masterVolume = Mathf.Clamp01(volume);
            if (_voices == null) return;
            foreach (Voice voice in _voices)
                if (voice.token != 0)
                    voice.source.volume = EffectiveVolume(voice.requestedVolume, voice.entry);
        }

        private static void LoadCatalog()
        {
            if (_cues != null) return;
            _cues = new Dictionary<SoundCue, SoundCatalog.Entry>();
            _catalog = Resources.Load<SoundCatalog>(CatalogPath);
            if (_catalog == null || _catalog.entries == null) return;
            foreach (SoundCatalog.Entry entry in _catalog.entries)
                if (entry != null && !_cues.ContainsKey(entry.cue))
                    _cues.Add(entry.cue, entry);
        }

        private static void CreatePool()
        {
            if (_root != null) return;
            _root = new GameObject("CursorHunter_SoundEffects");
            Object.DontDestroyOnLoad(_root);
            _voices = new Voice[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                AudioSource source = _root.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                _voices[i] = new Voice { source = source };
            }
        }

        public static bool HasClip(SoundCue cue)
        {
            LoadCatalog();
            return _cues.TryGetValue(cue, out var entry) && entry.clip != null && entry.volume > 0f;
        }

        private static bool AtCursorHitLimit(SoundCatalog.Entry entry)
        {
            int limit = Mathf.Clamp(_catalog.cursorHitMaxVoices, 1, VoiceCount);
            int active = 0;
            foreach (Voice voice in _voices)
            {
                if (voice.entry == entry && voice.IsBusy && ++active >= limit) return true;
            }
            return false;
        }

        public static int Play(SoundCue cue, float volume = 1f, float pitch = 1f,
            Object owner = null, bool loop = false)
        {
            if (!Application.isPlaying || volume <= 0f) return 0;
            LoadCatalog();
            if (!_cues.TryGetValue(cue, out var entry) || entry.clip == null || entry.volume <= 0f) return 0;
            CreatePool();
            if (cue == SoundCue.CursorHit && AtCursorHitLimit(entry)) return 0;
            Voice free = null;
            Voice victim = null;
            foreach (Voice voice in _voices)
            {
                if (!voice.IsBusy) { free = voice; break; }
                // A less important one-shot may be displaced, never an active loop.
                if (!voice.source.loop && voice.source.priority > entry.priority &&
                    (victim == null || voice.source.priority > victim.source.priority)) victim = voice;
            }
            Voice selected = free ?? victim;
            if (selected == null) return 0;
            AudioSource source = selected.source;
            source.Stop();
            source.clip = entry.clip;
            source.loop = loop;
            source.volume = EffectiveVolume(volume, entry);
            source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
            source.priority = Mathf.Clamp(entry.priority, 0, 256);
            selected.entry = entry; selected.owner = owner; selected.paused = false;
            selected.requestedVolume = volume;
            if (++_nextToken <= 0) _nextToken = 1;
            selected.token = _nextToken;
            source.Play();
            return selected.token;
        }

        private static Voice Find(int token)
        {
            if (token == 0 || _voices == null) return null;
            foreach (Voice voice in _voices)
                if (voice.token == token && voice.IsBusy) return voice;
            return null;
        }
        public static bool IsPlaying(int token) => Find(token) != null;
        public static void SetVolume(int token, float volume)
        {
            Voice voice = Find(token);
            if (voice != null)
            {
                voice.requestedVolume = Mathf.Clamp01(volume);
                voice.source.volume = EffectiveVolume(voice.requestedVolume, voice.entry);
            }
        }
        public static void Stop(int token)
        {
            Voice voice = Find(token);
            if (voice == null) return;
            voice.source.Stop(); voice.paused = false; voice.token = 0; voice.owner = null; voice.requestedVolume = 0f;
        }
        public static void StopOwner(Object owner)
        {
            if (owner == null || _voices == null) return;
            foreach (Voice voice in _voices)
                if (voice.owner == owner) { voice.source.Stop(); voice.paused = false; voice.token = 0; voice.owner = null; voice.requestedVolume = 0f; }
        }
        public static void PauseOwner(Object owner, bool paused)
        {
            if (owner == null || _voices == null) return;
            foreach (Voice voice in _voices)
            {
                if (voice.owner != owner || voice.paused == paused) continue;
                if (paused && voice.source.isPlaying) { voice.source.Pause(); voice.paused = true; }
                else if (!paused && voice.paused) { voice.source.UnPause(); voice.paused = false; }
            }
        }

        private static float EffectiveVolume(float request, SoundCatalog.Entry entry) =>
            Mathf.Clamp01(request * entry.volume * _masterVolume);
    }
}
