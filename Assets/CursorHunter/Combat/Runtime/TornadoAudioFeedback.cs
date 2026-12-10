using CursorHunter.Audio;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>One shared wind loop for all tornadoes owned by this controller.</summary>
    internal sealed class TornadoAudioFeedback
    {
        private const float WindFadeSpeed = 0.12f;
        private readonly Transform _owner;
        private int _wind;
        private float _windVolume;
        private bool _paused;

        public TornadoAudioFeedback(Transform owner) { _owner = owner; }
        public void PlayCast(float volume) => SoundEffects.Play(SoundCue.TornadoCast, Mathf.Clamp01(volume) * 0.32f, owner: _owner);
        public void Tick(int activeCount, float volume, float deltaTime)
        {
            if (_paused) return;
            float target = activeCount > 0
                ? Mathf.Clamp01(volume) * 0.24f * Mathf.Min(1.12f, 1f + (activeCount - 1) * 0.04f)
                : 0f;
            _windVolume = Mathf.MoveTowards(_windVolume, target, Mathf.Max(0f, deltaTime) * WindFadeSpeed);
            if (activeCount > 0 && _windVolume > 0f && !SoundEffects.IsPlaying(_wind))
                _wind = SoundEffects.Play(SoundCue.TornadoWind, _windVolume, owner: _owner, loop: true);
            SoundEffects.SetVolume(_wind, _windVolume);
            if (activeCount == 0 && _windVolume <= 0.001f) { SoundEffects.Stop(_wind); _wind = 0; }
        }
        public void SetPaused(bool paused) { _paused = paused; SoundEffects.PauseOwner(_owner, paused); }
        public void Stop() { SoundEffects.StopOwner(_owner); _wind = 0; _windVolume = 0f; _paused = false; }
    }
}
