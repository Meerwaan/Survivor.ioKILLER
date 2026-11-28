using System;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// The master bus: a soft limiter on what the AudioListener hears (game sounds + the commentator), the last thing
    /// before the speakers and LIVE Studio. The project has no AudioMixer; <see cref="SFX"/> puts this component on
    /// whichever AudioListener is active (it follows scene reloads).
    ///
    /// Stereo-linked peak follower, instant attack (nothing passes it), 150 ms release. Under -3 dBFS it does nothing;
    /// above, peaks bend smoothly (tanh knee) toward -0.5 dBFS and never reach it. So a horde, an explosion and the
    /// voice landing together are held down for a moment instead of clipping on the stream. It keeps no state that
    /// can grow: a bad sample (NaN) resets it.
    /// </summary>
    public class MasterBus : MonoBehaviour
    {
        /// <summary>Linear knee start (-3 dBFS) and ceiling (-0.5 dBFS).</summary>
        const float Knee = 0.708f, Ceiling = 0.944f;
        const float ReleaseSeconds = 0.15f;

        /// <summary>Peak gain reduction since the last read, in dB (≤ 0), for a debug readout.</summary>
        public static float LastReductionDb { get; private set; }

        float env;
        volatile float release = 0.99986f; // set from the output rate on the main thread
        int rate;
        float minGain = 1f;

        void Awake() => UpdateRate();

        void Update()
        {
            if (Time.frameCount % 120 == 0 && AudioSettings.outputSampleRate != rate) UpdateRate(); // a new audio device
            float g = minGain;
            minGain = 1f;
            LastReductionDb = g >= 1f ? 0f : 20f * Mathf.Log10(Mathf.Max(1e-4f, g));
        }

        void UpdateRate()
        {
            rate = AudioSettings.outputSampleRate;
            int r = rate > 0 ? rate : 48000;
            release = (float)Math.Exp(-1.0 / (ReleaseSeconds * r));
        }

        /// <summary>Audio thread. Allocation-free, a few operations per frame.</summary>
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (channels <= 0) return;
            float rel = release, e = env, worst = 1f;
            if (!(e >= 0f && e < 1000f)) e = 0f;
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float v = data[i + c];
                    if (float.IsNaN(v) || float.IsInfinity(v))
                    {
                        data[i + c] = v = 0f;
                    }
                    float a = v < 0f ? -v : v;
                    if (a > peak) peak = a;
                }
                e = peak > e ? peak : peak + (e - peak) * rel;
                if (e <= Knee) continue;
                // Soft knee: e maps to Knee + (Ceiling - Knee) * tanh((e - Knee) / (Ceiling - Knee)), always < Ceiling.
                float span = Ceiling - Knee;
                float shaped = Knee + span * (float)Math.Tanh((e - Knee) / span);
                float g = shaped / e;
                if (g < worst) worst = g;
                for (int c = 0; c < channels; c++)
                {
                    float v = data[i + c] * g;
                    data[i + c] = v > Ceiling ? Ceiling : v < -Ceiling ? -Ceiling : v;
                }
            }
            env = e;
            if (worst < minGain) minGain = worst;
        }
    }
}
