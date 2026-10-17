using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// General signed-distance sculpting for creatures and bosses: smooth-blended ellipsoids and round cones
    /// (each bound to a bone, with a colour), colour-only paint volumes (bellies, masks, spots), meshed with
    /// Surface Nets into one smooth skinned mesh. Same technique as the dragon sculpt, scale-independent.
    /// </summary>
    public class SdfModel
    {
        public enum Kind { Ellipsoid, RoundCone }

        public class Prim
        {
            public Kind Kind;
            public Vector3 A, B, R;
            public float Ra, Rb, K;
            public int Bone;
            public Color Color;
            public float Smooth = 1f;      // 1 = smooth skin, 0 = scaled (shader scale pattern)
            public bool Subtract;
            public Vector3 Min, Max;
        }

        public class Paint
        {
            public Vector3 C, R;
            public Color Color;
            public float Soft = 0.35f;     // 0 = hard edge .. 1 = very soft
            public bool Mirror;            // also paint at -x
        }

        public readonly List<Prim> Prims = new List<Prim>();
        public readonly List<Paint> Paints = new List<Paint>();
        public float GroundY = float.MinValue;  // flat soles below this height

        public Prim Ellipsoid(Vector3 c, Vector3 r, int bone, Color color, float k = 0.04f, float smooth = 1f)
        {
            var p = new Prim { Kind = Kind.Ellipsoid, A = c, R = r, Bone = bone, Color = color, K = Mathf.Max(0.002f, k), Smooth = smooth };
            float pad = k + 0.01f;
            p.Min = c - r - Vector3.one * pad; p.Max = c + r + Vector3.one * pad;
            Prims.Add(p);
            return p;
        }

        public Prim Cone(Vector3 a, Vector3 b, float ra, float rb, int bone, Color color, float k = 0.04f, float smooth = 1f)
        {
            var p = new Prim { Kind = Kind.RoundCone, A = a, B = b, Ra = ra, Rb = rb, Bone = bone, Color = color, K = Mathf.Max(0.002f, k), Smooth = smooth };
            float r = Mathf.Max(ra, rb) + k + 0.01f;
            p.Min = Vector3.Min(a, b) - Vector3.one * r; p.Max = Vector3.Max(a, b) + Vector3.one * r;
            Prims.Add(p);
            return p;
        }

        /// <summary>Mirrored pair (x and -x) for legs, ears, eyes sockets…</summary>
        public void MirrorEllipsoid(Vector3 c, Vector3 r, int boneL, int boneR, Color color, float k = 0.04f, float smooth = 1f)
        {
            Ellipsoid(c, r, boneL, color, k, smooth);
            Ellipsoid(new Vector3(-c.x, c.y, c.z), r, boneR, color, k, smooth);
        }

        public void MirrorCone(Vector3 a, Vector3 b, float ra, float rb, int boneL, int boneR, Color color, float k = 0.04f, float smooth = 1f)
        {
            Cone(a, b, ra, rb, boneL, color, k, smooth);
            Cone(new Vector3(-a.x, a.y, a.z), new Vector3(-b.x, b.y, b.z), ra, rb, boneR, color, k, smooth);
        }

        public Prim Carve(Vector3 c, Vector3 r, float k = 0.02f)
        {
            var p = Ellipsoid(c, r, 0, Color.black, k);
            p.Subtract = true;
            return p;
        }

        public void PaintEllipsoid(Vector3 c, Vector3 r, Color color, float soft = 0.35f, bool mirror = false)
            => Paints.Add(new Paint { C = c, R = r, Color = color, Soft = soft, Mirror = mirror });

        public Vector3 BoundsMin()
        {
            Vector3 min = Vector3.one * float.MaxValue;
            foreach (var p in Prims) if (!p.Subtract) min = Vector3.Min(min, p.Min);
            return min;
        }

        public Vector3 BoundsMax()
        {
            Vector3 max = Vector3.one * float.MinValue;
            foreach (var p in Prims) if (!p.Subtract) max = Vector3.Max(max, p.Max);
            return max;
        }
    }

    public static class SdfSculptor
    {
        public class Result
        {
            public Vector3[] Vertices, Normals;
            public int[] Triangles;
            public Color[] Colors;          // linear
            public Vector2[] Uv1;           // x = smooth skin
            public BoneWeight[] Weights;
        }

        static float SdEllipsoid(Vector3 p, Vector3 c, Vector3 r)
        {
            float x = (p.x - c.x) / r.x, y = (p.y - c.y) / r.y, z = (p.z - c.z) / r.z;
            float k0 = Mathf.Sqrt(x * x + y * y + z * z);
            float x2 = x / r.x, y2 = y / r.y, z2 = z / r.z;
            float k1 = Mathf.Sqrt(x2 * x2 + y2 * y2 + z2 * z2);
            return k1 < 1e-6f ? -Mathf.Min(r.x, Mathf.Min(r.y, r.z)) : k0 * (k0 - 1f) / k1;
        }

        static float SdRoundCone(Vector3 p, Vector3 a, Vector3 b, float r1, float r2)
        {
            Vector3 ba = b - a;
            float l2 = Vector3.Dot(ba, ba);
            if (l2 < 1e-8f) return (p - a).magnitude - Mathf.Max(r1, r2);
            float rr = r1 - r2;
            float a2 = l2 - rr * rr;
            float il2 = 1f / l2;
            Vector3 pa = p - a;
            float y = Vector3.Dot(pa, ba);
            float z = y - l2;
            Vector3 xv = pa * l2 - ba * y;
            float x2 = Vector3.Dot(xv, xv);
            float y2 = y * y * l2;
            float z2 = z * z * l2;
            float k = Mathf.Sign(rr) * rr * rr * x2;
            if (Mathf.Sign(z) * a2 * z2 > k) return Mathf.Sqrt(x2 + z2) * il2 - r2;
            if (Mathf.Sign(y) * a2 * y2 < k) return Mathf.Sqrt(x2 + y2) * il2 - r1;
            return (Mathf.Sqrt(Mathf.Max(0f, x2 * a2 * il2)) + y * rr) * il2 - r1;
        }

        static float Dist(SdfModel.Prim q, Vector3 p) => q.Kind == SdfModel.Kind.Ellipsoid ? SdEllipsoid(p, q.A, q.R) : SdRoundCone(p, q.A, q.B, q.Ra, q.Rb);

        static float SMin(float a, float b, float k)
        {
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        static float SSub(float d, float sub, float k)
        {
            float h = Mathf.Clamp01(0.5f - 0.5f * (d + sub) / k);
            return Mathf.Lerp(d, -sub, h) + k * h * (1f - h);
        }

        static bool InBox(SdfModel.Prim q, Vector3 p) =>
            p.x >= q.Min.x && p.x <= q.Max.x && p.y >= q.Min.y && p.y <= q.Max.y && p.z >= q.Min.z && p.z <= q.Max.z;

        static float Field(Vector3 p, List<SdfModel.Prim> prims, float far, float groundY)
        {
            float d = far;
            for (int i = 0; i < prims.Count; i++)
            {
                var q = prims[i];
                if (q.Subtract || !InBox(q, p)) continue;
                d = SMin(d, Dist(q, p), q.K);
            }
            for (int i = 0; i < prims.Count; i++)
            {
                var q = prims[i];
                if (!q.Subtract || !InBox(q, p)) continue;
                d = SSub(d, Dist(q, p), q.K);
            }
            return groundY > float.MinValue ? Mathf.Max(d, groundY - p.y) : d;
        }

        static readonly Dictionary<string, Result> Cache = new Dictionary<string, Result>();

        /// <summary>Meshes a model (cached by key). cells = resolution along the longest side.</summary>
        public static Result Build(string key, SdfModel m, int boneCount, int cells = 84)
        {
            if (key != null && Cache.TryGetValue(key, out var cached)) return cached;
            Vector3 min = m.BoundsMin(), max = m.BoundsMax();
            Vector3 size = max - min;
            float h = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) / cells;
            min -= Vector3.one * h * 2f; max += Vector3.one * h * 2f;
            float far = h * 6f;
            int nx = Mathf.CeilToInt((max.x - min.x) / h) + 1, ny = Mathf.CeilToInt((max.y - min.y) / h) + 1, nz = Mathf.CeilToInt((max.z - min.z) / h) + 1;
            var f = new float[nx * ny * nz];
            int Idx(int x, int y, int z) => (z * ny + y) * nx + x;
            // Pure math on read-only primitives, so slabs are evaluated in parallel (same result as serial).
            var allPrims = m.Prims;
            float groundY = m.GroundY;
            Vector3 fmin = min;
            Parallel.For(0, nz, z =>
            {
                float pz = fmin.z + z * h;
                var slab = new List<SdfModel.Prim>();
                foreach (var q in allPrims) if (pz >= q.Min.z - h && pz <= q.Max.z + h) slab.Add(q);
                int baseIdx = z * ny * nx;
                for (int y = 0; y < ny; y++)
                {
                    float py = fmin.y + y * h;
                    int row = baseIdx + y * nx;
                    for (int x = 0; x < nx; x++)
                        f[row + x] = slab.Count == 0 ? far : Field(new Vector3(fmin.x + x * h, py, pz), slab, far, groundY);
                }
            });

            // Surface Nets.
            var cellVert = new int[(nx - 1) * (ny - 1) * (nz - 1)];
            for (int i = 0; i < cellVert.Length; i++) cellVert[i] = -1;
            int CIdx(int x, int y, int z) => (z * (ny - 1) + y) * (nx - 1) + x;
            var verts = new List<Vector3>(20000);
            int[,] co = { { 0, 0, 0 }, { 1, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 0, 0, 1 }, { 1, 0, 1 }, { 0, 1, 1 }, { 1, 1, 1 } };
            int[,] edges = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };
            var cv = new float[8];
            for (int z = 0; z < nz - 1; z++)
            for (int y = 0; y < ny - 1; y++)
            for (int x = 0; x < nx - 1; x++)
            {
                int inside = 0;
                for (int c = 0; c < 8; c++) { cv[c] = f[Idx(x + co[c, 0], y + co[c, 1], z + co[c, 2])]; if (cv[c] < 0f) inside++; }
                if (inside == 0 || inside == 8) continue;
                Vector3 sum = Vector3.zero; int n = 0;
                for (int e = 0; e < 12; e++)
                {
                    int a = edges[e, 0], b = edges[e, 1];
                    if ((cv[a] < 0f) == (cv[b] < 0f)) continue;
                    float t = cv[a] / (cv[a] - cv[b]);
                    sum += Vector3.Lerp(new Vector3(co[a, 0], co[a, 1], co[a, 2]), new Vector3(co[b, 0], co[b, 1], co[b, 2]), t);
                    n++;
                }
                Vector3 local = sum / n;
                cellVert[CIdx(x, y, z)] = verts.Count;
                verts.Add(min + new Vector3(x + local.x, y + local.y, z + local.z) * h);
            }
            var tris = new List<int>(verts.Count * 6);
            void Quad(int a, int b, int c, int d)
            {
                if (a < 0 || b < 0 || c < 0 || d < 0) return;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(d);
            }
            for (int z = 1; z < nz - 1; z++)
            for (int y = 1; y < ny - 1; y++)
            for (int x = 1; x < nx - 1; x++)
            {
                bool s0 = f[Idx(x, y, z)] < 0f;
                if (s0 != (f[Idx(x + 1, y, z)] < 0f)) Quad(cellVert[CIdx(x, y - 1, z - 1)], cellVert[CIdx(x, y, z - 1)], cellVert[CIdx(x, y, z)], cellVert[CIdx(x, y - 1, z)]);
                if (s0 != (f[Idx(x, y + 1, z)] < 0f)) Quad(cellVert[CIdx(x - 1, y, z - 1)], cellVert[CIdx(x, y, z - 1)], cellVert[CIdx(x, y, z)], cellVert[CIdx(x - 1, y, z)]);
                if (s0 != (f[Idx(x, y, z + 1)] < 0f)) Quad(cellVert[CIdx(x - 1, y - 1, z)], cellVert[CIdx(x, y - 1, z)], cellVert[CIdx(x, y, z)], cellVert[CIdx(x - 1, y, z)]);
            }

            // Project onto the surface, smooth normals from the gradient.
            var prims = m.Prims;
            var vArr = verts.ToArray();
            var normals = new Vector3[vArr.Length];
            float eps = h * 0.25f;
            Vector3 Grad(Vector3 p)
            {
                float dx = Field(p + new Vector3(eps, 0, 0), prims, far, m.GroundY) - Field(p - new Vector3(eps, 0, 0), prims, far, m.GroundY);
                float dy = Field(p + new Vector3(0, eps, 0), prims, far, m.GroundY) - Field(p - new Vector3(0, eps, 0), prims, far, m.GroundY);
                float dz = Field(p + new Vector3(0, 0, eps), prims, far, m.GroundY) - Field(p - new Vector3(0, 0, eps), prims, far, m.GroundY);
                var g = new Vector3(dx, dy, dz);
                return g.sqrMagnitude < 1e-14f ? Vector3.up : g.normalized;
            }
            Parallel.For(0, vArr.Length, i =>
            {
                Vector3 p = vArr[i];
                p -= Grad(p) * Field(p, prims, far, groundY);
                vArr[i] = p;
                normals[i] = Grad(p);
            });
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = vArr[tris[t]], b = vArr[tris[t + 1]], c = vArr[tris[t + 2]];
                Vector3 nn = normals[tris[t]] + normals[tris[t + 1]] + normals[tris[t + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) < 0f) { int tmp = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = tmp; }
            }

            // Colours, smoothness and skin weights from the nearest primitives.
            int nv = vArr.Length;
            var r = new Result { Vertices = vArr, Normals = normals, Triangles = tris.ToArray(), Colors = new Color[nv], Uv1 = new Vector2[nv], Weights = new BoneWeight[nv] };
            var primLinear = new Color[prims.Count];
            for (int i = 0; i < prims.Count; i++) primLinear[i] = prims[i].Color.linear;
            var paints = m.Paints;
            var paintLinear = new Color[paints.Count];
            for (int i = 0; i < paints.Count; i++) paintLinear[i] = paints[i].Color.linear;
            Color grayLinear = Color.gray.linear;
            int boneSlots = Mathf.Max(1, boneCount);
            Parallel.For(0, nv, () => new float[boneSlots], (v, _, boneW) =>
            {
                Vector3 p = vArr[v];
                for (int b = 0; b < boneW.Length; b++) boneW[b] = 0f;
                Color col = Color.black; float cw = 0f, smooth = 0f;
                for (int qi = 0; qi < prims.Count; qi++)
                {
                    var q = prims[qi];
                    if (q.Subtract) continue;
                    float d = Mathf.Max(0f, Dist(q, p));
                    float soft = q.K * 0.6f + h * 1.5f;
                    float w = Mathf.Exp(-d / soft);
                    if (w < 1e-4f) continue;
                    col += primLinear[qi] * w; cw += w; smooth += q.Smooth * w;
                    float bw = Mathf.Exp(-d / (q.K * 0.9f + h * 2f));
                    if (q.Bone >= 0 && q.Bone < boneW.Length) boneW[q.Bone] += bw;
                }
                Color c = cw > 0f ? col / cw : grayLinear;
                for (int pi = 0; pi < paints.Count; pi++)
                {
                    var pt = paints[pi];
                    float k = PaintWeight(pt, p);
                    if (pt.Mirror) k = Mathf.Max(k, PaintWeight(pt, new Vector3(-p.x, p.y, p.z)));
                    if (k > 0f) c = Color.Lerp(c, paintLinear[pi], k);
                }
                r.Colors[v] = c.WithAlpha(1f);
                r.Uv1[v] = new Vector2(cw > 0f ? smooth / cw : 1f, 0f);
                r.Weights[v] = TopFour(boneW);
                return boneW;
            }, _ => { });
            if (key != null) Cache[key] = r;
            return r;
        }

        static float PaintWeight(SdfModel.Paint pt, Vector3 p)
        {
            Vector3 d = p - pt.C;
            float e = Mathf.Sqrt((d.x / pt.R.x) * (d.x / pt.R.x) + (d.y / pt.R.y) * (d.y / pt.R.y) + (d.z / pt.R.z) * (d.z / pt.R.z));
            return 1f - MathUtil.Smooth(1f - pt.Soft, 1f, e);
        }

        static BoneWeight TopFour(float[] w)
        {
            int i0 = -1, i1 = -1, i2 = -1, i3 = -1;
            for (int i = 0; i < w.Length; i++)
            {
                if (i0 < 0 || w[i] > w[i0]) { i3 = i2; i2 = i1; i1 = i0; i0 = i; }
                else if (i1 < 0 || w[i] > w[i1]) { i3 = i2; i2 = i1; i1 = i; }
                else if (i2 < 0 || w[i] > w[i2]) { i3 = i2; i2 = i; }
                else if (i3 < 0 || w[i] > w[i3]) i3 = i;
            }
            float a = i0 >= 0 ? w[i0] : 0, b = i1 >= 0 ? w[i1] : 0, c = i2 >= 0 ? w[i2] : 0, d = i3 >= 0 ? w[i3] : 0;
            // Sharpen so joints bend smoothly but limbs stay rigid.
            a *= a; b *= b; c *= c; d *= d;
            float s = a + b + c + d;
            if (s <= 1e-8f) return new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            return new BoneWeight
            {
                boneIndex0 = Mathf.Max(0, i0), weight0 = a / s,
                boneIndex1 = Mathf.Max(0, i1), weight1 = b / s,
                boneIndex2 = Mathf.Max(0, i2), weight2 = c / s,
                boneIndex3 = Mathf.Max(0, i3), weight3 = d / s
            };
        }

        /// <summary>Builds a skinned mesh for the bones in their rest pose under <paramref name="skin"/>.</summary>
        public static Mesh ToSkinnedMesh(string name, Result r, Transform[] bones, Transform skin)
        {
            var mesh = new Mesh { name = name };
            if (r.Vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = r.Vertices;
            mesh.normals = r.Normals;
            mesh.colors = r.Colors;
            mesh.SetUVs(1, new List<Vector2>(r.Uv1));
            mesh.SetUVs(2, new List<Vector3>(r.Vertices));
            mesh.SetUVs(3, new List<Vector3>(r.Normals));
            mesh.triangles = r.Triangles;
            mesh.boneWeights = r.Weights;
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * skin.localToWorldMatrix;
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
