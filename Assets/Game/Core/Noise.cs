using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Deterministic value noise / fbm helpers used for procedural art.</summary>
    public static class Noise
    {
        static float Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                int h = seed * 374761393 + x * 668265263 + y * (int)2246822519u + z * (int)3266489917u;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        public static float Value3(Vector3 p, int seed = 0)
        {
            int xi = Mathf.FloorToInt(p.x), yi = Mathf.FloorToInt(p.y), zi = Mathf.FloorToInt(p.z);
            float xf = Smooth(p.x - xi), yf = Smooth(p.y - yi), zf = Smooth(p.z - zi);
            float c000 = Hash(xi, yi, zi, seed), c100 = Hash(xi + 1, yi, zi, seed);
            float c010 = Hash(xi, yi + 1, zi, seed), c110 = Hash(xi + 1, yi + 1, zi, seed);
            float c001 = Hash(xi, yi, zi + 1, seed), c101 = Hash(xi + 1, yi, zi + 1, seed);
            float c011 = Hash(xi, yi + 1, zi + 1, seed), c111 = Hash(xi + 1, yi + 1, zi + 1, seed);
            float x00 = Mathf.Lerp(c000, c100, xf), x10 = Mathf.Lerp(c010, c110, xf);
            float x01 = Mathf.Lerp(c001, c101, xf), x11 = Mathf.Lerp(c011, c111, xf);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, yf), Mathf.Lerp(x01, x11, yf), zf);
        }

        public static float Fbm3(Vector3 p, int octaves = 4, int seed = 0)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value3(p, seed + i * 31) * amp;
                norm += amp;
                p *= 2.03f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        public static float Fbm2(float x, float y, int octaves = 4, float seedOffset = 0f)
        {
            float sum = 0, amp = 0.5f, norm = 0, f = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * f + seedOffset + i * 17.3f, y * f + seedOffset * 0.7f + i * 9.1f) * amp;
                norm += amp;
                f *= 2f;
                amp *= 0.5f;
            }
            return sum / norm;
        }
    }

    /// <summary>Small seeded RNG wrapper so generated content is reproducible.</summary>
    public class Rng
    {
        readonly System.Random _r;
        public Rng(int seed) { _r = new System.Random(seed); }
        public float Value => (float)_r.NextDouble();
        public float Range(float min, float max) => min + (max - min) * Value;
        public int Range(int minInclusive, int maxExclusive) => _r.Next(minInclusive, maxExclusive);
        public bool Chance(float p) => Value < p;
        public Vector2 InsideCircle() { float a = Value * Mathf.PI * 2f; float r = Mathf.Sqrt(Value); return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
        public Color Vary(Color c, float amount)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            h = Mathf.Repeat(h + Range(-amount, amount) * 0.15f, 1f);
            s = Mathf.Clamp01(s + Range(-amount, amount) * 0.5f);
            v = Mathf.Clamp01(v + Range(-amount, amount));
            return Color.HSVToRGB(h, s, v);
        }
    }

    public static class MathUtil
    {
        public static Vector3 WithY(this Vector3 v, float y) { v.y = y; return v; }

        /// <summary>GLSL-style smoothstep(edge0, edge1, x). (Mathf.SmoothStep is an interpolation, not this.)</summary>
        public static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }

    public static class ColorUtil
    {
        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c) ? c : Color.magenta;
        }

        public static Color WithAlpha(this Color c, float a) { c.a = a; return c; }

        public static Color Mul(this Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        public static Color Lighten(this Color c, float k) => Color.Lerp(c, Color.white, k);

        public static Color Darken(this Color c, float k) => Color.Lerp(c, Color.black, k);
    }
}
