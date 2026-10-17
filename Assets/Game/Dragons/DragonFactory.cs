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
            // An imported image-to-3D model (if present) supplies the look; the procedural rig still animates it.
            var imported = DragonModelImport.TryCreate(element, name, scale, statue);
            if (imported != null) return imported;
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

            Material skinMat = statue
                ? MaterialLibrary.Toon("statue_skin", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.8f, Rim = new Color(1, 1, 1, 0.15f), Creature = true, Paint = 0.5f })
                : MaterialLibrary.Toon("dragon_skin", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 1.0f, Paint = 0.1f, OutlineTint = 0.4f, Rim = new Color(1f, 0.97f, 0.9f, 0.4f), Spec = new Color(1, 1, 1, 0.16f), Creature = true, Shade = new Color(0.7f, 0.72f, 0.86f) });
            Material partsMat = statue ? skinMat : MaterialLibrary.Toon("dragon_body", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.9f, Paint = 0.15f, OutlineTint = 0.35f, Rim = new Color(1f, 0.97f, 0.9f, 0.4f), Spec = new Color(1, 1, 1, 0.2f) });
            Material glowMat = statue ? skinMat : MaterialLibrary.Emissive("dragon_glow_" + element, Color.white, pal.Glow * 1.6f, 0f);
            Material leafMat = MaterialLibrary.Toon("dragon_leaf", new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.LeafBlade(), AlphaClip = true, DoubleSided = true, Outline = 0f, Translucency = 0.45f, Paint = 0.3f,
                RampSmooth = 0.2f, Shade = new Color(0.62f, 0.76f, 0.7f), Rim = new Color(1f, 0.97f, 0.85f, 0.25f)
            });
            Material earMat = MaterialLibrary.Toon("dragon_ear", new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.LeafBlade(), AlphaClip = true, Outline = 0f, Translucency = 0.5f, Paint = 0.1f, RampSmooth = 0.2f, Rim = new Color(1f, 0.9f, 0.85f, 0.3f)
            });
            Material wingMat = MaterialLibrary.Toon("dragon_wing_membrane", new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.WingMembrane(), DoubleSided = true, Outline = 0f, Translucency = statue ? 0f : 0.55f, Paint = 0.15f,
                RampSmooth = 0.28f, Shade = new Color(0.72f, 0.7f, 0.84f), Rim = new Color(1f, 0.9f, 0.85f, 0.25f)
            });
            Material lineMat = MaterialLibrary.Toon("dragon_lids", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Paint = 0f, Rim = new Color(1, 1, 1, 0f) });

            // ---------------------------------------------------------------- skeleton (DragonRig animates these)
            var body = Node("Body", model, new Vector3(0, 0.235f, -0.02f));
            rig.Body = body;
            var neck = Node("Neck", body, new Vector3(0, 0.17f, 0.18f));
            rig.Neck = neck;
            var head = Node("Head", neck, Vector3.zero);
            rig.Head = head;
            var jaw = Node("Jaw", head, new Vector3(0, 0.03f, 0.08f));
            rig.Jaw = jaw;
            rig.Legs = new Transform[4];
            Vector3[] hips =
            {
                new Vector3(0.1f, 0.0f, 0.1f), new Vector3(-0.1f, 0.0f, 0.1f),
                new Vector3(0.11f, -0.01f, -0.12f), new Vector3(-0.11f, -0.01f, -0.12f)
            };
            for (int i = 0; i < 4; i++) rig.Legs[i] = Node("Leg" + i, body, hips[i]);
            rig.LegLength = 0.2f;
            const int tailSegs = DragonSculpt.TailCount;
            const float segLen = 0.075f;
            rig.Tail = new Transform[tailSegs];
            Transform parent = body;
            for (int i = 0; i < tailSegs; i++)
            {
                var seg = Node("Tail" + i, parent, i == 0 ? new Vector3(0, -0.03f, -0.2f) : new Vector3(0, 0, -segLen));
                seg.localRotation = Quaternion.Euler(i == 0 ? 18f : (i < 3 ? 6f : -14f), 0, 0);
                rig.Tail[i] = seg;
                parent = seg;
            }
            rig.TailTip = rig.Tail[tailSegs - 1];

            // ---------------------------------------------------------------- sculpted, skinned body
            var bones = new Transform[DragonSculpt.BoneCount];
            bones[DragonSculpt.Body] = body; bones[DragonSculpt.Neck] = neck; bones[DragonSculpt.Head] = head; bones[DragonSculpt.Jaw] = jaw;
            for (int i = 0; i < 4; i++) bones[DragonSculpt.Leg0 + i] = rig.Legs[i];
            for (int i = 0; i < tailSegs; i++) bones[DragonSculpt.Tail0 + i] = rig.Tail[i];
            var skel = new DragonSculpt.Skeleton();
            for (int i = 0; i < bones.Length; i++) skel.Pos[i] = model.InverseTransformPoint(bones[i].position);
            skel.TailEnd = model.InverseTransformPoint(rig.TailTip.TransformPoint(new Vector3(0, 0, -segLen)));
            var sculpt = DragonSculpt.Get(skel);

            var skinGo = new GameObject("Skin");
            skinGo.transform.SetParent(model, false);
            var smr = skinGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = SkinMesh(sculpt, pal, element, statue, bones, skinGo.transform);
            smr.bones = bones;
            smr.quality = SkinQuality.Bone4;
            smr.sharedMaterial = skinMat;
            smr.updateWhenOffscreen = false;
            var b = smr.sharedMesh.bounds;
            b.Expand(new Vector3(0.12f, 0.02f, 0.12f));
            smr.localBounds = b;

            // ---------------------------------------------------------------- rigid detail parts on the bones
            var bodyDecor = new MeshBuilder();
            var bodyLeaves = new MeshBuilder();
            _leafTarget = bodyLeaves;
            AddSpikes(bodyDecor, element, pal, true);
            _leafTarget = null;
            Attach(body, "BodyParts", bodyDecor, partsMat);
            Attach(body, "BodyLeaves", bodyLeaves, leafMat);
            var bodyGlow = new MeshBuilder();
            AddBodyGlow(bodyGlow, element, pal);
            Attach(body, "BodyGlow", bodyGlow, glowMat);

            var headDecor = new MeshBuilder();
            var headLeaves = new MeshBuilder();
            var ears = new MeshBuilder();
            _leafTarget = headLeaves;
            AddHorns(headDecor, element, pal);
            AddHeadCrest(headDecor, element, pal);
            _leafTarget = null;
            if (element != ElementId.Mechanical || statue) AddEars(ears, element, pal, statue);
            AddTeeth(headDecor, statue ? pal.Belly : ColorUtil.Hex("#FFFBF0"), sculpt.HeadPos, model, head);
            Attach(head, "HeadParts", headDecor, partsMat);
            Attach(head, "HeadLeaves", headLeaves, leafMat);
            Attach(head, "Ears", ears, earMat);
            var headGlow = new MeshBuilder();
            AddHeadGlow(headGlow, element, pal);
            Attach(head, "HeadGlow", headGlow, glowMat);
            var tongue = new MeshBuilder();
            Vector3 tongueAt = jaw.InverseTransformPoint(model.TransformPoint(sculpt.HeadPos + new Vector3(0, 0.013f, 0.16f)));
            tongue.Ellipsoid(tongueAt, new Vector3(0.036f, 0.009f, 0.042f), 6, 10, d => statue ? pal.Belly : ColorUtil.Hex("#F07C8C"));
            Attach(jaw, "Tongue", tongue, partsMat, false);

            // Eyes: glossy iris eyeballs seated in the carved sockets, with a dark lid line and lashes.
            rig.Eyes = new Transform[2];
            Material eyeMat = statue ? partsMat : MaterialLibrary.Toon("dragon_eye_" + element, new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.DragonIris(pal.Eye, element.ToString()), Outline = 0f, Paint = 0f, RampSmooth = 0.35f,
                Spec = new Color(1, 1, 1, 0.5f), Rim = new Color(1, 1, 1, 0.12f), Shade = new Color(0.78f, 0.78f, 0.88f)
            });
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? 1f : -1f;
                var eye = Node(s == 0 ? "EyeL" : "EyeR", head, head.InverseTransformPoint(model.TransformPoint(sculpt.EyeCenters[s])));
                eye.localRotation = Quaternion.Euler(-4f, 16f * side, 0);
                var eb = new MeshBuilder();
                EyeBall(eb, new Vector3(0.047f, 0.056f, 0.032f), statue ? pal.Body : Color.white);
                Attach(eye, "Eye", eb, eyeMat, false);
                if (!statue)
                {
                    var lids = new MeshBuilder();
                    EyeLids(lids, new Vector3(0.047f, 0.056f, 0.032f), side, ColorUtil.Hex("#24160F"));
                    Attach(eye, "Lids", lids, lineMat, false);
                }
                rig.Eyes[s] = eye;
            }

            // Leg claws.
            for (int i = 0; i < 4; i++)
            {
                var cb = new MeshBuilder();
                Color claw = statue ? pal.Accent : ColorUtil.Hex("#F3E6CC");
                Vector3 hipModel = skel.Pos[DragonSculpt.Leg0 + i];
                for (int c = -1; c <= 1; c++)
                {
                    Vector3 tip = new Vector3(hipModel.x + c * 0.026f, 0.012f, hipModel.z + 0.118f - Mathf.Abs(c) * 0.008f);
                    Vector3 local = rig.Legs[i].InverseTransformPoint(model.TransformPoint(tip));
                    cb.Tube(new List<Vector3> { local + new Vector3(0, 0.006f, -0.012f), local + new Vector3(0, 0.002f, 0.004f), local + new Vector3(0, -0.006f, 0.012f) },
                        new List<float> { 0.009f, 0.007f, 0.001f }, 5, (t, a) => Color.Lerp(claw, claw.Darken(0.15f), t), false, false);
                }
                Attach(rig.Legs[i], "Claws", cb, partsMat);
            }

            // Tail decorations.
            for (int i = 0; i < tailSegs; i++)
            {
                float r0 = Mathf.Lerp(0.075f, 0.016f, i / (float)tailSegs);
                var tb = new MeshBuilder();
                var tl = new MeshBuilder();
                _leafTarget = tl;
                if (i % 2 == 0 && i < tailSegs - 1) AddTailSpike(tb, element, pal, r0);
                if (i == tailSegs - 1) AddTailTip(tb, element, pal, new Vector3(0, 0, -segLen));
                _leafTarget = null;
                Attach(rig.Tail[i], "TailParts", tb, partsMat);
                Attach(rig.Tail[i], "TailLeaves", tl, leafMat);
                if (i == tailSegs - 1)
                {
                    var tg = new MeshBuilder();
                    AddTailGlow(tg, element, pal, new Vector3(0, 0, -segLen));
                    Attach(rig.Tail[i], "TailGlow", tg, glowMat);
                }
            }

            // ---------------------------------------------------------------- wings
            rig.Wings = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? 1f : -1f;
                var wing = Node(s == 0 ? "WingL" : "WingR", body, new Vector3(0.09f * side, 0.11f, 0.03f));
                var wb = new MeshBuilder();
                var wm = new MeshBuilder();
                BuildWing(wb, wm, element, pal, side, statue);
                Attach(wing, "WingBones", wb, partsMat);
                Attach(wing, "WingMembrane", wm, wingMat);
                rig.Wings[s] = wing;
            }

            // Blob shadow under the dragon for grounding at a distance.
            if (!statue) rig.BlobShadow = CreateBlobShadow(root.transform, 0.32f * scale);

            rig.Initialise();
            return rig;
        }

        // ------------------------------------------------------------------ sculpted skin

        static readonly Dictionary<string, Mesh> SkinMeshes = new Dictionary<string, Mesh>();

        /// <summary>The shared sculpt with this element's colours baked into vertex colours (cached per element).</summary>
        static Mesh SkinMesh(DragonSculpt.Result r, Palette pal, ElementId e, bool statue, Transform[] bones, Transform skin)
        {
            string key = "dragon_skin_" + e + (statue ? "_statue" : "");
            if (SkinMeshes.TryGetValue(key, out var cached)) return cached;
            int n = r.Vertices.Length;
            var colors = new Color[n];
            var uv1 = new List<Vector2>(n);
            var rest = new List<Vector3>(r.Vertices);
            var restN = new List<Vector3>(r.Normals);
            Color dorsal = Color.Lerp(pal.Body, pal.Body * 0.72f, 0.9f).WithAlpha(1f);
            Color muzzle = Color.Lerp(pal.Belly, Color.white, 0.12f);
            Color blush = statue ? pal.Body : Color.Lerp(pal.Body, ColorUtil.Hex("#FF8FA3"), 0.7f);
            Color mouth = statue ? pal.Body.Darken(0.3f) : ColorUtil.Hex("#6E2633");
            Color toe = Color.Lerp(pal.Belly, pal.Body, 0.25f);
            Color socket = Color.Lerp(pal.Body, pal.Belly, 0.35f);
            for (int v = 0; v < n; v++)
            {
                Color c = Color.Lerp(pal.Body, dorsal, r.Dorsal[v] * 0.55f);
                float belly = MathUtil.Smooth(0.35f, 0.65f, r.Belly[v]);
                c = Color.Lerp(c, pal.Belly, belly);
                c = Color.Lerp(c, muzzle, MathUtil.Smooth(0.3f, 0.75f, r.Muzzle[v]));
                c = Color.Lerp(c, toe, r.Toes[v] * 0.7f);
                c = Color.Lerp(c, socket, r.Socket[v] * 0.5f);
                c = Color.Lerp(c, blush, r.Blush[v] * 0.75f);
                c = Color.Lerp(c, mouth, r.Mouth[v]);
                float plate = MathUtil.Smooth(0.45f, 0.75f, r.Belly[v]) * (1f - MathUtil.Smooth(0.3f, 0.6f, r.Muzzle[v])) * (1f - r.Mouth[v]);
                colors[v] = c.linear.WithAlpha(1f - plate);
                uv1.Add(new Vector2(r.Smooth[v], r.Band[v]));
            }
            var mesh = new Mesh { name = key };
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = r.Vertices;
            mesh.normals = r.Normals;
            mesh.colors = colors;
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, rest);
            mesh.SetUVs(3, restN);
            mesh.triangles = r.Triangles;
            mesh.boneWeights = r.Weights;
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * skin.localToWorldMatrix;
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            SkinMeshes[key] = mesh;
            return mesh;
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
            if (mb.VertexCount == 0) return;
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
                else if (e == ElementId.Forest)
                {
                    // Wooden horns sweeping back, with bark rings and a pale tip.
                    pts = new List<Vector3>();
                    rad = new List<float>();
                    for (int k = 0; k <= 9; k++)
                    {
                        float t = k / 9f;
                        pts.Add(b + new Vector3((0.012f + 0.03f * t) * s, 0.1f * Mathf.Sin(t * 1.9f), -0.17f * t * t - 0.01f * t));
                        rad.Add(Mathf.Lerp(0.03f, 0.004f, Mathf.Pow(t, 0.9f)) * (1f + 0.12f * Mathf.Sin(k * 2.6f)));
                    }
                    Color barkDark = ColorUtil.Hex("#5E3F24"), bark = ColorUtil.Hex("#8A6238"), tipC = ColorUtil.Hex("#D9B98A");
                    mb.Tube(pts, rad, 10, (t, a) => Color.Lerp(Color.Lerp(barkDark, bark, 0.5f + 0.5f * Mathf.Sin(t * 38f + a * 6f)), tipC, MathUtil.Smooth(0.6f, 1f, t)), true, false);
                    pts = null;
                }
                else
                {
                    pts = new List<Vector3> { b, b + new Vector3(0.018f * s, 0.06f, -0.035f), b + new Vector3(0.026f * s, 0.095f, -0.095f), b + new Vector3(0.02f * s, 0.105f, -0.145f) };
                    rad = new List<float> { 0.03f, 0.022f, 0.012f, 0.002f };
                }
                if (pts != null) mb.Tube(pts, rad, 8, (t, a) => Color.Lerp(hc, hc.Lighten(0.25f), t), true, false);
            }
        }

        static void AddHeadCrest(MeshBuilder mb, ElementId e, Palette pal)
        {
            switch (e)
            {
                case ElementId.Forest:
                    for (int i = 0; i < 9; i++)
                    {
                        float a = Mathf.Lerp(-80f, 80f, i / 8f);
                        float ar = a * Mathf.Deg2Rad;
                        Vector3 basePos = new Vector3(Mathf.Sin(ar) * 0.085f, 0.185f - Mathf.Abs(Mathf.Sin(ar)) * 0.03f, -0.035f - Mathf.Cos(ar) * 0.035f);
                        float len = Mathf.Lerp(0.11f, 0.075f, Mathf.Abs(a) / 80f);
                        Leaf(mb, basePos, Quaternion.Euler(-58f + Mathf.Abs(a) * 0.15f, a * 0.85f, -a * 0.25f), len, Color.Lerp(pal.Spike, pal.Body, 0.25f), pal.Body.Lighten(0.3f));
                    }
                    for (int i = -1; i <= 1; i += 2)
                        Leaf(mb, new Vector3(i * 0.022f, 0.2f, 0.035f), Quaternion.Euler(-12f, i * 20f, -i * 18f), 0.07f, pal.Body.Lighten(0.15f), pal.Body.Lighten(0.35f));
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

        static void BuildWing(MeshBuilder mb, MeshBuilder membrane, ElementId e, Palette pal, float side, bool statue)
        {
            // Bones: shoulder → elbow → three fingers. Folded "rest" shape; DragonRig rotates the whole wing.
            Vector3 shoulder = Vector3.zero;
            Vector3 elbow = new Vector3(0.1f * side, 0.1f, -0.04f);
            Vector3[] tips =
            {
                new Vector3(0.26f * side, 0.17f, -0.1f),
                new Vector3(0.24f * side, 0.065f, -0.18f),
                new Vector3(0.15f * side, -0.01f, -0.2f)
            };
            Color bone = e == ElementId.Mechanical ? pal.Spike : pal.Body;
            mb.Tube(new List<Vector3> { shoulder, Vector3.Lerp(shoulder, elbow, 0.5f) + new Vector3(0, 0.01f, 0), elbow }, new List<float> { 0.026f, 0.02f, 0.017f }, 8, (t, a) => bone);
            foreach (var tp in tips)
                mb.Tube(new List<Vector3> { elbow, Vector3.Lerp(elbow, tp, 0.55f) + new Vector3(0, 0.008f, 0), tp }, new List<float> { 0.012f, 0.008f, 0.003f }, 6, (t, a) => Color.Lerp(bone, bone.Lighten(0.15f), t));
            mb.Sphere(elbow, 0.019f, bone, 6, 8);
            mb.Ellipsoid(elbow + new Vector3(0.012f * side, 0.022f, 0.012f), new Vector3(0.008f, 0.013f, 0.008f), 4, 5, _ => statue ? pal.Accent : ColorUtil.Hex("#F3E6CC"));

            // Membrane: a fan of panels from the elbow, each with a scalloped trailing edge.
            Color inner = e == ElementId.Forest ? ColorUtil.Hex("#B9C86C") : Color.Lerp(pal.Wing, pal.Body, 0.25f);
            Color outer = e == ElementId.Forest ? ColorUtil.Hex("#EFA7A3") : e == ElementId.Air ? Color.white : pal.Wing.Lighten(0.2f);
            if (statue) { inner = pal.Wing; outer = pal.Wing.Lighten(0.1f); }
            Vector3 root = new Vector3(0.02f * side, -0.025f, -0.07f);
            var edge = new List<Vector3> { tips[0], tips[1], tips[2], root + new Vector3(0.03f * side, 0, -0.08f), root };
            for (int pnl = 0; pnl < edge.Count - 1; pnl++)
                MembranePanel(membrane, elbow, edge[pnl], edge[pnl + 1], inner, outer, side, pnl < 3 ? 0.16f : 0.08f);
            MembranePanel(membrane, elbow, root, shoulder, inner, Color.Lerp(inner, outer, 0.5f), side, 0.04f);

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

        static void MembranePanel(MeshBuilder mb, Vector3 apex, Vector3 a, Vector3 b, Color inner, Color outer, float side, float scallop)
        {
            const int slices = 8, steps = 5;
            var idx = new int[slices + 1, steps + 1];
            Vector3 n = Vector3.Cross(a - apex, b - apex).normalized;
            if (n.y < 0f) n = -n;
            for (int i = 0; i <= slices; i++)
            {
                float u = i / (float)slices;
                Vector3 rim = Vector3.Lerp(a, b, u);
                rim = Vector3.Lerp(rim, apex, Mathf.Sin(u * Mathf.PI) * scallop);
                for (int j = 0; j <= steps; j++)
                {
                    float v = j / (float)steps;
                    Vector3 p = Vector3.Lerp(apex, rim, v);
                    p += n * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI) * 0.012f; // slight billow
                    Color c = Color.Lerp(inner, outer, MathUtil.Smooth(0.15f, 1f, v));
                    idx[i, j] = mb.AddVertex(p, n, c, new Vector2(u, v));
                }
            }
            for (int i = 0; i < slices; i++)
            for (int j = 0; j < steps; j++)
            {
                mb.AddTriangle(idx[i, j], idx[i + 1, j], idx[i + 1, j + 1]);
                mb.AddTriangle(idx[i, j], idx[i + 1, j + 1], idx[i, j + 1]);
            }
        }

        // ------------------------------------------------------------------ decoration shapes

        /// <summary>When set, Leaf() writes textured leaf cards here (rendered with the alpha-cut leaf material).</summary>
        static MeshBuilder _leafTarget;

        static void Leaf(MeshBuilder mb, Vector3 pos, Quaternion rot, float length, Color c, Color vein, bool unused = false)
        {
            if (_leafTarget != null) { LeafCard(_leafTarget, pos, rot, length, length * 0.5f, c, vein, 0.12f); return; }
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

        /// <summary>A curled card along local +Y (normal +Z) with UVs for the leaf-blade texture.</summary>
        static void LeafCard(MeshBuilder mb, Vector3 pos, Quaternion rot, float length, float width, Color baseC, Color tipC, float curl, bool flip = false)
        {
            const int n = 6;
            int prevL = -1, prevR = -1;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float bend = Mathf.Sin(t * Mathf.PI * 0.85f) * curl * length;
                float cup = width * 0.12f;
                Vector3 l = pos + rot * new Vector3(-width * 0.5f, t * length, bend + cup);
                Vector3 r = pos + rot * new Vector3(width * 0.5f, t * length, bend + cup);
                Vector3 nrm = rot * new Vector3(0, -Mathf.Cos(t * Mathf.PI * 0.85f) * curl * 1.5f, 1f).normalized * (flip ? -1f : 1f);
                Color col = Color.Lerp(baseC, tipC, MathUtil.Smooth(0.1f, 1f, t));
                int il = mb.AddVertex(l, nrm, col, new Vector2(0f, t));
                int ir = mb.AddVertex(r, nrm, col, new Vector2(1f, t));
                if (i > 0)
                {
                    if (flip) { mb.AddTriangle(prevL, ir, il); mb.AddTriangle(prevL, prevR, ir); }
                    else { mb.AddTriangle(prevL, il, ir); mb.AddTriangle(prevL, ir, prevR); }
                }
                prevL = il; prevR = ir;
            }
        }

        /// <summary>Leaf-shaped ears: an inner card (pink for most elements) and an outer card in the body colour.</summary>
        static void AddEars(MeshBuilder mb, ElementId e, Palette pal, bool statue)
        {
            Color inner = statue ? pal.Belly : e == ElementId.Ghost ? ColorUtil.Hex("#B98AE0") : e == ElementId.Rock ? Color.Lerp(pal.Belly, ColorUtil.Hex("#E8A4A0"), 0.5f) : ColorUtil.Hex("#EE9C9C");
            Color outer = pal.Body;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 basePos = new Vector3(0.118f * s, 0.12f, -0.04f);
                Quaternion rot = Quaternion.LookRotation(new Vector3(0.5f * s, 0.15f, 0.85f), new Vector3(0.75f * s, 0.6f, -0.35f));
                LeafCard(mb, basePos, rot, 0.11f, 0.075f, Color.Lerp(outer, inner, 0.6f), inner, 0.18f);
                LeafCard(mb, basePos - rot * new Vector3(0, 0, 0.004f), rot, 0.112f, 0.078f, outer, outer.Lighten(0.1f), 0.18f, true);
            }
        }

        /// <summary>Two little fangs peeking over the lower lip.</summary>
        static void AddTeeth(MeshBuilder mb, Color tooth, Vector3 headModel, Transform model, Transform head)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float x = 0.03f * s;
                Vector3 top = headModel + new Vector3(x, DragonSculpt.SlitY(x) - headModel.y + 0.01f, 0.198f);
                Vector3 tip = top + new Vector3(0, -0.014f, 0.004f);
                Vector3 a = head.InverseTransformPoint(model.TransformPoint(top));
                Vector3 b = head.InverseTransformPoint(model.TransformPoint(tip));
                mb.Tube(new List<Vector3> { a, Vector3.Lerp(a, b, 0.5f), b }, new List<float> { 0.0056f, 0.0045f, 0.0008f }, 6, (t, aa) => tooth, false, false);
            }
        }

        /// <summary>Eyeball with the iris texture planar-mapped onto its front.</summary>
        static void EyeBall(MeshBuilder mb, Vector3 r, Color tint)
        {
            const int rings = 14, segs = 20;
            var idx = new int[rings + 1, segs + 1];
            for (int i = 0; i <= rings; i++)
            for (int j = 0; j <= segs; j++)
            {
                float phi = Mathf.PI * i / rings - Mathf.PI * 0.5f;
                float th = Mathf.PI * 2f * j / segs;
                Vector3 d = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(th));
                Vector3 p = Vector3.Scale(d, r);
                Vector3 n = new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized;
                Vector2 uv = d.z > 0f ? new Vector2(0.5f + d.x * 0.5f, 0.5f + d.y * 0.5f) : new Vector2(0.5f + Mathf.Sign(d.x) * 0.5f, 0.5f);
                idx[i, j] = mb.AddVertex(p, n, tint, uv);
            }
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < segs; j++)
            {
                mb.AddTriangle(idx[i, j], idx[i + 1, j + 1], idx[i, j + 1]);
                mb.AddTriangle(idx[i, j], idx[i + 1, j], idx[i + 1, j + 1]);
            }
        }

        /// <summary>Dark lid line round the front of the eye (heavier on top) and three lashes at the outer corner.</summary>
        static void EyeLids(MeshBuilder mb, Vector3 r, float side, Color c)
        {
            var pts = new List<Vector3>();
            var rad = new List<float>();
            for (int i = 0; i <= 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                pts.Add(new Vector3(x * r.x * 1.02f, y * r.y * 1.02f, r.z * 0.22f));
                rad.Add(Mathf.Lerp(0.0022f, 0.0062f, MathUtil.Smooth(-0.2f, 0.8f, y)));
            }
            mb.Tube(pts, rad, 5, (t, a) => c, false, false);
            for (int k = 0; k < 3; k++)
            {
                float a = (35f + k * 17f) * Mathf.Deg2Rad;
                Vector3 b0 = new Vector3(Mathf.Cos(a) * r.x * side, Mathf.Sin(a) * r.y, r.z * 0.25f);
                Vector3 outDir = new Vector3(Mathf.Cos(a) * side, Mathf.Sin(a) + 0.35f, 0.15f).normalized;
                mb.Tube(new List<Vector3> { b0, b0 + outDir * 0.011f + new Vector3(0, 0.002f, 0), b0 + outDir * 0.02f + new Vector3(0.003f * side, 0.006f, -0.002f) },
                    new List<float> { 0.0028f, 0.0018f, 0.0004f }, 4, (t, aa) => c, false, false);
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
