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

    /// <summary>One element arch on the Portal Terrace (veiled until its isle exists in the data).</summary>
    public class TerraceArch
    {
        public int Slot;
        public ElementId Element;
        public PortalFactory.Portal Portal;
        public GameObject Veil;
        public GameObject Plaque;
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

        // ---- districts added by the world expansion
        public BuildingInfo Bank, Auction, Barn;
        public readonly Dictionary<ElementId, BuildingInfo> ElementShops = new Dictionary<ElementId, BuildingInfo>();
        public readonly List<TerraceArch> Arches = new List<TerraceArch>();
        /// <summary>The Portal Stone at the heart of the terrace (opens the isle list; the old Waystone).</summary>
        public PortalFactory.Portal Hub;
        public Vector3 CounterFront, TroughFront, NapSpot, DecorFront;
        /// <summary>Where the district NPCs stand: world position and yaw.</summary>
        public readonly Dictionary<string, (Vector3 pos, float yaw)> NpcSpots = new Dictionary<string, (Vector3, float)>();
    }

    /// <summary>
    /// Builds Mother Island: irregular floating landmass, terrain elevation, cobblestone plaza with fountain, roads,
    /// the Dragon Academy, the Forest Shop, the Mossy Glade beginner patch, the Sky Overlook, Market Row with its
    /// seven element shops, Coin Court (bank and auction house), the raised Portal Terrace, the Dragon Sanctuary,
    /// cliffs, waterfalls, vegetation and safe boundaries. Layout values (pads, roads, lobes) live in
    /// MotherIslandLayout as data.
    /// </summary>
    public static class IslandBuilder
    {
        public const int GroundLayer = 8;
        public const int ObstacleLayer = 9;
        public const int BoundaryLayer = 10;

        const int OutlineSamples = 256;
        static float[] _outline;
        static float _maxRadius, _area, _perimeter;

        // ------------------------------------------------------------------ shape & height functions

        public static float OutlineRadius(float theta)
        {
            if (_outline == null) BuildOutline();
            float u = Mathf.Repeat(theta / (Mathf.PI * 2f), 1f) * OutlineSamples;
            int i = Mathf.FloorToInt(u);
            float f = u - i;
            return Mathf.Lerp(_outline[i % OutlineSamples], _outline[(i + 1) % OutlineSamples], f);
        }

        /// <summary>Largest outline radius (for bounds of grass chunks, the map, floating rocks).</summary>
        public static float MaxRadius { get { if (_outline == null) BuildOutline(); return _maxRadius; } }

        static float[] RawOutline(IEnumerable<Vector3> lobes)
        {
            var raw = new float[OutlineSamples];
            for (int i = 0; i < OutlineSamples; i++)
            {
                float th = i / (float)OutlineSamples * Mathf.PI * 2f;
                Vector2 d = new Vector2(Mathf.Cos(th), Mathf.Sin(th));
                float best = 6f;
                foreach (var l in lobes)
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
            return raw;
        }

        static float[] Smoothed(float[] raw, int k)
        {
            var o = new float[OutlineSamples];
            for (int i = 0; i < OutlineSamples; i++)
            {
                float s = 0, w = 0;
                for (int j = -k; j <= k; j++)
                {
                    float wk = k + 1 - Mathf.Abs(j);
                    s += raw[(i + j + OutlineSamples) % OutlineSamples] * wk;
                    w += wk;
                }
                o[i] = s / w;
            }
            return o;
        }

        /// <summary>
        /// The original outline (noisy union of the slice's lobes) plus the district lobes. The districts only add a
        /// non-negative, extra-smoothed bulge on top, so r(θ) never shrinks and every older coordinate stays inside.
        /// </summary>
        static void BuildOutline()
        {
            var baseOutline = Smoothed(RawOutline(MotherIslandLayout.Lobes), 4);
            var all = new List<Vector3>(MotherIslandLayout.Lobes);
            all.AddRange(MotherIslandLayout.DistrictLobes);
            var full = Smoothed(RawOutline(all), 4);
            var delta = new float[OutlineSamples];
            for (int i = 0; i < OutlineSamples; i++) delta[i] = Mathf.Max(0f, full[i] - baseOutline[i]);
            delta = Smoothed(delta, 7);
            _outline = new float[OutlineSamples];
            _maxRadius = 0f; _area = 0f; _perimeter = 0f;
            for (int i = 0; i < OutlineSamples; i++)
            {
                _outline[i] = baseOutline[i] + delta[i];
                _maxRadius = Mathf.Max(_maxRadius, _outline[i]);
                float dth = Mathf.PI * 2f / OutlineSamples;
                _area += 0.5f * _outline[i] * _outline[i] * dth;
                _perimeter += _outline[i] * dth;
            }
        }

        /// <summary>Inside the zone that owns this position (Mother Island or an elemental isle).</summary>
        public static bool InsideIsland(Vector3 p, float margin = 0f) => ZoneRegistry.At(p).Inside(p, margin);

        public static bool InsideMother(Vector3 p, float margin = 0f)
        {
            float th = Mathf.Atan2(p.z, p.x);
            return new Vector2(p.x, p.z).magnitude < OutlineRadius(th) - margin;
        }

        static float Band(float inner, float outer, float d) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, d));

        /// <summary>How flat the ground must be here (1 = fully flattened): plazas, roads, building pads.</summary>
        static float FlattenWeight(Vector2 p)
        {
            float w = 0f;
            foreach (var r in MotherIslandLayout.Roads)
            {
                float d = MotherIslandLayout.DistanceToPath(p, r.Points);
                if (d < r.FlattenOut) w = Mathf.Max(w, Band(r.FlattenIn, r.FlattenOut, d));
            }
            foreach (var pad in MotherIslandLayout.Pads)
            {
                if (pad.FlattenOut <= 0f) continue;
                float d = (p - pad.Center).magnitude;
                if (d < pad.FlattenOut) w = Mathf.Max(w, Band(pad.FlattenIn, pad.FlattenOut, d));
            }
            return Mathf.Clamp01(w);
        }

        static Vector2 V2(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>Gameplay ground height at a position in whichever zone owns it (matches the terrain collider).</summary>
        public static float Height(float x, float z) => ZoneRegistry.At(x, z).Height(x, z);

        /// <summary>Mother Island's own height field.</summary>
        public static float MotherHeight(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            float h = GroundHeight(p);
            foreach (var r in MotherIslandLayout.Ramps)
            {
                Vector2 ab = r.Top - r.Bottom;
                float t = Vector2.Dot(p - r.Bottom, ab) / ab.sqrMagnitude;
                if (t < 0f || t > 1f) continue;
                float side = (r.Bottom + ab * t - p).magnitude;
                float m = 1f - MathUtil.Smooth(r.Width * 0.5f, r.Width * 0.5f + 1.2f, side);
                if (m <= 0f) continue;
                float hb = GroundHeight(r.Bottom), ht = GroundHeight(r.Top);
                h = Mathf.Lerp(h, Mathf.Lerp(hb, ht, t), m);
            }
            return h;
        }

        /// <summary>Terrain without ramps: noise and hills, flattened under pads and roads, raised terraces.</summary>
        static float GroundHeight(Vector2 p)
        {
            float n = (Noise.Fbm2(p.x * 0.045f + 7f, p.y * 0.045f + 3f, 4, 2f) - 0.5f) * 1.6f;
            float hills = Hill(p, new Vector2(22f, -13f), 7.5f, 2.2f) + Hill(p, new Vector2(-13f, 19f), 8f, 2.8f) + Hill(p, new Vector2(15f, 24f), 6f, 1.6f) + Hill(p, new Vector2(-18f, -18f), 6f, 1.4f)
                          + Hill(p, new Vector2(54f, 30f), 8f, 2.4f) + Hill(p, new Vector2(2f, 46f), 7f, 2.0f) + Hill(p, new Vector2(-36f, 26f), 6f, 1.6f) + Hill(p, new Vector2(20f, -36f), 7f, 1.8f);
            float h = (n + hills) * (1f - FlattenWeight(p));
            // Gentle bowl in the glade.
            float glade = (p - V2(MotherIslandLayout.GladeCenter)).magnitude;
            h -= 0.12f * (1f - Mathf.SmoothStep(0f, 1f, glade / 12f));
            foreach (var pad in MotherIslandLayout.Pads)
            {
                if (float.IsNaN(pad.Raise)) continue;
                float d = (p - pad.Center).magnitude;
                if (d >= pad.RaiseOut) continue;
                h = Mathf.Lerp(h, pad.Raise, 1f - MathUtil.Smooth(pad.RaiseIn, pad.RaiseOut, d));
            }
            return h;
        }

        static float Hill(Vector2 p, Vector2 c, float r, float h)
        {
            float d = (p - c).magnitude / r;
            return d >= 1f ? 0f : h * (0.5f + 0.5f * Mathf.Cos(d * Mathf.PI));
        }

        public static Vector3 OnGround(Vector3 p) => new Vector3(p.x, Height(p.x, p.z), p.z);

        /// <summary>True where trees, rocks and grass must not grow (plazas, roads, buildings, NPC spots, meadows).</summary>
        public static bool IsReserved(Vector2 p, float margin)
        {
            foreach (var r in MotherIslandLayout.Roads)
                if (MotherIslandLayout.DistanceToPath(p, r.Points) < r.Reserve + margin) return true;
            foreach (var pad in MotherIslandLayout.Pads)
                if (pad.ReserveDistance(p) < margin) return true;
            foreach (var r in MotherIslandLayout.Ramps)
            {
                Vector2 ab = r.Top - r.Bottom;
                float t = Mathf.Clamp01(Vector2.Dot(p - r.Bottom, ab) / ab.sqrMagnitude);
                if ((r.Bottom + ab * t - p).magnitude < r.Width * 0.5f + 1.4f + margin) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ build

        public static IslandBuildResult Build(Transform parent)
        {
            _outline = null;
            _mobile = Application.isMobilePlatform;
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
            BuildMarketShops(buildings, result);
            result.Bank = BuildingFactory.Bank(buildings, OnGround(MotherIslandLayout.BankPos), 0f);
            result.Auction = BuildingFactory.AuctionHouse(buildings, OnGround(MotherIslandLayout.AuctionPos), MotherIslandLayout.AuctionYaw);
            result.Barn = BuildingFactory.Barn(buildings, OnGround(MotherIslandLayout.BarnPos), MotherIslandLayout.BarnYaw);
            SetLayerRecursive(buildings.gameObject, ObstacleLayer);
            MaterialLibrary.MakeOccluders(buildings.gameObject);
            MaterialLibrary.MakeOccluders(result.FountainStatue.parent.gameObject);

            BuildVillageProps(root.transform, result, rng);
            BuildMarketStreet(root.transform, result, rng);
            BuildCourt(root.transform, result, rng);
            BuildTerrace(root.transform, result, rng);
            BuildSanctuary(root.transform, result, rng);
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
            float firstShopX = float.MaxValue;
            foreach (var s in MotherIslandLayout.ElementShops) firstShopX = Mathf.Min(firstShopX, s.Pos.x);
            foreach (var s in MotherIslandLayout.ElementShops)
                if (result.ElementShops.TryGetValue(s.Element, out var shop))
                {
                    // Neighbouring cottages are 8.5 m apart: every other label sits a little higher and further back so
                    // long names ("Lightning Shop", "Mechanical Shop") never overlap from afar.
                    bool odd = Mathf.RoundToInt((s.Pos.x - firstShopX) / 8.5f) % 2 == 1;
                    Vector3 stagger = odd ? Vector3.up * 1.7f + Quaternion.Euler(0, s.Yaw, 0) * new Vector3(0, 0, 1.6f) : Vector3.zero;
                    result.Labels.Add(new WorldLabelInfo { Id = s.ShopId, Text = GameData.Shops.TryGetValue(s.ShopId, out var sd) ? sd.displayName : s.Element + " Shop", Icon = s.Element.ToString(), Position = shop.LabelAnchor + stagger });
                }
            result.Labels.Add(new WorldLabelInfo { Id = "market", Text = "Market Row", Icon = "shop", Position = OnGround(new Vector3(MotherIslandLayout.MarketGate.x, 0, MotherIslandLayout.MarketGate.y)) + Vector3.up * 6.4f });
            result.Labels.Add(new WorldLabelInfo { Id = "bank", Text = "Bank", Icon = "bank", Position = result.Bank.LabelAnchor });
            result.Labels.Add(new WorldLabelInfo { Id = "auction", Text = "Auction House", Icon = "auction", Position = result.Auction.LabelAnchor });
            result.Labels.Add(new WorldLabelInfo { Id = "terrace", Text = "Portal Terrace", Icon = "portal", Position = OnGround(MotherIslandLayout.TerraceCenter) + Vector3.up * 7.2f });
            result.Labels.Add(new WorldLabelInfo { Id = "sanctuary", Text = "Dragon Sanctuary", Icon = "nest", Position = OnGround(MotherIslandLayout.SanctuaryCenter) + Vector3.up * 5.2f });
            KeepBackdropClear();
            return result;
        }

        /// <summary>The bigger island reaches where some backdrop sky pillars stand: move those further out.</summary>
        static void KeepBackdropClear()
        {
            var pillars = EnvironmentBuilder.Decor != null ? EnvironmentBuilder.Decor.Find("SkyPillars") : null;
            if (pillars == null) return;
            foreach (Transform p in pillars)
            {
                Vector3 l = p.localPosition;
                Vector2 xz = new Vector2(l.x, l.z);
                float th = Mathf.Atan2(xz.y, xz.x);
                float need = OutlineRadius(th) + 26f;
                if (xz.magnitude < need) { xz = xz.normalized * need; p.localPosition = new Vector3(xz.x, l.y, xz.y); }
            }
        }

        static bool _mobile;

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

        static void Solid(GameObject go, Vector3 center, Vector3 size)
        {
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center; bc.size = size;
            go.layer = ObstacleLayer;
        }

        // ------------------------------------------------------------------ terrain

        static int Rings => _mobile ? 70 : 112;
        static int Segments => _mobile ? 240 : 360;

        static GameObject BuildTerrain(Transform parent)
        {
            var mb = new MeshBuilder();
            Color grassA = ColorUtil.Hex("#4A9638"), grassB = ColorUtil.Hex("#7CC24C"), grassC = ColorUtil.Hex("#B5D466"), grassD = ColorUtil.Hex("#367F3A");
            Color meadow = ColorUtil.Hex("#C9D86A"), moss = ColorUtil.Hex("#2F7A45");
            Color dirt = ColorUtil.Hex("#C9A46A"), gladeGrass = ColorUtil.Hex("#3F8B3A"), edgeGrass = ColorUtil.Hex("#94BF55"), yard = ColorUtil.Hex("#B9C96A");
            int rings = Rings, segs = Segments;
            var idx = new int[rings + 1, segs];
            int center = -1;
            for (int r = 0; r <= rings; r++)
            {
                float t = Mathf.Pow(r / (float)rings, 0.8f);
                for (int s = 0; s < segs; s++)
                {
                    if (r == 0 && s > 0) { idx[r, s] = center; continue; }
                    float th = s / (float)segs * Mathf.PI * 2f;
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
                    foreach (var road in MotherIslandLayout.Roads)
                    {
                        if (road.Style != RoadStyle.Dirt) continue;
                        float dp = MotherIslandLayout.DistanceToPath(p, road.Points);
                        c = Color.Lerp(c, dirt, (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 2.8f, dp))) * 0.35f);
                    }
                    // Trodden, sunnier grass in the sanctuary paddock.
                    float yd = (p - V2(MotherIslandLayout.SanctuaryCenter)).magnitude;
                    c = Color.Lerp(c, yard, (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 9.5f, yd))) * 0.35f);
                    c = Color.Lerp(c, edgeGrass, MathUtil.Smooth(0.9f, 1f, t) * 0.4f);
                    int vi = mb.AddVertex(new Vector3(x, y, z), Vector3.up, c, new Vector2(x, z));
                    idx[r, s] = vi;
                    if (r == 0) center = vi;
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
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
                float depthScale = Mathf.Lerp(1f, 1.35f, Mathf.InverseLerp(35f, 65f, R));
                float y = (k == 0 ? top : top * Mathf.Clamp01(1f - k * 0.3f) + ringY[k] * depthScale) + (k > 1 ? n * 1.2f : 0f);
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
            int tip = mb.AddVertex(new Vector3(8f, -40f, 2f), Vector3.down, strata[5].Darken(0.2f), Vector2.zero);
            int last = ringY.Length - 1;
            for (int s = 0; s < seg; s++) mb.AddTriangle(idx[last, s], idx[last, (s + 1) % seg], tip);
            mb.FlatShade();
            var mat = MaterialLibrary.RockMat("cliff", 0.09f, 0.5f, 1.1f);
            var go = MeshObject("Cliffs", parent, mb.ToMesh("Cliffs"), mat, true, true);
            go.layer = ObstacleLayer;

            // Hanging roots and stalactite rocks beneath.
            var hang = new MeshBuilder();
            var rng = new Rng(77);
            int roots = Mathf.RoundToInt(_perimeter / 5f);
            for (int i = 0; i < roots; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th) * rng.Range(0.88f, 0.99f);
                Vector3 p = new Vector3(Mathf.Cos(th) * R, rng.Range(-1.4f, -0.8f), Mathf.Sin(th) * R);
                float len = rng.Range(1.5f, 4f);
                hang.Tube(new List<Vector3> { p, p + new Vector3(rng.Range(-0.3f, 0.3f), -len * 0.5f, rng.Range(-0.3f, 0.3f)), p + new Vector3(rng.Range(-0.5f, 0.5f), -len, rng.Range(-0.5f, 0.5f)) },
                    new List<float> { 0.09f, 0.06f, 0.01f }, 4, (t, a) => ColorUtil.Hex("#6B4A2E"), false, false);
            }
            for (int i = 0; i < 40; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th) * rng.Range(0.3f, 0.75f);
                Vector3 p = new Vector3(Mathf.Cos(th) * R, -14f - (1f - R / 60f) * 14f + rng.Range(-2f, 2f), Mathf.Sin(th) * R);
                float len = rng.Range(3f, 8f);
                var saved = hang.Matrix;
                hang.Matrix = Matrix4x4.TRS(p, Quaternion.Euler(180, rng.Range(0, 360), 0), Vector3.one);
                hang.Lathe(new List<Vector2> { new Vector2(rng.Range(1.2f, 2.6f), 0), new Vector2(1.2f, len * 0.4f), new Vector2(0.4f, len * 0.85f), new Vector2(0.02f, len) }, 6,
                    (t, u) => Color.Lerp(strata[3], strata[5], t), (t, u) => 1f + Mathf.Sin(u * 30f + t * 7f) * 0.15f);
                hang.Matrix = saved;
            }
            hang.FlatShade();
            MeshObject("Underside", parent, hang.ToMesh("Underside", false), mat, false, true);
        }

        // ------------------------------------------------------------------ plaza, roads, fountain

        static Material CobbleMat => MaterialLibrary.Toon("cobble", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.Cobblestone(), WorldUV = 0.24f, Outline = 0f, Shade = new Color(0.66f, 0.68f, 0.8f), RampSmooth = 0.1f, Paint = 0.7f
        });

        /// <summary>Misty cloud cloth over a sleeping arch: a pale shade and a faint glow keep it soft in the arch's shadow.</summary>
        static Material VeilMat => MaterialLibrary.Toon("arch_veil", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Outline = 0.35f, Paint = 0.3f, Shade = new Color(0.84f, 0.86f, 0.96f),
            Emission = new Color(0.24f, 0.25f, 0.30f), Rim = new Color(1f, 1f, 1f, 0.3f)
        });

        static Material StoneMat => MaterialLibrary.Toon("district_stone", new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.PaintedRock(), Triplanar = true, WorldUV = 0.6f, Outline = 0.8f, Paint = 0.6f,
            Shade = new Color(0.66f, 0.68f, 0.84f), Moss = ColorUtil.Hex("#6BA040").WithAlpha(0.22f), Grime = 0.5f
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

        /// <summary>A paved disc that follows the ground, with an optional decorative ring band and curb.</summary>
        static void PavedDisc(Transform parent, string name, Vector2 c, float radius, Color ringColor, float ringAt, bool curb)
        {
            var mb = new MeshBuilder();
            int rings = Mathf.Max(6, Mathf.RoundToInt(radius / 0.8f)), segs = Mathf.Max(48, Mathf.RoundToInt(radius * 8f));
            int c0 = mb.AddVertex(new Vector3(c.x, Height(c.x, c.y) + 0.05f, c.y), Vector3.up, ColorUtil.Hex("#F4ECDD"), Vector2.zero);
            var idx = new int[rings + 1, segs];
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float rad = radius * r / rings;
                float th = s / (float)segs * Mathf.PI * 2f;
                Vector2 p = c + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * rad;
                Color col = Mathf.Abs(rad - ringAt) < radius / rings * 0.6f ? ringColor : rad < radius * 0.35f ? ColorUtil.Hex("#F4ECDD") : Color.white;
                idx[r, s] = mb.AddVertex(new Vector3(p.x, Height(p.x, p.y) + 0.05f, p.y), Vector3.up, col, Vector2.zero);
            }
            for (int s = 0; s < segs; s++) mb.AddTriangle(c0, idx[1, (s + 1) % segs], idx[1, s]);
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                mb.AddTriangle(idx[r, s], idx[r, s1], idx[r + 1, s1]);
                mb.AddTriangle(idx[r, s], idx[r + 1, s1], idx[r + 1, s]);
            }
            MeshObject(name, parent, mb.ToMesh(name), CobbleMat, false, true);
            if (!curb) return;
            var cm = new MeshBuilder();
            var pts = new List<Vector3>(); var rr = new List<float>();
            int n = Mathf.RoundToInt(radius * 12f);
            for (int s = 0; s <= n; s++)
            {
                float th = s / (float)n * Mathf.PI * 2f;
                Vector2 p = c + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * radius;
                pts.Add(new Vector3(p.x, Height(p.x, p.y) + 0.06f, p.y));
                rr.Add(0.14f);
            }
            cm.Tube(pts, rr, 6, (t, a) => ColorUtil.Hex("#BDAE96"), false, false);
            MeshObject(name + "Curb", parent, cm.ToMesh(name + "Curb"), MaterialLibrary.VertexToon(0f), false, true);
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
            int sub = Mathf.Clamp(Mathf.RoundToInt(PathLength(path) / Mathf.Max(1, path.Length - 1) / 0.7f), 8, 30);
            var pts = Smooth(path, sub);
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

        static float PathLength(Vector2[] path)
        {
            float l = 0f;
            for (int i = 1; i < path.Length; i++) l += (path[i] - path[i - 1]).magnitude;
            return l;
        }

        static void BuildRoads(Transform parent)
        {
            var mb = new MeshBuilder();
            var dirt = new MeshBuilder();
            Color c = Color.white, e = ColorUtil.Hex("#D9CCB5");
            foreach (var road in MotherIslandLayout.Roads)
            {
                if (road.Style == RoadStyle.Cobble) Ribbon(mb, road.Points, road.Width, 0.04f, c, e);
                else Ribbon(dirt, road.Points, road.Width, 0.03f, ColorUtil.Hex("#D6B47E"), ColorUtil.Hex("#A99A5E"), road.Taper);
            }
            MeshObject("Roads", parent, mb.ToMesh("Roads"), CobbleMat, false, true);
            var dirtMat = MaterialLibrary.Toon("dirt", new MaterialLibrary.ToonOptions { Color = Color.white, Texture = TextureFactory.GroundDetail(), WorldUV = 0.2f, Outline = 0f, RampSmooth = 0.12f, Shade = new Color(0.66f, 0.68f, 0.8f) });
            MeshObject("DirtPath", parent, dirt.ToMesh("DirtPath"), dirtMat, false, true);
            // Paved squares of the new districts.
            PavedDisc(parent, "MarketGateSquare", MotherIslandLayout.MarketGate, 4.4f, ColorUtil.Hex("#C9B8A0"), 3.2f, false);
            PavedDisc(parent, "MarketLookout", new Vector2(MotherIslandLayout.MarketStreetEndX + 1.5f, MotherIslandLayout.MarketStreetZ), 3.4f, ColorUtil.Hex("#C9B8A0"), 2.4f, false);
            PavedDisc(parent, "CoinCourt", V2(MotherIslandLayout.CourtCenter), MotherIslandLayout.CourtRadius, ColorUtil.Hex("#D9C27A"), 4.6f, true);
            foreach (var pad in MotherIslandLayout.Pads)
                if (pad.StoneRadius > 0f && pad.Id != "plaza" && pad.Id != "overlook")
                    MotherIslandShape.StonePads.Add(new Vector3(pad.Center.x, pad.StoneRadius, pad.Center.y));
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
            RailingArc(parent, c, 4.3f, 200f, 340f, 10);
            // Telescope for flavour.
            var tel = new MeshBuilder();
            Color brass = ColorUtil.Hex("#C9963F");
            tel.Tube(new List<Vector3> { new Vector3(0, 0, 0), new Vector3(0, 1.1f, 0) }, new List<float> { 0.05f, 0.05f }, 6, (t, a) => ColorUtil.Hex("#3B3B44"));
            tel.Tube(new List<Vector3> { new Vector3(0, 1.1f, -0.5f), new Vector3(0, 1.35f, 0.6f) }, new List<float> { 0.08f, 0.12f }, 10, (t, a) => brass);
            PropFactory.Spawn("Telescope", tel.ToMesh("Telescope"), MaterialLibrary.VertexToon(0.8f), c + new Vector3(2.2f, 0, -1.5f), Quaternion.Euler(0, 200f, 0), Vector3.one, parent);
        }

        /// <summary>Stone balustrade along an arc (degrees, counter-clockwise from +x) with colliders; ends in a post.</summary>
        static void RailingArc(Transform parent, Vector3 c, float radius, float fromDeg, float toDeg, int segments, float height = float.NaN)
        {
            var railing = PropFactory.StoneRailing(1.6f);
            var mat = MaterialLibrary.VertexToon(0.8f);
            for (int i = 0; i < segments; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)segments) * Mathf.Deg2Rad;
                float a2 = Mathf.Lerp(fromDeg, toDeg, (i + 1) / (float)segments) * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
                Vector3 p2 = c + new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * radius;
                if (!float.IsNaN(height)) { p.y = height; p2.y = height; }
                Vector3 dir = p2 - p;
                float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
                var go = PropFactory.Spawn("Railing", railing, mat, p, Quaternion.Euler(0, yaw, 0), new Vector3(dir.magnitude / 1.6f, 1, 1), parent);
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0.8f, 0.6f, 0);
                bc.size = new Vector3(1.7f, 1.2f, 0.4f);
                go.layer = ObstacleLayer;
            }
            float end = toDeg * Mathf.Deg2Rad;
            Vector3 e = c + new Vector3(Mathf.Cos(end), 0, Mathf.Sin(end)) * radius;
            if (!float.IsNaN(height)) e.y = height;
            PropFactory.Spawn("RailingEnd", PropFactory.StoneRailing(0.01f), mat, e, Quaternion.identity, Vector3.one, parent);
        }

        // ------------------------------------------------------------------ props & vegetation

        static void BuildVillageProps(Transform parent, IslandBuildResult result, Rng rng)
        {
            var props = new GameObject("VillageProps").transform;
            props.SetParent(parent, false);
            var mat = MaterialLibrary.VertexToon(0.8f);

            // Lamps around the plaza (skipping road mouths) and along lamp-lit roads.
            float[] lampAngles = { 45f, 135f, 220f, 315f, 105f, 75f, 250f, 290f };
            foreach (float a in lampAngles)
            {
                float r = MotherIslandLayout.PlazaRadius + 0.6f;
                Vector3 p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, 0, Mathf.Sin(a * Mathf.Deg2Rad) * r);
                if (OnRoad(new Vector2(p.x, p.z), 0.5f)) continue;
                PropFactory.LampPost(props, OnGround(p), -a + 90f + 180f);
            }
            foreach (var road in MotherIslandLayout.Roads)
            {
                if (!road.Lamps) continue;
                var pts = Smooth(road.Points, 8);
                bool alternate = PathLength(road.Points) > 14f;
                int k = 0;
                for (int i = 6; i < pts.Count - 2; i += 12, k++)
                {
                    Vector2 dir = (pts[i + 1] - pts[i]).normalized;
                    float sideSign = alternate && k % 2 == 1 ? -1f : 1f;
                    Vector2 side = new Vector2(-dir.y, dir.x) * (road.Width * 0.5f + 0.65f) * sideSign;
                    Vector2 lp = pts[i] + side;
                    if ((lp).magnitude < MotherIslandLayout.PlazaRadius + 1.2f) continue;
                    PropFactory.LampPost(props, OnGround(new Vector3(lp.x, 0, lp.y)), Mathf.Atan2(-side.x, -side.y) * Mathf.Rad2Deg);
                }
            }

            // Benches and planters facing the fountain.
            foreach (float a in new[] { 60f, 120f, 240f, 300f })
            {
                Vector3 p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 7.9f;
                Bench(props, OnGround(p) + new Vector3(0, 0.05f, 0), Quaternion.LookRotation(-p.normalized));
            }
            foreach (float a in new[] { 25f, 155f, 200f, 340f })
            {
                Vector3 p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 7.6f;
                Planter(props, OnGround(p) + new Vector3(0, 0.05f, 0), a, 0.9f);
            }

            // Notice board.
            Vector3 nb = OnGround(MotherIslandLayout.NoticeBoardPos);
            var board = PropFactory.Spawn("NoticeBoard", PropFactory.NoticeBoard(), mat, nb, Quaternion.LookRotation(-new Vector3(nb.x, 0, nb.z).normalized), Vector3.one, props);
            Solid(board, new Vector3(0, 1.2f, 0), new Vector3(2.1f, 2.4f, 0.4f));

            // Signposts: west (glade, academy, shop, sanctuary) and east (market, terrace, court).
            Vector3 sp = OnGround(new Vector3(-10.3f, 0, -0.9f));
            var post = SignPost(props, sp, result);
            Arrow(post, ColorUtil.Hex("#4E9A3C"), 1.9f, 180f);
            Arrow(post, ColorUtil.Hex("#4466B0"), 1.55f, -60f);
            Arrow(post, ColorUtil.Hex("#C8903F"), 1.2f, -10f);
            Vector3 sp2 = OnGround(new Vector3(11.2f, 0, 0.6f));
            var post2 = SignPost(props, sp2, result);
            Arrow(post2, ColorUtil.Hex("#D9542B"), 1.9f, -8.5f);
            Arrow(post2, ColorUtil.Hex("#7B4DD6"), 1.55f, 46f);
            Arrow(post2, ColorUtil.Hex("#E9C46A"), 1.2f, -63.6f);
            Vector3 sp3 = OnGround(new Vector3(-11.4f, 0, 5.0f));
            var post3 = SignPost(props, sp3, result);
            Arrow(post3, ColorUtil.Hex("#B5462E"), 1.9f, -105f);
            Arrow(post3, ColorUtil.Hex("#4E9A3C"), 1.55f, 180f);

            // Crates, barrels and flower pots by the shop.
            Vector3 shopFront = MotherIslandLayout.ShopPos + new Vector3(-3.6f, 0, 0);
            Vector3[] crates = { shopFront + new Vector3(0, 0, 2.5f), shopFront + new Vector3(0.2f, 0, 3.3f), shopFront + new Vector3(0.1f, 0, -2.6f) };
            foreach (var c in crates) Crate(props, OnGround(c), rng.Range(0, 40f));
            Barrel(props, OnGround(shopFront + new Vector3(0.3f, 0, -3.4f)));

            // Academy hedges and blossom trees framing the north road.
            var blossom = PropFactory.RoundTree(3, 4.6f, true);
            foreach (var p in new[] { new Vector3(-4.6f, 0, 12.5f), new Vector3(4.6f, 0, 12.5f) })
                Tree(props, blossom, OnGround(p), rng.Range(0, 360f), 1f, 0.3f);
        }

        static bool OnRoad(Vector2 p, float margin)
        {
            foreach (var r in MotherIslandLayout.Roads)
                if (MotherIslandLayout.DistanceToPath(p, r.Points) < r.Width * 0.5f + margin) return true;
            return false;
        }

        static GameObject SignPost(Transform parent, Vector3 pos, IslandBuildResult result)
        {
            var post = PropFactory.Spawn("SignPost", PropFactory.SignPost(), MaterialLibrary.VertexToon(0.8f), pos, Quaternion.identity, Vector3.one, parent);
            var pc = post.AddComponent<CapsuleCollider>();
            pc.radius = 0.2f; pc.height = 2.4f; pc.center = new Vector3(0, 1.2f, 0);
            post.layer = ObstacleLayer;
            result.SignPositions.Add(pos);
            return post;
        }

        static void Arrow(GameObject post, Color c, float y, float yaw)
            => PropFactory.Spawn("Arrow", PropFactory.SignArrow(c), MaterialLibrary.VertexToon(0.8f), new Vector3(0, y, 0), Quaternion.Euler(0, yaw, 0), Vector3.one, post.transform);

        static void Bench(Transform parent, Vector3 pos, Quaternion rot)
        {
            var b = PropFactory.Spawn("Bench", PropFactory.Bench(), MaterialLibrary.VertexToon(0.8f), pos, rot, Vector3.one, parent);
            Solid(b, new Vector3(0, 0.45f, 0), new Vector3(1.7f, 0.9f, 0.6f));
        }

        static void Planter(Transform parent, Vector3 pos, float yaw, float radius)
        {
            var pl = PropFactory.Spawn("Planter", PropFactory.Planter(radius), MaterialLibrary.VertexToon(0.8f), pos, Quaternion.Euler(0, yaw, 0), Vector3.one, parent);
            var sc = pl.AddComponent<CapsuleCollider>();
            sc.radius = radius + 0.1f; sc.height = 2.2f; sc.center = new Vector3(0, 0.3f, 0);
            pl.layer = ObstacleLayer;
        }

        static void Crate(Transform parent, Vector3 pos, float yaw)
        {
            var cr = PropFactory.Spawn("Crate", PropFactory.Crate(), MaterialLibrary.VertexToon(0.8f), pos, Quaternion.Euler(0, yaw, 0), Vector3.one, parent);
            Solid(cr, new Vector3(0, 0.35f, 0), new Vector3(0.7f, 0.7f, 0.7f));
        }

        static void Barrel(Transform parent, Vector3 pos)
        {
            var barrel = PropFactory.Spawn("Barrel", PropFactory.Barrel(), MaterialLibrary.VertexToon(0.8f), pos, Quaternion.identity, Vector3.one, parent);
            var brc = barrel.AddComponent<CapsuleCollider>();
            brc.radius = 0.4f; brc.height = 1f; brc.center = new Vector3(0, 0.45f, 0);
            barrel.layer = ObstacleLayer;
        }

        static void Banner(Transform parent, Vector3 pos, Color c, float yaw, float height = 4.2f)
        {
            var go = PropFactory.Spawn("BannerPole", PropFactory.BannerPole(c, height), MaterialLibrary.VertexToon(0.8f), pos, Quaternion.Euler(0, yaw, 0), Vector3.one, parent);
            var cc = go.AddComponent<CapsuleCollider>();
            cc.radius = 0.18f; cc.height = height; cc.center = new Vector3(0, height * 0.5f, 0);
            go.layer = ObstacleLayer;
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

        // ------------------------------------------------------------------ [PROPOSED] Market Row

        static void BuildMarketShops(Transform buildings, IslandBuildResult result)
        {
            foreach (var s in MotherIslandLayout.ElementShops)
            {
                string name = GameData.Shops.TryGetValue(s.ShopId, out var sd) ? sd.displayName : s.Element + " Shop";
                var info = BuildingFactory.ElementShop(buildings, s.Element, name, OnGround(s.Pos), s.Yaw);
                result.ElementShops[s.Element] = info;
                var t = info.Root.transform;
                Vector3 spot = t.TransformPoint(new Vector3(-1.9f, 0, -4.15f));
                result.NpcSpots[s.Keeper] = (OnGround(spot), s.Yaw + 180f);
            }
        }

        static void BuildMarketStreet(Transform parent, IslandBuildResult result, Rng rng)
        {
            var root = new GameObject("MarketRow").transform;
            root.SetParent(parent, false);
            var mat = MaterialLibrary.VertexToon(0.8f);
            float z = MotherIslandLayout.MarketStreetZ;
            Vector2 gate = MotherIslandLayout.MarketGate;

            // Gateway arch over the street with the seven element shields.
            var arch = new MeshBuilder();
            Color wood = ColorUtil.Hex("#8A5A32"), dark = ColorUtil.Hex("#6E4426"), cream = ColorUtil.Hex("#F6EBD3");
            for (int s = -1; s <= 1; s += 2)
            {
                arch.Box(new Vector3(0, 2.4f, 3.0f * s), new Vector3(0.36f, 4.8f, 0.36f), wood, wood.Lighten(0.1f));
                arch.Box(new Vector3(0, 0.25f, 3.0f * s), new Vector3(0.6f, 0.5f, 0.6f), ColorUtil.Hex("#CFC4B0"));
                arch.Box(new Vector3(0, 4.9f, 3.0f * s), new Vector3(0.5f, 0.2f, 0.5f), dark);
            }
            var top = new List<Vector3>(); var tr = new List<float>();
            for (int i = 0; i <= 16; i++) { float a = i / 16f * Mathf.PI; top.Add(new Vector3(0, 4.6f + Mathf.Sin(a) * 0.8f, -Mathf.Cos(a) * 3.0f)); tr.Add(0.16f); }
            arch.Tube(top, tr, 6, (t, u) => dark);
            arch.Box(new Vector3(0, 4.15f, 0), new Vector3(0.12f, 0.75f, 4.6f), cream, cream);
            arch.Box(new Vector3(0, 4.15f, 0), new Vector3(0.14f, 0.85f, 4.75f), dark);
            var archGo = PropFactory.Spawn("MarketGate", arch.ToMesh("MarketGate"), mat, OnGround(new Vector3(gate.x + 0.6f, 0, gate.y)), Quaternion.identity, Vector3.one, root);
            for (int s = -1; s <= 1; s += 2)
            {
                var cc = new GameObject("GatePost").AddComponent<CapsuleCollider>();
                cc.transform.SetParent(archGo.transform, false);
                cc.transform.localPosition = new Vector3(0, 2.4f, 3.0f * s);
                cc.radius = 0.3f; cc.height = 4.8f;
                cc.gameObject.layer = ObstacleLayer;
            }
            var shields = new MeshBuilder();
            for (int i = 0; i < MotherIslandLayout.ElementShops.Length; i++)
            {
                var e = MotherIslandLayout.ElementShops[i].Element;
                Color ec = BuildingFactory.PaletteFor(e).Sign;
                float zz = -2.1f + i * 0.7f;
                for (int side = -1; side <= 1; side += 2)
                {
                    shields.Matrix = Matrix4x4.TRS(new Vector3(0.09f * side, 4.15f, zz), Quaternion.Euler(0, -side * 90f, 0), Vector3.one);
                    BuildingFactory.Emblem(shields, e, ec, 0.5f);
                }
            }
            shields.ResetMatrix();
            PropFactory.Spawn("GateEmblems", shields.ToMesh("GateEmblems"), MaterialLibrary.VertexToon(0.4f), Vector3.zero, Quaternion.identity, Vector3.one, archGo.transform, false);

            // Lamps and element banners in the gaps between the shops, at the facade line.
            var north = new List<float>(); var south = new List<float>();
            foreach (var s in MotherIslandLayout.ElementShops) (s.Yaw == 0f ? north : south).Add(s.Pos.x);
            north.Sort(); south.Sort();
            PlaceGapProps(root, north, z + 4.0f, 0f, rng);
            PlaceGapProps(root, south, z - 4.0f, 180f, rng);
            foreach (var s in MotherIslandLayout.ElementShops)
            {
                var t = result.ElementShops[s.Element].Root.transform;
                Crate(root, OnGround(t.TransformPoint(new Vector3(-3.0f, 0, -3.55f))), rng.Range(0f, 40f));
                if (rng.Chance(0.6f)) Barrel(root, OnGround(t.TransformPoint(new Vector3(-3.15f, 0, -2.6f)) + new Vector3(0, 0, 0)));
            }

            // Market stalls by the gate square and at the street's end.
            Color[] awnings = { ColorUtil.Hex("#E2483D"), ColorUtil.Hex("#4A8AE0"), ColorUtil.Hex("#F2B13C"), ColorUtil.Hex("#3FAE6A") };
            var stalls = new[] { (new Vector3(gate.x - 2.4f, 0, gate.y + 5.6f), 160f), (new Vector3(gate.x + 2.6f, 0, gate.y - 5.6f), -20f), (new Vector3(63.5f, 0, z - 4.7f), 10f) };
            for (int i = 0; i < stalls.Length; i++)
            {
                var st = PropFactory.Spawn("MarketStall", PropFactory.MarketStall(awnings[i % awnings.Length], i + 3), mat, OnGround(stalls[i].Item1), Quaternion.Euler(0, stalls[i].Item2, 0), Vector3.one, root);
                Solid(st, new Vector3(0, 0.6f, 0), new Vector3(2.3f, 1.2f, 1.0f));
            }
            Banner(root, OnGround(new Vector3(gate.x - 1.5f, 0, gate.y + 3.1f)), ColorUtil.Hex("#D9542B"), 0f);
            Banner(root, OnGround(new Vector3(gate.x + 2.0f, 0, gate.y - 3.9f)), ColorUtil.Hex("#6FB8E8"), 180f);

            // Lookout at the street's end: a railing arc facing the sky, with benches.
            Vector3 end = OnGround(new Vector3(MotherIslandLayout.MarketStreetEndX + 1.5f, 0, z));
            RailingArc(root, end, 3.5f, -80f, 80f, 6);
            Bench(root, end + new Vector3(0.6f, 0.05f, 2.2f), Quaternion.LookRotation(new Vector3(0.2f, 0, -1f)));
            Bench(root, end + new Vector3(0.6f, 0.05f, -2.2f), Quaternion.LookRotation(new Vector3(0.2f, 0, 1f)));
            Planter(root, OnGround(end + new Vector3(-2.6f, 0, 3.6f)), 0f, 0.75f);
            Planter(root, OnGround(end + new Vector3(-2.6f, 0, -3.6f)), 90f, 0.75f);
            VfxFactory.Motes(root, new Vector3(48f, Height(48f, z) + 2f, z), 14f, 40);
        }

        static void PlaceGapProps(Transform root, List<float> xs, float z, float yaw, Rng rng)
        {
            for (int i = 0; i < xs.Count - 1; i++)
            {
                float x = (xs[i] + xs[i + 1]) * 0.5f;
                PropFactory.LampPost(root, OnGround(new Vector3(x, 0, z)), yaw + 180f);
                var bush = PropFactory.Bush(i % 4, true);
                PropFactory.SpawnFoliage("Hedge", bush, MaterialLibrary.BushMat, OnGround(new Vector3(x, 0, z + (yaw == 0f ? 3.5f : -3.5f))), Quaternion.Euler(0, rng.Range(0, 360f), 0), Vector3.one * 0.9f, root);
            }
            // Lamps just outside the first and last shop.
            PropFactory.LampPost(root, OnGround(new Vector3(xs[0] - 4.6f, 0, z)), yaw + 180f);
            PropFactory.LampPost(root, OnGround(new Vector3(xs[xs.Count - 1] + 4.6f, 0, z)), yaw + 180f);
        }

        // ------------------------------------------------------------------ [PROPOSED] Coin Court

        static void BuildCourt(Transform parent, IslandBuildResult result, Rng rng)
        {
            var root = new GameObject("CoinCourt").transform;
            root.SetParent(parent, false);
            var mat = MaterialLibrary.VertexToon(0.8f);
            Vector3 c = OnGround(MotherIslandLayout.CourtCenter);
            Color gold = ColorUtil.Hex("#E9C46A"), teal = ColorUtil.Hex("#3E8E7E");

            // Coin fountain: round basin with a big golden coin turning slowly on a pedestal.
            var basin = new MeshBuilder();
            Color stone = ColorUtil.Hex("#E3D8C4"), stoneDark = ColorUtil.Hex("#C9BBA3");
            basin.Lathe(new List<Vector2> { new Vector2(1.9f, 0), new Vector2(1.95f, 0.1f), new Vector2(1.8f, 0.2f), new Vector2(1.8f, 0.55f), new Vector2(1.9f, 0.62f), new Vector2(1.5f, 0.66f), new Vector2(1.45f, 0.2f) }, 32, (t, u) => t < 0.4f ? stoneDark : stone);
            basin.Lathe(new List<Vector2> { new Vector2(0.55f, 0.2f), new Vector2(0.4f, 0.4f), new Vector2(0.3f, 1.3f), new Vector2(0.5f, 1.45f) }, 16, (t, u) => stone);
            MeshObject("CoinBasin", root, basin.ToMesh("CoinBasin"), StoneMat, true, true).transform.position = c;
            var w = new MeshBuilder();
            AddWaterDisc(w, c + new Vector3(0, 0.48f, 0), 1.45f, 36);
            MeshObject("CoinWater", root, w.ToMesh("CoinWater"), MaterialLibrary.Water("fountain_water", ColorUtil.Hex("#4CC3D6").WithAlpha(0.78f), ColorUtil.Hex("#1A6EA6").WithAlpha(0.92f), new Vector4(0.04f, 0.03f, 1.6f, 0.55f), 0.06f), false, false);
            var coin = new MeshBuilder();
            coin.Matrix = Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0));
            coin.Lathe(new List<Vector2> { new Vector2(0.001f, -0.08f), new Vector2(0.7f, -0.08f), new Vector2(0.76f, 0f), new Vector2(0.7f, 0.08f), new Vector2(0.001f, 0.08f) }, 28, (t, u) => t > 0.3f && t < 0.7f ? gold.Darken(0.15f) : gold);
            coin.ResetMatrix();
            coin.Box(new Vector3(0, 0, -0.09f), new Vector3(0.18f, 0.6f, 0.02f), gold.Darken(0.25f));
            coin.Box(new Vector3(0, 0, 0.09f), new Vector3(0.18f, 0.6f, 0.02f), gold.Darken(0.25f));
            var coinGo = PropFactory.Spawn("BigCoin", coin.ToMesh("BigCoin"), MaterialLibrary.Emissive("court_coin", gold, gold * 0.5f, 0.8f), c + new Vector3(0, 2.35f, 0), Quaternion.identity, Vector3.one, root);
            var spin = coinGo.AddComponent<Spin>(); spin.AroundUp = true; spin.Speed = 35f;
            coinGo.AddComponent<FloatingBob>().Amplitude = 0.12f;
            var bc = new GameObject("CoinFountainCollider").AddComponent<CapsuleCollider>();
            bc.transform.SetParent(root, false);
            bc.transform.position = c + Vector3.up * 0.5f;
            bc.radius = 2.0f; bc.height = 4f;
            bc.gameObject.layer = ObstacleLayer;
            VfxFactory.FountainSpray(coinGo.transform.parent, c + new Vector3(0, 1.45f, 0) - root.position, 0.6f);

            // Benches, planters, lamps and teal-and-gold banners around the court.
            foreach (float a in new[] { 200f, 250f, 330f })
            {
                Vector3 p = MotherIslandLayout.CourtCenter + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 5.4f;
                Bench(root, OnGround(p) + new Vector3(0, 0.05f, 0), Quaternion.LookRotation((MotherIslandLayout.CourtCenter - p).WithY(0).normalized));
            }
            foreach (float a in new[] { 160f, 290f })
            {
                Vector3 p = MotherIslandLayout.CourtCenter + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * 5.8f;
                Planter(root, OnGround(p) + new Vector3(0, 0.05f, 0), a, 0.85f);
            }
            foreach (float a in new[] { 120f, 225f, 300f, 20f })
            {
                Vector3 p = MotherIslandLayout.CourtCenter + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * (MotherIslandLayout.CourtRadius + 0.7f);
                if (OnRoad(new Vector2(p.x, p.z), 0.4f)) continue;
                PropFactory.LampPost(root, OnGround(p), -a + 90f + 180f);
            }
            Banner(root, OnGround(new Vector3(21.5f, 0, 39.6f)), teal, 0f);
            Banner(root, OnGround(new Vector3(35.0f, 0, 38.6f)), teal, 180f);

            // Bank: general-goods counter beside the steps and the banker's desk on the other side.
            var bank = result.Bank.Root.transform;
            Vector3 kiosk = OnGround(bank.TransformPoint(new Vector3(5.7f, 0, -6.7f)));
            var k = PropFactory.Spawn("GeneralCounter", PropFactory.CounterKiosk(ColorUtil.Hex("#E2457A")), mat, kiosk, bank.rotation, Vector3.one, root);
            Solid(k, new Vector3(0, 0.6f, 0), new Vector3(2.6f, 1.2f, 1.0f));
            result.CounterFront = OnGround(bank.TransformPoint(new Vector3(5.7f, 0, -7.9f)));
            var desk = new MeshBuilder();
            desk.Box(new Vector3(0, 0.5f, 0), new Vector3(1.3f, 1.0f, 0.6f), ColorUtil.Hex("#7A4E2E"), ColorUtil.Hex("#A87444"));
            desk.Box(new Vector3(0.2f, 1.05f, 0), new Vector3(0.5f, 0.08f, 0.36f), cream());
            desk.Box(new Vector3(-0.35f, 1.12f, 0.05f), new Vector3(0.2f, 0.2f, 0.2f), gold);
            var deskGo = PropFactory.Spawn("BankerDesk", desk.ToMesh("BankerDesk"), mat, OnGround(bank.TransformPoint(new Vector3(-5.7f, 0, -7.3f))), bank.rotation, Vector3.one, root);
            Solid(deskGo, new Vector3(0, 0.5f, 0), new Vector3(1.4f, 1f, 0.7f));
            result.NpcSpots["banker"] = (OnGround(bank.TransformPoint(new Vector3(-5.7f, 0, -6.6f))), bank.eulerAngles.y + 180f);
            Planter(root, OnGround(bank.TransformPoint(new Vector3(-8.2f, 0, -5.4f))), 0f, 0.8f);
            Planter(root, OnGround(bank.TransformPoint(new Vector3(8.4f, 0, -5.4f))), 0f, 0.8f);

            // Auction house: the auctioneer behind the podium; crates of curiosities outside.
            var auction = result.Auction.Root.transform;
            result.NpcSpots["auctioneer"] = (auction.TransformPoint(new Vector3(-1.6f, 0, 0.15f)) + Vector3.up * 0.05f, auction.eulerAngles.y + 180f);
            Crate(root, OnGround(auction.TransformPoint(new Vector3(-5.4f, 0, 2.6f))), 20f);
            Crate(root, OnGround(auction.TransformPoint(new Vector3(-5.6f, 0, 3.5f))), 50f);
            Barrel(root, OnGround(auction.TransformPoint(new Vector3(5.3f, 0, -3.4f))));
        }

        static Color cream() => ColorUtil.Hex("#F6EBD3");

        // ------------------------------------------------------------------ [PROPOSED] Portal Terrace

        static void BuildTerrace(Transform parent, IslandBuildResult result, Rng rng)
        {
            var root = new GameObject("PortalTerrace").transform;
            root.SetParent(parent, false);
            Vector2 c = V2(MotherIslandLayout.TerraceCenter);
            float top = MotherIslandLayout.TerraceHeight;
            float R = MotherIslandLayout.TerraceRadius;
            float stairs = MotherIslandLayout.TerraceStairsAngle;
            const float gapHalf = 11.5f;

            // Paving: cobbles with an inlaid star of eight element-coloured spokes pointing at the arches.
            var pave = new MeshBuilder();
            int rings = 16, segs = 144;
            int c0 = pave.AddVertex(new Vector3(c.x, top + 0.05f, c.y), Vector3.up, ColorUtil.Hex("#F4ECDD"), Vector2.zero);
            var idx = new int[rings + 1, segs];
            float paveR = R - 0.2f;
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float rad = paveR * r / rings;
                float th = s / (float)segs * 360f;
                Color col = Color.white;
                if (rad > 2.4f && rad < 8.3f)
                {
                    for (int slot = 1; slot <= 8; slot++)
                    {
                        float diff = Mathf.Abs(Mathf.DeltaAngle(th, MotherIslandLayout.ArchAngle(slot)));
                        if (diff < 4.5f * (1f - (rad - 2.4f) / 7f) + 1.2f)
                            col = Color.Lerp(Color.white, RiftBuilder.Glow(MotherIslandLayout.ArchOrder[slot - 1]), 0.55f);
                    }
                }
                if (Mathf.Abs(rad - 4.2f) < 0.45f || Mathf.Abs(rad - 12.2f) < 0.45f) col = ColorUtil.Hex("#C9B8A0");
                Vector2 p = c + new Vector2(Mathf.Cos(th * Mathf.Deg2Rad), Mathf.Sin(th * Mathf.Deg2Rad)) * rad;
                idx[r, s] = pave.AddVertex(new Vector3(p.x, Height(p.x, p.y) + 0.05f, p.y), Vector3.up, col, Vector2.zero);
            }
            for (int s = 0; s < segs; s++) pave.AddTriangle(c0, idx[1, (s + 1) % segs], idx[1, s]);
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                pave.AddTriangle(idx[r, s], idx[r, s1], idx[r + 1, s1]);
                pave.AddTriangle(idx[r, s], idx[r + 1, s1], idx[r + 1, s]);
            }
            MeshObject("TerracePaving", root, pave.ToMesh("TerracePaving"), CobbleMat, false, true);

            // Retaining wall: a ring of carved stone with buttresses, open at the stairs.
            var wall = new MeshBuilder();
            Color wallC = ColorUtil.Hex("#DCD2BF"), wallDark = ColorUtil.Hex("#B4A890"), cap = ColorUtil.Hex("#E8DFCF");
            float rin = R - 0.32f, rout = R + 0.62f;
            int wsegs = 120;
            for (int s = 0; s < wsegs; s++)
            {
                float a0 = s / (float)wsegs * 360f, a1 = (s + 1) / (float)wsegs * 360f;
                float mid = (a0 + a1) * 0.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(mid, stairs)) < gapHalf) continue;
                Vector3 P(float a, float r, float y) { Vector2 p = c + MotherIslandLayout.TerraceDir(a) * r; return new Vector3(p.x, y, p.y); }
                float low0 = Height(P(a0, rout + 0.3f, 0).x, P(a0, rout + 0.3f, 0).z) - 0.5f, low1 = Height(P(a1, rout + 0.3f, 0).x, P(a1, rout + 0.3f, 0).z) - 0.5f;
                float y = top + 0.12f;
                Color tint = (s / 3) % 2 == 0 ? wallC : wallC.Darken(0.06f);
                wall.Quad(P(a0, rout, low0), P(a0, rout, y), P(a1, rout, y), P(a1, rout, low1), tint);       // outer face
                wall.Quad(P(a0, rin, y), P(a0, rout, y), P(a1, rout, y), P(a1, rin, y), cap);                // cap (flipped below)
                wall.Quad(P(a1, rin, top - 0.4f), P(a1, rin, y), P(a0, rin, y), P(a0, rin, top - 0.4f), wallDark); // inner lip
            }
            // Buttresses every 30°.
            for (int i = 0; i < 12; i++)
            {
                float a = stairs + 15f + i * 30f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, stairs)) < gapHalf + 3f) continue;
                Vector2 d = MotherIslandLayout.TerraceDir(a);
                Vector2 p = c + d * (rout + 0.3f);
                float g = Height(p.x, p.y);
                wall.Matrix = Matrix4x4.TRS(new Vector3(p.x, 0, p.y), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)), Vector3.one);
                wall.Box(new Vector3(0, (g - 0.5f + top) * 0.5f, 0), new Vector3(0.9f, top - g + 0.5f, 0.7f), wallDark, cap);
                wall.Box(new Vector3(0, top + 0.18f, 0), new Vector3(1.0f, 0.14f, 0.8f), cap);
                wall.ResetMatrix();
            }
            FixCapWinding(wall);
            var wallGo = MeshObject("TerraceWall", root, wall.ToMesh("TerraceWall", true), StoneMat, true, true);
            wallGo.layer = ObstacleLayer;
            // Wall colliders (solid from the ground to above the balustrade) and the balustrade itself.
            for (int s = 0; s < 60; s++)
            {
                float a = (s + 0.5f) / 60f * 360f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, stairs)) < gapHalf - 0.5f) continue;
                Vector2 d = MotherIslandLayout.TerraceDir(a);
                Vector2 p = c + d * (R + 0.15f);
                var go = new GameObject("TerraceWallCollider");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(p.x, top - 0.6f, p.y);
                go.transform.rotation = Quaternion.LookRotation(new Vector3(-d.y, 0, d.x));
                Solid(go, new Vector3(0, 1.0f, 0), new Vector3(1.0f, 3.2f, 2f * Mathf.PI * (R + 0.15f) / 60f + 0.15f));
            }
            Vector3 cw = new Vector3(c.x, 0, c.y);
            RailingArc(root, cw, R - 0.05f, stairs + gapHalf, stairs + 360f - gapHalf, 26, top + 0.1f);

            // Stairs down to the Portal Road, with cheek walls.
            var ramp = MotherIslandLayout.TerraceStairs;
            var steps = new MeshBuilder();
            Vector2 rd = (ramp.Top - ramp.Bottom).normalized;
            float len = (ramp.Top - ramp.Bottom).magnitude;
            int n = 11;
            Quaternion rq = Quaternion.LookRotation(new Vector3(rd.x, 0, rd.y));
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1) / (float)n;
                Vector2 mid = ramp.Bottom + rd * len * (t0 + t1) * 0.5f;
                float h = Height(mid.x, mid.y) + 0.04f;
                steps.Matrix = Matrix4x4.TRS(new Vector3(mid.x, 0, mid.y), rq, Vector3.one);
                steps.Box(new Vector3(0, (h - 0.6f) * 0.5f + 0.0f - 0.3f + 0.3f, 0), new Vector3(ramp.Width - 0.1f, h + 0.6f, len / n + 0.02f), i % 2 == 0 ? wallC : wallC.Darken(0.05f), cap);
            }
            steps.ResetMatrix();
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 off = new Vector2(-rd.y, rd.x) * (ramp.Width * 0.5f + 0.3f) * side;
                for (int i = 0; i < 6; i++)
                {
                    float t0 = i / 6f, t1 = (i + 1) / 6f;
                    Vector2 mid = ramp.Bottom + rd * len * (t0 + t1) * 0.5f + off;
                    Vector2 onRamp = ramp.Bottom + rd * len * t1;
                    float h = Height(onRamp.x, onRamp.y) + 0.55f;
                    float g = Height(mid.x, mid.y) - 0.5f;
                    steps.Matrix = Matrix4x4.TRS(new Vector3(mid.x, 0, mid.y), rq, Vector3.one);
                    steps.Box(new Vector3(0, (h + g) * 0.5f, 0), new Vector3(0.55f, h - g, len / 6f + 0.04f), wallDark, cap);
                    steps.ResetMatrix();
                    var go = new GameObject("StairCheek");
                    go.transform.SetParent(root, false);
                    go.transform.position = new Vector3(mid.x, 0, mid.y);
                    go.transform.rotation = rq;
                    Solid(go, new Vector3(0, (h + g) * 0.5f + 0.4f, 0), new Vector3(0.55f, h - g + 0.8f, len / 6f + 0.04f));
                }
            }
            MeshObject("TerraceStairs", root, steps.ToMesh("TerraceStairs"), StoneMat, true, true);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 b = ramp.Bottom + new Vector2(-rd.y, rd.x) * (ramp.Width * 0.5f + 0.6f) * side - rd * 0.4f;
                PropFactory.LampPost(root, OnGround(new Vector3(b.x, 0, b.y)), Mathf.Atan2(rd.x, rd.y) * Mathf.Rad2Deg + 180f);
            }

            // Eight element arches around the hub.
            for (int slot = 1; slot <= 8; slot++)
            {
                var e = MotherIslandLayout.ArchOrder[slot - 1];
                Color glow = RiftBuilder.Glow(e);
                var portal = PortalFactory.Arch(root, OnGround(MotherIslandLayout.ArchPos(slot)), MotherIslandLayout.ArchYaw(slot), glow, "Arch_" + e);
                var arch = new TerraceArch { Slot = slot, Element = e, Portal = portal };
                // Element plaque above the keystone.
                var plaque = new MeshBuilder();
                plaque.Matrix = Matrix4x4.TRS(new Vector3(0, 5.25f, 0.05f), Quaternion.Euler(90, 0, 0), Vector3.one);
                plaque.Lathe(new List<Vector2> { new Vector2(0.001f, -0.08f), new Vector2(0.48f, -0.08f), new Vector2(0.52f, 0f), new Vector2(0.48f, 0.08f), new Vector2(0.001f, 0.08f) }, 18, (t, u) => t > 0.3f && t < 0.7f ? ColorUtil.Hex("#B4A890") : ColorUtil.Hex("#E8DFCF"));
                plaque.ResetMatrix();
                PropFactory.Spawn("PlaqueStone", plaque.ToMesh("ArchPlaque"), StoneMat, Vector3.zero, Quaternion.identity, Vector3.one, portal.Root.transform);
                var emb = new MeshBuilder();
                for (int side = -1; side <= 1; side += 2)
                {
                    emb.Matrix = Matrix4x4.TRS(new Vector3(0, 5.25f, 0.05f + side * 0.1f), side > 0 ? Quaternion.Euler(0, 180f, 0) : Quaternion.identity, Vector3.one);
                    BuildingFactory.Emblem(emb, e, Color.white, 0.7f);
                }
                emb.ResetMatrix();
                arch.Plaque = PropFactory.Spawn("PlaqueEmblem", emb.ToMesh("ArchEmblem"), MaterialLibrary.Emissive("arch_emblem_" + e, glow.Lighten(0.2f), glow * 1.3f, 0.5f), Vector3.zero, Quaternion.identity, Vector3.one, portal.Root.transform, false);
                // Veil: a soft drape of cloud-cloth across the opening, shown until the isle exists.
                // Front and back are separate vertices with their own normals: shared vertices on a two-sided
                // sheet would average to zero normals (NaN lighting that blows up the bloom).
                var veil = new MeshBuilder();
                int vx = 10, vy = 12;
                for (int side = 0; side < 2; side++)
                {
                    var vi = new int[vx + 1, vy + 1];
                    Vector3 vn = side == 0 ? Vector3.back : Vector3.forward;   // side 0 winds to face -z
                    for (int ix = 0; ix <= vx; ix++)
                    for (int iy = 0; iy <= vy; iy++)
                    {
                        float u = ix / (float)vx * 2f - 1f, v = iy / (float)vy;
                        float hw = 1.62f;
                        float x = u * hw;
                        float yTop = 2.55f + Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)) * 1.62f;
                        float y = Mathf.Lerp(0.36f, yTop, v);
                        float fold = Mathf.Sin(u * Mathf.PI * 3f + v) * 0.06f * (1f - v * 0.5f);
                        vi[ix, iy] = veil.AddVertex(new Vector3(x, y, 0.12f + fold), vn, Color.Lerp(ColorUtil.Hex("#A9AFC8"), ColorUtil.Hex("#DDE0EC"), v * 0.7f + Mathf.Abs(fold) * 2f), Vector2.zero);
                    }
                    for (int ix = 0; ix < vx; ix++)
                    for (int iy = 0; iy < vy; iy++)
                    {
                        if (side == 0) { veil.AddTriangle(vi[ix, iy], vi[ix, iy + 1], vi[ix + 1, iy + 1]); veil.AddTriangle(vi[ix, iy], vi[ix + 1, iy + 1], vi[ix + 1, iy]); }
                        else { veil.AddTriangle(vi[ix, iy], vi[ix + 1, iy + 1], vi[ix, iy + 1]); veil.AddTriangle(vi[ix, iy], vi[ix + 1, iy], vi[ix + 1, iy + 1]); }
                    }
                }
                arch.Veil = PropFactory.Spawn("Veil", veil.ToMesh("ArchVeil"), VeilMat, Vector3.zero, Quaternion.identity, Vector3.one, portal.Root.transform, false);
                arch.Veil.SetActive(false);
                result.Arches.Add(arch);
                // Element banner between this arch and the next.
                float ba = MotherIslandLayout.ArchAngle(slot) - 20f;
                if (Mathf.Abs(Mathf.DeltaAngle(ba, stairs)) > gapHalf + 4f)
                {
                    Vector2 bp = c + MotherIslandLayout.TerraceDir(ba) * (R - 1.3f);
                    Banner(root, OnGround(new Vector3(bp.x, 0, bp.y)), glow, -ba, 3.8f);
                }
            }

            // The Portal Stone at the hub (the old Waystone): opens the isle list.
            var hub = new GameObject("PortalStone");
            hub.transform.SetParent(root, false);
            hub.transform.position = OnGround(MotherIslandLayout.TerraceCenter);
            hub.transform.rotation = Quaternion.Euler(0, MotherIslandLayout.HubYaw, 0);
            var stoneMesh = PropFactory.PortalStone(out var runes);
            PropFactory.Spawn("Obelisk", stoneMesh, StoneMat, Vector3.zero, Quaternion.Euler(0, 45f, 0), Vector3.one, hub.transform);
            PropFactory.Spawn("Runes", runes, MaterialLibrary.Emissive("hub_runes", ColorUtil.Hex("#C8F4FF"), ColorUtil.Hex("#7FD6FF") * 1.6f), Vector3.zero, Quaternion.Euler(0, 45f, 0), Vector3.one, hub.transform, false);
            var crystalMb = new MeshBuilder();
            crystalMb.Lathe(new List<Vector2> { new Vector2(0.001f, -0.55f), new Vector2(0.34f, 0f), new Vector2(0.001f, 0.7f) }, 6, (t, u) => Color.white);
            crystalMb.FlatShade();
            var crystal = PropFactory.Spawn("HubCrystal", crystalMb.ToMesh("HubCrystal"), MaterialLibrary.Emissive("hub_crystal", ColorUtil.Hex("#DFF8FF"), ColorUtil.Hex("#9FE7FF") * 2.2f, 0.6f), new Vector3(0, 4.45f, 0), Quaternion.identity, Vector3.one, hub.transform, false);
            var sp = crystal.AddComponent<Spin>(); sp.AroundUp = true; sp.Speed = 40f;
            crystal.AddComponent<FloatingBob>().Amplitude = 0.18f;
            var hubLight = new GameObject("HubLight").AddComponent<Light>();
            hubLight.transform.SetParent(hub.transform, false);
            hubLight.transform.localPosition = new Vector3(0, 4.4f, 0);
            hubLight.type = LightType.Point; hubLight.color = ColorUtil.Hex("#9FE7FF"); hubLight.range = 10f; hubLight.intensity = 1.8f; hubLight.shadows = LightShadows.None;
            VfxFactory.Motes(hub.transform, hub.transform.position + Vector3.up * 2.5f, 3f, 30);
            var hc = hub.AddComponent<CapsuleCollider>();
            hc.center = new Vector3(0, 2f, 0); hc.radius = 0.85f; hc.height = 4f;
            hub.layer = ObstacleLayer;
            result.Hub = new PortalFactory.Portal { Root = hub, Front = hub.transform.TransformPoint(new Vector3(0, 0, 2.4f)) };
            result.NpcSpots["portal_warden"] = (OnGround(MotherIslandLayout.PortalWardenPos), MotherIslandLayout.HubYaw + 40f);
            MaterialLibrary.MakeOccluders(root.gameObject);
        }

        /// <summary>The wall cap quads are wound towards the centre; flip any triangle whose normal points down.</summary>
        static void FixCapWinding(MeshBuilder mb)
        {
            var tris = mb.Triangles;
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = mb.Vertices[tris[i]], b = mb.Vertices[tris[i + 1]], c = mb.Vertices[tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Mathf.Abs(n.y) > Mathf.Abs(n.x) + Mathf.Abs(n.z) && n.y < 0f) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
            }
        }

        // ------------------------------------------------------------------ [PROPOSED] Dragon Sanctuary

        static void BuildSanctuary(Transform parent, IslandBuildResult result, Rng rng)
        {
            var root = new GameObject("DragonSanctuary").transform;
            root.SetParent(parent, false);
            var mat = MaterialLibrary.VertexToon(0.8f);
            Vector2 c = V2(MotherIslandLayout.SanctuaryCenter);
            float R = MotherIslandLayout.PaddockRadius;
            Vector2 gateDir = (MotherIslandLayout.SanctuaryTrail[MotherIslandLayout.SanctuaryTrail.Length - 1] - c).normalized;
            float gateAngle = Mathf.Atan2(gateDir.y, gateDir.x) * Mathf.Rad2Deg;

            // Paddock fence with a gate opening towards the trail.
            var fence = PropFactory.FenceSegment(2f);
            int n = 28;
            for (int i = 0; i < n; i++)
            {
                float a0 = i / (float)n * 360f, a1 = (i + 1) / (float)n * 360f;
                if (Mathf.Abs(Mathf.DeltaAngle((a0 + a1) * 0.5f, gateAngle)) < 13f) continue;
                Vector2 p0 = c + MotherIslandLayout.TerraceDir(a0) * R, p1 = c + MotherIslandLayout.TerraceDir(a1) * R;
                Vector2 d = p1 - p0;
                var f = PropFactory.Spawn("Fence", fence, mat, OnGround(new Vector3(p0.x, 0, p0.y)), Quaternion.Euler(0, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg, 0), new Vector3(d.magnitude / 2f, 1, 1), root);
                var bc = f.AddComponent<BoxCollider>();
                bc.center = new Vector3(1f, 0.55f, 0); bc.size = new Vector3(2f, 1.1f, 0.2f);
                f.layer = ObstacleLayer;
            }
            // Gate posts with a hanging sign.
            var gate = new MeshBuilder();
            Color wood = ColorUtil.Hex("#8A5A32");
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 p = c + MotherIslandLayout.TerraceDir(gateAngle + s * 13f) * R;
                gate.Box(new Vector3(p.x, Height(p.x, p.y) + 1.3f, p.y), new Vector3(0.24f, 2.6f, 0.24f), wood, wood.Lighten(0.1f));
            }
            Vector2 gl = c + MotherIslandLayout.TerraceDir(gateAngle - 13f) * R, gr = c + MotherIslandLayout.TerraceDir(gateAngle + 13f) * R;
            float gh = Mathf.Max(Height(gl.x, gl.y), Height(gr.x, gr.y)) + 2.55f;
            gate.Tube(new List<Vector3> { new Vector3(gl.x, gh, gl.y), new Vector3((gl.x + gr.x) * 0.5f, gh + 0.35f, (gl.y + gr.y) * 0.5f), new Vector3(gr.x, gh, gr.y) }, new List<float> { 0.1f, 0.1f, 0.1f }, 6, (t, u) => wood.Darken(0.1f));
            PropFactory.Spawn("SanctuaryGate", gate.ToMesh("SanctuaryGate"), mat, Vector3.zero, Quaternion.identity, Vector3.one, root);

            // Feeding trough with feed and a water bucket.
            Vector3 trough = OnGround(MotherIslandLayout.TroughPos);
            Vector2 toCenter = (c - V2(trough)).normalized;
            float troughYaw = Mathf.Atan2(toCenter.x, toCenter.y) * Mathf.Rad2Deg;
            var tr = PropFactory.Spawn("Trough", PropFactory.Trough(), mat, trough, Quaternion.Euler(0, troughYaw, 0), Vector3.one, root);
            Solid(tr, new Vector3(0, 0.4f, 0), new Vector3(2.5f, 0.8f, 0.95f));
            var feed = new MeshBuilder();
            feed.Box(new Vector3(0, 0.6f, 0), new Vector3(2.2f, 0.04f, 0.66f), ColorUtil.Hex("#C8A060"));
            PropFactory.Spawn("Feed", feed.ToMesh("TroughFeed"), mat, trough, Quaternion.Euler(0, troughYaw, 0), Vector3.one, root, false);
            result.TroughFront = OnGround(trough + new Vector3(toCenter.x, 0, toCenter.y) * 1.5f);

            // Nap spot: a straw nest under a big shady tree.
            Vector3 nap = OnGround(MotherIslandLayout.NapSpotPos);
            PropFactory.Spawn("NapBed", PropFactory.NapBed(), mat, nap + Vector3.up * 0.02f, Quaternion.Euler(0, 30f, 0), Vector3.one * 1.1f, root, false);
            Tree(root, PropFactory.RoundTree(4, 7f), OnGround(nap + new Vector3(-2.6f, 0, 2.0f)), 40f, 1.05f, 0.45f);
            result.NapSpot = nap;

            // Decor placeholder pedestal with a little sign.
            Vector3 deco = OnGround(MotherIslandLayout.DecorSpotPos);
            var ped = PropFactory.Spawn("DecorPedestal", PropFactory.DecorPedestal(), StoneMat, deco, Quaternion.Euler(0, 180f, 0), Vector3.one, root);
            Solid(ped, new Vector3(0, 0.5f, 0), new Vector3(1.4f, 1.0f, 1.4f));
            result.DecorFront = OnGround(deco + (V3(c) - deco).WithY(0).normalized * 1.6f);

            // Hay bales by the barn, a toy ball, flower beds and a few bushes.
            var barn = result.Barn.Root.transform;
            foreach (var lp in new[] { new Vector3(2.4f, 0, -3.7f), new Vector3(3.6f, 0, -3.7f), new Vector3(3.0f, 0.82f, -3.7f) })
            {
                Vector3 hp = barn.TransformPoint(new Vector3(lp.x, 0, lp.z));
                hp.y = Height(hp.x, hp.z) + lp.y;
                var hb = PropFactory.Spawn("HayBale", PropFactory.HayBale(), mat, hp, Quaternion.Euler(0, rng.Range(0f, 180f), 0), Vector3.one, root);
                if (lp.y < 0.1f) Solid(hb, new Vector3(0, 0.42f, 0), new Vector3(1.3f, 0.84f, 0.84f));
            }
            var ball = new MeshBuilder();
            ball.Ellipsoid(Vector3.zero, Vector3.one * 0.35f, 8, 12, d => d.y > 0.3f ? ColorUtil.Hex("#E2483D") : d.y < -0.3f ? ColorUtil.Hex("#4A8AE0") : ColorUtil.Hex("#FFFFFF"));
            PropFactory.Spawn("ToyBall", ball.ToMesh("ToyBall"), mat, OnGround(V3(c) + new Vector3(2.4f, 0, 3.0f)) + Vector3.up * 0.33f, Quaternion.Euler(20, 30, 0), Vector3.one, root);
            for (int i = 0; i < 5; i++)
            {
                float a = gateAngle + 180f + (i - 2) * 22f;
                Vector2 p = c + MotherIslandLayout.TerraceDir(a) * (R + 1.4f);
                if (!InsideMother(new Vector3(p.x, 0, p.y), 2.5f)) continue;
                PropFactory.SpawnFoliage("Bush", PropFactory.Bush(i % 4, true), MaterialLibrary.BushMat, OnGround(new Vector3(p.x, 0, p.y)), Quaternion.Euler(0, rng.Range(0, 360f), 0), Vector3.one * rng.Range(0.9f, 1.2f), root);
            }
            Planter(root, OnGround(V3(gl + gateDir * 1.2f)), 0f, 0.7f);
            Planter(root, OnGround(V3(gr + gateDir * 1.2f)), 0f, 0.7f);
            result.NpcSpots["caretaker"] = (OnGround(MotherIslandLayout.CaretakerPos), Mathf.Atan2(-gateDir.x, -gateDir.y) * Mathf.Rad2Deg + 180f);
            VfxFactory.Fireflies(root, OnGround(MotherIslandLayout.SanctuaryCenter) + Vector3.up * 1.4f, 9f, 30);
            VfxFactory.FallingLeaves(root, nap + Vector3.up * 5f, 3f, ColorUtil.Hex("#9ED86A"));
        }

        static Vector3 V3(Vector2 v) => new Vector3(v.x, 0, v.y);

        // ------------------------------------------------------------------ vegetation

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

            int targetTrees = Mathf.RoundToInt(_area / 36f);
            int attempts = 0, trees = 0;
            while (trees < targetTrees && attempts < targetTrees * 70)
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
            int scatter = Mathf.RoundToInt(_area / 21f);
            for (int i = 0; i < scatter; i++)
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
            int hedges = Mathf.RoundToInt(_perimeter / 2.3f);
            for (int i = 0; i < hedges; i++)
            {
                float th = i / (float)hedges * Mathf.PI * 2f + rng.Range(-0.01f, 0.01f);
                float R = OutlineRadius(th) - 1.3f;
                Vector2 p = new Vector2(Mathf.Cos(th) * R, Mathf.Sin(th) * R);
                if ((p - V2(MotherIslandLayout.OverlookCenter)).magnitude < 6f) continue;
                if (IsReserved(p, -0.5f)) continue;
                if (rng.Chance(0.35f)) continue;
                PropFactory.SpawnFoliage("EdgeBush", bushes[rng.Range(0, bushes.Length)], bushMat, OnGround(new Vector3(p.x, 0, p.y)), Quaternion.Euler(0, rng.Range(0, 360f), 0), Vector3.one * rng.Range(0.8f, 1.25f), veg);
            }

            // Grass & flowers combined into chunk meshes over the island bounds.
            var grassMat = MaterialLibrary.Toon("grass", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Wind = 1f, RampSmooth = 0.2f, Shade = new Color(0.7f, 0.78f, 0.82f), Paint = 0.7f, Translucency = 0.25f });
            float extent = _maxRadius + 1f;
            int grid = Mathf.Max(4, Mathf.CeilToInt(extent * 2f / 26f));
            var chunks = new MeshBuilder[grid * grid];
            for (int i = 0; i < chunks.Length; i++) chunks[i] = new MeshBuilder();
            Color gBase = ColorUtil.Hex("#4A8A33"), gTip = ColorUtil.Hex("#AEE06C"), gTipWarm = ColorUtil.Hex("#D2E27A");
            int tufts = Mathf.RoundToInt(_area * (Application.isMobilePlatform ? 1.2f : 4.4f));
            for (int i = 0; i < tufts; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th);
                float r = R * Mathf.Sqrt(rng.Value);
                Vector2 p = new Vector2(Mathf.Cos(th) * r, Mathf.Sin(th) * r);
                if (r > R - 0.4f || IsReserved(p, -0.3f)) continue;
                int cx = Mathf.Clamp(Mathf.FloorToInt((p.x + extent) / (extent * 2f) * grid), 0, grid - 1);
                int cz = Mathf.Clamp(Mathf.FloorToInt((p.y + extent) / (extent * 2f) * grid), 0, grid - 1);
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
            VfxFactory.Pollen(parent, new Vector3(40f, 2f, 10f), 30f, 90);
        }

        /// <summary>Lip positions of the waterfalls (used for 3D ambience emitters).</summary>
        public static readonly List<Vector3> WaterfallPoints = new List<Vector3>();

        static void BuildWaterfalls(Transform parent)
        {
            WaterfallPoints.Clear();
            foreach (float deg in new[] { 82f, 236f, 128f })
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
            int n = Mathf.Max(140, Mathf.RoundToInt(_perimeter / 1.6f));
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
            for (int i = 0; i < 22; i++)
            {
                float th = rng.Range(0, Mathf.PI * 2f);
                float R = OutlineRadius(th) + rng.Range(5f, 18f);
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
            PropFactory.Spawn("Ivy", ivy.ToMesh("ArchIvy"), MaterialLibrary.BushMat, archC, Quaternion.identity, Vector3.one, root);

            // Broken columns where nothing else stands.
            int placed = 0, tries = 0;
            while (placed < 14 && tries++ < 600)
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
