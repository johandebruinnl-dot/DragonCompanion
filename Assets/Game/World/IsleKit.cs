using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Marks a biome kit class; the id matches an isle's "kit" (or its element name).</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class IsleKitAttribute : Attribute
    {
        public readonly string Id;
        public IsleKitAttribute(string id) { Id = id; }
    }

    /// <summary>
    /// Look and props of one elemental isle. <see cref="IsleBuilder"/> lays the terrain, cliffs, paths, plazas,
    /// portals, barriers and gather nodes; the kit colours the ground and fills the isle with its own trees,
    /// crystals, lava rocks, gears… Kits live in World/Isles/&lt;Element&gt;Kit.cs and are found by attribute,
    /// so isles can be built in parallel without a shared registry. Every override is optional.
    /// </summary>
    public abstract class IsleKit
    {
        // ---------------------------------------------------------------- palette

        /// <summary>Ground vertex colour. level = 0 base ground, 1.. plateau; slope 0 flat .. 1 vertical.</summary>
        public virtual Color Ground(IsleBuildContext ctx, Vector2 local, float height, int level, float slope, float rim)
        {
            var el = GameData.Element(ctx.Def.Element);
            Color a = el != null ? el.Secondary : ColorUtil.Hex("#6FA34A");
            Color b = el != null ? el.Primary : ColorUtil.Hex("#4A8A38");
            float n = Noise.Fbm2(local.x * 0.08f, local.y * 0.08f, 3, 5f);
            Color c = Color.Lerp(a, b, MathUtil.Smooth(0.3f, 0.7f, n));
            c = Color.Lerp(c, c.Lighten(0.12f), level * 0.15f);
            return Color.Lerp(c, CliffLip(ctx), slope * 0.7f);
        }

        public virtual Color CliffLip(IsleBuildContext ctx) => ColorUtil.Hex("#4E8F35");
        public virtual Color[] Strata(IsleBuildContext ctx) => new[]
        {
            ColorUtil.Hex("#B89E7C"), ColorUtil.Hex("#9F8769"), ColorUtil.Hex("#C7AE8A"), ColorUtil.Hex("#8E775E"), ColorUtil.Hex("#A68D6E"), ColorUtil.Hex("#7C6852")
        };
        /// <summary>Rock used for undersides and plateau walls (triplanar painted rock).</summary>
        public virtual Material CliffMaterial(IsleBuildContext ctx) => MaterialLibrary.RockMat("isle_cliff_" + ctx.Def.id, 0.09f, 0.45f, 1.1f);
        public virtual Material GroundMaterial(IsleBuildContext ctx) => MaterialLibrary.Toon("isle_ground_" + ctx.Def.id, new MaterialLibrary.ToonOptions
        {
            Color = Color.white, Texture = TextureFactory.GroundDetail(), WorldUV = 0.085f, Outline = 0f,
            Shade = new Color(0.62f, 0.72f, 0.8f), RampSmooth = 0.12f, Rim = new Color(1, 1, 1, 0f), Paint = 1.1f
        });
        public virtual Color PathCenter(IsleBuildContext ctx) => ColorUtil.Hex("#D6B47E");
        public virtual Color PathEdge(IsleBuildContext ctx) => ColorUtil.Hex("#A99A5E");
        public virtual Color PlazaStone(IsleBuildContext ctx) => ColorUtil.Hex("#E8DFCF");

        /// <summary>Grass tufts: base and tip colours, or null for no grass (lava, snow, metal…).</summary>
        public virtual (Color baseCol, Color tip)? GrassColors(IsleBuildContext ctx) => (ColorUtil.Hex("#4A8A33"), ColorUtil.Hex("#AEE06C"));
        public virtual float GrassDensity => 1f;

        // ---------------------------------------------------------------- content

        /// <summary>Trees, rocks, crystals and other scatter. Use ctx helpers so plazas, paths and arenas stay clear.</summary>
        public virtual void Populate(IsleBuildContext ctx)
        {
            var rocks = new[] { PropFactory.Rock(0, ColorUtil.Hex("#B8AD9C"), true), PropFactory.Rock(1, ColorUtil.Hex("#A89E8E"), false) };
            var mat = MaterialLibrary.RockMat("rock", 0.55f, 0.65f);
            for (int i = 0; i < 60; i++)
            {
                if (!ctx.TryRandomPoint(1.5f, out var p)) continue;
                ctx.Prop("Rock", rocks[ctx.Rng.Range(0, rocks.Length)], mat, p, ctx.Rng.Range(0, 360f), ctx.Rng.Range(0.7f, 1.6f), 0.45f);
            }
        }

        /// <summary>Big set pieces (a giant tree, a volcano cone, a clock tower…).</summary>
        public virtual void Landmarks(IsleBuildContext ctx) { }

        /// <summary>Particles and light shafts (fireflies, embers, snowfall, motes).</summary>
        public virtual void Ambience(IsleBuildContext ctx)
        {
            VfxFactory.Motes(ctx.Root, ctx.World(0, 0) + Vector3.up * 2f, 50f, 90);
        }

        /// <summary>Visual for an unlock barrier (the builder adds collider + NavMesh carving).</summary>
        public virtual void BarrierVisual(IsleBuildContext ctx, IsleBarrier b, Transform parent)
        {
            var mb = new MeshBuilder();
            var rng = new Rng((int)(b.x * 13 + b.z * 7));
            int n = Mathf.Max(3, Mathf.RoundToInt(b.width / 0.9f));
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(-b.width * 0.5f, b.width * 0.5f, i / (float)(n - 1));
                mb.Ellipsoid(new Vector3(x, 0.8f, rng.Range(-0.3f, 0.3f)), new Vector3(0.6f, rng.Range(0.9f, 1.6f), 0.5f), 6, 8, _ => ColorUtil.Hex("#8E8678"));
            }
            mb.FlatShade();
            PropFactory.Spawn("Boulders", mb.ToMesh("BarrierBoulders"), MaterialLibrary.RockMat("rock", 0.55f, 0.65f), Vector3.zero, Quaternion.identity, Vector3.one, parent);
        }

        /// <summary>Decoration around the boss arena (standing stones, braziers…).</summary>
        public virtual void ArenaDecor(IsleBuildContext ctx, Vector3 center, float radius)
        {
            var mat = MaterialLibrary.RockMat("ruin_stone", 0.45f, 0.7f, 0.8f);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (radius + 1.2f);
                var mb = new MeshBuilder();
                mb.Box(new Vector3(0, 1.1f, 0), new Vector3(0.9f, 2.2f, 0.7f), ColorUtil.Hex("#C9BDA8"));
                mb.FlatShade();
                var go = PropFactory.Spawn("Monolith", mb.ToMesh("Monolith"), mat, ctx.ToLocal(ctx.Ground(p)), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), Vector3.one, ctx.Root);
                ctx.Collider(go, 0.5f, 2.2f);
            }
        }

        // ---------------------------------------------------------------- registry

        static Dictionary<string, Type> _kits;

        public static IsleKit For(IsleDef def)
        {
            if (_kits == null)
            {
                _kits = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
                foreach (var t in typeof(IsleKit).Assembly.GetTypes())
                {
                    if (t.IsAbstract || !typeof(IsleKit).IsAssignableFrom(t)) continue;
                    var attr = t.GetCustomAttribute<IsleKitAttribute>();
                    if (attr != null) _kits[attr.Id] = t;
                }
            }
            string id = string.IsNullOrEmpty(def.kit) ? def.element : def.kit;
            if (id != null && _kits.TryGetValue(id, out var type)) return (IsleKit)Activator.CreateInstance(type);
            return new GenericIsleKit();
        }
    }

    /// <summary>Fallback kit tinted by the isle's element colours.</summary>
    [UnityEngine.Scripting.Preserve]
    public class GenericIsleKit : IsleKit { }

    /// <summary>Shared state while an isle is being built: placement helpers that respect reserved space.</summary>
    public class IsleBuildContext
    {
        public IsleDef Def;
        public IsleShape Shape;
        public Transform Root;
        public Rng Rng;
        public IsleKit Kit;
        public bool Mobile;
        readonly List<Vector3> _reserved = new List<Vector3>();        // (x, radius, z) local
        readonly List<(Vector2 a, Vector2 b, float r)> _corridors = new List<(Vector2, Vector2, float)>();
        readonly List<Vector3> _placed = new List<Vector3>();          // (x, spacing, z) local

        public float Density => Def.size * (Mobile ? 0.55f : 1f);

        public Vector3 World(float lx, float lz) => Shape.LocalToWorld(lx, lz);
        public Vector3 Ground(Vector3 world) => Shape.OnGround(world);
        public Vector3 GroundLocal(float lx, float lz) => Shape.OnGroundLocal(lx, lz);
        /// <summary>World → position under the isle root (the root sits at the isle origin).</summary>
        public Vector3 ToLocal(Vector3 world) => world - Shape.Origin;

        public void Reserve(Vector2 local, float radius) => _reserved.Add(new Vector3(local.x, radius, local.y));
        public void ReserveCorridor(Vector2 a, Vector2 b, float halfWidth) => _corridors.Add((a, b, halfWidth));

        public bool IsReserved(Vector2 p, float margin)
        {
            foreach (var r in _reserved) if ((p - new Vector2(r.x, r.z)).magnitude < r.y + margin) return true;
            foreach (var c in _corridors)
            {
                Vector2 ab = c.b - c.a;
                float t = Mathf.Clamp01(Vector2.Dot(p - c.a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
                if ((c.a + ab * t - p).magnitude < c.r + margin) return true;
            }
            return Shape.NearRamp(p, margin + 0.6f) || Shape.CliffAt(p) > 0f;
        }

        public bool Free(Vector2 p, float spacing)
        {
            foreach (var q in _placed) if ((new Vector2(q.x, q.z) - p).magnitude < Mathf.Max(spacing, q.y)) return false;
            return true;
        }

        public void MarkPlaced(Vector2 p, float spacing) => _placed.Add(new Vector3(p.x, spacing, p.y));

        /// <summary>A random free local point on land (away from rims, plazas, paths, ramps and cliffs).</summary>
        public bool TryRandomPoint(float spacing, out Vector2 p, float rimMargin = 2.4f, Vector2? center = null, float radius = 0f)
        {
            for (int tries = 0; tries < 24; tries++)
            {
                if (center.HasValue) p = center.Value + Rng.InsideCircle() * radius;
                else
                {
                    var land = Shape.Lands[Rng.Range(0, Shape.Lands.Count)];
                    float th = Rng.Range(0f, Mathf.PI * 2f);
                    float R = land.R(th);
                    float r = R * Mathf.Sqrt(Rng.Range(0.02f, 1f));
                    p = land.C + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * r;
                }
                if (!Shape.InsideLand(p, rimMargin) || IsReserved(p, spacing * 0.5f) || !Free(p, spacing)) continue;
                MarkPlaced(p, spacing);
                return true;
            }
            p = Vector2.zero;
            return false;
        }

        /// <summary>Spawns a static prop at a local ground point; colliderRadius > 0 adds a trunk/rock collider.</summary>
        public GameObject Prop(string name, Mesh mesh, Material mat, Vector2 local, float yaw, float scale, float colliderRadius, float sink = 0.05f, bool foliage = false)
        {
            Vector3 pos = new Vector3(local.x, Shape.LocalHeight(local) - sink, local.y);
            var go = foliage
                ? PropFactory.SpawnFoliage(name, mesh, mat, pos, Quaternion.Euler(0, yaw, 0), Vector3.one * scale, Root)
                : PropFactory.Spawn(name, mesh, mat, pos, Quaternion.Euler(0, yaw, 0), Vector3.one * scale, Root);
            if (colliderRadius > 0f) Collider(go, colliderRadius / Mathf.Max(scale, 0.01f), 3f);
            return go;
        }

        public void Collider(GameObject go, float radius, float height)
        {
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = radius;
            col.height = height;
            col.center = new Vector3(0, height * 0.5f, 0);
            go.layer = IslandBuilder.ObstacleLayer;
        }

        /// <summary>Tree with trunk collider; fades when it hides a character.</summary>
        public GameObject Tree(Mesh mesh, Vector2 local, float yaw, float scale, float trunk = 0.35f, Material mat = null)
            => Prop("Tree", mesh, mat ?? MaterialLibrary.TreeMat, local, yaw, scale, trunk, 0.05f, true);
    }
}
