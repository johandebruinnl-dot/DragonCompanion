using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Shared bits for the Ice Isle creature customisers: crystals, knitted scarves and materials.</summary>
    static class IceCreatureParts
    {
        public static Color H(string s) => ColorUtil.Hex(s);

        public static Material Knit => MaterialLibrary.Toon("creature_ice_knit", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.8f, Paint = 0.6f, RampSmooth = 0.15f });
        public static Material Crystal => MaterialLibrary.Toon("creature_ice_crystal", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = H("#4AA8F0") * 0.8f, Outline = 0.7f, Rim = new Color(0.9f, 1f, 1f, 0.7f), Spec = new Color(1f, 1f, 1f, 0.6f), RampSmooth = 0.06f
        });

        /// <summary>A hexagonal ice crystal from <paramref name="at"/> along <paramref name="dir"/>.</summary>
        public static void Shard(MeshBuilder mb, Vector3 at, Vector3 dir, float r, float h)
        {
            mb.Matrix = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, dir.normalized), Vector3.one);
            mb.Lathe(new List<Vector2> { new Vector2(r * 0.7f, -h * 0.25f), new Vector2(r, 0f), new Vector2(r * 0.95f, h * 0.7f), new Vector2(0.002f, h) }, 6,
                (t, u) => Color.Lerp(H("#5EAAE8"), H("#F0FCFF"), t));
            mb.ResetMatrix();
        }

        /// <summary>A striped knitted ring round an axis (scarf), with two loose ends hanging on one side.</summary>
        public static void Scarf(MeshBuilder mb, Vector3 center, Vector3 axis, float radius, float thick, Color a, Color b, int stripes, Vector3 hangDir)
        {
            axis.Normalize();
            Vector3 u = Vector3.Cross(axis, Vector3.forward).sqrMagnitude > 0.01f ? Vector3.Cross(axis, Vector3.forward).normalized : Vector3.right;
            Vector3 v = Vector3.Cross(axis, u);
            var pts = new List<Vector3>(); var rad = new List<float>();
            for (int i = 0; i <= 24; i++)
            {
                float t = i / 24f * Mathf.PI * 2f;
                pts.Add(center + (u * Mathf.Cos(t) + v * Mathf.Sin(t)) * radius);
                rad.Add(thick);
            }
            mb.Tube(pts, rad, 7, (t, ang) => Mathf.FloorToInt(t * stripes * 2f) % 2 == 0 ? a : b, false, false);
            // Loose ends: start at the ring point closest to the hang direction, then fall.
            Vector3 side = hangDir; side -= axis * Vector3.Dot(side, axis); side.Normalize();
            Vector3 knot = center + side * radius;
            for (int e = 0; e < 2; e++)
            {
                Vector3 off = Vector3.Cross(axis, side) * (e == 0 ? 0.35f : -0.25f) * thick * 2f;
                var end = new List<Vector3> { knot + off, knot + off + side * thick * 1.5f + Vector3.down * radius * 0.6f, knot + off + side * thick * 2.2f + Vector3.down * radius * (1.2f + e * 0.25f) };
                mb.Tube(end, new List<float> { thick * 0.95f, thick * 0.9f, thick * 0.85f }, 6, (t, ang) => Mathf.FloorToInt(t * 3f) % 2 == 0 ? a : b, true, true);
            }
        }
    }

    /// <summary>[PROPOSED] Frost Wolf Pup: white ruff, cheeks and muzzle, a blue saddle, a snowflake mark and frost sparkles.</summary>
    [CreatureModel("frost_wolf_pup")]
    [UnityEngine.Scripting.Preserve]
    public class FrostWolfPupModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float Hs = b.Look.headSize, L = b.Look.bodyLength;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            // Fluffy white ruff round the neck.
            for (int i = 0; i < 4; i++)
            {
                float a = (i / 3f - 0.5f) * 2.4f;
                Vector3 c = new Vector3(Mathf.Sin(a) * 0.11f, bp.y + 0.1f + Mathf.Cos(a) * 0.02f, 0.24f * L + Mathf.Cos(a) * 0.05f);
                m.Ellipsoid(c, new Vector3(0.065f, 0.07f, 0.06f), b.Body, b.Belly, 0.05f, 1f);
            }
            // White muzzle and cheek fluff, a blue saddle and a frosty snowflake mark on the forehead.
            m.PaintEllipsoid(hp + new Vector3(0, -0.05f, 0.1f) * Hs, new Vector3(0.1f, 0.06f, 0.12f) * Hs, b.Belly, 0.4f);
            for (int s = -1; s <= 1; s += 2)
                m.Cone(hp + new Vector3(0.09f * s, -0.05f, 0.02f) * Hs, hp + new Vector3(0.16f * s, -0.08f, -0.03f) * Hs, 0.04f * Hs, 0.01f, b.Head, b.Belly, 0.02f, 1f);
            m.PaintEllipsoid(bp + new Vector3(0, 0.15f, -0.04f), new Vector3(0.16f, 0.07f, 0.26f * L), b.Secondary, 0.45f);
            m.PaintEllipsoid(hp + new Vector3(0, -0.04f, 0.06f) * Hs, new Vector3(0.15f, 0.07f, 0.2f) * Hs, b.Belly, 0.3f);
            m.PaintEllipsoid(new Vector3(0, bp.y + 0.04f, 0.26f * L), new Vector3(0.12f, 0.13f, 0.1f), b.Belly, 0.3f);
            m.PaintEllipsoid(bp + new Vector3(0, -0.12f, 0f), new Vector3(0.14f, 0.07f, 0.28f * L), b.Belly, 0.4f);
            m.PaintEllipsoid(hp + new Vector3(0, 0.11f, 0.06f) * Hs, new Vector3(0.035f, 0.03f, 0.03f) * Hs, b.Accent, 0.2f);
            b.EyeSize *= 1.12f;
            b.AfterBuild.Add((rig, bones) => VfxFactory.ElementAura(bones[b.Body], ElementId.Ice));
        }
    }

    /// <summary>[PROPOSED] Snowpuff Bear Cub: a puffy round body, pink inner ears and a red-and-cream knitted scarf.</summary>
    [CreatureModel("snowpuff_cub")]
    [UnityEngine.Scripting.Preserve]
    public class SnowpuffCubModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float Hs = b.Look.headSize, L = b.Look.bodyLength, W = b.Look.bodyWidth, es = b.Look.earSize;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            // Puffs round the body for a fluffy snowball silhouette.
            Vector3[] puffs =
            {
                new Vector3(0.17f * W, 0.05f, 0f), new Vector3(-0.17f * W, 0.05f, 0f), new Vector3(0, 0.16f, -0.06f * L), new Vector3(0, 0.1f, -0.2f * L)
            };
            foreach (var p in puffs) m.Ellipsoid(bp + p, new Vector3(0.12f, 0.11f, 0.15f), b.Body, b.Primary, 0.06f, 1f);
            // Pink inner ears.
            for (int i = 0; i < b.Ears.Count; i++)
            {
                float s = i == 0 ? 1f : -1f;
                m.PaintEllipsoid(b.BonePos(b.Ears[i]) + new Vector3(0.025f * s, 0.045f, 0.022f) * Hs * es, new Vector3(0.028f, 0.028f, 0.02f) * Hs * es, IceCreatureParts.H("#F6B8C4"), 0.3f);
            }
            // Knitted scarf between body and head.
            Vector3 neckA = new Vector3(0, bp.y + 0.05f, 0.24f * L), neckB = hp + new Vector3(0, -0.03f, -0.03f);
            var scarf = new MeshBuilder();
            IceCreatureParts.Scarf(scarf, Vector3.Lerp(neckA, neckB, 0.45f), neckB - neckA, 0.15f, 0.042f, b.Accent, IceCreatureParts.H("#FFF4E0"), 5, new Vector3(0.6f, 0, 1f));
            b.Part(b.Body, "Scarf", scarf, IceCreatureParts.Knit);
            b.EyeSize *= 1.15f;
        }
    }

    /// <summary>[PROPOSED] Enchanted Snowman: a big bottom snowball, carrot nose, coal buttons, a blue bobble hat, a scarf and twig fingers.</summary>
    [CreatureModel("enchanted_snowman")]
    [UnityEngine.Scripting.Preserve]
    public class EnchantedSnowmanModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float W = b.Look.bodyWidth, Hs = b.Look.headSize, Lg = b.Look.legLength;
            float hipY = 0.32f * Lg, ty = hipY + 0.3f;
            Vector3 hp = b.HeadPos;
            // The big bottom snowball.
            Vector3 ballC = new Vector3(0, hipY + 0.08f, 0.02f), ballR = new Vector3(0.34f * W, 0.28f, 0.3f);
            m.Ellipsoid(ballC, ballR, b.Body, b.Primary, 0.06f, 1f);

            // Carrot nose.
            var carrot = new MeshBuilder();
            Vector3 nose = hp + new Vector3(0, -0.01f, 0.125f) * Hs;
            carrot.Matrix = Matrix4x4.TRS(nose, Quaternion.Euler(100f, 0, 0), Vector3.one);
            carrot.Lathe(new List<Vector2> { new Vector2(0.002f, -0.01f), new Vector2(0.034f * Hs, 0f), new Vector2(0.03f * Hs, 0.06f * Hs), new Vector2(0.018f * Hs, 0.13f * Hs), new Vector2(0.002f, 0.2f * Hs) }, 8,
                (t, u) => Mathf.Repeat(t * 5f, 1f) < 0.12f ? IceCreatureParts.H("#D8601A") : IceCreatureParts.H("#FF8A2A"));
            carrot.ResetMatrix();
            b.Part(b.Head, "Carrot", carrot, MaterialLibrary.VertexToon(0.7f));

            // Coal buttons down the front.
            Vector3 chestC = new Vector3(0, ty + 0.16f, -0.01f), chestR = new Vector3(0.35f * W, 0.17f, 0.21f);
            Vector3 bellyC = new Vector3(0, ty - 0.02f, 0.03f), bellyR = new Vector3(0.27f * W, 0.23f, 0.21f);
            float FrontZ(Vector3 c, Vector3 r, float y)
            {
                float k = 1f - ((y - c.y) / r.y) * ((y - c.y) / r.y);
                return k > 0f ? c.z + r.z * Mathf.Sqrt(k) : -1f;
            }
            var coal = new MeshBuilder();
            foreach (float y in new[] { ty + 0.12f, ty - 0.02f, hipY + 0.16f })
            {
                float z = Mathf.Max(FrontZ(chestC, chestR, y), Mathf.Max(FrontZ(bellyC, bellyR, y), FrontZ(ballC, ballR, y))) + 0.012f;
                coal.Ellipsoid(new Vector3(0, y, z), new Vector3(0.035f, 0.035f, 0.022f), 4, 6, _ => IceCreatureParts.H("#2A2A32"));
            }
            b.Part(b.Body, "CoalButtons", coal, MaterialLibrary.VertexToon(0.5f));

            // Blue bobble hat, worn at a jaunty angle.
            var hat = new MeshBuilder();
            Color blue = IceCreatureParts.H("#3E7FC0"), stripe = IceCreatureParts.H("#EEF7FF");
            hat.Matrix = Matrix4x4.TRS(hp + new Vector3(0, 0.02f, -0.01f) * Hs, Quaternion.Euler(-10f, 0, 9f), Vector3.one);
            hat.Lathe(new List<Vector2> { new Vector2(0.15f * Hs, 0.05f * Hs), new Vector2(0.148f * Hs, 0.1f * Hs), new Vector2(0.125f * Hs, 0.155f * Hs), new Vector2(0.075f * Hs, 0.19f * Hs), new Vector2(0.002f, 0.2f * Hs) }, 14,
                (t, u) => Mathf.Repeat(t * 3f, 1f) < 0.3f ? stripe : blue);
            var cuff = new List<Vector3>(); var cr = new List<float>();
            for (int i = 0; i <= 20; i++) { float a = i / 20f * Mathf.PI * 2f; cuff.Add(new Vector3(Mathf.Cos(a) * 0.152f * Hs, 0.06f * Hs, Mathf.Sin(a) * 0.152f * Hs)); cr.Add(0.024f * Hs); }
            hat.Tube(cuff, cr, 6, (t, a) => blue.Darken(0.12f), false, false);
            hat.Sphere(new Vector3(0, 0.225f * Hs, 0), 0.05f * Hs, stripe, 6, 8);
            hat.ResetMatrix();
            b.Part(b.Head, "BobbleHat", hat, IceCreatureParts.Knit);

            // Red striped scarf.
            var scarf = new MeshBuilder();
            Vector3 neckA = new Vector3(0, ty + 0.27f, 0.02f), neckB = new Vector3(0, ty + 0.38f, 0.05f);
            IceCreatureParts.Scarf(scarf, Vector3.Lerp(neckA, neckB, 0.35f), neckB - neckA, 0.14f * W, 0.045f, IceCreatureParts.H("#D8443A"), stripe, 6, new Vector3(-0.7f, 0, 1f));
            b.Part(b.Body, "Scarf", scarf, IceCreatureParts.Knit);

            // Twig fingers poking out of the snowy mitts.
            for (int i = 0; i < b.Arms.Count; i++)
            {
                float s = i == 0 ? 1f : -1f;
                Vector3 palm = new Vector3(0.5f * W * s, ty - 0.26f, 0.1f) + new Vector3(0.005f * s, -0.06f, 0.03f);
                var twigs = new MeshBuilder();
                Vector3[] dirs = { new Vector3(0.7f * s, -0.45f, 0.35f), new Vector3(0.9f * s, -0.1f, 0.1f), new Vector3(0.45f * s, -0.85f, 0.15f) };
                foreach (var d in dirs)
                {
                    Vector3 a0 = palm + d.normalized * 0.06f, a1 = a0 + d.normalized * 0.13f;
                    twigs.Tube(new List<Vector3> { a0, a1 }, new List<float> { 0.012f, 0.006f }, 4, (t, a) => IceCreatureParts.H("#6A4A30"), false, true);
                    Vector3 mid = Vector3.Lerp(a0, a1, 0.55f);
                    twigs.Tube(new List<Vector3> { mid, mid + (d.normalized + Vector3.up * 0.8f).normalized * 0.05f }, new List<float> { 0.007f, 0.003f }, 3, (t, a) => IceCreatureParts.H("#6A4A30"), false, true);
                }
                b.Part(b.Arms[i], "Twigs", twigs, MaterialLibrary.VertexToon(0.6f));
            }
            b.EyeSize *= 1.1f;
        }
    }

    /// <summary>[PROPOSED] Glacial Sentinel: a crown of ice, crystal shards on shoulders and back, a frosty beard and icy gauntlets.</summary>
    [CreatureModel("glacial_sentinel")]
    [UnityEngine.Scripting.Preserve]
    public class GlacialSentinelModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float W = b.Look.bodyWidth, Hs = b.Look.headSize, Lg = b.Look.legLength;
            float ty = 0.32f * Lg + 0.3f;
            Vector3 hp = b.HeadPos;
            var rng = new Rng(43);
            // Frosty beard and snow on the shoulders.
            m.Ellipsoid(hp + new Vector3(0, -0.11f, 0.08f) * Hs, new Vector3(0.105f, 0.085f, 0.065f) * Hs, b.Head, b.Belly, 0.03f, 1f);
            m.PaintEllipsoid(new Vector3(0, ty + 0.3f, -0.02f), new Vector3(0.5f * W, 0.08f, 0.25f), Color.white, 0.5f);

            var body = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 4; k++)
                {
                    Vector3 at = new Vector3((0.36f + rng.Range(-0.05f, 0.05f)) * W * s, ty + 0.27f, rng.Range(-0.1f, 0.06f));
                    Vector3 dir = new Vector3(s * rng.Range(0.3f, 0.8f), 1f, rng.Range(-0.4f, 0.1f));
                    IceCreatureParts.Shard(body, at, dir, rng.Range(0.035f, 0.055f), rng.Range(0.16f, 0.3f));
                }
            for (int k = 0; k < 6; k++)
            {
                Vector3 at = new Vector3(rng.Range(-0.18f, 0.18f) * W, ty + rng.Range(0.12f, 0.3f), -0.17f);
                IceCreatureParts.Shard(body, at, new Vector3(at.x * 2f, 1f, -0.8f), rng.Range(0.035f, 0.05f), rng.Range(0.14f, 0.26f));
            }
            body.FlatShade();
            b.Part(b.Body, "IceShards", body, IceCreatureParts.Crystal);

            var crown = new MeshBuilder();
            for (int k = 0; k < 7; k++)
            {
                float a = (k / 6f - 0.5f) * 3.6f;
                Vector3 at = hp + new Vector3(Mathf.Sin(a) * 0.11f, 0.11f, -0.01f + Mathf.Cos(a) * 0.06f) * Hs;
                IceCreatureParts.Shard(crown, at, new Vector3(Mathf.Sin(a) * 0.5f, 1f, Mathf.Cos(a) * 0.15f - 0.1f), 0.02f * Hs, (k == 3 ? 0.15f : 0.09f + (k % 2) * 0.02f) * Hs);
            }
            for (int k = 0; k < 4; k++)
                IceCreatureParts.Shard(crown, hp + new Vector3((k - 1.5f) * 0.035f, -0.18f, 0.1f) * Hs, Vector3.down, 0.012f * Hs, 0.05f * Hs);
            crown.FlatShade();
            b.Part(b.Head, "IceCrown", crown, IceCreatureParts.Crystal);

            for (int i = 0; i < b.Arms.Count; i++)
            {
                float s = i == 0 ? 1f : -1f;
                Vector3 elbow = new Vector3(0.47f * W * s, ty - 0.05f, 0.03f), wrist = new Vector3(0.5f * W * s, ty - 0.26f, 0.1f);
                var g = new MeshBuilder();
                for (int k = 0; k < 3; k++)
                {
                    Vector3 at = Vector3.Lerp(elbow, wrist, 0.3f + k * 0.25f) + new Vector3(0.08f * W * s, 0, 0);
                    IceCreatureParts.Shard(g, at, new Vector3(s, 0.3f, -0.2f), 0.025f, 0.1f + k * 0.02f);
                }
                g.FlatShade();
                b.Part(b.Arms[i], "IceGauntlet", g, IceCreatureParts.Crystal);
            }
        }
    }
}
