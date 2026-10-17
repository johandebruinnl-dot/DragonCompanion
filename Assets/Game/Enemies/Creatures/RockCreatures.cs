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

    /// <summary>[PROPOSED] Crystal Golem: boulder shoulders with glowing amber crystal clusters, and a crystal on its head.</summary>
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
            var mat = RockCreatureParts.CrystalGlow(b.Glow);
            Color baseC = b.Accent.Darken(0.15f), tip = b.Glow.Lighten(0.5f);
            Vector3 bp = b.BonePos(b.Body);
            Color rock = b.Secondary.Darken(0.05f);
            for (int i = 0; i < b.Arms.Count; i++)
            {
                int arm = b.Arms[i];
                Vector3 sh = b.BonePos(arm);
                float side = Mathf.Sign(sh.x);
                // Rough rock chunks on the shoulder and the forearm.
                var chunks = new MeshBuilder();
                RockCreatureParts.Chunk(chunks, sh + new Vector3(0.02f * side, 0.08f, -0.01f), new Vector3(0.15f, 0.1f, 0.14f) * W, rock, 31 + i);
                RockCreatureParts.Chunk(chunks, new Vector3(0.49f * W * side, bp.y - 0.08f, 0.05f), new Vector3(0.085f, 0.1f, 0.085f) * W, rock, 41 + i);
                chunks.FlatShade();
                b.Part(arm, "RockChunks" + i, chunks, MaterialLibrary.VertexToon(0.9f));
                Vector3 at = sh + new Vector3(0.03f * side, 0.15f, -0.03f);
                GhostlessGlow(b, arm, "shoulder_crystals_" + i, at, new Vector3(0.4f * side, 1f, -0.2f), 0.2f, mat, baseC, tip, 11 + i);
            }
            var back = new MeshBuilder();
            RockCreatureParts.Chunk(back, bp + new Vector3(0, 0.3f, -0.15f), new Vector3(0.13f, 0.1f, 0.09f), rock, 51);
            for (int s = -1; s <= 1; s += 2)
                RockCreatureParts.Chunk(back, bp + new Vector3(0.17f * W * s, 0.22f, -0.13f), new Vector3(0.1f, 0.09f, 0.08f), rock, 53 + s);
            back.FlatShade();
            b.Part(b.Body, "BackRocks", back, MaterialLibrary.VertexToon(0.9f));
            for (int i = 0; i < b.Legs.Count; i++)
            {
                Vector3 hip = b.BonePos(b.Legs[i]);
                var knee = new MeshBuilder();
                RockCreatureParts.Chunk(knee, new Vector3(hip.x * 1.1f, hip.y * 0.5f, 0.1f), new Vector3(0.075f, 0.07f, 0.055f) * W, rock, 57 + i);
                knee.FlatShade();
                b.Part(b.Legs[i], "KneeRock" + i, knee, MaterialLibrary.VertexToon(0.9f));
            }
            GhostlessGlow(b, b.Head, "head_crystal", hp + new Vector3(0, 0.13f, -0.03f) * Hs, Vector3.up, 0.12f, mat, baseC, tip, 5);
            // A little sprout of tough grass on its head.
            var tuft = new MeshBuilder();
            var rng = new Rng(3);
            for (int i = 0; i < 4; i++)
                PropFactory.AddGrassTuft(tuft, hp + new Vector3(rng.Range(-0.05f, 0.05f), 0.13f, rng.Range(-0.09f, -0.03f)) * Hs, rng, ColorUtil.Hex("#6F8A3E"), ColorUtil.Hex("#C8D27A"), 0.3f);
            b.Part(b.Head, "Tuft", tuft, MaterialLibrary.Toon("rock_creature_tuft", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Wind = 1f, DoubleSided = true }), false);
        }

        static void GhostlessGlow(CreatureBuilder b, int bone, string key, Vector3 at, Vector3 up, float h, Material mat, Color baseC, Color tip, int seed)
            => RockCreatureParts.GlowLater(b, bone, key, () => RockCreatureParts.Crystals(at, up, h, 4, baseC, tip, seed), mat);
    }

    /// <summary>
    /// [PROPOSED] Mountain Colossus: sandstone peaks rising from its back with glowing amber crystals, boulder
    /// pauldrons, warm strata bands and a tiny tree on one shoulder. Its rock-armour phase shows as plates that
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
            // Warm strata bands across the body.
            for (int k = 0; k < 3; k++)
                m.PaintEllipsoid(bp + new Vector3(0, -0.08f + k * 0.11f, 0.02f), new Vector3(0.5f, 0.022f, 0.4f), b.Primary.Lighten(0.18f), 0.35f);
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
            // Boulder pauldrons and forearm rocks; a tiny pine and grass on the left shoulder.
            for (int i = 0; i < b.Arms.Count; i++)
            {
                int arm = b.Arms[i];
                Vector3 sh = b.BonePos(arm);
                float side = Mathf.Sign(sh.x);
                var chunks = new MeshBuilder();
                RockCreatureParts.Chunk(chunks, sh + new Vector3(0.02f * side, 0.07f, 0f), new Vector3(0.17f, 0.11f, 0.16f) * W, rock, 61 + i);
                RockCreatureParts.Chunk(chunks, new Vector3(0.49f * W * side, bp.y - 0.1f, 0.06f), new Vector3(0.09f, 0.11f, 0.09f) * W, rock, 71 + i);
                chunks.FlatShade();
                b.Part(arm, "Pauldron" + i, chunks, MaterialLibrary.VertexToon(0.9f));
                if (sh.x > 0)
                {
                    var tree = new MeshBuilder();
                    Vector3 root = sh + new Vector3(0.02f, 0.15f, -0.03f) * W;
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
            Slab(bp + new Vector3(0, 0.05f, 0.24f), new Vector3(0.42f * W, 0.36f, 0.08f), new Vector3(-8f, 0, 0));
            Slab(bp + new Vector3(0, 0.12f, -0.22f), new Vector3(0.48f * W, 0.32f, 0.08f), new Vector3(10f, 0, 0));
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
