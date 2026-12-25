using System.Threading.Tasks;
using UnityEngine;

namespace ItemSense.Core
{
    // Plays the synthesized pulse (no bundled game audio assets).
    internal sealed class SenseAudio
    {
        // Generated in the background from startup so the first pulse does not hitch.
        private readonly Task<float[]> _pulseSamples = Task.Run(PulseSynth.BuildPulse);

        private GameObject _audioGo;
        private AudioSource _source;
        private AudioClip _pulseClip;

        public void PlayPulse()
        {
            if (!SenseConfig.PlayPulseSound.Value)
            {
                return;
            }

            float vol = Mathf.Clamp01(SenseConfig.PulseSoundVolume.Value);
            if (vol <= 0.001f)
            {
                return;
            }

            EnsureReady();
            if (_source && _pulseClip)
            {
                _source.PlayOneShot(_pulseClip, vol);
            }
        }

        public void Stop()
        {
            if (_source && _source.isPlaying)
            {
                _source.Stop();
            }
        }

        public void Dispose()
        {
            Stop();
            if (_pulseClip)
            {
                UnityEngine.Object.Destroy(_pulseClip);
                _pulseClip = null;
            }

            if (_audioGo)
            {
                UnityEngine.Object.Destroy(_audioGo);
                _audioGo = null;
                _source = null;
            }
        }

        private void EnsureReady()
        {
            if (!_audioGo)
            {
                _audioGo = new GameObject("ItemSense_Audio")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                UnityEngine.Object.DontDestroyOnLoad(_audioGo);
                _source = _audioGo.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = false;
                _source.spatialBlend = 0f;
                _source.bypassReverbZones = true;
            }

            if (!_pulseClip)
            {
                _pulseClip = BuildPulseClip();
            }
        }

        private AudioClip BuildPulseClip()
        {
            float[] samples = _pulseSamples.Result;
            AudioClip clip = AudioClip.Create("ItemSense_Pulse", samples.Length / PulseSynth.Channels,
                PulseSynth.Channels, PulseSynth.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
