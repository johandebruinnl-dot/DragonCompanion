using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Shared bits for the Air Isle creatures: feathers, breeze ribbons and turning parts.</summary>
    static class AirCreatureParts
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static Mesh Cached(string key, System.Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh("airc_" + key);
            Meshes[key] = m;
            return m;
        }

        public static Material Feather => MaterialLibrary.Toon("creature_wing_feather", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.8f, Paint = 0.5f, Translucency = 0.1f, DoubleSided = true, Rim = new Color(1f, 0.95f, 0.85f, 0.25f)
        });

        public static Material Ribbon => MaterialLibrary.Toon("airc_ribbon", new MaterialLibrary.ToonOptions { Color = ColorUtil.Hex("#FFFFFF"), Outline = 0.4f, DoubleSided = true, Paint = 0.3f, Translucency = 0.3f, Rim = new Color(1f, 1f, 1f, 0.4f) });

        public static Material Breeze => MaterialLibrary.Particle("p_airc_breeze", TextureFactory.SoftCircle(), new Color(0.6f, 0.82f, 1f, 0.85f), false, 1.1f);

        /// <summary>A soft feather ellipsoid from root along dir (model space).</summary>
        public static void FeatherBlade(MeshBuilder mb, Vector3 root, Vector3 dir, float len, float width, Color baseCol, Color tip)
        {
            mb.Matrix = Matrix4x4.TRS(root + dir * len * 0.5f, Quaternion.LookRotation(dir, Vector3.up), Vector3.one);
            mb.Ellipsoid(Vector3.zero, new Vector3(width, 0.01f, len * 0.5f), 3, 7, d => d.z > 0.45f ? tip : baseCol);
            mb.ResetMatrix();
        }

        /// <summary>A breeze ribbon spiralling round the Y axis (pivot at its centre).</summary>
        public static Mesh Spiral(float radius, float height, float turns, float width) => Cached($"spiral_{radius:0.00}_{height:0.00}", () =>
        {
            var mb = new MeshBuilder();
            const int segs = 40;
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs, t1 = (i + 1f) / segs;
                float a0 = t0 * turns * Mathf.PI * 2f, a1 = t1 * turns * Mathf.PI * 2f;
                float w0 = Mathf.Sin(t0 * Mathf.PI) * width, w1 = Mathf.Sin(t1 * Mathf.PI) * width;
                Vector3 c0 = new Vector3(Mathf.Cos(a0) * radius, (t0 - 0.5f) * height, Mathf.Sin(a0) * radius);
                Vector3 c1 = new Vector3(Mathf.Cos(a1) * radius, (t1 - 0.5f) * height, Mathf.Sin(a1) * radius);
                int v0 = mb.AddVertex(c0 - Vector3.up * w0, Vector3.up, Color.white, new Vector2(0.5f, 0f));
                int v1 = mb.AddVertex(c0 + Vector3.up * w0, Vector3.up, Color.white, new Vector2(0.5f, 1f));
                int v2 = mb.AddVertex(c1 + Vector3.up * w1, Vector3.up, Color.white, new Vector2(0.5f, 1f));
                int v3 = mb.AddVertex(c1 - Vector3.up * w1, Vector3.up, Color.white, new Vector2(0.5f, 0f));
                mb.AddTriangle(v0, v1, v2); mb.AddTriangle(v0, v2, v3);
                mb.AddTriangle(v0, v2, v1); mb.AddTriangle(v0, v3, v2);
            }
            return mb;
        });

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
    }

    /// <summary>[PROPOSED] Cloud Fox: a puffy cloud collar, sky-blue ear tips and tail tip, and cloud socks.</summary>
    [CreatureModel("cloud_fox")]
    [UnityEngine.Scripting.Preserve]
    public class CloudFoxModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            Vector3 bp = b.BonePos(b.Body), hp = b.HeadPos;
            float L = b.Look.bodyLength, Hs = b.Look.headSize;
            Color blue = b.Secondary, cloud = Color.white, shade = ColorUtil.Hex("#C2D8F6");
            // Cloud collar round the neck.
            Vector3 neck = Vector3.Lerp(bp + new Vector3(0, 0.06f, 0.22f * L), hp, 0.3f);
            for (int i = 0; i < 9; i++)
            {
                float a = (i / 8f - 0.5f) * 3.4f;
                Vector3 c = neck + new Vector3(Mathf.Sin(a) * 0.13f, Mathf.Cos(a) * 0.08f - 0.02f, 0.02f + Mathf.Cos(a) * 0.04f);
                m.Ellipsoid(c, Vector3.one * (i % 2 == 0 ? 0.062f : 0.05f), b.Body, i % 2 == 0 ? cloud : shade, 0.04f, 1f);
            }
            // Sky-blue ear tips and inner ears.
            for (int i = 0; i < b.Ears.Count; i++)
            {
                float s = i == 0 ? -1f : 1f;
                Vector3 e0 = b.BonePos(b.Ears[i]);
                Vector3 tip = e0 + new Vector3(0.035f * s, 0.12f, -0.02f) * Hs * b.Look.earSize;
                m.PaintEllipsoid(tip, new Vector3(0.045f, 0.06f, 0.045f) * Hs, blue, 0.3f);
                m.PaintEllipsoid(Vector3.Lerp(e0, tip, 0.45f) + new Vector3(0, 0, 0.02f), new Vector3(0.02f, 0.045f, 0.02f) * Hs, ColorUtil.Hex("#FFD0E0"), 0.3f);
            }
            // Blue tail tip and a soft blue blaze down the back.
            if (b.Tail.Count > 0)
            {
                Vector3 tt = b.BonePos(b.Tail[b.Tail.Count - 1]) + new Vector3(0, 0.07f, -0.1f) * b.Look.tailLength;
                m.PaintEllipsoid(tt, new Vector3(0.11f, 0.11f, 0.09f) * b.Look.tailLength, blue, 0.35f);
            }
            m.PaintEllipsoid(bp + new Vector3(0, 0.17f, -0.04f), new Vector3(0.15f, 0.07f, 0.24f * L), blue.Lighten(0.25f), 0.45f);
            // Blue "eyeliner" sweeps on the face.
            m.PaintEllipsoid(hp + new Vector3(0.09f, 0.04f, 0.06f) * Hs, new Vector3(0.035f, 0.016f, 0.04f) * Hs, blue, 0.3f, true);
            // Cloud socks.
            foreach (int leg in b.Legs)
            {
                Vector3 f = b.BonePos(leg); f.y = 0.075f;
                m.Ellipsoid(new Vector3(f.x * 1.08f, 0.075f, f.z + 0.02f), new Vector3(0.06f, 0.045f, 0.065f), leg, shade, 0.04f, 1f);
            }
            // A little cloud puff on the forehead.
            m.Ellipsoid(hp + new Vector3(0, 0.12f, 0.03f) * Hs, new Vector3(0.05f, 0.035f, 0.045f) * Hs, b.Head, cloud, 0.03f, 1f);
        }
    }

    /// <summary>[PROPOSED] Wind Sprite: a breeze ribbon spinning round it, a curly wind tuft and soft pastel cheeks.</summary>
    [CreatureModel("wind_sprite")]
    [UnityEngine.Scripting.Preserve]
    public class WindSpriteModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            float hr = b.HeadRadius;
            // A curly wind tuft on top of the head (three cones curling back).
            Vector3 p = hp + new Vector3(0, 0.85f, 0.05f) * hr;
            float r = 0.12f * hr;
            Vector3 dir = new Vector3(0, 1f, 0.35f).normalized;
            for (int i = 0; i < 4; i++)
            {
                Vector3 q = p + dir * 0.28f * hr;
                m.Cone(p, q, r, r * 0.75f, b.Head, i % 2 == 0 ? b.Primary : b.Secondary, 0.01f, 1f);
                p = q; r *= 0.75f;
                dir = Quaternion.Euler(-55f, 0, 0) * dir;
            }
            m.PaintEllipsoid(hp + new Vector3(0, 0.3f, 0.65f) * hr, new Vector3(0.5f, 0.4f, 0.3f) * hr, b.Accent, 0.4f);
            // Big pastel feather wings over the default small ones.
            Color[] pastel = { ColorUtil.Hex("#FFFFFF"), ColorUtil.Hex("#FFD0EC"), ColorUtil.Hex("#CDE8FF") };
            for (int i = 0; i < b.Wings.Count; i++)
            {
                float s = i == 0 ? -1f : 1f;
                Vector3 root = b.BonePos(b.Wings[i]);
                var mb = new MeshBuilder();
                for (int f = 0; f < 5; f++)
                {
                    float t = f / 4f;
                    Vector3 fd = new Vector3(s, 0.55f - t * 0.6f, -0.2f - t * 0.45f).normalized;
                    AirCreatureParts.FeatherBlade(mb, root, fd, Mathf.Lerp(0.36f, 0.22f, t), 0.06f, pastel[f % 3], ColorUtil.Hex("#9CCBFF"));
                }
                b.Part(b.Wings[i], "BigWing", mb, AirCreatureParts.Feather);
            }
            // A wispy curl at the tail tip.
            if (b.Tail.Count > 0)
            {
                int t = b.Tail[b.Tail.Count - 1];
                Vector3 tp = b.BonePos(t) + new Vector3(0, 0, -0.1f * b.Look.tailLength);
                m.Cone(tp, tp + new Vector3(0, 0.08f, -0.04f), 0.035f, 0.02f, t, b.Secondary.Lighten(0.3f), 0.02f, 1f);
                m.Cone(tp + new Vector3(0, 0.08f, -0.04f), tp + new Vector3(0, 0.1f, 0.03f), 0.02f, 0.008f, t, Color.white, 0.01f, 1f);
            }
            b.AfterBuild.Add((rig, bones) =>
            {
                AirCreatureParts.Attach(b, bones, b.Body, "Breeze", bp + new Vector3(0, 0.04f, -0.01f), Quaternion.Euler(0, 0, 12f), AirCreatureParts.Spiral(0.3f, 0.42f, 1.6f, 0.016f), AirCreatureParts.Ribbon, 150f, false);
            });
        }
    }

    /// <summary>[PROPOSED] Sky Ray: a little diamond fin on its long tail, curled white wing tips and a pale blaze.</summary>
    [CreatureModel("sky_ray")]
    [UnityEngine.Scripting.Preserve]
    public class SkyRayModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            Vector3 bp = b.BonePos(b.Body);
            float W = b.Look.bodyWidth, L = b.Look.bodyLength;
            m.PaintEllipsoid(bp + new Vector3(0, 0.07f, 0.05f), new Vector3(0.05f, 0.03f, 0.2f * L), Color.white, 0.4f);
            if (b.Tail.Count > 0)
            {
                int t = b.Tail[b.Tail.Count - 1];
                Vector3 tip = b.BonePos(t) + new Vector3(0, 0, -0.12f * b.Look.tailLength);
                m.Ellipsoid(tip + new Vector3(0, 0, -0.03f), new Vector3(0.06f, 0.012f, 0.05f), t, Color.white, 0.01f, 1f);
            }
            for (int i = 0; i < b.Wings.Count; i++)
            {
                float s = i == 0 ? -1f : 1f;
                var mb = new MeshBuilder();
                Vector3 root = b.BonePos(b.Wings[i]);
                Vector3 tip = root + new Vector3(0.38f * W * s, 0.02f, -0.08f);
                // A white curl at the fin tip and a pale stripe along the leading edge.
                mb.Tube(new List<Vector3> { tip - new Vector3(0.06f * s, 0, -0.02f), tip + new Vector3(0.02f * s, 0.04f, 0.01f), tip + new Vector3(-0.01f * s, 0.07f, 0.03f) }, new List<float> { 0.015f, 0.012f, 0.006f }, 5, (a, u) => Color.white, false, true);
                mb.Tube(new List<Vector3> { root + new Vector3(0, 0.005f, 0.17f), tip + new Vector3(0, 0.005f, 0f) }, new List<float> { 0.012f, 0.006f }, 4, (a, u) => ColorUtil.Hex("#E6F6FF"), false, false);
                b.Part(b.Wings[i], "FinCurl", mb, AirCreatureParts.Feather);
            }
        }
    }

    /// <summary>[PROPOSED] Skywatcher: a great white owl with ear tufts, a facial disc, layered wing feathers, a tail
    /// fan and a little crown of feathers floating round above its head.</summary>
    [CreatureModel("skywatcher")]
    [UnityEngine.Scripting.Preserve]
    public class SkywatcherModel : ICreatureCustomizer
    {
        public void Customize(CreatureBuilder b)
        {
            var m = b.Sdf;
            Vector3 hp = b.HeadPos, bp = b.BonePos(b.Body);
            float hr = b.HeadRadius, W = b.Look.bodyWidth;
            Color bar = b.Secondary, white = b.Primary;
            // Feather ear tufts.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = hp + new Vector3(0.55f * s, 0.62f, -0.05f) * hr;
                Vector3 mid = a + new Vector3(0.22f * s, 0.38f, -0.08f) * hr;
                Vector3 tip = mid + new Vector3(0.12f * s, 0.3f, -0.14f) * hr;
                m.Cone(a, mid, 0.22f * hr, 0.14f * hr, b.Head, white, 0.03f, 1f);
                m.Cone(mid, tip, 0.14f * hr, 0.02f, b.Head, bar, 0.02f, 1f);
            }
            // Heart-shaped facial disc with a soft blue rim.
            m.PaintEllipsoid(hp + new Vector3(0, 0.05f, 0.62f) * hr, new Vector3(1.05f, 0.85f, 0.55f) * hr, bar.Lighten(0.4f), 0.35f);
            m.PaintEllipsoid(hp + new Vector3(0, 0.0f, 0.75f) * hr, new Vector3(0.85f, 0.7f, 0.5f) * hr, Color.white, 0.3f);
            // Chevrons on the chest.
            for (int r = 0; r < 3; r++)
                for (int k = -1; k <= 1; k++)
                    m.PaintEllipsoid(bp + new Vector3(k * 0.06f * W, -0.02f - r * 0.05f, 0.15f), new Vector3(0.022f, 0.012f, 0.03f), bar, 0.15f);
            // Layered primaries under the default wing feathers.
            for (int i = 0; i < b.Wings.Count; i++)
            {
                float s = i == 0 ? -1f : 1f;
                Vector3 root = b.BonePos(b.Wings[i]);
                var mb = new MeshBuilder();
                for (int f = 0; f < 6; f++)
                {
                    float t = f / 5f;
                    Vector3 dir = new Vector3(s, 0.05f - t * 0.35f, -0.25f - t * 0.55f).normalized;
                    AirCreatureParts.FeatherBlade(mb, root + new Vector3(0, -0.012f, 0), dir, Mathf.Lerp(0.42f, 0.24f, t), 0.06f, f % 2 == 0 ? white : bar.Lighten(0.2f), bar);
                }
                b.Part(b.Wings[i], "Primaries", mb, AirCreatureParts.Feather);
            }
            // Tail fan.
            {
                var mb = new MeshBuilder();
                Vector3 root = bp + new Vector3(0, -0.02f, -0.17f);
                for (int f = -3; f <= 3; f++)
                {
                    Vector3 dir = new Vector3(f * 0.18f, -0.12f, -1f).normalized;
                    AirCreatureParts.FeatherBlade(mb, root, dir, 0.24f - Mathf.Abs(f) * 0.015f, 0.04f, f % 2 == 0 ? white : bar.Lighten(0.25f), bar);
                }
                b.Part(b.Body, "TailFan", mb, AirCreatureParts.Feather);
            }
            Vector3 crown = hp + new Vector3(0, 1.75f, -0.05f) * hr;
            b.AfterBuild.Add((rig, bones) =>
            {
                var ring = AirCreatureParts.Cached("feather_crown", () =>
                {
                    var mb = new MeshBuilder();
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2f;
                        Vector3 at = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.09f;
                        AirCreatureParts.FeatherBlade(mb, at, (Vector3.up * 0.9f + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.45f).normalized, 0.1f, 0.022f, Color.white, ColorUtil.Hex("#9FD8FF"));
                    }
                    return mb;
                });
                AirCreatureParts.Attach(b, bones, b.Head, "FeatherCrown", crown, Quaternion.identity, ring, AirCreatureParts.Feather, 40f);
                AirCreatureParts.Attach(b, bones, b.Body, "Breeze", bp + new Vector3(0, 0.05f, -0.02f), Quaternion.Euler(0, 0, 10f), AirCreatureParts.Spiral(0.34f, 0.5f, 1.4f, 0.04f), AirCreatureParts.Breeze, -110f, false);
            });
        }
    }
}
