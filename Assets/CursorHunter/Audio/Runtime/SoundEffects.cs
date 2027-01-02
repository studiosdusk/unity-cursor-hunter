using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.Audio
{
    /// <summary>Bounded, shared 2D voices. Missing catalog clips are always silent.</summary>
    public static partial class SoundEffects
    {
        public const int VoiceCount = 24;
        private const string CatalogPath = "Audio/SoundCatalog";
        // Timing belongs to a cue or its shared group, never to a recyclable AudioSource.
        private sealed class PlayWindow
        {
            public double lastStart = double.NegativeInfinity;
            public Object lastOwner;
        }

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
        private static readonly Dictionary<object, PlayWindow> Windows = new Dictionary<object, PlayWindow>();
        private static Dictionary<SoundCue, SoundCatalog.Entry> _cues;
        private static Voice[] _voices;
        private static GameObject _root;
        private static int _nextToken;
        private static float _masterVolume = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Windows.Clear();
#if UNITY_EDITOR
            Counters.Clear();
            PeakVoices = 0;
#endif
            _cues = null; _voices = null; _root = null; _nextToken = 0; _masterVolume = 1f;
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
            var catalog = Resources.Load<SoundCatalog>(CatalogPath);
            if (catalog == null || catalog.entries == null) return;
            foreach (SoundCatalog.Entry entry in catalog.entries)
            {
                if (entry == null || !_cues.TryAdd(entry.cue, entry)) continue;
                GetWindow(entry.WindowKey);
#if UNITY_EDITOR
                Counters.Add(entry.cue, new CueCounters());
#endif
            }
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

        private static PlayWindow GetWindow(object key)
        {
            if (!Windows.TryGetValue(key, out var window))
                Windows.Add(key, window = new PlayWindow());
            return window;
        }

        public static int Play(SoundCue cue, float volume = 1f, float pitch = 1f,
            Object owner = null, bool loop = false)
        {
            if (!Application.isPlaying || volume <= 0f) return 0;
            LoadCatalog();
            if (!_cues.TryGetValue(cue, out var entry) || entry.clip == null || entry.volume <= 0f) return 0;

            object key = entry.WindowKey;
            var window = GetWindow(key);
            // A frame has one timestamp, even when a large number of hits take time to resolve.
            double now = Time.unscaledTimeAsDouble;
#if UNITY_EDITOR
            var counters = Counters[cue];
            counters.requests++;
#endif
            if (now - window.lastStart < entry.Interval)
            {
#if UNITY_EDITOR
                counters.intervalDrops++;
#endif
                return 0;
            }

            CreatePool();
            int limit = entry.Limit;
            int matching = 0;
            Voice free = null;
            Voice victim = null;
#if UNITY_EDITOR
            int busy = 0;
#endif
            // Keep scanning after a free slot: matching voices may occupy later slots.
            foreach (Voice voice in _voices)
            {
                if (!voice.IsBusy)
                {
                    free ??= voice;
                    continue;
                }
#if UNITY_EDITOR
                busy++;
#endif
                if (ReferenceEquals(voice.entry.WindowKey, key) && ++matching >= limit)
                {
#if UNITY_EDITOR
                    counters.limitDrops++;
#endif
                    return 0;
                }
                // A less important one-shot may be displaced, never an active loop.
                if (free == null && !voice.source.loop && voice.source.priority > entry.priority &&
                    (victim == null || voice.source.priority > victim.source.priority)) victim = voice;
            }
            Voice selected = free ?? victim;
            if (selected == null)
            {
#if UNITY_EDITOR
                counters.poolDrops++;
#endif
                return 0;
            }
#if UNITY_EDITOR
            if (free == null) Counters[selected.entry.cue].displaced++;
            PeakVoices = Mathf.Max(PeakVoices, free == null ? busy : busy + 1);
            counters.played++;
#endif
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
            window.lastStart = now;
            window.lastOwner = owner;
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
            // Ending a run must not throttle the first hit of an immediate replay.
            foreach (var window in Windows.Values)
            {
                if (window.lastOwner != owner) continue;
                window.lastOwner = null;
                window.lastStart = double.NegativeInfinity;
            }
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
