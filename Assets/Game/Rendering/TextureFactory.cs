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

        /// <summary>Voronoi cobblestones (sRGB albedo). Tile in world space.</summary>
        public static Texture2D Cobblestone()
        {
            if (Cache.TryGetValue("cobble", out var t)) return t;
            const int s = 512;
            t = NewTex(s, s);
            var rng = new Rng(4242);
            const int cells = 7;
            var pts = new Vector2[cells * cells];
            var tints = new Color[cells * cells];
            Color[] palette = { ColorUtil.Hex("#cdbfa5"), ColorUtil.Hex("#bfae94"), ColorUtil.Hex("#d8cbb2"), ColorUtil.Hex("#b5a48c"), ColorUtil.Hex("#c9b89a"), ColorUtil.Hex("#a99c8a") };
            for (int i = 0; i < pts.Length; i++)
            {
                int cx = i % cells, cy = i / cells;
                pts[i] = new Vector2((cx + 0.2f + rng.Value * 0.6f) / cells, (cy + 0.2f + rng.Value * 0.6f) / cells);
                tints[i] = rng.Vary(palette[rng.Range(0, palette.Length)], 0.06f);
            }
            var px = new Color[s * s];
            Color mortar = ColorUtil.Hex("#6f6355");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / s, (y + 0.5f) / s);
                float d1 = 9, d2 = 9; int best = 0;
                int pcx = Mathf.FloorToInt(p.x * cells), pcy = Mathf.FloorToInt(p.y * cells);
                for (int ox = -2; ox <= 2; ox++)
                for (int oy = -2; oy <= 2; oy++)
                {
                    int ncx = pcx + ox, ncy = pcy + oy;
                    int wx = ((ncx % cells) + cells) % cells, wy = ((ncy % cells) + cells) % cells;
                    int i = wy * cells + wx;
                    Vector2 q = pts[i] + new Vector2(ncx - wx, ncy - wy) / cells;
                    float d = (q - p).sqrMagnitude;
                    if (d < d1) { d2 = d1; d1 = d; best = i; }
                    else if (d < d2) d2 = d;
                }
                float edge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);
                float stone = MathUtil.Smooth(0.006f, 0.03f, edge);
                float bevel = MathUtil.Smooth(0.0f, 0.07f, edge);
                float grain = Mathf.PerlinNoise(p.x * 60f, p.y * 60f) * 0.12f - 0.06f;
                Color c = tints[best] * (0.82f + 0.22f * bevel) + new Color(grain, grain, grain, 0);
                px[y * s + x] = Color.Lerp(mortar, c, stone);
            }
            t.SetPixels(px);
            t.Apply();
            Cache["cobble"] = t;
            return t;
        }

        /// <summary>Soft mottled detail for grass / dirt (greyscale around 1.0 so it can tint vertex colours).</summary>
        public static Texture2D GroundDetail()
        {
            if (Cache.TryGetValue("ground", out var t)) return t;
            const int s = 256;
            t = NewTex(s, s);
            var px = new Color[s * s];
            var rng = new Rng(77);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (float)x / s, v = (float)y / s;
                float n = TileablePerlin(u, v, 6) * 0.6f + TileablePerlin(u, v, 18) * 0.4f;
                float k = 0.88f + n * 0.22f;
                px[y * s + x] = new Color(k, k, k, 1);
            }
            // Tiny blade speckles.
            for (int i = 0; i < 2600; i++)
            {
                int x = rng.Range(0, s), y = rng.Range(0, s);
                float k = rng.Range(1.02f, 1.12f);
                for (int j = 0; j < 3; j++)
                {
                    int yy = (y + j) % s;
                    px[yy * s + x] = new Color(k, k, k, 1);
                }
            }
            t.SetPixels(px);
            t.Apply();
            Cache["ground"] = t;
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
