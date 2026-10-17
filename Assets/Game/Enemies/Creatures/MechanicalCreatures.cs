using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Shared bits for the Mechanical Isle creatures: cogs, rigid parts and parts that turn.</summary>
    static class MechanicalCreatureParts
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static Mesh Cached(string key, System.Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh("mechc_" + key);
            Meshes[key] = m;
            return m;
        }

        public static Material Brass => MaterialLibrary.Toon("creature_brass", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.8f, Spec = new Color(1f, 0.9f, 0.6f, 0.6f), Rim = new Color(1f, 0.9f, 0.7f, 0.3f) });
        public static Material Core => MaterialLibrary.Emissive("creature_core_glow", ColorUtil.Hex("#C8F4FF"), ColorUtil.Hex("#4FD4FF") * 1.7f);

        /// <summary>A cog around the origin with its axis along Y.</summary>
        public static void Gear(MeshBuilder mb, float r, float thick, Color rim, Color hub, int teeth = 0)
        {
            var saved = mb.Matrix;
            float t = thick * 0.5f, ri = r * 0.72f;
            int segs = Mathf.Clamp(Mathf.RoundToInt(r * 60f), 10, 28);
            mb.Lathe(new List<Vector2> { new Vector2(ri, -t), new Vector2(r, -t), new Vector2(r, t), new Vector2(ri, t), new Vector2(ri, -t) }, segs, (a, u) => rim);
            if (teeth <= 0) teeth = Mathf.Clamp(Mathf.RoundToInt(r * 45f), 6, 16);
            float tooth = r * 0.22f, w = 2f * Mathf.PI * r / teeth * 0.5f;
            for (int i = 0; i < teeth; i++)
            {
                float a = i / (float)teeth * Mathf.PI * 2f;
                mb.Matrix = saved * Matrix4x4.TRS(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (r + tooth * 0.4f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(tooth, thick, w), rim.Darken(0.08f), rim.Lighten(0.1f));
            }
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) / 4f * Mathf.PI * 2f;
                mb.Matrix = saved * Matrix4x4.TRS(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ri * 0.55f, Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(ri * 0.9f, thick * 0.7f, r * 0.14f), rim.Darken(0.12f));
            }
            mb.Matrix = saved;
            mb.Cylinder(new Vector3(0, -t * 1.3f, 0), r * 0.26f, thick * 1.3f, 10, hub);
        }

        public static Mesh GearMesh(float r, float thick, Color rim, Color hub) => Cached($"gear_{r:0.000}_{ColorUtility.ToHtmlStringRGB(rim)}", () =>
        {
            var mb = new MeshBuilder();
            Gear(mb, r, thick, rim, hub);
            mb.FlatShade();
            return mb;
        });

        /// <summary>A rigid part carried by a bone, centred on a model-space point (so it can turn about itself).</summary>
        public static GameObject Attach(CreatureBuilder b, Transform[] bones, int bone, string name, Vector3 modelPos, Quaternion rot, Mesh mesh, Material mat, float spin = 0f, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bones[bone], false);
            go.transform.localPosition = modelPos - b.BonePos(bone);
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (spin != 0f)
            {
                var s = go.AddComponent<Spin>();
                s.AroundUp = true;
                s.Speed = spin;
            }
            return go;
        }

        /// <summary>A flat ring (joint band) round the Y axis.</summary>
        public static Mesh Ring(float r, float h, Color c) => Cached($"ring_{r:0.000}_{h:0.000}_{ColorUtility.ToHtmlStringRGB(c)}", () =>
        {
            var mb = new MeshBuilder();
            mb.Lathe(new List<Vector2> { new Vector2(r * 0.8f, -h * 0.5f), new Vector2(r, -h * 0.5f), new Vector2(r * 1.05f, 0f), new Vector2(r, h * 0.5f), new Vector2(r * 0.8f, h * 0.5f), new Vector2(r * 0.8f, -h * 0.5f) }, 14, (t, u) => c);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                mb.Sphere(new Vector3(Mathf.Cos(a) * r * 1.04f, 0, Mathf.Sin(a) * r * 1.04f), h * 0.22f, c.Darken(0.25f), 3, 4);
            }
            mb.FlatShade();
            return mb;
        });

        /// <summary>A round bolt-head disc facing +Y with a dark centre.</summary>
        public static Mesh Bolt(float r, Color c) => Cached($"bolt_{r:0.000}_{ColorUtility.ToHtmlStringRGB(c)}", () =>
        {
            var mb = new MeshBuilder();
            mb.Cylinder(Vector3.zero, r, r * 0.45f, 12, c);
            mb.Cylinder(new Vector3(0, r * 0.45f, 0), r * 0.45f, r * 0.2f, 8, c.Darken(0.45f));
            mb.FlatShade();
            return mb;
        });

        public static readonly Quaternion FaceZ = Quaternion.Euler(90f, 0f, 0f);
        public static readonly Quaternion FaceX = Quaternion.Euler(0f, 0f, 90f);

        /// <summary>A tiny puff of steam from a chimney or vent on a creature.</summary>
        public static void SteamPuff(Transform parent, Vector3 localPos, float scale)
        {
            var ps = VfxFactory.Make("Steam", parent, localPos, MaterialLibrary.Particle("p_mech_steam", TextureFactory.SoftCircle(), new Color(1f, 1f, 1f, 0.6f), false, 1f));
            ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * scale, 0.9f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f * scale, 0.22f * scale);
            main.maxParticles = 14;
            var em = ps.emission; em.rateOverTime = 4f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.02f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.7f, 0.15f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
        }
    }

    /// <summary>[PROPOSED] Clockwork Wolf: a turning wind-up key, a brass collar with a cog tag and a cog on the tail.</summary>
    [CreatureModel("clockwork_wolf")]
    [UnityEngine.Scripting.Preserve]
    public class ClockworkWolfModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            Vector3 bp = b.BonePos(b.Body);
            Color brass = b.Accent, copper = b.Secondary;
            // Brass collar and copper "panel seams" across the back.
            Vector3 neck = Vector3.Lerp(bp + new Vector3(0, 0.05f, 0.24f * b.Look.bodyLength), b.HeadPos, 0.35f);
            m.Ellipsoid(neck, new Vector3(0.13f, 0.06f, 0.1f), b.Body, brass, 0.02f, 1f);
            for (int i = 0; i < 3; i++)
                m.PaintEllipsoid(bp + new Vector3(0, 0.16f, Mathf.Lerp(0.14f, -0.18f, i / 2f) * b.Look.bodyLength), new Vector3(0.3f, 0.06f, 0.018f), copper, 0.2f);
            m.PaintEllipsoid(bp + new Vector3(0, 0.12f, 0), new Vector3(0.06f, 0.06f, 0.06f), brass.Lighten(0.2f), 0.4f, true);
            // Copper socks.
            foreach (int leg in b.Legs)
            {
                Vector3 f = b.BonePos(leg); f.y = 0.08f;
                m.PaintEllipsoid(f, new Vector3(0.07f, 0.07f, 0.08f), copper, 0.3f);
            }
            // Inner ears.
            foreach (int ear in b.Ears) m.PaintEllipsoid(b.BonePos(ear) + new Vector3(0, 0.05f, 0.02f), new Vector3(0.025f, 0.05f, 0.02f), copper.Lighten(0.2f), 0.3f);
            // Brass muzzle, joint rings on the legs and rivets along the seams.
            float Hs = b.Look.headSize;
            m.PaintEllipsoid(b.HeadPos + new Vector3(0, -0.045f, 0.15f) * Hs, new Vector3(0.075f, 0.055f, 0.08f) * Hs, brass.Lighten(0.1f), 0.3f);
            for (int i = 0; i < b.Legs.Count; i++)
            {
                int leg = b.Legs[i];
                Vector3 hip = b.BonePos(leg);
                Vector3 foot = new Vector3(hip.x * 1.08f, 0.09f, hip.z + 0.02f);
                m.Ellipsoid(Vector3.Lerp(hip, foot, 0.55f), new Vector3(0.068f, 0.026f, 0.068f) * b.Look.bodyWidth, leg, brass, 0.008f, 1f);
            }
            for (int i = 0; i < 3; i++)
                for (int k = -1; k <= 1; k += 2)
                    m.PaintEllipsoid(bp + new Vector3(0.13f * k, 0.12f, Mathf.Lerp(0.14f, -0.18f, i / 2f) * b.Look.bodyLength), Vector3.one * 0.022f, brass.Lighten(0.35f), 0.15f);

            Vector3 keyPos = bp + new Vector3(0, 0.2f, -0.06f);
            Vector3 tagPos = neck + new Vector3(0, -0.07f, 0.06f);
            b.AfterBuild.Add((rig, bones) =>
            {
                var key = MechanicalCreatureParts.Cached("wolf_key", () =>
                {
                    var mb = new MeshBuilder();
                    Color k = ColorUtil.Hex("#E8B84A");
                    mb.Cylinder(new Vector3(0, -0.04f, 0), 0.03f, 0.17f, 8, k.Darken(0.2f));
                    // Two rounded bows of the key.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        mb.Matrix = Matrix4x4.TRS(new Vector3(s * 0.075f, 0.18f, 0), Quaternion.Euler(90f, 0, 0), Vector3.one);
                        mb.Lathe(new List<Vector2> { new Vector2(0.035f, -0.014f), new Vector2(0.075f, -0.014f), new Vector2(0.075f, 0.014f), new Vector2(0.035f, 0.014f), new Vector2(0.035f, -0.014f) }, 14, (t, u) => k);
                        mb.ResetMatrix();
                    }
                    mb.Sphere(new Vector3(0, 0.17f, 0), 0.034f, k.Darken(0.15f), 4, 6);
                    return mb;
                });
                MechanicalCreatureParts.Attach(b, bones, b.Body, "WindKey", keyPos, Quaternion.identity, key, MechanicalCreatureParts.Brass, 90f);
                MechanicalCreatureParts.Attach(b, bones, b.Body, "CogTag", tagPos, MechanicalCreatureParts.FaceZ, MechanicalCreatureParts.GearMesh(0.035f, 0.015f, ColorUtil.Hex("#E8B84A"), ColorUtil.Hex("#B8673A")), MechanicalCreatureParts.Brass, 0f, false);
                if (b.Tail.Count > 0)
                {
                    int t = b.Tail[b.Tail.Count - 1];
                    Vector3 tip = b.BonePos(t) + new Vector3(0, 0.02f, -0.1f * b.Look.tailLength);
                    MechanicalCreatureParts.Attach(b, bones, t, "TailCog", tip, MechanicalCreatureParts.FaceX, MechanicalCreatureParts.GearMesh(0.05f, 0.02f, ColorUtil.Hex("#3E9C92"), ColorUtil.Hex("#E8B84A")), MechanicalCreatureParts.Brass, 120f);
                }
            });
        }
    }

    /// <summary>[PROPOSED] Gear Beetle: a cog turning flat on its shell, a little brass horn and rivet dots.</summary>
    [CreatureModel("gear_beetle")]
    [UnityEngine.Scripting.Preserve]
    public class GearBeetleModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            Vector3 bp = b.BonePos(b.Body), hp = b.HeadPos;
            float hr = b.HeadRadius;
            // Rhino-beetle horn.
            m.Cone(hp + new Vector3(0, 0.45f, 0.55f) * hr, hp + new Vector3(0, 1.45f, 1.2f) * hr, 0.22f * hr, 0.05f * hr, b.Head, b.Accent, 0.02f, 1f);
            // Shell seam and rivets.
            m.PaintEllipsoid(bp + new Vector3(0, 0.27f, -0.03f), new Vector3(0.014f, 0.08f, 0.34f * b.Look.bodyLength), b.Secondary.Darken(0.35f), 0.15f);
            for (int i = 0; i < 5; i++)
                m.PaintEllipsoid(bp + new Vector3(0.12f, 0.22f, Mathf.Lerp(0.18f, -0.22f, i / 4f) * b.Look.bodyLength), Vector3.one * 0.022f, b.Accent.Lighten(0.2f), 0.2f, true);
            // Copper cheeks.
            m.PaintEllipsoid(hp + new Vector3(0, -0.4f, 0.5f) * hr, new Vector3(0.9f, 0.4f, 0.5f) * hr, b.Primary.Lighten(0.15f), 0.5f);
            Vector3 cog = bp + new Vector3(0, 0.29f, -0.04f);
            b.AfterBuild.Add((rig, bones) =>
            {
                MechanicalCreatureParts.Attach(b, bones, b.Body, "ShellCog", cog, Quaternion.identity, MechanicalCreatureParts.GearMesh(0.15f, 0.05f, ColorUtil.Hex("#E8B84A"), ColorUtil.Hex("#C77A3E")), MechanicalCreatureParts.Brass, 60f);
            });
        }
    }

    /// <summary>[PROPOSED] Automaton: a glowing heart-core porthole, shoulder bolts, a little chimney that puffs steam,
    /// an antenna bulb and a turning cog on its back.</summary>
    [CreatureModel("automaton")]
    [UnityEngine.Scripting.Preserve]
    public class AutomatonModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b) => BrassBot.Customize(b, false);
    }

    /// <summary>[PROPOSED] Grand Gearkeeper: the Automaton's big cousin with a clock in its chest, a cog crown, twin
    /// steam stacks and turning shoulder cogs.</summary>
    [CreatureModel("grand_gearkeeper")]
    [UnityEngine.Scripting.Preserve]
    public class GrandGearkeeperModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b) => BrassBot.Customize(b, true);
    }

    static class BrassBot
    {
        public static void Customize(CreatureBuilder b, bool keeper)
        {
            var m = b.Sdf;
            float W = b.Look.bodyWidth;
            Vector3 bp = b.BonePos(b.Body), hp = b.HeadPos;
            float hr = b.HeadRadius, ty = bp.y;
            Color brass = b.Accent, dark = b.Secondary;
            // The Brute's soft sculpted fingers become rigid robot clamps (built below as parts), which also keeps the
            // sculpt light enough for a quick isle build.
            b.Sdf.Prims.RemoveAll(q => q.Kind == SdfModel.Kind.RoundCone && b.Arms.Contains(q.Bone) && q.Ra < 0.04f * W);
            // Panel lines across the belly plate.
            for (int i = 0; i < 3; i++)
                m.PaintEllipsoid(new Vector3(0, ty + 0.1f - i * 0.075f, 0.22f), new Vector3(0.16f * W, 0.008f, 0.05f), dark, 0.1f);
            // Belt and rivets on the belly plate.
            m.PaintEllipsoid(new Vector3(0, ty - 0.17f, 0.05f), new Vector3(0.32f * W, 0.035f, 0.3f), dark, 0.2f);
            for (int i = 0; i < 4; i++)
                m.PaintEllipsoid(new Vector3(0.13f * W, ty + 0.05f - i * 0.06f, 0.23f), Vector3.one * 0.018f, brass.Lighten(0.3f), 0.2f, true);
            // Rounded "helmet" rim on the head.
            m.Ellipsoid(hp + new Vector3(0, 0.62f, -0.05f) * hr, new Vector3(1.05f, 0.35f, 1.0f) * hr, b.Head, dark, 0.02f, 1f);
            // Chimney on the head (keeper: two stacks on the back instead) - rigid parts, added after the build.
            Vector3 chimTop = !keeper ? hp + new Vector3(0.5f, 1.45f, -0.3f) * hr : Vector3.zero;
            Vector3 corePos = new Vector3(0, ty + 0.02f, 0.235f);
            Vector3 backPos = new Vector3(0, ty + 0.1f, -0.235f);
            Vector3 antenna = hp + new Vector3(-0.35f, 1.0f, 0f) * hr;
            if (!keeper) m.Cone(hp + new Vector3(-0.3f, 0.7f, 0) * hr, antenna, 0.06f * hr, 0.04f * hr, b.Head, dark, 0.01f, 1f);

            b.AfterBuild.Add((rig, bones) =>
            {
                var brassMat = MechanicalCreatureParts.Brass;
                Color ringCol = keeper ? ColorUtil.Hex("#F2C24A") : ColorUtil.Hex("#E8B84A");
                // Bolt "ears" on both sides of the head.
                for (int s = -1; s <= 1; s += 2)
                    MechanicalCreatureParts.Attach(b, bones, b.Head, "EarBolt", hp + new Vector3(0.98f * s, 0.05f, -0.05f) * hr, Quaternion.Euler(0, 0, -90f * s), MechanicalCreatureParts.Bolt(0.32f * hr, ringCol), brassMat);
                var darkMat = MaterialLibrary.Toon("mechc_dark_" + ColorUtility.ToHtmlStringRGB(dark), new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.9f, Paint = 0.3f, Spec = new Color(1f, 0.9f, 0.7f, 0.35f), Rim = new Color(1f, 0.9f, 0.7f, 0.25f) });
                for (int s = -1; s <= 1; s += 2)
                {
                    int arm = b.Arms.Count > (s > 0 ? 1 : 0) ? b.Arms[s > 0 ? 1 : 0] : b.Body;
                    // Pauldron.
                    var pauldron = MechanicalCreatureParts.Cached($"pauldron_{W:0.00}_{ColorUtility.ToHtmlStringRGB(brass)}", () =>
                    {
                        var mb = new MeshBuilder();
                        mb.Ellipsoid(Vector3.zero, new Vector3(0.14f, 0.085f, 0.14f) * W, 8, 12, d => d.y > 0.75f ? brass.Lighten(0.15f) : brass);
                        for (int k = 0; k < 3; k++) mb.Sphere(new Vector3((k - 1) * 0.06f * W, 0.075f * W, 0.06f * W), 0.014f, brass.Darken(0.3f), 3, 4);
                        return mb;
                    });
                    MechanicalCreatureParts.Attach(b, bones, arm, "Pauldron", new Vector3(0.37f * W * s, ty + 0.27f, 0), Quaternion.Euler(0, 0, -12f * s), pauldron, brassMat);
                    // Three clamp fingers per hand.
                    Vector3 wrist = new Vector3(0.5f * W * s, ty - 0.26f, 0.1f);
                    Vector3 palm = wrist + new Vector3(0.005f * s, -0.06f, 0.03f);
                    var clamp = MechanicalCreatureParts.Cached($"clamp_{W:0.00}_{ColorUtility.ToHtmlStringRGB(dark)}", () =>
                    {
                        var mb = new MeshBuilder();
                        for (int f = -1; f <= 1; f++)
                        {
                            Vector3 fa = new Vector3(0.045f * f * W, -0.05f, 0.05f);
                            mb.Tube(new List<Vector3> { fa, fa + new Vector3(0.01f * f, -0.045f, 0.03f), fa + new Vector3(0.012f * f, -0.075f, 0.05f) }, new List<float> { 0.03f * W, 0.026f * W, 0.018f * W }, 6, (t, u) => dark.Darken(0.1f), true, true);
                            mb.Sphere(fa, 0.032f * W, brass, 4, 6);
                        }
                        return mb;
                    });
                    MechanicalCreatureParts.Attach(b, bones, arm, "Clamps", palm, Quaternion.identity, clamp, darkMat);
                }
                if (!keeper)
                {
                    var chim = MechanicalCreatureParts.Cached($"bot_chimney_{hr:0.000}", () =>
                    {
                        var mb = new MeshBuilder();
                        mb.Cylinder(new Vector3(0, -0.75f * hr, 0), 0.19f * hr, 0.7f * hr, 10, dark);
                        mb.Cylinder(new Vector3(0, -0.06f * hr, 0), 0.25f * hr, 0.1f * hr, 10, brass);
                        return mb;
                    });
                    MechanicalCreatureParts.Attach(b, bones, b.Head, "Chimney", chimTop, Quaternion.identity, chim, darkMat);
                }
                else
                {
                    var stack = MechanicalCreatureParts.Cached("keeper_stack", () =>
                    {
                        var mb = new MeshBuilder();
                        mb.Cylinder(new Vector3(0, -0.36f, 0), 0.055f, 0.36f, 10, dark);
                        mb.Cylinder(new Vector3(0, -0.02f, 0), 0.075f, 0.04f, 10, brass);
                        mb.Cylinder(new Vector3(0, -0.2f, 0), 0.062f, 0.025f, 10, brass);
                        return mb;
                    });
                    for (int s = -1; s <= 1; s += 2)
                        MechanicalCreatureParts.Attach(b, bones, b.Body, "SteamStack", new Vector3(0.16f * W * s, ty + 0.58f, -0.26f), Quaternion.Euler(-10f, 0, -5f * s), stack, darkMat);
                }
                // Joint rings on elbows, wrists and knees.
                for (int i = 0; i < b.Arms.Count; i++)
                {
                    float s = i == 0 ? -1f : 1f;
                    Vector3 sh = new Vector3(0.37f * W * s, ty + 0.19f, 0), elbow = new Vector3(0.47f * W * s, ty - 0.05f, 0.03f), wrist = new Vector3(0.5f * W * s, ty - 0.26f, 0.1f);
                    MechanicalCreatureParts.Attach(b, bones, b.Arms[i], "ElbowRing", elbow, Quaternion.FromToRotation(Vector3.up, (sh - wrist).normalized), MechanicalCreatureParts.Ring(0.095f * W, 0.05f, ringCol), brassMat);
                    MechanicalCreatureParts.Attach(b, bones, b.Arms[i], "WristRing", Vector3.Lerp(elbow, wrist, 0.85f), Quaternion.FromToRotation(Vector3.up, (elbow - wrist).normalized), MechanicalCreatureParts.Ring(0.1f * W, 0.045f, ringCol), brassMat);
                }
                float hipY = 0.32f * b.Look.legLength;
                for (int i = 0; i < b.Legs.Count; i++)
                {
                    float s = i == 0 ? -1f : 1f;
                    MechanicalCreatureParts.Attach(b, bones, b.Legs[i], "KneeRing", new Vector3(0.165f * W * s, hipY * 0.5f, 0.02f), Quaternion.identity, MechanicalCreatureParts.Ring(0.115f * W, 0.05f, ringCol), brassMat);
                }
                // Porthole ring + glowing core (or the keeper's chest clock).
                var ring = MechanicalCreatureParts.Cached("bot_ring", () =>
                {
                    var mb = new MeshBuilder();
                    mb.Lathe(new List<Vector2> { new Vector2(0.075f, -0.02f), new Vector2(0.105f, -0.02f), new Vector2(0.105f, 0.025f), new Vector2(0.075f, 0.025f), new Vector2(0.075f, -0.02f) }, 20, (t, u) => ColorUtil.Hex("#E8B84A"));
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i / 8f * Mathf.PI * 2f;
                        mb.Sphere(new Vector3(Mathf.Cos(a) * 0.09f, 0.03f, Mathf.Sin(a) * 0.09f), 0.009f, ColorUtil.Hex("#8A5A2E"), 3, 4);
                    }
                    mb.FlatShade();
                    return mb;
                });
                if (!keeper)
                {
                    MechanicalCreatureParts.Attach(b, bones, b.Body, "CoreRing", corePos, MechanicalCreatureParts.FaceZ, ring, brassMat);
                    var core = MechanicalCreatureParts.Cached("bot_core", () => { var mb = new MeshBuilder(); mb.Ellipsoid(Vector3.zero, new Vector3(0.078f, 0.03f, 0.078f), 8, 12, _ => Color.white); return mb; });
                    MechanicalCreatureParts.Attach(b, bones, b.Body, "Core", corePos + new Vector3(0, 0, 0.005f), MechanicalCreatureParts.FaceZ, core, MechanicalCreatureParts.Core, 0f, false);
                    MechanicalCreatureParts.Attach(b, bones, b.Head, "AntennaBulb", antenna, Quaternion.identity,
                        MechanicalCreatureParts.Cached("bot_bulb", () => { var mb = new MeshBuilder(); mb.Sphere(Vector3.zero, 0.028f, Color.white, 6, 8); return mb; }), MechanicalCreatureParts.Core, 0f, false);
                    MechanicalCreatureParts.SteamPuff(bones[b.Head], chimTop - b.BonePos(b.Head) + new Vector3(0, 0.02f, 0), 1f);
                    MechanicalCreatureParts.Attach(b, bones, b.Body, "BackCog", backPos, MechanicalCreatureParts.FaceZ, MechanicalCreatureParts.GearMesh(0.13f, 0.04f, ColorUtil.Hex("#E8B84A"), ColorUtil.Hex("#8A5A2E")), brassMat, 45f);
                }
                else
                {
                    // Chest clock: cream dial, brass rim, hour ticks and two turning hands.
                    var dial = MechanicalCreatureParts.Cached("keeper_dial", () =>
                    {
                        var mb = new MeshBuilder();
                        mb.Cylinder(new Vector3(0, -0.02f, 0), 0.15f, 0.03f, 24, ColorUtil.Hex("#F2C24A"));
                        mb.Cylinder(new Vector3(0, -0.01f, 0), 0.13f, 0.03f, 24, ColorUtil.Hex("#F6EBCF"));
                        for (int k = 0; k < 12; k++)
                        {
                            float a = k / 12f * Mathf.PI * 2f;
                            mb.Box(new Vector3(Mathf.Cos(a) * 0.105f, 0.022f, Mathf.Sin(a) * 0.105f), new Vector3(k % 3 == 0 ? 0.03f : 0.018f, 0.006f, 0.01f), ColorUtil.Hex("#3C2A1E"));
                        }
                        mb.FlatShade();
                        return mb;
                    });
                    MechanicalCreatureParts.Attach(b, bones, b.Body, "ChestClock", corePos + new Vector3(0, 0.03f, 0.01f), MechanicalCreatureParts.FaceZ, dial, brassMat);
                    var hand = MechanicalCreatureParts.Cached("keeper_hand_long", () => { var mb = new MeshBuilder(); mb.Box(new Vector3(0, 0.03f, 0.05f), new Vector3(0.012f, 0.006f, 0.1f), ColorUtil.Hex("#2A1E16")); mb.Sphere(new Vector3(0, 0.03f, 0), 0.012f, ColorUtil.Hex("#F2C24A"), 3, 5); return mb; });
                    var shortHand = MechanicalCreatureParts.Cached("keeper_hand_short", () => { var mb = new MeshBuilder(); mb.Box(new Vector3(0, 0.032f, 0.035f), new Vector3(0.016f, 0.006f, 0.07f), ColorUtil.Hex("#2A1E16")); return mb; });
                    MechanicalCreatureParts.Attach(b, bones, b.Body, "MinuteHand", corePos + new Vector3(0, 0.03f, 0.012f), MechanicalCreatureParts.FaceZ, hand, brassMat, 90f, false);
                    MechanicalCreatureParts.Attach(b, bones, b.Body, "HourHand", corePos + new Vector3(0, 0.03f, 0.013f), MechanicalCreatureParts.FaceZ, shortHand, brassMat, 12f, false);
                    // Cog crown: five little cogs standing round the top of the head, the middle one turning.
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i / 4f - 0.5f) * 2.2f;
                        Vector3 p = hp + new Vector3(Mathf.Sin(a) * 0.7f, 0.95f + Mathf.Cos(a) * 0.12f, -0.05f + Mathf.Cos(a) * 0.1f) * hr;
                        float r = (i == 2 ? 0.3f : 0.22f) * hr;
                        MechanicalCreatureParts.Attach(b, bones, b.Head, "CrownCog" + i, p, Quaternion.Euler(0, a * Mathf.Rad2Deg, 0) * MechanicalCreatureParts.FaceZ,
                            MechanicalCreatureParts.GearMesh(r, 0.025f, i == 2 ? ColorUtil.Hex("#F2C24A") : ColorUtil.Hex("#3E9C92"), ColorUtil.Hex("#C0783A")), brassMat, i == 2 ? 50f : (i % 2 == 0 ? 30f : -30f));
                    }
                    // Turning shoulder cogs and a big cog on the back.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        int arm = b.Arms.Count > (s > 0 ? 1 : 0) ? b.Arms[s > 0 ? 1 : 0] : b.Body;
                        MechanicalCreatureParts.Attach(b, bones, arm, "ShoulderCog", new Vector3((0.37f * W + 0.12f) * s, ty + 0.21f, 0), MechanicalCreatureParts.FaceX,
                            MechanicalCreatureParts.GearMesh(0.09f, 0.03f, ColorUtil.Hex("#F2C24A"), ColorUtil.Hex("#6E4A2A")), brassMat, 40f * s);
                    }
                    MechanicalCreatureParts.Attach(b, bones, b.Body, "BackCog", backPos + new Vector3(0, 0.05f, -0.02f), MechanicalCreatureParts.FaceZ, MechanicalCreatureParts.GearMesh(0.2f, 0.05f, ColorUtil.Hex("#F2C24A"), ColorUtil.Hex("#6E4A2A")), brassMat, 25f);
                    for (int s = -1; s <= 1; s += 2)
                        MechanicalCreatureParts.SteamPuff(bones[b.Body], new Vector3(0.16f * W * s, 0.6f, -0.27f) + new Vector3(0, ty, 0) - b.BonePos(b.Body), 1.6f);
                }
            });
        }
    }
}
