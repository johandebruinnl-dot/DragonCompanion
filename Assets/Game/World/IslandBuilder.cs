using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    public class WorldLabelInfo
    {
        public string Id;
        public string Text;
        public string Icon;
        public Vector3 Position;
    }

    public class IslandBuildResult
    {
        public GameObject Root;
        public GameObject Ground;
        public BuildingInfo Academy;
        public BuildingInfo ForestShop;
        public Transform FountainStatue;
        public GameObject ScaleChart;
        public HatchingNest Nest;
        public readonly List<WorldLabelInfo> Labels = new List<WorldLabelInfo>();
        public readonly List<Vector3> SignPositions = new List<Vector3>();
    }

    /// <summary>
    /// Builds the playable Mother Island slice: irregular floating landmass, terrain elevation, cobblestone plaza
    /// with fountain, roads, the Dragon Academy, the Forest Shop, the Mossy Glade beginner patch, an overlook,
    /// cliffs, waterfalls, vegetation and safe boundaries. Layout values live in MotherIslandLayout.
    /// </summary>
    public static class IslandBuilder
    {
        public const int GroundLayer = 8;
        public const int ObstacleLayer = 9;
        public const int BoundaryLayer = 10;

        const int OutlineSamples = 256;
        static float[] _outline;

        // ------------------------------------------------------------------ shape & height functions

        public static float OutlineRadius(float theta)
        {
            if (_outline == null) BuildOutline();
            float u = Mathf.Repeat(theta / (Mathf.PI * 2f), 1f) * OutlineSamples;
            int i = Mathf.FloorToInt(u);
            float f = u - i;
            return Mathf.Lerp(_outline[i % OutlineSamples], _outline[(i + 1) % OutlineSamples], f);
        }

        static void BuildOutline()
        {
            _outline = new float[OutlineSamples];
            var raw = new float[OutlineSamples];
            for (int i = 0; i < OutlineSamples; i++)
            {
                float th = i / (float)OutlineSamples * Mathf.PI * 2f;
                Vector2 d = new Vector2(Mathf.Cos(th), Mathf.Sin(th));
                float best = 6f;
                foreach (var l in MotherIslandLayout.Lobes)
                {
                    Vector2 c = new Vector2(l.x, l.y);
                    float b = Vector2.Dot(d, c);
                    float disc = b * b - c.sqrMagnitude + l.z * l.z;
                    if (disc < 0) continue;
                    best = Mathf.Max(best, b + Mathf.Sqrt(disc));
                }
                float n = Noise.Fbm2(Mathf.Cos(th) * 1.6f + 3f, Mathf.Sin(th) * 1.6f + 3f, 4, 11f);
                raw[i] = best * (1f + (n - 0.5f) * 0.14f);
            }
            // Smooth to remove creases where lobes meet.
            for (int i = 0; i < OutlineSamples; i++)
            {
                float s = 0, w = 0;
                for (int k = -4; k <= 4; k++)
                {
                    float wk = 5 - Mathf.Abs(k);
                    s += raw[(i + k + OutlineSamples) % OutlineSamples] * wk;
                    w += wk;
                }
                _outline[i] = s / w;
            }
        }

        /// <summary>Inside the zone that owns this position (Mother Island or an elemental isle).</summary>
        public static bool InsideIsland(Vector3 p, float margin = 0f) => ZoneRegistry.At(p).Inside(p, margin);

        public static bool InsideMother(Vector3 p, float margin = 0f)
        {
            float th = Mathf.Atan2(p.z, p.x);
            return new Vector2(p.x, p.z).magnitude < OutlineRadius(th) - margin;
        }

        static float FlattenWeight(Vector2 p)
        {
            float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11f, 15f, p.magnitude));
            foreach (var road in MotherIslandLayout.CobbleRoads())
                w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.2f, 6.5f, MotherIslandLayout.DistanceToPath(p, road))));
            w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 5.5f, MotherIslandLayout.DistanceToPath(p, MotherIslandLayout.WestPath))));
            w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11.5f, 15f, (p - V2(MotherIslandLayout.AcademyPos)).magnitude)));
            w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.5f, 9.5f, (p - V2(MotherIslandLayout.ShopPos)).magnitude)));
            w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 14f, (p - V2(MotherIslandLayout.GladeCenter)).magnitude)));
            w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.5f, 8.5f, (p - V2(MotherIslandLayout.OverlookCenter)).magnitude)));
            w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 7f, (p - V2(MotherIslandLayout.ScaleChartPos)).magnitude)));
            w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 8f, (p - V2(MotherIslandLayout.WaystonePos)).magnitude)));
            w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 5f, MotherIslandLayout.DistanceToPath(p, MotherIslandLayout.WaystonePath))));
            return Mathf.Clamp01(w);
        }

        static Vector2 V2(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>Gameplay ground height at a position in whichever zone owns it (matches the terrain collider).</summary>
        public static float Height(float x, float z) => ZoneRegistry.At(x, z).Height(x, z);

        /// <summary>Mother Island's own height field.</summary>
        public static float MotherHeight(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            float n = (Noise.Fbm2(x * 0.045f + 7f, z * 0.045f + 3f, 4, 2f) - 0.5f) * 1.6f;
            float hills = Hill(p, new Vector2(22f, -13f), 7.5f, 2.2f) + Hill(p, new Vector2(-13f, 19f), 8f, 2.8f) + Hill(p, new Vector2(15f, 24f), 6f, 1.6f) + Hill(p, new Vector2(-18f, -18f), 6f, 1.4f);
            float h = (n + hills) * (1f - FlattenWeight(p));
            // Gentle bowl in the glade.
            float glade = (p - V2(MotherIslandLayout.GladeCenter)).magnitude;
            h -= 0.12f * (1f - Mathf.SmoothStep(0f, 1f, glade / 12f));
            return h;
        }

        static float Hill(Vector2 p, Vector2 c, float r, float h)
        {
            float d = (p - c).magnitude / r;
            return d >= 1f ? 0f : h * (0.5f + 0.5f * Mathf.Cos(d * Mathf.PI));
        }

        public static Vector3 OnGround(Vector3 p) => new Vector3(p.x, Height(p.x, p.z), p.z);

        static bool IsReserved(Vector2 p, float margin)
        {
            if (p.magnitude < MotherIslandLayout.PlazaRadius + 1.2f + margin) return true;
            foreach (var road in MotherIslandLayout.CobbleRoads())
                if (MotherIslandLayout.DistanceToPath(p, road) < 2.6f + margin) return true;
            if (MotherIslandLayout.DistanceToPath(p, MotherIslandLayout.WestPath) < 2.0f + margin) return true;
            if (RectDistance(p, V2(MotherIslandLayout.AcademyPos) + new Vector2(0, -0.5f), new Vector2(10.5f, 7.5f)) < margin + 0.5f) return true;
            if (RectDistance(p, V2(MotherIslandLayout.ShopPos), new Vector2(4.2f, 4.5f)) < margin + 0.8f) return true;
            if ((p - V2(MotherIslandLayout.GladeCenter)).magnitude < MotherIslandLayout.GladeClearing + margin) return true;
            if ((p - V2(MotherIslandLayout.OverlookCenter)).magnitude < 5f + margin) return true;
            if ((p - V2(MotherIslandLayout.ScaleChartPos)).magnitude < 4.5f + margin) return true;
            if ((p - V2(MotherIslandLayout.WaystonePos)).magnitude < 5.5f + margin) return true;
            if (MotherIslandLayout.DistanceToPath(p, MotherIslandLayout.WaystonePath) < 1.8f + margin) return true;
            if ((p - V2(MotherIslandLayout.FernPos)).magnitude < 1.5f + margin) return true;
            if ((p - V2(MotherIslandLayout.LumiPos)).magnitude < 1.5f + margin) return true;
            return false;
        }

        static float RectDistance(Vector2 p, Vector2 c, Vector2 half)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x - c.x) - half.x, Mathf.Abs(p.y - c.y) - half.y);
            return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0);
        }

        // ------------------------------------------------------------------ build

        public static IslandBuildResult Build(Transform parent)
        {
            _outline = null;
            var result = new IslandBuildResult();
            var root = new GameObject("MotherIsland");
            root.transform.SetParent(parent, false);
            result.Root = root;
            var rng = new Rng(2026);

            result.Ground = BuildTerrain(root.transform);
            BuildCliffs(root.transform);
            BuildPlaza(root.transform);
            BuildRoads(root.transform);
            result.FountainStatue = BuildFountain(root.transform);
            BuildOverlook(root.transform);
            result.Nest = HatchingNest.Build(root.transform, OnGround(MotherIslandLayout.OverlookCenter));

            var buildings = new GameObject("Buildings").transform;
            buildings.SetParent(root.transform, false);
            result.Academy = BuildingFactory.Academy(buildings, OnGround(MotherIslandLayout.AcademyPos), 0f);
            result.ForestShop = BuildingFactory.Cottage(buildings, "Forest Shop", OnGround(MotherIslandLayout.ShopPos), MotherIslandLayout.ShopYaw, 7f, 6f,
                ColorUtil.Hex("#F6EBD3"), ColorUtil.Hex("#4E9A3C"), ColorUtil.Hex("#7A4E2E"), ColorUtil.Hex("#3E8A4A"), ColorUtil.Hex("#5EAA48"));
            SetLayerRecursive(buildings.gameObject, ObstacleLayer);
            MaterialLibrary.MakeOccluders(buildings.gameObject);
            MaterialLibrary.MakeOccluders(result.FountainStatue.parent.gameObject);

            BuildVillageProps(root.transform, result, rng);
            BuildVegetation(root.transform, rng);
            BuildGlade(root.transform, rng);
            BuildWaterfalls(root.transform);
            BuildBoundary(root.transform);
            BuildFloatingRocks(root.transform, rng);
            BuildRuins(root.transform, rng);
            result.ScaleChart = BuildScaleChart(root.transform);

            result.Labels.Add(new WorldLabelInfo { Id = "academy", Text = "Dragon Academy", Icon = "academy", Position = result.Academy.LabelAnchor });
            result.Labels.Add(new WorldLabelInfo { Id = "forest_shop", Text = "Forest Shop", Icon = "Forest", Position = result.ForestShop.LabelAnchor });
            result.Labels.Add(new WorldLabelInfo { Id = "fountain", Text = "Central Plaza", Icon = "fountain", Position = new Vector3(0, 5.2f, 0) });
            result.Labels.Add(new WorldLabelInfo { Id = "glade", Text = "Mossy Glade", Icon = "leaf", Position = OnGround(MotherIslandLayout.GladeCenter) + new Vector3(0, 6.5f, 6f) });
            result.Labels.Add(new WorldLabelInfo { Id = "overlook", Text = "Sky Overlook", Icon = "map", Position = OnGround(MotherIslandLayout.OverlookCenter) + new Vector3(0, 3.5f, 0) });
            result.Labels.Add(new WorldLabelInfo { Id = "notice", Text = "Notice Board", Icon = "scroll", Position = OnGround(MotherIslandLayout.NoticeBoardPos) + new Vector3(0, 3.3f, 0) });
            return result;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, bool shadows = true, bool receive = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = receive;
            return go;
        }

        // ------------------------------------------------------------------ terrain

        const int Rings = 60;
        const int Segments = 200;

        static GameObject BuildTerrain(Transform parent)
        {
            var mb = new MeshBuilder();
            Color grassA = ColorUtil.Hex("#4A9638"), grassB = ColorUtil.Hex("#7CC24C"), grassC = ColorUtil.Hex("#B5D466"), grassD = ColorUtil.Hex("#367F3A");
            Color meadow = ColorUtil.Hex("#C9D86A"), moss = ColorUtil.Hex("#2F7A45");
            Color dirt = ColorUtil.Hex("#C9A46A"), gladeGrass = ColorUtil.Hex("#3F8B3A"), edgeGrass = ColorUtil.Hex("#94BF55");
            var idx = new int[Rings + 1, Segments];
            int center = -1;
            for (int r = 0; r <= Rings; r++)
            {
                float t = Mathf.Pow(r / (float)Rings, 0.8f);
                for (int s = 0; s < Segments; s++)
                {
                    if (r == 0 && s > 0) { idx[r, s] = center; continue; }
                    float th = s / (float)Segments * Mathf.PI * 2f;
                    float R = OutlineRadius(th);
                    float x = Mathf.Cos(th) * R * t, z = Mathf.Sin(th) * R * t;
                    float y = Height(x, z);
                    Vector2 p = new Vector2(x, z);
                    float n = Noise.Fbm2(x * 0.12f, z * 0.12f, 3, 5f);
                    Color c = Color.Lerp(grassA, grassB, MathUtil.Smooth(0.3f, 0.7f, n));
                    c = Color.Lerp(c, grassC, Mathf.Clamp01((Noise.Fbm2(x * 0.3f, z * 0.3f, 2, 9f) - 0.6f) * 4f));
                    c = Color.Lerp(c, grassD, Mathf.Clamp01((Noise.Fbm2(x * 0.05f + 40f, z * 0.05f, 3, 4f) - 0.55f) * 3f));
                    // Sunny meadow patches and cool mossy hollows give the ground painted colour zones.
                    c = Color.Lerp(c, meadow, Mathf.Clamp01((Noise.Fbm2(x * 0.035f - 13f, z * 0.035f + 5f, 3, 6f) - 0.58f) * 3.2f) * 0.55f);
                    c = Color.Lerp(c, moss, Mathf.Clamp01((0.42f - Noise.Fbm2(x * 0.07f + 3f, z * 0.07f - 8f, 3, 8f)) * 3f) * 0.4f);
                    float glade = (p - V2(MotherIslandLayout.GladeCenter)).magnitude;
                    c = Color.Lerp(c, gladeGrass, (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 15f, glade))) * 0.75f);
                    float dp = MotherIslandLayout.DistanceToPath(p, MotherIslandLayout.WestPath);
                    c = Color.Lerp(c, dirt, (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 2.8f, dp))) * 0.35f);
                    c = Color.Lerp(c, edgeGrass, MathUtil.Smooth(0.9f, 1f, t) * 0.4f);
                    int vi = mb.AddVertex(new Vector3(x, y, z), Vector3.up, c, new Vector2(x, z));
                    idx[r, s] = vi;
                    if (r == 0) center = vi;
                }
            }
            for (int r = 0; r < Rings; r++)
            for (int s = 0; s < Segments; s++)
            {
                int s1 = (s + 1) % Segments;
                int a = idx[r, s], b = idx[r, s1], c = idx[r + 1, s], d = idx[r + 1, s1];
                if (r == 0) mb.AddTriangle(a, d, c);
                else { mb.AddTriangle(a, d, c); mb.AddTriangle(a, b, d); }
            }
            var mesh = mb.ToMesh("Terrain", true);
            var mat = MaterialLibrary.Toon("terrain", new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.GroundDetail(), WorldUV = 0.085f, Outline = 0f,
                Shade = new Color(0.62f, 0.72f, 0.8f), RampSmooth = 0.12f, Rim = new Color(1, 1, 1, 0f), Paint = 1.1f
            });
            var go = MeshObject("Terrain", parent, mesh, mat, false, true);
            go.layer = GroundLayer;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static void BuildCliffs(Transform parent)
        {
            var mb = new MeshBuilder();
            float[] ringY = { 0f, -0.35f, -1.1f, -3.2f, -6.5f, -10.5f, -15f, -20f, -25f, -29f };
            float[] ringR = { 1.0f, 1.012f, 1.0f, 0.97f, 0.9f, 0.78f, 0.6f, 0.42f, 0.24f, 0.08f };
            Color lip = ColorUtil.Hex("#4E8F35"), soil = ColorUtil.Hex("#8B5E3C");
            Color[] strata = { ColorUtil.Hex("#B89E7C"), ColorUtil.Hex("#9F8769"), ColorUtil.Hex("#C7AE8A"), ColorUtil.Hex("#8E775E"), ColorUtil.Hex("#A68D6E"), ColorUtil.Hex("#7C6852") };
            int seg = Segments;
            var idx = new int[ringY.Length, seg];
            for (int k = 0; k < ringY.Length; k++)
            for (int s = 0; s < seg; s++)
            {
                float th = s / (float)seg * Mathf.PI * 2f;
                float R = OutlineRadius(th);
                float n = Noise.Fbm2(th * 3.1f + k * 0.7f, k * 0.9f, 3, 21f) - 0.5f;
                float r = R * ringR[k] + (k > 1 ? n * 2.4f * (1f + k * 0.15f) : 0f);
                float x0 = Mathf.Cos(th) * R, z0 = Mathf.Sin(th) * R;
                float top = Height(x0, z0);
                float y = (k == 0 ? top : top * Mathf.Clamp01(1f - k * 0.3f) + ringY[k]) + (k > 1 ? n * 1.2f : 0f);
                Color c = k == 0 ? lip : k == 1 ? lip.Darken(0.15f) : k == 2 ? soil : strata[(k + Mathf.FloorToInt((n + 0.5f) * 2f)) % strata.Length];
                idx[k, s] = mb.AddVertex(new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r), new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th)), c, Vector2.zero);
            }
            for (int k = 0; k < ringY.Length - 1; k++)
            for (int s = 0; s < seg; s++)
            {
                int s1 = (s + 1) % seg;
                int a = idx[k, s], b = idx[k, s1], c = idx[k + 1, s], d = idx[k + 1, s1];
                mb.AddTriangle(a, b, d);
                mb.AddTriangle(a, d, c);
            }
            // Bottom tip.
            int tip = mb.AddVertex(new Vector3(2f, -34f, -1f), Vector3.down, strata[5].Darken(0.2f), Vector2.zero);
            int last = ringY.Length - 1;
            for (int s = 0; s < seg; s++) mb.AddTriangle(idx[last, s], idx[last, (s + 1) % seg], tip);
            mb.FlatShade();
            var mat = MaterialLibrary.RockMat("cliff", 0.09f, 0.5f, 1.1f);
            var go = MeshObject("Cliffs", parent, mb.ToMesh("Cliffs"), mat, true, true);
            go.layer = ObstacleLayer;

            // Hanging roots and stalactite rocks beneath.
            var hang = new MeshBuilder();
            var rng = new Rng(77);
            for (int i = 0; i < 40; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th) * rng.Range(0.88f, 0.99f);
                Vector3 p = new Vector3(Mathf.Cos(th) * R, rng.Range(-1.4f, -0.8f), Mathf.Sin(th) * R);
                float len = rng.Range(1.5f, 4f);
                hang.Tube(new List<Vector3> { p, p + new Vector3(rng.Range(-0.3f, 0.3f), -len * 0.5f, rng.Range(-0.3f, 0.3f)), p + new Vector3(rng.Range(-0.5f, 0.5f), -len, rng.Range(-0.5f, 0.5f)) },
                    new List<float> { 0.09f, 0.06f, 0.01f }, 4, (t, a) => ColorUtil.Hex("#6B4A2E"), false, false);
            }
            for (int i = 0; i < 26; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th) * rng.Range(0.3f, 0.75f);
                Vector3 p = new Vector3(Mathf.Cos(th) * R, -14f - (1f - R / 30f) * 12f + rng.Range(-2f, 2f), Mathf.Sin(th) * R);
                float len = rng.Range(3f, 7f);
                var saved = hang.Matrix;
                hang.Matrix = Matrix4x4.TRS(p, Quaternion.Euler(180, rng.Range(0, 360), 0), Vector3.one);
                hang.Lathe(new List<Vector2> { new Vector2(rng.Range(1.2f, 2.2f), 0), new Vector2(1.2f, len * 0.4f), new Vector2(0.4f, len * 0.85f), new Vector2(0.02f, len) }, 6,
                    (t, u) => Color.Lerp(strata[3], strata[5], t), (t, u) => 1f + Mathf.Sin(u * 30f + t * 7f) * 0.15f);
                hang.Matrix = saved;
            }
            hang.FlatShade();
            MeshObject("Underside", parent, hang.ToMesh("Underside"), mat, false, true);
        }

        // ------------------------------------------------------------------ plaza, roads, fountain

        static Material CobbleMat => MaterialLibrary.Toon("cobble", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.Cobblestone(), WorldUV = 0.24f, Outline = 0f, Shade = new Color(0.66f, 0.68f, 0.8f), RampSmooth = 0.1f, Paint = 0.7f
        });

        static void BuildPlaza(Transform parent)
        {
            var mb = new MeshBuilder();
            int rings = 12, segs = 96;
            Color baseC = Color.white, ring = ColorUtil.Hex("#C9B8A0"), inner = ColorUtil.Hex("#F4ECDD");
            int c0 = mb.AddVertex(new Vector3(0, 0.05f, 0), Vector3.up, inner, Vector2.zero);
            var idx = new int[rings + 1, segs];
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float rad = MotherIslandLayout.PlazaRadius * r / rings;
                float th = s / (float)segs * Mathf.PI * 2f;
                Color c = rad > 6.1f && rad < 6.9f ? ring : rad < 4.2f ? inner : baseC;
                idx[r, s] = mb.AddVertex(new Vector3(Mathf.Cos(th) * rad, 0.05f, Mathf.Sin(th) * rad), Vector3.up, c, Vector2.zero);
            }
            for (int s = 0; s < segs; s++) mb.AddTriangle(c0, idx[1, (s + 1) % segs], idx[1, s]);
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                mb.AddTriangle(idx[r, s], idx[r, s1], idx[r + 1, s1]);
                mb.AddTriangle(idx[r, s], idx[r + 1, s1], idx[r + 1, s]);
            }
            MeshObject("Plaza", parent, mb.ToMesh("Plaza"), CobbleMat, false, true);

            // Curb ring.
            var curb = new MeshBuilder();
            var pts = new List<Vector3>();
            var rad2 = new List<float>();
            for (int s = 0; s <= 120; s++)
            {
                float th = s / 120f * Mathf.PI * 2f;
                pts.Add(new Vector3(Mathf.Cos(th) * MotherIslandLayout.PlazaRadius, 0.06f, Mathf.Sin(th) * MotherIslandLayout.PlazaRadius));
                rad2.Add(0.14f);
            }
            curb.Tube(pts, rad2, 6, (t, a) => ColorUtil.Hex("#BDAE96"), false, false);
            MeshObject("Curb", parent, curb.ToMesh("Curb"), MaterialLibrary.VertexToon(0f), false, true);
        }

        static List<Vector2> Smooth(Vector2[] path, int sub)
        {
            var list = new List<Vector2>();
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector2 p0 = path[Mathf.Max(0, i - 1)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(path.Length - 1, i + 2)];
                for (int k = 0; k < sub; k++)
                {
                    float t = k / (float)sub;
                    float t2 = t * t, t3 = t2 * t;
                    list.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            list.Add(path[path.Length - 1]);
            return list;
        }

        static void Ribbon(MeshBuilder mb, Vector2[] path, float width, float lift, Color center, Color edge, bool taperEnd = false)
        {
            var pts = Smooth(path, 8);
            float baseWidth = width;
            int prevL = -1, prevC = -1, prevR = -1;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 dir = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                if (taperEnd) width = baseWidth * Mathf.Lerp(1f, 0.25f, MathUtil.Smooth(0.7f, 1f, i / (float)(pts.Count - 1)));
                Vector2 side = new Vector2(-dir.y, dir.x) * width * 0.5f;
                Vector2 l = pts[i] + side, r = pts[i] - side;
                int il = mb.AddVertex(new Vector3(l.x, Height(l.x, l.y) + lift, l.y), Vector3.up, edge, Vector2.zero);
                int ic = mb.AddVertex(new Vector3(pts[i].x, Height(pts[i].x, pts[i].y) + lift, pts[i].y), Vector3.up, center, Vector2.zero);
                int ir = mb.AddVertex(new Vector3(r.x, Height(r.x, r.y) + lift, r.y), Vector3.up, edge, Vector2.zero);
                if (i > 0)
                {
                    mb.AddTriangle(prevL, il, ic); mb.AddTriangle(prevL, ic, prevC);
                    mb.AddTriangle(prevC, ic, ir); mb.AddTriangle(prevC, ir, prevR);
                }
                prevL = il; prevC = ic; prevR = ir;
            }
        }

        static void BuildRoads(Transform parent)
        {
            var mb = new MeshBuilder();
            Color c = Color.white, e = ColorUtil.Hex("#D9CCB5");
            Ribbon(mb, MotherIslandLayout.NorthRoad, 4.2f, 0.04f, c, e);
            Ribbon(mb, MotherIslandLayout.EastRoad, 3.5f, 0.04f, c, e);
            Ribbon(mb, MotherIslandLayout.SouthRoad, 3.5f, 0.04f, c, e);
            MeshObject("Roads", parent, mb.ToMesh("Roads"), CobbleMat, false, true);

            var dirt = new MeshBuilder();
            Ribbon(dirt, MotherIslandLayout.WestPath, 2.8f, 0.03f, ColorUtil.Hex("#D6B47E"), ColorUtil.Hex("#A99A5E"), true);
            Ribbon(dirt, MotherIslandLayout.WaystonePath, 2.4f, 0.03f, ColorUtil.Hex("#D6B47E"), ColorUtil.Hex("#A99A5E"));
            // Paved pad under the Waystone Portal.
            var pad = new MeshBuilder();
            Vector3 wc = OnGround(MotherIslandLayout.WaystonePos);
            pad.Disc(wc + new Vector3(0, 0.06f, 0), 4.6f, 40, Color.white, true);
            MeshObject("WaystonePad", parent, pad.ToMesh("WaystonePad"), CobbleMat, false, true);
            var dirtMat = MaterialLibrary.Toon("dirt", new MaterialLibrary.ToonOptions { Color = Color.white, Texture = TextureFactory.GroundDetail(), WorldUV = 0.2f, Outline = 0f, RampSmooth = 0.12f, Shade = new Color(0.66f, 0.68f, 0.8f) });
            MeshObject("DirtPath", parent, dirt.ToMesh("DirtPath"), dirtMat, false, true);
        }

        static Transform BuildFountain(Transform parent)
        {
            var root = new GameObject("Fountain").transform;
            root.SetParent(parent, false);
            var mb = new MeshBuilder();
            Color stone = ColorUtil.Hex("#E3D8C4"), stoneDark = ColorUtil.Hex("#C9BBA3");
            float R = MotherIslandLayout.FountainRadius;
            mb.Lathe(new List<Vector2>
            {
                new Vector2(R + 0.15f, 0), new Vector2(R + 0.2f, 0.12f), new Vector2(R, 0.25f), new Vector2(R, 0.62f), new Vector2(R + 0.12f, 0.7f),
                new Vector2(R + 0.08f, 0.82f), new Vector2(R - 0.38f, 0.82f), new Vector2(R - 0.42f, 0.7f), new Vector2(R - 0.42f, 0.2f)
            }, 40, (t, u) => t < 0.4f ? stoneDark : stone);
            mb.Disc(new Vector3(0, 0.22f, 0), R - 0.4f, 40, ColorUtil.Hex("#5FA7C9"), true);
            // Central pedestal and upper bowl.
            mb.Lathe(new List<Vector2>
            {
                new Vector2(0.75f, 0.2f), new Vector2(0.6f, 0.45f), new Vector2(0.38f, 0.6f), new Vector2(0.32f, 1.3f), new Vector2(0.45f, 1.45f),
                new Vector2(1.1f, 1.6f), new Vector2(1.3f, 1.78f), new Vector2(1.22f, 1.86f), new Vector2(0.95f, 1.8f)
            }, 28, (t, u) => t > 0.6f ? stone : stoneDark);
            mb.Lathe(new List<Vector2> { new Vector2(0.5f, 1.75f), new Vector2(0.45f, 2.0f), new Vector2(0.55f, 2.1f), new Vector2(0.5f, 2.2f) }, 16, (t, u) => stone);
            MeshObject("Basin", root, mb.ToMesh("Fountain"), MaterialLibrary.Toon("fountain_stone", new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.7f, Outline = 0.8f, Paint = 0.6f,
                Shade = new Color(0.66f, 0.68f, 0.84f), Moss = ColorUtil.Hex("#6BA040").WithAlpha(0.22f), Grime = 0.5f
            }), true, true);

            var water = new MeshBuilder();
            AddWaterDisc(water, new Vector3(0, 0.55f, 0), R - 0.42f, 48);
            AddWaterDisc(water, new Vector3(0, 1.74f, 0), 1.0f, 24);
            MeshObject("Water", root, water.ToMesh("FountainWater"), MaterialLibrary.Water("fountain_water", ColorUtil.Hex("#4CC3D6").WithAlpha(0.78f), ColorUtil.Hex("#1A6EA6").WithAlpha(0.92f), new Vector4(0.04f, 0.03f, 1.6f, 0.55f), 0.06f), false, false);

            // Dragon statue on top (stone variant of the procedural dragon, 2.4x baby scale).
            var statue = DragonFactory.Create(ElementId.Air, "Statue", 2.4f, true);
            statue.transform.SetParent(root, false);
            statue.transform.localPosition = new Vector3(0, 2.2f, 0);
            statue.transform.localRotation = Quaternion.Euler(0, 180f, 0);

            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.radius = R + 0.1f;
            col.height = 2f * (R + 0.1f);
            col.center = new Vector3(0, 0.3f, 0);
            root.gameObject.layer = ObstacleLayer;

            VfxFactory.FountainSpray(root, new Vector3(0, 2.25f, 0), 1.2f);
            return statue.transform;
        }

        static void AddWaterDisc(MeshBuilder mb, Vector3 c, float radius, int segs)
        {
            int center = mb.AddVertex(c, Vector3.up, Color.white, new Vector2(0.5f, 0.5f));
            int first = mb.VertexCount;
            for (int s = 0; s <= segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                Color edge = new Color(1, 1, 1, 0.2f);
                mb.AddVertex(c + new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius), Vector3.up, edge, new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int s = 0; s < segs; s++) mb.AddTriangle(center, first + s + 1, first + s);
        }

        static void BuildOverlook(Transform parent)
        {
            Vector3 c = OnGround(MotherIslandLayout.OverlookCenter);
            var mb = new MeshBuilder();
            mb.Disc(c + new Vector3(0, 0.06f, 0), 4.2f, 40, Color.white, true);
            MeshObject("OverlookFloor", parent, mb.ToMesh("Overlook"), CobbleMat, false, true);
            var railing = PropFactory.StoneRailing(1.6f);
            var mat = MaterialLibrary.VertexToon(0.8f);
            const int railSegments = 10;
            for (int i = 0; i < railSegments; i++)
            {
                float a = Mathf.Lerp(200f, 340f, i / (float)railSegments) * Mathf.Deg2Rad;
                float a2 = Mathf.Lerp(200f, 340f, (i + 1) / (float)railSegments) * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.3f;
                Vector3 p2 = c + new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * 4.3f;
                Vector3 dir = p2 - p;
                float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
                var go = PropFactory.Spawn("Railing", railing, mat, p, Quaternion.Euler(0, yaw, 0), new Vector3(dir.magnitude / 1.6f, 1, 1), parent);
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0.8f, 0.6f, 0);
                bc.size = new Vector3(1.7f, 1.2f, 0.4f);
                go.layer = ObstacleLayer;
            }
            // Closing post at the far end.
            float end = 340f * Mathf.Deg2Rad;
            PropFactory.Spawn("RailingEnd", PropFactory.StoneRailing(0.01f), mat, c + new Vector3(Mathf.Cos(end), 0, Mathf.Sin(end)) * 4.3f, Quaternion.identity, Vector3.one, parent);
            // Telescope for flavour.
            var tel = new MeshBuilder();
            Color brass = ColorUtil.Hex("#C9963F");
            tel.Tube(new List<Vector3> { new Vector3(0, 0, 0), new Vector3(0, 1.1f, 0) }, new List<float> { 0.05f, 0.05f }, 6, (t, a) => ColorUtil.Hex("#3B3B44"));
            tel.Tube(new List<Vector3> { new Vector3(0, 1.1f, -0.5f), new Vector3(0, 1.35f, 0.6f) }, new List<float> { 0.08f, 0.12f }, 10, (t, a) => brass);
            PropFactory.Spawn("Telescope", tel.ToMesh("Telescope"), mat, c + new Vector3(2.2f, 0, -1.5f), Quaternion.Euler(0, 200f, 0), Vector3.one, parent);
        }

        // ------------------------------------------------------------------ props & vegetation

        static void BuildVillageProps(Transform parent, IslandBuildResult result, Rng rng)
        {
            var props = new GameObject("VillageProps").transform;
            props.SetParent(parent, false);
            var mat = MaterialLibrary.VertexToon(0.8f);

            // Lamps around the plaza (avoiding road mouths) and along the roads.
            float[] lampAngles = { 45f, 135f, 220f, 315f, 105f, 75f, 250f, 290f };
            foreach (float a in lampAngles)
            {
                float r = MotherIslandLayout.PlazaRadius + 0.6f;
                Vector3 p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, 0, Mathf.Sin(a * Mathf.Deg2Rad) * r);
                PropFactory.LampPost(props, OnGround(p), -a + 90f + 180f);
            }
            foreach (var road in MotherIslandLayout.CobbleRoads())
            {
                var pts = Smooth(road, 8);
                for (int i = 6; i < pts.Count - 2; i += 12)
                {
                    Vector2 dir = (pts[i + 1] - pts[i]).normalized;
                    Vector2 side = new Vector2(-dir.y, dir.x) * 2.7f;
                    PropFactory.LampPost(props, OnGround(new Vector3(pts[i].x + side.x, 0, pts[i].y + side.y)), Mathf.Atan2(-side.x, -side.y) * Mathf.Rad2Deg);
                }
            }

            // Benches and planters facing the fountain.
            foreach (float a in new[] { 60f, 120f, 240f, 300f })
            {
                Vector3 p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 7.9f;
                var b = PropFactory.Spawn("Bench", PropFactory.Bench(), mat, OnGround(p) + new Vector3(0, 0.05f, 0), Quaternion.LookRotation(-p.normalized), Vector3.one, props);
                var bc = b.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, 0.45f, 0); bc.size = new Vector3(1.7f, 0.9f, 0.6f);
                b.layer = ObstacleLayer;
            }
            foreach (float a in new[] { 25f, 155f, 200f, 340f })
            {
                Vector3 p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 7.6f;
                var pl = PropFactory.Spawn("Planter", PropFactory.Planter(0.9f), mat, OnGround(p) + new Vector3(0, 0.05f, 0), Quaternion.Euler(0, a, 0), Vector3.one, props);
                var sc = pl.AddComponent<CapsuleCollider>();
                sc.radius = 1.0f; sc.height = 2.2f; sc.center = new Vector3(0, 0.3f, 0);
                pl.layer = ObstacleLayer;
            }

            // Notice board.
            Vector3 nb = OnGround(MotherIslandLayout.NoticeBoardPos);
            var board = PropFactory.Spawn("NoticeBoard", PropFactory.NoticeBoard(), mat, nb, Quaternion.LookRotation(-new Vector3(nb.x, 0, nb.z).normalized), Vector3.one, props);
            var nbc = board.AddComponent<BoxCollider>();
            nbc.center = new Vector3(0, 1.2f, 0); nbc.size = new Vector3(2.1f, 2.4f, 0.4f);
            board.layer = ObstacleLayer;

            // Signpost at the west road mouth.
            Vector3 sp = OnGround(new Vector3(-10.3f, 0, -0.9f));
            var post = PropFactory.Spawn("SignPost", PropFactory.SignPost(), mat, sp, Quaternion.identity, Vector3.one, props);
            PropFactory.Spawn("ArrowGlade", PropFactory.SignArrow(ColorUtil.Hex("#4E9A3C")), mat, new Vector3(0, 1.9f, 0), Quaternion.Euler(0, 180f, 0), Vector3.one, post.transform);
            PropFactory.Spawn("ArrowAcademy", PropFactory.SignArrow(ColorUtil.Hex("#4466B0")), mat, new Vector3(0, 1.55f, 0), Quaternion.Euler(0, -60f, 0), Vector3.one, post.transform);
            PropFactory.Spawn("ArrowShop", PropFactory.SignArrow(ColorUtil.Hex("#C8903F")), mat, new Vector3(0, 1.2f, 0), Quaternion.Euler(0, -10f, 0), Vector3.one, post.transform);
            var pc = post.AddComponent<CapsuleCollider>();
            pc.radius = 0.2f; pc.height = 2.4f; pc.center = new Vector3(0, 1.2f, 0);
            post.layer = ObstacleLayer;
            result.SignPositions.Add(sp);

            // Crates, barrels and flower pots by the shop.
            Vector3 shopFront = MotherIslandLayout.ShopPos + new Vector3(-3.6f, 0, 0);
            Vector3[] crates = { shopFront + new Vector3(0, 0, 2.5f), shopFront + new Vector3(0.2f, 0, 3.3f), shopFront + new Vector3(0.1f, 0, -2.6f) };
            foreach (var c in crates)
            {
                var cr = PropFactory.Spawn("Crate", PropFactory.Crate(), mat, OnGround(c), Quaternion.Euler(0, rng.Range(0, 40f), 0), Vector3.one, props);
                cr.AddComponent<BoxCollider>().center = new Vector3(0, 0.35f, 0);
                cr.GetComponent<BoxCollider>().size = new Vector3(0.7f, 0.7f, 0.7f);
                cr.layer = ObstacleLayer;
            }
            var barrel = PropFactory.Spawn("Barrel", PropFactory.Barrel(), mat, OnGround(shopFront + new Vector3(0.3f, 0, -3.4f)), Quaternion.identity, Vector3.one, props);
            var brc = barrel.AddComponent<CapsuleCollider>();
            brc.radius = 0.4f; brc.height = 1f; brc.center = new Vector3(0, 0.45f, 0);
            barrel.layer = ObstacleLayer;

            // Academy hedges and blossom trees framing the north road.
            var blossom = PropFactory.RoundTree(3, 4.6f, true);
            foreach (var p in new[] { new Vector3(-4.6f, 0, 12.5f), new Vector3(4.6f, 0, 12.5f) })
                Tree(props, blossom, OnGround(p), rng.Range(0, 360f), 1f, 0.3f);
        }

        static GameObject Tree(Transform parent, Mesh mesh, Vector3 pos, float yaw, float scale, float trunkRadius)
        {
            var go = PropFactory.SpawnFoliage("Tree", mesh, MaterialLibrary.TreeMat, pos, Quaternion.Euler(0, yaw, 0), Vector3.one * scale, parent);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = trunkRadius;
            col.height = 3f;
            col.center = new Vector3(0, 1.5f, 0);
            go.layer = ObstacleLayer;
            return go;
        }

        static void BuildVegetation(Transform parent, Rng rng)
        {
            var veg = new GameObject("Vegetation").transform;
            veg.SetParent(parent, false);
            var placed = new List<Vector3>();
            bool Free(Vector2 p, float spacing)
            {
                foreach (var q in placed) if ((new Vector2(q.x, q.z) - p).sqrMagnitude < spacing * spacing) return false;
                return true;
            }

            var smallTrees = new[] { PropFactory.RoundTree(0, 4f), PropFactory.RoundTree(1, 4f), PropFactory.RoundTree(2, 4f) };
            var largeTrees = new[] { PropFactory.RoundTree(4, 7f), PropFactory.RoundTree(5, 7f) };
            var pines = new[] { PropFactory.PineTree(0, 5.5f), PropFactory.PineTree(1, 7f) };

            int attempts = 0, trees = 0;
            while (trees < 95 && attempts < 6000)
            {
                attempts++;
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th);
                float r = R * Mathf.Sqrt(rng.Range(0.05f, 1f));
                Vector2 p = new Vector2(Mathf.Cos(th) * r, Mathf.Sin(th) * r);
                if (r > R - 2.2f || IsReserved(p, 1.8f) || !Free(p, 3.4f)) continue;
                // Keep the plaza surroundings open; densify towards edges and the glade.
                float edgeBias = r / R;
                float gladeD = (p - V2(MotherIslandLayout.GladeCenter)).magnitude;
                if (edgeBias < 0.55f && gladeD > 16f && rng.Chance(0.75f)) continue;
                Vector3 pos = OnGround(new Vector3(p.x, 0, p.y));
                float pick = rng.Value;
                bool nearGlade = gladeD < 18f;
                Mesh mesh; float radius;
                if (pick < 0.25f || (nearGlade && pick < 0.5f)) { mesh = largeTrees[rng.Range(0, largeTrees.Length)]; radius = 0.45f; }
                else if (pick < 0.42f) { mesh = pines[rng.Range(0, pines.Length)]; radius = 0.35f; }
                else { mesh = smallTrees[rng.Range(0, smallTrees.Length)]; radius = 0.3f; }
                Tree(veg, mesh, pos - new Vector3(0, 0.05f, 0), rng.Range(0, 360f), rng.Range(0.9f, 1.08f), radius);
                placed.Add(pos);
                trees++;
            }

            // Bushes and rocks.
            var bushes = new[] { PropFactory.Bush(0, false), PropFactory.Bush(1, true), PropFactory.Bush(2, false), PropFactory.Bush(3, true) };
            var rocks = new[] { PropFactory.Rock(0, ColorUtil.Hex("#B8AD9C"), true), PropFactory.Rock(1, ColorUtil.Hex("#A89E8E"), false), PropFactory.Rock(2, ColorUtil.Hex("#C2B6A2"), true) };
            var bushMat = MaterialLibrary.BushMat;
            var rockMat = MaterialLibrary.RockMat("rock", 0.55f, 0.65f);
            for (int i = 0; i < 160; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th);
                float r = R * Mathf.Sqrt(rng.Range(0.1f, 1f));
                Vector2 p = new Vector2(Mathf.Cos(th) * r, Mathf.Sin(th) * r);
                if (r > R - 1.0f || IsReserved(p, 0.5f) || !Free(p, 1.4f)) continue;
                Vector3 pos = OnGround(new Vector3(p.x, 0, p.y));
                if (rng.Chance(0.7f))
                {
                    float s = rng.Range(0.7f, 1.3f);
                    PropFactory.SpawnFoliage("Bush", bushes[rng.Range(0, bushes.Length)], bushMat, pos, Quaternion.Euler(0, rng.Range(0, 360f), 0), Vector3.one * s, veg);
                }
                else
                {
                    float s = rng.Range(0.6f, 1.6f);
                    var rk = PropFactory.Spawn("Rock", rocks[rng.Range(0, rocks.Length)], rockMat, pos - new Vector3(0, 0.1f, 0), Quaternion.Euler(0, rng.Range(0, 360f), 0), Vector3.one * s, veg);
                    if (s > 1f)
                    {
                        var sc = rk.AddComponent<SphereCollider>();
                        sc.radius = 0.45f; sc.center = new Vector3(0, 0.25f, 0);
                        rk.layer = ObstacleLayer;
                    }
                }
                placed.Add(pos);
            }
            // Hedge line along the edge (readable boundary) every few metres.
            for (int i = 0; i < 90; i++)
            {
                float th = i / 90f * Mathf.PI * 2f + rng.Range(-0.01f, 0.01f);
                float R = OutlineRadius(th) - 1.3f;
                Vector2 p = new Vector2(Mathf.Cos(th) * R, Mathf.Sin(th) * R);
                if ((p - V2(MotherIslandLayout.OverlookCenter)).magnitude < 6f) continue;
                if (rng.Chance(0.35f)) continue;
                PropFactory.SpawnFoliage("EdgeBush", bushes[rng.Range(0, bushes.Length)], bushMat, OnGround(new Vector3(p.x, 0, p.y)), Quaternion.Euler(0, rng.Range(0, 360f), 0), Vector3.one * rng.Range(0.8f, 1.25f), veg);
            }

            // Grass & flowers combined into a few chunk meshes.
            var grassMat = MaterialLibrary.Toon("grass", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Wind = 1f, RampSmooth = 0.2f, Shade = new Color(0.7f, 0.78f, 0.82f), Paint = 0.7f, Translucency = 0.25f });
            const int grid = 4;
            var chunks = new MeshBuilder[grid * grid];
            for (int i = 0; i < chunks.Length; i++) chunks[i] = new MeshBuilder();
            Color gBase = ColorUtil.Hex("#4A8A33"), gTip = ColorUtil.Hex("#AEE06C"), gTipWarm = ColorUtil.Hex("#D2E27A");
            int tufts = Application.isMobilePlatform ? 4200 : 15000;
            for (int i = 0; i < tufts; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th);
                float r = R * Mathf.Sqrt(rng.Value);
                Vector2 p = new Vector2(Mathf.Cos(th) * r, Mathf.Sin(th) * r);
                if (r > R - 0.4f || IsReserved(p, -0.3f)) continue;
                int cx = Mathf.Clamp(Mathf.FloorToInt((p.x + 50f) / 100f * grid), 0, grid - 1);
                int cz = Mathf.Clamp(Mathf.FloorToInt((p.y + 50f) / 100f * grid), 0, grid - 1);
                int chunk = cz * grid + cx;
                Vector3 pos = new Vector3(p.x, Height(p.x, p.y), p.y);
                if (rng.Chance(0.12f))
                {
                    Color fc = PropFactory.FlowerColors[Mathf.Abs(Mathf.FloorToInt(Noise.Fbm2(p.x * 0.08f, p.y * 0.08f, 2, 3f) * 17f)) % PropFactory.FlowerColors.Length];
                    PropFactory.AddFlower(chunks[chunk], pos, rng, fc, rng.Range(0.9f, 1.4f));
                }
                else
                {
                    float warm = Mathf.Clamp01((Noise.Fbm2(p.x * 0.06f + 9f, p.y * 0.06f, 2, 4f) - 0.45f) * 2.5f);
                    PropFactory.AddGrassTuft(chunks[chunk], pos, rng, rng.Vary(gBase, 0.04f), rng.Vary(Color.Lerp(gTip, gTipWarm, warm), 0.05f), rng.Range(0.85f, 1.45f));
                }
            }
            for (int i = 0; i < chunks.Length; i++)
                if (chunks[i].VertexCount > 0) MeshObject("Grass" + i, veg, chunks[i].ToMesh("Grass" + i), grassMat, false, true);
        }

        static void BuildGlade(Transform parent, Rng rng)
        {
            var glade = new GameObject("MossyGlade").transform;
            glade.SetParent(parent, false);
            Vector3 c = MotherIslandLayout.GladeCenter;
            var mat = MaterialLibrary.VertexToon(0.8f);
            var glowMat = MaterialLibrary.Toon("glowshroom", new MaterialLibrary.ToonOptions { Color = Color.white, Emission = ColorUtil.Hex("#2A8FD8") * 0.9f, Outline = 0.6f });
            // Ring of mushrooms and mossy logs around the clearing edge.
            for (int i = 0; i < 34; i++)
            {
                float a = rng.Range(0, Mathf.PI * 2f);
                float r = rng.Range(MotherIslandLayout.GladeClearing - 1.5f, MotherIslandLayout.GladeClearing + 3.5f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (!InsideIsland(p, 1.5f)) continue;
                if (MotherIslandLayout.DistanceToPath(new Vector2(p.x, p.z), MotherIslandLayout.WestPath) < 2f) continue;
                bool glow = rng.Chance(0.35f);
                PropFactory.Spawn("Mushroom", PropFactory.Mushroom(rng.Range(0, 4), glow), glow ? glowMat : mat, OnGround(p), Quaternion.Euler(0, rng.Range(0, 360f), 0), Vector3.one * rng.Range(0.8f, 2.2f), glade);
            }
            // Fairy ring of tiny mushrooms in the middle.
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * 2.2f, 0, Mathf.Sin(a) * 2.2f);
                PropFactory.Spawn("FairyRing", PropFactory.Mushroom(i % 3, true), glowMat, OnGround(p), Quaternion.Euler(0, a * 50f, 0), Vector3.one * 0.7f, glade);
            }
            // Mossy log.
            var log = new MeshBuilder();
            log.Tube(new List<Vector3> { new Vector3(-1.6f, 0.35f, 0), new Vector3(1.6f, 0.4f, 0.2f) }, new List<float> { 0.38f, 0.33f }, 10, (t, a) => a > 0.15f && a < 0.4f ? ColorUtil.Hex("#7DB548") : ColorUtil.Hex("#7A5234"));
            var logGo = PropFactory.Spawn("Log", log.ToMesh("Log"), mat, OnGround(c + new Vector3(4.5f, 0, -5.5f)), Quaternion.Euler(0, 30f, 0), Vector3.one, glade);
            var lc = logGo.AddComponent<CapsuleCollider>();
            lc.direction = 0; lc.radius = 0.4f; lc.height = 3.4f; lc.center = new Vector3(0, 0.38f, 0.1f);
            logGo.layer = ObstacleLayer;
            // Wooden fence along the outer (west) edge of the glade.
            var fence = PropFactory.FenceSegment(2f);
            for (int i = 0; i < 12; i++)
            {
                float th = Mathf.Lerp(150f, 215f, i / 11f) * Mathf.Deg2Rad;
                float R = OutlineRadius(th) - 1.6f;
                float th2 = Mathf.Lerp(150f, 215f, (i + 1) / 11f) * Mathf.Deg2Rad;
                float R2 = OutlineRadius(th2) - 1.6f;
                Vector3 p = new Vector3(Mathf.Cos(th) * R, 0, Mathf.Sin(th) * R);
                Vector3 p2 = new Vector3(Mathf.Cos(th2) * R2, 0, Mathf.Sin(th2) * R2);
                Vector3 d = p2 - p;
                PropFactory.Spawn("Fence", fence, mat, OnGround(p), Quaternion.Euler(0, Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg, 0), new Vector3(d.magnitude / 2f, 1, 1), glade);
            }
            VfxFactory.Fireflies(glade, OnGround(c) + Vector3.up * 1.2f, 11f, 60);
            VfxFactory.LightShafts(glade, OnGround(c), 9f, 7, new Color(1f, 0.9f, 0.62f, 0.16f), 2026);
            VfxFactory.LightShafts(parent, Vector3.zero, 7f, 3, new Color(1f, 0.92f, 0.7f, 0.08f), 7);
            VfxFactory.Motes(parent, Vector3.up * 1.6f, 16f, 70);
            VfxFactory.Pollen(parent, Vector3.up * 2f, 34f, 120);
        }

        /// <summary>Lip positions of the waterfalls (used for 3D ambience emitters).</summary>
        public static readonly List<Vector3> WaterfallPoints = new List<Vector3>();

        static void BuildWaterfalls(Transform parent)
        {
            WaterfallPoints.Clear();
            foreach (float deg in new[] { 38f, 236f, 128f })
            {
                float th = deg * Mathf.Deg2Rad;
                float R = OutlineRadius(th);
                Vector3 edge = new Vector3(Mathf.Cos(th) * R, 0, Mathf.Sin(th) * R);
                WaterfallPoints.Add(edge + Vector3.up * Height(edge.x, edge.z));
                Vector3 pondC = new Vector3(Mathf.Cos(th) * (R - 3f), 0, Mathf.Sin(th) * (R - 3f));
                float y = Height(pondC.x, pondC.z) + 0.12f;
                var root = new GameObject("Waterfall").transform;
                root.SetParent(parent, false);

                // Spring pool + stream to the edge.
                var pool = new MeshBuilder();
                AddWaterDisc(pool, new Vector3(pondC.x, y, pondC.z), 1.8f, 28);
                Vector3 outward = new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th));
                Vector3 side = Vector3.Cross(Vector3.up, outward) * 0.9f;
                // Falling sheet: from the lip down the cliff face.
                var sheet = new MeshBuilder();
                int rows = 18;
                int prevL = -1, prevR = -1;
                for (int i = 0; i <= rows; i++)
                {
                    float t = i / (float)rows;
                    float drop = t * 26f;
                    Vector3 p = edge + outward * (0.4f + Mathf.Sqrt(t) * 2.2f) + Vector3.up * (Height(edge.x, edge.z) + 0.1f - drop);
                    if (i == 0) p = pondC + outward * 1.2f + Vector3.up * y;
                    float w = Mathf.Lerp(0.8f, 1.6f, t);
                    Color col = new Color(1, 1, 1, Mathf.Lerp(0.85f, 0.25f, t));
                    int l = sheet.AddVertex(p - side * w, -outward, col, new Vector2(0, t * 6f));
                    int r = sheet.AddVertex(p + side * w, -outward, col, new Vector2(1, t * 6f));
                    if (i > 0) { sheet.AddTriangle(prevL, l, r); sheet.AddTriangle(prevL, r, prevR); }
                    prevL = l; prevR = r;
                }
                MeshObject("Pool", root, pool.ToMesh("Pool"), MaterialLibrary.Water("pond_water", ColorUtil.Hex("#4CC3D6").WithAlpha(0.8f), ColorUtil.Hex("#1A6EA6").WithAlpha(0.94f), new Vector4(0.03f, 0.02f, 1.3f, 0.5f), 0.06f), false, false);
                MeshObject("Fall", root, sheet.ToMesh("Fall"), MaterialLibrary.Water("fall_water", ColorUtil.Hex("#DDF6FF").WithAlpha(0.8f), ColorUtil.Hex("#7FCCF0").WithAlpha(0.8f), new Vector4(0f, 0.25f, 1.4f, 0.9f), 0.3f), false, false);
                // Stone ring around the pool.
                var ring = new MeshBuilder();
                var rng = new Rng((int)deg);
                for (int i = 0; i < 14; i++)
                {
                    float a = i / 14f * Mathf.PI * 2f;
                    Vector3 rp = pondC + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.0f;
                    if (Vector3.Dot((rp - pondC).normalized, outward) > 0.75f) continue;
                    ring.Ellipsoid(new Vector3(rp.x, Height(rp.x, rp.z) + 0.1f, rp.z), new Vector3(0.45f, 0.3f, 0.4f) * rng.Range(0.8f, 1.2f), 5, 6,
                        d => d.y > 0.5f ? ColorUtil.Hex("#8CBF5A") : ColorUtil.Hex("#B8AD9C"));
                }
                ring.FlatShade();
                MeshObject("PoolStones", root, ring.ToMesh("PoolStones"), MaterialLibrary.Toon("rock", default), true, true);
                var blocker = new GameObject("PoolBlocker");
                blocker.transform.SetParent(root, false);
                blocker.transform.position = new Vector3(pondC.x, y, pondC.z);
                var cc = blocker.AddComponent<CapsuleCollider>();
                cc.radius = 2.0f; cc.height = 4.0f;
                blocker.layer = ObstacleLayer;
                VfxFactory.WaterfallMist(root, edge + outward * 1.2f + Vector3.up * (Height(edge.x, edge.z) - 0.5f));
                VfxFactory.WaterfallMist(root, edge + outward * 2.5f + Vector3.down * 24f);
            }
        }

        static void BuildBoundary(Transform parent)
        {
            var root = new GameObject("Boundary").transform;
            root.SetParent(parent, false);
            int n = 140;
            for (int i = 0; i < n; i++)
            {
                float th0 = i / (float)n * Mathf.PI * 2f, th1 = (i + 1) / (float)n * Mathf.PI * 2f;
                float r0 = OutlineRadius(th0) - 0.9f, r1 = OutlineRadius(th1) - 0.9f;
                Vector3 a = new Vector3(Mathf.Cos(th0) * r0, 0, Mathf.Sin(th0) * r0);
                Vector3 b = new Vector3(Mathf.Cos(th1) * r1, 0, Mathf.Sin(th1) * r1);
                var go = new GameObject("Wall");
                go.transform.SetParent(root, false);
                go.transform.position = (a + b) * 0.5f + Vector3.up * Height((a.x + b.x) * 0.5f, (a.z + b.z) * 0.5f);
                go.transform.rotation = Quaternion.LookRotation(b - a);
                var bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.6f, 6f, (b - a).magnitude + 0.3f);
                bc.center = new Vector3(0, 2.5f, 0);
                go.layer = BoundaryLayer;
            }
        }

        static void BuildFloatingRocks(Transform parent, Rng rng)
        {
            var mat = MaterialLibrary.Toon("cliff", default);
            for (int i = 0; i < 14; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th) + rng.Range(5f, 16f);
                Vector3 p = new Vector3(Mathf.Cos(th) * R, rng.Range(-14f, 3f), Mathf.Sin(th) * R);
                var mb = new MeshBuilder();
                float s = rng.Range(0.8f, 2.6f);
                mb.Lathe(new List<Vector2> { new Vector2(0.02f, -2.4f * s), new Vector2(0.5f * s, -1.4f * s), new Vector2(1.1f * s, -0.4f * s), new Vector2(1.2f * s, 0), new Vector2(0.01f, 0.05f) }, 7,
                    (t, u) => t > 0.75f ? ColorUtil.Hex("#6FB043") : Color.Lerp(ColorUtil.Hex("#7C6852"), ColorUtil.Hex("#B89E7C"), t), (t, u) => 1f + Mathf.Sin(u * 19f + i) * 0.18f);
                mb.FlatShade();
                var go = MeshObject("FloatingRock", parent, mb.ToMesh("FloatingRock"), mat, false, true);
                go.transform.position = p;
                var bob = go.AddComponent<FloatingBob>();
                bob.Amplitude = rng.Range(0.2f, 0.6f);
                bob.Speed = rng.Range(0.2f, 0.5f);
                if (s > 1.6f && rng.Chance(0.6f))
                    PropFactory.SpawnFoliage("Tree", PropFactory.RoundTree(rng.Range(0, 3), 4f), MaterialLibrary.TreeMat, Vector3.zero, Quaternion.identity, Vector3.one * 0.5f * s, go.transform);
            }
        }

        // ------------------------------------------------------------------ ruins

        /// <summary>
        /// [PROPOSED] Old mossy ruins from before the isles were lost: an arch over the road to the Sky Overlook and
        /// broken columns in quiet corners. Purely scenic; each piece has a small collider.
        /// </summary>
        static void BuildRuins(Transform parent, Rng rng)
        {
            var root = new GameObject("Ruins").transform;
            root.SetParent(parent, false);
            var mat = MaterialLibrary.RockMat("ruin_stone", 0.45f, 0.7f, 0.8f);
            Color stone = ColorUtil.Hex("#D8CDB8"), stoneDark = ColorUtil.Hex("#B8AC96");

            // Arch over the south road.
            Vector3 archC = OnGround(new Vector3(0, 0, -17.6f));
            var arch = new MeshBuilder();
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Vector3 b = new Vector3(3.15f * sd, 0, 0);
                arch.Box(b + new Vector3(0, 0.2f, 0), new Vector3(1.2f, 0.4f, 1.2f), stoneDark);
                arch.Matrix = Matrix4x4.Translate(b);
                arch.Lathe(new List<Vector2> { new Vector2(0.48f, 0.4f), new Vector2(0.42f, 0.7f), new Vector2(0.4f, 3.2f), new Vector2(0.5f, 3.4f), new Vector2(0.5f, 3.65f) }, 10,
                    (t, u) => Color.Lerp(stoneDark, stone, t), (t, u) => 1f + Mathf.Sin(u * 62.8f) * 0.04f);
                arch.ResetMatrix();
            }
            // Curved lintel, with a chunk missing on one side.
            for (int k = 0; k < 9; k++)
            {
                float a0 = Mathf.Lerp(0f, Mathf.PI, k / 9f), a1 = Mathf.Lerp(0f, Mathf.PI, (k + 1) / 9f);
                if (k == 6) continue;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * 3.15f, 3.65f + Mathf.Sin(a0) * 1.25f, 0), p1 = new Vector3(Mathf.Cos(a1) * 3.15f, 3.65f + Mathf.Sin(a1) * 1.25f, 0);
                Vector3 m = (p0 + p1) * 0.5f;
                arch.Matrix = Matrix4x4.TRS(m, Quaternion.Euler(0, 0, Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg), Vector3.one);
                arch.Box(Vector3.zero, new Vector3((p1 - p0).magnitude * 0.98f, 0.55f, 0.9f), k % 2 == 0 ? stone : stoneDark);
                arch.ResetMatrix();
            }
            arch.FlatShade();
            var archGo = MeshObject("RuinedArch", root, arch.ToMesh("RuinedArch"), mat, true, true);
            archGo.transform.position = archC;
            archGo.layer = ObstacleLayer;
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var col = new GameObject("ArchPillar").AddComponent<CapsuleCollider>();
                col.transform.SetParent(archGo.transform, false);
                col.transform.localPosition = new Vector3(3.15f * sd, 1.8f, 0);
                col.radius = 0.6f; col.height = 3.6f;
                col.gameObject.layer = ObstacleLayer;
            }
            // Ivy hanging from the arch.
            var ivy = new MeshBuilder();
            for (int i = 0; i < 9; i++)
            {
                float a = rng.Range(0.2f, Mathf.PI - 0.2f);
                Vector3 top = new Vector3(Mathf.Cos(a) * 3.15f, 3.65f + Mathf.Sin(a) * 1.25f - 0.25f, rng.Range(-0.45f, 0.45f));
                float len = rng.Range(0.6f, 1.8f);
                ivy.Tube(new List<Vector3> { top, top + new Vector3(rng.Range(-0.1f, 0.1f), -len * 0.5f, 0.05f), top + new Vector3(rng.Range(-0.15f, 0.15f), -len, 0.08f) },
                    new List<float> { 0.05f, 0.04f, 0.015f }, 4, (t, u) => Color.Lerp(ColorUtil.Hex("#3E7A2E"), ColorUtil.Hex("#7DB548"), t), false, false);
                for (int l = 0; l < 4; l++)
                    ivy.Ellipsoid(top + new Vector3(0, -len * (l + 0.5f) / 4f, 0.06f), new Vector3(0.12f, 0.1f, 0.05f), 4, 5, _ => ColorUtil.Hex("#5E9A36"));
            }
            var ivyGo = PropFactory.Spawn("Ivy", ivy.ToMesh("ArchIvy"), MaterialLibrary.BushMat, archC, Quaternion.identity, Vector3.one, root);

            // Broken columns where nothing else stands.
            int placed = 0, tries = 0;
            while (placed < 9 && tries++ < 400)
            {
                float th = rng.Range(0f, Mathf.PI * 2f);
                float R = OutlineRadius(th) * rng.Range(0.45f, 0.86f);
                Vector2 p = new Vector2(Mathf.Cos(th) * R, Mathf.Sin(th) * R);
                if (IsReserved(p, 2.2f) || !InsideIsland(new Vector3(p.x, 0, p.y), 4f)) continue;
                float h = rng.Range(0.8f, 2.6f);
                var col = new MeshBuilder();
                col.Box(new Vector3(0, 0.15f, 0), new Vector3(1f, 0.3f, 1f), stoneDark);
                col.Lathe(new List<Vector2> { new Vector2(0.4f, 0.3f), new Vector2(0.36f, 0.5f), new Vector2(0.35f, h), new Vector2(0.32f, h + 0.08f) }, 10,
                    (t, u) => Color.Lerp(stoneDark, stone, t), (t, u) => 1f + Mathf.Sin(u * 62.8f) * 0.05f + (t > 0.9f ? Mathf.Sin(u * 20f) * 0.08f : 0f));
                if (rng.Chance(0.5f))
                    col.Box(new Vector3(rng.Range(0.6f, 1.0f), 0.18f, rng.Range(-0.4f, 0.4f)), new Vector3(0.6f, 0.36f, 0.5f), stone); // fallen chunk
                col.FlatShade();
                var go = MeshObject("BrokenColumn", root, col.ToMesh("BrokenColumn"), mat, true, true);
                go.transform.position = OnGround(new Vector3(p.x, 0, p.y)) - new Vector3(0, 0.05f, 0);
                go.transform.rotation = Quaternion.Euler(rng.Range(-4f, 4f), rng.Range(0f, 360f), rng.Range(-4f, 4f));
                var cc = go.AddComponent<CapsuleCollider>();
                cc.radius = 0.5f; cc.height = h; cc.center = new Vector3(0, h * 0.5f, 0);
                go.layer = ObstacleLayer;
                placed++;
            }
            MaterialLibrary.MakeOccluders(root.gameObject);
        }

        static GameObject BuildScaleChart(Transform parent)
        {
            // In-world scale reference (design gate: player 1.6, dragon 0.6, door 2.2, trees 4 / 7, road 3-4).
            var root = new GameObject("ScaleChart");
            root.transform.SetParent(parent, false);
            root.transform.position = OnGround(MotherIslandLayout.ScaleChartPos);
            var mat = MaterialLibrary.VertexToon(0.6f);
            float[] heights = { 0.6f, 1.6f, 2.2f, 4f, 7f };
            for (int i = 0; i < heights.Length; i++)
            {
                var mb = new MeshBuilder();
                float h = heights[i];
                for (int m = 0; m < Mathf.CeilToInt(h); m++)
                {
                    float seg = Mathf.Min(1f, h - m);
                    mb.Box(new Vector3(0, m + seg * 0.5f, 0), new Vector3(0.18f, seg, 0.18f), m % 2 == 0 ? ColorUtil.Hex("#FFFFFF") : ColorUtil.Hex("#E2483D"));
                }
                mb.Box(new Vector3(0, h + 0.03f, 0), new Vector3(0.5f, 0.06f, 0.5f), ColorUtil.Hex("#F2C94C"));
                PropFactory.Spawn("Post_" + h, mb.ToMesh("ScalePost"), mat, new Vector3(-3f + i * 1.5f, 0, 0), Quaternion.identity, Vector3.one, root.transform);
            }
            var road = new MeshBuilder();
            road.Box(new Vector3(0, 0.02f, 0), new Vector3(3.5f, 0.04f, 0.3f), ColorUtil.Hex("#D9CCB5"));
            PropFactory.Spawn("RoadWidth", road.ToMesh("RoadWidth"), mat, new Vector3(0, 0, -1.2f), Quaternion.identity, Vector3.one, root.transform);
            return root;
        }
    }

    /// <summary>Gentle hovering for floating rocks / islands (purely decorative).</summary>
    public class FloatingBob : MonoBehaviour
    {
        public float Amplitude = 0.4f;
        public float Speed = 0.3f;
        Vector3 _base;
        float _phase;

        void Start() { _base = transform.localPosition; _phase = Random.value * 10f; }

        void Update()
        {
            transform.localPosition = _base + Vector3.up * Mathf.Sin(Time.time * Speed + _phase) * Amplitude;
        }
    }
}
