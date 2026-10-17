using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Height field and outline of an elemental isle built from its <see cref="IsleDef"/>: one or more floating
    /// landmasses (noisy union of lobes), raised plateaus ("height levels") with steep cliff bands, walkable
    /// ramps that cut through those cliffs, bridges between landmasses and flattened plazas. All lookups take
    /// world coordinates; the data is in local metres around <see cref="ZoneShape.Origin"/>.
    /// </summary>
    public class IsleShape : ZoneShape
    {
        const int Samples = 256;

        public readonly IsleDef Def;
        public readonly List<Land> Lands = new List<Land>();
        public readonly List<Plateau> Plateaus = new List<Plateau>();
        public readonly List<RampSeg> Ramps = new List<RampSeg>();
        public readonly List<BridgeSeg> Bridges = new List<BridgeSeg>();
        readonly List<(Vector2 c, float r, float h)> _flats = new List<(Vector2, float, float)>();
        /// <summary>Paved circles (local x, radius, local z) for stone footsteps.</summary>
        public readonly List<Vector3> StoneCircles = new List<Vector3>();
        readonly int _seed;
        bool _ready;

        public class Land
        {
            public IsleLandmass Data;
            public Vector2 C;
            public float[] Outline = new float[Samples];
            public float MaxR;
            public float R(float theta) => Sample(Outline, theta);
        }

        public class Plateau
        {
            public IsleTerrace Data;
            public Vector2 C;
            public float[] Outline = new float[Samples];
            public float R(float theta) => Sample(Outline, theta);
        }

        public class RampSeg { public Vector2 A, B; public float HA, HB, Width; }
        public class BridgeSeg { public Vector2 A, B; public float HA, HB, Width; public string Style; }

        public IsleShape(IsleDef def)
        {
            Def = def;
            Id = def.id;
            Origin = def.Origin;
            _seed = def.seed;
            float extent = 20f;
            foreach (var lm in def.landmasses)
            {
                var land = new Land { Data = lm, C = new Vector2(lm.x, lm.z) };
                BuildOutline(land.Outline, lm.lobes, lm.noise, def.seed * 7 + Lands.Count * 131, 6f);
                for (int i = 0; i < Samples; i++) land.MaxR = Mathf.Max(land.MaxR, land.Outline[i]);
                extent = Mathf.Max(extent, land.C.magnitude + land.MaxR);
                Lands.Add(land);
            }
            var sorted = new List<IsleTerrace>(def.terraces);
            sorted.Sort((a, b) => a.height.CompareTo(b.height));
            foreach (var t in sorted)
            {
                var pl = new Plateau { Data = t, C = new Vector2(t.x, t.z) };
                BuildOutline(pl.Outline, new[] { new IsleLobe { x = 0, z = 0, r = t.radius } }, t.noise, t.seed + def.seed * 13 + Plateaus.Count * 57, 2f);
                Plateaus.Add(pl);
            }
            BoundRadius = extent + 160f;

            foreach (var f in def.flats) _flats.Add((new Vector2(f.x, f.z), f.r, 0f));
            if (def.arrival != null) { _flats.Add((new Vector2(def.arrival.x, def.arrival.z), 8.5f, 0f)); StoneCircles.Add(new Vector3(def.arrival.x, 7.5f, def.arrival.z)); }
            if (def.boss != null && !string.IsNullOrEmpty(def.boss.enemy)) _flats.Add((new Vector2(def.boss.x, def.boss.z), def.boss.arenaRadius + 1.5f, 0f));
            // Flat heights come from the terrain under their centres (without flats or ramps).
            for (int i = 0; i < _flats.Count; i++) _flats[i] = (_flats[i].c, _flats[i].r, Ground(_flats[i].c, false));
            _ready = true;
            foreach (var r in def.ramps)
            {
                var a = new Vector2(r.x0, r.z0); var b = new Vector2(r.x1, r.z1);
                Ramps.Add(new RampSeg { A = a, B = b, HA = Ground(a, true), HB = Ground(b, true), Width = r.width });
            }
            foreach (var br in def.bridges)
            {
                var a = new Vector2(br.x0, br.z0); var b = new Vector2(br.x1, br.z1);
                Bridges.Add(new BridgeSeg { A = a, B = b, HA = LocalHeight(a), HB = LocalHeight(b), Width = br.width, Style = br.style });
            }
            AddSafeCircle(LocalToWorld(def.arrival != null ? new Vector2(def.arrival.x, def.arrival.z) : Vector2.zero), 11f);
        }

        // ------------------------------------------------------------------ outline helpers

        static float Sample(float[] outline, float theta)
        {
            float u = Mathf.Repeat(theta / (Mathf.PI * 2f), 1f) * Samples;
            int i = Mathf.FloorToInt(u);
            float f = u - i;
            return Mathf.Lerp(outline[i % Samples], outline[(i + 1) % Samples], f);
        }

        static void BuildOutline(float[] outline, IsleLobe[] lobes, float noise, int seed, float minR)
        {
            var raw = new float[Samples];
            for (int i = 0; i < Samples; i++)
            {
                float th = i / (float)Samples * Mathf.PI * 2f;
                Vector2 d = new Vector2(Mathf.Cos(th), Mathf.Sin(th));
                float best = minR;
                foreach (var l in lobes)
                {
                    Vector2 c = new Vector2(l.x, l.z);
                    float b = Vector2.Dot(d, c);
                    float disc = b * b - c.sqrMagnitude + l.r * l.r;
                    if (disc < 0) continue;
                    best = Mathf.Max(best, b + Mathf.Sqrt(disc));
                }
                float n = Noise.Fbm2(Mathf.Cos(th) * 1.6f + 3f + seed * 0.37f, Mathf.Sin(th) * 1.6f + 3f, 4, seed);
                raw[i] = best * (1f + (n - 0.5f) * noise);
            }
            for (int i = 0; i < Samples; i++)
            {
                float s = 0, w = 0;
                for (int k = -4; k <= 4; k++)
                {
                    float wk = 5 - Mathf.Abs(k);
                    s += raw[(i + k + Samples) % Samples] * wk;
                    w += wk;
                }
                outline[i] = s / w;
            }
        }

        public Vector2 WorldToLocal(Vector3 p) => new Vector2(p.x - Origin.x, p.z - Origin.z);
        public Vector3 LocalToWorld(Vector2 l) => new Vector3(l.x + Origin.x, 0f, l.y + Origin.z);
        public Vector3 LocalToWorld(float x, float z) => new Vector3(x + Origin.x, 0f, z + Origin.z);
        public Vector3 OnGroundLocal(float x, float z) => new Vector3(x + Origin.x, LocalHeight(new Vector2(x, z)), z + Origin.z);

        /// <summary>The landmass whose outline contains (or is nearest to) a local point.</summary>
        public Land LandAt(Vector2 p, out float rimDistance)
        {
            Land best = null;
            rimDistance = float.MinValue;
            foreach (var l in Lands)
            {
                Vector2 d = p - l.C;
                float r = l.R(Mathf.Atan2(d.y, d.x));
                float inside = r - d.magnitude;
                if (inside > rimDistance) { rimDistance = inside; best = l; }
            }
            return best;
        }

        // ------------------------------------------------------------------ height

        public override float Height(float x, float z) => LocalHeight(new Vector2(x - Origin.x, z - Origin.z));

        public float LocalHeight(Vector2 p)
        {
            foreach (var b in Bridges)
                if (OnBridge(b, p, 0f, out float t) && !InsideLand(p, 0.6f)) return Mathf.Lerp(b.HA, b.HB, t) + 0.12f - BridgeSag(b, t);
            float h = Ground(p, true);
            foreach (var r in Ramps)
            {
                Vector2 ab = r.B - r.A;
                float t = Vector2.Dot(p - r.A, ab) / ab.sqrMagnitude;
                if (t < 0f || t > 1f) continue;
                float side = (r.A + ab * t - p).magnitude;
                float m = 1f - MathUtil.Smooth(r.Width * 0.5f, r.Width * 0.5f + 1.4f, side);
                if (m <= 0f) continue;
                float rampH = Mathf.Lerp(r.HA, r.HB, MathUtil.Smooth(0f, 1f, t) * 0.25f + t * 0.75f);
                h = Mathf.Lerp(h, rampH, m);
            }
            return h;
        }

        /// <summary>Terrain without ramps: base noise, plateaus, flats.</summary>
        float Ground(Vector2 p, bool flats)
        {
            var land = LandAt(p, out float rim);
            float baseH = land != null ? land.Data.baseHeight : 0f;
            float n = (Noise.Fbm2(p.x * 0.045f + _seed * 3.1f, p.y * 0.045f - _seed, 4, 2) - 0.5f) * 1.5f;
            float rolling = (Noise.Fbm2(p.x * 0.015f - 11f, p.y * 0.015f + _seed, 3, 5) - 0.5f) * 2.2f;
            // Keep the rim near the base height so the cliff lip reads cleanly.
            float edge = MathUtil.Smooth(0f, 6f, rim);
            float h = baseH + (n + rolling) * edge;
            foreach (var pl in Plateaus)
            {
                Vector2 d = p - pl.C;
                float R = pl.R(Mathf.Atan2(d.y, d.x));
                float m = 1f - MathUtil.Smooth(R - pl.Data.cliff, R, d.magnitude);
                if (m <= 0f) continue;
                float top = pl.Data.height + baseH + (Noise.Fbm2(p.x * 0.07f + pl.Data.seed, p.y * 0.07f, 3, 7) - 0.5f) * 0.6f;
                h = Mathf.Lerp(h, top, m);
            }
            if (flats && _ready)
                foreach (var f in _flats)
                {
                    float m = 1f - MathUtil.Smooth(f.r * 0.6f, f.r, (p - f.c).magnitude);
                    if (m > 0f) h = Mathf.Lerp(h, f.h, m);
                }
            return h;
        }

        /// <summary>Which height level a local point is on (0 = base ground, 1.. = plateau index + 1).</summary>
        public int LevelAt(Vector2 p)
        {
            int level = 0;
            for (int i = 0; i < Plateaus.Count; i++)
            {
                var pl = Plateaus[i];
                Vector2 d = p - pl.C;
                if (d.magnitude < pl.R(Mathf.Atan2(d.y, d.x)) - pl.Data.cliff * 0.5f) level = i + 1;
            }
            return level;
        }

        /// <summary>0..1: how much of the steep cliff band of any plateau this point is in (ramps excluded).</summary>
        public float CliffAt(Vector2 p)
        {
            float c = 0f;
            foreach (var pl in Plateaus)
            {
                Vector2 d = p - pl.C;
                float R = pl.R(Mathf.Atan2(d.y, d.x));
                float x = d.magnitude;
                if (x > R - pl.Data.cliff - 0.6f && x < R + 0.6f) c = 1f;
            }
            if (c > 0f && NearRamp(p, 1.2f)) c = 0f;
            return c;
        }

        public bool NearRamp(Vector2 p, float margin)
        {
            foreach (var r in Ramps)
            {
                Vector2 ab = r.B - r.A;
                float t = Mathf.Clamp01(Vector2.Dot(p - r.A, ab) / ab.sqrMagnitude);
                if ((r.A + ab * t - p).magnitude < r.Width * 0.5f + margin) return true;
            }
            return false;
        }

        /// <summary>How far a bridge deck dips below the straight line between its ends at t (0..1).</summary>
        public static float BridgeSag(BridgeSeg b, float t) => Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * Mathf.Min(0.6f, (b.B - b.A).magnitude * 0.025f);

        static bool OnBridge(BridgeSeg b, Vector2 p, float margin, out float t)
        {
            Vector2 ab = b.B - b.A;
            t = Vector2.Dot(p - b.A, ab) / ab.sqrMagnitude;
            if (t < 0f || t > 1f) return false;
            return (b.A + ab * t - p).magnitude < b.Width * 0.5f + margin;
        }

        public bool InsideLand(Vector2 p, float margin)
        {
            foreach (var l in Lands)
            {
                Vector2 d = p - l.C;
                if (d.magnitude < l.R(Mathf.Atan2(d.y, d.x)) - margin) return true;
            }
            return false;
        }

        public override bool Inside(Vector3 world, float margin = 0f)
        {
            Vector2 p = WorldToLocal(world);
            if (InsideLand(p, margin)) return true;
            foreach (var b in Bridges) if (OnBridge(b, p, -Mathf.Min(margin, b.Width * 0.4f), out _)) return true;
            return false;
        }

        public override bool OnStone(Vector3 world)
        {
            Vector2 p = WorldToLocal(world);
            foreach (var c in StoneCircles) if ((p - new Vector2(c.x, c.z)).magnitude < c.y) return true;
            foreach (var b in Bridges) if (b.Style == "stone" && OnBridge(b, p, 0f, out _)) return true;
            return false;
        }

        /// <summary>Local bounds of all land (min x, min z, max x, max z).</summary>
        public Vector4 LocalBounds()
        {
            Vector4 b = new Vector4(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
            foreach (var l in Lands)
            {
                b.x = Mathf.Min(b.x, l.C.x - l.MaxR); b.y = Mathf.Min(b.y, l.C.y - l.MaxR);
                b.z = Mathf.Max(b.z, l.C.x + l.MaxR); b.w = Mathf.Max(b.w, l.C.y + l.MaxR);
            }
            return b;
        }
    }
}
