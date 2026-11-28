#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    /// <summary>Copies what the AudioListener hears (the final mix) for the promo recorder. Audio thread.</summary>
    public class PromoAudioTap : MonoBehaviour
    {
        readonly object gate = new();
        readonly List<float> buffer = new(48000 * 2);
        bool on;
        int outChannels = 2;

        public void Begin(int channels)
        {
            lock (gate)
            {
                buffer.Clear();
                outChannels = channels;
                on = true;
            }
        }

        public void End()
        {
            lock (gate)
            {
                on = false;
                buffer.Clear();
            }
        }

        public void Drain(List<float> into)
        {
            lock (gate)
            {
                into.AddRange(buffer);
                buffer.Clear();
            }
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            lock (gate)
            {
                if (!on) return;
                if (channels == outChannels) { buffer.AddRange(data); return; }
                // Other speaker layouts: keep the first two channels (mono is doubled).
                for (int i = 0; i < data.Length; i += channels)
                {
                    float l = data[i], r = channels > 1 ? data[i + 1] : l;
                    buffer.Add(l);
                    if (outChannels > 1) buffer.Add(r);
                }
            }
        }
    }
}
#endif
