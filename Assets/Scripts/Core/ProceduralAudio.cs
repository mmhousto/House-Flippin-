using System;

namespace HouseFlippin.Core
{
    /// <summary>
    /// Placeholder sound effects synthesized in code, so the prototype has
    /// audio before real sounds are added. Each method returns mono samples in
    /// -1..1 at the given sample rate. Output is deterministic.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int DefaultSampleRate = 44100;
        private const double TwoPi = Math.PI * 2.0;

        /// <summary>Rising and falling rush of air for the house leaving the ground.</summary>
        public static float[] Whoosh(int sampleRate = DefaultSampleRate)
        {
            var samples = new float[Length(0.5f, sampleRate)];
            var random = new Random(11);
            double low = 0.0;
            for (int i = 0; i < samples.Length; i++)
            {
                double t = (double)i / samples.Length;
                double cutoff = 0.02 + 0.25 * Math.Sin(Math.PI * t);
                low += cutoff * ((random.NextDouble() * 2.0 - 1.0) - low);
                samples[i] = (float)(low * Math.Sin(Math.PI * t));
            }
            return Normalize(samples, 0.8f);
        }

        /// <summary>Thump plus a burst of noise for a house landing.</summary>
        public static float[] Crash(int sampleRate = DefaultSampleRate)
        {
            var samples = new float[Length(0.8f, sampleRate)];
            var random = new Random(23);
            double low = 0.0;
            for (int i = 0; i < samples.Length; i++)
            {
                double seconds = (double)i / sampleRate;
                double noiseEnv = Math.Exp(-seconds * 7.0);
                low += 0.35 * ((random.NextDouble() * 2.0 - 1.0) - low);
                double thump = Math.Sin(TwoPi * (55.0 + 40.0 * Math.Exp(-seconds * 20.0)) * seconds) * Math.Exp(-seconds * 9.0);
                samples[i] = (float)(low * noiseEnv * 0.8 + thump);
            }
            return Normalize(samples, 0.9f);
        }

        /// <summary>Springy upward sweep for the player growing.</summary>
        public static float[] Pop(int sampleRate = DefaultSampleRate)
        {
            var samples = new float[Length(0.35f, sampleRate)];
            double phase = 0.0;
            for (int i = 0; i < samples.Length; i++)
            {
                double t = (double)i / samples.Length;
                double frequency = 260.0 + 700.0 * t * t;
                phase += TwoPi * frequency / sampleRate;
                double envelope = Math.Sin(Math.PI * Math.Min(1.0, t * 1.2));
                samples[i] = (float)((Math.Sin(phase) + 0.25 * Math.Sin(phase * 2.0)) * envelope);
            }
            return Normalize(samples, 0.7f);
        }

        /// <summary>Short click for the last seconds of the timer.</summary>
        public static float[] Tick(int sampleRate = DefaultSampleRate)
        {
            var samples = new float[Length(0.06f, sampleRate)];
            for (int i = 0; i < samples.Length; i++)
            {
                double seconds = (double)i / sampleRate;
                samples[i] = (float)(Math.Sin(TwoPi * 1600.0 * seconds) * Math.Exp(-seconds * 80.0));
            }
            return Normalize(samples, 0.6f);
        }

        /// <summary>Cheerful rising arpeggio for completing a level.</summary>
        public static float[] Success(int sampleRate = DefaultSampleRate)
        {
            return Notes(new[] { 523.25, 659.25, 783.99, 1046.5 }, 0.11f, 0.35f, sampleRate);
        }

        /// <summary>Two falling notes for running out of time.</summary>
        public static float[] Fail(int sampleRate = DefaultSampleRate)
        {
            return Notes(new[] { 392.0, 261.63 }, 0.22f, 0.3f, sampleRate);
        }

        /// <summary>Dull "bonk" for trying to flip something too heavy.</summary>
        public static float[] Bonk(int sampleRate = DefaultSampleRate)
        {
            var samples = new float[Length(0.22f, sampleRate)];
            double phase = 0.0;
            for (int i = 0; i < samples.Length; i++)
            {
                double seconds = (double)i / sampleRate;
                double frequency = 190.0 - 90.0 * (double)i / samples.Length;
                phase += TwoPi * frequency / sampleRate;
                samples[i] = (float)(Math.Sin(phase) * Math.Exp(-seconds * 18.0));
            }
            return Normalize(samples, 0.7f);
        }

        private static float[] Notes(double[] frequencies, float noteSeconds, float tailSeconds, int sampleRate)
        {
            int noteLength = Length(noteSeconds, sampleRate);
            var samples = new float[noteLength * frequencies.Length + Length(tailSeconds, sampleRate)];
            for (int n = 0; n < frequencies.Length; n++)
            {
                int start = n * noteLength;
                bool last = n == frequencies.Length - 1;
                int length = last ? samples.Length - start : noteLength;
                for (int i = 0; i < length; i++)
                {
                    double seconds = (double)i / sampleRate;
                    double envelope = Math.Min(1.0, seconds * 200.0) * Math.Exp(-seconds * (last ? 5.0 : 10.0));
                    double phase = TwoPi * frequencies[n] * seconds;
                    samples[start + i] += (float)((Math.Sin(phase) + 0.3 * Math.Sin(phase * 3.0)) * envelope);
                }
            }
            return Normalize(samples, 0.7f);
        }

        private static int Length(float seconds, int sampleRate)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            return Math.Max(1, (int)(seconds * sampleRate));
        }

        private static float[] Normalize(float[] samples, float peak)
        {
            float max = 0f;
            for (int i = 0; i < samples.Length; i++) max = Math.Max(max, Math.Abs(samples[i]));
            if (max <= 0f) return samples;
            float scale = peak / max;
            for (int i = 0; i < samples.Length; i++) samples[i] *= scale;
            return samples;
        }
    }
}
