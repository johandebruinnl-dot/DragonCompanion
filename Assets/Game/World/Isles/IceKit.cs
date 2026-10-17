using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Ice Isle: soft blue-white snow, snow-capped cliffs and rocks, snowy pines and frosted trees,
    /// glowing ice crystals, snowdrifts and snowball piles, the Frozen Pond, Crystal Hollow, the Frost Spire,
    /// the Snowpuff Den igloo, an ice-wall and a frost-gate barrier, crystal spires round the Glacier Sanctum,
    /// falling snow and cool blue light.
    /// </summary>
    [IsleKit("Ice")]
    [UnityEngine.Scripting.Preserve]
    public class IceKit : IsleKit
    {
        static Color H(string s) => ColorUtil.Hex(s);

        static readonly Color SnowA = H("#EDF2F8"), SnowB = H("#D2DFEE"), SnowBlue = H("#B6CDE8"), IceBlue = H("#9CC6EC"), RockGrey = H("#8090A6");
        static readonly Color Snow = H("#F6F9FC"), SnowShade = H("#D2E0EE");

        // ------------------------------------------------------------------ palette

        public override Color Ground(IsleBuildContext ctx, Vector2 p, float h, int level, float slope, float rim)
        {
            float n = Noise.Fbm2(p.x * 0.09f, p.y * 0.09f, 3, 5f);
            Color c = Color.Lerp(SnowA, SnowB, MathUtil.Smooth(0.3f, 0.75f, n));
            // Soft blue hollows and glassy ice patches.
            c = Color.Lerp(c, SnowBlue, Mathf.Clamp01((Noise.Fbm2(p.x * 0.04f + 5f, p.y * 0.04f - 3f, 3, 6f) - 0.52f) * 3f) * 0.75f);
            // Fine wind-ripple mottling so the snow never reads as one flat sheet.
            float m = Noise.Fbm2(p.x * 0.22f + 2f, p.y * 0.75f - 7f, 2, 9f);
            c = Color.Lerp(Color.Lerp(c, SnowBlue, 0.45f), c, MathUtil.Smooth(0.3f, 0.65f, m));
            c = Color.Lerp(c, IceBlue, Mathf.Clamp01((Noise.Fbm2(p.x * 0.06f - 11f, p.y * 0.06f + 4f, 3, 8f) - 0.66f) * 4f) * 0.55f);
            // The Glacier Sanctum is bluer ice.
            c = Color.Lerp(c, H("#C8E2F6"), level == 2 ? 0.45f : level * 0.08f);
            c = Color.Lerp(c, RockGrey, MathUtil.Smooth(0.45f, 0.95f, slope) * 0.6f);
            c = Color.Lerp(c, Snow, MathUtil.Smooth(3f, 0f, rim) * 0.5f);
            // Pale blue rim round the Frozen Pond.
            var pond = ctx.Def.Point("frozen_pond");
            if (pond != null)
            {
                float d = (p - new Vector2(pond.x, pond.z)).magnitude;
                c = Color.Lerp(c, IceBlue, MathUtil.Smooth(8f, 6.2f, d) * 0.4f);
            }
            return c;
        }

        public override Color CliffLip(IsleBuildContext ctx) => H("#F0F5FA");
        public override Color[] Strata(IsleBuildContext ctx) => new[]
        {
            H("#8A9AAE"), H("#A6B6C8"), H("#76889E"), H("#BAC8D8"), H("#94A6BA"), H("#6E8098")
        };
        /// <summary>Painted rock with snow on every upward face.</summary>
        public override Material CliffMaterial(IsleBuildContext ctx) => SnowRock("isle_cliff_ice", 0.09f, 1.1f);
        public override Color PathCenter(IsleBuildContext ctx) => H("#C6D5E5");
        public override Color PathEdge(IsleBuildContext ctx) => H("#A8BCD2");
        public override Color PlazaStone(IsleBuildContext ctx) => H("#C9D5E2");
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => null;

        // ------------------------------------------------------------------ materials

        static Material SnowRock(string key, float scale, float paint = 0.9f) => MaterialLibrary.Toon(key, new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = scale, Outline = 0f, Paint = paint, RampSmooth = 0.1f,
            Shade = new Color(0.62f, 0.7f, 0.86f), Rim = new Color(0.85f, 0.93f, 1f, 0.12f), Moss = new Color(0.97f, 0.98f, 1f, 0.9f)
        });

        static Material Vt => MaterialLibrary.VertexToon(0.8f);
        static Material SnowMat => MaterialLibrary.Toon("ice_snow", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.4f, Paint = 0.4f, RampSmooth = 0.2f, Shade = new Color(0.72f, 0.8f, 0.92f) });
        static Material IceMat => MaterialLibrary.Toon("ice_crystal_prop", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = H("#2E7CC4") * 0.4f, Outline = 0.7f, Rim = new Color(0.85f, 0.97f, 1f, 0.7f), Spec = new Color(1f, 1f, 1f, 0.6f), RampSmooth = 0.06f, Paint = 0.3f
        });
        static Material GlowIceMat => MaterialLibrary.Toon("ice_crystal_glow", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = H("#4AA8F0") * 0.9f, Outline = 0.7f, Rim = new Color(0.9f, 1f, 1f, 0.8f), Spec = new Color(1f, 1f, 1f, 0.7f), RampSmooth = 0.06f, Paint = 0.25f
        });
        static Material PondMat => MaterialLibrary.Toon("ice_pond", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0f, Spec = new Color(1f, 1f, 1f, 0.9f), Rim = new Color(0.8f, 0.95f, 1f, 0.5f), RampSmooth = 0.05f, Paint = 0.2f, Emission = H("#1E5A8A") * 0.25f
        });
        static Material FrostGlowMat => MaterialLibrary.Emissive("ice_frost_glow", H("#CFF4FF"), H("#7FD8FF") * 1.8f);

        static Material ParticleSoft(Color tint) => MaterialLibrary.Particle("p_ice_soft_" + ColorUtility.ToHtmlStringRGBA(tint), TextureFactory.SoftCircle(), tint, false, 1f);
        static Material ParticleSparkle(Color tint) => MaterialLibrary.Particle("p_ice_sparkle_" + ColorUtility.ToHtmlStringRGBA(tint), TextureFactory.Sparkle(), tint, true, 2f);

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
        static Color Frost(Color c) => Color.Lerp(H("#A8C8E6"), H("#FFFFFF"), Mathf.Clamp01((Lum(c) - 0.18f) / 0.42f));

        /// <summary>A pine with snow piled on every tier, a white tip and a snow heap round its foot.</summary>
        static Mesh SnowyPine(int variant, float height) => Cached($"ice_pine_{variant}_{height:0.0}", () =>
        {
            var rng = new Rng(variant * 41 + 9);
            var mb = new MeshBuilder();
            float k = height / 5f;
            mb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, height * 0.3f, 0) }, new List<float> { 0.2f * k, 0.12f * k }, 7, (t, a) => H("#5A3E30"), false, true);
            Color low = rng.Vary(H("#1C4A40"), 0.03f), high = rng.Vary(H("#2F7058"), 0.03f);
            int tiers = 4 + variant % 2;
            mb.Wind = 0.35f;
            int seed = rng.Range(0, 99);
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)tiers;
                float y0 = height * (0.16f + t * 0.66f);
                float r = Mathf.Lerp(1.55f, 0.5f, t) * k;
                float h = height * 0.3f;
                var prof = new List<Vector2> { new Vector2(0.01f, y0 - 0.05f), new Vector2(r, y0 + h * 0.06f), new Vector2(r * 0.78f, y0 + h * 0.24f), new Vector2(r * 0.4f, y0 + h * 0.62f), new Vector2(0.01f, y0 + h) };
                int tier = i;
                mb.Lathe(prof, 14, (tt, u) =>
                {
                    float wave = Mathf.Sin(u * Mathf.PI * 2f * 5f + tier + seed) * 0.08f;
                    float snowy = MathUtil.Smooth(0.5f, 0.62f, tt + wave * 1.4f);
                    Color needle = Color.Lerp(low, high, Mathf.Clamp01(tt * 1.6f));
                    return Color.Lerp(needle, Color.Lerp(SnowShade, Snow, tt), snowy);
                }, (tt, u) => 1f + Mathf.Sin(u * Mathf.PI * 2f * 7f + tier) * 0.1f * (1f - tt));
            }
            mb.Wind = 0f;
            mb.Ellipsoid(new Vector3(0, 0.02f, 0), new Vector3(0.95f * k, 0.24f, 0.95f * k), 5, 10, d => Color.Lerp(SnowShade, Snow, d.y * 0.5f + 0.5f));
            return mb.ToMesh("snowpine");
        });

        static (Mesh tree, Mesh leaves) FrostTree(int variant, float height)
        {
            var src = PropFactory.RoundTree(variant, height);
            string key = $"ice_frosttree_{variant}_{height:0.0}";
            var tree = Recolor(src, key, c => IsFoliage(c) ? Frost(c) : c.Darken(0.15f));
            var srcLeaves = PropFactory.LeavesFor(src);
            return (tree, srcLeaves != null ? Recolor(srcLeaves, key + "_leaves", Frost) : null);
        }

        static Mesh FrostBush(int variant) => Recolor(PropFactory.Bush(variant, false), "ice_frostbush_" + variant, Frost);
        static Mesh FrostBushLeaves(int variant)
        {
            var src = PropFactory.LeavesFor(PropFactory.Bush(variant, false));
            return src != null ? Recolor(src, "ice_frostbush_leaves_" + variant, Frost) : null;
        }

        static Mesh Snowdrift(int variant) => Cached("ice_drift_" + variant, () =>
        {
            var mb = new MeshBuilder();
            int seed = variant * 23 + 4;
            mb.Ellipsoid(Vector3.zero, new Vector3(1.3f, 0.42f, 0.9f), 6, 12,
                d => Color.Lerp(SnowShade, Snow, d.y * 0.6f + 0.5f),
                d => 1f + (Noise.Fbm3(d * 1.8f + Vector3.one * seed, 2, seed) - 0.5f) * 0.45f);
            return mb.ToMesh("drift");
        });

        static Mesh SnowballPile(int variant) => Cached("ice_snowballs_" + variant, () =>
        {
            var rng = new Rng(variant * 7 + 2);
            var mb = new MeshBuilder();
            int n = rng.Range(3, 6);
            for (int i = 0; i < n; i++)
            {
                float r = rng.Range(0.16f, 0.26f);
                Vector3 c = i < 3 ? new Vector3(Mathf.Cos(i * 2.1f) * 0.22f, r * 0.85f, Mathf.Sin(i * 2.1f) * 0.22f) : new Vector3(rng.Range(-0.08f, 0.08f), 0.42f + (i - 3) * 0.3f, rng.Range(-0.08f, 0.08f));
                mb.Sphere(c, r, Snow, 6, 8);
            }
            return mb.ToMesh("snowballs");
        });

        /// <summary>White snowdrops nodding on green stems (decoration; Frost Petals are the gather nodes).</summary>
        static Mesh Snowdrops(int variant) => Cached("ice_snowdrops_" + variant, () =>
        {
            var rng = new Rng(variant * 13 + 1);
            var mb = new MeshBuilder();
            int stems = rng.Range(3, 6);
            for (int s = 0; s < stems; s++)
            {
                Vector3 b = new Vector3(rng.Range(-0.15f, 0.15f), 0, rng.Range(-0.15f, 0.15f));
                float h = rng.Range(0.2f, 0.32f);
                Vector3 top = b + new Vector3(0.05f, h, 0);
                mb.Tube(new List<Vector3> { b, b + new Vector3(0, h * 0.7f, 0), top }, new List<float> { 0.012f, 0.01f, 0.008f }, 4, (t, a) => H("#4E8A4A"), false, false);
                Color petal = rng.Chance(0.3f) ? H("#BFE0FF") : H("#FFFFFF");
                for (int p = 0; p < 3; p++)
                {
                    float a = p / 3f * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a) * 0.4f, -1f, Mathf.Sin(a) * 0.4f).normalized;
                    mb.Matrix = Matrix4x4.TRS(top + dir * 0.03f, Quaternion.FromToRotation(Vector3.up, -dir), Vector3.one);
                    mb.Ellipsoid(Vector3.zero, new Vector3(0.022f, 0.045f, 0.014f), 3, 5, _ => petal);
                    mb.ResetMatrix();
                }
            }
            return mb.ToMesh("snowdrops");
        });

        /// <summary>A hexagonal ice crystal with a pointed tip (height h, radius r), deep blue at the base.</summary>
        static void Crystal(MeshBuilder mb, Vector3 at, Quaternion rot, float r, float h, Color baseCol, Color tipCol)
        {
            mb.Matrix = Matrix4x4.TRS(at, rot, Vector3.one);
            mb.Lathe(new List<Vector2> { new Vector2(r * 0.75f, -0.6f), new Vector2(r, 0f), new Vector2(r * 0.96f, h * 0.72f), new Vector2(0.01f, h) }, 6, (t, u) => Color.Lerp(baseCol, tipCol, t));
            mb.ResetMatrix();
        }

        static Mesh CrystalCluster(int variant, float scale) => Cached($"ice_crystals_{variant}_{scale:0.0}", () =>
        {
            var rng = new Rng(variant * 29 + 3);
            var mb = new MeshBuilder();
            int n = rng.Range(3, 7);
            for (int i = 0; i < n; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f);
                float tilt = i == 0 ? rng.Range(0f, 8f) : rng.Range(14f, 38f);
                float h = (i == 0 ? 1f : rng.Range(0.4f, 0.75f)) * scale;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (i == 0 ? 0f : rng.Range(0.15f, 0.35f) * scale);
                Crystal(mb, p, Quaternion.Euler(tilt * Mathf.Sin(a), rng.Range(0f, 60f), -tilt * Mathf.Cos(a)), h * 0.2f, h, H("#5EAAE8"), H("#EAFBFF"));
            }
            mb.FlatShade();
            return mb.ToMesh("icecrystals");
        });

        // ------------------------------------------------------------------ helpers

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

        static Light PointLight(Transform parent, Vector3 world, Color c, float range, float intensity)
        {
            var l = new GameObject("IceLight").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = world;
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        static Vector2 Rot(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        static Gradient Fade(Color c, float peak = 0.15f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, peak), new GradientAlphaKey(0.85f, 0.7f), new GradientAlphaKey(0, 1) });
            return g;
        }

        /// <summary>Twinkling frost glitter in a box.</summary>
        static void Glitter(Transform parent, Vector3 world, Vector3 size, int max, float rate)
        {
            var ps = VfxFactory.Make("Glitter", parent, Vector3.zero, ParticleSparkle(new Color(0.85f, 0.95f, 1f, 0.9f)));
            ps.transform.position = world;
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f); main.maxParticles = max;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = size;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(0.2f, 0.55f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
        }

        /// <summary>Low drifting frost mist.</summary>
        static void Mist(Transform parent, Vector3 world, float radius, int max, float rate, float size = 1.6f)
        {
            var ps = VfxFactory.Make("FrostMist", parent, Vector3.zero, ParticleSoft(new Color(0.92f, 0.97f, 1f, 0.3f)));
            ps.transform.position = world;
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f); main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f); main.maxParticles = max;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(-90, 0, 0);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.15f); vel.y = new ParticleSystem.MinMaxCurve(0.02f, 0.12f); vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.3f);
            ps.Play();
        }

        // ------------------------------------------------------------------ content

        public override void Populate(IsleBuildContext ctx)
        {
            var rng = ctx.Rng;
            var pines = new[] { SnowyPine(0, 5f), SnowyPine(1, 6f), SnowyPine(2, 7f), SnowyPine(3, 5.5f) };
            var frost = new[] { FrostTree(0, 4f), FrostTree(1, 4.4f), FrostTree(4, 6f) };
            int trees = Mathf.RoundToInt(185 * ctx.Density);
            for (int i = 0, tries = 0; i < trees && tries < trees * 8; tries++)
            {
                if (!ctx.TryRandomPoint(3.2f, out var p, 2.6f)) continue;
                int level = ctx.Shape.LevelAt(p);
                if (rng.Chance(0.14f))
                {
                    var t = frost[rng.Range(0, frost.Length)];
                    var go = ctx.Tree(t.tree, p, rng.Range(0f, 360f), rng.Range(0.85f, 1.1f), 0.32f);
                    if (t.leaves != null) PropFactory.Spawn("Leaves", t.leaves, MaterialLibrary.Foliage(), Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
                }
                else ctx.Tree(pines[rng.Range(0, pines.Length)], p, rng.Range(0f, 360f), rng.Range(0.85f, 1.15f) * (level == 2 ? 0.85f : 1f), 0.3f);
                i++;
            }

            var rocks = new[] { PropFactory.Rock(0, H("#9AA8BA"), false), PropFactory.Rock(1, H("#8898AC"), false), PropFactory.Rock(2, H("#A8B4C4"), false) };
            var rockMat = SnowRock("ice_rock", 0.55f);
            int scatter = Mathf.RoundToInt(300 * ctx.Density);
            for (int i = 0; i < scatter; i++)
            {
                if (!ctx.TryRandomPoint(1.4f, out var p, 1.4f)) continue;
                float pick = rng.Value;
                if (pick < 0.24f)
                {
                    float s = rng.Range(0.5f, 1.7f);
                    ctx.Prop("SnowRock", rocks[rng.Range(0, rocks.Length)], rockMat, p, rng.Range(0f, 360f), s, s > 1.1f ? 0.45f * s : 0f, 0.12f);
                }
                else if (pick < 0.42f) ctx.Prop("Snowdrift", Snowdrift(rng.Range(0, 4)), SnowMat, p, rng.Range(0f, 360f), rng.Range(0.7f, 1.8f), 0f, 0.12f);
                else if (pick < 0.56f)
                {
                    float s = rng.Range(0.6f, 1.5f);
                    ctx.Prop("IceCrystals", CrystalCluster(rng.Range(0, 5), 1f), IceMat, p, rng.Range(0f, 360f), s, s > 1.2f ? 0.35f * s : 0f, 0.08f);
                }
                else if (pick < 0.64f)
                {
                    int v = rng.Range(0, 4);
                    var go = ctx.Prop("FrostBush", FrostBush(v), MaterialLibrary.BushMat, p, rng.Range(0f, 360f), rng.Range(0.6f, 1.15f), 0f, 0.05f);
                    var lv = FrostBushLeaves(v);
                    if (lv != null) PropFactory.Spawn("Leaves", lv, MaterialLibrary.Foliage(), Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
                }
                else if (pick < 0.86f) ctx.Prop("Snowdrops", Snowdrops(rng.Range(0, 4)), Vt, p, rng.Range(0f, 360f), rng.Range(1f, 1.5f), 0f, 0.02f);
                else ctx.Prop("Snowballs", SnowballPile(rng.Range(0, 4)), SnowMat, p, rng.Range(0f, 360f), rng.Range(0.8f, 1.2f), 0f, 0.04f);
            }

            GroundDetail(ctx, Mathf.RoundToInt(4800 * ctx.Density), Mathf.RoundToInt(2000 * ctx.Density));

            // Young pines fill the gaps between the big ones.
            for (int i = 0; i < Mathf.RoundToInt(45 * ctx.Density); i++)
            {
                if (!ctx.TryRandomPoint(2.2f, out var p, 2f)) continue;
                ctx.Tree(pines[rng.Range(0, pines.Length)], p, rng.Range(0f, 360f), rng.Range(0.4f, 0.6f), 0.15f);
            }

            // A few big glowing crystal clusters to light the snow.
            for (int i = 0; i < Mathf.RoundToInt(10 * ctx.Density); i++)
            {
                if (!ctx.TryRandomPoint(4f, out var p, 3f)) continue;
                var go = ctx.Prop("BigCrystals", CrystalCluster(rng.Range(0, 5), 2.2f), GlowIceMat, p, rng.Range(0f, 360f), rng.Range(0.9f, 1.3f), 0.8f, 0.1f);
                if (i % 3 == 0) PointLight(go.transform, go.transform.position + Vector3.up * 1.8f, H("#8AD8FF"), 7f, 1.1f);
            }
        }

        /// <summary>Ground detail, chunked like the builder's grass: frosted grass tufts in patches and snow-capped pebbles.</summary>
        static void GroundDetail(IsleBuildContext ctx, int tufts, int pebbles)
        {
            var shape = ctx.Shape;
            var bounds = shape.LocalBounds();
            const float chunk = 30f;
            int gx = Mathf.Max(1, Mathf.CeilToInt((bounds.z - bounds.x) / chunk)), gz = Mathf.Max(1, Mathf.CeilToInt((bounds.w - bounds.y) / chunk));
            var grass = new MeshBuilder[gx * gz];
            var stones = new MeshBuilder[gx * gz];
            var rng = new Rng(ctx.Def.seed * 41 + 3);
            int Cell(Vector2 p) => Mathf.Clamp(Mathf.FloorToInt((p.y - bounds.y) / chunk), 0, gz - 1) * gx + Mathf.Clamp(Mathf.FloorToInt((p.x - bounds.x) / chunk), 0, gx - 1);
            for (int i = 0; i < tufts; i++)
            {
                Vector2 p = new Vector2(rng.Range(bounds.x, bounds.z), rng.Range(bounds.y, bounds.w));
                if (!shape.InsideLand(p, 0.8f) || ctx.IsReserved(p, -0.3f)) continue;
                if (Noise.Fbm2(p.x * 0.07f - 4f, p.y * 0.07f + 1f, 3, 6f) < 0.42f) continue;
                int ci = Cell(p);
                var mb = grass[ci] ?? (grass[ci] = new MeshBuilder());
                PropFactory.AddGrassTuft(mb, new Vector3(p.x, shape.LocalHeight(p), p.y), rng, rng.Vary(H("#2E5E58"), 0.04f), rng.Vary(H("#B8D8E2"), 0.04f), rng.Range(0.9f, 1.45f));
            }
            for (int i = 0; i < pebbles; i++)
            {
                Vector2 p = new Vector2(rng.Range(bounds.x, bounds.z), rng.Range(bounds.y, bounds.w));
                if (!shape.InsideLand(p, 0.6f) || ctx.IsReserved(p, -0.4f)) continue;
                int ci = Cell(p);
                var mb = stones[ci] ?? (stones[ci] = new MeshBuilder());
                float r = rng.Range(0.07f, 0.22f);
                Color c = rng.Vary(H("#5E6E84"), 0.04f);
                mb.Ellipsoid(new Vector3(p.x, shape.LocalHeight(p) + r * 0.2f, p.y), new Vector3(r, r * 0.65f, r * rng.Range(0.7f, 1.2f)), 2, 5, d => d.y > 0.3f ? Snow : c);
            }
            var mat = MaterialLibrary.Toon("ice_frost_grass", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Wind = 1f, RampSmooth = 0.2f, Shade = new Color(0.7f, 0.78f, 0.88f), Paint = 0.6f, Translucency = 0.2f });
            var stoneMat = MaterialLibrary.Toon("ice_pebbles", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Paint = 0.5f, RampSmooth = 0.15f, Shade = new Color(0.7f, 0.78f, 0.9f) });
            for (int i = 0; i < grass.Length; i++)
            {
                if (grass[i] != null && grass[i].VertexCount > 0) MeshObject("FrostGrass" + i, ctx.Root, grass[i].ToMesh("FrostGrass" + i), mat).GetComponent<MeshRenderer>().receiveShadows = true;
                if (stones[i] != null && stones[i].VertexCount > 0) { stones[i].FlatShade(); MeshObject("Pebbles" + i, ctx.Root, stones[i].ToMesh("Pebbles" + i), stoneMat).GetComponent<MeshRenderer>().receiveShadows = true; }
            }
        }

        /// <summary>The builder puts crystal and ore nodes on a mossy forest rock; give them a snow-capped rock instead.</summary>
        static void DressGatherNodes(IsleBuildContext ctx)
        {
            var nodes = ctx.Root.Find("Gatherables");
            if (nodes == null) return;
            var mesh = PropFactory.Rock(9, H("#9AA8BA"), false);
            var mat = SnowRock("ice_rock", 0.55f);
            foreach (var mf in nodes.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.gameObject.name != "Rock") continue;
                mf.sharedMesh = mesh;
                mf.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        public override void Landmarks(IsleBuildContext ctx)
        {
            DressGatherNodes(ctx);
            FrozenPond(ctx);
            CrystalHollow(ctx);
            FrostSpire(ctx);
            SnowpuffDen(ctx);
        }

        /// <summary>Frozen Pond: glassy ice (walkable) with cracks and skate loops, a snowy rim, reeds and rocks.</summary>
        static void FrozenPond(IsleBuildContext ctx)
        {
            var pt = ctx.Def.Point("frozen_pond");
            if (pt == null) return;
            Vector2 c = new Vector2(pt.x, pt.z);
            ctx.Reserve(c, 7.5f);
            var shape = ctx.Shape;
            const float R = 6f;
            var mb = new MeshBuilder();
            const int rings = 6, segs = 40;
            float Rad(float a) => R * (1f + (Noise.Fbm2(Mathf.Cos(a) * 1.5f + 3f, Mathf.Sin(a) * 1.5f, 2, 4f) - 0.5f) * 0.25f);
            int center = mb.AddVertex(new Vector3(c.x, shape.LocalHeight(c) + 0.05f, c.y), Vector3.up, H("#4A92D6"), Vector2.zero);
            var idx = new int[rings + 1, segs];
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                float k = r / (float)rings;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Rad(a) * k;
                Color col = Color.Lerp(H("#4A92D6"), H("#B4DEF6"), k * k);
                idx[r, s] = mb.AddVertex(new Vector3(p.x, shape.LocalHeight(p) + 0.05f, p.y), Vector3.up, col, Vector2.zero);
            }
            for (int s = 0; s < segs; s++) mb.AddTriangle(center, idx[1, (s + 1) % segs], idx[1, s]);
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                mb.AddTriangle(idx[r, s], idx[r, s1], idx[r + 1, s1]);
                mb.AddTriangle(idx[r, s], idx[r + 1, s1], idx[r + 1, s]);
            }
            MeshObject("FrozenPond", ctx.Root, mb.ToMesh("FrozenPond"), PondMat);
            // White cracks and skate loops scratched into the ice.
            var lines = new MeshBuilder();
            var rng = new Rng(51);
            void Line(List<Vector2> pts, float w)
            {
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 d = (pts[i + 1] - pts[i]).normalized;
                    Vector3 side = new Vector3(-d.y, 0, d.x) * w;
                    Vector3 A = new Vector3(pts[i].x, shape.LocalHeight(pts[i]) + 0.065f, pts[i].y), B = new Vector3(pts[i + 1].x, shape.LocalHeight(pts[i + 1]) + 0.065f, pts[i + 1].y);
                    int i0 = lines.AddVertex(A + side, Vector3.up, Color.white, Vector2.zero), i1 = lines.AddVertex(B + side, Vector3.up, Color.white, Vector2.zero);
                    int i2 = lines.AddVertex(B - side, Vector3.up, Color.white, Vector2.zero), i3 = lines.AddVertex(A - side, Vector3.up, Color.white, Vector2.zero);
                    lines.AddTriangle(i0, i1, i2); lines.AddTriangle(i0, i2, i3);
                }
            }
            for (int k = 0; k < 7; k++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f);
                var pts = new List<Vector2>();
                float r0 = rng.Range(0.5f, 2f);
                for (int j = 0; j < 5; j++) { float rr = Mathf.Lerp(r0, R * 0.85f, j / 4f); a += rng.Range(-0.25f, 0.25f); pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr); }
                Line(pts, 0.035f);
            }
            for (int k = 0; k < 2; k++)
            {
                var loop = new List<Vector2>();
                Vector2 lc = c + new Vector2(rng.Range(-1.5f, 1.5f), rng.Range(-1.5f, 1.5f));
                for (int j = 0; j <= 40; j++)
                {
                    float t = j / 40f * Mathf.PI * 2f;
                    loop.Add(lc + Rot(new Vector2(Mathf.Sin(t) * 2.4f, Mathf.Sin(t * 2f) * 1.2f), k * 70f));
                }
                Line(loop, 0.02f);
            }
            MeshObject("PondLines", ctx.Root, lines.ToMesh("PondLines"), MaterialLibrary.Toon("ice_pond_lines", new MaterialLibrary.ToonOptions { Color = new Color(1f, 1f, 1f), Outline = 0f, Paint = 0.1f }));
            // Snowy rim with rocks and frozen reeds.
            var rocks = new[] { PropFactory.Rock(0, H("#9AA8BA"), false), PropFactory.Rock(2, H("#A8B4C4"), false) };
            var rockMat = SnowRock("ice_rock", 0.55f);
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + rng.Range(-0.15f, 0.15f);
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Rad(a) + rng.Range(0.6f, 1.3f));
                if (i % 3 == 0) ctx.Prop("PondRock", rocks[i % 2], rockMat, p, rng.Range(0f, 360f), rng.Range(0.5f, 0.9f), 0f, 0.12f);
                else if (i % 3 == 1) ctx.Prop("PondDrift", Snowdrift(i % 4), SnowMat, p, rng.Range(0f, 360f), rng.Range(0.6f, 1f), 0f, 0.1f);
                else ctx.Prop("Reeds", FrozenReeds(i % 3), Vt, p, rng.Range(0f, 360f), 1f, 0f, 0.02f);
            }
            Glitter(ctx.Root, shape.OnGroundLocal(c.x, c.y) + Vector3.up * 0.25f, new Vector3(R * 1.6f, 0.2f, R * 1.6f), 40, 14f);
        }

        static Mesh FrozenReeds(int variant) => Cached("ice_reeds_" + variant, () =>
        {
            var rng = new Rng(variant * 5 + 8);
            var mb = new MeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                Vector3 b = new Vector3(rng.Range(-0.25f, 0.25f), 0, rng.Range(-0.25f, 0.25f));
                float h = rng.Range(0.6f, 1.1f);
                Vector3 top = b + new Vector3(rng.Range(-0.1f, 0.1f), h, rng.Range(-0.1f, 0.1f));
                mb.Tube(new List<Vector3> { b, top }, new List<float> { 0.025f, 0.012f }, 4, (t, a) => Color.Lerp(H("#8A7A5A"), H("#D8E6F0"), t), false, true);
                if (i % 2 == 0) mb.Ellipsoid(top + Vector3.down * 0.12f, new Vector3(0.045f, 0.12f, 0.045f), 4, 6, _ => H("#7A5A3E"));
            }
            return mb.ToMesh("reeds");
        });

        /// <summary>Crystal Hollow: a ring of tall glowing crystals (gem nodes keep their spots), sparkles and blue light.</summary>
        static void CrystalHollow(IsleBuildContext ctx)
        {
            var pt = ctx.Def.Point("crystal_hollow");
            if (pt == null) return;
            Vector2 c = new Vector2(pt.x, pt.z);
            var rng = new Rng(88);
            var mb = new MeshBuilder();
            var cols = new List<Vector3>();
            for (int i = 0; i < 11; i++)
            {
                float a = i / 11f * Mathf.PI * 2f + rng.Range(-0.2f, 0.2f);
                float r = i == 0 ? 0f : rng.Range(2.4f, 4.6f);
                Vector2 p = i == 0 ? c : c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (i > 0 && (!ctx.Shape.InsideLand(p, 2.5f) || !ctx.Free(p, 1.4f) || ctx.IsReserved(p, 0.5f))) continue;
                float h = i == 0 ? 6.2f : rng.Range(2.2f, 4.6f);
                float rad = h * 0.17f;
                Vector3 at = new Vector3(p.x - c.x, ctx.Shape.LocalHeight(p) - ctx.Shape.LocalHeight(c), p.y - c.y);
                Crystal(mb, at, Quaternion.Euler(rng.Range(-12f, 12f), rng.Range(0f, 60f), rng.Range(-12f, 12f)), rad, h, H("#3E8ADC"), H("#F0FCFF"));
                for (int k = 0; k < 2; k++)
                    Crystal(mb, at + new Vector3(rng.Range(-0.6f, 0.6f), 0, rng.Range(-0.6f, 0.6f)), Quaternion.Euler(rng.Range(-35f, 35f), rng.Range(0f, 60f), rng.Range(-35f, 35f)), rad * 0.5f, h * 0.4f, H("#4E9AE4"), H("#E8FBFF"));
                cols.Add(new Vector3(at.x, rad + 0.25f, at.z));
                ctx.MarkPlaced(p, 2f);
            }
            mb.FlatShade();
            var go = ctx.Prop("CrystalHollow", mb.ToMesh("CrystalHollow"), GlowIceMat, c, 0f, 1f, 0f, 0.3f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (var cc in cols)
            {
                var col = new GameObject("CrystalCollider");
                col.transform.SetParent(go.transform, false);
                col.transform.localPosition = new Vector3(cc.x, 0, cc.z);
                ctx.Collider(col, cc.y, 4f);
            }
            Vector3 w = ctx.Shape.OnGroundLocal(c.x, c.y);
            PointLight(ctx.Root, w + Vector3.up * 3f, H("#7FD0FF"), 13f, 1.8f);
            Glitter(ctx.Root, w + Vector3.up * 1.5f, new Vector3(10f, 3f, 10f), 60, 18f);
            Mist(ctx.Root, w + Vector3.up * 0.2f, 4f, 30, 5f);
        }

        /// <summary>Frost Spire: a tall glowing ice spire on the Heartland with a skirt of smaller crystals.</summary>
        static void FrostSpire(IsleBuildContext ctx)
        {
            var pt = ctx.Def.Point("frost_spire");
            if (pt == null) return;
            Vector2 c = new Vector2(pt.x, pt.z);
            ctx.Reserve(c, 4.5f);
            var rng = new Rng(64);
            var mb = new MeshBuilder();
            Crystal(mb, Vector3.zero, Quaternion.Euler(3f, 10f, -4f), 1.15f, 9f, H("#3E8ADC"), H("#F4FDFF"));
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                Vector3 at = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rng.Range(1.1f, 2.2f);
                Crystal(mb, at, Quaternion.Euler(Mathf.Sin(a) * rng.Range(18f, 35f), rng.Range(0f, 60f), -Mathf.Cos(a) * rng.Range(18f, 35f)), rng.Range(0.3f, 0.55f), rng.Range(1.6f, 3.6f), H("#4E9AE4"), H("#EAFBFF"));
            }
            mb.FlatShade();
            var go = ctx.Prop("FrostSpire", mb.ToMesh("FrostSpire"), GlowIceMat, c, 0f, 1f, 1.9f, 0.3f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var drift = new MeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.4f;
                drift.Ellipsoid(new Vector3(Mathf.Cos(a) * 2.6f, 0f, Mathf.Sin(a) * 2.6f), new Vector3(1.2f, 0.4f, 0.8f), 5, 9, d => Color.Lerp(SnowShade, Snow, d.y * 0.5f + 0.5f));
            }
            PropFactory.Spawn("SpireDrifts", drift.ToMesh("SpireDrifts"), SnowMat, Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
            Vector3 w = ctx.Shape.OnGroundLocal(c.x, c.y);
            PointLight(ctx.Root, w + Vector3.up * 4f, H("#86E0FF"), 12f, 1.8f);
            Glitter(ctx.Root, w + Vector3.up * 4f, new Vector3(4f, 8f, 4f), 50, 14f);
        }

        /// <summary>Snowpuff Den: an ice-block igloo with a little tunnel, a snow fort wall and snowball piles.</summary>
        static void SnowpuffDen(IsleBuildContext ctx)
        {
            var pt = ctx.Def.Point("snowpuff_den");
            if (pt == null) return;
            Vector2 c = new Vector2(pt.x, pt.z);
            ctx.Reserve(c, 5f);
            var mb = new MeshBuilder();
            const float R = 2.6f;
            Color blockA = H("#F4F9FD"), blockB = H("#DCEAF6"), joint = H("#A8C2DC");
            // Dome: rows of offset ice blocks (vertex-coloured joints).
            mb.Lathe(new List<Vector2> { new Vector2(R, 0f), new Vector2(R * 0.97f, R * 0.25f), new Vector2(R * 0.87f, R * 0.5f), new Vector2(R * 0.66f, R * 0.75f), new Vector2(R * 0.36f, R * 0.93f), new Vector2(0.01f, R) }, 20,
                (t, u) =>
                {
                    int row = Mathf.FloorToInt(t * 6f);
                    float uu = u * (12 - row) + row * 0.5f;
                    bool j = Mathf.Abs(uu - Mathf.Round(uu)) < 0.06f || Mathf.Abs(t * 6f - Mathf.Round(t * 6f)) < 0.07f;
                    return j ? joint : (row % 2 == 0 ? blockA : blockB);
                });
            // Entrance tunnel facing the isle centre.
            Vector2 toCenter = (-c).normalized;
            float yaw = Mathf.Atan2(toCenter.x, toCenter.y) * Mathf.Rad2Deg;
            mb.Matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, yaw, 0), Vector3.one);
            mb.Tube(new List<Vector3> { new Vector3(0, 0.55f, R * 0.7f), new Vector3(0, 0.55f, R + 1.1f) }, new List<float> { 0.95f, 0.9f }, 12, (t, a) => a > 0.5f ? blockB : blockA, false, false);
            mb.Ellipsoid(new Vector3(0, 0.62f, R + 1.12f), new Vector3(0.62f, 0.66f, 0.05f), 5, 10, _ => H("#3A4A66"));
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 4; i++)
                    mb.Box(new Vector3(s * (R + 1.8f), 0.25f + (i % 2) * 0.5f, -1.2f + i * 0.85f), new Vector3(0.7f, 0.48f, 0.8f), i % 2 == 0 ? blockA : blockB, Snow);
            mb.ResetMatrix();
            mb.FlatShade();
            var go = ctx.Prop("SnowpuffDen", mb.ToMesh("SnowpuffDen"), SnowMat, c, 0f, 1f, R * 0.95f, 0.1f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var rng = new Rng(31);
            for (int i = 0; i < 4; i++)
            {
                float a = yaw * Mathf.Deg2Rad + (i - 1.5f) * 0.6f;
                Vector2 p = c + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (R + 3.2f);
                ctx.Prop("DenSnowballs", SnowballPile(i), SnowMat, p, rng.Range(0f, 360f), rng.Range(0.9f, 1.3f), 0f, 0.04f);
            }
            Glitter(ctx.Root, ctx.Shape.OnGroundLocal(c.x, c.y) + Vector3.up * 1.4f, new Vector3(6f, 2.5f, 6f), 30, 8f);
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Vector3 o = ctx.Shape.Origin;
            // Gentle snowfall round the camera (world-space flakes, the emitter follows the view).
            var ps = VfxFactory.Make("Snowfall", ctx.Root, Vector3.zero, ParticleSoft(new Color(1f, 1f, 1f, 0.95f)));
            ps.transform.position = o + Vector3.up * 14f;
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 11f);
            main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f); main.maxParticles = ctx.Mobile ? 300 : 650;
            var em = ps.emission; em.rateOverTime = ctx.Mobile ? 30 : 65;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(48f, 2f, 48f);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.5f); vel.y = new ParticleSystem.MinMaxCurve(-1.6f, -1.1f); vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.15f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.08f);
            ps.gameObject.AddComponent<IceSnowfallFollow>().Height = 14f;
            ps.Play();
            Glitter(ctx.Root, o + Vector3.up * 1.2f, new Vector3(100f, 2.5f, 100f), 120, 30f);
            VfxFactory.LightShafts(ctx.Root, o, 40f, 6, new Color(0.85f, 0.94f, 1f, 0.07f), ctx.Def.seed + 5);
        }

        // ------------------------------------------------------------------ barriers and arena

        public override void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            if (b.style == "frostgate") FrostGate(b, parent);
            else IceWall(b, parent);
        }

        static Material IceBlockMat => MaterialLibrary.Toon("ice_block", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = H("#2A6AAA") * 0.35f, Outline = 0.7f, Rim = new Color(0.9f, 0.98f, 1f, 0.6f), Spec = new Color(1f, 1f, 1f, 0.55f), RampSmooth = 0.06f, Paint = 0.3f
        });

        /// <summary>A chunky wall of ice blocks, snow on top, icicles hanging from its face.</summary>
        static void IceWall(IsleBarrier b, Transform parent)
        {
            var rng = new Rng((int)(b.x * 31 + b.z * 17));
            var mb = new MeshBuilder();
            float half = b.width * 0.5f + 0.5f;
            for (float y = -1.8f; y < 3.0f; y += 0.78f)
            {
                float x = -half + rng.Range(0f, 0.4f);
                while (x < half)
                {
                    float w = rng.Range(0.75f, 1.2f);
                    float top = Mathf.Min(half, x + w);
                    Color cc = Color.Lerp(H("#8CC8F0"), H("#DDF3FF"), rng.Value);
                    mb.Matrix = Matrix4x4.TRS(new Vector3((x + top) * 0.5f, y + 0.39f, rng.Range(-0.08f, 0.08f)), Quaternion.Euler(rng.Range(-3f, 3f), rng.Range(-4f, 4f), rng.Range(-3f, 3f)), Vector3.one);
                    mb.Box(Vector3.zero, new Vector3(top - x - 0.06f, 0.74f, 0.95f), cc, cc.Lighten(0.3f));
                    mb.ResetMatrix();
                    x = top;
                }
            }
            for (float x = -half; x < half; x += 0.55f)
            {
                mb.Ellipsoid(new Vector3(x + 0.27f, 3.2f, 0f), new Vector3(0.42f, 0.2f, 0.58f), 4, 7, d => Color.Lerp(SnowShade, Snow, d.y * 0.5f + 0.5f));
                if (rng.Chance(0.7f))
                {
                    mb.Matrix = Matrix4x4.TRS(new Vector3(x + rng.Range(0f, 0.5f), 3.05f, -0.5f), Quaternion.Euler(180f, 0, 0), Vector3.one);
                    mb.Cone(Vector3.zero, rng.Range(0.05f, 0.09f), rng.Range(0.35f, 0.8f), 5, H("#CFEFFF"), H("#FFFFFF"));
                    mb.ResetMatrix();
                }
            }
            mb.FlatShade();
            PropFactory.Spawn("IceWall", mb.ToMesh("IceWall"), IceBlockMat, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            Mist(parent, parent.position - parent.forward * 0.6f + Vector3.up * 0.1f, b.width * 0.45f, 30, 5f, 1.2f);
            Glitter(parent, parent.position + Vector3.up * 1.6f - parent.forward * 0.6f, new Vector3(b.width, 3f, 0.4f), 30, 10f);
            PointLight(parent, parent.position + Vector3.up * 1.8f - parent.forward * 1.4f, H("#8AD8FF"), 7f, 1.2f);
        }

        /// <summary>Two ice pillars, an ice lintel and a frozen panel with a glowing snowflake.</summary>
        static void FrostGate(IsleBarrier b, Transform parent)
        {
            float half = b.width * 0.5f;
            var mb = new MeshBuilder();
            var rng = new Rng((int)(b.x * 13 + b.z * 7));
            for (int s = -1; s <= 1; s += 2)
            {
                Crystal(mb, new Vector3((half + 0.2f) * s, -1.2f, 0), Quaternion.Euler(0, 15f, -3f * s), 0.62f, 6.2f, H("#3E8ADC"), H("#F0FCFF"));
                Crystal(mb, new Vector3((half + 0.95f) * s, -1.2f, 0.25f), Quaternion.Euler(0, 40f, -10f * s), 0.4f, 4.2f, H("#4E9AE4"), H("#EAFBFF"));
            }
            mb.Box(new Vector3(0, 4.1f, 0), new Vector3(b.width + 1.6f, 0.6f, 0.9f), H("#9ED4F4"), Snow);
            // Frozen panel across the opening.
            for (int i = 0; i < 4; i++)
            {
                float x0 = -half + i * (b.width / 4f), x1 = x0 + b.width / 4f;
                Color cc = Color.Lerp(H("#7FC0EE"), H("#CDEBFF"), rng.Value);
                mb.Box(new Vector3((x0 + x1) * 0.5f, 1.2f, rng.Range(-0.05f, 0.05f)), new Vector3(x1 - x0 - 0.05f, 5.4f, 0.5f), cc, cc.Lighten(0.3f));
            }
            mb.FlatShade();
            PropFactory.Spawn("FrostGate", mb.ToMesh("FrostGate"), IceBlockMat, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            // The glowing snowflake on the face the tamer walks up to.
            var flake = new MeshBuilder();
            Vector3 fc = new Vector3(0, 1.9f, -0.3f);
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                flake.Tube(new List<Vector3> { fc, fc + d * 1.05f }, new List<float> { 0.07f, 0.04f }, 4, (t, u) => Color.white, false, true, Vector3.forward);
                for (int j = 1; j <= 2; j++)
                {
                    Vector3 bp = fc + d * (0.35f * j);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 bd = Quaternion.AngleAxis(45f * s, Vector3.forward) * d;
                        flake.Tube(new List<Vector3> { bp, bp + bd * (0.32f - j * 0.06f) }, new List<float> { 0.045f, 0.02f }, 4, (t, u) => Color.white, false, true, Vector3.forward);
                    }
                }
            }
            flake.Sphere(fc, 0.16f, Color.white, 5, 8);
            PropFactory.Spawn("Snowflake", flake.ToMesh("GateSnowflake"), FrostGlowMat, Vector3.zero, Quaternion.identity, Vector3.one, parent, false);
            Mist(parent, parent.position - parent.forward * 0.7f + Vector3.up * 0.1f, b.width * 0.45f, 30, 5f, 1.2f);
            Glitter(parent, parent.position + Vector3.up * 2f - parent.forward * 0.5f, new Vector3(b.width, 3.5f, 0.4f), 40, 12f);
            PointLight(parent, parent.position + Vector3.up * 2f - parent.forward * 1.5f, H("#8AD8FF"), 8f, 1.5f);
        }

        public override void ArenaDecor(IsleBuildContext ctx, Vector3 center, float radius)
        {
            var rng = new Rng(91);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + 0.25f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (radius + 1.7f);
                Vector2 lp = new Vector2(p.x - ctx.Shape.Origin.x, p.z - ctx.Shape.Origin.z);
                if (ctx.Shape.NearRamp(lp, 1.5f)) continue;
                var mb = new MeshBuilder();
                float h = i % 2 == 0 ? rng.Range(3.6f, 4.6f) : rng.Range(2.4f, 3.2f);
                Crystal(mb, Vector3.zero, Quaternion.Euler(rng.Range(-6f, 6f), rng.Range(0f, 60f), rng.Range(-6f, 6f)), h * 0.17f, h, H("#3E8ADC"), H("#F2FCFF"));
                for (int k = 0; k < 3; k++)
                    Crystal(mb, new Vector3(rng.Range(-0.7f, 0.7f), 0, rng.Range(-0.7f, 0.7f)), Quaternion.Euler(rng.Range(-30f, 30f), rng.Range(0f, 60f), rng.Range(-30f, 30f)), 0.25f, rng.Range(1f, 1.8f), H("#4E9AE4"), H("#EAFBFF"));
                mb.FlatShade();
                var go = PropFactory.Spawn("SentinelCrystal", mb.ToMesh("SentinelCrystal"), GlowIceMat, ctx.ToLocal(ctx.Ground(p)), Quaternion.identity, Vector3.one, ctx.Root);
                ctx.Collider(go, 0.9f, 4f);
                if (i % 2 == 0) PointLight(go.transform, go.transform.position + Vector3.up * 2.5f, H("#86E0FF"), 7f, 1f);
            }
            // A glowing frost ring and frost lines on the glacier floor.
            var ring = new MeshBuilder();
            int segs = 64;
            float rr = radius - 0.9f;
            int[] a0 = new int[segs + 1], a1 = new int[segs + 1];
            for (int s = 0; s <= segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                a0[s] = ring.AddVertex(ctx.ToLocal(ctx.Ground(center + d * (rr - 0.09f))) + Vector3.up * 0.08f, Vector3.up, Color.white, Vector2.zero);
                a1[s] = ring.AddVertex(ctx.ToLocal(ctx.Ground(center + d * (rr + 0.09f))) + Vector3.up * 0.08f, Vector3.up, Color.white, Vector2.zero);
            }
            for (int s = 0; s < segs; s++) { ring.AddTriangle(a0[s], a0[s + 1], a1[s + 1]); ring.AddTriangle(a0[s], a1[s + 1], a1[s]); }
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f + 0.5f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), side = new Vector3(-d.z, 0, d.x) * 0.06f;
                Vector3 A = ctx.ToLocal(ctx.Ground(center + d * 1.6f)) + Vector3.up * 0.08f, B = ctx.ToLocal(ctx.Ground(center + d * (rr - 0.2f))) + Vector3.up * 0.08f;
                int i0 = ring.AddVertex(A + side, Vector3.up, Color.white, Vector2.zero), i1 = ring.AddVertex(B + side, Vector3.up, Color.white, Vector2.zero);
                int i2 = ring.AddVertex(B - side, Vector3.up, Color.white, Vector2.zero), i3 = ring.AddVertex(A - side, Vector3.up, Color.white, Vector2.zero);
                ring.AddTriangle(i0, i1, i2); ring.AddTriangle(i0, i2, i3);
            }
            MeshObject("FrostRing", ctx.Root, ring.ToMesh("FrostRing"), FrostGlowMat);
            Glitter(ctx.Root, center + Vector3.up * 1.2f, new Vector3(radius * 2f, 2f, radius * 2f), 60, 16f);
            Mist(ctx.Root, center + Vector3.up * 0.1f, radius * 0.9f, 30, 4f, 2f);
        }
    }

    /// <summary>Keeps the Ice Isle snowfall emitter above the spot the camera is looking at.</summary>
    public class IceSnowfallFollow : MonoBehaviour
    {
        public float Height = 14f;

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position, f = cam.transform.forward;
            float ground = transform.parent != null ? transform.parent.position.y : 0f;
            Vector3 focus = f.y < -0.1f ? p + f * ((p.y - ground) / -f.y) : p;
            transform.position = new Vector3(focus.x, ground + Height, focus.z);
        }
    }
}
