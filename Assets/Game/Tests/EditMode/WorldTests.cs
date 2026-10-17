using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DragonCompanion.Tests
{
    public class ZoneTests
    {
        static IsleDef Isle(string id, string minRank, string quest = null) => new IsleDef { id = id, element = "Fire", minRank = minRank, unlockQuest = quest, slot = 2 };

        [Test]
        public void TravelRulesFollowRankQuestAndExplorerMode()
        {
            var isles = new Dictionary<string, IsleDef> { { "fire_isle", Isle("fire_isle", "E") }, { "forest_isle", Isle("forest_isle", "F", "q_rank") } };
            var z = new ZoneService(id => isles.TryGetValue(id, out var d) ? d : null);
            bool questDone = false;
            Assert.AreEqual(TravelBlock.RankTooLow, z.CanTravel("fire_isle", Rank.F, q => questDone));
            Assert.AreEqual(TravelBlock.None, z.CanTravel("fire_isle", Rank.E, q => questDone));
            Assert.AreEqual(TravelBlock.QuestNeeded, z.CanTravel("forest_isle", Rank.F, q => questDone));
            questDone = true;
            Assert.AreEqual(TravelBlock.None, z.CanTravel("forest_isle", Rank.F, q => questDone));
            Assert.AreEqual(TravelBlock.UnknownZone, z.CanTravel("nowhere", Rank.S, q => true));
            Assert.AreEqual(TravelBlock.AlreadyThere, z.CanTravel(ZoneService.Mother, Rank.F, q => true));
            z.ExplorerMode = true;
            Assert.AreEqual(TravelBlock.None, z.CanTravel("fire_isle", Rank.F, q => false), "explorer mode opens everything for testing");
        }

        [Test]
        public void DiscoveryHappensOnceAndRestores()
        {
            var z = new ZoneService(id => null);
            int events = 0;
            z.ZoneDiscovered += _ => events++;
            Assert.IsTrue(z.Arrive("forest_isle"));
            Assert.IsFalse(z.Arrive("forest_isle"));
            Assert.AreEqual(1, events);
            Assert.AreEqual("forest_isle", z.Current);
            var copy = new ZoneService(id => null);
            copy.Restore("mother_island", z.Discovered, new[] { "forest_isle" });
            Assert.IsTrue(copy.Discovered.Contains("forest_isle") && copy.Discovered.Contains(ZoneService.Mother));
            Assert.IsTrue(copy.Attuned.Contains("forest_isle"));
        }
    }

    public class FogTests
    {
        [Test]
        public void RevealCountsLandCellsAndRoundTrips()
        {
            var fog = new FogOfWarService();
            // 40 x 40 m square, 4 m cells, left half is land.
            var g = fog.Ensure("isle", 0f, 0f, 40f, 40f, 4f, (x, z) => x < 20f);
            Assert.AreEqual(100, g.W * g.H);
            Assert.AreEqual(50, g.LandCells);
            Assert.AreEqual(0f, fog.ExploredFraction("isle"));
            int added = fog.Reveal("isle", 10f, 20f, 8f);
            Assert.Greater(added, 0);
            float f = fog.ExploredFraction("isle");
            Assert.That(f, Is.GreaterThan(0.1f).And.LessThan(0.6f));
            Assert.AreEqual(0, fog.Reveal("isle", 10f, 20f, 8f), "already revealed cells are not counted twice");
            Assert.IsTrue(fog.IsRevealed("isle", 10f, 20f));
            Assert.IsFalse(fog.IsRevealed("isle", 38f, 38f));
            Assert.AreEqual(1f, fog.CircleFraction("isle", 10f, 20f, 4f), 1e-4f);

            var save = fog.ToSave();
            var copy = new FogOfWarService();
            copy.LoadFrom(save);
            copy.Ensure("isle", 0f, 0f, 40f, 40f, 4f, (x, z) => x < 20f);
            Assert.AreEqual(f, copy.ExploredFraction("isle"), 1e-5f);
            Assert.IsTrue(copy.IsRevealed("isle", 10f, 20f));
        }

        [Test]
        public void ChangedGridSizeStartsFresh()
        {
            var fog = new FogOfWarService();
            fog.Ensure("isle", 0f, 0f, 40f, 40f, 4f, null);
            fog.Reveal("isle", 20f, 20f, 30f);
            var save = fog.ToSave();
            var copy = new FogOfWarService();
            copy.LoadFrom(save);
            copy.Ensure("isle", 0f, 0f, 80f, 80f, 4f, null);
            Assert.AreEqual(0f, copy.ExploredFraction("isle"));
        }
    }

    public class QuestRulesTests
    {
        class Ctx : IQuestContext
        {
            public Rank R = Rank.F;
            public HashSet<string> Zones = new HashSet<string>();
            public Dictionary<string, int> Items = new Dictionary<string, int>();
            public int Points;
            public Rank Rank => R;
            public bool HasDiscovered(string z) => Zones.Contains(z);
            public int ItemCount(string i) => Items.TryGetValue(i, out var n) ? n : 0;
            public bool ConsumeItem(string i, int c) { if (ItemCount(i) < c) return false; Items[i] -= c; return true; }
            public void GrantResearchPoints(int a) => Points += a;
        }

        static QuestObjectiveDef O(string type, string target, int count = 1) => new QuestObjectiveDef { type = type, target = target, count = count, text = type };

        [Test]
        public void PrerequisitesOfferThenAccept()
        {
            var a = new QuestDef { id = "a", objectives = new[] { O("Visit", "x") } };
            var b = new QuestDef { id = "b", giver = "wren", prereqQuests = new[] { "a" }, objectives = new[] { O("Visit", "y") } };
            var c = new QuestDef { id = "c", prereqZone = "forest_isle", autoStart = true, objectives = new[] { O("Visit", "z") } };
            var ctx = new Ctx();
            var qs = new QuestService(new[] { a, b, c }, null, ctx);
            qs.Start("a");
            qs.Refresh();
            Assert.AreEqual(QuestState.Locked, qs.Get("b").State);
            qs.Report(ObjectiveType.Visit, "x");
            Assert.AreEqual(QuestState.Completed, qs.Get("a").State);
            Assert.AreEqual(QuestState.Available, qs.Get("b").State, "offered at the giver once prerequisites are met");
            Assert.IsTrue(qs.Offers("wren"));
            Assert.AreEqual(1, qs.AcceptFrom("wren").Count);
            Assert.AreEqual(QuestState.Active, qs.Get("b").State);
            Assert.AreEqual(QuestState.Locked, qs.Get("c").State);
            ctx.Zones.Add("forest_isle");
            qs.Refresh();
            Assert.AreEqual(QuestState.Active, qs.Get("c").State, "autoStart quests start by themselves");
        }

        [Test]
        public void DefeatAnyMatchesElementZoneAndTags()
        {
            var q = new QuestDef { id = "q", objectives = new[] { O("DefeatAny", "zone:fire_isle", 2), O("DefeatAny", "element:Ice"), O("DefeatAny", "tag:cub") } };
            var qs = new QuestService(new[] { q }, null);
            qs.Start("q");
            qs.ReportDefeat("ember_fox", ElementId.Fire, "fire_isle");
            qs.ReportDefeat("frost_pup", ElementId.Ice, "ice_isle", new[] { "cub" });
            Assert.AreEqual(new[] { 1, 1, 1 }, qs.Get("q").Counts);
            qs.ReportDefeat("magma_beetle", ElementId.Fire, "fire_isle");
            Assert.AreEqual(QuestState.Completed, qs.Get("q").State);
        }

        [Test]
        public void DeliverConsumesOnlyAtTurnIn()
        {
            var q = new QuestDef { id = "q", turnInNpc = "wren", rewardResearch = 2, objectives = new[] { O("Deliver", "shard", 2) } };
            var ctx = new Ctx();
            var qs = new QuestService(new[] { q }, null, ctx);
            qs.Start("q");
            ctx.Items["shard"] = 1;
            qs.Refresh();
            Assert.AreEqual(QuestState.Active, qs.Get("q").State);
            ctx.Items["shard"] = 3;
            qs.Refresh();
            Assert.AreEqual(QuestState.ReadyToTurnIn, qs.Get("q").State);
            ctx.Items["shard"] = 1;   // sold one before handing in
            qs.Refresh();
            Assert.AreEqual(QuestState.Active, qs.Get("q").State, "deliveries track the inventory");
            ctx.Items["shard"] = 2;
            Assert.AreEqual(1, qs.TurnInAt("wren").Count);
            Assert.AreEqual(0, ctx.Items["shard"], "items are handed over at turn-in");
            Assert.AreEqual(2, ctx.Points, "research points rewarded");
        }

        [Test]
        public void RankExploreTalkAndRepeatable()
        {
            var q = new QuestDef { id = "q", objectives = new[] { O("ReachRank", "E"), O("Explore", "forest_isle", 60), O("Talk", "wren") } };
            var r = new QuestDef { id = "r", repeatable = true, prereqQuests = new[] { "q" }, autoStart = true, objectives = new[] { O("CompleteRift", "any") } };
            var ctx = new Ctx();
            var qs = new QuestService(new[] { q, r }, null, ctx);
            qs.Start("q");
            qs.ReportAtLeast(ObjectiveType.Explore, "forest_isle", 35);
            qs.ReportAtLeast(ObjectiveType.Explore, "forest_isle", 20);
            Assert.AreEqual(35, qs.Get("q").Counts[1], "exploration never goes down");
            Assert.AreEqual("q", qs.PendingTalk("wren").quest.Def.id);
            qs.Report(ObjectiveType.Talk, "wren");
            Assert.IsNull(qs.PendingTalk("wren").quest);
            ctx.R = Rank.E;
            qs.ReportAtLeast(ObjectiveType.Explore, "forest_isle", 70);
            qs.Refresh();
            Assert.AreEqual(QuestState.Completed, qs.Get("q").State);
            Assert.AreEqual(QuestState.Active, qs.Get("r").State);
            qs.Report(ObjectiveType.CompleteRift, "any");
            Assert.AreEqual(QuestState.Active, qs.Get("r").State, "repeatable quests come back");
        }

        [Test]
        public void TrackerFollowsTheZoneYouArriveIn()
        {
            var home = new QuestDef { id = "home", objectives = new[] { O("Visit", "x") } };
            var forest = new QuestDef { id = "forest", zone = "forest_isle", objectives = new[] { O("Visit", "y") } };
            var ghost = new QuestDef { id = "ghost", zone = "ghost_isle", objectives = new[] { O("Visit", "z") } };
            var qs = new QuestService(new[] { home, forest, ghost }, null);
            qs.Start("home"); qs.Start("forest"); qs.Start("ghost");
            qs.TrackedId = "forest";
            qs.FollowZone("ghost_isle", "mother_island");
            Assert.AreEqual("ghost", qs.TrackedId, "arriving on Ghost Isle tracks its quest");
            qs.FollowZone("rock_isle", "mother_island");
            Assert.AreEqual("ghost", qs.TrackedId, "no open quest there: the tracker stays put");
            qs.FollowZone("mother_island", "mother_island");
            Assert.AreEqual("home", qs.TrackedId, "quests without a zone belong to Mother Island");
            qs.TrackedId = "forest";
            qs.FollowZone("forest_isle", "mother_island");
            Assert.AreEqual("forest", qs.TrackedId, "a quest of this zone you picked yourself stays tracked");
        }

        [Test]
        public void TrackerFallsBackToAQuestOfTheZoneYouAreIn()
        {
            var forest = new QuestDef { id = "forest", zone = "forest_isle", objectives = new[] { O("Visit", "x") } };
            var hello = new QuestDef { id = "hello", zone = "ghost_isle", objectives = new[] { O("Visit", "y") } };
            var spirits = new QuestDef { id = "spirits", zone = "ghost_isle", objectives = new[] { O("Visit", "z") } };
            var qs = new QuestService(new[] { forest, hello, spirits }, null);
            qs.Start("forest"); qs.Start("hello"); qs.Start("spirits");
            qs.FollowZone("ghost_isle", "mother_island");
            Assert.AreEqual("hello", qs.TrackedId);
            qs.Report(ObjectiveType.Visit, "y");
            Assert.AreEqual("spirits", qs.TrackedId, "when the tracked quest is done, the next one of this isle is tracked, not Forest's");
            qs.Report(ObjectiveType.Visit, "z");
            Assert.AreEqual("forest", qs.TrackedId, "with nothing left on this isle, any open quest");
        }
    }

    public class CombatShapeTests
    {
        static readonly Dictionary<string, AbilityDef> A = new Dictionary<string, AbilityDef>
        {
            { "cone", new AbilityDef { id = "cone", element = "Fire", kind = "Cone", power = 10, cooldown = 1, range = 5, angle = 60, windup = 0.1f } },
            { "line", new AbilityDef { id = "line", element = "Rock", kind = "Line", power = 10, cooldown = 1, range = 8, width = 2, windup = 0.1f } },
            { "multi", new AbilityDef { id = "multi", element = "Forest", kind = "MultiArea", power = 10, cooldown = 1, range = 12, radius = 1.5f, count = 3, spread = 0f, windup = 0.1f } },
            { "shield", new AbilityDef { id = "shield", element = "Ice", kind = "Shield", power = 30, cooldown = 5, duration = 10, windup = 0.1f } },
            { "push", new AbilityDef { id = "push", element = "Air", kind = "Knockback", power = 5, cooldown = 1, radius = 3, knockback = 4, windup = 0.1f } },
            { "leech", new AbilityDef { id = "leech", element = "Neutral", kind = "Melee", power = 20, cooldown = 1, range = 2, windup = 0.1f, healOnHit = 0.5f } },
            { "summon", new AbilityDef { id = "summon", element = "Forest", kind = "Summon", cooldown = 5, windup = 0.1f, summon = "shroomling", count = 2 } }
        };

        static CombatSimulation Sim() => new CombatSimulation(new ElementMatrix(), id => A.TryGetValue(id, out var a) ? a : null, 3);
        static StatBlock S(int hp = 100) => new StatBlock { health = hp, power = 10, defense = 0, mana = 50, stamina = 100 };

        static void Run(CombatSimulation s, float seconds) { for (float t = 0; t < seconds; t += 1f / 30f) s.Step(1f / 30f); }

        [Test]
        public void ConeHitsInFrontOnly()
        {
            var s = Sim();
            var boss = s.Register("b", Faction.Enemy, ElementId.Fire, Rank.F, S(), null);
            var front = s.Register("f", Faction.Player, ElementId.Neutral, Rank.F, S(), null);
            var behind = s.Register("k", Faction.Player, ElementId.Neutral, Rank.F, S(), null);
            boss.Position = Vector3.zero; front.Position = new Vector3(0, 0, 3); behind.Position = new Vector3(0, 0, -3);
            Assert.AreEqual(CastResult.Ok, s.TryCast(boss, "cone", front));
            Run(s, 0.3f);
            Assert.Less(front.Hp, 100);
            Assert.AreEqual(100, behind.Hp);
        }

        [Test]
        public void LineUsesTheAimLockedAtCast()
        {
            var s = Sim();
            var boss = s.Register("b", Faction.Enemy, ElementId.Rock, Rank.F, S(), null);
            var p = s.Register("p", Faction.Player, ElementId.Neutral, Rank.F, S(), null);
            boss.Position = Vector3.zero; p.Position = new Vector3(0, 0, 6);
            Assert.AreEqual(CastResult.Ok, s.TryCast(boss, "line", p));
            p.Position = new Vector3(3.5f, 0, 6);   // side-step out of the corridor during the windup
            Run(s, 0.3f);
            Assert.AreEqual(100, p.Hp, "stepping out of the telegraphed line avoids it");
        }

        [Test]
        public void MultiAreaTelegraphsEveryCircle()
        {
            var s = Sim();
            int circles = 0;
            s.ShapeTelegraphed += t => { if (t.Shape == TelegraphShape.Circle) circles++; };
            var boss = s.Register("b", Faction.Enemy, ElementId.Forest, Rank.F, S(), null);
            var p = s.Register("p", Faction.Player, ElementId.Neutral, Rank.F, S(), null);
            boss.Position = Vector3.zero; p.Position = new Vector3(0, 0, 6);
            Assert.AreEqual(CastResult.Ok, s.TryCast(boss, "multi", p));
            Run(s, 0.3f);
            Assert.AreEqual(3, circles);
            Assert.Less(p.Hp, 100, "hit once even though three circles overlap (spread 0)");
            Assert.Greater(p.Hp, 100 - 3 * 12);
        }

        [Test]
        public void ShieldAbsorbsThenBreaks()
        {
            var s = Sim();
            var e = s.Register("e", Faction.Enemy, ElementId.Ice, Rank.F, S(), null);
            var p = s.Register("p", Faction.Player, ElementId.Neutral, Rank.F, S(), null);
            Assert.AreEqual(CastResult.Ok, s.TryCast(e, "shield"));
            Run(s, 0.2f);
            Assert.AreEqual(30, e.ShieldHp);
            s.ApplyDamage(p, e, A["leech"]);
            Assert.AreEqual(100, e.Hp, "first hit soaked by the shield");
            Assert.Less(e.ShieldHp, 30);
            for (int i = 0; i < 4; i++) s.ApplyDamage(p, e, A["leech"]);
            Assert.AreEqual(0, e.ShieldHp);
            Assert.Less(e.Hp, 100);
        }

        [Test]
        public void KnockbackHealOnHitAndSummonEvents()
        {
            var s = Sim();
            int pushes = 0, summons = 0;
            s.KnockedBack += (t, from, d) => { pushes++; Assert.AreEqual(4f, d); };
            s.SummonRequested += (c, a) => summons++;
            var e = s.Register("e", Faction.Enemy, ElementId.Air, Rank.F, S(), null);
            var p = s.Register("p", Faction.Player, ElementId.Neutral, Rank.F, S(), null);
            e.Position = Vector3.zero; p.Position = new Vector3(1, 0, 0);
            Assert.AreEqual(CastResult.Ok, s.TryCast(e, "push"));
            Run(s, 0.3f);
            Assert.AreEqual(1, pushes);
            Assert.AreEqual(CastResult.Ok, s.TryCast(e, "summon"));
            Run(s, 0.3f);
            Assert.AreEqual(1, summons);
            e.Hp = 50;
            Assert.AreEqual(CastResult.Ok, s.TryCast(e, "leech", p));
            Run(s, 0.3f);
            Assert.Greater(e.Hp, 50, "heal-on-hit returns part of the damage");
        }

        [Test]
        public void BossPhaseThresholds()
        {
            var phases = new[] { new BossPhaseDef { hpBelow = 1f }, new BossPhaseDef { hpBelow = 0.66f }, new BossPhaseDef { hpBelow = 0.33f } };
            Assert.AreEqual(0, BossController.PhaseFor(phases, 1f));
            Assert.AreEqual(0, BossController.PhaseFor(phases, 0.7f));
            Assert.AreEqual(1, BossController.PhaseFor(phases, 0.66f));
            Assert.AreEqual(1, BossController.PhaseFor(phases, 0.4f));
            Assert.AreEqual(2, BossController.PhaseFor(phases, 0.1f));
        }

        [Test]
        public void RankScalesStats()
        {
            GameData.Clear();
            GameData.LoadAll();
            var b = new StatBlock { health = 100, power = 10, defense = 5 };
            var f = GameData.Scaled(b, Rank.F);
            var e = GameData.Scaled(b, Rank.E);
            Assert.AreEqual(100, f.health);
            Assert.Greater(e.health, f.health);
            Assert.Greater(e.power, f.power);
        }
    }

    public class IsleShapeTests
    {
        [Test]
        public void TerracesRampsAndInside()
        {
            GameData.Clear();
            GameData.LoadAll();
            var def = GameData.Isle("forest_isle");
            Assert.IsNotNull(def, "forest isle data");
            var shape = new IsleShape(def);
            Assert.AreEqual(new Vector3(3000f, 0, 0), shape.Origin);
            Vector3 arrival = shape.LocalToWorld(def.arrival.x, def.arrival.z);
            Assert.IsTrue(shape.Inside(arrival, 2f));
            Assert.IsFalse(shape.Inside(shape.LocalToWorld(200f, 0f)));
            var top = def.terraces.OrderBy(t => t.height).Last();
            float h = shape.LocalHeight(new Vector2(top.x, top.z));
            Assert.AreEqual(top.height, h, 1.2f, "plateau top sits at its level height");
            var ramp = def.ramps[0];
            float h0 = shape.LocalHeight(new Vector2(ramp.x0, ramp.z0)), h1 = shape.LocalHeight(new Vector2(ramp.x1, ramp.z1));
            float hm = shape.LocalHeight(new Vector2((ramp.x0 + ramp.x1) * 0.5f, (ramp.z0 + ramp.z1) * 0.5f));
            Assert.Greater(h1 - h0, 2f, "the ramp climbs to the next level");
            Assert.That(hm, Is.GreaterThan(h0 + 0.3f).And.LessThan(h1 - 0.3f), "and climbs gradually");
            Assert.AreEqual(2, shape.LevelAt(new Vector2(top.x, top.z)));
        }
    }

    public class SaveV3Tests
    {
        [Test]
        public void V2SavesMigrate()
        {
            var d = new SaveData { version = 2, xp = 460, fog = null, bankPages = 0, dragonPaths = null, riftHistory = null, zone = null };
            SaveService.Migrate(d);
            Assert.AreEqual(SaveData.CurrentVersion, d.version);
            Assert.AreEqual(3, d.researchPoints, "1 research point per 150 XP already earned");
            Assert.AreEqual(1, d.bankPages);
            Assert.IsNotNull(d.fog);
            Assert.IsNotNull(d.dragonPaths);
            Assert.IsNotNull(d.riftHistory);
            Assert.AreEqual("mother_island", d.zone);
        }

        [Test]
        public void V3FieldsRoundTripThroughJson()
        {
            var d = new SaveData { zone = "forest_isle", trackedQuest = "fi_02_ranger", researchPoints = 4, bankPages = 2, evolutionStage = 1 };
            d.fog.Add(new FogSave { zone = "forest_isle", data = "2x2:Dw==" });
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d));
            Assert.AreEqual("forest_isle", copy.zone);
            Assert.AreEqual("fi_02_ranger", copy.trackedQuest);
            Assert.AreEqual(4, copy.researchPoints);
            Assert.AreEqual(2, copy.bankPages);
            Assert.AreEqual(1, copy.fog.Count);
        }
    }
}

namespace DragonCompanion.Tests
{
    public class SculptTests
    {
        static SdfModel Sample()
        {
            var m = new SdfModel { GroundY = 0.004f };
            m.Ellipsoid(new Vector3(0, 0.5f, 0), new Vector3(0.3f, 0.28f, 0.35f), 0, Color.green, 0.08f);
            m.Ellipsoid(new Vector3(0, 0.95f, 0.1f), new Vector3(0.16f, 0.15f, 0.15f), 1, Color.green, 0.04f);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Cone(new Vector3(0.15f * s, 0.35f, 0), new Vector3(0.17f * s, 0.05f, 0.03f), 0.11f, 0.09f, s > 0 ? 2 : 3, Color.yellow, 0.04f);
                m.Cone(new Vector3(0.36f * s, 0.7f, 0), new Vector3(0.48f * s, 0.3f, 0.1f), 0.09f, 0.1f, 1, Color.green, 0.03f);
            }
            m.PaintEllipsoid(new Vector3(0, 0.45f, 0.25f), new Vector3(0.2f, 0.2f, 0.1f), Color.white, 0.5f);
            return m;
        }

        [Test]
        public void ParallelSculptIsDeterministic()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var a = SdfSculptor.Build(null, Sample(), 4, 110);
            long ms = sw.ElapsedMilliseconds;
            var b = SdfSculptor.Build(null, Sample(), 4, 110);
            Debug.Log($"[SculptTests] {a.Vertices.Length} vertices in {ms} ms");
            Assert.Greater(a.Vertices.Length, 1000);
            Assert.AreEqual(a.Vertices.Length, b.Vertices.Length);
            CollectionAssert.AreEqual(a.Triangles, b.Triangles);
            for (int i = 0; i < a.Vertices.Length; i++)
            {
                Assert.AreEqual(a.Vertices[i], b.Vertices[i]);
                Assert.AreEqual(a.Colors[i], b.Colors[i]);
                Assert.AreEqual(a.Weights[i], b.Weights[i]);
            }
        }
    }
}

namespace DragonCompanion.Tests
{
    public class RankBalanceTests
    {
        static readonly AbilityDef Bolt = new AbilityDef { id = "bolt", element = "Neutral", kind = "Projectile", power = 10, cooldown = 1, range = 10, windup = 0.1f, projectileSpeed = 20 };

        [Test]
        public void EqualRanksFightTheSameAtEveryRankButLowerRanksCannotWin()
        {
            GameData.Clear();
            GameData.LoadAll();
            var sim = new CombatSimulation(new ElementMatrix(), id => Bolt, 7) { RankMultiplier = GameData.RankMultiplier };
            var baseStats = new StatBlock { health = 100, power = 10, defense = 5, mana = 50, stamina = 100 };
            Combatant Make(Rank r, Faction f) => sim.Register(r.ToString(), f, ElementId.Neutral, r, GameData.Scaled(baseStats, r), null);
            float Avg(Combatant a, Combatant t)
            {
                float sum = 0; for (int i = 0; i < 50; i++) sum += sim.ComputeDamage(a, t, Bolt, 1f, out _);
                return sum / 50f;
            }
            var fA = Make(Rank.F, Faction.Player); var fB = Make(Rank.F, Faction.Enemy);
            var aA = Make(Rank.A, Faction.Player); var aB = Make(Rank.A, Faction.Enemy);
            Assert.AreEqual(GameData.Scaled(baseStats, Rank.E).health, 200, "pools double each rank");
            // Equal ranks: hits needed to calm are the same at F and at A.
            float hitsF = fB.MaxHp / Avg(fA, fB), hitsA = aB.MaxHp / Avg(aA, aB);
            Assert.AreEqual(hitsF, hitsA, hitsF * 0.12f, "equal-rank fights take the same number of hits");
            // F against A: hopeless. A against F: one or two hits.
            float hitsUp = aB.MaxHp / Avg(fA, aB);
            float hitsDown = fB.MaxHp / Avg(aA, fB);
            Assert.Greater(hitsUp, hitsF * 100f, "an F team barely scratches an A creature");
            Assert.Less(hitsDown, 1.5f, "an A creature knocks out an F tamer almost at once");
        }
    }
}
