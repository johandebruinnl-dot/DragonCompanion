using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DragonCompanion
{
    /// <summary>A barrier that keeps an area closed until its unlock rule is met (collider + NavMesh carving).</summary>
    public class IsleBarrierInstance
    {
        public string AreaId;
        public IsleArea Area;
        public GameObject Root;
        public Vector3 Position;
        public bool Open;
    }

    /// <summary>What <see cref="IsleBuilder.Build"/> produced: references the session needs to run the isle.</summary>
    public class IsleBuildResult
    {
        public IsleDef Def;
        public IsleShape Shape;
        public IsleKit Kit;
        public GameObject Root;
        public Vector3 Arrival;
        public float ArrivalYaw;
        public PortalFactory.Portal ReturnPortal;
        public Vector3 BossPosition;
        public readonly Dictionary<string, Vector3> Points = new Dictionary<string, Vector3>();
        public readonly List<IsleBarrierInstance> Barriers = new List<IsleBarrierInstance>();
        public readonly List<GatherableNode> Gatherables = new List<GatherableNode>();
        public readonly List<WorldLabelInfo> Labels = new List<WorldLabelInfo>();
        public float BuildSeconds;
    }

    /// <summary>
    /// Generic builder for the elemental isles: terrain per landmass (polar grid), rocky undersides, plateau
    /// cliff walls with ramps, paths, the arrival plaza with its return portal, bridges, the boss arena,
    /// barriers, gather nodes and the safety boundary. The isle's <see cref="IsleKit"/> colours the ground and
    /// adds its own props and landmarks. Everything is parented under one root at the isle origin.
    /// </summary>
    public static class IsleBuilder
    {
        public const int BarrierLayer = 14;

        public static IsleBuildResult Build(IsleDef def, Transform parent, bool mobile)
        {
            float t0 = Time.realtimeSinceStartup;
            var shape = new IsleShape(def);
            ZoneRegistry.Register(shape);
            var root = new GameObject("Isle_" + def.id);
            root.transform.SetParent(parent, false);
            root.transform.position = shape.Origin;
            var kit = IsleKit.For(def);
            var ctx = new IsleBuildContext { Def = def, Shape = shape, Root = root.transform, Rng = new Rng(def.seed * 7919 + 17), Kit = kit, Mobile = mobile };
            var result = new IsleBuildResult { Def = def, Shape = shape, Kit = kit, Root = root };

            ReserveLayout(ctx, def);
            foreach (var land in shape.Lands)
            {
                BuildTerrain(ctx, land);
                BuildUnderside(ctx, land);
            }
            foreach (var pl in shape.Plateaus) BuildPlateauWall(ctx, pl);
            BuildPaths(ctx);
            BuildBridges(ctx);
            BuildArrival(ctx, result);
            BuildArena(ctx, result);
            BuildBarriers(ctx, result);
            // Gather nodes claim their spots before trees and rocks fill the isle.
            BuildGatherables(ctx, result);
            kit.Landmarks(ctx);
            kit.Populate(ctx);
            BuildGrass(ctx);
            kit.Ambience(ctx);
            BuildBoundary(ctx);

            foreach (var p in def.points)
            {
                Vector3 w = shape.OnGroundLocal(p.x, p.z);
                result.Points[p.id] = w;
                if (!string.IsNullOrEmpty(p.label))
                    result.Labels.Add(new WorldLabelInfo { Id = p.id, Text = p.label, Icon = p.icon, Position = w + Vector3.up * 4f });
            }
            foreach (var a in def.areas) result.Points[a.id] = shape.OnGroundLocal(a.x, a.z);
            result.BuildSeconds = Time.realtimeSinceStartup - t0;
            return result;
        }

        public static void Destroy(IsleBuildResult r)
        {
            if (r == null) return;
            ZoneRegistry.Unregister(r.Shape);
            if (r.Root != null) Object.Destroy(r.Root);
        }

        static Vector2 L(float x, float z) => new Vector2(x, z);

        static void ReserveLayout(IsleBuildContext ctx, IsleDef def)
        {
            if (def.arrival != null) ctx.Reserve(L(def.arrival.x, def.arrival.z), 10f);
            if (def.boss != null && !string.IsNullOrEmpty(def.boss.enemy)) ctx.Reserve(L(def.boss.x, def.boss.z), def.boss.arenaRadius + 2.5f);
            foreach (var f in def.flats) ctx.Reserve(L(f.x, f.z), f.r);
            foreach (var n in def.npcs) ctx.Reserve(L(n.x, n.z), 2.5f);
            foreach (var p in def.points) ctx.Reserve(L(p.x, p.z), 2.5f);
            foreach (var path in def.paths)
                for (int i = 0; i + 3 < path.points.Length; i += 2)
                    ctx.ReserveCorridor(L(path.points[i], path.points[i + 1]), L(path.points[i + 2], path.points[i + 3]), path.width * 0.5f + 0.6f);
            foreach (var a in def.areas)
                foreach (var b in a.barriers) ctx.Reserve(L(b.x, b.z), b.width * 0.5f + 1.5f);
            foreach (var b in def.bridges)
                ctx.ReserveCorridor(L(b.x0, b.z0), L(b.x1, b.z1), b.width * 0.5f + 0.8f);
        }

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, bool shadows, bool receive = true)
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

        static void BuildTerrain(IsleBuildContext ctx, IsleShape.Land land)
        {
            var shape = ctx.Shape;
            int rings = Mathf.Clamp(Mathf.RoundToInt(land.MaxR / (ctx.Mobile ? 1.6f : 0.85f)), 30, 110);
            int segs = ctx.Mobile ? 160 : 300;
            var mb = new MeshBuilder();
            var idx = new int[rings + 1, segs];
            int center = -1;
            for (int r = 0; r <= rings; r++)
            {
                float t = Mathf.Pow(r / (float)rings, 0.85f);
                for (int s = 0; s < segs; s++)
                {
                    if (r == 0 && s > 0) { idx[r, s] = center; continue; }
                    float th = s / (float)segs * Mathf.PI * 2f;
                    float R = land.R(th);
                    Vector2 p = land.C + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * R * t;
                    float y = shape.LocalHeight(p);
                    const float e = 0.6f;
                    float dx = shape.LocalHeight(p + new Vector2(e, 0)) - shape.LocalHeight(p - new Vector2(e, 0));
                    float dz = shape.LocalHeight(p + new Vector2(0, e)) - shape.LocalHeight(p - new Vector2(0, e));
                    float slope = Mathf.Clamp01(new Vector2(dx, dz).magnitude / (2f * e) / 1.6f);
                    float rim = R * (1f - t);
                    Color c = ctx.Kit.Ground(ctx, p, y, shape.LevelAt(p), slope, rim);
                    int vi = mb.AddVertex(new Vector3(p.x, y, p.y), Vector3.up, c, p);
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
            var mesh = mb.ToMesh("IsleTerrain_" + land.Data.id, true);
            var go = MeshObject("Terrain", ctx.Root, mesh, ctx.Kit.GroundMaterial(ctx), false, true);
            go.layer = IslandBuilder.GroundLayer;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static void BuildUnderside(IsleBuildContext ctx, IsleShape.Land land)
        {
            var shape = ctx.Shape;
            float depth = Mathf.Max(12f, land.Data.depth);
            float[] ringK = { 0f, 0.012f, 0.04f, 0.11f, 0.22f, 0.36f, 0.52f, 0.68f, 0.84f, 0.97f };
            float[] ringR = { 1.0f, 1.012f, 1.0f, 0.97f, 0.9f, 0.78f, 0.6f, 0.42f, 0.24f, 0.08f };
            Color lip = ctx.Kit.CliffLip(ctx);
            var strata = ctx.Kit.Strata(ctx);
            int seg = ctx.Mobile ? 120 : 220;
            var mb = new MeshBuilder();
            var idx = new int[ringK.Length, seg];
            for (int k = 0; k < ringK.Length; k++)
            for (int s = 0; s < seg; s++)
            {
                float th = s / (float)seg * Mathf.PI * 2f;
                float R = land.R(th);
                float n = Noise.Fbm2(th * 3.1f + k * 0.7f, k * 0.9f + ctx.Def.seed, 3, 21f) - 0.5f;
                float r = R * ringR[k] + (k > 1 ? n * 2.4f * (1f + k * 0.15f) : 0f);
                Vector2 edge = land.C + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * R;
                float top = shape.LocalHeight(edge);
                float y = (k == 0 ? top : Mathf.Lerp(top, land.Data.baseHeight, Mathf.Clamp01(k * 0.3f)) - ringK[k] * depth) + (k > 1 ? n * 1.2f : 0f);
                Color c = k == 0 ? lip : k == 1 ? lip.Darken(0.15f) : strata[(k + Mathf.FloorToInt((n + 0.5f) * 2f)) % strata.Length];
                Vector2 p = land.C + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * r;
                idx[k, s] = mb.AddVertex(new Vector3(p.x, y, p.y), new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th)), c, Vector2.zero);
            }
            for (int k = 0; k < ringK.Length - 1; k++)
            for (int s = 0; s < seg; s++)
            {
                int s1 = (s + 1) % seg;
                int a = idx[k, s], b = idx[k, s1], c = idx[k + 1, s], d = idx[k + 1, s1];
                mb.AddTriangle(a, b, d);
                mb.AddTriangle(a, d, c);
            }
            int tip = mb.AddVertex(new Vector3(land.C.x + 2f, land.Data.baseHeight - depth * 1.12f, land.C.y - 1f), Vector3.down, strata[strata.Length - 1].Darken(0.2f), Vector2.zero);
            int last = ringK.Length - 1;
            for (int s = 0; s < seg; s++) mb.AddTriangle(idx[last, s], idx[last, (s + 1) % seg], tip);
            mb.FlatShade();
            var go = MeshObject("Underside", ctx.Root, mb.ToMesh("IsleUnderside"), ctx.Kit.CliffMaterial(ctx), true, true);
            go.layer = IslandBuilder.ObstacleLayer;
        }

        /// <summary>Rocky wall with a rounded lip around a plateau; open where ramps climb it.</summary>
        static void BuildPlateauWall(IsleBuildContext ctx, IsleShape.Plateau pl)
        {
            var shape = ctx.Shape;
            float R0 = pl.Data.radius;
            int n = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * R0 / 1.15f), 24, 260);
            var strata = ctx.Kit.Strata(ctx);
            var mb = new MeshBuilder();
            var rng = new Rng(pl.Data.seed + 3);
            const int prof = 6;
            int[] prev = null;
            bool prevOpen = true;
            int[] first = null;
            bool firstOpen = true;
            for (int i = 0; i <= n; i++)
            {
                float th = (i % n) / (float)n * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(th), Mathf.Sin(th));
                float R = pl.R(th);
                Vector2 edge = pl.C + dir * R;
                bool open = shape.NearRamp(edge, 0.9f) || shape.NearRamp(pl.C + dir * (R - pl.Data.cliff), 0.9f);
                if (i == n) { if (first != null && prev != null && !open && !prevOpen && !firstOpen) Stitch(mb, prev, first); break; }
                float hTop = shape.LocalHeight(pl.C + dir * (R - pl.Data.cliff - 0.4f));
                float hLow = shape.LocalHeight(pl.C + dir * (R + 0.9f));
                if (hTop - hLow < 0.6f) open = true;      // nothing to hide here (plateau merges with higher ground)
                float jit = (Noise.Fbm2(th * 9f, pl.Data.seed, 2, 3f) - 0.5f) * 0.7f;
                float[] rad = { R + 0.55f + jit, R + 0.4f + jit * 0.8f, R + 0.18f + jit * 0.6f, R - 0.1f + jit * 0.3f, R - pl.Data.cliff * 0.55f, R - pl.Data.cliff - 0.25f };
                float[] hgt = { hLow - 0.7f, Mathf.Lerp(hLow, hTop, 0.32f), Mathf.Lerp(hLow, hTop, 0.68f), hTop - 0.18f, hTop + 0.06f, hTop + 0.02f };
                var ring = new int[prof];
                for (int k = 0; k < prof; k++)
                {
                    Vector2 p = pl.C + dir * rad[k];
                    Color c = k >= 4 ? ctx.Kit.CliffLip(ctx) : strata[(k + i / 3 + rng.Range(0, 2)) % strata.Length];
                    ring[k] = mb.AddVertex(new Vector3(p.x, hgt[k], p.y), new Vector3(dir.x, 0, dir.y), c, Vector2.zero);
                }
                if (prev != null && !open && !prevOpen) Stitch(mb, prev, ring);
                if (first == null) { first = ring; firstOpen = open; }
                prev = ring;
                prevOpen = open;
            }
            if (mb.VertexCount == 0) return;
            mb.FlatShade();
            MeshObject("PlateauWall_" + pl.Data.id, ctx.Root, mb.ToMesh("PlateauWall"), ctx.Kit.CliffMaterial(ctx), true, true);
        }

        static void Stitch(MeshBuilder mb, int[] a, int[] b)
        {
            for (int k = 0; k < a.Length - 1; k++)
            {
                mb.AddTriangle(a[k], a[k + 1], b[k + 1]);
                mb.AddTriangle(a[k], b[k + 1], b[k]);
            }
        }

        // ------------------------------------------------------------------ paths & bridges

        static List<Vector2> Smooth(List<Vector2> path, int sub)
        {
            var list = new List<Vector2>();
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 p0 = path[Mathf.Max(0, i - 1)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(path.Count - 1, i + 2)];
                for (int k = 0; k < sub; k++)
                {
                    float t = k / (float)sub;
                    float t2 = t * t, t3 = t2 * t;
                    list.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            list.Add(path[path.Count - 1]);
            return list;
        }

        static void BuildPaths(IsleBuildContext ctx)
        {
            if (ctx.Def.paths.Length == 0) return;
            var shape = ctx.Shape;
            var mb = new MeshBuilder();
            Color center = ctx.Kit.PathCenter(ctx), edge = ctx.Kit.PathEdge(ctx);
            foreach (var path in ctx.Def.paths)
            {
                var raw = new List<Vector2>();
                for (int i = 0; i + 1 < path.points.Length; i += 2) raw.Add(L(path.points[i], path.points[i + 1]));
                if (raw.Count < 2) continue;
                var pts = Smooth(raw, 8);
                int pl = -1, pc = -1, pr = -1;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector2 dir = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                    float w = path.width * (0.92f + 0.16f * Noise.Fbm2(pts[i].x * 0.2f, pts[i].y * 0.2f, 2, 4f));
                    Vector2 side = new Vector2(-dir.y, dir.x) * w * 0.5f;
                    Vector2 l = pts[i] + side, r = pts[i] - side;
                    int il = mb.AddVertex(new Vector3(l.x, shape.LocalHeight(l) + 0.03f, l.y), Vector3.up, edge, Vector2.zero);
                    int ic = mb.AddVertex(new Vector3(pts[i].x, shape.LocalHeight(pts[i]) + 0.04f, pts[i].y), Vector3.up, center, Vector2.zero);
                    int ir = mb.AddVertex(new Vector3(r.x, shape.LocalHeight(r) + 0.03f, r.y), Vector3.up, edge, Vector2.zero);
                    if (i > 0)
                    {
                        mb.AddTriangle(pl, il, ic); mb.AddTriangle(pl, ic, pc);
                        mb.AddTriangle(pc, ic, ir); mb.AddTriangle(pc, ir, pr);
                    }
                    pl = il; pc = ic; pr = ir;
                }
            }
            var mat = MaterialLibrary.Toon("isle_path_" + ctx.Def.id, new MaterialLibrary.ToonOptions { Color = Color.white, Texture = TextureFactory.GroundDetail(), WorldUV = 0.2f, Outline = 0f, RampSmooth = 0.12f, Shade = new Color(0.66f, 0.68f, 0.8f) });
            MeshObject("Paths", ctx.Root, mb.ToMesh("IslePaths"), mat, false, true);
        }

        static void BuildBridges(IsleBuildContext ctx)
        {
            var shape = ctx.Shape;
            foreach (var b in shape.Bridges)
            {
                var root = new GameObject("Bridge").transform;
                root.SetParent(ctx.Root, false);
                Vector2 ab = b.B - b.A;
                float len = ab.magnitude;
                Vector2 dir = ab / len;
                Vector2 side = new Vector2(-dir.y, dir.x);
                var mb = new MeshBuilder();
                int planks = Mathf.CeilToInt(len / 0.5f);
                Color wood = b.Style == "stone" ? ColorUtil.Hex("#CFC4B0") : ColorUtil.Hex("#9A6B42");
                Color woodDark = b.Style == "stone" ? ColorUtil.Hex("#A89C86") : ColorUtil.Hex("#7A5234");
                for (int i = 0; i < planks; i++)
                {
                    float t = (i + 0.5f) / planks;
                    Vector2 p = b.A + ab * t;
                    float sag = IsleShape.BridgeSag(b, t);
                    float y = Mathf.Lerp(b.HA, b.HB, t) + 0.05f - sag;
                    mb.Matrix = Matrix4x4.TRS(new Vector3(p.x, y, p.y), Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)), Vector3.one);
                    mb.Box(Vector3.zero, new Vector3(b.Width, 0.14f, 0.44f), i % 3 == 0 ? woodDark : wood);
                    mb.ResetMatrix();
                }
                // Rope / stone rails with posts.
                for (int s = -1; s <= 1; s += 2)
                {
                    var rail = new List<Vector3>(); var radii = new List<float>();
                    for (int i = 0; i <= 16; i++)
                    {
                        float t = i / 16f;
                        Vector2 p = b.A + ab * t + side * (b.Width * 0.5f + 0.05f) * s;
                        float sag = IsleShape.BridgeSag(b, t);
                        rail.Add(new Vector3(p.x, Mathf.Lerp(b.HA, b.HB, t) + 0.95f - sag * 1.2f, p.y));
                        radii.Add(b.Style == "stone" ? 0.12f : 0.045f);
                    }
                    mb.Tube(rail, radii, 5, (t, a) => woodDark, false, false);
                    for (int i = 0; i <= 4; i++)
                    {
                        float t = i / 4f;
                        Vector2 p = b.A + ab * t + side * (b.Width * 0.5f + 0.05f) * s;
                        float sag = IsleShape.BridgeSag(b, t);
                        float y = Mathf.Lerp(b.HA, b.HB, t) - sag;
                        mb.Box(new Vector3(p.x, y + 0.5f, p.y), new Vector3(0.16f, 1.1f, 0.16f), woodDark);
                    }
                }
                var mat = MaterialLibrary.Toon("bridge_wood", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0.6f, Paint = 0.7f, Shade = new Color(0.66f, 0.68f, 0.8f), Grime = 0.3f });
                MeshObject("Deck", root, mb.ToMesh("BridgeDeck"), mat, true, true);
                // Walkable deck collider (ground layer), in segments that follow the sag of the planks, and side
                // rails (boundary).
                Vector2 mid = (b.A + b.B) * 0.5f;
                float slope = Mathf.Atan2(b.HB - b.HA, len) * Mathf.Rad2Deg;
                int pieces = Mathf.Max(4, Mathf.CeilToInt(len / 2.5f));
                for (int i = 0; i < pieces; i++)
                {
                    float t0 = i / (float)pieces, t1 = (i + 1f) / pieces;
                    float y0 = Mathf.Lerp(b.HA, b.HB, t0) - IsleShape.BridgeSag(b, t0), y1 = Mathf.Lerp(b.HA, b.HB, t1) - IsleShape.BridgeSag(b, t1);
                    float segLen = len / pieces;
                    float extra = (i == 0 ? 0.75f : 0.1f) + (i == pieces - 1 ? 0.75f : 0.1f);
                    float shift = (i == pieces - 1 ? 0.75f : 0.1f) - (i == 0 ? 0.75f : 0.1f);
                    Vector2 c = b.A + ab * ((t0 + t1) * 0.5f) + dir * (shift * 0.5f);
                    float pieceSlope = Mathf.Atan2(y1 - y0, segLen) * Mathf.Rad2Deg;
                    var piece = new GameObject("DeckCollider");
                    piece.transform.SetParent(root, false);
                    piece.transform.localPosition = new Vector3(c.x, (y0 + y1) * 0.5f - 0.05f + (y1 - y0) / segLen * shift * 0.5f, c.y);
                    piece.transform.localRotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)) * Quaternion.Euler(-pieceSlope, 0, 0);
                    var bc = piece.AddComponent<BoxCollider>();
                    bc.size = new Vector3(b.Width, 0.2f, segLen + extra);
                    piece.layer = IslandBuilder.GroundLayer;
                }
                Vector3 deckMid = new Vector3(mid.x, (b.HA + b.HB) * 0.5f - 0.05f, mid.y);
                Quaternion deckRot = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)) * Quaternion.Euler(-slope, 0, 0);
                for (int s = -1; s <= 1; s += 2)
                {
                    var wall = new GameObject("Rail");
                    wall.transform.SetParent(root, false);
                    wall.transform.localPosition = deckMid + new Vector3(side.x, 0, side.y) * (b.Width * 0.5f + 0.2f) * s + Vector3.up * 1f;
                    wall.transform.localRotation = deckRot;
                    var wc = wall.AddComponent<BoxCollider>();
                    wc.size = new Vector3(0.3f, 2.2f, len);
                    wall.layer = IslandBuilder.BoundaryLayer;
                }
            }
        }

        // ------------------------------------------------------------------ arrival, arena, barriers

        static void Plaza(IsleBuildContext ctx, Vector2 c, float radius, string name)
        {
            var shape = ctx.Shape;
            var mb = new MeshBuilder();
            int rings = 7, segs = 64;
            Color stone = ctx.Kit.PlazaStone(ctx);
            int c0 = mb.AddVertex(new Vector3(c.x, shape.LocalHeight(c) + 0.05f, c.y), Vector3.up, stone, Vector2.zero);
            var idx = new int[rings + 1, segs];
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float rad = radius * r / rings;
                float th = s / (float)segs * Mathf.PI * 2f;
                Vector2 p = c + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * rad;
                Color col = r == rings - 1 ? stone.Darken(0.12f) : stone;
                idx[r, s] = mb.AddVertex(new Vector3(p.x, shape.LocalHeight(p) + 0.05f, p.y), Vector3.up, col, Vector2.zero);
            }
            for (int s = 0; s < segs; s++) mb.AddTriangle(c0, idx[1, (s + 1) % segs], idx[1, s]);
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                mb.AddTriangle(idx[r, s], idx[r, s1], idx[r + 1, s1]);
                mb.AddTriangle(idx[r, s], idx[r + 1, s1], idx[r + 1, s]);
            }
            var mat = MaterialLibrary.Toon("isle_plaza_" + ctx.Def.id, new MaterialLibrary.ToonOptions
            {
                Color = Color.white, Texture = TextureFactory.Cobblestone(), WorldUV = 0.24f, Outline = 0f, Shade = new Color(0.66f, 0.68f, 0.8f), RampSmooth = 0.1f, Paint = 0.7f
            });
            MeshObject(name, ctx.Root, mb.ToMesh(name), mat, false, true);
        }

        static void BuildArrival(IsleBuildContext ctx, IsleBuildResult result)
        {
            var def = ctx.Def;
            var a = def.arrival ?? new IslePoint();
            Vector2 c = L(a.x, a.z);
            Plaza(ctx, c, 7.2f, "ArrivalPlaza");
            Quaternion face = Quaternion.Euler(0, a.yaw, 0);
            Vector3 fwd = face * Vector3.forward, right = face * Vector3.right;
            result.Arrival = ctx.Shape.OnGroundLocal(a.x, a.z);
            result.ArrivalYaw = a.yaw;
            // The return portal stands on the west side of the plaza, facing its centre, so the first view of
            // the isle is open and the portal is still in sight.
            Vector3 side = -right * 5.4f + fwd * 0.6f;
            Vector3 portalPos = ctx.Shape.OnGroundLocal(a.x + side.x, a.z + side.z);
            var el = GameData.Element(def.Element);
            Color glow = el != null ? el.Glow : Color.cyan;
            result.ReturnPortal = PortalFactory.Arch(ctx.Root, portalPos, a.yaw + 90f, glow, "ReturnPortal");
            result.Points["arrival"] = result.Arrival;
            result.Points["return_portal"] = portalPos;
            result.Labels.Add(new WorldLabelInfo { Id = "return_portal", Text = "Portal to Mother Island", Icon = "map", Position = portalPos + Vector3.up * 5.4f });
        }

        static void BuildArena(IsleBuildContext ctx, IsleBuildResult result)
        {
            var b = ctx.Def.boss;
            if (b == null || string.IsNullOrEmpty(b.enemy)) return;
            Vector2 c = L(b.x, b.z);
            result.BossPosition = ctx.Shape.OnGroundLocal(b.x, b.z);
            result.Points["boss_arena"] = result.BossPosition;
            // Worn stone ring marking the arena edge.
            var shape = ctx.Shape;
            var mb = new MeshBuilder();
            Color stone = ctx.Kit.PlazaStone(ctx).Darken(0.08f);
            int segs = 72;
            int[] inner = new int[segs], outer = new int[segs];
            for (int s = 0; s < segs; s++)
            {
                float th = s / (float)segs * Mathf.PI * 2f;
                Vector2 d = new Vector2(Mathf.Cos(th), Mathf.Sin(th));
                Vector2 pi = c + d * (b.arenaRadius - 0.6f), po = c + d * (b.arenaRadius + 0.6f);
                inner[s] = mb.AddVertex(new Vector3(pi.x, shape.LocalHeight(pi) + 0.06f, pi.y), Vector3.up, stone, Vector2.zero);
                outer[s] = mb.AddVertex(new Vector3(po.x, shape.LocalHeight(po) + 0.06f, po.y), Vector3.up, stone.Darken(0.1f), Vector2.zero);
            }
            for (int s = 0; s < segs; s++)
            {
                int s1 = (s + 1) % segs;
                mb.AddTriangle(inner[s], outer[s1], outer[s]);
                mb.AddTriangle(inner[s], inner[s1], outer[s1]);
            }
            var mat = MaterialLibrary.Toon("isle_plaza_" + ctx.Def.id, default);
            MeshObject("ArenaRing", ctx.Root, mb.ToMesh("ArenaRing"), mat, false, true);
            ctx.Kit.ArenaDecor(ctx, result.BossPosition, b.arenaRadius);
        }

        static void BuildBarriers(IsleBuildContext ctx, IsleBuildResult result)
        {
            foreach (var area in ctx.Def.areas)
            {
                if (area.unlock == null || (string.IsNullOrEmpty(area.unlock.quest) && string.IsNullOrEmpty(area.unlock.rank))) continue;
                foreach (var b in area.barriers)
                {
                    var go = new GameObject("Barrier_" + area.id);
                    go.transform.SetParent(ctx.Root, false);
                    go.transform.localPosition = new Vector3(b.x, ctx.Shape.LocalHeight(L(b.x, b.z)), b.z);
                    go.transform.localRotation = Quaternion.Euler(0, b.yaw, 0);
                    var col = go.AddComponent<BoxCollider>();
                    col.size = new Vector3(b.width, 4f, 1.2f);
                    col.center = new Vector3(0, 2f, 0);
                    go.layer = BarrierLayer;
                    var obs = go.AddComponent<NavMeshObstacle>();
                    obs.shape = NavMeshObstacleShape.Box;
                    obs.size = new Vector3(b.width, 4f, 1.6f);
                    obs.center = new Vector3(0, 2f, 0);
                    obs.carving = true;
                    obs.carveOnlyStationary = false;
                    ctx.Kit.BarrierVisual(ctx, b, go.transform);
                    result.Barriers.Add(new IsleBarrierInstance { AreaId = area.id, Area = area, Root = go, Position = go.transform.position });
                }
            }
        }

        // ------------------------------------------------------------------ grass, boundary, gatherables

        static void BuildGrass(IsleBuildContext ctx)
        {
            var colors = ctx.Kit.GrassColors(ctx);
            if (!colors.HasValue) return;
            var shape = ctx.Shape;
            var bounds = shape.LocalBounds();
            float area = 0f;
            foreach (var l in shape.Lands) area += Mathf.PI * l.MaxR * l.MaxR * 0.75f;
            int tufts = Mathf.RoundToInt(area * (ctx.Mobile ? 0.35f : 1.25f) * ctx.Kit.GrassDensity);
            tufts = Mathf.Min(tufts, ctx.Mobile ? 6000 : 26000);
            const float chunk = 30f;
            int gx = Mathf.Max(1, Mathf.CeilToInt((bounds.z - bounds.x) / chunk)), gz = Mathf.Max(1, Mathf.CeilToInt((bounds.w - bounds.y) / chunk));
            var chunks = new MeshBuilder[gx * gz];
            var rng = new Rng(ctx.Def.seed * 31 + 5);
            Color gBase = colors.Value.baseCol, gTip = colors.Value.tip;
            for (int i = 0; i < tufts; i++)
            {
                Vector2 p = new Vector2(rng.Range(bounds.x, bounds.z), rng.Range(bounds.y, bounds.w));
                if (!shape.InsideLand(p, 0.5f) || ctx.IsReserved(p, -0.4f)) continue;
                int cx = Mathf.Clamp(Mathf.FloorToInt((p.x - bounds.x) / chunk), 0, gx - 1);
                int cz = Mathf.Clamp(Mathf.FloorToInt((p.y - bounds.y) / chunk), 0, gz - 1);
                int ci = cz * gx + cx;
                var mb = chunks[ci] ?? (chunks[ci] = new MeshBuilder());
                Vector3 pos = new Vector3(p.x, shape.LocalHeight(p), p.y);
                if (rng.Chance(0.1f))
                {
                    Color fc = PropFactory.FlowerColors[Mathf.Abs(Mathf.FloorToInt(Noise.Fbm2(p.x * 0.08f, p.y * 0.08f, 2, 3f) * 17f)) % PropFactory.FlowerColors.Length];
                    PropFactory.AddFlower(mb, pos, rng, fc, rng.Range(0.9f, 1.4f));
                }
                else PropFactory.AddGrassTuft(mb, pos, rng, rng.Vary(gBase, 0.04f), rng.Vary(gTip, 0.05f), rng.Range(0.85f, 1.45f));
            }
            var grassMat = MaterialLibrary.Toon("grass", new MaterialLibrary.ToonOptions { Color = Color.white, Outline = 0f, Wind = 1f, RampSmooth = 0.2f, Shade = new Color(0.7f, 0.78f, 0.82f), Paint = 0.7f, Translucency = 0.25f });
            for (int i = 0; i < chunks.Length; i++)
                if (chunks[i] != null && chunks[i].VertexCount > 0) MeshObject("Grass" + i, ctx.Root, chunks[i].ToMesh("IsleGrass" + i), grassMat, false, true);
        }

        static void BuildBoundary(IsleBuildContext ctx)
        {
            var shape = ctx.Shape;
            var root = new GameObject("Boundary").transform;
            root.SetParent(ctx.Root, false);
            foreach (var land in shape.Lands)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * land.MaxR / 1.6f), 60, 320);
                for (int i = 0; i < n; i++)
                {
                    float th0 = i / (float)n * Mathf.PI * 2f, th1 = (i + 1) / (float)n * Mathf.PI * 2f;
                    Vector2 a = land.C + new Vector2(Mathf.Cos(th0), Mathf.Sin(th0)) * (land.R(th0) - 0.9f);
                    Vector2 b = land.C + new Vector2(Mathf.Cos(th1), Mathf.Sin(th1)) * (land.R(th1) - 0.9f);
                    Vector2 m = (a + b) * 0.5f;
                    bool bridgeMouth = false;
                    foreach (var br in shape.Bridges)
                    {
                        Vector2 ab = br.B - br.A;
                        float t = Mathf.Clamp01(Vector2.Dot(m - br.A, ab) / ab.sqrMagnitude);
                        if ((br.A + ab * t - m).magnitude < br.Width * 0.5f + 1.2f) bridgeMouth = true;
                    }
                    if (bridgeMouth) continue;
                    var go = new GameObject("Wall");
                    go.transform.SetParent(root, false);
                    go.transform.localPosition = new Vector3(m.x, shape.LocalHeight(m), m.y);
                    go.transform.localRotation = Quaternion.LookRotation(new Vector3(b.x - a.x, 0, b.y - a.y));
                    var bc = go.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.6f, 6f, (b - a).magnitude + 0.3f);
                    bc.center = new Vector3(0, 2.5f, 0);
                    go.layer = IslandBuilder.BoundaryLayer;
                }
            }
        }

        static void BuildGatherables(IsleBuildContext ctx, IsleBuildResult result)
        {
            var parent = new GameObject("Gatherables").transform;
            parent.SetParent(ctx.Root, false);
            foreach (var g in ctx.Def.gather)
            {
                Vector2 c; float r;
                var area = string.IsNullOrEmpty(g.area) ? null : ctx.Def.Area(g.area);
                if (area != null) { c = L(area.x, area.z); r = area.radius * 0.85f; }
                else { c = L(g.x, g.z); r = g.radius > 0f ? g.radius : 6f; }
                for (int i = 0; i < g.count; i++)
                {
                    if (!ctx.TryRandomPoint(3f, out var p, 2.6f, c, r)) continue;
                    var node = GatherableNode.Create(parent, g.item, ctx.Shape.OnGroundLocal(p.x, p.y), ctx.Rng.Range(0f, 360f));
                    result.Gatherables.Add(node);
                }
            }
        }
    }
}
