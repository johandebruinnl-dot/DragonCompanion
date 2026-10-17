using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    /// <summary>
    /// Research paths for you and your dragon (pure rules, no rendering):
    /// - each of you may commit to at most <see cref="ResearchFile.maxPaths"/> paths;
    /// - each path has three milestones (F stat bonus, E spell variant, D bigger bonus) paid with research points
    ///   and the path's material, gated by rank and completed Academy studies;
    /// - unlocked variants are equipped on purpose (never automatically);
    /// - a respec clears one side's paths and refunds the points (not the materials).
    /// </summary>
    public class ResearchService
    {
        public int Points { get; private set; }
        public readonly List<string> DragonPaths = new List<string>();
        public readonly List<string> TamerPaths = new List<string>();
        public readonly HashSet<string> Learned = new HashSet<string>();             // "pathId:tier"
        public readonly Dictionary<string, string> Equipped = new Dictionary<string, string>(); // target → variant id
        public int Respecs { get; private set; }

        readonly Func<Rank> _rank;
        readonly Func<int> _studies;
        public event Action Changed;

        public ResearchService(Func<Rank> rank, Func<int> completedStudies)
        {
            _rank = rank;
            _studies = completedStudies;
        }

        public static string Key(string pathId, int tier) => pathId + ":" + tier;
        public int MaxPaths => Math.Max(1, ResearchCatalog.Data.maxPaths);

        public void AddPoints(int n) { if (n > 0) { Points += n; Changed?.Invoke(); } }

        public bool SpendPoints(int n)
        {
            if (n < 0 || Points < n) return false;
            Points -= n;
            Changed?.Invoke();
            return true;
        }

        List<string> Committed(ResearchPath p) => p.ForTamer ? TamerPaths : DragonPaths;

        public bool IsCommitted(string pathId) => DragonPaths.Contains(pathId) || TamerPaths.Contains(pathId);

        public bool CanChoose(ResearchPath p, out string reason)
        {
            reason = null;
            if (p == null) { reason = "Unknown path."; return false; }
            if (IsCommitted(p.id)) { reason = "Already chosen."; return false; }
            if (Committed(p).Count >= MaxPaths) { reason = $"You can follow {MaxPaths} paths. Respec at the Academy to change."; return false; }
            return true;
        }

        public bool Choose(ResearchPath p)
        {
            if (!CanChoose(p, out _)) return false;
            Committed(p).Add(p.id);
            Changed?.Invoke();
            return true;
        }

        public bool IsLearned(string pathId, int tier) => Learned.Contains(Key(pathId, tier));

        /// <summary>Can this milestone be learned now? inventory supplies the path material count.</summary>
        public bool CanLearn(ResearchPath p, int tier, Func<string, int> itemCount, out string reason)
        {
            reason = null;
            if (p == null || tier < 0 || tier >= p.milestones.Length) { reason = "Unknown milestone."; return false; }
            if (!IsCommitted(p.id)) { reason = "Choose this path first."; return false; }
            if (IsLearned(p.id, tier)) { reason = "Learned."; return false; }
            if (tier > 0 && !IsLearned(p.id, tier - 1)) { reason = "Learn the step before first."; return false; }
            var m = p.milestones[tier];
            if (_rank() < m.Rank) { reason = "Needs rank " + m.rank + "."; return false; }
            var cost = ResearchCatalog.Cost(tier);
            if (_studies() < cost.studies) { reason = $"Needs {cost.studies} Academy stud{(cost.studies == 1 ? "y" : "ies")}."; return false; }
            if (Points < cost.points) { reason = $"Needs {cost.points} research point{(cost.points == 1 ? "" : "s")}."; return false; }
            if (!string.IsNullOrEmpty(p.material) && itemCount != null && itemCount(p.material) < cost.materials)
            {
                reason = $"Needs {cost.materials} {GameData.Item(p.material)?.displayName ?? p.material}.";
                return false;
            }
            return true;
        }

        /// <summary>Learns a milestone; consume(item, count) takes the material. Returns false (and changes nothing) if not allowed.</summary>
        public bool Learn(ResearchPath p, int tier, Func<string, int> itemCount, Func<string, int, bool> consume)
        {
            if (!CanLearn(p, tier, itemCount, out _)) return false;
            var cost = ResearchCatalog.Cost(tier);
            if (!string.IsNullOrEmpty(p.material) && consume != null && cost.materials > 0 && !consume(p.material, cost.materials)) return false;
            Points -= cost.points;
            Learned.Add(Key(p.id, tier));
            Changed?.Invoke();
            return true;
        }

        /// <summary>Summed stat bonuses of learned milestones on one side.</summary>
        public StatBonus Bonus(bool tamer)
        {
            var b = new StatBonus();
            foreach (var id in tamer ? TamerPaths : DragonPaths)
            {
                if (!ResearchCatalog.Paths.TryGetValue(id, out var p)) continue;
                foreach (var m in p.milestones) if (m.stats != null && IsLearned(p.id, m.tier)) b.Add(m.stats);
            }
            return b;
        }

        /// <summary>Variants unlocked on one side (learned tier-1 milestones of committed paths).</summary>
        public List<SpellVariant> Unlocked(bool tamer)
        {
            var list = new List<SpellVariant>();
            foreach (var id in tamer ? TamerPaths : DragonPaths)
            {
                if (!ResearchCatalog.Paths.TryGetValue(id, out var p)) continue;
                foreach (var m in p.milestones)
                    if (!string.IsNullOrEmpty(m.variant) && IsLearned(p.id, m.tier) && ResearchCatalog.Variants.TryGetValue(m.variant, out var v)) list.Add(v);
            }
            return list;
        }

        bool IsUnlocked(string variantId)
        {
            foreach (var v in Unlocked(false)) if (v.id == variantId) return true;
            foreach (var v in Unlocked(true)) if (v.id == variantId) return true;
            return false;
        }

        /// <summary>Equips (or with null, unequips) a variant on its target. Only one variant per target.</summary>
        public bool Equip(string target, string variantId)
        {
            if (string.IsNullOrEmpty(target)) return false;
            if (string.IsNullOrEmpty(variantId)) { bool had = Equipped.Remove(target); if (had) Changed?.Invoke(); return had; }
            if (!IsUnlocked(variantId) || !ResearchCatalog.Variants.TryGetValue(variantId, out var v)) return false;
            string slot = v.IsPassive ? "passive:" + (v.target == "passive" ? "tamer" : "dragon") : v.target;
            if (slot != target) return false;
            Equipped[target] = variantId;
            Changed?.Invoke();
            return true;
        }

        public static string SlotFor(SpellVariant v) => v.IsPassive ? "passive:" + (v.target == "passive" ? "tamer" : "dragon") : v.target;

        public SpellVariant EquippedOn(string target) =>
            Equipped.TryGetValue(target, out var id) && ResearchCatalog.Variants.TryGetValue(id, out var v) ? v : null;

        /// <summary>Points that a respec of this side would give back.</summary>
        public int RespecRefund(bool tamer)
        {
            int n = 0;
            foreach (var id in tamer ? TamerPaths : DragonPaths)
                for (int t = 0; t < 3; t++) if (IsLearned(id, t)) n += ResearchCatalog.Cost(t).points;
            return n;
        }

        /// <summary>Clears one side's paths, learned milestones and equipped variants; refunds research points.</summary>
        public int Respec(bool tamer)
        {
            var list = tamer ? TamerPaths : DragonPaths;
            int refund = RespecRefund(tamer);
            foreach (var id in list) for (int t = 0; t < 3; t++) Learned.Remove(Key(id, t));
            var drop = new List<string>();
            foreach (var kv in Equipped)
                foreach (var id in list)
                    if (ResearchCatalog.Paths.TryGetValue(id, out var p))
                        foreach (var m in p.milestones) if (m.variant == kv.Value) drop.Add(kv.Key);
            foreach (var k in drop) Equipped.Remove(k);
            list.Clear();
            Points += refund;
            Respecs++;
            Changed?.Invoke();
            return refund;
        }

        // ------------------------------------------------------------------ save

        public void Save(SaveData d)
        {
            d.researchPoints = Points;
            d.dragonPaths = new List<string>(DragonPaths);
            d.tamerPaths = new List<string>(TamerPaths);
            d.researchNodes = new List<string>(Learned);
            d.spellVariants = new List<string>();
            foreach (var kv in Equipped) d.spellVariants.Add(kv.Key + "=" + kv.Value);
            d.respecs = Respecs;
        }

        public void Restore(SaveData d)
        {
            Points = Math.Max(0, d.researchPoints);
            DragonPaths.Clear(); TamerPaths.Clear(); Learned.Clear(); Equipped.Clear();
            if (d.dragonPaths != null) foreach (var p in d.dragonPaths) if (ResearchCatalog.Paths.ContainsKey(p) && DragonPaths.Count < MaxPaths) DragonPaths.Add(p);
            if (d.tamerPaths != null) foreach (var p in d.tamerPaths) if (ResearchCatalog.Paths.ContainsKey(p) && TamerPaths.Count < MaxPaths) TamerPaths.Add(p);
            if (d.researchNodes != null) foreach (var n in d.researchNodes) Learned.Add(n);
            if (d.spellVariants != null)
                foreach (var s in d.spellVariants)
                {
                    int eq = s.IndexOf('=');
                    if (eq > 0) Equipped[s.Substring(0, eq)] = s.Substring(eq + 1);
                }
            Respecs = Math.Max(0, d.respecs);
        }
    }

    /// <summary>Life stages by rank (pure rules). The session plays the ceremony when the stage advances.</summary>
    public class EvolutionService
    {
        public int Stage { get; private set; }
        public EvolutionStage Current => ResearchCatalog.Stages[Math.Min(Stage, ResearchCatalog.Stages.Count - 1)];

        public static int StageFor(Rank r)
        {
            int s = 0;
            for (int i = 0; i < ResearchCatalog.Stages.Count; i++) if (r >= ResearchCatalog.Stages[i].MinRank) s = i;
            return s;
        }

        /// <summary>Moves to the stage for this rank. Returns true when it grew (never shrinks).</summary>
        public bool Advance(Rank r)
        {
            int want = StageFor(r);
            if (want <= Stage) return false;
            Stage = want;
            return true;
        }

        public void Restore(int stage, Rank r) => Stage = Math.Max(0, Math.Min(Math.Max(stage, 0), Math.Max(0, ResearchCatalog.Stages.Count - 1)));
    }
}
