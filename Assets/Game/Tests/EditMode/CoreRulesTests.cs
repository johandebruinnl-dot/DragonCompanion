using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DragonCompanion.Tests
{
    public class InventoryTests
    {
        static ItemDef Def(string id, int stack) => new ItemDef { id = id, displayName = id, type = "Material", stackLimit = stack, value = 1 };

        static InventoryService NewRing()
        {
            var defs = new Dictionary<string, ItemDef>
            {
                { "flower", Def("flower", 20) }, { "gem", Def("gem", 20) }, { "letter", Def("letter", 1) }, { "huge", Def("huge", 99) }
            };
            return new InventoryService(id => id != null && defs.TryGetValue(id, out var d) ? d : null);
        }

        [Test] public void RingHasExactlyTwentySlots() => Assert.AreEqual(20, NewRing().Capacity);

        [Test]
        public void StacksCapAtTwentyAndOverflowIntoNewSlots()
        {
            var ring = NewRing();
            Assert.AreEqual(0, ring.Add("flower", 45));
            Assert.AreEqual(20, ring.Get(0).Count);
            Assert.AreEqual(20, ring.Get(1).Count);
            Assert.AreEqual(5, ring.Get(2).Count);
            Assert.AreEqual(45, ring.Count("flower"));
        }

        [Test]
        public void StackLimitAboveTwentyIsClamped()
        {
            var ring = NewRing();
            ring.Add("huge", 30);
            Assert.AreEqual(20, ring.Get(0).Count);
        }

        [Test]
        public void NonStackablesUseOneSlotEach()
        {
            var ring = NewRing();
            ring.Add("letter", 3);
            Assert.AreEqual(1, ring.Get(0).Count);
            Assert.AreEqual(1, ring.Get(2).Count);
            Assert.AreEqual(17, ring.FreeSlots);
        }

        [Test]
        public void FullRingReportsOverflowAndTryAddAllIsAtomic()
        {
            var ring = NewRing();
            Assert.AreEqual(0, ring.Add("flower", 400));
            Assert.AreEqual(0, ring.FreeSlots);
            Assert.AreEqual(5, ring.Add("gem", 5));
            Assert.IsFalse(ring.TryAddAll("gem", 1));
            Assert.AreEqual(0, ring.Count("gem"));
        }

        [Test]
        public void UnknownItemsAreRejected()
        {
            var ring = NewRing();
            Assert.AreEqual(3, ring.Add("nope", 3));
            Assert.AreEqual(20, ring.FreeSlots);
        }

        [Test]
        public void RemoveIsAllOrNothing()
        {
            var ring = NewRing();
            ring.Add("gem", 3);
            Assert.IsFalse(ring.Remove("gem", 4));
            Assert.AreEqual(3, ring.Count("gem"));
            Assert.IsTrue(ring.Remove("gem", 3));
            Assert.AreEqual(20, ring.FreeSlots);
        }

        [Test]
        public void RemoveAllChecksEveryRequirementFirst()
        {
            var ring = NewRing();
            ring.Add("gem", 2);
            ring.Add("flower", 1);
            var reqs = new List<MaterialRequirement> { new MaterialRequirement { item = "gem", count = 2 }, new MaterialRequirement { item = "flower", count = 2 } };
            Assert.IsFalse(ring.RemoveAll(reqs));
            Assert.AreEqual(2, ring.Count("gem"));
        }

        [Test]
        public void MoveMergesSwapsAndMovesIntoEmpty()
        {
            var ring = NewRing();
            ring.Add("flower", 25);           // slot0 = 20, slot1 = 5
            ring.Add("gem", 1);               // slot2
            Assert.IsTrue(ring.Move(1, 5));   // into empty
            Assert.IsNull(ring.Get(1));
            Assert.AreEqual(5, ring.Get(5).Count);
            Assert.IsTrue(ring.Move(5, 2));   // different item → swap
            Assert.AreEqual("flower", ring.Get(2).ItemId);
            Assert.AreEqual("gem", ring.Get(5).ItemId);
            ring.RemoveAt(0, 3);              // slot0 = 17
            Assert.IsTrue(ring.Move(2, 0));   // merge 5 into 17 → 20, remainder 2 stays
            Assert.AreEqual(20, ring.Get(0).Count);
            Assert.AreEqual(2, ring.Get(2).Count);
        }

        [Test]
        public void SplitNeedsFreeSlot()
        {
            var ring = NewRing();
            ring.Add("flower", 10);
            Assert.IsTrue(ring.Split(0, 4));
            Assert.AreEqual(6, ring.Get(0).Count);
            Assert.AreEqual(4, ring.Get(1).Count);
        }

        [Test]
        public void SaveRoundTripDropsInvalidEntries()
        {
            var ring = NewRing();
            ring.Add("flower", 22);
            ring.Add("letter", 1);
            var data = ring.ToSave();
            data.Add(new SlotSave { slot = 10, item = "unknown", count = 3 });
            data.Add(new SlotSave { slot = 11, item = "gem", count = 99 });
            var copy = NewRing();
            int rejected = copy.LoadFrom(data);
            Assert.AreEqual(1, rejected);
            Assert.AreEqual(22, copy.Count("flower"));
            Assert.AreEqual(1, copy.Count("letter"));
            Assert.AreEqual(20, copy.Get(11).Count);
        }
    }

    public class ProgressionTests
    {
        static RankDef F() => new RankDef
        {
            rank = "F", xpRequired = 100, sameRankWins = 10,
            materials = new[] { new MaterialRequirement { item = "flower", count = 2 } },
            research = new[] { "basics" }, guardianId = "guardian", guardianAvailable = true
        };

        static (ProgressionService, InventoryService) Make()
        {
            var f = F();
            var e = new RankDef { rank = "E", xpRequired = 300, sameRankWins = 10 };
            var p = new ProgressionService(r => r == Rank.F ? f : r == Rank.E ? e : null);
            var item = new ItemDef { id = "flower", stackLimit = 20, type = "Material" };
            var ring = new InventoryService(id => id == "flower" ? item : null);
            return (p, ring);
        }

        [Test]
        public void WeakerOpponentsDoNotCountAsSameRankWins()
        {
            var (p, _) = Make();
            p.Restore(Rank.E, 0, 0, null, null);
            Assert.IsFalse(p.RecordVictory(Rank.F));
            Assert.IsTrue(p.RecordVictory(Rank.E));
            Assert.AreEqual(1, p.SameRankWins);
        }

        [Test]
        public void PromotionNeedsEveryRequirement()
        {
            var (p, ring) = Make();
            ring.Add("flower", 2);
            p.AddXp(100);
            for (int i = 0; i < 9; i++) p.RecordVictory(Rank.F);
            p.Restore(Rank.F, p.Xp, 9, new[] { "basics" }, new[] { "guardian" });
            Assert.IsFalse(p.CanPromote(ring), "9/10 wins must not be enough");
            p.RecordVictory(Rank.F);
            Assert.IsTrue(p.CanPromote(ring));
            Assert.IsTrue(p.TryPromote(ring));
            Assert.AreEqual(Rank.E, p.Rank);
            Assert.AreEqual(0, p.SameRankWins);
            Assert.AreEqual(0, ring.Count("flower"), "materials are consumed");
        }

        [Test]
        public void MissingGuardianBlocksPromotion()
        {
            var (p, ring) = Make();
            ring.Add("flower", 2);
            p.Restore(Rank.F, 500, 10, new[] { "basics" }, null);
            Assert.IsFalse(p.CanPromote(ring));
        }

        [Test]
        public void RankLadderHasTenTiers()
        {
            Assert.AreEqual(10, System.Enum.GetValues(typeof(Rank)).Length);
            Assert.AreEqual(Rank.Legendary, (Rank)9);
        }
    }

    public class QuestTests
    {
        class Sink : IRewardSink
        {
            public int Xp, Coins, Items, Bond;
            public void GrantXp(int a) => Xp += a;
            public void GrantCoins(int a) => Coins += a;
            public int GrantItem(string id, int a) { Items += a; return 0; }
            public void GrantBond(int a) => Bond += a;
        }

        [Test]
        public void ObjectivesAdvanceTurnInAndChain()
        {
            var q1 = new QuestDef { id = "a", turnInNpc = "npc", next = "b", rewardXp = 10, objectives = new[] { new QuestObjectiveDef { type = "Gather", target = "flower", count = 2 } } };
            var q2 = new QuestDef { id = "b", objectives = new[] { new QuestObjectiveDef { type = "Defeat", target = "shroom", count = 1 } }, rewardCoins = 5 };
            var sink = new Sink();
            var qs = new QuestService(new[] { q1, q2 }, sink);
            qs.Start("a");
            qs.Report(ObjectiveType.Gather, "flower");
            Assert.AreEqual(QuestState.Active, qs.Get("a").State);
            qs.Report(ObjectiveType.Gather, "flower", 5);
            Assert.AreEqual(QuestState.ReadyToTurnIn, qs.Get("a").State);
            Assert.AreEqual(2, qs.Get("a").Counts[0], "progress is clamped to the target count");
            Assert.AreEqual(0, qs.TurnInAt("someone_else").Count);
            Assert.AreEqual(1, qs.TurnInAt("npc").Count);
            Assert.AreEqual(10, sink.Xp);
            Assert.AreEqual(QuestState.Active, qs.Get("b").State);
            qs.Report(ObjectiveType.Defeat, "shroom");
            Assert.AreEqual(QuestState.Completed, qs.Get("b").State, "quests without a turn-in NPC auto-complete");
            Assert.AreEqual(5, sink.Coins);
            Assert.IsTrue(qs.AllCompleted);
        }

        [Test]
        public void SaveAndLoadQuestState()
        {
            var q = new QuestDef { id = "a", objectives = new[] { new QuestObjectiveDef { type = "Gather", target = "x", count = 3 } } };
            var qs = new QuestService(new[] { q }, null);
            qs.Start("a");
            qs.Report(ObjectiveType.Gather, "x", 2);
            var data = qs.ToSave();
            var copy = new QuestService(new[] { q }, null);
            copy.LoadFrom(data);
            Assert.AreEqual(QuestState.Active, copy.Get("a").State);
            Assert.AreEqual(2, copy.Get("a").Counts[0]);
        }
    }

    public class CombatTests
    {
        static readonly Dictionary<string, AbilityDef> Abilities = new Dictionary<string, AbilityDef>
        {
            { "bite", new AbilityDef { id = "bite", element = "Caster", kind = "Melee", power = 10, cooldown = 1f, range = 1.5f, windup = 0.2f } },
            { "bolt", new AbilityDef { id = "bolt", element = "Neutral", kind = "Projectile", power = 10, cooldown = 2f, range = 10f, windup = 0.1f, projectileSpeed = 20f, manaCost = 10 } },
            { "puff", new AbilityDef { id = "puff", element = "Forest", kind = "AreaAroundSelf", power = 10, cooldown = 3f, range = 2f, windup = 1f, radius = 2f } }
        };

        static CombatSimulation Sim(ElementMatrix m = null) => new CombatSimulation(m ?? new ElementMatrix(), id => Abilities.TryGetValue(id, out var a) ? a : null, 1);
        static StatBlock Stats(int hp = 100) => new StatBlock { health = hp, power = 10, defense = 0, mana = 50, stamina = 100 };

        [Test]
        public void MeleeDamageAppliesAfterWindupAndRespectsCooldown()
        {
            var sim = Sim();
            var a = sim.Register("a", Faction.Player, ElementId.Forest, Rank.F, Stats());
            var b = sim.Register("b", Faction.Enemy, ElementId.Forest, Rank.F, Stats());
            b.Position = new Vector3(1f, 0, 0);
            Assert.AreEqual(CastResult.Ok, sim.TryCast(a, "bite", b));
            Assert.AreEqual(100, b.Hp, "no damage before the windup completes");
            for (int i = 0; i < 10; i++) sim.Step(1f / 30f);
            Assert.Less(b.Hp, 100);
            Assert.AreEqual(CastResult.Cooldown, sim.TryCast(a, "bite", b));
        }

        [Test]
        public void OutOfRangeAndFriendlyTargetsAreRejected()
        {
            var sim = Sim();
            var a = sim.Register("a", Faction.Player, ElementId.Forest, Rank.F, Stats());
            var friend = sim.Register("f", Faction.Player, ElementId.Forest, Rank.F, Stats());
            var far = sim.Register("e", Faction.Enemy, ElementId.Forest, Rank.F, Stats());
            far.Position = new Vector3(30, 0, 0);
            Assert.AreEqual(CastResult.InvalidTarget, sim.TryCast(a, "bite", friend));
            Assert.AreEqual(CastResult.OutOfRange, sim.TryCast(a, "bite", far));
        }

        [Test]
        public void ProjectileTravelsAndHits()
        {
            var sim = Sim();
            var a = sim.Register("a", Faction.Player, ElementId.Neutral, Rank.F, Stats());
            var b = sim.Register("b", Faction.Enemy, ElementId.Forest, Rank.F, Stats());
            b.Position = new Vector3(8, 0, 0);
            Assert.AreEqual(CastResult.Ok, sim.TryCast(a, "bolt", b));
            Assert.AreEqual(40f, a.Mana, 0.01f);
            for (int i = 0; i < 6; i++) sim.Step(1f / 30f);
            Assert.AreEqual(1, sim.Projectiles.Count, "projectile in flight");
            Assert.AreEqual(100, b.Hp);
            for (int i = 0; i < 30; i++) sim.Step(1f / 30f);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.Less(b.Hp, 100);
        }

        [Test]
        public void TelegraphedAreaCanBeDodgedByMovingOut()
        {
            var sim = Sim();
            var enemy = sim.Register("e", Faction.Enemy, ElementId.Forest, Rank.F, Stats());
            var player = sim.Register("p", Faction.Player, ElementId.Neutral, Rank.F, Stats());
            player.Position = new Vector3(1f, 0, 0);
            Assert.AreEqual(CastResult.Ok, sim.TryCast(enemy, "puff", player));
            player.Position = new Vector3(5f, 0, 0);   // walk out during the windup
            for (int i = 0; i < 40; i++) sim.Step(1f / 30f);
            Assert.AreEqual(100, player.Hp);
        }

        [Test]
        public void ElementMatrixMultipliesDamage()
        {
            var m = new ElementMatrix();
            m.Set(ElementId.Fire, ElementId.Forest, 2f);
            var sim = Sim(m);
            var fire = sim.Register("f", Faction.Player, ElementId.Fire, Rank.F, Stats());
            var plain = sim.Register("n", Faction.Player, ElementId.Ice, Rank.F, Stats());
            var t = sim.Register("t", Faction.Enemy, ElementId.Forest, Rank.F, Stats());
            int strong = sim.ComputeDamage(fire, t, Abilities["bite"], 1f, out float m1);
            int normal = sim.ComputeDamage(plain, t, Abilities["bite"], 1f, out float m2);
            Assert.AreEqual(2f, m1);
            Assert.AreEqual(1f, m2);
            Assert.Greater(strong, normal);
        }

        [Test]
        public void DefeatRaisesEventOnce()
        {
            var sim = Sim();
            int defeated = 0;
            sim.Defeated += (v, k) => defeated++;
            var a = sim.Register("a", Faction.Player, ElementId.Forest, Rank.F, Stats());
            var b = sim.Register("b", Faction.Enemy, ElementId.Forest, Rank.F, Stats(1));
            b.Position = new Vector3(1, 0, 0);
            sim.TryCast(a, "bite", b);
            for (int i = 0; i < 30; i++) sim.Step(1f / 30f);
            Assert.AreEqual(1, defeated);
            Assert.IsFalse(b.Alive);
        }
    }

    public class SaveTests
    {
        [Test]
        public void SaveLoadRoundTripAndBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dc_save_test_" + System.Guid.NewGuid().ToString("N"));
            var svc = new SaveService(dir);
            var d = new SaveData { dragonName = "Sprout", xp = 42, rank = "F", coins = 7 };
            d.ring.Add(new SlotSave { slot = 3, item = "sunpetal", count = 5 });
            Assert.IsTrue(svc.Save(d));
            d.xp = 43;
            Assert.IsTrue(svc.Save(d));
            Assert.IsTrue(File.Exists(svc.BackupPath), "previous save kept as backup");
            var loaded = svc.Load();
            Assert.AreEqual(43, loaded.xp);
            Assert.AreEqual("Sprout", loaded.dragonName);
            Assert.AreEqual(5, loaded.ring[0].count);
            Assert.AreEqual(SaveData.CurrentVersion, loaded.version);
            Directory.Delete(dir, true);
        }

        [Test]
        public void CorruptMainSaveFallsBackToBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dc_save_test_" + System.Guid.NewGuid().ToString("N"));
            var svc = new SaveService(dir);
            svc.Save(new SaveData { xp = 1 });
            svc.Save(new SaveData { xp = 2 });
            File.WriteAllText(svc.SavePath, "{ not json");
            var loaded = svc.Load();
            Assert.IsNotNull(loaded);
            Assert.AreEqual(1, loaded.xp);
            Directory.Delete(dir, true);
        }

        [Test]
        public void MigratesVersionOneSaves()
        {
            var d = JsonUtility.FromJson<SaveData>("{\"version\":1,\"xp\":5,\"discoveredIslands\":[]}");
            SaveService.Migrate(d);
            Assert.AreEqual(SaveData.CurrentVersion, d.version);
            Assert.Contains("mother_island", d.discoveredIslands);
        }
    }

    public class DataTests
    {
        [Test]
        public void GameDataLoadsWithoutWarnings()
        {
            GameData.Clear();
            GameData.LoadAll();
            Assert.AreEqual(8, GameData.Dragons.Count, "all eight starters defined");
            Assert.IsTrue(GameData.Enemies.ContainsKey("shroomling"));
            Assert.AreEqual(10, GameData.Ranks.Count);
            CollectionAssert.IsEmpty(GameData.Warnings, string.Join("; ", GameData.Warnings));
        }
    }
}
