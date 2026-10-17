using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Procedural textures (terrain detail, particles) and UI sprites/icons, all generated at runtime.
    /// No external art files are required by the vertical slice.
    /// </summary>
    public static class TextureFactory
    {
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();

        static Texture2D NewTex(int w, int h, bool linear = false, bool mips = true, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mips, linear)
            {
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            return t;
        }

        // ------------------------------------------------------------------ particles

        public static Texture2D SoftCircle()
        {
            if (Cache.TryGetValue("soft", out var t)) return t;
            const int s = 64;
            t = NewTex(s, s, false, true, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a);
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px);
            t.Apply();
            Cache["soft"] = t;
            return t;
        }

        public static Texture2D Sparkle()
        {
            if (Cache.TryGetValue("sparkle", out var t)) return t;
            const int s = 64;
            t = NewTex(s, s, false, true, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Clamp01(1f - r * 3.2f);
                float star = Mathf.Clamp01(1f - Mathf.Abs(dx) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(dy)) +
                             Mathf.Clamp01(1f - Mathf.Abs(dy) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(dx));
                float a = Mathf.Clamp01(core * core + star * 0.9f) * Mathf.Clamp01(1f - r);
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px);
            t.Apply();
            Cache["sparkle"] = t;
            return t;
        }

        /// <summary>Leaf-shaped particle sprite.</summary>
        public static Texture2D LeafParticle()
        {
            if (Cache.TryGetValue("leafp", out var t)) return t;
            const int s = 64;
            t = NewTex(s, s, false, true, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f;
                float w = 0.55f * (1f - v * v);
                float d = Mathf.Abs(u) - w;
                float a = Mathf.Clamp01(-d * 20f);
                float vein = Mathf.Clamp01(1f - Mathf.Abs(u) * 30f) * 0.25f;
                byte g = (byte)(255 * (1f - vein));
                px[y * s + x] = new Color32(g, g, g, (byte)(a * 255));
            }
            t.SetPixels32(px);
            t.Apply();
            Cache["leafp"] = t;
            return t;
        }

        // ------------------------------------------------------------------ surfaces

        /// <summary>
        /// Painted Voronoi cobblestones (sRGB albedo, tile in world space): varied warm/cool stones with a lit
        /// upper-left bevel and shaded lower-right edge, speckles, and moss growing in parts of the mortar.
        /// </summary>
        public static Texture2D Cobblestone()
        {
            if (Cache.TryGetValue("cobble", out var t)) return t;
            const int s = 512;
            t = NewTex(s, s);
            var rng = new Rng(4242);
            const int cells = 11;
            var pts = new Vector2[cells * cells];
            var tints = new Color[cells * cells];
            Color[] palette =
            {
                ColorUtil.Hex("#D8C6A6"), ColorUtil.Hex("#C9B495"), ColorUtil.Hex("#E2D3B6"), ColorUtil.Hex("#BBA88E"),
                ColorUtil.Hex("#CDBB9C"), ColorUtil.Hex("#B4AA9C"), ColorUtil.Hex("#D9BFA3"), ColorUtil.Hex("#A9A39A")
            };
            for (int i = 0; i < pts.Length; i++)
            {
                int cx = i % cells, cy = i / cells;
                pts[i] = new Vector2((cx + 0.2f + rng.Value * 0.6f) / cells, (cy + 0.2f + rng.Value * 0.6f) / cells);
                tints[i] = rng.Vary(palette[rng.Range(0, palette.Length)], 0.05f);
            }
            var px = new Color[s * s];
            Color mortar = ColorUtil.Hex("#6E5E4E"), moss = ColorUtil.Hex("#5E8A3A");
            Vector2 light = new Vector2(-0.6f, 0.8f).normalized;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / s, (y + 0.5f) / s);
                float d1 = 9, d2 = 9; int best = 0; Vector2 bestQ = Vector2.zero;
                int pcx = Mathf.FloorToInt(p.x * cells), pcy = Mathf.FloorToInt(p.y * cells);
                for (int ox = -2; ox <= 2; ox++)
                for (int oy = -2; oy <= 2; oy++)
                {
                    int ncx = pcx + ox, ncy = pcy + oy;
                    int wx = ((ncx % cells) + cells) % cells, wy = ((ncy % cells) + cells) % cells;
                    int i = wy * cells + wx;
                    Vector2 q = pts[i] + new Vector2(ncx - wx, ncy - wy) / cells;
                    float d = (q - p).sqrMagnitude;
                    if (d < d1) { d2 = d1; d1 = d; best = i; bestQ = q; }
                    else if (d < d2) d2 = d;
                }
                float edge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);
                float stone = MathUtil.Smooth(0.004f, 0.016f, edge);
                float rim = 1f - MathUtil.Smooth(0.01f, 0.05f, edge);          // near the stone's edge
                Vector2 off = (p - bestQ).normalized;
                float bevel = Vector2.Dot(-off, light) * rim;                  // lit upper-left, shaded lower-right
                float dome = MathUtil.Smooth(0.0f, 0.09f, edge);
                float grain = (TileablePerlin(p.x, p.y, 48) - 0.5f) * 0.12f + (TileablePerlin(p.x, p.y, 13) - 0.5f) * 0.1f;
                Color c = tints[best] * (0.84f + 0.16f * dome + 0.16f * bevel) + new Color(grain, grain, grain, 0);
                float mossy = Mathf.Clamp01((TileablePerlin(p.x, p.y, 4) - 0.52f) * 5f);
                Color gap = Color.Lerp(mortar, moss, mossy);
                px[y * s + x] = Color.Lerp(gap, c, stone);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["cobble"] = t;
            return t;
        }

        /// <summary>
        /// Painted ground detail for grass / dirt: soft mottling plus short brush dabs, greyscale around 1.0 so
        /// it can tint vertex colours.
        /// </summary>
        public static Texture2D GroundDetail()
        {
            if (Cache.TryGetValue("ground", out var t)) return t;
            const int s = 512;
            t = NewTex(s, s);
            var buf = new float[s * s];
            var rng = new Rng(77);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (float)x / s, v = (float)y / s;
                float n = TileablePerlin(u, v, 5) * 0.55f + TileablePerlin(u, v, 14) * 0.3f + TileablePerlin(u, v, 40) * 0.15f;
                buf[y * s + x] = 0.86f + n * 0.24f;
            }
            // Clumps of short, mostly upright grass strokes (lighter tips, darker roots).
            for (int i = 0; i < 5200; i++)
            {
                float cx = rng.Range(0f, s), cy = rng.Range(0f, s);
                float ang = Mathf.PI * 0.5f + rng.Range(-0.6f, 0.6f);
                float len = rng.Range(5f, 13f), wid = rng.Range(1.2f, 2.4f);
                float k = rng.Range(0.8f, 1.22f);
                Stroke(buf, s, cx, cy, ang, len, wid, k, 0.65f);
            }
            var px = new Color[s * s];
            for (int i = 0; i < px.Length; i++) { float k = buf[i]; px[i] = new Color(k, k, k, 1); }
            t.SetPixels(px);
            t.Apply();
            Cache["ground"] = t;
            return t;
        }

        /// <summary>Blends one soft elongated brush dab into a tileable greyscale buffer.</summary>
        static void Stroke(float[] buf, int s, float cx, float cy, float angle, float length, float width, float value, float opacity)
        {
            float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
            int r = Mathf.CeilToInt(length * 0.5f + width);
            for (int oy = -r; oy <= r; oy++)
            for (int ox = -r; ox <= r; ox++)
            {
                float along = ox * ca + oy * sa;
                float across = -ox * sa + oy * ca;
                float a = 1f - Mathf.Abs(along) / (length * 0.5f);
                float b = 1f - Mathf.Abs(across) / width;
                if (a <= 0f || b <= 0f) continue;
                float w = Mathf.Clamp01(a * 1.6f) * b * b * opacity;
                // Tips (positive "along") a touch brighter, like light catching blades.
                float v = value * (1f + along / length * 0.12f);
                int x = ((Mathf.FloorToInt(cx) + ox) % s + s) % s;
                int y = ((Mathf.FloorToInt(cy) + oy) % s + s) % s;
                int i = y * s + x;
                buf[i] = Mathf.Lerp(buf[i], v, w);
            }
        }

        /// <summary>
        /// Global painterly variation texture (linear, tileable): R = large brush dabs, G = small strokes,
        /// B = broad warm/cool hue zones. Sampled in world space by the Toon shader.
        /// </summary>
        public static Texture2D PaintNoise()
        {
            if (Cache.TryGetValue("paint", out var t)) return t;
            const int s = 256;
            t = NewTex(s, s, true);
            var r = new float[s * s];
            var g = new float[s * s];
            for (int i = 0; i < r.Length; i++) { r[i] = 0.5f; g[i] = 0.5f; }
            var rng = new Rng(1312);
            for (int i = 0; i < 900; i++)
                Stroke(r, s, rng.Range(0f, s), rng.Range(0f, s), rng.Range(0f, Mathf.PI), rng.Range(14f, 34f), rng.Range(5f, 11f), rng.Range(0.18f, 0.82f), 0.75f);
            for (int i = 0; i < 2600; i++)
                Stroke(g, s, rng.Range(0f, s), rng.Range(0f, s), rng.Range(0f, Mathf.PI), rng.Range(5f, 12f), rng.Range(1.5f, 3.5f), rng.Range(0.2f, 0.8f), 0.8f);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (float)x / s, v = (float)y / s;
                float hue = TileablePerlin(u, v, 3) * 0.7f + TileablePerlin(u, v, 7) * 0.3f;
                int i = y * s + x;
                px[i] = new Color(r[i], g[i], Mathf.Clamp01((hue - 0.5f) * 1.8f + 0.5f), 1f);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["paint"] = t;
            return t;
        }

        /// <summary>
        /// A rounded clump of small leaves with alpha (white, value-shaded) for alpha-clipped foliage cards.
        /// Tinted by vertex colour so every tree/bush keeps its own palette.
        /// </summary>
        public static Texture2D LeafClump(int variant = 0)
        {
            string key = "leafclump" + variant;
            if (Cache.TryGetValue(key, out var t)) return t;
            const int s = 128;
            t = NewTex(s, s, false, true, TextureWrapMode.Clamp);
            var col = new float[s * s];
            var alpha = new float[s * s];
            var rng = new Rng(611 + variant * 17);
            int leaves = 70;
            for (int n = 0; n < leaves; n++)
            {
                // Leaves cluster inside a soft circle; ones near the top are brighter (sun side).
                float ang = rng.Range(0f, Mathf.PI * 2f);
                float rad = Mathf.Sqrt(rng.Value) * 0.4f;
                float cx = 0.5f + Mathf.Cos(ang) * rad, cy = 0.5f + Mathf.Sin(ang) * rad;
                float la = ang + rng.Range(-0.7f, 0.7f);
                float len = rng.Range(0.09f, 0.15f), wid = len * rng.Range(0.38f, 0.5f);
                float shade = Mathf.Lerp(0.62f, 1.05f, cy) * rng.Range(0.88f, 1.08f);
                float ca = Mathf.Cos(la), sa = Mathf.Sin(la);
                int x0 = Mathf.FloorToInt((cx - len) * s), x1 = Mathf.CeilToInt((cx + len) * s);
                int y0 = Mathf.FloorToInt((cy - len) * s), y1 = Mathf.CeilToInt((cy + len) * s);
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(s, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(s, x1); x++)
                {
                    float dx = (x + 0.5f) / s - cx, dy = (y + 0.5f) / s - cy;
                    float along = (dx * ca + dy * sa) / (len * 0.5f);
                    float across = (-dx * sa + dy * ca) / (wid * 0.5f);
                    // Leaf: an ellipse pinched at the tip.
                    float w = 1f - (along * along + across * across / Mathf.Max(0.15f, 1f - Mathf.Max(0, along) * 0.6f));
                    if (w <= 0f) continue;
                    float a = Mathf.Clamp01(w * 6f);
                    int i = y * s + x;
                    float vein = Mathf.Clamp01(1f - Mathf.Abs(across) * 7f) * 0.08f;
                    float edgeDark = Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(w * 3f));
                    float c = shade * edgeDark + vein;
                    if (a >= alpha[i]) { col[i] = c; alpha[i] = a; }
                    else col[i] = Mathf.Lerp(col[i], c, a * 0.5f);
                }
            }
            var px = new Color[s * s];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(col[i], col[i], col[i], alpha[i]);
            t.SetPixels(px);
            t.Apply();
            Cache[key] = t;
            return t;
        }

        // ------------------------------------------------------------------ painted rock and plaster

        /// <summary>
        /// Painted rock (sRGB greyscale around 1, tileable): wavy strata, a network of dark cracks with lit upper
        /// edges, and chunky brush dabs. Used triplanar on cliffs, boulders, ruins and the distant isles.
        /// </summary>
        public static Texture2D PaintedRock()
        {
            if (Cache.TryGetValue("rock", out var t)) return t;
            const int s = 512;
            var buf = new float[s * s];
            var rng = new Rng(9137);
            const int cells = 7;
            var pts = new Vector2[cells * cells];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new Vector2((i % cells + 0.15f + rng.Value * 0.7f) / cells, (i / cells + 0.15f + rng.Value * 0.7f) / cells);
            var tone = new float[cells * cells];
            for (int i = 0; i < tone.Length; i++) tone[i] = rng.Range(0.88f, 1.08f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                // Strata: horizontal bands, warped.
                float warp = TileablePerlin(u, v, 4) * 0.08f;
                float band = Mathf.Sin((v + warp) * Mathf.PI * 2f * 9f);
                float strata = 0.94f + band * 0.05f + (TileablePerlin(u, v, 22) - 0.5f) * 0.1f;
                // Voronoi blocks + cracks.
                float d1 = 9, d2 = 9; int best = 0; Vector2 bq = Vector2.zero;
                int pcx = Mathf.FloorToInt(u * cells), pcy = Mathf.FloorToInt(v * cells);
                for (int ox = -2; ox <= 2; ox++)
                for (int oy = -2; oy <= 2; oy++)
                {
                    int ncx = pcx + ox, ncy = pcy + oy;
                    int wx = ((ncx % cells) + cells) % cells, wy = ((ncy % cells) + cells) % cells;
                    int i = wy * cells + wx;
                    Vector2 q = pts[i] + new Vector2(ncx - wx, ncy - wy) / cells;
                    float d = (q - new Vector2(u, v)).sqrMagnitude;
                    if (d < d1) { d2 = d1; d1 = d; best = i; bq = q; }
                    else if (d < d2) d2 = d;
                }
                float edge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);
                float crack = MathUtil.Smooth(0.012f, 0.0f, edge + (TileablePerlin(u, v, 30) - 0.5f) * 0.01f);
                float lit = MathUtil.Smooth(0.03f, 0.012f, edge) * Mathf.Clamp01((v - bq.y) * 40f + 0.5f) * 0.12f; // upper lip of each block catches light
                buf[y * s + x] = strata * tone[best] - crack * 0.38f + lit;
            }
            for (int i = 0; i < 2600; i++)
                Stroke(buf, s, rng.Range(0f, s), rng.Range(0f, s), rng.Range(-0.4f, 0.4f), rng.Range(10f, 30f), rng.Range(3f, 7f), rng.Range(0.82f, 1.1f), 0.35f);
            t = NewTex(s, s);
            var px = new Color[s * s];
            for (int i = 0; i < px.Length; i++) { float k = buf[i]; px[i] = new Color(k, k * 0.99f, k * 0.97f, 1); }
            t.SetPixels(px);
            t.Apply();
            Cache["rock"] = t;
            return t;
        }

        /// <summary>Hand-plastered wall (sRGB greyscale around 1, tileable): soft trowel strokes and a few hairline cracks.</summary>
        public static Texture2D Plaster()
        {
            if (Cache.TryGetValue("plaster", out var t)) return t;
            const int s = 256;
            var buf = new float[s * s];
            var rng = new Rng(4401);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                buf[y * s + x] = 0.97f + (TileablePerlin(u, v, 6) - 0.5f) * 0.08f + (TileablePerlin(u, v, 24) - 0.5f) * 0.05f;
            }
            for (int i = 0; i < 700; i++)
                Stroke(buf, s, rng.Range(0f, s), rng.Range(0f, s), rng.Range(-0.5f, 0.5f) + (rng.Chance(0.5f) ? 0f : Mathf.PI * 0.5f), rng.Range(16f, 40f), rng.Range(5f, 10f), rng.Range(0.92f, 1.05f), 0.4f);
            for (int c = 0; c < 6; c++)
            {
                float cx = rng.Range(0f, s), cy = rng.Range(0f, s), a = rng.Range(0f, Mathf.PI * 2f);
                for (int k = 0; k < 40; k++)
                {
                    a += rng.Range(-0.5f, 0.5f);
                    cx += Mathf.Cos(a) * 1.5f; cy += Mathf.Sin(a) * 1.5f;
                    int ix = ((Mathf.FloorToInt(cx) % s) + s) % s, iy = ((Mathf.FloorToInt(cy) % s) + s) % s;
                    buf[iy * s + ix] *= 0.82f;
                }
            }
            t = NewTex(s, s);
            var px = new Color[s * s];
            for (int i = 0; i < px.Length; i++) { float k = buf[i]; px[i] = new Color(k, k, k, 1); }
            t.SetPixels(px);
            t.Apply();
            Cache["plaster"] = t;
            return t;
        }

        // ------------------------------------------------------------------ creature detail

        /// <summary>
        /// Tileable overlapping dragon scales (linear). R = height (dome per scale, 0 at the edges), G/B = packed
        /// normal (x, y), A = a random value per scale for colour variation. Upper rows overlap lower ones, so the
        /// rounded free edges face down; the Toon shader samples it triplanar on the rest pose.
        /// </summary>
        public static Texture2D DragonScales()
        {
            if (Cache.TryGetValue("scales", out var t)) return t;
            const int s = 256, cols = 8, rows = 9;
            float cw = s / (float)cols, rh = s / (float)rows;
            var height = new float[s * s];
            var rand = new float[s * s];
            var rng = new Rng(2718);
            var rv = new float[cols * rows];
            for (int i = 0; i < rv.Length; i++) rv[i] = rng.Value;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int ry = Mathf.FloorToInt(y / rh);
                float hgt = 0f, rnd = 0.5f;
                for (int dr = -1; dr <= 1; dr++)
                {
                    int r = ry + dr;
                    int rw = ((r % rows) + rows) % rows;
                    float cy = (r + 0.5f) * rh;
                    float off = (rw % 2) * 0.5f;
                    int cx0 = Mathf.FloorToInt(x / cw - off);
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        int c = cx0 + dc;
                        float ccx = (c + 0.5f + off) * cw;
                        float dx = x + 0.5f - ccx;
                        float dy = y + 0.5f - cy;
                        float d = Mathf.Sqrt(Mathf.Pow(dx / (0.62f * cw), 2f) + Mathf.Pow((dy - 0.28f * rh) / (0.92f * rh), 2f));
                        if (d >= 1f) continue;
                        hgt = Mathf.Pow(1f - d * d, 0.6f) * Mathf.Lerp(0.75f, 1f, MathUtil.Smooth(0.6f, -0.4f, (dy - 0.28f * rh) / (0.92f * rh)));
                        int cw2 = ((c % cols) + cols) % cols;
                        rnd = rv[rw * cols + cw2];
                    }
                }
                height[y * s + x] = hgt;
                rand[y * s + x] = rnd;
            }
            t = NewTex(s, s, true);
            var px = new Color[s * s];
            float H(int x, int y) => height[(((y % s) + s) % s) * s + ((x % s) + s) % s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float nx = (H(x - 1, y) - H(x + 1, y)) * 2.2f;
                float ny = (H(x, y - 1) - H(x, y + 1)) * 2.2f;
                px[y * s + x] = new Color(height[y * s + x], Mathf.Clamp01(nx * 0.5f + 0.5f), Mathf.Clamp01(ny * 0.5f + 0.5f), rand[y * s + x]);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["scales"] = t;
            return t;
        }

        /// <summary>
        /// Big glossy cartoon eye (sRGB): a large iris with a dark limbal ring, a warm inner glow, radial fibres and
        /// a soft lid shadow, a big round pupil, and two baked catchlights. Planar-mapped onto the front of the eye.
        /// </summary>
        public static Texture2D DragonIris(Color iris, string key)
        {
            key = "iris_" + key;
            if (Cache.TryGetValue(key, out var t)) return t;
            const int s = 256;
            t = NewTex(s, s, false, true, TextureWrapMode.Clamp);
            var px = new Color[s * s];
            Color outer = Color.Lerp(iris, Color.black, 0.62f);
            Color mid = iris;
            Color inner = Color.Lerp(Color.Lerp(iris, ColorUtil.Hex("#FFE27A"), 0.45f), Color.white, 0.15f);
            Color pupil = ColorUtil.Hex("#0B0710");
            Color sclera = ColorUtil.Hex("#F7F4EE");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s - 0.5f, v = (y + 0.5f) / s - 0.5f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u);
                Color c;
                const float irisR = 0.43f, pupilR = 0.2f;
                if (r > irisR)
                {
                    c = Color.Lerp(sclera, ColorUtil.Hex("#C9C2D6"), MathUtil.Smooth(irisR, 0.5f, r));
                }
                else
                {
                    float k = r / irisR;
                    c = k < 0.62f ? Color.Lerp(inner, mid, MathUtil.Smooth(0.42f, 0.62f, k)) : Color.Lerp(mid, outer, MathUtil.Smooth(0.7f, 1f, k));
                    float fibre = 0.9f + 0.1f * Mathf.Sin(a * 46f + Mathf.Sin(a * 7f) * 2f) * Mathf.Sin(a * 23f + 1.3f);
                    c *= fibre;
                    c = Color.Lerp(c, outer, MathUtil.Smooth(0.0f, 0.42f, v) * 0.5f);            // lid shadow at the top
                    c = Color.Lerp(c, outer, MathUtil.Smooth(irisR - 0.03f, irisR, r));           // crisp rim
                    float pr = pupilR * (1f + 0.04f * Mathf.Sin(a * 3f));
                    c = Color.Lerp(c, pupil, MathUtil.Smooth(pr + 0.012f, pr - 0.004f, r));
                }
                // Catchlights: a big one up-left, a small one down-right, and a soft sheen.
                float h1 = MathUtil.Smooth(0.085f, 0.07f, new Vector2(u + 0.11f, v - 0.12f).magnitude);
                float h2 = MathUtil.Smooth(0.04f, 0.03f, new Vector2(u - 0.12f, v + 0.1f).magnitude);
                float sheen = MathUtil.Smooth(0.2f, 0.0f, new Vector2(u + 0.05f, v - 0.18f).magnitude) * 0.18f;
                c = Color.Lerp(c, Color.white, Mathf.Max(Mathf.Max(h1, h2 * 0.95f), sheen));
                c.a = 1f;
                px[y * s + x] = c;
            }
            t.SetPixels(px);
            t.Apply();
            Cache[key] = t;
            return t;
        }

        /// <summary>One leaf blade with a midrib, side veins and lighter rims (sRGB, alpha cut-out, tinted by vertex colour).</summary>
        public static Texture2D LeafBlade()
        {
            if (Cache.TryGetValue("leafblade", out var t)) return t;
            const int w = 128, h = 256;
            t = NewTex(w, h, false, true, TextureWrapMode.Clamp);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h;
                // Pointed oval, widest a little below the middle, with gentle serrations.
                float half = Mathf.Sin(Mathf.Pow(v, 0.85f) * Mathf.PI) * 0.92f * (1f - v * 0.15f);
                half *= 1f + 0.035f * Mathf.Sin(v * 60f);
                float edge = half - Mathf.Abs(u);
                float alpha = Mathf.Clamp01(edge * 40f) * MathUtil.Smooth(0.0f, 0.03f, v);
                float midrib = MathUtil.Smooth(0.06f, 0.0f, Mathf.Abs(u)) * MathUtil.Smooth(0.95f, 0.6f, v);
                float side = Mathf.Abs(Mathf.Sin((v - Mathf.Abs(u) * 0.55f) * 30f));
                float vein = MathUtil.Smooth(0.08f, 0.0f, side) * MathUtil.Smooth(0.02f, 0.2f, Mathf.Abs(u)) * 0.6f;
                float rim = MathUtil.Smooth(0.12f, 0.0f, edge);
                float k = 0.86f + 0.12f * (1f - Mathf.Abs(u)) + midrib * 0.22f + vein * 0.14f - rim * 0.1f;
                px[y * w + x] = new Color(k, k, k * 0.96f, alpha);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["leafblade"] = t;
            return t;
        }

        /// <summary>
        /// Wing membrane panel (sRGB multiplier): U runs across one panel between two wing fingers, V from the
        /// elbow (0) to the trailing edge (1). Bony finger edges, a branching vein network, and a darker hem.
        /// </summary>
        public static Texture2D WingMembrane()
        {
            if (Cache.TryGetValue("wingmem", out var t)) return t;
            const int s = 256;
            t = NewTex(s, s, false, true, TextureWrapMode.Clamp);
            var px = new Color[s * s];
            var rng = new Rng(55);
            var veins = new List<(Vector2 a, Vector2 b, float w)>();
            for (int i = 0; i < 5; i++)
            {
                float u0 = 0.18f + i * 0.16f + rng.Range(-0.03f, 0.03f);
                Vector2 a = new Vector2(Mathf.Lerp(0.5f, u0, 0.3f), 0.05f), b = new Vector2(u0 + rng.Range(-0.05f, 0.05f), 0.98f);
                veins.Add((a, b, 0.012f));
                for (int k = 0; k < 3; k++)
                {
                    float tt = rng.Range(0.35f, 0.85f);
                    Vector2 p = Vector2.Lerp(a, b, tt);
                    veins.Add((p, p + new Vector2(rng.Range(-0.12f, 0.12f), rng.Range(0.1f, 0.22f)), 0.006f));
                }
            }
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / s, (y + 0.5f) / s);
                float vein = 0f;
                foreach (var vn in veins)
                {
                    float d = SdSegment(p, vn.a, vn.b, vn.w);
                    vein = Mathf.Max(vein, MathUtil.Smooth(0.006f, -0.002f, d));
                }
                float bone = MathUtil.Smooth(0.05f, 0.0f, Mathf.Min(p.x, 1f - p.x));
                float hem = MathUtil.Smooth(0.9f, 0.99f, p.y);
                float cells = TileablePerlin(p.x, p.y, 9) * 0.08f;
                float k = 0.95f + cells - vein * 0.2f - bone * 0.15f - hem * 0.18f;
                px[y * s + x] = new Color(k, k * (1f - vein * 0.06f), k * (1f - vein * 0.08f), 1f);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["wingmem"] = t;
            return t;
        }

        /// <summary>Soft vertical light-shaft sprite (bright core, feathered sides, fading towards the bottom).</summary>
        public static Texture2D LightShaft()
        {
            if (Cache.TryGetValue("shaft", out var t)) return t;
            const int w = 64, h = 256;
            t = NewTex(w, h, false, true, TextureWrapMode.Clamp);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h;
                float side = Mathf.Clamp01(1f - u * u);
                side *= side;
                float streak = 0.75f + 0.25f * Mathf.Sin(u * 9f + 1.3f) * Mathf.Sin(u * 23f);
                float fade = MathUtil.Smooth(0f, 0.25f, v) * MathUtil.Smooth(1f, 0.7f, v);
                byte a = (byte)(Mathf.Clamp01(side * streak * fade) * 255);
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
            t.SetPixels32(px);
            t.Apply();
            Cache["shaft"] = t;
            return t;
        }

        static float TileablePerlin(float u, float v, float freq)
        {
            // Blend four samples so the texture tiles seamlessly.
            float a = Mathf.PerlinNoise(u * freq, v * freq);
            float b = Mathf.PerlinNoise((u - 1) * freq, v * freq);
            float c = Mathf.PerlinNoise(u * freq, (v - 1) * freq);
            float d = Mathf.PerlinNoise((u - 1) * freq, (v - 1) * freq);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        /// <summary>Greyscale roof tile rows (tinted by material/vertex colour).</summary>
        public static Texture2D RoofTiles()
        {
            if (Cache.TryGetValue("roof", out var t)) return t;
            const int s = 256;
            t = NewTex(s, s);
            var px = new Color[s * s];
            const int rows = 8, cols = 6;
            var rng = new Rng(9);
            var shade = new float[rows * cols * 2];
            for (int i = 0; i < shade.Length; i++) shade[i] = rng.Range(0.88f, 1.06f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float v = (float)y / s * rows;
                int row = Mathf.FloorToInt(v);
                float fv = v - row;
                float u = (float)x / s * cols + (row % 2) * 0.5f;
                int col = Mathf.FloorToInt(u);
                float fu = u - col;
                float scallop = Mathf.Sqrt(Mathf.Max(0, 1f - Mathf.Pow((fu - 0.5f) * 2f, 2f))) * 0.35f;
                float bottomEdge = fv < scallop ? 0.55f : 1f;
                float grad = Mathf.Lerp(0.78f, 1.08f, fv);
                float sideEdge = MathUtil.Smooth(0f, 0.08f, Mathf.Min(fu, 1f - fu));
                float k = bottomEdge * grad * Mathf.Lerp(0.8f, 1f, sideEdge) * shade[(row * cols + ((col % cols) + cols) % cols) % shade.Length];
                px[y * s + x] = new Color(k, k, k, 1);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["roof"] = t;
            return t;
        }

        /// <summary>Greyscale stone bricks for walls / bases.</summary>
        public static Texture2D StoneBricks()
        {
            if (Cache.TryGetValue("bricks", out var t)) return t;
            const int s = 256;
            t = NewTex(s, s);
            var px = new Color[s * s];
            var rng = new Rng(31);
            const int rows = 6, cols = 4;
            var shade = new float[rows * cols];
            for (int i = 0; i < shade.Length; i++) shade[i] = rng.Range(0.82f, 1.05f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float v = (float)y / s * rows;
                int row = Mathf.FloorToInt(v);
                float fv = v - row;
                float u = (float)x / s * cols + (row % 2) * 0.5f;
                int col = Mathf.FloorToInt(u);
                float fu = u - col;
                float e = Mathf.Min(Mathf.Min(fu, 1 - fu) * 2.2f, Mathf.Min(fv, 1 - fv));
                float mortar = MathUtil.Smooth(0.03f, 0.09f, e);
                float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.1f;
                float k = Mathf.Lerp(0.55f, shade[(row * cols + ((col % cols) + cols) % cols) % shade.Length] + n, mortar);
                px[y * s + x] = new Color(k, k, k, 1);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["bricks"] = t;
            return t;
        }

        /// <summary>Greyscale planks for doors, bridges, fences.</summary>
        public static Texture2D WoodPlanks()
        {
            if (Cache.TryGetValue("wood", out var t)) return t;
            const int s = 128;
            t = NewTex(s, s);
            var px = new Color[s * s];
            const int planks = 4;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (float)x / s * planks;
                int p = Mathf.FloorToInt(u);
                float fu = u - p;
                float gap = MathUtil.Smooth(0.0f, 0.06f, Mathf.Min(fu, 1 - fu));
                float grain = Mathf.PerlinNoise(x * 0.05f + p * 7.1f, y * 0.6f) * 0.18f;
                float k = Mathf.Lerp(0.5f, 0.9f + grain - p % 2 * 0.05f, gap);
                px[y * s + x] = new Color(k, k, k, 1);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["wood"] = t;
            return t;
        }

        // ------------------------------------------------------------------ UI sprites

        /// <summary>9-sliceable rounded panel: vertical gradient fill + border + inner highlight.</summary>
        public static Sprite Panel(string key, Color top, Color bottom, Color border, int radius = 18, int borderWidth = 3, Color? innerLine = null)
        {
            if (SpriteCache.TryGetValue(key, out var sp)) return sp;
            int size = radius * 2 + 8;
            var t = NewTex(size, size, false, false, TextureWrapMode.Clamp);
            var px = new Color[size * size];
            Color inner = innerLine ?? new Color(1, 1, 1, 0.12f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = RoundedRectSdf(x + 0.5f, y + 0.5f, size, size, radius);
                float fill = Mathf.Clamp01(0.5f - d);
                float v = (float)y / (size - 1);
                Color c = Color.Lerp(bottom, top, v);
                float borderMask = Mathf.Clamp01(d + borderWidth + 0.5f);
                c = Color.Lerp(c, border, borderMask);
                float innerMask = Mathf.Clamp01(1f - Mathf.Abs(d + borderWidth + 1.5f));
                c = Color.Lerp(c, new Color(inner.r, inner.g, inner.b, 1), innerMask * inner.a);
                c.a *= fill;
                px[y * size + x] = c;
            }
            t.SetPixels(px);
            t.Apply();
            int b = radius + 2;
            sp = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sp.name = key;
            SpriteCache[key] = sp;
            return sp;
        }

        static float RoundedRectSdf(float x, float y, float w, float h, float r)
        {
            float cx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r - 1);
            float cy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r - 1);
            float ox = Mathf.Max(cx, 0), oy = Mathf.Max(cy, 0);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(cx, cy), 0) - r;
        }

        public static Sprite Circle(string key, Color fill, Color border, int size = 128, int borderWidth = 6)
        {
            if (SpriteCache.TryGetValue(key, out var sp)) return sp;
            var t = NewTex(size, size, false, false, TextureWrapMode.Clamp);
            var px = new Color[size * size];
            float r = size * 0.5f - 1;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                float a = Mathf.Clamp01(0.5f - d);
                float bm = Mathf.Clamp01(d + borderWidth + 0.5f);
                Color c = Color.Lerp(fill, border, bm);
                c.a *= a;
                px[y * size + x] = c;
            }
            t.SetPixels(px);
            t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
            sp.name = key;
            SpriteCache[key] = sp;
            return sp;
        }

        /// <summary>Plain white sprite for bars and fills (uses Image.Type.Filled).</summary>
        public static Sprite White()
        {
            if (SpriteCache.TryGetValue("white", out var sp)) return sp;
            var t = NewTex(4, 4, false, false, TextureWrapMode.Clamp);
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            t.SetPixels(px); t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100);
            SpriteCache["white"] = sp;
            return sp;
        }

        /// <summary>Rounded bar fill with a glossy highlight band (9-sliced).</summary>
        public static Sprite BarFill()
        {
            if (SpriteCache.TryGetValue("barfill", out var sp)) return sp;
            const int w = 32, h = 24, r = 9;
            var t = NewTex(w, h, false, false, TextureWrapMode.Clamp);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = RoundedRectSdf(x + 0.5f, y + 0.5f, w, h, r);
                float a = Mathf.Clamp01(0.5f - d);
                float v = (float)y / (h - 1);
                float k = Mathf.Lerp(0.72f, 1.0f, v) + (v > 0.55f && v < 0.8f ? 0.18f : 0f);
                px[y * w + x] = new Color(Mathf.Min(k, 1), Mathf.Min(k, 1), Mathf.Min(k, 1), a);
            }
            t.SetPixels(px); t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
            SpriteCache["barfill"] = sp;
            return sp;
        }

        // ------------------------------------------------------------------ icon painter (SDF based)

        public delegate float Sdf(Vector2 p);

        public static float SdCircle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        public static float SdEllipse(Vector2 p, Vector2 c, Vector2 r)
        {
            Vector2 q = new Vector2((p.x - c.x) / r.x, (p.y - c.y) / r.y);
            float k = q.magnitude;
            return (k - 1f) * Mathf.Min(r.x, r.y);
        }

        public static float SdSegment(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        public static float SdPolygon(Vector2 p, Vector2[] v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s *= -1f;
            }
            return s * Mathf.Sqrt(d);
        }

        public static float SdBox(Vector2 p, Vector2 c, Vector2 half, float round = 0f)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - round;
        }

        /// <summary>
        /// Paints an icon in a 0..1 coordinate space: dark outline, vertical gradient fill, soft top highlight,
        /// plus optional detail layers drawn on top.
        /// </summary>
        public static Sprite Icon(string key, Sdf shape, Color top, Color bottom, Action<Color[], int> details = null, int size = 128, float outline = 0.045f, Color? outlineColor = null)
        {
            if (SpriteCache.TryGetValue(key, out var sp)) return sp;
            var t = NewTex(size, size, false, true, TextureWrapMode.Clamp);
            var px = new Color[size * size];
            Color oc = outlineColor ?? new Color(0.12f, 0.08f, 0.1f, 1f);
            float aa = 1.5f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                float d = shape(p);
                float outer = Mathf.Clamp01(0.5f - (d - outline) / aa);
                float inner = Mathf.Clamp01(0.5f - d / aa);
                Color fill = Color.Lerp(bottom, top, p.y);
                // Highlight: brighter near the top-left of the shape interior.
                float hl = Mathf.Clamp01(-d * 6f) * Mathf.Clamp01((p.y - 0.45f) * 2f) * 0.25f;
                fill = Color.Lerp(fill, Color.white, hl);
                Color c = Color.Lerp(oc, fill, inner);
                c.a = outer;
                px[y * size + x] = c;
            }
            details?.Invoke(px, size);
            t.SetPixels(px);
            t.Apply();
            sp = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
            sp.name = key;
            SpriteCache[key] = sp;
            return sp;
        }

        /// <summary>Blends an SDF shape of a flat colour into an existing pixel buffer (icon detail layer).</summary>
        public static void PaintOver(Color[] px, int size, Sdf shape, Color color)
        {
            float aa = 1.5f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                float a = Mathf.Clamp01(0.5f - shape(p) / aa) * color.a;
                if (a <= 0) continue;
                int i = y * size + x;
                Color dst = px[i];
                Color rgb = Color.Lerp(dst, color, a);
                rgb.a = Mathf.Max(dst.a, a);
                px[i] = rgb;
            }
        }

        public static Sprite GetCachedSprite(string key) => SpriteCache.TryGetValue(key, out var s) ? s : null;
    }
}
