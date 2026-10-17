using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Marks a class that builds (ICreatureModel) or customises (ICreatureCustomizer) one creature id.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class CreatureModelAttribute : Attribute
    {
        public readonly string Id;
        public CreatureModelAttribute(string id) { Id = id; }
    }

    /// <summary>Builds a creature rig from scratch (for one-off shapes).</summary>
    public interface ICreatureModel { CreatureRigBase Build(EnemyDef def); }

    /// <summary>Adds sculpt primitives, paint and parts to a body plan before it is meshed.</summary>
    public interface ICreatureCustomizer { void Customize(CreatureBuilder b); }

    /// <summary>
    /// The model being assembled: an SDF sculpt bound to bones plus rigid parts (eyes, wings, leaves…).
    /// Positions are in model space for a size-1 creature (x = right, y = up, z = forward); the finished
    /// model is scaled by EnemyDef.size.
    /// </summary>
    public class CreatureBuilder
    {
        public EnemyDef Def;
        public CreatureLook Look;
        public BodyPlan Plan;
        public readonly SdfModel Sdf = new SdfModel();
        public Color Primary, Secondary, Belly, Accent, Eye, Glow;
        public bool HasGlow;
        public float Smooth = 1f;            // 1 = soft skin / fur, 0 = scaled skin

        public class BoneSpec { public string Name; public int Parent; public Vector3 Pos; }
        public class PartSpec { public int Bone; public string Name; public Mesh Mesh; public Material Mat; public bool Shadows; public bool Eye; public Vector3 Pivot; }

        public readonly List<BoneSpec> Bones = new List<BoneSpec>();
        public readonly List<PartSpec> Parts = new List<PartSpec>();
        public int Body = -1, Head = -1;
        public readonly List<int> Legs = new List<int>(), Arms = new List<int>(), Wings = new List<int>(), Tail = new List<int>(), Ears = new List<int>();
        public readonly List<float> LegPhase = new List<float>();
        public Vector3 HeadPos, FaceForward = Vector3.forward;
        public float HeadRadius = 0.15f, EyeSize = 0.045f, EyeSpacing = 0.065f, EyeHeight = 0.03f, EyeDepth = 0.12f;
        public float Stride = 0.6f, Hover, Height = 0.9f, Radius = 0.42f;
        public readonly List<Action<CreatureRig, Transform[]>> AfterBuild = new List<Action<CreatureRig, Transform[]>>();

        public bool Has(string feature)
        {
            if (Look?.features == null) return false;
            foreach (var f in Look.features) if (string.Equals(f, feature, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public int Bone(string name, int parent, Vector3 pos)
        {
            Bones.Add(new BoneSpec { Name = name, Parent = parent, Pos = pos });
            return Bones.Count - 1;
        }

        /// <summary>A rigid part built in model space and carried by a bone.</summary>
        public void Part(int bone, string name, MeshBuilder mb, Material mat, bool shadows = true)
        {
            if (mb.VertexCount == 0) return;
            Parts.Add(new PartSpec { Bone = bone, Name = name, Mesh = mb.ToMesh(Def.id + "_" + name), Mat = mat, Shadows = shadows });
        }

        /// <summary>An eye built around its own centre (so it can blink by scaling).</summary>
        public void EyePart(int bone, Vector3 center, MeshBuilder mb, Material mat)
        {
            Parts.Add(new PartSpec { Bone = bone, Name = "Eye", Mesh = mb.ToMesh(Def.id + "_eye"), Mat = mat, Shadows = false, Eye = true, Pivot = center });
        }

        public Vector3 BonePos(int i) => i >= 0 && i < Bones.Count ? Bones[i].Pos : Vector3.zero;
    }

    /// <summary>
    /// Builds every generated creature from its EnemyDef: a body plan (Hopper, Quadruped, Flyer, Brute,
    /// Crawler) sculpted as one smooth skinned mesh, element features from the data (horns, tusks, thorns,
    /// shells, manes, leaf crowns, crystals, flames, gears…), a cute face that is grumpy while hostile and
    /// happy when calmed, and a CreatureRig that animates it. Results are cached per creature id.
    /// </summary>
    public static class CreatureFactory
    {
        static Dictionary<string, Type> _models;
        static readonly Dictionary<string, Mesh> SkinCache = new Dictionary<string, Mesh>();

        static void FindModels()
        {
            if (_models != null) return;
            _models = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in typeof(CreatureFactory).Assembly.GetTypes())
            {
                if (t.IsAbstract) continue;
                foreach (var a in t.GetCustomAttributes<CreatureModelAttribute>()) _models[a.Id] = t;
            }
        }

        public static CreatureRigBase Create(EnemyDef def)
        {
            FindModels();
            string id = string.IsNullOrEmpty(def.model) ? def.id : def.model;
            if (id == "shroomling" || (string.IsNullOrEmpty(def.model) && def.id == "shroomling"))
                return ScaleShroomling(ShroomlingFactory.Create(def.displayName), def.size);
            if (_models.TryGetValue(id, out var type) && typeof(ICreatureModel).IsAssignableFrom(type))
            {
                var custom = ((ICreatureModel)Activator.CreateInstance(type)).Build(def);
                if (custom != null) return custom;
            }
            var b = new CreatureBuilder { Def = def, Look = def.look ?? new CreatureLook(), Plan = ParsePlan(def.bodyPlan) };
            Palette(b);
            switch (b.Plan)
            {
                case BodyPlan.Quadruped: Quadruped(b); break;
                case BodyPlan.Brute: Brute(b); break;
                case BodyPlan.Crawler: Crawler(b); break;
                case BodyPlan.Flyer: Flyer(b); break;
                default: Hopper(b); break;
            }
            Features(b);
            if (_models.TryGetValue(id, out type) && typeof(ICreatureCustomizer).IsAssignableFrom(type))
                ((ICreatureCustomizer)Activator.CreateInstance(type)).Customize(b);
            Pattern(b);
            Face(b);
            return Instantiate(b);
        }

        static CreatureRigBase ScaleShroomling(EnemyRig rig, float size)
        {
            if (size > 0f && Mathf.Abs(size - 1f) > 0.01f)
            {
                rig.Model.localScale = Vector3.one * size;
                rig.Height *= size;
                rig.Radius *= size;
            }
            return rig;
        }

        public static BodyPlan ParsePlan(string s) => Enum.TryParse(s, true, out BodyPlan p) ? p : BodyPlan.Hopper;

        static Color Hex(string s, Color fallback) => string.IsNullOrEmpty(s) ? fallback : ColorUtil.Hex(s);

        static void Palette(CreatureBuilder b)
        {
            var l = b.Look;
            b.Primary = Hex(l.primary, ColorUtil.Hex("#7FB84A"));
            b.Secondary = Hex(l.secondary, b.Primary.Darken(0.25f));
            b.Belly = Hex(l.belly, Color.Lerp(b.Primary, Color.white, 0.6f));
            b.Accent = Hex(l.accent, ColorUtil.Hex("#FFD166"));
            b.Eye = Hex(l.eye, ColorUtil.Hex("#2B2B3A"));
            b.HasGlow = !string.IsNullOrEmpty(l.glow);
            b.Glow = Hex(l.glow, b.Accent);
            b.Smooth = b.Has("scales") ? 0f : 1f;
        }

        // ------------------------------------------------------------------ body plans

        static void Quadruped(CreatureBuilder b)
        {
            var l = b.Look; var m = b.Sdf;
            float L = l.bodyLength, W = l.bodyWidth, Hs = l.headSize, Lg = l.legLength, sm = b.Smooth;
            float by = 0.2f + 0.26f * Lg;
            b.Body = b.Bone("Body", -1, new Vector3(0, by, 0));
            m.Ellipsoid(new Vector3(0, by, 0), new Vector3(0.19f * W, 0.17f, 0.27f * L), b.Body, b.Primary, 0.08f, sm);
            m.Ellipsoid(new Vector3(0, by + 0.02f, 0.16f * L), new Vector3(0.18f * W, 0.17f, 0.17f * L), b.Body, b.Primary, 0.08f, sm);
            m.Ellipsoid(new Vector3(0, by + 0.01f, -0.17f * L), new Vector3(0.18f * W, 0.165f, 0.16f * L), b.Body, b.Primary, 0.08f, sm);
            m.PaintEllipsoid(new Vector3(0, by - 0.13f, 0.02f), new Vector3(0.14f * W, 0.1f, 0.3f * L), b.Belly, 0.55f);

            Vector3 hp = new Vector3(0, by + 0.17f + 0.06f * Hs, 0.3f * L + 0.12f * Hs);
            b.Head = b.Bone("Head", b.Body, hp);
            b.HeadPos = hp; b.HeadRadius = 0.14f * Hs;
            m.Cone(new Vector3(0, by + 0.05f, 0.24f * L), hp + new Vector3(0, -0.03f, -0.03f), 0.11f * W, 0.085f * Hs, b.Body, b.Primary, 0.07f, sm);
            m.Ellipsoid(hp, new Vector3(0.14f, 0.13f, 0.14f) * Hs, b.Head, b.Primary, 0.05f, sm);
            Vector3 snoutA = hp + new Vector3(0, -0.035f, 0.07f) * Hs, snoutB = hp + new Vector3(0, -0.055f, 0.2f) * Hs;
            float snout = b.Has("shortSnout") ? 0.6f : b.Has("longSnout") ? 1.35f : 1f;
            snoutB = snoutA + (snoutB - snoutA) * snout;
            m.Cone(snoutA, snoutB, 0.085f * Hs, 0.06f * Hs, b.Head, b.Primary, 0.05f, sm);
            m.PaintEllipsoid(snoutB + new Vector3(0, -0.02f, -0.04f) * Hs, new Vector3(0.08f, 0.06f, 0.1f) * Hs, b.Belly, 0.5f);
            m.Ellipsoid(snoutB + new Vector3(0, 0.012f, 0.012f) * Hs, new Vector3(0.035f, 0.027f, 0.025f) * Hs, b.Head, ColorUtil.Hex("#2A2026"), 0.012f, 1f);
            b.EyeSize = 0.042f * Hs; b.EyeSpacing = 0.066f * Hs; b.EyeHeight = 0.03f * Hs; b.EyeDepth = 0.112f * Hs;

            Vector3[] hips = { new Vector3(0.11f * W, by - 0.06f, 0.17f * L), new Vector3(-0.11f * W, by - 0.06f, 0.17f * L), new Vector3(0.11f * W, by - 0.04f, -0.17f * L), new Vector3(-0.11f * W, by - 0.04f, -0.17f * L) };
            float[] phase = { 0f, 0.5f, 0.5f, 0f };
            for (int i = 0; i < 4; i++)
            {
                int leg = b.Bone("Leg" + i, -1, hips[i]);
                b.Legs.Add(leg); b.LegPhase.Add(phase[i]);
                Vector3 foot = new Vector3(hips[i].x * 1.08f, 0.055f, hips[i].z + 0.02f);
                bool back = i >= 2;
                if (back) m.Ellipsoid(hips[i] + new Vector3(0, 0.02f, -0.01f), new Vector3(0.08f, 0.11f, 0.1f) * W, leg, b.Primary, 0.06f, sm);
                m.Cone(hips[i], foot + Vector3.up * 0.03f, 0.068f * W, 0.045f, leg, b.Primary, 0.05f, sm);
                m.Ellipsoid(foot + new Vector3(0, -0.005f, 0.025f), new Vector3(0.052f, 0.042f, 0.068f), leg, b.Secondary, 0.03f, sm);
            }
            b.Sdf.GroundY = 0.004f;

            int tailN = b.Has("noTail") ? 0 : 3;
            Vector3 tp = new Vector3(0, by + 0.05f, -0.28f * L);
            int parent = b.Body;
            float tl = l.tailLength;
            bool fluffy = b.Has("fluffyTail");
            for (int i = 0; i < tailN; i++)
            {
                int t = b.Bone("Tail" + i, parent, tp);
                b.Tail.Add(t);
                Vector3 next = tp + new Vector3(0, 0.05f + i * 0.015f, -0.11f) * tl;
                if (fluffy) m.Ellipsoid((tp + next) * 0.5f + Vector3.up * 0.02f, new Vector3(0.07f + i * 0.015f, 0.07f + i * 0.015f, 0.09f) * tl, t, i == 2 ? b.Belly : b.Primary, 0.06f, 1f);
                else m.Cone(tp, next, (0.05f - i * 0.012f) * W, (0.038f - i * 0.012f) * W, t, b.Primary, 0.04f, sm);
                tp = next; parent = t;
            }
            Ears(b, hp, Hs);
            b.Stride = 0.52f * Lg * L;
            b.Height = hp.y + 0.16f * Hs;
            b.Radius = Mathf.Max(0.3f, 0.28f * L + 0.06f);
        }

        static void Ears(CreatureBuilder b, Vector3 hp, float Hs)
        {
            if (b.Has("noEars")) return;
            var m = b.Sdf;
            float es = b.Look.earSize;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 baseP = hp + new Vector3(0.075f * s, 0.095f, -0.03f) * Hs;
                int ear = b.Bone(s > 0 ? "EarL" : "EarR", b.Head, baseP);
                b.Ears.Add(ear);
                if (b.Has("roundEars"))
                {
                    m.Ellipsoid(baseP + new Vector3(0.025f * s, 0.045f, 0) * Hs * es, new Vector3(0.05f, 0.05f, 0.022f) * Hs * es, ear, b.Primary, 0.02f, 1f);
                    m.PaintEllipsoid(baseP + new Vector3(0.025f * s, 0.045f, 0.018f) * Hs * es, new Vector3(0.03f, 0.03f, 0.02f) * Hs * es, b.Belly, 0.4f);
                }
                else if (b.Has("longEars"))
                {
                    Vector3 tip = baseP + new Vector3(0.09f * s, -0.04f, -0.06f) * Hs * es;
                    m.Cone(baseP, tip, 0.04f * Hs * es, 0.025f * Hs * es, ear, b.Primary, 0.02f, 1f);
                }
                else
                {
                    Vector3 tip = baseP + new Vector3(0.035f * s, 0.12f, -0.02f) * Hs * es;
                    m.Cone(baseP, tip, 0.045f * Hs * es, 0.008f, ear, b.Primary, 0.02f, 1f);
                    m.PaintEllipsoid(Vector3.Lerp(baseP, tip, 0.45f) + new Vector3(0, 0, 0.02f) * Hs, new Vector3(0.024f, 0.05f, 0.02f) * Hs * es, b.Belly, 0.4f);
                }
            }
        }

        static void Brute(CreatureBuilder b)
        {
            var l = b.Look; var m = b.Sdf;
            float W = l.bodyWidth, Hs = l.headSize, Lg = l.legLength, sm = b.Smooth;
            float hipY = 0.32f * Lg;
            // Short sturdy legs with big feet (planted, readable from the top-down camera).
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 hip = new Vector3(0.15f * W * s, hipY, 0f);
                int leg = b.Bone(s > 0 ? "LegL" : "LegR", -1, hip);
                b.Legs.Add(leg); b.LegPhase.Add(s > 0 ? 0f : 0.5f);
                Vector3 knee = new Vector3(0.165f * W * s, hipY * 0.5f, 0.02f);
                Vector3 foot = new Vector3(0.17f * W * s, 0.07f, 0.03f);
                m.Cone(hip, knee, 0.115f * W, 0.1f * W, leg, b.Secondary, 0.04f, sm);
                m.Cone(knee, foot, 0.1f * W, 0.105f * W, leg, b.Secondary, 0.03f, sm);
                m.Ellipsoid(foot + new Vector3(0, -0.01f, 0.05f), new Vector3(0.12f, 0.07f, 0.16f) * W, leg, b.Secondary.Darken(0.12f), 0.03f, sm);
            }
            b.Sdf.GroundY = 0.004f;
            float ty = hipY + 0.3f;
            b.Body = b.Bone("Body", -1, new Vector3(0, ty, 0));
            // Pelvis, round belly and a broad chest: a pear-shaped silhouette with clear shoulders.
            m.Ellipsoid(new Vector3(0, hipY + 0.06f, 0), new Vector3(0.24f * W, 0.13f, 0.17f), b.Body, b.Secondary, 0.06f, sm);
            m.Ellipsoid(new Vector3(0, ty - 0.02f, 0.03f), new Vector3(0.27f * W, 0.23f, 0.21f), b.Body, b.Primary, 0.08f, sm);
            m.Ellipsoid(new Vector3(0, ty + 0.16f, -0.01f), new Vector3(0.35f * W, 0.17f, 0.21f), b.Body, b.Primary, 0.07f, sm);
            m.PaintEllipsoid(new Vector3(0, ty - 0.04f, 0.2f), new Vector3(0.19f * W, 0.2f, 0.12f), b.Belly, 0.55f);
            // Neck, then a distinct head with a brow ridge, cheeks and a jaw.
            Vector3 neckA = new Vector3(0, ty + 0.27f, 0.02f), neckB = new Vector3(0, ty + 0.38f, 0.05f);
            m.Cone(neckA, neckB, 0.1f * W, 0.085f, b.Body, b.Primary, 0.04f, sm);
            Vector3 hp = new Vector3(0, ty + 0.47f + 0.04f * Hs, 0.07f);
            b.Head = b.Bone("Head", b.Body, hp);
            b.HeadPos = hp; b.HeadRadius = 0.15f * Hs;
            m.Ellipsoid(hp, new Vector3(0.15f, 0.145f, 0.14f) * Hs, b.Head, b.Primary, 0.035f, sm);
            m.Ellipsoid(hp + new Vector3(0, 0.055f, 0.08f) * Hs, new Vector3(0.14f, 0.04f, 0.06f) * Hs, b.Head, b.Secondary, 0.025f, sm);   // brow ridge
            m.Ellipsoid(hp + new Vector3(0, -0.075f, 0.055f) * Hs, new Vector3(0.12f, 0.065f, 0.095f) * Hs, b.Head, b.Primary, 0.03f, sm);  // jaw
            m.Ellipsoid(hp + new Vector3(0, -0.01f, 0.135f) * Hs, new Vector3(0.035f, 0.04f, 0.03f) * Hs, b.Head, b.Secondary, 0.015f, sm); // nose
            b.EyeSize = 0.036f * Hs; b.EyeSpacing = 0.062f * Hs; b.EyeHeight = 0.012f * Hs; b.EyeDepth = 0.12f * Hs;
            // Long arms with big hands and three stubby fingers.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 sh = new Vector3(0.37f * W * s, ty + 0.19f, 0);
                int arm = b.Bone(s > 0 ? "ArmL" : "ArmR", b.Body, sh);
                b.Arms.Add(arm);
                Vector3 elbow = new Vector3(0.47f * W * s, ty - 0.05f, 0.03f), wrist = new Vector3(0.5f * W * s, ty - 0.26f, 0.1f);
                m.Ellipsoid(sh, new Vector3(0.125f, 0.115f, 0.115f) * W, arm, b.Primary, 0.05f, sm);
                m.Cone(sh, elbow, 0.095f * W, 0.08f * W, arm, b.Primary, 0.035f, sm);
                m.Cone(elbow, wrist, 0.085f * W, 0.095f * W, arm, b.Primary, 0.03f, sm);
                Vector3 palm = wrist + new Vector3(0.005f * s, -0.06f, 0.03f);
                m.Ellipsoid(palm, new Vector3(0.1f, 0.085f, 0.1f) * W, arm, b.Secondary, 0.03f, sm);
                for (int f = -1; f <= 1; f++)
                {
                    Vector3 fa = palm + new Vector3(0.045f * f * W, -0.05f, 0.05f);
                    m.Cone(fa, fa + new Vector3(0.01f * f, -0.06f, 0.035f), 0.032f * W, 0.024f * W, arm, b.Secondary.Darken(0.08f), 0.015f, sm);
                }
            }
            b.Stride = 0.78f * Lg;
            b.Height = hp.y + 0.16f * Hs;
            b.Radius = 0.42f * W + 0.05f;
        }

        static void Crawler(CreatureBuilder b)
        {
            var l = b.Look; var m = b.Sdf;
            float L = l.bodyLength, W = l.bodyWidth, Hs = l.headSize, sm = b.Smooth;
            float by = 0.24f * l.legLength;
            b.Body = b.Bone("Body", -1, new Vector3(0, by, 0));
            m.Ellipsoid(new Vector3(0, by + 0.05f, -0.03f), new Vector3(0.25f * W, 0.16f, 0.32f * L), b.Body, b.Secondary, 0.05f, 0.4f);
            m.Ellipsoid(new Vector3(0, by - 0.03f, 0), new Vector3(0.21f * W, 0.09f, 0.29f * L), b.Body, b.Belly, 0.05f, sm);
            m.Ellipsoid(new Vector3(0, by + 0.03f, 0.25f * L), new Vector3(0.19f * W, 0.12f, 0.11f), b.Body, b.Primary, 0.05f, sm);
            Vector3 hp = new Vector3(0, by + 0.01f, 0.36f * L + 0.04f);
            b.Head = b.Bone("Head", b.Body, hp);
            b.HeadPos = hp; b.HeadRadius = 0.11f * Hs;
            m.Ellipsoid(hp, new Vector3(0.12f, 0.1f, 0.1f) * Hs, b.Head, b.Primary, 0.04f, sm);
            b.EyeSize = 0.034f * Hs; b.EyeSpacing = 0.06f * Hs; b.EyeHeight = 0.035f * Hs; b.EyeDepth = 0.08f * Hs;
            float[] zs = { 0.18f * L, 0f, -0.18f * L };
            for (int row = 0; row < 3; row++)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 hip = new Vector3(0.17f * W * s, by - 0.02f, zs[row]);
                int leg = b.Bone("Leg" + row + (s > 0 ? "L" : "R"), -1, hip);
                b.Legs.Add(leg); b.LegPhase.Add(((row + (s > 0 ? 0 : 1)) % 2) * 0.5f);
                Vector3 knee = new Vector3(0.34f * W * s, by + 0.08f, zs[row] * 1.15f);
                Vector3 foot = new Vector3(0.43f * W * s, 0.02f, zs[row] * 1.3f + (row - 1) * -0.03f);
                m.Cone(hip, knee, 0.04f, 0.032f, leg, b.Primary.Darken(0.15f), 0.02f, sm);
                m.Cone(knee, foot, 0.032f, 0.016f, leg, b.Primary.Darken(0.25f), 0.015f, sm);
            }
            b.Sdf.GroundY = 0.002f;
            b.Stride = 0.36f * L;
            b.Height = by + 0.22f;
            b.Radius = 0.4f * Mathf.Max(L, W);
        }

        static void Flyer(CreatureBuilder b)
        {
            var l = b.Look; var m = b.Sdf;
            float L = l.bodyLength, W = l.bodyWidth, Hs = l.headSize, sm = b.Smooth;
            bool ray = b.Has("ray");
            float by = 0.26f;
            b.Body = b.Bone("Body", -1, new Vector3(0, by, 0));
            if (ray)
            {
                m.Ellipsoid(new Vector3(0, by, 0), new Vector3(0.2f * W, 0.08f, 0.28f * L), b.Body, b.Primary, 0.06f, sm);
                m.PaintEllipsoid(new Vector3(0, by - 0.05f, 0), new Vector3(0.18f * W, 0.06f, 0.26f * L), b.Belly, 0.4f);
            }
            else
            {
                m.Ellipsoid(new Vector3(0, by, -0.02f), new Vector3(0.16f * W, 0.17f, 0.19f * L), b.Body, b.Primary, 0.08f, sm);
                m.PaintEllipsoid(new Vector3(0, by - 0.05f, 0.08f), new Vector3(0.12f * W, 0.13f, 0.12f), b.Belly, 0.5f);
            }
            Vector3 hp = ray ? new Vector3(0, by + 0.04f, 0.2f * L) : new Vector3(0, by + 0.19f, 0.07f);
            b.Head = b.Bone("Head", b.Body, hp);
            b.HeadPos = hp; b.HeadRadius = (ray ? 0.09f : 0.15f) * Hs;
            if (!ray) m.Ellipsoid(hp, new Vector3(0.15f, 0.14f, 0.14f) * Hs, b.Head, b.Primary, 0.07f, sm);
            if (b.Has("beak")) m.Cone(hp + new Vector3(0, -0.02f, 0.11f) * Hs, hp + new Vector3(0, -0.04f, 0.2f) * Hs, 0.04f * Hs, 0.006f, b.Head, b.Accent, 0.01f, 1f);
            b.EyeSize = (ray ? 0.03f : 0.048f) * Hs; b.EyeSpacing = (ray ? 0.09f : 0.066f) * Hs; b.EyeHeight = (ray ? 0.01f : 0.025f) * Hs; b.EyeDepth = (ray ? 0.06f : 0.115f) * Hs;
            if (!b.Has("wisp") && !ray)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 hip = new Vector3(0.06f * s, by - 0.12f, 0.02f);
                    int leg = b.Bone(s > 0 ? "FootL" : "FootR", b.Body, hip);
                    b.Legs.Add(leg); b.LegPhase.Add(0f);
                    m.Cone(hip, hip + new Vector3(0, -0.08f, 0.03f), 0.03f, 0.025f, leg, b.Secondary, 0.02f, sm);
                }
            // Tail: a wisp trail, a ray's whip, or a short tuft.
            Vector3 tp = new Vector3(0, by + (ray ? 0f : -0.02f), -0.18f * L);
            int parent = b.Body;
            int n = b.Has("wisp") || ray ? 3 : 1;
            for (int i = 0; i < n; i++)
            {
                int t = b.Bone("Tail" + i, parent, tp);
                b.Tail.Add(t);
                Vector3 next = tp + new Vector3(0, b.Has("wisp") ? 0.05f : -0.01f, -0.12f * l.tailLength);
                m.Cone(tp, next, (0.07f - i * 0.02f) * (ray ? 0.5f : 1f), (0.05f - i * 0.016f) * (ray ? 0.5f : 1f), t, i == n - 1 && b.HasGlow ? b.Glow : b.Primary, 0.04f, sm);
                tp = next; parent = t;
            }
            // Wings (rigid parts on wing bones).
            if (!b.Has("wisp"))
            {
                string kind = b.Has("leafWings") ? "leaf" : b.Has("batWings") ? "bat" : ray ? "fin" : b.Has("featherWings") ? "feather" : (b.Def.Element == ElementId.Forest ? "leaf" : "feather");
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 root = new Vector3((ray ? 0.12f : 0.12f) * W * s, by + (ray ? 0f : 0.07f), -0.02f);
                    int wing = b.Bone(s > 0 ? "WingL" : "WingR", b.Body, root);
                    b.Wings.Add(wing);
                    b.Part(wing, "Wing" + (s > 0 ? "L" : "R"), WingMesh(b, kind, root, s), WingMaterial(kind), true);
                }
            }
            b.Hover = b.Has("lowHover") ? 0.35f : 0.75f;
            b.Stride = 1f;
            b.Height = hp.y + 0.15f * Hs + b.Hover;
            b.Radius = ray ? 0.45f * W : 0.32f;
        }

        static void Hopper(CreatureBuilder b)
        {
            var l = b.Look; var m = b.Sdf;
            float W = l.bodyWidth, L = l.bodyLength, sm = b.Smooth;
            b.Body = b.Bone("Body", -1, new Vector3(0, 0.3f, 0));
            m.Ellipsoid(new Vector3(0, 0.3f, 0), new Vector3(0.3f * W, 0.27f, 0.28f * L), b.Body, b.Primary, 0.08f, sm);
            m.PaintEllipsoid(new Vector3(0, 0.2f, 0.12f), new Vector3(0.22f * W, 0.16f, 0.2f), b.Belly, 0.55f);
            b.Head = b.Body;
            b.HeadPos = new Vector3(0, 0.36f, 0.04f); b.HeadRadius = 0.25f;
            b.EyeSize = 0.05f; b.EyeSpacing = 0.1f; b.EyeHeight = 0.0f; b.EyeDepth = 0.25f * L;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 hip = new Vector3(0.13f * W * s, 0.1f, 0.03f);
                int leg = b.Bone(s > 0 ? "FootL" : "FootR", -1, hip);
                b.Legs.Add(leg); b.LegPhase.Add(s > 0 ? 0f : 0.5f);
                m.Ellipsoid(new Vector3(0.13f * W * s, 0.05f, 0.06f), new Vector3(0.08f, 0.055f, 0.1f), leg, b.Secondary, 0.04f, sm);
            }
            b.Sdf.GroundY = 0.003f;
            b.Stride = 0.5f;
            b.Height = 0.6f;
            b.Radius = 0.34f * W;
        }

        // ------------------------------------------------------------------ features

        static void Features(CreatureBuilder b)
        {
            var m = b.Sdf;
            Vector3 hp = b.HeadPos; float hr = b.HeadRadius;
            int head = b.Head >= 0 ? b.Head : b.Body;
            if (b.Has("horns"))
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 a = hp + new Vector3(0.6f * s, 0.75f, -0.1f) * hr;
                    Vector3 mid = a + new Vector3(0.25f * s, 0.55f, -0.25f) * hr;
                    Vector3 tip = mid + new Vector3(0.05f * s, 0.35f, -0.45f) * hr;
                    m.Cone(a, mid, 0.2f * hr, 0.13f * hr, head, b.Accent, 0.03f * hr * 4f, 0.5f);
                    m.Cone(mid, tip, 0.13f * hr, 0.02f * hr, head, b.Accent.Lighten(0.2f), 0.02f, 0.5f);
                }
            if (b.Has("tusks"))
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 a = hp + new Vector3(0.38f * s, -0.42f, 0.9f) * hr;
                    m.Cone(a, a + new Vector3(0.14f * s, 0.32f, 0.12f) * hr, 0.075f * hr, 0.012f, head, ColorUtil.Hex("#F6EED8"), 0.012f, 1f);
                }
            if (b.Has("spikes") || b.Has("thorns"))
            {
                Color c = b.Has("thorns") ? ColorUtil.Hex("#3F7D2E") : b.Accent;
                Vector3 bp = b.BonePos(b.Body);
                float L = b.Look.bodyLength;
                int n = b.Plan == BodyPlan.Brute ? 5 : 6;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)(n - 1);
                    Vector3 a = b.Plan == BodyPlan.Brute
                        ? bp + new Vector3(Mathf.Lerp(-0.22f, 0.22f, t) * b.Look.bodyWidth, 0.3f - Mathf.Abs(t - 0.5f) * 0.12f, -0.12f)
                        : bp + new Vector3(0, 0.15f - Mathf.Abs(t - 0.5f) * 0.05f, Mathf.Lerp(0.18f, -0.24f, t) * L);
                    float len = 0.09f + Mathf.Sin(t * Mathf.PI) * 0.06f;
                    m.Cone(a, a + new Vector3(0, len, -0.04f), 0.035f, 0.004f, b.Body, c, 0.015f, 0.6f);
                }
            }
            if (b.Has("mane"))
            {
                Vector3 nk = Vector3.Lerp(b.BonePos(b.Body), hp, 0.6f);
                for (int i = 0; i < 9; i++)
                {
                    float a = (i / 8f - 0.5f) * 2.6f;
                    m.Ellipsoid(nk + new Vector3(Mathf.Sin(a) * 0.12f, 0.06f + Mathf.Cos(a) * 0.06f, -0.03f), new Vector3(0.07f, 0.08f, 0.07f), b.Body, b.Secondary, 0.05f, 1f);
                }
            }
            if (b.Has("shell"))
            {
                Vector3 bp = b.BonePos(b.Body);
                m.Ellipsoid(bp + new Vector3(0, 0.1f, -0.01f), new Vector3(0.26f * b.Look.bodyWidth, 0.17f, 0.33f * b.Look.bodyLength), b.Body, b.Secondary, 0.04f, 0.5f);
                m.Ellipsoid(bp + new Vector3(0, 0.0f, 0), new Vector3(0.28f * b.Look.bodyWidth, 0.05f, 0.35f * b.Look.bodyLength), b.Body, b.Accent, 0.03f, 0.5f);
            }
            if (b.Has("snowCap")) m.PaintEllipsoid(b.BonePos(b.Body) + Vector3.up * 0.28f, new Vector3(0.5f, 0.2f, 0.5f), Color.white, 0.4f);
            if (b.Has("mossy"))
            {
                m.PaintEllipsoid(b.BonePos(b.Body) + Vector3.up * 0.3f, new Vector3(0.5f, 0.18f, 0.6f), ColorUtil.Hex("#5E9A36"), 0.6f);
                m.PaintEllipsoid(hp + Vector3.up * hr * 0.8f, new Vector3(1.2f, 0.5f, 1.2f) * hr, ColorUtil.Hex("#6FAF3E"), 0.6f);
            }
            if (b.Has("bark"))
            {
                var rng = new Rng(b.Def.id.GetHashCode());
                Vector3 bp = b.BonePos(b.Body);
                for (int i = 0; i < 26; i++)
                {
                    float a = rng.Range(0f, Mathf.PI * 2f), y = rng.Range(-0.18f, 0.24f);
                    float rx = (y > 0.08f ? 0.33f : 0.26f) * b.Look.bodyWidth, rz = 0.2f;
                    Vector3 p = bp + new Vector3(Mathf.Cos(a) * rx, y, Mathf.Sin(a) * rz);
                    m.Ellipsoid(p, new Vector3(0.05f, rng.Range(0.07f, 0.12f), 0.05f), b.Body, b.Secondary.Darken(rng.Range(0.05f, 0.25f)), 0.035f, 0.25f);
                }
            }
            if (b.Has("rootFeet"))
                foreach (int leg in b.Legs)
                {
                    Vector3 f = b.BonePos(leg); f.y = 0.05f;
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k / 4f * Mathf.PI * 2f + 0.4f;
                        m.Cone(f, f + new Vector3(Mathf.Cos(a) * 0.2f, -0.03f, Mathf.Sin(a) * 0.2f), 0.04f, 0.012f, leg, b.Secondary.Darken(0.25f), 0.03f, 0.3f);
                    }
                }
            if (b.Has("antenna"))
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 a = hp + new Vector3(0.4f * s, 0.7f, 0.2f) * hr, tip = a + new Vector3(0.35f * s, 1.1f, 0.4f) * hr;
                    m.Cone(a, tip, 0.06f * hr, 0.04f * hr, head, b.Secondary, 0.01f, 1f);
                    m.Ellipsoid(tip, Vector3.one * 0.16f * hr, head, b.HasGlow ? b.Glow : b.Accent, 0.01f, 1f);
                }
            if (b.Has("leafCrown")) AddLeafCrown(b, head, hp, hr);
            if (b.Has("antlers")) AddAntlers(b, head, hp, hr);
            if (b.Has("crystals")) AddCrystals(b);
            if (b.Has("gears")) AddGears(b);
            if (b.Has("flame")) b.AfterBuild.Add((rig, bones) => AddFlame(b, rig, bones));
            if (b.Has("wisp") || b.HasGlow) b.AfterBuild.Add((rig, bones) => AddGlow(b, rig, bones));
        }

        static void Pattern(CreatureBuilder b)
        {
            string p = b.Look.pattern;
            if (string.IsNullOrEmpty(p)) return;
            Vector3 bp = b.BonePos(b.Body);
            var rng = new Rng(b.Def.id.GetHashCode() + 3);
            if (p == "spots")
                for (int i = 0; i < 9; i++)
                {
                    Vector3 c = bp + new Vector3(rng.Range(-0.18f, 0.18f), rng.Range(0.05f, 0.18f), rng.Range(-0.25f, 0.25f));
                    b.Sdf.PaintEllipsoid(c, Vector3.one * rng.Range(0.035f, 0.06f), b.Secondary, 0.25f, true);
                }
            else if (p == "stripes")
                for (int i = 0; i < 5; i++)
                {
                    float z = Mathf.Lerp(0.22f, -0.25f, i / 4f) * b.Look.bodyLength;
                    b.Sdf.PaintEllipsoid(bp + new Vector3(0, 0.14f, z), new Vector3(0.3f, 0.12f, 0.025f), b.Secondary, 0.3f);
                }
        }

        static void AddLeafCrown(CreatureBuilder b, int head, Vector3 hp, float hr)
        {
            var mb = new MeshBuilder();
            Color leaf = ColorUtil.Hex("#5FB040"), leafDark = ColorUtil.Hex("#3E8A34");
            for (int i = 0; i < 7; i++)
            {
                float a = (i / 6f - 0.5f) * 2.4f;
                Vector3 baseP = hp + new Vector3(Mathf.Sin(a) * 0.55f, 0.8f, -0.1f + Mathf.Cos(a) * 0.15f) * hr;
                Vector3 dir = new Vector3(Mathf.Sin(a) * 0.6f, 1f, -0.4f).normalized;
                mb.Matrix = Matrix4x4.TRS(baseP + dir * 0.55f * hr, Quaternion.LookRotation(dir, Vector3.forward), Vector3.one);
                mb.Ellipsoid(Vector3.zero, new Vector3(0.35f, 0.06f, 0.65f) * hr, 4, 7, d => d.x > 0 ? leaf : leafDark);
                mb.ResetMatrix();
            }
            mb.Ellipsoid(hp + new Vector3(0, 1.05f, -0.05f) * hr, Vector3.one * 0.2f * hr, 5, 6, _ => ColorUtil.Hex("#FFD7E6"));
            b.Part(head, "LeafCrown", mb, MaterialLibrary.Toon("creature_leaf", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.7f, Paint = 0.5f, Translucency = 0.3f, Wind = 0.4f, DoubleSided = true }));
        }

        static void AddAntlers(CreatureBuilder b, int head, Vector3 hp, float hr)
        {
            var m = b.Sdf;
            Color wood = b.Secondary.Darken(0.1f);
            var leaves = new MeshBuilder();
            Color leaf = ColorUtil.Hex("#5FB040"), leafDark = ColorUtil.Hex("#3E8A34");
            var rng = new Rng(b.Def.id.GetHashCode() + 5);
            void Cluster(Vector3 c, float r)
            {
                for (int k = 0; k < 5; k++)
                {
                    Vector3 d = new Vector3(rng.Range(-1f, 1f), rng.Range(0.2f, 1f), rng.Range(-1f, 1f)).normalized;
                    leaves.Matrix = Matrix4x4.TRS(c + d * r * 0.6f, Quaternion.LookRotation(d, Vector3.up), Vector3.one);
                    leaves.Ellipsoid(Vector3.zero, new Vector3(r * 0.55f, r * 0.12f, r * 0.85f), 4, 7, q => q.x > 0 ? leaf : leafDark);
                    leaves.ResetMatrix();
                }
                leaves.Sphere(c + Vector3.up * r * 0.5f, r * 0.22f, ColorUtil.Hex("#FFD7E6"), 4, 5);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a0 = hp + new Vector3(0.55f * s, 0.75f, -0.1f) * hr;
                Vector3 a1 = a0 + new Vector3(0.45f * s, 0.9f, -0.15f) * hr;
                Vector3 a2 = a1 + new Vector3(0.2f * s, 0.7f, 0.05f) * hr;
                Vector3 side = a1 + new Vector3(0.75f * s, 0.25f, 0.1f) * hr;
                m.Cone(a0, a1, 0.16f * hr, 0.11f * hr, head, wood, 0.03f, 0.3f);
                m.Cone(a1, a2, 0.11f * hr, 0.05f * hr, head, wood, 0.02f, 0.3f);
                m.Cone(a1, side, 0.09f * hr, 0.04f * hr, head, wood, 0.02f, 0.3f);
                Cluster(a2, 0.55f * hr);
                Cluster(side, 0.45f * hr);
            }
            b.Part(head, "AntlerLeaves", leaves, MaterialLibrary.Toon("creature_leaf", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.7f, Paint = 0.5f, Translucency = 0.3f, Wind = 0.4f, DoubleSided = true }));
        }

        static void AddCrystals(CreatureBuilder b)
        {
            Vector3 bp = b.BonePos(b.Body);
            var mb = new MeshBuilder();
            var rng = new Rng(b.Def.id.GetHashCode() + 11);
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = bp + new Vector3(rng.Range(-0.12f, 0.12f), 0.16f + rng.Range(0f, 0.08f), rng.Range(-0.2f, 0.2f)) * Mathf.Max(1f, b.Look.bodyWidth);
                Vector3 dir = new Vector3(rng.Range(-0.4f, 0.4f), 1f, rng.Range(-0.4f, 0.4f)).normalized;
                float h = rng.Range(0.1f, 0.22f);
                mb.Matrix = Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one);
                mb.Cone(Vector3.zero, rng.Range(0.03f, 0.05f), h, 5, b.Accent, b.Glow.Lighten(0.4f));
                mb.ResetMatrix();
            }
            mb.FlatShade();
            b.Part(b.Body, "Crystals", mb, MaterialLibrary.Toon("creature_crystal_" + b.Def.id, new MaterialLibrary.ToonOptions { Color = Color.white, Emission = b.Glow * 0.6f, Outline = 0.7f, Rim = new Color(1, 1, 1, 0.5f) }));
        }

        static void AddGears(CreatureBuilder b)
        {
            Vector3 bp = b.BonePos(b.Body);
            var mb = new MeshBuilder();
            Color brass = b.Accent;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = bp + new Vector3(0.2f * b.Look.bodyWidth * s, 0.04f, 0f);
                mb.Matrix = Matrix4x4.TRS(c, Quaternion.Euler(0, 0, 90), Vector3.one);
                mb.Cylinder(Vector3.zero, 0.08f, 0.03f, 12, brass);
                for (int t = 0; t < 8; t++)
                {
                    float a = t / 8f * Mathf.PI * 2f;
                    mb.Box(new Vector3(Mathf.Cos(a) * 0.09f, 0.015f, Mathf.Sin(a) * 0.09f), new Vector3(0.03f, 0.03f, 0.03f), brass.Darken(0.15f));
                }
                mb.ResetMatrix();
            }
            mb.FlatShade();
            b.Part(b.Body, "Gears", mb, MaterialLibrary.Toon("creature_brass", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.8f, Spec = new Color(1f, 0.9f, 0.6f, 0.6f), Rim = new Color(1f, 0.9f, 0.7f, 0.3f) }));
        }

        static void AddFlame(CreatureBuilder b, CreatureRig rig, Transform[] bones)
        {
            Transform at = b.Tail.Count > 0 ? bones[b.Tail[b.Tail.Count - 1]] : bones[b.Head >= 0 ? b.Head : b.Body];
            Vector3 local = b.Tail.Count > 0 ? new Vector3(0, 0.02f, -0.1f) : new Vector3(0, b.HeadRadius, 0);
            var ps = VfxFactory.ElementAura(at, b.Def.Element);
            if (ps != null) ps.transform.localPosition = local;
        }

        static void AddGlow(CreatureBuilder b, CreatureRig rig, Transform[] bones)
        {
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(bones[b.Body], false);
            light.type = LightType.Point;
            light.color = b.Glow;
            light.range = 3.5f * b.Def.size;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
        }

        static MeshBuilder WingMesh(CreatureBuilder b, string kind, Vector3 root, int side)
        {
            var mb = new MeshBuilder();
            float W = b.Look.bodyWidth;
            switch (kind)
            {
                case "leaf":
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 dir = new Vector3(side, i == 0 ? 0.35f : -0.15f, -0.25f - i * 0.25f).normalized;
                        float len = i == 0 ? 0.32f : 0.24f;
                        mb.Matrix = Matrix4x4.TRS(root + dir * len * 0.5f, Quaternion.LookRotation(dir, Vector3.up), Vector3.one);
                        mb.Ellipsoid(Vector3.zero, new Vector3(len * 0.32f, 0.008f, len * 0.5f), 4, 8, d => Color.Lerp(ColorUtil.Hex("#8FE07A"), ColorUtil.Hex("#4FB04A"), Mathf.Abs(d.x)));
                        mb.ResetMatrix();
                    }
                    break;
                case "bat":
                {
                    Color mem = b.Secondary.Lighten(0.1f);
                    Vector3 tip = root + new Vector3(0.42f * side, 0.1f, -0.06f);
                    Vector3 lower = root + new Vector3(0.3f * side, -0.12f, -0.12f);
                    mb.Triangle(root, tip, lower, mem, mem, mem.Darken(0.2f), true);
                    mb.Triangle(root, lower, root + new Vector3(0.08f * side, -0.08f, -0.1f), mem, mem.Darken(0.2f), mem, true);
                    mb.Tube(new List<Vector3> { root, tip }, new List<float> { 0.018f, 0.008f }, 4, (t, a) => b.Primary.Darken(0.2f), false, false);
                    break;
                }
                case "fin":
                {
                    Color c = b.Primary;
                    Vector3 tip = root + new Vector3(0.38f * W * side, 0.02f, -0.08f);
                    mb.Triangle(root + new Vector3(0, 0, 0.18f), tip, root + new Vector3(0, 0, -0.22f), c, c.Lighten(0.2f), c, true);
                    break;
                }
                default:
                    for (int i = 0; i < 5; i++)
                    {
                        float t = i / 4f;
                        Vector3 dir = new Vector3(side, 0.15f - t * 0.3f, -0.15f - t * 0.5f).normalized;
                        float len = Mathf.Lerp(0.3f, 0.18f, t);
                        mb.Matrix = Matrix4x4.TRS(root + dir * len * 0.5f, Quaternion.LookRotation(dir, Vector3.up), Vector3.one);
                        mb.Ellipsoid(Vector3.zero, new Vector3(0.05f, 0.01f, len * 0.5f), 3, 6, d => i % 2 == 0 ? b.Primary : b.Secondary);
                        mb.ResetMatrix();
                    }
                    break;
            }
            return mb;
        }

        static Material WingMaterial(string kind) => MaterialLibrary.Toon("creature_wing_" + kind, new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = kind == "leaf" ? 0.6f : 0.8f, Paint = 0.5f, Translucency = kind == "leaf" || kind == "bat" ? 0.4f : 0.1f, DoubleSided = true,
            Rim = new Color(1f, 0.95f, 0.85f, 0.25f)
        });

        // ------------------------------------------------------------------ face

        static void Face(CreatureBuilder b)
        {
            int head = b.Head >= 0 ? b.Head : b.Body;
            Vector3 hp = b.HeadPos;
            var dark = ColorUtil.Hex("#2A1E1E");
            bool glowEyes = b.Has("glowEyes");
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = hp + new Vector3(b.EyeSpacing * s, b.EyeHeight, b.EyeDepth);
                float e = b.EyeSize;
                var eb = new MeshBuilder();
                eb.Ellipsoid(Vector3.zero, new Vector3(e, e * 1.12f, e * 0.6f), 8, 10, _ => glowEyes ? b.Glow.Lighten(0.5f) : Color.white);
                eb.Ellipsoid(new Vector3(-0.08f * e * s, -0.06f * e, 0.45f * e), new Vector3(e * 0.66f, e * 0.75f, e * 0.25f), 8, 10, _ => glowEyes ? b.Glow : b.Eye.Lighten(0.15f));
                eb.Ellipsoid(new Vector3(-0.1f * e * s, -0.08f * e, 0.6f * e), new Vector3(e * 0.36f, e * 0.42f, e * 0.15f), 6, 8, _ => glowEyes ? b.Glow.Darken(0.4f) : ColorUtil.Hex("#16121A"));
                b.EyePart(head, c, eb, glowEyes ? MaterialLibrary.Emissive("creature_eye_glow_" + b.Def.id, Color.white, b.Glow * 1.4f) : MaterialLibrary.VertexToon(0.6f));
                var sb = new MeshBuilder();
                sb.Sphere(c + new Vector3(0.25f * e, 0.35f * e, 0.62f * e), e * 0.22f, Color.white, 4, 6);
                b.Part(head, "Shine", sb, MaterialLibrary.Emissive("eye_shine", Color.white, Color.white * 1.4f), false);
            }
            // Brows (grumpy while hostile) — each is a separate node so the rig can tilt it.
            float browY = b.EyeHeight + b.EyeSize * 1.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                var br = new MeshBuilder();
                Vector3 c = hp + new Vector3(b.EyeSpacing * s, browY, b.EyeDepth + b.EyeSize * 0.2f);
                br.Tube(new List<Vector3> { c + new Vector3(-b.EyeSize, 0, 0), c + new Vector3(b.EyeSize, 0, 0) }, new List<float> { b.EyeSize * 0.24f, b.EyeSize * 0.24f }, 5, (t, a) => dark);
                b.Parts.Add(new CreatureBuilder.PartSpec { Bone = head, Name = s > 0 ? "BrowL" : "BrowR", Mesh = br.ToMesh(b.Def.id + "_brow"), Mat = MaterialLibrary.VertexToon(0.4f), Shadows = false, Pivot = c });
            }
            // Mouth lines: frown (hostile) / smile (calmed).
            Vector3 mc = hp + new Vector3(0, b.EyeHeight - b.EyeSize * 1.9f, b.EyeDepth + b.EyeSize * 0.15f);
            if (b.Plan == BodyPlan.Quadruped) mc = hp + new Vector3(0, -0.085f, 0.165f) * (b.HeadRadius / 0.14f);
            float mw = b.EyeSpacing * 0.8f;
            var frown = new MeshBuilder(); var smile = new MeshBuilder();
            var fp = new List<Vector3>(); var sp = new List<Vector3>(); var rr = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float x = Mathf.Lerp(-mw, mw, i / 6f);
                float k = (x / mw) * (x / mw);
                fp.Add(mc + new Vector3(x, -k * mw * 0.35f, -Mathf.Abs(x) * 0.3f));
                sp.Add(mc + new Vector3(x, -mw * 0.25f + k * mw * 0.45f, -Mathf.Abs(x) * 0.3f));
                rr.Add(b.EyeSize * 0.17f);
            }
            frown.Tube(fp, rr, 5, (t, a) => dark);
            smile.Tube(sp, rr, 5, (t, a) => dark);
            b.Parts.Add(new CreatureBuilder.PartSpec { Bone = head, Name = "Frown", Mesh = frown.ToMesh(b.Def.id + "_frown"), Mat = MaterialLibrary.VertexToon(0.3f), Shadows = false });
            b.Parts.Add(new CreatureBuilder.PartSpec { Bone = head, Name = "Smile", Mesh = smile.ToMesh(b.Def.id + "_smile"), Mat = MaterialLibrary.VertexToon(0.3f), Shadows = false });
            // Blush.
            for (int s = -1; s <= 1; s += 2)
                b.Sdf.PaintEllipsoid(hp + new Vector3((b.EyeSpacing + b.EyeSize * 0.9f) * s, b.EyeHeight - b.EyeSize * 1.3f, b.EyeDepth - b.EyeSize * 0.3f), Vector3.one * b.EyeSize * 0.8f, Color.Lerp(b.Primary, ColorUtil.Hex("#FF8FA3"), 0.55f), 0.5f);
        }

        // ------------------------------------------------------------------ assembly

        static CreatureRigBase Instantiate(CreatureBuilder b)
        {
            var def = b.Def;
            var root = new GameObject(def.displayName);
            var rig = root.AddComponent<CreatureRig>();
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            float size = def.size > 0f ? def.size : 1f;
            model.localScale = Vector3.one * size;
            rig.Model = model;
            rig.Plan = b.Plan;
            rig.Size = size;

            var bones = new Transform[b.Bones.Count];
            for (int i = 0; i < b.Bones.Count; i++)
            {
                var spec = b.Bones[i];
                var t = new GameObject(spec.Name).transform;
                t.SetParent(spec.Parent >= 0 ? bones[spec.Parent] : model, false);
                t.localPosition = spec.Pos - (spec.Parent >= 0 ? b.Bones[spec.Parent].Pos : Vector3.zero);
                bones[i] = t;
            }

            // Skinned body.
            var skin = new GameObject("Skin").transform;
            skin.SetParent(model, false);
            string key = "creature_" + def.id;
            if (!SkinCache.TryGetValue(key, out var mesh))
            {
                int cells = def.isBoss ? 110 : 84;
                if (Application.isMobilePlatform) cells = Mathf.RoundToInt(cells * 0.7f);
                var res = SdfSculptor.Build(key, b.Sdf, bones.Length, cells);
                mesh = SdfSculptor.ToSkinnedMesh(key, res, bones, skin);
                SkinCache[key] = mesh;
            }
            var smr = skin.gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[Mathf.Max(0, b.Body)];
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.up * b.Height * 0.5f, Vector3.one * Mathf.Max(b.Height, b.Radius * 2.5f) * 1.6f);
            smr.sharedMaterial = SkinMaterial(b);

            // Rigid parts.
            var eyes = new List<Transform>();
            var brows = new List<Transform>();
            foreach (var p in b.Parts)
            {
                var go = new GameObject(p.Name);
                var parent = bones[Mathf.Clamp(p.Bone, 0, bones.Length - 1)];
                go.transform.SetParent(parent, false);
                Vector3 bonePos = b.Bones[Mathf.Clamp(p.Bone, 0, bones.Length - 1)].Pos;
                bool brow = p.Name.StartsWith("Brow");
                go.transform.localPosition = p.Eye || brow ? p.Pivot - bonePos : -bonePos;
                // Brow meshes are built in model space; a child re-centres them on the pivot node the rig tilts.
                var holder = go;
                if (brow)
                {
                    holder = new GameObject("Mesh");
                    holder.transform.SetParent(go.transform, false);
                    holder.transform.localPosition = -p.Pivot;
                    go.transform.localRotation = Quaternion.Euler(0, 0, (p.Name == "BrowL" ? -1f : 1f) * 20f);
                    brows.Add(go.transform);
                }
                holder.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = holder.AddComponent<MeshRenderer>();
                mr.sharedMaterial = p.Mat;
                mr.shadowCastingMode = p.Shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (p.Eye) eyes.Add(go.transform);
                if (p.Name == "Frown") rig.Frown = go;
                if (p.Name == "Smile") rig.Smile = go;
            }

            rig.Body = bones[Mathf.Max(0, b.Body)];
            rig.Head = b.Head >= 0 ? bones[b.Head] : null;
            rig.Legs = Pick(bones, b.Legs);
            rig.LegPhase = b.LegPhase.ToArray();
            rig.Arms = Pick(bones, b.Arms);
            rig.Wings = Pick(bones, b.Wings);
            rig.Tail = Pick(bones, b.Tail);
            rig.Ears = Pick(bones, b.Ears);
            rig.Eyes = eyes.ToArray();
            rig.Brows = brows.ToArray();
            rig.Stride = b.Stride;
            rig.Hover = b.Hover * size;
            rig.Height = b.Height * size;
            rig.Radius = b.Radius * size;
            rig.BlobShadow = DragonFactory.CreateBlobShadow(root.transform, rig.Radius);
            foreach (var a in b.AfterBuild) a(rig, bones);
            rig.Initialise();
            return rig;
        }

        static Transform[] Pick(Transform[] bones, List<int> idx)
        {
            var t = new Transform[idx.Count];
            for (int i = 0; i < idx.Count; i++) t[i] = bones[idx[i]];
            return t;
        }

        static Material SkinMaterial(CreatureBuilder b) => MaterialLibrary.Toon(b.Smooth < 0.5f ? "creature_scaled" : "creature_skin", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 1.05f, Paint = 0.25f, OutlineTint = 0.35f, Creature = true,
            Rim = new Color(1f, 0.95f, 0.9f, 0.4f), Spec = new Color(1, 1, 1, 0.18f), RampSmooth = 0.14f
        });
    }
}
