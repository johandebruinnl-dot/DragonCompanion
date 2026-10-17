using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Ghost Isle: cosy-spooky twilight woods in violet and teal under calm moonlight. Spirit trees with
    /// glowing buds and hanging lanterns, glowing moonshrooms, spirit ferns, old stone arches with soft runes,
    /// stone lanterns along the paths, low mist and drifting spirit lights. Landmarks: Lantern Hollow, the Moonlit
    /// Pool, the Old Moon Arches and the Whisper Willow. Shimmering spirit-veil barriers and a ring of moon
    /// lanterns around the Veil Sanctum. No graves, no skulls.
    /// </summary>
    [IsleKit("Ghost")]
    [UnityEngine.Scripting.Preserve]
    public class GhostKit : IsleKit
    {
        static Color H(string s) => ColorUtil.Hex(s);

        static readonly Color MossA = H("#4E6A68"), MossB = H("#64807A"), Lavender = H("#7E7499"), Deep = H("#505A6C"),
            GlowMoss = H("#4E9A92"), Soil = H("#584E6C"), Stone = H("#9690B4"), Iron = H("#2C2840");

        // ------------------------------------------------------------------ palette

        public override Color Ground(IsleBuildContext ctx, Vector2 p, float h, int level, float slope, float rim)
        {
            float n = Noise.Fbm2(p.x * 0.1f, p.y * 0.1f, 3, 41f);
            Color c = Color.Lerp(MossA, MossB, MathUtil.Smooth(0.3f, 0.7f, n));
            // Lavender moss meadows and soft teal glow-moss patches.
            c = Color.Lerp(c, Lavender, Mathf.Clamp01((Noise.Fbm2(p.x * 0.04f - 7f, p.y * 0.04f + 3f, 3, 43f) - 0.55f) * 3f) * 0.55f);
            c = Color.Lerp(c, GlowMoss, Mathf.Clamp01((Noise.Fbm2(p.x * 0.09f + 11f, p.y * 0.09f - 4f, 2, 47f) - 0.64f) * 4f) * 0.5f);
            // Deeper twilight on the Heartland and the Sanctum.
            c = Color.Lerp(c, Deep, level * 0.12f);
            c = Color.Lerp(c, Soil, slope * 0.6f);
            c = Color.Lerp(c, H("#8A92B4"), MathUtil.Smooth(3f, 0f, rim) * 0.35f);
            return c;
        }

        public override Color CliffLip(IsleBuildContext ctx) => H("#56708A");
        public override Color[] Strata(IsleBuildContext ctx) => new[]
        {
            H("#7E7898"), H("#69628A"), H("#908AAE"), H("#5C5678"), H("#746E94"), H("#504A6A")
        };
        public override Material CliffMaterial(IsleBuildContext ctx) => MaterialLibrary.Toon("isle_cliff_ghost", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.09f, Outline = 0f, Paint = 1.1f, RampSmooth = 0.1f,
            Shade = new Color(0.58f, 0.58f, 0.84f), Rim = new Color(0.8f, 0.85f, 1f, 0.12f), Moss = H("#4F92A0").WithAlpha(0.4f)
        });
        public override Color PathCenter(IsleBuildContext ctx) => H("#BDB6D8");
        public override Color PathEdge(IsleBuildContext ctx) => H("#8C86B0");
        public override Color PlazaStone(IsleBuildContext ctx) => H("#D2CCE6");
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => (H("#3A5862"), H("#9EDCCB"));
        public override float GrassDensity => 0.85f;

        // ------------------------------------------------------------------ materials

        static Material StoneMat => MaterialLibrary.Toon("ghost_stone", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.45f, Outline = 0.5f, Paint = 0.9f, RampSmooth = 0.1f,
            Shade = new Color(0.58f, 0.58f, 0.84f), Rim = new Color(0.8f, 0.85f, 1f, 0.15f), Moss = H("#4F92A0").WithAlpha(0.45f)
        });
        static Material TreeMat => MaterialLibrary.Toon("ghost_tree", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.7f, Wind = 1f, Occluder = true, Paint = 0.9f, RampSmooth = 0.18f, Translucency = 0.15f,
            Shade = new Color(0.6f, 0.6f, 0.86f), Rim = new Color(0.8f, 0.9f, 1f, 0.2f)
        });
        static Material Plant => MaterialLibrary.Toon("ghost_plant", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.5f, Wind = 1f, Paint = 0.7f, RampSmooth = 0.2f, Translucency = 0.3f, DoubleSided = true,
            Shade = new Color(0.6f, 0.62f, 0.86f), Rim = new Color(0.7f, 1f, 0.95f, 0.2f)
        });
        static Material Vt => MaterialLibrary.VertexToon(0.8f);
        static Material Glow(string key, Color c, float k) => MaterialLibrary.Emissive("ghost_glow_" + key, c.Lighten(0.35f), c * k);
        static Material LanternGlass => Glow("lantern", H("#FFC45E"), 1.5f);
        static Material SpiritGlass => Glow("spirit", H("#66EEDC"), 1.35f);
        static Material LilacGlass => Glow("lilac", H("#B48CFF"), 1.35f);
        static Material ShroomMat(bool lilac) => MaterialLibrary.Toon(lilac ? "ghost_shroom_lilac" : "ghost_shroom_teal", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = (lilac ? H("#7A4EE8") : H("#23A8BC")) * 0.8f, Outline = 0.6f
        });

        // ------------------------------------------------------------------ meshes (shared between visits)

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = build();
            m = mb.VertexCount > 0 ? mb.ToMesh(key) : null;
            Meshes[key] = m;
            return m;
        }

        static void SoftenNormals(MeshBuilder mb, int start, Vector3 center, float amount)
        {
            for (int i = start; i < mb.VertexCount; i++)
            {
                Vector3 radial = mb.Vertices[i] - center;
                if (radial.sqrMagnitude < 1e-6f) continue;
                mb.Normals[i] = Vector3.Lerp(mb.Normals[i], radial.normalized, amount).normalized;
            }
        }

        static void Blob(MeshBuilder mb, Vector3 c, float r, Color lo, Color hi, int seed, float squash = 0.78f)
        {
            int start = mb.VertexCount;
            mb.Ellipsoid(c, new Vector3(r, r * squash, r), 8, 10, d => Color.Lerp(lo, hi, d.y * 0.5f + 0.5f),
                d => 1f + (Noise.Fbm3(d * 2.2f + Vector3.one * seed, 2, seed) - 0.5f) * 0.4f);
            SoftenNormals(mb, start, c - Vector3.up * r * 0.3f, 0.55f);
        }

        /// <summary>A small hanging lantern: frame into <paramref name="frame"/>, glass into <paramref name="glass"/> (top of the hook at <paramref name="hook"/>).</summary>
        static void HangingLantern(MeshBuilder frame, MeshBuilder glass, Vector3 hook, float drop, float s = 1f)
        {
            Vector3 top = hook - Vector3.up * drop;
            frame.Tube(new List<Vector3> { hook, top }, new List<float> { 0.012f * s, 0.012f * s }, 4, (t, a) => Iron, false, false);
            frame.Matrix = Matrix4x4.Translate(top);
            frame.Lathe(new List<Vector2> { new Vector2(0.001f, -0.1f * s), new Vector2(0.15f * s, -0.1f * s), new Vector2(0.13f * s, -0.07f * s), new Vector2(0.02f * s, 0f) }, 6, (t, u) => Iron);
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + Mathf.PI / 4f;
                frame.Box(new Vector3(Mathf.Cos(a) * 0.1f * s, -0.22f * s, Mathf.Sin(a) * 0.1f * s), new Vector3(0.022f, 0.24f, 0.022f) * s, Iron);
            }
            frame.Lathe(new List<Vector2> { new Vector2(0.001f, -0.36f * s), new Vector2(0.12f * s, -0.36f * s), new Vector2(0.1f * s, -0.33f * s) }, 6, (t, u) => Iron);
            frame.ResetMatrix();
            glass.Matrix = Matrix4x4.Translate(top);
            glass.Lathe(new List<Vector2> { new Vector2(0.06f * s, -0.34f * s), new Vector2(0.095f * s, -0.22f * s), new Vector2(0.07f * s, -0.11f * s) }, 6, (t, u) => Color.white);
            glass.ResetMatrix();
        }

        /// <summary>Spirit tree: curvy dark trunk, round lavender-blue canopy. Odd variants carry lanterns, even ones glowing buds.</summary>
        static (Mesh body, Mesh glow, bool lantern) SpiritTree(int v)
        {
            Mesh glow = null;
            bool lantern = v % 2 == 1;
            var body = Cached("ghost_tree_" + v, () =>
            {
                var rng = new Rng(v * 37 + 5);
                var mb = new MeshBuilder();
                var gl = new MeshBuilder();
                float h = 5.0f + (v % 3) * 0.9f;
                Color barkLo = H("#3E3452"), barkHi = H("#605486");
                Color leafLo = H("#4A4C88"), leafHi = H("#A8A0E2"), leafTeal = H("#5EC4C0");
                var pts = new List<Vector3>(); var rad = new List<float>();
                float sx = rng.Range(-1f, 1f), sz = rng.Range(-1f, 1f);
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    pts.Add(new Vector3(Mathf.Sin(t * 2.6f) * 0.5f * sx, t * h * 0.6f, Mathf.Sin(t * 2.1f) * 0.4f * sz));
                    rad.Add(Mathf.Lerp(0.34f, 0.12f, Mathf.Pow(t, 0.8f)));
                }
                mb.Tube(pts, rad, 8, (t, a) => Color.Lerp(barkLo, barkHi, t), false, true);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.57f + rng.Range(-0.3f, 0.3f);
                    Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    mb.Tube(new List<Vector3> { d * 0.1f + Vector3.up * 0.5f, d * 0.55f + Vector3.up * 0.12f, d * 0.85f - Vector3.up * 0.05f },
                        new List<float> { 0.16f, 0.1f, 0.03f }, 5, (t, u) => barkLo, false, true);
                }
                Vector3 top = pts[pts.Count - 1];
                var blobs = new List<Vector4> { new Vector4(top.x, top.y + 0.9f, top.z, 1.65f) };
                int nb = 3 + v % 2;
                for (int i = 0; i < nb; i++)
                {
                    float a = i / (float)nb * Mathf.PI * 2f + rng.Range(-0.4f, 0.4f);
                    Vector3 from = pts[rng.Range(3, 6)];
                    Vector3 dir = new Vector3(Mathf.Cos(a), rng.Range(0.45f, 0.85f), Mathf.Sin(a)).normalized;
                    float len = rng.Range(1.2f, 1.8f);
                    Vector3 end = from + dir * len;
                    mb.Tube(new List<Vector3> { from, from + dir * len * 0.5f + Vector3.up * 0.15f, end }, new List<float> { 0.11f, 0.08f, 0.04f }, 5, (t, u) => barkHi, false, true);
                    blobs.Add(new Vector4(end.x, end.y + 0.35f, end.z, rng.Range(1.0f, 1.3f)));
                    if (lantern && i < 2) HangingLantern(mb, gl, end - Vector3.up * 0.3f + dir * 0.2f, 0.45f, 1.3f);
                }
                mb.Wind = 0.4f;
                foreach (var b in blobs)
                {
                    bool teal = rng.Chance(0.22f);
                    Blob(mb, new Vector3(b.x, b.y, b.z), b.w, leafLo, teal ? leafTeal : leafHi, rng.Range(0, 999));
                    if (!lantern)
                        for (int k = 0; k < 3; k++)
                        {
                            Vector3 d = new Vector3(rng.Range(-1f, 1f), rng.Range(-0.2f, 0.9f), rng.Range(-1f, 1f)).normalized;
                            gl.Sphere(new Vector3(b.x, b.y, b.z) + Vector3.Scale(d, new Vector3(b.w, b.w * 0.78f, b.w)) * 1.02f, 0.09f, Color.white, 4, 6);
                        }
                }
                mb.Wind = 0f;
                if (gl.VertexCount > 0) { glow = gl.ToMesh("ghost_tree_glow_" + v); Meshes["ghost_tree_glow_" + v] = glow; }
                return mb;
            });
            if (glow == null) Meshes.TryGetValue("ghost_tree_glow_" + v, out glow);
            return (body, glow, lantern);
        }

        /// <summary>Tall twilight spire tree (stacked cones), deep blue-violet with pale tips.</summary>
        static Mesh SpireTree(int v) => Cached("ghost_spire_" + v, () =>
        {
            var rng = new Rng(v * 13 + 2);
            var mb = new MeshBuilder();
            float h = 5.5f + v * 1.2f;
            mb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, h * 0.4f, 0) }, new List<float> { 0.24f, 0.16f }, 6, (t, a) => H("#3A3050"), false, true);
            int tiers = 4;
            mb.Wind = 0.3f;
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)(tiers - 1);
                float y = h * (0.22f + t * 0.5f);
                float r = Mathf.Lerp(1.55f, 0.6f, t) * rng.Range(0.92f, 1.08f);
                mb.Cone(new Vector3(0, y, 0), r, h * 0.34f, 9, Color.Lerp(H("#3E4278"), H("#5A5E9C"), t), Color.Lerp(H("#8E8CCC"), H("#BEB8F0"), t));
            }
            mb.Wind = 0f;
            mb.FlatShade();
            return mb;
        });

        static Mesh SpiritFern(int v) => Cached("ghost_fern_" + v, () =>
        {
            var rng = new Rng(v * 7 + 3);
            var mb = new MeshBuilder();
            int n = 6 + v;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float len = rng.Range(0.7f, 1.0f);
                mb.Wind = 0.1f;
                var pts = new List<Vector3> { Vector3.zero, d * 0.22f * len + Vector3.up * 0.35f * len, d * 0.5f * len + Vector3.up * 0.48f * len, d * 0.82f * len + Vector3.up * 0.32f * len };
                mb.Tube(pts, new List<float> { 0.035f, 0.07f, 0.055f, 0.01f }, 4, (t, u) => Color.Lerp(H("#3A6270"), H("#9ADCCF"), t), false, false);
            }
            mb.Wind = 0f;
            return mb;
        });

        static Mesh Moonshroom(int v, bool lilac) => Cached("ghost_shroom_" + v + (lilac ? "_l" : "_t"), () =>
        {
            var rng = new Rng(v * 11 + (lilac ? 5 : 1));
            var mb = new MeshBuilder();
            Color stem = H("#E6E2F4"), cap = lilac ? H("#B48CFF") : H("#62E6E0");
            int n = 1 + v % 3;
            for (int k = 0; k < n; k++)
            {
                float h = rng.Range(0.25f, 0.5f) * (k == 0 ? 1.2f : 0.8f);
                Vector3 o = k == 0 ? Vector3.zero : new Vector3(rng.Range(-0.25f, 0.25f), 0, rng.Range(-0.25f, 0.25f));
                mb.Matrix = Matrix4x4.Translate(o);
                mb.Lathe(new List<Vector2> { new Vector2(0.06f, 0), new Vector2(0.045f, h * 0.6f), new Vector2(0.05f, h) }, 8, (t, u) => stem);
                mb.Lathe(new List<Vector2> { new Vector2(0.03f, h * 0.95f), new Vector2(0.17f, h * 0.98f), new Vector2(0.19f, h * 1.08f), new Vector2(0.13f, h * 1.3f), new Vector2(0.01f, h * 1.4f) }, 12,
                    (t, u) => t < 0.15f ? stem.Darken(0.1f) : cap);
                mb.ResetMatrix();
            }
            return mb;
        });

        /// <summary>Stone lantern (body) and its glowing window (glow).</summary>
        static (Mesh body, Mesh glow) StoneLantern()
        {
            var body = Cached("ghost_toro", () =>
            {
                var mb = new MeshBuilder();
                Color s = Stone, d = Stone.Darken(0.15f);
                mb.Box(new Vector3(0, 0.08f, 0), new Vector3(0.56f, 0.16f, 0.56f), d, s);
                mb.Box(new Vector3(0, 0.5f, 0), new Vector3(0.2f, 0.7f, 0.2f), s);
                mb.Box(new Vector3(0, 0.88f, 0), new Vector3(0.44f, 0.08f, 0.44f), d, s);
                for (int i = 0; i < 4; i++)
                {
                    float a = i / 4f * Mathf.PI * 2f + Mathf.PI / 4f;
                    mb.Box(new Vector3(Mathf.Cos(a) * 0.17f, 1.05f, Mathf.Sin(a) * 0.17f), new Vector3(0.06f, 0.26f, 0.06f), s);
                }
                mb.Cone(new Vector3(0, 1.18f, 0), 0.38f, 0.26f, 4, d, s);
                mb.Sphere(new Vector3(0, 1.47f, 0), 0.06f, s, 4, 6);
                mb.FlatShade();
                return mb;
            });
            var glow = Cached("ghost_toro_glow", () =>
            {
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 1.05f, 0), new Vector3(0.26f, 0.22f, 0.26f), Color.white);
                return mb;
            });
            return (body, glow);
        }

        /// <summary>A crooked iron post with a hanging lantern.</summary>
        static (Mesh body, Mesh glow) LanternPost()
        {
            Mesh glowMesh = null;
            var body = Cached("ghost_lpost", () =>
            {
                var mb = new MeshBuilder();
                var gl = new MeshBuilder();
                mb.Lathe(new List<Vector2> { new Vector2(0.13f, 0), new Vector2(0.11f, 0.15f), new Vector2(0.05f, 0.22f), new Vector2(0.045f, 2.1f), new Vector2(0.07f, 2.14f), new Vector2(0.02f, 2.2f) }, 7, (t, u) => Iron);
                var arm = new List<Vector3>(); var ar = new List<float>();
                for (int i = 0; i <= 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 0.8f;
                    arm.Add(new Vector3(0, 1.95f + Mathf.Sin(a) * 0.22f, (1f - Mathf.Cos(a)) * 0.28f));
                    ar.Add(0.022f);
                }
                mb.Tube(arm, ar, 5, (t, a) => Iron);
                HangingLantern(mb, gl, arm[arm.Count - 1], 0.12f, 1.25f);
                glowMesh = gl.ToMesh("ghost_lpost_glow");
                Meshes["ghost_lpost_glow"] = glowMesh;
                return mb;
            });
            if (glowMesh == null) Meshes.TryGetValue("ghost_lpost_glow", out glowMesh);
            return (body, glowMesh);
        }

        /// <summary>Old stone arch (optionally broken) with rune glows on the pillars and keystone.</summary>
        static (Mesh body, Mesh glow) Arch(float span, float h, bool broken)
        {
            string key = $"ghost_arch_{span:0.0}_{h:0.0}_{broken}";
            Mesh glowMesh = null;
            var body = Cached(key, () =>
            {
                var mb = new MeshBuilder();
                var gl = new MeshBuilder();
                float R = span * 0.5f;
                for (int s = -1; s <= 1; s += 2)
                {
                    mb.Box(new Vector3(R * s, 0.15f, 0), new Vector3(0.8f, 0.3f, 0.8f), Stone.Darken(0.15f), Stone);
                    float ph = broken && s > 0 ? h * 0.7f : h;
                    mb.Box(new Vector3(R * s, ph * 0.5f, 0), new Vector3(0.55f, ph, 0.6f), Stone);
                    for (int k = 0; k < 3; k++)
                        gl.Box(new Vector3(R * s, 0.6f + k * 0.45f, 0f), new Vector3(0.16f, 0.08f + (k % 2) * 0.1f, 0.64f), Color.white);
                }
                int n = 9;
                for (int i = 0; i < n; i++)
                {
                    if (broken && i < 3) continue;
                    float ang = Mathf.PI * (i + 0.5f) / n;
                    Vector3 pos = new Vector3(Mathf.Cos(ang) * R, h + Mathf.Sin(ang) * R * 0.85f, 0);
                    mb.Matrix = Matrix4x4.TRS(pos, Quaternion.Euler(0, 0, ang * Mathf.Rad2Deg), Vector3.one);
                    mb.Box(Vector3.zero, new Vector3(0.62f, R * 0.36f, 0.6f), i == n / 2 ? Stone.Lighten(0.12f) : Stone);
                    mb.ResetMatrix();
                    if (i == n / 2) gl.Box(pos, new Vector3(0.22f, 0.22f, 0.66f), Color.white);
                }
                mb.FlatShade();
                glowMesh = gl.ToMesh(key + "_glow");
                Meshes[key + "_glow"] = glowMesh;
                return mb;
            });
            if (glowMesh == null) Meshes.TryGetValue(key + "_glow", out glowMesh);
            return (body, glowMesh);
        }

        static Mesh BrokenPillar(int v) => Cached("ghost_pillar_" + v, () =>
        {
            var rng = new Rng(v * 5 + 9);
            var mb = new MeshBuilder();
            float h = 1.0f + v * 0.55f;
            mb.Box(new Vector3(0, 0.12f, 0), new Vector3(0.75f, 0.24f, 0.75f), Stone.Darken(0.15f), Stone);
            mb.Lathe(new List<Vector2> { new Vector2(0.3f, 0.2f), new Vector2(0.27f, h * 0.5f), new Vector2(0.26f, h), new Vector2(0.12f, h + 0.1f), new Vector2(0.01f, h + 0.02f) }, 9,
                (t, u) => Color.Lerp(Stone.Darken(0.1f), Stone, t), (t, u) => 1f + (t > 0.7f ? Mathf.Sin(u * 31f + v) * 0.14f : 0f));
            if (rng.Chance(0.6f)) mb.Box(new Vector3(0.55f, 0.15f, 0.2f), new Vector3(0.35f, 0.3f, 0.32f), Stone.Darken(0.05f));
            mb.FlatShade();
            return mb;
        });

        // ------------------------------------------------------------------ small helpers

        static GameObject GlowChild(GameObject parent, Mesh mesh, Material mat)
        {
            if (mesh == null || parent == null) return null;
            return PropFactory.Spawn("Glow", mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, parent.transform, false);
        }

        static void PointLight(Transform parent, Vector3 localPos, Color c, float range, float intensity)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = localPos;
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        static bool TryPlace(IsleBuildContext ctx, Vector2 p, float spacing, float rim = 2f)
        {
            if (!ctx.Shape.InsideLand(p, rim) || ctx.IsReserved(p, 0.3f) || !ctx.Free(p, spacing)) return false;
            ctx.MarkPlaced(p, spacing);
            return true;
        }

        /// <summary>Drifting spirit lights (soft additive glows that twinkle).</summary>
        static void SpiritLights(Transform parent, Vector3 worldCenter, float radius, int count, Color color, float yScale = 0.12f, float size = 0.2f)
        {
            var mat = MaterialLibrary.Particle("ghost_p_glow_" + ColorUtility.ToHtmlStringRGBA(color), TextureFactory.SoftCircle(), color, true, 1.8f);
            var ps = VfxFactory.Make("SpiritLights", parent, Vector3.zero, mat);
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = 0.12f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1, yScale, 1);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.45f; noise.frequency = 0.3f; noise.scrollSpeed = 0.15f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.35f, 0.4f), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0.5f, 0.8f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
        }

        /// <summary>Soft mist sheets drifting just above the ground (flat billboards).</summary>
        static void Mist(Transform parent, Vector3 worldCenter, float radius, int count, Color color, float size = 5f)
        {
            var mat = MaterialLibrary.Particle("ghost_p_mist_" + ColorUtility.ToHtmlStringRGBA(color), TextureFactory.SoftCircle(), color, false, 1f);
            var ps = VfxFactory.Make("GroundMist", parent, Vector3.zero, mat);
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 15f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1, 0.015f, 1);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            ps.Play();
        }

        // ------------------------------------------------------------------ content

        public override void Populate(IsleBuildContext ctx)
        {
            var rng = ctx.Rng;
            var treeMat = TreeMat;
            int trees = Mathf.RoundToInt(175 * ctx.Density);
            for (int i = 0, tries = 0; i < trees && tries < trees * 8; tries++)
            {
                if (!ctx.TryRandomPoint(3.8f, out var p, 2.6f)) continue;
                int level = ctx.Shape.LevelAt(p);
                float scale = rng.Range(0.88f, 1.12f) * (level == 2 ? 0.85f : 1f);
                if (rng.Chance(0.28f)) ctx.Tree(SpireTree(rng.Range(0, 2)), p, rng.Range(0f, 360f), scale, 0.28f, treeMat);
                else
                {
                    var (body, glow, lantern) = SpiritTree(rng.Range(0, 4));
                    var go = ctx.Tree(body, p, rng.Range(0f, 360f), scale, 0.35f, treeMat);
                    GlowChild(go, glow, lantern ? LanternGlass : SpiritGlass);
                }
                i++;
            }

            var rocks = new[] { PropFactory.Rock(0, H("#837CA6"), false), PropFactory.Rock(1, H("#736C98"), false), PropFactory.Rock(2, H("#908AB4"), false) };
            var stone = StoneMat;
            var plant = Plant;
            int scatter = Mathf.RoundToInt(300 * ctx.Density);
            for (int i = 0; i < scatter; i++)
            {
                if (!ctx.TryRandomPoint(1.5f, out var p, 1.4f)) continue;
                float pick = rng.Value;
                if (pick < 0.34f) ctx.Prop("SpiritFern", SpiritFern(rng.Range(0, 3)), plant, p, rng.Range(0f, 360f), rng.Range(0.8f, 1.5f), 0f, 0.05f);
                else if (pick < 0.54f)
                {
                    float s = rng.Range(0.6f, 1.7f);
                    ctx.Prop("Rock", rocks[rng.Range(0, rocks.Length)], stone, p, rng.Range(0f, 360f), s, s > 1.1f ? 0.45f * s : 0f, 0.12f);
                }
                else if (pick < 0.84f)
                {
                    bool lilac = rng.Chance(0.4f);
                    ctx.Prop("Moonshroom", Moonshroom(rng.Range(0, 4), lilac), ShroomMat(lilac), p, rng.Range(0f, 360f), rng.Range(1.0f, 2.2f), 0f);
                }
                else if (pick < 0.93f)
                {
                    var go = ctx.Prop("Pillar", BrokenPillar(rng.Range(0, 3)), stone, p, rng.Range(0f, 360f), rng.Range(0.8f, 1.1f), 0f, 0.08f);
                    ctx.Collider(go, 0.35f, 2f);
                }
                else
                {
                    var cluster = PropFactory.CrystalCluster(rng.Range(0, 3), H("#5A44B8"), H("#C8B0FF"));
                    ctx.Prop("Quartz", cluster, MaterialLibrary.Toon("ghost_quartz", new MaterialLibrary.ToonOptions { Color = Color.white, Emission = H("#5A3CC8") * 0.5f, Outline = 0.7f, Rim = new Color(0.8f, 0.7f, 1f, 0.5f) }),
                        p, rng.Range(0f, 360f), rng.Range(0.7f, 1.3f), 0f, 0.05f);
                }
            }

            // Stone lanterns along the paths; a few of them really light the ground.
            var (toro, toroGlow) = StoneLantern();
            int lit = 0;
            foreach (var path in ctx.Def.paths)
            {
                float spacing = 8.5f, carry = 4f;
                int side = 1;
                for (int k = 0; k + 3 < path.points.Length; k += 2)
                {
                    Vector2 a = new Vector2(path.points[k], path.points[k + 1]), b = new Vector2(path.points[k + 2], path.points[k + 3]);
                    float len = (b - a).magnitude;
                    Vector2 dir = (b - a) / Mathf.Max(0.01f, len);
                    Vector2 normal = new Vector2(-dir.y, dir.x);
                    for (float d = carry; d < len; d += spacing)
                    {
                        Vector2 p = a + dir * d + normal * side * (path.width * 0.5f + 1.3f);
                        side = -side;
                        if (!TryPlace(ctx, p, 2f)) continue;
                        var go = ctx.Prop("StoneLantern", toro, stone, p, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 1f, 0f, 0.05f);
                        ctx.Collider(go, 0.3f, 1.4f);
                        GlowChild(go, toroGlow, LanternGlass);
                        if (lit++ % 3 == 0) PointLight(go.transform, new Vector3(0, 1.1f, 0), H("#FFC46B"), 6f, 1.1f);
                    }
                    carry = Mathf.Repeat(carry - len, spacing);
                    if (carry < 0.5f) carry += spacing;
                }
            }
        }

        public override void Landmarks(IsleBuildContext ctx)
        {
            var def = ctx.Def;
            var stone = StoneMat;

            var hollow = def.Point("lantern_hollow");
            if (hollow != null)
            {
                Vector2 c = new Vector2(hollow.x, hollow.z);
                ctx.Reserve(c, 6.5f);
                // A giant glowing moonshroom in a ring of hanging lanterns.
                var stem = new MeshBuilder();
                stem.Lathe(new List<Vector2> { new Vector2(0.75f, 0), new Vector2(0.48f, 0.5f), new Vector2(0.4f, 1.6f), new Vector2(0.46f, 2.4f) }, 14, (t, u) => H("#E6E2F4"),
                    (t, u) => 1f + Mathf.Sin(u * 40f) * 0.03f);
                var go = ctx.Prop("GiantShroom", stem.ToMesh("GhostGiantStem"), Vt, c, 0f, 1f, 0f, 0.05f);
                ctx.Collider(go, 0.8f, 2.5f);
                var cap = new MeshBuilder();
                cap.Lathe(new List<Vector2> { new Vector2(0.4f, 2.3f), new Vector2(1.9f, 2.35f), new Vector2(2.1f, 2.6f), new Vector2(1.5f, 3.3f), new Vector2(0.01f, 3.6f) }, 20, (t, u) => t < 0.12f ? H("#9BE8E2") : H("#62E6E0"));
                for (int i = 0; i < 9; i++)
                {
                    float a = i / 9f * Mathf.PI * 2f;
                    float r = i % 2 == 0 ? 1.2f : 0.7f;
                    cap.Ellipsoid(new Vector3(Mathf.Cos(a) * r, 3.25f + (1.2f - r) * 0.35f, Mathf.Sin(a) * r), new Vector3(0.18f, 0.06f, 0.18f), 3, 6, _ => Color.white);
                }
                PropFactory.Spawn("Cap", cap.ToMesh("GhostGiantCap"), ShroomMat(false), Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
                PointLight(go.transform, new Vector3(0, 2.2f, 0), H("#7FF2E6"), 11f, 1.4f);
                var (post, postGlow) = LanternPost();
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + 0.25f;
                    Vector2 pp = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 4.6f;
                    var lp = ctx.Prop("LanternPost", post, Vt, pp, -a * Mathf.Rad2Deg - 90f, 1f, 0f, 0.05f);
                    ctx.Collider(lp, 0.15f, 2.2f);
                    GlowChild(lp, postGlow, LanternGlass);
                }
                for (int i = 0; i < 10; i++)
                {
                    float a = i / 10f * Mathf.PI * 2f;
                    Vector2 sp = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (1.6f + (i % 3) * 0.5f);
                    bool lilac = i % 3 == 1;
                    ctx.Prop("Moonshroom", Moonshroom(i % 4, lilac), ShroomMat(lilac), sp, i * 37f, 1.4f, 0f, 0.02f);
                }
                SpiritLights(ctx.Root, ctx.GroundLocal(c.x, c.y) + Vector3.up * 2f, 6f, 40, H("#FFD98A"), 0.35f, 0.16f);
            }

            var pool = def.Point("moonlit_pool");
            if (pool != null)
            {
                Vector2 c = new Vector2(pool.x, pool.z);
                ctx.Reserve(c, 6f);
                float y = ctx.Shape.LocalHeight(c) + 0.1f;
                var water = new MeshBuilder();
                int center = water.AddVertex(new Vector3(c.x, y, c.y), Vector3.up, Color.white, new Vector2(0.5f, 0.5f));
                for (int s = 0; s <= 36; s++)
                {
                    float a = s / 36f * Mathf.PI * 2f;
                    float r = 3.8f * (1f + (Noise.Fbm2(Mathf.Cos(a) * 2f, Mathf.Sin(a) * 2f, 2, 4f) - 0.5f) * 0.3f);
                    water.AddVertex(new Vector3(c.x + Mathf.Cos(a) * r, y, c.y + Mathf.Sin(a) * r), Vector3.up, new Color(1, 1, 1, 0.2f), new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int s = 0; s < 36; s++) water.AddTriangle(center, center + s + 2, center + s + 1);
                var wgo = new GameObject("MoonlitPool");
                wgo.transform.SetParent(ctx.Root, false);
                wgo.AddComponent<MeshFilter>().sharedMesh = water.ToMesh("GhostPool");
                wgo.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Water("ghost_pool_water", H("#7E9CE8").WithAlpha(0.8f), H("#2A2C78").WithAlpha(0.95f), new Vector4(0.02f, 0.015f, 1.1f, 0.4f), 0.14f);
                var block = new GameObject("PoolBlocker");
                block.transform.SetParent(ctx.Root, false);
                block.transform.localPosition = new Vector3(c.x, y, c.y);
                var cc = block.AddComponent<CapsuleCollider>();
                cc.radius = 3.3f; cc.height = 4f;
                block.layer = IslandBuilder.ObstacleLayer;
                // The moon's reflection and floating lily pads with little glowing blooms.
                var moon = new MeshBuilder();
                moon.Disc(new Vector3(c.x - 0.6f, y + 0.03f, c.y + 0.5f), 0.95f, 24, Color.white, true);
                PropFactory.Spawn("MoonReflection", moon.ToMesh("GhostMoonDisc"), Glow("moon", H("#E8ECFF"), 0.9f), Vector3.zero, Quaternion.identity, Vector3.one, ctx.Root, false);
                var pads = new MeshBuilder();
                var blooms = new MeshBuilder();
                var rng = new Rng(17);
                for (int i = 0; i < 7; i++)
                {
                    float a = rng.Range(0f, Mathf.PI * 2f), r = rng.Range(1.3f, 3.0f);
                    Vector3 pp = new Vector3(c.x + Mathf.Cos(a) * r, y + 0.04f, c.y + Mathf.Sin(a) * r);
                    pads.Ellipsoid(pp, new Vector3(0.42f, 0.02f, 0.42f), 3, 10, _ => H("#3E8E86"));
                    if (i % 2 == 0)
                        for (int k = 0; k < 5; k++)
                        {
                            float b = k / 5f * Mathf.PI * 2f;
                            blooms.Ellipsoid(pp + new Vector3(Mathf.Cos(b) * 0.08f, 0.06f, Mathf.Sin(b) * 0.08f), new Vector3(0.07f, 0.03f, 0.07f), 3, 5, _ => Color.white);
                        }
                }
                PropFactory.Spawn("LilyPads", pads.ToMesh("GhostLilyPads"), Vt, Vector3.zero, Quaternion.identity, Vector3.one, ctx.Root, false);
                PropFactory.Spawn("LilyBlooms", blooms.ToMesh("GhostLilyBlooms"), Glow("bloom", H("#E4D2FF"), 1.2f), Vector3.zero, Quaternion.identity, Vector3.one, ctx.Root, false);
                for (int i = 0; i < 11; i++)
                {
                    float a = i / 11f * Mathf.PI * 2f + rng.Range(-0.2f, 0.2f);
                    Vector2 rp = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 4.4f;
                    ctx.Prop("PoolRock", PropFactory.Rock(i % 3, H("#837CA6"), false), stone, rp, rng.Range(0f, 360f), rng.Range(0.55f, 1.0f), 0f, 0.1f);
                }
                SpiritLights(ctx.Root, new Vector3(c.x, y + 1.0f, c.y) + ctx.Shape.Origin, 5f, 35, H("#9FFFF0"), 0.3f, 0.14f);
                PointLight(wgo.transform, new Vector3(c.x, y + 1.5f, c.y), H("#9FB4FF"), 9f, 1.0f);
            }

            var arches = def.Point("moon_arches");
            if (arches != null)
            {
                Vector2 c = new Vector2(arches.x, arches.z);
                ctx.Reserve(c, 6.5f);
                // Three arches in a row, stepping towards the moon.
                float yaw = 35f;
                Vector2 along = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
                for (int i = -1; i <= 1; i++)
                {
                    var (mesh, glow) = Arch(i == 0 ? 3.0f : 2.6f, i == 0 ? 2.8f : 2.3f, i == 1);
                    Vector2 ap = c + along * i * 3.4f;
                    var go = ctx.Prop("MoonArch", mesh, stone, ap, yaw, 1f, 0f, 0.1f);
                    GlowChild(go, glow, i == 0 ? LilacGlass : SpiritGlass);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var col = go.AddComponent<CapsuleCollider>();
                        col.radius = 0.4f; col.height = 3f;
                        col.center = new Vector3((i == 0 ? 1.5f : 1.3f) * s, 1.5f, 0);
                        go.layer = IslandBuilder.ObstacleLayer;
                    }
                }
                var rng = new Rng(23);
                for (int i = 0; i < 5; i++)
                {
                    Vector2 bp = c + new Vector2(rng.Range(-4f, 4f), rng.Range(-4f, 4f));
                    if ((bp - c).magnitude < 2f) continue;
                    var blk = new MeshBuilder();
                    blk.Box(new Vector3(0, 0.2f, 0), new Vector3(rng.Range(0.5f, 0.8f), 0.4f, rng.Range(0.4f, 0.6f)), Stone);
                    blk.FlatShade();
                    ctx.Prop("FallenBlock", blk.ToMesh("GhostBlock"), stone, bp, rng.Range(0f, 360f), 1f, 0f, 0.1f);
                }
                // A floating moon crystal above the middle arch.
                var gem = new MeshBuilder();
                gem.Cone(new Vector3(0, 0, 0), 0.32f, 0.55f, 6, Color.white, Color.white);
                gem.Matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(180f, 0, 0), Vector3.one);
                gem.Cone(new Vector3(0, 0, 0), 0.32f, 0.4f, 6, Color.white, Color.white);
                gem.ResetMatrix();
                gem.FlatShade();
                var floatGem = PropFactory.Spawn("MoonCrystal", gem.ToMesh("GhostMoonCrystal"), LilacGlass, ctx.GroundLocal(c.x, c.y) - ctx.Shape.Origin + Vector3.up * 4.4f, Quaternion.identity, Vector3.one, ctx.Root, false);
                floatGem.AddComponent<Bob>();
                PointLight(floatGem.transform, Vector3.zero, H("#B48CFF"), 9f, 1.2f);
                SpiritLights(ctx.Root, ctx.GroundLocal(c.x, c.y) + Vector3.up * 2f, 6f, 30, H("#C9A8FF"), 0.35f, 0.16f);
            }

            var willow = def.Point("whisper_willow");
            if (willow != null)
            {
                Vector2 c = new Vector2(willow.x, willow.z);
                ctx.Reserve(c, 6.5f);
                var (body, glow) = Willow();
                var go = ctx.Tree(body, c, 20f, 1f, 0.8f, TreeMat);
                GlowChild(go, glow, SpiritGlass);
                PointLight(go.transform, new Vector3(0, 3.2f, 0), H("#C9A8FF"), 10f, 1.2f);
                SpiritLights(ctx.Root, ctx.GroundLocal(c.x, c.y) + Vector3.up * 3f, 7f, 45, H("#A8FFF2"), 0.4f, 0.16f);
            }
        }

        /// <summary>The Whisper Willow: a huge pale tree with drooping glowing strands and three lanterns.</summary>
        static (Mesh body, Mesh glow) Willow()
        {
            Mesh glowMesh = null;
            var body = Cached("ghost_willow", () =>
            {
                var rng = new Rng(77);
                var mb = new MeshBuilder();
                var gl = new MeshBuilder();
                Color bark = H("#4C4070"), barkHi = H("#7A6CA8");
                mb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0.2f, 1.6f, 0.1f), new Vector3(-0.1f, 3.2f, 0), new Vector3(0, 4.2f, 0.1f) }, new List<float> { 0.85f, 0.62f, 0.5f, 0.38f }, 10,
                    (t, a) => Color.Lerp(bark, barkHi, t), false, true);
                for (int i = 0; i < 5; i++)
                {
                    float a = i / 5f * Mathf.PI * 2f + 0.3f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    mb.Tube(new List<Vector3> { d * 0.2f + Vector3.up * 0.8f, d * 1.0f + Vector3.up * 0.2f, d * 1.6f - Vector3.up * 0.08f }, new List<float> { 0.42f, 0.24f, 0.05f }, 6, (t, u) => bark, false, true);
                }
                var crowns = new List<Vector4>();
                for (int i = 0; i < 5; i++)
                {
                    float a = i / 5f * Mathf.PI * 2f + 0.6f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Vector3 from = new Vector3(0, 3.6f, 0), end = from + d * 2.4f + Vector3.up * 1.5f;
                    mb.Tube(new List<Vector3> { from, (from + end) * 0.5f + Vector3.up * 0.4f, end }, new List<float> { 0.3f, 0.2f, 0.1f }, 6, (t, u) => barkHi, false, true);
                    crowns.Add(new Vector4(end.x, end.y + 0.4f, end.z, 1.9f));
                }
                crowns.Add(new Vector4(0, 6.4f, 0, 2.4f));
                mb.Wind = 0.25f;
                foreach (var cr in crowns) Blob(mb, new Vector3(cr.x, cr.y, cr.z), cr.w, H("#8A80D4"), H("#E4DCFF"), rng.Range(0, 999), 0.7f);
                // Drooping strands hanging from the crown with glowing tips.
                for (int i = 0; i < 44; i++)
                {
                    var cr = crowns[rng.Range(0, crowns.Count)];
                    float a = rng.Range(0f, Mathf.PI * 2f);
                    Vector3 top = new Vector3(cr.x + Mathf.Cos(a) * cr.w * 0.85f, cr.y - cr.w * 0.25f, cr.z + Mathf.Sin(a) * cr.w * 0.85f);
                    float len = rng.Range(1.6f, 3.2f);
                    Vector3 bottom = top + new Vector3(Mathf.Cos(a) * 0.3f, -len, Mathf.Sin(a) * 0.3f);
                    mb.Wind = 0.3f;
                    mb.Tube(new List<Vector3> { top, Vector3.Lerp(top, bottom, 0.5f) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.15f, bottom }, new List<float> { 0.05f, 0.035f, 0.02f }, 4,
                        (t, u) => Color.Lerp(H("#A6EEE6"), H("#E6FFFB"), t), false, false);
                    gl.Sphere(bottom, 0.07f, Color.white, 4, 5);
                }
                mb.Wind = 0f;
                for (int i = 0; i < 3; i++)
                {
                    var cr = crowns[i * 2];
                    HangingLantern(mb, gl, new Vector3(cr.x, cr.y - cr.w * 0.5f, cr.z), 0.6f, 1.4f);
                }
                glowMesh = gl.ToMesh("ghost_willow_glow");
                Meshes["ghost_willow_glow"] = glowMesh;
                return mb;
            });
            if (glowMesh == null) Meshes.TryGetValue("ghost_willow_glow", out glowMesh);
            return (body, glowMesh);
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Vector3 o = ctx.Shape.Origin;
            SpiritLights(ctx.Root, o + Vector3.up * 2.5f, 52f, 140, H("#8FFFF0"));
            SpiritLights(ctx.Root, o + Vector3.up * 3.5f, 48f, 80, H("#C9A8FF"));
            Mist(ctx.Root, o + Vector3.up * 0.6f, 50f, 16, new Color(0.8f, 0.78f, 1f, 0.07f));
            var heart = ctx.Def.terraces.Length > 0 ? ctx.Def.terraces[0] : null;
            if (heart != null) Mist(ctx.Root, ctx.World(heart.x, heart.z) + Vector3.up * (heart.height + 0.6f), heart.radius * 0.8f, 6, new Color(0.8f, 0.78f, 1f, 0.06f));
            VfxFactory.LightShafts(ctx.Root, o, 40f, 7, new Color(0.72f, 0.78f, 1f, 0.07f), ctx.Def.seed + 5);
        }

        public override void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            bool deep = b.style == "veil_deep";
            Color veilLo = deep ? H("#7A4CFF") : H("#6FF0E2"), veilHi = deep ? H("#D0A8FF") : H("#C2B0FF");
            float hw = b.width * 0.5f;
            // Stone lantern pillars at both ends.
            var stone = new MeshBuilder();
            var glow = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                float x = (hw + 0.35f) * s;
                // The barrier stands partway up its ramp, where the ground falls away at the sides: a footing
                // reaches down to the lower ground.
                stone.Box(new Vector3(x, -1.25f, 0), new Vector3(0.7f, 2.5f, 0.7f), Stone.Darken(0.2f), Stone.Darken(0.15f));
                stone.Box(new Vector3(x, 0.15f, 0), new Vector3(0.75f, 0.3f, 0.75f), Stone.Darken(0.15f), Stone);
                stone.Box(new Vector3(x, 1.5f, 0), new Vector3(0.42f, 2.5f, 0.42f), Stone);
                stone.Box(new Vector3(x, 2.8f, 0), new Vector3(0.62f, 0.12f, 0.62f), Stone.Darken(0.1f), Stone);
                stone.Cone(new Vector3(x, 3.2f, 0), 0.42f, 0.35f, 4, Stone.Darken(0.1f), Stone);
                for (int i = 0; i < 4; i++)
                {
                    float a = i / 4f * Mathf.PI * 2f + Mathf.PI / 4f;
                    stone.Box(new Vector3(x + Mathf.Cos(a) * 0.2f, 3.0f, Mathf.Sin(a) * 0.2f), new Vector3(0.07f, 0.3f, 0.07f), Stone);
                }
                glow.Box(new Vector3(x, 3.0f, 0), new Vector3(0.28f, 0.26f, 0.28f), Color.white);
                if (s > 0) glow.Box(new Vector3(0, 0.04f, 0), new Vector3(b.width + 0.4f, 0.06f, 0.22f), Color.white);   // glowing threshold line
                for (int k = 0; k < 3; k++) glow.Box(new Vector3(x, 0.8f + k * 0.55f, 0.22f), new Vector3(0.14f, 0.07f + (k % 2) * 0.09f, 0.02f), Color.white);
            }
            // A stone lintel joins the pillars into a gateway; glowing charms hang from it.
            stone.Box(new Vector3(0, 3.5f, 0), new Vector3(b.width + 1.4f, 0.34f, 0.55f), Stone.Darken(0.1f), Stone);
            int charms = Mathf.Max(3, Mathf.RoundToInt(b.width / 1.1f));
            for (int i = 0; i < charms; i++)
            {
                float x = Mathf.Lerp(-hw + 0.4f, hw - 0.4f, i / (float)(charms - 1));
                float y = 3.0f - (i % 2) * 0.28f;
                stone.Box(new Vector3(x, (y + 3.33f) * 0.5f, 0.3f), new Vector3(0.025f, 3.33f - y, 0.025f), Iron);
                glow.Sphere(new Vector3(x, y - 0.08f, 0.3f), 0.1f, Color.white, 5, 7);
            }
            stone.FlatShade();
            PropFactory.Spawn("VeilPillars", stone.ToMesh("GhostVeilPillars"), StoneMat, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            PropFactory.Spawn("VeilLights", glow.ToMesh("GhostVeilLights"), deep ? LilacGlass : SpiritGlass, Vector3.zero, Quaternion.identity, Vector3.one, parent, false);
            // The veil: soft glowing ribbons that sway between the pillars.
            var rib = new MeshBuilder();
            var rng = new Rng((int)(b.x * 31 + b.z * 17));
            int n = Mathf.RoundToInt(b.width * 1.5f);
            for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < n; i++)
                {
                    float x0 = Mathf.Lerp(-hw, hw, (i + 0.5f) / n) + rng.Range(-0.15f, 0.15f);
                    float w = rng.Range(0.9f, 1.4f), h = rng.Range(3.0f, 3.3f);
                    float z0 = (layer - 0.5f) * 0.35f;
                    int prev0 = -1, prev1 = -1;
                    for (int k = 0; k <= 6; k++)
                    {
                        float t = k / 6f;
                        float xo = Mathf.Sin(t * 3f + i) * 0.18f, zo = Mathf.Sin(t * 2.3f + i * 1.7f) * 0.15f;
                        Color c = Color.Lerp(veilLo, veilHi, t + layer * 0.2f).WithAlpha(layer == 0 ? 1f : 0.75f);
                        // v stays inside the shaft texture's bright band, so the curtain is solid from the ground up.
                        float v = Mathf.Lerp(0.3f, 0.68f, t);
                        int v0 = rib.AddVertex(new Vector3(x0 - w * 0.5f + xo, t * h, z0 + zo), Vector3.back, c, new Vector2(0, v));
                        int v1 = rib.AddVertex(new Vector3(x0 + w * 0.5f + xo, t * h, z0 + zo), Vector3.back, c, new Vector2(1, v));
                        if (k > 0) { rib.AddTriangle(prev0, v0, v1); rib.AddTriangle(prev0, v1, prev1); }
                        prev0 = v0; prev1 = v1;
                    }
                }
            // Drawn twice: a tinted curtain that reads against pale ground, and an additive glow on top.
            var ribMesh = rib.ToMesh("GhostVeil");
            var veil = PropFactory.Spawn("Veil", ribMesh, MaterialLibrary.Particle("ghost_veil_tint", TextureFactory.LightShaft(), new Color(1f, 1f, 1f, 0.9f), false, 1f),
                Vector3.zero, Quaternion.identity, Vector3.one, parent, false);
            PropFactory.Spawn("VeilGlow", ribMesh, MaterialLibrary.Particle("ghost_veil_" + (deep ? "deep" : "soft"), TextureFactory.LightShaft(), Color.white, true, 1.4f),
                Vector3.zero, Quaternion.identity, Vector3.one, veil.transform, false);
            veil.AddComponent<Sway>();
            // Sparkles drifting up through the veil.
            var mat = MaterialLibrary.Particle("ghost_p_veil_" + (deep ? "deep" : "soft"), TextureFactory.Sparkle(), veilHi, true, 2f);
            var ps = VfxFactory.Make("VeilSparkles", parent, new Vector3(0, 0.3f, 0), mat, false);
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.maxParticles = 80;
            var em = ps.emission; em.rateOverTime = 18;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(b.width, 0.1f, 0.4f); sh.rotation = new Vector3(-90f, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
            PointLight(parent, new Vector3(0, 1.6f, -0.6f), veilLo, 7f, 1.0f);
        }

        public override void ArenaDecor(IsleBuildContext ctx, Vector3 center, float radius)
        {
            var stone = StoneMat;
            // A ring of moon-lantern posts: a stone column with a crescent moon and a hanging lantern.
            Mesh postMesh = Cached("ghost_moonpost", () =>
            {
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 0.15f, 0), new Vector3(0.7f, 0.3f, 0.7f), Stone.Darken(0.15f), Stone);
                mb.Lathe(new List<Vector2> { new Vector2(0.24f, 0.3f), new Vector2(0.2f, 1.4f), new Vector2(0.19f, 2.3f), new Vector2(0.28f, 2.4f), new Vector2(0.01f, 2.45f) }, 8, (t, u) => Stone);
                var arc = new List<Vector3>(); var ar = new List<float>();
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.Lerp(-0.4f, Mathf.PI + 0.4f, i / 10f);
                    arc.Add(new Vector3(Mathf.Cos(a) * 0.42f, 2.85f + Mathf.Sin(a) * 0.42f, 0));
                    ar.Add(Mathf.Lerp(0.03f, 0.1f, Mathf.Sin(i / 10f * Mathf.PI)));
                }
                mb.Tube(arc, ar, 6, (t, a) => H("#D8D2F0"), true, true);
                mb.FlatShade();
                return mb;
            });
            Mesh postFrame = Cached("ghost_moonpost_frame", () =>
            {
                var mb = new MeshBuilder();
                var gl = new MeshBuilder();
                HangingLantern(mb, gl, new Vector3(0, 3.27f, 0), 0.35f, 1.5f);
                Meshes["ghost_moonpost_glow"] = gl.ToMesh("ghost_moonpost_glow");
                return mb;
            });
            Meshes.TryGetValue("ghost_moonpost_glow", out var postGlow);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + 0.2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (radius + 1.7f);
                var go = PropFactory.Spawn("MoonPost", postMesh, stone, ctx.ToLocal(ctx.Ground(p)), Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0), Vector3.one, ctx.Root);
                ctx.Collider(go, 0.35f, 2.6f);
                PropFactory.Spawn("Frame", postFrame, Vt, Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
                GlowChild(go, postGlow, i % 2 == 0 ? SpiritGlass : LilacGlass);
            }
            PointLight(ctx.Root, ctx.ToLocal(center) + Vector3.up * 3.5f, H("#B48CFF"), radius * 2f, 1.0f);
            SpiritLights(ctx.Root, center + Vector3.up * 1.5f, radius + 1f, 50, H("#C9A8FF"), 0.25f, 0.18f);
            Mist(ctx.Root, center + Vector3.up * 0.4f, radius + 1.5f, 6, new Color(0.82f, 0.78f, 1f, 0.07f), 3.5f);
        }

        // ------------------------------------------------------------------ tiny animations

        /// <summary>Slow up-and-down float with a gentle spin (the moon crystal).</summary>
        [UnityEngine.Scripting.Preserve]
        public class Bob : MonoBehaviour
        {
            Vector3 _base;
            float _phase;
            void Start() { _base = transform.localPosition; _phase = Random.value * 6f; }
            void Update()
            {
                float t = Time.time + _phase;
                transform.localPosition = _base + Vector3.up * Mathf.Sin(t * 1.1f) * 0.18f;
                transform.localRotation = Quaternion.Euler(0, t * 25f, 0);
            }
        }

        /// <summary>Makes the spirit veil breathe and ripple a little.</summary>
        [UnityEngine.Scripting.Preserve]
        public class Sway : MonoBehaviour
        {
            float _phase;
            void Start() { _phase = Random.value * 6f; }
            void Update()
            {
                float t = Time.time + _phase;
                transform.localScale = new Vector3(1f + Mathf.Sin(t * 1.3f) * 0.03f, 1f + Mathf.Sin(t * 0.9f) * 0.05f, 1f);
                transform.localPosition = new Vector3(Mathf.Sin(t * 0.7f) * 0.08f, 0, Mathf.Sin(t * 1.1f) * 0.06f);
            }
        }
    }
}
