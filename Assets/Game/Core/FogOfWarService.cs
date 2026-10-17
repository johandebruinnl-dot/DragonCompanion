using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    /// <summary>One zone's explored-cell grid (world-space, square cells).</summary>
    public class FogGrid
    {
        public string Zone;
        public float MinX, MinZ, Cell;
        public int W, H;
        public bool[] Revealed;
        public bool[] Land;
        public int LandCells, RevealedLand;
        /// <summary>Bumped whenever cells are revealed (presentation re-uploads its mask when it changes).</summary>
        public int Version;

        public bool InGrid(int x, int z) => x >= 0 && z >= 0 && x < W && z < H;
        public int Index(int x, int z) => z * W + x;
        public float Fraction => LandCells > 0 ? RevealedLand / (float)LandCells : 1f;
    }

    /// <summary>
    /// Fog of war over the elemental isles: cells are revealed in a radius around the player, the explored
    /// fraction drives Explore objectives, and the grid is saved per zone (base64 bit-packed). Pure C#.
    /// </summary>
    public class FogOfWarService
    {
        readonly Dictionary<string, FogGrid> _grids = new Dictionary<string, FogGrid>();
        readonly Dictionary<string, string> _pending = new Dictionary<string, string>();

        public event Action<FogGrid> Revealed;

        public FogGrid Get(string zone) => zone != null && _grids.TryGetValue(zone, out var g) ? g : null;

        /// <summary>Creates (or returns) the grid for a zone. isLand(x, z) marks cells that count towards exploring.</summary>
        public FogGrid Ensure(string zone, float minX, float minZ, float sizeX, float sizeZ, float cell, Func<float, float, bool> isLand)
        {
            if (_grids.TryGetValue(zone, out var g)) return g;
            g = new FogGrid { Zone = zone, MinX = minX, MinZ = minZ, Cell = cell, W = Math.Max(1, (int)Math.Ceiling(sizeX / cell)), H = Math.Max(1, (int)Math.Ceiling(sizeZ / cell)) };
            g.Revealed = new bool[g.W * g.H];
            g.Land = new bool[g.W * g.H];
            for (int z = 0; z < g.H; z++)
            for (int x = 0; x < g.W; x++)
            {
                bool land = isLand == null || isLand(minX + (x + 0.5f) * cell, minZ + (z + 0.5f) * cell);
                g.Land[g.Index(x, z)] = land;
                if (land) g.LandCells++;
            }
            _grids[zone] = g;
            if (_pending.TryGetValue(zone, out var data)) { Decode(g, data); _pending.Remove(zone); }
            return g;
        }

        /// <summary>Reveals every cell whose centre is within radius of (x, z). Returns how many were new.</summary>
        public int Reveal(string zone, float x, float z, float radius)
        {
            var g = Get(zone);
            if (g == null) return 0;
            int cx0 = (int)Math.Floor((x - radius - g.MinX) / g.Cell), cx1 = (int)Math.Floor((x + radius - g.MinX) / g.Cell);
            int cz0 = (int)Math.Floor((z - radius - g.MinZ) / g.Cell), cz1 = (int)Math.Floor((z + radius - g.MinZ) / g.Cell);
            int added = 0;
            float r2 = radius * radius;
            for (int cz = cz0; cz <= cz1; cz++)
            for (int cx = cx0; cx <= cx1; cx++)
            {
                if (!g.InGrid(cx, cz)) continue;
                int i = g.Index(cx, cz);
                if (g.Revealed[i]) continue;
                float dx = g.MinX + (cx + 0.5f) * g.Cell - x, dz = g.MinZ + (cz + 0.5f) * g.Cell - z;
                if (dx * dx + dz * dz > r2) continue;
                g.Revealed[i] = true;
                if (g.Land[i]) g.RevealedLand++;
                added++;
            }
            if (added > 0) { g.Version++; Revealed?.Invoke(g); }
            return added;
        }

        public bool IsRevealed(string zone, float x, float z)
        {
            var g = Get(zone);
            if (g == null) return true;
            int cx = (int)Math.Floor((x - g.MinX) / g.Cell), cz = (int)Math.Floor((z - g.MinZ) / g.Cell);
            return !g.InGrid(cx, cz) || g.Revealed[g.Index(cx, cz)];
        }

        public float ExploredFraction(string zone) => Get(zone)?.Fraction ?? 0f;

        /// <summary>Fraction of land cells revealed inside a circle (area exploration).</summary>
        public float CircleFraction(string zone, float x, float z, float radius)
        {
            var g = Get(zone);
            if (g == null) return 0f;
            int total = 0, seen = 0;
            int cx0 = (int)Math.Floor((x - radius - g.MinX) / g.Cell), cx1 = (int)Math.Floor((x + radius - g.MinX) / g.Cell);
            int cz0 = (int)Math.Floor((z - radius - g.MinZ) / g.Cell), cz1 = (int)Math.Floor((z + radius - g.MinZ) / g.Cell);
            for (int cz = cz0; cz <= cz1; cz++)
            for (int cx = cx0; cx <= cx1; cx++)
            {
                if (!g.InGrid(cx, cz)) continue;
                int i = g.Index(cx, cz);
                if (!g.Land[i]) continue;
                float dx = g.MinX + (cx + 0.5f) * g.Cell - x, dz = g.MinZ + (cz + 0.5f) * g.Cell - z;
                if (dx * dx + dz * dz > radius * radius) continue;
                total++;
                if (g.Revealed[i]) seen++;
            }
            return total > 0 ? seen / (float)total : 1f;
        }

        // ------------------------------------------------------------------ save

        public static string Encode(FogGrid g)
        {
            var bytes = new byte[(g.Revealed.Length + 7) / 8];
            for (int i = 0; i < g.Revealed.Length; i++) if (g.Revealed[i]) bytes[i >> 3] |= (byte)(1 << (i & 7));
            return g.W + "x" + g.H + ":" + Convert.ToBase64String(bytes);
        }

        static void Decode(FogGrid g, string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            int colon = data.IndexOf(':');
            if (colon < 0 || data.Substring(0, colon) != g.W + "x" + g.H) return;   // grid changed: start fresh
            byte[] bytes;
            try { bytes = Convert.FromBase64String(data.Substring(colon + 1)); } catch (FormatException) { return; }
            g.RevealedLand = 0;
            for (int i = 0; i < g.Revealed.Length && (i >> 3) < bytes.Length; i++)
            {
                g.Revealed[i] = (bytes[i >> 3] & (1 << (i & 7))) != 0;
                if (g.Revealed[i] && g.Land[i]) g.RevealedLand++;
            }
            g.Version++;
        }

        public List<FogSave> ToSave()
        {
            var list = new List<FogSave>();
            foreach (var kv in _grids) list.Add(new FogSave { zone = kv.Key, data = Encode(kv.Value) });
            foreach (var kv in _pending) list.Add(new FogSave { zone = kv.Key, data = kv.Value });
            return list;
        }

        public void LoadFrom(List<FogSave> data)
        {
            _grids.Clear();
            _pending.Clear();
            if (data == null) return;
            foreach (var f in data) if (f != null && !string.IsNullOrEmpty(f.zone)) _pending[f.zone] = f.data;
        }
    }

    [Serializable]
    public class FogSave
    {
        public string zone;
        public string data;
    }
}
