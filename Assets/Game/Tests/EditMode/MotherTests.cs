using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DragonCompanion.Tests
{
    public class RiftServiceTests
    {
        static RiftConfig Config() => new RiftConfig
        {
            firstOpenMin = 60f, firstOpenMax = 90f, intervalMin = 240f, intervalMax = 360f, openSeconds = 180f,
            coinsBase = 25, coinsPerRank = 15, researchBase = 1, researchPerRank = 0.5f, materialKinds = 2, materialMin = 2, materialMax = 4,
            fallbackMaterial = "rift_shard", fallbackPerRank = 1, consolationCoins = 5,
            challenges = new[]
            {
                new RiftChallengeConfig { type = "ResourceRush", title = "Resource Rush", goal = "Collect {n} motes", seconds = 60f, baseTarget = 8, targetPerRank = 2f },
                new RiftChallengeConfig { type = "CreatureGauntlet", title = "Creature Gauntlet", goal = "Calm {n}", seconds = 100f, baseTarget = 3, targetPerRank = 1f },
                new RiftChallengeConfig { type = "Survive", title = "Dodge Dance", goal = "Dodge for {s} seconds", seconds = 45f, baseTarget = 3 },
            }
        };

        static RiftService Service(int seed = 7, Rank rank = Rank.F)
        {
            int n = 0;
            return new RiftService(Config(), seed) { PickSpot = _ => (true, 10f + n++, 20f), CurrentRank = () => rank };
        }

        [Test]
        public void FirstFissureOpensAfterItsDelayAndClosesAfterThreeMinutes()
        {
            var s = Service();
            Assert.That(s.NextOpenIn, Is.InRange(60f, 90f));
            int opened = 0, closed = 0;
            s.Opened += _ => opened++;
            s.Closed += _ => closed++;
            s.Tick(59f, true);
            Assert.IsNull(s.Current, "not before the first delay");
            s.Tick(31f, true);
            Assert.IsNotNull(s.Current);
            Assert.AreEqual(1, opened);
            Assert.AreEqual(180f, s.Current.TimeLeft, 0.001f);
            s.Tick(179f, true);
            Assert.IsNotNull(s.Current, "still open just before three minutes");
            s.Tick(1.5f, true);
            Assert.IsNull(s.Current, "sealed after three minutes");
            Assert.AreEqual(1, closed);
            Assert.That(s.NextOpenIn, Is.InRange(240f, 360f), "next fissure in 4-6 minutes");
        }

        [Test]
        public void TimerOnlyRunsWhenAllowedAndRetriesWithoutASpot()
        {
            var s = new RiftService(Config(), 3) { PickSpot = _ => (false, 0f, 0f) };
            s.Tick(500f, false);
            Assert.IsNull(s.Current);
            Assert.That(s.NextOpenIn, Is.GreaterThan(0f), "paused while you can't receive a rift (travelling, other zone)");
            s.Tick(500f, true);
            Assert.IsNull(s.Current, "no valid spot: nothing opens");
            Assert.AreEqual(10f, s.NextOpenIn, 0.001f, "tries again soon");
        }

        [Test]
        public void IntervalsStayWithinFourToSixMinutes()
        {
            var s = Service(11);
            for (int i = 0; i < 40; i++)
            {
                s.Open();
                s.Close();
                Assert.That(s.NextOpenIn, Is.InRange(240f, 360f));
            }
        }

        [Test]
        public void EnteredFissureStaysUntilTheRunEnds()
        {
            var s = Service();
            s.Open(ElementId.Fire, RiftChallenge.ResourceRush);
            var run = s.Enter();
            Assert.IsTrue(s.Current.Entered);
            s.Tick(1000f, true);
            Assert.IsNotNull(s.Current, "an entered rift never times out while you're inside");
            Assert.AreEqual(RiftChallenge.ResourceRush, run.Challenge);
            Assert.IsNull(s.Open(), "only one fissure at a time");
        }

        [Test]
        public void ElementIsRandomAndRankFollowsTheTamer()
        {
            var seen = new HashSet<ElementId>();
            var kinds = new HashSet<RiftChallenge>();
            var s = Service(5, Rank.D);
            for (int i = 0; i < 200; i++)
            {
                var r = s.Open();
                seen.Add(r.Element);
                kinds.Add(r.Challenge);
                Assert.AreEqual(Rank.D, r.Rank);
                s.Close();
            }
            Assert.AreEqual(8, seen.Count, "every element shows up");
            Assert.AreEqual(3, kinds.Count, "every challenge type shows up");
        }

        [Test]
        public void DifficultyScalesWithRank()
        {
            var c = Config();
            Assert.AreEqual(8, RiftService.TargetFor(c, RiftChallenge.ResourceRush, Rank.F));
            Assert.AreEqual(12, RiftService.TargetFor(c, RiftChallenge.ResourceRush, Rank.D));
            Assert.AreEqual(3, RiftService.TargetFor(c, RiftChallenge.CreatureGauntlet, Rank.F));
            Assert.AreEqual(5, RiftService.TargetFor(c, RiftChallenge.CreatureGauntlet, Rank.D));
            Assert.Greater(RiftService.HazardInterval(c, Rank.F), RiftService.HazardInterval(c, Rank.B));
            Assert.GreaterOrEqual(RiftService.HazardInterval(c, Rank.Legendary), c.hazardEveryMin, "never faster than the minimum");
            c.hazardEveryPerRank = -0.5f;
            Assert.AreEqual(c.hazardEveryMin, RiftService.HazardInterval(c, Rank.Legendary), 0.001f, "clamped to the minimum");
            var s = Service(1, Rank.D);
            s.Open(ElementId.Ice, RiftChallenge.ResourceRush);
            Assert.AreEqual(12, s.Enter().Target);
        }

        [Test]
        public void ResourceRushIsWonByCollectingEnoughBeforeTimeRunsOut()
        {
            var s = Service();
            s.Open(ElementId.Air, RiftChallenge.ResourceRush);
            var run = s.Enter();
            Assert.IsFalse(run.Score(), "nothing counts before the countdown ends");
            run.Begin();
            Assert.AreEqual(60f, run.TimeLeft, 0.001f);
            bool ended = false;
            run.Ended += _ => ended = true;
            for (int i = 0; i < 7; i++) run.Score();
            run.Tick(30f);
            Assert.IsFalse(run.Finished);
            run.Score();
            Assert.IsTrue(run.Finished && run.Success && ended);
            Assert.AreEqual("Air:ResourceRush:won", RiftService.HistoryEntry(run));
        }

        [Test]
        public void GauntletIsLostWhenTimeRunsOut()
        {
            var s = Service();
            s.Open(ElementId.Rock, RiftChallenge.CreatureGauntlet);
            var run = s.Enter();
            run.Begin();
            run.Score(2);
            run.Tick(101f);
            Assert.IsTrue(run.Finished);
            Assert.IsFalse(run.Success);
        }

        [Test]
        public void SurviveIsWonByLastingAndLostWhenShieldsRunOut()
        {
            var s = Service();
            s.Open(ElementId.Ghost, RiftChallenge.Survive);
            var run = s.Enter();
            Assert.AreEqual(3, run.MaxShields);
            run.Begin();
            run.Hit();
            run.Tick(46f);
            Assert.IsTrue(run.Finished && run.Success, "survived 45 s with shields left");
            s.Close();
            s.Open(ElementId.Ghost, RiftChallenge.Survive);
            var run2 = s.Enter();
            run2.Begin();
            run2.Hit(); run2.Hit();
            Assert.IsFalse(run2.Finished);
            run2.Hit();
            Assert.IsTrue(run2.Finished);
            Assert.IsFalse(run2.Success);
            Assert.IsFalse(run2.Score(), "survive has no score");
        }

        [Test]
        public void RewardsPayCoinsResearchAndElementMaterials()
        {
            var c = Config();
            var rng = new System.Random(4);
            var rift = new RiftInstance { Element = ElementId.Forest, Rank = Rank.F };
            var pool = new List<string> { "sunpetal", "dewleaf", "verdant_shard" };
            var r = RiftService.RewardFor(c, rift, true, pool, rng);
            Assert.AreEqual(25, r.Coins);
            Assert.AreEqual(1, r.Research);
            Assert.AreEqual(2, r.Items.Count);
            Assert.AreNotEqual(r.Items[0].item, r.Items[1].item, "two different materials");
            Assert.IsTrue(r.Items.All(i => pool.Contains(i.item) && i.count >= 2 && i.count <= 4));
            rift.Rank = Rank.C;
            var high = RiftService.RewardFor(c, rift, true, pool, rng);
            Assert.AreEqual(25 + 15 * 3, high.Coins, "coins grow with rank");
            Assert.AreEqual(2, high.Research);
            var none = RiftService.RewardFor(c, rift, true, new List<string>(), rng);
            Assert.AreEqual(1, none.Items.Count);
            Assert.AreEqual("rift_shard", none.Items[0].item, "isles not built yet: the rift crystal stands in");
            var lost = RiftService.RewardFor(c, rift, false, pool, rng);
            Assert.AreEqual(5, lost.Coins);
            Assert.AreEqual(0, lost.Research);
            Assert.AreEqual(0, lost.Items.Count);
        }

        [Test]
        public void RiftMaterialsAreCommonMaterialsOfTheElement()
        {
            var items = new[]
            {
                new ItemDef { id = "a", type = "Material", element = "Fire", rarity = "Common" },
                new ItemDef { id = "b", type = "Material", element = "Fire", rarity = "Uncommon" },
                new ItemDef { id = "c", type = "Material", element = "Fire", rarity = "Rare" },
                new ItemDef { id = "d", type = "Food", element = "Fire", rarity = "Common" },
                new ItemDef { id = "e", type = "Material", element = "Ice", rarity = "Common" },
            };
            CollectionAssert.AreEqual(new[] { "a", "b" }, RiftService.MaterialsFor(ElementId.Fire, items));
        }

        [Test]
        public void RiftConfigLoadsFromData()
        {
            var ta = Resources.Load<TextAsset>("Data/rifts");
            Assert.IsNotNull(ta, "Resources/Data/rifts.json");
            var c = JsonUtility.FromJson<RiftConfig>(ta.text);
            Assert.AreEqual(240f, c.intervalMin);
            Assert.AreEqual(360f, c.intervalMax);
            Assert.AreEqual(180f, c.openSeconds);
            Assert.AreEqual(60f, c.Challenge(RiftChallenge.ResourceRush).seconds);
            Assert.AreEqual(45f, c.Challenge(RiftChallenge.Survive).seconds);
            Assert.AreEqual(3, c.challenges.Length);
            Assert.GreaterOrEqual(c.arenaSlot, 12, "rift pockets live in slots 12 and up");
        }
    }

    public class MotherIslandTests
    {
        [SetUp]
        public void Load()
        {
            GameData.Clear();
            GameData.LoadAll();
        }

        static InventoryService Inv(int slots) => new InventoryService(GameData.Item, slots);

        [Test]
        public void DepositUsesOnlyUnlockedPagesAndMergesStacks()
        {
            var ring = Inv(20); var bank = Inv(60);
            ring.Add("sunpetal", 15);
            bank.Add("sunpetal", 10);
            int moved = BankLedger.Deposit(ring, bank, 0, 20);
            Assert.AreEqual(15, moved);
            Assert.AreEqual(25, bank.Count("sunpetal"));
            Assert.AreEqual(20, bank.Get(0).Count, "existing stack topped up first");
            Assert.AreEqual(0, ring.Count("sunpetal"));
            // Fill page 1: the next deposit can't spill into locked page 2.
            bank.Clear();
            for (int i = 0; i < 20; i++) bank.Add("honey_cake", 20);
            ring.Add("dewleaf", 5);
            Assert.AreEqual(0, BankLedger.Deposit(ring, bank, 0, 20));
            Assert.AreEqual(5, ring.Count("dewleaf"));
            Assert.IsNull(bank.Get(20), "locked slots untouched");
            Assert.AreEqual(5, BankLedger.Deposit(ring, bank, 0, 40), "page 2 unlocked");
            Assert.AreEqual(5, bank.Get(20).Count);
        }

        [Test]
        public void WithdrawMovesWhatFits()
        {
            var ring = Inv(20); var bank = Inv(60);
            bank.Add("glowcap", 12);
            for (int i = 0; i < 19; i++) ring.Add("honey_cake", 20);
            ring.Add("glowcap", 15);
            Assert.AreEqual(5, BankLedger.Withdraw(bank, ring, 0), "only five fit on the existing stack");
            Assert.AreEqual(7, bank.Count("glowcap"));
            Assert.AreEqual(20, ring.Count("glowcap"));
        }

        [Test]
        public void DepositAllIsAllOrNothing()
        {
            var ring = Inv(20); var bank = Inv(60);
            ring.Add("sunpetal", 5);
            ring.Add("academy_letter", 1);
            ring.Add("dewleaf", 3);
            for (int i = 0; i < 19; i++) bank.Add("honey_cake", 20);
            string ringBefore = string.Join(",", ring.ToSave().Select(x => x.slot + x.item + x.count));
            string bankBefore = string.Join(",", bank.ToSave().Select(x => x.slot + x.item + x.count));
            bool ok = BankLedger.DepositAll(ring, bank, 20, GameSession.CanBank, out int moved, out string blocked);
            Assert.IsFalse(ok);
            Assert.AreEqual(0, moved);
            Assert.IsNotNull(blocked);
            Assert.AreEqual(ringBefore, string.Join(",", ring.ToSave().Select(x => x.slot + x.item + x.count)), "ring untouched");
            Assert.AreEqual(bankBefore, string.Join(",", bank.ToSave().Select(x => x.slot + x.item + x.count)), "bank untouched");
            ok = BankLedger.DepositAll(ring, bank, 40, GameSession.CanBank, out moved, out blocked);
            Assert.IsTrue(ok);
            Assert.AreEqual(8, moved);
            Assert.AreEqual(1, ring.Count("academy_letter"), "quest items stay with you");
            Assert.AreEqual(0, ring.Count("sunpetal") + ring.Count("dewleaf"));
            Assert.AreEqual(5, bank.Count("sunpetal"));
            Assert.AreEqual(3, bank.Count("dewleaf"));
        }

        [Test]
        public void BankPagesAreThreeOfTwentyWithOwnerPrices()
        {
            var ta = Resources.Load<TextAsset>("Data/shops");
            var cfg = JsonUtility.FromJson<ShopsBank>(ta.text).bank;
            Assert.AreEqual(20, cfg.pageSize);
            Assert.AreEqual(3, cfg.maxPages);
            Assert.AreEqual(100, cfg.PriceOf(2));
            Assert.AreEqual(250, cfg.PriceOf(3));
            Assert.AreEqual(60, BankLedger.UnlockedSlots(3));
            Assert.AreEqual(20, BankLedger.UnlockedSlots(0), "at least one page");
        }

        [System.Serializable] class ShopsBank { public BankConfig bank; }

        [Test]
        public void AuctionRotationIsDeterministicAndChanges()
        {
            var pool = GameData.Shops["auction_house"];
            var a = AuctionRules.Rotation(pool, 4, 6, 0.2f, GameData.Item);
            var b = AuctionRules.Rotation(pool, 4, 6, 0.2f, GameData.Item);
            var c = AuctionRules.Rotation(pool, 5, 6, 0.2f, GameData.Item);
            Assert.AreEqual(6, a.Count);
            CollectionAssert.AreEqual(a.Select(x => x.Item + x.Price), b.Select(x => x.Item + x.Price));
            CollectionAssert.AreNotEqual(a.Select(x => x.Item + x.Price), c.Select(x => x.Item + x.Price));
            Assert.IsTrue(a.All(x => GameData.Item(x.Item) != null && x.Price > 0 && x.Count >= 1));
            Assert.AreEqual(a.Count, a.Select(x => x.Item).Distinct().Count(), "no duplicate listings");
        }

        [Test]
        public void ShopsHaveKeepersAndExistingStock()
        {
            foreach (var site in MotherIslandLayout.ElementShops)
            {
                Assert.IsTrue(GameData.Shops.TryGetValue(site.ShopId, out var shop), site.ShopId);
                Assert.AreEqual(site.Element, GameData.ParseElement(shop.element));
                Assert.IsTrue(GameData.Npcs.TryGetValue(site.Keeper, out var keeper), site.Keeper);
                Assert.AreEqual("shop:" + site.ShopId, keeper.service);
                Assert.That(shop.stock.Length, Is.InRange(1, 6), "fits the shop panel");
            }
            foreach (var s in GameData.Shops.Values)
                foreach (var e in s.stock)
                    Assert.IsNotNull(GameData.Item(e.item), $"{s.id} sells unknown item {e.item}");
            Assert.IsTrue(GameData.Shops["bank_counter"].stock.Any(e => GameData.Item(e.item).Type == ItemType.Consumable), "the bank counter sells potions");
            foreach (var id in new[] { "banker", "auctioneer", "portal_warden", "caretaker" }) Assert.IsTrue(GameData.Npcs.ContainsKey(id), id);
            Assert.AreEqual("bank", GameData.Npcs["banker"].service);
            Assert.AreEqual("auction", GameData.Npcs["auctioneer"].service);
            Assert.AreEqual("portal", GameData.Npcs["portal_warden"].service);
        }

        [Test]
        public void MotherQuestsJoinAnOldSaveAfterThePortalQuest()
        {
            var service = new QuestService(GameData.QuestOrder, null);
            // An existing save from before the expansion: the tutorial chain done up to q_portal, no q_m_* entries.
            var save = new List<QuestSave>();
            foreach (var id in new[] { "q_welcome", "q_petals", "q_bond", "q_shroom", "q_academy", "q_rank", "q_portal" })
                save.Add(new QuestSave { id = id, state = "Completed", counts = new int[GameData.Quests[id].objectives.Length] });
            service.LoadFrom(save);
            service.Refresh();
            foreach (var id in new[] { "q_m_bank", "q_m_shops", "q_m_terrace", "q_m_care" })
                Assert.AreEqual(QuestState.Available, service.Get(id).State, id);
            Assert.AreEqual(QuestState.Locked, service.Get("q_m_rift").State, "the rift quest follows the attunement");
            service.AcceptFrom("portal_warden");
            service.Report(ObjectiveType.Visit, "terrace_attune");
            Assert.AreEqual(QuestState.Completed, service.Get("q_m_terrace").State);
            Assert.AreEqual(QuestState.Available, service.Get("q_m_rift").State);
            service.AcceptFrom("portal_warden");
            service.Report(ObjectiveType.CompleteRift, "any");
            Assert.AreEqual(QuestState.ReadyToTurnIn, service.Get("q_m_rift").State);
        }

        [Test]
        public void IslandOutlineOnlyGrows()
        {
            // Every original place, gather spot and creature home stays inside, and the new districts fit.
            foreach (var p in MotherIslandLayout.SunpetalSpots.Concat(MotherIslandLayout.DewleafSpots).Concat(MotherIslandLayout.ShardSpots).Concat(MotherIslandLayout.ShroomlingHomes))
                Assert.IsTrue(IslandBuilder.InsideMother(p, 1f), p.ToString());
            foreach (var p in new[] { MotherIslandLayout.AcademyPos, MotherIslandLayout.ShopPos, MotherIslandLayout.OverlookCenter, MotherIslandLayout.ScaleChartPos, MotherIslandLayout.NoticeBoardPos })
                Assert.IsTrue(IslandBuilder.InsideMother(p, 4f), p.ToString());
            foreach (var s in MotherIslandLayout.ElementShops) Assert.IsTrue(IslandBuilder.InsideMother(s.Pos, 7f), s.ShopId);
            Assert.IsTrue(IslandBuilder.InsideMother(MotherIslandLayout.TerraceCenter, MotherIslandLayout.TerraceRadius + 3f), "terrace");
            Assert.IsTrue(IslandBuilder.InsideMother(MotherIslandLayout.BankPos, 6f), "bank");
            Assert.IsTrue(IslandBuilder.InsideMother(MotherIslandLayout.SanctuaryCenter, MotherIslandLayout.PaddockRadius + 3f), "sanctuary");
            Assert.Greater(IslandBuilder.MaxRadius, 60f);
        }

        [Test]
        public void TerraceIsRaisedWithWalkableStairs()
        {
            var t = MotherIslandLayout.TerraceCenter;
            Assert.AreEqual(MotherIslandLayout.TerraceHeight, IslandBuilder.MotherHeight(t.x, t.z), 0.05f);
            var ramp = MotherIslandLayout.TerraceStairs;
            float prev = IslandBuilder.MotherHeight(ramp.Bottom.x, ramp.Bottom.y);
            Assert.Less(prev, 0.6f, "stairs start at ground level");
            for (int i = 1; i <= 20; i++)
            {
                Vector2 p = Vector2.Lerp(ramp.Bottom, ramp.Top, i / 20f);
                float h = IslandBuilder.MotherHeight(p.x, p.y);
                Assert.GreaterOrEqual(h, prev - 0.02f, "the stairs only go up");
                Assert.Less(h - prev, 0.4f, "no step too steep to walk");
                prev = h;
            }
            Assert.AreEqual(MotherIslandLayout.TerraceHeight, prev, 0.1f);
            for (int slot = 1; slot <= 8; slot++)
            {
                var p = MotherIslandLayout.ArchPos(slot);
                Assert.AreEqual(MotherIslandLayout.TerraceHeight, IslandBuilder.MotherHeight(p.x, p.z), 0.08f, "arch " + slot + " on the terrace");
            }
        }

        [Test]
        public void RiftZonesStayOutOfTheIsleList()
        {
            var rift = new RiftInstance { Number = 3, Element = ElementId.Fire, Rank = Rank.E, Seed = 42 };
            var def = RiftBuilder.ArenaDef(rift, new RiftConfig(), "Resource Rush", "Collect motes");
            Assert.AreEqual("rift_3", def.id);
            Assert.GreaterOrEqual(def.slot, 12);
            Assert.AreEqual("rift", def.kit);
            Assert.AreEqual(1, def.landmasses.Length);
            Assert.IsTrue(GameSession.IsRiftZone(def.id));
            Assert.IsFalse(GameSession.IsRiftZone("fire_isle"));
            Assert.IsFalse(GameData.IsleOrder.Any(i => GameSession.IsRiftZone(i.id)));
        }
    }

    public class RiftMeadowTests
    {
        /// <summary>
        /// Why a meadow centre would not make an open rift spot (null = fine), checked with the static layout only.
        /// Margins cover GameSession.ValidRiftSpot plus the ±1 m jitter of a picked spot: 6 m from the shore, the
        /// plaza / glade / terrace / sanctuary rings, roads +3 m, a 4 m clear circle (buildings, ponds) and NPCs 7 m.
        /// </summary>
        public static string MeadowProblem(Vector2 p)
        {
            float th = Mathf.Atan2(p.y, p.x);
            if (p.magnitude > IslandBuilder.OutlineRadius(th) - 7.5f) return "near the shore";
            // The boundary wall (0.9 m inside the outline) can come closer than straight out where the outline has a notch.
            for (int i = 0; i < 720; i++)
            {
                float a = i / 720f * Mathf.PI * 2f, r = IslandBuilder.OutlineRadius(a) - 0.9f;
                if ((new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r - p).magnitude < 6.8f) return "near the boundary wall";
            }
            if (p.magnitude < 14.5f) return "plaza";
            if ((p - MotherIslandLayout.V2(MotherIslandLayout.GladeCenter)).magnitude < 18.5f) return "glade";
            if ((p - MotherIslandLayout.V2(MotherIslandLayout.TerraceCenter)).magnitude < 19.5f) return "terrace";
            if ((p - MotherIslandLayout.V2(MotherIslandLayout.SanctuaryCenter)).magnitude < 12.5f) return "sanctuary";
            foreach (var road in MotherIslandLayout.Roads)
                if (MotherIslandLayout.DistanceToPath(p, road.Points) < road.Width * 0.5f + 4.5f) return "road " + road.Id;
            foreach (var pad in MotherIslandLayout.Pads)
                if (pad.Id != "meadow" && pad.ReserveDistance(p) < 5.5f) return "pad " + pad.Id;
            foreach (var r in MotherIslandLayout.Ramps)
                if (MotherIslandLayout.DistanceToPath(p, new[] { r.Bottom, r.Top }) < r.Width * 0.5f + 5.5f) return "ramp";
            foreach (float deg in new[] { 82f, 236f, 128f })
            {
                float a = deg * Mathf.Deg2Rad, R = IslandBuilder.OutlineRadius(a);
                if ((p - new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (R - 3f)).magnitude < 7.5f) return "waterfall pond";
            }
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
            foreach (var f in typeof(MotherIslandLayout).GetFields(F))
                if (f.FieldType == typeof(Vector3) && f.Name.EndsWith("Pos") && (MotherIslandLayout.V2((Vector3)f.GetValue(null)) - p).magnitude < 8.5f) return "near " + f.Name;
            foreach (var pr in typeof(MotherIslandLayout).GetProperties(F))
                if (pr.PropertyType == typeof(Vector3) && pr.Name.EndsWith("Pos") && (MotherIslandLayout.V2((Vector3)pr.GetValue(null)) - p).magnitude < 8.5f) return "near " + pr.Name;
            foreach (var site in MotherIslandLayout.ElementShops)
                if ((MotherIslandLayout.V2(site.Front) - p).magnitude < 8.5f) return "near " + site.ShopId + " door";
            return null;
        }

        [Test]
        public void RiftMeadowsAreOpenGround()
        {
            var bad = MotherIslandLayout.Meadows.Select(m => (m, why: MeadowProblem(m))).Where(x => x.why != null).Select(x => x.m + " " + x.why).ToList();
            Assert.IsEmpty(bad, "meadows that can't host a fissure: " + string.Join(" | ", bad));
            Assert.GreaterOrEqual(MotherIslandLayout.Meadows.Length, 6, "enough meadows for variety");
            for (int i = 0; i < MotherIslandLayout.Meadows.Length; i++)
            for (int j = i + 1; j < MotherIslandLayout.Meadows.Length; j++)
                Assert.Greater((MotherIslandLayout.Meadows[i] - MotherIslandLayout.Meadows[j]).magnitude, 2f * MotherIslandLayout.MeadowRadius - 2f, "meadows overlap");
        }
    }

    public class RiftRankTests
    {
        /// <summary>
        /// Rank doubling (ranks.json statMultiplier): gauntlet creatures are spawned at the rift's rank, which is the
        /// tamer's rank, so a rift is the same fight at every rank: same hits to calm a creature, same hits it needs
        /// to knock the tamer out.
        /// </summary>
        [Test]
        public void RiftGauntletIsTheSameFightAtEveryRank()
        {
            GameData.Clear();
            GameData.LoadAll();
            var sim = new CombatSimulation(new ElementMatrix(), GameData.Ability, 7) { RankMultiplier = GameData.RankMultiplier };
            var bolt = GameData.Ability("spark_bolt");
            Assert.IsNotNull(bolt);
            float Avg(Combatant a, Combatant t, AbilityDef ab)
            {
                float sum = 0; for (int i = 0; i < 60; i++) sum += sim.ComputeDamage(a, t, ab, 1f, out _);
                return Mathf.Max(0.01f, sum / 60f);
            }
            var baseDef = GameData.Enemies["shroomling"];
            var bite = GameData.Ability(baseDef.attackAbility);
            Assert.IsNotNull(bite, "the creature's basic attack");
            (float calm, float faint) Fight(Rank r)
            {
                var def = GameSession.AtRiftRank(baseDef, r);
                Assert.AreEqual(r, def.Rank, "cloned at the rift's rank");
                var tamer = sim.Register("tamer", Faction.Player, ElementId.Neutral, r, GameData.Scaled(GameSession.PlayerStats, r), null);
                var c = sim.Register(def.displayName, Faction.Enemy, def.Element, def.Rank, GameData.Scaled(def.stats, def.Rank), null, def.id);
                return (c.MaxHp / Avg(tamer, c, bolt), tamer.MaxHp / Avg(c, tamer, bite));
            }
            var f = Fight(Rank.F);
            foreach (var r in new[] { Rank.E, Rank.D, Rank.C, Rank.B, Rank.A })
            {
                var x = Fight(r);
                Assert.AreEqual(f.calm, x.calm, f.calm * 0.15f, $"spark bolts to calm a rank {r} rift creature");
                Assert.AreEqual(f.faint, x.faint, f.faint * 0.15f, $"bites to knock out a rank {r} tamer");
                foreach (ElementId e in System.Enum.GetValues(typeof(ElementId)))
                {
                    if (e == ElementId.Neutral) continue;
                    var pool = GameSession.RiftCreatures(e, r);
                    Assert.IsNotEmpty(pool, $"a {e} rift at rank {r} has creatures");
                    Assert.IsTrue(pool.All(d => !d.isBoss && GameSession.AtRiftRank(d, r).Rank == r));
                }
            }
            Assert.Less(f.calm, 12f, "an F tamer calms a rift creature in a handful of bolts");
            Assert.Greater(f.faint, 4f, "and survives a few bites");
            // The original definitions are never changed by the rank clones.
            Assert.AreEqual(Rank.F, GameData.Enemies["shroomling"].Rank);
        }
    }
}
