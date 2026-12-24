using System;

namespace ItemSense.Core
{
    // Original procedural sonar pulse: a low thump and its echoes, with a soft low
    // wash rolling outward behind them. Stereo interleaved samples, no Unity calls.
    internal static class PulseSynth
    {
        public const int SampleRate = 44100;
        public const int Channels = 2;

        private const float Duration = 2.6f;
        private const double TwoPi = 2.0 * Math.PI;

        // Thump echoes, and the level of each.
        private static readonly float[] EchoTimes = { 0.27f, 0.54f, 0.86f };
        private static readonly float[] EchoGains = { 0.34f, 0.19f, 0.09f };

        // Swells rise on and between the thumps, spreading out as the wave gets further away.
        private static readonly float[] SwellTimes =
        {
            0f, 0.135f, 0.27f, 0.405f, 0.54f, 0.695f, 0.86f, 1.04f, 1.235f, 1.445f, 1.67f, 1.91f, 2.17f, 2.45f, 2.75f
        };

        public static float[] BuildPulse()
        {
            int frames = (int)(SampleRate * Duration);
            float[] thump = BuildThump(frames);
            float[] left = new float[frames];
            float[] right = new float[frames];
            Array.Copy(thump, left, frames);
            Array.Copy(thump, right, frames);

            AddWake(left, 0x2545F491u);
            AddWake(right, 0x6B8B4567u);
            AddGlint(left, 0.997);
            AddGlint(right, 1.003);
            AddAir(left, 0x1F3D5B79u);
            AddAir(right, 0x7C9E2A41u);

            float peak = 0f;
            for (int i = 0; i < frames; i++)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
            }

            float scale = 0.85f / peak;
            float[] output = new float[frames * Channels];
            for (int i = 0; i < frames; i++)
            {
                // Short fade so the clip never ends on a click.
                float fade = Math.Min(1f, (frames - 1 - i) / (0.15f * SampleRate));
                output[i * 2] = left[i] * scale * fade;
                output[i * 2 + 1] = right[i] * scale * fade;
            }

            return output;
        }

        private static float[] BuildThump(int frames)
        {
            float[] dry = new float[frames];
            float[] click = new float[frames];
            double subPhase = 0.0;
            double clickPhase = 0.0;
            uint rng = 0x5A17C3E9u;

            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;

                // Crisp transient at the moment of launch, kept out of the echoes so they stay soft.
                if (t < 0.045f)
                {
                    float clickEnv = Exp(-t * 115f);
                    clickPhase += TwoPi * (2600f - 1550f * (t / 0.045f)) / SampleRate;
                    click[i] = ((float)Math.Sin(clickPhase) * 0.12f + NextNoise(ref rng) * 0.25f) * clickEnv * 0.55f;
                }

                // Low-end thump, dropping quickly in pitch.
                if (t < 0.42f)
                {
                    float env = Math.Min(1f, t / 0.008f) * Exp(-t * 10.5f);
                    subPhase += TwoPi * (44f + 98f * Exp(-t * 19f)) / SampleRate;
                    dry[i] += (float)Math.Sin(subPhase) * env * 0.72f;
                }
            }

            float[] result = new float[frames];
            float echo = 0f;
            for (int i = 0; i < frames; i++)
            {
                float tap = 0f;
                for (int e = 0; e < EchoTimes.Length; e++)
                {
                    int delay = (int)(EchoTimes[e] * SampleRate);
                    if (i >= delay)
                    {
                        tap += dry[i - delay] * EchoGains[e];
                    }
                }

                echo += 0.18f * (tap - echo);
                result[i] = dry[i] + click[i] + echo;
            }

            return result;
        }

        // Soft low wash behind the thump. It swells and recedes without ever stopping, so it reads as
        // one wave rolling away and not as separate knocks.
        private static void AddWake(float[] channel, uint seed)
        {
            float lp1 = 0f;
            float lp2 = 0f;
            float lp3 = 0f;
            float low = 0f;
            int next = 1;

            for (int i = 0; i < channel.Length; i++)
            {
                float t = i / (float)SampleRate;
                while (next < SwellTimes.Length - 1 && t >= SwellTimes[next])
                {
                    next++;
                }

                float across = (t - SwellTimes[next - 1]) / (SwellTimes[next] - SwellTimes[next - 1]);
                float swell = 0.5f + 0.5f * (float)Math.Cos(TwoPi * across);

                float cutoff = 150f + 260f * Exp(-t * 1.6f);
                float k = 1f - Exp((float)(-TwoPi * cutoff / SampleRate));
                lp1 += k * (NextNoise(ref seed) - lp1);
                lp2 += k * (lp1 - lp2);
                lp3 += k * (lp2 - lp3);
                low += 0.0085f * (lp3 - low);

                float body = (float)(Math.Sin(TwoPi * 98.0 * t) * 0.6 + Math.Sin(TwoPi * 147.0 * t) * 0.4);
                float env = Math.Min(1f, t / 0.09f) * Exp(-t * 1.7f);
                channel[i] += ((lp3 - low) * 2.2f + body * 0.10f) * (0.35f + 0.65f * swell) * env;
            }
        }

        // Barely-there high glint gliding upward, far below everything else.
        private static void AddGlint(float[] channel, double detune)
        {
            double phase = 0.0;
            for (int i = 0; i < channel.Length; i++)
            {
                float t = i / (float)SampleRate;
                phase += TwoPi * detune * (2750.0 + 650.0 * (1.0 - Exp(-t * 1.3f))) / SampleRate;
                channel[i] += (float)Math.Sin(phase) * 0.006f * Math.Min(1f, t / 0.08f) * Exp(-t * 1.7f);
            }
        }

        // Quiet breath of air that opens with the wave and drifts away.
        private static void AddAir(float[] channel, uint seed)
        {
            float low = 0f;
            for (int i = 0; i < channel.Length; i++)
            {
                float t = i / (float)SampleRate;
                float noise = NextNoise(ref seed);
                low += 0.62f * (noise - low);
                channel[i] += (noise - low) * Math.Min(1f, t / 0.012f) * (0.035f * Exp(-t * 9f) + 0.014f * Exp(-t * 1.6f));
            }
        }

        private static float NextNoise(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            return ((state >> 8) / 8388608f) - 1f;
        }

        private static float Exp(float x)
        {
            return (float)Math.Exp(x);
        }
    }
}
