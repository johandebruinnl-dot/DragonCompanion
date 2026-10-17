using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Shared bits for the Fire Isle creature customisers: glowing materials and little flame shapes.</summary>
    static class FireCreatureParts
    {
        public static Color H(string s) => ColorUtil.Hex(s);

        public static Material Glow(string key, Color baseColor, Color emission) => MaterialLibrary.Emissive("creature_" + key, baseColor, emission);

        /// <summary>A candle-flame teardrop pointing along +y, built around <paramref name="at"/>.</summary>
        public static void Flame(MeshBuilder mb, Vector3 at, float r, Quaternion rot)
        {
            mb.Matrix = Matrix4x4.TRS(at, rot, Vector3.one);
            mb.Lathe(new List<Vector2> { new Vector2(0.002f, -r * 0.6f), new Vector2(r * 0.85f, -r * 0.1f), new Vector2(r, r * 0.6f), new Vector2(r * 0.6f, r * 1.7f), new Vector2(r * 0.25f, r * 2.6f), new Vector2(0.002f, r * 3.3f) }, 9,
                (t, u) => Color.Lerp(H("#FFF2A8"), H("#FF5A1A"), Mathf.Pow(t, 0.8f)));
            mb.ResetMatrix();
        }

        /// <summary>Surface point of an axis-aligned ellipsoid seen from the front (+z), for drawing lines on a body.</summary>
        public static Vector3 FrontOf(Vector3 c, Vector3 r, float x, float y, float lift = 0.006f)
        {
            float k = 1f - (x / r.x) * (x / r.x) - ((y - c.y) / r.y) * ((y - c.y) / r.y);
            return new Vector3(x, y, c.z + r.z * Mathf.Sqrt(Mathf.Max(0f, k)) + lift);
        }
    }

    /// <summary>[PROPOSED] Ember Fox: golden tail tip with a real little flame, dark socks and ear tips, cream cheek tufts.</summary>
    [CreatureModel("ember_fox")]
    [UnityEngine.Scripting.Preserve]
    public class EmberFoxModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float Hs = b.Look.headSize, es = b.Look.earSize, tl = b.Look.tailLength;
            Vector3 hp = b.HeadPos;
            Color dark = FireCreatureParts.H("#4A2216");
            // Cream cheek tufts and a fluffy chest ruff.
            for (int s = -1; s <= 1; s += 2)
                m.Cone(hp + new Vector3(0.1f * s, -0.045f, 0.02f) * Hs, hp + new Vector3(0.175f * s, -0.075f, -0.03f) * Hs, 0.045f * Hs, 0.012f, b.Head, b.Belly, 0.02f, 1f);
            Vector3 bp = b.BonePos(b.Body);
            m.Ellipsoid(new Vector3(0, bp.y + 0.04f, 0.27f * b.Look.bodyLength), new Vector3(0.11f, 0.1f, 0.07f), b.Body, b.Belly, 0.05f, 1f);
            // Cream muzzle, cheeks and chest (paint, so it stays crisp next to the orange).
            m.PaintEllipsoid(hp + new Vector3(0, -0.06f, 0.13f) * Hs, new Vector3(0.11f, 0.06f, 0.17f) * Hs, b.Belly, 0.3f);
            m.PaintEllipsoid(hp + new Vector3(0, -0.07f, 0.02f) * Hs, new Vector3(0.15f, 0.06f, 0.09f) * Hs, b.Belly, 0.35f);
            m.PaintEllipsoid(new Vector3(0, bp.y + 0.02f, 0.26f * b.Look.bodyLength), new Vector3(0.1f, 0.12f, 0.09f), b.Belly, 0.35f);
            // Dark stockings up to the knee, and dark ear tips.
            foreach (int leg in b.Legs)
            {
                Vector3 hip = b.BonePos(leg);
                m.PaintEllipsoid(new Vector3(hip.x * 1.06f, 0.1f, hip.z + 0.02f), new Vector3(0.075f, 0.12f, 0.09f), dark, 0.3f);
            }
            // A big, bushy tail: extra fluff along every tail bone.
            for (int i = 0; i < b.Tail.Count; i++)
            {
                Vector3 t0 = b.BonePos(b.Tail[i]);
                Vector3 mid = t0 + new Vector3(0, 0.03f + i * 0.01f, -0.055f) * tl;
                float r = (0.085f + i * 0.02f) * tl;
                m.Ellipsoid(mid, new Vector3(r, r * 0.95f, r * 1.25f), b.Tail[i], i == b.Tail.Count - 1 ? b.Accent : b.Primary, 0.06f, 1f);
            }
            for (int i = 0; i < b.Ears.Count; i++)
            {
                float s = i == 0 ? 1f : -1f;
                m.PaintEllipsoid(b.BonePos(b.Ears[i]) + new Vector3(0.032f * s, 0.105f, -0.02f) * Hs * es, new Vector3(0.03f, 0.04f, 0.03f) * Hs * es, dark, 0.3f);
            }
            // The tail tip turns gold and carries a flickering flame.
            if (b.Tail.Count > 0)
            {
                int last = b.Tail[b.Tail.Count - 1];
                foreach (var p in m.Prims) if (p.Bone == last) p.Color = b.Accent;
                Vector3 tip = b.BonePos(last) + new Vector3(0, 0.08f, -0.11f) * tl;
                var mb = new MeshBuilder();
                FireCreatureParts.Flame(mb, tip + new Vector3(0, 0.07f, -0.02f) * tl, 0.07f * tl, Quaternion.Euler(-30f, 0, 0));
                b.Part(last, "TailFlame", mb, FireCreatureParts.Glow("ember_fox_flame", FireCreatureParts.H("#FFD27A"), FireCreatureParts.H("#FF8A2A") * 2.2f), false);
            }
            b.EyeSize *= 1.12f;
        }
    }

    /// <summary>[PROPOSED] Ash Salamander: axolotl-like ember gills, a row of glowing back bumps and a glowing tail tip.</summary>
    [CreatureModel("ash_salamander")]
    [UnityEngine.Scripting.Preserve]
    public class AshSalamanderModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float Hs = b.Look.headSize, L = b.Look.bodyLength;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            Color gill = FireCreatureParts.H("#FF7A3A");
            var glow = new MeshBuilder();
            // Three soft gill stalks on each side of the head, each with a glowing tip.
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 a = hp + new Vector3(0.1f * s, 0.03f + k * 0.035f - 0.035f, -0.04f) * Hs;
                    Vector3 tip = a + new Vector3((0.1f - k * 0.012f) * s, 0.04f + (k - 1) * 0.04f, -0.07f) * Hs;
                    m.Cone(a, tip, 0.026f * Hs, 0.018f * Hs, b.Head, gill, 0.012f, 1f);
                    glow.Sphere(tip, 0.024f * Hs, Color.white, 4, 6);
                }
            b.Part(b.Head, "EmberGills", glow, FireCreatureParts.Glow("ash_salamander_gills", FireCreatureParts.H("#FFC060"), FireCreatureParts.H("#FF7A20") * 2f), false);
            // Glowing bumps along the spine.
            var bumps = new MeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                float z = Mathf.Lerp(0.22f, -0.26f, i / 5f) * L;
                bumps.Ellipsoid(new Vector3(0, bp.y + 0.16f - Mathf.Abs(z) * 0.08f, z), new Vector3(0.032f, 0.024f, 0.04f), 4, 6, _ => Color.white);
            }
            b.Part(b.Body, "EmberBumps", bumps, FireCreatureParts.Glow("ash_salamander_bumps", FireCreatureParts.H("#FFB04A"), FireCreatureParts.H("#FF6A1A") * 1.8f), false);
            // A plumper tail with a glowing tip.
            for (int i = 0; i < b.Tail.Count; i++)
            {
                Vector3 t0 = b.BonePos(b.Tail[i]);
                m.Ellipsoid(t0 + new Vector3(0, 0.0f, -0.06f * b.Look.tailLength), new Vector3(0.055f - i * 0.012f, 0.045f - i * 0.01f, 0.09f * b.Look.tailLength), b.Tail[i], b.Primary, 0.04f, 0f);
            }
            if (b.Tail.Count > 0)
            {
                int last = b.Tail[b.Tail.Count - 1];
                var tipMb = new MeshBuilder();
                Vector3 tip = b.BonePos(last) + new Vector3(0, 0.03f, -0.11f) * b.Look.tailLength;
                tipMb.Sphere(tip, 0.03f, Color.white, 5, 7);
                b.Part(last, "TailGlow", tipMb, FireCreatureParts.Glow("ash_salamander_tail", FireCreatureParts.H("#FFC060"), FireCreatureParts.H("#FF7A20") * 2f), false);
            }
            b.EyeSize *= 1.2f;
            b.EyeHeight += 0.012f * Hs;
        }
    }

    /// <summary>[PROPOSED] Magma Beetle: glowing seams on its shell and bigger fire crystals.</summary>
    [CreatureModel("magma_beetle")]
    [UnityEngine.Scripting.Preserve]
    public class MagmaBeetleModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            float W = b.Look.bodyWidth, L = b.Look.bodyLength;
            Vector3 bp = b.BonePos(b.Body);
            Vector3 c = bp + new Vector3(0, 0.1f, -0.01f), r = new Vector3(0.26f * W, 0.17f, 0.33f * L);
            Vector3 OnShell(float x, float z, float lift = 0.012f)
            {
                float k = 1f - (x / r.x) * (x / r.x) - ((z - c.z) / r.z) * ((z - c.z) / r.z);
                return new Vector3(x, c.y + r.y * Mathf.Sqrt(Mathf.Max(0f, k)) + lift, z);
            }
            var seams = new MeshBuilder();
            // Centre seam between the wing cases, plus a few branching cracks.
            var pts = new List<Vector3>(); var rad = new List<float>();
            for (int i = 0; i <= 8; i++) { float z = Mathf.Lerp(0.26f, -0.3f, i / 8f) * L; pts.Add(OnShell(0, z)); rad.Add(0.011f); }
            seams.Tube(pts, rad, 4, (t, a) => Color.white, true, true);
            var rng = new Rng(17);
            for (int k = 0; k < 6; k++)
            {
                float s = k % 2 == 0 ? 1f : -1f;
                float z0 = Mathf.Lerp(0.18f, -0.22f, k / 5f) * L;
                var cp = new List<Vector3>(); var cr = new List<float>();
                float x = 0.01f * s, z = z0;
                for (int j = 0; j < 4; j++)
                {
                    cp.Add(OnShell(x, z, 0.01f)); cr.Add(Mathf.Lerp(0.009f, 0.004f, j / 3f));
                    x += s * rng.Range(0.04f, 0.06f) * W; z += rng.Range(-0.04f, 0.04f);
                }
                seams.Tube(cp, cr, 4, (t, a) => Color.white, false, true);
            }
            b.Part(b.Body, "ShellSeams", seams, FireCreatureParts.Glow("magma_beetle_seams", FireCreatureParts.H("#FFB04A"), FireCreatureParts.H("#FF6A1A") * 2.2f), false);
            // Three bigger fire crystals poking out of the shell.
            var crystals = new MeshBuilder();
            Vector3[] spots = { new Vector3(0.08f, 0, 0.02f), new Vector3(-0.09f, 0, -0.08f), new Vector3(0.02f, 0, -0.17f) };
            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 p = OnShell(spots[i].x * W, spots[i].z * L, -0.03f);
                crystals.Matrix = Matrix4x4.TRS(p, Quaternion.Euler(-15f + i * 10f, i * 40f, (i - 1) * 18f), Vector3.one);
                crystals.Cone(Vector3.zero, 0.04f, 0.17f + i * 0.02f, 5, b.Accent, b.Glow.Lighten(0.4f));
                crystals.ResetMatrix();
            }
            crystals.FlatShade();
            b.Part(b.Body, "BigCrystals", crystals, MaterialLibrary.Toon("creature_magma_beetle_crystals", new MaterialLibrary.ToonOptions { Color = Color.white, Emission = b.Glow * 0.7f, Outline = 0.7f, Rim = new Color(1, 1, 1, 0.5f) }));
            b.EyeSize *= 1.2f;
        }
    }

    /// <summary>[PROPOSED] Molten Warden: lava veins across a basalt body, a glowing magma heart and boulder shoulders.</summary>
    [CreatureModel("molten_warden")]
    [UnityEngine.Scripting.Preserve]
    public class MoltenWardenModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float W = b.Look.bodyWidth, Lg = b.Look.legLength;
            float hipY = 0.32f * Lg, ty = hipY + 0.3f;
            // Rocky boulders on the shoulders (sculpted), and craggy rocks on the back and arms (rigid parts: the
            // sculpt's cost grows with every primitive, so small decorations stay out of it).
            var rocks = new Rng(31);
            var back = new MeshBuilder();
            Color rockA = b.Secondary.Lighten(0.08f), rockB = b.Secondary.Darken(0.1f);
            Func<Vector3, float> lumpy = d => 1f + (Noise.Fbm3(d * 2f + Vector3.one * 3f, 2, 3) - 0.5f) * 0.4f;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Ellipsoid(new Vector3(0.36f * W * s, ty + 0.3f, -0.03f), new Vector3(0.13f, 0.1f, 0.12f) * W, b.Body, b.Secondary, 0.03f, 0.2f);
                for (int k = 0; k < 4; k++)
                    back.Ellipsoid(new Vector3(rocks.Range(0.05f, 0.3f) * W * s, ty + rocks.Range(-0.1f, 0.28f), -0.19f), Vector3.one * rocks.Range(0.045f, 0.075f) * W, 3, 5,
                        d => Color.Lerp(rockB, rockA, d.y * 0.5f + 0.5f), lumpy);
            }
            back.FlatShade();
            b.Part(b.Body, "BackRocks", back, MaterialLibrary.VertexToon(0.9f));
            for (int i = 0; i < b.Arms.Count; i++)
            {
                float s = i == 0 ? 1f : -1f;
                var ar = new MeshBuilder();
                ar.Ellipsoid(new Vector3(0.5f * W * s, ty - 0.1f, -0.05f), new Vector3(0.06f, 0.05f, 0.06f) * W, 3, 5, d => Color.Lerp(rockB, rockA, d.y * 0.5f + 0.5f), lumpy);
                ar.FlatShade();
                b.Part(b.Arms[i], "ArmRock", ar, MaterialLibrary.VertexToon(0.9f));
            }
            // Lava veins over the chest and belly, all branching out from a glowing heart.
            Vector3 chestC = new Vector3(0, ty + 0.16f, -0.01f), chestR = new Vector3(0.35f * W, 0.17f, 0.21f);
            Vector3 bellyC = new Vector3(0, ty - 0.02f, 0.03f), bellyR = new Vector3(0.27f * W, 0.23f, 0.21f);
            Vector3 Front(float x, float y)
            {
                Vector3 a = FireCreatureParts.FrontOf(chestC, chestR, x, y, 0.012f), c = FireCreatureParts.FrontOf(bellyC, bellyR, x, y, 0.012f);
                return a.z > c.z ? a : c;
            }
            var veins = new MeshBuilder();
            Vector3 heart = Front(0, ty + 0.08f);
            var rng = new Rng(29);
            // Fine, wandering cracks (not a star): each starts near the heart and zig-zags outwards.
            for (int k = 0; k < 6; k++)
            {
                float ang = k / 6f * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                float x = Mathf.Cos(ang) * 0.05f, y = ty + 0.08f + Mathf.Sin(ang) * 0.05f;
                var pts = new List<Vector3> { Front(x, y) }; var rad = new List<float> { 0.009f };
                for (int j = 1; j <= 6; j++)
                {
                    float a = ang + rng.Range(-0.7f, 0.7f);
                    x += Mathf.Cos(a) * 0.04f * W; y += Mathf.Sin(a) * 0.035f;
                    x = Mathf.Clamp(x, -0.3f * W, 0.3f * W); y = Mathf.Clamp(y, ty - 0.2f, ty + 0.3f);
                    pts.Add(Front(x, y)); rad.Add(Mathf.Lerp(0.008f, 0.003f, j / 6f));
                }
                veins.Tube(pts, rad, 4, (t, a) => Color.white, false, true);
            }
            veins.Ellipsoid(heart, new Vector3(0.05f, 0.055f, 0.018f), 6, 8, _ => Color.white);
            var lavaMat = FireCreatureParts.Glow("molten_warden_veins", FireCreatureParts.H("#FFB04A"), FireCreatureParts.H("#FF6A1A") * 2.4f);
            b.Part(b.Body, "LavaVeins", veins, lavaMat, false);
            // A little crown of flames on its head.
            var crown = new MeshBuilder();
            Vector3 hp = b.HeadPos;
            float hr = b.HeadRadius;
            for (int k = -1; k <= 1; k++)
                FireCreatureParts.Flame(crown, hp + new Vector3(k * 0.45f, 0.85f - Mathf.Abs(k) * 0.12f, -0.15f) * hr, (k == 0 ? 0.2f : 0.15f) * hr, Quaternion.Euler(-10f, 0, -k * 18f));
            b.Part(b.Head, "FlameCrown", crown, FireCreatureParts.Glow("molten_warden_crown", FireCreatureParts.H("#FFD27A"), FireCreatureParts.H("#FF7A20") * 2f), false);

            // Glowing cracks down each forearm.
            for (int i = 0; i < b.Arms.Count; i++)
            {
                float s = i == 0 ? 1f : -1f;
                Vector3 elbow = new Vector3(0.47f * W * s, ty - 0.05f, 0.03f), wrist = new Vector3(0.5f * W * s, ty - 0.26f, 0.1f);
                Vector3 outward = new Vector3(0.06f * W * s, 0, 0.02f);
                var arm = new MeshBuilder();
                arm.Tube(new List<Vector3> { elbow + outward, Vector3.Lerp(elbow, wrist, 0.5f) + outward * 1.08f + new Vector3(0, 0, 0.02f), wrist + outward * 1.05f },
                    new List<float> { 0.012f, 0.015f, 0.008f }, 4, (t, a) => Color.white, true, true);
                b.Part(b.Arms[i], "ArmVein", arm, lavaMat, false);
            }
        }
    }
}
