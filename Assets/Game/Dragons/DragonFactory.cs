using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Builds a rigged, procedurally modelled baby dragon for any of the eight elements.
    /// Scale baseline: 0.6 world units tall at rest (top of head), feet at local y = 0, facing +Z.
    /// Each body part is its own transform so DragonRig can animate legs, tail, wings, head and eyes.
    /// </summary>
    public static class DragonFactory
    {
        public class Palette
        {
            public Color Body, Belly, Accent, Glow, Eye, Wing, Spike;
        }

        public static Palette PaletteFor(ElementId e)
        {
            var def = GameData.Element(e);
            var p = new Palette
            {
                Body = def?.Primary ?? Color.gray,
                Belly = def?.Secondary ?? Color.white,
                Accent = def?.Accent ?? Color.white,
                Glow = def?.Glow ?? Color.white,
                Eye = def?.Eye ?? Color.black
            };
            p.Wing = Color.Lerp(p.Body, p.Belly, 0.25f);
            p.Spike = p.Accent;
            switch (e)
            {
                case ElementId.Fire: p.Wing = ColorUtil.Hex("#F08A3C"); p.Spike = ColorUtil.Hex("#F6B45A"); break;
                case ElementId.Ice: p.Wing = ColorUtil.Hex("#BFE4FF"); p.Spike = ColorUtil.Hex("#DDF3FF"); break;
                case ElementId.Forest: p.Wing = ColorUtil.Hex("#8CCB4E"); p.Spike = ColorUtil.Hex("#4E9A2C"); break;
                case ElementId.Ghost: p.Wing = ColorUtil.Hex("#5B3F8C"); p.Spike = ColorUtil.Hex("#3A2E4A"); break;
                case ElementId.Rock: p.Wing = ColorUtil.Hex("#C2B394"); p.Spike = ColorUtil.Hex("#8D806B"); break;
                case ElementId.Mechanical: p.Wing = ColorUtil.Hex("#D9A55A"); p.Spike = ColorUtil.Hex("#8E6230"); break;
                case ElementId.Lightning: p.Wing = ColorUtil.Hex("#FBE07A"); p.Spike = ColorUtil.Hex("#FFF6C8"); break;
                case ElementId.Air: p.Wing = ColorUtil.Hex("#FFFFFF"); p.Spike = ColorUtil.Hex("#E9DFC8"); break;
            }
            return p;
        }

        /// <summary>Creates the dragon hierarchy and returns its rig (attached to the root).</summary>
        public static DragonRig Create(ElementId element, string name, float scale = 1f, bool statue = false)
        {
            var pal = PaletteFor(element);
            if (statue)
            {
                Color stone = ColorUtil.Hex("#C9C2B4");
                pal = new Palette { Body = stone, Belly = stone.Lighten(0.15f), Accent = stone.Darken(0.1f), Glow = stone, Eye = stone.Darken(0.3f), Wing = stone.Darken(0.05f), Spike = stone.Darken(0.12f) };
            }

            var root = new GameObject(name);
            var rig = root.AddComponent<DragonRig>();
            rig.Element = element;
            rig.IsStatue = statue;

            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.localScale = Vector3.one * scale;
            rig.Model = model;

            Material bodyMat = statue ? MaterialLibrary.Toon("statue_stone", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.8f, Rim = new Color(1, 1, 1, 0.15f) })
                                      : MaterialLibrary.Toon("dragon_body", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 1.1f, Rim = new Color(1f, 0.97f, 0.9f, 0.45f), Spec = new Color(1, 1, 1, 0.25f) });
            Material glowMat = statue ? bodyMat : MaterialLibrary.Emissive("dragon_glow_" + element, Color.white, pal.Glow * 1.6f, 0f);
            Material eyeShine = statue ? bodyMat : MaterialLibrary.Emissive("eye_shine", Color.white, Color.white * 1.4f, 0f);

            // ---------------------------------------------------------------- body
            var body = Node("Body", model, new Vector3(0, 0.235f, -0.02f));
            rig.Body = body;
            var mb = new MeshBuilder();
            mb.Ellipsoid(Vector3.zero, new Vector3(0.155f, 0.15f, 0.2f), 14, 18, d => BellyBlend(d, pal, 0.0f));
            // Chubby rump.
            mb.Ellipsoid(new Vector3(0, -0.01f, -0.09f), new Vector3(0.15f, 0.135f, 0.14f), 10, 14, d => BellyBlend(d, pal, -0.1f));
            // Neck.
            mb.Tube(new List<Vector3> { new Vector3(0, 0.06f, 0.11f), new Vector3(0, 0.13f, 0.15f), new Vector3(0, 0.17f, 0.18f) },
                new List<float> { 0.09f, 0.075f, 0.07f }, 12, (t, a) => Mathf.Abs(a - 0.75f) < 0.2f ? pal.Belly : pal.Body, false, false);
            AddSpikes(mb, element, pal, true);
            Attach(body, "BodyMesh", mb, bodyMat);
            var bodyGlow = new MeshBuilder();
            AddBodyGlow(bodyGlow, element, pal);
            if (bodyGlow.VertexCount > 0) Attach(body, "BodyGlow", bodyGlow, glowMat);

            // ---------------------------------------------------------------- head
            var neck = Node("Neck", body, new Vector3(0, 0.17f, 0.18f));
            rig.Neck = neck;
            var head = Node("Head", neck, new Vector3(0, 0.0f, 0.0f));
            rig.Head = head;
            var hb = new MeshBuilder();
            Vector3 crown = new Vector3(0, 0.07f, 0.0f);
            hb.Ellipsoid(crown, new Vector3(0.142f, 0.128f, 0.132f), 16, 20, d => d.y < -0.45f ? pal.Belly : pal.Body);
            // Snout + jaw.
            hb.Ellipsoid(new Vector3(0, 0.025f, 0.11f), new Vector3(0.098f, 0.075f, 0.085f), 12, 16,
                d => d.y < -0.15f ? pal.Belly : pal.Body);
            // Cheek blush.
            Color blush = Color.Lerp(pal.Body, ColorUtil.Hex("#FF8FA3"), statue ? 0f : 0.55f);
            hb.Ellipsoid(new Vector3(0.088f, 0.03f, 0.095f), new Vector3(0.028f, 0.018f, 0.012f), 6, 8, _ => blush);
            hb.Ellipsoid(new Vector3(-0.088f, 0.03f, 0.095f), new Vector3(0.028f, 0.018f, 0.012f), 6, 8, _ => blush);
            // Nostrils.
            Color dark = pal.Body.Darken(0.6f);
            hb.Ellipsoid(new Vector3(0.026f, 0.058f, 0.188f), new Vector3(0.008f, 0.006f, 0.006f), 4, 6, _ => dark);
            hb.Ellipsoid(new Vector3(-0.026f, 0.058f, 0.188f), new Vector3(0.008f, 0.006f, 0.006f), 4, 6, _ => dark);
            // Smile.
            var smile = new List<Vector3>();
            var smileR = new List<float>();
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                float x = Mathf.Lerp(-0.05f, 0.05f, t);
                smile.Add(new Vector3(x, 0.0f + Mathf.Pow(Mathf.Abs(x) / 0.05f, 2f) * 0.018f, 0.183f - Mathf.Abs(x) * 0.55f));
                smileR.Add(0.0045f);
            }
            hb.Tube(smile, smileR, 5, (t, a) => dark);
            AddHorns(hb, element, pal);
            AddHeadCrest(hb, element, pal);
            Attach(head, "HeadMesh", hb, bodyMat);
            var headGlow = new MeshBuilder();
            AddHeadGlow(headGlow, element, pal);
            if (headGlow.VertexCount > 0) Attach(head, "HeadGlow", headGlow, glowMat);

            // Eyes (separate so they can blink).
            rig.Eyes = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? 1f : -1f;
                var eye = Node(s == 0 ? "EyeL" : "EyeR", head, new Vector3(0.062f * side, 0.085f, 0.105f));
                eye.localRotation = Quaternion.Euler(0, 14f * side, 0);
                var eb = new MeshBuilder();
                Color sclera = statue ? pal.Body : Color.white;
                eb.Ellipsoid(Vector3.zero, new Vector3(0.047f, 0.056f, 0.03f), 10, 14, _ => sclera);
                if (!statue)
                {
                    Color irisTop = pal.Eye.Darken(0.35f), irisBottom = pal.Eye.Lighten(0.25f);
                    eb.Ellipsoid(new Vector3(0, -0.004f, 0.019f), new Vector3(0.037f, 0.045f, 0.014f), 10, 14,
                        d => Color.Lerp(irisBottom, irisTop, d.y * 0.5f + 0.5f));
                    eb.Ellipsoid(new Vector3(0, -0.004f, 0.029f), new Vector3(0.019f, 0.027f, 0.007f), 8, 10, _ => ColorUtil.Hex("#140A12"));
                }
                Attach(eye, "Eye", eb, bodyMat, false);
                if (!statue)
                {
                    var sb = new MeshBuilder();
                    sb.Sphere(new Vector3(-0.012f * side + 0.004f, 0.017f, 0.034f), 0.0115f, Color.white, 6, 8);
                    sb.Sphere(new Vector3(0.012f * side, -0.016f, 0.034f), 0.0065f, Color.white, 5, 6);
                    Attach(eye, "Shine", sb, eyeShine, false);
                }
                rig.Eyes[s] = eye;
            }

            // ---------------------------------------------------------------- legs
            rig.Legs = new Transform[4];
            Vector3[] hips =
            {
                new Vector3(0.1f, 0.0f, 0.1f), new Vector3(-0.1f, 0.0f, 0.1f),
                new Vector3(0.11f, -0.01f, -0.12f), new Vector3(-0.11f, -0.01f, -0.12f)
            };
            for (int i = 0; i < 4; i++)
            {
                var leg = Node("Leg" + i, body, hips[i]);
                var lb = new MeshBuilder();
                bool front = i < 2;
                float hipY = 0.235f + hips[i].y; // height of hip above ground
                lb.Ellipsoid(new Vector3(0, -0.02f, 0), new Vector3(0.065f, 0.075f, front ? 0.065f : 0.08f), 8, 10, d => pal.Body);
                lb.Tube(new List<Vector3> { new Vector3(0, -0.04f, 0), new Vector3(0, -hipY + 0.06f, 0.012f) },
                    new List<float> { 0.055f, 0.045f }, 10, (t, a) => pal.Body, false, false);
                lb.Ellipsoid(new Vector3(0, -hipY + 0.028f, 0.03f), new Vector3(0.05f, 0.032f, 0.065f), 8, 10, d => d.y < -0.3f ? pal.Belly : pal.Body);
                Color claw = statue ? pal.Accent : ColorUtil.Hex("#FFF6E2");
                for (int c = -1; c <= 1; c++)
                    lb.Ellipsoid(new Vector3(c * 0.024f, -hipY + 0.012f, 0.09f), new Vector3(0.011f, 0.011f, 0.016f), 4, 6, _ => claw);
                Attach(leg, "LegMesh", lb, bodyMat);
                rig.Legs[i] = leg;
            }
            rig.LegLength = 0.2f;

            // ---------------------------------------------------------------- tail chain
            const int tailSegs = 6;
            rig.Tail = new Transform[tailSegs];
            Transform parent = body;
            Vector3 localStart = new Vector3(0, -0.03f, -0.2f);
            float segLen = 0.075f;
            for (int i = 0; i < tailSegs; i++)
            {
                var seg = Node("Tail" + i, parent, i == 0 ? localStart : new Vector3(0, 0, -segLen));
                seg.localRotation = Quaternion.Euler(i == 0 ? 18f : (i < 3 ? 6f : -14f), 0, 0);
                float r0 = Mathf.Lerp(0.075f, 0.016f, i / (float)tailSegs);
                float r1 = Mathf.Lerp(0.075f, 0.016f, (i + 1) / (float)tailSegs);
                var tb = new MeshBuilder();
                tb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, 0, -segLen * 1.05f) }, new List<float> { r0, r1 }, 10,
                    (t, a) => Mathf.Abs(a - 0.75f) < 0.18f ? pal.Belly : pal.Body, false, false, Vector3.up);
                tb.Sphere(Vector3.zero, r0, pal.Body, 6, 10);
                if (i % 2 == 0 && i < tailSegs - 1) AddTailSpike(tb, element, pal, r0);
                if (i == tailSegs - 1) AddTailTip(tb, element, pal, new Vector3(0, 0, -segLen));
                Attach(seg, "TailMesh", tb, bodyMat);
                if (i == tailSegs - 1)
                {
                    var tg = new MeshBuilder();
                    AddTailGlow(tg, element, pal, new Vector3(0, 0, -segLen));
                    if (tg.VertexCount > 0) Attach(seg, "TailGlow", tg, glowMat);
                    rig.TailTip = seg;
                }
                rig.Tail[i] = seg;
                parent = seg;
            }

            // ---------------------------------------------------------------- wings
            rig.Wings = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? 1f : -1f;
                var wing = Node(s == 0 ? "WingL" : "WingR", body, new Vector3(0.09f * side, 0.11f, 0.03f));
                var wb = new MeshBuilder();
                BuildWing(wb, element, pal, side);
                Attach(wing, "WingMesh", wb, bodyMat);
                rig.Wings[s] = wing;
            }

            // Blob shadow under the dragon for grounding at a distance.
            if (!statue) rig.BlobShadow = CreateBlobShadow(root.transform, 0.32f * scale);

            rig.Initialise();
            return rig;
        }

        // ------------------------------------------------------------------ helpers

        static Transform Node(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static void Attach(Transform node, string name, MeshBuilder mb, Material mat, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(node, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static Transform CreateBlobShadow(Transform parent, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "BlobShadow";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, 0.02f, 0);
            go.transform.localRotation = Quaternion.Euler(90, 0, 0);
            go.transform.localScale = Vector3.one * radius * 2f;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialLibrary.SharedMarker("blob_shadow", new Color(0.05f, 0.08f, 0.1f, 0.35f), Color.clear, 2f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        static Color BellyBlend(Vector3 d, Palette pal, float bias)
        {
            // Cream belly underneath and up the chest.
            float belly = Mathf.Clamp01((-d.y + 0.15f + bias) * 2.2f) * Mathf.Clamp01(1f - Mathf.Abs(d.x) * 1.4f);
            belly = Mathf.Max(belly, Mathf.Clamp01((d.z - 0.55f) * 3f) * Mathf.Clamp01(0.4f - d.y) * Mathf.Clamp01(1f - Mathf.Abs(d.x) * 1.8f));
            return Color.Lerp(pal.Body, pal.Belly, MathUtil.Smooth(0.35f, 0.65f, belly));
        }

        static void AddHorns(MeshBuilder mb, ElementId e, Palette pal)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 b = new Vector3(0.062f * s, 0.16f, -0.025f);
                List<Vector3> pts;
                List<float> rad;
                Color hc = e == ElementId.Rock ? pal.Accent : e == ElementId.Ghost ? ColorUtil.Hex("#2A2233") : pal.Accent;
                if (e == ElementId.Lightning)
                {
                    pts = new List<Vector3> { b, b + new Vector3(0.02f * s, 0.05f, -0.03f), b + new Vector3(0.0f * s, 0.075f, -0.06f), b + new Vector3(0.03f * s, 0.12f, -0.09f) };
                    rad = new List<float> { 0.026f, 0.018f, 0.014f, 0.002f };
                    hc = ColorUtil.Hex("#FFF6C8");
                }
                else if (e == ElementId.Rock)
                {
                    pts = new List<Vector3> { b, b + new Vector3(0.015f * s, 0.04f, -0.03f), b + new Vector3(0.02f * s, 0.06f, -0.07f) };
                    rad = new List<float> { 0.032f, 0.026f, 0.012f };
                }
                else if (e == ElementId.Air)
                {
                    pts = new List<Vector3> { b, b + new Vector3(0.01f * s, 0.04f, -0.04f), b + new Vector3(0.012f * s, 0.055f, -0.09f) };
                    rad = new List<float> { 0.02f, 0.013f, 0.002f };
                }
                else
                {
                    pts = new List<Vector3> { b, b + new Vector3(0.018f * s, 0.06f, -0.035f), b + new Vector3(0.026f * s, 0.095f, -0.095f), b + new Vector3(0.02f * s, 0.105f, -0.145f) };
                    rad = new List<float> { 0.03f, 0.022f, 0.012f, 0.002f };
                }
                mb.Tube(pts, rad, 8, (t, a) => Color.Lerp(hc, hc.Lighten(0.25f), t), true, false);
                // Little ear fins on the side of the head.
                if (e != ElementId.Mechanical)
                {
                    Vector3 ear = new Vector3(0.125f * s, 0.09f, -0.03f);
                    mb.Triangle(ear, ear + new Vector3(0.06f * s, 0.05f, -0.05f), ear + new Vector3(0.0f, -0.03f, -0.06f), pal.Body, pal.Accent, pal.Body, true);
                }
            }
        }

        static void AddHeadCrest(MeshBuilder mb, ElementId e, Palette pal)
        {
            switch (e)
            {
                case ElementId.Forest:
                    for (int i = 0; i < 3; i++)
                        Leaf(mb, new Vector3((i - 1) * 0.035f, 0.19f - Mathf.Abs(i - 1) * 0.02f, -0.02f - i * 0.02f),
                            Quaternion.Euler(-35f - i * 10f, (i - 1) * 25f, 0), 0.09f - Mathf.Abs(i - 1) * 0.015f, pal.Spike, pal.Body.Lighten(0.2f));
                    // Tiny flower behind the right horn.
                    for (int p = 0; p < 5; p++)
                    {
                        float a = p / 5f * Mathf.PI * 2f;
                        mb.Ellipsoid(new Vector3(-0.1f + Mathf.Cos(a) * 0.016f, 0.17f + Mathf.Sin(a) * 0.016f, 0.0f), new Vector3(0.013f, 0.013f, 0.006f), 4, 6, _ => ColorUtil.Hex("#FF8FC0"));
                    }
                    mb.Sphere(new Vector3(-0.1f, 0.17f, 0.006f), 0.009f, ColorUtil.Hex("#FFE066"), 4, 6);
                    break;
                case ElementId.Fire:
                    for (int i = 0; i < 3; i++)
                        Flame(mb, new Vector3(0, 0.185f - i * 0.025f, -0.03f - i * 0.04f), 0.07f - i * 0.012f, pal.Spike, ColorUtil.Hex("#FFE08A"));
                    break;
                case ElementId.Ice:
                    for (int i = -1; i <= 1; i++)
                        Crystal(mb, new Vector3(i * 0.04f, 0.18f - Mathf.Abs(i) * 0.02f, -0.04f), Quaternion.Euler(-30, 0, -i * 25f), 0.022f, 0.09f - Mathf.Abs(i) * 0.02f, pal.Spike, Color.white);
                    break;
                case ElementId.Ghost:
                    for (int i = -1; i <= 1; i++)
                        mb.Tube(new List<Vector3> { new Vector3(i * 0.03f, 0.18f, -0.03f), new Vector3(i * 0.05f, 0.24f, -0.07f), new Vector3(i * 0.07f, 0.26f, -0.13f) },
                            new List<float> { 0.02f, 0.012f, 0.002f }, 6, (t, a) => Color.Lerp(pal.Spike, pal.Accent, t), true, false);
                    break;
                case ElementId.Rock:
                    for (int i = 0; i < 4; i++)
                        mb.Ellipsoid(new Vector3((i % 2 == 0 ? 1 : -1) * 0.03f * (i / 2 + 1), 0.185f - i * 0.01f, -0.03f - i * 0.02f), new Vector3(0.03f, 0.024f, 0.028f), 5, 6, _ => pal.Spike);
                    break;
                case ElementId.Mechanical:
                    // Rivet band + antenna stem (bulb is in glow mesh).
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Mathf.Lerp(-1.1f, 1.1f, i / 6f);
                        mb.Sphere(new Vector3(Mathf.Sin(a) * 0.12f, 0.14f + Mathf.Cos(a) * 0.04f, Mathf.Cos(a) * 0.05f - 0.03f), 0.01f, pal.Accent, 4, 6);
                    }
                    mb.Tube(new List<Vector3> { new Vector3(0, 0.19f, -0.02f), new Vector3(0.01f, 0.25f, -0.04f), new Vector3(0.02f, 0.28f, -0.03f) },
                        new List<float> { 0.008f, 0.006f, 0.005f }, 6, (t, a) => pal.Accent);
                    break;
                case ElementId.Lightning:
                    for (int i = 0; i < 3; i++)
                        Zigzag(mb, new Vector3((i - 1) * 0.03f, 0.18f, -0.03f - i * 0.02f), 0.08f - Mathf.Abs(i - 1) * 0.02f, pal.Spike, (i - 1) * 20f);
                    break;
                case ElementId.Air:
                    for (int i = 0; i < 5; i++)
                        Feather(mb, new Vector3((i - 2) * 0.02f, 0.18f, -0.02f - Mathf.Abs(i - 2) * 0.01f), Quaternion.Euler(-40f, (i - 2) * 18f, 0), 0.1f - Mathf.Abs(i - 2) * 0.015f, pal.Spike, Color.white);
                    break;
            }
        }

        static void AddHeadGlow(MeshBuilder mb, ElementId e, Palette pal)
        {
            switch (e)
            {
                case ElementId.Mechanical:
                    mb.Sphere(new Vector3(0.02f, 0.29f, -0.03f), 0.018f, Color.white, 6, 8);
                    break;
                case ElementId.Ghost:
                    // Glowing rune marks on the forehead.
                    mb.Ellipsoid(new Vector3(0, 0.155f, 0.075f), new Vector3(0.018f, 0.01f, 0.008f), 4, 6, _ => Color.white);
                    mb.Ellipsoid(new Vector3(0.03f, 0.14f, 0.07f), new Vector3(0.008f, 0.008f, 0.006f), 4, 6, _ => Color.white);
                    mb.Ellipsoid(new Vector3(-0.03f, 0.14f, 0.07f), new Vector3(0.008f, 0.008f, 0.006f), 4, 6, _ => Color.white);
                    break;
            }
        }

        static void AddSpikes(MeshBuilder mb, ElementId e, Palette pal, bool back)
        {
            // Spine ridge from the neck down the back.
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                Vector3 p = new Vector3(0, 0.15f - t * 0.03f - Mathf.Pow(t, 2) * 0.03f, 0.12f - t * 0.3f);
                float size = Mathf.Lerp(0.065f, 0.045f, t);
                switch (e)
                {
                    case ElementId.Forest: Leaf(mb, p, Quaternion.Euler(-60f, 0, 0), size * 1.25f, pal.Spike, pal.Spike.Lighten(0.3f)); break;
                    case ElementId.Fire: Flame(mb, p, size, pal.Spike, ColorUtil.Hex("#FFE08A")); break;
                    case ElementId.Ice: Crystal(mb, p, Quaternion.Euler(-40f, 0, 0), size * 0.32f, size * 1.2f, pal.Spike, Color.white); break;
                    case ElementId.Ghost: Spike(mb, p, size * 1.1f, pal.Spike, pal.Accent); break;
                    case ElementId.Rock: mb.Ellipsoid(p, new Vector3(size * 0.6f, size * 0.45f, size * 0.55f), 5, 6, _ => pal.Spike); break;
                    case ElementId.Mechanical: GearTooth(mb, p, size, pal.Spike); break;
                    case ElementId.Lightning: Zigzag(mb, p, size * 1.1f, pal.Spike, 0); break;
                    case ElementId.Air: Feather(mb, p, Quaternion.Euler(-70f, 0, 0), size * 1.4f, pal.Spike, Color.white); break;
                }
            }
        }

        static void AddBodyGlow(MeshBuilder mb, ElementId e, Palette pal)
        {
            switch (e)
            {
                case ElementId.Mechanical:
                    // Glowing chest core.
                    mb.Ellipsoid(new Vector3(0, 0.0f, 0.185f), new Vector3(0.04f, 0.04f, 0.015f), 8, 10, _ => Color.white);
                    break;
                case ElementId.Fire:
                    // Warm ember cracks on the belly sides.
                    for (int i = 0; i < 4; i++)
                        mb.Ellipsoid(new Vector3((i % 2 == 0 ? 1 : -1) * 0.13f, -0.02f - i * 0.01f, 0.06f - i * 0.05f), new Vector3(0.008f, 0.02f, 0.012f), 4, 6, _ => Color.white);
                    break;
                case ElementId.Lightning:
                    for (int i = 0; i < 3; i++)
                        mb.Ellipsoid(new Vector3(0.14f, 0.02f - i * 0.025f, 0.02f - i * 0.05f), new Vector3(0.006f, 0.02f, 0.006f), 4, 6, _ => Color.white);
                    break;
                case ElementId.Ghost:
                    for (int i = 0; i < 3; i++)
                        mb.Ellipsoid(new Vector3(-0.145f, 0.02f - i * 0.02f, 0.03f - i * 0.06f), new Vector3(0.006f, 0.014f, 0.014f), 4, 6, _ => Color.white);
                    break;
            }
        }

        static void AddTailSpike(MeshBuilder mb, ElementId e, Palette pal, float r)
        {
            Vector3 p = new Vector3(0, r * 0.85f, -0.03f);
            switch (e)
            {
                case ElementId.Forest: Leaf(mb, p, Quaternion.Euler(-80f, 0, 0), r * 1.1f, pal.Spike, pal.Spike.Lighten(0.3f)); break;
                case ElementId.Fire: Flame(mb, p, r * 0.9f, pal.Spike, ColorUtil.Hex("#FFE08A")); break;
                case ElementId.Ice: Crystal(mb, p, Quaternion.Euler(-60f, 0, 0), r * 0.3f, r * 1.1f, pal.Spike, Color.white); break;
                case ElementId.Rock: mb.Ellipsoid(p, Vector3.one * r * 0.45f, 4, 6, _ => pal.Spike); break;
                case ElementId.Mechanical: GearTooth(mb, p, r * 0.8f, pal.Spike); break;
                case ElementId.Lightning: Zigzag(mb, p, r, pal.Spike, 0); break;
                case ElementId.Air: Feather(mb, p, Quaternion.Euler(-80f, 0, 0), r * 1.3f, pal.Spike, Color.white); break;
                default: Spike(mb, p, r, pal.Spike, pal.Accent); break;
            }
        }

        static void AddTailTip(MeshBuilder mb, ElementId e, Palette pal, Vector3 tip)
        {
            switch (e)
            {
                case ElementId.Forest:
                    Leaf(mb, tip + new Vector3(0, 0.01f, -0.02f), Quaternion.Euler(-10f, 0, 0), 0.12f, pal.Spike, pal.Body.Lighten(0.25f));
                    break;
                case ElementId.Ice:
                    Crystal(mb, tip, Quaternion.Euler(-100f, 0, 0), 0.025f, 0.09f, pal.Spike, Color.white);
                    break;
                case ElementId.Rock:
                    mb.Ellipsoid(tip, new Vector3(0.05f, 0.045f, 0.055f), 6, 8, _ => pal.Spike);
                    break;
                case ElementId.Mechanical:
                    Gear(mb, tip + new Vector3(0, 0, -0.02f), 0.05f, pal.Accent, pal.Spike);
                    break;
                case ElementId.Lightning:
                    Zigzag(mb, tip, 0.1f, pal.Spike, 90f);
                    break;
                case ElementId.Air:
                    for (int i = -2; i <= 2; i++)
                        Feather(mb, tip, Quaternion.Euler(-100f + Mathf.Abs(i) * 6f, i * 22f, 0), 0.11f, pal.Spike, Color.white);
                    break;
                case ElementId.Ghost:
                    mb.Tube(new List<Vector3> { tip, tip + new Vector3(0, 0.03f, -0.05f), tip + new Vector3(0, 0.07f, -0.07f) },
                        new List<float> { 0.02f, 0.015f, 0.002f }, 6, (t, a) => Color.Lerp(pal.Body, pal.Accent, t));
                    break;
                case ElementId.Fire:
                    break; // the flame tip is emissive (glow mesh)
            }
        }

        static void AddTailGlow(MeshBuilder mb, ElementId e, Palette pal, Vector3 tip)
        {
            switch (e)
            {
                case ElementId.Fire:
                    Flame(mb, tip + new Vector3(0, -0.01f, 0), 0.1f, Color.white, Color.white, true);
                    break;
                case ElementId.Ghost:
                    mb.Sphere(tip + new Vector3(0, 0.075f, -0.075f), 0.018f, Color.white, 6, 8);
                    break;
                case ElementId.Lightning:
                    mb.Sphere(tip, 0.016f, Color.white, 6, 8);
                    break;
            }
        }

        static void BuildWing(MeshBuilder mb, ElementId e, Palette pal, float side)
        {
            // Bones: shoulder → elbow → three fingers. Folded "rest" shape; DragonRig rotates the whole wing.
            Vector3 shoulder = Vector3.zero;
            Vector3 elbow = new Vector3(0.1f * side, 0.09f, -0.04f);
            Vector3[] tips =
            {
                new Vector3(0.24f * side, 0.15f, -0.1f),
                new Vector3(0.22f * side, 0.06f, -0.17f),
                new Vector3(0.14f * side, -0.01f, -0.19f)
            };
            Color bone = e == ElementId.Mechanical ? pal.Spike : pal.Body;
            mb.Tube(new List<Vector3> { shoulder, elbow }, new List<float> { 0.024f, 0.017f }, 6, (t, a) => bone);
            foreach (var tp in tips)
                mb.Tube(new List<Vector3> { elbow, tp }, new List<float> { 0.012f, 0.004f }, 5, (t, a) => bone);
            mb.Sphere(elbow, 0.018f, bone, 5, 6);
            // Thumb claw.
            mb.Ellipsoid(elbow + new Vector3(0.01f * side, 0.02f, 0.01f), new Vector3(0.008f, 0.012f, 0.008f), 4, 5, _ => ColorUtil.Hex("#FFF6E2"));

            Color mem = pal.Wing;
            Color memEdge = e == ElementId.Air ? Color.white : pal.Wing.Lighten(0.2f);
            Vector3 root = new Vector3(0.02f * side, -0.02f, -0.06f);
            // Membrane panels with a scalloped trailing edge.
            Vector3 prev = elbow;
            for (int i = 0; i < tips.Length; i++)
            {
                Vector3 next = tips[i];
                mb.Triangle(prev, next, root, i == 0 ? mem : memEdge, memEdge, mem, true);
                prev = next;
            }
            mb.Triangle(shoulder, elbow, root, mem, mem, mem, true);
            mb.Triangle(prev, root + new Vector3(0.02f * side, 0, -0.08f), root, memEdge, mem, mem, true);
            if (e == ElementId.Air)
            {
                // Feathered trailing edge.
                for (int i = 0; i < 6; i++)
                {
                    float t = i / 5f;
                    Vector3 p = Vector3.Lerp(tips[0], tips[2], t);
                    Feather(mb, p, Quaternion.LookRotation(new Vector3(0.3f * side, -0.6f, -1f)), 0.07f, Color.white, pal.Spike);
                }
            }
            if (e == ElementId.Mechanical)
            {
                for (int i = 0; i < 3; i++)
                    mb.Sphere(Vector3.Lerp(elbow, tips[i], 0.5f), 0.008f, pal.Accent, 4, 5);
            }
        }

        // ------------------------------------------------------------------ decoration shapes

        static void Leaf(MeshBuilder mb, Vector3 pos, Quaternion rot, float length, Color c, Color vein, bool unused = false)
        {
            // Leaf blade lying along local +Y.
            int n = 6;
            var left = new Vector3[n + 1];
            var right = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float w = Mathf.Sin(t * Mathf.PI) * length * 0.32f * (1f - t * 0.25f);
                float curl = Mathf.Sin(t * Mathf.PI) * length * 0.08f;
                left[i] = pos + rot * new Vector3(-w, t * length, curl);
                right[i] = pos + rot * new Vector3(w, t * length, curl);
            }
            Vector3 mid0 = pos;
            for (int i = 0; i < n; i++)
            {
                Vector3 m0 = Vector3.Lerp(left[i], right[i], 0.5f);
                Vector3 m1 = Vector3.Lerp(left[i + 1], right[i + 1], 0.5f);
                m0 += rot * new Vector3(0, 0, length * 0.03f);
                m1 += rot * new Vector3(0, 0, length * 0.03f);
                mb.Quad(left[i], left[i + 1], m1, m0, c, true);
                mb.Quad(m0, m1, right[i + 1], right[i], Color.Lerp(c, vein, 0.25f), true);
            }
        }

        static void Flame(MeshBuilder mb, Vector3 pos, float size, Color c, Color tip, bool glow = false)
        {
            var pts = new List<Vector3> { pos, pos + new Vector3(0, size * 0.35f, -size * 0.1f), pos + new Vector3(0, size * 0.7f, -size * 0.3f), pos + new Vector3(0, size, -size * 0.55f) };
            var rad = new List<float> { size * 0.32f, size * 0.26f, size * 0.15f, 0.001f };
            mb.Tube(pts, rad, 8, (t, a) => Color.Lerp(c, tip, t), true, false);
        }

        static void Crystal(MeshBuilder mb, Vector3 pos, Quaternion rot, float radius, float height, Color c, Color tip)
        {
            var saved = mb.Matrix;
            mb.Matrix = saved * Matrix4x4.TRS(pos, rot, Vector3.one);
            var prof = new List<Vector2> { new Vector2(radius * 0.6f, 0), new Vector2(radius, height * 0.25f), new Vector2(radius * 0.85f, height * 0.7f), new Vector2(0.0005f, height) };
            mb.Lathe(prof, 5, (t, u) => Color.Lerp(c, tip, t));
            mb.Matrix = saved;
        }

        static void Spike(MeshBuilder mb, Vector3 pos, float size, Color c, Color tip)
        {
            mb.Tube(new List<Vector3> { pos, pos + new Vector3(0, size * 0.6f, -size * 0.25f), pos + new Vector3(0, size, -size * 0.6f) },
                new List<float> { size * 0.35f, size * 0.18f, 0.001f }, 6, (t, a) => Color.Lerp(c, tip, t), true, false);
        }

        static void Zigzag(MeshBuilder mb, Vector3 pos, float size, Color c, float yaw)
        {
            Quaternion r = Quaternion.Euler(0, yaw, 0);
            var pts = new List<Vector3>
            {
                pos, pos + r * new Vector3(size * 0.25f, size * 0.35f, -size * 0.1f), pos + r * new Vector3(-size * 0.1f, size * 0.55f, -size * 0.2f),
                pos + r * new Vector3(size * 0.2f, size, -size * 0.35f)
            };
            mb.Tube(pts, new List<float> { size * 0.22f, size * 0.17f, size * 0.12f, 0.001f }, 5, (t, a) => Color.Lerp(c, Color.white, t * 0.5f), true, false);
        }

        static void Feather(MeshBuilder mb, Vector3 pos, Quaternion rot, float length, Color c, Color edge)
        {
            int n = 5;
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1) / (float)n;
                float w0 = Mathf.Sin(t0 * Mathf.PI * 0.9f + 0.15f) * length * 0.22f;
                float w1 = Mathf.Sin(t1 * Mathf.PI * 0.9f + 0.15f) * length * 0.22f;
                Vector3 a = pos + rot * new Vector3(-w0, t0 * length, 0);
                Vector3 b = pos + rot * new Vector3(-w1, t1 * length, 0);
                Vector3 cc = pos + rot * new Vector3(w1, t1 * length, 0);
                Vector3 d = pos + rot * new Vector3(w0, t0 * length, 0);
                mb.Quad(a, b, cc, d, Color.Lerp(c, edge, t0), true);
            }
        }

        static void GearTooth(MeshBuilder mb, Vector3 pos, float size, Color c)
        {
            mb.Box(pos + new Vector3(0, size * 0.3f, 0), new Vector3(size * 0.25f, size * 0.6f, size * 0.5f), c, c.Lighten(0.2f));
        }

        static void Gear(MeshBuilder mb, Vector3 center, float radius, Color c, Color hub)
        {
            var saved = mb.Matrix;
            mb.Matrix = saved * Matrix4x4.TRS(center, Quaternion.Euler(90, 0, 0), Vector3.one);
            mb.Cylinder(new Vector3(0, -0.012f, 0), radius * 0.75f, 0.024f, 14, c);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                var m = mb.Matrix;
                mb.Matrix = m * Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * radius * 0.85f, 0, Mathf.Sin(a) * radius * 0.85f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one);
                mb.Box(Vector3.zero, new Vector3(radius * 0.3f, 0.022f, radius * 0.25f), c, c.Lighten(0.15f));
                mb.Matrix = m;
            }
            mb.Cylinder(new Vector3(0, -0.016f, 0), radius * 0.25f, 0.032f, 10, hub);
            mb.Matrix = saved;
        }
    }
}
