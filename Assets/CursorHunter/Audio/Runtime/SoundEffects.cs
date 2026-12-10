using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.Audio
{
    /// <summary>Bounded, shared 2D voices. Missing catalog clips are always silent.</summary>
    public static class SoundEffects
    {
        private const int VoiceCount = 24;
        private const string CatalogPath = "Audio/SoundCatalog";
        private sealed class Voice
        {
            public AudioSource source;
            public SoundCue cue;
            public Object owner;
            public int token;
            public bool paused;
            public float requestedVolume;
        }
        private sealed class CueState
        {
            public SoundCatalog.Entry entry;
            public float lastTime = float.NegativeInfinity;
        }
        private static Dictionary<SoundCue, CueState> _cues;
        private static Voice[] _voices;
        private static GameObject _root;
        private static int _nextToken;
        private static float _masterVolume = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _cues = null; _voices = null; _root = null; _nextToken = 0; _masterVolume = 1f;
        }

        public static void SetMasterVolume(float volume)
        {
            _masterVolume = Mathf.Clamp01(volume);
            if (_voices == null || _cues == null) return;
            foreach (Voice voice in _voices)
                if (voice.token != 0 && _cues.TryGetValue(voice.cue, out CueState state))
                    voice.source.volume = EffectiveVolume(voice.requestedVolume, state.entry);
        }

        private static void LoadCatalog()
        {
            if (_cues != null) return;
            _cues = new Dictionary<SoundCue, CueState>();
            SoundCatalog catalog = Resources.Load<SoundCatalog>(CatalogPath);
            if (catalog == null || catalog.entries == null) return;
            foreach (SoundCatalog.Entry entry in catalog.entries)
                if (entry != null && !_cues.ContainsKey(entry.cue))
                    _cues.Add(entry.cue, new CueState { entry = entry });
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
            return _cues.TryGetValue(cue, out CueState state) && state.entry.clip != null && state.entry.volume > 0f;
        }

        // Return a token for loops, or zero if no sound could be played.
        public static int Play(SoundCue cue, float volume = 1f, float pitch = 1f,
            Object owner = null, bool loop = false)
        {
            if (!Application.isPlaying || volume <= 0f) return 0;
            LoadCatalog();
            if (!_cues.TryGetValue(cue, out CueState state) || state.entry.clip == null ||
                state.entry.volume <= 0f) return 0;
            float now = Time.unscaledTime;
            if (now - state.lastTime < Mathf.Max(0f, state.entry.minimumInterval)) return 0;
            CreatePool();
            int active = 0;
            Voice free = null;
            Voice victim = null;
            foreach (Voice voice in _voices)
            {
                bool busy = voice.token != 0 && (voice.paused || voice.source.isPlaying);
                if (!busy) { if (free == null) free = voice; continue; }
                if (voice.cue == cue) active++;
                // A less important one-shot may be displaced, never an active loop.
                if (!voice.source.loop && voice.source.priority > state.entry.priority &&
                    (victim == null || voice.source.priority > victim.source.priority)) victim = voice;
            }
            if (active >= Mathf.Max(1, state.entry.maxVoices)) return 0;
            Voice selected = free ?? victim;
            if (selected == null) return 0;
            AudioSource source = selected.source;
            source.Stop();
            source.clip = state.entry.clip;
            source.loop = loop;
            source.volume = EffectiveVolume(volume, state.entry);
            source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
            source.priority = Mathf.Clamp(state.entry.priority, 0, 256);
            selected.cue = cue; selected.owner = owner; selected.paused = false;
            selected.requestedVolume = volume;
            if (++_nextToken <= 0) _nextToken = 1;
            selected.token = _nextToken;
            source.Play();
            state.lastTime = now;
            return selected.token;
        }

        private static Voice Find(int token)
        {
            if (token == 0 || _voices == null) return null;
            foreach (Voice voice in _voices)
                if (voice.token == token && (voice.paused || voice.source.isPlaying)) return voice;
            return null;
        }
        public static bool IsPlaying(int token) => Find(token) != null;
        public static void SetVolume(int token, float volume)
        {
            Voice voice = Find(token);
            if (voice != null && _cues.TryGetValue(voice.cue, out CueState state))
            {
                voice.requestedVolume = Mathf.Clamp01(volume);
                voice.source.volume = EffectiveVolume(voice.requestedVolume, state.entry);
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
