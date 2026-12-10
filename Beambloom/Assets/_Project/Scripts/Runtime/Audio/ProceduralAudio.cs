using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Generates soft glass/bell sounds until real audio files are provided.
    /// Once files are assigned to the Theme's audio fields, these are not used.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        static readonly float[] Partials = { 1f, 2.0f, 3.0f, 4.16f, 5.43f };
        static readonly float[] Amps = { 1f, 0.42f, 0.22f, 0.11f, 0.05f };
        static readonly float[] Decays = { 1f, 1.6f, 2.3f, 3.2f, 4.2f };

        public static float Note(int semitonesFromA4) => 440f * Mathf.Pow(2f, semitonesFromA4 / 12f);

        public static AudioClip Bell(string name, float frequency, float duration, float brightness = 1f, float volume = 0.6f)
        {
            var data = new float[Mathf.CeilToInt(Rate * duration)];
            AddBell(data, 0, frequency, duration, brightness, 1f);
            return ToClip(name, data, volume);
        }

        public static AudioClip Chord(string name, float[] frequencies, float stagger, float duration, float volume = 0.6f)
        {
            int total = Mathf.CeilToInt(Rate * (duration + stagger * frequencies.Length));
            var data = new float[total];
            for (int i = 0; i < frequencies.Length; i++)
                AddBell(data, Mathf.RoundToInt(i * stagger * Rate), frequencies[i], duration, 0.8f, 1f - i * 0.08f);
            return ToClip(name, data, volume);
        }

        /// <summary>
        /// Crisp, dry button click: a short "press" click with a little low thump for weight, then a
        /// quieter "release" click right after, like a real switch. No pitch, so it never sounds like a note.
        /// </summary>
        public static AudioClip Click(string name, float volume = 0.6f)
        {
            const float duration = 0.12f;
            var data = new float[Mathf.CeilToInt(Rate * duration)];
            var rng = new System.Random(11);
            AddClick(data, 0f, 1f, 1f, true, rng);
            AddClick(data, 0.052f, 0.38f, 1.15f, false, rng);
            return ToClip(name, data, volume);
        }

        static void AddClick(float[] data, float start, float gain, float tone, bool thump, System.Random rng)
        {
            int offset = Mathf.RoundToInt(start * Rate);
            float lastNoise = 0f, hp = 0f;
            for (int i = offset; i < data.Length; i++)
            {
                float t = (i - offset) / (float)Rate;
                if (t > 0.05f) break;
                float attack = Mathf.Clamp01(t / 0.0004f);
                // Plastic body: two short, slightly inharmonic resonances.
                float body = Mathf.Sin(2f * Mathf.PI * 2350f * tone * t) * Mathf.Exp(-t / 0.0035f) * 0.7f
                           + Mathf.Sin(2f * Mathf.PI * 1280f * tone * t) * Mathf.Exp(-t / 0.006f) * 0.55f;
                // Contact: high-passed noise, only a couple of milliseconds long.
                float n = (float)rng.NextDouble() * 2f - 1f;
                hp = 0.6f * (hp + n - lastNoise);
                lastNoise = n;
                float contact = hp * Mathf.Exp(-t / 0.0012f) * 0.9f;
                // Weight of the press.
                float low = thump ? Mathf.Sin(2f * Mathf.PI * 165f * t) * Mathf.Exp(-t / 0.011f) * 0.45f : 0f;
                data[i] += (body + contact + low) * attack * gain;
            }
        }

        static void AddBell(float[] data, int offset, float frequency, float duration, float brightness, float gain)
        {
            float decayBase = 5f / duration;
            for (int i = offset; i < data.Length; i++)
            {
                float t = (i - offset) / (float)Rate;
                float s = 0f;
                for (int k = 0; k < Partials.Length; k++)
                {
                    float amp = k == 0 ? Amps[0] : Amps[k] * brightness;
                    s += amp * Mathf.Sin(2f * Mathf.PI * frequency * Partials[k] * t) * Mathf.Exp(-decayBase * Decays[k] * t);
                }
                float attack = Mathf.Clamp01(t / 0.005f);
                data[i] += s * attack * gain;
            }
        }

        static AudioClip ToClip(string name, float[] data, float volume)
        {
            float peak = 0.0001f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            float k = volume / peak;
            for (int i = 0; i < data.Length; i++) data[i] *= k;

            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
