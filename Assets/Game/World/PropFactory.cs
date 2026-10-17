using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Procedural environment props. Meshes are generated once per variant and shared by every instance.
    /// Sizes follow the scale chart: small tree 4 u, large tree 7 u, player 1.6 u, door 2.2 u.
    /// </summary>
    public static class PropFactory
    {
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static readonly Color[] FlowerColors =
        {
            ColorUtil.Hex("#FF8FC0"), ColorUtil.Hex("#FFFFFF"), ColorUtil.Hex("#FFD84A"), ColorUtil.Hex("#B98CFF"),
            ColorUtil.Hex("#FF6F61"), ColorUtil.Hex("#7FD3FF")
        };

        static Mesh Cached(string key, System.Func<MeshBuilder> build)
        {
            if (Meshes.TryGetValue(key, out var m)) return m;
            var mb = build();
            m = mb.ToMesh(key);
            Meshes[key] = m;
            return m;
        }

        public static GameObject Spawn(string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, Transform parent, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------ foliage cards

        static readonly Dictionary<Mesh, Mesh> LeafMeshes = new Dictionary<Mesh, Mesh>();

        /// <summary>The alpha-clipped leaf-card shell generated alongside a tree/bush mesh (null if none).</summary>
        public static Mesh LeavesFor(Mesh mesh) => mesh != null && LeafMeshes.TryGetValue(mesh, out var l) ? l : null;

        /// <summary>Spawns a tree or bush plus its leaf-card shell (if it has one).</summary>
        public static GameObject SpawnFoliage(string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, Transform parent, bool castShadows = true)
        {
            var go = Spawn(name, mesh, mat, pos, rot, scale, parent, castShadows);
            var leaves = LeavesFor(mesh);
            if (leaves != null) Spawn("Leaves", leaves, MaterialLibrary.Foliage(), Vector3.zero, Quaternion.identity, Vector3.one, go.transform, castShadows);
            return go;
        }

        static Mesh WithLeaves(string key, System.Func<MeshBuilder> build, System.Func<MeshBuilder> leaves)
        {
            if (Meshes.TryGetValue(key, out var cached)) return cached;
            var mesh = Cached(key, build);
            var l = leaves();
            if (l != null && l.VertexCount > 0) LeafMeshes[mesh] = l.ToMesh(key + "_leaves");
            return mesh;
        }

        /// <summary>Bends normals towards a canopy centre so lighting wraps softly round the whole crown.</summary>
        static void SoftenNormals(MeshBuilder mb, int start, Vector3 center, float amount, float ySquash = 1f)
        {
            for (int i = start; i < mb.VertexCount; i++)
            {
                Vector3 radial = mb.Vertices[i] - center;
                radial.y /= ySquash;
                if (radial.sqrMagnitude < 1e-6f) continue;
                mb.Normals[i] = Vector3.Lerp(mb.Normals[i], radial.normalized, amount).normalized;
            }
        }

        /// <summary>
        /// Scatters leaf-clump cards over a set of canopy blobs (xyz centre, w radius). Cards face outward and
        /// a little upward (the camera looks down), with normals blended towards the crown centre.
        /// </summary>
        static MeshBuilder LeafCards(List<Vector4> blobs, Vector3 crown, Color low, Color high, float yLow, float yHigh, int perBlob, float size, Rng rng, float upBias = 0.45f, float wind = 1f)
        {
            var mb = new MeshBuilder { Wind = wind };
            foreach (var b in blobs)
            {
                Vector3 c = new Vector3(b.x, b.y, b.z);
                for (int i = 0; i < perBlob; i++)
                {
                    Vector3 d = Random3(rng);
                    if (d.y < -0.3f) d.y = -d.y * 0.4f;
                    d.Normalize();
                    Vector3 p = c + d * b.w * rng.Range(0.8f, 1.0f);
                    Vector3 face = (d + Vector3.up * upBias).normalized;
                    Vector3 t1 = Vector3.Cross(face, Mathf.Abs(face.y) > 0.92f ? Vector3.right : Vector3.up).normalized;
                    Vector3 t2 = Vector3.Cross(face, t1);
                    float spin = rng.Range(0f, Mathf.PI * 2f);
                    float half = b.w * rng.Range(0.42f, 0.6f) * size;
                    Vector3 u = (t1 * Mathf.Cos(spin) + t2 * Mathf.Sin(spin)) * half;
                    Vector3 v = Vector3.Cross(face, u);
                    Vector3 n = Vector3.Lerp((p - crown).normalized, face, 0.35f).normalized;
                    Color col = Color.Lerp(low, high, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(yLow, yHigh, p.y)));
                    col = rng.Vary(col, 0.04f);
                    int i0 = mb.AddVertex(p - u - v, n, col, new Vector2(0, 0));
                    int i1 = mb.AddVertex(p + u - v, n, col, new Vector2(1, 0));
                    int i2 = mb.AddVertex(p + u + v, n, col, new Vector2(1, 1));
                    int i3 = mb.AddVertex(p - u + v, n, col, new Vector2(0, 1));
                    mb.AddTriangle(i0, i1, i2);
                    mb.AddTriangle(i0, i2, i3);
                }
            }
            return mb;
        }

        // ------------------------------------------------------------------ trees

        public static Mesh RoundTree(int variant, float height, bool blossom = false)
        {
            MeshBuilder leaves = null;
            return WithLeaves($"tree_round_{variant}_{height:0.0}_{blossom}", () =>
            {
                var rng = new Rng(variant * 101 + (int)(height * 10));
                var mb = new MeshBuilder();
                float k = height / 4f;
                float trunkH = height * 0.48f;
                Color bark = ColorUtil.Hex("#7A5234");
                Color barkDark = ColorUtil.Hex("#5B3B24");
                // Trunk with root flare and a gentle bend.
                var pts = new List<Vector3>();
                var rad = new List<float>();
                float bend = rng.Range(-0.25f, 0.25f) * k;
                for (int i = 0; i <= 6; i++)
                {
                    float t = i / 6f;
                    pts.Add(new Vector3(Mathf.Sin(t * 2.2f) * bend, t * trunkH, Mathf.Sin(t * 1.7f) * bend * 0.5f));
                    rad.Add(Mathf.Lerp(0.26f, 0.13f, Mathf.Pow(t, 0.6f)) * k + (t < 0.08f ? 0.12f * k : 0f));
                }
                mb.Tube(pts, rad, 10, (t, a) => Color.Lerp(barkDark, bark, t + Mathf.Sin(a * 37f) * 0.1f), true, false);
                // Two branches.
                for (int b = 0; b < 2; b++)
                {
                    float ang = rng.Range(0, Mathf.PI * 2);
                    Vector3 s = pts[4];
                    Vector3 e = s + new Vector3(Mathf.Cos(ang) * 0.9f * k, 0.8f * k, Mathf.Sin(ang) * 0.9f * k);
                    mb.Tube(new List<Vector3> { s, e }, new List<float> { 0.1f * k, 0.04f * k }, 6, (t, a) => bark, false, true);
                }
                // Canopy: clustered noisy blobs.
                Color low = blossom ? ColorUtil.Hex("#D9709F") : ColorUtil.Hex("#2E6A2C");
                Color high = blossom ? ColorUtil.Hex("#FFD3E6") : ColorUtil.Hex("#86C24E");
                if (!blossom && variant % 3 == 1) { low = ColorUtil.Hex("#245C33"); high = ColorUtil.Hex("#6CAE4A"); }
                if (!blossom && variant % 3 == 2) { low = ColorUtil.Hex("#386C2A"); high = ColorUtil.Hex("#8BBA4C"); }
                low = rng.Vary(low, 0.05f);
                high = rng.Vary(high, 0.05f);
                float cy = height * 0.66f;
                float baseR = 1.3f * k;
                var centers = new List<Vector4> { new Vector4(0, cy, 0, baseR) };
                int n = rng.Range(4, 6);
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                    float r = baseR * rng.Range(0.62f, 0.8f);
                    centers.Add(new Vector4(Mathf.Cos(a) * baseR * 0.75f, cy + rng.Range(-0.45f, 0.15f) * k, Mathf.Sin(a) * baseR * 0.75f, r));
                }
                centers.Add(new Vector4(rng.Range(-0.2f, 0.2f) * k, cy + baseR * 0.65f, rng.Range(-0.2f, 0.2f) * k, baseR * 0.7f));
                float top = cy + baseR;
                mb.Wind = 1f;
                int canopyStart = mb.VertexCount;
                foreach (var c in centers)
                {
                    Vector3 cc = new Vector3(c.x, c.y, c.z);
                    int seed = rng.Range(0, 1000);
                    mb.Ellipsoid(cc, new Vector3(c.w, c.w * 0.86f, c.w), 10, 14,
                        d =>
                        {
                            float y = cc.y + d.y * c.w;
                            float t = Mathf.InverseLerp(cy - baseR * 1.1f, top, y);
                            Color col = Color.Lerp(low, high, Mathf.SmoothStep(0f, 1f, t + d.x * 0.08f));
                            return col;
                        },
                        d => 1f + (Noise.Fbm3(d * 2.4f + Vector3.one * seed, 3, seed) - 0.5f) * 0.35f);
                }
                Vector3 crown = new Vector3(0, cy + baseR * 0.1f, 0);
                SoftenNormals(mb, canopyStart, crown, 0.7f, 0.9f);
                mb.Wind = 0f;
                leaves = LeafCards(centers, crown, Color.Lerp(low, high, 0.2f), blossom ? Color.Lerp(high, Color.white, 0.25f) : high,
                    cy - baseR, top, blossom ? 16 : 14, 1f, rng);
                if (blossom)
                {
                    for (int i = 0; i < 26; i++)
                    {
                        Vector3 d = Random3(rng);
                        if (d.y < -0.2f) continue;
                        var c = centers[rng.Range(0, centers.Count)];
                        mb.Sphere(new Vector3(c.x, c.y, c.z) + d * c.w * 0.98f, 0.07f * k, ColorUtil.Hex("#FFF4FA"), 4, 6);
                    }
                }
                return mb;
            }, () => leaves);
        }

        public static Mesh PineTree(int variant, float height)
        {
            MeshBuilder leaves = null;
            return WithLeaves($"tree_pine_{variant}_{height:0.0}", () =>
            {
                var rng = new Rng(variant * 37 + 5);
                var mb = new MeshBuilder();
                float k = height / 4f;
                Color bark = ColorUtil.Hex("#6A4630");
                mb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0, height * 0.35f, 0) }, new List<float> { 0.22f * k, 0.14f * k }, 8, (t, a) => bark, false, true);
                Color low = rng.Vary(ColorUtil.Hex("#2E6B47"), 0.04f), high = rng.Vary(ColorUtil.Hex("#7CC07A"), 0.04f);
                int tiers = 4;
                mb.Wind = 0.6f;
                var rims = new List<Vector4>();
                int needleStart = mb.VertexCount;
                for (int i = 0; i < tiers; i++)
                {
                    float t = i / (float)tiers;
                    float y0 = height * (0.22f + t * 0.62f);
                    float r = Mathf.Lerp(1.35f, 0.55f, t) * k;
                    float h = height * 0.32f;
                    var prof = new List<Vector2> { new Vector2(0.01f, y0 - 0.05f), new Vector2(r, y0 + h * 0.08f), new Vector2(r * 0.72f, y0 + h * 0.3f), new Vector2(r * 0.3f, y0 + h * 0.75f), new Vector2(0.01f, y0 + h) };
                    mb.Lathe(prof, 12, (tt, u) => Color.Lerp(low, high, Mathf.Clamp01(t * 0.6f + tt * 0.5f)),
                        (tt, u) => 1f + Mathf.Sin(u * Mathf.PI * 2f * 7f) * 0.08f * (1f - tt));
                    for (int j = 0; j < 7; j++)
                    {
                        float a = j / 7f * Mathf.PI * 2f + i;
                        rims.Add(new Vector4(Mathf.Cos(a) * r * 0.78f, y0 + h * 0.12f, Mathf.Sin(a) * r * 0.78f, r * 0.42f));
                    }
                }
                SoftenNormals(mb, needleStart, new Vector3(0, height * 0.55f, 0), 0.35f, 1.6f);
                mb.Wind = 0f;
                leaves = LeafCards(rims, new Vector3(0, height * 0.55f, 0), low, Color.Lerp(low, high, 0.7f), height * 0.2f, height, 2, 0.9f, rng, 0.15f, 0.6f);
                return mb;
            }, () => leaves);
        }

        // ------------------------------------------------------------------ ground clutter

        public static Mesh Rock(int variant, Color baseColor, bool mossy)
        {
            return Cached($"rock_{variant}_{baseColor}_{mossy}", () =>
            {
                var rng = new Rng(variant * 13 + 3);
                var mb = new MeshBuilder();
                int seed = rng.Range(0, 999);
                Color moss = ColorUtil.Hex("#7DB548");
                mb.Ellipsoid(new Vector3(0, 0.25f, 0), new Vector3(0.6f, 0.45f, 0.5f), 7, 9,
                    d => mossy && d.y > 0.55f ? Color.Lerp(baseColor, moss, 0.85f) : Color.Lerp(baseColor.Darken(0.15f), baseColor.Lighten(0.08f), d.y * 0.5f + 0.5f),
                    d => 1f + (Noise.Fbm3(d * 1.7f + Vector3.one * seed, 3, seed) - 0.5f) * 0.6f);
                mb.FlatShade();
                return mb;
            });
        }

        public static Mesh Bush(int variant, bool flowers)
        {
            MeshBuilder leaves = null;
            return WithLeaves($"bush_{variant}_{flowers}", () =>
            {
                var rng = new Rng(variant * 17 + 11);
                var mb = new MeshBuilder();
                Color low = rng.Vary(ColorUtil.Hex("#336F2E"), 0.04f), high = rng.Vary(ColorUtil.Hex("#7CBC4A"), 0.04f);
                mb.Wind = 0.35f;
                int n = rng.Range(3, 5);
                var blobs = new List<Vector4>();
                int bushStart = mb.VertexCount;
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2f;
                    float r = rng.Range(0.42f, 0.6f);
                    var c = new Vector4(Mathf.Cos(a) * 0.35f, r * 0.75f, Mathf.Sin(a) * 0.35f, r);
                    blobs.Add(c);
                    int seed = rng.Range(0, 999);
                    mb.Ellipsoid(new Vector3(c.x, c.y, c.z), new Vector3(r, r * 0.85f, r), 8, 10,
                        d => Color.Lerp(low, high, d.y * 0.5f + 0.5f),
                        d => 1f + (Noise.Fbm3(d * 2.5f + Vector3.one * seed, 2, seed) - 0.5f) * 0.3f);
                }
                SoftenNormals(mb, bushStart, new Vector3(0, 0.3f, 0), 0.65f, 0.8f);
                leaves = LeafCards(blobs, new Vector3(0, 0.3f, 0), low, high, 0f, 1f, 7, 0.95f, rng, 0.45f, 0.35f);
                if (flowers)
                {
                    Color fc = FlowerColors[rng.Range(0, FlowerColors.Length)];
                    for (int i = 0; i < 14; i++)
                    {
                        var b = blobs[rng.Range(0, blobs.Count)];
                        Vector3 d = Random3(rng);
                        if (d.y < 0) d.y = -d.y;
                        mb.Sphere(new Vector3(b.x, b.y, b.z) + d * b.w * 0.95f, 0.06f, fc, 4, 6);
                    }
                }
                mb.Wind = 0f;
                return mb;
            }, () => leaves);
        }

        /// <summary>A patch of grass tufts, combined into one mesh (wind sways the tips).</summary>
        public static void AddGrassTuft(MeshBuilder mb, Vector3 pos, Rng rng, Color baseCol, Color tipCol, float scale = 1f)
        {
            int blades = rng.Range(4, 7);
            for (int i = 0; i < blades; i++)
            {
                float a = rng.Range(0, Mathf.PI * 2);
                float h = rng.Range(0.22f, 0.42f) * scale;
                float w = 0.045f * scale;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 side = Vector3.Cross(dir, Vector3.up) * w;
                Vector3 b = pos + dir * rng.Range(0f, 0.08f) * scale;
                Vector3 tip = b + Vector3.up * h + dir * h * rng.Range(0.2f, 0.45f);
                float saved = mb.Wind;
                int i0 = mb.AddVertex(b - side, Vector3.up, baseCol, Vector2.zero);
                int i1 = mb.AddVertex(b + side, Vector3.up, baseCol, Vector2.right);
                mb.Wind = 1f;
                int i2 = mb.AddVertex(tip, Vector3.up, tipCol, Vector2.up);
                mb.Wind = saved;
                mb.AddTriangle(i0, i2, i1);
                mb.AddTriangle(i0, i1, i2);
            }
        }

        public static void AddFlower(MeshBuilder mb, Vector3 pos, Rng rng, Color petal, float scale = 1f)
        {
            float h = rng.Range(0.16f, 0.3f) * scale;
            Color stem = ColorUtil.Hex("#4E8F35");
            mb.Wind = 0.8f;
            mb.Tube(new List<Vector3> { pos, pos + new Vector3(0, h, 0) }, new List<float> { 0.012f * scale, 0.01f * scale }, 4, (t, a) => stem, false, false);
            Vector3 c = pos + new Vector3(0, h, 0);
            int petals = 5;
            for (int i = 0; i < petals; i++)
            {
                float a = i / (float)petals * Mathf.PI * 2f;
                mb.Ellipsoid(c + new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a)) * 0.05f * scale, new Vector3(0.045f, 0.018f, 0.045f) * scale, 4, 6, _ => petal);
            }
            mb.Sphere(c + new Vector3(0, 0.012f, 0) * scale, 0.026f * scale, ColorUtil.Hex("#FFD23F"), 4, 6);
            mb.Wind = 0f;
        }

        public static Mesh Mushroom(int variant, bool glowing)
        {
            return Cached($"mushroom_{variant}_{glowing}", () =>
            {
                var rng = new Rng(variant * 7 + 1);
                var mb = new MeshBuilder();
                float h = rng.Range(0.25f, 0.45f);
                Color stem = ColorUtil.Hex("#F3E9D2");
                Color cap = glowing ? ColorUtil.Hex("#5FD6FF") : ColorUtil.Hex("#E2483D");
                mb.Lathe(new List<Vector2> { new Vector2(0.07f, 0), new Vector2(0.055f, h * 0.6f), new Vector2(0.06f, h) }, 8, (t, u) => stem);
                mb.Lathe(new List<Vector2> { new Vector2(0.03f, h * 0.95f), new Vector2(0.2f, h * 0.98f), new Vector2(0.22f, h * 1.08f), new Vector2(0.16f, h * 1.3f), new Vector2(0.01f, h * 1.42f) }, 12, (t, u) => t < 0.15f ? stem.Darken(0.1f) : cap);
                if (!glowing)
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2f;
                        mb.Ellipsoid(new Vector3(Mathf.Cos(a) * 0.12f, h * 1.3f, Mathf.Sin(a) * 0.12f), new Vector3(0.035f, 0.012f, 0.035f), 3, 5, _ => Color.white);
                    }
                return mb;
            });
        }

        // ------------------------------------------------------------------ village props

        public static void LampPost(Transform parent, Vector3 pos, float yaw)
        {
            var body = Cached("lamp_body", () =>
            {
                var mb = new MeshBuilder();
                Color iron = ColorUtil.Hex("#2F3440");
                mb.Lathe(new List<Vector2> { new Vector2(0.16f, 0), new Vector2(0.14f, 0.18f), new Vector2(0.07f, 0.25f), new Vector2(0.055f, 2.4f), new Vector2(0.08f, 2.45f), new Vector2(0.03f, 2.5f) }, 8, (t, u) => iron);
                var arm = new List<Vector3>();
                var ar = new List<float>();
                for (int i = 0; i <= 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 0.75f;
                    arm.Add(new Vector3(0, 2.3f + Mathf.Sin(a) * 0.25f, (1f - Mathf.Cos(a)) * 0.3f));
                    ar.Add(0.025f);
                }
                mb.Tube(arm, ar, 5, (t, a) => iron);
                // Lantern frame hanging from the end of the arm (glass mesh fills it).
                mb.Matrix = Matrix4x4.Translate(new Vector3(0, 2.0f, 0.5f));
                mb.Lathe(new List<Vector2> { new Vector2(0.06f, -0.06f), new Vector2(0.14f, -0.01f), new Vector2(0.13f, 0.02f) }, 6, (t, u) => iron);
                for (int i = 0; i < 4; i++)
                {
                    float a = i / 4f * Mathf.PI * 2f + Mathf.PI / 4f;
                    mb.Box(new Vector3(Mathf.Cos(a) * 0.125f, 0.16f, Mathf.Sin(a) * 0.125f), new Vector3(0.025f, 0.32f, 0.025f), iron);
                }
                mb.Lathe(new List<Vector2> { new Vector2(0.17f, 0.31f), new Vector2(0.2f, 0.35f), new Vector2(0.03f, 0.48f) }, 6, (t, u) => iron);
                mb.ResetMatrix();
                return mb;
            });
            var glass = Cached("lamp_glass", () =>
            {
                var mb = new MeshBuilder();
                mb.Matrix = Matrix4x4.Translate(new Vector3(0, 2.0f, 0.5f));
                mb.Lathe(new List<Vector2> { new Vector2(0.1f, 0f), new Vector2(0.12f, 0.15f), new Vector2(0.1f, 0.32f) }, 6, (t, u) => Color.white);
                return mb;
            });
            var go = Spawn("Lamp", body, MaterialLibrary.VertexToon(0.8f), pos, Quaternion.Euler(0, yaw, 0), Vector3.one, parent);
            Spawn("Glass", glass, MaterialLibrary.Emissive("lamp_glass", ColorUtil.Hex("#FFE7A8"), ColorUtil.Hex("#FFB648") * 1.4f), Vector3.zero, Quaternion.identity, Vector3.one, go.transform, false);
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 1.2f, 0);
            col.radius = 0.18f;
            col.height = 2.4f;
        }

        public static Mesh Bench()
        {
            return Cached("bench", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#A36A3C"), iron = ColorUtil.Hex("#2F3440");
                for (int i = 0; i < 3; i++) mb.Box(new Vector3(0, 0.45f, -0.15f + i * 0.15f), new Vector3(1.6f, 0.06f, 0.12f), wood, wood.Lighten(0.1f));
                for (int i = 0; i < 2; i++) mb.Box(new Vector3(0, 0.7f + i * 0.17f, -0.28f), new Vector3(1.6f, 0.1f, 0.05f), wood, wood.Lighten(0.1f));
                for (int s = -1; s <= 1; s += 2)
                {
                    mb.Box(new Vector3(0.7f * s, 0.22f, -0.15f), new Vector3(0.06f, 0.44f, 0.06f), iron);
                    mb.Box(new Vector3(0.7f * s, 0.22f, 0.15f), new Vector3(0.06f, 0.44f, 0.06f), iron);
                    mb.Box(new Vector3(0.7f * s, 0.7f, -0.3f), new Vector3(0.06f, 0.6f, 0.06f), iron);
                }
                return mb;
            });
        }

        public static Mesh FenceSegment(float length)
        {
            return Cached($"fence_{length:0.0}", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#9B6B40");
                mb.Box(new Vector3(0, 0.5f, 0), new Vector3(0.14f, 1.0f, 0.14f), wood.Darken(0.1f), wood.Lighten(0.1f));
                mb.Box(new Vector3(length * 0.5f, 0.75f, 0), new Vector3(length, 0.09f, 0.07f), wood, wood.Lighten(0.12f));
                mb.Box(new Vector3(length * 0.5f, 0.4f, 0), new Vector3(length, 0.09f, 0.07f), wood, wood.Lighten(0.12f));
                return mb;
            });
        }

        public static Mesh StoneRailing(float length)
        {
            return Cached($"railing_{length:0.0}", () =>
            {
                var mb = new MeshBuilder();
                Color stone = ColorUtil.Hex("#D8CDB8");
                mb.Box(new Vector3(0, 0.45f, 0), new Vector3(0.32f, 0.9f, 0.32f), stone.Darken(0.05f), stone.Lighten(0.1f));
                mb.Box(new Vector3(0, 0.95f, 0), new Vector3(0.38f, 0.1f, 0.38f), stone.Lighten(0.08f));
                int balusters = Mathf.Max(2, Mathf.RoundToInt(length / 0.32f));
                for (int i = 1; i < balusters; i++)
                {
                    float x = length * i / balusters;
                    mb.Matrix = Matrix4x4.Translate(new Vector3(x, 0.1f, 0));
                    mb.Lathe(new List<Vector2> { new Vector2(0.07f, 0), new Vector2(0.05f, 0.2f), new Vector2(0.09f, 0.4f), new Vector2(0.05f, 0.62f), new Vector2(0.07f, 0.7f) }, 6, (t, u) => stone);
                    mb.ResetMatrix();
                }
                mb.Box(new Vector3(length * 0.5f, 0.86f, 0), new Vector3(length, 0.12f, 0.24f), stone, stone.Lighten(0.12f));
                mb.Box(new Vector3(length * 0.5f, 0.06f, 0), new Vector3(length, 0.12f, 0.26f), stone.Darken(0.08f));
                return mb;
            });
        }

        public static Mesh SignPost()
        {
            return Cached("signpost", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#8A5A32");
                mb.Box(new Vector3(0, 1.1f, 0), new Vector3(0.14f, 2.2f, 0.14f), wood.Darken(0.1f), wood);
                mb.Box(new Vector3(0, 2.25f, 0), new Vector3(0.22f, 0.12f, 0.22f), wood.Lighten(0.1f));
                return mb;
            });
        }

        /// <summary>Arrow board for a signpost pointing along local +X.</summary>
        public static Mesh SignArrow(Color color)
        {
            return Cached($"signarrow_{color}", () =>
            {
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0.45f, 0, 0), new Vector3(0.8f, 0.26f, 0.06f), color, color.Lighten(0.15f));
                mb.Triangle(new Vector3(0.85f, 0.18f, 0.031f), new Vector3(1.05f, 0, 0.031f), new Vector3(0.85f, -0.18f, 0.031f), color, color, color, true);
                mb.Triangle(new Vector3(0.85f, 0.18f, -0.031f), new Vector3(1.05f, 0, -0.031f), new Vector3(0.85f, -0.18f, -0.031f), color, color, color, true);
                return mb;
            });
        }

        public static Mesh NoticeBoard()
        {
            return Cached("noticeboard", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#8A5A32"), board = ColorUtil.Hex("#C49A6C"), roof = ColorUtil.Hex("#B5452E");
                mb.Box(new Vector3(-0.9f, 1.1f, 0), new Vector3(0.14f, 2.2f, 0.14f), wood);
                mb.Box(new Vector3(0.9f, 1.1f, 0), new Vector3(0.14f, 2.2f, 0.14f), wood);
                mb.Box(new Vector3(0, 1.45f, 0), new Vector3(1.8f, 1.1f, 0.08f), board, board);
                mb.GableRoof(new Vector3(0, 2.15f, 0), 2.0f, 0.3f, 0.35f, 0.08f, roof, wood);
                var rng = new Rng(5);
                Color[] papers = { ColorUtil.Hex("#FFF8E1"), ColorUtil.Hex("#FFE9A8"), ColorUtil.Hex("#E3F2FD") };
                for (int i = 0; i < 5; i++)
                {
                    Vector3 c = new Vector3(-0.6f + i * 0.3f + rng.Range(-0.05f, 0.05f), 1.45f + rng.Range(-0.25f, 0.25f), 0.05f);
                    mb.Box(c, new Vector3(0.26f, 0.32f, 0.01f), papers[i % papers.Length]);
                    mb.Sphere(c + new Vector3(0, 0.13f, 0.01f), 0.02f, ColorUtil.Hex("#E2483D"), 3, 4);
                }
                return mb;
            });
        }

        public static Mesh Crate()
        {
            return Cached("crate", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#B07A45");
                mb.Box(new Vector3(0, 0.35f, 0), new Vector3(0.7f, 0.7f, 0.7f), wood, wood.Lighten(0.1f));
                for (int s = -1; s <= 1; s += 2)
                {
                    mb.Box(new Vector3(0, 0.35f, 0.36f * s), new Vector3(0.72f, 0.1f, 0.02f), wood.Darken(0.25f));
                    mb.Box(new Vector3(0.36f * s, 0.35f, 0), new Vector3(0.02f, 0.1f, 0.72f), wood.Darken(0.25f));
                }
                return mb;
            });
        }

        public static Mesh Barrel()
        {
            return Cached("barrel", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#9C6638"), band = ColorUtil.Hex("#3B3B44");
                mb.Lathe(new List<Vector2> { new Vector2(0.3f, 0), new Vector2(0.36f, 0.25f), new Vector2(0.38f, 0.45f), new Vector2(0.36f, 0.65f), new Vector2(0.3f, 0.9f) }, 12,
                    (t, u) => (Mathf.Abs(t - 0.15f) < 0.04f || Mathf.Abs(t - 0.85f) < 0.04f) ? band : wood);
                mb.Disc(new Vector3(0, 0.9f, 0), 0.3f, 12, wood.Lighten(0.1f), true);
                return mb;
            });
        }

        public static Mesh Planter(float radius)
        {
            return Cached($"planter_{radius:0.0}", () =>
            {
                var mb = new MeshBuilder();
                Color stone = ColorUtil.Hex("#D2C6AE");
                mb.Lathe(new List<Vector2> { new Vector2(radius, 0), new Vector2(radius + 0.05f, 0.4f), new Vector2(radius + 0.12f, 0.45f), new Vector2(radius - 0.12f, 0.45f), new Vector2(radius - 0.12f, 0.3f) }, 20, (t, u) => t > 0.3f ? stone.Lighten(0.1f) : stone);
                mb.Disc(new Vector3(0, 0.33f, 0), radius - 0.1f, 20, ColorUtil.Hex("#6B4A2E"), true);
                var rng = new Rng((int)(radius * 100));
                for (int i = 0; i < 18; i++)
                {
                    Vector2 p = rng.InsideCircle() * (radius - 0.25f);
                    AddFlower(mb, new Vector3(p.x, 0.33f, p.y), rng, FlowerColors[rng.Range(0, FlowerColors.Length)], 1.4f);
                }
                for (int i = 0; i < 10; i++)
                {
                    Vector2 p = rng.InsideCircle() * (radius - 0.2f);
                    AddGrassTuft(mb, new Vector3(p.x, 0.33f, p.y), rng, ColorUtil.Hex("#4E8F35"), ColorUtil.Hex("#9ED86A"), 1.3f);
                }
                return mb;
            });
        }

        // ------------------------------------------------------------------ gatherables

        public static Mesh SunpetalFlower(out Mesh glow)
        {
            glow = Cached("sunpetal_glow", () =>
            {
                var mb = new MeshBuilder();
                mb.Sphere(new Vector3(0, 0.52f, 0), 0.07f, Color.white, 6, 8);
                return mb;
            });
            return Cached("sunpetal", () =>
            {
                var mb = new MeshBuilder();
                Color stem = ColorUtil.Hex("#4E8F35");
                mb.Wind = 0.5f;
                mb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0.03f, 0.25f, 0), new Vector3(0, 0.5f, 0) }, new List<float> { 0.025f, 0.022f, 0.02f }, 5, (t, a) => stem);
                for (int i = 0; i < 2; i++)
                {
                    float a = i * Mathf.PI + 0.4f;
                    mb.Ellipsoid(new Vector3(Mathf.Cos(a) * 0.1f, 0.18f + i * 0.08f, Mathf.Sin(a) * 0.1f), new Vector3(0.11f, 0.02f, 0.05f), 4, 6, _ => stem.Lighten(0.2f));
                }
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f;
                    mb.Ellipsoid(new Vector3(Mathf.Cos(a) * 0.12f, 0.52f + 0.02f, Mathf.Sin(a) * 0.12f), new Vector3(0.09f, 0.025f, 0.09f), 4, 6, _ => i % 2 == 0 ? ColorUtil.Hex("#FFC93C") : ColorUtil.Hex("#FFB020"));
                }
                mb.Wind = 0f;
                return mb;
            });
        }

        public static Mesh Dewleaf()
        {
            return Cached("dewleaf", () =>
            {
                var mb = new MeshBuilder();
                var rng = new Rng(3);
                Color leaf = ColorUtil.Hex("#3FB58A"), tip = ColorUtil.Hex("#A6F0C6");
                mb.Wind = 0.6f;
                for (int i = 0; i < 7; i++)
                {
                    float a = i / 7f * Mathf.PI * 2f;
                    var rot = Quaternion.Euler(-50f + rng.Range(-10, 10), a * Mathf.Rad2Deg, 0);
                    int n = 5;
                    for (int j = 0; j < n; j++)
                    {
                        float t0 = j / (float)n, t1 = (j + 1) / (float)n;
                        float w0 = Mathf.Sin(t0 * Mathf.PI) * 0.09f, w1 = Mathf.Sin(t1 * Mathf.PI) * 0.09f;
                        mb.Quad(rot * new Vector3(-w0, t0 * 0.45f, 0), rot * new Vector3(-w1, t1 * 0.45f, 0), rot * new Vector3(w1, t1 * 0.45f, 0), rot * new Vector3(w0, t0 * 0.45f, 0), Color.Lerp(leaf, tip, t0), true);
                    }
                }
                mb.Wind = 0f;
                return mb;
            });
        }

        public static Mesh DewDrops()
        {
            return Cached("dewdrops", () =>
            {
                var mb = new MeshBuilder();
                var rng = new Rng(8);
                for (int i = 0; i < 6; i++)
                {
                    float a = rng.Range(0, Mathf.PI * 2);
                    mb.Sphere(new Vector3(Mathf.Cos(a) * 0.18f, rng.Range(0.2f, 0.32f), Mathf.Sin(a) * 0.18f), 0.03f, Color.white, 4, 6);
                }
                return mb;
            });
        }

        public static Mesh CrystalCluster(int variant, Color baseColor, Color tipColor)
        {
            return Cached($"crystals_{variant}_{baseColor}", () =>
            {
                var rng = new Rng(variant + 91);
                var mb = new MeshBuilder();
                int n = rng.Range(4, 7);
                for (int i = 0; i < n; i++)
                {
                    float a = rng.Range(0, Mathf.PI * 2);
                    float tilt = i == 0 ? 0 : rng.Range(15f, 40f);
                    float h = i == 0 ? 0.75f : rng.Range(0.3f, 0.6f);
                    float r = h * 0.2f;
                    mb.Matrix = Matrix4x4.TRS(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (i == 0 ? 0 : 0.12f), Quaternion.Euler(tilt * Mathf.Sin(a), 0, -tilt * Mathf.Cos(a)), Vector3.one);
                    mb.Lathe(new List<Vector2> { new Vector2(r * 0.7f, -0.05f), new Vector2(r, h * 0.2f), new Vector2(r * 0.9f, h * 0.75f), new Vector2(0.001f, h) }, 6, (t, u) => Color.Lerp(baseColor, tipColor, t));
                }
                mb.ResetMatrix();
                mb.FlatShade();
                return mb;
            });
        }

        // ------------------------------------------------------------------ [PROPOSED] Mother Island districts

        /// <summary>Market stall: plank counter on four posts under a striped canopy, with goods on top.</summary>
        public static Mesh MarketStall(Color canopy, int seed)
        {
            return Cached($"stall_{canopy}_{seed}", () =>
            {
                var mb = new MeshBuilder();
                var rng = new Rng(seed);
                Color wood = ColorUtil.Hex("#A87444"), dark = ColorUtil.Hex("#7A4E2E");
                mb.Box(new Vector3(0, 0.82f, 0), new Vector3(2.2f, 0.1f, 0.9f), wood, wood.Lighten(0.15f));
                mb.Box(new Vector3(0, 0.45f, 0.38f), new Vector3(2.1f, 0.7f, 0.06f), dark);
                foreach (var c in new[] { new Vector2(-1.05f, -0.4f), new Vector2(1.05f, -0.4f), new Vector2(-1.05f, 0.4f), new Vector2(1.05f, 0.4f) })
                    mb.Box(new Vector3(c.x, c.y < 0 ? 1.05f : 1.2f, c.y), new Vector3(0.09f, c.y < 0 ? 2.1f : 2.4f, 0.09f), dark);
                // Striped canopy sloping down to the front, with a scalloped edge.
                int stripes = 8;
                for (int i = 0; i < stripes; i++)
                {
                    float x0 = -1.25f + i * 2.5f / stripes, x1 = x0 + 2.5f / stripes;
                    Color c = i % 2 == 0 ? canopy : ColorUtil.Hex("#FFF4DE");
                    mb.Quad(new Vector3(x0, 2.1f, -0.75f), new Vector3(x0, 2.45f, 0.55f), new Vector3(x1, 2.45f, 0.55f), new Vector3(x1, 2.1f, -0.75f), c, true);
                    mb.Triangle(new Vector3(x0, 2.1f, -0.75f), new Vector3(x1, 2.1f, -0.75f), new Vector3((x0 + x1) * 0.5f, 1.92f, -0.78f), c, c, c, true);
                }
                // Goods: fruit piles, jars and bundles.
                Color[] goods = { ColorUtil.Hex("#E2483D"), ColorUtil.Hex("#F2B13C"), ColorUtil.Hex("#7CC24C"), ColorUtil.Hex("#B98CFF"), ColorUtil.Hex("#5FC3E4") };
                for (int i = 0; i < 9; i++)
                {
                    Color g = goods[rng.Range(0, goods.Length)];
                    Vector3 p = new Vector3(rng.Range(-0.9f, 0.9f), 0.92f, rng.Range(-0.3f, 0.25f));
                    if (rng.Chance(0.5f)) mb.Sphere(p, rng.Range(0.07f, 0.11f), g, 4, 6);
                    else mb.Lathe(new List<Vector2> { new Vector2(0.06f, -0.05f), new Vector2(0.08f, 0.08f), new Vector2(0.05f, 0.16f), new Vector2(0.03f, 0.2f) }, 6, (t, u) => t > 0.8f ? dark : g);
                    if (!rng.Chance(0.5f)) continue;
                    mb.Matrix = Matrix4x4.Translate(p);
                    mb.Lathe(new List<Vector2> { new Vector2(0.06f, 0f), new Vector2(0.08f, 0.1f), new Vector2(0.05f, 0.18f), new Vector2(0.035f, 0.22f) }, 6, (t, u) => t > 0.8f ? dark : g);
                    mb.ResetMatrix();
                }
                mb.Box(new Vector3(-0.75f, 0.2f, -0.65f), new Vector3(0.5f, 0.4f, 0.4f), wood.Lighten(0.05f), wood.Lighten(0.15f));
                return mb;
            });
        }

        /// <summary>Tall pole with a swallow-tail pennant (element colours along the market and terrace).</summary>
        public static Mesh BannerPole(Color color, float height = 4.2f)
        {
            return Cached($"banner_{color}_{height:0.0}", () =>
            {
                var mb = new MeshBuilder();
                Color iron = ColorUtil.Hex("#3B3B44"), gold = ColorUtil.Hex("#E9C46A");
                mb.Lathe(new List<Vector2> { new Vector2(0.18f, 0), new Vector2(0.12f, 0.2f), new Vector2(0.05f, 0.3f), new Vector2(0.045f, height), new Vector2(0.001f, height + 0.05f) }, 8, (t, u) => iron);
                mb.Sphere(new Vector3(0, height + 0.1f, 0), 0.09f, gold, 5, 8);
                mb.Box(new Vector3(0.45f, height - 0.18f, 0), new Vector3(0.95f, 0.05f, 0.05f), iron);
                Vector3 a = new Vector3(0.06f, height - 0.2f, 0), b = new Vector3(0.95f, height - 0.2f, 0);
                Vector3 c = new Vector3(0.95f, height - 1.9f, 0), d = new Vector3(0.5f, height - 1.55f, 0), e = new Vector3(0.06f, height - 1.9f, 0);
                mb.Quad(a, e, d, b, color, true);
                mb.Triangle(b, d, c, color, color, color.Darken(0.15f), true);
                mb.Box(new Vector3(0.5f, height - 0.75f, 0.012f), new Vector3(0.36f, 0.36f, 0.01f), gold);
                return mb;
            });
        }

        public static Mesh HayBale()
        {
            return Cached("haybale", () =>
            {
                var mb = new MeshBuilder();
                Color straw = ColorUtil.Hex("#E8C46A"), band = ColorUtil.Hex("#9A6A3A");
                mb.Matrix = Matrix4x4.TRS(new Vector3(0, 0.42f, 0), Quaternion.Euler(0, 0, 90), Vector3.one);
                mb.Lathe(new List<Vector2> { new Vector2(0.001f, -0.6f), new Vector2(0.38f, -0.6f), new Vector2(0.42f, -0.5f), new Vector2(0.42f, 0.5f), new Vector2(0.38f, 0.6f), new Vector2(0.001f, 0.6f) }, 14,
                    (t, u) => (Mathf.Abs(t - 0.32f) < 0.03f || Mathf.Abs(t - 0.68f) < 0.03f) ? band : Color.Lerp(straw, straw.Lighten(0.2f), Mathf.Repeat(u * 7f, 1f)));
                mb.ResetMatrix();
                for (int i = 0; i < 10; i++)
                {
                    float a = i / 10f * Mathf.PI * 2f;
                    mb.Tube(new List<Vector3> { new Vector3(0.55f, 0.42f + Mathf.Sin(a) * 0.3f, Mathf.Cos(a) * 0.3f), new Vector3(0.68f, 0.38f + Mathf.Sin(a) * 0.35f, Mathf.Cos(a) * 0.34f) },
                        new List<float> { 0.015f, 0.004f }, 3, (t, u) => straw.Lighten(0.25f), false, false);
                }
                return mb;
            });
        }

        /// <summary>Wooden feeding trough (2.4 u long) with apples and greens; the water/feed surface is separate.</summary>
        public static Mesh Trough()
        {
            return Cached("trough", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#A06A3C"), dark = ColorUtil.Hex("#6E4426");
                mb.Box(new Vector3(0, 0.45f, -0.38f), new Vector3(2.4f, 0.5f, 0.1f), wood, wood.Lighten(0.12f));
                mb.Box(new Vector3(0, 0.45f, 0.38f), new Vector3(2.4f, 0.5f, 0.1f), wood, wood.Lighten(0.12f));
                mb.Box(new Vector3(-1.15f, 0.45f, 0), new Vector3(0.1f, 0.5f, 0.86f), wood);
                mb.Box(new Vector3(1.15f, 0.45f, 0), new Vector3(0.1f, 0.5f, 0.86f), wood);
                mb.Box(new Vector3(0, 0.22f, 0), new Vector3(2.4f, 0.06f, 0.86f), dark);
                foreach (float x in new[] { -0.95f, 0.95f })
                {
                    mb.Box(new Vector3(x, 0.12f, -0.32f), new Vector3(0.12f, 0.26f, 0.12f), dark);
                    mb.Box(new Vector3(x, 0.12f, 0.32f), new Vector3(0.12f, 0.26f, 0.12f), dark);
                }
                var rng = new Rng(12);
                for (int i = 0; i < 9; i++)
                    mb.Sphere(new Vector3(rng.Range(-0.95f, 0.95f), 0.62f, rng.Range(-0.22f, 0.22f)), rng.Range(0.07f, 0.1f), i % 3 == 0 ? ColorUtil.Hex("#7CC24C") : ColorUtil.Hex("#E2483D"), 4, 6);
                return mb;
            });
        }

        /// <summary>Round straw nest with a soft blanket: the dragon nap spot.</summary>
        public static Mesh NapBed()
        {
            return Cached("napbed", () =>
            {
                var mb = new MeshBuilder();
                Color straw = ColorUtil.Hex("#E2BE68"), blanket = ColorUtil.Hex("#8FC8E8"), check = ColorUtil.Hex("#F6EEDC");
                var ring = new List<Vector3>(); var rr = new List<float>();
                for (int i = 0; i <= 24; i++)
                {
                    float a = i / 24f * Mathf.PI * 2f;
                    ring.Add(new Vector3(Mathf.Cos(a) * 0.95f, 0.18f, Mathf.Sin(a) * 0.95f));
                    rr.Add(0.24f + Mathf.Sin(a * 5f) * 0.03f);
                }
                mb.Tube(ring, rr, 8, (t, u) => Color.Lerp(straw, straw.Lighten(0.25f), Mathf.Repeat(u * 3f + t * 9f, 1f)), false, false);
                // Blanket disc with a checked pattern.
                int segs = 24;
                int c0 = mb.AddVertex(new Vector3(0, 0.12f, 0), Vector3.up, check, Vector2.zero);
                for (int s = 0; s <= segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    mb.AddVertex(new Vector3(Mathf.Cos(a) * 0.82f, 0.14f + Mathf.Sin(a * 3f) * 0.02f, Mathf.Sin(a) * 0.82f), Vector3.up, s % 2 == 0 ? blanket : check, Vector2.zero);
                }
                for (int s = 0; s < segs; s++) mb.AddTriangle(c0, c0 + s + 2, c0 + s + 1);
                mb.Ellipsoid(new Vector3(0.35f, 0.24f, 0.3f), new Vector3(0.28f, 0.12f, 0.2f), 6, 8, _ => ColorUtil.Hex("#FFF4DE"));
                return mb;
            });
        }

        /// <summary>Empty stone pedestal with a ribbon: the sanctuary decor placeholder.</summary>
        public static Mesh DecorPedestal()
        {
            return Cached("decor_pedestal", () =>
            {
                var mb = new MeshBuilder();
                Color stone = ColorUtil.Hex("#DCD2BF");
                mb.Lathe(new List<Vector2> { new Vector2(0.75f, 0), new Vector2(0.75f, 0.15f), new Vector2(0.58f, 0.22f), new Vector2(0.48f, 0.3f), new Vector2(0.45f, 0.85f), new Vector2(0.6f, 0.92f), new Vector2(0.62f, 1.02f), new Vector2(0.001f, 1.03f) },
                    8, (t, u) => t > 0.8f ? stone.Lighten(0.1f) : stone);
                mb.Tube(new List<Vector3> { new Vector3(-0.47f, 0.6f, -0.1f), new Vector3(0, 0.55f, -0.48f), new Vector3(0.47f, 0.6f, -0.1f) }, new List<float> { 0.03f, 0.035f, 0.03f }, 5, (t, u) => ColorUtil.Hex("#E2483D"), false, false);
                mb.Sphere(new Vector3(0, 0.56f, -0.5f), 0.07f, ColorUtil.Hex("#E2483D"), 4, 6);
                return mb;
            });
        }

        /// <summary>Iron brazier on three legs; `glow` is the coal bed for an emissive material.</summary>
        public static Mesh Brazier(out Mesh glow)
        {
            glow = Cached("brazier_glow", () =>
            {
                var mb = new MeshBuilder();
                mb.Ellipsoid(new Vector3(0, 1.0f, 0), new Vector3(0.36f, 0.1f, 0.36f), 4, 8, _ => Color.white);
                return mb;
            });
            return Cached("brazier", () =>
            {
                var mb = new MeshBuilder();
                Color iron = ColorUtil.Hex("#3A3236");
                mb.Lathe(new List<Vector2> { new Vector2(0.12f, 0.85f), new Vector2(0.38f, 0.92f), new Vector2(0.46f, 1.08f), new Vector2(0.42f, 1.1f) }, 10, (t, u) => iron);
                for (int i = 0; i < 3; i++)
                {
                    float a = i / 3f * Mathf.PI * 2f;
                    mb.Tube(new List<Vector3> { new Vector3(Mathf.Cos(a) * 0.12f, 0.88f, Mathf.Sin(a) * 0.12f), new Vector3(Mathf.Cos(a) * 0.32f, 0.02f, Mathf.Sin(a) * 0.32f) },
                        new List<float> { 0.035f, 0.03f }, 5, (t, u) => iron);
                }
                return mb;
            });
        }

        /// <summary>A cog wheel standing on edge (axis along local Z).</summary>
        public static Mesh Gear(float radius, int teeth, Color color)
        {
            return Cached($"gear_{radius:0.00}_{teeth}_{color}", () =>
            {
                var mb = new MeshBuilder();
                mb.Matrix = Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0));
                mb.Lathe(new List<Vector2> { new Vector2(radius * 0.25f, -0.09f), new Vector2(radius * 0.8f, -0.09f), new Vector2(radius * 0.8f, 0.09f), new Vector2(radius * 0.25f, 0.09f), new Vector2(radius * 0.25f, -0.09f) },
                    teeth * 2, (t, u) => color);
                mb.ResetMatrix();
                for (int i = 0; i < teeth; i++)
                {
                    float a = i / (float)teeth * Mathf.PI * 2f;
                    mb.Matrix = Matrix4x4.TRS(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius * 0.88f, Quaternion.Euler(0, 0, a * Mathf.Rad2Deg), Vector3.one);
                    mb.Box(Vector3.zero, new Vector3(radius * 0.26f, radius * 0.22f, 0.17f), color.Lighten(0.08f));
                }
                mb.ResetMatrix();
                mb.Matrix = Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0));
                mb.Cylinder(new Vector3(0, -0.12f, 0), radius * 0.16f, 0.24f, 8, color.Darken(0.3f));
                mb.ResetMatrix();
                mb.FlatShade();
                return mb;
            });
        }

        /// <summary>Four-bladed pinwheel / windmill rotor facing local -Z (spin it around Z).</summary>
        public static Mesh Pinwheel(float radius, Color a, Color b)
        {
            return Cached($"pinwheel_{radius:0.0}_{a}", () =>
            {
                var mb = new MeshBuilder();
                for (int i = 0; i < 4; i++)
                {
                    var q = Quaternion.Euler(0, 0, i * 90f);
                    Color c = i % 2 == 0 ? a : b;
                    mb.Triangle(q * Vector3.zero, q * new Vector3(radius, radius * 0.18f, -0.02f), q * new Vector3(radius * 0.95f, radius * 0.62f, -0.06f), c, c, c.Lighten(0.2f), true);
                    mb.Triangle(q * Vector3.zero, q * new Vector3(radius * 0.95f, radius * 0.62f, -0.06f), q * new Vector3(radius * 0.25f, radius * 0.3f, -0.04f), c, c.Lighten(0.2f), c, true);
                }
                mb.Sphere(new Vector3(0, 0, -0.06f), radius * 0.09f, ColorUtil.Hex("#F2C94C"), 4, 6);
                return mb;
            });
        }

        /// <summary>Small shop counter kiosk with an awning (the bank's general-goods counter).</summary>
        public static Mesh CounterKiosk(Color awning)
        {
            return Cached($"kiosk_{awning}", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#9A6638"), light = ColorUtil.Hex("#D9B27A");
                mb.Box(new Vector3(0, 0.55f, 0), new Vector3(2.4f, 1.1f, 0.8f), wood, light);
                mb.Box(new Vector3(0, 1.13f, -0.08f), new Vector3(2.6f, 0.08f, 1.05f), light, light.Lighten(0.15f));
                for (int s = -1; s <= 1; s += 2) mb.Box(new Vector3(1.2f * s, 1.65f, 0.3f), new Vector3(0.1f, 1.1f, 0.1f), wood.Darken(0.15f));
                for (int i = 0; i < 6; i++)
                {
                    float x0 = -1.35f + i * 0.45f;
                    Color c = i % 2 == 0 ? awning : ColorUtil.Hex("#FFF4DE");
                    mb.Quad(new Vector3(x0, 2.05f, -0.75f), new Vector3(x0, 2.35f, 0.4f), new Vector3(x0 + 0.45f, 2.35f, 0.4f), new Vector3(x0 + 0.45f, 2.05f, -0.75f), c, true);
                }
                // Potion bottles on the counter.
                Color[] potion = { ColorUtil.Hex("#E2457A"), ColorUtil.Hex("#3FAE6A"), ColorUtil.Hex("#4A8AE0"), ColorUtil.Hex("#F2B13C") };
                for (int i = 0; i < 6; i++)
                {
                    mb.Matrix = Matrix4x4.Translate(new Vector3(-0.95f + i * 0.38f, 1.17f, 0.12f));
                    Color pc = potion[i % potion.Length];
                    mb.Lathe(new List<Vector2> { new Vector2(0.06f, 0), new Vector2(0.1f, 0.06f), new Vector2(0.1f, 0.14f), new Vector2(0.04f, 0.2f), new Vector2(0.035f, 0.27f), new Vector2(0.045f, 0.29f) }, 8,
                        (t, u) => t > 0.75f ? ColorUtil.Hex("#A8743F") : pc);
                    mb.ResetMatrix();
                }
                // Sign board on the front.
                mb.Box(new Vector3(0, 0.62f, -0.42f), new Vector3(1.4f, 0.4f, 0.04f), ColorUtil.Hex("#F6EBD3"));
                mb.Box(new Vector3(0, 0.62f, -0.445f), new Vector3(0.32f, 0.26f, 0.01f), ColorUtil.Hex("#E2457A"));
                return mb;
            });
        }

        /// <summary>The Auction House listing board: a framed board covered in colourful listing cards.</summary>
        public static Mesh ListingBoard()
        {
            return Cached("listing_board", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#7A4E2E"), board = ColorUtil.Hex("#C49A6C"), gold = ColorUtil.Hex("#E9C46A");
                for (int s = -1; s <= 1; s += 2) mb.Box(new Vector3(1.6f * s, 1.4f, 0), new Vector3(0.18f, 2.8f, 0.18f), wood);
                mb.Box(new Vector3(0, 1.75f, 0), new Vector3(3.1f, 1.7f, 0.1f), board);
                mb.Box(new Vector3(0, 2.68f, 0), new Vector3(3.4f, 0.16f, 0.22f), wood, wood.Lighten(0.1f));
                mb.Box(new Vector3(0, 0.86f, 0), new Vector3(3.2f, 0.1f, 0.2f), wood);
                // Gold header plate with a gavel shape.
                mb.Box(new Vector3(0, 2.95f, 0), new Vector3(1.2f, 0.4f, 0.06f), gold);
                mb.Box(new Vector3(0, 2.95f, -0.04f), new Vector3(0.5f, 0.12f, 0.02f), wood);
                var rng = new Rng(77);
                Color[] cards = { ColorUtil.Hex("#FFF8E1"), ColorUtil.Hex("#FFE9A8"), ColorUtil.Hex("#E3F2FD"), ColorUtil.Hex("#FCE4EC"), ColorUtil.Hex("#E8F5E9") };
                for (int r = 0; r < 3; r++)
                for (int c = 0; c < 6; c++)
                {
                    Vector3 p = new Vector3(-1.25f + c * 0.5f + rng.Range(-0.04f, 0.04f), 2.3f - r * 0.48f + rng.Range(-0.03f, 0.03f), -0.06f);
                    mb.Box(p, new Vector3(0.38f, 0.36f, 0.01f), cards[rng.Range(0, cards.Length)]);
                    mb.Sphere(p + new Vector3(0, 0.15f, -0.01f), 0.025f, rng.Chance(0.5f) ? ColorUtil.Hex("#E2483D") : ColorUtil.Hex("#2E5E9A"), 3, 4);
                    mb.Box(p + new Vector3(0, -0.05f, -0.007f), new Vector3(0.22f, 0.03f, 0.005f), ColorUtil.Hex("#8A6A44"));
                }
                return mb;
            });
        }

        public static Mesh TreasureChest()
        {
            return Cached("chest", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#8A5A32"), gold = ColorUtil.Hex("#E9C46A");
                mb.Box(new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.5f, 0.6f), wood, wood.Lighten(0.1f));
                mb.Matrix = Matrix4x4.TRS(new Vector3(0, 0.5f, 0), Quaternion.Euler(0, 0, 90), Vector3.one);
                mb.Lathe(new List<Vector2> { new Vector2(0.001f, -0.45f), new Vector2(0.3f, -0.45f), new Vector2(0.3f, 0.45f), new Vector2(0.001f, 0.45f) }, 12, (t, u) => u > 0.5f ? wood.Darken(0.2f) : wood.Lighten(0.08f));
                mb.ResetMatrix();
                foreach (float x in new[] { -0.32f, 0.32f })
                    mb.Box(new Vector3(x, 0.45f, 0), new Vector3(0.08f, 0.62f, 0.63f), gold);
                mb.Box(new Vector3(0, 0.45f, -0.31f), new Vector3(0.16f, 0.2f, 0.04f), gold);
                return mb;
            });
        }

        public static Mesh MineCart()
        {
            return Cached("minecart", () =>
            {
                var mb = new MeshBuilder();
                Color iron = ColorUtil.Hex("#5A5A66"), wood = ColorUtil.Hex("#8A5A32");
                mb.Box(new Vector3(0, 0.55f, 0), new Vector3(1.3f, 0.6f, 0.9f), wood, wood.Lighten(0.1f));
                mb.Box(new Vector3(0, 0.84f, 0), new Vector3(1.36f, 0.08f, 0.96f), iron);
                foreach (var w in new[] { new Vector2(-0.45f, -0.48f), new Vector2(0.45f, -0.48f), new Vector2(-0.45f, 0.48f), new Vector2(0.45f, 0.48f) })
                {
                    mb.Matrix = Matrix4x4.TRS(new Vector3(w.x, 0.2f, w.y), Quaternion.Euler(90, 0, 0), Vector3.one);
                    mb.Cylinder(new Vector3(0, -0.04f, 0), 0.2f, 0.08f, 10, iron.Darken(0.2f));
                    mb.ResetMatrix();
                }
                var rng = new Rng(31);
                for (int i = 0; i < 7; i++)
                    mb.Ellipsoid(new Vector3(rng.Range(-0.45f, 0.45f), 0.9f, rng.Range(-0.3f, 0.3f)), new Vector3(0.18f, 0.14f, 0.16f), 4, 5, _ => i % 3 == 0 ? ColorUtil.Hex("#E9C46A") : ColorUtil.Hex("#9A8A78"));
                mb.FlatShade();
                return mb;
            });
        }

        /// <summary>Copper lightning rod with coils; `glow` is the orb on top.</summary>
        public static Mesh TeslaCoil(out Mesh glow)
        {
            glow = Cached("tesla_glow", () =>
            {
                var mb = new MeshBuilder();
                mb.Sphere(new Vector3(0, 2.55f, 0), 0.22f, Color.white, 6, 8);
                return mb;
            });
            return Cached("tesla", () =>
            {
                var mb = new MeshBuilder();
                Color copper = ColorUtil.Hex("#C8743A"), dark = ColorUtil.Hex("#3B3B44");
                mb.Lathe(new List<Vector2> { new Vector2(0.4f, 0), new Vector2(0.38f, 0.25f), new Vector2(0.14f, 0.32f), new Vector2(0.1f, 2.3f), new Vector2(0.001f, 2.35f) }, 10, (t, u) => t < 0.2f ? dark : copper);
                for (int i = 0; i < 5; i++)
                {
                    float y = 0.7f + i * 0.32f;
                    var ring = new List<Vector3>(); var rr = new List<float>();
                    for (int k = 0; k <= 12; k++) { float a = k / 12f * Mathf.PI * 2f; ring.Add(new Vector3(Mathf.Cos(a) * 0.2f, y, Mathf.Sin(a) * 0.2f)); rr.Add(0.035f); }
                    mb.Tube(ring, rr, 4, (t, u) => copper.Lighten(0.15f), false, false);
                }
                return mb;
            });
        }

        /// <summary>Crooked post with a hanging lantern (ghost shop); `glow` is the lantern light.</summary>
        public static Mesh SpookyLantern(out Mesh glow)
        {
            glow = Cached("spooky_lantern_glow", () =>
            {
                var mb = new MeshBuilder();
                mb.Lathe(new List<Vector2> { new Vector2(0.08f, 1.55f), new Vector2(0.12f, 1.7f), new Vector2(0.08f, 1.84f) }, 6, (t, u) => Color.white);
                mb.Matrix = Matrix4x4.Translate(new Vector3(0.62f, 0, 0));
                mb.Lathe(new List<Vector2> { new Vector2(0.08f, 1.55f), new Vector2(0.12f, 1.7f), new Vector2(0.08f, 1.84f) }, 6, (t, u) => Color.white);
                mb.ResetMatrix();
                return mb;
            });
            return Cached("spooky_lantern", () =>
            {
                var mb = new MeshBuilder();
                Color wood = ColorUtil.Hex("#4A3A52"), iron = ColorUtil.Hex("#2A2430");
                mb.Tube(new List<Vector3> { Vector3.zero, new Vector3(0.05f, 1.2f, 0), new Vector3(-0.05f, 2.2f, 0), new Vector3(0.2f, 2.45f, 0) }, new List<float> { 0.09f, 0.07f, 0.06f, 0.04f }, 6, (t, u) => wood);
                mb.Tube(new List<Vector3> { new Vector3(-0.02f, 2.15f, 0), new Vector3(0.35f, 2.2f, 0), new Vector3(0.66f, 2.05f, 0) }, new List<float> { 0.03f, 0.03f, 0.025f }, 4, (t, u) => iron);
                foreach (float x in new[] { 0f, 0.62f })
                {
                    mb.Matrix = Matrix4x4.Translate(new Vector3(x, 0, 0));
                    mb.Lathe(new List<Vector2> { new Vector2(0.05f, 1.5f), new Vector2(0.14f, 1.54f), new Vector2(0.14f, 1.57f) }, 6, (t, u) => iron);
                    mb.Lathe(new List<Vector2> { new Vector2(0.14f, 1.84f), new Vector2(0.15f, 1.86f), new Vector2(0.02f, 1.98f) }, 6, (t, u) => iron);
                    mb.ResetMatrix();
                }
                return mb;
            });
        }

        /// <summary>A soft woven rug (flat, vertex-coloured stripes).</summary>
        public static Mesh Rug(Color main, Color stripe, float w, float d)
        {
            return Cached($"rug_{main}_{w:0.0}_{d:0.0}", () =>
            {
                var mb = new MeshBuilder();
                int bands = 7;
                for (int i = 0; i < bands; i++)
                {
                    float z0 = -d * 0.5f + i * d / bands, z1 = z0 + d / bands;
                    Color c = i == 0 || i == bands - 1 ? stripe : i % 2 == 0 ? main : main.Lighten(0.12f);
                    mb.Quad(new Vector3(-w * 0.5f, 0.02f, z0), new Vector3(-w * 0.5f, 0.02f, z1), new Vector3(w * 0.5f, 0.02f, z1), new Vector3(w * 0.5f, 0.02f, z0), c);
                }
                return mb;
            });
        }

        /// <summary>
        /// The Portal Stone at the heart of the Portal Terrace: a carved obelisk on a round dais, with a rune band;
        /// `glow` holds the floating crystal and runes for an emissive material.
        /// </summary>
        public static Mesh PortalStone(out Mesh glow)
        {
            glow = Cached("portal_stone_glow", () =>
            {
                var mb = new MeshBuilder();
                mb.Matrix = Matrix4x4.Translate(new Vector3(0, 4.25f, 0));
                mb.Lathe(new List<Vector2> { new Vector2(0.001f, -0.5f), new Vector2(0.3f, 0f), new Vector2(0.001f, 0.6f) }, 6, (t, u) => Color.white);
                mb.ResetMatrix();
                // Rune dots down the middle of each face (the obelisk's faces point at 45° + k·90°).
                for (int f = 0; f < 4; f++)
                {
                    float a = f / 4f * Mathf.PI * 2f + Mathf.PI / 4f;
                    for (int k = 0; k < 4; k++)
                        mb.Ellipsoid(new Vector3(Mathf.Cos(a) * 0.335f, 1.45f + k * 0.38f, Mathf.Sin(a) * 0.335f), new Vector3(0.07f, 0.11f, 0.07f), 4, 6, _ => Color.white);
                }
                return mb;
            });
            return Cached("portal_stone", () =>
            {
                var mb = new MeshBuilder();
                Color stone = ColorUtil.Hex("#DCD2BF"), dark = ColorUtil.Hex("#B4A890"), gold = ColorUtil.Hex("#E9C46A");
                mb.Lathe(new List<Vector2> { new Vector2(2.1f, 0), new Vector2(2.1f, 0.22f), new Vector2(1.8f, 0.26f), new Vector2(1.75f, 0.42f), new Vector2(1.1f, 0.46f), new Vector2(0.001f, 0.46f) }, 32, (t, u) => t > 0.5f ? stone : dark);
                // Four-sided tapering obelisk.
                mb.Lathe(new List<Vector2> { new Vector2(0.72f, 0.46f), new Vector2(0.66f, 0.8f), new Vector2(0.5f, 1.2f), new Vector2(0.48f, 3.0f), new Vector2(0.6f, 3.15f), new Vector2(0.3f, 3.5f), new Vector2(0.001f, 3.62f) },
                    4, (t, u) => t > 0.75f ? gold : Color.Lerp(dark, stone, t), (t, u) => 1f);
                for (int i = 0; i < 4; i++)
                {
                    float a = i / 4f * Mathf.PI * 2f;
                    mb.Box(new Vector3(Mathf.Cos(a) * 0.47f, 2.1f, Mathf.Sin(a) * 0.47f), new Vector3(0.09f, 1.7f, 0.09f), gold);
                }
                mb.FlatShade();
                return mb;
            });
        }

        static Vector3 Random3(Rng rng)
        {
            Vector3 v;
            do { v = new Vector3(rng.Range(-1f, 1f), rng.Range(-1f, 1f), rng.Range(-1f, 1f)); } while (v.sqrMagnitude > 1f || v.sqrMagnitude < 0.01f);
            return v.normalized;
        }
    }
}
