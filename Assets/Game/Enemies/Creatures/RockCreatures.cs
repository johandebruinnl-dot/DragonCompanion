using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Shared bits for the Rock Isle creature customisers.</summary>
    static class RockCreatureParts
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static Mesh Cached(string key, Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh(key);
            Meshes[key] = m;
            return m;
        }

        public static Material CrystalGlow(Color c) => MaterialLibrary.Toon("rock_creature_crystal_" + ColorUtility.ToHtmlStringRGB(c), new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = c * 0.75f, Outline = 0.7f, Rim = new Color(1f, 1f, 1f, 0.5f), Spec = new Color(1, 1, 1, 0.5f)
        });

        /// <summary>
        /// Adds a glowing part once the rig is running. The rig drives _EmissionColor on every renderer it collects
        /// at build time (hurt and telegraph flashes), which would switch an emissive part's own glow off.
        /// </summary>
        public static void GlowLater(CreatureBuilder b, int bone, string key, Func<MeshBuilder> build, Material mat)
        {
            var mesh = Cached(b.Def.id + "_" + key, build);
            Vector3 offset = -b.BonePos(bone);
            b.AfterBuild.Add((rig, bones) =>
            {
                var g = rig.GetComponent<RockLateGlow>();
                if (g == null) g = rig.gameObject.AddComponent<RockLateGlow>();
                g.Parts.Add((bones[bone], mesh, mat, offset));
            });
        }

        /// <summary>A cluster of hexagonal crystal prisms growing from <paramref name="at"/> along <paramref name="up"/> (model space).</summary>
        public static MeshBuilder Crystals(Vector3 at, Vector3 up, float h, int n, Color baseC, Color tip, int seed)
        {
            var mb = new MeshBuilder();
            var rng = new Rng(seed);
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = (up.normalized + new Vector3(rng.Range(-0.5f, 0.5f), 0, rng.Range(-0.5f, 0.5f)) * (i == 0 ? 0.2f : 1f)).normalized;
                float hh = h * (i == 0 ? 1f : rng.Range(0.5f, 0.8f));
                float r = hh * 0.24f;
                Vector3 o = i == 0 ? Vector3.zero : new Vector3(rng.Range(-1f, 1f), 0, rng.Range(-1f, 1f)) * h * 0.18f;
                mb.Matrix = Matrix4x4.TRS(at + o, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one);
                mb.Lathe(new List<Vector2> { new Vector2(r * 0.7f, -0.02f), new Vector2(r, hh * 0.2f), new Vector2(r * 0.9f, hh * 0.75f), new Vector2(0.001f, hh) }, 6, (t, u) => Color.Lerp(baseC, tip, t));
            }
            mb.ResetMatrix();
            mb.FlatShade();
            return mb;
        }

        /// <summary>A rough, flat-shaded rock chunk (rigid parts give golems a crisp, stony silhouette).</summary>
        public static void Chunk(MeshBuilder mb, Vector3 c, Vector3 r, Color col, int seed, Quaternion? rot = null)
        {
            mb.Matrix = Matrix4x4.TRS(c, rot ?? Quaternion.identity, Vector3.one);
            mb.Ellipsoid(Vector3.zero, r, 4, 6, d => Color.Lerp(col.Darken(0.14f), col.Lighten(0.1f), d.y * 0.5f + 0.5f),
                d => 1f + (Noise.Fbm3(d * 1.8f + Vector3.one * seed, 2, seed) - 0.5f) * 0.55f);
            mb.ResetMatrix();
        }

        /// <summary>A banded sandstone peak (rigid, flat shaded) rising from <paramref name="at"/> to <paramref name="tip"/>.</summary>
        public static void Peak(MeshBuilder mb, Vector3 at, Vector3 tip, float r, Color low, Color high, int seed)
        {
            Vector3 axis = tip - at;
            float h = axis.magnitude;
            mb.Matrix = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, axis / h), Vector3.one);
            mb.Lathe(new List<Vector2> { new Vector2(r, -0.04f), new Vector2(r * 0.85f, h * 0.3f), new Vector2(r * 0.5f, h * 0.65f), new Vector2(r * 0.16f, h * 0.92f), new Vector2(0.001f, h) }, 7,
                (t, u) => Color.Lerp(low, high, Mathf.Floor(t * 4f) / 4f + (Mathf.Sin(u * 13f + seed) * 0.04f)),
                (t, u) => 1f + Mathf.Sin(u * 17f + seed * 2.3f + t * 5f) * 0.14f);
            mb.ResetMatrix();
        }

        /// <summary>
        /// Swaps a Brute's three small finger cones per hand for one chunky rock fist. Stone creatures read better
        /// with fists, and the sculpt is much cheaper: tiny parts add a lot of surface for the mesher to colour.
        /// </summary>
        public static void RockFists(CreatureBuilder b)
        {
            float W = b.Look.bodyWidth;
            var palms = new List<SdfModel.Prim>();
            b.Sdf.Prims.RemoveAll(p => b.Arms.Contains(p.Bone) && p.Kind == SdfModel.Kind.RoundCone && p.Ra < 0.04f * W);
            foreach (var p in b.Sdf.Prims)
                if (b.Arms.Contains(p.Bone) && p.Kind == SdfModel.Kind.Ellipsoid && p.Color == b.Secondary && p.A.y < b.BonePos(b.Body).y - 0.2f) palms.Add(p);
            foreach (var p in palms)
            {
                p.A += new Vector3(0, -0.03f, 0.01f);
                p.R = new Vector3(0.12f, 0.12f, 0.12f) * W;
                p.Min = p.A - p.R - Vector3.one * (p.K + 0.01f);
                p.Max = p.A + p.R + Vector3.one * (p.K + 0.01f);
            }
        }

        /// <summary>
        /// A blocky, faceted stone: a low-poly rounded cube (flat shaded by the caller) that is darker underneath and
        /// lighter on its worn top edges. With <paramref name="crack"/> set, a dark jagged crack runs across its front; it
        /// goes into <paramref name="cracks"/>, which must not be flat shaded (the crack's tiny triangles would get
        /// zero normals, and the NaN shading blooms into white blobs).
        /// </summary>
        public static void Block(MeshBuilder mb, Vector3 c, Vector3 half, Color col, int seed, Vector3 euler = default, Color? crack = null, MeshBuilder cracks = null)
        {
            var rng = new Rng(seed);
            Color tint = Color.Lerp(col, col.Lighten(0.14f), rng.Value * 0.6f);
            Vector3 jitter = new Vector3(rng.Range(-6f, 6f), rng.Range(-12f, 12f), rng.Range(-6f, 6f));
            mb.Matrix = Matrix4x4.TRS(c, Quaternion.Euler(euler + jitter), Vector3.one);
            mb.Ellipsoid(Vector3.zero, half, 4, 8, d => Color.Lerp(tint.Darken(0.2f), tint.Lighten(0.16f), Mathf.Clamp01(d.y * 0.7f + 0.5f)),
                d => Mathf.Lerp(1f, 1f / Mathf.Max(0.58f, Mathf.Max(Mathf.Abs(d.x), Mathf.Max(Mathf.Abs(d.y), Mathf.Abs(d.z)))), 0.55f)
                     * (1f + (Noise.Fbm3(d * 2.1f + Vector3.one * seed, 2, seed) - 0.5f) * 0.12f));
            if (crack.HasValue && cracks != null)
            {
                cracks.Matrix = mb.Matrix;
                // Across the front face, standing just proud of the facets so it always shows.
                var pts = new List<Vector3>(); var rad = new List<float>();
                // An irregular, jagged line (uneven steps that flip up and down) with one short branch.
                float x = -0.6f * half.x, y = rng.Range(-0.25f, 0.25f) * half.y;
                pts.Add(new Vector3(x, y, half.z * 1.05f)); rad.Add(Mathf.Min(half.x, half.y) * 0.015f);
                int steps = rng.Range(4, 6);
                for (int j = 1; j <= steps; j++)
                {
                    x += 1.2f * half.x / steps * rng.Range(0.6f, 1.4f);
                    y = Mathf.Clamp(y + (j % 2 == 0 ? 1f : -1f) * rng.Range(0.06f, 0.32f) * half.y, -0.5f * half.y, 0.5f * half.y);
                    pts.Add(new Vector3(Mathf.Min(x, 0.65f * half.x), y, half.z * 1.05f));
                    rad.Add((j == steps ? 0.3f : 1f) * Mathf.Min(half.x, half.y) * 0.045f);
                }
                Color cc = crack.Value;
                cracks.Tube(pts, rad, 4, (t, a) => cc, true, true);
                Vector3 from = pts[pts.Count / 2];
                var branch = new List<Vector3> { from, from + new Vector3(0.12f * half.x, -0.22f * half.y, 0), from + new Vector3(0.18f * half.x, -0.38f * half.y, 0) };
                cracks.Tube(branch, new List<float> { rad[pts.Count / 2] * 0.8f, rad[pts.Count / 2] * 0.6f, rad[pts.Count / 2] * 0.25f }, 4, (t, a) => cc, true, true);
                cracks.ResetMatrix();
            }
            mb.ResetMatrix();
        }

        /// <summary>
        /// Turns a Brute into a stone creature: crisper sculpt joins (less doughy), a flatter head with stone cheeks and
        /// a flat cap, a torso of stacked blocks over dark seams, layered shoulder boulders, angular limb plates, big
        /// faceted fists and feet, and dark cracks across the stones. Darker underneath, lighter worn tops; the face
        /// stays soft and friendly.
        /// </summary>
        public static void StoneBody(CreatureBuilder b, int seed)
        {
            var m = b.Sdf;
            var l = b.Look;
            float W = l.bodyWidth, Hs = l.headSize;
            Vector3 bp = b.BonePos(b.Body), hp = b.HeadPos;
            float ty = bp.y, hipY = ty - 0.3f;
            Color stone = b.Primary, dark = b.Secondary, crack = b.Secondary.Darken(0.55f);
            foreach (var p in m.Prims) if (p.Bone != b.Head) p.K = Mathf.Min(p.K, 0.022f);
            foreach (var p in m.Prims)
                if (p.Bone == b.Head && p.Kind == SdfModel.Kind.Ellipsoid && (p.A - hp).sqrMagnitude < 1e-6f)
                {
                    p.R = new Vector3(p.R.x * 1.08f, p.R.y * 0.86f, p.R.z);
                    p.Min = p.A - p.R - Vector3.one * (p.K + 0.01f);
                    p.Max = p.A + p.R + Vector3.one * (p.K + 0.01f);
                }
            m.PaintEllipsoid(new Vector3(0, hipY - 0.06f, 0), new Vector3(0.5f * W, 0.24f, 0.4f), stone.Darken(0.3f), 0.6f);
            m.PaintEllipsoid(bp + new Vector3(0, 0.3f, 0), new Vector3(0.55f * W, 0.1f, 0.4f), stone.Lighten(0.14f), 0.6f);
            // The torso under the chest blocks is dark, so the gaps between them read as deep seams.
            m.PaintEllipsoid(bp + new Vector3(0, 0.05f, 0.22f), new Vector3(0.3f * W, 0.3f, 0.12f), dark.Darken(0.25f), 0.35f);
            m.PaintEllipsoid(bp + new Vector3(0, 0.08f, -0.22f), new Vector3(0.32f * W, 0.3f, 0.12f), dark.Darken(0.25f), 0.35f);
            var mat = MaterialLibrary.VertexToon(0.9f);
            int k = seed;

            // Torso: a 2 x 2 stack on the chest and belly, three on the back, a belt of small stones.
            var torso = new MeshBuilder();
            var torsoCracks = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                Block(torso, new Vector3(0.13f * W * s, ty + 0.16f, 0.115f), new Vector3(0.125f * W, 0.115f, 0.1f), stone, ++k, new Vector3(-6f, 8f * s, 3f * s), s > 0 ? crack : (Color?)null, torsoCracks);
                Block(torso, new Vector3(0.115f * W * s, ty - 0.07f, 0.16f), new Vector3(0.11f * W, 0.105f, 0.09f), stone, ++k, new Vector3(4f, -6f * s, 0), s < 0 ? crack : (Color?)null, torsoCracks);
                Block(torso, new Vector3(0.17f * W * s, ty + 0.2f, -0.13f), new Vector3(0.14f * W, 0.12f, 0.1f), dark, ++k, new Vector3(-8f, 180f + 12f * s, 0), crack, torsoCracks);
                Block(torso, new Vector3(0.29f * W * s, ty + 0.06f, 0.04f), new Vector3(0.08f * W, 0.11f, 0.1f), stone, ++k, new Vector3(0, 90f * s, 0));
            }
            Block(torso, new Vector3(0, ty - 0.03f, -0.15f), new Vector3(0.2f * W, 0.12f, 0.08f), dark, ++k, new Vector3(0, 180f, 0));
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + 0.25f;
                Block(torso, new Vector3(Mathf.Cos(a) * 0.25f * W, hipY + 0.1f, Mathf.Sin(a) * 0.2f), new Vector3(0.075f, 0.06f, 0.065f), dark, ++k, new Vector3(0, 90f - a * Mathf.Rad2Deg, 0));
            }
            torso.FlatShade();
            b.Part(b.Body, "StoneBlocks", torso, mat);
            b.Part(b.Body, "StoneCracks", torsoCracks, MaterialLibrary.VertexToon(0.2f), false);

            // Head: a flat stone cap set back from the eyes, and stone cheeks that square off the silhouette.
            var head = new MeshBuilder();
            Block(head, hp + new Vector3(0, 0.1f, -0.05f) * Hs, new Vector3(0.17f, 0.06f, 0.13f) * Hs, stone, ++k);
            for (int s = -1; s <= 1; s += 2)
                Block(head, hp + new Vector3(0.135f * s, -0.02f, -0.03f) * Hs, new Vector3(0.045f, 0.085f, 0.1f) * Hs, stone, ++k, new Vector3(0, 90f * s, 0));
            head.FlatShade();
            b.Part(b.Head, "StoneHead", head, mat);

            // Arms: a two-layer shoulder boulder, angular plates and a big cracked fist.
            for (int i = 0; i < b.Arms.Count; i++)
            {
                int arm = b.Arms[i];
                Vector3 sh = b.BonePos(arm);
                float s = Mathf.Sign(sh.x);
                Vector3 elbow = new Vector3(0.47f * W * s, ty - 0.05f, 0.03f), wrist = new Vector3(0.5f * W * s, ty - 0.26f, 0.1f);
                var am = new MeshBuilder();
                var amCracks = new MeshBuilder();
                Block(am, sh + new Vector3(0.03f * s, 0.05f, 0f), new Vector3(0.17f, 0.09f, 0.16f) * W, stone, ++k, new Vector3(0, 0, -10f * s), crack, amCracks);
                Block(am, sh + new Vector3(0.0f, 0.15f, -0.02f) * W + new Vector3(0, 0.02f, 0), new Vector3(0.12f, 0.06f, 0.11f) * W, dark, ++k, new Vector3(0, 25f * s, -14f * s));
                Block(am, Vector3.Lerp(sh, elbow, 0.5f) + new Vector3(0.07f * s, 0, 0), new Vector3(0.06f, 0.1f, 0.085f) * W, dark, ++k, new Vector3(0, 90f * s, 0));
                Block(am, Vector3.Lerp(elbow, wrist, 0.5f) + new Vector3(0.06f * s, 0, 0.02f), new Vector3(0.07f, 0.11f, 0.09f) * W, dark, ++k, new Vector3(0, 90f * s, 0), crack, amCracks);
                Block(am, wrist + new Vector3(0.005f * s, -0.09f, 0.04f), new Vector3(0.135f, 0.12f, 0.135f) * W, stone, ++k, default, crack, amCracks);
                am.FlatShade();
                b.Part(arm, "StoneArm" + i, am, mat);
                b.Part(arm, "StoneArmCracks" + i, amCracks, MaterialLibrary.VertexToon(0.2f), false);
            }

            // Legs: thigh and knee plates and a blocky foot.
            for (int i = 0; i < b.Legs.Count; i++)
            {
                Vector3 hip = b.BonePos(b.Legs[i]);
                float s = Mathf.Sign(hip.x);
                var lm = new MeshBuilder();
                var lmCracks = new MeshBuilder();
                Block(lm, new Vector3(hip.x * 1.05f, hipY * 0.75f, 0.09f), new Vector3(0.09f, 0.075f, 0.05f) * W, dark, ++k);
                Block(lm, new Vector3(hip.x * 1.1f, hipY * 0.42f, 0.1f), new Vector3(0.08f, 0.065f, 0.06f) * W, stone, ++k, default, crack, lmCracks);
                Block(lm, new Vector3(0.17f * W * s, 0.075f, 0.06f), new Vector3(0.13f, 0.075f, 0.17f) * W, dark, ++k);
                lm.FlatShade();
                b.Part(b.Legs[i], "StoneLeg" + i, lm, mat);
                b.Part(b.Legs[i], "StoneLegCracks" + i, lmCracks, MaterialLibrary.VertexToon(0.2f), false);
            }
        }

        /// <summary>A small five-petal flower (stem, petals, centre) standing at <paramref name="at"/>.</summary>
        public static MeshBuilder Flower(Vector3 at, float s, Color petal)
        {
            var mb = new MeshBuilder();
            Vector3 top = at + Vector3.up * 0.09f * s;
            mb.Tube(new List<Vector3> { at, at + new Vector3(0.01f, 0.05f, 0) * s, top }, new List<float> { 0.008f * s, 0.007f * s, 0.006f * s }, 4, (t, a) => ColorUtil.Hex("#5E9A36"), false, false);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f;
                mb.Ellipsoid(top + new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)) * 0.032f * s, new Vector3(0.028f, 0.01f, 0.028f) * s, 3, 6, _ => petal);
            }
            mb.Sphere(top + Vector3.up * 0.008f * s, 0.016f * s, ColorUtil.Hex("#FFD23F"), 4, 6);
            mb.Ellipsoid(at + new Vector3(0.025f, 0.02f, 0) * s, new Vector3(0.03f, 0.006f, 0.014f) * s, 3, 5, _ => ColorUtil.Hex("#6FAF3E"));
            return mb;
        }
    }

    /// <summary>Spawns glowing parts after the rig has collected its renderers (see <see cref="RockCreatureParts.GlowLater"/>).</summary>
    [UnityEngine.Scripting.Preserve]
    public class RockLateGlow : MonoBehaviour
    {
        public readonly List<(Transform bone, Mesh mesh, Material mat, Vector3 offset)> Parts = new List<(Transform, Mesh, Material, Vector3)>();

        void Start()
        {
            foreach (var p in Parts)
            {
                if (p.bone == null || p.mesh == null) continue;
                var go = PropFactory.Spawn("Glow", p.mesh, p.mat, p.offset, Quaternion.identity, Vector3.one, p.bone, false);
                go.layer = p.bone.gameObject.layer;
            }
            Destroy(this);
        }
    }

    /// <summary>[PROPOSED] Stone Tortoise: a tall domed shell with pale plates, chunky little legs and a Stoneflower growing on top.</summary>
    [CreatureModel("stone_tortoise")]
    [UnityEngine.Scripting.Preserve]
    public class StoneTortoiseModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            var l = b.Look;
            float W = l.bodyWidth, L = l.bodyLength;
            Vector3 bp = b.BonePos(b.Body);
            Color plate = b.Secondary.Lighten(0.25f);
            m.Ellipsoid(bp + new Vector3(0, 0.16f, -0.01f), new Vector3(0.22f * W, 0.15f, 0.27f * L), b.Body, b.Secondary, 0.05f, 0.5f);
            // Sculpt colours blend between neighbouring shapes, so the shell is painted stone-grey (paint is applied
            // after blending), then the plates and a tan rim go on top and the head keeps its skin colour.
            m.PaintEllipsoid(bp + new Vector3(0, 0.17f, -0.03f), new Vector3(0.31f * W, 0.2f, 0.34f * L), b.Secondary, 0.12f);
            m.PaintEllipsoid(bp + new Vector3(0, 0.0f, -0.01f), new Vector3(0.34f * W, 0.03f, 0.41f * L), b.Accent, 0.3f);
            m.PaintEllipsoid(b.HeadPos, new Vector3(0.16f, 0.15f, 0.16f) * l.headSize, b.Primary, 0.2f);
            for (int i = 0; i < 3; i++)
                m.PaintEllipsoid(bp + new Vector3(0, 0.31f, (i - 1) * 0.14f * L), new Vector3(0.075f, 0.05f, 0.058f), plate, 0.12f);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 2; i++)
                    m.PaintEllipsoid(bp + new Vector3(0.16f * W * s, 0.23f, (i - 0.5f) * 0.18f * L), new Vector3(0.05f, 0.06f, 0.065f), plate, 0.12f);
            var flower = RockCreatureParts.Flower(bp + new Vector3(0.02f, 0.305f, -0.02f), 1.6f, ColorUtil.Hex("#F28FA8"));
            b.Part(b.Body, "Stoneflower", flower, MaterialLibrary.VertexToon(0.6f, 0.6f));
        }
    }

    /// <summary>[PROPOSED] Pebble Armadillo: sandy banded armour (the stripes pattern paints the dark bands), an armoured cap and pebbles on its back.</summary>
    [CreatureModel("pebble_armadillo")]
    [UnityEngine.Scripting.Preserve]
    public class PebbleArmadilloModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float Hs = b.Look.headSize;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            Color armour = b.Accent, band = b.Secondary;
            foreach (var p in m.Prims)
                if (p.Bone == b.Body && (p.Color == band || p.Color == b.Accent)) p.Color = armour;
            // Sculpt colours blend between neighbouring shapes, so the armour is painted on (paint is applied after
            // blending); the head keeps its skin and gets a little armoured cap.
            float W = b.Look.bodyWidth, L = b.Look.bodyLength;
            m.PaintEllipsoid(bp + new Vector3(0, 0.12f, -0.01f), new Vector3(0.3f * W, 0.2f, 0.36f * L), armour, 0.12f);
            m.PaintEllipsoid(hp, new Vector3(0.15f, 0.14f, 0.16f) * Hs, b.Primary, 0.2f);
            m.PaintEllipsoid(hp + new Vector3(0, 0.085f, -0.02f) * Hs, new Vector3(0.11f, 0.045f, 0.1f) * Hs, armour, 0.2f);
            // Bolder bands under the thin "stripes" pattern lines, so the armour reads as banded from above.
            for (int i = 0; i < 5; i++)
                m.PaintEllipsoid(bp + new Vector3(0, 0.14f, Mathf.Lerp(0.22f, -0.25f, i / 4f) * L), new Vector3(0.32f * W, 0.2f, 0.034f), band.Lighten(0.08f), 0.3f);
            // Stripes (painted after this in Secondary) give the dark bands across the armour.
            b.Secondary = band.Darken(0.05f);
            var pebbles = new MeshBuilder();
            var rng = new Rng(7);
            for (int i = 0; i < 3; i++)
                pebbles.Ellipsoid(bp + new Vector3(rng.Range(-0.08f, 0.08f), 0.27f, (i - 1) * 0.12f), new Vector3(0.035f, 0.025f, 0.03f), 3, 6, _ => ColorUtil.Hex(i == 1 ? "#9AA6B4" : "#C4B8A6"));
            pebbles.FlatShade();
            b.Part(b.Body, "Pebbles", pebbles, MaterialLibrary.VertexToon(0.6f));
        }
    }

    /// <summary>[PROPOSED] Crystal Golem: a cracked, blocky stone body with glowing amber crystals on its shoulders and its stone cap.</summary>
    [CreatureModel("crystal_golem")]
    [UnityEngine.Scripting.Preserve]
    public class CrystalGolemModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float W = b.Look.bodyWidth, Hs = b.Look.headSize;
            Vector3 hp = b.HeadPos;
            RockCreatureParts.RockFists(b);
            RockCreatureParts.StoneBody(b, 31);
            var mat = RockCreatureParts.CrystalGlow(b.Glow);
            Color baseC = b.Accent.Darken(0.15f), tip = b.Glow.Lighten(0.5f);
            for (int i = 0; i < b.Arms.Count; i++)
            {
                int arm = b.Arms[i];
                Vector3 sh = b.BonePos(arm);
                float side = Mathf.Sign(sh.x);
                Vector3 at = sh + new Vector3(0.04f * side, 0.08f + 0.1f * W, -0.03f);
                GhostlessGlow(b, arm, "shoulder_crystals_" + i, at, new Vector3(0.4f * side, 1f, -0.2f), 0.2f, mat, baseC, tip, 11 + i);
            }
            GhostlessGlow(b, b.Head, "head_crystal", hp + new Vector3(0.03f, 0.15f, -0.06f) * Hs, Vector3.up, 0.12f, mat, baseC, tip, 5);
            // A little sprout of tough grass on its head.
            var tuft = new MeshBuilder();
            var rng = new Rng(3);
            for (int i = 0; i < 4; i++)
                PropFactory.AddGrassTuft(tuft, hp + new Vector3(rng.Range(-0.1f, -0.03f), 0.155f, rng.Range(-0.1f, 0f)) * Hs, rng, ColorUtil.Hex("#6F8A3E"), ColorUtil.Hex("#C8D27A"), 0.3f);
            b.Part(b.Head, "Tuft", tuft, MaterialLibrary.Toon("rock_creature_tuft", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Wind = 1f, DoubleSided = true }), false);
        }

        static void GhostlessGlow(CreatureBuilder b, int bone, string key, Vector3 at, Vector3 up, float h, Material mat, Color baseC, Color tip, int seed)
            => RockCreatureParts.GlowLater(b, bone, key, () => RockCreatureParts.Crystals(at, up, h, 4, baseC, tip, seed), mat);
    }

    /// <summary>
    /// [PROPOSED] Mountain Colossus: a cracked, blocky stone giant with banded peaks rising from its back (glowing
    /// amber crystals on top), boulder shoulders and fists, and a tiny tree on one shoulder. Its rock-armour phase shows as plates that
    /// snap on while the phase shield holds and crumble off when it breaks (<see cref="ColossusArmour"/>).
    /// </summary>
    [CreatureModel("mountain_colossus")]
    [UnityEngine.Scripting.Preserve]
    public class MountainColossusModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            var l = b.Look;
            float W = l.bodyWidth;
            Vector3 bp = b.BonePos(b.Body);
            Color rock = b.Secondary;
            RockCreatureParts.RockFists(b);
            RockCreatureParts.StoneBody(b, 61);
            // Three banded sandstone peaks rise from its back, tall enough to show above its head, each tipped
            // with glowing amber crystals (rigid, flat-shaded parts read as stone better than smooth sculpt).
            Vector3 back = bp + new Vector3(0, 0.22f, -0.16f);
            Color low = b.Secondary.Darken(0.05f), high = b.Belly.Darken(0.05f);
            var peaks = new MeshBuilder();
            var tips = new List<Vector3> { back + new Vector3(0, 0.66f, -0.12f) };
            RockCreatureParts.Peak(peaks, back, tips[0], 0.2f, low, high, 3);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = back + new Vector3(0.19f * W * s, -0.04f, 0.03f);
                Vector3 t = a + new Vector3(0.09f * s, 0.44f, -0.08f);
                RockCreatureParts.Peak(peaks, a, t, 0.14f, low, high, 5 + s);
                tips.Add(t);
            }
            peaks.FlatShade();
            b.Part(b.Body, "Peaks", peaks, MaterialLibrary.VertexToon(0.9f));
            var mat = RockCreatureParts.CrystalGlow(b.Glow);
            for (int i = 0; i < tips.Count; i++)
            {
                Vector3 at = tips[i] - new Vector3(0, 0.05f, 0);
                RockCreatureParts.GlowLater(b, b.Body, "peak_crystal_" + i, () => RockCreatureParts.Crystals(at, Vector3.up, i == 0 ? 0.15f : 0.1f, 3, b.Accent.Darken(0.1f), b.Glow.Lighten(0.5f), 21 + i), mat);
            }
            // A tiny pine and grass on top of the left shoulder boulder.
            for (int i = 0; i < b.Arms.Count; i++)
            {
                int arm = b.Arms[i];
                Vector3 sh = b.BonePos(arm);
                if (sh.x > 0)
                {
                    var tree = new MeshBuilder();
                    Vector3 root = sh + new Vector3(0.02f, 0.21f * W + 0.02f, -0.02f);
                    tree.Tube(new List<Vector3> { root, root + Vector3.up * 0.05f }, new List<float> { 0.008f, 0.006f }, 4, (t, a) => ColorUtil.Hex("#6A4A34"), false, false);
                    for (int k = 0; k < 3; k++) tree.Cone(root + Vector3.up * (0.03f + k * 0.025f), 0.035f - k * 0.008f, 0.05f, 7, ColorUtil.Hex("#3E6A3A"), ColorUtil.Hex("#8CB45A"));
                    var rng = new Rng(9);
                    for (int k = 0; k < 3; k++)
                        PropFactory.AddGrassTuft(tree, root + new Vector3(rng.Range(-0.04f, 0.04f), -0.005f, rng.Range(-0.04f, 0.04f)), rng, ColorUtil.Hex("#6F8A3E"), ColorUtil.Hex("#C8D27A"), 0.12f);
                    b.Part(arm, "ShoulderPine", tree, MaterialLibrary.VertexToon(0.6f));
                }
            }
            // Rock armour plates, built around the body bone and hidden until the armour phase.
            var plates = new MeshBuilder();
            var glow = new MeshBuilder();
            Color slab = rock.Darken(0.12f), slabHi = rock.Lighten(0.08f);
            void Slab(Vector3 c, Vector3 size, Vector3 euler)
            {
                plates.Matrix = Matrix4x4.TRS(c - bp, Quaternion.Euler(euler), Vector3.one);
                plates.Box(Vector3.zero, size, slab, slabHi);
                plates.ResetMatrix();
                glow.Matrix = Matrix4x4.TRS(c - bp, Quaternion.Euler(euler), Vector3.one);
                glow.Box(new Vector3(0, 0, 0), new Vector3(size.x * 1.04f, 0.018f, size.z * 1.04f), Color.white);
                glow.ResetMatrix();
            }
            Slab(bp + new Vector3(0, 0.05f, 0.26f), new Vector3(0.42f * W, 0.36f, 0.08f), new Vector3(-8f, 0, 0));
            Slab(bp + new Vector3(0, 0.12f, -0.26f), new Vector3(0.48f * W, 0.32f, 0.08f), new Vector3(10f, 0, 0));
            for (int s = -1; s <= 1; s += 2)
            {
                Slab(bp + new Vector3(0.3f * W * s, 0.0f, 0.03f), new Vector3(0.08f, 0.32f, 0.36f), new Vector3(0, 0, -6f * s));
                Slab(bp + new Vector3(0.3f * W * s, 0.24f, 0f), new Vector3(0.22f, 0.07f, 0.26f), new Vector3(0, 0, -22f * s));
            }
            plates.FlatShade();
            var plateMesh = plates.ToMesh(b.Def.id + "_armour");
            var glowMesh = glow.ToMesh(b.Def.id + "_armour_glow");
            var glowMat = MaterialLibrary.Emissive("rock_creature_armour_glow", b.Glow.Lighten(0.3f), b.Glow * 1.5f);
            int body = b.Body;
            b.AfterBuild.Add((rig, bones) =>
            {
                var holder = new GameObject("RockArmour");
                holder.transform.SetParent(bones[body], false);
                holder.SetActive(false);
                PropFactory.Spawn("Plates", plateMesh, MaterialLibrary.VertexToon(0.9f), Vector3.zero, Quaternion.identity, Vector3.one, holder.transform);
                PropFactory.Spawn("Seams", glowMesh, glowMat, Vector3.zero, Quaternion.identity, Vector3.one, holder.transform, false);
                var armour = rig.gameObject.AddComponent<ColossusArmour>();
                armour.Plates = holder;
                armour.Glow = b.Glow;
            });
        }
    }

    /// <summary>
    /// Shows the Mountain Colossus' rock armour while its phase shield holds: plates snap on with a ring of dust,
    /// and crumble off in a burst of pebbles once the shield breaks.
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public class ColossusArmour : MonoBehaviour
    {
        public GameObject Plates;
        public Color Glow = new Color(1f, 0.77f, 0.42f);
        EnemyController _e;
        bool _on;
        float _t = -1f;

        void Start() => _e = GetComponent<EnemyController>();

        void Update()
        {
            if (_e == null || _e.Combatant == null || Plates == null) return;
            bool want = _e.Combatant.ShieldHp > 0 && _e.Current != EnemyController.State.Calmed;
            if (want != _on)
            {
                _on = want;
                _t = 0f;
                Vector3 c = transform.position + Vector3.up * (_e.Rig != null ? _e.Rig.Height * 0.5f : 2f);
                if (want)
                {
                    Plates.SetActive(true);
                    Plates.transform.localScale = Vector3.one * 0.01f;
                    VfxFactory.RingPulse(transform.position, Glow.WithAlpha(0.9f), 3.5f, 0.6f);
                    VfxFactory.Burst(c, Glow, 26, 3f, 0.3f, 0.7f, true);
                }
                else
                {
                    VfxFactory.Burst(c, new Color(0.85f, 0.66f, 0.45f, 1f), 40, 5f, 0.35f, 0.8f, false, 1.5f, 0.5f);
                    VfxFactory.Poof(c, 2f);
                }
            }
            if (_t < 0f) return;
            _t += Time.deltaTime;
            float k = Mathf.Clamp01(_t / 0.35f);
            float s = _on ? Mathf.Sin(k * Mathf.PI * 0.5f) * (1f + Mathf.Sin(k * Mathf.PI) * 0.15f) : 1f - k;
            Plates.transform.localScale = Vector3.one * Mathf.Max(0.01f, s);
            if (k >= 1f)
            {
                _t = -1f;
                if (!_on) Plates.SetActive(false);
                else Plates.transform.localScale = Vector3.one;
            }
        }
    }
}
