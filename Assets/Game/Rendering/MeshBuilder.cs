using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonCompanion
{
    /// <summary>
    /// Procedural mesh construction helper used by every art factory in the project.
    /// All colours passed in are authored in sRGB and converted to linear for vertex colours.
    /// UV1.x stores a wind-sway weight read by the Toon shader.
    /// </summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(1024);
        public readonly List<Vector3> Normals = new List<Vector3>(1024);
        public readonly List<Color> Colors = new List<Color>(1024);
        public readonly List<Vector2> UV0 = new List<Vector2>(1024);
        public readonly List<Vector2> UV1 = new List<Vector2>(1024);
        public readonly List<int> Triangles = new List<int>(4096);

        Matrix4x4 _matrix = Matrix4x4.identity;
        Matrix4x4 _normalMatrix = Matrix4x4.identity;

        /// <summary>Wind weight written to UV1.x for subsequently added vertices (0 = rigid).</summary>
        public float Wind;

        public Matrix4x4 Matrix
        {
            get => _matrix;
            set { _matrix = value; _normalMatrix = value.inverse.transpose; }
        }

        public int VertexCount => Vertices.Count;

        public void ResetMatrix() => Matrix = Matrix4x4.identity;

        public void SetTRS(Vector3 pos, Quaternion rot, Vector3 scale) => Matrix = Matrix4x4.TRS(pos, rot, scale);

        public int AddVertex(Vector3 p, Vector3 n, Color srgb, Vector2 uv)
        {
            Vertices.Add(_matrix.MultiplyPoint3x4(p));
            Vector3 tn = _normalMatrix.MultiplyVector(n);
            Normals.Add(tn.sqrMagnitude > 1e-10f ? tn.normalized : Vector3.up);
            Colors.Add(srgb.linear);
            UV0.Add(uv);
            UV1.Add(new Vector2(Wind, 0f));
            return Vertices.Count - 1;
        }

        public void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
        }

        public void AddQuadIndices(int a, int b, int c, int d)
        {
            AddTriangle(a, b, c);
            AddTriangle(a, c, d);
        }

        // ------------------------------------------------------------------ primitives

        /// <summary>UV-sphere ellipsoid. colorFn receives the unit direction; radiusFn can deform the surface.</summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, int rings, int segments, Func<Vector3, Color> colorFn,
            Func<Vector3, float> radiusFn = null)
        {
            int start = Vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float phi = v * Mathf.PI;
                float y = Mathf.Cos(phi);
                float sr = Mathf.Sin(phi);
                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float th = u * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(sr * Mathf.Cos(th), y, sr * Mathf.Sin(th));
                    float k = radiusFn != null ? radiusFn(dir) : 1f;
                    Vector3 p = center + Vector3.Scale(dir * k, radii);
                    Vector3 n = new Vector3(dir.x / radii.x, dir.y / radii.y, dir.z / radii.z).normalized;
                    AddVertex(p, n, colorFn(dir), new Vector2(u, v));
                }
            }
            int row = segments + 1;
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = start + r * row + s;
                int b = a + row;
                AddTriangle(a, a + 1, b + 1);
                AddTriangle(a, b + 1, b);
            }
        }

        public void Sphere(Vector3 center, float radius, Color color, int rings = 10, int segments = 14)
            => Ellipsoid(center, Vector3.one * radius, rings, segments, _ => color);

        /// <summary>Tube along a poly-line with per-point radius, colour by (t along path, angle).</summary>
        public void Tube(IList<Vector3> points, IList<float> radii, int segments, Func<float, float, Color> colorFn,
            bool capStart = true, bool capEnd = true, Vector3? upHint = null)
        {
            int count = points.Count;
            if (count < 2) return;
            var tangents = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 t = i == 0 ? points[1] - points[0]
                    : i == count - 1 ? points[count - 1] - points[count - 2]
                    : points[i + 1] - points[i - 1];
                tangents[i] = t.sqrMagnitude > 1e-10f ? t.normalized : Vector3.forward;
            }
            Vector3 up = upHint ?? Vector3.up;
            Vector3 normal = Vector3.Cross(tangents[0], up);
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.Cross(tangents[0], Vector3.right);
            normal.Normalize();

            int start = Vertices.Count;
            float total = 0f;
            var lengths = new float[count];
            for (int i = 1; i < count; i++) { total += Vector3.Distance(points[i], points[i - 1]); lengths[i] = total; }

            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    // Parallel transport of the frame.
                    Quaternion q = Quaternion.FromToRotation(tangents[i - 1], tangents[i]);
                    normal = (q * normal).normalized;
                }
                Vector3 binormal = Vector3.Cross(tangents[i], normal).normalized;
                float t = total > 0 ? lengths[i] / total : 0f;
                for (int s = 0; s <= segments; s++)
                {
                    float a = (float)s / segments * Mathf.PI * 2f;
                    Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    AddVertex(points[i] + dir * radii[i], dir, colorFn(t, (float)s / segments), new Vector2((float)s / segments, t));
                }
            }
            int row = segments + 1;
            for (int i = 0; i < count - 1; i++)
            for (int s = 0; s < segments; s++)
            {
                int a = start + i * row + s;
                int b = a + row;
                AddTriangle(a, b + 1, b);
                AddTriangle(a, a + 1, b + 1);
            }
            if (capStart && radii[0] > 1e-4f) Cap(points[0], -tangents[0], start, segments, colorFn(0f, 0f), true);
            if (capEnd && radii[count - 1] > 1e-4f) Cap(points[count - 1], tangents[count - 1], start + (count - 1) * row, segments, colorFn(1f, 0f), false);
        }

        void Cap(Vector3 center, Vector3 normal, int ringStart, int segments, Color color, bool flip)
        {
            int c = AddVertex(center, normal, color, new Vector2(0.5f, 0.5f));
            // Re-use ring positions with the cap normal for a crisp cap.
            int first = Vertices.Count;
            for (int s = 0; s <= segments; s++)
            {
                Vertices.Add(Vertices[ringStart + s]);
                Normals.Add(_normalMatrix.MultiplyVector(normal).normalized);
                Colors.Add(color.linear);
                UV0.Add(Vector2.zero);
                UV1.Add(new Vector2(Wind, 0));
            }
            for (int s = 0; s < segments; s++)
            {
                if (flip) AddTriangle(c, first + s + 1, first + s);
                else AddTriangle(c, first + s, first + s + 1);
            }
        }

        /// <summary>Surface of revolution around local Y. profile: x = radius, y = height.</summary>
        public void Lathe(IList<Vector2> profile, int segments, Func<float, float, Color> colorFn, Func<float, float, float> radiusNoise = null)
        {
            int start = Vertices.Count;
            int n = profile.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = profile[Mathf.Max(0, i - 1)];
                Vector2 next = profile[Mathf.Min(n - 1, i + 1)];
                Vector2 d = next - prev;
                Vector2 pn = new Vector2(d.y, -d.x).normalized; // outward normal in profile plane
                float t = n > 1 ? (float)i / (n - 1) : 0;
                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float a = u * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float r = profile[i].x * (radiusNoise != null ? radiusNoise(t, u) : 1f);
                    Vector3 p = new Vector3(ca * r, profile[i].y, sa * r);
                    Vector3 nn = new Vector3(ca * pn.x, pn.y, sa * pn.x);
                    AddVertex(p, nn, colorFn(t, u), new Vector2(u, t));
                }
            }
            int row = segments + 1;
            for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < segments; s++)
            {
                int a = start + i * row + s;
                int b = a + row;
                AddTriangle(a, b, b + 1);
                AddTriangle(a, b + 1, a + 1);
            }
        }

        public void Cylinder(Vector3 baseCenter, float radius, float height, int segments, Color color, bool caps = true)
        {
            var saved = _matrix;
            Matrix = saved * Matrix4x4.Translate(baseCenter);
            var prof = new List<Vector2> { new Vector2(radius, 0), new Vector2(radius, height) };
            Lathe(prof, segments, (t, u) => color);
            if (caps)
            {
                Disc(new Vector3(0, height, 0), radius, segments, color, true);
                Disc(Vector3.zero, radius, segments, color, false);
            }
            Matrix = saved;
        }

        public void Cone(Vector3 baseCenter, float radius, float height, int segments, Color baseColor, Color tipColor)
        {
            var saved = _matrix;
            Matrix = saved * Matrix4x4.Translate(baseCenter);
            var prof = new List<Vector2> { new Vector2(radius, 0), new Vector2(radius * 0.5f, height * 0.5f), new Vector2(0.001f, height) };
            Lathe(prof, segments, (t, u) => Color.Lerp(baseColor, tipColor, t));
            Disc(Vector3.zero, radius, segments, baseColor, false);
            Matrix = saved;
        }

        public void Disc(Vector3 center, float radius, int segments, Color color, bool facingUp)
        {
            Vector3 n = facingUp ? Vector3.up : Vector3.down;
            int c = AddVertex(center, n, color, new Vector2(0.5f, 0.5f));
            int first = Vertices.Count;
            for (int s = 0; s <= segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                AddVertex(center + new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius), n, color,
                    new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int s = 0; s < segments; s++)
            {
                if (facingUp) AddTriangle(c, first + s + 1, first + s);
                else AddTriangle(c, first + s, first + s + 1);
            }
        }

        /// <summary>Axis-aligned (in current matrix) box with flat normals.</summary>
        public void Box(Vector3 center, Vector3 size, Color color, Color? topColor = null)
        {
            Vector3 h = size * 0.5f;
            Color top = topColor ?? color;
            Face(center, new Vector3(0, h.y, 0), new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z), Vector3.up, top, size.x, size.z);
            Face(center, new Vector3(0, -h.y, 0), new Vector3(-h.x, 0, 0), new Vector3(0, 0, h.z), Vector3.down, color * 0.8f, size.x, size.z);
            Face(center, new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z), new Vector3(0, h.y, 0), Vector3.right, color, size.z, size.y);
            Face(center, new Vector3(-h.x, 0, 0), new Vector3(0, 0, -h.z), new Vector3(0, h.y, 0), Vector3.left, color, size.z, size.y);
            Face(center, new Vector3(0, 0, h.z), new Vector3(-h.x, 0, 0), new Vector3(0, h.y, 0), Vector3.forward, color, size.x, size.y);
            Face(center, new Vector3(0, 0, -h.z), new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0), Vector3.back, color, size.x, size.y);
        }

        void Face(Vector3 c, Vector3 offset, Vector3 right, Vector3 up, Vector3 normal, Color color, float w, float h)
        {
            Vector3 o = c + offset;
            int a = AddVertex(o - right - up, normal, color, new Vector2(0, 0));
            int b = AddVertex(o - right + up, normal, color, new Vector2(0, h));
            int d = AddVertex(o + right + up, normal, color, new Vector2(w, h));
            int e = AddVertex(o + right - up, normal, color, new Vector2(w, 0));
            AddQuadIndices(a, b, d, e);
        }

        /// <summary>Quad from four corners (flat normal), optionally double sided.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, bool doubleSided = false)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i0 = AddVertex(a, n, color, new Vector2(0, 0));
            int i1 = AddVertex(b, n, color, new Vector2(0, 1));
            int i2 = AddVertex(c, n, color, new Vector2(1, 1));
            int i3 = AddVertex(d, n, color, new Vector2(1, 0));
            AddQuadIndices(i0, i1, i2, i3);
            if (doubleSided)
            {
                int j0 = AddVertex(a, -n, color, new Vector2(0, 0));
                int j1 = AddVertex(b, -n, color, new Vector2(0, 1));
                int j2 = AddVertex(c, -n, color, new Vector2(1, 1));
                int j3 = AddVertex(d, -n, color, new Vector2(1, 0));
                AddQuadIndices(j0, j3, j2, j1);
            }
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc, bool doubleSided = false)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i0 = AddVertex(a, n, ca, Vector2.zero);
            int i1 = AddVertex(b, n, cb, Vector2.up);
            int i2 = AddVertex(c, n, cc, Vector2.one);
            AddTriangle(i0, i1, i2);
            if (doubleSided)
            {
                int j0 = AddVertex(a, -n, ca, Vector2.zero);
                int j1 = AddVertex(b, -n, cb, Vector2.up);
                int j2 = AddVertex(c, -n, cc, Vector2.one);
                AddTriangle(j0, j2, j1);
            }
        }

        /// <summary>Gable roof prism spanning X (width) and Z (depth), ridge along X.</summary>
        public void GableRoof(Vector3 baseCenter, float width, float depth, float height, float overhang, Color color, Color edgeColor)
        {
            float hw = width * 0.5f + overhang, hd = depth * 0.5f + overhang;
            Vector3 b = baseCenter;
            Vector3 fl = b + new Vector3(-hw, 0, -hd), fr = b + new Vector3(hw, 0, -hd);
            Vector3 bl = b + new Vector3(-hw, 0, hd), br = b + new Vector3(hw, 0, hd);
            Vector3 rl = b + new Vector3(-hw, height, 0), rr = b + new Vector3(hw, height, 0);
            // Two sloped faces (front and back).
            Quad(fl, rl, rr, fr, color);
            Quad(br, rr, rl, bl, color);
            // Gable ends (triangles) — slightly inset so walls show beneath.
            Vector3 inset = new Vector3(overhang * 0.6f, 0, 0);
            Triangle(fl + inset + new Vector3(0, 0, overhang), bl + inset - new Vector3(0, 0, overhang), rl + inset, edgeColor, edgeColor, edgeColor);
            Triangle(br - inset - new Vector3(0, 0, overhang), fr - inset + new Vector3(0, 0, overhang), rr - inset, edgeColor, edgeColor, edgeColor);
            // Underside so the overhang isn't see-through.
            Quad(fl, fr, br, bl, edgeColor * 0.6f);
        }

        /// <summary>Appends another builder's geometry transformed by the current matrix.</summary>
        public void Append(MeshBuilder other)
        {
            int offset = Vertices.Count;
            for (int i = 0; i < other.Vertices.Count; i++)
            {
                Vertices.Add(_matrix.MultiplyPoint3x4(other.Vertices[i]));
                Normals.Add(_normalMatrix.MultiplyVector(other.Normals[i]).normalized);
                Colors.Add(other.Colors[i]);
                UV0.Add(other.UV0[i]);
                UV1.Add(other.UV1[i]);
            }
            for (int i = 0; i < other.Triangles.Count; i++) Triangles.Add(other.Triangles[i] + offset);
        }

        /// <summary>Splits shared vertices so each triangle gets a flat normal (low-poly rock look).</summary>
        public void FlatShade()
        {
            var v = new List<Vector3>(Triangles.Count);
            var n = new List<Vector3>(Triangles.Count);
            var c = new List<Color>(Triangles.Count);
            var u0 = new List<Vector2>(Triangles.Count);
            var u1 = new List<Vector2>(Triangles.Count);
            var t = new List<int>(Triangles.Count);
            for (int i = 0; i < Triangles.Count; i += 3)
            {
                int a = Triangles[i], b = Triangles[i + 1], d = Triangles[i + 2];
                Vector3 fn = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[d] - Vertices[a]).normalized;
                foreach (int idx in new[] { a, b, d })
                {
                    t.Add(v.Count);
                    v.Add(Vertices[idx]); n.Add(fn); c.Add(Colors[idx]); u0.Add(UV0[idx]); u1.Add(UV1[idx]);
                }
            }
            Vertices.Clear(); Vertices.AddRange(v);
            Normals.Clear(); Normals.AddRange(n);
            Colors.Clear(); Colors.AddRange(c);
            UV0.Clear(); UV0.AddRange(u0);
            UV1.Clear(); UV1.AddRange(u1);
            Triangles.Clear(); Triangles.AddRange(t);
        }

        public Mesh ToMesh(string name, bool recalcNormals = false)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetColors(Colors);
            mesh.SetUVs(0, UV0);
            mesh.SetUVs(1, UV1);
            mesh.SetTriangles(Triangles, 0);
            if (recalcNormals) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Clear()
        {
            Vertices.Clear(); Normals.Clear(); Colors.Clear(); UV0.Clear(); UV1.Clear(); Triangles.Clear();
            ResetMatrix();
            Wind = 0;
        }
    }
}
