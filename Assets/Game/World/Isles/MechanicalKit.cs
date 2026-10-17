using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Mechanical Isle: ochre workshop yards and brass-plated terraces, cog trees with turning crowns and
    /// verdigris trees, giant gears that turn slowly, pipes, steam vents, lamp posts, Tick-Tock Tower on the
    /// Gearworks Terrace, the Great Gearwheel, the Steam Gardens, Tinker's Workshop, a gear-gate and brass bars as
    /// barriers, and a clock-face arena ringed by lamp pillars.
    /// </summary>
    [IsleKit("Mechanical")]
    [UnityEngine.Scripting.Preserve]
    public class MechanicalKit : IsleKit
    {
        static Color H(string s) => ColorUtil.Hex(s);

        static readonly Color Soil = H("#C99F66"), SoilDark = H("#AA8253"), Olive = H("#A9AE60"), Plate = H("#A88D6C"), PlateDark = H("#87715A"), Patina = H("#73B0A0");
        static readonly Color Brass = H("#D4A85C"), BrassDark = H("#9A7238"), Copper = H("#C4733C"), CopperDark = H("#8C4E28");
        static readonly Color Iron = H("#6E6458"), IronDark = H("#4C4038"), Verdigris = H("#5FB3A0"), VerdigrisDark = H("#3E8C7C"), Cream = H("#F4E8CC");

        // ---------------------------------------------------------------- materials & mesh cache

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh("mech_" + key);
            Meshes[key] = m;
            return m;
        }

        static Material Metal => MaterialLibrary.Toon("mech_metal", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.8f, Paint = 0.35f, RampSmooth = 0.12f, Occluder = true, Shade = new Color(0.8f, 0.68f, 0.58f), Spec = new Color(1f, 0.9f, 0.65f, 0.55f), Rim = new Color(1f, 0.92f, 0.75f, 0.3f)
        });

        /// <summary>Same look as <see cref="Metal"/> but never fades (barriers must always be seen).</summary>
        static Material SolidMetal => MaterialLibrary.Toon("mech_metal_solid", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.8f, Paint = 0.35f, RampSmooth = 0.12f, Shade = new Color(0.8f, 0.68f, 0.58f), Spec = new Color(1f, 0.9f, 0.65f, 0.55f), Rim = new Color(1f, 0.92f, 0.75f, 0.3f)
        });

        static Material MetalTree => MaterialLibrary.Toon("mech_tree", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.7f, Paint = 0.6f, RampSmooth = 0.15f, Occluder = true, Shade = new Color(0.62f, 0.72f, 0.8f),
            Spec = new Color(1f, 0.9f, 0.65f, 0.35f), Rim = new Color(1f, 0.92f, 0.75f, 0.25f)
        });

        static Material GlowMat => MaterialLibrary.Emissive("mech_glow", H("#C8F4FF"), H("#4FD4FF") * 1.6f);
        static Material WarmGlow => MaterialLibrary.Emissive("mech_warm_glow", H("#FFE7A8"), H("#FFB648") * 1.4f);

        static Material Bricks
        {
            get
            {
                var m = MaterialLibrary.Toon("mech_bricks", new MaterialLibrary.ToonOptions { Color = H("#D9A27A"), Texture = TextureFactory.StoneBricks(), Outline = 0.9f, Grime = 1.0f, Paint = 0.8f, Occluder = true });
                m.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.67f));
                return m;
            }
        }

        // ---------------------------------------------------------------- palette

        public override Color Ground(IsleBuildContext ctx, Vector2 p, float h, int level, float slope, float rim)
        {
            float n = Noise.Fbm2(p.x * 0.09f, p.y * 0.09f, 3, 4f);
            Color c;
            if (level == 0)
            {
                c = Color.Lerp(Soil, SoilDark, MathUtil.Smooth(0.35f, 0.75f, n));
                float g = Noise.Fbm2(p.x * 0.04f + 7f, p.y * 0.04f - 3f, 3, 9f);
                c = Color.Lerp(c, Olive, MathUtil.Smooth(0.48f, 0.66f, g) * 0.8f);
            }
            else
            {
                c = Color.Lerp(Plate, PlateDark, MathUtil.Smooth(0.3f, 0.75f, n));
                float v = Noise.Fbm2(p.x * 0.06f - 4f, p.y * 0.06f + 11f, 3, 12f);
                c = Color.Lerp(c, Patina, MathUtil.Smooth(0.56f, 0.74f, v) * 0.5f);
                c = Color.Lerp(c, Brass.Lighten(0.25f), MathUtil.Smooth(0.6f, 0.8f, Noise.Fbm2(p.x * 0.12f + 2f, p.y * 0.12f, 2, 3f)) * 0.3f);
                if (level >= 2) c = c.Lighten(0.1f);
            }
            c = Color.Lerp(c, CliffLip(ctx), slope * 0.65f);
            c = Color.Lerp(c, c.Lighten(0.15f), MathUtil.Smooth(3f, 0f, rim) * 0.5f);
            return c;
        }

        public override Color CliffLip(IsleBuildContext ctx) => H("#8A6A42");
        public override Color[] Strata(IsleBuildContext ctx) => new[] { H("#B87A4A"), H("#9C6440"), H("#C99A5E"), H("#7E5A44"), H("#A8845A"), H("#6A4E3C") };
        public override Color PathCenter(IsleBuildContext ctx) => H("#B0A898");
        public override Color PathEdge(IsleBuildContext ctx) => H("#857C6E");
        public override Color PlazaStone(IsleBuildContext ctx) => H("#E2D2B4");
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => (H("#7A8A3C"), H("#D2CC72"));
        public override float GrassDensity => 0.45f;

        // ---------------------------------------------------------------- shape helpers

        /// <summary>A cog with its axis along local Y, centred on c (current matrix applies).</summary>
        static void Gear(MeshBuilder mb, Vector3 c, float r, float thick, Color rim, Color hub, int spokes = 5)
        {
            var saved = mb.Matrix;
            float t = thick * 0.5f, ri = r * 0.74f, hubR = r * 0.24f;
            int segs = Mathf.Clamp(Mathf.RoundToInt(r * 14f), 10, 40);
            mb.Matrix = saved * Matrix4x4.Translate(c);
            mb.Lathe(new List<Vector2> { new Vector2(ri, -t), new Vector2(r, -t), new Vector2(r, t), new Vector2(ri, t), new Vector2(ri, -t) }, segs, (a, u) => rim);
            int teeth = Mathf.Clamp(Mathf.RoundToInt(r * 9f), 6, 40);
            float tooth = Mathf.Max(0.06f, r * 0.16f), toothW = 2f * Mathf.PI * r / teeth * 0.5f;
            for (int i = 0; i < teeth; i++)
            {
                float a = i / (float)teeth * Mathf.PI * 2f;
                mb.Matrix = saved * Matrix4x4.TRS(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (r + tooth * 0.45f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(tooth, thick, toothW), rim.Darken(0.08f), rim.Lighten(0.08f));
            }
            for (int i = 0; i < spokes; i++)
            {
                float a = (i + 0.5f) / spokes * Mathf.PI * 2f;
                mb.Matrix = saved * Matrix4x4.TRS(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (ri + hubR) * 0.5f, Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(ri - hubR + 0.04f, thick * 0.7f, Mathf.Max(0.05f, r * 0.13f)), rim.Darken(0.12f));
            }
            mb.Matrix = saved * Matrix4x4.Translate(c);
            mb.Cylinder(new Vector3(0, -t * 1.3f, 0), hubR, thick * 1.3f, 12, hub);
            mb.Matrix = saved;
        }

        static Mesh GearMesh(float r, float thick, Color rim, Color hub, int spokes = 5) => Cached($"gear_{r:0.00}_{thick:0.00}_{ColorUtility.ToHtmlStringRGB(rim)}_{spokes}", () =>
        {
            var mb = new MeshBuilder();
            Gear(mb, Vector3.zero, r, thick, rim, hub, spokes);
            mb.FlatShade();
            return mb;
        });

        /// <summary>A gear object that turns slowly about its own axis (axis = local Y of the given rotation).</summary>
        static GameObject SpinningGear(Transform parent, Vector3 localPos, Quaternion rot, float r, float thick, Color rim, Color hub, float speed, bool shadows = true, Material mat = null)
        {
            var go = PropFactory.Spawn("Gear", GearMesh(r, thick, rim, hub), mat ?? Metal, localPos, rot, Vector3.one, parent, shadows);
            var spin = go.AddComponent<Spin>();
            spin.AroundUp = true;
            spin.Speed = speed;
            return go;
        }

        static readonly Quaternion FaceZ = Quaternion.Euler(90f, 0f, 0f);   // gear axis along local Z
        static readonly Quaternion FaceX = Quaternion.Euler(0f, 0f, 90f);   // gear axis along local X

        static Gradient FadeInOut(Color c, float peak)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(peak, 0.15f), new GradientAlphaKey(peak * 0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            return g;
        }

        /// <summary>A soft column of steam rising from a vent or chimney.</summary>
        static void Steam(Transform parent, Vector3 worldPos, float scale, float rate)
        {
            var mat = MaterialLibrary.Particle("p_mech_steam", TextureFactory.SoftCircle(), new Color(1f, 1f, 1f, 0.6f), false, 1f);
            var ps = VfxFactory.Make("Steam", parent, Vector3.zero, mat);
            ps.transform.position = worldPos;
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f * scale, 1.7f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f * scale, 0.7f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 0.98f, 0.95f, 1f);
            main.maxParticles = 40;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10f; sh.radius = 0.15f * scale;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.3f));
            var col = ps.colorOverLifetime; col.enabled = true; col.color = FadeInOut(Color.white, 0.75f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.4f;
            ps.Play();
        }

        /// <summary>Little cyan sparks drifting over the workshops.</summary>
        static void Sparks(Transform parent, Vector3 worldCenter, float radius, int count)
        {
            var ps = VfxFactory.Make("Sparks", parent, Vector3.zero, MaterialLibrary.Particle("p_mech_spark", TextureFactory.Sparkle(), H("#8FE8FF"), true, 2f));
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSpeed = 0.15f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 4.5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1f, 0.1f, 1f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = FadeInOut(Color.white, 1f);
            ps.Play();
        }

        // ---------------------------------------------------------------- prop meshes

        /// <summary>A brass pole "tree" stacked with cog discs (the top cog is a separate spinning crown).</summary>
        static float CogTreeHeight(int v) => v == 0 ? 4.6f : v == 1 ? 5.4f : 3.9f;

        static Mesh CogTree(int v) => Cached("cogtree_" + v, () =>
        {
            var rng = new Rng(v * 41 + 7);
            var mb = new MeshBuilder();
            float H = CogTreeHeight(v);
            var pts = new List<Vector3>(); var rad = new List<float>();
            for (int i = 0; i <= 5; i++)
            {
                float t = i / 5f;
                pts.Add(new Vector3(Mathf.Sin(t * 2.2f + v) * 0.08f, t * H, 0));
                rad.Add(Mathf.Lerp(0.26f, 0.09f, t) + (i == 0 ? 0.12f : 0f));
            }
            mb.Tube(pts, rad, 8, (t, a) => Color.Lerp(CopperDark, Copper, t), true, true);
            float[] hs = { 0.42f, 0.66f };
            float[] rs = { 1.45f, 1.05f };
            for (int i = 0; i < hs.Length; i++)
            {
                Color rim = i == 0 ? Verdigris : Brass;
                Gear(mb, new Vector3(pts[0].x, hs[i] * H, 0), rs[i] * rng.Range(0.92f, 1.08f), 0.16f, rim, BrassDark, 4 + i);
            }
            // Root flanges bolted to the ground.
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.4f;
                mb.Matrix = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.36f, 0.08f, Mathf.Sin(a) * 0.36f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(0.42f, 0.16f, 0.14f), CopperDark);
                mb.ResetMatrix();
            }
            mb.FlatShade();
            return mb;
        });

        /// <summary>Copper trunk with rounded verdigris canopies (a tarnished-metal take on a round tree).</summary>
        static Mesh PatinaTree(int v) => Cached("patina_" + v, () =>
        {
            var rng = new Rng(v * 59 + 3);
            var mb = new MeshBuilder();
            float H = v == 1 ? 6.2f : 4.6f;
            var pts = new List<Vector3> { Vector3.zero, new Vector3(0.05f, H * 0.3f, 0), new Vector3(-0.08f, H * 0.55f, 0.05f) };
            mb.Tube(pts, new List<float> { 0.32f, 0.2f, 0.14f }, 8, (t, a) => Color.Lerp(CopperDark, Copper, t), true, true);
            for (int b = 0; b < 3; b++)
            {
                float a = b / 3f * Mathf.PI * 2f + v;
                Vector3 tip = new Vector3(Mathf.Cos(a) * 0.9f, H * rng.Range(0.62f, 0.72f), Mathf.Sin(a) * 0.9f);
                mb.Tube(new List<Vector3> { pts[2], tip }, new List<float> { 0.12f, 0.07f }, 6, (t, u) => Copper, false, true);
            }
            int blobs = 5;
            for (int i = 0; i < blobs; i++)
            {
                float a = i / (float)blobs * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                bool top = i == 0;
                Vector3 c = top ? new Vector3(0, H * 0.86f, 0) : new Vector3(Mathf.Cos(a) * 0.95f, H * rng.Range(0.66f, 0.76f), Mathf.Sin(a) * 0.95f);
                float r = top ? 1.25f : rng.Range(0.85f, 1.05f);
                int seed = rng.Range(0, 999);
                mb.Ellipsoid(c, new Vector3(r, r * 0.82f, r), 8, 10, d => Color.Lerp(VerdigrisDark, Verdigris.Lighten(0.18f), d.y * 0.5f + 0.5f),
                    d => 1f + (Noise.Fbm3(d * 2.2f + Vector3.one * seed, 2, seed) - 0.5f) * 0.25f);
            }
            // Brass rivets dotted over the canopy.
            for (int i = 0; i < 12; i++)
            {
                Vector3 d = new Vector3(rng.Range(-1f, 1f), rng.Range(0.1f, 1f), rng.Range(-1f, 1f)).normalized;
                mb.Sphere(new Vector3(0, H * 0.78f, 0) + d * 1.45f, 0.07f, Brass, 3, 4);
            }
            return mb;
        });

        static Mesh Bulb => Cached("bulb", () => { var mb = new MeshBuilder(); mb.Sphere(Vector3.zero, 0.16f, Color.white, 6, 8); return mb; });

        static Mesh GearPile(int v) => Cached("gearpile_" + v, () =>
        {
            var rng = new Rng(v * 17 + 5);
            var mb = new MeshBuilder();
            int n = 2 + v % 2;
            for (int i = 0; i < n; i++)
            {
                float r = rng.Range(0.35f, 0.7f);
                Color rim = rng.Chance(0.5f) ? Brass : (rng.Chance(0.5f) ? Copper : Verdigris);
                // Leaning against each other, half sunk into the ground.
                mb.Matrix = Matrix4x4.TRS(new Vector3(rng.Range(-0.4f, 0.4f), r * 0.75f, rng.Range(-0.4f, 0.4f)), Quaternion.Euler(rng.Range(60f, 80f), rng.Range(0f, 360f), 0), Vector3.one);
                Gear(mb, Vector3.zero, r, 0.12f, rim, BrassDark, 4);
                mb.ResetMatrix();
            }
            mb.FlatShade();
            return mb;
        });

        /// <summary>A pipe arching out of the ground and back in, with brass flanges and a red valve wheel.</summary>
        static Mesh PipeElbow(int v) => Cached("pipe_" + v, () =>
        {
            var mb = new MeshBuilder();
            float h = v == 0 ? 1.1f : 1.6f, run = v == 0 ? 1.8f : 2.6f;
            var pts = new List<Vector3>();
            var rad = new List<float>();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                pts.Add(new Vector3(0, Mathf.Sin(t * Mathf.PI) * h - 0.25f, (t - 0.5f) * run));
                rad.Add(0.2f);
            }
            mb.Tube(pts, rad, 10, (t, a) => Color.Lerp(Copper, CopperDark, Mathf.Abs(Mathf.Sin(a * 3f)) * 0.3f), true, true);
            foreach (int k in new[] { 2, 10 })
            {
                Vector3 dir = (pts[k + 1] - pts[k - 1]).normalized;
                mb.Matrix = Matrix4x4.TRS(pts[k], Quaternion.FromToRotation(Vector3.up, dir), Vector3.one);
                mb.Cylinder(new Vector3(0, -0.05f, 0), 0.27f, 0.1f, 10, Brass);
                mb.ResetMatrix();
            }
            // Valve wheel on top of the arch.
            Vector3 top = pts[6] + new Vector3(0, 0.42f, 0);
            mb.Cylinder(pts[6], 0.05f, 0.42f, 6, Iron);
            mb.Matrix = Matrix4x4.Translate(top);
            Color red = H("#D9473A");
            mb.Lathe(new List<Vector2> { new Vector2(0.17f, -0.03f), new Vector2(0.24f, -0.03f), new Vector2(0.24f, 0.03f), new Vector2(0.17f, 0.03f), new Vector2(0.17f, -0.03f) }, 12, (a, u) => red);
            mb.Box(Vector3.zero, new Vector3(0.44f, 0.04f, 0.05f), red);
            mb.Box(Vector3.zero, new Vector3(0.05f, 0.04f, 0.44f), red);
            mb.ResetMatrix();
            mb.FlatShade();
            return mb;
        });

        static Mesh Vent => Cached("vent", () =>
        {
            var mb = new MeshBuilder();
            mb.Cylinder(new Vector3(0, -0.1f, 0), 0.62f, 0.22f, 14, IronDark);
            mb.Cylinder(new Vector3(0, -0.1f, 0), 0.7f, 0.12f, 14, Brass);
            for (int i = -2; i <= 2; i++) mb.Box(new Vector3(i * 0.2f, 0.13f, 0), new Vector3(0.06f, 0.04f, 1.0f - Mathf.Abs(i) * 0.15f), Iron);
            mb.FlatShade();
            return mb;
        });

        /// <summary>Brass lamp post with a round cyan globe (the globe is a separate glowing mesh).</summary>
        static Mesh LampBody => Cached("lamp", () =>
        {
            var mb = new MeshBuilder();
            mb.Lathe(new List<Vector2> { new Vector2(0.24f, 0), new Vector2(0.22f, 0.2f), new Vector2(0.09f, 0.32f), new Vector2(0.065f, 2.6f), new Vector2(0.12f, 2.66f), new Vector2(0.16f, 2.72f), new Vector2(0.001f, 2.74f) }, 10,
                (t, u) => t < 0.3f ? BrassDark : Brass);
            Gear(mb, new Vector3(0, 1.0f, 0), 0.22f, 0.06f, Copper, BrassDark, 4);
            // Little cap above the globe.
            mb.Lathe(new List<Vector2> { new Vector2(0.2f, 3.2f), new Vector2(0.14f, 3.3f), new Vector2(0.02f, 3.42f) }, 10, (t, u) => Copper);
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f;
                mb.Box(new Vector3(Mathf.Cos(a) * 0.2f, 2.97f, Mathf.Sin(a) * 0.2f), new Vector3(0.03f, 0.48f, 0.03f), BrassDark);
            }
            mb.FlatShade();
            return mb;
        });

        static Mesh LampGlobe => Cached("lamp_globe", () => { var mb = new MeshBuilder(); mb.Sphere(new Vector3(0, 2.97f, 0), 0.2f, Color.white, 8, 10); return mb; });

        static void Lamp(IsleBuildContext ctx, Vector2 p, float yaw, float scale = 1f)
        {
            var go = ctx.Prop("Lamp", LampBody, Metal, p, yaw, scale, 0f);
            PropFactory.Spawn("Globe", LampGlobe, GlowMat, Vector3.zero, Quaternion.identity, Vector3.one, go.transform, false);
            ctx.Collider(go, 0.2f, 2.8f);
        }

        /// <summary>A post carrying a slowly turning gear (the gear itself is spawned separately).</summary>
        static Mesh GearPost => Cached("gearpost", () =>
        {
            var mb = new MeshBuilder();
            mb.Box(new Vector3(0, 0.1f, 0), new Vector3(0.8f, 0.2f, 0.6f), IronDark);
            mb.Box(new Vector3(0, 0.95f, -0.12f), new Vector3(0.22f, 1.7f, 0.22f), Iron);
            mb.Matrix = Matrix4x4.TRS(new Vector3(0, 1.55f, -0.05f), FaceZ, Vector3.one);
            mb.Cylinder(new Vector3(0, -0.12f, 0), 0.07f, 0.3f, 8, Brass);
            mb.ResetMatrix();
            mb.FlatShade();
            return mb;
        });

        /// <summary>A little "cog flower": a copper stem with a brass gear blossom and a glowing middle.</summary>
        static Mesh CogFlower(int v) => Cached("cogflower_" + v, () =>
        {
            var rng = new Rng(v * 7 + 1);
            var mb = new MeshBuilder();
            int stems = 3;
            for (int s = 0; s < stems; s++)
            {
                Vector3 b = new Vector3(rng.Range(-0.3f, 0.3f), 0, rng.Range(-0.3f, 0.3f));
                float h = rng.Range(0.4f, 0.75f);
                mb.Tube(new List<Vector3> { b, b + new Vector3(0.03f, h * 0.5f, 0), b + new Vector3(0, h, 0.03f) }, new List<float> { 0.025f, 0.02f, 0.018f }, 5, (t, a) => VerdigrisDark, false, false);
                mb.Ellipsoid(b + new Vector3(0.07f, h * 0.35f, 0), new Vector3(0.1f, 0.02f, 0.05f), 3, 5, _ => Verdigris);
                mb.Matrix = Matrix4x4.TRS(b + new Vector3(0, h, 0.03f), Quaternion.Euler(rng.Range(50f, 75f), rng.Range(0f, 360f), 0), Vector3.one);
                Color petal = s == 0 ? Brass : s == 1 ? Copper : H("#E8C86A");
                Gear(mb, Vector3.zero, 0.13f, 0.03f, petal, H("#FFF2C0"), 3);
                mb.ResetMatrix();
            }
            mb.FlatShade();
            return mb;
        });

        // ---------------------------------------------------------------- content

        /// <summary>True when a local point is inside a creature spawn circle (plus margin): trees, buildings and tall
        /// props stay out so creatures have room and close-ups aren't blocked.</summary>
        static bool NearSpawn(IsleBuildContext ctx, Vector2 p, float margin)
        {
            foreach (var a in ctx.Def.areas)
                foreach (var sp in a.spawns)
                    if ((p - new Vector2(sp.x, sp.z)).magnitude < sp.radius + margin) return true;
            return false;
        }

        public override void Populate(IsleBuildContext ctx)
        {
            var rng = ctx.Rng;
            var treeMat = MetalTree;
            var metal = Metal;
            var glow = GlowMat;

            int trees = Mathf.RoundToInt(130 * ctx.Density);
            for (int i = 0, tries = 0; i < trees && tries < trees * 8; tries++)
            {
                if (!ctx.TryRandomPoint(4f, out var p, 2.8f) || NearSpawn(ctx, p, 1.5f)) continue;
                int level = ctx.Shape.LevelAt(p);
                bool cog = rng.Chance(level >= 1 ? 0.55f : 0.38f);
                float scale = rng.Range(0.88f, 1.12f);
                if (cog)
                {
                    int v = rng.Range(0, 3);
                    var go = ctx.Tree(CogTree(v), p, rng.Range(0f, 360f), scale, 0.3f, treeMat);
                    float H = CogTreeHeight(v);
                    SpinningGear(go.transform, new Vector3(0, H * 0.86f, 0), Quaternion.identity, 0.7f, 0.14f, Copper, Brass, rng.Range(10f, 22f) * (rng.Chance(0.5f) ? 1f : -1f));
                    PropFactory.Spawn("Bulb", Bulb, glow, new Vector3(0, H + 0.12f, 0), Quaternion.identity, Vector3.one, go.transform, false);
                }
                else ctx.Tree(PatinaTree(rng.Range(0, 3)), p, rng.Range(0f, 360f), scale * (level == 2 ? 0.85f : 1f), 0.35f, treeMat);
                i++;
            }

            var rockMat = MaterialLibrary.RockMat("mech_rock", 0.55f, 0.15f);
            var rocks = new[] { PropFactory.Rock(0, H("#B58E68"), false), PropFactory.Rock(1, H("#A57E5C"), false), PropFactory.Rock(2, H("#C29A70"), false) };
            var bushes = new[] { PropFactory.Bush(0, false), PropFactory.Bush(2, true) };
            var vt = MaterialLibrary.VertexToon(0.8f);
            int scatter = Mathf.RoundToInt(290 * ctx.Density);
            int vents = 0, lamps = 0, spinners = 0;
            for (int i = 0; i < scatter; i++)
            {
                if (!ctx.TryRandomPoint(1.7f, out var p, 1.6f)) continue;
                float pick = rng.Value, yaw = rng.Range(0f, 360f);
                if (pick >= 0.55f && pick < 0.88f && NearSpawn(ctx, p, 1f)) pick = 0.95f;   // only low props in creature clearings
                if (pick < 0.15f)
                {
                    bool barrel = rng.Chance(0.4f);
                    var go = ctx.Prop(barrel ? "Barrel" : "Crate", barrel ? PropFactory.Barrel() : PropFactory.Crate(), vt, p, yaw, rng.Range(0.9f, 1.2f), 0.45f);
                    if (!barrel && rng.Chance(0.5f))
                        PropFactory.Spawn("Crate2", PropFactory.Crate(), vt, new Vector3(rng.Range(-0.1f, 0.1f), 0.7f, rng.Range(-0.1f, 0.1f)), Quaternion.Euler(0, rng.Range(0f, 40f), 0), Vector3.one * 0.8f, go.transform);
                }
                else if (pick < 0.32f) ctx.Prop("GearPile", GearPile(rng.Range(0, 3)), metal, p, yaw, rng.Range(0.8f, 1.3f), 0.5f, 0.1f);
                else if (pick < 0.45f)
                {
                    float s = rng.Range(0.6f, 1.6f);
                    ctx.Prop("Rock", rocks[rng.Range(0, rocks.Length)], rockMat, p, yaw, s, s > 1.1f ? 0.45f * s : 0f, 0.12f);
                }
                else if (pick < 0.55f) ctx.Prop("Bush", bushes[rng.Range(0, bushes.Length)], MaterialLibrary.BushMat, p, yaw, rng.Range(0.7f, 1.1f), 0f, 0.05f, true);
                else if (pick < 0.66f) ctx.Prop("Pipe", PipeElbow(rng.Range(0, 2)), metal, p, yaw, rng.Range(0.9f, 1.1f), 0.35f, 0f);
                else if (pick < 0.74f && vents < 16)
                {
                    vents++;
                    ctx.Prop("Vent", Vent, metal, p, yaw, 1f, 0f, -0.02f);
                    Steam(ctx.Root, ctx.GroundLocal(p.x, p.y) + Vector3.up * 0.2f, rng.Range(0.8f, 1.1f), rng.Range(4f, 7f));
                }
                else if (pick < 0.82f && lamps < 26) { lamps++; Lamp(ctx, p, yaw); }
                else if (pick < 0.88f && spinners < 14)
                {
                    spinners++;
                    var post = ctx.Prop("GearPost", GearPost, metal, p, yaw, 1f, 0.3f);
                    SpinningGear(post.transform, new Vector3(0, 1.55f, 0.06f), FaceZ, rng.Range(0.6f, 0.95f), 0.14f, rng.Chance(0.5f) ? Brass : Copper, BrassDark, rng.Range(14f, 30f) * (rng.Chance(0.5f) ? 1f : -1f));
                }
                else ctx.Prop("CogFlower", CogFlower(rng.Range(0, 3)), metal, p, yaw, rng.Range(1.0f, 1.5f), 0f);
            }
        }

        public override void Landmarks(IsleBuildContext ctx)
        {
            var def = ctx.Def;
            var tower = def.Point("clock_tower");
            if (tower != null) ClockTower(ctx, new Vector2(tower.x, tower.z));
            var wheel = def.Point("great_gearwheel");
            if (wheel != null) GreatGearwheel(ctx, new Vector2(wheel.x, wheel.z));
            var steam = def.Point("steam_gardens");
            if (steam != null) SteamGardens(ctx, new Vector2(steam.x, steam.z));
            var shop = def.Point("tinker_workshop");
            if (shop != null) Workshop(ctx, new Vector2(shop.x, shop.z), 0f, 7f, 6f, true);

            // Small workshops on the Gearworks Terrace.
            var heart = def.terraces.Length > 0 ? def.terraces[0] : null;
            if (heart != null)
            {
                int placed = 0;
                for (int tries = 0; tries < 60 && placed < 3; tries++)
                {
                    if (!ctx.TryRandomPoint(6.5f, out var p, 4f, new Vector2(heart.x, heart.z), heart.radius - 7f)) continue;
                    if (!FlatSpot(ctx, p, 4.2f, 1) || NearSpawn(ctx, p, 7f)) continue;
                    Vector2 toPath = new Vector2(heart.x, heart.z) - p;
                    float yaw = Mathf.Atan2(-toPath.x, -toPath.y) * Mathf.Rad2Deg;      // door (local −Z) faces the terrace centre
                    Workshop(ctx, p, yaw, 5.2f, 4.6f, false);
                    ctx.Reserve(p, 5f);
                    placed++;
                }
            }

            // Arrival plaza: a welcome arch over the north exit and brass lamps on the rim.
            var a = def.arrival;
            if (a != null)
            {
                Quaternion face = Quaternion.Euler(0, a.yaw, 0);
                Vector3 fwd = face * Vector3.forward, right = face * Vector3.right;
                Vector2 c = new Vector2(a.x, a.z);
                Vector2 f2 = new Vector2(fwd.x, fwd.z), r2 = new Vector2(right.x, right.z);
                WelcomeArch(ctx, c + f2 * 7.6f, a.yaw);
                foreach (float ang in new[] { 165f, 215f, 320f })
                {
                    float rad = (a.yaw + ang) * Mathf.Deg2Rad;
                    Vector2 p = c + new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 8.2f;
                    Lamp(ctx, p, a.yaw + ang + 180f);
                }
                Vector2 crates = c - f2 * 6.5f + r2 * 6f;
                ctx.Prop("Crate", PropFactory.Crate(), MaterialLibrary.VertexToon(0.8f), crates, a.yaw + 20f, 1.1f, 0.5f);
                ctx.Prop("Barrel", PropFactory.Barrel(), MaterialLibrary.VertexToon(0.8f), crates + r2 * 1.1f + f2 * 0.6f, 0f, 1f, 0.4f);
                ctx.Prop("GearPile", GearPile(1), Metal, crates - r2 * 1.3f + f2 * 0.8f, 30f, 1.1f, 0f);
            }
        }

        /// <summary>True when a square of half-size h around p is all on one level, off cliffs and ramps.</summary>
        static bool FlatSpot(IsleBuildContext ctx, Vector2 p, float h, int level)
        {
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                Vector2 q = p + new Vector2(x, z) * h;
                if (ctx.Shape.LevelAt(q) != level || ctx.Shape.CliffAt(q) > 0f || ctx.Shape.NearRamp(q, 1.5f) || !ctx.Shape.InsideLand(q, 3f)) return false;
            }
            return true;
        }

        static void Workshop(IsleBuildContext ctx, Vector2 p, float yaw, float w, float d, bool big)
        {
            ctx.Reserve(p, Mathf.Max(w, d) * 0.75f + 1f);
            Vector3 pos = ctx.ToLocal(ctx.Ground(ctx.World(p.x, p.y)));
            var info = BuildingFactory.Cottage(ctx.Root, big ? "TinkerWorkshop" : "Workshop", pos, yaw, w, d,
                big ? H("#F0DDB4") : H("#E9D4AC"), big ? H("#C4733C") : H("#3E9C8A"), H("#6E4A2A"), big ? H("#3FA39A") : H("#C4733C"), H("#DDAE52"));
            info.Root.layer = IslandBuilder.ObstacleLayer;
            // A big turning gear on each gable end, and a chimney puffing steam.
            for (int s = -1; s <= 1; s += 2)
                SpinningGear(info.Root.transform, new Vector3(s * (w * 0.5f + 0.18f), 3.4f, 0), FaceX, big ? 1.15f : 0.85f, 0.2f, s > 0 ? Brass : Copper, BrassDark, 16f * s);
            Steam(info.Root.transform, info.Root.transform.TransformPoint(new Vector3(w * 0.28f, 7.45f, d * 0.15f)), 0.9f, 3.5f);
            if (big) VfxFactory.LightShafts(ctx.Root, ctx.GroundLocal(p.x, p.y), 6f, 3, new Color(1f, 0.9f, 0.62f, 0.12f), 3);
        }

        static void WelcomeArch(IsleBuildContext ctx, Vector2 p, float yaw)
        {
            var mb = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(new Vector3(s * 2.9f, 0.25f, 0), new Vector3(0.75f, 0.5f, 0.75f), IronDark);
                mb.Box(new Vector3(s * 2.9f, 2.0f, 0), new Vector3(0.42f, 3.5f, 0.42f), Brass, Brass.Lighten(0.2f));
                mb.Box(new Vector3(s * 2.9f, 3.85f, 0), new Vector3(0.6f, 0.2f, 0.6f), Copper);
            }
            mb.Box(new Vector3(0, 3.6f, 0), new Vector3(6.4f, 0.32f, 0.36f), Copper, Copper.Lighten(0.15f));
            mb.Box(new Vector3(0, 3.25f, 0), new Vector3(5.6f, 0.12f, 0.2f), BrassDark);
            var go = ctx.Prop("WelcomeArch", mb.ToMesh("mech_arch"), Metal, p, yaw, 1f, 0f, 0.05f);
            for (int s = -1; s <= 1; s += 2)
            {
                var post = new GameObject("ArchPost");
                post.transform.SetParent(go.transform, false);
                post.transform.localPosition = new Vector3(s * 2.9f, 0, 0);
                ctx.Collider(post, 0.38f, 3.8f);
            }
            SpinningGear(go.transform, new Vector3(0, 4.3f, 0), FaceZ, 0.95f, 0.2f, Brass, Copper, 18f);
            SpinningGear(go.transform, new Vector3(-1.55f, 4.05f, 0.02f), FaceZ, 0.6f, 0.16f, Verdigris, Brass, -28f);
            SpinningGear(go.transform, new Vector3(1.55f, 4.05f, 0.02f), FaceZ, 0.6f, 0.16f, Verdigris, Brass, -28f);
            PropFactory.Spawn("Bulb", Bulb, GlowMat, new Vector3(0, 4.3f, 0.2f), Quaternion.identity, Vector3.one * 1.2f, go.transform, false);
        }

        static void ClockTower(IsleBuildContext ctx, Vector2 p)
        {
            ctx.Reserve(p, 5.5f);
            float hw = 1.7f, shaftH = 9.6f, houseY = shaftH, houseH = 3.2f, house = 2.1f;
            var walls = new MeshBuilder();
            walls.Box(new Vector3(0, 0.5f, 0), new Vector3(4.4f, 1.0f, 4.4f), Color.white);
            walls.Box(new Vector3(0, shaftH * 0.5f, 0), new Vector3(hw * 2f, shaftH, hw * 2f), Color.white);
            var go = ctx.Prop("ClockTower", walls.ToMesh("mech_tower_walls"), Bricks, p, 15f, 1f, 0f, 0.1f);
            ctx.Collider(go, 2.4f, 4f);

            var trim = new MeshBuilder();
            // Brass corner pillars, bands and the clock house.
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                trim.Box(new Vector3(x * hw, shaftH * 0.5f + 0.5f, z * hw), new Vector3(0.36f, shaftH - 1f, 0.36f), BrassDark, Brass);
            foreach (float y in new[] { 1.05f, 4.2f, 7.3f })
                trim.Box(new Vector3(0, y, 0), new Vector3(hw * 2f + 0.16f, 0.22f, hw * 2f + 0.16f), Copper);
            trim.Box(new Vector3(0, houseY + houseH * 0.5f, 0), new Vector3(house * 2f, houseH, house * 2f), H("#B9824A"), Copper);
            trim.Box(new Vector3(0, houseY + 0.1f, 0), new Vector3(house * 2f + 0.4f, 0.24f, house * 2f + 0.4f), Brass);
            trim.Box(new Vector3(0, houseY + houseH, 0), new Vector3(house * 2f + 0.5f, 0.26f, house * 2f + 0.5f), Brass);
            // Verdigris pyramid roof with a gear finial.
            trim.Matrix = Matrix4x4.TRS(new Vector3(0, houseY + houseH + 0.12f, 0), Quaternion.Euler(0, 45f, 0), Vector3.one);
            trim.Cone(Vector3.zero, (house + 0.3f) * 1.414f, 4.2f, 4, VerdigrisDark, Verdigris.Lighten(0.2f));
            trim.ResetMatrix();
            trim.Cylinder(new Vector3(0, houseY + houseH + 4.2f, 0), 0.06f, 1.2f, 6, Brass);
            // Clock faces (cream discs with brass rims and hour ticks) on all four sides.
            for (int s = 0; s < 4; s++)
            {
                Quaternion q = Quaternion.Euler(0, s * 90f, 0) * Quaternion.Euler(90f, 0, 0);
                Vector3 c = Quaternion.Euler(0, s * 90f, 0) * new Vector3(0, houseY + houseH * 0.5f, house + 0.02f);
                trim.Matrix = Matrix4x4.TRS(c, q, Vector3.one);
                trim.Cylinder(Vector3.zero, 1.45f, 0.08f, 28, Brass);
                trim.Cylinder(new Vector3(0, 0.04f, 0), 1.25f, 0.06f, 28, Cream);
                for (int k = 0; k < 12; k++)
                {
                    float a = k / 12f * Mathf.PI * 2f;
                    trim.Box(new Vector3(Mathf.Cos(a) * 1.02f, 0.11f, Mathf.Sin(a) * 1.02f), new Vector3(k % 3 == 0 ? 0.26f : 0.14f, 0.03f, 0.08f), IronDark);
                }
                trim.ResetMatrix();
            }
            // Warm windows up the shaft.
            var glass = new MeshBuilder();
            for (int s = 0; s < 4; s++)
            {
                Quaternion q = Quaternion.Euler(0, s * 90f, 0);
                foreach (float y in new[] { 2.8f, 6.0f })
                {
                    glass.Matrix = Matrix4x4.TRS(q * new Vector3(0, y, hw + 0.01f), q, Vector3.one);
                    glass.Box(Vector3.zero, new Vector3(0.7f, 1.1f, 0.06f), Color.white);
                    glass.ResetMatrix();
                    trim.Matrix = Matrix4x4.TRS(q * new Vector3(0, y, hw + 0.04f), q, Vector3.one);
                    trim.Box(new Vector3(0, 0.6f, 0), new Vector3(0.95f, 0.14f, 0.1f), Brass);
                    trim.Box(new Vector3(0, -0.6f, 0), new Vector3(0.95f, 0.14f, 0.1f), Brass);
                    trim.Box(new Vector3(0.42f, 0, 0), new Vector3(0.12f, 1.3f, 0.1f), Brass);
                    trim.Box(new Vector3(-0.42f, 0, 0), new Vector3(0.12f, 1.3f, 0.1f), Brass);
                    trim.Box(Vector3.zero, new Vector3(0.06f, 1.1f, 0.08f), BrassDark);
                    trim.Box(Vector3.zero, new Vector3(0.7f, 0.06f, 0.08f), BrassDark);
                    trim.ResetMatrix();
                }
            }
            trim.FlatShade();
            var trimGo = PropFactory.Spawn("Trim", trim.ToMesh("mech_tower_trim"), Metal, Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
            PropFactory.Spawn("Windows", glass.ToMesh("mech_tower_glass"), WarmGlow, Vector3.zero, Quaternion.identity, Vector3.one, go.transform, false);
            PropFactory.Spawn("Beacon", Bulb, GlowMat, new Vector3(0, houseY + houseH + 5.5f, 0), Quaternion.identity, Vector3.one * 1.8f, go.transform, false);
            SpinningGear(go.transform, new Vector3(0, houseY + houseH + 5.1f, 0), FaceZ, 0.55f, 0.12f, Brass, Copper, 20f);
            // Clock hands turn (quickly enough to see, slowly enough to be calm).
            var handMesh = Cached("clock_hands", () =>
            {
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 0.55f, 0), new Vector3(0.12f, 1.0f, 0.04f), IronDark);
                mb.Box(new Vector3(0, -0.3f, 0.02f), new Vector3(0.1f, 0.7f, 0.04f), IronDark);
                mb.Cylinder(new Vector3(0, 0, -0.03f), 0.1f, 0.08f, 8, Brass);
                return mb;
            });
            for (int s = 0; s < 4; s++)
            {
                Quaternion q = Quaternion.Euler(0, s * 90f, 0);
                var hands = PropFactory.Spawn("Hands", handMesh, Metal, q * new Vector3(0, houseY + houseH * 0.5f, house + 0.2f), q, Vector3.one, go.transform, false);
                var spin = hands.AddComponent<Spin>();
                spin.Speed = -24f;
            }
            VfxFactory.LightShafts(ctx.Root, ctx.GroundLocal(p.x, p.y), 7f, 4, new Color(1f, 0.9f, 0.62f, 0.12f), 7);
        }

        static void GreatGearwheel(IsleBuildContext ctx, Vector2 p)
        {
            ctx.Reserve(p, 8f);
            var frame = new MeshBuilder();
            float R = 4.4f, cy = R + 0.9f;
            frame.Box(new Vector3(0, 0.3f, 0), new Vector3(3.2f, 0.6f, 4f), IronDark);
            for (int s = -1; s <= 1; s += 2)
            {
                // A-frame legs either side of the wheel carrying the axle.
                frame.Tube(new List<Vector3> { new Vector3(s * 1.1f, 0.5f, -1.6f), new Vector3(s * 0.95f, cy, 0) }, new List<float> { 0.2f, 0.15f }, 6, (t, a) => Iron, true, true);
                frame.Tube(new List<Vector3> { new Vector3(s * 1.1f, 0.5f, 1.6f), new Vector3(s * 0.95f, cy, 0) }, new List<float> { 0.2f, 0.15f }, 6, (t, a) => Iron, true, true);
                frame.Box(new Vector3(s * 0.95f, cy, 0), new Vector3(0.36f, 0.5f, 0.5f), Brass);
            }
            frame.Matrix = Matrix4x4.TRS(new Vector3(0, cy, 0), FaceX, Vector3.one);
            frame.Cylinder(new Vector3(0, -1.2f, 0), 0.16f, 2.4f, 10, Brass);
            frame.ResetMatrix();
            // Support post for the little wheel.
            frame.Box(new Vector3(0, 0.25f, 6.1f), new Vector3(1.6f, 0.5f, 1.6f), IronDark);
            frame.Box(new Vector3(-0.55f, 1.5f, 6.1f), new Vector3(0.3f, 2.6f, 0.3f), Iron);
            frame.FlatShade();
            var go = ctx.Prop("GreatGearwheel", frame.ToMesh("mech_wheel_frame"), Metal, p, 0f, 1f, 0f, 0.1f);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 1.2f, 2.6f);
            box.size = new Vector3(2.2f, 2.4f, 11.5f);
            go.layer = IslandBuilder.ObstacleLayer;
            SpinningGear(go.transform, new Vector3(0, cy, 0), FaceX, R, 0.55f, Brass, Copper, 7f);
            SpinningGear(go.transform, new Vector3(0, cy - 2.4f, 6.1f), FaceX, 2.15f, 0.45f, Verdigris, Brass, -7f * R / 2.15f);
            Steam(ctx.Root, ctx.GroundLocal(p.x, p.y) + Vector3.up * 0.4f, 1.3f, 4f);
            Sparks(ctx.Root, ctx.GroundLocal(p.x, p.y) + Vector3.up * 3f, 5f, 18);
        }

        static void SteamGardens(IsleBuildContext ctx, Vector2 p)
        {
            ctx.Reserve(p, 7f);
            var mb = new MeshBuilder();
            // A round copper boiler lying on brick saddles, with rivet bands, a chimney stack and a pressure gauge.
            var axis = new List<Vector3>(); var rad = new List<float>();
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                axis.Add(new Vector3(Mathf.Lerp(-2.4f, 2.4f, t), 1.75f, 0));
                rad.Add(1.3f * Mathf.Sqrt(Mathf.Max(0.05f, 1f - Mathf.Pow(t * 2f - 1f, 8f))));
            }
            mb.Tube(axis, rad, 18, (t, a) => (Mathf.Abs(t - 0.25f) < 0.03f || Mathf.Abs(t - 0.75f) < 0.03f) ? Brass : Color.Lerp(Copper, CopperDark, Mathf.Abs(Mathf.Sin(a * 0.5f)) * 0.35f), true, true);
            for (int s = -1; s <= 1; s += 2)
                mb.Box(new Vector3(s * 1.5f, 0.45f, 0), new Vector3(0.6f, 0.9f, 2.2f), H("#B5785A"));
            mb.Cylinder(new Vector3(1.2f, 2.8f, 0), 0.38f, 3.8f, 12, IronDark);
            mb.Cylinder(new Vector3(1.2f, 6.5f, 0), 0.5f, 0.25f, 12, Brass);
            // Gauge.
            mb.Matrix = Matrix4x4.TRS(new Vector3(-0.6f, 2.5f, 1.25f), Quaternion.Euler(70f, 0, 0), Vector3.one);
            mb.Cylinder(Vector3.zero, 0.36f, 0.08f, 16, Brass);
            mb.Cylinder(new Vector3(0, 0.04f, 0), 0.3f, 0.06f, 16, Cream);
            mb.Box(new Vector3(0.08f, 0.11f, -0.06f), new Vector3(0.04f, 0.02f, 0.24f), H("#D9473A"));
            mb.ResetMatrix();
            // Pipes curling from the boiler down to three vents.
            Vector2[] ventAt = { new Vector2(-4.6f, 2.6f), new Vector2(3.8f, 3.8f), new Vector2(-1.2f, -4.8f) };
            foreach (var v in ventAt)
            {
                Vector3 start = new Vector3(Mathf.Clamp(v.x, -2f, 2f), 1.75f, Mathf.Sign(v.y) * 1.1f);
                Vector3 end = new Vector3(v.x, 0.2f, v.y);
                mb.Tube(new List<Vector3> { start, Vector3.Lerp(start, end, 0.4f) + Vector3.up * 1.1f, Vector3.Lerp(start, end, 0.8f) + Vector3.up * 0.4f, end }, new List<float> { 0.16f, 0.16f, 0.16f, 0.2f }, 8, (t, a) => Brass, true, true);
            }
            mb.FlatShade();
            var go = ctx.Prop("SteamBoiler", mb.ToMesh("mech_boiler"), Metal, p, 20f, 1f, 0f, 0.05f);
            var col = go.AddComponent<CapsuleCollider>();
            col.direction = 0; col.radius = 1.5f; col.height = 5.4f; col.center = new Vector3(0, 1.5f, 0);
            go.layer = IslandBuilder.ObstacleLayer;
            Steam(go.transform, go.transform.TransformPoint(new Vector3(1.2f, 6.8f, 0)), 1.5f, 6f);
            foreach (var v in ventAt)
            {
                Vector3 w = go.transform.TransformPoint(new Vector3(v.x, 0, v.y));
                Vector2 lp = ctx.Shape.WorldToLocal(w);
                ctx.Prop("Vent", Vent, Metal, lp, 0f, 1.1f, 0f, -0.02f);
                Steam(ctx.Root, ctx.Ground(w) + Vector3.up * 0.25f, 1.2f, 6f);
            }
            // A little garden of cog flowers around the boiler.
            var rng = new Rng(23);
            for (int i = 0; i < 14; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f), r = rng.Range(4.2f, 6.8f);
                Vector2 fp = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (ctx.IsReserved(fp, -5f) && (fp - p).magnitude < 3.5f) continue;
                if (!ctx.Shape.InsideLand(fp, 2f) || ctx.Shape.CliffAt(fp) > 0f) continue;
                ctx.Prop("CogFlower", CogFlower(i % 3), Metal, fp, rng.Range(0f, 360f), rng.Range(1.1f, 1.6f), 0f);
            }
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Vector3 o = ctx.Shape.Origin;
            VfxFactory.Motes(ctx.Root, o + Vector3.up * 2f, 50f, 100);
            VfxFactory.LightShafts(ctx.Root, o, 40f, 7, new Color(1f, 0.88f, 0.62f, 0.07f), ctx.Def.seed + 3);
            Sparks(ctx.Root, o + Vector3.up * 3f, 48f, 60);
        }

        // ---------------------------------------------------------------- barriers & arena

        public override void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            float hw = b.width * 0.5f;
            var mb = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(new Vector3(s * hw, 0.3f, 0), new Vector3(0.9f, 0.6f, 0.9f), IronDark);
                mb.Box(new Vector3(s * hw, 2.0f, 0), new Vector3(0.55f, 3.6f, 0.55f), Brass, Brass.Lighten(0.2f));
                mb.Box(new Vector3(s * hw, 3.9f, 0), new Vector3(0.75f, 0.25f, 0.75f), Copper);
                mb.Cylinder(new Vector3(s * hw, 4.0f, 0), 0.08f, 0.35f, 6, BrassDark);
            }
            mb.Box(new Vector3(0, 3.65f, 0), new Vector3(b.width + 0.5f, 0.3f, 0.4f), Copper, Copper.Lighten(0.15f));
            if (b.style == "bars")
            {
                int bars = Mathf.RoundToInt(b.width / 0.62f);
                for (int i = 0; i < bars; i++)
                {
                    float x = Mathf.Lerp(-hw + 0.55f, hw - 0.55f, i / (float)(bars - 1));
                    mb.Cylinder(new Vector3(x, 0, 0), 0.08f, 3.5f, 8, Iron);
                    mb.Sphere(new Vector3(x, 3.52f, 0), 0.11f, Brass, 4, 6);
                }
                foreach (float y in new[] { 0.7f, 2.1f })
                    mb.Box(new Vector3(0, y, 0), new Vector3(b.width - 0.5f, 0.16f, 0.16f), BrassDark);
            }
            else
            {
                // Lower rail the gears sit on.
                mb.Box(new Vector3(0, 0.25f, 0), new Vector3(b.width - 0.4f, 0.5f, 0.5f), IronDark);
            }
            mb.FlatShade();
            PropFactory.Spawn("GateFrame", mb.ToMesh("mech_gate_" + b.style), SolidMetal, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            if (b.style == "bars")
            {
                SpinningGear(parent, new Vector3(0, 3.65f, -0.3f), FaceZ, 0.75f, 0.18f, Brass, Copper, 14f, true, SolidMetal);
                PropFactory.Spawn("Lock", Bulb, GlowMat, new Vector3(0, 3.65f, -0.45f), Quaternion.identity, Vector3.one * 1.1f, parent, false);
            }
            else
            {
                // Interlocking gears fill the gate: a big one in the middle, smaller ones either side.
                float big = Mathf.Min(1.4f, hw * 0.45f), side = big * 0.68f;
                SpinningGear(parent, new Vector3(0, 1.75f, 0), FaceZ, big, 0.28f, Brass, Copper, 10f, true, SolidMetal);
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * (big + side + 0.08f);
                    SpinningGear(parent, new Vector3(x, 1.5f, 0.04f), FaceZ, side, 0.24f, Copper, Brass, -10f * big / side, true, SolidMetal);
                    SpinningGear(parent, new Vector3(s * (hw - 0.55f), 2.95f, -0.02f), FaceZ, 0.45f, 0.18f, Verdigris, Brass, 18f, true, SolidMetal);
                }
                PropFactory.Spawn("KeyHole", Bulb, GlowMat, new Vector3(0, 1.75f, -0.3f), Quaternion.identity, Vector3.one * 1.3f, parent, false);
            }
            for (int s = -1; s <= 1; s += 2)
                PropFactory.Spawn("PostLamp", Bulb, GlowMat, new Vector3(s * hw, 4.3f, 0), Quaternion.identity, Vector3.one * 1.1f, parent, false);
        }


        /// <summary>
        /// A low railing round the guardian's perch (the flat top of the highest plateau) with boundary colliders, so a
        /// knockback can't push you off the edge. The ramp mouth stays open.
        /// </summary>
        static void PerchRail(IsleBuildContext ctx, System.Action<MeshBuilder, Vector3, Vector3, int> segment, Material mat)
        {
            var shape = ctx.Shape;
            if (shape.Plateaus.Count == 0) return;
            var top = shape.Plateaus[shape.Plateaus.Count - 1];
            var mb = new MeshBuilder();
            var root = new GameObject("PerchRail").transform;
            root.SetParent(ctx.Root, false);
            const int n = 56;
            for (int i = 0; i < n; i++)
            {
                float th0 = i / (float)n * Mathf.PI * 2f, th1 = (i + 1f) / n * Mathf.PI * 2f;
                Vector2 a = top.C + new Vector2(Mathf.Cos(th0), Mathf.Sin(th0)) * (top.R(th0) - top.Data.cliff - 0.25f);
                Vector2 b = top.C + new Vector2(Mathf.Cos(th1), Mathf.Sin(th1)) * (top.R(th1) - top.Data.cliff - 0.25f);
                if (shape.NearRamp((a + b) * 0.5f, 1.0f) || shape.NearRamp(a, 0.6f) || shape.NearRamp(b, 0.6f)) continue;
                Vector3 A = new Vector3(a.x, shape.LocalHeight(a), a.y), B = new Vector3(b.x, shape.LocalHeight(b), b.y);
                segment(mb, A, B, i);
                var wall = new GameObject("RailWall");
                wall.transform.SetParent(root, false);
                wall.transform.localPosition = (A + B) * 0.5f;
                wall.transform.localRotation = Quaternion.LookRotation(new Vector3(b.x - a.x, 0, b.y - a.y));
                var bc = wall.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.35f, 2.2f, (b - a).magnitude + 0.1f);
                bc.center = new Vector3(0, 1.0f, 0);
                wall.layer = IslandBuilder.BoundaryLayer;
            }
            if (mb.VertexCount > 0) PropFactory.Spawn("PerchRailMesh", mb.ToMesh("perch_rail"), mat, Vector3.zero, Quaternion.identity, Vector3.one, root);
        }

        public override void ArenaDecor(IsleBuildContext ctx, Vector3 center, float radius)
        {
            PerchRail(ctx, (mb, a, b, i) =>
            {
                mb.Cylinder(a - Vector3.up * 0.1f, 0.07f, 1.2f, 8, BrassDark);
                if (i % 2 == 0) mb.Sphere(a + Vector3.up * 1.12f, 0.1f, Brass, 4, 6);
                foreach (float y in new[] { 0.5f, 0.98f })
                    mb.Tube(new List<Vector3> { a + Vector3.up * y, b + Vector3.up * y }, new List<float> { 0.045f, 0.045f }, 6, (t, u) => y > 0.7f ? Brass : Copper, false, false);
            }, Metal);
            var shape = ctx.Shape;
            Vector2 c = shape.WorldToLocal(center);
            // Lamp pillars with little gears around the rim (leaving the ramp mouth open).
            var pillar = Cached("arena_pillar", () =>
            {
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 0.25f, 0), new Vector3(1.0f, 0.5f, 1.0f), IronDark);
                mb.Lathe(new List<Vector2> { new Vector2(0.38f, 0.5f), new Vector2(0.3f, 0.7f), new Vector2(0.26f, 2.6f), new Vector2(0.36f, 2.8f), new Vector2(0.42f, 2.95f), new Vector2(0.001f, 3.0f) }, 10, (t, u) => t > 0.8f ? Copper : Brass);
                mb.FlatShade();
                return mb;
            });
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + 0.15f;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + 1.5f);
                if (shape.NearRamp(p, 1.8f)) continue;
                var go = PropFactory.Spawn("ArenaPillar", pillar, Metal, ctx.ToLocal(ctx.Ground(shape.LocalToWorld(p))) - Vector3.up * 0.05f, Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one, ctx.Root);
                ctx.Collider(go, 0.45f, 3f);
                PropFactory.Spawn("Globe", Bulb, GlowMat, new Vector3(0, 3.25f, 0), Quaternion.identity, Vector3.one * 1.6f, go.transform, false);
                SpinningGear(go.transform, new Vector3(0, 1.7f, 0.32f), FaceZ, 0.38f, 0.1f, i % 2 == 0 ? Verdigris : Copper, Brass, i % 2 == 0 ? 25f : -25f);
            }
            // A giant clock face laid into the arena floor (follows the ground, no collider).
            var face = new MeshBuilder();
            float R = radius - 0.9f;
            int rings = 8, segs = 72;
            Color dial = H("#6E5236"), dialEdge = H("#5A4230");
            int c0 = face.AddVertex(new Vector3(c.x, shape.LocalHeight(c) + 0.07f, c.y), Vector3.up, dial.Lighten(0.08f), Vector2.zero);
            var idx = new int[rings + 1, segs];
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float th = s / (float)segs * Mathf.PI * 2f;
                Vector2 q = c + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * R * r / rings;
                Color col = r >= rings - 1 ? Brass : Color.Lerp(dial.Lighten(0.08f), dialEdge, r / (float)rings);
                idx[r, s] = face.AddVertex(new Vector3(q.x, shape.LocalHeight(q) + 0.07f, q.y), Vector3.up, col, Vector2.zero);
            }
            for (int s = 0; s < segs; s++) face.AddTriangle(c0, idx[1, (s + 1) % segs], idx[1, s]);
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                face.AddTriangle(idx[r, s], idx[r, s1], idx[r + 1, s1]);
                face.AddTriangle(idx[r, s], idx[r + 1, s1], idx[r + 1, s]);
            }
            // Hour marks and two big hands.
            for (int k = 0; k < 12; k++)
            {
                float th = k / 12f * Mathf.PI * 2f;
                Vector2 q = c + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * (R - 1.0f);
                face.Matrix = Matrix4x4.TRS(new Vector3(q.x, shape.LocalHeight(q) + 0.1f, q.y), Quaternion.Euler(0, -th * Mathf.Rad2Deg, 0), Vector3.one);
                face.Box(Vector3.zero, new Vector3(k % 3 == 0 ? 1.1f : 0.6f, 0.04f, 0.28f), Cream);
                face.ResetMatrix();
            }
            float hy = shape.LocalHeight(c) + 0.12f;
            face.Matrix = Matrix4x4.TRS(new Vector3(c.x, hy, c.y), Quaternion.Euler(0, 30f, 0), Vector3.one);
            face.Box(new Vector3(0, 0, R * 0.32f), new Vector3(0.45f, 0.04f, R * 0.64f), Brass);
            face.ResetMatrix();
            face.Matrix = Matrix4x4.TRS(new Vector3(c.x, hy + 0.01f, c.y), Quaternion.Euler(0, 135f, 0), Vector3.one);
            face.Box(new Vector3(0, 0, R * 0.22f), new Vector3(0.55f, 0.04f, R * 0.44f), Copper);
            face.ResetMatrix();
            face.Cylinder(new Vector3(c.x, hy - 0.02f, c.y), 0.5f, 0.08f, 16, Brass);
            PropFactory.Spawn("ClockFloor", face.ToMesh("mech_clock_floor"), MaterialLibrary.VertexToon(0f), Vector3.zero, Quaternion.identity, Vector3.one, ctx.Root, false);
            // Floor vents that hiss when the Gearkeeper overheats.
            for (int k = 0; k < 4; k++)
            {
                float th = (k / 4f + 0.125f) * Mathf.PI * 2f;
                Vector2 q = c + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * (R * 0.68f);
                ctx.Prop("ArenaVent", Vent, Metal, q, th * Mathf.Rad2Deg, 0.9f, 0f, -0.02f);
                Steam(ctx.Root, ctx.GroundLocal(q.x, q.y) + Vector3.up * 0.2f, 0.7f, 2.5f);
            }
            Sparks(ctx.Root, center + Vector3.up * 2f, radius, 30);
        }
    }
}
