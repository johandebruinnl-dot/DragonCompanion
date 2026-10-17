using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    /// <summary>A stat bonus from a path milestone (added after the rank multiplier).</summary>
    [Serializable]
    public class StatBonus
    {
        public int health, power, defense, mana;
        public float moveSpeed;
        public int dragonDefense;        // tamer Commander path: helps the dragon

        public void Add(StatBonus b)
        {
            if (b == null) return;
            health += b.health; power += b.power; defense += b.defense; mana += b.mana; moveSpeed += b.moveSpeed; dragonDefense += b.dragonDefense;
        }
    }

    [Serializable]
    public class PathMilestone
    {
        public int tier;                 // 0 = foundation (F), 1 = alternative spell (E), 2 = mastery (D)
        public string rank = "F";
        public StatBonus stats;
        public string variant;           // spell variant unlocked (tier 1)
        public Rank Rank => GameData.ParseRank(rank);
    }

    /// <summary>A research path for the dragon (per element: Offense, Guard, Mystic, Utility) or the tamer.</summary>
    [Serializable]
    public class ResearchPath
    {
        public string id;
        public string owner = "dragon";  // "dragon" or "tamer"
        public string element;
        public string role;
        public string displayName;
        public string description;
        public string material;          // path material paid per milestone
        public PathMilestone[] milestones = new PathMilestone[0];
        public bool ForTamer => owner == "tamer";
    }

    /// <summary>
    /// A spell variant: a changed copy of an ability (target "dragonSkill", "spark_bolt", "healing_bloom") or a
    /// passive ("passive", or any variant with passiveTaken / passiveReflect).
    /// </summary>
    [Serializable]
    public class SpellVariant
    {
        public string id;
        public string displayName;
        public string target;
        public string text;
        public float power = 1f;         // damage / heal multiplier
        public float cooldown = 1f;      // cooldown multiplier
        public int manaCost;             // extra mana
        public float healOnHit;
        public int healOnCast;
        public float passiveTaken = 1f;  // incoming damage multiplier while chosen
        public float passiveReflect;     // fraction of damage taken sent back
        public bool IsPassive => target == "passive" || passiveTaken < 0.999f || passiveReflect > 0f;
    }

    [Serializable]
    public class MilestoneCost
    {
        public int tier;
        public string rank;
        public int points;
        public int materials;
        public int studies;              // studies that must be completed first
    }

    [Serializable]
    public class StudyRef
    {
        public string id;                // ResearchDef id in ranks.json
        public int order;
    }

    [Serializable]
    public class ResearchFile
    {
        public int maxPaths = 2;
        public int respecCoins = 60;
        public int xpPerPoint = 150;
        public MilestoneCost[] milestoneCosts = new MilestoneCost[0];
        public StudyRef[] studies = new StudyRef[0];
        public ResearchPath[] paths = new ResearchPath[0];
        public SpellVariant[] variants = new SpellVariant[0];
    }

    [Serializable]
    public class EvolutionStage
    {
        public string id;
        public string displayName;
        public string minRank = "F";
        public float scale = 1f;
        public float battleScale = 1f;
        public float horns = 1f, wings = 1f, tail = 1f;
        public float glow;
        public Rank MinRank => GameData.ParseRank(minRank);
    }

    [Serializable]
    public class EvolutionFile
    {
        public EvolutionStage[] stages = new EvolutionStage[0];
    }

    /// <summary>Research and evolution definitions (Resources/Data/research.json and evolution.json).</summary>
    public static class ResearchCatalog
    {
        public static ResearchFile Data { get; private set; } = new ResearchFile();
        public static readonly Dictionary<string, ResearchPath> Paths = new Dictionary<string, ResearchPath>();
        public static readonly Dictionary<string, SpellVariant> Variants = new Dictionary<string, SpellVariant>();
        public static readonly List<EvolutionStage> Stages = new List<EvolutionStage>();

        public static void Load(ResearchFile research, EvolutionFile evolution)
        {
            Data = research ?? new ResearchFile();
            Paths.Clear(); Variants.Clear(); Stages.Clear();
            if (Data.paths != null) foreach (var p in Data.paths) if (!string.IsNullOrEmpty(p.id)) Paths[p.id] = p;
            if (Data.variants != null) foreach (var v in Data.variants) if (!string.IsNullOrEmpty(v.id)) Variants[v.id] = v;
            if (evolution?.stages != null) Stages.AddRange(evolution.stages);
            Stages.Sort((a, b) => a.MinRank.CompareTo(b.MinRank));
            if (Stages.Count == 0) Stages.Add(new EvolutionStage { id = "hatchling", displayName = "Hatchling" });
        }

        public static IEnumerable<ResearchPath> DragonPaths(ElementId e)
        {
            foreach (var p in Paths.Values) if (!p.ForTamer && GameData.ParseElement(p.element) == e) yield return p;
        }

        public static IEnumerable<ResearchPath> TamerPaths()
        {
            foreach (var p in Paths.Values) if (p.ForTamer) yield return p;
        }

        public static MilestoneCost Cost(int tier)
        {
            if (Data.milestoneCosts != null) foreach (var c in Data.milestoneCosts) if (c.tier == tier) return c;
            return new MilestoneCost { tier = tier, points = tier + 1, materials = (tier + 1) * 2, studies = tier };
        }

        public static void Validate(List<string> warnings)
        {
            foreach (var p in Paths.Values)
            {
                if (!string.IsNullOrEmpty(p.material) && !GameData.Items.ContainsKey(p.material)) warnings.Add($"Research path {p.id}: unknown material {p.material}");
                if (!p.ForTamer && GameData.ParseElement(p.element) == ElementId.Neutral) warnings.Add($"Research path {p.id}: unknown element {p.element}");
                foreach (var m in p.milestones)
                    if (!string.IsNullOrEmpty(m.variant) && !Variants.ContainsKey(m.variant)) warnings.Add($"Research path {p.id}: unknown variant {m.variant}");
            }
            if (Data.studies != null) foreach (var s in Data.studies) if (!GameData.Research.ContainsKey(s.id)) warnings.Add($"Research study {s.id} missing from ranks.json research");
            foreach (var r in GameData.Research.Values)
                foreach (var c in r.cost) if (!GameData.Items.ContainsKey(c.item)) warnings.Add($"Study {r.id}: unknown material {c.item}");
            foreach (ElementId e in GameData.StarterElements)
            {
                int n = 0;
                foreach (var _ in DragonPaths(e)) n++;
                if (n != 4) warnings.Add($"Research: element {e} has {n} dragon paths (expected 4)");
            }
        }
    }
}
