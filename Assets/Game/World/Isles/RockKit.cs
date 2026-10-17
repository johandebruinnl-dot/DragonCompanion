using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Rock Isle: warm sandstone mesas stacked in three dramatic levels, banded cliffs, boulders,
    /// hoodoo spires, glowing crystal outcrops, sparse tough grass, junipers and little cairns along the paths.
    /// Landmarks: the Balancing Rocks, the Crystal Grotto, the Geode Garden and the Old Quarry. Boulder-pile
    /// barriers (the last one sealed with glowing rune-stones) and a ring of crystal-tipped standing stones
    /// around the Colossus Crown.
    /// </summary>
    [IsleKit("Rock")]
    [UnityEngine.Scripting.Preserve]
    public class RockKit : IsleKit
    {
        static Color H(string s) => ColorUtil.Hex(s);

        static readonly Color SandA = H("#D0A676"), SandB = H("#E0C29A"), Terracotta = H("#C2865E"), Rust = H("#AE6C4C"),
            DryGrass = H("#A6A26A"), Slope = H("#A06C4C"), Bleached = H("#E8D8BC"), Sandstone = H("#D29A64"), Amber = H("#F2A65A");

        // ------------------------------------------------------------------ palette

        public override Color Ground(IsleBuildContext ctx, Vector2 p, float h, int level, float slope, float rim)
        {
            float n = Noise.Fbm2(p.x * 0.09f, p.y * 0.09f, 3, 53f);
            Color c = Color.Lerp(SandA, SandB, MathUtil.Smooth(0.3f, 0.75f, n));
            // Terracotta washes and rusty streaks, a little redder on each higher mesa.
            c = Color.Lerp(c, Terracotta, Mathf.Clamp01((Noise.Fbm2(p.x * 0.035f + 9f, p.y * 0.035f - 2f, 3, 57f) - 0.5f) * 2.6f) * 0.55f + level * 0.08f);
            c = Color.Lerp(c, Rust, Mathf.Clamp01((Noise.Fbm2(p.x * 0.2f, p.y * 0.05f, 2, 59f) - 0.68f) * 4f) * 0.35f);
            // Sparse patches of tough dry grass.
            c = Color.Lerp(c, DryGrass, Mathf.Clamp01((Noise.Fbm2(p.x * 0.07f - 5f, p.y * 0.07f + 8f, 3, 61f) - 0.6f) * 3.5f) * 0.55f);
            // Pale, sun-bleached flats here and there.
            c = Color.Lerp(c, Bleached, Mathf.Clamp01((Noise.Fbm2(p.x * 0.05f + 21f, p.y * 0.05f - 6f, 3, 63f) - 0.6f) * 3f) * 0.5f);
            c = Color.Lerp(c, Slope, slope * 0.65f);
            c = Color.Lerp(c, H("#E6CCA0"), MathUtil.Smooth(3f, 0f, rim) * 0.35f);
            return c;
        }

        public override Color CliffLip(IsleBuildContext ctx) => H("#C98B58");
        public override Color[] Strata(IsleBuildContext ctx) => new[]
        {
            H("#D9A066"), H("#B8744A"), H("#E8C08A"), H("#A65F3C"), H("#CF925C"), H("#9C5636")
        };
        public override Material CliffMaterial(IsleBuildContext ctx) => MaterialLibrary.Toon("isle_cliff_rock", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.09f, Outline = 0f, Paint = 1.1f, RampSmooth = 0.1f,
            Shade = new Color(0.74f, 0.62f, 0.64f), Rim = new Color(1f, 0.88f, 0.7f, 0.12f), Moss = H("#9A9050").WithAlpha(0.12f)
        });
        public override Color PathCenter(IsleBuildContext ctx) => H("#ECD6AC");
        public override Color PathEdge(IsleBuildContext ctx) => H("#C8A272");
        public override Color PlazaStone(IsleBuildContext ctx) => H("#EEDFC4");
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => (H("#878A44"), H("#DCCB7A"));
        public override float GrassDensity => 0.3f;

        // ------------------------------------------------------------------ materials

        static Material StoneMat => MaterialLibrary.Toon("rock_sandstone", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.4f, Outline = 0.45f, Paint = 0.9f, RampSmooth = 0.1f,
            Shade = new Color(0.74f, 0.62f, 0.64f), Rim = new Color(1f, 0.9f, 0.75f, 0.12f), Moss = H("#9A9050").WithAlpha(0.15f)
        });
        static Material Vt => MaterialLibrary.VertexToon(0.8f);
        static Material Plant => MaterialLibrary.Toon("rock_plant", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.55f, Wind = 1f, Paint = 0.8f, RampSmooth = 0.18f, Translucency = 0.15f, Occluder = true,
            Shade = new Color(0.68f, 0.68f, 0.66f), Rim = new Color(1f, 0.95f, 0.8f, 0.12f)
        });
        static Material Crystal(string key, Color glow) => MaterialLibrary.Toon("rock_crystal_" + key, new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = glow * 0.55f, Outline = 0.7f, Rim = new Color(1f, 1f, 1f, 0.5f), Spec = new Color(1, 1, 1, 0.5f)
        });
        static Material Glow(string key, Color c, float k) => MaterialLibrary.Emissive("rock_glow_" + key, c.Lighten(0.3f), c * k);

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

        static void Lump(MeshBuilder mb, Vector3 c, Vector3 r, Color lo, Color hi, int seed, float rough = 0.45f)
        {
            mb.Ellipsoid(c, r, 6, 9, d => Color.Lerp(lo, hi, d.y * 0.5f + 0.5f),
                d => 1f + (Noise.Fbm3(d * 1.6f + Vector3.one * seed, 3, seed) - 0.5f) * rough);
        }

        /// <summary>A sandstone boulder with a darker base.</summary>
        static Mesh Boulder(int v) => Cached("rock_boulder_" + v, () =>
        {
            var mb = new MeshBuilder();
            var rng = new Rng(v * 19 + 4);
            Color lo = Color.Lerp(Sandstone, Rust, rng.Range(0.1f, 0.4f)).Darken(0.12f), hi = Color.Lerp(Sandstone, H("#E8C08A"), rng.Range(0.2f, 0.6f));
            Lump(mb, new Vector3(0, 0.4f, 0), new Vector3(0.75f, rng.Range(0.5f, 0.65f), rng.Range(0.6f, 0.75f)), lo, hi, rng.Range(0, 999));
            if (v % 2 == 1) Lump(mb, new Vector3(0.55f, 0.22f, 0.25f), new Vector3(0.35f, 0.28f, 0.32f), lo, hi, rng.Range(0, 999));
            mb.FlatShade();
            return mb;
        });

        /// <summary>A hoodoo: a tall stack of banded sandstone lumps with a cap stone.</summary>
        static Mesh Hoodoo(int v) => Cached("rock_hoodoo_" + v, () =>
        {
            var mb = new MeshBuilder();
            var rng = new Rng(v * 23 + 7);
            int n = 3 + v % 3;
            float y = 0f, r = 0.9f;
            Color[] bands = { H("#D9A066"), H("#B8744A"), H("#E8C08A"), H("#C27C50") };
            for (int i = 0; i < n; i++)
            {
                float h = rng.Range(0.7f, 1.1f);
                float rr = r * rng.Range(0.75f, 0.95f);
                Lump(mb, new Vector3(rng.Range(-0.1f, 0.1f), y + h * 0.5f, rng.Range(-0.1f, 0.1f)), new Vector3(rr, h * 0.62f, rr * 0.9f), bands[i % bands.Length].Darken(0.1f), bands[i % bands.Length], rng.Range(0, 999), 0.3f);
                y += h * 0.92f;
                r = rr * 0.9f;
            }
            Lump(mb, new Vector3(0, y + 0.22f, 0), new Vector3(r * 1.5f, 0.3f, r * 1.35f), H("#8E5636"), H("#B8744A"), rng.Range(0, 999), 0.25f);
            mb.FlatShade();
            return mb;
        });

        /// <summary>A crystal outcrop: hexagonal prisms fanning out of a rock base.</summary>
        static Mesh CrystalOutcrop(int v, Color baseC, Color tip) => Cached($"rock_crystals_{v}_{ColorUtility.ToHtmlStringRGB(baseC)}", () =>
        {
            var mb = new MeshBuilder();
            var rng = new Rng(v * 31 + 3);
            int n = 5 + v % 3;
            for (int i = 0; i < n; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f);
                float tilt = i == 0 ? 0f : rng.Range(15f, 45f);
                float h = i == 0 ? 1.4f : rng.Range(0.5f, 1.1f);
                float r = h * 0.2f;
                mb.Matrix = Matrix4x4.TRS(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (i == 0 ? 0f : rng.Range(0.15f, 0.4f)), Quaternion.Euler(tilt * Mathf.Sin(a), 0, -tilt * Mathf.Cos(a)), Vector3.one);
                mb.Lathe(new List<Vector2> { new Vector2(r * 0.7f, -0.1f), new Vector2(r, h * 0.2f), new Vector2(r * 0.9f, h * 0.75f), new Vector2(0.001f, h) }, 6, (t, u) => Color.Lerp(baseC, tip, t));
            }
            mb.ResetMatrix();
            mb.FlatShade();
            return mb;
        });

        static Mesh Juniper(int v) => Cached("rock_juniper_" + v, () =>
        {
            var mb = new MeshBuilder();
            var rng = new Rng(v * 17 + 9);
            float h = 3.2f + v * 0.6f;
            Color bark = H("#6A4A34"), barkHi = H("#8E6A4C");
            var pts = new List<Vector3>(); var rad = new List<float>();
            float lean = rng.Range(-0.8f, 0.8f);
            for (int k = 0; k <= 5; k++)
            {
                float t = k / 5f;
                pts.Add(new Vector3(Mathf.Sin(t * 3.1f) * 0.35f + lean * t, t * h * 0.62f, Mathf.Cos(t * 2.3f) * 0.25f * t));
                rad.Add(Mathf.Lerp(0.24f, 0.08f, t));
            }
            mb.Tube(pts, rad, 7, (t, a) => Color.Lerp(bark, barkHi, t), false, true);
            Vector3 top = pts[pts.Count - 1];
            var blobs = new List<Vector4> { new Vector4(top.x, top.y + 0.5f, top.z, 1.2f) };
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f + rng.Range(-0.4f, 0.4f);
                Vector3 from = pts[rng.Range(2, 5)];
                Vector3 end = from + new Vector3(Mathf.Cos(a) * 1.1f, rng.Range(0.3f, 0.7f), Mathf.Sin(a) * 1.1f);
                mb.Tube(new List<Vector3> { from, (from + end) * 0.5f + Vector3.up * 0.1f, end }, new List<float> { 0.08f, 0.06f, 0.03f }, 5, (t, u) => barkHi, false, true);
                blobs.Add(new Vector4(end.x, end.y + 0.2f, end.z, rng.Range(0.7f, 0.95f)));
            }
            mb.Wind = 0.3f;
            foreach (var b in blobs)
            {
                int start = mb.VertexCount;
                int seed = rng.Range(0, 999);
                Vector3 c = new Vector3(b.x, b.y, b.z);
                mb.Ellipsoid(c, new Vector3(b.w, b.w * 0.55f, b.w), 7, 9, d => Color.Lerp(H("#4E6A3E"), H("#94AA66"), d.y * 0.5f + 0.5f),
                    d => 1f + (Noise.Fbm3(d * 2.4f + Vector3.one * seed, 2, seed) - 0.5f) * 0.45f);
                for (int i = start; i < mb.VertexCount; i++)
                {
                    Vector3 radial = mb.Vertices[i] - (c - Vector3.up * b.w * 0.3f);
                    if (radial.sqrMagnitude > 1e-6f) mb.Normals[i] = Vector3.Lerp(mb.Normals[i], radial.normalized, 0.5f).normalized;
                }
            }
            mb.Wind = 0f;
            return mb;
        });

        static Mesh Sagebrush(int v) => Cached("rock_sage_" + v, () =>
        {
            var mb = new MeshBuilder();
            var rng = new Rng(v * 5 + 1);
            mb.Wind = 0.3f;
            for (int i = 0; i < 3 + v % 2; i++)
            {
                float a = i * 2.1f;
                Vector3 c = new Vector3(Mathf.Cos(a) * 0.22f, 0.25f, Mathf.Sin(a) * 0.22f);
                int seed = rng.Range(0, 999);
                mb.Ellipsoid(c, new Vector3(0.36f, 0.28f, 0.36f), 6, 8, d => Color.Lerp(H("#7E8A62"), H("#B8C090"), d.y * 0.5f + 0.5f),
                    d => 1f + (Noise.Fbm3(d * 3f + Vector3.one * seed, 2, seed) - 0.5f) * 0.4f);
            }
            if (v % 2 == 0)
                for (int i = 0; i < 6; i++)
                {
                    float a = rng.Range(0f, Mathf.PI * 2f);
                    mb.Sphere(new Vector3(Mathf.Cos(a) * 0.35f, rng.Range(0.35f, 0.5f), Mathf.Sin(a) * 0.35f), 0.045f, H("#FFD86A"), 3, 5);
                }
            mb.Wind = 0f;
            return mb;
        });

        static Mesh FlowerClump(int v) => Cached("rock_flowers_" + v, () =>
        {
            var mb = new MeshBuilder();
            var rng = new Rng(v * 7 + 1);
            Color petal = v == 0 ? H("#F28FA8") : v == 1 ? H("#FFD86A") : H("#E8E0FF");
            for (int k = 0; k < 5; k++)
                PropFactory.AddFlower(mb, new Vector3(rng.Range(-0.3f, 0.3f), 0, rng.Range(-0.3f, 0.3f)), rng, petal, rng.Range(1.2f, 1.7f));
            return mb;
        });

        static Mesh Cairn(int v) => Cached("rock_cairn_" + v, () =>
        {
            var mb = new MeshBuilder();
            var rng = new Rng(v * 3 + 11);
            float y = 0f;
            for (int i = 0; i < 4 + v % 2; i++)
            {
                float r = Mathf.Lerp(0.32f, 0.14f, i / 4f) * rng.Range(0.9f, 1.1f);
                float h = r * 0.55f;
                Lump(mb, new Vector3(rng.Range(-0.04f, 0.04f), y + h * 0.5f, rng.Range(-0.04f, 0.04f)), new Vector3(r, h * 0.6f, r * 0.85f), H("#B8956E"), H("#E2CAA2"), rng.Range(0, 999), 0.25f);
                y += h * 0.85f;
            }
            mb.FlatShade();
            return mb;
        });

        // ------------------------------------------------------------------ small helpers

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

        static void Sparkles(Transform parent, Vector3 worldCenter, float radius, int count, Color color, float yScale = 0.3f)
        {
            var mat = MaterialLibrary.Particle("rock_p_sparkle_" + ColorUtility.ToHtmlStringRGBA(color), TextureFactory.Sparkle(), color, true, 2f);
            var ps = VfxFactory.Make("CrystalSparkles", parent, Vector3.zero, mat);
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSpeed = 0.15f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
            main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 2.5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1, yScale, 1);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
        }

        /// <summary>Soft warm dust drifting on the breeze, low over the ground.</summary>
        static void Dust(Transform parent, Vector3 worldCenter, float radius, int count)
        {
            var mat = MaterialLibrary.Particle("rock_p_dust", TextureFactory.SoftCircle(), new Color(1f, 0.88f, 0.68f, 0.22f), false, 1f);
            var ps = VfxFactory.Make("SandDrift", parent, Vector3.zero, mat);
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSpeed = 0.1f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 6f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1, 0.04f, 1);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(0.9f); vel.y = new ParticleSystem.MinMaxCurve(0.05f); vel.z = new ParticleSystem.MinMaxCurve(0.4f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.4f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
        }

        // ------------------------------------------------------------------ content

        public override void Populate(IsleBuildContext ctx)
        {
            var rng = ctx.Rng;
            var stone = StoneMat;

            // Sparse junipers clinging to the mesas.
            int trees = Mathf.RoundToInt(46 * ctx.Density);
            for (int i = 0, tries = 0; i < trees && tries < trees * 8; tries++)
            {
                if (!ctx.TryRandomPoint(4.5f, out var p, 2.8f)) continue;
                ctx.Tree(Juniper(rng.Range(0, 3)), p, rng.Range(0f, 360f), rng.Range(0.85f, 1.2f), 0.25f);
                i++;
            }

            // Hoodoo spires, mostly on the open foothills.
            int spires = Mathf.RoundToInt(18 * ctx.Density);
            for (int i = 0, tries = 0; i < spires && tries < spires * 10; tries++)
            {
                if (!ctx.TryRandomPoint(6f, out var p, 3.5f)) continue;
                float s = rng.Range(0.8f, 1.5f);
                var go = ctx.Prop("Hoodoo", Hoodoo(rng.Range(0, 4)), stone, p, rng.Range(0f, 360f), s, 0f, 0.15f);
                ctx.Collider(go, 0.75f, 4f);
                i++;
            }

            var crystalColors = new[] { (H("#F2963E"), H("#FFE0A0"), H("#FFB44A")), (H("#E86A8A"), H("#FFD0DC"), H("#FF8FB0")), (H("#3FB8B0"), H("#C8FFF6"), H("#5FE8D8")) };
            int scatter = Mathf.RoundToInt(300 * ctx.Density);
            for (int i = 0; i < scatter; i++)
            {
                if (!ctx.TryRandomPoint(1.6f, out var p, 1.4f)) continue;
                float pick = rng.Value;
                if (pick < 0.42f)
                {
                    float s = pick < 0.12f ? rng.Range(1.6f, 3.2f) : rng.Range(0.5f, 1.4f);
                    ctx.Prop("Boulder", Boulder(rng.Range(0, 4)), stone, p, rng.Range(0f, 360f), s, s > 1.0f ? 0.55f * s : 0f, 0.15f * s);
                }
                else if (pick < 0.66f) ctx.Prop("Sagebrush", Sagebrush(rng.Range(0, 3)), Plant, p, rng.Range(0f, 360f), rng.Range(0.7f, 1.3f), 0f, 0.05f, false);
                else if (pick < 0.8f)
                {
                    var (bc, tc, gc) = crystalColors[rng.Range(0, crystalColors.Length)];
                    float s = rng.Range(0.6f, 1.4f);
                    ctx.Prop("Crystals", CrystalOutcrop(rng.Range(0, 3), bc, tc), Crystal(ColorUtility.ToHtmlStringRGB(gc), gc), p, rng.Range(0f, 360f), s, s > 1f ? 0.35f * s : 0f, 0.05f);
                }
                else if (pick < 0.9f) ctx.Prop("Flowers", FlowerClump(rng.Range(0, 3)), MaterialLibrary.VertexToon(0.5f, 1f), p, rng.Range(0f, 360f), 1f, 0f, 0.02f);
                else ctx.Prop("Pebbles", Boulder(rng.Range(0, 4)), stone, p, rng.Range(0f, 360f), rng.Range(0.25f, 0.45f), 0f, 0.05f);
            }

            // Little cairns mark the trails.
            foreach (var path in ctx.Def.paths)
            {
                for (int k = 0; k + 3 < path.points.Length; k += 2)
                {
                    Vector2 a = new Vector2(path.points[k], path.points[k + 1]), b = new Vector2(path.points[k + 2], path.points[k + 3]);
                    Vector2 dir = (b - a).normalized;
                    Vector2 normal = new Vector2(-dir.y, dir.x);
                    Vector2 p = Vector2.Lerp(a, b, 0.5f) + normal * ((k / 2) % 2 == 0 ? 1f : -1f) * (path.width * 0.5f + 1.3f);
                    if (!TryPlace(ctx, p, 2f)) continue;
                    ctx.Prop("Cairn", Cairn(k % 2), stone, p, rng.Range(0f, 360f), rng.Range(0.9f, 1.2f), 0f, 0.05f);
                }
            }
        }

        public override void Landmarks(IsleBuildContext ctx)
        {
            var def = ctx.Def;
            var stone = StoneMat;

            var balance = def.Point("balancing_rocks");
            if (balance != null)
            {
                Vector2 c = new Vector2(balance.x, balance.z);
                ctx.Reserve(c, 6f);
                // A narrow pedestal with a big boulder balanced on top, and two smaller stacks beside it.
                var mb = new MeshBuilder();
                var rng = new Rng(91);
                Lump(mb, new Vector3(0, 0.9f, 0), new Vector3(0.9f, 1.0f, 0.8f), H("#B8744A"), H("#D9A066"), 3, 0.3f);
                Lump(mb, new Vector3(0.05f, 2.3f, 0), new Vector3(0.55f, 0.7f, 0.5f), H("#C27C50"), H("#E0B07A"), 5, 0.25f);
                Lump(mb, new Vector3(0.2f, 3.9f, 0.1f), new Vector3(1.5f, 1.05f, 1.3f), H("#C88A58"), H("#EBC38C"), 7, 0.3f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float y = 0f;
                    for (int i = 0; i < 3; i++)
                    {
                        float r = 0.55f - i * 0.12f;
                        Lump(mb, new Vector3(2.4f * s, y + r * 0.5f, 0.6f * s), new Vector3(r, r * 0.65f, r * 0.9f), H("#B8744A"), H("#E2B884"), 11 + i * 3 + s, 0.3f);
                        y += r * 0.8f;
                    }
                }
                mb.FlatShade();
                var go = ctx.Prop("BalancingRocks", mb.ToMesh("RockBalancing"), stone, c, 25f, 1f, 0f, 0.1f);
                ctx.Collider(go, 1.1f, 4f);
                for (int s = -1; s <= 1; s += 2)
                {
                    var col = go.AddComponent<CapsuleCollider>();
                    col.radius = 0.6f; col.height = 2f; col.center = new Vector3(2.4f * s, 1f, 0.6f * s);
                }
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                    ctx.Prop("Pebbles", Boulder(i % 4), stone, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rng.Range(3.2f, 4.4f), rng.Range(0f, 360f), rng.Range(0.3f, 0.6f), 0f, 0.05f);
                }
            }

            var grotto = def.Point("crystal_grotto");
            if (grotto != null)
            {
                Vector2 c = new Vector2(grotto.x, grotto.z);
                ctx.Reserve(c, 6.5f);
                // A rocky half-dome opening towards the isle, glowing crystals inside.
                Vector2 toIsle = (-c).normalized;
                float yaw = Mathf.Atan2(toIsle.x, toIsle.y) * Mathf.Rad2Deg;
                var shell = new MeshBuilder();
                var rng = new Rng(37);
                for (int i = 0; i < 9; i++)
                {
                    float a = Mathf.Lerp(0.55f, Mathf.PI * 2f - 0.55f, i / 8f);
                    Vector3 d = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
                    float h = 1.2f + Mathf.Sin(i / 8f * Mathf.PI) * 1.6f;
                    Lump(shell, d * 3.2f + Vector3.up * h * 0.5f, new Vector3(1.4f, h * 0.7f + 0.5f, 1.2f), H("#B07048"), H("#D99E6A"), rng.Range(0, 999), 0.35f);
                }
                Lump(shell, new Vector3(0, 3.1f, 0.9f), new Vector3(3.2f, 0.9f, 2.4f), H("#A86A44"), H("#D29A64"), 13, 0.35f);
                shell.FlatShade();
                // The open side (local -z) faces the middle of the isle.
                var go = ctx.Prop("Grotto", shell.ToMesh("RockGrotto"), stone, c, yaw + 180f, 1f, 0f, 0.2f);
                for (int i = 0; i < 5; i++)
                {
                    float a = Mathf.Lerp(1.0f, Mathf.PI * 2f - 1.0f, i / 4f);
                    var col = go.AddComponent<CapsuleCollider>();
                    col.radius = 1.0f; col.height = 3f; col.center = new Vector3(Mathf.Sin(a) * 3.2f, 1.5f, -Mathf.Cos(a) * 3.2f);
                }
                go.layer = IslandBuilder.ObstacleLayer;
                var amber = CrystalOutcrop(1, H("#F2963E"), H("#FFE6B0"));
                var teal = CrystalOutcrop(2, H("#3FB8B0"), H("#D0FFF8"));
                PropFactory.Spawn("BigCrystal", amber, Crystal("FFB44A", H("#FFB44A")), new Vector3(0, 0, -1.2f), Quaternion.identity, Vector3.one * 2.2f, go.transform);
                PropFactory.Spawn("Crystal", teal, Crystal("5FE8D8", H("#5FE8D8")), new Vector3(-1.4f, 0, -0.6f), Quaternion.Euler(0, 40, 0), Vector3.one * 1.4f, go.transform);
                PropFactory.Spawn("Crystal", amber, Crystal("FFB44A", H("#FFB44A")), new Vector3(1.5f, 0, -0.4f), Quaternion.Euler(0, -30, 0), Vector3.one * 1.2f, go.transform);
                PointLight(go.transform, new Vector3(0, 1.6f, -0.5f), H("#FFC46B"), 10f, 1.6f);
                Sparkles(ctx.Root, ctx.GroundLocal(c.x, c.y) + Vector3.up * 1.5f, 3.5f, 30, H("#FFE0A0"));
            }

            var geode = def.Point("geode_garden");
            if (geode != null)
            {
                Vector2 c = new Vector2(geode.x, geode.z);
                ctx.Reserve(c, 4.5f);
                var rng = new Rng(61);
                Color[] inside = { H("#9A6BFF"), H("#F2963E"), H("#5FE8D8") };
                for (int i = 0; i < 3; i++)
                {
                    float a = i / 3f * Mathf.PI * 2f + 0.4f;
                    Vector2 gp = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.1f;
                    // A half geode: rough outer shell, pale rim and a bowl of crystals.
                    var shell = new MeshBuilder();
                    shell.Lathe(new List<Vector2> { new Vector2(0.001f, 0f), new Vector2(0.9f, 0.05f), new Vector2(1.05f, 0.45f), new Vector2(0.95f, 0.8f), new Vector2(0.75f, 0.86f) }, 12,
                        (t, u) => t > 0.8f ? H("#F2E8D8") : Color.Lerp(H("#9A7A5C"), H("#C4A27E"), t), (t, u) => 1f + Mathf.Sin(u * 23f + i) * 0.06f);
                    // Inner wall (descending profile, so it faces into the bowl) lined with the geode's colour.
                    shell.Lathe(new List<Vector2> { new Vector2(0.75f, 0.86f), new Vector2(0.8f, 0.5f), new Vector2(0.55f, 0.22f), new Vector2(0.001f, 0.16f) }, 12,
                        (t, u) => Color.Lerp(H("#F2E8D8"), inside[i].Lighten(0.3f), t));
                    shell.FlatShade();
                    var go = ctx.Prop("Geode", shell.ToMesh("RockGeode"), stone, gp, rng.Range(0f, 360f), rng.Range(0.9f, 1.2f), 0f, 0.15f);
                    ctx.Collider(go, 1f, 1f);
                    PropFactory.Spawn("GeodeCrystals", CrystalOutcrop(i, inside[i].Darken(0.2f), inside[i].Lighten(0.5f)), Crystal(ColorUtility.ToHtmlStringRGB(inside[i]), inside[i]),
                        new Vector3(0, 0.25f, 0), Quaternion.identity, Vector3.one * 0.6f, go.transform);
                }
                Sparkles(ctx.Root, ctx.GroundLocal(c.x, c.y) + Vector3.up * 0.8f, 3f, 24, H("#E8D0FF"), 0.25f);
            }

            var quarry = def.Point("old_quarry");
            if (quarry != null)
            {
                Vector2 c = new Vector2(quarry.x, quarry.z);
                ctx.Reserve(c, 5f);
                var rng = new Rng(29);
                var blocks = new MeshBuilder();
                // Neat stacks of cut sandstone blocks.
                for (int s = 0; s < 3; s++)
                {
                    float a = s / 3f * Mathf.PI * 2f + 0.2f;
                    Vector3 sp = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.6f;
                    int layers = 3 - s % 2;
                    for (int l = 0; l < layers; l++)
                        for (int k = 0; k < layers - l; k++)
                        {
                            Color col = Color.Lerp(H("#D9A066"), H("#ECCB98"), rng.Value);
                            blocks.Box(sp + new Vector3((k - (layers - l - 1) * 0.5f) * 0.82f, 0.3f + l * 0.6f, 0), new Vector3(0.78f, 0.58f, 0.7f), col.Darken(0.08f), col);
                        }
                }
                blocks.FlatShade();
                var go = ctx.Prop("QuarryBlocks", blocks.ToMesh("RockQuarryBlocks"), stone, c, 15f, 1f, 0f, 0.05f);
                for (int s = 0; s < 3; s++)
                {
                    float a = s / 3f * Mathf.PI * 2f + 0.2f;
                    var col = go.AddComponent<BoxCollider>();
                    col.center = new Vector3(Mathf.Cos(a) * 2.6f, 0.9f, Mathf.Sin(a) * 2.6f);
                    col.size = new Vector3(2.4f, 1.8f, 0.8f);
                }
                go.layer = IslandBuilder.ObstacleLayer;
                // A little wooden ore cart with golden ore.
                var cart = new MeshBuilder();
                Color wood = H("#8E6040"), woodHi = H("#B07A50");
                cart.Box(new Vector3(0, 0.55f, 0), new Vector3(1.1f, 0.5f, 0.7f), wood, woodHi);
                for (int s = -1; s <= 1; s += 2)
                    for (int f = -1; f <= 1; f += 2)
                    {
                        cart.Matrix = Matrix4x4.TRS(new Vector3(0.35f * f, 0.22f, 0.38f * s), Quaternion.Euler(90, 0, 0), Vector3.one);
                        cart.Cylinder(Vector3.zero, 0.2f, 0.06f, 10, H("#4A3A30"));
                        cart.ResetMatrix();
                    }
                for (int k = 0; k < 6; k++) cart.Sphere(new Vector3(rng.Range(-0.35f, 0.35f), 0.85f, rng.Range(-0.2f, 0.2f)), 0.16f, H("#E8B44A"), 4, 6);
                cart.Box(new Vector3(0.85f, 0.65f, 0), new Vector3(0.6f, 0.06f, 0.06f), wood);
                var cartGo = ctx.Prop("OreCart", cart.ToMesh("RockOreCart"), Vt, c + new Vector2(-0.6f, 0.4f), 70f, 1f, 0f, 0.02f);
                ctx.Collider(cartGo, 0.6f, 1f);
                // An A-frame hoist.
                var frame = new MeshBuilder();
                for (int s = -1; s <= 1; s += 2)
                {
                    frame.Tube(new List<Vector3> { new Vector3(-0.8f, 0, 0.9f * s), new Vector3(0, 3.0f, 0.15f * s) }, new List<float> { 0.08f, 0.07f }, 6, (t, a) => wood);
                    frame.Tube(new List<Vector3> { new Vector3(0.8f, 0, 0.9f * s), new Vector3(0, 3.0f, 0.15f * s) }, new List<float> { 0.08f, 0.07f }, 6, (t, a) => wood);
                }
                frame.Tube(new List<Vector3> { new Vector3(0, 3.0f, -0.35f), new Vector3(0, 3.0f, 0.35f) }, new List<float> { 0.07f, 0.07f }, 6, (t, a) => woodHi);
                frame.Tube(new List<Vector3> { new Vector3(0, 3.0f, 0), new Vector3(0, 1.3f, 0) }, new List<float> { 0.015f, 0.015f }, 4, (t, a) => H("#E8DCC0"));
                frame.Box(new Vector3(0, 1.1f, 0), new Vector3(0.5f, 0.4f, 0.5f), H("#D9A066"), H("#ECCB98"));
                var hoist = ctx.Prop("Hoist", frame.ToMesh("RockHoist"), Vt, c + new Vector2(1.2f, -1.4f), 30f, 1f, 0f, 0.02f);
                ctx.Collider(hoist, 0.5f, 2f);
            }
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Vector3 o = ctx.Shape.Origin;
            VfxFactory.Motes(ctx.Root, o + Vector3.up * 4f, 55f, 120);
            Dust(ctx.Root, o + Vector3.up * 0.8f, 52f, 30);
            var top = ctx.Def.terraces.Length > 0 ? ctx.Def.terraces[ctx.Def.terraces.Length - 1] : null;
            if (top != null) Sparkles(ctx.Root, ctx.World(top.x, top.z) + Vector3.up * (top.height + 1.5f), top.radius, 30, H("#FFE0A0"), 0.3f);
            VfxFactory.LightShafts(ctx.Root, o, 42f, 6, new Color(1f, 0.88f, 0.66f, 0.07f), ctx.Def.seed + 3);
        }

        public override void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            bool runes = b.style == "rune_boulders";
            var rng = new Rng((int)(b.x * 13 + b.z * 7));
            var mb = new MeshBuilder();
            var glow = new MeshBuilder();
            float hw = b.width * 0.5f;
            int n = Mathf.Max(4, Mathf.RoundToInt(b.width / 1.1f));
            // Big boulders across the stairs, smaller ones piled on top and in front.
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(-hw, hw, i / (float)(n - 1));
                float r = rng.Range(0.75f, 1.0f);
                Vector3 c = new Vector3(x, r * 0.75f, rng.Range(-0.25f, 0.25f));
                Lump(mb, c, new Vector3(r, r * rng.Range(0.85f, 1.1f), r * 0.85f), H("#B07048"), H("#E0B07A"), rng.Range(0, 999), 0.4f);
                // Partway up the ramp the ground falls away at the sides: outer boulders get a footing below them.
                if (Mathf.Abs(x) > hw - 1.6f) Lump(mb, new Vector3(x, -1.1f, c.z), new Vector3(r * 1.1f, 1.4f, r * 0.95f), H("#9C5E3C"), H("#C27C50"), rng.Range(0, 999), 0.35f);
                if (runes)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // A glowing rune on both faces of each boulder (bars stand proud of the rough surface).
                        Vector3 f = c + new Vector3(0, 0.1f, side * r * 0.8f);
                        int flip = i % 2 == 0 ? 1 : -1;
                        glow.Box(f, new Vector3(0.38f, 0.07f, 0.3f), Color.white);
                        glow.Box(f + new Vector3(0, 0.13f, 0), new Vector3(0.07f, 0.32f, 0.3f), Color.white);
                        glow.Box(f + new Vector3(0.12f * flip, 0.22f, 0), new Vector3(0.2f, 0.07f, 0.3f), Color.white);
                    }
            }
            for (int i = 0; i < n - 1; i++)
            {
                float x = Mathf.Lerp(-hw, hw, (i + 0.5f) / (n - 1));
                float r = rng.Range(0.45f, 0.65f);
                Lump(mb, new Vector3(x, 1.5f + r * 0.4f, rng.Range(-0.15f, 0.15f)), new Vector3(r, r * 0.8f, r * 0.8f), H("#B8744A"), H("#E8C08A"), rng.Range(0, 999), 0.35f);
            }
            for (int i = 0; i < 6; i++)
                Lump(mb, new Vector3(rng.Range(-hw, hw), 0.18f, rng.Range(-1.2f, -0.7f)), Vector3.one * rng.Range(0.18f, 0.3f), H("#A86A44"), H("#D29A64"), rng.Range(0, 999), 0.3f);
            mb.FlatShade();
            PropFactory.Spawn("Boulders", mb.ToMesh("RockBarrier"), StoneMat, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            if (runes)
            {
                // Rune-stones glow warm amber and hum with sparkles.
                PropFactory.Spawn("Runes", glow.ToMesh("RockBarrierRunes"), Glow("rune", Amber, 1.6f), Vector3.zero, Quaternion.identity, Vector3.one, parent, false);
                PointLight(parent, new Vector3(0, 1.4f, -1.4f), H("#FFC46B"), 7f, 1.3f);
                var mat = MaterialLibrary.Particle("rock_p_rune", TextureFactory.Sparkle(), H("#FFD27A"), true, 2f);
                var ps = VfxFactory.Make("RuneSparkles", parent, new Vector3(0, 0.5f, 0), mat, false);
                var main = ps.main;
                main.loop = true; main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
                main.maxParticles = 50;
                var em = ps.emission; em.rateOverTime = 14;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(b.width, 0.1f, 1.2f); sh.rotation = new Vector3(-90f, 0, 0);
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(0, 1) });
                col.color = g;
                ps.Play();
            }
        }

        public override void ArenaDecor(IsleBuildContext ctx, Vector3 center, float radius)
        {
            var stone = StoneMat;
            var crystalMat = Crystal("FFB44A", H("#FFB44A"));
            // The Crown sits on the highest mesa, so a ring of crystal-tipped standing stones joined by low boulder
            // walls keeps everyone on top (Quake Ring pushes); it stays open where the stairs arrive.
            Vector3 lc = ctx.ToLocal(center);
            float entrance = -Mathf.PI * 0.5f;
            float best = float.MaxValue;
            foreach (var r in ctx.Shape.Ramps)
            {
                float d = (r.B - new Vector2(lc.x, lc.z)).magnitude;
                if (d < best) { best = d; entrance = Mathf.Atan2(r.B.y - lc.z, r.B.x - lc.x); }
            }
            const int n = 10;
            float ringR = radius + 1.6f;
            var posts = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                float a = entrance + Mathf.PI / n + i / (float)n * Mathf.PI * 2f;
                posts.Add(center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ringR);
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 p = posts[i];
                float a = Mathf.Atan2(p.z - center.z, p.x - center.x);
                var mb = new MeshBuilder();
                var rng = new Rng(i * 41 + 3);
                float h = rng.Range(2.4f, 3.4f);
                Lump(mb, new Vector3(0, h * 0.5f, 0), new Vector3(0.55f, h * 0.55f, 0.45f), H("#B07048"), H("#E0B07A"), rng.Range(0, 999), 0.2f);
                Lump(mb, new Vector3(0, 0.2f, 0), new Vector3(0.8f, 0.3f, 0.7f), H("#A86A44"), H("#C88A58"), rng.Range(0, 999), 0.3f);
                mb.FlatShade();
                var go = PropFactory.Spawn("StandingStone", mb.ToMesh("RockStandingStone"), stone, ctx.ToLocal(ctx.Ground(p)), Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0), Vector3.one, ctx.Root);
                ctx.Collider(go, 0.6f, h);
                PropFactory.Spawn("Crown", CrystalOutcrop(i % 3, H("#F2963E"), H("#FFE6B0")), crystalMat, new Vector3(0, h * 0.98f, 0), Quaternion.identity, Vector3.one * 0.55f, go.transform, false);
                // Low boulder wall to the next stone, unless that gap is the way in.
                int j = (i + 1) % n;
                Vector3 q = posts[j];
                Vector2 mid2 = new Vector2((p.x + q.x) * 0.5f, (p.z + q.z) * 0.5f);
                if (Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(mid2.y - center.z, mid2.x - center.x) * Mathf.Rad2Deg, entrance * Mathf.Rad2Deg)) < 25f) continue;
                Vector3 chord = q - p; chord.y = 0;
                var wall = new GameObject("BoulderWall");
                wall.transform.SetParent(ctx.Root, false);
                Vector3 mid = ctx.ToLocal(ctx.Ground((p + q) * 0.5f));
                wall.transform.localPosition = mid;
                wall.transform.localRotation = Quaternion.LookRotation(chord.normalized);
                var wb = new MeshBuilder();
                int k = Mathf.Max(3, Mathf.RoundToInt(chord.magnitude / 1.1f));
                for (int m = 0; m < k; m++)
                {
                    float t = (m + 0.5f) / k - 0.5f;
                    float r = rng.Range(0.42f, 0.62f);
                    Lump(wb, new Vector3(rng.Range(-0.1f, 0.1f), r * 0.55f, t * chord.magnitude), new Vector3(r, r * 0.8f, r * 0.9f), H("#A86A44"), H("#D8A872"), rng.Range(0, 999), 0.35f);
                }
                wb.FlatShade();
                PropFactory.Spawn("Boulders", wb.ToMesh("RockArenaWall"), stone, Vector3.zero, Quaternion.identity, Vector3.one, wall.transform);
                var bc = wall.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.9f, 1.6f, chord.magnitude);
                bc.center = new Vector3(0, 0.8f, 0);
                wall.layer = IslandBuilder.ObstacleLayer;
            }
            PointLight(ctx.Root, ctx.ToLocal(center) + Vector3.up * 4f, H("#FFC46B"), radius * 2f, 0.9f);
            Sparkles(ctx.Root, center + Vector3.up * 1.5f, radius + 1.5f, 40, H("#FFE0A0"), 0.3f);
        }
    }
}
