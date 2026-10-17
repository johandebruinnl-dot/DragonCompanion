using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    public enum RoadStyle { Cobble, Dirt }

    /// <summary>A road or path: flattens the ground around it, keeps trees off it and gets lamps when asked.</summary>
    public class LayoutRoad
    {
        public string Id;
        public Vector2[] Points;
        public float Width = 3.5f;
        public RoadStyle Style = RoadStyle.Cobble;
        public float FlattenIn = 3.2f, FlattenOut = 6.5f;   // distance band (from the centre line) where the ground flattens
        public float Reserve = 2.6f;                        // half-width kept clear of trees, rocks and grass
        public bool Lamps;
        public bool Taper;                                   // narrows towards its end (forest trails)
    }

    /// <summary>
    /// A flattened / reserved patch: plazas, building footprints, clearings, the raised Portal Terrace.
    /// Flattening is a circle band around Center; the reservation is a circle (ReserveRadius) or an axis-aligned
    /// rectangle (ReserveHalf, plus ReserveMargin).
    /// </summary>
    public class LayoutPad
    {
        public string Id;
        public Vector2 Center;
        public float FlattenIn, FlattenOut;                  // 0 = no flattening
        public float ReserveRadius;                          // circle reservation (0 = none unless ReserveHalf is set)
        public Vector2 ReserveHalf;                          // rect reservation half extents (x, z)
        public float ReserveMargin;
        public float Raise = float.NaN;                      // absolute top height of a raised terrace
        public float RaiseIn, RaiseOut;                      // flat top radius and outer foot of its slope
        public float StoneRadius;                            // paved for footsteps (0 = not paved)

        public bool HasRect => ReserveHalf.x > 0f;

        public float ReserveDistance(Vector2 p)
        {
            if (HasRect) return MotherIslandLayout.RectDistance(p, Center, ReserveHalf) - ReserveMargin;
            return ReserveRadius > 0f ? (p - Center).magnitude - ReserveRadius : float.MaxValue;
        }
    }

    /// <summary>A walkable slope (the Portal Terrace stairs). End heights come from the ground without ramps.</summary>
    public class LayoutRamp
    {
        public string Id;
        public Vector2 Bottom, Top;
        public float Width = 5f;
    }

    /// <summary>
    /// Layout of Mother Island: the original slice (plaza, Academy, Forest Shop, Mossy Glade, Sky Overlook,
    /// Hatching Nest) plus the districts added in the world expansion: Market Row with seven element shops,
    /// Coin Court (bank and auction house), the raised Portal Terrace and the Dragon Sanctuary.
    /// Every coordinate here is a [PROPOSED] layout value; x = east, z = north, 1 unit = 1 metre.
    /// </summary>
    public static class MotherIslandLayout
    {
        public const string ZoneId = "mother_island";

        // ---------------------------------------------------------------- the original slice (positions are fixed: tests use them)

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
        /// <summary>Kept for older code: the Waystone moved to the Portal Stone at the heart of the Portal Terrace.</summary>
        public static Vector3 WaystonePos => TerraceCenter;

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

        // ---------------------------------------------------------------- [PROPOSED] Market Row (seven element shops)

        public static readonly Vector2 MarketGate = new Vector2(31.5f, 2.5f);
        public const float MarketStreetZ = 2.5f;
        public const float MarketStreetEndX = 66f;
        public static readonly Vector2[] MarketLane =
            { new Vector2(9.2f, -2.4f), new Vector2(15f, -4.0f), new Vector2(22f, -3.4f), new Vector2(27.5f, -0.6f), new Vector2(31.5f, MarketStreetZ) };
        public static readonly Vector2[] MarketStreet = { new Vector2(31.5f, MarketStreetZ), new Vector2(48f, MarketStreetZ), new Vector2(MarketStreetEndX, MarketStreetZ) };

        /// <summary>One element shop on Market Row: north-row shops face south (yaw 0), south-row ones face north.</summary>
        public struct ShopSite
        {
            public ElementId Element; public string ShopId, Keeper; public Vector3 Pos; public float Yaw;
            public Vector3 Front => Pos + Quaternion.Euler(0, Yaw, 0) * new Vector3(0, 0, -3f);
        }

        public static readonly ShopSite[] ElementShops =
        {
            new ShopSite { Element = ElementId.Fire, ShopId = "fire_shop", Keeper = "keeper_fire", Pos = new Vector3(35.5f, 0, 10f), Yaw = 0f },
            new ShopSite { Element = ElementId.Lightning, ShopId = "lightning_shop", Keeper = "keeper_lightning", Pos = new Vector3(44f, 0, 10f), Yaw = 0f },
            new ShopSite { Element = ElementId.Mechanical, ShopId = "mechanical_shop", Keeper = "keeper_mechanical", Pos = new Vector3(52.5f, 0, 10f), Yaw = 0f },
            new ShopSite { Element = ElementId.Rock, ShopId = "rock_shop", Keeper = "keeper_rock", Pos = new Vector3(61f, 0, 10f), Yaw = 0f },
            new ShopSite { Element = ElementId.Ice, ShopId = "ice_shop", Keeper = "keeper_ice", Pos = new Vector3(39.5f, 0, -5f), Yaw = 180f },
            new ShopSite { Element = ElementId.Air, ShopId = "air_shop", Keeper = "keeper_air", Pos = new Vector3(48f, 0, -5f), Yaw = 180f },
            new ShopSite { Element = ElementId.Ghost, ShopId = "ghost_shop", Keeper = "keeper_ghost", Pos = new Vector3(56.5f, 0, -5f), Yaw = 180f },
        };

        // ---------------------------------------------------------------- [PROPOSED] Coin Court (bank, auction house)

        public static readonly Vector3 CourtCenter = new Vector3(27f, 0, 32f);
        public const float CourtRadius = 7f;
        public static readonly Vector3 BankPos = new Vector3(27.5f, 0, 46.5f);       // faces south onto the court
        public static readonly Vector3 AuctionPos = new Vector3(38.5f, 0, 31f);      // faces west onto the court
        public const float AuctionYaw = 90f;
        public static readonly Vector2[] CoinLane = { new Vector2(6.9f, 6.9f), new Vector2(11.5f, 12.5f), new Vector2(16.5f, 19.5f), new Vector2(21.5f, 26.5f) };

        // ---------------------------------------------------------------- [PROPOSED] Portal Terrace (replaces the old Waystone)

        public static readonly Vector3 TerraceCenter = new Vector3(40f, 0, -31f);
        public const float TerraceRadius = 14f;
        public const float TerraceHeight = 1.9f;
        public const float ArchRing = 10f;
        /// <summary>Direction (degrees, from +x towards +z) of the stairs, facing the plaza.</summary>
        public const float TerraceStairsAngle = 142.2f;
        public static readonly Vector2[] PortalRoad = { new Vector2(7.6f, -5.8f), new Vector2(13.5f, -10.3f), new Vector2(19.5f, -14.9f), new Vector2(24.2f, -18.75f) };
        /// <summary>Arch order around the hub (slot 1..8 clockwise after the stairs).</summary>
        public static readonly ElementId[] ArchOrder =
            { ElementId.Forest, ElementId.Fire, ElementId.Ice, ElementId.Ghost, ElementId.Rock, ElementId.Mechanical, ElementId.Lightning, ElementId.Air };

        public static Vector2 TerraceDir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        /// <summary>Angle of arch slot k (1..8) around the hub; slot 0 is the stairs.</summary>
        public static float ArchAngle(int slot) => TerraceStairsAngle - 40f * slot;

        public static Vector3 ArchPos(int slot)
        {
            Vector2 d = TerraceDir(ArchAngle(slot)) * ArchRing;
            return new Vector3(TerraceCenter.x + d.x, 0, TerraceCenter.z + d.y);
        }

        /// <summary>Yaw that makes an arch at this slot face the hub.</summary>
        public static float ArchYaw(int slot)
        {
            Vector2 d = -TerraceDir(ArchAngle(slot));
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        }

        /// <summary>The Portal Stone in the middle of the terrace faces the stairs.</summary>
        public static float HubYaw
        {
            get { Vector2 d = TerraceDir(TerraceStairsAngle); return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }
        }

        public static Vector3 PortalWardenPos
        {
            get { Vector2 d = TerraceDir(TerraceStairsAngle + 72f) * 3.6f; return new Vector3(TerraceCenter.x + d.x, 0, TerraceCenter.z + d.y); }
        }

        public static readonly LayoutRamp TerraceStairs = new LayoutRamp
        {
            Id = "terrace_stairs", Width = 5f,
            Bottom = new Vector2(TerraceCenter.x, TerraceCenter.z) + TerraceDir(TerraceStairsAngle) * 20.3f,
            Top = new Vector2(TerraceCenter.x, TerraceCenter.z) + TerraceDir(TerraceStairsAngle) * (TerraceRadius - 0.3f)
        };

        // ---------------------------------------------------------------- [PROPOSED] Dragon Sanctuary (care yard)

        public static readonly Vector3 SanctuaryCenter = new Vector3(-26f, 0, 35f);
        public const float PaddockRadius = 8.5f;
        public static readonly Vector3 TroughPos = new Vector3(-23.6f, 0, 32.4f);
        public static readonly Vector3 NapSpotPos = new Vector3(-29.5f, 0, 37.2f);
        public static readonly Vector3 DecorSpotPos = new Vector3(-24.5f, 0, 40f);
        public static readonly Vector3 BarnPos = new Vector3(-13f, 0, 40f);           // faces west onto the paddock
        public const float BarnYaw = 90f;
        public static readonly Vector3 CaretakerPos = new Vector3(-20.2f, 0, 30.8f);
        public static readonly Vector2[] SanctuaryTrail = { new Vector2(-13f, 2.3f), new Vector2(-14.5f, 10f), new Vector2(-16.5f, 19f), new Vector2(-19.5f, 26f), new Vector2(-21.4f, 29f) };

        // NPCs of the new districts.
        public static readonly Vector3 BankerPos = new Vector3(24.6f, 0, 40.2f);
        public static readonly Vector3 BankCounterPos = new Vector3(30.6f, 0, 40.0f);
        public static readonly Vector3 AuctioneerPos = new Vector3(34.6f, 0, 33.2f);

        /// <summary>[PROPOSED] Open meadows kept free of trees: rift fissures prefer these (plus random open spots).
        /// Each one clears the shore, roads, buildings, NPCs and the busy districts with room for the ±1 m jitter of a
        /// picked spot (EditMode test <c>RiftMeadowsAreOpenGround</c>).</summary>
        public static readonly Vector2[] Meadows =
        {
            new Vector2(0f, 37f), new Vector2(11f, 37.5f),        // gardens behind the Academy
            new Vector2(24f, 17f),                                // between the plaza and the Coin Court
            new Vector2(24f, -10f),                               // south of the market lane
            new Vector2(9f, -17f), new Vector2(17f, -23f)         // the south slope below the Portal Terrace road
        };
        public const float MeadowRadius = 5.5f;

        // ---------------------------------------------------------------- outline

        /// <summary>The original slice's outline lobes (center x, center z, radius); kept exactly.</summary>
        public static readonly Vector3[] Lobes =
        {
            new Vector3(0, 0, 30.5f),
            new Vector3(-28f, 3f, 13.5f),
            new Vector3(0, 23f, 14f),
            new Vector3(17f, 6f, 13f)
        };

        /// <summary>[PROPOSED] District lobes added by the expansion. The outline radius only grows, so every older
        /// coordinate stays inside the island.</summary>
        public static readonly Vector3[] DistrictLobes =
        {
            new Vector3(48f, 4f, 24f),       // Market Row
            new Vector3(36f, 22f, 12f),      // meadow between market and court
            new Vector3(31f, 38f, 18f),      // Coin Court
            new Vector3(12f, 41f, 10f),      // gardens behind the Academy
            new Vector3(-8f, 40f, 10f),
            new Vector3(40f, -31f, 20f),     // Portal Terrace
            new Vector3(-24f, 37f, 16f),     // Dragon Sanctuary
        };

        // ---------------------------------------------------------------- roads and pads (flattening + reservations as data)

        public static readonly LayoutRoad[] Roads =
        {
            new LayoutRoad { Id = "north_road", Points = NorthRoad, Width = 4.2f, Lamps = true },
            new LayoutRoad { Id = "east_road", Points = EastRoad, Width = 3.5f, Lamps = true },
            new LayoutRoad { Id = "south_road", Points = SouthRoad, Width = 3.5f, Lamps = true },
            new LayoutRoad { Id = "west_path", Points = WestPath, Width = 2.8f, Style = RoadStyle.Dirt, FlattenIn = 2.5f, FlattenOut = 5.5f, Reserve = 2.0f, Taper = true },
            new LayoutRoad { Id = "market_lane", Points = MarketLane, Width = 4.2f, Lamps = true, Reserve = 2.7f },
            new LayoutRoad { Id = "market_street", Points = MarketStreet, Width = 4.4f, Reserve = 2.8f },
            new LayoutRoad { Id = "portal_road", Points = PortalRoad, Width = 3.8f, Lamps = true },
            new LayoutRoad { Id = "coin_lane", Points = CoinLane, Width = 3.8f, Lamps = true },
            new LayoutRoad { Id = "sanctuary_trail", Points = SanctuaryTrail, Width = 2.6f, Style = RoadStyle.Dirt, FlattenIn = 2.4f, FlattenOut = 5f, Reserve = 1.9f },
        };

        public static readonly LayoutPad[] Pads = BuildPads();

        static LayoutPad[] BuildPads()
        {
            var list = new List<LayoutPad>
            {
                new LayoutPad { Id = "plaza", Center = Vector2.zero, FlattenIn = 11f, FlattenOut = 15f, ReserveRadius = PlazaRadius + 1.2f, StoneRadius = PlazaRadius },
                new LayoutPad { Id = "academy", Center = V2(AcademyPos), FlattenIn = 11.5f, FlattenOut = 15f, ReserveHalf = new Vector2(10.5f, 7.5f), ReserveMargin = 0.5f },
                new LayoutPad { Id = "forest_shop", Center = V2(ShopPos), FlattenIn = 6.5f, FlattenOut = 9.5f, ReserveHalf = new Vector2(4.2f, 4.5f), ReserveMargin = 0.8f },
                new LayoutPad { Id = "glade", Center = V2(GladeCenter), FlattenIn = 10f, FlattenOut = 14f, ReserveRadius = GladeClearing },
                new LayoutPad { Id = "overlook", Center = V2(OverlookCenter), FlattenIn = 5.5f, FlattenOut = 8.5f, ReserveRadius = 5f, StoneRadius = 4.2f },
                new LayoutPad { Id = "scale_chart", Center = V2(ScaleChartPos), FlattenIn = 4f, FlattenOut = 7f, ReserveRadius = 4.5f },
                new LayoutPad { Id = "fern", Center = V2(FernPos), ReserveRadius = 1.5f },
                new LayoutPad { Id = "lumi", Center = V2(LumiPos), ReserveRadius = 1.5f },

                // Market Row: the gate square, the street's dead-end lookout, and one pad per shop.
                new LayoutPad { Id = "market_gate", Center = MarketGate, FlattenIn = 6f, FlattenOut = 9.5f, ReserveRadius = 4.6f, StoneRadius = 4.4f },
                new LayoutPad { Id = "market_street", Center = new Vector2(49f, MarketStreetZ), FlattenIn = 0f, FlattenOut = 0f, ReserveHalf = new Vector2(18.5f, 9.5f), ReserveMargin = 0.4f },
                new LayoutPad { Id = "market_flat", Center = new Vector2(49f, MarketStreetZ), FlattenIn = 16f, FlattenOut = 22f },
                new LayoutPad { Id = "market_end", Center = new Vector2(MarketStreetEndX + 1.5f, MarketStreetZ), FlattenIn = 4f, FlattenOut = 6f, ReserveRadius = 3.6f, StoneRadius = 3.4f },

                // Coin Court.
                new LayoutPad { Id = "court", Center = V2(CourtCenter), FlattenIn = 9f, FlattenOut = 13f, ReserveRadius = CourtRadius + 1.2f, StoneRadius = CourtRadius },
                new LayoutPad { Id = "bank", Center = V2(BankPos), FlattenIn = 9f, FlattenOut = 12.5f, ReserveHalf = new Vector2(8.6f, 6.2f), ReserveMargin = 0.6f },
                new LayoutPad { Id = "auction", Center = V2(AuctionPos), FlattenIn = 7f, FlattenOut = 10f, ReserveHalf = new Vector2(5.2f, 5.6f), ReserveMargin = 0.6f },

                // Portal Terrace: raised, paved disc; the stairs are a ramp.
                new LayoutPad { Id = "terrace", Center = V2(TerraceCenter), FlattenIn = 15.5f, FlattenOut = 19.5f, ReserveRadius = TerraceRadius + 1.6f,
                    Raise = TerraceHeight, RaiseIn = TerraceRadius - 0.25f, RaiseOut = TerraceRadius + 0.6f, StoneRadius = TerraceRadius - 0.2f },

                // Dragon Sanctuary.
                new LayoutPad { Id = "sanctuary", Center = V2(SanctuaryCenter), FlattenIn = 10f, FlattenOut = 14f, ReserveRadius = PaddockRadius + 1.4f },
                new LayoutPad { Id = "barn", Center = V2(BarnPos), FlattenIn = 5.5f, FlattenOut = 8.5f, ReserveHalf = new Vector2(3.6f, 4.2f), ReserveMargin = 0.8f },
                new LayoutPad { Id = "caretaker", Center = V2(CaretakerPos), ReserveRadius = 1.6f },
            };
            foreach (var s in ElementShops)
                list.Add(new LayoutPad { Id = s.ShopId, Center = V2(s.Pos), ReserveHalf = new Vector2(4.4f, 4.2f), ReserveMargin = 0.4f });
            foreach (var m in Meadows)
                list.Add(new LayoutPad { Id = "meadow", Center = m, ReserveRadius = MeadowRadius });
            return list.ToArray();
        }

        public static readonly LayoutRamp[] Ramps = { TerraceStairs };

        // ---------------------------------------------------------------- map / minimap

        /// <summary>Map view of the whole island (centre and orthographic half-size in metres).</summary>
        public static readonly Vector3 MapCenter = new Vector3(13f, 0f, 3f);
        public const float MapOrtho = 60f;

        public static readonly (string id, string label, Vector3 pos)[] MapMarkers =
        {
            ("fountain", "Fountain Plaza", Vector3.zero),
            ("academy", "Dragon Academy", AcademyPos),
            ("forest_shop", "Forest Shop", ShopPos + new Vector3(6.5f, 0, 5f)),          // label nudged clear of the plaza
            ("glade", "Mossy Glade", GladeCenter + new Vector3(-2f, 0, 5.5f)),
            ("overlook", "Sky Overlook", OverlookCenter),
            ("notice", "Notice Board", NoticeBoardPos + new Vector3(-1.5f, 0, -3f)),
            ("market", "Market Row", new Vector3(49f, 0, MarketStreetZ)),
            ("bank", "Bank", BankPos),
            ("auction", "Auction House", AuctionPos),
            ("terrace", "Portal Terrace", TerraceCenter),
            ("sanctuary", "Dragon Sanctuary", SanctuaryCenter),
        };

        /// <summary>Building icons on the minimap; clamped ones stay on the rim as a compass hint.</summary>
        public static readonly (string id, string icon, Vector3 pos, bool clamp)[] MinimapPlaces = BuildMinimap();

        static (string, string, Vector3, bool)[] BuildMinimap()
        {
            var list = new List<(string, string, Vector3, bool)>
            {
                ("academy", "academy", AcademyPos, true),
                ("shop", "Forest", ShopPos, false),
                ("fountain", "fountain", Vector3.zero, true),
                ("terrace", "portal", TerraceCenter, true),
                ("bank", "bank", BankPos, false),
                ("auction", "auction", AuctionPos, false),
                ("sanctuary", "nest", SanctuaryCenter, false),
            };
            foreach (var s in ElementShops) list.Add(("shop_" + s.Element, s.Element.ToString(), s.Pos, false));
            return list.ToArray();
        }

        // ---------------------------------------------------------------- helpers

        public static Vector2 V2(Vector3 v) => new Vector2(v.x, v.z);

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

        /// <summary>Signed distance from p to an axis-aligned rectangle (negative inside).</summary>
        public static float RectDistance(Vector2 p, Vector2 c, Vector2 half)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x - c.x) - half.x, Mathf.Abs(p.y - c.y) - half.y);
            return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0);
        }

        public static IEnumerable<Vector2[]> CobbleRoads()
        {
            foreach (var r in Roads) if (r.Style == RoadStyle.Cobble) yield return r.Points;
        }
    }
}
