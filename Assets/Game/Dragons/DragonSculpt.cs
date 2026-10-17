using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Signed-distance "sculpt" of the baby dragon body: torso, chubby belly, neck, a big round cranium with
    /// cheeks, snout, brows and a hinged jaw, four chunky legs with toes, and a tapering tail, all blended with smooth
    /// unions into ONE seamless surface. Eye sockets, nostrils and a smiling mouth slit are carved out. The field is
    /// meshed with Surface Nets, normals come from the field gradient, and every vertex gets skin weights for the
    /// DragonRig bones plus masks (belly, muzzle, blush, mouth, socket, dorsal) that DragonFactory turns into the
    /// colours of each element. Pure C#, built once and cached (all eight dragons share the same body).
    /// </summary>
    public static class DragonSculpt
    {
        // Bone order used by the skinned mesh.
        public const int Body = 0, Neck = 1, Head = 2, Jaw = 3, Leg0 = 4, Tail0 = 8, TailCount = 6, BoneCount = 14;

        /// <summary>Rest positions (model space, feet at y = 0, facing +Z) of the 14 bones.</summary>
        public class Skeleton
        {
            public readonly Vector3[] Pos = new Vector3[BoneCount];
            public Vector3 TailEnd;
        }

        public class Result
        {
            public Vector3[] Vertices, Normals;
            public int[] Triangles;
            public BoneWeight[] Weights;
            public float[] Belly, Muzzle, Blush, Mouth, Socket, Dorsal, Band, Toes, Smooth;
            public Vector3[] EyeCenters = new Vector3[2];     // model space
            public Vector3 HeadPos;
        }

        enum Kind { Ellipsoid, RoundCone, Slit }
        enum Region { Torso, Neck, Cranium, Cheek, Snout, Brow, Jaw, Leg, Foot, Toe, Tail }

        class Prim
        {
            public Kind Kind;
            public Vector3 A, B, R;
            public float Ra, Rb, K;
            public int Bone;
            public Region Region;
            public bool Subtract;
            public Vector3 Min, Max;
        }

        static Result _cached;
        static Skeleton _cachedSkeleton;

        public static Result Get(Skeleton s)
        {
            if (_cached != null && SameSkeleton(s, _cachedSkeleton)) return _cached;
            _cached = Build(s);
            _cachedSkeleton = s;
            return _cached;
        }

        static bool SameSkeleton(Skeleton a, Skeleton b)
        {
            if (b == null) return false;
            for (int i = 0; i < BoneCount; i++) if ((a.Pos[i] - b.Pos[i]).sqrMagnitude > 1e-8f) return false;
            return true;
        }

        // ------------------------------------------------------------------ primitives

        static readonly List<Prim> Prims = new List<Prim>();
        static Vector3 _head;

        static void Ell(Vector3 c, Vector3 r, float k, int bone, Region region, bool sub = false)
        {
            Prims.Add(new Prim { Kind = Kind.Ellipsoid, A = c, R = r, K = k, Bone = bone, Region = region, Subtract = sub, Min = c - r - Vector3.one * (k + 0.012f), Max = c + r + Vector3.one * (k + 0.012f) });
        }

        static void Cone(Vector3 a, Vector3 b, float ra, float rb, float k, int bone, Region region)
        {
            float m = Mathf.Max(ra, rb) + k + 0.012f;
            Prims.Add(new Prim { Kind = Kind.RoundCone, A = a, B = b, Ra = ra, Rb = rb, K = k, Bone = bone, Region = region, Min = Vector3.Min(a, b) - Vector3.one * m, Max = Vector3.Max(a, b) + Vector3.one * m });
        }

        /// <summary>The smiling mouth: a thin slab whose mid-surface curves up at the corners.</summary>
        public static float SlitY(float x) => _head.y + 0.016f + 8.5f * x * x;
        const float SlitHalf = 0.0062f, SlitWidth = 0.052f, SlitBack = 0.1f;

        static void DefinePrims(Skeleton s)
        {
            Prims.Clear();
            Vector3 H = s.Pos[Head];
            _head = H;

            // Torso: chest, pudgy belly, rump.
            Ell(new Vector3(0, 0.25f, 0.02f), new Vector3(0.15f, 0.15f, 0.18f), 0.04f, Body, Region.Torso);
            Ell(new Vector3(0, 0.2f, 0.0f), new Vector3(0.135f, 0.125f, 0.17f), 0.04f, Body, Region.Torso);
            Ell(new Vector3(0, 0.225f, -0.11f), new Vector3(0.145f, 0.13f, 0.13f), 0.04f, Body, Region.Torso);
            // Neck.
            Cone(new Vector3(0, 0.31f, 0.1f), H + new Vector3(0, 0.0f, 0.005f), 0.094f, 0.08f, 0.05f, Neck, Region.Neck);
            // Head: cranium, back bulge, cheeks, snout, nose, brows.
            Ell(H + new Vector3(0, 0.078f, -0.005f), new Vector3(0.146f, 0.132f, 0.136f), 0.05f, Head, Region.Cranium);
            Ell(H + new Vector3(0, 0.06f, -0.06f), new Vector3(0.12f, 0.11f, 0.1f), 0.04f, Head, Region.Cranium);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Ell(H + new Vector3(0.072f * sd, 0.028f, 0.055f), new Vector3(0.078f, 0.068f, 0.075f), 0.035f, Head, Region.Cheek);
                Ell(H + new Vector3(0.064f * sd, 0.13f, 0.086f), new Vector3(0.05f, 0.021f, 0.034f), 0.02f, Head, Region.Brow);
            }
            Ell(H + new Vector3(0, 0.046f, 0.125f), new Vector3(0.088f, 0.062f, 0.086f), 0.035f, Head, Region.Snout);
            Ell(H + new Vector3(0, 0.058f, 0.188f), new Vector3(0.052f, 0.036f, 0.038f), 0.025f, Head, Region.Snout);
            // Jaw and chin (follow the Jaw bone).
            Ell(H + new Vector3(0, 0.0f, 0.118f), new Vector3(0.078f, 0.042f, 0.082f), 0.03f, Jaw, Region.Jaw);
            Ell(H + new Vector3(0, -0.016f, 0.078f), new Vector3(0.07f, 0.045f, 0.07f), 0.03f, Jaw, Region.Jaw);

            // Legs.
            for (int i = 0; i < 4; i++)
            {
                Vector3 hp = s.Pos[Leg0 + i];
                bool front = i < 2;
                int bone = Leg0 + i;
                Ell(hp + new Vector3(0, -0.025f, front ? 0f : -0.01f), front ? new Vector3(0.07f, 0.085f, 0.072f) : new Vector3(0.078f, 0.095f, 0.088f), 0.035f, bone, Region.Leg);
                Cone(hp + new Vector3(0, -0.07f, 0.006f), new Vector3(hp.x * 0.98f, 0.05f, hp.z + 0.018f), 0.05f, 0.042f, 0.025f, bone, Region.Leg);
                Ell(new Vector3(hp.x, 0.03f, hp.z + 0.04f), new Vector3(0.054f, 0.034f, 0.07f), 0.02f, bone, Region.Foot);
                for (int c = -1; c <= 1; c++)
                    Ell(new Vector3(hp.x + c * 0.024f, 0.019f, hp.z + 0.098f - Mathf.Abs(c) * 0.008f), new Vector3(0.018f, 0.017f, 0.02f), 0.012f, bone, Region.Toe);
            }

            // Tail: blends out of the rump, then tapers along the tail bones.
            Cone(new Vector3(0, 0.2f, -0.17f), s.Pos[Tail0], 0.085f, 0.075f, 0.04f, Tail0, Region.Tail);
            for (int i = 0; i < TailCount; i++)
            {
                Vector3 a = s.Pos[Tail0 + i];
                Vector3 b = i < TailCount - 1 ? s.Pos[Tail0 + i + 1] : s.TailEnd;
                float ra = Mathf.Lerp(0.075f, 0.016f, i / (float)TailCount);
                float rb = Mathf.Lerp(0.075f, 0.016f, (i + 1) / (float)TailCount);
                if (i == TailCount - 1) rb = 0.011f;
                Cone(a, b, ra, rb, 0.02f, Tail0 + i, Region.Tail);
            }

            // Carved details.
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Ell(H + new Vector3(0.064f * sd, 0.088f, 0.112f), new Vector3(0.046f, 0.054f, 0.03f), 0.012f, Head, Region.Cranium, true);
                Ell(H + new Vector3(0.023f * sd, 0.066f, 0.224f), new Vector3(0.009f, 0.0065f, 0.012f), 0.004f, Head, Region.Snout, true);
            }
            Prims.Add(new Prim { Kind = Kind.Slit, K = 0.006f, Subtract = true, Bone = Head, Min = H + new Vector3(-0.09f, -0.01f, 0.07f), Max = H + new Vector3(0.09f, 0.07f, 0.3f) });
        }

        // ------------------------------------------------------------------ distance functions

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
            return (Mathf.Sqrt(x2 * a2 * il2) + y * rr) * il2 - r1;
        }

        static float SdSlit(Vector3 p)
        {
            float x = p.x;
            float dy = Mathf.Abs(p.y - SlitY(x)) - SlitHalf;
            float dx = Mathf.Abs(x) - SlitWidth;
            float dz = (_head.z + SlitBack) - p.z;
            return Mathf.Max(dy, Mathf.Max(dx, dz));
        }

        static float PrimDist(Prim q, Vector3 p)
        {
            switch (q.Kind)
            {
                case Kind.Ellipsoid: return SdEllipsoid(p, q.A, q.R);
                case Kind.RoundCone: return SdRoundCone(p, q.A, q.B, q.Ra, q.Rb);
                default: return SdSlit(p);
            }
        }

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

        static bool InBox(Prim q, Vector3 p) =>
            p.x >= q.Min.x && p.x <= q.Max.x && p.y >= q.Min.y && p.y <= q.Max.y && p.z >= q.Min.z && p.z <= q.Max.z;

        const float Far = 0.08f;

        static float Field(Vector3 p, List<Prim> prims)
        {
            float d = Far;
            for (int i = 0; i < prims.Count; i++)
            {
                var q = prims[i];
                if (q.Subtract || !InBox(q, p)) continue;
                d = SMin(d, PrimDist(q, p), q.K);
            }
            for (int i = 0; i < prims.Count; i++)
            {
                var q = prims[i];
                if (!q.Subtract || !InBox(q, p)) continue;
                d = SSub(d, PrimDist(q, p), q.K);
            }
            return Mathf.Max(d, 0.003f - p.y); // flat soles
        }

        // ------------------------------------------------------------------ build

        static Result Build(Skeleton s)
        {
            DefinePrims(s);
            const float h = 0.006f;
            Vector3 min = new Vector3(-0.25f, -0.006f, -0.7f), max = new Vector3(0.25f, 0.66f, 0.44f);
            foreach (var q in Prims) { if (q.Subtract) continue; min = Vector3.Min(min, q.Min); max = Vector3.Max(max, q.Max); }
            int nx = Mathf.CeilToInt((max.x - min.x) / h) + 1, ny = Mathf.CeilToInt((max.y - min.y) / h) + 1, nz = Mathf.CeilToInt((max.z - min.z) / h) + 1;
            var f = new float[nx * ny * nz];
            int Idx(int x, int y, int z) => (z * ny + y) * nx + x;

            // Evaluate the field slab by slab with only the primitives that overlap each slab.
            var slab = new List<Prim>();
            for (int z = 0; z < nz; z++)
            {
                float pz = min.z + z * h;
                slab.Clear();
                foreach (var q in Prims) if (pz >= q.Min.z - h && pz <= q.Max.z + h) slab.Add(q);
                for (int y = 0; y < ny; y++)
                {
                    float py = min.y + y * h;
                    for (int x = 0; x < nx; x++)
                        f[Idx(x, y, z)] = slab.Count == 0 ? Far : Field(new Vector3(min.x + x * h, py, pz), slab);
                }
            }

            // Surface Nets: one vertex per sign-changing cell, a quad per sign-changing edge.
            var cellVert = new int[(nx - 1) * (ny - 1) * (nz - 1)];
            for (int i = 0; i < cellVert.Length; i++) cellVert[i] = -1;
            int CIdx(int x, int y, int z) => (z * (ny - 1) + y) * (nx - 1) + x;
            var verts = new List<Vector3>(30000);
            int[,] cornerOff = { { 0, 0, 0 }, { 1, 0, 0 }, { 0, 1, 0 }, { 1, 1, 0 }, { 0, 0, 1 }, { 1, 0, 1 }, { 0, 1, 1 }, { 1, 1, 1 } };
            int[,] edges = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };
            var cv = new float[8];
            for (int z = 0; z < nz - 1; z++)
            for (int y = 0; y < ny - 1; y++)
            for (int x = 0; x < nx - 1; x++)
            {
                int inside = 0;
                for (int c = 0; c < 8; c++)
                {
                    cv[c] = f[Idx(x + cornerOff[c, 0], y + cornerOff[c, 1], z + cornerOff[c, 2])];
                    if (cv[c] < 0f) inside++;
                }
                if (inside == 0 || inside == 8) continue;
                Vector3 sum = Vector3.zero;
                int n = 0;
                for (int e = 0; e < 12; e++)
                {
                    int a = edges[e, 0], b = edges[e, 1];
                    if ((cv[a] < 0f) == (cv[b] < 0f)) continue;
                    float t = cv[a] / (cv[a] - cv[b]);
                    Vector3 pa = new Vector3(cornerOff[a, 0], cornerOff[a, 1], cornerOff[a, 2]);
                    Vector3 pb = new Vector3(cornerOff[b, 0], cornerOff[b, 1], cornerOff[b, 2]);
                    sum += Vector3.Lerp(pa, pb, t);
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
                if (s0 != (f[Idx(x + 1, y, z)] < 0f))
                    Quad(cellVert[CIdx(x, y - 1, z - 1)], cellVert[CIdx(x, y, z - 1)], cellVert[CIdx(x, y, z)], cellVert[CIdx(x, y - 1, z)]);
                if (s0 != (f[Idx(x, y + 1, z)] < 0f))
                    Quad(cellVert[CIdx(x - 1, y, z - 1)], cellVert[CIdx(x, y, z - 1)], cellVert[CIdx(x, y, z)], cellVert[CIdx(x - 1, y, z)]);
                if (s0 != (f[Idx(x, y, z + 1)] < 0f))
                    Quad(cellVert[CIdx(x - 1, y - 1, z)], cellVert[CIdx(x, y - 1, z)], cellVert[CIdx(x, y, z)], cellVert[CIdx(x - 1, y, z)]);
            }

            // Project vertices onto the surface and take smooth normals from the field gradient.
            var all = Prims;
            var normals = new Vector3[verts.Count];
            const float eps = 0.0015f;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = verts[i];
                Vector3 g = Gradient(p, all, eps);
                float d = Field(p, all);
                p -= g * d;
                verts[i] = p;
                normals[i] = Gradient(p, all, eps);
            }
            // Fix winding so every triangle faces along its vertex normals.
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                Vector3 nn = normals[tris[t]] + normals[tris[t + 1]] + normals[tris[t + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) < 0f) { int tmp = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = tmp; }
            }

            var r = new Result
            {
                Vertices = verts.ToArray(), Normals = normals, Triangles = tris.ToArray(),
                Weights = new BoneWeight[verts.Count],
                Belly = new float[verts.Count], Muzzle = new float[verts.Count], Blush = new float[verts.Count], Mouth = new float[verts.Count],
                Socket = new float[verts.Count], Dorsal = new float[verts.Count], Band = new float[verts.Count], Toes = new float[verts.Count],
                Smooth = new float[verts.Count],
                HeadPos = s.Pos[Head]
            };
            for (int sd = 0; sd < 2; sd++) r.EyeCenters[sd] = s.Pos[Head] + new Vector3(0.064f * (sd == 0 ? 1f : -1f), 0.088f, 0.118f);
            ComputeAttributes(r, s);
            return r;
        }

        static Vector3 Gradient(Vector3 p, List<Prim> prims, float e)
        {
            float dx = Field(p + new Vector3(e, 0, 0), prims) - Field(p - new Vector3(e, 0, 0), prims);
            float dy = Field(p + new Vector3(0, e, 0), prims) - Field(p - new Vector3(0, e, 0), prims);
            float dz = Field(p + new Vector3(0, 0, e), prims) - Field(p - new Vector3(0, 0, e), prims);
            var g = new Vector3(dx, dy, dz);
            return g.sqrMagnitude < 1e-12f ? Vector3.up : g.normalized;
        }

        // ------------------------------------------------------------------ skin weights and colour masks

        static void ComputeAttributes(Result r, Skeleton s)
        {
            Vector3 H = s.Pos[Head];
            var spine = BellySpine(s);
            var boneW = new float[BoneCount];
            var regionW = new float[Enum.GetValues(typeof(Region)).Length];
            var dist = new float[Prims.Count];
            for (int v = 0; v < r.Vertices.Length; v++)
            {
                Vector3 p = r.Vertices[v], n = r.Normals[v];
                Array.Clear(boneW, 0, boneW.Length);
                Array.Clear(regionW, 0, regionW.Length);
                float dmin = float.MaxValue;
                for (int i = 0; i < Prims.Count; i++)
                {
                    if (Prims[i].Subtract) continue;
                    dist[i] = PrimDist(Prims[i], p);
                    dmin = Mathf.Min(dmin, dist[i]);
                }
                for (int i = 0; i < Prims.Count; i++)
                {
                    var q = Prims[i];
                    if (q.Subtract) continue;
                    float w = Mathf.Exp(-(dist[i] - dmin) / 0.014f);
                    if (w < 0.002f) continue;
                    boneW[q.Bone] += w;
                    regionW[(int)q.Region] += w;
                }

                // The mouth slit cleanly separates the upper lip (Head) from the lower lip (Jaw).
                if (p.z > H.z + 0.05f && Mathf.Abs(p.x) < 0.1f && p.y < H.y + 0.11f)
                {
                    float side = p.y - SlitY(p.x);
                    float front = MathUtil.Smooth(H.z + 0.05f, H.z + 0.09f, p.z);
                    float toJaw = MathUtil.Smooth(0.004f, -0.004f, side) * front;
                    float hj = boneW[Head] + boneW[Jaw];
                    float jawShare = Mathf.Lerp(hj > 0 ? boneW[Jaw] / hj : 0f, toJaw, front);
                    boneW[Jaw] = hj * jawShare;
                    boneW[Head] = hj * (1f - jawShare);
                }
                r.Weights[v] = TopFour(boneW);

                float total = 0f;
                foreach (var w in regionW) total += w;
                float R(Region g) => regionW[(int)g] / Mathf.Max(total, 1e-5f);

                float torso = R(Region.Torso), neck = R(Region.Neck), tail = R(Region.Tail);
                float bellyTorso = MathUtil.Smooth(-0.05f, -0.4f, n.y) * MathUtil.Smooth(0.9f, 0.55f, Mathf.Abs(n.x));
                float chest = MathUtil.Smooth(0.3f, 0.7f, n.z) * MathUtil.Smooth(0.36f, 0.28f, p.y) * MathUtil.Smooth(0.85f, 0.5f, Mathf.Abs(n.x));
                float throat = MathUtil.Smooth(0.15f, 0.55f, n.z) * MathUtil.Smooth(0.75f, 0.35f, n.y) * MathUtil.Smooth(0.8f, 0.45f, Mathf.Abs(n.x));
                float tailUnder = MathUtil.Smooth(-0.15f, -0.5f, n.y);
                r.Belly[v] = Mathf.Clamp01(torso * Mathf.Max(bellyTorso, chest) + neck * throat + tail * tailUnder);
                r.Muzzle[v] = Mathf.Clamp01(R(Region.Jaw) + R(Region.Snout) * MathUtil.Smooth(0.5f, 0.15f, n.y) + R(Region.Cheek) * MathUtil.Smooth(0.2f, -0.3f, n.y) * 0.6f);
                r.Dorsal[v] = Mathf.Clamp01((torso + tail + neck + R(Region.Cranium) * 0.6f) * MathUtil.Smooth(0.45f, 0.9f, n.y));
                r.Toes[v] = R(Region.Toe);
                float blush = 0f;
                for (int sd = -1; sd <= 1; sd += 2)
                    blush = Mathf.Max(blush, MathUtil.Smooth(0.034f, 0.012f, (p - (H + new Vector3(0.094f * sd, 0.036f, 0.098f))).magnitude));
                r.Blush[v] = blush;
                r.Mouth[v] = MathUtil.Smooth(0.006f, 0.0f, SdSlit(p)) * MathUtil.Smooth(H.z + 0.06f, H.z + 0.1f, p.z);
                float sock = 0f;
                foreach (var q in Prims)
                    if (q.Subtract && q.Kind == Kind.Ellipsoid && q.R.x > 0.03f) sock = Mathf.Max(sock, MathUtil.Smooth(0.008f, 0.0f, SdEllipsoid(p, q.A, q.R)));
                r.Socket[v] = sock;
                r.Band[v] = ArcParam(spine, p) / 0.032f;
                // Smooth skin (no scale relief) on the muzzle, round the eyes and on the face; fine scales elsewhere.
                float face = (R(Region.Cranium) + R(Region.Brow) + R(Region.Cheek)) * MathUtil.Smooth(0.0f, 0.55f, n.z) * MathUtil.Smooth(0.95f, 0.6f, n.y);
                r.Smooth[v] = Mathf.Clamp01(r.Muzzle[v] * 1.2f + sock + face * 0.75f + r.Toes[v] * 0.6f + r.Mouth[v]);
            }
        }

        static BoneWeight TopFour(float[] w)
        {
            int i0 = -1, i1 = -1, i2 = -1, i3 = -1;
            for (int i = 0; i < w.Length; i++)
            {
                if (w[i] <= 0f) continue;
                if (i0 < 0 || w[i] > w[i0]) { i3 = i2; i2 = i1; i1 = i0; i0 = i; }
                else if (i1 < 0 || w[i] > w[i1]) { i3 = i2; i2 = i1; i1 = i; }
                else if (i2 < 0 || w[i] > w[i2]) { i3 = i2; i2 = i; }
                else if (i3 < 0 || w[i] > w[i3]) i3 = i;
            }
            float s = 0f;
            float W(int i) => i >= 0 ? w[i] : 0f;
            s = W(i0) + W(i1) + W(i2) + W(i3);
            if (s <= 0f) return new BoneWeight { boneIndex0 = Body, weight0 = 1f };
            return new BoneWeight
            {
                boneIndex0 = Mathf.Max(i0, 0), weight0 = W(i0) / s,
                boneIndex1 = Mathf.Max(i1, 0), weight1 = W(i1) / s,
                boneIndex2 = Mathf.Max(i2, 0), weight2 = W(i2) / s,
                boneIndex3 = Mathf.Max(i3, 0), weight3 = W(i3) / s
            };
        }

        /// <summary>Centre line of the belly (chin → throat → chest → belly → under the tail) for the plate bands.</summary>
        static List<Vector3> BellySpine(Skeleton s)
        {
            Vector3 H = s.Pos[Head];
            var pts = new List<Vector3>
            {
                H + new Vector3(0, -0.04f, 0.13f), H + new Vector3(0, -0.06f, 0.06f), new Vector3(0, 0.3f, 0.2f), new Vector3(0, 0.2f, 0.17f),
                new Vector3(0, 0.1f, 0.05f), new Vector3(0, 0.09f, -0.08f), new Vector3(0, 0.13f, -0.2f)
            };
            for (int i = 0; i < TailCount; i++) pts.Add(s.Pos[Tail0 + i] + Vector3.down * Mathf.Lerp(0.07f, 0.016f, i / (float)TailCount));
            pts.Add(s.TailEnd);
            return pts;
        }

        static float ArcParam(List<Vector3> pts, Vector3 p)
        {
            float best = float.MaxValue, bestS = 0f, acc = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1], ab = b - a;
                float len = ab.magnitude;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(len * len, 1e-8f));
                float d = (a + ab * t - p).sqrMagnitude;
                if (d < best) { best = d; bestS = acc + t * len; }
                acc += len;
            }
            return bestS;
        }
    }
}
