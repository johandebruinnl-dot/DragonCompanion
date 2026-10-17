using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    public class RequirementLine
    {
        public string Label;
        public int Current;
        public int Required;
        public bool Met;
        public bool Unavailable;   // e.g. guardian not yet built
    }

    /// <summary>
    /// Rank ladder F → E → … → Legendary. Promotion needs XP + same-rank wins + element materials + research
    /// + the rank guardian, all read from ranks.json. Weaker opponents never count as same-rank wins.
    /// </summary>
    public class ProgressionService
    {
        public Rank Rank { get; private set; } = Rank.F;
        public int Xp { get; private set; }
        public int SameRankWins { get; private set; }
        public readonly HashSet<string> CompletedResearch = new HashSet<string>();
        public readonly HashSet<string> DefeatedGuardians = new HashSet<string>();

        readonly Func<Rank, RankDef> _rankLookup;

        public event Action Changed;

        public ProgressionService(Func<Rank, RankDef> rankLookup)
        {
            _rankLookup = rankLookup ?? (r => null);
        }

        public RankDef CurrentDef => _rankLookup(Rank);

        public int WinsRequired => CurrentDef?.sameRankWins ?? 10;

        public void Restore(Rank rank, int xp, int wins, IEnumerable<string> research, IEnumerable<string> guardians)
        {
            Rank = rank;
            Xp = Math.Max(0, xp);
            SameRankWins = Math.Max(0, wins);
            CompletedResearch.Clear();
            DefeatedGuardians.Clear();
            if (research != null) foreach (var r in research) CompletedResearch.Add(r);
            if (guardians != null) foreach (var g in guardians) DefeatedGuardians.Add(g);
            Changed?.Invoke();
        }

        public void AddXp(int amount)
        {
            if (amount <= 0) return;
            Xp += amount;
            Changed?.Invoke();
        }

        /// <summary>Records a victory; returns true when it counted towards the same-rank requirement.</summary>
        public bool RecordVictory(Rank enemyRank)
        {
            if (enemyRank < Rank) return false;
            SameRankWins++;
            Changed?.Invoke();
            return true;
        }

        public void RecordGuardian(string guardianId)
        {
            if (string.IsNullOrEmpty(guardianId)) return;
            DefeatedGuardians.Add(guardianId);
            Changed?.Invoke();
        }

        public bool HasResearch(string id) => CompletedResearch.Contains(id);

        /// <summary>Completes research by spending its material cost atomically.</summary>
        public bool CompleteResearch(ResearchDef def, InventoryService inventory)
        {
            if (def == null || CompletedResearch.Contains(def.id)) return false;
            if (!inventory.RemoveAll(def.cost)) return false;
            CompletedResearch.Add(def.id);
            Xp += def.xpReward;
            Changed?.Invoke();
            return true;
        }

        public List<RequirementLine> Requirements(InventoryService inventory, Func<string, string> itemName)
        {
            var lines = new List<RequirementLine>();
            var def = CurrentDef;
            if (def == null || Rank == Rank.Legendary) return lines;
            lines.Add(new RequirementLine { Label = "Experience", Current = Xp, Required = def.xpRequired, Met = Xp >= def.xpRequired });
            lines.Add(new RequirementLine { Label = $"Wins vs rank {GameData.RankLabel(Rank)} creatures", Current = SameRankWins, Required = def.sameRankWins, Met = SameRankWins >= def.sameRankWins });
            foreach (var m in def.materials)
            {
                int have = inventory?.Count(m.item) ?? 0;
                lines.Add(new RequirementLine { Label = itemName != null ? itemName(m.item) : m.item, Current = have, Required = m.count, Met = have >= m.count });
            }
            foreach (var r in def.research)
            {
                bool done = CompletedResearch.Contains(r);
                string name = GameData.Research.TryGetValue(r, out var rd) ? rd.displayName : r;
                lines.Add(new RequirementLine { Label = "Research: " + name, Current = done ? 1 : 0, Required = 1, Met = done });
            }
            if (!string.IsNullOrEmpty(def.guardianId))
            {
                bool beaten = DefeatedGuardians.Contains(def.guardianId);
                lines.Add(new RequirementLine
                {
                    Label = "Defeat " + def.guardianDisplayName,
                    Current = beaten ? 1 : 0, Required = 1, Met = beaten,
                    Unavailable = !beaten && !def.guardianAvailable
                });
            }
            return lines;
        }

        public bool CanPromote(InventoryService inventory)
        {
            var lines = Requirements(inventory, null);
            if (lines.Count == 0) return false;
            foreach (var l in lines) if (!l.Met) return false;
            return true;
        }

        /// <summary>Promotes when every requirement is met, consuming the rank's materials.</summary>
        public bool TryPromote(InventoryService inventory)
        {
            if (!CanPromote(inventory)) return false;
            var def = CurrentDef;
            if (!inventory.RemoveAll(def.materials)) return false;
            Rank = Rank + 1;
            SameRankWins = 0;
            Changed?.Invoke();
            return true;
        }

        /// <summary>0..1 progress of XP towards the current rank's threshold (for the HUD bar).</summary>
        public float XpProgress
        {
            get
            {
                var def = CurrentDef;
                if (def == null || def.xpRequired <= 0) return 1f;
                int prev = 0;
                if (Rank > Rank.F) prev = _rankLookup(Rank - 1)?.xpRequired ?? 0;
                return Math.Max(0f, Math.Min(1f, (Xp - prev) / (float)Math.Max(1, def.xpRequired - prev)));
            }
        }
    }
}
