using UnityEngine;

namespace CursorHunter.Audio
{
    /// <summary>One reusable music voice. Empty catalog slots are silent.</summary>
    public static class BackgroundMusic
    {
        private const string CatalogPath = "Audio/MusicCatalog";
        private static MusicCatalog _catalog;
        private static bool _catalogLoaded;
        private static AudioSource _source;
        private static AudioClip _desiredClip;
        private static float _masterVolume = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _catalog = null;
            _catalogLoaded = false;
            _source = null;
            _desiredClip = null;
            _masterVolume = 1f;
        }

        public static void SetMasterVolume(float volume) => _masterVolume = Mathf.Clamp01(volume);

        public static void SetCue(MusicCue cue)
        {
            if (!Application.isPlaying) return;
            if (!_catalogLoaded)
            {
                _catalog = Resources.Load<MusicCatalog>(CatalogPath);
                _catalogLoaded = true;
            }
            _desiredClip = _catalog != null ? _catalog.ClipFor(cue) : null;
            if (_source == null && _desiredClip != null)
            {
                var root = GameObject.Find("CursorHunter_BackgroundMusic");
                if (root == null)
                {
                    root = new GameObject("CursorHunter_BackgroundMusic");
                    Object.DontDestroyOnLoad(root);
                }
                _source = root.GetComponent<AudioSource>();
                if (_source == null) _source = root.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = true;
                _source.spatialBlend = 0f;
                _source.priority = 0;
                if (!_source.isPlaying) _source.volume = 0f;
            }
            if (_source != null && (_source.clip == null || !_source.isPlaying) && _desiredClip != null)
                StartDesired();
        }

        public static void Tick(float deltaTime)
        {
            if (_source == null || _catalog == null) return;
            float target = Mathf.Clamp01(_catalog.volume * _masterVolume);
            float step = Mathf.Max(0f, deltaTime) * Mathf.Max(0.01f, target, _source.volume) /
                Mathf.Max(0.01f, _catalog.fadeSeconds);
            if (_source.clip != _desiredClip)
            {
                _source.volume = Mathf.MoveTowards(_source.volume, 0f, step);
                if (_source.volume > 0f) return;
                _source.Stop();
                _source.clip = null;
                if (_desiredClip != null) StartDesired();
            }
            if (_source.isPlaying)
                _source.volume = Mathf.MoveTowards(_source.volume, target, step);
        }

        private static void StartDesired()
        {
            _source.Stop();
            _source.clip = _desiredClip;
            _source.volume = 0f;
            _source.Play();
        }

        public static void Stop()
        {
            _desiredClip = null;
            if (_source == null) return;
            _source.Stop();
            _source.clip = null;
            _source.volume = 0f;
        }
    }
}
