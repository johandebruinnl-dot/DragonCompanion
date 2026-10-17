using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Air Isle: soft mint meadows and white stone on several floating landmasses joined by bridges,
    /// slender breeze trees whose pastel canopies sway, cloud puffs, broken white columns, swaying wind chimes,
    /// spinning pinwheels, streaks of wind and drifting feathers, the Windchime Tower, the Sky Lily Garden, the Great
    /// Pinwheel and the Feather Stones, lanterns at every bridge mouth, spinning wind walls as barriers and a ring of
    /// feather-topped columns round the Skywatch Perch.
    /// </summary>
    [IsleKit("Air")]
    [UnityEngine.Scripting.Preserve]
    public class AirKit : IsleKit
    {
        static Color H(string s) => ColorUtil.Hex(s);

        static readonly Color Mint = H("#9ED69A"), MintDeep = H("#7CC08A"), Sage = H("#B8DCA4"), WhiteStone = H("#EEF0F2"), Sky = H("#BFDDF4");
        static readonly Color Bark = H("#EDEBE6"), BarkMark = H("#9C9A96"), Stone = H("#F2F0EA"), StoneShade = H("#CDCAC2"), Silver = H("#D8E2EE");
        static readonly Color[] Canopy = { H("#BFE6B8"), H("#C8E4FA"), H("#FFE0EC") };
        static readonly Color[] CanopyShade = { H("#86C48A"), H("#8EB8E6"), H("#F0B4CC") };
        static readonly Color[] Pastels = { H("#FFB4C8"), H("#A8D8FF"), H("#FFE48A"), H("#B8F0C8"), H("#D4BCFF") };

        // ---------------------------------------------------------------- materials & mesh cache

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh("air_" + key);
            Meshes[key] = m;
            return m;
        }

        static Material StoneMat => MaterialLibrary.Toon("air_stone", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.35f, Outline = 0.7f, Paint = 0.6f, Shade = new Color(0.7f, 0.76f, 0.88f), Grime = 0.4f, Occluder = true
        });
        static Material SolidStone => MaterialLibrary.Toon("air_stone_solid", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.35f, Outline = 0.7f, Paint = 0.6f, Shade = new Color(0.7f, 0.76f, 0.88f), Grime = 0.4f
        });

        static Material Soft => MaterialLibrary.Toon("air_soft", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.5f, Paint = 0.5f, Translucency = 0.35f, RampSmooth = 0.3f, Occluder = true, Shade = new Color(0.78f, 0.84f, 0.95f) });
        static Material Cloth => MaterialLibrary.Toon("air_cloth", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.4f, Wind = 1f, DoubleSided = true, Paint = 0.4f, Translucency = 0.3f });
        static Material Chrome => MaterialLibrary.Toon("air_chime", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.6f, Spec = new Color(1f, 1f, 1f, 0.8f), Rim = new Color(0.9f, 0.95f, 1f, 0.5f), Paint = 0.2f });
        static Material OrbGlow => MaterialLibrary.Emissive("air_orb", H("#E8F6FF"), H("#9FE0FF") * 1.5f);

        // ---------------------------------------------------------------- palette

        public override Color Ground(IsleBuildContext ctx, Vector2 p, float h, int level, float slope, float rim)
        {
            float n = Noise.Fbm2(p.x * 0.1f, p.y * 0.1f, 3, 6f);
            Color c = Color.Lerp(Mint, MintDeep, MathUtil.Smooth(0.35f, 0.75f, n));
            c = Color.Lerp(c, Sage, MathUtil.Smooth(0.55f, 0.72f, Noise.Fbm2(p.x * 0.04f + 3f, p.y * 0.04f - 8f, 3, 13f)) * 0.6f);
            // Patches of white stone showing through, more of them up high.
            float st = Noise.Fbm2(p.x * 0.07f - 9f, p.y * 0.07f + 4f, 3, 21f);
            c = Color.Lerp(c, WhiteStone, MathUtil.Smooth(0.62f - level * 0.05f, 0.74f - level * 0.05f, st) * 0.75f);
            c = Color.Lerp(c, Sky, MathUtil.Smooth(0.66f, 0.8f, Noise.Fbm2(p.x * 0.15f, p.y * 0.15f + 6f, 2, 5f)) * 0.2f);
            if (level >= 1) c = c.Lighten(0.06f * level);
            c = Color.Lerp(c, CliffLip(ctx), slope * 0.6f);
            c = Color.Lerp(c, c.Lighten(0.2f), MathUtil.Smooth(3f, 0f, rim) * 0.5f);
            return c;
        }

        public override Color CliffLip(IsleBuildContext ctx) => H("#DCE2E6");
        public override Color[] Strata(IsleBuildContext ctx) => new[] { H("#E8EAF0"), H("#D4D8E2"), H("#F2F2F6"), H("#C2C8D6"), H("#DCE0EA"), H("#B4BCCC") };
        public override Material CliffMaterial(IsleBuildContext ctx) => MaterialLibrary.RockMat("isle_cliff_" + ctx.Def.id, 0.09f, 0.2f, 1.0f);
        public override Color PathCenter(IsleBuildContext ctx) => H("#F4F2EA");
        public override Color PathEdge(IsleBuildContext ctx) => H("#CFCAC0");
        public override Color PlazaStone(IsleBuildContext ctx) => H("#F6F4EE");
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => (H("#78B888"), H("#E2F8D8"));
        public override float GrassDensity => 1.0f;

        // ---------------------------------------------------------------- prop meshes

        /// <summary>Slender white-barked tree with pastel canopies that sway in the wind (variant picks the tint).</summary>
        static Mesh BreezeTree(int v, int tint) => Cached($"tree_{v}_{tint}", () =>
        {
            var rng = new Rng(v * 37 + tint * 11 + 3);
            var mb = new MeshBuilder();
            float H = v == 0 ? 4.4f : v == 1 ? 5.6f : 6.6f;
            var pts = new List<Vector3>(); var rad = new List<float>();
            float lean = rng.Range(-0.3f, 0.3f);
            for (int i = 0; i <= 6; i++)
            {
                float t = i / 6f;
                pts.Add(new Vector3(Mathf.Sin(t * 2.5f) * 0.15f + lean * t, t * H * 0.66f, Mathf.Cos(t * 1.7f) * 0.1f));
                rad.Add(Mathf.Lerp(0.22f, 0.08f, t) + (i == 0 ? 0.08f : 0f));
            }
            mb.Tube(pts, rad, 7, (t, a) => Mathf.Repeat(t * 9f + a * 0.3f, 1f) < 0.12f ? BarkMark : Bark, true, true);
            Vector3 top = pts[6];
            // Two side branches.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 b0 = pts[4];
                Vector3 b1 = b0 + new Vector3(s * H * 0.16f, H * 0.12f, rng.Range(-0.3f, 0.3f));
                mb.Tube(new List<Vector3> { b0, b1 }, new List<float> { 0.08f, 0.04f }, 5, (t, a) => Bark, false, true);
            }
            mb.Wind = 1f;
            Color hi = Canopy[tint], lo = CanopyShade[tint];
            int blobs = 5;
            for (int i = 0; i < blobs; i++)
            {
                float a = i / (float)blobs * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                Vector3 c = i == 0 ? top + new Vector3(0, H * 0.14f, 0) : top + new Vector3(Mathf.Cos(a) * H * 0.15f, H * rng.Range(0.0f, 0.1f), Mathf.Sin(a) * H * 0.15f);
                float r = (i == 0 ? 0.21f : rng.Range(0.15f, 0.19f)) * H;
                int seed = rng.Range(0, 999);
                mb.Ellipsoid(c, new Vector3(r, r * 0.85f, r), 8, 10, d => Color.Lerp(lo, hi, Mathf.Clamp01(d.y * 0.6f + 0.55f)), d => 1f + (Noise.Fbm3(d * 2.2f + Vector3.one * seed, 2, seed) - 0.5f) * 0.25f);
            }
            if (tint == 2)
                for (int i = 0; i < 10; i++)
                {
                    Vector3 d = new Vector3(rng.Range(-1f, 1f), rng.Range(-0.1f, 1f), rng.Range(-1f, 1f)).normalized;
                    mb.Sphere(top + new Vector3(0, H * 0.08f, 0) + d * H * 0.27f, 0.08f, Color.white, 3, 4);
                }
            mb.Wind = 0f;
            return mb;
        });

        static Mesh CloudPuff(int v) => Cached("puff_" + v, () =>
        {
            var rng = new Rng(v * 29 + 1);
            var mb = new MeshBuilder();
            int n = 3 + v;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                float r = rng.Range(0.35f, 0.55f);
                Vector3 c = new Vector3(Mathf.Cos(a) * 0.36f, r * 0.75f, Mathf.Sin(a) * 0.36f);
                int seed = rng.Range(0, 999);
                mb.Ellipsoid(c, new Vector3(r, r * 0.8f, r), 7, 9, d => Color.Lerp(H("#C8DCF2"), Color.white, Mathf.Clamp01(d.y * 0.7f + 0.6f)), d => 1f + (Noise.Fbm3(d * 2.5f + Vector3.one * seed, 2, seed) - 0.5f) * 0.25f);
            }
            mb.Ellipsoid(new Vector3(0, 0.75f, 0), new Vector3(0.45f, 0.4f, 0.45f), 7, 9, d => Color.Lerp(H("#D8E6F6"), Color.white, Mathf.Clamp01(d.y + 0.5f)));
            return mb;
        });

        /// <summary>A white stone column; broken ones are shorter with a jagged top.</summary>
        static Mesh Column(int v) => Cached("column_" + v, () =>
        {
            var mb = new MeshBuilder();
            bool broken = v != 0;
            float h = v == 0 ? 3.8f : v == 1 ? 2.2f : 1.3f;
            mb.Box(new Vector3(0, 0.15f, 0), new Vector3(0.95f, 0.3f, 0.95f), StoneShade, Stone);
            mb.Lathe(new List<Vector2> { new Vector2(0.36f, 0.3f), new Vector2(0.3f, 0.45f), new Vector2(0.28f, h * 0.5f), new Vector2(0.26f, h) }, 12,
                (t, u) => Mathf.Repeat(u * 12f, 1f) < 0.18f ? StoneShade : Stone);
            if (!broken)
            {
                mb.Box(new Vector3(0, h + 0.1f, 0), new Vector3(0.8f, 0.2f, 0.8f), Stone);
                mb.Box(new Vector3(0, h + 0.28f, 0), new Vector3(0.64f, 0.16f, 0.64f), StoneShade, Stone);
            }
            else
            {
                var rng = new Rng(v * 7);
                for (int i = 0; i < 5; i++)
                {
                    float a = i / 5f * Mathf.PI * 2f;
                    mb.Cone(new Vector3(Mathf.Cos(a) * 0.15f, h, Mathf.Sin(a) * 0.15f), 0.12f, rng.Range(0.1f, 0.3f), 4, Stone, StoneShade);
                }
            }
            mb.FlatShade();
            return mb;
        });

        static Mesh Drum => Cached("drum", () =>
        {
            var mb = new MeshBuilder();
            mb.Matrix = Matrix4x4.TRS(new Vector3(0, 0.28f, 0), Quaternion.Euler(0, 0, 90f), Vector3.one);
            mb.Lathe(new List<Vector2> { new Vector2(0.001f, -0.4f), new Vector2(0.3f, -0.4f), new Vector2(0.3f, 0.4f), new Vector2(0.001f, 0.4f) }, 12, (t, u) => Mathf.Repeat(u * 12f, 1f) < 0.18f ? StoneShade : Stone);
            mb.ResetMatrix();
            mb.FlatShade();
            return mb;
        });

        /// <summary>Post with a little roof beam; the chimes hang from a separate swaying group.</summary>
        static Mesh ChimePost => Cached("chimepost", () =>
        {
            var mb = new MeshBuilder();
            mb.Box(new Vector3(0, 0.12f, 0), new Vector3(0.5f, 0.24f, 0.5f), StoneShade, Stone);
            mb.Cylinder(new Vector3(0, 0.2f, 0), 0.07f, 2.3f, 8, H("#C8B08C"));
            mb.Box(new Vector3(0.3f, 2.45f, 0), new Vector3(0.9f, 0.08f, 0.1f), H("#B89C78"));
            mb.Cone(new Vector3(0, 2.5f, 0), 0.22f, 0.25f, 8, H("#8EC0E8"), H("#B8DCFA"));
            return mb;
        });

        static Mesh Chimes => Cached("chimes", () =>
        {
            var mb = new MeshBuilder();
            mb.Cylinder(new Vector3(0, -0.04f, 0), 0.2f, 0.04f, 12, H("#E8D8B8"));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                float len = 0.35f + (i % 3) * 0.12f;
                Vector3 top = new Vector3(Mathf.Cos(a) * 0.15f, -0.06f, Mathf.Sin(a) * 0.15f);
                mb.Tube(new List<Vector3> { new Vector3(0, -0.04f, 0) + top * 0.2f, top }, new List<float> { 0.005f, 0.005f }, 3, (t, u) => Silver, false, false);
                mb.Cylinder(top - new Vector3(0, len + 0.05f, 0), 0.025f, len, 8, Color.Lerp(Silver, Pastels[i % Pastels.Length], 0.35f));
            }
            mb.Sphere(new Vector3(0, -0.5f, 0), 0.05f, H("#9FD8FF"), 4, 6);
            mb.Box(new Vector3(0, -0.72f, 0), new Vector3(0.1f, 0.18f, 0.01f), H("#FFB4C8"));
            return mb;
        });

        static Mesh PinwheelStick => Cached("pinstick", () =>
        {
            var mb = new MeshBuilder();
            mb.Cylinder(Vector3.zero, 0.035f, 1.1f, 6, H("#E8E2D6"));
            return mb;
        });

        /// <summary>A four-blade paper pinwheel facing +Z (spins about Z).</summary>
        static Mesh Pinwheel(int v, float r) => Cached($"pinwheel_{v}_{r:0.0}", () =>
        {
            var mb = new MeshBuilder();
            for (int i = 0; i < 4; i++)
            {
                Color c = Pastels[(v + i) % Pastels.Length];
                Quaternion q = Quaternion.Euler(0, 0, i * 90f);
                Vector3 a = q * new Vector3(0, 0, 0), b = q * new Vector3(r, 0.05f * r, 0.08f * r), d = q * new Vector3(r * 0.55f, r * 0.9f, -0.06f * r);
                mb.Triangle(a, b, d, c, c.Lighten(0.25f), c.Darken(0.1f), true);
            }
            mb.Sphere(new Vector3(0, 0, 0.03f * r), 0.08f * r, Color.white, 4, 6);
            return mb;
        });

        static Mesh FeatherMesh(float len) => Cached($"feather_{len:0.0}", () =>
        {
            var mb = new MeshBuilder();
            // Quill and a soft vane built from slim ellipsoids along it (points up +Y).
            mb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, len, len * 0.08f) }, new List<float> { len * 0.02f, len * 0.006f }, 5, (t, u) => H("#E8E2D6"), true, true);
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Matrix = Matrix4x4.TRS(new Vector3(s * len * 0.09f, len * 0.58f, len * 0.05f), Quaternion.Euler(0, 0, -s * 8f), Vector3.one);
                mb.Ellipsoid(Vector3.zero, new Vector3(len * 0.1f, len * 0.4f, len * 0.02f), 6, 8, d => Color.Lerp(H("#DCE8F6"), Color.white, d.y * 0.5f + 0.5f));
                mb.ResetMatrix();
            }
            mb.Ellipsoid(new Vector3(0, len * 0.93f, len * 0.07f), new Vector3(len * 0.08f, len * 0.08f, len * 0.02f), 4, 6, _ => H("#A8D0F4"));
            return mb;
        });

        static Mesh Plumes(int v) => Cached("plumes_" + v, () =>
        {
            var rng = new Rng(v * 5 + 2);
            var mb = new MeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                Vector3 b = new Vector3(rng.Range(-0.25f, 0.25f), 0, rng.Range(-0.25f, 0.25f));
                float h = rng.Range(0.7f, 1.2f);
                Vector3 tip = b + new Vector3(rng.Range(-0.15f, 0.15f), h, rng.Range(-0.15f, 0.15f));
                mb.Tube(new List<Vector3> { b, tip * 0.6f + b * 0.4f, tip }, new List<float> { 0.015f, 0.012f, 0.008f }, 4, (t, u) => H("#9CC89A"), false, false);
                mb.Wind = 1f;
                mb.Ellipsoid(tip + new Vector3(0, 0.12f, 0), new Vector3(0.06f, 0.2f, 0.06f), 5, 6, d => Color.Lerp(H("#F2EEE4"), Color.white, d.y * 0.5f + 0.5f));
                mb.Wind = 0f;
            }
            return mb;
        });

        static Mesh Orb => Cached("orb", () => { var mb = new MeshBuilder(); mb.Sphere(Vector3.zero, 0.2f, Color.white, 7, 9); return mb; });

        /// <summary>A white stone lantern post with a glowing sky-blue orb.</summary>
        static void Lantern(IsleBuildContext ctx, Vector2 p, float yaw, float scale = 1f)
        {
            var body = Cached("lantern", () =>
            {
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 0.15f, 0), new Vector3(0.6f, 0.3f, 0.6f), StoneShade, Stone);
                mb.Lathe(new List<Vector2> { new Vector2(0.18f, 0.3f), new Vector2(0.14f, 0.5f), new Vector2(0.12f, 1.7f), new Vector2(0.22f, 1.8f), new Vector2(0.001f, 1.82f) }, 10, (t, u) => Stone);
                for (int i = 0; i < 4; i++)
                {
                    float a = i / 4f * Mathf.PI * 2f + Mathf.PI / 4f;
                    mb.Box(new Vector3(Mathf.Cos(a) * 0.18f, 2.05f, Mathf.Sin(a) * 0.18f), new Vector3(0.05f, 0.5f, 0.05f), Stone);
                }
                mb.Cone(new Vector3(0, 2.3f, 0), 0.32f, 0.35f, 8, H("#9CC8EE"), H("#D2EAFF"));
                mb.FlatShade();
                return mb;
            });
            var go = ctx.Prop("Lantern", body, StoneMat, p, yaw, scale, 0f, 0.05f);
            ctx.Collider(go, 0.3f, 2.3f);
            PropFactory.Spawn("Orb", Orb, OrbGlow, new Vector3(0, 2.05f, 0), Quaternion.identity, Vector3.one * 0.9f, go.transform, false);
            // A pastel streamer fluttering from the cap.
            var ribbon = Cached("ribbon", () =>
            {
                var mb = new MeshBuilder();
                for (int i = 0; i < 6; i++)
                {
                    float t0 = i / 6f, t1 = (i + 1) / 6f;
                    mb.Wind = t0;
                    Vector3 a = new Vector3(0, -t0 * 1.1f, t0 * 0.25f), b = new Vector3(0, -t1 * 1.1f, t1 * 0.25f);
                    mb.Quad(a + new Vector3(-0.06f, 0, 0), a + new Vector3(0.06f, 0, 0), b + new Vector3(0.06f, 0, 0), b + new Vector3(-0.06f, 0, 0), Pastels[0], true);
                }
                mb.Wind = 0f;
                return mb;
            });
            PropFactory.Spawn("Ribbon", ribbon, Cloth, new Vector3(0.24f, 2.4f, 0), Quaternion.identity, Vector3.one, go.transform, false);
        }

        static GameObject Pinwheel(IsleBuildContext ctx, Transform parent, Vector3 localPos, float yaw, int v, float r, float speed)
        {
            var go = PropFactory.Spawn("Pinwheel", Pinwheel(v, r), Soft, localPos, Quaternion.Euler(0, yaw, 0), Vector3.one, parent, false);
            var spin = go.AddComponent<Spin>();
            spin.Speed = speed;
            return go;
        }

        static void ChimeOn(Transform post, Vector3 at, float scale)
        {
            var go = PropFactory.Spawn("Chimes", Chimes, Chrome, at, Quaternion.identity, Vector3.one * scale, post, false);
            go.AddComponent<AirKitSway>();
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
            int trees = Mathf.RoundToInt(150 * ctx.Density);
            for (int i = 0, tries = 0; i < trees && tries < trees * 8; tries++)
            {
                if (!ctx.TryRandomPoint(4f, out var p, 3.0f) || NearSpawn(ctx, p, 1.5f)) continue;
                int level = ctx.Shape.LevelAt(p);
                int tint = rng.Chance(0.45f) ? 0 : rng.Chance(0.55f) ? 1 : 2;
                ctx.Tree(BreezeTree(rng.Range(0, 3), tint), p, rng.Range(0f, 360f), rng.Range(0.85f, 1.12f) * (level == 2 ? 0.85f : 1f), 0.28f);
                i++;
            }

            var soft = Soft;
            var stone = StoneMat;
            int scatter = Mathf.RoundToInt(300 * ctx.Density);
            int chimes = 0, pinwheels = 0;
            for (int i = 0; i < scatter; i++)
            {
                if (!ctx.TryRandomPoint(1.7f, out var p, 1.8f)) continue;
                float pick = rng.Value, yaw = rng.Range(0f, 360f);
                if (pick < 0.64f && NearSpawn(ctx, p, 1f)) pick = 0.7f;   // only low props in creature clearings
                if (pick < 0.28f) ctx.Prop("CloudPuff", CloudPuff(rng.Range(0, 3)), soft, p, yaw, rng.Range(0.7f, 1.4f), 0f, 0.1f);
                else if (pick < 0.40f)
                {
                    int v = rng.Range(0, 3);
                    ctx.Prop("Column", Column(v), stone, p, yaw, rng.Range(0.9f, 1.15f), 0.45f, 0.05f);
                }
                else if (pick < 0.47f) ctx.Prop("Drum", Drum, stone, p, yaw, rng.Range(0.9f, 1.3f), 0.4f, 0.05f);
                else if (pick < 0.55f && chimes < 18)
                {
                    chimes++;
                    var post = ctx.Prop("ChimePost", ChimePost, MaterialLibrary.VertexToon(0.8f), p, yaw, 1f, 0f, 0.05f);
                    ctx.Collider(post, 0.18f, 2.4f);
                    ChimeOn(post.transform, new Vector3(0.6f, 2.42f, 0), 1f);
                }
                else if (pick < 0.64f && pinwheels < 22)
                {
                    pinwheels++;
                    var stick = ctx.Prop("PinwheelStick", PinwheelStick, MaterialLibrary.VertexToon(0.6f), p, yaw, 1f, 0f, 0.02f);
                    Pinwheel(ctx, stick.transform, new Vector3(0, 1.1f, 0.05f), 0f, rng.Range(0, 5), 0.32f, rng.Range(90f, 200f) * (rng.Chance(0.5f) ? 1f : -1f));
                }
                else if (pick < 0.82f) ctx.Prop("Plumes", Plumes(rng.Range(0, 3)), MaterialLibrary.Toon("air_plume", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.4f, Wind = 1f, Paint = 0.5f, Translucency = 0.4f }), p, yaw, rng.Range(0.9f, 1.4f), 0f);
                else
                {
                    var rocks = PropFactory.Rock(rng.Range(0, 3), H("#E6E8EC"), false);
                    float s = rng.Range(0.5f, 1.3f);
                    ctx.Prop("Rock", rocks, MaterialLibrary.RockMat("air_rock", 0.55f, 0.25f), p, yaw, s, s > 1f ? 0.4f * s : 0f, 0.12f);
                }
            }
        }

        public override void Landmarks(IsleBuildContext ctx)
        {
            var def = ctx.Def;
            var tower = def.Point("chime_tower");
            if (tower != null) ChimeTower(ctx, new Vector2(tower.x, tower.z));
            var garden = def.Point("lily_garden");
            if (garden != null) LilyGarden(ctx, new Vector2(garden.x, garden.z));
            var pin = def.Point("great_pinwheel");
            if (pin != null) GreatPinwheel(ctx, new Vector2(pin.x, pin.z));
            var stones = def.Point("feather_stones");
            if (stones != null) FeatherStones(ctx, new Vector2(stones.x, stones.z));

            // Lanterns at both ends of every bridge, and soft clouds drifting underneath.
            foreach (var b in ctx.Shape.Bridges)
            {
                Vector2 dir = (b.B - b.A).normalized, side = new Vector2(-dir.y, dir.x);
                foreach (var (end, inward) in new[] { (b.A, -dir), (b.B, dir) })
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 p = end + inward * 1.4f + side * s * (b.Width * 0.5f + 0.7f);
                        if (!ctx.Shape.InsideLand(p, 1.2f)) p = end + inward * 2.6f + side * s * (b.Width * 0.5f + 0.7f);
                        ctx.Reserve(p, 0.9f);
                        Lantern(ctx, p, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg);
                    }
                }
                Vector2 mid = (b.A + b.B) * 0.5f;
                BridgeClouds(ctx.Root, ctx.Shape.LocalToWorld(mid) + Vector3.up * (Mathf.Min(b.HA, b.HB) - 7f), (b.B - b.A).magnitude * 0.6f);
            }

            // Arrival plaza: lanterns on the rim and two pinwheels.
            var a = def.arrival;
            if (a != null)
            {
                Vector2 c = new Vector2(a.x, a.z);
                foreach (float ang in new[] { 140f, 220f, 320f })
                {
                    float rad = (a.yaw + ang) * Mathf.Deg2Rad;
                    Vector2 p = c + new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 8.4f;
                    Lantern(ctx, p, a.yaw + ang + 180f);
                }
                foreach (float ang in new[] { 170f, 195f })
                {
                    float rad = (a.yaw + ang) * Mathf.Deg2Rad;
                    Vector2 p = c + new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 9.2f;
                    var stick = ctx.Prop("PinwheelStick", PinwheelStick, MaterialLibrary.VertexToon(0.6f), p, a.yaw, 1.3f, 0f, 0.02f);
                    Pinwheel(ctx, stick.transform, new Vector3(0, 1.1f, 0.05f), 0f, (int)ang % 5, 0.32f, 140f);
                }
            }
        }

        static void ChimeTower(IsleBuildContext ctx, Vector2 p)
        {
            ctx.Reserve(p, 5f);
            var mb = new MeshBuilder();
            mb.Cylinder(new Vector3(0, -0.2f, 0), 2.6f, 0.6f, 24, StoneShade);
            mb.Lathe(new List<Vector2> { new Vector2(2.0f, 0.4f), new Vector2(1.7f, 0.8f), new Vector2(1.55f, 5.2f), new Vector2(1.9f, 5.5f), new Vector2(1.9f, 5.8f) }, 20,
                (t, u) => Mathf.Repeat(t * 7f, 1f) < 0.08f ? StoneShade : Stone);
            mb.Cylinder(new Vector3(0, 5.8f, 0), 1.9f, 0.01f, 20, Stone);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                mb.Cylinder(new Vector3(Mathf.Cos(a) * 1.55f, 5.8f, Mathf.Sin(a) * 1.55f), 0.16f, 2.4f, 8, Stone);
            }
            // Pale blue dome with a gold finial.
            mb.Matrix = Matrix4x4.Translate(new Vector3(0, 8.2f, 0));
            mb.Lathe(new List<Vector2> { new Vector2(2.05f, 0), new Vector2(1.9f, 0.6f), new Vector2(1.4f, 1.3f), new Vector2(0.6f, 1.8f), new Vector2(0.001f, 1.95f) }, 20, (t, u) => Color.Lerp(H("#8EC0E8"), H("#CFE8FF"), t));
            mb.ResetMatrix();
            mb.Cylinder(new Vector3(0, 10.1f, 0), 0.05f, 0.9f, 6, H("#F2C24A"));
            mb.Sphere(new Vector3(0, 11.05f, 0), 0.14f, H("#F2C24A"), 5, 6);
            // Windows.
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f;
                mb.Matrix = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 1.6f, 3.2f, Mathf.Sin(a) * 1.6f), Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(0.6f, 1.1f, 0.1f), H("#8EC0E8"));
                mb.ResetMatrix();
            }
            mb.FlatShade();
            var go = ctx.Prop("ChimeTower", mb.ToMesh("air_tower"), StoneMat, p, 0f, 1f, 0f, 0.1f);
            ctx.Collider(go, 2.2f, 6f);
            ChimeOn(go.transform, new Vector3(0, 8.1f, 0), 2.6f);
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * Mathf.PI * 2f;
                ChimeOn(go.transform, new Vector3(Mathf.Cos(a) * 1.9f, 8.05f, Mathf.Sin(a) * 1.9f), 1.1f);
            }
            // Streamers fluttering from the dome.
            var streamer = Cached("streamer", () =>
            {
                var sb = new MeshBuilder();
                for (int i = 0; i < 8; i++)
                {
                    float t0 = i / 8f, t1 = (i + 1) / 8f;
                    sb.Wind = t0;
                    Vector3 a0 = new Vector3(0, -t0 * 2.6f, t0 * 1.2f), b0 = new Vector3(0, -t1 * 2.6f, t1 * 1.2f);
                    sb.Quad(a0 + new Vector3(-0.12f, 0, 0), a0 + new Vector3(0.12f, 0, 0), b0 + new Vector3(0.12f, 0, 0), b0 + new Vector3(-0.12f, 0, 0), Color.white, true);
                }
                sb.Wind = 0f;
                return sb;
            });
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f;
                PropFactory.Spawn("Streamer", streamer, MaterialLibrary.Toon("air_streamer_" + i, new MaterialLibrary.ToonOptions { Color = Pastels[i], Outline = 0.4f, Wind = 1f, DoubleSided = true, Paint = 0.4f, Translucency = 0.3f }),
                    new Vector3(Mathf.Cos(a) * 2.0f, 8.3f, Mathf.Sin(a) * 2.0f), Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0), Vector3.one, go.transform, false);
            }
            VfxFactory.LightShafts(ctx.Root, ctx.GroundLocal(p.x, p.y), 6f, 3, new Color(1f, 0.98f, 0.9f, 0.12f), 13);
        }

        static void LilyGarden(IsleBuildContext ctx, Vector2 c)
        {
            ctx.Reserve(c, 6.5f);
            // Low ring wall of white stone with four gaps, a little fountain in the middle and lily beds.
            var mb = new MeshBuilder();
            for (int i = 0; i < 24; i++)
            {
                if (i % 6 == 0) continue;
                float a = (i + 0.5f) / 24f * Mathf.PI * 2f;
                mb.Matrix = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 5.2f, 0.25f, Mathf.Sin(a) * 5.2f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(0.5f, 0.7f, 1.32f), StoneShade, Stone);
                mb.ResetMatrix();
            }
            mb.Lathe(new List<Vector2> { new Vector2(1.6f, 0f), new Vector2(1.7f, 0.5f), new Vector2(1.55f, 0.55f), new Vector2(1.45f, 0.3f) }, 20, (t, u) => Stone);
            mb.Cylinder(new Vector3(0, 0.3f, 0), 0.25f, 1.1f, 10, Stone);
            mb.Lathe(new List<Vector2> { new Vector2(0.75f, 1.3f), new Vector2(0.8f, 1.45f), new Vector2(0.65f, 1.48f), new Vector2(0.2f, 1.4f) }, 16, (t, u) => Stone);
            mb.FlatShade();
            var go = ctx.Prop("LilyGarden", mb.ToMesh("air_garden"), StoneMat, c, 0f, 1f, 0f, 0.15f);
            ctx.Collider(go, 1.7f, 1.2f);
            var water = new MeshBuilder();
            water.Disc(new Vector3(0, 0.42f, 0), 1.48f, 20, Color.white, true);
            water.Disc(new Vector3(0, 1.43f, 0), 0.66f, 16, Color.white, true);
            PropFactory.Spawn("FountainWater", water.ToMesh("air_fountain_water"), MaterialLibrary.Water("air_water", H("#9AE0F6").WithAlpha(0.85f), H("#4C9CD6").WithAlpha(0.95f), new Vector4(0.03f, 0.02f, 1.3f, 0.5f), 0.1f), Vector3.zero, Quaternion.identity, Vector3.one, go.transform, false);
            VfxFactory.FountainSpray(go.transform, new Vector3(0, 1.5f, 0), 0.5f);
            // Decorative lily beds (not gatherable) between the wall stones.
            var rng = new Rng(55);
            var lily = Cached("deco_lily", () =>
            {
                var lb = new MeshBuilder();
                var r2 = new Rng(3);
                for (int s = 0; s < 5; s++)
                {
                    Vector3 b = new Vector3(r2.Range(-0.4f, 0.4f), 0, r2.Range(-0.4f, 0.4f));
                    float h = r2.Range(0.35f, 0.6f);
                    lb.Tube(new List<Vector3> { b, b + new Vector3(0, h, 0.03f) }, new List<float> { 0.02f, 0.015f }, 4, (t, u) => H("#6EA87A"), false, false);
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k / 6f * Mathf.PI * 2f;
                        lb.Matrix = Matrix4x4.TRS(b + new Vector3(0, h, 0.03f) + new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)) * 0.05f, Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0.9f, Mathf.Sin(a))), Vector3.one);
                        lb.Ellipsoid(Vector3.zero, new Vector3(0.04f, 0.012f, 0.09f), 3, 5, _ => s % 2 == 0 ? H("#DCEAFF") : Color.white);
                        lb.ResetMatrix();
                    }
                    lb.Sphere(b + new Vector3(0, h + 0.03f, 0.03f), 0.025f, H("#FFE6A0"), 3, 4);
                }
                return lb;
            });
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f + rng.Range(-0.1f, 0.1f);
                Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rng.Range(2.6f, 4.2f);
                ctx.Prop("Lilies", lily, MaterialLibrary.VertexToon(0.6f, 0.6f), q, rng.Range(0f, 360f), rng.Range(1.1f, 1.5f), 0f);
            }
            VfxFactory.LightShafts(ctx.Root, ctx.GroundLocal(c.x, c.y), 6f, 4, new Color(1f, 0.98f, 0.9f, 0.14f), 19);
            VfxFactory.Pollen(ctx.Root, ctx.GroundLocal(c.x, c.y) + Vector3.up * 1.5f, 6f, 40);
        }

        static void GreatPinwheel(IsleBuildContext ctx, Vector2 p)
        {
            ctx.Reserve(p, 3.5f);
            var mb = new MeshBuilder();
            mb.Box(new Vector3(0, 0.2f, 0), new Vector3(1.4f, 0.4f, 1.4f), StoneShade, Stone);
            mb.Lathe(new List<Vector2> { new Vector2(0.28f, 0.4f), new Vector2(0.18f, 0.8f), new Vector2(0.14f, 6.2f), new Vector2(0.001f, 6.4f) }, 10, (t, u) => Mathf.Repeat(t * 12f, 1f) < 0.5f ? H("#F2EEE4") : H("#FFB4C8"));
            mb.FlatShade();
            var go = ctx.Prop("GreatPinwheel", mb.ToMesh("air_bigpin_pole"), MaterialLibrary.VertexToon(0.8f), p, 280f, 1f, 0f, 0.1f);
            ctx.Collider(go, 0.6f, 6f);
            Pinwheel(ctx, go.transform, new Vector3(0, 6.0f, 0.25f), 0f, 1, 2.4f, 45f);
            VfxFactory.Pollen(ctx.Root, ctx.GroundLocal(p.x, p.y) + Vector3.up * 3f, 5f, 30);
        }

        static void FeatherStones(IsleBuildContext ctx, Vector2 c)
        {
            ctx.Reserve(c, 5f);
            var stone = StoneMat;
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f;
                Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3.6f;
                var col = ctx.Prop("FeatherStone", Column(i % 2 == 0 ? 0 : 1), stone, q, i * 47f, 1.1f, 0.45f, 0.05f);
                // A giant feather leaning against each stone.
                PropFactory.Spawn("Feather", FeatherMesh(2.6f), Soft, new Vector3(0.45f, 0.1f, 0.2f), Quaternion.Euler(-14f, 30f, -12f), Vector3.one, col.transform);
            }
            var orb = PropFactory.Spawn("FeatherOrb", Orb, OrbGlow, ctx.GroundLocal(c.x, c.y) - ctx.Shape.Origin + Vector3.up * 2.2f, Quaternion.identity, Vector3.one * 2.2f, ctx.Root, false);
            orb.AddComponent<FloatingBob>().Amplitude = 0.3f;
            VfxFactory.FallingLeaves(ctx.Root, ctx.GroundLocal(c.x, c.y) + Vector3.up * 6f, 6f, Color.white);
        }

        static void BridgeClouds(Transform parent, Vector3 worldCenter, float radius)
        {
            var ps = VfxFactory.Make("BridgeClouds", parent, Vector3.zero, MaterialLibrary.Particle("p_air_cloud", TextureFactory.SoftCircle(), new Color(1f, 1f, 1f, 0.85f), false, 1f));
            ps.transform.position = worldCenter;
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = 1000f; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(6f, 13f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.8f), new Color(0.88f, 0.93f, 1f, 0.7f));
            main.maxParticles = 14;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)12) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; sh.scale = new Vector3(1f, 0.25f, 1f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 2f;
            ps.Play();
        }

        /// <summary>Long faint streaks of wind sliding across the isles.</summary>
        static void WindStreams(Transform parent, Vector3 center, float radius, int count, float yaw)
        {
            var ps = VfxFactory.Make("WindStreams", parent, Vector3.zero, MaterialLibrary.Particle("p_air_streak", TextureFactory.SoftCircle(), new Color(0.92f, 0.97f, 1f, 0.7f), false, 1.2f));
            ps.transform.position = center;
            ps.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
            main.maxParticles = count;
            var em = ps.emission; em.rateOverTime = count / 3f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(radius * 2f, 5f, radius * 2f);
            sh.position = new Vector3(0, 0, -radius * 0.6f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 1.2f; noise.frequency = 0.15f; noise.scrollSpeed = 0.2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.6f, 0.25f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.25f;
            r.lengthScale = 3f;
            ps.Play();
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Vector3 o = ctx.Shape.Origin;
            VfxFactory.Pollen(ctx.Root, o + Vector3.up * 4f, 60f, 160);
            VfxFactory.Motes(ctx.Root, o + Vector3.up * 3f, 55f, 80);
            VfxFactory.FallingLeaves(ctx.Root, o + Vector3.up * 10f, 55f, Color.white);
            VfxFactory.LightShafts(ctx.Root, o, 45f, 8, new Color(1f, 0.98f, 0.9f, 0.08f), ctx.Def.seed + 7);
            foreach (var land in ctx.Shape.Lands)
            {
                Vector3 c = ctx.Shape.LocalToWorld(land.C) + Vector3.up * (land.Data.baseHeight + 3f);
                WindStreams(ctx.Root, c, Mathf.Min(30f, land.MaxR), Mathf.RoundToInt(Mathf.Clamp(land.MaxR * 1.2f, 16f, 60f)), 70f);
            }
            VfxFactory.CloudLayer(ctx.Root, o, 95f, -20f, 36);
        }

        // ---------------------------------------------------------------- barriers & arena

        public override void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            float hw = b.width * 0.5f;
            var mb = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(new Vector3(s * hw, 0.2f, 0), new Vector3(1.0f, 0.4f, 1.0f), StoneShade, Stone);
                mb.Matrix = Matrix4x4.Translate(new Vector3(s * hw, 0.4f, 0));
                mb.Lathe(new List<Vector2> { new Vector2(0.4f, 0f), new Vector2(0.33f, 0.2f), new Vector2(0.3f, 3.4f), new Vector2(0.4f, 3.6f), new Vector2(0.001f, 3.62f) }, 12,
                    (t, u) => Mathf.Repeat(u * 12f, 1f) < 0.18f ? StoneShade : Stone);
                mb.ResetMatrix();
            }
            mb.FlatShade();
            PropFactory.Spawn("WindPillars", mb.ToMesh("air_wall_pillars"), SolidStone, Vector3.zero, Quaternion.identity, Vector3.one, parent);
            for (int s = -1; s <= 1; s += 2)
            {
                PropFactory.Spawn("Orb", Orb, OrbGlow, new Vector3(s * hw, 4.3f, 0), Quaternion.identity, Vector3.one * 1.1f, parent, false);
                PropFactory.Spawn("Feather", FeatherMesh(1.2f), Soft, new Vector3(s * hw, 3.9f, -0.25f), Quaternion.Euler(-20f, 0, -s * 25f), Vector3.one, parent);
            }
            // Three striped mini-tornadoes spin in the gap (solid, so the wall reads from the top-down camera too).
            var funnel = Cached("funnel", () =>
            {
                var fb = new MeshBuilder();
                fb.Lathe(new List<Vector2> { new Vector2(0.12f, 0f), new Vector2(0.22f, 0.6f), new Vector2(0.42f, 1.6f), new Vector2(0.7f, 2.7f), new Vector2(0.95f, 3.5f), new Vector2(0.8f, 3.7f) }, 20,
                    (t, u) => Mathf.Repeat(u * 4f + t * 1.5f, 1f) < 0.45f ? Color.white : H("#B8DCFA"));
                return fb;
            });
            var funnelMat = MaterialLibrary.Toon("air_funnel", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.5f, Paint = 0.3f, Translucency = 0.4f, RampSmooth = 0.3f, DoubleSided = true, Rim = new Color(1f, 1f, 1f, 0.4f) });
            for (int k = 0; k < 3; k++)
            {
                float x = (k - 1) * (hw - 0.9f) * 0.75f;
                var go = PropFactory.Spawn("Tornado", funnel, funnelMat, new Vector3(x, 0.15f, (k - 1) * 0.1f), Quaternion.identity, Vector3.one * (k == 1 ? 1f : 0.85f), parent);
                var spin = go.AddComponent<Spin>();
                spin.AroundUp = true;
                spin.Speed = k % 2 == 0 ? 220f : -260f;
            }
            // Spinning rings of wind fill the gap.
            var swirl = Cached("swirl", () =>
            {
                var sb = new MeshBuilder();
                const int segs = 48;
                for (int arm = 0; arm < 3; arm++)
                {
                    for (int i = 0; i < segs; i++)
                    {
                        float t0 = i / (float)segs, t1 = (i + 1f) / segs;
                        float a0 = arm * 2.094f + t0 * Mathf.PI * 1.6f, a1 = arm * 2.094f + t1 * Mathf.PI * 1.6f;
                        float r0 = Mathf.Lerp(0.3f, 1f, t0), r1 = Mathf.Lerp(0.3f, 1f, t1);
                        float w0 = Mathf.Sin(t0 * Mathf.PI) * 0.22f + 0.04f, w1 = Mathf.Sin(t1 * Mathf.PI) * 0.22f + 0.04f;
                        Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0), d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0);
                        int v0 = sb.AddVertex(d0 * (r0 - w0), Vector3.forward, Color.white, new Vector2(0.5f, 0f));
                        int v1 = sb.AddVertex(d0 * (r0 + w0), Vector3.forward, Color.white, new Vector2(0.5f, 1f));
                        int v2 = sb.AddVertex(d1 * (r1 + w1), Vector3.forward, Color.white, new Vector2(0.5f, 1f));
                        int v3 = sb.AddVertex(d1 * (r1 - w1), Vector3.forward, Color.white, new Vector2(0.5f, 0f));
                        sb.AddTriangle(v0, v1, v2); sb.AddTriangle(v0, v2, v3);
                        sb.AddTriangle(v0, v2, v1); sb.AddTriangle(v0, v3, v2);
                    }
                }
                return sb;
            });
            var swirlMat = MaterialLibrary.Particle("p_air_swirl", TextureFactory.SoftCircle(), new Color(0.62f, 0.82f, 1f, 0.8f), false, 1.1f);
            float rr = Mathf.Min(1.9f, hw * 0.62f);
            for (int k = 0; k < 3; k++)
            {
                Vector3 at = new Vector3((k - 1) * rr * 0.95f, 1.9f + (k == 1 ? 0.2f : 0f), (k - 1) * 0.1f);
                var go = PropFactory.Spawn("WindSwirl", swirl, swirlMat, at, Quaternion.identity, Vector3.one * rr * (k == 1 ? 1.1f : 0.9f), parent, false);
                var spin = go.AddComponent<Spin>();
                spin.Speed = k % 2 == 0 ? 160f : -200f;
            }
            WindStreams(parent, parent.position + Vector3.up * 1.6f, hw * 0.8f, 30, parent.eulerAngles.y + 90f);
            VfxFactory.FallingLeaves(parent, parent.position + Vector3.up * 3f, hw, Color.white);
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
                Vector3 d = b - a;
                mb.Matrix = Matrix4x4.TRS(a, Quaternion.LookRotation(new Vector3(d.x, 0, d.z)), Vector3.one);
                mb.Box(new Vector3(0, 0.45f, 0), new Vector3(0.26f, 1.0f, 0.26f), Stone, Stone);
                mb.ResetMatrix();
                for (int k = 1; k < 3; k++)
                {
                    Vector3 q = Vector3.Lerp(a, b, k / 3f);
                    mb.Matrix = Matrix4x4.Translate(q);
                    mb.Lathe(new List<Vector2> { new Vector2(0.07f, -0.05f), new Vector2(0.11f, 0.25f), new Vector2(0.06f, 0.55f), new Vector2(0.08f, 0.82f) }, 6, (t, u) => StoneShade);
                    mb.ResetMatrix();
                }
                mb.Matrix = Matrix4x4.TRS((a + b) * 0.5f + Vector3.up * 0.92f, Quaternion.LookRotation(new Vector3(d.x, (b.y - a.y), d.z)), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(0.3f, 0.12f, d.magnitude + 0.1f), Stone, Stone);
                mb.ResetMatrix();
            }, StoneMat);
            var shape = ctx.Shape;
            Vector2 c = shape.WorldToLocal(center);
            var stone = StoneMat;
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + 0.25f;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + 1.5f);
                if (shape.NearRamp(p, 1.8f)) continue;
                var go = PropFactory.Spawn("PerchColumn", Column(0), stone, ctx.ToLocal(ctx.Ground(shape.LocalToWorld(p))) - Vector3.up * 0.05f, Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one, ctx.Root);
                ctx.Collider(go, 0.45f, 3.5f);
                var orb = PropFactory.Spawn("Orb", Orb, OrbGlow, new Vector3(0, 4.6f, 0), Quaternion.identity, Vector3.one * 1.3f, go.transform, false);
                orb.AddComponent<FloatingBob>().Amplitude = 0.15f;
                PropFactory.Spawn("Feather", FeatherMesh(1.4f), Soft, new Vector3(0.2f, 4.1f, 0), Quaternion.Euler(0, 0, -25f), Vector3.one, go.transform);
                if (i % 2 == 0) ChimeOn(go.transform, new Vector3(0, 4.12f, 0.45f), 0.9f);
            }
            // A wind-rose laid into the perch floor (follows the ground, no collider).
            var rose = new MeshBuilder();
            float R = radius - 0.9f;
            Vector3 P(Vector2 q, float lift) => new Vector3(q.x, shape.LocalHeight(q) + lift, q.y);
            const int ringSegs = 64;
            for (int s = 0; s < ringSegs; s++)
            {
                float a0 = s / (float)ringSegs * Mathf.PI * 2f, a1 = (s + 1f) / ringSegs * Mathf.PI * 2f;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                rose.Quad(P(c + d0 * (R - 0.25f), 0.07f), P(c + d1 * (R - 0.25f), 0.07f), P(c + d1 * (R + 0.25f), 0.07f), P(c + d0 * (R + 0.25f), 0.07f), H("#9CC8EE"), true);
            }
            for (int k = 0; k < 8; k++)
            {
                float a = k / 8f * Mathf.PI * 2f;
                float len = (k % 2 == 0 ? 0.92f : 0.6f) * R;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), n = new Vector2(-d.y, d.x);
                Color col = k % 2 == 0 ? H("#BFE0FA") : Color.white;
                rose.Triangle(P(c + n * 0.7f, 0.09f), P(c + d * len, 0.09f), P(c - n * 0.7f, 0.09f), col, col.Lighten(0.2f), col, true);
            }
            PropFactory.Spawn("WindRose", rose.ToMesh("air_rose"), MaterialLibrary.VertexToon(0f), Vector3.zero, Quaternion.identity, Vector3.one, ctx.Root, false);
            VfxFactory.FallingLeaves(ctx.Root, center + Vector3.up * 7f, radius, Color.white);
            WindStreams(ctx.Root, center + Vector3.up * 2f, radius, 30, 40f);
        }
    }

    /// <summary>Gently swings wind chimes (presentation only).</summary>
    public class AirKitSway : MonoBehaviour
    {
        public float Amplitude = 9f, Speed = 1.4f;
        Quaternion _rest;
        float _phase;
        void Start() { _rest = transform.localRotation; _phase = Random.value * 10f; }
        void Update()
        {
            float t = Time.time * Speed + _phase;
            transform.localRotation = _rest * Quaternion.Euler(Mathf.Sin(t) * Amplitude, 0f, Mathf.Sin(t * 0.73f + 1.3f) * Amplitude * 0.7f);
        }
    }
}
