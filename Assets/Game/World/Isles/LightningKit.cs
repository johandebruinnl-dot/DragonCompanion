using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Lightning Isle: slate-violet ground with teal Thundergrass meadows under a dark violet storm sky,
    /// zig-zag storm trees with puffy cloud canopies, glowing yellow crystals, copper lightning rods that catch
    /// friendly strikes, sparkling puddles, the Thunder Spire, the Rod Circle, the Storm Pools and the Crystal Grove,
    /// crackling storm walls as barriers and a ring of rods around the Tempest Throne. Short arcs
    /// (<see cref="VfxFactory.LightningArcs"/>) crackle near the camera so the isle feels exciting, not scary.
    /// </summary>
    [IsleKit("Lightning")]
    [UnityEngine.Scripting.Preserve]
    public class LightningKit : IsleKit
    {
        static Color H(string s) => ColorUtil.Hex(s);

        static readonly Color Slate = H("#66709E"), SlateDark = H("#525A86"), Teal = H("#3AA2B0"), Lavender = H("#8E96C6"), Glint = H("#F0DC6A");
        static readonly Color Bark = H("#3E3660"), BarkLight = H("#5E5288"), Cloud = H("#EEF0FF"), CloudDark = H("#6A76B8"), Yellow = H("#FFE45C"), YellowPale = H("#FFF6B0");
        static readonly Color Copper = H("#D0844A"), CopperDark = H("#8E522C"), Stone = H("#B4AED6"), StoneDark = H("#8A84B4");
        public static readonly Color ArcColor = H("#FFF6A0");

        // ---------------------------------------------------------------- materials & mesh cache

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh("light_" + key);
            Meshes[key] = m;
            return m;
        }

        static Material TreeMat => MaterialLibrary.Toon("light_tree", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.7f, Paint = 0.8f, RampSmooth = 0.18f, Occluder = true, Translucency = 0.15f, Shade = new Color(0.62f, 0.66f, 0.86f),
            Rim = new Color(0.9f, 0.85f, 1f, 0.3f)
        });

        static Material CrystalMat => MaterialLibrary.Toon("light_crystal", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = H("#FFD84A") * 0.55f, Outline = 0.7f, Occluder = true, Rim = new Color(1f, 1f, 0.85f, 0.6f), Spec = new Color(1f, 1f, 1f, 0.5f)
        });

        static Material Metal => MaterialLibrary.Toon("light_metal", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.8f, Paint = 0.35f, Occluder = true, Spec = new Color(1f, 0.85f, 0.7f, 0.5f), Rim = new Color(1f, 0.9f, 0.8f, 0.3f)
        });

        static Material SolidMetal => MaterialLibrary.Toon("light_metal_solid", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.8f, Paint = 0.35f, Spec = new Color(1f, 0.85f, 0.7f, 0.5f), Rim = new Color(1f, 0.9f, 0.8f, 0.3f)
        });

        static Material TipGlow => MaterialLibrary.Emissive("light_tip", H("#FFFBD8"), H("#FFE45C") * 1.8f);
        static Material SigilGlow => MaterialLibrary.Emissive("light_sigil", H("#FFF2A0"), H("#FFD23F") * 1.3f);
        static Material Puddle => MaterialLibrary.Water("light_puddle", H("#5C7EE0").WithAlpha(0.85f), H("#24246E").WithAlpha(0.95f), new Vector4(0.02f, 0.015f, 1.6f, 0.6f), 0.12f);

        // ---------------------------------------------------------------- palette

        public override Color Ground(IsleBuildContext ctx, Vector2 p, float h, int level, float slope, float rim)
        {
            float n = Noise.Fbm2(p.x * 0.1f, p.y * 0.1f, 3, 5f);
            float g = Noise.Fbm2(p.x * 0.045f + 9f, p.y * 0.045f - 2f, 3, 11f);
            Color c;
            if (level == 0)
            {
                c = Color.Lerp(Slate, SlateDark, MathUtil.Smooth(0.35f, 0.75f, n));
                c = Color.Lerp(c, Teal, MathUtil.Smooth(0.4f, 0.58f, g) * 0.85f);
            }
            else
            {
                c = Color.Lerp(Lavender, Slate, MathUtil.Smooth(0.3f, 0.8f, n));
                c = Color.Lerp(c, Teal, MathUtil.Smooth(0.5f, 0.66f, g) * 0.55f);
                if (level >= 2) c = c.Lighten(0.08f);
            }
            // Little glints of crystal dust.
            c = Color.Lerp(c, Glint, MathUtil.Smooth(0.68f, 0.82f, Noise.Fbm2(p.x * 0.22f - 5f, p.y * 0.22f + 1f, 2, 4f)) * 0.35f);
            c = Color.Lerp(c, CliffLip(ctx), slope * 0.65f);
            c = Color.Lerp(c, c.Lighten(0.14f), MathUtil.Smooth(3f, 0f, rim) * 0.5f);
            return c;
        }

        public override Color CliffLip(IsleBuildContext ctx) => H("#56508A");
        public override Color[] Strata(IsleBuildContext ctx) => new[] { H("#7470A4"), H("#5E5A8E"), H("#827EB2"), H("#4E4A7A"), H("#6A6698"), H("#423E6C") };
        public override Material CliffMaterial(IsleBuildContext ctx) => MaterialLibrary.RockMat("isle_cliff_" + ctx.Def.id, 0.09f, 0.05f, 1.1f);
        public override Color PathCenter(IsleBuildContext ctx) => H("#C8C0EA");
        public override Color PathEdge(IsleBuildContext ctx) => H("#9088BC");
        public override Color PlazaStone(IsleBuildContext ctx) => H("#D4D8EC");
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => (H("#2C7E8E"), H("#94F2EA"));
        public override float GrassDensity => 0.85f;

        // ---------------------------------------------------------------- prop meshes

        /// <summary>A storm tree: a zig-zag trunk like a lightning bolt and puffy storm-cloud canopies.</summary>
        static Mesh StormTree(int v) => Cached("tree_" + v, () =>
        {
            var rng = new Rng(v * 31 + 9);
            var mb = new MeshBuilder();
            float H = v == 2 ? 6.4f : v == 1 ? 5.2f : 4.4f;
            var pts = new List<Vector3>(); var rad = new List<float>();
            float side = rng.Chance(0.5f) ? 1f : -1f;
            int bends = 4;
            for (int i = 0; i <= bends; i++)
            {
                float t = i / (float)bends;
                float x = (i % 2 == 1 ? 0.35f : -0.1f) * side * (i == 0 ? 0f : 1f);
                pts.Add(new Vector3(x, t * H * 0.62f, (i % 2 == 0 ? 0.08f : -0.08f) * (i == 0 ? 0f : 1f)));
                rad.Add(Mathf.Lerp(0.3f, 0.12f, t) + (i == 0 ? 0.1f : 0f));
            }
            mb.Tube(pts, rad, 7, (t, a) => Color.Lerp(Bark, BarkLight, t), true, true);
            Vector3 top = pts[pts.Count - 1];
            int puffs = 4 + v;
            for (int i = 0; i < puffs; i++)
            {
                float a = i / (float)puffs * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                bool crown = i == 0;
                Vector3 c = crown ? top + new Vector3(0, H * 0.24f, 0) : top + new Vector3(Mathf.Cos(a) * H * 0.17f, H * rng.Range(0.08f, 0.2f), Mathf.Sin(a) * H * 0.17f);
                float r = (crown ? 0.27f : rng.Range(0.18f, 0.23f)) * H;
                int seed = rng.Range(0, 999);
                mb.Ellipsoid(c, new Vector3(r, r * 0.78f, r), 8, 10, d => Color.Lerp(CloudDark, Cloud, Mathf.Clamp01(d.y * 0.6f + 0.55f)),
                    d => 1f + (Noise.Fbm3(d * 2.4f + Vector3.one * seed, 2, seed) - 0.5f) * 0.3f);
            }
            // Little glowing "spark fruit" peeking out of the canopy.
            for (int i = 0; i < 6; i++)
            {
                Vector3 d = new Vector3(rng.Range(-1f, 1f), rng.Range(-0.2f, 0.8f), rng.Range(-1f, 1f)).normalized;
                mb.Sphere(top + new Vector3(0, H * 0.14f, 0) + d * H * 0.3f, 0.09f, YellowPale, 3, 5);
            }
            return mb;
        });

        static Mesh Crystals(int v) => Cached("crystals_" + v, () =>
        {
            var rng = new Rng(v * 13 + 2);
            var mb = new MeshBuilder();
            int n = 3 + v % 3;
            for (int i = 0; i < n; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f), tilt = i == 0 ? rng.Range(0f, 8f) : rng.Range(14f, 38f);
                float h = i == 0 ? rng.Range(1.0f, 1.6f) : rng.Range(0.45f, 0.95f);
                float r = h * 0.2f;
                mb.Matrix = Matrix4x4.TRS(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (i == 0 ? 0f : 0.2f), Quaternion.Euler(tilt * Mathf.Sin(a), rng.Range(0f, 60f), -tilt * Mathf.Cos(a)), Vector3.one);
                mb.Lathe(new List<Vector2> { new Vector2(r * 0.7f, -0.1f), new Vector2(r, h * 0.2f), new Vector2(r * 0.85f, h * 0.78f), new Vector2(0.001f, h) }, 6,
                    (t, u) => Color.Lerp(H("#F2B830"), YellowPale, t));
            }
            mb.ResetMatrix();
            mb.FlatShade();
            return mb;
        });

        static Mesh Spire => Cached("spire", () =>
        {
            var rng = new Rng(5);
            var mb = new MeshBuilder();
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + rng.Range(-0.2f, 0.2f);
                bool main = i == 0;
                float h = main ? 9.5f : rng.Range(2.4f, 5.2f), r = main ? 1.15f : h * 0.18f, tilt = main ? 0f : rng.Range(12f, 30f);
                Vector3 at = main ? Vector3.zero : new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rng.Range(1.1f, 2.2f);
                mb.Matrix = Matrix4x4.TRS(at, Quaternion.Euler(tilt * Mathf.Sin(a), rng.Range(0f, 60f), -tilt * Mathf.Cos(a)), Vector3.one);
                mb.Lathe(new List<Vector2> { new Vector2(r * 0.7f, -0.2f), new Vector2(r, h * 0.15f), new Vector2(r * 0.8f, h * 0.8f), new Vector2(0.001f, h) }, 6,
                    (t, u) => Color.Lerp(H("#EFA82A"), YellowPale, t * t));
            }
            mb.ResetMatrix();
            mb.FlatShade();
            return mb;
        });

        /// <summary>Copper lightning rod with coil rings; the tip is a separate glowing ball.</summary>
        static Mesh Rod(float h) => Cached($"rod_{h:0.0}", () =>
        {
            var mb = new MeshBuilder();
            mb.Lathe(new List<Vector2> { new Vector2(0.32f, 0), new Vector2(0.28f, 0.2f), new Vector2(0.11f, 0.32f), new Vector2(0.07f, h * 0.5f), new Vector2(0.045f, h - 0.1f), new Vector2(0.001f, h + 0.15f) }, 8,
                (t, u) => t < 0.12f ? StoneDark : Color.Lerp(CopperDark, Copper, t));
            for (int i = 0; i < 3; i++)
            {
                float y = h * (0.55f + i * 0.12f);
                mb.Matrix = Matrix4x4.Translate(new Vector3(0, y, 0));
                mb.Lathe(new List<Vector2> { new Vector2(0.08f, -0.035f), new Vector2(0.17f, -0.035f), new Vector2(0.17f, 0.035f), new Vector2(0.08f, 0.035f), new Vector2(0.08f, -0.035f) }, 12, (t, u) => H("#E8B060"));
                mb.ResetMatrix();
            }
            mb.FlatShade();
            return mb;
        });

        static Mesh Ball => Cached("ball", () => { var mb = new MeshBuilder(); mb.Sphere(Vector3.zero, 0.17f, Color.white, 6, 8); return mb; });

        static Mesh SparkFlowers(int v) => Cached("flowers_" + v, () =>
        {
            var rng = new Rng(v * 19 + 4);
            var mb = new MeshBuilder();
            for (int s = 0; s < 4; s++)
            {
                Vector3 b = new Vector3(rng.Range(-0.35f, 0.35f), 0, rng.Range(-0.35f, 0.35f));
                float h = rng.Range(0.3f, 0.6f);
                mb.Tube(new List<Vector3> { b, b + new Vector3(0.02f, h, 0) }, new List<float> { 0.018f, 0.012f }, 4, (t, a) => H("#2E8C8C"), false, false);
                // A five-pointed star of petals.
                for (int k = 0; k < 5; k++)
                {
                    float a = k / 5f * Mathf.PI * 2f;
                    Vector3 c = b + new Vector3(0.02f, h + 0.01f, 0) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.06f;
                    mb.Matrix = Matrix4x4.TRS(c, Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one);
                    mb.Ellipsoid(Vector3.zero, new Vector3(0.07f, 0.015f, 0.03f), 3, 5, _ => s % 2 == 0 ? Yellow : H("#B8A8FF"));
                    mb.ResetMatrix();
                }
                mb.Sphere(b + new Vector3(0.02f, h + 0.03f, 0), 0.03f, Color.white, 3, 4);
            }
            return mb;
        });

        static Mesh CloudBush(int v) => Cached("cloudbush_" + v, () =>
        {
            var rng = new Rng(v * 23 + 6);
            var mb = new MeshBuilder();
            int n = 3 + v;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                float r = rng.Range(0.38f, 0.55f);
                Vector3 c = new Vector3(Mathf.Cos(a) * 0.32f, r * 0.7f, Mathf.Sin(a) * 0.32f);
                int seed = rng.Range(0, 999);
                mb.Ellipsoid(c, new Vector3(r, r * 0.8f, r), 7, 9, d => Color.Lerp(CloudDark, Cloud, d.y * 0.5f + 0.5f), d => 1f + (Noise.Fbm3(d * 2.5f + Vector3.one * seed, 2, seed) - 0.5f) * 0.3f);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = new Vector3(rng.Range(-1f, 1f), rng.Range(0.2f, 1f), rng.Range(-1f, 1f)).normalized;
                mb.Sphere(new Vector3(0, 0.45f, 0) + d * 0.55f, 0.06f, YellowPale, 3, 4);
            }
            return mb;
        });

        /// <summary>A puddle that hugs the ground (per-instance mesh; soft transparent rim).</summary>
        static GameObject PuddleAt(IsleBuildContext ctx, Vector2 c, float radius, int seed)
        {
            var mb = new MeshBuilder();
            float y = ctx.Shape.LocalHeight(c);
            int center = mb.AddVertex(new Vector3(c.x, y + 0.05f, c.y), Vector3.up, Color.white, new Vector2(0.5f, 0.5f));
            const int segs = 24;
            for (int s = 0; s <= segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                float r = radius * (1f + (Noise.Fbm2(Mathf.Cos(a) * 1.8f + seed, Mathf.Sin(a) * 1.8f, 2, 4f) - 0.5f) * 0.5f);
                Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                mb.AddVertex(new Vector3(q.x, ctx.Shape.LocalHeight(q) + 0.05f, q.y), Vector3.up, new Color(1, 1, 1, 0.25f), new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int s = 0; s < segs; s++) mb.AddTriangle(center, center + s + 2, center + s + 1);
            var go = new GameObject("Puddle");
            go.transform.SetParent(ctx.Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("light_puddle");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Puddle;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static bool FlatEnough(IsleBuildContext ctx, Vector2 c, float r)
        {
            float h0 = ctx.Shape.LocalHeight(c);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                if (Mathf.Abs(ctx.Shape.LocalHeight(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r) - h0) > 0.35f) return false;
            }
            return ctx.Shape.CliffAt(c) <= 0f;
        }

        static LightningKitStorm StormFx(IsleBuildContext ctx)
        {
            var fx = ctx.Root.GetComponent<LightningKitStorm>();
            if (fx == null) fx = ctx.Root.gameObject.AddComponent<LightningKitStorm>();
            return fx;
        }

        /// <summary>A lightning rod at a local ground point; returns the world position of its glowing tip.</summary>
        static Vector3 RodAt(IsleBuildContext ctx, Transform parent, Vector2 p, float h, bool strikes = true)
        {
            var go = ctx.Prop("LightningRod", Rod(h), Metal, p, 0f, 1f, 0f, 0.05f);
            if (parent != ctx.Root) go.transform.SetParent(parent, true);
            ctx.Collider(go, 0.22f, h);
            PropFactory.Spawn("Tip", Ball, TipGlow, new Vector3(0, h + 0.05f, 0), Quaternion.identity, Vector3.one, go.transform, false);
            Vector3 tip = go.transform.TransformPoint(new Vector3(0, h + 0.05f, 0));
            var fx = StormFx(ctx);
            fx.Sparks.Add(tip);
            if (strikes) fx.StrikeTargets.Add(tip);
            return tip;
        }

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
            var treeMat = TreeMat;
            var crystalMat = CrystalMat;
            var fx = StormFx(ctx);

            int trees = Mathf.RoundToInt(150 * ctx.Density);
            for (int i = 0, tries = 0; i < trees && tries < trees * 8; tries++)
            {
                if (!ctx.TryRandomPoint(4f, out var p, 2.8f) || NearSpawn(ctx, p, 1.5f)) continue;
                int level = ctx.Shape.LevelAt(p);
                if (rng.Chance(0.24f))
                {
                    // Tall glowing crystal spires stand in for some trees.
                    float s = rng.Range(1.3f, 2.4f);
                    var go = ctx.Prop("CrystalSpire", Crystals(rng.Range(0, 4)), crystalMat, p, rng.Range(0f, 360f), s, 0.35f * s, 0.05f);
                    if (i % 3 == 0) fx.Sparks.Add(go.transform.position + Vector3.up * 1.4f * s);
                }
                else ctx.Tree(StormTree(rng.Range(0, 3)), p, rng.Range(0f, 360f), rng.Range(0.88f, 1.12f) * (level == 2 ? 0.85f : 1f), 0.3f, treeMat);
                i++;
            }

            var rockMat = MaterialLibrary.RockMat("light_rock", 0.55f, 0.05f);
            var rocks = new[] { PropFactory.Rock(0, H("#6A6894"), false), PropFactory.Rock(1, H("#5C5A86"), false), PropFactory.Rock(2, H("#7A76A6"), false) };
            var vt = MaterialLibrary.VertexToon(0.8f);
            int scatter = Mathf.RoundToInt(300 * ctx.Density);
            int puddles = 0, rods = 0;
            for (int i = 0; i < scatter; i++)
            {
                if (!ctx.TryRandomPoint(1.7f, out var p, 1.6f)) continue;
                float pick = rng.Value, yaw = rng.Range(0f, 360f);
                if (pick >= 0.54f && pick < 0.62f && NearSpawn(ctx, p, 1f)) pick = 0.7f;   // no rods in creature clearings
                if (pick < 0.24f)
                {
                    float s = rng.Range(0.6f, 1.7f);
                    var go = ctx.Prop("Rock", rocks[rng.Range(0, rocks.Length)], rockMat, p, yaw, s, s > 1.1f ? 0.45f * s : 0f, 0.12f);
                    if (s > 1f) PropFactory.Spawn("Shard", Crystals(rng.Range(0, 4)), crystalMat, new Vector3(0.25f, 0.35f, 0.1f), Quaternion.Euler(0, rng.Range(0f, 360f), 0), Vector3.one * 0.45f, go.transform);
                }
                else if (pick < 0.42f)
                {
                    float s = rng.Range(0.5f, 1.0f);
                    var go = ctx.Prop("Crystals", Crystals(rng.Range(0, 4)), crystalMat, p, yaw, s, 0f, 0.05f);
                    if (rng.Chance(0.3f)) fx.Sparks.Add(go.transform.position + Vector3.up * 1.1f * s);
                }
                else if (pick < 0.54f && puddles < 32 && FlatEnough(ctx, p, 1.6f)) { puddles++; PuddleAt(ctx, p, rng.Range(0.7f, 1.6f), i); }
                else if (pick < 0.62f && rods < 22) { rods++; RodAt(ctx, ctx.Root, p, rng.Range(3.0f, 4.4f)); }
                else if (pick < 0.84f) ctx.Prop("SparkFlowers", SparkFlowers(rng.Range(0, 3)), vt, p, yaw, rng.Range(1.0f, 1.4f), 0f);
                else ctx.Prop("CloudBush", CloudBush(rng.Range(0, 3)), MaterialLibrary.Toon("light_bush", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.6f, Paint = 0.8f, Translucency = 0.2f, Occluder = true }), p, yaw, rng.Range(0.8f, 1.3f), 0f);
            }
        }

        public override void Landmarks(IsleBuildContext ctx)
        {
            var def = ctx.Def;
            var fx = StormFx(ctx);
            var spire = def.Point("thunder_spire");
            if (spire != null)
            {
                Vector2 p = new Vector2(spire.x, spire.z);
                ctx.Reserve(p, 6f);
                var go = ctx.Prop("ThunderSpire", Spire, CrystalMat, p, 0f, 1f, 0f, 0.2f);
                ctx.Collider(go, 2.4f, 6f);
                // Copper scaffold ring around the spire.
                var ring = new MeshBuilder();
                ring.Matrix = Matrix4x4.Translate(new Vector3(0, 4.2f, 0));
                ring.Lathe(new List<Vector2> { new Vector2(2.7f, -0.12f), new Vector2(3.0f, -0.12f), new Vector2(3.0f, 0.12f), new Vector2(2.7f, 0.12f), new Vector2(2.7f, -0.12f) }, 28, (t, u) => Copper);
                ring.ResetMatrix();
                for (int i = 0; i < 4; i++)
                {
                    float a = i / 4f * Mathf.PI * 2f + 0.4f;
                    ring.Cylinder(new Vector3(Mathf.Cos(a) * 2.85f, 0, Mathf.Sin(a) * 2.85f), 0.1f, 4.3f, 6, CopperDark);
                }
                ring.FlatShade();
                PropFactory.Spawn("Scaffold", ring.ToMesh("light_scaffold"), Metal, Vector3.zero, Quaternion.identity, Vector3.one, go.transform);
                Vector3 tip = go.transform.TransformPoint(new Vector3(0, 9.3f, 0));
                for (int k = 0; k < 4; k++) fx.Sparks.Add(tip + Vector3.down * k * 1.6f);
                fx.StrikeTargets.Add(tip);
                fx.StrikeTargets.Add(tip);
                VfxFactory.LightShafts(ctx.Root, ctx.GroundLocal(p.x, p.y), 7f, 4, new Color(1f, 0.92f, 0.55f, 0.12f), 11);
                SparkMotes(ctx.Root, ctx.GroundLocal(p.x, p.y) + Vector3.up * 3f, 5f, 40);
            }

            var circle = def.Point("rod_circle");
            if (circle != null)
            {
                Vector2 c = new Vector2(circle.x, circle.z);
                ctx.Reserve(c, 7.5f);
                // Lavender stone disc with a glowing crystal in the middle and eight rods round it.
                var disc = new MeshBuilder();
                float y = ctx.Shape.LocalHeight(c);
                disc.Cylinder(new Vector3(0, -0.3f, 0), 6.3f, 0.42f, 40, Stone);
                disc.Cylinder(new Vector3(0, -0.3f, 0), 6.5f, 0.3f, 40, StoneDark);
                var d = ctx.Prop("RodCircleFloor", disc.ToMesh("light_circle"), MaterialLibrary.Toon("light_stone", new MaterialLibrary.ToonOptions { Color = Color.white, Texture = TextureFactory.Cobblestone(), WorldUV = 0.3f, Outline = 0.5f, Paint = 0.6f }), c, 0f, 1f, 0f, 0f);
                var mid = ctx.Prop("CircleCrystal", Crystals(2), CrystalMat, c, 30f, 1.8f, 0.6f, -0.1f);
                fx.Sparks.Add(mid.transform.position + Vector3.up * 2.2f);
                var tips = new List<Vector3>();
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f;
                    tips.Add(RodAt(ctx, ctx.Root, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5.6f, 3.6f + (i % 2) * 0.6f, i % 2 == 0));
                }
                for (int i = 0; i < tips.Count; i++) fx.Links.Add((tips[i], tips[(i + 1) % tips.Count]));
                for (int i = 0; i < 4; i++) fx.Links.Add((tips[i * 2], mid.transform.position + Vector3.up * 2.2f));
            }

            var pools = def.Point("storm_pools");
            if (pools != null)
            {
                Vector2 c = new Vector2(pools.x, pools.z);
                ctx.Reserve(c, 7f);
                var rng = new Rng(77);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                    Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i == 0 ? 0f : rng.Range(3f, 5.5f));
                    if (!FlatEnough(ctx, q, 1.5f)) continue;
                    PuddleAt(ctx, q, i == 0 ? 2.6f : rng.Range(1.1f, 1.8f), 40 + i);
                    var cr = ctx.Prop("PoolCrystal", Crystals(i % 4), CrystalMat, q + new Vector2(Mathf.Cos(a + 1f), Mathf.Sin(a + 1f)) * (i == 0 ? 3f : 2f), rng.Range(0f, 360f), rng.Range(0.6f, 1.1f), 0f, 0.05f);
                    fx.Sparks.Add(cr.transform.position + Vector3.up * 0.9f);
                }
                SparkMotes(ctx.Root, ctx.GroundLocal(c.x, c.y) + Vector3.up * 1f, 6f, 40);
            }

            var grove = def.Point("crystal_grove");
            if (grove != null)
            {
                Vector2 c = new Vector2(grove.x, grove.z);
                ctx.Reserve(c, 6f);
                var rng = new Rng(91);
                for (int i = 0; i < 7; i++)
                {
                    float a = i / 7f * Mathf.PI * 2f;
                    Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i == 0 ? 0f : 3.6f);
                    float s = i == 0 ? 3.2f : rng.Range(1.6f, 2.5f);
                    var go = ctx.Prop("GroveCrystal", Crystals(i % 4), CrystalMat, q, rng.Range(0f, 360f), s, 0.4f * s, 0.1f);
                    fx.Sparks.Add(go.transform.position + Vector3.up * 1.3f * s);
                }
                VfxFactory.LightShafts(ctx.Root, ctx.GroundLocal(c.x, c.y), 6f, 3, new Color(1f, 0.92f, 0.55f, 0.1f), 17);
            }

            // Arrival plaza: four rods on the rim that arc to each other, and a few crystals.
            var arr = def.arrival;
            if (arr != null)
            {
                Vector2 c = new Vector2(arr.x, arr.z);
                var tips = new List<Vector3>();
                foreach (float ang in new[] { 140f, 215f, 340f })
                {
                    float rad = (arr.yaw + ang) * Mathf.Deg2Rad;
                    tips.Add(RodAt(ctx, ctx.Root, c + new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 8.3f, 3.4f, false));
                }
                for (int i = 0; i + 1 < tips.Count; i++) fx.Links.Add((tips[i], tips[i + 1]));
                float r0 = (arr.yaw + 180f) * Mathf.Deg2Rad;
                ctx.Prop("PlazaCrystal", Crystals(1), CrystalMat, c + new Vector2(Mathf.Sin(r0), Mathf.Cos(r0)) * 9.6f, 20f, 1.2f, 0.4f, 0.05f);
            }
        }

        static void SparkMotes(Transform parent, Vector3 worldCenter, float radius, int count)
        {
            var ps = VfxFactory.Make("SparkMotes", parent, Vector3.zero, MaterialLibrary.Particle("p_light_spark", TextureFactory.Sparkle(), H("#FFF2A0"), true, 2.2f));
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            main.startSpeed = 0.25f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 2.5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1f, 0.25f, 1f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.1f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Vector3 o = ctx.Shape.Origin;
            SparkMotes(ctx.Root, o + Vector3.up * 2.5f, 50f, 140);
            VfxFactory.Motes(ctx.Root, o + Vector3.up * 2f, 45f, 60);
            VfxFactory.LightShafts(ctx.Root, o, 40f, 6, new Color(0.85f, 0.75f, 1f, 0.06f), ctx.Def.seed + 5);
            var fx = StormFx(ctx);
            fx.Color = ArcColor;
            fx.IsleCenter = o;
            fx.BuildFlashes();
        }

        // ---------------------------------------------------------------- barriers & arena

        public override void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            float hw = b.width * 0.5f;
            var mb = new MeshBuilder();
            // Stone sill and two copper rod-posts.
            mb.Box(new Vector3(0, 0.12f, 0), new Vector3(b.width + 0.4f, 0.24f, 0.8f), StoneDark, Stone);
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(new Vector3(s * hw, 0.35f, 0), new Vector3(0.9f, 0.7f, 0.9f), StoneDark, Stone);
                mb.Matrix = Matrix4x4.Translate(new Vector3(s * hw, 0.7f, 0));
                mb.Lathe(new List<Vector2> { new Vector2(0.2f, 0), new Vector2(0.12f, 0.2f), new Vector2(0.1f, 3.2f), new Vector2(0.001f, 3.5f) }, 8, (t, u) => Color.Lerp(CopperDark, Copper, t));
                for (int i = 0; i < 4; i++)
                {
                    mb.Matrix = Matrix4x4.Translate(new Vector3(s * hw, 1.2f + i * 0.7f, 0));
                    mb.Lathe(new List<Vector2> { new Vector2(0.1f, -0.05f), new Vector2(0.24f, -0.05f), new Vector2(0.24f, 0.05f), new Vector2(0.1f, 0.05f), new Vector2(0.1f, -0.05f) }, 12, (t, u) => H("#E8B060"));
                }
                mb.ResetMatrix();
            }
            mb.FlatShade();
            PropFactory.Spawn("StormPosts", mb.ToMesh("light_wall_posts"), SolidMetal, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            for (int s = -1; s <= 1; s += 2)
                PropFactory.Spawn("Tip", Ball, TipGlow, new Vector3(s * hw, 4.25f, 0), Quaternion.identity, Vector3.one * 1.3f, parent, false);
            // Shimmering curtain of storm light (layered additive sheets).
            // A fence of glowing zig-zag bolts: solid geometry, so the wall reads from the top-down camera too.
            var bolts = new MeshBuilder();
            int nb = Mathf.Max(4, Mathf.RoundToInt(b.width / 0.7f));
            for (int i = 0; i < nb; i++)
            {
                float x = Mathf.Lerp(-hw + 0.6f, hw - 0.6f, i / (float)(nb - 1));
                var pts = new List<Vector3>(); var rad = new List<float>();
                for (int k = 0; k <= 6; k++)
                {
                    float y = 0.3f + k * 0.55f;
                    pts.Add(new Vector3(x + (k % 2 == 0 ? -0.13f : 0.13f) * (k == 0 || k == 6 ? 0f : 1f), y, (k % 2 == 0 ? 0.06f : -0.06f)));
                    rad.Add(k == 6 ? 0.02f : 0.065f);
                }
                bolts.Tube(pts, rad, 5, (t, u) => Color.white, true, true);
            }
            bolts.Tube(new List<Vector3> { new Vector3(-hw + 0.3f, 3.75f, 0), new Vector3(0, 3.95f, 0), new Vector3(hw - 0.3f, 3.75f, 0) }, new List<float> { 0.05f, 0.07f, 0.05f }, 6, (t, u) => Color.white, true, true);
            var fence = PropFactory.Spawn("BoltFence", bolts.ToMesh("light_bolt_fence"), TipGlow, Vector3.zero, Quaternion.identity, Vector3.one, parent, false);
            fence.AddComponent<LightningKitPulse>();
            // A soft glowing oval sheet (UVs span the whole quad so the soft-circle texture fills it), three layers deep.
            var sheet = new MeshBuilder();
            for (int k = 0; k < 3; k++)
            {
                float z = (k - 1) * 0.14f, inset = 0.2f + k * 0.15f;
                int v0 = sheet.AddVertex(new Vector3(-hw + inset, 0.1f, z), Vector3.back, Color.white, new Vector2(0, 0));
                int v1 = sheet.AddVertex(new Vector3(hw - inset, 0.1f, z), Vector3.back, Color.white, new Vector2(1, 0));
                int v2 = sheet.AddVertex(new Vector3(hw - inset, 4.1f - k * 0.2f, z), Vector3.back, Color.white, new Vector2(1, 1));
                int v3 = sheet.AddVertex(new Vector3(-hw + inset, 4.1f - k * 0.2f, z), Vector3.back, Color.white, new Vector2(0, 1));
                sheet.AddTriangle(v0, v1, v2); sheet.AddTriangle(v0, v2, v3);
                sheet.AddTriangle(v0, v2, v1); sheet.AddTriangle(v0, v3, v2);
            }
            var curtain = PropFactory.Spawn("StormCurtain", sheet.ToMesh("light_curtain"), MaterialLibrary.Particle("p_light_curtain", TextureFactory.SoftCircle(), new Color(0.78f, 0.62f, 1f, 0.75f), true, 1.6f), Vector3.zero, Quaternion.identity, Vector3.one, parent, false);
            curtain.AddComponent<LightningKitPulse>();
            var arcs = parent.gameObject.AddComponent<LightningKitStorm>();
            arcs.Color = ArcColor;
            arcs.LinkEvery = new Vector2(0.05f, 0.2f);
            arcs.LocalLinks = true;
            for (int i = 0; i < 5; i++)
            {
                float y = 0.8f + i * 0.7f;
                arcs.Links.Add((new Vector3(-hw, y, 0), new Vector3(hw, y + Random.Range(-0.4f, 0.4f), 0)));
            }
            SparkMotes(parent, parent.position + Vector3.up * 2f, hw, 30);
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
                mb.Cylinder(a - Vector3.up * 0.1f, 0.06f, 1.15f, 6, CopperDark);
                mb.Tube(new List<Vector3> { a + Vector3.up * 0.95f, b + Vector3.up * 0.95f }, new List<float> { 0.05f, 0.05f }, 6, (t, u) => Copper, false, false);
                mb.Tube(new List<Vector3> { a + Vector3.up * 0.45f, b + Vector3.up * 0.45f }, new List<float> { 0.03f, 0.03f }, 5, (t, u) => H("#E8B060"), false, false);
                if (i % 3 == 0) mb.Cone(a + Vector3.up * 1.05f, 0.08f, 0.3f, 5, Yellow, YellowPale);
            }, Metal);
            var shape = ctx.Shape;
            Vector2 c = shape.WorldToLocal(center);
            var fx = StormFx(ctx);
            var tips = new List<Vector3>();
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + 0.2f;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + 1.5f);
                if (shape.NearRamp(p, 1.8f)) { tips.Add(Vector3.zero); continue; }
                tips.Add(RodAt(ctx, ctx.Root, p, 3.8f + (i % 2) * 0.8f, true));
                ctx.Prop("RodCrystal", Crystals(i % 4), CrystalMat, p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f, i * 37f, 0.7f, 0f, 0.05f);
            }
            for (int i = 0; i < tips.Count; i++)
            {
                var a = tips[i]; var b = tips[(i + 1) % tips.Count];
                if (a != Vector3.zero && b != Vector3.zero) fx.Links.Add((a, b));
            }
            // A glowing zig-zag ring and storm star laid into the throne floor (no collider).
            var sig = new MeshBuilder();
            float R = radius - 0.8f;
            const int zig = 36;
            for (int i = 0; i < zig; i++)
            {
                float a0 = i / (float)zig * Mathf.PI * 2f, a1 = (i + 1) / (float)zig * Mathf.PI * 2f;
                float r0 = R + (i % 2 == 0 ? 0.35f : -0.35f), r1 = R + ((i + 1) % 2 == 0 ? 0.35f : -0.35f);
                SigilSegment(sig, shape, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r0, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r1, 0.1f);
            }
            // Six little lightning bolts pointing out from the middle, like a sunburst.
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f + 0.26f;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), n = new Vector2(-d.y, d.x);
                Vector2 p0 = c + d * R * 0.22f, p1 = c + d * R * 0.4f + n * 0.45f, p2 = c + d * R * 0.42f - n * 0.25f, p3 = c + d * R * 0.62f;
                SigilSegment(sig, shape, p0, p1, 0.11f);
                SigilSegment(sig, shape, p1, p2, 0.11f);
                SigilSegment(sig, shape, p2, p3, 0.09f);
            }
            PropFactory.Spawn("StormSigil", sig.ToMesh("light_sigil"), SigilGlow, Vector3.zero, Quaternion.identity, Vector3.one, ctx.Root, false);
            SparkMotes(ctx.Root, center + Vector3.up * 1.5f, radius, 50);
        }

        static void SigilSegment(MeshBuilder mb, IsleShape shape, Vector2 a, Vector2 b, float w)
        {
            Vector2 d = (b - a).normalized;
            Vector2 n = new Vector2(-d.y, d.x) * w;
            Vector3 P(Vector2 q) => new Vector3(q.x, shape.LocalHeight(q) + 0.08f, q.y);
            mb.Quad(P(a - n), P(a + n), P(b + n), P(b - n), Color.white, true);
        }
    }

    /// <summary>
    /// Presentation-only storm effects for Lightning Isle: short arcs crackling from crystals and rod tips near the
    /// camera, arcs jumping between linked rods, friendly strikes on lightning rods and soft flashes inside the
    /// clouds. Nothing here affects gameplay.
    /// </summary>
    public class LightningKitStorm : MonoBehaviour
    {
        public readonly List<Vector3> Sparks = new List<Vector3>();
        public readonly List<Vector3> StrikeTargets = new List<Vector3>();
        public readonly List<(Vector3 a, Vector3 b)> Links = new List<(Vector3, Vector3)>();
        public Color Color = new Color(1f, 0.96f, 0.6f);
        public Vector2 LinkEvery = new Vector2(0.25f, 0.9f);
        public bool LocalLinks;            // links are in this transform's local space (barriers)
        public Vector3 IsleCenter;

        const int Pool = 8;
        LineRenderer[] _lines;
        float[] _life;
        float _spark = 0.5f, _link = 0.3f, _strike = 3f, _flash = 2f;
        ParticleSystem _flashes;
        Light _strikeLight;
        float _lightT;

        void Awake()
        {
            var mat = MaterialLibrary.Particle("p_light_arc", TextureFactory.SoftCircle(), Color.white, true, 1.8f);
            _lines = new LineRenderer[Pool];
            _life = new float[Pool];
            for (int i = 0; i < Pool; i++)
            {
                var lr = new GameObject("Arc").AddComponent<LineRenderer>();
                lr.transform.SetParent(transform, false);
                lr.sharedMaterial = mat;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.positionCount = 0;
                lr.enabled = false;
                _lines[i] = lr;
            }
        }

        public void BuildFlashes()
        {
            _flashes = VfxFactory.Make("CloudFlashes", transform, Vector3.zero, MaterialLibrary.Particle("p_light_flash", TextureFactory.SoftCircle(), new Color(0.85f, 0.75f, 1f, 0.6f), true, 1.4f));
            var main = _flashes.main;
            main.loop = true; main.playOnAwake = true;
            main.startLifetime = 0.35f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(28f, 55f);
            main.maxParticles = 12;
            var em = _flashes.emission; em.rateOverTime = 0f;
            var col = _flashes.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.9f, 0.1f), new GradientAlphaKey(0.3f, 0.35f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = _flashes.GetComponent<ParticleSystemRenderer>();
            r.maxParticleSize = 3f;
            _flashes.Play();
            _strikeLight = new GameObject("StrikeLight").AddComponent<Light>();
            _strikeLight.transform.SetParent(transform, false);
            _strikeLight.type = LightType.Point;
            _strikeLight.color = new Color(0.9f, 0.85f, 1f);
            _strikeLight.range = 22f;
            _strikeLight.intensity = 0f;
            _strikeLight.shadows = LightShadows.None;
            _strikeLight.enabled = false;
        }

        static Vector3 CameraPos => Camera.main != null ? Camera.main.transform.position : Vector3.zero;

        bool Near(Vector3 p, float range) => Camera.main == null || (p - CameraPos).sqrMagnitude < range * range;

        LineRenderer Take(out int index)
        {
            for (int i = 0; i < Pool; i++) if (!_lines[i].enabled) { index = i; return _lines[i]; }
            index = -1;
            return null;
        }

        void Bolt(Vector3 a, Vector3 b, float width, float life, float jitter)
        {
            var lr = Take(out int i);
            if (lr == null) return;
            float len = (b - a).magnitude;
            int n = Mathf.Clamp(Mathf.RoundToInt(len / 0.35f), 5, 24);
            lr.positionCount = n;
            Vector3 side = Vector3.Cross((b - a).normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(side, (b - a).normalized);
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)(n - 1);
                Vector3 off = (k == 0 || k == n - 1) ? Vector3.zero : (side * Random.Range(-1f, 1f) + up * Random.Range(-1f, 1f)) * jitter * Mathf.Sin(t * Mathf.PI);
                lr.SetPosition(k, Vector3.Lerp(a, b, t) + off);
            }
            lr.startColor = lr.endColor = Color;
            lr.widthMultiplier = width;
            lr.enabled = true;
            _life[i] = life;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < Pool; i++)
            {
                if (!_lines[i].enabled) continue;
                _life[i] -= dt;
                if (_life[i] <= 0f) { _lines[i].enabled = false; continue; }
                _lines[i].widthMultiplier *= Random.Range(0.85f, 1.1f);
            }

            _spark -= dt;
            if (_spark <= 0f && Sparks.Count > 0)
            {
                _spark = Random.Range(0.18f, 0.6f);
                for (int tries = 0; tries < 6; tries++)
                {
                    var p = Sparks[Random.Range(0, Sparks.Count)];
                    if (!Near(p, 40f)) continue;
                    VfxFactory.LightningArcs(p, Random.Range(2, 4), Random.Range(0.4f, 0.8f), Color);
                    break;
                }
            }

            _link -= dt;
            if (_link <= 0f && Links.Count > 0)
            {
                _link = Random.Range(LinkEvery.x, LinkEvery.y);
                var l = Links[Random.Range(0, Links.Count)];
                Vector3 a = LocalLinks ? transform.TransformPoint(l.a) : l.a, b = LocalLinks ? transform.TransformPoint(l.b) : l.b;
                if (Near(a, 50f)) Bolt(a, b, 0.09f, Random.Range(0.15f, 0.3f), 0.3f);
            }

            if (_flashes == null) return;
            _strike -= dt;
            if (_strike <= 0f && StrikeTargets.Count > 0)
            {
                _strike = Random.Range(3.5f, 7f);
                for (int tries = 0; tries < 6; tries++)
                {
                    var p = StrikeTargets[Random.Range(0, StrikeTargets.Count)];
                    if (!Near(p, 55f)) continue;
                    Vector3 sky = p + new Vector3(Random.Range(-6f, 6f), Random.Range(22f, 30f), Random.Range(-6f, 6f));
                    Bolt(sky, p, 0.16f, 0.28f, 1.6f);
                    Bolt(sky, p, 0.08f, 0.22f, 2.2f);
                    VfxFactory.LightningArcs(p, 5, 1.1f, Color);
                    VfxFactory.Burst(p, Color, 14, 3f, 0.12f, 0.5f, true);
                    _strikeLight.transform.position = p + Vector3.up * 2f;
                    _lightT = 0.35f;
                    _strikeLight.enabled = true;
                    break;
                }
            }
            if (_lightT > 0f)
            {
                _lightT -= dt;
                _strikeLight.intensity = Mathf.Max(0f, _lightT / 0.35f) * 6f * (Random.value > 0.3f ? 1f : 0.4f);
                if (_lightT <= 0f) _strikeLight.enabled = false;
            }
            _flash -= dt;
            if (_flash <= 0f)
            {
                _flash = Random.Range(1.6f, 4.5f);
                Vector3 c = Camera.main != null ? CameraPos : IsleCenter;
                float a = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(45f, 90f);
                var ep = new ParticleSystem.EmitParams { position = new Vector3(c.x + Mathf.Cos(a) * d, IsleCenter.y + Random.Range(28f, 48f), c.z + Mathf.Sin(a) * d), applyShapeToPosition = false };
                _flashes.Emit(ep, Random.Range(1, 3));
            }
        }
    }

    /// <summary>Gently pulses the storm curtain's scale and brightness.</summary>
    public class LightningKitPulse : MonoBehaviour
    {
        Vector3 _base;
        void Start() => _base = transform.localScale;
        void Update()
        {
            float t = Time.time * 3.1f + transform.position.x;
            transform.localScale = new Vector3(_base.x, _base.y * (1f + Mathf.Sin(t) * 0.04f), _base.z);
        }
    }
}
