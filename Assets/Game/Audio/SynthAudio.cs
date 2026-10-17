using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    /// <summary>
    /// Procedural PLACEHOLDER audio. Pure C# (thread-safe, no Unity API) so clips can be synthesised on a
    /// background thread. Music, ambience, SFX and creature voices are generated from small synth building
    /// blocks (plucked strings, bells, pads, drums, filtered noise, formant "babble").
    /// Replace with licensed production audio later — see ASSETS_AND_LICENSES.md.
    /// </summary>
    public static class SynthAudio
    {
        public const int Rate = 24000;
        const float TwoPi = (float)(Math.PI * 2.0);

        public class ClipData
        {
            public string Name;
            public float[] Samples;
            public bool Loop;
            public ClipData(string name, float[] s, bool loop = false) { Name = name; Samples = s; Loop = loop; }
        }

        // ------------------------------------------------------------------ helpers

        static float[] Buf(float seconds) => new float[Math.Max(1, (int)(seconds * Rate))];

        static float Note(int midi) => 440f * (float)Math.Pow(2.0, (midi - 69) / 12.0);

        static float Env(float t, float dur, float attack, float release)
        {
            if (t < 0 || t > dur) return 0f;
            float a = attack > 0 ? Math.Min(1f, t / attack) : 1f;
            float r = release > 0 ? Math.Min(1f, (dur - t) / release) : 1f;
            return a * r;
        }

        static void Normalize(float[] b, float peak = 0.9f)
        {
            float m = 0f;
            foreach (var s in b) m = Math.Max(m, Math.Abs(s));
            if (m < 1e-6f) return;
            float k = peak / m;
            for (int i = 0; i < b.Length; i++) b[i] *= k;
        }

        /// <summary>Crossfades the tail into the head so a loop has no click.</summary>
        static float[] MakeLoop(float[] b, float fadeSeconds)
        {
            int f = Math.Min(b.Length / 3, (int)(fadeSeconds * Rate));
            int n = b.Length - f;
            var o = new float[n];
            Array.Copy(b, o, n);
            for (int i = 0; i < f; i++)
            {
                float k = i / (float)f;
                o[i] = b[i] * k + b[n + i] * (1f - k);
            }
            return o;
        }

        static float Saw(float ph) => 2f * (ph - (float)Math.Floor(ph + 0.5f));
        static float Tri(float ph) { float x = ph - (float)Math.Floor(ph); return 4f * Math.Abs(x - 0.5f) - 1f; }
        static float Sq(float ph) => (ph - Math.Floor(ph)) < 0.5 ? 1f : -1f;

        // ------------------------------------------------------------------ instruments

        static void Pluck(float[] b, float start, int midi, float amp, float decay = 0.996f, float dur = 2.2f, Random rng = null)
        {
            rng = rng ?? new Random(midi * 31 + (int)(start * 100));
            float f = Note(midi);
            int len = Math.Max(2, (int)(Rate / f));
            var ring = new float[len];
            for (int i = 0; i < len; i++) ring[i] = (float)(rng.NextDouble() * 2 - 1);
            int s0 = (int)(start * Rate);
            int n = (int)(dur * Rate);
            int idx = 0;
            float prev = 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float cur = ring[idx];
                int next = (idx + 1) % len;
                float v = (cur + ring[next]) * 0.5f * decay;
                ring[idx] = v;
                idx = next;
                float o = cur * 0.7f + prev * 0.3f;
                prev = cur;
                float tail = i > n - 2000 ? (n - i) / 2000f : 1f;
                if (s0 + i >= 0) b[s0 + i] += o * amp * tail;
            }
        }

        static void Bell(float[] b, float start, float freq, float amp, float dur = 1.6f)
        {
            int s0 = (int)(start * Rate);
            int n = (int)(dur * Rate);
            float[] ratios = { 1f, 2.76f, 5.4f, 8.93f };
            float[] amps = { 1f, 0.45f, 0.22f, 0.08f };
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                for (int k = 0; k < ratios.Length; k++)
                    v += (float)Math.Sin(TwoPi * freq * ratios[k] * t) * amps[k] * (float)Math.Exp(-t * (2.2f + k * 1.8f));
                float att = Math.Min(1f, t / 0.004f);
                if (s0 + i >= 0) b[s0 + i] += v * amp * att;
            }
        }

        static void Pad(float[] b, float start, float dur, int[] midis, float amp, float cutoff = 900f)
        {
            int s0 = (int)(start * Rate);
            int n = (int)(dur * Rate);
            float lp = 0f, lp2 = 0f;
            float a = 1f - (float)Math.Exp(-TwoPi * cutoff / Rate);
            var phases = new float[midis.Length * 2];
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                for (int k = 0; k < midis.Length; k++)
                {
                    float f = Note(midis[k]);
                    phases[k * 2] += f * 1.003f / Rate;
                    phases[k * 2 + 1] += f * 0.997f / Rate;
                    v += Saw(phases[k * 2]) + Saw(phases[k * 2 + 1]);
                }
                v /= midis.Length * 2f;
                lp += a * (v - lp);
                lp2 += a * (lp - lp2);
                float e = Env(t, dur, Math.Min(0.8f, dur * 0.3f), Math.Min(0.9f, dur * 0.35f));
                if (s0 + i >= 0) b[s0 + i] += lp2 * amp * e;
            }
        }

        static void Tone(float[] b, float start, float dur, float freq, float amp, int wave, float attack = 0.01f, float release = 0.05f, float glideTo = 0f, float vibrato = 0f)
        {
            int s0 = (int)(start * Rate);
            int n = (int)(dur * Rate);
            float ph = 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float f = glideTo > 0 ? freq + (glideTo - freq) * (t / dur) : freq;
                if (vibrato > 0) f *= 1f + (float)Math.Sin(TwoPi * 6f * t) * vibrato;
                ph += f / Rate;
                float v = wave == 0 ? (float)Math.Sin(TwoPi * ph) : wave == 1 ? Tri(ph) : wave == 2 ? Saw(ph) : Sq(ph);
                if (s0 + i >= 0) b[s0 + i] += v * amp * Env(t, dur, attack, release);
            }
        }

        static void Noise(float[] b, float start, float dur, float amp, float lowCut, float highCut, float attack, float release, Random rng, bool expDecay = false)
        {
            int s0 = (int)(start * Rate);
            int n = (int)(dur * Rate);
            float lp = 0f, hp = 0f, prevIn = 0f;
            float aLow = 1f - (float)Math.Exp(-TwoPi * highCut / Rate);
            float rc = 1f / (TwoPi * Math.Max(1f, lowCut));
            float aHigh = rc / (rc + 1f / Rate);
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(rng.NextDouble() * 2 - 1);
                lp += aLow * (x - lp);
                hp = aHigh * (hp + lp - prevIn);
                prevIn = lp;
                float e = expDecay ? (float)Math.Exp(-t / Math.Max(0.001f, dur * 0.25f)) * Math.Min(1f, t / Math.Max(0.0005f, attack)) : Env(t, dur, attack, release);
                if (s0 + i >= 0) b[s0 + i] += hp * amp * e;
            }
        }

        static void Kick(float[] b, float start, float amp)
        {
            int s0 = (int)(start * Rate);
            int n = (int)(0.35f * Rate);
            float ph = 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 45f + 95f * (float)Math.Exp(-t * 28f);
                ph += f / Rate;
                b[s0 + i] += (float)Math.Sin(TwoPi * ph) * amp * (float)Math.Exp(-t * 9f);
            }
        }

        static void Snare(float[] b, float start, float amp, Random rng)
        {
            Noise(b, start, 0.18f, amp, 1200f, 7000f, 0.001f, 0.1f, rng, true);
            Tone(b, start, 0.12f, 190f, amp * 0.5f, 0, 0.001f, 0.1f, 150f);
        }

        static void Hat(float[] b, float start, float amp, Random rng) => Noise(b, start, 0.05f, amp, 6000f, 11000f, 0.001f, 0.04f, rng, true);

        /// <summary>Creature chirp: gliding tone with harmonics and vibrato.</summary>
        static void Chirp(float[] b, float start, float dur, float f0, float f1, float amp, float rough = 0f, int wave = 0, Random rng = null)
        {
            int s0 = (int)(start * Rate);
            int n = (int)(dur * Rate);
            float ph = 0f;
            rng = rng ?? new Random(7);
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float k = t / dur;
                float shape = (float)Math.Sin(Math.PI * Math.Min(1f, k * 1.1f));
                float f = f0 + (f1 - f0) * (float)Math.Pow(k, 0.7f);
                f *= 1f + (float)Math.Sin(TwoPi * 11f * t) * 0.035f;
                if (rough > 0) f *= 1f + (float)(rng.NextDouble() * 2 - 1) * rough;
                ph += f / Rate;
                float v = wave == 3 ? Sq(ph) * 0.5f : (float)Math.Sin(TwoPi * ph) + 0.35f * (float)Math.Sin(TwoPi * ph * 2f) + 0.12f * (float)Math.Sin(TwoPi * ph * 3f);
                if (s0 + i >= 0) b[s0 + i] += v * amp * shape;
            }
        }

        /// <summary>Formant "babble" syllables (Animal-Crossing-like) for NPC voices.</summary>
        public static float[] Babble(float pitch, int syllables, int seed)
        {
            var rng = new Random(seed);
            float syl = 0.085f;
            var b = Buf(syllables * syl + 0.1f);
            float[][] vowels = { new[] { 800f, 1150f }, new[] { 400f, 1700f }, new[] { 300f, 2200f }, new[] { 450f, 850f }, new[] { 350f, 700f } };
            float baseF = 170f * pitch;
            for (int s = 0; s < syllables; s++)
            {
                var v = vowels[rng.Next(vowels.Length)];
                float f = baseF * (1f + (float)(rng.NextDouble() * 0.35 - 0.12));
                int s0 = (int)(s * syl * Rate);
                int n = (int)(syl * 0.92f * Rate);
                float ph = 0f, low1 = 0, band1 = 0, low2 = 0, band2 = 0;
                float f1 = 2f * (float)Math.Sin(Math.PI * v[0] / Rate), f2 = 2f * (float)Math.Sin(Math.PI * v[1] / Rate);
                for (int i = 0; i < n && s0 + i < b.Length; i++)
                {
                    float t = i / (float)Rate;
                    ph += f * (1f + t * 1.5f) / Rate;
                    float src = Saw(ph);
                    low1 += f1 * band1; float high1 = src - low1 - 0.12f * band1; band1 += f1 * high1;
                    low2 += f2 * band2; float high2 = src - low2 - 0.15f * band2; band2 += f2 * high2;
                    float e = Env(t, syl * 0.92f, 0.008f, 0.03f);
                    b[s0 + i] += (band1 + band2 * 0.6f) * e * 0.3f;
                }
            }
            Normalize(b, 0.6f);
            return b;
        }

        // ------------------------------------------------------------------ music

        public static ClipData ExplorationMusic()
        {
            const float bpm = 88f;
            float beat = 60f / bpm;
            int bars = 16;
            var b = Buf(bars * 4 * beat + 2.5f);
            var rng = new Random(11);
            // F major: F C Dm Bb | F C Bb C | Dm Bb F C | F C Bb F
            int[][] chords =
            {
                new[] { 53, 57, 60 }, new[] { 48, 52, 55 }, new[] { 50, 53, 57 }, new[] { 46, 50, 53 },
                new[] { 53, 57, 60 }, new[] { 48, 52, 55 }, new[] { 46, 50, 53 }, new[] { 48, 52, 55 },
                new[] { 50, 53, 57 }, new[] { 46, 50, 53 }, new[] { 53, 57, 60 }, new[] { 48, 52, 55 },
                new[] { 53, 57, 60 }, new[] { 48, 52, 55 }, new[] { 46, 50, 53 }, new[] { 53, 57, 60 }
            };
            int[] melody =
            {
                72, -1, 74, 76, 77, -1, 76, 74, 72, -1, 69, -1, 70, 72, 74, -1,
                77, -1, 76, 74, 72, -1, 74, 76, 74, -1, 72, 70, 72, -1, -1, -1,
                69, 70, 72, -1, 74, -1, 72, 70, 69, -1, 72, -1, 67, -1, -1, -1,
                72, -1, 74, 76, 77, 76, 74, 72, 74, -1, 70, -1, 72, -1, -1, -1
            };
            for (int bar = 0; bar < bars; bar++)
            {
                float t0 = bar * 4 * beat;
                var ch = chords[bar];
                Pad(b, t0, 4 * beat + 0.6f, new[] { ch[0], ch[1], ch[2], ch[0] + 12 }, 0.16f, 700f);
                Tone(b, t0, beat * 1.8f, Note(ch[0] - 12), 0.22f, 1, 0.02f, 0.3f);
                Tone(b, t0 + 2 * beat, beat * 1.8f, Note(ch[0] - 12), 0.18f, 1, 0.02f, 0.3f);
                int[] arp = { ch[0] + 12, ch[1] + 12, ch[2] + 12, ch[0] + 24, ch[2] + 12, ch[1] + 12, ch[0] + 12, ch[1] + 12 };
                for (int k = 0; k < 8; k++) Pluck(b, t0 + k * beat * 0.5f, arp[k], 0.14f, 0.9965f, 1.6f, rng);
                for (int k = 0; k < 8; k++) Hat(b, t0 + k * beat * 0.5f + 0.01f, k % 2 == 0 ? 0.025f : 0.015f, rng);
            }
            // Bell melody enters in bar 5.
            for (int i = 0; i < melody.Length; i++)
            {
                if (melody[i] < 0) continue;
                float t = 4 * 4 * beat + i * beat;
                Bell(b, t, Note(melody[i]), 0.1f, 1.8f);
            }
            Normalize(b, 0.85f);
            return new ClipData("music_explore", MakeLoop(b, 2.4f), true);
        }

        public static ClipData CombatMusic()
        {
            const float bpm = 132f;
            float beat = 60f / bpm;
            int bars = 8;
            var b = Buf(bars * 4 * beat + 1.2f);
            var rng = new Random(21);
            int[][] chords = { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 59, 62 }, new[] { 52, 55, 59 } };
            for (int bar = 0; bar < bars; bar++)
            {
                float t0 = bar * 4 * beat;
                var ch = chords[bar % 4];
                for (int k = 0; k < 4; k++)
                {
                    if (k == 0 || k == 2) Kick(b, t0 + k * beat, 0.55f);
                    if (k == 1 || k == 3) Snare(b, t0 + k * beat, 0.3f, rng);
                }
                Kick(b, t0 + 2.5f * beat, 0.35f);
                for (int k = 0; k < 8; k++) Hat(b, t0 + k * beat * 0.5f, k % 2 == 0 ? 0.06f : 0.035f, rng);
                for (int k = 0; k < 8; k++) Tone(b, t0 + k * beat * 0.5f, beat * 0.42f, Note(ch[0] - 24), 0.2f, 2, 0.005f, 0.06f);
                for (int k = 0; k < 16; k++)
                {
                    int m = ch[k % 3] + (k % 8 >= 4 ? 12 : 0);
                    Pluck(b, t0 + k * beat * 0.25f, m, 0.08f, 0.99f, 0.5f, rng);
                }
                Pad(b, t0, beat * 0.9f, new[] { ch[0] + 12, ch[1] + 12, ch[2] + 12 }, 0.2f, 2200f);
                if (bar % 2 == 1) Pad(b, t0 + 3 * beat, beat * 0.9f, new[] { ch[0] + 12, ch[2] + 12 }, 0.15f, 2200f);
            }
            Normalize(b, 0.85f);
            return new ClipData("music_combat", MakeLoop(b, 0.6f), true);
        }

        public static ClipData AlertStinger()
        {
            var b = Buf(1.6f);
            var rng = new Random(5);
            Kick(b, 0f, 0.8f);
            Noise(b, 0f, 0.6f, 0.25f, 80f, 900f, 0.002f, 0.4f, rng, true);
            int[] gl = { 69, 72, 76, 79, 81, 84 };
            for (int i = 0; i < gl.Length; i++) Pluck(b, 0.05f + i * 0.05f, gl[i], 0.25f, 0.995f, 1.2f, rng);
            Tone(b, 0.35f, 1.1f, Note(81), 0.12f, 1, 0.02f, 0.6f, 0f, 0.02f);
            Normalize(b, 0.8f);
            return new ClipData("stinger_alert", b);
        }

        public static ClipData VictoryJingle()
        {
            var b = Buf(3.2f);
            var rng = new Random(9);
            int[] notes = { 65, 69, 72, 77 };
            for (int i = 0; i < notes.Length; i++) { Bell(b, i * 0.14f, Note(notes[i]), 0.25f, 1.6f); Pluck(b, i * 0.14f, notes[i] - 12, 0.18f, 0.996f, 1.4f, rng); }
            Pad(b, 0.56f, 2.4f, new[] { 53, 57, 60, 65 }, 0.3f, 1500f);
            Bell(b, 0.56f, Note(84), 0.15f, 2.2f);
            for (int i = 0; i < 6; i++) Bell(b, 0.7f + i * 0.09f, Note(88 + i % 3 * 2), 0.04f, 0.8f);
            Normalize(b, 0.8f);
            return new ClipData("jingle_victory", b);
        }

        public static ClipData Fanfare()
        {
            var b = Buf(3.5f);
            var rng = new Random(3);
            int[] notes = { 60, 64, 67, 72, 67, 72, 76 };
            float[] times = { 0f, 0.12f, 0.24f, 0.36f, 0.6f, 0.72f, 0.9f };
            for (int i = 0; i < notes.Length; i++) { Pad(b, times[i], 0.5f, new[] { notes[i], notes[i] + 7 }, 0.22f, 2500f); Bell(b, times[i], Note(notes[i] + 12), 0.1f, 1.2f); }
            Pad(b, 0.9f, 2.4f, new[] { 60, 64, 67, 72 }, 0.3f, 1800f);
            Kick(b, 0.9f, 0.4f);
            Normalize(b, 0.8f);
            return new ClipData("fanfare", b);
        }

        // ------------------------------------------------------------------ ambience

        public static ClipData MeadowAmbience()
        {
            var b = Buf(18f);
            var rng = new Random(101);
            // Wind: slowly breathing filtered noise.
            float lp = 0, lp2 = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(rng.NextDouble() * 2 - 1);
                float cut = 0.012f + 0.01f * (float)Math.Sin(t * 0.35f) + 0.006f * (float)Math.Sin(t * 1.1f);
                lp += cut * (x - lp);
                lp2 += cut * (lp - lp2);
                b[i] += lp2 * (0.9f + 0.5f * (float)Math.Sin(t * 0.21f));
            }
            // Birds.
            for (int k = 0; k < 22; k++)
            {
                float t = (float)rng.NextDouble() * 16.5f;
                float f = 2600f + (float)rng.NextDouble() * 2200f;
                int notes = 2 + rng.Next(4);
                for (int j = 0; j < notes; j++)
                {
                    bool up = rng.NextDouble() > 0.5;
                    Chirp(b, t + j * 0.11f, 0.08f, up ? f : f * 1.25f, up ? f * 1.3f : f * 0.9f, 0.05f, 0f, 0, rng);
                }
            }
            Normalize(b, 0.5f);
            return new ClipData("amb_meadow", MakeLoop(b, 1.5f), true);
        }

        public static ClipData GladeAmbience()
        {
            var b = Buf(14f);
            var rng = new Random(202);
            Noise(b, 0, 14f, 0.25f, 100f, 500f, 2f, 2f, rng);
            // Crickets: pulsed high tone trains.
            for (int k = 0; k < 40; k++)
            {
                float t = (float)rng.NextDouble() * 13f;
                float f = 4200f + (float)rng.NextDouble() * 900f;
                for (int j = 0; j < 4; j++) Tone(b, t + j * 0.045f, 0.03f, f, 0.025f, 0, 0.004f, 0.01f);
            }
            // Magic shimmer.
            for (int k = 0; k < 9; k++)
            {
                float t = (float)rng.NextDouble() * 12.5f;
                int[] pent = { 84, 86, 88, 91, 93, 96 };
                Bell(b, t, Note(pent[rng.Next(pent.Length)]), 0.03f, 1.6f);
            }
            Normalize(b, 0.45f);
            return new ClipData("amb_glade", MakeLoop(b, 1.5f), true);
        }

        public static ClipData WaterLoop(bool waterfall)
        {
            var b = Buf(5f);
            var rng = new Random(waterfall ? 303 : 404);
            Noise(b, 0, 5f, 1f, waterfall ? 120f : 900f, waterfall ? 1800f : 5000f, 0.1f, 0.1f, rng);
            var rng2 = new Random(9);
            for (int k = 0; k < (waterfall ? 10 : 50); k++)
            {
                float t = (float)rng2.NextDouble() * 4.7f;
                Tone(b, t, 0.03f, 1200f + (float)rng2.NextDouble() * 1800f, 0.08f, 0, 0.002f, 0.02f, 2400f);
            }
            Normalize(b, 0.5f);
            return new ClipData(waterfall ? "amb_waterfall" : "amb_fountain", MakeLoop(b, 0.8f), true);
        }

        // ------------------------------------------------------------------ sfx

        public static List<ClipData> Sfx()
        {
            var list = new List<ClipData>();
            var rng = new Random(77);
            for (int v = 0; v < 3; v++)
            {
                var g = Buf(0.12f); Noise(g, 0, 0.1f, 0.6f, 200f, 1400f + v * 300f, 0.002f, 0.07f, rng, true); Normalize(g, 0.5f); list.Add(new ClipData("step_grass" + v, g));
                var s = Buf(0.12f); Noise(s, 0, 0.06f, 0.6f, 900f, 4500f, 0.001f, 0.05f, rng, true); Tone(s, 0, 0.05f, 140f + v * 15f, 0.3f, 0, 0.001f, 0.04f); Normalize(s, 0.5f); list.Add(new ClipData("step_stone" + v, s));
            }
            { var b = Buf(0.08f); Tone(b, 0, 0.06f, 1400f, 0.5f, 0, 0.001f, 0.05f, 1800f); Normalize(b, 0.4f); list.Add(new ClipData("click", b)); }
            { var b = Buf(0.12f); Tone(b, 0, 0.1f, 900f, 0.4f, 1, 0.002f, 0.06f, 1500f); Normalize(b, 0.4f); list.Add(new ClipData("target", b)); }
            { var b = Buf(0.35f); Tone(b, 0, 0.18f, 420f, 0.4f, 0, 0.005f, 0.1f, 640f); Bell(b, 0.0f, 1320f, 0.2f, 0.3f); Normalize(b, 0.45f); list.Add(new ClipData("open", b)); }
            { var b = Buf(0.3f); Tone(b, 0, 0.16f, 640f, 0.4f, 0, 0.005f, 0.1f, 420f); Normalize(b, 0.4f); list.Add(new ClipData("close", b)); }
            { var b = Buf(0.6f); Bell(b, 0, Note(84), 0.5f, 0.5f); Bell(b, 0.08f, Note(91), 0.4f, 0.5f); Normalize(b, 0.55f); list.Add(new ClipData("pickup", b)); }
            { var b = Buf(0.5f); Bell(b, 0, Note(88), 0.4f, 0.4f); Bell(b, 0.06f, Note(95), 0.3f, 0.4f); Normalize(b, 0.5f); list.Add(new ClipData("coin", b)); }
            { var b = Buf(0.35f); Tone(b, 0, 0.12f, 220f, 0.5f, 3, 0.002f, 0.05f); Tone(b, 0.13f, 0.15f, 180f, 0.5f, 3, 0.002f, 0.08f); Normalize(b, 0.35f); list.Add(new ClipData("error", b)); }
            { var b = Buf(0.6f); Noise(b, 0, 0.5f, 0.6f, 300f, 2500f, 0.02f, 0.3f, rng); Tone(b, 0, 0.45f, 600f, 0.15f, 0, 0.05f, 0.3f, 1400f); Normalize(b, 0.45f); list.Add(new ClipData("gather", b)); }
            { var b = Buf(0.45f); Noise(b, 0, 0.35f, 0.7f, 400f, 6000f, 0.05f, 0.25f, rng); Tone(b, 0, 0.3f, 300f, 0.2f, 1, 0.05f, 0.2f, 900f); Normalize(b, 0.5f); list.Add(new ClipData("whoosh", b)); }
            { var b = Buf(0.5f); Tone(b, 0, 0.25f, 880f, 0.3f, 1, 0.005f, 0.2f, 1760f); Bell(b, 0, 1760f, 0.25f, 0.4f); Noise(b, 0, 0.2f, 0.2f, 2000f, 9000f, 0.002f, 0.15f, rng); Normalize(b, 0.5f); list.Add(new ClipData("spark", b)); }
            { var b = Buf(0.6f); for (int i = 0; i < 5; i++) Bell(b, i * 0.05f, Note(72 + i * 3), 0.2f, 0.5f); Normalize(b, 0.5f); list.Add(new ClipData("cast", b)); }
            { var b = Buf(1.4f); int[] n = { 72, 76, 79, 84, 88 }; for (int i = 0; i < n.Length; i++) Bell(b, i * 0.09f, Note(n[i]), 0.22f, 1f); Pad(b, 0.2f, 1.1f, new[] { 60, 64, 67 }, 0.15f, 1500f); Normalize(b, 0.55f); list.Add(new ClipData("heal_cast", b)); }
            { var b = Buf(0.3f); Noise(b, 0, 0.18f, 0.8f, 150f, 2200f, 0.001f, 0.1f, rng, true); Tone(b, 0, 0.12f, 160f, 0.5f, 0, 0.001f, 0.1f, 90f); Normalize(b, 0.6f); list.Add(new ClipData("hit", b)); }
            { var b = Buf(0.4f); Noise(b, 0, 0.25f, 0.6f, 600f, 7000f, 0.001f, 0.15f, rng, true); Bell(b, 0, 1200f, 0.2f, 0.3f); Tone(b, 0, 0.15f, 220f, 0.3f, 0, 0.001f, 0.1f, 120f); Normalize(b, 0.6f); list.Add(new ClipData("hit_magic", b)); }
            { var b = Buf(0.6f); Kick(b, 0, 0.9f); Noise(b, 0, 0.4f, 0.6f, 80f, 1200f, 0.001f, 0.3f, rng, true); Normalize(b, 0.7f); list.Add(new ClipData("hit_heavy", b)); }
            { var b = Buf(0.35f); Tone(b, 0, 0.25f, 520f, 0.5f, 1, 0.005f, 0.15f, 300f); Normalize(b, 0.45f); list.Add(new ClipData("player_hurt", b)); }
            { var b = Buf(0.8f); Noise(b, 0, 0.7f, 0.7f, 150f, 1500f, 0.08f, 0.5f, rng); Tone(b, 0, 0.5f, 180f, 0.2f, 0, 0.1f, 0.3f, 120f); Normalize(b, 0.5f); list.Add(new ClipData("spore", b)); }
            { var b = Buf(0.35f); Noise(b, 0, 0.3f, 0.8f, 500f, 5000f, 0.01f, 0.2f, rng); Normalize(b, 0.4f); list.Add(new ClipData("dodge", b)); }
            { var b = Buf(0.7f); for (int i = 0; i < 3; i++) Tone(b, i * 0.15f, 0.12f, 500f + i * 80f, 0.3f, 0, 0.01f, 0.08f, 700f + i * 80f); Normalize(b, 0.45f); list.Add(new ClipData("drink", b)); }
            { var b = Buf(0.8f); Bell(b, 0, Note(79), 0.3f, 0.6f); Bell(b, 0.12f, Note(84), 0.3f, 0.7f); Normalize(b, 0.5f); list.Add(new ClipData("quest_new", b)); }
            { var b = Buf(0.9f); Bell(b, 0, Note(76), 0.3f, 0.6f); Bell(b, 0.1f, Note(79), 0.3f, 0.6f); Bell(b, 0.2f, Note(84), 0.3f, 0.8f); Normalize(b, 0.5f); list.Add(new ClipData("quest_ready", b)); }
            list.Add(Rename(Fanfare(), "quest_done"));
            { var b = Buf(0.9f); Noise(b, 0, 0.5f, 0.6f, 200f, 3000f, 0.005f, 0.4f, rng, true); for (int i = 0; i < 4; i++) Bell(b, 0.05f + i * 0.05f, Note(84 + i * 4), 0.12f, 0.5f); Normalize(b, 0.5f); list.Add(new ClipData("poof", b)); }
            { var b = Buf(0.6f); Chirp(b, 0, 0.12f, 1200f, 1900f, 0.4f); Chirp(b, 0.16f, 0.14f, 1500f, 2300f, 0.4f); Normalize(b, 0.5f); list.Add(new ClipData("shroom_alert", b)); }
            return list;
        }

        static ClipData Rename(ClipData c, string name) { c.Name = name; return c; }

        /// <summary>Dragon vocalisations for one element (distinct timbre per element, childlike register).</summary>
        public static List<ClipData> DragonVoice(ElementId e, float pitch)
        {
            var list = new List<ClipData>();
            var rng = new Random((int)e * 13 + 1);
            float f = 950f * pitch;
            int wave = e == ElementId.Mechanical ? 3 : 0;
            float rough = e == ElementId.Rock ? 0.04f : e == ElementId.Fire ? 0.02f : 0f;
            void Flavour(float[] b)
            {
                switch (e)
                {
                    case ElementId.Fire: Noise(b, 0, b.Length / (float)Rate, 0.05f, 800f, 6000f, 0.01f, 0.1f, rng, false); break;
                    case ElementId.Ice: Bell(b, 0.02f, f * 2.5f, 0.12f, 0.5f); break;
                    case ElementId.Lightning: Noise(b, 0, 0.08f, 0.15f, 3000f, 10000f, 0.001f, 0.05f, rng, true); break;
                    case ElementId.Air: Noise(b, 0, b.Length / (float)Rate * 0.8f, 0.08f, 1500f, 7000f, 0.05f, 0.1f, rng, false); break;
                    case ElementId.Ghost:
                        // Soft echo.
                        int d = (int)(0.11f * Rate);
                        for (int i = b.Length - 1; i >= d; i--) b[i] += b[i - d] * 0.4f;
                        break;
                }
            }
            ClipData Make(string kind, float len, Action<float[]> fill)
            {
                var b = Buf(len);
                fill(b);
                Flavour(b);
                Normalize(b, 0.7f);
                return new ClipData("dragon_" + e + "_" + kind, b);
            }
            list.Add(Make("happy", 0.55f, b => { Chirp(b, 0, 0.13f, f, f * 1.5f, 0.5f, rough, wave, rng); Chirp(b, 0.16f, 0.18f, f * 1.2f, f * 1.8f, 0.5f, rough, wave, rng); }));
            list.Add(Make("happy2", 0.55f, b => { Chirp(b, 0, 0.25f, f * 1.3f, f * 1.05f, 0.5f, rough, wave, rng); Chirp(b, 0.27f, 0.12f, f * 1.4f, f * 1.9f, 0.4f, rough, wave, rng); }));
            list.Add(Make("attack", 0.3f, b => Chirp(b, 0, 0.22f, f * 0.55f, f * 0.75f, 0.6f, rough + 0.06f, wave, rng)));
            list.Add(Make("skill", 0.7f, b => { Chirp(b, 0, 0.5f, f * 0.5f, f * 1.3f, 0.6f, rough + 0.05f, wave, rng); Chirp(b, 0, 0.5f, f * 0.75f, f * 1.95f, 0.25f, rough, wave, rng); }));
            list.Add(Make("hurt", 0.35f, b => Chirp(b, 0, 0.28f, f * 1.6f, f * 0.9f, 0.5f, rough, wave, rng)));
            list.Add(Make("sleepy", 1.1f, b => { Chirp(b, 0, 0.9f, f * 0.9f, f * 0.55f, 0.35f, 0f, wave, rng); Noise(b, 0, 0.9f, 0.08f, 300f, 3000f, 0.3f, 0.4f, rng); }));
            list.Add(Make("wake", 0.3f, b => Chirp(b, 0, 0.2f, f * 0.9f, f * 1.4f, 0.45f, rough, wave, rng)));
            list.Add(Make("eat", 0.9f, b => { for (int i = 0; i < 3; i++) Noise(b, i * 0.12f, 0.07f, 0.5f, 500f, 4000f, 0.001f, 0.05f, rng, true); Chirp(b, 0.42f, 0.25f, f, f * 1.7f, 0.5f, rough, wave, rng); }));
            list.Add(Make("poof", 0.4f, b => Chirp(b, 0, 0.2f, f * 1.2f, f * 2f, 0.4f, rough, wave, rng)));
            return list;
        }
    }
}
