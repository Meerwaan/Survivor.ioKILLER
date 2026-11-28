using System;

namespace Survivor
{
    /// <summary>
    /// The commentator's channel strip, applied once to each phrase when it is built (Live/LiveVoice.cs), like a
    /// broadcast voice chain. Windows' voices come out at 16 kHz with a DC offset (about -35 dBFS), 0.7 s of trailing
    /// silence, a boxy low end (80 % of the energy under 1 kHz) and a level that changes with the words.
    ///
    /// Chain: DC removal, silence trim, high-pass 95 Hz (rumble, and the voice stays clear of the game's booms),
    /// -2.5 dB at 280 Hz (box), +3.5 dB at 3 kHz and a small shelf above 4.5 kHz (presence: words read on phone
    /// speakers), split-band de-esser (the boost must not make the "s" whistle), 3:1 soft-knee compressor (even
    /// syllables), band-limited resampling to the output rate (Unity's linear resampler would mirror the voice's top
    /// into a harsh fizz around 13 kHz), loudness normalized to <see cref="TargetLoudness"/>, peaks held under
    /// <see cref="Ceiling"/> by a look-ahead limiter. Every phrase lands at the same loudness, whatever it says.
    ///
    /// Pure C# (no UnityEngine): runs on the voice's reader thread, never on the frame. About 5 ms for a 3 s phrase.
    /// </summary>
    public static class VoiceDsp
    {
        /// <summary>Phrase loudness, K-weighted gated RMS in dBFS (≈ LUFS on short clips). The SFX live mix is set against it.</summary>
        public const float TargetLoudness = -16f;
        /// <summary>
        /// Sample peak ceiling of a phrase (-4.4 dBFS, so at most 11.6 dB over its loudness): only the plosives' spikes
        /// are touched (they measured 13-14 dB over), and the voice alone never reaches the master limiter's knee.
        /// </summary>
        public const float Ceiling = 0.6f;

        /// <summary>RBJ cookbook biquad, direct form I in double (stable at 16 kHz with low cutoffs).</summary>
        public struct Biquad
        {
            double b0, b1, b2, a1, a2, x1, x2, y1, y2;

            public float Process(float x)
            {
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1;
                x1 = x;
                y2 = y1;
                y1 = y;
                return (float)y;
            }

            public void Run(float[] b)
            {
                for (int i = 0; i < b.Length; i++) b[i] = Process(b[i]);
            }

            static Biquad Make(double b0, double b1, double b2, double a0, double a1, double a2) => new Biquad
            {
                b0 = b0 / a0, b1 = b1 / a0, b2 = b2 / a0, a1 = a1 / a0, a2 = a2 / a0,
            };

            static void Prep(double hz, double rate, double q, out double cos, out double alpha)
            {
                double w = 2.0 * Math.PI * Math.Min(hz, rate * 0.49) / rate;
                cos = Math.Cos(w);
                alpha = Math.Sin(w) / (2.0 * q);
            }

            public static Biquad HighPass(double hz, double rate, double q = 0.7071)
            {
                Prep(hz, rate, q, out double c, out double a);
                return Make((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + a, -2 * c, 1 - a);
            }

            public static Biquad LowPass(double hz, double rate, double q = 0.7071)
            {
                Prep(hz, rate, q, out double c, out double a);
                return Make((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + a, -2 * c, 1 - a);
            }

            public static Biquad Peak(double hz, double rate, double q, double db)
            {
                Prep(hz, rate, q, out double c, out double a);
                double g = Math.Pow(10, db / 40);
                return Make(1 + a * g, -2 * c, 1 - a * g, 1 + a / g, -2 * c, 1 - a / g);
            }

            public static Biquad HighShelf(double hz, double rate, double db)
            {
                Prep(hz, rate, 0.7071, out double c, out double a);
                double g = Math.Pow(10, db / 40), s = 2 * Math.Sqrt(g) * a;
                return Make(g * ((g + 1) + (g - 1) * c + s), -2 * g * ((g - 1) + (g + 1) * c), g * ((g + 1) + (g - 1) * c - s),
                    (g + 1) - (g - 1) * c + s, 2 * ((g - 1) - (g + 1) * c), (g + 1) - (g - 1) * c - s);
            }
        }

        /// <summary>
        /// The whole chain. <paramref name="x"/> (mono, -1..1, 4 to 192 kHz) is consumed; the result is mono at
        /// <paramref name="outRate"/> (8 to 192 kHz), empty when there was nothing to say or the rates are not valid.
        /// </summary>
        public static float[] Process(float[] x, int inRate, int outRate)
        {
            if (x == null || x.Length < 16 || inRate < 4000 || inRate > 192000 || outRate < 8000 || outRate > 192000) return new float[0];

            // The high-pass goes first: it is also the DC removal. The engine's offset is there only while it speaks
            // (its silences are exact zeros), so subtracting a mean would put the offset into the silences instead.
            var hp = Biquad.HighPass(95, inRate);
            hp.Run(x);
            x = Trim(x, inRate);
            if (x.Length < 16) return new float[0]; // silence

            // Tone.
            var box = Biquad.Peak(280, inRate, 1.0, -2.5);
            var presence = Biquad.Peak(3000, inRate, 0.8, 3.5);
            var air = Biquad.HighShelf(4500, inRate, 1.5);
            for (int i = 0; i < x.Length; i++) x[i] = air.Process(presence.Process(box.Process(x[i])));

            Gain(x, DbToGain(-20f - Loudness(x, inRate)));
            DeEss(x, inRate);
            Compress(x, inRate);

            x = Resample(x, inRate, outRate);

            Gain(x, DbToGain(TargetLoudness - Loudness(x, outRate)));
            Limit(x, outRate, Ceiling);
            Fade(x, outRate);
            return x;
        }

        // ---------- Stages ----------

        /// <summary>Cuts the engine's leading and trailing silence (keeps a breath before, the natural decay after).</summary>
        static float[] Trim(float[] x, int rate)
        {
            float peak = 0f;
            for (int i = 0; i < x.Length; i++) peak = Math.Max(peak, Math.Abs(x[i]));
            if (peak < 1e-4f) return new float[0];
            float gate = peak * 0.0056f; // -45 dB under the phrase's peak
            int first = 0, last = x.Length - 1;
            while (first < x.Length && Math.Abs(x[first]) < gate) first++;
            while (last > first && Math.Abs(x[last]) < gate) last--;
            first = Math.Max(0, first - rate * 15 / 1000);
            last = Math.Min(x.Length - 1, last + rate * 110 / 1000);
            if (first == 0 && last == x.Length - 1) return x;
            var r = new float[last - first + 1];
            Array.Copy(x, first, r, 0, r.Length);
            return r;
        }

        /// <summary>Split-band de-esser: above 4.5 kHz is turned down (up to -8 dB) only while it dominates the voice.</summary>
        static void DeEss(float[] x, int rate)
        {
            var split = Biquad.LowPass(4500, rate);
            double fast = Coef(0.002, rate), slow = Coef(0.06, rate), gs = Coef(0.003, rate);
            double hiEnv = 0, fullEnv = 0, g = 1;
            for (int i = 0; i < x.Length; i++)
            {
                float lo = split.Process(x[i]), hi = x[i] - lo;
                double h2 = hi * hi, f2 = x[i] * x[i];
                hiEnv += (h2 - hiEnv) * (h2 > hiEnv ? fast : slow);
                fullEnv += (f2 - fullEnv) * (f2 > fullEnv ? fast : slow);
                // Sibilance: the top band holds over ~30 % of the energy and is not tiny in itself (-40 dBFS).
                double target = 1;
                if (hiEnv > 1e-4 && hiEnv > 0.3 * fullEnv) target = Math.Max(0.4, Math.Sqrt(0.3 * fullEnv / hiEnv));
                g += (target - g) * gs;
                x[i] = lo + (float)(hi * g);
            }
        }

        /// <summary>Feed-forward RMS compressor: -24 dBFS, 3:1, 6 dB knee, 5 ms / 120 ms (input pre-levelled to -20).</summary>
        static void Compress(float[] x, int rate)
        {
            const double threshold = -24, ratio = 3, knee = 6;
            double det = Coef(0.008, rate), att = Coef(0.005, rate), rel = Coef(0.12, rate);
            double env = 0, grDb = 0, gain = 1;
            for (int i = 0; i < x.Length; i++)
            {
                double s = x[i] * (double)x[i];
                env += (s - env) * det;
                double target = 0;
                // Under the knee's start (-27 dBFS = 0.002 in power) nothing to do: skips the logs on most samples.
                if (env > 0.0019)
                {
                    double over = 10 * Math.Log10(env) - threshold;
                    if (over <= -knee / 2) target = 0;
                    else if (over < knee / 2) target = (1 / ratio - 1) * (over + knee / 2) * (over + knee / 2) / (2 * knee);
                    else target = (1 / ratio - 1) * over;
                }
                double before = grDb;
                grDb += (target - grDb) * (target < grDb ? att : rel);
                if (target == 0 && grDb > -0.01) grDb = 0;
                if (grDb != before) gain = grDb == 0 ? 1 : Math.Pow(10, grDb / 20);
                x[i] *= (float)gain;
            }
        }

        /// <summary>
        /// Windowed-sinc (Blackman, 12 zero crossings a side, 256 phases) resampler, cutoff at 90 % of the lower Nyquist.
        /// Unity would otherwise resample the 16 kHz voice linearly, which leaves mirror images of it in the treble.
        /// </summary>
        public static float[] Resample(float[] x, int inRate, int outRate)
        {
            if (inRate == outRate || x.Length == 0) return x;
            const int phases = 256;
            double scale = Math.Min(1.0, outRate / (double)inRate), cut = 0.9 * scale;
            int half = (int)Math.Ceiling(12 / scale), taps = 2 * half;
            var table = new float[(phases + 1) * taps];
            for (int p = 0; p <= phases; p++)
            {
                double frac = p / (double)phases, sum = 0;
                for (int k = 0; k < taps; k++)
                {
                    double t = k - (half - 1) - frac, h;
                    double u = t / half; // -1..1 over the kernel
                    double w = Math.Abs(u) >= 1 ? 0 : 0.42 + 0.5 * Math.Cos(Math.PI * u) + 0.08 * Math.Cos(2 * Math.PI * u);
                    h = Math.Abs(t) < 1e-9 ? cut : Math.Sin(Math.PI * cut * t) / (Math.PI * t);
                    table[p * taps + k] = (float)(h * w);
                    sum += h * w;
                }
                if (Math.Abs(sum) > 1e-9)
                    for (int k = 0; k < taps; k++) table[p * taps + k] = (float)(table[p * taps + k] / sum);
            }

            long outLen = (long)x.Length * outRate / inRate;
            var y = new float[Math.Max(1, outLen)];
            double step = inRate / (double)outRate;
            for (int j = 0; j < y.Length; j++)
            {
                double pos = j * step;
                int i0 = (int)pos;
                int p = (int)Math.Round((pos - i0) * phases);
                int start = i0 - (half - 1), row = p * taps;
                double acc = 0;
                if (start >= 0 && start + taps <= x.Length)
                    for (int k = 0; k < taps; k++) acc += x[start + k] * table[row + k];
                else
                    for (int k = 0; k < taps; k++)
                    {
                        int idx = start + k;
                        if (idx >= 0 && idx < x.Length) acc += x[idx] * table[row + k];
                    }
                y[j] = (float)acc;
            }
            return y;
        }

        /// <summary>Offline look-ahead peak limiter: gain falls 2 ms ahead of a peak, recovers in 60 ms, never above the ceiling.</summary>
        static void Limit(float[] x, int rate, float ceiling)
        {
            var g = new float[x.Length];
            bool any = false;
            for (int i = 0; i < x.Length; i++)
            {
                float a = Math.Abs(x[i]);
                g[i] = a > ceiling ? ceiling / a : 1f;
                if (g[i] < 1f) any = true;
            }
            if (!any) return;
            float rel = (float)Math.Exp(-1.0 / (0.06 * rate)), att = (float)Math.Exp(-1.0 / (0.002 * rate));
            for (int i = 1; i < g.Length; i++) g[i] = Math.Min(g[i], 1f - (1f - g[i - 1]) * rel);
            for (int i = g.Length - 2; i >= 0; i--) g[i] = Math.Min(g[i], 1f - (1f - g[i + 1]) * att);
            for (int i = 0; i < x.Length; i++) x[i] = Math.Max(-ceiling, Math.Min(ceiling, x[i] * g[i]));
        }

        static void Fade(float[] x, int rate)
        {
            int fin = Math.Min(x.Length, rate * 4 / 1000), fout = Math.Min(x.Length, rate * 30 / 1000);
            for (int i = 0; i < fin; i++) x[i] *= i / (float)fin;
            for (int i = 0; i < fout; i++) x[x.Length - 1 - i] *= i / (float)fout;
        }

        // ---------- Measures ----------

        /// <summary>
        /// Loudness of a short clip in dBFS: K-weighted (BS.1770 shape: high-pass 38 Hz, +4 dB shelf from 1.5 kHz),
        /// 50 ms blocks, gated at -60 dBFS and 10 dB under the mean. -100 for silence.
        /// </summary>
        public static float Loudness(float[] x, int rate)
        {
            if (x == null || x.Length == 0) return -100f;
            var hp = Biquad.HighPass(38, rate, 0.5);
            var shelf = Biquad.HighShelf(1500, rate, 4);
            int block = Math.Max(1, rate / 20);
            int count = (x.Length + block - 1) / block;
            var power = new double[count];
            for (int i = 0; i < x.Length; i++)
            {
                double k = shelf.Process(hp.Process(x[i]));
                power[i / block] += k * k;
            }
            double absGate = Math.Pow(10, -60 / 10.0), sum = 0;
            int n = 0;
            for (int b = 0; b < count; b++)
            {
                int len = Math.Min(block, x.Length - b * block);
                power[b] /= Math.Max(1, len);
                if (power[b] > absGate)
                {
                    sum += power[b];
                    n++;
                }
            }
            if (n == 0) return -100f;
            double relGate = sum / n * 0.1;
            sum = 0;
            n = 0;
            for (int b = 0; b < count; b++)
                if (power[b] > absGate && power[b] > relGate)
                {
                    sum += power[b];
                    n++;
                }
            return n == 0 ? -100f : (float)(10 * Math.Log10(sum / n));
        }

        static double Coef(double seconds, int rate) => 1 - Math.Exp(-1.0 / (seconds * rate));

        static float DbToGain(float db) => (float)Math.Pow(10, Math.Max(-40f, Math.Min(40f, db)) / 20);

        static void Gain(float[] x, float g)
        {
            for (int i = 0; i < x.Length; i++) x[i] *= g;
        }
    }
}
