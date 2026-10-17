using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DragonCompanion.Tests
{
    public class ResearchTests
    {
        Rank _rank;
        int _studies;
        Dictionary<string, int> _items;

        ResearchService NewService()
        {
            GameData.Clear();
            GameData.LoadAll();
            _rank = Rank.F;
            _studies = 1;
            _items = new Dictionary<string, int>();
            return new ResearchService(() => _rank, () => _studies);
        }

        int Count(string id) => _items.TryGetValue(id, out var n) ? n : 0;
        bool Take(string id, int n) { if (Count(id) < n) return false; _items[id] -= n; return true; }

        [Test]
        public void EveryElementHasFourDragonPathsAndTamerHasFour()
        {
            NewService();
            foreach (var e in GameData.StarterElements) Assert.AreEqual(4, ResearchCatalog.DragonPaths(e).Count(), e.ToString());
            Assert.AreEqual(4, ResearchCatalog.TamerPaths().Count());
        }

        [Test]
        public void AtMostTwoPathsAndStepsInOrder()
        {
            var r = NewService();
            var paths = ResearchCatalog.DragonPaths(ElementId.Forest).ToList();
            Assert.IsTrue(r.Choose(paths[0]));
            Assert.IsTrue(r.Choose(paths[1]));
            Assert.IsFalse(r.Choose(paths[2]), "a third path is refused");
            Assert.IsFalse(r.CanLearn(paths[0], 0, Count, out _), "needs points and materials");
            r.AddPoints(10);
            _items[paths[0].material] = 20;
            Assert.IsFalse(r.CanLearn(paths[0], 1, Count, out _), "step II needs step I first");
            Assert.IsTrue(r.Learn(paths[0], 0, Count, Take));
            Assert.AreEqual(9, r.Points);
            Assert.AreEqual(18, Count(paths[0].material));
            Assert.IsFalse(r.CanLearn(paths[0], 1, Count, out string why), "step II needs rank E");
            StringAssert.Contains("rank", why);
            _rank = Rank.E;
            Assert.IsTrue(r.Learn(paths[0], 1, Count, Take));
            _rank = Rank.D;
            _studies = 1;
            Assert.IsFalse(r.CanLearn(paths[0], 2, Count, out why), "step III needs two studies");
            _studies = 2;
            Assert.IsTrue(r.Learn(paths[0], 2, Count, Take));
        }

        [Test]
        public void BonusesVariantsAndRespec()
        {
            var r = NewService();
            var offense = ResearchCatalog.DragonPaths(ElementId.Forest).First(p => p.role == "Offense");
            r.Choose(offense);
            r.AddPoints(10);
            _items[offense.material] = 20;
            _rank = Rank.E;
            r.Learn(offense, 0, Count, Take);
            Assert.AreEqual(1, r.Bonus(false).power);
            Assert.AreEqual(0, r.Bonus(true).power, "tamer side unaffected");
            Assert.AreEqual(0, r.Unlocked(false).Count);
            r.Learn(offense, 1, Count, Take);
            var v = r.Unlocked(false).Single();
            Assert.IsNull(r.EquippedOn("dragonSkill"), "variants are never switched on by themselves");
            Assert.IsFalse(r.Equip("spark_bolt", v.id), "a dragon variant can't go on the tamer's spell");
            Assert.IsTrue(r.Equip(ResearchService.SlotFor(v), v.id));
            Assert.AreEqual(v, r.EquippedOn("dragonSkill"));
            int pointsBefore = r.Points;
            int refund = r.Respec(false);
            Assert.AreEqual(1 + 2, refund, "step I + step II points come back");
            Assert.AreEqual(pointsBefore + refund, r.Points);
            Assert.AreEqual(0, r.DragonPaths.Count);
            Assert.IsNull(r.EquippedOn("dragonSkill"));
            Assert.AreEqual(0, r.Bonus(false).power);
        }

        [Test]
        public void SaveRoundTrip()
        {
            var r = NewService();
            var guard = ResearchCatalog.DragonPaths(ElementId.Fire).First(p => p.role == "Guard");
            var scholar = ResearchCatalog.TamerPaths().First(p => p.id == "tamer_scholar");
            r.Choose(guard); r.Choose(scholar);
            r.AddPoints(5);
            _items[guard.material] = 5; _items[scholar.material] = 5;
            r.Learn(guard, 0, Count, Take);
            r.Learn(scholar, 0, Count, Take);
            var d = new SaveData();
            r.Save(d);
            var copy = new ResearchService(() => _rank, () => _studies);
            copy.Restore(d);
            Assert.AreEqual(r.Points, copy.Points);
            Assert.IsTrue(copy.IsLearned(guard.id, 0) && copy.IsLearned(scholar.id, 0));
            Assert.AreEqual(r.Bonus(false).health, copy.Bonus(false).health);
            Assert.AreEqual(8, copy.Bonus(true).mana);
        }

        [Test]
        public void LifeStagesFollowRank()
        {
            NewService();
            Assert.AreEqual(0, EvolutionService.StageFor(Rank.F));
            Assert.AreEqual(1, EvolutionService.StageFor(Rank.E));
            Assert.AreEqual(1, EvolutionService.StageFor(Rank.D));
            Assert.Greater(EvolutionService.StageFor(Rank.S), EvolutionService.StageFor(Rank.A));
            var ev = new EvolutionService();
            Assert.IsFalse(ev.Advance(Rank.F));
            Assert.IsTrue(ev.Advance(Rank.E));
            Assert.Greater(ev.Current.scale, 1f);
            Assert.Greater(ev.Current.battleScale, ev.Current.scale);
            Assert.IsFalse(ev.Advance(Rank.E), "no ceremony twice");
        }
    }
}
