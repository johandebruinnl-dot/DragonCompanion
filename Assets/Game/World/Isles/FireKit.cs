using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Fire Isle: warm ash ground and dark basalt terraces, glowing lava streams that pour over a cliff
    /// and off the isle's rim (emissive, never walkable: obstacle colliders), glowing cracks, basalt column
    /// clusters, flame trees and charred snags, the Dragon Head Rock, the Ember Spring, the Ember Shrine, a
    /// lava-fall curtain and obsidian spikes as barriers, and basalt columns with braziers round the Caldera.
    /// </summary>
    [IsleKit("Fire")]
    [UnityEngine.Scripting.Preserve]
    public class FireKit : IsleKit
    {
        static Color H(string s) => ColorUtil.Hex(s);

        static readonly Color AshA = H("#7E6A5E"), AshB = H("#9A8270"), AshPale = H("#B8A290");
        static readonly Color Basalt = H("#463A3B"), BasaltWarm = H("#5E4640"), Rust = H("#B4623C"), Ochre = H("#CC9A50"), Scorch = H("#C9542A");
        static readonly Color LavaHot = H("#FF9A2E"), LavaDeep = H("#C8320E");

        // ------------------------------------------------------------------ lava layout (local metres)

        class Stream { public Vector2[] P; public float W; public bool Plateau, Rim; }

        static readonly Stream[] Streams =
        {
            // Oozes from the foot of the Caldera cliff and pours over the Basalt Terraces' north-east edge (Lava Falls).
            new Stream { P = new[] { new Vector2(5.5f, 36f), new Vector2(10f, 36.4f), new Vector2(14.8f, 35.1f), new Vector2(18.6f, 33.4f) }, W = 2.1f, Plateau = true },
            // Runs from the Ember Spring to the isle's rim and spills off into the clouds.
            new Stream { P = new[] { new Vector2(38.6f, -8.8f), new Vector2(42f, -12.2f), new Vector2(45.6f, -15.6f) }, W = 1.8f, Rim = true },
        };

        /// <summary>Small lava pools: x, z, radius.</summary>
        static readonly Vector3[] Pools = { new Vector3(-8f, -44f, 2.4f), new Vector3(26f, -38f, 2.2f), new Vector3(12f, 13f, 2.4f) };

        const float SpringRadius = 3.2f, MouthPool = 2.3f, SplashRadius = 2.6f;

        // Built once per isle build (Ground() is called before anything else needs them).
        List<(Vector2 a, Vector2 b, float r)> _lavaSegs;
        List<(Vector2 c, float r)> _lavaPools;

        void EnsureLava(IsleBuildContext ctx)
        {
            if (_lavaSegs != null) return;
            _lavaSegs = new List<(Vector2, Vector2, float)>();
            _lavaPools = new List<(Vector2, float)>();
            foreach (var s in Streams)
            {
                var pts = StreamPoints(ctx, s);
                for (int i = 0; i + 1 < pts.Count; i++) _lavaSegs.Add((pts[i], pts[i + 1], s.W * 0.5f));
                if (s.Plateau && PlateauFall(ctx, s, out var pl, out var dir, out float R)) _lavaPools.Add((pl.C + dir * (R + 3.8f), SplashRadius));
            }
            foreach (var p in Pools) _lavaPools.Add((new Vector2(p.x, p.y), p.z));
            var spring = ctx.Def.Point("ember_spring");
            if (spring != null) _lavaPools.Add((new Vector2(spring.x, spring.z), SpringRadius));
            var head = ctx.Def.Point("dragon_head");
            if (head != null) _lavaPools.Add((MouthPoolCenter(head), MouthPool));
        }

        /// <summary>Distance from a local point to the nearest lava edge (negative inside lava).</summary>
        float LavaDistance(Vector2 p)
        {
            float best = 99f;
            foreach (var s in _lavaSegs)
            {
                Vector2 ab = s.b - s.a;
                float t = Mathf.Clamp01(Vector2.Dot(p - s.a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, (s.a + ab * t - p).magnitude - s.r);
            }
            foreach (var c in _lavaPools) best = Mathf.Min(best, (c.c - p).magnitude - c.r);
            return best;
        }

        static List<Vector2> StreamPoints(IsleBuildContext ctx, Stream s)
        {
            var pts = new List<Vector2>(s.P);
            if (s.Plateau && PlateauFall(ctx, s, out var pl, out var dir, out float R))
                pts.Add(pl.C + dir * (R - pl.Data.cliff - 0.45f));
            else if (s.Rim)
            {
                Vector2 d = (s.P[s.P.Length - 1] - s.P[s.P.Length - 2]).normalized;
                Vector2 p = s.P[s.P.Length - 1];
                for (int i = 0; i < 80 && ctx.Shape.InsideLand(p, 0.35f); i++) p += d * 0.5f;
                pts.Add(p);
            }
            return pts;
        }

        /// <summary>The highest plateau under the stream's end, the direction out to its edge and the edge radius.</summary>
        static bool PlateauFall(IsleBuildContext ctx, Stream s, out IsleShape.Plateau pl, out Vector2 dir, out float R)
        {
            Vector2 end = s.P[s.P.Length - 1];
            pl = null; dir = Vector2.up; R = 0f;
            foreach (var p in ctx.Shape.Plateaus)
            {
                Vector2 d = end - p.C;
                if (d.magnitude < p.R(Mathf.Atan2(d.y, d.x))) pl = p;
            }
            if (pl == null) return false;
            dir = (end - pl.C).normalized;
            R = pl.R(Mathf.Atan2(dir.y, dir.x));
            return true;
        }

        /// <summary>The Dragon Head faces south-south-east, towards the path and the camera.</summary>
        const float DragonYaw = 150f;
        static Vector2 MouthPoolCenter(IslePoint head) => new Vector2(head.x, head.z) + new Vector2(Mathf.Sin(DragonYaw * Mathf.Deg2Rad), Mathf.Cos(DragonYaw * Mathf.Deg2Rad)) * 7.6f;

        // ------------------------------------------------------------------ palette

        public override Color Ground(IsleBuildContext ctx, Vector2 p, float h, int level, float slope, float rim)
        {
            EnsureLava(ctx);
            float n = Noise.Fbm2(p.x * 0.09f, p.y * 0.09f, 3, 5f);
            Color c = Color.Lerp(AshA, AshB, MathUtil.Smooth(0.3f, 0.7f, n));
            c = Color.Lerp(c, AshPale, Mathf.Clamp01((Noise.Fbm2(p.x * 0.03f - 7f, p.y * 0.03f + 2f, 3, 6f) - 0.6f) * 3f) * 0.45f);
            // Dark basalt flows and warm ochre / rust streaks.
            c = Color.Lerp(c, Basalt, Mathf.Clamp01((Noise.Fbm2(p.x * 0.05f + 4f, p.y * 0.05f - 9f, 3, 8f) - 0.55f) * 3.2f) * 0.75f);
            c = Color.Lerp(c, Rust, Mathf.Clamp01((Noise.Fbm2(p.x * 0.07f - 3f, p.y * 0.07f + 6f, 3, 4f) - 0.62f) * 3.5f) * 0.45f);
            c = Color.Lerp(c, Ochre, Mathf.Clamp01((Noise.Fbm2(p.x * 0.12f + 21f, p.y * 0.12f, 2, 3f) - 0.7f) * 4f) * 0.35f);
            // Fine mottling so the ash never reads as one flat colour up close.
            float m = Noise.Fbm2(p.x * 0.42f + 5f, p.y * 0.42f - 2f, 2, 9f);
            c = Color.Lerp(c.Darken(0.14f), c.Lighten(0.08f), MathUtil.Smooth(0.25f, 0.75f, m));
            // Higher levels: darker, warmer basalt.
            c = Color.Lerp(c, BasaltWarm, level * 0.28f);
            // Scorched, glowing ground next to lava.
            float d = LavaDistance(p);
            c = Color.Lerp(c, Basalt.Darken(0.2f), MathUtil.Smooth(4.5f, 1.5f, d) * 0.55f);
            c = Color.Lerp(c, Scorch, MathUtil.Smooth(1.6f, 0.2f, d) * 0.7f);
            c = Color.Lerp(c, Basalt.Darken(0.1f), slope * 0.75f);
            c = Color.Lerp(c, AshPale, MathUtil.Smooth(3f, 0f, rim) * 0.35f);
            return c;
        }

        public override Color CliffLip(IsleBuildContext ctx) => H("#4A3D3E");
        public override Color[] Strata(IsleBuildContext ctx) => new[]
        {
            H("#4E3F40"), H("#5E4B47"), H("#3C3135"), H("#6E5550"), H("#463A3C"), H("#7E5C4E")
        };
        public override Material CliffMaterial(IsleBuildContext ctx) => MaterialLibrary.RockMat("isle_cliff_fire", 0.09f, 0f, 1.1f);
        /// <summary>The builder's ground material with warm (not blue) shadows.</summary>
        public override Material GroundMaterial(IsleBuildContext ctx) => MaterialLibrary.Toon("isle_ground_fire", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.GroundDetail(), WorldUV = 0.085f, Outline = 0f,
            Shade = new Color(0.74f, 0.62f, 0.6f), RampSmooth = 0.12f, Rim = new Color(1, 1, 1, 0f), Paint = 1.1f
        });
        public override Color PathCenter(IsleBuildContext ctx) => H("#B49C84");
        public override Color PathEdge(IsleBuildContext ctx) => H("#857063");
        public override Color PlazaStone(IsleBuildContext ctx) => H("#BCA898");
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => null;

        // ------------------------------------------------------------------ materials

        static Material BasaltMat => MaterialLibrary.RockMat("fire_basalt", 0.45f, 0f, 1f);
        static Material Vt => MaterialLibrary.VertexToon(0.8f);
        static Material SnagMat => MaterialLibrary.Toon("fire_snag", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.8f, Occluder = true, Paint = 0.8f, RampSmooth = 0.18f });
        static Material CrustMat =>MaterialLibrary.Toon("fire_crust", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Paint = 0.6f, RampSmooth = 0.15f });
        static Material GlowCrackMat => MaterialLibrary.Emissive("fire_crack", H("#FF7A2A"), H("#FF5A12") * 1.5f);
        static Material EmberGlowMat => MaterialLibrary.Emissive("fire_ember_glow", H("#FFC060"), H("#FF8A2A") * 2.6f);
        static Material FireCrystalMat => MaterialLibrary.Toon("fire_crystal_prop", new MaterialLibrary.ToonOptions { Color = Color.white, Emission = H("#FF5A20") * 0.9f, Outline = 0.7f, Rim = new Color(1f, 0.85f, 0.5f, 0.6f) });
        static Material ObsidianMat => MaterialLibrary.Toon("fire_obsidian", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.7f, Spec = new Color(1f, 0.9f, 1f, 0.85f), Rim = new Color(0.75f, 0.5f, 1f, 0.55f), RampSmooth = 0.05f, Paint = 0.2f
        });

        static Material LavaMat(string key, Vector4 flow, float emission)
        {
            var m = MaterialLibrary.Water(key, LavaHot.WithAlpha(1f), LavaDeep.WithAlpha(1f), flow, emission);
            m.SetColor("_FoamColor", H("#FFD86A"));
            return m;
        }

        static Material StreamLava => LavaMat("fire_lava_stream", new Vector4(0f, -0.014f, 1.6f, 0.55f), 0.75f);
        static Material FallLava => LavaMat("fire_lava_fall", new Vector4(0f, -0.09f, 1.8f, 0.5f), 0.6f);
        static Material PoolLava => LavaMat("fire_lava_pool", new Vector4(0.006f, 0.004f, 2.2f, 0.5f), 0.75f);

        static Material ParticleGlow(Color tint, float intensity = 1.8f) => MaterialLibrary.Particle("p_fire_glow_" + ColorUtility.ToHtmlStringRGBA(tint), TextureFactory.SoftCircle(), tint, true, intensity);
        static Material ParticleSoft(Color tint) => MaterialLibrary.Particle("p_fire_soft_" + ColorUtility.ToHtmlStringRGBA(tint), TextureFactory.SoftCircle(), tint, false, 1f);

        // ------------------------------------------------------------------ cached meshes

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, Func<Mesh> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build();
            m.name = key;
            Meshes[key] = m;
            return m;
        }

        /// <summary>Copy of a generated mesh with its vertex colours remapped (sRGB in, sRGB out).</summary>
        static Mesh Recolor(Mesh src, string key, Func<Color, Color> fn) => Cached(key, () =>
        {
            var m = UnityEngine.Object.Instantiate(src);
            var cols = src.colors;
            for (int i = 0; i < cols.Length; i++) cols[i] = fn(cols[i].gamma).linear.WithAlpha(cols[i].a);
            m.colors = cols;
            return m;
        });

        static bool IsFoliage(Color c) => c.g > c.r * 1.05f && c.g > c.b;
        static float Lum(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        static Color FlameRamp(float t, int variant)
        {
            Color low = variant == 1 ? H("#A8281E") : H("#B8401C"), mid = variant == 1 ? H("#E8502A") : H("#F07A28"), high = variant == 2 ? H("#FFE07A") : H("#FFC04A");
            return t < 0.5f ? Color.Lerp(low, mid, t * 2f) : Color.Lerp(mid, high, (t - 0.5f) * 2f);
        }

        /// <summary>A round tree with flame-coloured leaves (red, orange and gold), plus its leaf cards.</summary>
        static (Mesh tree, Mesh leaves) FlameTree(int variant, float height)
        {
            var src = PropFactory.RoundTree(variant, height);
            int tone = variant % 3;
            string key = $"fire_flametree_{variant}_{height:0.0}";
            var tree = Recolor(src, key, c => IsFoliage(c) ? FlameRamp(Mathf.Clamp01((Lum(c) - 0.2f) / 0.45f), tone) : c.Darken(0.25f));
            var srcLeaves = PropFactory.LeavesFor(src);
            Mesh leaves = srcLeaves != null ? Recolor(srcLeaves, key + "_leaves", c => FlameRamp(Mathf.Clamp01((Lum(c) - 0.2f) / 0.45f), tone)) : null;
            return (tree, leaves);
        }

        static Mesh DryBush(int variant) => Recolor(PropFactory.Bush(variant, false), "fire_drybush_" + variant, c => Color.Lerp(H("#7A4A2A"), H("#D8A050"), Mathf.Clamp01((Lum(c) - 0.2f) / 0.4f)));
        static Mesh DryBushLeaves(int variant)
        {
            var src = PropFactory.LeavesFor(PropFactory.Bush(variant, false));
            return src != null ? Recolor(src, "fire_drybush_leaves_" + variant, c => Color.Lerp(H("#8A5230"), H("#E0AA58"), Mathf.Clamp01((Lum(c) - 0.2f) / 0.4f))) : null;
        }

        /// <summary>A bare, charred tree with a few crooked branches and glowing ember spots.</summary>
        static Mesh CharredTree(int variant) => Cached("fire_snag_" + variant, () =>
        {
            var rng = new Rng(variant * 53 + 7);
            var mb = new MeshBuilder();
            Color dark = H("#2E2422"), bark = H("#4E3A32");
            float h = rng.Range(2.6f, 3.8f);
            var pts = new List<Vector3>(); var rad = new List<float>();
            float bend = rng.Range(-0.3f, 0.3f);
            for (int i = 0; i <= 5; i++)
            {
                float t = i / 5f;
                pts.Add(new Vector3(Mathf.Sin(t * 2.4f) * bend, t * h, Mathf.Sin(t * 1.6f) * bend * 0.6f));
                rad.Add(Mathf.Lerp(0.22f, 0.06f, t) + (t < 0.1f ? 0.08f : 0f));
            }
            mb.Tube(pts, rad, 7, (t, a) => Color.Lerp(dark, bark, t * 0.8f + Mathf.Sin(a * 23f) * 0.15f), true, true);
            int branches = rng.Range(2, 5);
            for (int b = 0; b < branches; b++)
            {
                float ang = rng.Range(0f, Mathf.PI * 2f);
                Vector3 s = pts[rng.Range(2, 5)];
                Vector3 m = s + new Vector3(Mathf.Cos(ang) * 0.6f, rng.Range(0.3f, 0.7f), Mathf.Sin(ang) * 0.6f);
                Vector3 e = m + new Vector3(Mathf.Cos(ang + 0.5f) * 0.4f, rng.Range(0.2f, 0.5f), Mathf.Sin(ang + 0.5f) * 0.4f);
                mb.Tube(new List<Vector3> { s, m, e }, new List<float> { 0.07f, 0.045f, 0.015f }, 5, (t, a) => Color.Lerp(dark, bark, t), false, true);
            }
            mb.FlatShade();
            return mb.ToMesh("snag");
        });

        /// <summary>A cluster of hexagonal basalt columns (lighter tops), the isle's signature rock.</summary>
        static Mesh BasaltCluster(int variant, float tall) => Cached($"fire_basalt_{variant}_{tall:0.0}", () =>
        {
            var rng = new Rng(variant * 71 + (int)(tall * 10));
            var mb = new MeshBuilder();
            int n = rng.Range(3, 8);
            for (int i = 0; i < n; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f), r = i == 0 ? 0f : rng.Range(0.45f, 1.15f);
                float rad = rng.Range(0.32f, 0.58f);
                float hgt = (i == 0 ? 1f : rng.Range(0.35f, 0.9f)) * tall;
                Vector3 b = new Vector3(Mathf.Cos(a) * r, -0.4f, Mathf.Sin(a) * r);
                Color side = rng.Vary(Color.Lerp(H("#3B3236"), H("#54464A"), rng.Value), 0.03f);
                mb.Matrix = Matrix4x4.TRS(b, Quaternion.Euler(rng.Range(-5f, 5f), rng.Range(0f, 60f), rng.Range(-5f, 5f)), Vector3.one);
                mb.Cylinder(Vector3.zero, rad, hgt + 0.4f, 6, side, false);
                mb.Disc(new Vector3(0, hgt + 0.4f, 0), rad, 6, Color.Lerp(side, H("#8A7670"), 0.55f), true);
                mb.ResetMatrix();
            }
            mb.FlatShade();
            return mb.ToMesh("basalt");
        });

        /// <summary>Small tulip-like fire lilies: decoration only (Ember Flowers are the gather nodes).</summary>
        static Mesh FireLilies(int variant) => Cached("fire_lily_" + variant, () =>
        {
            var rng = new Rng(variant * 19 + 3);
            var mb = new MeshBuilder();
            int stems = rng.Range(2, 5);
            for (int s = 0; s < stems; s++)
            {
                Vector3 b = new Vector3(rng.Range(-0.18f, 0.18f), 0, rng.Range(-0.18f, 0.18f));
                float h = rng.Range(0.28f, 0.45f);
                mb.Tube(new List<Vector3> { b, b + new Vector3(0.02f, h * 0.5f, 0), b + new Vector3(0, h, 0.02f) }, new List<float> { 0.016f, 0.014f, 0.01f }, 4, (t, a) => H("#5A6A2A"), false, false);
                Color petal = rng.Chance(0.5f) ? H("#FF5A2A") : H("#FF8A2A");
                for (int p = 0; p < 5; p++)
                {
                    float a = p / 5f * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a) * 0.45f, 1f, Mathf.Sin(a) * 0.45f).normalized;
                    mb.Matrix = Matrix4x4.TRS(b + new Vector3(0, h, 0) + dir * 0.05f, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one);
                    mb.Ellipsoid(Vector3.zero, new Vector3(0.035f, 0.075f, 0.018f), 3, 5, d => Color.Lerp(petal, H("#FFD25A"), Mathf.Clamp01(-d.y)));
                    mb.ResetMatrix();
                }
                mb.Sphere(b + new Vector3(0, h + 0.02f, 0), 0.025f, H("#FFE89A"), 3, 5);
            }
            return mb.ToMesh("firelily");
        });

        static Mesh SteamVent() => Cached("fire_vent", () =>
        {
            var mb = new MeshBuilder();
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                mb.Ellipsoid(new Vector3(Mathf.Cos(a) * 0.55f, 0.08f, Mathf.Sin(a) * 0.55f), new Vector3(0.28f, 0.2f, 0.24f), 4, 6, d => Color.Lerp(H("#3E3438"), H("#7A6A62"), d.y * 0.5f + 0.5f));
            }
            mb.Disc(new Vector3(0, 0.05f, 0), 0.45f, 10, H("#2A1E1E"), true);
            mb.FlatShade();
            return mb.ToMesh("vent");
        });

        // ------------------------------------------------------------------ helpers

        static List<Vector2> Spline(List<Vector2> path, int sub)
        {
            var list = new List<Vector2>();
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 p0 = path[Mathf.Max(0, i - 1)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(path.Count - 1, i + 2)];
                for (int k = 0; k < sub; k++)
                {
                    float t = k / (float)sub, t2 = t * t, t3 = t2 * t;
                    list.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            list.Add(path[path.Count - 1]);
            return list;
        }

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Invisible wall along a lava segment (obstacle layer: blocks the tamer and carves the NavMesh).</summary>
        static void SegmentBlocker(IsleBuildContext ctx, Vector2 a, Vector2 b, float halfWidth)
        {
            Vector2 mid = (a + b) * 0.5f;
            float len = (b - a).magnitude;
            if (len < 0.05f) return;
            var go = new GameObject("LavaBlocker");
            go.transform.SetParent(ctx.Root, false);
            go.transform.localPosition = new Vector3(mid.x, ctx.Shape.LocalHeight(mid), mid.y);
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(b.x - a.x, 0, b.y - a.y));
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(halfWidth * 2f + 0.3f, 8f, len + halfWidth);
            bc.center = new Vector3(0, 2.5f, 0);
            go.layer = IslandBuilder.ObstacleLayer;
        }

        static void PoolBlocker(IsleBuildContext ctx, Vector2 c, float r)
        {
            var go = new GameObject("LavaPoolBlocker");
            go.transform.SetParent(ctx.Root, false);
            go.transform.localPosition = new Vector3(c.x, ctx.Shape.LocalHeight(c), c.y);
            var cc = go.AddComponent<CapsuleCollider>();
            cc.radius = r + 0.2f;
            cc.height = 2f * r + 6f;
            cc.center = new Vector3(0, 2.5f, 0);
            go.layer = IslandBuilder.ObstacleLayer;
        }

        static Light PointLight(Transform parent, Vector3 world, Color c, float range, float intensity)
        {
            var l = new GameObject("LavaLight").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = world;
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        static Gradient Fade(Color c, float peak = 0.15f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, peak), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) });
            return g;
        }

        /// <summary>Glowing sparks drifting upward from a box-shaped area.</summary>
        static ParticleSystem Embers(Transform parent, Vector3 world, Vector3 size, int max, float rate, float speed = 0.7f, float sizeMul = 1f)
        {
            var ps = VfxFactory.Make("Embers", parent, Vector3.zero, ParticleGlow(new Color(1f, 0.58f, 0.2f, 1f), 2.2f));
            ps.transform.position = world;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f * sizeMul, 0.13f * sizeMul);
            main.maxParticles = max;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = size;
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f); vel.y = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed * 1.3f); vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.45f; noise.frequency = 0.5f; noise.scrollSpeed = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.1f);
            ps.Play();
            return ps;
        }

        /// <summary>Soft rising smoke or steam.</summary>
        static ParticleSystem Smoke(Transform parent, Vector3 world, float radius, Color tint, int max, float rate, float rise = 0.9f, float size = 1.2f)
        {
            var ps = VfxFactory.Make("Smoke", parent, Vector3.zero, ParticleSoft(tint));
            ps.transform.position = world;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = max;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(-90, 0, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.05f, 0.2f); vel.y = new ParticleSystem.MinMaxCurve(rise * 0.7f, rise * 1.2f); vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.1f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.8f));
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.25f);
            ps.Play();
            return ps;
        }

        /// <summary>A lava ribbon (water shader, flowing) over a dark crust with a hot inner rim and crusty lumps.</summary>
        static void LavaRibbon(IsleBuildContext ctx, List<Vector2> raw, float width, Material lava, int seed)
        {
            var pts = Spline(raw, 6);
            var shape = ctx.Shape;
            var mb = new MeshBuilder();
            var crust = new MeshBuilder();
            var rng = new Rng(seed);
            float along = 0f;
            int pl = -1, pc = -1, pr = -1;
            int[] prevCrust = null;
            Color hot = H("#D8481C"), outer = H("#2A2224");
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) along += (pts[i] - pts[i - 1]).magnitude;
                Vector2 dir = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                Vector2 side = new Vector2(-dir.y, dir.x);
                float w = width * (0.88f + 0.24f * Noise.Fbm2(pts[i].x * 0.35f, pts[i].y * 0.35f, 2, 3f));
                w *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(along / 2.5f));
                Vector2 l = pts[i] + side * w * 0.5f, r = pts[i] - side * w * 0.5f;
                float v = along * 0.3f;
                int il = mb.AddVertex(new Vector3(l.x, shape.LocalHeight(l) + 0.08f, l.y), Vector3.up, Color.white, new Vector2(0f, v));
                int ic = mb.AddVertex(new Vector3(pts[i].x, shape.LocalHeight(pts[i]) + 0.1f, pts[i].y), Vector3.up, Color.white, new Vector2(0.5f, v));
                int ir = mb.AddVertex(new Vector3(r.x, shape.LocalHeight(r) + 0.08f, r.y), Vector3.up, Color.white, new Vector2(1f, v));
                if (i > 0)
                {
                    mb.AddTriangle(pl, il, ic); mb.AddTriangle(pl, ic, pc);
                    mb.AddTriangle(pc, ic, ir); mb.AddTriangle(pc, ir, pr);
                }
                pl = il; pc = ic; pr = ir;

                // Crust: outer L, inner L, inner R, outer R.
                float cw = w * 0.5f + 0.6f + Noise.Fbm2(pts[i].x * 0.5f + 3f, pts[i].y * 0.5f, 2, 4f) * 0.35f;
                Vector2 oL = pts[i] + side * cw, iL = pts[i] + side * (w * 0.5f - 0.12f), iR = pts[i] - side * (w * 0.5f - 0.12f), oR = pts[i] - side * cw;
                var ring = new[]
                {
                    crust.AddVertex(new Vector3(oL.x, shape.LocalHeight(oL) + 0.03f, oL.y), Vector3.up, outer, Vector2.zero),
                    crust.AddVertex(new Vector3(iL.x, shape.LocalHeight(iL) + 0.07f, iL.y), Vector3.up, hot, Vector2.zero),
                    crust.AddVertex(new Vector3(iR.x, shape.LocalHeight(iR) + 0.07f, iR.y), Vector3.up, hot, Vector2.zero),
                    crust.AddVertex(new Vector3(oR.x, shape.LocalHeight(oR) + 0.03f, oR.y), Vector3.up, outer, Vector2.zero),
                };
                if (prevCrust != null)
                {
                    crust.AddTriangle(prevCrust[0], ring[0], ring[1]); crust.AddTriangle(prevCrust[0], ring[1], prevCrust[1]);
                    crust.AddTriangle(prevCrust[2], ring[2], ring[3]); crust.AddTriangle(prevCrust[2], ring[3], prevCrust[3]);
                }
                prevCrust = ring;
                // Crusty lumps along both banks.
                if (i % 2 == 0)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        if (!rng.Chance(0.7f)) continue;
                        Vector2 q = pts[i] + side * s * (w * 0.5f + rng.Range(0.1f, 0.5f));
                        float sz = rng.Range(0.18f, 0.4f);
                        crust.Ellipsoid(new Vector3(q.x, shape.LocalHeight(q) + sz * 0.2f, q.y), new Vector3(sz, sz * 0.6f, sz * 0.9f), 3, 5,
                            d => Color.Lerp(outer, H("#5A4844"), d.y * 0.5f + 0.5f));
                    }
            }
            var go = MeshObject("Lava", ctx.Root, mb.ToMesh("LavaStream"), lava);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
            crust.FlatShade();
            MeshObject("LavaCrust", ctx.Root, crust.ToMesh("LavaCrust"), CrustMat);
        }

        /// <summary>A roundish lava pool with a crust ring, glow light, sparks and heat shimmer.</summary>
        static void LavaPool(IsleBuildContext ctx, Vector2 c, float radius, int seed, bool light = true)
        {
            var shape = ctx.Shape;
            var mb = new MeshBuilder();
            var crust = new MeshBuilder();
            const int segs = 28;
            int center = mb.AddVertex(new Vector3(c.x, shape.LocalHeight(c) + 0.1f, c.y), Vector3.up, Color.white, new Vector2(0.5f, 0.5f) * radius);
            int[] inner = new int[segs + 1], outerRing = new int[segs + 1], hotRing = new int[segs + 1];
            for (int s = 0; s <= segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float r = radius * (1f + (Noise.Fbm2(d.x * 1.6f + seed, d.y * 1.6f, 2, 4f) - 0.5f) * 0.35f);
                Vector2 p = c + d * r;
                inner[s] = mb.AddVertex(new Vector3(p.x, shape.LocalHeight(p) + 0.08f, p.y), Vector3.up, Color.white, (new Vector2(0.5f, 0.5f) + d * 0.5f) * radius);
                Vector2 h = c + d * (r - 0.15f), o = c + d * (r + 0.7f + Noise.Fbm2(d.x * 3f, d.y * 3f + seed, 2, 5f) * 0.4f);
                hotRing[s] = crust.AddVertex(new Vector3(h.x, shape.LocalHeight(h) + 0.07f, h.y), Vector3.up, H("#D8481C"), Vector2.zero);
                outerRing[s] = crust.AddVertex(new Vector3(o.x, shape.LocalHeight(o) + 0.03f, o.y), Vector3.up, H("#2A2224"), Vector2.zero);
            }
            for (int s = 0; s < segs; s++)
            {
                mb.AddTriangle(center, inner[s + 1], inner[s]);
                crust.AddTriangle(hotRing[s], hotRing[s + 1], outerRing[s + 1]);
                crust.AddTriangle(hotRing[s], outerRing[s + 1], outerRing[s]);
            }
            var rng = new Rng(seed);
            int lumps = Mathf.RoundToInt(radius * 6f);
            for (int i = 0; i < lumps; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f);
                Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + rng.Range(0.1f, 0.6f));
                float sz = rng.Range(0.2f, 0.5f);
                crust.Ellipsoid(new Vector3(q.x, shape.LocalHeight(q) + sz * 0.2f, q.y), new Vector3(sz, sz * 0.6f, sz * 0.85f), 3, 5, d => Color.Lerp(H("#2A2224"), H("#5A4844"), d.y * 0.5f + 0.5f));
            }
            MeshObject("LavaPool", ctx.Root, mb.ToMesh("LavaPool"), PoolLava);
            crust.FlatShade();
            MeshObject("LavaPoolCrust", ctx.Root, crust.ToMesh("LavaPoolCrust"), CrustMat);
            PoolBlocker(ctx, c, radius);
            Vector3 w = ctx.Shape.OnGroundLocal(c.x, c.y);
            Embers(ctx.Root, w + Vector3.up * 0.3f, new Vector3(radius * 1.6f, 0.2f, radius * 1.6f), 40, 7f);
            if (light) PointLight(ctx.Root, w + Vector3.up * 1.2f, H("#FF7A30"), radius * 3.2f + 2f, 1.6f);
        }

        /// <summary>A sheet of lava pouring down (cliff edge, rim, curtain). Points run top → bottom.</summary>
        static void LavaSheet(Transform parent, IList<Vector3> spine, Vector3 side, float widthTop, float widthBottom, string name)
        {
            var mb = new MeshBuilder();
            float along = 0f;
            int pl = -1, pr = -1;
            for (int i = 0; i < spine.Count; i++)
            {
                if (i > 0) along += (spine[i] - spine[i - 1]).magnitude;
                float t = i / (float)(spine.Count - 1);
                float w = Mathf.Lerp(widthTop, widthBottom, t) * 0.5f;
                Vector3 n = Vector3.Cross(side, i < spine.Count - 1 ? spine[i + 1] - spine[i] : spine[i] - spine[i - 1]).normalized;
                // UVs in metres (x 0.35) so the flow pattern keeps its scale on wide sheets too.
                int l = mb.AddVertex(spine[i] + side * w, n, Color.white, new Vector2(-w * 0.35f, along * 0.35f));
                int r = mb.AddVertex(spine[i] - side * w, n, Color.white, new Vector2(w * 0.35f, along * 0.35f));
                if (i > 0) { mb.AddTriangle(pl, l, r); mb.AddTriangle(pl, r, pr); }
                pl = l; pr = r;
            }
            MeshObject(name, parent, mb.ToMesh(name), FallLava);
        }

        // ------------------------------------------------------------------ content

        public override void Populate(IsleBuildContext ctx)
        {
            var rng = ctx.Rng;
            var basaltMat = BasaltMat;

            // Flame trees and charred snags.
            var flame = new[] { FlameTree(0, 4f), FlameTree(1, 4f), FlameTree(2, 4.4f), FlameTree(4, 6f) };
            var snags = new[] { CharredTree(0), CharredTree(1), CharredTree(2), CharredTree(3) };
            int trees = Mathf.RoundToInt(95 * ctx.Density);
            for (int i = 0, tries = 0; i < trees && tries < trees * 8; tries++)
            {
                if (!ctx.TryRandomPoint(3.4f, out var p, 2.6f)) continue;
                int level = ctx.Shape.LevelAt(p);
                bool burnt = rng.Chance(level >= 1 ? 0.6f : 0.4f);
                if (burnt) ctx.Tree(snags[rng.Range(0, snags.Length)], p, rng.Range(0f, 360f), rng.Range(0.85f, 1.25f), 0.25f, SnagMat);
                else
                {
                    var t = flame[rng.Range(0, flame.Length)];
                    var go = ctx.Tree(t.tree, p, rng.Range(0f, 360f), rng.Range(0.85f, 1.1f) * (level == 2 ? 0.85f : 1f), 0.35f);
                    if (t.leaves != null) PropFactory.Spawn("Leaves", t.leaves, MaterialLibrary.Foliage(), Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
                }
                i++;
            }

            // Basalt column clusters, taller on the terraces.
            int columns = Mathf.RoundToInt(55 * ctx.Density);
            for (int i = 0; i < columns; i++)
            {
                if (!ctx.TryRandomPoint(3.2f, out var p, 2.4f)) continue;
                int level = ctx.Shape.LevelAt(p);
                float tall = level >= 1 ? rng.Range(1.6f, 3.4f) : rng.Range(0.9f, 2.4f);
                ctx.Prop("Basalt", BasaltCluster(rng.Range(0, 6), Mathf.Round(tall * 2f) * 0.5f), basaltMat, p, rng.Range(0f, 360f), rng.Range(0.85f, 1.2f), 1.1f, 0.05f);
            }

            // Scatter: lava rocks, ash mounds, fire crystals, obsidian, fire lilies and dry scrub.
            var rocks = new[] { PropFactory.Rock(0, H("#4A3E40"), false), PropFactory.Rock(1, H("#5A4A48"), false), PropFactory.Rock(2, H("#3E3438"), false) };
            var rockMat = MaterialLibrary.RockMat("fire_rock", 0.55f, 0f);
            var crystals = new[] { PropFactory.CrystalCluster(0, H("#E8461A"), H("#FFC04A")), PropFactory.CrystalCluster(1, H("#FF6A2A"), H("#FFE07A")) };
            var obsidian = new[] { PropFactory.CrystalCluster(2, H("#1E1824"), H("#5A3E7A")), PropFactory.CrystalCluster(3, H("#2A2030"), H("#7A4E8A")) };
            int scatter = Mathf.RoundToInt(300 * ctx.Density);
            for (int i = 0; i < scatter; i++)
            {
                if (!ctx.TryRandomPoint(1.4f, out var p, 1.4f)) continue;
                float pick = rng.Value;
                if (pick < 0.32f)
                {
                    float s = rng.Range(0.5f, 1.7f);
                    ctx.Prop("LavaRock", rocks[rng.Range(0, rocks.Length)], rockMat, p, rng.Range(0f, 360f), s, s > 1.1f ? 0.45f * s : 0f, 0.12f);
                }
                else if (pick < 0.46f) ctx.Prop("Basalt", BasaltCluster(rng.Range(0, 6), 1f), BasaltMat, p, rng.Range(0f, 360f), rng.Range(0.45f, 0.7f), 0f, 0.05f);
                else if (pick < 0.58f) ctx.Prop("FireCrystal", crystals[rng.Range(0, crystals.Length)], FireCrystalMat, p, rng.Range(0f, 360f), rng.Range(0.5f, 0.95f), 0f, 0.05f);
                else if (pick < 0.68f) ctx.Prop("Obsidian", obsidian[rng.Range(0, obsidian.Length)], ObsidianMat, p, rng.Range(0f, 360f), rng.Range(0.5f, 1.0f), 0f, 0.05f);
                else if (pick < 0.86f) ctx.Prop("FireLilies", FireLilies(rng.Range(0, 4)), Vt, p, rng.Range(0f, 360f), rng.Range(0.9f, 1.4f), 0f, 0.02f);
                else
                {
                    int v = rng.Range(0, 4);
                    var go = ctx.Prop("DryScrub", DryBush(v), MaterialLibrary.BushMat, p, rng.Range(0f, 360f), rng.Range(0.6f, 1.1f), 0f, 0.05f);
                    var lv = DryBushLeaves(v);
                    if (lv != null) PropFactory.Spawn("Leaves", lv, MaterialLibrary.Foliage(), Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
                }
            }

            GlowingCracks(ctx, Mathf.RoundToInt(90 * ctx.Density));
            GroundDetail(ctx, Mathf.RoundToInt(3600 * ctx.Density), Mathf.RoundToInt(2600 * ctx.Density));

            // Steam vents.
            for (int i = 0; i < 7; i++)
            {
                if (!ctx.TryRandomPoint(4f, out var p, 3f)) continue;
                ctx.Prop("SteamVent", SteamVent(), basaltMat, p, rng.Range(0f, 360f), rng.Range(0.9f, 1.3f), 0f, 0.05f);
                Smoke(ctx.Root, ctx.Shape.OnGroundLocal(p.x, p.y) + Vector3.up * 0.2f, 0.3f, new Color(0.92f, 0.88f, 0.86f, 0.35f), 30, 5f, 1.2f, 0.9f);
            }
        }

        /// <summary>One crack segment: a dark scorched band with a thin glowing core.</summary>
        static void CrackSegment(MeshBuilder dark, MeshBuilder glow, Vector3 a, Vector3 b, float w)
        {
            Vector3 d = b - a; d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) return;
            Vector3 side = new Vector3(-d.z, 0, d.x).normalized;
            void Strip(MeshBuilder mb, float half, float lift, Color c)
            {
                Vector3 s0 = side * half;
                int i0 = mb.AddVertex(a + s0 + Vector3.up * lift, Vector3.up, c, Vector2.zero), i1 = mb.AddVertex(b + s0 + Vector3.up * lift, Vector3.up, c, Vector2.zero);
                int i2 = mb.AddVertex(b - s0 + Vector3.up * lift, Vector3.up, c, Vector2.zero), i3 = mb.AddVertex(a - s0 + Vector3.up * lift, Vector3.up, c, Vector2.zero);
                mb.AddTriangle(i0, i1, i2); mb.AddTriangle(i0, i2, i3);
            }
            Strip(dark, w * 1.9f, 0.025f, H("#2E2222"));
            Strip(glow, w * 0.5f, 0.035f, Color.white);
        }

        /// <summary>Thin zig-zag cracks of glowing lava in the ground (dark band + glowing core), merged meshes.</summary>
        static void GlowingCracks(IsleBuildContext ctx, int count)
        {
            var dark = new MeshBuilder();
            var glow = new MeshBuilder();
            var rng = ctx.Rng;
            for (int i = 0; i < count; i++)
            {
                if (!ctx.TryRandomPoint(1.6f, out var p, 2f)) continue;
                float a = rng.Range(0f, Mathf.PI * 2f);
                int segs = rng.Range(3, 7);
                Vector2 q = p;
                float w = rng.Range(0.05f, 0.09f);
                for (int s = 0; s < segs; s++)
                {
                    a += rng.Range(-0.9f, 0.9f);
                    Vector2 n = q + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rng.Range(0.35f, 0.75f);
                    float k = s == segs - 1 ? 0.5f : 1f;
                    CrackSegment(dark, glow, new Vector3(q.x, ctx.Shape.LocalHeight(q), q.y), new Vector3(n.x, ctx.Shape.LocalHeight(n), n.y), w * k);
                    // A little side branch now and then.
                    if (rng.Chance(0.3f))
                    {
                        float ba = a + rng.Range(0.7f, 1.3f) * (rng.Chance(0.5f) ? 1f : -1f);
                        Vector2 bq = q + new Vector2(Mathf.Cos(ba), Mathf.Sin(ba)) * rng.Range(0.25f, 0.45f);
                        CrackSegment(dark, glow, new Vector3(q.x, ctx.Shape.LocalHeight(q), q.y), new Vector3(bq.x, ctx.Shape.LocalHeight(bq), bq.y), w * 0.55f);
                    }
                    q = n;
                }
            }
            if (dark.VertexCount > 0) MeshObject("CrackBands", ctx.Root, dark.ToMesh("CrackBands"), CrustMat);
            if (glow.VertexCount > 0) MeshObject("GlowCracks", ctx.Root, glow.ToMesh("GlowCracks"), GlowCrackMat);
        }

        /// <summary>Ground detail, chunked like the builder's grass: golden dry-grass tufts in patches and dark cinders.</summary>
        static void GroundDetail(IsleBuildContext ctx, int tufts, int cinders)
        {
            var shape = ctx.Shape;
            var bounds = shape.LocalBounds();
            const float chunk = 30f;
            int gx = Mathf.Max(1, Mathf.CeilToInt((bounds.z - bounds.x) / chunk)), gz = Mathf.Max(1, Mathf.CeilToInt((bounds.w - bounds.y) / chunk));
            var grass = new MeshBuilder[gx * gz];
            var stones = new MeshBuilder[gx * gz];
            var rng = new Rng(ctx.Def.seed * 37 + 11);
            int Cell(Vector2 p) => Mathf.Clamp(Mathf.FloorToInt((p.y - bounds.y) / chunk), 0, gz - 1) * gx + Mathf.Clamp(Mathf.FloorToInt((p.x - bounds.x) / chunk), 0, gx - 1);
            for (int i = 0; i < tufts; i++)
            {
                Vector2 p = new Vector2(rng.Range(bounds.x, bounds.z), rng.Range(bounds.y, bounds.w));
                if (!shape.InsideLand(p, 0.8f) || ctx.IsReserved(p, -0.3f)) continue;
                if (Noise.Fbm2(p.x * 0.06f + 9f, p.y * 0.06f, 3, 7f) < 0.47f) continue;
                int ci = Cell(p);
                var mb = grass[ci] ?? (grass[ci] = new MeshBuilder());
                PropFactory.AddGrassTuft(mb, new Vector3(p.x, shape.LocalHeight(p), p.y), rng, rng.Vary(H("#8A6A3A"), 0.05f), rng.Vary(H("#E8C878"), 0.06f), rng.Range(0.75f, 1.25f));
            }
            for (int i = 0; i < cinders; i++)
            {
                Vector2 p = new Vector2(rng.Range(bounds.x, bounds.z), rng.Range(bounds.y, bounds.w));
                if (!shape.InsideLand(p, 0.6f) || ctx.IsReserved(p, -0.4f)) continue;
                int ci = Cell(p);
                var mb = stones[ci] ?? (stones[ci] = new MeshBuilder());
                float r = rng.Range(0.05f, 0.16f);
                Color c = rng.Chance(0.75f) ? rng.Vary(H("#3E3436"), 0.04f) : rng.Vary(H("#8A5A44"), 0.05f);
                mb.Ellipsoid(new Vector3(p.x, shape.LocalHeight(p) + r * 0.25f, p.y), new Vector3(r, r * 0.6f, r * rng.Range(0.7f, 1.2f)), 2, 5, _ => c);
            }
            var mat = MaterialLibrary.Toon("fire_dry_grass", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Wind = 1f, RampSmooth = 0.2f, Shade = new Color(0.74f, 0.64f, 0.62f), Paint = 0.7f, Translucency = 0.25f });
            for (int i = 0; i < grass.Length; i++)
            {
                if (grass[i] != null && grass[i].VertexCount > 0) MeshObject("DryGrass" + i, ctx.Root, grass[i].ToMesh("DryGrass" + i), mat).GetComponent<MeshRenderer>().receiveShadows = true;
                if (stones[i] != null && stones[i].VertexCount > 0) { stones[i].FlatShade(); MeshObject("Cinders" + i, ctx.Root, stones[i].ToMesh("Cinders" + i), CrustMat).GetComponent<MeshRenderer>().receiveShadows = true; }
            }
        }

        /// <summary>The builder puts crystal and ore nodes on a mossy forest rock; give them dark basalt instead.</summary>
        static void DressGatherNodes(IsleBuildContext ctx)
        {
            var nodes = ctx.Root.Find("Gatherables");
            if (nodes == null) return;
            var mesh = PropFactory.Rock(9, H("#4A3E40"), false);
            var mat = MaterialLibrary.RockMat("fire_rock", 0.55f, 0f);
            foreach (var mf in nodes.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.gameObject.name != "Rock") continue;
                mf.sharedMesh = mesh;
                mf.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        public override void Landmarks(IsleBuildContext ctx)
        {
            EnsureLava(ctx);
            DressGatherNodes(ctx);
            BuildLava(ctx);
            DragonHead(ctx);
            EmberSpring(ctx);
            EmberShrine(ctx);
        }

        void BuildLava(IsleBuildContext ctx)
        {
            int seed = 0;
            foreach (var s in Streams)
            {
                var pts = StreamPoints(ctx, s);
                LavaRibbon(ctx, pts, s.W, StreamLava, 100 + seed++);
                for (int i = 0; i + 1 < pts.Count; i++) SegmentBlocker(ctx, pts[i], pts[i + 1], s.W * 0.5f + 0.2f);
                Vector2 mid = pts[pts.Count / 2];
                PointLight(ctx.Root, ctx.Shape.OnGroundLocal(mid.x, mid.y) + Vector3.up * 1.5f, H("#FF7A30"), 9f, 1.5f);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    Vector3 wa = ctx.Shape.OnGroundLocal((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f);
                    Embers(ctx.Root, wa + Vector3.up * 0.3f, new Vector3(s.W, 0.2f, (b - a).magnitude), 18, 3f);
                }

                if (s.Plateau && PlateauFall(ctx, s, out var pl, out var dir, out float R))
                {
                    // Over the lip of the plateau wall and down the cliff into a splash pool.
                    float hTop = ctx.Shape.LocalHeight(pl.C + dir * (R - pl.Data.cliff - 0.6f));
                    float hLow = ctx.Shape.LocalHeight(pl.C + dir * (R + 3f));
                    Vector3 P(float r, float y) { Vector2 q = pl.C + dir * r; return new Vector3(q.x, y, q.y); }
                    var spine = new List<Vector3>
                    {
                        P(R - pl.Data.cliff - 0.6f, hTop + 0.1f), P(R - 0.6f, hTop + 0.14f), P(R + 0.55f, hTop - 0.25f),
                        P(R + 1.15f, Mathf.Lerp(hTop, hLow, 0.45f)), P(R + 1.5f, hLow + 0.6f), P(R + 2.2f, hLow + 0.05f), P(R + 3f, hLow + 0.05f)
                    };
                    Vector3 side = new Vector3(-dir.y, 0, dir.x);
                    LavaSheet(ctx.Root, spine, side, s.W * 1.05f, s.W * 1.3f, "LavaFall");
                    Vector2 splash = pl.C + dir * (R + 3.8f);
                    LavaPool(ctx, splash, SplashRadius, 41);
                    Vector3 sw = ctx.Shape.OnGroundLocal(splash.x, splash.y);
                    Smoke(ctx.Root, sw + Vector3.up * 0.3f, 1.4f, new Color(0.95f, 0.9f, 0.88f, 0.3f), 40, 7f, 1.4f, 1.4f);
                    Embers(ctx.Root, ctx.Shape.Origin + P(R + 1f, Mathf.Lerp(hTop, hLow, 0.5f)), new Vector3(s.W * 1.4f, hTop - hLow, 1.4f), 40, 9f, 0.6f);
                    PointLight(ctx.Root, ctx.Shape.Origin + P(R + 1.2f, Mathf.Lerp(hTop, hLow, 0.4f)), H("#FF8A30"), 10f, 2f);
                }
                else if (s.Rim)
                {
                    // Spills off the rim and thins out as it falls towards the clouds.
                    Vector2 end = pts[pts.Count - 1];
                    Vector2 d = (end - pts[pts.Count - 2]).normalized;
                    float y0 = ctx.Shape.LocalHeight(end - d * 0.3f);
                    var spine = new List<Vector3>();
                    for (int i = 0; i <= 10; i++)
                    {
                        float t = i / 10f;
                        Vector2 q = end + d * (0.4f + t * 3.5f + t * t * 2f);
                        spine.Add(new Vector3(q.x, y0 + 0.1f - t * t * 26f - t * 2f, q.y));
                    }
                    LavaSheet(ctx.Root, spine, new Vector3(-d.y, 0, d.x), s.W, 0.3f, "LavaRimFall");
                    PointLight(ctx.Root, ctx.Shape.OnGroundLocal(end.x, end.y) + Vector3.up * 0.5f, H("#FF7A30"), 8f, 1.6f);
                }
            }
            int k = 0;
            foreach (var p in Pools) LavaPool(ctx, new Vector2(p.x, p.y), p.z, 60 + k++);
        }

        /// <summary>Dragon Head Rock: a huge carved basalt dragon head with glowing eyes, drooling lava into a pool.</summary>
        static void DragonHead(IsleBuildContext ctx)
        {
            var pt = ctx.Def.Point("dragon_head");
            if (pt == null) return;
            Vector2 c = new Vector2(pt.x, pt.z);
            ctx.Reserve(c, 8f);
            var rock = new MeshBuilder();
            var glow = new MeshBuilder();
            var pupils = new MeshBuilder();
            Color dark = H("#3C3236"), mid = H("#5A4A4C"), light = H("#8A7670");
            Func<Vector3, Color> shade = d => Color.Lerp(dark, Color.Lerp(mid, light, Mathf.Clamp01(d.y)), d.y * 0.5f + 0.5f);
            Func<Vector3, float> lumpy = d => 1f + (Noise.Fbm3(d * 2.2f + Vector3.one * 7f, 2, 7) - 0.5f) * 0.14f;
            rock.Ellipsoid(new Vector3(0, 0.7f, -4.0f), new Vector3(2.5f, 2.3f, 3.0f), 6, 9, shade, lumpy);          // neck
            rock.Ellipsoid(new Vector3(0, 2.8f, -0.5f), new Vector3(2.5f, 2.2f, 2.8f), 7, 10, shade, lumpy);         // skull
            rock.Ellipsoid(new Vector3(0, 2.25f, 2.7f), new Vector3(1.75f, 1.2f, 2.4f), 6, 9, shade, lumpy);         // snout
            rock.Ellipsoid(new Vector3(0, 2.55f, 4.55f), new Vector3(1.1f, 0.7f, 0.8f), 5, 8, shade, lumpy);         // nose bump
            rock.Ellipsoid(new Vector3(0, 1.75f, 4.2f), new Vector3(1.5f, 0.6f, 1.35f), 5, 8, shade, lumpy);         // upper lip
            rock.Ellipsoid(new Vector3(0, 0.5f, 3.4f), new Vector3(1.45f, 0.55f, 1.9f), 5, 8, shade, lumpy);         // lower jaw
            for (int s = -1; s <= 1; s += 2)
            {
                rock.Ellipsoid(new Vector3(1.2f * s, 3.85f, 1.4f), new Vector3(0.9f, 0.42f, 0.9f), 4, 7, shade, lumpy);           // brow
                rock.Ellipsoid(new Vector3(0.55f * s, 3.0f, 5.05f), new Vector3(0.24f, 0.18f, 0.2f), 4, 6, _ => H("#1E1618"));      // nostril
                rock.Tube(new List<Vector3> { new Vector3(1.35f * s, 4.2f, -0.6f), new Vector3(1.8f * s, 5.5f, -1.3f), new Vector3(2.1f * s, 6.6f, -2.3f), new Vector3(2.0f * s, 7.2f, -3.2f) },
                    new List<float> { 0.6f, 0.42f, 0.22f, 0.04f }, 7, (t, a) => Color.Lerp(mid, light, t), true, true);                // horns
                for (int k = 0; k < 3; k++)
                {
                    rock.Matrix = Matrix4x4.TRS(new Vector3(2.15f * s, 2.6f - k * 0.55f, -0.6f - k * 0.5f), Quaternion.Euler(-20f, 0, -(70f + k * 8f) * s), Vector3.one);
                    rock.Cone(Vector3.zero, 0.42f - k * 0.08f, 1.5f - k * 0.3f, 5, mid, light);                                     // cheek frill
                    rock.ResetMatrix();
                }
                glow.Ellipsoid(new Vector3(1.3f * s, 3.2f, 2.1f), new Vector3(0.48f, 0.42f, 0.34f), 6, 8, _ => Color.white);       // eyes
                pupils.Ellipsoid(new Vector3(1.36f * s, 3.2f, 2.42f), new Vector3(0.13f, 0.32f, 0.05f), 4, 6, _ => H("#2A1208"));   // slit pupils
            }
            for (int i = 0; i < 5; i++)
            {
                rock.Matrix = Matrix4x4.TRS(new Vector3(0, 4.7f - i * 0.5f, -1.5f - i * 1.2f), Quaternion.Euler(-30f, 0, 0), Vector3.one);
                rock.Cone(Vector3.zero, 0.42f - i * 0.04f, 1.4f - i * 0.14f, 5, mid, light);                                     // back spikes
                rock.ResetMatrix();
            }
            for (int i = 0; i < 6; i++)
            {
                float x = -1.05f + i * 0.42f;
                rock.Matrix = Matrix4x4.TRS(new Vector3(x, 1.25f, 4.85f - Mathf.Abs(x) * 0.5f), Quaternion.Euler(180f, 0, 0), Vector3.one);
                rock.Cone(Vector3.zero, 0.13f, 0.4f, 4, H("#E8DCC8"), H("#FFF6E6"));                                               // teeth
                rock.ResetMatrix();
            }
            rock.FlatShade();
            var lava = new MeshBuilder();
            lava.Ellipsoid(new Vector3(0, 1.0f, 3.8f), new Vector3(1.25f, 0.35f, 1.55f), 5, 9, _ => Color.white);                 // lava in the mouth
            var stone = MaterialLibrary.Toon("fire_dragon_head", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.9f, Paint = 0.85f, RampSmooth = 0.1f, Shade = new Color(0.72f, 0.62f, 0.62f), Rim = new Color(1f, 0.8f, 0.6f, 0.2f) });
            var root = ctx.Prop("DragonHead", rock.ToMesh("DragonHead"), stone, c, DragonYaw, 1f, 0f, 0.4f);
            root.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            PropFactory.Spawn("Eyes", glow.ToMesh("DragonHeadEyes"), MaterialLibrary.Emissive("fire_dragon_eyes", H("#FFE07A"), H("#FFB030") * 1.8f), Vector3.zero, Quaternion.identity, Vector3.one, root.transform, false);
            PropFactory.Spawn("Pupils", pupils.ToMesh("DragonHeadPupils"), MaterialLibrary.VertexToon(0.3f), Vector3.zero, Quaternion.identity, Vector3.one, root.transform, false);
            PropFactory.Spawn("MouthLava", lava.ToMesh("DragonMouthLava"), MaterialLibrary.Emissive("fire_mouth_lava", H("#FFA040"), H("#FF5A12") * 1.8f), Vector3.zero, Quaternion.identity, Vector3.one, root.transform, false);
            foreach (var (pos, r) in new[] { (new Vector3(0, 0, 0), 3.3f), (new Vector3(0, 0, 3.4f), 2.1f), (new Vector3(0, 0, -4f), 2.7f) })
            {
                var col = new GameObject("HeadCollider");
                col.transform.SetParent(root.transform, false);
                col.transform.localPosition = pos;
                var cc = col.AddComponent<CapsuleCollider>();
                cc.radius = r; cc.height = 9f; cc.center = new Vector3(0, 3f, 0);
                col.layer = IslandBuilder.ObstacleLayer;
            }
            // Lava drools from the lower lip into a pool in front of the head.
            Transform t0 = root.transform;
            Vector3 O = ctx.Shape.Origin;
            Vector3 lip = t0.TransformPoint(new Vector3(0, 0.95f, 5.1f)) - O;
            Vector3 fwd = t0.forward; fwd.y = 0f; fwd.Normalize();
            Vector2 poolC = MouthPoolCenter(pt);
            float poolY = ctx.Shape.LocalHeight(poolC);
            LavaSheet(ctx.Root, new List<Vector3> { lip, lip + fwd * 0.5f + Vector3.down * 0.3f, lip + fwd * 0.9f + Vector3.up * (poolY + 0.3f - lip.y), lip + fwd * 1.7f + Vector3.up * (poolY + 0.08f - lip.y) },
                t0.right, 1.1f, 1.5f, "DragonDrool");
            LavaPool(ctx, poolC, MouthPool, 77);
            Vector3 head = ctx.Shape.OnGroundLocal(c.x, c.y);
            for (int s = -1; s <= 1; s += 2)
                Smoke(ctx.Root, t0.TransformPoint(new Vector3(0.55f * s, 3.1f, 5.1f)), 0.15f, new Color(0.62f, 0.56f, 0.56f, 0.35f), 20, 3f, 0.9f, 0.6f);
            PointLight(ctx.Root, t0.TransformPoint(new Vector3(0, 3.4f, 3.6f)), H("#FFB040"), 7f, 1.3f);
            Embers(ctx.Root, head + Vector3.up * 2f, new Vector3(9f, 3f, 9f), 30, 5f);
        }

        /// <summary>Ember Spring: a bubbling lava pool ringed by short basalt columns; its stream runs to the rim.</summary>
        static void EmberSpring(IsleBuildContext ctx)
        {
            var pt = ctx.Def.Point("ember_spring");
            if (pt == null) return;
            Vector2 c = new Vector2(pt.x, pt.z);
            ctx.Reserve(c, SpringRadius + 2.5f);
            LavaPool(ctx, c, SpringRadius, 23);
            var rng = new Rng(23);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + 0.6f;
                // Leave the south-east side open where the stream leaves.
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, -45f)) < 40f) continue;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (SpringRadius + 1.7f);
                ctx.Prop("SpringBasalt", BasaltCluster(rng.Range(0, 6), rng.Range(1.2f, 2.6f) > 2f ? 2.5f : 1.5f), BasaltMat, p, rng.Range(0f, 360f), 0.9f, 0.9f, 0.05f);
            }
            Vector3 w = ctx.Shape.OnGroundLocal(c.x, c.y);
            // Bubbles: bright blobs that pop up from the surface.
            var ps = VfxFactory.Make("LavaBubbles", ctx.Root, Vector3.zero, ParticleGlow(new Color(1f, 0.75f, 0.3f, 1f), 2.4f));
            ps.transform.position = w + Vector3.up * 0.15f;
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f); main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f); main.gravityModifier = 0.6f; main.maxParticles = 40;
            var em = ps.emission; em.rateOverTime = 12;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = SpringRadius * 0.75f; sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.1f);
            ps.Play();
            Smoke(ctx.Root, w + Vector3.up * 0.4f, SpringRadius * 0.7f, new Color(0.95f, 0.92f, 0.9f, 0.28f), 40, 6f, 1.1f, 1.6f);
        }

        /// <summary>Ember Shrine: a round stone floor, a ring of basalt pillars and a big brazier in the middle.</summary>
        static void EmberShrine(IsleBuildContext ctx)
        {
            var pt = ctx.Def.Point("fire_shrine");
            if (pt == null) return;
            Vector2 c = new Vector2(pt.x, pt.z);
            ctx.Reserve(c, 4.2f);
            var floor = new MeshBuilder();
            floor.Cylinder(new Vector3(0, -0.3f, 0), 3.2f, 0.45f, 16, H("#8A7468"));
            floor.Disc(new Vector3(0, 0.16f, 0), 2.6f, 16, H("#A08A7C"), true);
            floor.Disc(new Vector3(0, 0.17f, 0), 1.2f, 6, H("#C2563A"), true);
            floor.FlatShade();
            var go = ctx.Prop("ShrineFloor", floor.ToMesh("ShrineFloor"), MaterialLibrary.RockMat("fire_shrine_stone", 0.6f, 0f), c, 15f, 1f, 0f, 0f);
            var rng = new Rng(5);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 2.75f, 0, Mathf.Sin(a) * 2.75f);
                var pillar = new MeshBuilder();
                float h = i % 2 == 0 ? 2.6f : 2.1f;
                pillar.Cylinder(new Vector3(0, -0.2f, 0), 0.32f, h + 0.2f, 6, H("#463A3E"), false);
                pillar.Disc(new Vector3(0, h, 0), 0.32f, 6, H("#8A7670"), true);
                pillar.Box(new Vector3(0, h + 0.12f, 0), new Vector3(0.75f, 0.24f, 0.75f), H("#5A4A4A"), H("#9A8680"));
                pillar.FlatShade();
                var pg = PropFactory.Spawn("ShrinePillar", pillar.ToMesh("ShrinePillar"), BasaltMat, p, Quaternion.Euler(0, rng.Range(0f, 60f), 0), Vector3.one, go.transform);
                ctx.Collider(pg, 0.4f, 3f);
                PropFactory.Spawn("PillarFlame", Teardrop(0.16f), EmberGlowMat, new Vector3(0, h + 0.25f, 0), Quaternion.identity, Vector3.one, pg.transform, false);
            }
            Brazier(go.transform, Vector3.zero, 1.1f);
            var bc = new GameObject("BrazierCollider");
            bc.transform.SetParent(go.transform, false);
            ctx.Collider(bc, 0.7f, 2f);
            Embers(ctx.Root, ctx.Shape.OnGroundLocal(c.x, c.y) + Vector3.up * 2f, new Vector3(3f, 1.5f, 3f), 30, 6f);
        }

        /// <summary>A little emissive flame shape (pillar tops, braziers).</summary>
        static Mesh Teardrop(float r) => Cached("fire_teardrop_" + r.ToString("0.00"), () =>
        {
            var mb = new MeshBuilder();
            mb.Lathe(new List<Vector2> { new Vector2(0.01f, 0f), new Vector2(r, r * 0.9f), new Vector2(r * 0.75f, r * 1.9f), new Vector2(r * 0.3f, r * 2.8f), new Vector2(0.005f, r * 3.6f) }, 8,
                (t, u) => Color.Lerp(H("#FFE89A"), H("#FF8A2A"), t));
            return mb.ToMesh("teardrop");
        });

        /// <summary>Stone bowl on a short pedestal with a big flame, sparks and a warm light.</summary>
        static void Brazier(Transform parent, Vector3 local, float scale)
        {
            var mb = new MeshBuilder();
            mb.Cylinder(new Vector3(0, 0, 0), 0.32f, 0.7f, 8, H("#4A3E40"));
            mb.Lathe(new List<Vector2> { new Vector2(0.2f, 0.7f), new Vector2(0.62f, 0.85f), new Vector2(0.72f, 1.1f), new Vector2(0.62f, 1.12f), new Vector2(0.01f, 1.0f) }, 12,
                (t, u) => Color.Lerp(H("#5A4A48"), H("#8A7670"), t));
            mb.Disc(new Vector3(0, 1.04f, 0), 0.58f, 12, H("#FF6A2A"), true);
            mb.FlatShade();
            var go = PropFactory.Spawn("Brazier", mb.ToMesh("Brazier"), BasaltMat, local, Quaternion.identity, Vector3.one * scale, parent);
            var flame = PropFactory.Spawn("Flame", Teardrop(0.28f), EmberGlowMat, new Vector3(0, 1.0f, 0), Quaternion.identity, Vector3.one, go.transform, false);
            flame.AddComponent<FireFlameFlicker>();
            Embers(go.transform, go.transform.position + Vector3.up * 1.6f * scale, new Vector3(0.6f, 0.3f, 0.6f), 30, 8f, 1.2f);
            var l = PointLight(go.transform, go.transform.position + Vector3.up * 1.9f * scale, H("#FF9A40"), 8f * scale, 1.8f);
            l.gameObject.AddComponent<FireFlameFlicker>().Light = l;
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Vector3 o = ctx.Shape.Origin;
            Embers(ctx.Root, o + Vector3.up * 3f, new Vector3(110f, 6f, 110f), 260, 40f, 0.6f, 0.9f);
            // Soft ash flakes drifting down.
            var ash = VfxFactory.Make("AshFall", ctx.Root, Vector3.zero, ParticleSoft(new Color(0.85f, 0.8f, 0.78f, 0.55f)));
            ash.transform.position = o + Vector3.up * 12f;
            var main = ash.main; main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = 0.05f; main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f); main.maxParticles = 220; main.gravityModifier = 0.012f;
            var em = ash.emission; em.rateOverTime = 22;
            var sh = ash.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(110f, 2f, 110f);
            var noise = ash.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.3f;
            var col = ash.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.1f);
            ash.Play();
            VfxFactory.LightShafts(ctx.Root, o, 40f, 6, new Color(1f, 0.72f, 0.5f, 0.07f), ctx.Def.seed + 5);
            // A lazy plume of smoke above the Caldera.
            if (ctx.Def.boss != null) Smoke(ctx.Root, ctx.Shape.OnGroundLocal(ctx.Def.boss.x, ctx.Def.boss.z) + Vector3.up * 9f, 2.5f, new Color(0.55f, 0.48f, 0.48f, 0.3f), 40, 4f, 1.4f, 4f);
        }

        // ------------------------------------------------------------------ barriers and arena

        public override void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            if (b.style == "obsidian") ObsidianSpikes(b, parent);
            else LavaCurtain(b, parent);
        }

        /// <summary>Two basalt pillars and a lintel with a curtain of lava pouring between them.</summary>
        static void LavaCurtain(IsleBarrier b, Transform parent)
        {
            float half = b.width * 0.5f;
            var stone = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                stone.Cylinder(new Vector3((half + 0.25f) * s, -2.2f, 0), 0.62f, 6.4f, 6, H("#433739"), false);
                stone.Disc(new Vector3((half + 0.25f) * s, 4.2f, 0), 0.62f, 6, H("#8A7670"), true);
                stone.Cylinder(new Vector3((half + 0.95f) * s, -2.2f, 0.3f), 0.4f, 5.0f, 6, H("#3C3236"), false);
                stone.Disc(new Vector3((half + 0.95f) * s, 2.8f, 0.3f), 0.4f, 6, H("#7A6862"), true);
            }
            stone.Box(new Vector3(0, 4.05f, 0), new Vector3(b.width + 2.2f, 0.75f, 1.1f), H("#4A3D3F"), H("#7A6A66"));
            stone.Box(new Vector3(0, 3.62f, 0), new Vector3(b.width + 0.6f, 0.18f, 0.7f), H("#E05A22"));
            stone.FlatShade();
            PropFactory.Spawn("Pillars", stone.ToMesh("LavaCurtainStone"), BasaltMat, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            // The curtain: a gently bulging sheet from the lintel to below the ramp surface.
            var spine = new List<Vector3> { new Vector3(0, 3.6f, 0.05f), new Vector3(0, 2.6f, 0.22f), new Vector3(0, 1.4f, 0.28f), new Vector3(0, 0.4f, 0.22f), new Vector3(0, -0.4f, 0.1f) };
            LavaSheet(parent, spine, Vector3.right, b.width + 0.4f, b.width + 0.3f, "LavaCurtain");
            var splash = new MeshBuilder();
            splash.Ellipsoid(new Vector3(0, 0.02f, 0.5f), new Vector3(half + 0.2f, 0.08f, 0.75f), 4, 16, _ => Color.white);
            PropFactory.Spawn("Splash", splash.ToMesh("LavaCurtainSplash"), MaterialLibrary.Emissive("fire_splash", H("#FFB347"), H("#FF6A1A") * 2.2f), Vector3.zero, Quaternion.identity, Vector3.one, parent, false);
            Embers(parent, parent.position + Vector3.up * 1.5f, new Vector3(b.width, 3f, 1f), 50, 14f, 0.8f);
            Smoke(parent, parent.position + parent.forward * 0.6f + Vector3.up * 0.2f, half * 0.8f, new Color(0.95f, 0.9f, 0.88f, 0.25f), 30, 5f, 1.2f, 1.2f);
            PointLight(parent, parent.position + Vector3.up * 2f - parent.forward * 1.2f, H("#FF8A30"), 9f, 2f);
        }

        /// <summary>A row of tall, glossy obsidian spikes with molten light between them.</summary>
        static void ObsidianSpikes(IsleBarrier b, Transform parent)
        {
            var rng = new Rng((int)(b.x * 31 + b.z * 17));
            var mb = new MeshBuilder();
            int n = Mathf.Max(5, Mathf.RoundToInt(b.width / 0.85f));
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(-b.width * 0.5f - 0.3f, b.width * 0.5f + 0.3f, i / (float)(n - 1));
                float h = rng.Range(2.6f, 4.0f) - Mathf.Abs(x) * 0.12f;
                float r = rng.Range(0.32f, 0.5f);
                mb.Matrix = Matrix4x4.TRS(new Vector3(x, -1.8f, rng.Range(-0.25f, 0.25f)), Quaternion.Euler(rng.Range(-10f, 10f), rng.Range(0f, 90f), rng.Range(-9f, 9f)), Vector3.one);
                mb.Cone(Vector3.zero, r, h + 1.8f, 5, H("#16121C"), H("#5A3E7A"));
                mb.ResetMatrix();
                if (rng.Chance(0.6f))
                {
                    mb.Matrix = Matrix4x4.TRS(new Vector3(x + rng.Range(-0.3f, 0.3f), -0.6f, rng.Range(-0.5f, 0.5f)), Quaternion.Euler(rng.Range(-25f, 25f), rng.Range(0f, 90f), rng.Range(-25f, 25f)), Vector3.one);
                    mb.Cone(Vector3.zero, r * 0.6f, rng.Range(1.2f, 2f), 5, H("#1E1824"), H("#6A4A8A"));
                    mb.ResetMatrix();
                }
            }
            mb.FlatShade();
            PropFactory.Spawn("Spikes", mb.ToMesh("ObsidianSpikes"), ObsidianMat, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            var glow = new MeshBuilder();
            for (int i = 0; i < n - 1; i++)
            {
                float x = Mathf.Lerp(-b.width * 0.5f, b.width * 0.5f, (i + 0.5f) / (n - 1));
                glow.Ellipsoid(new Vector3(x, 0.05f, 0), new Vector3(0.3f, 0.1f, 0.5f), 3, 6, _ => Color.white);
            }
            PropFactory.Spawn("MoltenGlow", glow.ToMesh("ObsidianGlow"), MaterialLibrary.Emissive("fire_obsidian_glow", H("#FF9A40"), H("#FF6A1A") * 2.4f), Vector3.zero, Quaternion.identity, Vector3.one, parent, false);
            Embers(parent, parent.position + Vector3.up * 1.2f, new Vector3(b.width, 2f, 0.8f), 40, 10f, 0.7f);
            PointLight(parent, parent.position + Vector3.up * 1.5f - parent.forward * 1.2f, H("#C870FF"), 7f, 1.4f);
            PointLight(parent, parent.position + Vector3.up * 0.6f, H("#FF7A30"), 6f, 1.2f);
        }

        public override void ArenaDecor(IsleBuildContext ctx, Vector3 center, float radius)
        {
            // ArenaDecor runs before the builder places gather nodes, so this is where the lava and the landmarks
            // claim their ground (otherwise a node could land in a lava stream).
            EnsureLava(ctx);
            foreach (var s in _lavaSegs) ctx.ReserveCorridor(s.a, s.b, s.r + 1.4f);
            foreach (var p in _lavaPools) ctx.Reserve(p.c, p.r + 1.6f);

            var rng = new Rng(77);
            int clusters = 8;
            for (int i = 0; i < clusters; i++)
            {
                float a = (i / (float)clusters) * Mathf.PI * 2f + 0.2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (radius + 1.8f);
                Vector2 lp = new Vector2(p.x - ctx.Shape.Origin.x, p.z - ctx.Shape.Origin.z);
                if (ctx.Shape.NearRamp(lp, 1.5f)) continue;
                var go = PropFactory.Spawn("CalderaColumns", BasaltCluster(rng.Range(0, 6), i % 2 == 0 ? 4f : 3f), BasaltMat, ctx.ToLocal(ctx.Ground(p)) + Vector3.down * 0.1f, Quaternion.Euler(0, rng.Range(0f, 360f), 0), Vector3.one, ctx.Root);
                ctx.Collider(go, 1f, 4f);
                if (i % 2 == 1)
                {
                    Vector3 bp = center + new Vector3(Mathf.Cos(a + 0.39f), 0, Mathf.Sin(a + 0.39f)) * (radius + 1.4f);
                    Vector2 lb = new Vector2(bp.x - ctx.Shape.Origin.x, bp.z - ctx.Shape.Origin.z);
                    if (ctx.Shape.NearRamp(lb, 1.5f)) continue;
                    var holder = new GameObject("CalderaBrazier");
                    holder.transform.SetParent(ctx.Root, false);
                    holder.transform.localPosition = ctx.ToLocal(ctx.Ground(bp));
                    Brazier(holder.transform, Vector3.zero, 1f);
                    ctx.Collider(holder, 0.6f, 2f);
                }
            }
            // Thin glowing cracks radiating across the caldera floor.
            var dark = new MeshBuilder();
            var glow = new MeshBuilder();
            Vector3 A(Vector2 q) => ctx.ToLocal(ctx.Ground(center + new Vector3(q.x, 0, q.y))) + Vector3.up * 0.04f;
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + rng.Range(-0.2f, 0.2f);
                float r0 = rng.Range(1.8f, 3f), r1 = radius - rng.Range(0.4f, 1.2f);
                Vector2 prev = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r0;
                const int steps = 6;
                for (int k = 1; k <= steps; k++)
                {
                    float rr = Mathf.Lerp(r0, r1, k / (float)steps);
                    float aa = a + rng.Range(-0.16f, 0.16f);
                    Vector2 next = new Vector2(Mathf.Cos(aa), Mathf.Sin(aa)) * rr;
                    CrackSegment(dark, glow, A(prev), A(next), Mathf.Lerp(0.09f, 0.035f, k / (float)steps));
                    if (k == 3)
                    {
                        Vector2 b = next + new Vector2(Mathf.Cos(aa + 0.8f), Mathf.Sin(aa + 0.8f)) * 0.9f;
                        CrackSegment(dark, glow, A(next), A(b), 0.04f);
                    }
                    prev = next;
                }
            }
            MeshObject("CalderaCrackBands", ctx.Root, dark.ToMesh("CalderaCrackBands"), CrustMat);
            MeshObject("CalderaCracks", ctx.Root, glow.ToMesh("CalderaCracks"), GlowCrackMat);
            Embers(ctx.Root, center + Vector3.up * 0.8f, new Vector3(radius * 2f, 1f, radius * 2f), 60, 10f);
        }
    }

    /// <summary>Makes a flame mesh (or its light) flicker gently.</summary>
    public class FireFlameFlicker : MonoBehaviour
    {
        public Light Light;
        float _phase, _base;
        Vector3 _scale;

        void Start()
        {
            _phase = UnityEngine.Random.Range(0f, 10f);
            _scale = transform.localScale;
            if (Light != null) _base = Light.intensity;
        }

        void Update()
        {
            float t = Time.time * 7f + _phase;
            float k = 1f + Mathf.Sin(t) * 0.06f + Mathf.Sin(t * 2.3f + 1f) * 0.04f;
            if (Light != null) Light.intensity = _base * (0.85f + 0.15f * k);
            else transform.localScale = new Vector3(_scale.x * (2f - k), _scale.y * k, _scale.z * (2f - k));
        }
    }
}
