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

        /// <summary>
        /// Small Schroeder/Freeverb-style room: four damped comb filters and two all-pass diffusers.
        /// Gives the synth bells, plucks and pads the soft "space" around them that dry synthesis lacks.
        /// </summary>
        static void Reverb(float[] b, float room = 0.78f, float wet = 0.3f, float damp = 0.35f)
        {
            int[] combLen = { 607, 647, 695, 738 };
            int[] apLen = { 303, 240 };
            var wetBuf = new float[b.Length];
            foreach (int len in combLen)
            {
                var buf = new float[len];
                int idx = 0;
                float store = 0f;
                for (int i = 0; i < b.Length; i++)
                {
                    float y = buf[idx];
                    store = y * (1f - damp) + store * damp;
                    buf[idx] = b[i] + store * room;
                    wetBuf[i] += y;
                    if (++idx >= len) idx = 0;
                }
            }
            foreach (int len in apLen)
            {
                var buf = new float[len];
                int idx = 0;
                for (int i = 0; i < b.Length; i++)
                {
                    float x = wetBuf[i];
                    float bo = buf[idx];
                    wetBuf[i] = -x + bo;
                    buf[idx] = x + bo * 0.5f;
                    if (++idx >= len) idx = 0;
                }
            }
            for (int i = 0; i < b.Length; i++) b[i] = b[i] * (1f - wet * 0.35f) + wetBuf[i] * wet * 0.22f;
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
            Reverb(b, 0.8f, 0.34f);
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
            Reverb(b, 0.7f, 0.18f);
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
            Reverb(b, 0.8f, 0.3f);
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
            Reverb(b, 0.8f, 0.3f);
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
            // Portal: a rising shimmer with a soft whoosh (travel between zones).
            { var b = Buf(1.6f); Noise(b, 0, 1.4f, 0.5f, 300f, 5000f, 0.3f, 0.8f, rng); for (int i = 0; i < 7; i++) Bell(b, 0.1f + i * 0.11f, Note(67 + i * 3), 0.18f, 0.8f); Pad(b, 0f, 1.4f, new[] { 55, 62, 67 }, 0.18f, 1200f); Normalize(b, 0.5f); list.Add(new ClipData("portal", b)); }
            // Barrier opening / area unlocked: a bright rising arpeggio.
            { var b = Buf(1.2f); int[] n = { 72, 76, 79, 83, 86 }; for (int i = 0; i < n.Length; i++) Bell(b, i * 0.07f, Note(n[i]), 0.25f, 0.7f); Noise(b, 0, 0.6f, 0.3f, 800f, 6000f, 0.05f, 0.5f, rng); Normalize(b, 0.5f); list.Add(new ClipData("unlock", b)); }
            list.AddRange(HatchingSfx(rng));
            return list;
        }

        /// <summary>Hatching-scene sounds: magical hum, egg knocks, organic cracks, the shell breaking, shimmer, bond chime.</summary>
        static List<ClipData> HatchingSfx(Random rng)
        {
            var list = new List<ClipData>();
            {
                // Soft magical hum with a slow tremolo and a few sparkles.
                var b = Buf(3.4f);
                Pad(b, 0f, 3.2f, new[] { 65, 69, 72, 77 }, 0.22f, 900f);
                for (int i = 0; i < b.Length; i++) b[i] *= 0.75f + 0.25f * (float)Math.Sin(TwoPi * 3.2f * i / Rate);
                for (int i = 0; i < 7; i++) Bell(b, 0.3f + i * 0.4f, Note(89 + (i * 5) % 12), 0.05f, 1.2f);
                Reverb(b, 0.85f, 0.45f);
                Normalize(b, 0.4f);
                list.Add(new ClipData("hatch_hum", b));
            }
            {
                // Egg wobble: a soft hollow knock and a tiny creak.
                var b = Buf(0.5f);
                Tone(b, 0f, 0.12f, 260f, 0.6f, 0, 0.002f, 0.1f, 190f);
                Noise(b, 0.0f, 0.06f, 0.3f, 600f, 3000f, 0.001f, 0.05f, rng, true);
                Noise(b, 0.12f, 0.2f, 0.12f, 1800f, 5000f, 0.05f, 0.1f, rng);
                Normalize(b, 0.45f);
                list.Add(new ClipData("egg_wobble", b));
            }
            for (int v = 0; v < 3; v++)
            {
                // Crack: a crisp snap, a ripple of tiny ticks spreading outward, and a glint of magic.
                var b = Buf(0.7f);
                Noise(b, 0f, 0.035f, 0.9f, 2500f, 10000f, 0.0005f, 0.03f, rng, true);
                int ticks = 5 + v * 3;
                for (int i = 0; i < ticks; i++)
                    Noise(b, 0.03f + i * (0.025f + (float)rng.NextDouble() * 0.02f), 0.012f, 0.35f * (1f - i / (float)ticks), 3000f, 11000f, 0.0003f, 0.01f, rng, true);
                Bell(b, 0.02f, Note(91 + v * 2), 0.12f, 0.6f);
                Reverb(b, 0.6f, 0.2f);
                Normalize(b, 0.55f);
                list.Add(new ClipData("egg_crack" + v, b));
            }
            {
                // Shell breaking: a shower of shell ticks, a soft whoosh, a bright magical chord.
                var b = Buf(2.2f);
                Noise(b, 0f, 0.08f, 0.9f, 1500f, 9000f, 0.0005f, 0.07f, rng, true);
                for (int i = 0; i < 26; i++)
                    Noise(b, 0.02f + (float)rng.NextDouble() * 0.6f, 0.015f, 0.2f + (float)rng.NextDouble() * 0.25f, 2500f, 11000f, 0.0003f, 0.012f, rng, true);
                Noise(b, 0f, 0.6f, 0.25f, 300f, 4000f, 0.05f, 0.4f, rng);
                int[] chord = { 77, 81, 84, 89, 93 };
                for (int i = 0; i < chord.Length; i++) Bell(b, 0.05f + i * 0.06f, Note(chord[i]), 0.16f, 1.6f);
                Pad(b, 0.1f, 1.8f, new[] { 65, 69, 72 }, 0.18f, 1600f);
                Reverb(b, 0.82f, 0.4f);
                Normalize(b, 0.7f);
                list.Add(new ClipData("egg_break", b));
            }
            {
                // Rising shimmer as the light gathers.
                var b = Buf(2.4f);
                for (int i = 0; i < 12; i++) Bell(b, i * 0.12f, Note(72 + i * 2), 0.06f + i * 0.008f, 1.2f);
                Noise(b, 0f, 1.6f, 0.05f, 5000f, 11000f, 1.2f, 0.3f, rng);
                Reverb(b, 0.85f, 0.45f);
                Normalize(b, 0.45f);
                list.Add(new ClipData("hatch_shimmer", b));
            }
            {
                // Bond chime: warm chord and a twinkling arpeggio.
                var b = Buf(2.6f);
                Pad(b, 0f, 2.2f, new[] { 60, 64, 67, 72 }, 0.25f, 1400f);
                int[] arp = { 72, 76, 79, 84, 88, 91 };
                for (int i = 0; i < arp.Length; i++) Bell(b, 0.05f + i * 0.09f, Note(arp[i]), 0.12f, 1.5f);
                Reverb(b, 0.85f, 0.42f);
                Normalize(b, 0.6f);
                list.Add(new ClipData("bond_chime", b));
            }
            {
                // A tiny heartbeat inside the egg.
                var b = Buf(0.7f);
                Tone(b, 0f, 0.09f, 70f, 0.8f, 0, 0.005f, 0.07f, 52f);
                Tone(b, 0.18f, 0.08f, 64f, 0.6f, 0, 0.005f, 0.06f, 50f);
                Normalize(b, 0.5f);
                list.Add(new ClipData("hatch_heartbeat", b));
            }
            return list;
        }

        static ClipData Rename(ClipData c, string name) { c.Name = name; return c; }

        // ------------------------------------------------------------------ creature voice (source-filter)

        /// <summary>RBJ band-pass biquad (0 dB peak), used as a vocal-tract formant resonator.</summary>
        class Formant
        {
            float b0, b2, a1, a2, x1, x2, y1, y2;
            public void Set(float freq, float q)
            {
                float w0 = TwoPi * Math.Min(freq, Rate * 0.45f) / Rate;
                float alpha = (float)Math.Sin(w0) / (2f * q);
                float a0 = 1f + alpha;
                b0 = alpha / a0; b2 = -alpha / a0;
                a1 = -2f * (float)Math.Cos(w0) / a0; a2 = (1f - alpha) / a0;
            }
            public float Process(float x)
            {
                float y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        /// <summary>One voiced call, described like a real voice: pitch contour, vowel (mouth shape) contour, loudness.</summary>
        public class VoiceSpec
        {
            public float Duration = 0.5f;
            public Func<float, float> Pitch = t => 600f;          // Hz over normalised time 0..1
            public Func<float, int> Vowel = t => 0;                 // 0 oo, 1 oh, 2 ah, 3 eh, 4 ee
            public Func<float, float> VowelMix = t => 0f;           // blend towards Vowel+1
            public Func<float, float> Amp = t => (float)Math.Sin(Math.PI * t);
            public float Breath = 0.15f;      // noise in the source (breathy, airy)
            public float Growl = 0f;          // rough amplitude modulation + sub-octave (little growl)
            public float TrillHz = 0f, TrillDepth = 0f;  // rolled "r" / chirrup
            public float Vibrato = 0.02f;
            public float FormantScale = 1.45f; // small creature: shorter vocal tract, higher formants
            public int Seed = 1;
        }

        // Formants (F1, F2, F3) of an adult voice for oo, oh, ah, eh, ee — scaled up for a baby creature.
        static readonly float[,] Vowels = { { 300, 870, 2240 }, { 450, 800, 2830 }, { 730, 1090, 2440 }, { 530, 1840, 2480 }, { 270, 2290, 3010 } };

        public static float[] Voice(VoiceSpec v)
        {
            var b = Buf(v.Duration + 0.05f);
            var rng = new Random(v.Seed);
            var f1 = new Formant(); var f2 = new Formant(); var f3 = new Formant();
            float ph = 0f, sub = 0f, jitter = 0f;
            int n = (int)(v.Duration * Rate);
            for (int i = 0; i < n && i < b.Length; i++)
            {
                float t = i / (float)n;
                if (i % 64 == 0)
                {
                    int vi = Math.Max(0, Math.Min(4, v.Vowel(t)));
                    int vj = Math.Min(4, vi + 1);
                    float m = Math.Max(0f, Math.Min(1f, v.VowelMix(t)));
                    float F(int k) => (Vowels[vi, k] * (1 - m) + Vowels[vj, k] * m) * v.FormantScale;
                    f1.Set(F(0), 6f); f2.Set(F(1), 8f); f3.Set(F(2), 10f);
                    jitter = jitter * 0.7f + (float)(rng.NextDouble() * 2 - 1) * 0.3f;
                }
                float time = i / (float)Rate;
                float f0 = v.Pitch(t) * (1f + v.Vibrato * (float)Math.Sin(TwoPi * 5.5f * time) + jitter * 0.012f);
                ph += f0 / Rate; ph -= (float)Math.Floor(ph);
                sub += f0 * 0.5f / Rate; sub -= (float)Math.Floor(sub);
                // Glottal-like pulse: a softened sawtooth rich in harmonics.
                float pulse = (1f - 2f * ph) * (1f - (float)Math.Exp(-ph * 30f));
                float src = pulse * (1f - v.Breath) + (float)(rng.NextDouble() * 2 - 1) * v.Breath * 0.9f;
                src += (1f - 2f * sub) * v.Growl * 0.45f;
                float am = 1f;
                if (v.Growl > 0f) am *= 1f - v.Growl * 0.55f * (0.5f + 0.5f * (float)Math.Sin(TwoPi * 38f * time + (float)Math.Sin(TwoPi * 7f * time)));
                if (v.TrillDepth > 0f) am *= 1f - v.TrillDepth * (0.5f + 0.5f * (float)Math.Sin(TwoPi * v.TrillHz * time));
                float y = f1.Process(src) * 1.0f + f2.Process(src) * 0.7f + f3.Process(src) * 0.35f;
                b[i] = y * am * v.Amp(t);
            }
            Reverb(b, 0.45f, 0.12f);
            Normalize(b, 0.7f);
            return b;
        }

        /// <summary>
        /// The baby dragon's vocabulary in one of three styles (0 = chirpy lizard-bird, 1 = soft cooing,
        /// 2 = little growly dragon). Each element adds its own colour on top.
        /// </summary>
        /// <summary>Which dragon voice style the game uses: 0 chirpy lizard-bird, 1 soft cooing, 2 little growly dragon.</summary>
        public static int DragonVoiceStyle = 2; // chosen by the owner on the audition page (style C)

        public static List<ClipData> DragonVoice2(ElementId e, float pitch, int style, string prefix)
        {
            var list = new List<ClipData>();
            var rng = new Random((int)e * 31 + style * 7 + 3);
            float baseF = (style == 2 ? 360f : style == 1 ? 470f : 620f) * pitch;
            float growl = style == 2 ? 0.45f : style == 1 ? 0.04f : 0.12f;
            float trill = style == 0 ? 0.55f : style == 2 ? 0.25f : 0f;
            float breath = style == 1 ? 0.22f : 0.12f;
            if (e == ElementId.Rock) { baseF *= 0.85f; growl += 0.15f; }
            if (e == ElementId.Ghost) breath += 0.15f;
            if (e == ElementId.Air) breath += 0.1f;
            float trillHz = e == ElementId.Lightning ? 34f : 24f;

            ClipData Call(string kind, VoiceSpec spec)
            {
                spec.Seed = rng.Next();
                if (spec.Growl == 0f) spec.Growl = growl;
                if (spec.Breath == 0.15f) spec.Breath = breath;
                var b = Voice(spec);
                ElementColour(b, e, rng);
                Normalize(b, 0.7f);
                return new ClipData(prefix + kind, b);
            }

            // Happy: a bright rising chirrup with a little roll.
            list.Add(Call("happy", new VoiceSpec { Duration = 0.42f, Pitch = t => baseF * (1f + 0.55f * t - 0.25f * t * t * 2f), Vowel = t => t < 0.5f ? 1 : 2, VowelMix = t => t, TrillHz = trillHz, TrillDepth = trill }));
            // Happy 2: two quick notes, "chirr-ip".
            list.Add(Call("happy2", new VoiceSpec { Duration = 0.5f, Pitch = t => baseF * (t < 0.55f ? 1.05f + 0.3f * t : 1.55f + 0.2f * (t - 0.55f)), Vowel = t => t < 0.55f ? 2 : 3,
                Amp = t => (float)Math.Sin(Math.PI * Math.Min(1f, (t < 0.55f ? t / 0.55f : (t - 0.55f) / 0.45f))), TrillHz = trillHz, TrillDepth = trill * 0.7f }));
            // Newborn: a sleepy little "mmm" that opens into a curious "ah?" (rising).
            list.Add(Call("newborn", new VoiceSpec { Duration = 0.95f, Pitch = t => baseF * (t < 0.45f ? 0.85f + 0.1f * t : 0.95f + 0.6f * (t - 0.45f)), Vowel = t => t < 0.4f ? 0 : 1, VowelMix = t => Math.Max(0f, (t - 0.4f) * 1.8f),
                Amp = t => (float)(Math.Sin(Math.PI * t) * (t < 0.4f ? 0.6f + t : 1f)), Breath = breath + 0.08f, TrillDepth = 0f }));
            // Wake: a short rising "mrrp?".
            list.Add(Call("wake", new VoiceSpec { Duration = 0.3f, Pitch = t => baseF * (0.9f + 0.5f * t), Vowel = t => 1, VowelMix = t => t, TrillHz = trillHz, TrillDepth = trill * 0.8f }));
            // Attack: a small, determined growl-roar, pitch falling.
            list.Add(Call("attack", new VoiceSpec { Duration = 0.4f, Pitch = t => baseF * (0.85f - 0.25f * t), Vowel = t => 2, Growl = Math.Min(0.8f, growl + 0.35f), Breath = 0.2f,
                Amp = t => (float)Math.Min(1.0, t * 8f) * (1f - t * 0.6f) }));
            // Skill: a rising roar with breath, like taking a big magic breath.
            list.Add(Call("skill", new VoiceSpec { Duration = 0.7f, Pitch = t => baseF * (0.7f + 0.6f * t), Vowel = t => t < 0.5f ? 1 : 2, VowelMix = t => t * 2f, Growl = Math.Min(0.8f, growl + 0.25f), Breath = 0.25f }));
            // Hurt: a short yelp, falling.
            list.Add(Call("hurt", new VoiceSpec { Duration = 0.28f, Pitch = t => baseF * (1.5f - 0.6f * t), Vowel = t => 3, Breath = 0.18f,
                Amp = t => (float)Math.Min(1.0, t * 20f) * (1f - t) }));
            // Sleepy: a soft, breathy yawn sighing downwards (no snoring).
            list.Add(Call("sleepy", new VoiceSpec { Duration = 1.0f, Pitch = t => baseF * (0.95f - 0.4f * t), Vowel = t => t < 0.35f ? 2 : 0, VowelMix = t => Math.Max(0f, (t - 0.35f) * 1.5f),
                Breath = 0.45f, Amp = t => (float)Math.Sin(Math.PI * t) * 0.8f, TrillDepth = 0f }));
            // Eat: three little "nom" hums then a happy rising note.
            list.Add(Call("eat", new VoiceSpec { Duration = 0.9f, Pitch = t => baseF * (t < 0.6f ? 0.9f : 1.0f + 0.6f * (t - 0.6f)), Vowel = t => t < 0.6f ? 0 : 2,
                Amp = t => t < 0.6f ? (float)Math.Abs(Math.Sin(t / 0.6f * Math.PI * 3)) * 0.8f : (float)Math.Sin(Math.PI * (t - 0.6f) / 0.4f) }));
            // Poof: a surprised little squeak.
            list.Add(Call("poof", new VoiceSpec { Duration = 0.22f, Pitch = t => baseF * (1.4f + 0.5f * t), Vowel = t => 4, Breath = 0.15f }));
            return list;
        }

        /// <summary>Element colouring on top of a dragon call.</summary>
        static void ElementColour(float[] b, ElementId e, Random rng)
        {
            float len = b.Length / (float)Rate;
            switch (e)
            {
                case ElementId.Fire: for (int k = 0; k < 6; k++) Noise(b, (float)rng.NextDouble() * len * 0.8f, 0.02f, 0.06f, 2000f, 9000f, 0.001f, 0.015f, rng, true); break; // ember crackle
                case ElementId.Ice: Bell(b, 0.02f, 2600f + (float)rng.NextDouble() * 600f, 0.05f, 0.5f); break;
                case ElementId.Lightning: Noise(b, 0f, 0.06f, 0.08f, 4000f, 11000f, 0.001f, 0.04f, rng, true); break;
                case ElementId.Ghost:
                    int d = (int)(0.09f * Rate);
                    for (int i = b.Length - 1; i >= d; i--) b[i] += b[i - d] * 0.35f;
                    break;
                case ElementId.Mechanical:
                    for (int i = 0; i < b.Length; i++) b[i] *= 0.7f + 0.3f * (float)Math.Sin(TwoPi * 110f * i / Rate); // little robotic ring
                    break;
                case ElementId.Air: Noise(b, 0f, len * 0.9f, 0.04f, 3000f, 8000f, 0.05f, 0.1f, rng, false); break;
            }
        }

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
            // First sounds of a hatchling: a sleepy coo, a curious rising chirp and a soft happy trill.
            list.Add(Make("newborn", 1.35f, b =>
            {
                Chirp(b, 0f, 0.34f, f * 0.85f, f * 1.15f, 0.35f, rough * 0.5f, wave, rng);
                Chirp(b, 0.42f, 0.24f, f * 1.05f, f * 1.65f, 0.45f, rough * 0.5f, wave, rng);
                for (int i = 0; i < 3; i++) Chirp(b, 0.78f + i * 0.11f, 0.1f, f * (1.5f - i * 0.08f), f * (1.75f - i * 0.1f), 0.32f, 0f, wave, rng);
                Reverb(b, 0.55f, 0.18f);
            }));
            return list;
        }
    }
}
