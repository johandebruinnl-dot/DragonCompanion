using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Procedural dragon egg for the hatching scene. The shell is split into irregular pieces by a weighted,
    /// noise-warped Voronoi partition of the egg surface (organic cracks, never symmetrical pie slices). Every
    /// vertex stores its distance to the nearest crack line and the order in which it cracks, so the Egg shader
    /// can grow glowing cracks outward from an impact point before the shell breaks. The bottom piece stays in
    /// the nest as a cradle; the rest fly off and tumble. Presentation only.
    /// </summary>
    public class HatchingEgg : MonoBehaviour
    {
        public const float Radius = 0.22f;
        public const float TopHeight = Radius * 1.38f;
        public const float BottomHeight = Radius;

        public Material Material { get; private set; }
        public Transform Pivot { get; private set; }   // wobble pivot at the egg's base
        public Transform Cup { get; private set; }     // the piece that stays in the nest
        public readonly List<Transform> Pieces = new List<Transform>();
        public Vector3 CrackOriginLocal { get; private set; }

        class Flight { public Transform T; public Vector3 V, Spin; public float Age; public bool Landed; public Vector3 Scale; }
        readonly List<Flight> _flying = new List<Flight>();
        float _groundY;

        public int FlyingCount => _flying.Count;

        /// <summary>Builds an egg for the element; its base sits at the object's origin, local +Z faces the viewer.</summary>
        public static HatchingEgg Create(ElementId element, int seed)
        {
            var go = new GameObject("Egg_" + element);
            var egg = go.AddComponent<HatchingEgg>();
            egg.Pivot = new GameObject("Pivot").transform;
            egg.Pivot.SetParent(go.transform, false);
            egg.Material = new Material(MaterialLibrary.EggShader) { name = "egg_" + element };
            Color glow = VfxFactory.ElementColor(element);
            egg.Material.SetColor("_CrackColor", Color.Lerp(glow, Color.white, 0.25f));
            egg.Material.SetFloat("_Crack", 0f);
            egg.Material.SetFloat("_Glow", 0f);
            egg.Build(element, seed);
            return egg;
        }

        void Build(ElementId element, int seed)
        {
            var rng = new Rng(seed);
            var pal = DragonFactory.PaletteFor(element);

            // Fragment seeds: a big bottom cup, a ring of irregular side pieces and a top cap.
            var seeds = new List<Vector3>();
            var weights = new List<float>();
            seeds.Add(Vector3.down); weights.Add(0.66f);
            int ring = 8;
            for (int i = 0; i < ring; i++)
            {
                float az = (i + rng.Range(-0.32f, 0.32f)) / ring * Mathf.PI * 2f;
                float el = rng.Range(-0.12f, 0.62f);
                seeds.Add(Dir(az, el)); weights.Add(rng.Range(0.9f, 1.12f));
            }
            seeds.Add((Vector3.up + new Vector3(rng.Range(-0.2f, 0.2f), 0, rng.Range(-0.2f, 0.2f))).normalized); weights.Add(1.05f);
            // Hairline cracks near the impact point (do not split the shell).
            var minor = new List<Vector3>();
            for (int i = 0; i < 18; i++) minor.Add(Random3(rng));

            CrackOriginLocal = Surface(new Vector3(0.28f, 0.42f, 1f).normalized);
            Vector3 originDir = DirOf(CrackOriginLocal);

            float Metric(Vector3 u, int i) =>
                Mathf.Acos(Mathf.Clamp(Vector3.Dot(u, seeds[i]), -1f, 1f)) * weights[i] + (Noise.Fbm3(u * 3.2f + Vector3.one * (i * 1.7f + 3f), 3, 17 + i) - 0.5f) * 0.42f;

            int Nearest(Vector3 u)
            {
                int best = 0; float bd = float.MaxValue;
                for (int i = 0; i < seeds.Count; i++) { float d = Metric(u, i); if (d < bd) { bd = d; best = i; } }
                return best;
            }

            Vector2 CrackData(Vector3 u)
            {
                float d1 = float.MaxValue, d2 = float.MaxValue;
                for (int i = 0; i < seeds.Count; i++)
                {
                    float d = Metric(u, i);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                float m1 = float.MaxValue, m2 = float.MaxValue;
                for (int i = 0; i < minor.Count; i++)
                {
                    float d = Mathf.Acos(Mathf.Clamp(Vector3.Dot(u, minor[i]), -1f, 1f)) + (Noise.Fbm3(u * 6f + Vector3.one * i, 2, 91 + i) - 0.5f) * 0.25f;
                    if (d < m1) { m2 = m1; m1 = d; } else if (d < m2) m2 = d;
                }
                float order = Mathf.Acos(Mathf.Clamp(Vector3.Dot(u, originDir), -1f, 1f)) / Mathf.PI;
                float majorB = d2 - d1;
                float minorB = (m2 - m1) * 1.3f + MathUtil.Smooth(0.18f, 0.42f, order) * 1f;
                return new Vector2(Mathf.Min(majorB, minorB), order);
            }

            // Tessellate the egg, assigning each triangle to a fragment by its centroid.
            // Fine tessellation so the thin crack lines stay crisp (crack data is computed once per grid vertex).
            int rings = 72, segs = 96;
            var grid = new Vector3[rings + 1, segs + 1];
            var gridCrack = new Vector2[rings + 1, segs + 1];
            for (int r = 0; r <= rings; r++)
            for (int s = 0; s <= segs; s++)
            {
                float phi = -Mathf.PI * 0.5f + Mathf.PI * r / rings;
                float th = Mathf.PI * 2f * s / segs;
                var u = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(th));
                grid[r, s] = Surface(u);
                gridCrack[r, s] = CrackData(u.normalized);
            }
            var tris = new List<(Vector3 a, Vector3 b, Vector3 c, Vector2 ca, Vector2 cb, Vector2 cc, int frag)>();
            var sums = new Vector3[seeds.Count];
            var counts = new int[seeds.Count];
            void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector2 ca, Vector2 cb, Vector2 cc)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-12f) return;
                int f = Nearest(DirOf((a + b + c) / 3f));
                tris.Add((a, b, c, ca, cb, cc, f));
                sums[f] += (a + b + c) / 3f;
                counts[f]++;
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                Vector3 p00 = grid[r, s], p01 = grid[r, s + 1], p10 = grid[r + 1, s], p11 = grid[r + 1, s + 1];
                Vector2 c00 = gridCrack[r, s], c01 = gridCrack[r, s + 1], c10 = gridCrack[r + 1, s], c11 = gridCrack[r + 1, s + 1];
                AddTri(p00, p11, p01, c00, c11, c01);
                AddTri(p00, p10, p11, c00, c10, c11);
            }

            var builders = new MeshBuilder[seeds.Count];
            var centers = new Vector3[seeds.Count];
            for (int i = 0; i < seeds.Count; i++)
            {
                builders[i] = new MeshBuilder();
                centers[i] = counts[i] > 0 ? sums[i] / counts[i] : Vector3.zero;
            }
            foreach (var t in tris)
            {
                var mb = builders[t.frag];
                Vector3 c = centers[t.frag];
                int ia = AddShellVertex(mb, t.a, c, element, pal, t.ca);
                int ib = AddShellVertex(mb, t.b, c, element, pal, t.cb);
                int ic = AddShellVertex(mb, t.c, c, element, pal, t.cc);
                mb.AddTriangle(ia, ib, ic);
            }
            for (int i = 0; i < seeds.Count; i++)
            {
                if (counts[i] == 0) continue;
                var piece = PropFactory.Spawn(i == 0 ? "Cup" : "Shell" + i, builders[i].ToMesh("EggShell" + i), Material, centers[i], Quaternion.identity, Vector3.one, Pivot);
                if (i == 0) Cup = piece.transform; else Pieces.Add(piece.transform);
            }
        }

        static int AddShellVertex(MeshBuilder mb, Vector3 p, Vector3 center, ElementId e, DragonFactory.Palette pal, Vector2 crack)
        {
            Vector3 u = DirOf(p);
            // Ellipsoid normal (different height above / below the equator).
            float h = p.y >= 0f ? TopHeight : BottomHeight;
            Vector3 n = new Vector3(p.x / (Radius * Radius), p.y / (h * h), p.z / (Radius * Radius)).normalized;
            return mb.AddVertex(p - center, n, Pattern(e, pal, u), crack);
        }

        /// <summary>Per-element shell pattern (vertex colour) from the unit direction on the egg.</summary>
        static Color Pattern(ElementId e, DragonFactory.Palette pal, Vector3 u)
        {
            float az = Mathf.Atan2(u.z, u.x);
            Color baseC = Color.Lerp(pal.Belly, Color.white, 0.35f);
            Color mark = pal.Body;
            float spots = Noise.Fbm3(u * 4.5f + Vector3.one * 3f, 3, 5);
            float fine = Noise.Fbm3(u * 14f, 2, 9);
            Color c = Color.Lerp(baseC, pal.Body, 0.25f + u.y * -0.1f);
            switch (e)
            {
                case ElementId.Forest:
                    c = Color.Lerp(ColorUtil.Hex("#EEF5D2"), pal.Belly, 0.3f);
                    c = Color.Lerp(c, mark, MathUtil.Smooth(0.54f, 0.7f, spots) * 0.85f);
                    c = Color.Lerp(c, ColorUtil.Hex("#4E9A2C"), MathUtil.Smooth(0.16f, 0.04f, Mathf.Abs(Mathf.Sin(az * 2f + u.y * 5f))) * MathUtil.Smooth(0.5f, 0.3f, u.y) * 0.7f); // vine
                    break;
                case ElementId.Fire:
                    c = Color.Lerp(ColorUtil.Hex("#FFD9A0"), pal.Body, MathUtil.Smooth(0.2f, -0.5f, u.y + Mathf.Sin(az * 5f) * 0.12f));
                    c = Color.Lerp(c, ColorUtil.Hex("#FFF2B0"), MathUtil.Smooth(0.68f, 0.8f, fine) * 0.8f);
                    break;
                case ElementId.Ice:
                    c = Color.Lerp(ColorUtil.Hex("#F2FAFF"), pal.Body, 0.25f);
                    c = Color.Lerp(c, ColorUtil.Hex("#BFE4FF"), MathUtil.Smooth(0.7f, 0.92f, Mathf.Sin(az * 3f + u.y * 7f)) * 0.8f);
                    c = Color.Lerp(c, Color.white, MathUtil.Smooth(0.7f, 0.82f, fine));
                    break;
                case ElementId.Ghost:
                    c = Color.Lerp(pal.Body, ColorUtil.Hex("#6A4FA0"), 0.55f);
                    c = Color.Lerp(c, ColorUtil.Hex("#E4D2FF"), MathUtil.Smooth(0.72f, 0.84f, fine) * 0.9f);
                    c = Color.Lerp(c, ColorUtil.Hex("#2B1F3D"), MathUtil.Smooth(0.58f, 0.72f, spots) * 0.6f);
                    break;
                case ElementId.Rock:
                    c = Color.Lerp(ColorUtil.Hex("#C9BDA8"), pal.Body, 0.3f) * (0.9f + spots * 0.2f);
                    c = c * Mathf.Lerp(1f, 0.75f, MathUtil.Smooth(0.64f, 0.76f, fine));
                    c = Color.Lerp(c, Color.white, MathUtil.Smooth(0.36f, 0.24f, fine) * 0.3f);
                    c.a = 1f;
                    break;
                case ElementId.Mechanical:
                    c = Color.Lerp(ColorUtil.Hex("#E8C27A"), pal.Body, 0.3f);
                    float band = Mathf.Abs(u.y - 0.12f);
                    if (band < 0.06f) c = ColorUtil.Hex("#8E6230");
                    if (band < 0.06f && Mathf.Abs(Mathf.Sin(az * 8f)) > 0.96f) c = ColorUtil.Hex("#FFE9A8");
                    if (Mathf.Abs(u.y + 0.4f) < 0.035f) c = ColorUtil.Hex("#A87A3A");
                    break;
                case ElementId.Lightning:
                    c = Color.Lerp(ColorUtil.Hex("#FFF4C2"), pal.Body, 0.3f);
                    float zig = Mathf.Abs(Mathf.Repeat(az * 4f / Mathf.PI, 2f) - 1f) * 0.24f - 0.12f;
                    if (Mathf.Abs(u.y - zig) < 0.07f) c = ColorUtil.Hex("#4A5BD8");
                    break;
                case ElementId.Air:
                    c = Color.Lerp(Color.white, pal.Body, 0.15f);
                    c = Color.Lerp(c, ColorUtil.Hex("#BFE3FF"), MathUtil.Smooth(0.55f, 0.85f, Mathf.Sin((az + u.y * 3.2f) * 3f)) * 0.85f);
                    break;
            }
            // Soft top highlight / bottom shade baked in, like a hand-painted egg.
            return Color.Lerp(c * 0.86f, c, MathUtil.Smooth(-0.9f, 0.6f, u.y)).WithAlpha(1f);
        }

        static Vector3 Dir(float az, float el) => new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az));

        static Vector3 Random3(Rng rng)
        {
            Vector3 v;
            do { v = new Vector3(rng.Range(-1f, 1f), rng.Range(-1f, 1f), rng.Range(-1f, 1f)); } while (v.sqrMagnitude > 1f || v.sqrMagnitude < 0.01f);
            return v.normalized;
        }

        /// <summary>Unit direction → point on the egg surface (base of the egg at y = 0).</summary>
        static Vector3 Surface(Vector3 u) => new Vector3(u.x * Radius, (u.y >= 0f ? u.y * TopHeight : u.y * BottomHeight) + BottomHeight, u.z * Radius);

        /// <summary>Point on (or near) the egg surface → unit direction.</summary>
        static Vector3 DirOf(Vector3 p)
        {
            float y = p.y - BottomHeight;
            return new Vector3(p.x / Radius, y >= 0f ? y / TopHeight : y / BottomHeight, p.z / Radius).normalized;
        }

        public void SetCrack(float crack, float glow)
        {
            Material.SetFloat("_Crack", crack);
            Material.SetFloat("_Glow", glow);
        }

        /// <summary>Breaks the shell: every piece except the cup flies off, tumbles, bounces and shrinks away.</summary>
        public void Break(float groundY, int seed)
        {
            var rng = new Rng(seed);
            _groundY = groundY;
            foreach (var p in Pieces)
            {
                Vector3 c = p.position - Pivot.position;
                Vector3 outward = new Vector3(c.x, 0, c.z).normalized;
                if (outward.sqrMagnitude < 0.01f) outward = Random.insideUnitSphere.WithY(0).normalized;
                Vector3 local = Pivot.InverseTransformDirection(outward);
                if (local.z > 0f) local.z = -local.z * 0.5f;      // never straight at the viewer
                outward = Pivot.TransformDirection(local).normalized;
                var f = new Flight
                {
                    T = p,
                    V = outward * rng.Range(0.55f, 1.25f) + Vector3.up * rng.Range(1.9f, 2.9f) * (c.y > TopHeight ? 1.15f : 0.9f),
                    Spin = new Vector3(rng.Range(-540f, 540f), rng.Range(-360f, 360f), rng.Range(-540f, 540f)),
                    Scale = p.localScale
                };
                p.SetParent(null, true);
                _flying.Add(f);
            }
            Pieces.Clear();
        }

        /// <summary>Removes the shell instantly (used when the scene is skipped).</summary>
        public void ClearPieces()
        {
            foreach (var p in Pieces) if (p) Destroy(p.gameObject);
            Pieces.Clear();
            foreach (var f in _flying) if (f.T) Destroy(f.T.gameObject);
            _flying.Clear();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _flying.Count - 1; i >= 0; i--)
            {
                var f = _flying[i];
                if (f.T == null) { _flying.RemoveAt(i); continue; }
                f.Age += dt;
                if (!f.Landed)
                {
                    f.V += Vector3.down * 7.5f * dt;
                    f.T.position += f.V * dt;
                    f.T.Rotate(f.Spin * dt, Space.World);
                    if (f.T.position.y < _groundY + 0.03f && f.V.y < 0f)
                    {
                        f.T.position = f.T.position.WithY(_groundY + 0.03f);
                        if (Mathf.Abs(f.V.y) < 1.1f) { f.Landed = true; f.V = Vector3.zero; }
                        else { f.V = new Vector3(f.V.x * 0.45f, -f.V.y * 0.32f, f.V.z * 0.45f); f.Spin *= 0.4f; }
                    }
                }
                // Gentle tidy-up: pieces shrink away after a while (no clutter, children's mode).
                if (f.Age > 3.2f)
                {
                    float k = Mathf.Clamp01(1f - (f.Age - 3.2f) / 0.6f);
                    f.T.localScale = f.Scale * k;
                    if (k <= 0f) { Destroy(f.T.gameObject); _flying.RemoveAt(i); }
                }
            }
        }

        void OnDestroy()
        {
            foreach (var f in _flying) if (f.T) Destroy(f.T.gameObject);
            if (Material) Destroy(Material);
        }
    }
}
