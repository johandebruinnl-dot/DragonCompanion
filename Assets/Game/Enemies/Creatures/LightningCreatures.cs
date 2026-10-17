using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Shared bits for the Lightning Isle creatures: zig-zag bolts, crystals, whiskers and little crackles.</summary>
    static class LightningCreatureParts
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static Mesh Cached(string key, System.Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh("lightc_" + key);
            Meshes[key] = m;
            return m;
        }

        public static Material Crystal => MaterialLibrary.Toon("lightc_crystal", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Emission = ColorUtil.Hex("#FFD84A") * 0.6f, Outline = 0.7f, Rim = new Color(1f, 1f, 0.85f, 0.6f), Spec = new Color(1f, 1f, 1f, 0.5f)
        });

        public static Material Bolt => MaterialLibrary.Emissive("lightc_bolt", ColorUtil.Hex("#FFF6B0"), ColorUtil.Hex("#FFD23F") * 1.5f, 0.6f);
        public static Material Whisker => MaterialLibrary.VertexToon(0f);

        /// <summary>A zig-zag lightning bolt sculpted onto a bone (tail tips, crests).</summary>
        public static void ZigZag(SdfModel m, int bone, Vector3 start, Vector3 dir, Vector3 side, float len, float r, Color c, int segs = 3)
        {
            Vector3 p = start;
            for (int i = 0; i < segs; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f;
                Vector3 q = p + dir * (len / segs) + side * s * len * 0.28f;
                float r0 = Mathf.Lerp(r, r * 0.45f, i / (float)segs), r1 = Mathf.Lerp(r, r * 0.45f, (i + 1f) / segs);
                m.Cone(p, q, r0, i == segs - 1 ? 0.004f : r1, bone, c, 0.006f, 1f);
                p = q;
            }
        }

        /// <summary>A crystal shard mesh pointing along +Y (pivot at its base).</summary>
        public static Mesh Shard(float h, float r) => Cached($"shard_{h:0.00}_{r:0.00}", () =>
        {
            var mb = new MeshBuilder();
            mb.Lathe(new List<Vector2> { new Vector2(r * 0.7f, -h * 0.1f), new Vector2(r, h * 0.2f), new Vector2(r * 0.85f, h * 0.78f), new Vector2(0.001f, h) }, 6,
                (t, u) => Color.Lerp(ColorUtil.Hex("#F2B830"), ColorUtil.Hex("#FFF8C8"), t));
            mb.FlatShade();
            return mb;
        });

        public static GameObject Attach(CreatureBuilder b, Transform[] bones, int bone, string name, Vector3 modelPos, Quaternion rot, Mesh mesh, Material mat, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bones[bone], false);
            go.transform.localPosition = modelPos - b.BonePos(bone);
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Thin dark whiskers either side of a snout (built in model space).</summary>
        public static MeshBuilder Whiskers(Vector3 snout, float span, float spread)
        {
            var mb = new MeshBuilder();
            Color c = ColorUtil.Hex("#3A2A5A");
            for (int s = -1; s <= 1; s += 2)
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 a = snout + new Vector3(s * spread, k * spread * 0.35f, 0);
                    Vector3 b = a + new Vector3(s * span, k * span * 0.25f + span * 0.08f, -span * 0.25f);
                    mb.Tube(new List<Vector3> { a, b }, new List<float> { 0.005f, 0.002f }, 3, (t, u) => c, false, false);
                }
            return mb;
        }

        public static Material Cloud => MaterialLibrary.Toon("lightc_cloud", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.7f, Paint = 0.3f, RampSmooth = 0.3f, OutlineTint = 0.5f, Rim = new Color(1f, 0.95f, 1f, 0.45f), Spec = new Color(1, 1, 1, 0.08f), Translucency = 0.2f
        });

        /// <summary>A rigid cluster of soft puffs (centre, radius, colour) as one mesh.</summary>
        public static MeshBuilder Puffs(IList<(Vector3 c, float r, Color col)> puffs)
        {
            var mb = new MeshBuilder();
            foreach (var (c, r, col) in puffs)
                mb.Ellipsoid(c, Vector3.one * r, 7, 10, d => Color.Lerp(col.Darken(0.12f), col.Lighten(0.08f), d.y * 0.5f + 0.5f));
            return mb;
        }

        /// <summary>Adds the little crackle component to a bone.</summary>
        public static void Crackle(Transform at, Vector3 localPos, float every, float length)
        {
            var go = new GameObject("Crackle");
            go.transform.SetParent(at, false);
            go.transform.localPosition = localPos;
            var c = go.AddComponent<LightningCreatureCrackle>();
            c.Every = every;
            c.Length = length;
        }
    }

    /// <summary>Tiny arcs that crackle off a creature now and then (presentation only).</summary>
    public class LightningCreatureCrackle : MonoBehaviour
    {
        public float Every = 2f, Length = 0.3f;
        float _t;
        void Start() => _t = Random.Range(0.2f, Every);
        void Update()
        {
            _t -= Time.deltaTime;
            if (_t > 0f) return;
            _t = Every * Random.Range(0.6f, 1.4f);
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 35f * 35f) return;
            VfxFactory.LightningArcs(transform.position, 2, Length * transform.lossyScale.x, ColorUtil.Hex("#FFF6A0"));
        }
    }

    /// <summary>[PROPOSED] Spark Cat: a zig-zag tail tip, fluffy cheeks, ear tufts, whiskers and a little crackle.</summary>
    [CreatureModel("spark_cat")]
    [UnityEngine.Scripting.Preserve]
    public class SparkCatModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b) => ThunderCat.Customize(b, false);
    }

    /// <summary>[PROPOSED] Tempest Sovereign: the Spark Cats' thunder-lion guardian with a cloud mane and a crystal crown.</summary>
    [CreatureModel("tempest_sovereign")]
    [UnityEngine.Scripting.Preserve]
    public class TempestSovereignModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b) => ThunderCat.Customize(b, true);
    }

    static class ThunderCat
    {
        public static void Customize(CreatureBuilder b, bool sovereign)
        {
            var m = b.Sdf;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            float hr = b.HeadRadius, Hs = b.Look.headSize;
            Color pale = ColorUtil.Hex("#FFF6B0");
            // Zig-zag tip on the tail.
            if (b.Tail.Count > 0)
            {
                int t = b.Tail[b.Tail.Count - 1];
                Vector3 tip = b.BonePos(t) + new Vector3(0, 0.05f, -0.11f) * b.Look.tailLength;
                LightningCreatureParts.ZigZag(m, t, tip, new Vector3(0, 0.75f, -0.66f).normalized, Vector3.right, sovereign ? 0.22f : 0.2f, sovereign ? 0.035f : 0.03f, pale, 3);
            }
            // Fluffy cheeks.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 ch = hp + new Vector3(0.78f * s, -0.32f, 0.25f) * hr;
                m.Ellipsoid(ch, new Vector3(0.36f, 0.3f, 0.3f) * hr, b.Head, b.Belly, 0.03f, 1f);
                m.Cone(ch + new Vector3(0.2f * s, -0.05f, 0) * hr, ch + new Vector3(0.62f * s, -0.22f, -0.05f) * hr, 0.16f * hr, 0.02f, b.Head, b.Belly, 0.02f, 1f);
            }
            // Ear tufts (zig-zag tips) and pale inner ears.
            if (!sovereign)
                for (int i = 0; i < b.Ears.Count; i++)
                {
                    int ear = b.Ears[i];
                    float s = i == 0 ? -1f : 1f;
                    Vector3 e0 = b.BonePos(ear);
                    Vector3 tip = e0 + new Vector3(0.035f * s, 0.12f, -0.02f) * Hs * b.Look.earSize;
                    m.Cone(tip - new Vector3(0, 0.01f, 0), tip + new Vector3(0.02f * s, 0.06f, -0.01f) * Hs, 0.012f, 0.003f, ear, b.Secondary, 0.006f, 1f);
                    m.PaintEllipsoid(Vector3.Lerp(e0, tip, 0.5f) + new Vector3(0, 0, 0.02f), new Vector3(0.022f, 0.045f, 0.02f) * Hs, ColorUtil.Hex("#FFB8D0"), 0.3f);
                }
            // Stripes on the face too.
            m.PaintEllipsoid(hp + new Vector3(0, 0.75f, 0.35f) * hr, new Vector3(0.12f, 0.3f, 0.3f) * hr, b.Secondary, 0.25f);
            m.PaintEllipsoid(hp + new Vector3(0.45f, 0.62f, 0.3f) * hr, new Vector3(0.1f, 0.22f, 0.3f) * hr, b.Secondary, 0.25f, true);

            if (sovereign)
            {
                // A big puffy cloud mane framing the face like a lion's (rigid rings on the head, built below) and a few
                // sculpted puffs that blend it into the neck.
                Vector3 nk = Vector3.Lerp(bp, hp, 0.55f);
                for (int i = 0; i < 5; i++)
                {
                    float a = (i / 4f - 0.5f) * 3.0f;
                    Vector3 c = nk + new Vector3(Mathf.Sin(a) * 0.15f, 0.08f + Mathf.Cos(a) * 0.12f, -0.06f);
                    m.Ellipsoid(c, Vector3.one * 0.1f, b.Body, i % 2 == 0 ? b.Secondary.Lighten(0.2f) : b.Secondary, 0.05f, 1f);
                }
                // Chin tuft.
                m.Ellipsoid(hp + new Vector3(0, -0.9f, 0.45f) * hr, new Vector3(0.35f, 0.3f, 0.3f) * hr, b.Head, b.Secondary.Lighten(0.2f), 0.04f, 1f);
            }

            if (sovereign)
            {
                var puffs = new List<(Vector3, float, Color)>();
                Color lav = ColorUtil.Hex("#B4A2F2"), lavPale = ColorUtil.Hex("#E6DEFF"), deep = ColorUtil.Hex("#8C76E0");
                for (int i = 0; i < 10; i++)
                {
                    float a = i / 10f * Mathf.PI * 2f;
                    puffs.Add((hp + new Vector3(Mathf.Cos(a) * 1.18f, Mathf.Sin(a) * 1.06f + 0.05f, -0.6f) * hr, (i % 2 == 0 ? 0.66f : 0.58f) * hr, i % 2 == 0 ? lav : lavPale));
                }
                for (int i = 0; i < 7; i++)
                {
                    float a = (i + 0.5f) / 7f * Mathf.PI * 2f;
                    puffs.Add((hp + new Vector3(Mathf.Cos(a) * 1.3f, Mathf.Sin(a) * 1.15f, -1.05f) * hr, 0.6f * hr, deep));
                }
                var mane = LightningCreatureParts.Puffs(puffs);
                b.Part(b.Head, "Mane", mane, LightningCreatureParts.Cloud);
            }
            Vector3 snout = hp + new Vector3(0, -0.04f, 0.13f) * (hr / 0.14f) * 1.0f;
            b.AfterBuild.Add((rig, bones) =>
            {
                var wh = LightningCreatureParts.Cached(sovereign ? "whiskers_big" : "whiskers", () => LightningCreatureParts.Whiskers(Vector3.zero, sovereign ? 0.12f : 0.1f, 0.03f));
                LightningCreatureParts.Attach(b, bones, b.Head, "Whiskers", snout, Quaternion.identity, wh, LightningCreatureParts.Whisker, false);
                if (sovereign)
                {
                    // Crystal crown: five glowing shards round the top of the head.
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i / 4f - 0.5f) * 2.0f;
                        Vector3 p = hp + new Vector3(Mathf.Sin(a) * 0.72f, 1.02f + Mathf.Cos(a) * 0.12f, -0.3f + Mathf.Cos(a) * 0.1f) * hr;
                        float h = (i == 2 ? 0.95f : 0.65f) * hr;
                        LightningCreatureParts.Attach(b, bones, b.Head, "CrownShard" + i, p, Quaternion.Euler(-10f, 0, -a * 22f), LightningCreatureParts.Shard(h, h * 0.24f), LightningCreatureParts.Crystal);
                    }
                    LightningCreatureParts.Crackle(bones[b.Head], hp + new Vector3(0, 1.4f, 0) * hr - b.BonePos(b.Head), 0.9f, 0.45f);
                    LightningCreatureParts.Crackle(bones[b.Body], new Vector3(0, 0.2f, -0.1f), 1.4f, 0.4f);
                }
                else
                {
                    int t = b.Tail.Count > 0 ? b.Tail[b.Tail.Count - 1] : b.Body;
                    LightningCreatureParts.Crackle(bones[t], new Vector3(0, 0.12f, -0.12f), 2.6f, 0.25f);
                }
            });
        }
    }

    /// <summary>[PROPOSED] Thunder Hawk Chick: a zig-zag crest, fluffy cheeks, a little tail fan and the odd spark.</summary>
    [CreatureModel("thunder_hawk_chick")]
    [UnityEngine.Scripting.Preserve]
    public class ThunderHawkChickModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            float hr = b.HeadRadius;
            Color pale = ColorUtil.Hex("#FFF6B0");
            // Three zig-zag crest feathers.
            for (int k = -1; k <= 1; k++)
            {
                Vector3 start = hp + new Vector3(k * 0.28f, 0.82f, -0.1f - Mathf.Abs(k) * 0.12f) * hr;
                Vector3 dir = new Vector3(k * 0.25f, 1f, -0.45f).normalized;
                LightningCreatureParts.ZigZag(m, b.Head, start, dir, Vector3.right, (k == 0 ? 0.85f : 0.62f) * hr, 0.13f * hr, k == 0 ? pale : b.Secondary.Lighten(0.2f), 3);
            }
            // Fluffy cheeks and a downy chest tuft.
            for (int s = -1; s <= 1; s += 2)
                m.Ellipsoid(hp + new Vector3(0.62f * s, -0.38f, 0.2f) * hr, new Vector3(0.32f, 0.28f, 0.28f) * hr, b.Head, b.Belly, 0.04f, 1f);
            m.Ellipsoid(bp + new Vector3(0, 0.06f, 0.16f), new Vector3(0.08f, 0.07f, 0.05f), b.Body, b.Belly, 0.04f, 1f);
            // Orange feet stand out.
            foreach (int leg in b.Legs) m.PaintEllipsoid(b.BonePos(leg) + new Vector3(0, -0.06f, 0.02f), new Vector3(0.04f, 0.05f, 0.04f), b.Accent, 0.3f);
            Vector3 tailRoot = bp + new Vector3(0, 0.02f, -0.19f);
            b.AfterBuild.Add((rig, bones) =>
            {
                var fan = LightningCreatureParts.Cached("chick_tail", () =>
                {
                    var mb = new MeshBuilder();
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 dir = new Vector3(i * 0.45f, 0.35f, -1f).normalized;
                        mb.Matrix = Matrix4x4.TRS(dir * 0.08f, Quaternion.LookRotation(dir, Vector3.up), Vector3.one);
                        mb.Ellipsoid(Vector3.zero, new Vector3(0.035f, 0.01f, 0.09f), 3, 6, d => i == 0 ? ColorUtil.Hex("#FFF6B0") : ColorUtil.Hex("#7E8CE8"));
                        mb.ResetMatrix();
                    }
                    return mb;
                });
                LightningCreatureParts.Attach(b, bones, b.Body, "TailFan", tailRoot, Quaternion.identity, fan, MaterialLibrary.Toon("creature_wing_feather", new MaterialLibrary.ToonOptions
                {
                    Color = Color.white, Outline = 0.8f, Paint = 0.5f, Translucency = 0.1f, DoubleSided = true, Rim = new Color(1f, 0.95f, 0.85f, 0.25f)
                }));
                LightningCreatureParts.Crackle(bones[b.Head], hp + new Vector3(0, 1.3f, -0.2f) * hr - b.BonePos(b.Head), 3f, 0.22f);
            });
        }
    }

    /// <summary>[PROPOSED] Storm Elemental: a puffy storm cloud with cloud shoulders, cloud "hair", crystals on its
    /// back and a glowing bolt on its chest.</summary>
    [CreatureModel("storm_elemental")]
    [UnityEngine.Scripting.Preserve]
    public class StormElementalModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            float W = b.Look.bodyWidth;
            Vector3 bp = b.BonePos(b.Body), hp = b.HeadPos;
            float hr = b.HeadRadius, ty = bp.y;
            Color cloud = ColorUtil.Hex("#F4F6FF"), cloudShade = ColorUtil.Hex("#C4CCF6");
            var rng = new Rng(41);
            // Cloud fists instead of the Brute's fingers (keeps the sculpt light).
            b.Sdf.Prims.RemoveAll(q => q.Kind == SdfModel.Kind.RoundCone && b.Arms.Contains(q.Bone) && q.Ra < 0.04f * W);
            var puffs = new List<(Vector3, float, Color)>();
            for (int s = -1; s <= 1; s += 2)
            {
                int arm = b.Arms.Count > (s > 0 ? 1 : 0) ? b.Arms[s > 0 ? 1 : 0] : b.Body;
                // One sculpted shoulder cloud blends into the body; two rigid puffs ride on top of it.
                m.Ellipsoid(new Vector3(0.36f * W * s, ty + 0.31f, -0.04f), Vector3.one * 0.15f * W, arm, cloud, 0.04f, 1f);
                var sp = new List<(Vector3, float, Color)>
                {
                    (new Vector3(0.45f * W * s, ty + 0.27f, 0.05f), 0.11f * W, cloudShade),
                    (new Vector3(0.3f * W * s, ty + 0.38f, -0.1f), 0.1f * W, cloud),
                };
                b.Part(arm, s > 0 ? "ShoulderCloudL" : "ShoulderCloudR", LightningCreatureParts.Puffs(sp), LightningCreatureParts.Cloud);
                m.Ellipsoid(new Vector3(0.5f * W * s, ty - 0.33f, 0.13f), Vector3.one * 0.11f * W, arm, cloud, 0.05f, 1f);
            }
            // Cloud "hair" on the head.
            for (int k = 0; k < 3; k++)
            {
                float a = (k / 2f - 0.5f) * 2.0f;
                m.Ellipsoid(hp + new Vector3(Mathf.Sin(a) * 0.6f, 0.82f + Mathf.Cos(a) * 0.15f, -0.15f + Mathf.Cos(a) * 0.1f) * hr, Vector3.one * (k == 1 ? 0.55f : 0.46f) * hr, b.Head, k % 2 == 0 ? cloudShade : cloud, 0.05f, 1f);
            }
            // A ring of little clouds round the hips (it floats on them).
            for (int k = 0; k < 7; k++)
            {
                float a = k / 7f * Mathf.PI * 2f;
                puffs.Add((new Vector3(Mathf.Cos(a) * 0.27f * W, 0.36f * b.Look.legLength, Mathf.Sin(a) * 0.2f), rng.Range(0.1f, 0.13f), k % 2 == 0 ? cloud : cloudShade));
            }
            b.Part(b.Body, "HipClouds", LightningCreatureParts.Puffs(puffs), LightningCreatureParts.Cloud);
            Vector3 chest = new Vector3(0, ty + 0.02f, 0.235f);
            b.AfterBuild.Add((rig, bones) =>
            {
                var bolt = LightningCreatureParts.Cached("chest_bolt", () =>
                {
                    var mb = new MeshBuilder();
                    // A flat zig-zag bolt (front-facing, +Z).
                    Vector3[] p = { new Vector3(0.03f, 0.1f, 0), new Vector3(-0.04f, 0.01f, 0), new Vector3(0.02f, 0.0f, 0), new Vector3(-0.03f, -0.1f, 0) };
                    for (int i = 0; i < p.Length - 1; i++)
                    {
                        Vector3 a = p[i], c = p[i + 1];
                        Vector3 n = Vector3.Cross((c - a).normalized, Vector3.forward) * 0.018f;
                        mb.Quad(a - n, c - n, c + n, a + n, Color.white, true);
                    }
                    return mb;
                });
                LightningCreatureParts.Attach(b, bones, b.Body, "ChestBolt", chest + new Vector3(0, 0, 0.012f), Quaternion.identity, bolt, LightningCreatureParts.Bolt, false);
                // Crystals poking out of the back and shoulders.
                var r2 = new Rng(43);
                for (int i = 0; i < 5; i++)
                {
                    float x = (i - 2) * 0.09f * W;
                    Vector3 p = new Vector3(x, ty + 0.27f - Mathf.Abs(i - 2) * 0.04f, -0.16f);
                    float h = (i == 2 ? 0.24f : r2.Range(0.13f, 0.19f));
                    LightningCreatureParts.Attach(b, bones, b.Body, "BackCrystal" + i, p, Quaternion.Euler(-35f + r2.Range(-8f, 8f), 0, -(i - 2) * 16f), LightningCreatureParts.Shard(h, h * 0.25f), LightningCreatureParts.Crystal);
                }
                LightningCreatureParts.Crackle(bones[b.Body], new Vector3(0, 0.42f, -0.2f), 1.8f, 0.3f);
            });
        }
    }
}
