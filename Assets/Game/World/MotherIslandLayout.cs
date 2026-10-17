using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Layout of the first playable slice of Mother Island (a portion of the full hub, per milestone P1).
    /// Every coordinate here is a [PROPOSED] layout value; x = east, z = north, 1 unit = 1 metre.
    /// </summary>
    public static class MotherIslandLayout
    {
        public const string ZoneId = "mother_island";

        public static readonly Vector3 PlazaCenter = Vector3.zero;
        public const float PlazaRadius = 9.5f;
        public const float FountainRadius = 2.8f;

        public static readonly Vector3 Spawn = new Vector3(0, 0, -6.2f);
        public static readonly Vector3 MentorPos = new Vector3(3.6f, 0, -3.2f);

        public static readonly Vector3 AcademyPos = new Vector3(0, 0, 22.5f);
        public static readonly Vector3 ShopPos = new Vector3(17.5f, 0, 5f);
        public const float ShopYaw = 90f;
        public static readonly Vector3 FernPos = new Vector3(12.3f, 0, 7.4f);
        public static readonly Vector3 LumiPos = new Vector3(2.9f, 0, 14.6f);
        public static readonly Vector3 NoticeBoardPos = new Vector3(-6.5f, 0, -6.4f);

        public static readonly Vector3 GladeCenter = new Vector3(-28f, 0, 3f);
        public const float GladeClearing = 8.5f;
        public static readonly Vector3 OverlookCenter = new Vector3(0, 0, -23.5f);
        public static readonly Vector3 ScaleChartPos = new Vector3(-14f, 0, -12f);
        /// <summary>[PROPOSED] Waystone portal to the isles (until the Portal Terrace district replaces it).</summary>
        public static readonly Vector3 WaystonePos = new Vector3(13.5f, 0, -19.5f);
        public static readonly Vector2[] WaystonePath = { new Vector2(1.8f, -15.5f), new Vector2(6.5f, -17.2f), new Vector2(10.8f, -18.6f) };

        public static readonly Vector2[] NorthRoad = { new Vector2(0, 8.8f), new Vector2(0, 12f), new Vector2(0, 15.6f) };
        public static readonly Vector2[] EastRoad = { new Vector2(8.3f, 3.0f), new Vector2(10.6f, 4.3f), new Vector2(12.9f, 5f) };
        public static readonly Vector2[] SouthRoad = { new Vector2(0, -8.8f), new Vector2(0, -15f), new Vector2(0, -21f) };
        public static readonly Vector2[] WestPath = { new Vector2(-8.8f, 1.2f), new Vector2(-13f, 2.3f), new Vector2(-17.5f, 2.5f), new Vector2(-21.5f, 3.0f), new Vector2(-25f, 3.2f) };

        public static readonly Vector3[] SunpetalSpots =
        {
            new Vector3(-23.5f, 0, 7.5f), new Vector3(-26f, 0, 9.5f), new Vector3(-31.5f, 0, 8.6f), new Vector3(-34.5f, 0, 4.5f),
            new Vector3(-33.5f, 0, -1.5f), new Vector3(-23f, 0, -2.6f), new Vector3(-19.5f, 0, 6.2f)
        };
        public static readonly Vector3[] DewleafSpots =
        {
            new Vector3(-21.5f, 0, -0.5f), new Vector3(-29.5f, 0, 10.2f), new Vector3(-35.5f, 0, 1.5f), new Vector3(-27.5f, 0, -4.8f), new Vector3(-17.5f, 0, -1.2f)
        };
        public static readonly Vector3[] ShardSpots =
        {
            new Vector3(-36.2f, 0, 6.8f), new Vector3(-31.8f, 0, -5.2f), new Vector3(-22.4f, 0, 11.0f)
        };
        public static readonly Vector3[] ShroomlingHomes =
        {
            new Vector3(-27.5f, 0, 5.5f), new Vector3(-31f, 0, 1.2f), new Vector3(-25f, 0, 0.2f)
        };

        // Outline lobes: (center x, center z, radius). The island outline is their noisy union.
        public static readonly Vector3[] Lobes =
        {
            new Vector3(0, 0, 30.5f),
            new Vector3(-28f, 3f, 13.5f),
            new Vector3(0, 23f, 14f),
            new Vector3(17f, 6f, 13f)
        };

        public static readonly (string id, string label, Vector3 pos)[] MapMarkers =
        {
            ("fountain", "Fountain Plaza", Vector3.zero),
            ("academy", "Dragon Academy", AcademyPos),
            ("forest_shop", "Forest Shop", ShopPos),
            ("glade", "Mossy Glade", GladeCenter),
            ("overlook", "Sky Overlook", OverlookCenter),
            ("notice", "Notice Board", NoticeBoardPos),
        };

        /// <summary>Distance from point p to a poly-line.</summary>
        public static float DistanceToPath(Vector2 p, Vector2[] path)
        {
            float best = float.MaxValue;
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector2 a = path[i], b = path[i + 1];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        public static IEnumerable<Vector2[]> CobbleRoads()
        {
            yield return NorthRoad;
            yield return EastRoad;
            yield return SouthRoad;
        }
    }
}
