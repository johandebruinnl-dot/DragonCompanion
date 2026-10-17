using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// The playable ground of one zone (Mother Island, an elemental isle or a rift pocket): its height field,
    /// inside test, safe circles and footstep surfaces. Zones live far apart in one scene (isle k at x = 3000·k),
    /// so any world position belongs to at most one zone; <see cref="ZoneRegistry"/> finds it.
    /// </summary>
    public abstract class ZoneShape
    {
        public string Id;
        public Vector3 Origin;
        /// <summary>Horizontal radius around <see cref="Origin"/> that belongs to this zone (for dispatch).</summary>
        public float BoundRadius = 200f;
        /// <summary>Safe circles in world space: (centre x, radius, centre z). Creatures never aggro inside them.</summary>
        public readonly List<Vector3> SafeCircles = new List<Vector3>();

        public abstract float Height(float x, float z);
        public abstract bool Inside(Vector3 p, float margin = 0f);
        public virtual bool OnStone(Vector3 p) => false;

        public Vector3 OnGround(Vector3 p) => new Vector3(p.x, Height(p.x, p.z), p.z);

        public bool Contains(float x, float z)
        {
            float dx = x - Origin.x, dz = z - Origin.z;
            return dx * dx + dz * dz < BoundRadius * BoundRadius;
        }

        public bool InSafeZone(Vector3 p)
        {
            foreach (var c in SafeCircles)
            {
                float dx = p.x - c.x, dz = p.z - c.z;
                if (dx * dx + dz * dz < c.y * c.y) return true;
            }
            return false;
        }

        public void AddSafeCircle(Vector3 worldCenter, float radius) => SafeCircles.Add(new Vector3(worldCenter.x, radius, worldCenter.z));
    }

    /// <summary>Mother Island at the origin: wraps the hand-laid height field in <see cref="IslandBuilder"/>.</summary>
    public class MotherIslandShape : ZoneShape
    {
        public MotherIslandShape()
        {
            Id = MotherIslandLayout.ZoneId;
            Origin = Vector3.zero;
            BoundRadius = 400f;
            AddSafeCircle(Vector3.zero, EnemyController.SafeZoneRadius);
        }

        public override float Height(float x, float z) => IslandBuilder.MotherHeight(x, z);
        public override bool Inside(Vector3 p, float margin = 0f) => IslandBuilder.InsideMother(p, margin);

        public override bool OnStone(Vector3 p)
        {
            Vector2 q = new Vector2(p.x, p.z);
            if (q.magnitude < MotherIslandLayout.PlazaRadius) return true;
            foreach (var road in MotherIslandLayout.CobbleRoads())
                if (MotherIslandLayout.DistanceToPath(q, road) < 2f) return true;
            foreach (var pad in StonePads)
                if ((q - new Vector2(pad.x, pad.z)).magnitude < pad.y) return true;
            return (q - new Vector2(MotherIslandLayout.OverlookCenter.x, MotherIslandLayout.OverlookCenter.z)).magnitude < 4.2f;
        }

        /// <summary>Extra paved circles (x, radius, z) added by later Mother Island districts.</summary>
        public static readonly List<Vector3> StonePads = new List<Vector3>();
    }

    /// <summary>Finds the zone that owns a world position. Mother Island is the fallback.</summary>
    public static class ZoneRegistry
    {
        static readonly List<ZoneShape> Zones = new List<ZoneShape>();
        public static readonly MotherIslandShape Mother = new MotherIslandShape();

        public static IReadOnlyList<ZoneShape> All => Zones;

        public static void Register(ZoneShape z) { if (z != null && !Zones.Contains(z)) Zones.Add(z); }
        public static void Unregister(ZoneShape z) => Zones.Remove(z);

        public static ZoneShape At(float x, float z)
        {
            for (int i = 0; i < Zones.Count; i++)
                if (Zones[i].Contains(x, z)) return Zones[i];
            return Mother;
        }

        public static ZoneShape At(Vector3 p) => At(p.x, p.z);

        public static ZoneShape Get(string id)
        {
            if (id == Mother.Id) return Mother;
            foreach (var z in Zones) if (z.Id == id) return z;
            return null;
        }
    }
}
