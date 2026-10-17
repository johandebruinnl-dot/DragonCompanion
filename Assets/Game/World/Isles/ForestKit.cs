using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// [PROPOSED] Forest Isle: deep green woods with sunny meadows, mossy rocks, glowing mushrooms, fallen logs,
    /// the Great Tree on the Heartland, Whisper Pond, thorny-vine and glowing-root barriers, and a ring of root
    /// arches around the Elder Sanctum.
    /// </summary>
    [IsleKit("Forest")]
    [UnityEngine.Scripting.Preserve]
    public class ForestKit : IsleKit
    {
        static readonly Color GrassA = ColorUtil.Hex("#4A9638"), GrassB = ColorUtil.Hex("#7CC24C"), GrassDeep = ColorUtil.Hex("#2F7A3A");
        static readonly Color Meadow = ColorUtil.Hex("#C9D86A"), Moss = ColorUtil.Hex("#3E8A44"), Soil = ColorUtil.Hex("#8B6A44");

        public override Color Ground(IsleBuildContext ctx, Vector2 p, float h, int level, float slope, float rim)
        {
            float n = Noise.Fbm2(p.x * 0.11f, p.y * 0.11f, 3, 5f);
            Color c = Color.Lerp(GrassA, GrassB, MathUtil.Smooth(0.3f, 0.7f, n));
            c = Color.Lerp(c, Meadow, Mathf.Clamp01((Noise.Fbm2(p.x * 0.035f - 13f, p.y * 0.035f + 5f, 3, 6f) - 0.58f) * 3.2f) * 0.5f);
            // Deeper, mossier greens on the Heartland and the Sanctum.
            c = Color.Lerp(c, GrassDeep, level * 0.18f + Mathf.Clamp01((0.42f - Noise.Fbm2(p.x * 0.07f + 3f, p.y * 0.07f - 8f, 3, 8f)) * 3f) * 0.35f);
            c = Color.Lerp(c, Moss, slope * 0.6f);
            c = Color.Lerp(c, Soil, MathUtil.Smooth(0.75f, 1f, slope) * 0.6f);
            c = Color.Lerp(c, ColorUtil.Hex("#94BF55"), MathUtil.Smooth(3f, 0f, rim) * 0.4f);
            return c;
        }

        static Material GlowShroom => MaterialLibrary.Toon("glowshroom", new MaterialLibrary.ToonOptions { Color = Color.white, Emission = ColorUtil.Hex("#2A8FD8") * 0.9f, Outline = 0.6f });

        public override Color CliffLip(IsleBuildContext ctx) => ColorUtil.Hex("#4E8F35");
        public override (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => (ColorUtil.Hex("#4A8A33"), ColorUtil.Hex("#B5E070"));
        public override float GrassDensity => 1.1f;

        public override void Populate(IsleBuildContext ctx)
        {
            var rng = ctx.Rng;
            var small = new[] { PropFactory.RoundTree(0, 4f), PropFactory.RoundTree(1, 4f), PropFactory.RoundTree(2, 4f) };
            var large = new[] { PropFactory.RoundTree(4, 7f), PropFactory.RoundTree(5, 7f) };
            var pines = new[] { PropFactory.PineTree(0, 5.5f), PropFactory.PineTree(1, 7f) };
            var blossom = PropFactory.RoundTree(3, 4.6f, true);
            int trees = Mathf.RoundToInt(220 * ctx.Density);
            for (int i = 0, tries = 0; i < trees && tries < trees * 8; tries++)
            {
                if (!ctx.TryRandomPoint(3.6f, out var p, 2.6f)) continue;
                int level = ctx.Shape.LevelAt(p);
                float pick = rng.Value;
                Mesh mesh; float trunk;
                if (level >= 1 && pick < 0.35f) { mesh = pines[rng.Range(0, pines.Length)]; trunk = 0.35f; }
                else if (pick < 0.32f) { mesh = large[rng.Range(0, large.Length)]; trunk = 0.45f; }
                else if (pick < 0.38f) { mesh = blossom; trunk = 0.3f; }
                else { mesh = small[rng.Range(0, small.Length)]; trunk = 0.3f; }
                ctx.Tree(mesh, p, rng.Range(0f, 360f), rng.Range(0.88f, 1.12f) * (level == 2 ? 0.85f : 1f), trunk);
                i++;
            }

            var bushes = new[] { PropFactory.Bush(0, false), PropFactory.Bush(1, true), PropFactory.Bush(2, false), PropFactory.Bush(3, true) };
            var rocks = new[] { PropFactory.Rock(0, ColorUtil.Hex("#B8AD9C"), true), PropFactory.Rock(1, ColorUtil.Hex("#A89E8E"), true), PropFactory.Rock(2, ColorUtil.Hex("#C2B6A2"), true) };
            var rockMat = MaterialLibrary.RockMat("rock", 0.55f, 0.7f);
            var glowMat = GlowShroom;
            var vt = MaterialLibrary.VertexToon(0.8f);
            int scatter = Mathf.RoundToInt(320 * ctx.Density);
            for (int i = 0; i < scatter; i++)
            {
                if (!ctx.TryRandomPoint(1.5f, out var p, 1.4f)) continue;
                float pick = rng.Value;
                if (pick < 0.55f) ctx.Prop("Bush", bushes[rng.Range(0, bushes.Length)], MaterialLibrary.BushMat, p, rng.Range(0f, 360f), rng.Range(0.7f, 1.35f), 0f, 0.05f, true);
                else if (pick < 0.78f)
                {
                    float s = rng.Range(0.6f, 1.8f);
                    ctx.Prop("Rock", rocks[rng.Range(0, rocks.Length)], rockMat, p, rng.Range(0f, 360f), s, s > 1.1f ? 0.45f * s : 0f, 0.12f);
                }
                else
                {
                    bool glow = rng.Chance(0.4f);
                    ctx.Prop("Mushroom", PropFactory.Mushroom(rng.Range(0, 4), glow), glow ? glowMat : vt, p, rng.Range(0f, 360f), rng.Range(0.8f, 2.0f), 0f);
                }
            }

            // Fallen mossy logs.
            for (int i = 0; i < Mathf.RoundToInt(16 * ctx.Density); i++)
            {
                if (!ctx.TryRandomPoint(4f, out var p, 3f)) continue;
                var log = new MeshBuilder();
                float len = rng.Range(2.4f, 3.8f);
                log.Tube(new List<Vector3> { new Vector3(-len * 0.5f, 0.32f, 0), new Vector3(len * 0.5f, 0.36f, 0.15f) }, new List<float> { 0.36f, 0.3f }, 10,
                    (t, a) => a > 0.15f && a < 0.4f ? ColorUtil.Hex("#7DB548") : ColorUtil.Hex("#7A5234"), true, true);
                var go = ctx.Prop("Log", log.ToMesh("ForestLog"), vt, p, rng.Range(0f, 360f), 1f, 0f);
                var cc = go.AddComponent<CapsuleCollider>();
                cc.direction = 0; cc.radius = 0.38f; cc.height = len + 0.6f; cc.center = new Vector3(0, 0.35f, 0.07f);
                go.layer = IslandBuilder.ObstacleLayer;
            }
        }

        public override void Landmarks(IsleBuildContext ctx)
        {
            var def = ctx.Def;
            var tree = def.Point("great_tree");
            if (tree != null)
            {
                Vector2 p = new Vector2(tree.x, tree.z);
                ctx.Reserve(p, 7f);
                var giant = ctx.Tree(PropFactory.RoundTree(5, 7f), p, 30f, 2.9f, 0.5f);
                // Glowing roots around its base.
                var roots = new MeshBuilder();
                for (int i = 0; i < 9; i++)
                {
                    float a = i / 9f * Mathf.PI * 2f;
                    Vector3 a0 = new Vector3(Mathf.Cos(a) * 1.2f, 0.6f, Mathf.Sin(a) * 1.2f);
                    Vector3 a1 = new Vector3(Mathf.Cos(a + 0.2f) * 4.2f, -0.2f, Mathf.Sin(a + 0.2f) * 4.2f);
                    roots.Tube(new List<Vector3> { a0, (a0 + a1) * 0.5f + Vector3.up * 0.6f, a1 }, new List<float> { 0.42f, 0.3f, 0.06f }, 7, (t, u) => ColorUtil.Hex("#6B4A2E"), false, true);
                }
                ctx.Prop("GreatRoots", roots.ToMesh("GreatRoots"), MaterialLibrary.VertexToon(0.8f), p, 0f, 1f, 0f, 0f);
                VfxFactory.Fireflies(ctx.Root, ctx.GroundLocal(p.x, p.y) + Vector3.up * 2f, 9f, 50);
                VfxFactory.LightShafts(ctx.Root, ctx.GroundLocal(p.x, p.y), 8f, 5, new Color(1f, 0.9f, 0.62f, 0.15f), def.seed);
            }

            var pond = def.Point("whisper_pond");
            if (pond != null)
            {
                Vector2 c = new Vector2(pond.x, pond.z);
                ctx.Reserve(c, 6f);
                float y = ctx.Shape.LocalHeight(c) + 0.1f;
                var water = new MeshBuilder();
                int center = water.AddVertex(new Vector3(c.x, y, c.y), Vector3.up, Color.white, new Vector2(0.5f, 0.5f));
                for (int s = 0; s <= 36; s++)
                {
                    float a = s / 36f * Mathf.PI * 2f;
                    float r = 4f * (1f + (Noise.Fbm2(Mathf.Cos(a) * 2f, Mathf.Sin(a) * 2f, 2, 4f) - 0.5f) * 0.3f);
                    water.AddVertex(new Vector3(c.x + Mathf.Cos(a) * r, y, c.y + Mathf.Sin(a) * r), Vector3.up, new Color(1, 1, 1, 0.2f), new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int s = 0; s < 36; s++) water.AddTriangle(center, center + s + 2, center + s + 1);
                var go = new GameObject("WhisperPond");
                go.transform.SetParent(ctx.Root, false);
                go.AddComponent<MeshFilter>().sharedMesh = water.ToMesh("WhisperPond");
                go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Water("pond_water", ColorUtil.Hex("#4CC3D6").WithAlpha(0.8f), ColorUtil.Hex("#1A6EA6").WithAlpha(0.94f), new Vector4(0.03f, 0.02f, 1.3f, 0.5f), 0.06f);
                var block = new GameObject("PondBlocker");
                block.transform.SetParent(ctx.Root, false);
                block.transform.localPosition = new Vector3(c.x, y, c.y);
                var cc = block.AddComponent<CapsuleCollider>();
                cc.radius = 3.4f; cc.height = 4f;
                block.layer = IslandBuilder.ObstacleLayer;
                var rng = new Rng(9);
                var mat = MaterialLibrary.RockMat("rock", 0.55f, 0.7f);
                for (int i = 0; i < 10; i++)
                {
                    float a = i / 10f * Mathf.PI * 2f + rng.Range(-0.2f, 0.2f);
                    Vector2 rp = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 4.5f;
                    ctx.Prop("PondRock", PropFactory.Rock(i % 3, ColorUtil.Hex("#B8AD9C"), true), mat, rp, rng.Range(0f, 360f), rng.Range(0.6f, 1.1f), 0f, 0.1f);
                }
                VfxFactory.Fireflies(ctx.Root, new Vector3(c.x, y + 1.2f, c.y) + ctx.Shape.Origin, 6f, 30);
            }

            var stump = def.Point("old_stump");
            if (stump != null)
            {
                Vector2 c = new Vector2(stump.x, stump.z);
                ctx.Reserve(c, 4f);
                var mb = new MeshBuilder();
                mb.Lathe(new List<Vector2> { new Vector2(2.2f, 0), new Vector2(1.9f, 0.4f), new Vector2(1.7f, 1.4f), new Vector2(1.75f, 1.7f), new Vector2(0.01f, 1.72f) }, 18,
                    (t, u) => t > 0.85f ? ColorUtil.Hex("#C9A46A") : ColorUtil.Hex("#7A5234"), (t, u) => 1f + Mathf.Sin(u * 50f) * 0.06f * (1f - t));
                mb.Disc(new Vector3(0, 1.73f, 0), 1.6f, 18, ColorUtil.Hex("#D9B57E"), true);
                var go = ctx.Prop("OldStump", mb.ToMesh("OldStump"), MaterialLibrary.VertexToon(0.8f), c, 0f, 1f, 0f, 0.05f);
                ctx.Collider(go, 2f, 2f);
                var glowMat = GlowShroom;
                for (int i = 0; i < 6; i++)
                    PropFactory.Spawn("StumpShroom", PropFactory.Mushroom(i % 3, true), glowMat, new Vector3(Mathf.Cos(i) * 1.2f, 1.72f, Mathf.Sin(i) * 1.2f), Quaternion.identity, Vector3.one * 0.8f, go.transform);
            }
        }

        public override void Ambience(IsleBuildContext ctx)
        {
            Vector3 o = ctx.Shape.Origin;
            VfxFactory.Pollen(ctx.Root, o + Vector3.up * 3f, 55f, 160);
            VfxFactory.Motes(ctx.Root, o + Vector3.up * 2f, 45f, 90);
            VfxFactory.FallingLeaves(ctx.Root, o + Vector3.up * 8f, 45f, ColorUtil.Hex("#8CC850"));
            VfxFactory.LightShafts(ctx.Root, o, 40f, 8, new Color(1f, 0.92f, 0.7f, 0.08f), ctx.Def.seed + 5);
        }

        public override void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            var rng = new Rng((int)(b.x * 31 + b.z * 17));
            var vines = new MeshBuilder();
            var leaves = new MeshBuilder();
            bool roots = b.style == "roots";
            Color vine = roots ? ColorUtil.Hex("#7A5A3C") : ColorUtil.Hex("#3E7A2E");
            int strands = Mathf.RoundToInt(b.width * 2.2f);
            for (int i = 0; i < strands; i++)
            {
                float x = Mathf.Lerp(-b.width * 0.5f, b.width * 0.5f, (i + 0.5f) / strands);
                var pts = new List<Vector3>(); var rad = new List<float>();
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    pts.Add(new Vector3(x + Mathf.Sin(t * 9f + i) * 0.25f, t * 3.6f, Mathf.Cos(t * 7f + i * 2f) * 0.3f));
                    rad.Add(Mathf.Lerp(0.16f, 0.05f, t));
                }
                vines.Tube(pts, rad, 5, (t, a) => Color.Lerp(vine, vine.Lighten(0.2f), t), false, false);
                for (int k = 1; k < 6; k++)
                {
                    Vector3 p = pts[k];
                    if (roots) leaves.Sphere(p + new Vector3(0, 0, 0.15f), 0.09f, ColorUtil.Hex("#FFE38A"), 4, 5);
                    else
                    {
                        leaves.Ellipsoid(p + new Vector3(0.18f, 0, 0.1f), new Vector3(0.2f, 0.05f, 0.12f), 3, 5, _ => ColorUtil.Hex("#5FB040"));
                        if (rng.Chance(0.25f)) leaves.Sphere(p + new Vector3(-0.12f, 0.05f, 0.18f), 0.08f, ColorUtil.Hex("#FF9FC0"), 4, 5);
                        // Thorns.
                        leaves.Cone(p + new Vector3(-0.1f, 0, 0), 0.04f, 0.18f, 4, ColorUtil.Hex("#C9D86A"), ColorUtil.Hex("#F4F0C8"));
                    }
                }
            }
            PropFactory.Spawn("Vines", vines.ToMesh("BarrierVines"), MaterialLibrary.VertexToon(0.8f, 0.5f), Vector3.zero, Quaternion.identity, Vector3.one, parent);
            var mat = roots ? MaterialLibrary.Emissive("root_glow", ColorUtil.Hex("#FFE38A"), ColorUtil.Hex("#FFC23A") * 1.6f) : MaterialLibrary.Toon("barrier_leaves", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.6f, Wind = 0.6f, Paint = 0.6f });
            PropFactory.Spawn("Leaves", leaves.ToMesh("BarrierLeaves"), mat, Vector3.zero, Quaternion.identity, Vector3.one, parent);
        }

        public override void ArenaDecor(IsleBuildContext ctx, Vector3 center, float radius)
        {
            var mat = MaterialLibrary.VertexToon(0.8f);
            var glowMat = GlowShroom;
            for (int i = 0; i < 7; i++)
            {
                float a = (i / 7f) * Mathf.PI * 2f + 0.3f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (radius + 1.6f);
                var arch = new MeshBuilder();
                Vector3 l = new Vector3(-1.1f, 0, 0), r = new Vector3(1.1f, 0, 0);
                arch.Tube(new List<Vector3> { l, l + new Vector3(0.1f, 1.6f, 0), new Vector3(0, 2.7f, 0), r + new Vector3(-0.1f, 1.6f, 0), r }, new List<float> { 0.3f, 0.22f, 0.16f, 0.22f, 0.3f }, 7,
                    (t, u) => Color.Lerp(ColorUtil.Hex("#6B4A2E"), ColorUtil.Hex("#8A6A44"), t), false, false);
                arch.Ellipsoid(new Vector3(0, 2.75f, 0), new Vector3(0.6f, 0.25f, 0.4f), 4, 6, _ => ColorUtil.Hex("#5E9A36"));
                var go = PropFactory.Spawn("RootArch", arch.ToMesh("RootArch"), mat, ctx.ToLocal(ctx.Ground(p)), Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0), Vector3.one, ctx.Root);
                ctx.Collider(go, 0.4f, 2.5f);
                PropFactory.Spawn("ArchShroom", PropFactory.Mushroom(i % 3, true), glowMat, new Vector3(1.3f, 0, 0.2f), Quaternion.identity, Vector3.one * 1.2f, go.transform);
            }
            VfxFactory.Fireflies(ctx.Root, center + Vector3.up * 1.5f, radius, 40);
        }
    }
}
